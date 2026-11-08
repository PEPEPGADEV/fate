using System;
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
        /// <summary>Lua POST_CAST_LOCK_DURATION.</summary>
        public const float PostCastLock = 0.1f;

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

            var origin = caster.Position;
            var forward = caster.Facing.LengthSquared() > 1e-12f ? Vector2.Normalize(caster.Facing) : Vector2.UnitX;
            float minDot = MathF.Cos(HitAngle * MathF.PI / 360f);
            float damage = caster.Agility * DamageMultiplier;
            foreach (var u in sim.Units)
            {
                if (u == caster || !u.IsAlive || u.Team == caster.Team) continue;
                var direction = u.Position - origin;
                float distance = direction.Length();
                if (distance > HitRadius || Vector2.Dot(forward, direction) < distance * minDot - 1e-6f) continue;
                sim.ApplyDamage(caster, u, damage);
                if (!u.IsAlive) continue;
                sim.ApplyModifier<StunModifier>(u, caster, StunDuration);
                sim.ApplyKnockback(u, caster, forward, KnockbackDistance, KnockbackDuration);
            }
        }
    }
}
