using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// R of any weapon: gives it away. Stronger for every button already used. A club flies straight and slams into walls,
    /// a trophy returns to its owner, and its kind decides what the hit does. After both other buttons he first turns twice
    /// with the weapon, hitting everyone around; the turns take their damage out of the throw.
    /// </summary>
    public sealed class LancelotR : LancelotWeaponAbility
    {
        public const string Name = "lancelot_throw";
        internal const int SpinCount = 2;
        /// <summary><see cref="Projectile.Variant"/>: a sword that went through its owner, a bat that bounced into a second enemy.</summary>
        public const byte ThroughVariant = 1, BounceVariant = 2;
        public override LancelotButton Button => LancelotButton.Throw;
        public float UsedButtonBonus { get; private set; }
        public float ClubKnockbackDuration { get; private set; }
        public float ClubWallStun { get; private set; }
        public int TrophyLevel { get; private set; }
        public float TrophyDistance { get; private set; }
        public float TrophySpeed { get; private set; }
        public float TrophyRadius { get; private set; }
        /// <summary>Cast time of the throw that closes a full circle.</summary>
        public float FullCircleCastTime { get; private set; }
        public float FirstSpinTime { get; private set; }
        public float SecondSpinTime { get; private set; }
        public float TrophySpinRadius { get; private set; }
        public float SpinMultiplier { get; private set; }

        // By the kind of the trophy.
        public float ThroughDistance { get; private set; }
        public float KnifeCastTime { get; private set; }
        public float KnifeSpeed { get; private set; }
        public float HeavySpeed { get; private set; }
        public float HeavySplash { get; private set; }
        public float LineSlow { get; private set; }
        public float LineSlowDuration { get; private set; }
        public float CrushKnockback { get; private set; }
        public float BlastRadius { get; private set; }
        // By the feature of its owner.
        public float LightningSpeed { get; private set; }
        public float BackstabBonus { get; private set; }
        public float HookDuration { get; private set; }
        public float YankDistance { get; private set; }
        public float YankDuration { get; private set; }
        public float BounceRange { get; private set; }
        public float BounceMultiplier { get; private set; }

        // The rifle flies to the cursor and blows up.
        public float RifleDistance { get; private set; }
        public float RifleMinDistance { get; private set; }
        public float RifleBlastRadius { get; private set; }

        public LancelotReelIn ReelIn { get; internal set; }
        public LancelotMagazine Magazine { get; internal set; }

        /// <summary>Damage and kind of the weapon in flight; it has already left the hand.</summary>
        public float FlyingMultiplier { get; private set; }
        public LancelotWeapon FlyingWeapon { get; private set; }
        /// <summary>The street prop in flight when a club was thrown.</summary>
        public LancelotProp FlyingProp { get; private set; } = LancelotProp.None;
        /// <summary>Whose weapon is in flight when a trophy was thrown, or -1.</summary>
        public int FlyingTrophyOwnerId { get; private set; } = -1;
        public LancelotTrophyKind FlyingKind { get; private set; }
        public LancelotPerk FlyingPerk { get; private set; }
        // The longest the thrown weapon can still fly: until it lands, everything above is about it.
        float flightLeft;

        /// <summary>The enemy with Vespa's harpoon in them, and the time left to fly there.</summary>
        public int HookUnitId { get; private set; } = -1;
        public float HookRemaining { get; private set; }

        public static LancelotR Of(Unit unit) => unit?.FindAbility<LancelotR>();

        public static LancelotR FromData()
        {
            var a = new LancelotR
            {
                UsedButtonBonus = LancelotCommon.Value(Name, "used_button_bonus"),
                ClubKnockbackDuration = LancelotCommon.Value(Name, "club_knockback_duration"),
                ClubWallStun = LancelotCommon.Value(Name, "club_wall_stun"),
                TrophyLevel = (int)LancelotCommon.Value(Name, "trophy_level"),
                TrophyDistance = LancelotCommon.Value(Name, "trophy_distance"),
                TrophySpeed = LancelotCommon.Value(Name, "trophy_speed"),
                TrophyRadius = LancelotCommon.Value(Name, "trophy_radius"),
                FullCircleCastTime = LancelotCommon.Value(Name, "full_circle_cast_time"),
                FirstSpinTime = LancelotCommon.Value(Name, "first_spin_time"),
                SecondSpinTime = LancelotCommon.Value(Name, "second_spin_time"),
                TrophySpinRadius = LancelotCommon.Value(Name, "spin_radius"),
                SpinMultiplier = LancelotCommon.Value(Name, "spin_strength_mult"),
                ThroughDistance = LancelotCommon.Value(Name, "sword_through_distance"),
                KnifeCastTime = LancelotCommon.Value(Name, "knife_cast_time"),
                KnifeSpeed = LancelotCommon.Value(Name, "knife_speed"),
                HeavySpeed = LancelotCommon.Value(Name, "heavy_speed"),
                HeavySplash = LancelotCommon.Value(Name, "heavy_splash"),
                LineSlow = LancelotCommon.Value(Name, "line_slow"),
                LineSlowDuration = LancelotCommon.Value(Name, "line_slow_duration"),
                CrushKnockback = LancelotCommon.Value(Name, "crush_knockback"),
                BlastRadius = LancelotCommon.Value(Name, "blast_radius"),
                LightningSpeed = LancelotCommon.Value(Name, "lightning_speed"),
                BackstabBonus = LancelotCommon.Value(Name, "backstab_strength_bonus"),
                HookDuration = LancelotCommon.Value(Name, "hook_duration"),
                YankDistance = LancelotCommon.Value(Name, "yank_distance"),
                YankDuration = LancelotCommon.Value(Name, "yank_duration"),
                BounceRange = LancelotCommon.Value(Name, "bounce_range"),
                BounceMultiplier = LancelotCommon.Value(Name, "bounce_strength_mult"),
                RifleDistance = LancelotCommon.Value(Name, "rifle_distance"),
                RifleMinDistance = LancelotCommon.Value(Name, "rifle_min_distance"),
                RifleBlastRadius = LancelotCommon.Value(Name, "rifle_blast_radius"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, LevelOf(LancelotD.Of(caster)));
        int LevelOf(LancelotD d) => d?.Weapon == LancelotWeapon.Trophy ? TrophyLevel : CombatLevel;
        public override float RangeHintFor(Unit caster) =>
            LancelotD.Of(caster) is LancelotD d && d.Weapon == LancelotWeapon.Club ? d.ClubStats.ThrowDistance
            : LancelotD.Of(caster)?.Weapon == LancelotWeapon.Rifle ? RifleDistance : TrophyDistance;

        /// <summary>A long prop turns wider.</summary>
        public float SpinRadiusFor(Unit caster) =>
            LancelotD.Of(caster) is LancelotD d && d.Weapon == LancelotWeapon.Club ? d.ClubStats.SpinRadius : TrophySpinRadius;

        /// <summary>Both other buttons of the weapon are used: the throw starts with two turns.</summary>
        public static bool ClosesCircle(Unit caster) => LancelotD.Of(caster)?.UsedBeforeThrow == 2;

        public override float CastTimeFor(Unit caster) => ClosesCircle(caster) ? FullCircleCastTime
            : LancelotD.TrophyOf(caster)?.TrophyKind == LancelotTrophyKind.Knife ? KnifeCastTime : CastTime;

        protected override float MinCastTime => KnifeCastTime;

        // The harpoon keeps the button until he flies to it or it lets go.
        protected internal override Ability ActiveForm(Simulation sim, Unit caster) => HookRemaining > 0f && ReelIn != null ? ReelIn
            : LancelotD.Of(caster)?.Weapon == LancelotWeapon.Automatic && Magazine != null ? Magazine : this;

        /// <summary>The enemy the harpoon is in. He flies only to one he sees.</summary>
        internal Unit HookedUnit(Simulation sim)
        {
            var unit = HookRemaining > 0f ? sim?.GetUnit(HookUnitId) : null;
            return unit != null && unit.IsAlive ? unit : null;
        }

        internal void Unhook()
        {
            HookUnitId = -1;
            HookRemaining = 0f;
        }

        /// <summary>The next throw waits until the last one has landed: two weapons in the air would share one damage, kind and owner.</summary>
        internal override bool DelaysCast(Unit caster, Ability cast) => flightLeft > 1e-4f && (cast is LancelotR || cast is LancelotMagazine);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (flightLeft > 0f)
            {
                // A slowed weapon flies longer than its clock.
                flightLeft = MathF.Max(0f, flightLeft - dt);
                if (flightLeft <= 1e-4f && sim.ProjectileOf(caster, this) != null) flightLeft = dt * 2f;
            }
            if (HookRemaining > 0f && caster.Casting != ReelIn)
            {
                HookRemaining = MathF.Max(0f, HookRemaining - dt);
                if (HookRemaining <= 1e-4f || HookedUnit(sim) == null) Unhook();
            }
            if (caster.Casting != this || !ClosesCircle(caster) || Simulation.IsEffectivelyStunned(caster)) return;
            var d = LancelotD.Of(caster);
            if (d.SpinsDone >= SpinCount) return;
            if (FullCircleCastTime - caster.CastRemaining + 1e-4f < (d.SpinsDone == 0 ? FirstSpinTime : SecondSpinTime)) return;
            d.SpinsDone++;
            EmitCue(sim, caster, LancelotCues.Spin);
            StrikeArc(sim, caster, Simulation.SafeForward(caster), SpinRadiusFor(caster), 360f, 0f, 0f, SpinMultiplier);
        }

        /// <summary>Damage R would deal now to one enemy, turns included, with the buttons used so far.</summary>
        public float MultiplierFor(Unit caster) => DamageMultiplier + UsedButtonBonus * (LancelotD.Of(caster)?.UsedBeforeThrow ?? 0);

        float SpeedOf(LancelotTrophyKind kind, LancelotPerk perk) => perk == LancelotPerk.Lightning ? LightningSpeed
            : kind == LancelotTrophyKind.Knife ? KnifeSpeed : kind == LancelotTrophyKind.Heavy ? HeavySpeed : TrophySpeed;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var d = LancelotD.Of(caster);
            if (d == null) return;
            FlyingMultiplier = MathF.Max(0f, MultiplierFor(caster) - (ClosesCircle(caster) ? SpinCount * SpinMultiplier : 0f));
            FlyingWeapon = d.Weapon;
            FlyingProp = d.Prop;
            FlyingTrophyOwnerId = d.TrophyOwnerId;
            FlyingKind = LancelotD.KindOf(caster);
            FlyingPerk = LancelotD.PerkOf(caster);
            Unhook();
            int level = Simulation.BoostCombatLevel(caster, LevelOf(d));
            var stats = d.ClubStats;
            var owner = d.Weapon == LancelotWeapon.Trophy ? HomingTarget(sim, caster, d.TrophyOwnerId) : null;
            var dir = LancelotCommon.FaceAim(caster, owner?.Position ?? target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            d.BeginThrow();
            d.GiveAway();

            bool club = FlyingWeapon == LancelotWeapon.Club;
            float speed = club ? stats.ThrowSpeed : SpeedOf(FlyingKind, FlyingPerk);
            if (owner != null)
            {
                flightLeft = TrophyDistance * 2f / speed;
                sim.LaunchTrackingProjectile(caster, this, owner, speed, TrophyDistance * 2f / speed, ProjectileParams.Tracking(owner.Id, TrophyRadius, level));
                return;
            }
            bool rifle = FlyingWeapon == LancelotWeapon.Rifle;
            float distance = club ? stats.ThrowDistance
                : rifle ? Math.Clamp(Vector2.Distance(caster.Position, target.Point), RifleMinDistance, RifleDistance) : TrophyDistance;
            bool through = club ? stats.Pierces : !rifle && FlyingKind == LancelotTrophyKind.Sword;
            var p = ProjectileParams.Linear(club ? stats.ThrowRadius : TrophyRadius, level, destroyOnHit: !through);
            p.StopOnTerrain = true;
            flightLeft = distance / speed + 0.1f;
            sim.LaunchProjectile(caster, this, dir, speed, distance, distance / speed + 0.1f, p);
        }

        Unit HomingTarget(Simulation sim, Unit caster, int ownerId)
        {
            var owner = ownerId >= 0 ? sim.GetUnit(ownerId) : null;
            return owner != null && sim.CanHitEnemy(caster, owner, isDirect: true) && sim.IsVisibleTo(owner, caster)
                && Vector2.DistanceSquared(caster.Position, owner.Position) <= TrophyDistance * TrophyDistance ? owner : null;
        }

        float MultiplierOf(Projectile projectile, Unit target)
        {
            if (projectile.Variant == BounceVariant) return BounceMultiplier;
            bool inTheBack = FlyingPerk == LancelotPerk.Backstab && Vector2.Dot(Simulation.SafeForward(target), projectile.Direction) > 0.5f;
            return FlyingMultiplier + (inTheBack ? BackstabBonus : 0f);
        }

        float SplashOf(Unit source) => FlyingWeapon == LancelotWeapon.Club ? LancelotD.Of(source)?.StatsOf(FlyingProp.Kind).SplashRadius ?? 0f
            : FlyingWeapon == LancelotWeapon.Rifle ? RifleBlastRadius
            : FlyingKind == LancelotTrophyKind.Gun || FlyingPerk == LancelotPerk.Explode ? BlastRadius
            : FlyingKind == LancelotTrophyKind.Heavy ? HeavySplash : 0f;

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, MultiplierOf(projectile, target));

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            bool canGrab = !projectile.Parried && Simulation.CanGrabEnemy(sim, source, target, projectile.Params.Level);
            if (!LancelotCommon.ProjectileDamage(sim, source, projectile, target, MultiplierOf(projectile, target), out bool canDisplace)) return;
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (FlyingWeapon == LancelotWeapon.Club)
            {
                float push = LancelotD.Of(source)?.StatsOf(FlyingProp.Kind).ThrowKnockback ?? 0f;
                if (canDisplace) sim.ApplyKnockback(target, attacker, projectile.Direction, push, ClubKnockbackDuration, source: this);
                return;
            }
            if (FlyingWeapon == LancelotWeapon.Rifle) return;
            if (FlyingKind == LancelotTrophyKind.Crush && canDisplace)
                sim.ApplyKnockback(target, attacker, projectile.Direction, CrushKnockback, ClubKnockbackDuration, source: this);
            // A weapon that was sent back is no longer his: no wires, bounces and features.
            if (projectile.Parried || projectile.Variant != 0 || !source.IsAlive) return;

            switch (FlyingKind)
            {
                case LancelotTrophyKind.Sword when projectile.Params.DestroyOnHit:
                    var on = ProjectileParams.Linear(TrophyRadius, projectile.Params.Level, destroyOnHit: false);
                    on.StopOnTerrain = true;
                    float speed = SpeedOf(FlyingKind, FlyingPerk);
                    var through = sim.LaunchProjectile(source, this, projectile.Direction, speed, ThroughDistance, ThroughDistance / speed + 0.1f, on, origin: target.Position);
                    if (through == null) break;
                    through.Variant = ThroughVariant;
                    flightLeft = ThroughDistance / speed + 0.1f;
                    through.hitTimes[target.Id] = 0f;
                    break;
                case LancelotTrophyKind.Line when target.IsAlive:
                    LancelotCommon.Slow(sim, source, target, LineSlow, LineSlowDuration);
                    if (FlyingPerk == LancelotPerk.ReelIn && target.Kind != UnitKind.Ward)
                    {
                        HookUnitId = target.Id;
                        HookRemaining = HookDuration;
                    }
                    else if (FlyingPerk == LancelotPerk.Yank && canGrab && canDisplace)
                    {
                        var toHim = Simulation.SafeDirection(target.Position, source.Position, -projectile.Direction, out _);
                        float yank = MathF.Min(YankDistance, Vector2.Distance(target.Position, source.Position) - Simulation.HullRadius * 3f);
                        EmitCue(sim, source, LancelotCues.Second, target.Position);
                        if (yank > 1f) sim.ApplyKnockback(target, source, toHim, yank, YankDuration, source: this);
                    }
                    break;
                case LancelotTrophyKind.Crush when FlyingPerk == LancelotPerk.Bounce:
                    var next = LancelotCommon.NearestSeen(sim, source, target.Position, BounceRange, target.Id, sim.GetSharedHealthPartner(target)?.Id ?? -1);
                    if (next == null) break;
                    var bounce = sim.LaunchTrackingProjectile(source, this, next, TrophySpeed, BounceRange * 3f / TrophySpeed,
                        ProjectileParams.Tracking(next.Id, TrophyRadius, projectile.Params.Level), origin: target.Position);
                    if (bounce != null) bounce.Variant = BounceVariant;
                    break;
            }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (sim.ProjectileOf(source, this) is not Projectile other || other == projectile) flightLeft = 0f;
            float splash = projectile.Parried || projectile.Variant != 0 || reason == ProjectileEnd.SourceLost ? 0f : SplashOf(source);
            if (splash <= 0f) return;
            EmitCue(sim, source, LancelotCues.Blast, projectile.Position);
            LancelotCommon.StrikeCircle(sim, source, this, LevelOfFlying, projectile.Position, splash, FlyingMultiplier, skip: projectile);
        }

        int LevelOfFlying => FlyingWeapon == LancelotWeapon.Trophy ? TrophyLevel : CombatLevel;

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            // Hei's yank only brings them closer.
            if (FlyingPerk == LancelotPerk.Yank || !sim.CanHitEnemy(caster, target)) return;
            sim.ApplyModifier<StunModifier>(target, caster, ClubWallStun);
            EmitCue(sim, caster, LancelotCues.WallHit, target.Position);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Unhook();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState => FlyingWeapon != LancelotWeapon.None;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)FlyingWeapon);
            w.Write(FlyingMultiplier);
            FlyingProp.Write(w);
            w.Write(FlyingTrophyOwnerId);
            w.Write((byte)FlyingKind);
            w.Write((byte)FlyingPerk);
            w.Write(HookUnitId);
            w.Write(HookRemaining);
            w.Write(flightLeft);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            var weapon = (LancelotWeapon)r.ReadByte();
            float mult = r.ReadSingle();
            var prop = LancelotProp.Read(r);
            int ownerId = r.ReadInt32();
            var kind = (LancelotTrophyKind)r.ReadByte();
            var perk = (LancelotPerk)r.ReadByte();
            int hook = r.ReadInt32();
            float hookLeft = r.ReadSingle(), flight = r.ReadSingle();
            if (weapon > LancelotWeapon.Rifle || ownerId < -1 || !(mult >= 0f && mult <= 100f) || kind > LancelotTrophyKind.Double
                || perk > LancelotPerk.Explode || hook < -1 || !(hookLeft >= 0f && hookLeft <= HookDuration + 0.01f) || !(flight >= 0f && flight <= 10f))
                throw new InvalidDataException("Bad LancelotR throw state.");
            FlyingWeapon = weapon;
            FlyingMultiplier = mult;
            FlyingProp = prop;
            FlyingTrophyOwnerId = ownerId;
            FlyingKind = kind;
            FlyingPerk = perk;
            HookUnitId = hook;
            HookRemaining = hookLeft;
            flightLeft = flight;
        }

        internal override void ResetSnapshotState()
        {
            FlyingWeapon = LancelotWeapon.None;
            FlyingMultiplier = 0f;
            FlyingProp = LancelotProp.None;
            FlyingTrophyOwnerId = -1;
            FlyingKind = default;
            FlyingPerk = default;
            flightLeft = 0f;
            Unhook();
        }
    }
}