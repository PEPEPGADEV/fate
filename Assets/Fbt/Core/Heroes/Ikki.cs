using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ikki Q (ikki_q.lua): after its cast, a frontal slash. Enemies within HitRadius of the caster's
    /// origin inside HitAngle around his facing take Agility * DamageMultiplier; survivors are stunned
    /// and pushed along his facing. The caster gets a short frontal deflecting defense and a post-cast
    /// control lock. The hit ignores defenses (Lua: neither blocked nor breaking one).
    /// </summary>
    // shortcut: Combat Boost (F) and the combo time slow are not ported: no buffed cast time (0.24),
    // animation rate 1.5, LVL bonus or combo_cooldown_reduction until Ikki F exists.
    // shortcut: TargetingPolicy filters (invulnerable, untargetable) are not ported; every live enemy is hit.
    public sealed class IkkiQ : Ability
    {
        public const string Name = "ikki_q";
        /// <summary>
        /// Pause after the strike, from the WC3 original (Trig_YH_Q: strike at 0.36, unpause at 0.50).
        /// The Dota copy used 0.1; staging follows WC3 (DECISIONS.md).
        /// </summary>
        public const float PostCastLock = 0.14f;

        public int CombatLevel { get; set; } = 1;
        public float DefenseDuration { get; set; }
        public float DefenseAngle { get; set; }
        public float HitRadius { get; set; }
        public float HitAngle { get; set; }
        public float DamageMultiplier { get; set; }
        public float StunDuration { get; set; }
        public float KnockbackDistance { get; set; }
        public float KnockbackDuration { get; set; }

        /// <summary>Numbers from the addon's ikki_abilities.kv (custom_cast_time, custom_cooldown, AbilityValues).</summary>
        public static IkkiQ FromData()
        {
            var kv = HeroData.Ability(Name);
            return new IkkiQ
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = HeroData.Value(Name, "custom_cast_time"),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                DefenseDuration = HeroData.Value(Name, "duration"),
                DefenseAngle = HeroData.Value(Name, "defense_angle"),
                HitRadius = HeroData.Value(Name, "hit_radius"),
                HitAngle = HeroData.Value(Name, "hit_angle"),
                DamageMultiplier = HeroData.Value(Name, "damage_multiplier"),
                StunDuration = HeroData.Value(Name, "stun_duration"),
                KnockbackDistance = HeroData.Value(Name, "knockback_distance"),
                KnockbackDuration = HeroData.Value(Name, "knockback_duration"),
            };
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.ApplyDefense(caster, caster, CombatLevel, DefenseDuration, DefenseAngle, ParryKind.Deflect);
            caster.LockRemaining = PostCastLock;

            var forward = IkkiCommon.Forward(caster);
            foreach (var u in IkkiCommon.StrikeTargets(sim, caster, HitRadius, HitAngle, bothTeams: false))
                IkkiCommon.Hit(sim, caster, u, forward, caster.Agility * DamageMultiplier, StunDuration, KnockbackDistance, KnockbackDuration);
        }
    }

    /// <summary>
    /// Ikki W (ikki_w.lua): a cast-long guarded stance with a frontal deflecting defense, then a forward
    /// dash that stops on the first enemy it touches. A parry during the stance ends it at once and dashes
    /// back along the parried attack, one LVL higher. The hit deals Agility * DamageMultiplier, stuns and
    /// pushes along the dash. A dash that hit or ran its distance ends in a Q-shaped strike (Q's sector
    /// and frontal defense, W's damage and stun), as the WC3 original strikes at the end of every dash;
    /// then a short pause.
    /// </summary>
    // shortcut: Combat Boost (F) is not ported: no LVL bonus, recovery 0.1 s, animation rate 2.
    // shortcut: TargetingPolicy filters are not ported; Len's CustomCastVisual takeover is not ported.
    // shortcut: the dash end does not settle the unit out of others' hulls (Lua FindClearSpaceForUnit): units overlap freely here.
    public sealed class IkkiW : Ability
    {
        public const string Name = "ikki_w";
        /// <summary>
        /// Pause after a dash that completed or hit, from the WC3 original (Kurogane_Hold_1 after 0.12 s;
        /// the Dota copy used 0.16).
        /// </summary>
        public const float PostCastLock = 0.12f;
        /// <summary>Stance (cast) time from the WC3 original (Trig_YH_WFunc011T: the dash starts at 0.40); the KV's custom_cast_time 0.35 is the Dota copy's.</summary>
        public const float StanceTime = 0.40f;

        public int CombatLevel { get; set; } = 1;
        public float DefenseAngle { get; set; }
        public float DashSpeed { get; set; }
        public float DashDistance { get; set; }
        public float DashHitRadius { get; set; }
        public float DashForwardRadius { get; set; }
        public float CollisionRadius { get; set; }
        /// <summary>End strike sector and frontal defense: Q's hit_radius, hit_angle, duration, defense_angle.</summary>
        public float HitRadius { get; set; }
        public float HitAngle { get; set; }
        public float EndDefenseDuration { get; set; }
        public float EndDefenseAngle { get; set; }
        public float DamageMultiplier { get; set; }
        public float StunDuration { get; set; }
        public float KnockbackDistance { get; set; }
        public float KnockbackDuration { get; set; }

        // Set only between a stance parry and the Execute it triggers (Lua reason "parry_counter").
        bool counter;

        public static IkkiW FromData()
        {
            var kv = HeroData.Ability(Name);
            return new IkkiW
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = StanceTime,
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                DefenseAngle = HeroData.Value(Name, "defense_angle"),
                DashSpeed = HeroData.Value(Name, "dash_speed"),
                DashDistance = HeroData.Value(Name, "dash_distance"),
                DashHitRadius = HeroData.Value(Name, "dash_hit_radius"),
                DashForwardRadius = HeroData.Value(Name, "dash_hit_forward_radius"),
                CollisionRadius = HeroData.Value(Name, "collision_radius"),
                // W's own hit_radius / hit_angle (180 / 230) are unused: the end strike is Q's (DECISIONS.md).
                HitRadius = HeroData.Value(IkkiQ.Name, "hit_radius"),
                HitAngle = HeroData.Value(IkkiQ.Name, "hit_angle"),
                EndDefenseDuration = HeroData.Value(IkkiQ.Name, "duration"),
                EndDefenseAngle = HeroData.Value(IkkiQ.Name, "defense_angle"),
                DamageMultiplier = HeroData.Value(Name, "damage_multiplier"),
                StunDuration = HeroData.Value(Name, "hit_stun_duration"),
                KnockbackDistance = HeroData.Value(Name, "knockback_distance"),
                KnockbackDuration = HeroData.Value(Name, "knockback_duration"),
            };
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            sim.ApplyDefense(caster, caster, CombatLevel, CastTime, DefenseAngle, ParryKind.Deflect, this);

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        // Lua on_parry: turn back along the attack and complete the stance into the counter dash.
        protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel)
        {
            if (caster.Casting != this) return;
            if (travel.Length() > 0.001f) Simulation.Face(caster, -travel, instant: true);
            counter = true;
            sim.CompleteCast(caster);
            counter = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            int level = counter ? Math.Min(5, CombatLevel + 1) : CombatLevel;
            var forward = IkkiCommon.Forward(caster);
            sim.StartDash(caster, this, caster.Position + forward * DashDistance, DashSpeed, new DashParams
            {
                Duration = DashDistance / DashSpeed,
                HitRadius = DashHitRadius,
                ForwardRadius = DashForwardRadius,
                FrontOnly = true,
                CollisionRadius = CollisionRadius,
                Level = level,
                StopOnHit = true,
            });
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
            IkkiCommon.Hit(sim, caster, target, IkkiCommon.Forward(caster), caster.Agility * DamageMultiplier, StunDuration, KnockbackDistance, KnockbackDuration);

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!(reason == DashEnd.Completed || reason == DashEnd.Hit) || !caster.IsAlive) return;
            var forward = IkkiCommon.Forward(caster);
            foreach (var u in IkkiCommon.StrikeTargets(sim, caster, HitRadius, HitAngle, bothTeams: dash.Parried))
                if (!dash.hitIds.Contains(u.Id) && u.Id != dash.IgnoreId)
                    IkkiCommon.Hit(sim, caster, u, forward, caster.Agility * DamageMultiplier, StunDuration, KnockbackDistance, KnockbackDuration);
            sim.ApplyDefense(caster, caster, CombatLevel, EndDefenseDuration, EndDefenseAngle, ParryKind.Deflect);
            caster.LockRemaining = PostCastLock;
        }
    }

    /// <summary>
    /// Ikki E (ikki_e.lua): instant. Ikki turns to the cursor (WC3 SetUnitFacing), turns invisible and
    /// sends a marker along that line: ProjectileDistance at ProjectileSpeed, then SlowDuration more at
    /// SlowSpeed. While it flies, the E key casts <see cref="Recast"/> (ikki_e_e). It hits nothing.
    /// </summary>
    // shortcut: the Ikki.YH-E sound is not played (no audio yet).
    public sealed class IkkiE : Ability
    {
        public const string Name = "ikki_e";

        public float ProjectileSpeed { get; set; }
        public float ProjectileDistance { get; set; }
        public float SlowSpeed { get; set; }
        public float SlowDuration { get; set; }
        public float InvisibilityDuration { get; set; }
        public IkkiEE Recast { get; set; }

        public static IkkiE FromData() => new IkkiE
        {
            CastTime = 0f,
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            ProjectileSpeed = HeroData.Value(Name, "projectile_speed"),
            ProjectileDistance = HeroData.Value(Name, "projectile_distance"),
            SlowSpeed = HeroData.Value(Name, "slow_speed"),
            SlowDuration = HeroData.Value(Name, "slow_duration"),
            InvisibilityDuration = HeroData.Value(Name, "invisibility_duration"),
        };

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            Recast != null && caster.HasAbility(Recast) && sim.ProjectileOf(caster, this) != null ? Recast : this;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.ProjectileOf(caster, this) is Projectile old) sim.DestroyProjectile(old);
            var direction = target.Point - caster.Position;
            if (direction.Length() < 0.001f) direction = IkkiCommon.Forward(caster);
            Simulation.Face(caster, direction, instant: true);
            var p = sim.LaunchProjectile(caster, this, direction, ProjectileSpeed,
                ProjectileDistance + SlowSpeed * SlowDuration, ProjectileDistance / ProjectileSpeed + SlowDuration);
            p.SlowAfter = ProjectileDistance;
            p.SlowSpeed = SlowSpeed;
            sim.ApplyModifier<InvisibleModifier>(caster, caster, InvisibilityDuration);
        }
    }

    /// <summary>
    /// Ikki E recast (ikki_e_e): Ikki appears at the marker facing its flight, under a frontal defense for
    /// the cast; then an area strike around the blade: enemies within HitRadius take Agility *
    /// DamageMultiplier and a stun, unless their defense blocks it. Then a short pause.
    /// </summary>
    // shortcut: Combat Boost (F) is not ported: no buffed cast time 0.22, recovery 0.1 s, rate 2, LVL bonus.
    // shortcut: the landing does not settle out of other hulls (Lua FindClearSpaceForUnit); TargetingPolicy filters are not ported.
    public sealed class IkkiEE : Ability
    {
        public const string Name = "ikki_e_e";
        /// <summary>Strike from the cast start, from the WC3 original (Trig_YH_E2: strike at 0.28; the Dota copy's custom_cast_time is 0.32).</summary>
        public const float StrikeTime = 0.28f;
        /// <summary>Pause after the strike, from WC3 (unpause at 0.40; the Dota copy used 0.2).</summary>
        public const float PostCastLock = 0.12f;
        /// <summary>
        /// Strike centre ahead of Ikki. Lua strikes at the sword attachment of spell_four, which Core has no
        /// model for; WC3 strikes 85 ahead of the caster (DECISIONS.md).
        /// </summary>
        public const float StrikeOffset = 85f;

        public int CombatLevel { get; set; } = 1;
        public float DefenseAngle { get; set; }
        public float HitRadius { get; set; }
        public float DamageMultiplier { get; set; }
        public float StunDuration { get; set; }
        public IkkiE Marker { get; set; }

        public static IkkiEE FromData()
        {
            var kv = HeroData.Ability(Name);
            return new IkkiEE
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = StrikeTime,
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                DefenseAngle = HeroData.Value(Name, "defense_angle"),
                HitRadius = HeroData.Value(Name, "hit_radius"),
                DamageMultiplier = HeroData.Value(Name, "damage_multiplier"),
                StunDuration = HeroData.Value(Name, "stun_duration"),
            };
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Marker != null && sim.ProjectileOf(caster, Marker) != null;

        // Lua OnCustomCastStarted: the marker is spent; Ikki lands on it, facing its flight.
        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var p = sim.ProjectileOf(caster, Marker);
            sim.DestroyProjectile(p);
            caster.Position = p.Position;
            Simulation.Face(caster, p.Direction, instant: true);
            sim.ApplyDefense(caster, caster, CombatLevel, CastTime, DefenseAngle, ParryKind.None, this);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            caster.LockRemaining = PostCastLock;
            var origin = StrikeOrigin(caster);
            float damage = caster.Agility * DamageMultiplier;
            foreach (var u in sim.UnitsInRadius(origin, HitRadius))
            {
                if (u.Team == caster.Team) continue;
                if (sim.ResolveDefense(u, CombatLevel, u.Position - origin, origin, false, out _) == DefenseResult.Blocked) continue;
                sim.ApplyDamage(caster, u, damage);
                if (u.IsAlive) sim.ApplyModifier<StunModifier>(u, caster, StunDuration);
            }
        }

        public static Vector2 StrikeOrigin(Unit caster) => caster.Position + IkkiCommon.Forward(caster) * StrikeOffset;
    }

    /// <summary>ikki_common.lua: the Q/W strike sector and hit.</summary>
    static class IkkiCommon
    {
        public static Vector2 Forward(Unit u) => u.Facing.LengthSquared() > 1e-12f ? Vector2.Normalize(u.Facing) : Vector2.UnitX;

        /// <summary>ForEachStrikeTarget: live units within radius of the caster inside angle around his facing (boundary included).</summary>
        public static List<Unit> StrikeTargets(Simulation sim, Unit caster, float radius, float angle, bool bothTeams)
        {
            var result = new List<Unit>();
            var forward = Forward(caster);
            float minDot = MathF.Cos(angle * MathF.PI / 360f);
            foreach (var u in sim.Units)
            {
                if (u == caster || !u.IsAlive || (!bothTeams && u.Team == caster.Team)) continue;
                var direction = u.Position - caster.Position;
                float distance = direction.Length();
                if (distance <= radius && Vector2.Dot(forward, direction) >= distance * minDot - 1e-6f) result.Add(u);
            }
            return result;
        }

        /// <summary>Damage; a survivor is stunned and pushed along forward (ApplyForwardKnockback, no lift).</summary>
        public static void Hit(Simulation sim, Unit caster, Unit target, Vector2 forward, float damage, float stun, float knockbackDistance, float knockbackDuration)
        {
            sim.ApplyDamage(caster, target, damage);
            if (!target.IsAlive) return;
            sim.ApplyModifier<StunModifier>(target, caster, stun);
            sim.ApplyKnockback(target, caster, forward, knockbackDistance, knockbackDuration);
        }
    }
}
