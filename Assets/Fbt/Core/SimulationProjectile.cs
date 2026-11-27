using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// A linear projectile (Lua ProjectileManagerEx:CreateLinear): flies along Direction on its source's
    /// clock until it has travelled Distance or lived Duration.
    /// </summary>
    // shortcut: no unit hits, defenses, parries, projectile/dash clashes, tracking or turning: Ikki E's marker
    // (target_type NONE, collide_with_projectiles false) needs none. Port them with the first projectile that hits.
    public sealed class Projectile
    {
        public int Id { get; internal set; }
        public int SourceId { get; internal set; }
        /// <summary>Index of the source's ability that launched it.</summary>
        public int AbilityIndex { get; internal set; }
        public Vector2 Position { get; internal set; }
        public Vector2 Direction { get; internal set; }
        public float Speed { get; internal set; }
        public float Distance { get; internal set; }
        public float Duration { get; internal set; }
        public float Traveled { get; internal set; }
        public float Elapsed { get; internal set; }
        // Created by ChatGPT/Codex: movement and lifetime share the captured attack's clock.
        public AttackClock Clock { get; internal set; }
        /// <summary>From this travelled distance on it moves at SlowSpeed (Lua speed_mult); negative: never.</summary>
        public float SlowAfter { get; internal set; } = -1f;
        public float SlowSpeed { get; internal set; }

        /// <summary>Speed this step (Lua speed_mult is clamped to 0..1 of Speed).</summary>
        public float CurrentSpeed => SlowAfter >= 0f && Traveled >= SlowAfter ? Math.Min(Speed, Math.Max(0f, SlowSpeed)) : Speed;
    }

    public sealed partial class Simulation
    {
        readonly List<Projectile> projectiles = new List<Projectile>();
        int nextProjectileId = 1;

        public IReadOnlyList<Projectile> Projectiles => projectiles;

        /// <summary>Launches from the source's position. Runs on the client mirror too (predicted, like a dash).</summary>
        public Projectile LaunchProjectile(Unit source, Ability ability, Vector2 direction, float speed, float distance, float duration, bool slowImmune = false)
        {
            direction = direction.LengthSquared() > 1e-6f ? Vector2.Normalize(direction) : Vector2.UnitX;
            var p = new Projectile
            {
                Id = nextProjectileId++,
                SourceId = source.Id,
                AbilityIndex = source.abilities.IndexOf(ability),
                Position = source.Position,
                Direction = direction,
                Speed = Math.Max(0f, speed),
                Distance = Math.Max(0f, distance),
                Duration = Math.Max(0f, duration),
                Clock = new AttackClock(nextAttackId++, slowImmune),
            };
            projectiles.Add(p);
            // Created by ChatGPT/Codex: utility and non-colliding projectiles also trigger D.
            TrySlowAttack(p.Clock, source, p.Position);
            return p;
        }

        /// <summary>The live projectile <paramref name="ability"/> of <paramref name="source"/> launched last, or null.</summary>
        public Projectile ProjectileOf(Unit source, Ability ability)
        {
            int index = source.abilities.IndexOf(ability);
            for (int i = projectiles.Count - 1; i >= 0; i--)
                if (projectiles[i].SourceId == source.Id && projectiles[i].AbilityIndex == index) return projectiles[i];
            return null;
        }

        /// <summary>Lua ProjectileManagerEx:Destroy.</summary>
        public void DestroyProjectile(Projectile p) => projectiles.Remove(p);

        // Lua Move then FinishTick's distance and lifetime checks, in id (launch) order.
        void StepProjectiles()
        {
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                var source = GetUnit(p.SourceId);
                float dt = Math.Min(TickDt * (source?.TimeScale ?? 1f) * p.Clock.Advance(this), Math.Max(0f, p.Duration - p.Elapsed));
                p.Elapsed += dt;
                float step = Math.Min(p.CurrentSpeed * dt, Math.Max(0f, p.Distance - p.Traveled));
                p.Position += p.Direction * step;
                p.Traveled += step;
            }
        }
    }
}
