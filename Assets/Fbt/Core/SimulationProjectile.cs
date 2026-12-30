using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public enum ProjectileEnd : byte { Distance, Duration, Hit, Blocked, Collide, Parried, TargetLost, Manual, SourceLost }

    /// <summary>Shape and rules of a linear or tracking projectile (Lua ProjectileManagerEx).</summary>
    public struct ProjectileParams
    {
        /// <summary>Unit hit radius (sideways reach when <see cref="ForwardRadius"/> &gt;= 0).</summary>
        public float Radius;
        /// <summary>Along-flight hit reach; negative = circular capsule of <see cref="Radius"/>.</summary>
        public float ForwardRadius;
        /// <summary>Skip units behind the step's start position (Lua hit_front_only).</summary>
        public bool FrontOnly;
        /// <summary>Radius against other dashes/projectiles; negative defaults to <see cref="Radius"/>.</summary>
        public float CollisionRadius;
        /// <summary>Combat LVL (0 = utility/marker, 1..6 = attack tier).</summary>
        public int Level;
        /// <summary>Locks <see cref="Level"/> against all runtime boosts (matchup level bonuses, batting, etc.).</summary>
        public bool LevelLocked;
        /// <summary>Participates in moving-attack clashes (Lua collide_with_projectiles).</summary>
        public bool CollideWithAttacks;
        /// <summary>Tests unit hits along its path (false for non-hitting markers like Ikki E).</summary>
        public bool HitUnits;
        /// <summary>Ends on the first non-blocked unit hit (Lua destroy_on_hit).</summary>
        public bool DestroyOnHit;
        /// <summary>Negative = hit each unit once; >= 0 = repeat hit interval on the projectile clock.</summary>
        public float RehitDelay;
        /// <summary>Direct-targeted (hits IsDirectOnly targets like Book W; true for tracking projectiles).</summary>
        public bool DirectOnly;
        /// <summary>Destroyed when its source dies (true for Ikki E marker).</summary>
        public bool DieWithSource;
        /// <summary>Pierces hero <see cref="ProtectionModifier"/> (upgraded Kiritsugu Origin Bullet).</summary>
        public bool BypassInvulnerability;
        /// <summary>Ends on hitting solid terrain (buildings/cliffs via dash-segment sweep, passing over small street props).</summary>
        public bool StopOnTerrain;
        /// <summary>Also stops on intact map props (invoking <see cref="Ability.OnProjectileTerrainHit"/> with the prop impact point and normal).</summary>
        public bool StopOnProps;
        /// <summary>Allows tracking projectiles to target and hit wards (e.g. ranged basic attacks).</summary>
        public bool CanHitWards;
        /// <summary>Unit id for a tracking projectile, or -1 for linear.</summary>
        public int TargetUnitId;

        public static ProjectileParams Marker => new ProjectileParams
        {
            Radius = 0f,
            ForwardRadius = -1f,
            CollisionRadius = -1f,
            Level = 0,
            CollideWithAttacks = false,
            HitUnits = false,
            DestroyOnHit = false,
            RehitDelay = -1f,
            DirectOnly = false,
            DieWithSource = true,
            TargetUnitId = -1,
        };

        public static ProjectileParams Linear(float radius = 64f, int level = 1, bool destroyOnHit = true, bool dieWithSource = false) => new ProjectileParams
        {
            Radius = Math.Max(0f, radius),
            ForwardRadius = -1f,
            CollisionRadius = -1f,
            Level = Math.Clamp(level, 0, 6),
            CollideWithAttacks = level > 0,
            HitUnits = true,
            DestroyOnHit = destroyOnHit,
            RehitDelay = -1f,
            DirectOnly = false,
            DieWithSource = dieWithSource,
            TargetUnitId = -1,
        };

        public static ProjectileParams Tracking(int targetUnitId, float radius = 64f, int level = 1, bool dieWithSource = false) => new ProjectileParams
        {
            Radius = Math.Max(0f, radius),
            ForwardRadius = -1f,
            CollisionRadius = -1f,
            Level = Math.Clamp(level, 0, 6),
            CollideWithAttacks = level > 0,
            HitUnits = true,
            DestroyOnHit = true,
            RehitDelay = -1f,
            DirectOnly = true,
            DieWithSource = dieWithSource,
            TargetUnitId = targetUnitId,
        };
    }

    /// <summary>
    /// A linear or unit-tracking projectile (Lua ProjectileManagerEx): moves on its attack clock,
    /// participates in level-based moving-attack clashes, resolves unit defenses and parries, and
    /// notifies its source ability on hit/parry/finish.
    /// </summary>
    // shortcut: smooth direction tweening (TweenDirection) and moving fog-of-war vision are not ported yet (no ability uses them here).
    public sealed class Projectile
    {
        public int Id { get; internal set; }
        public int SourceId { get; internal set; }
        /// <summary>Index of the source's ability that launched it, or -1 for item projectiles.</summary>
        public int AbilityIndex { get; internal set; }
        /// <summary>Item that launched this projectile, or <see cref="ItemId.None"/> for ability projectiles.</summary>
        public ItemId SourceItem { get; internal set; }
        /// <summary>The source's cast that launched it (<see cref="CastRef.None"/> for item projectiles).</summary>
        public CastRef Cast { get; internal set; } = CastRef.None;
        /// <summary>Current controlling team (starts as source's team; flips to the defender's team on parry).</summary>
        public int Team { get; internal set; }
        public ProjectileParams Params { get; internal set; }
        public Vector2 Position { get; internal set; }
        public Vector2 Direction { get; internal set; }
        public float Speed { get; internal set; }
        public float Distance { get; internal set; }
        public float Duration { get; internal set; }
        public float Traveled { get; internal set; }
        public float Elapsed { get; internal set; }
        // Movement and lifetime share the captured attack's clock.
        public AttackClock Clock { get; internal set; }
        /// <summary>From this travelled distance on it moves at SlowSpeed (Lua speed_mult); negative: never.</summary>
        public float SlowAfter { get; internal set; } = -1f;
        public float SlowSpeed { get; internal set; }
        public bool Parried { get; internal set; }
        /// <summary>Unit that last sent/parried this projectile (tracking parries re-home on this unit).</summary>
        public int SenderId { get; internal set; }
        /// <summary>Live target id for a tracking projectile, or -1 for linear.</summary>
        public int TargetUnitId { get; internal set; } = -1;
        /// <summary>Angular turn rate in radians per second and time left (Lua TweenProjectileDirection).</summary>
        public float TurnRateRad { get; internal set; }
        public float TurnRemaining { get; internal set; }
        /// <summary>Interactive map prop id represented by this projectile, or -1 for normal projectiles.</summary>
        public int MapPropId { get; internal set; } = -1;
        /// <summary>Number of times this projectile has been batted/accelerated in flight.</summary>
        public byte BatBoostCount { get; internal set; }
        /// <summary>Simulation tick when this projectile was last batted (prevents double-batting in one swing).</summary>
        public long LastBattedTick { get; internal set; } = -1;
        /// <summary>True once this projectile has connected with at least one enemy unit.</summary>
        public bool HitEnemy { get; internal set; }
        /// <summary>True once this projectile has ricocheted off solid terrain.</summary>
        public bool Ricocheted { get; internal set; }
        /// <summary>Per-projectile damage multiplier applied by launching abilities/talents (default 1.0).</summary>
        public float DamageScale { get; internal set; } = 1f;
        /// <summary>Ability-defined projectile subtype/visual variant (default 0; serialized when non-zero).</summary>
        public byte Variant { get; internal set; }
        /// <summary>True once this projectile has warped through an allied wall portal (prevents infinite portal loops).</summary>
        public bool PortalTeleported { get; internal set; }

        public Vector2 From { get; internal set; }
        internal ProjectileEnd? PendingEnd;
        internal bool IsActiveInList;
        internal bool IsPooled;
        internal readonly ProjectileHitTable hitTimes = new ProjectileHitTable();

        internal void ResetForPool()
        {
            Id = 0;
            SourceId = -1;
            AbilityIndex = -1;
            SourceItem = ItemId.None;
            Cast = CastRef.None;
            Team = 0;
            Params = default;
            Position = default;
            Direction = default;
            Speed = 0f;
            Distance = 0f;
            Duration = 0f;
            Traveled = 0f;
            Elapsed = 0f;
            SlowAfter = -1f;
            SlowSpeed = 0f;
            Parried = false;
            SenderId = -1;
            TargetUnitId = -1;
            TurnRateRad = 0f;
            TurnRemaining = 0f;
            MapPropId = -1;
            BatBoostCount = 0;
            LastBattedTick = -1;
            HitEnemy = false;
            Ricocheted = false;
            DamageScale = 1f;
            Variant = 0;
            PortalTeleported = false;
            From = default;
            PendingEnd = null;
            IsActiveInList = false;
            IsPooled = false;
            hitTimes.Clear();
        }

        public float EffectiveCollisionRadius => Params.CollisionRadius >= 0f ? Params.CollisionRadius : Params.Radius;

        /// <summary>Speed this step (Lua speed_mult is clamped to 0..1 of Speed).</summary>
        public float CurrentSpeed => SlowAfter >= 0f && Traveled >= SlowAfter ? Math.Min(Speed, Math.Max(0f, SlowSpeed)) : Speed;
    }

    /// <summary>Small lazy-allocated per-projectile hit timestamp table replacing Dictionary&lt;int, float&gt; bucket overhead.</summary>
    internal sealed class ProjectileHitTable
    {
        struct Entry
        {
            public int UnitId;
            public float Time;
        }

        List<Entry> entries;

        public int Count => entries != null ? entries.Count : 0;

        public void Clear() => entries?.Clear();

        public bool ContainsKey(int unitId)
        {
            if (entries == null) return false;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].UnitId == unitId) return true;
            return false;
        }

        public bool TryGetValue(int unitId, out float time)
        {
            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].UnitId == unitId)
                    {
                        time = entries[i].Time;
                        return true;
                    }
                }
            }
            time = 0f;
            return false;
        }

        public float this[int unitId]
        {
            set
            {
                var list = entries ??= new List<Entry>(4);
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].UnitId == unitId)
                    {
                        list[i] = new Entry { UnitId = unitId, Time = value };
                        return;
                    }
                }
                list.Add(new Entry { UnitId = unitId, Time = value });
            }
        }

        public void GetAt(int index, out int unitId, out float time)
        {
            var e = entries[index];
            unitId = e.UnitId;
            time = e.Time;
        }
    }

    public sealed partial class Simulation
    {
        readonly ProjectileList projectiles;
        readonly List<Projectile> stepProjectiles = new List<Projectile>();
        readonly List<Projectile> projectilePool = new List<Projectile>(32);
        readonly List<Projectile> pendingProjectileReturns = new List<Projectile>(16);
        const int MaxPooledProjectiles = 128;
        int nextProjectileId = 1;

        internal Projectile RentProjectile()
        {
            int last = projectilePool.Count - 1;
            if (last >= 0)
            {
                var p = projectilePool[last];
                projectilePool.RemoveAt(last);
                p.ResetForPool();
                return p;
            }
            return new Projectile();
        }

        internal void ReturnProjectile(Projectile p)
        {
            if (p == null) return;
            p.IsActiveInList = false;
            if (p.IsPooled) return;
            p.IsPooled = true;
            if (projectilePool.Count < MaxPooledProjectiles)
                projectilePool.Add(p);
        }

        internal void QueueProjectilePoolReturn(Projectile p)
        {
            if (p == null || p.IsActiveInList || p.IsPooled) return;
            p.IsPooled = true;
            if (projectilePool.Count + pendingProjectileReturns.Count < MaxPooledProjectiles)
                pendingProjectileReturns.Add(p);
        }

        void FlushPendingProjectileReturns()
        {
            int count = pendingProjectileReturns.Count;
            if (count == 0) return;
            for (int i = 0; i < count; i++)
            {
                var p = pendingProjectileReturns[i];
                if (!p.IsActiveInList && projectilePool.Count < MaxPooledProjectiles)
                    projectilePool.Add(p);
            }
            pendingProjectileReturns.Clear();
        }

        sealed class ProjectileList : IReadOnlyList<Projectile>
        {
            readonly Simulation sim;
            readonly List<Projectile> items = new List<Projectile>();

            internal ProjectileList(Simulation sim) => this.sim = sim;

            public int Count => items.Count;
            public Projectile this[int index] => items[index];

            internal void Add(Projectile p)
            {
                p.IsPooled = false;
                p.IsActiveInList = true;
                items.Add(p);
            }

            internal bool Remove(Projectile p)
            {
                if (p == null || !p.IsActiveInList) return false;
                if (!items.Remove(p)) return false;
                p.IsActiveInList = false;
                return true;
            }

            internal void RemoveAt(int index)
            {
                var p = items[index];
                items.RemoveAt(index);
                p.IsActiveInList = false;
            }

            internal void RemoveRange(int index, int count)
            {
                int end = index + count;
                for (int i = index; i < end; i++)
                    sim.ReturnProjectile(items[i]);
                items.RemoveRange(index, count);
            }

            internal void Clear()
            {
                int count = items.Count;
                for (int i = 0; i < count; i++)
                    sim.ReturnProjectile(items[i]);
                items.Clear();
            }

            internal bool Contains(Projectile p) => p != null && p.IsActiveInList;

            internal void CopyTo(List<Projectile> dest)
            {
                int count = items.Count;
                for (int i = 0; i < count; i++)
                    dest.Add(items[i]);
            }

            public List<Projectile>.Enumerator GetEnumerator() => items.GetEnumerator();
            IEnumerator<Projectile> IEnumerable<Projectile>.GetEnumerator() => items.GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => items.GetEnumerator();
        }

        public IReadOnlyList<Projectile> Projectiles => projectiles;

        /// <summary>Launches a non-colliding marker projectile (e.g. Ikki E) from the source's position.</summary>
        public Projectile LaunchProjectile(Unit source, Ability ability, Vector2 direction, float speed, float distance, float duration, bool slowImmune = false) =>
            LaunchProjectile(source, ability, direction, speed, distance, duration, ProjectileParams.Marker, slowImmune, origin: null);

        /// <summary>Launches a linear projectile with explicit hit/clash/defense rules (Lua ProjectileManagerEx:CreateLinear).</summary>
        public Projectile LaunchProjectile(Unit source, Ability ability, Vector2 direction, float speed, float distance, float duration,
            ProjectileParams p, bool slowImmune = false, Vector2? origin = null, ItemId sourceItem = ItemId.None)
        {
            direction = IsFinite(direction) && direction.LengthSquared() > 1e-6f ? Vector2.Normalize(direction) : Vector2.UnitX;
            var start = origin ?? source.Position;
            if (!IsFinite(start)) start = source.Position;
            p.Radius = float.IsFinite(p.Radius) ? Math.Max(0f, p.Radius) : 0f;
            p.Level = ClampUnitLevelCap(source, Math.Clamp(p.Level, 0, 6));
            if (p.HitUnits && p.Level == 0 && !p.CollideWithAttacks && source != null)
            {
                int bonus = sourceItem != ItemId.None ? source.ItemCombatLevelBonus : source.CombatLevelBonus;
                if (bonus < 0 && ((ability != null && ability.HasCombatLevelFor(source))
                    || (sourceItem != ItemId.None && ItemCatalog.CombatLevelOf(sourceItem) > 0)))
                    p.CollideWithAttacks = true;
            }
            var proj = RentProjectile();
            proj.Id = nextProjectileId++;
            proj.SourceId = source.Id;
            proj.AbilityIndex = ability == null ? -1 : source.abilities.IndexOf(ability);
            proj.SourceItem = sourceItem;
            proj.Team = source.EffectiveAttackTeam;
            proj.Params = p;
            proj.Position = start;
            proj.From = start;
            proj.Direction = direction;
            proj.Speed = float.IsFinite(speed) ? Math.Max(0f, speed) : 0f;
            proj.Distance = float.IsFinite(distance) ? Math.Max(0f, distance) : 0f;
            proj.Duration = float.IsFinite(duration) ? Math.Max(0f, duration) : 0f;
            if (proj.Clock == null)
                proj.Clock = new AttackClock(nextAttackId++, slowImmune);
            else
                proj.Clock.ResetForLaunch(nextAttackId++, slowImmune);
            proj.SenderId = source.Id;
            proj.TargetUnitId = p.TargetUnitId;
            proj.Cast = sourceItem == ItemId.None ? CurrentCast(source, proj.AbilityIndex) : CastRef.None;
            projectiles.Add(proj);
            // Utility and non-colliding projectiles also trigger D.
            TrySlowAttack(proj.Clock, proj.Team, proj.Position, source.Id);
            return proj;
        }

        /// <summary>Launches a unit-tracking projectile (Lua ProjectileManagerEx:CreateTracking).</summary>
        public Projectile LaunchTrackingProjectile(Unit source, Ability ability, Unit target, float speed, float duration,
            ProjectileParams p, float distance = 1e9f, bool slowImmune = false, Vector2? origin = null, ItemId sourceItem = ItemId.None)
        {
            if (target == null || !target.IsAlive) return null;
            var start = origin ?? source.Position;
            var dir = TryDirection(start, SeenPosition(source, target), out var d, out _) ? d : source.Facing;
            p.TargetUnitId = target.Id;
            p.DestroyOnHit = true;
            p.DirectOnly = true;
            p.HitUnits = true;
            return LaunchProjectile(source, ability, dir, speed, distance, duration, p, slowImmune, start, sourceItem);
        }

        /// <summary>The live projectile <paramref name="ability"/> of <paramref name="source"/> launched last, or null.</summary>
        public Projectile ProjectileOf(Unit source, Ability ability)
        {
            int index = source.abilities.IndexOf(ability);
            for (int i = projectiles.Count - 1; i >= 0; i--)
                if (projectiles[i].SourceId == source.Id && projectiles[i].AbilityIndex == index) return projectiles[i];
            return null;
        }

        internal bool NotifyProjectileLostClash(Projectile losing, Projectile winningProjectile, Unit winningDasher, float contactT)
        {
            if (losing == null || losing.AbilityIndex < 0) return false;
            var source = GetUnit(losing.SourceId);
            if (source == null || losing.AbilityIndex >= source.abilities.Count) return false;
            using (BeginAbilityDamageScope(source, losing.AbilityIndex))
                return source.abilities[losing.AbilityIndex].OnProjectileLostClash(this, source, losing, winningProjectile, winningDasher, contactT);
        }

        internal bool ProjectileEngagesIgnoringHigherClash(Projectile p)
        {
            if (p == null || p.AbilityIndex < 0) return false;
            var source = GetUnit(p.SourceId);
            return source != null && p.AbilityIndex < source.abilities.Count
                && source.abilities[p.AbilityIndex].EngagesIgnoringHigherClash(source);
        }

        /// <summary>Lua ProjectileManagerEx:Destroy.</summary>
        public void DestroyProjectile(Projectile p, bool silent = true, ProjectileEnd reason = ProjectileEnd.Manual)
        {
            if (p == null || !projectiles.Remove(p)) return;
            if (!silent) NotifyProjectileFinish(p, reason);
            QueueProjectilePoolReturn(p);
        }

        /// <summary>Smoothly rotates a linear projectile by <paramref name="degrees"/> over <paramref name="duration"/> seconds.</summary>
        public void TweenProjectileDirection(Projectile p, float degrees, float duration)
        {
            if (p == null || duration <= 0f) return;
            p.TurnRateRad = degrees * (MathF.PI / 180f) / duration;
            p.TurnRemaining = duration;
        }

        /// <summary>
        /// Radially pushes inward-moving non-combo enemy combat projectiles away from <paramref name="center"/>
        /// within <paramref name="radius"/>, breaking homing locks on tracking projectiles without flipping team ownership.
        /// </summary>
        internal void RepelEnemyProjectiles(Unit caster, Vector2 center, float radius)
        {
            if (caster == null || radius <= 0f) return;
            float r2 = radius * radius;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.PendingEnd != null || !p.Params.HitUnits || !IsProjectileHostileTo(p, caster) || p.Speed <= 1e-4f)
                    continue;
                if (p.SourceItem == ItemId.None && p.AbilityIndex >= 0
                    && GetUnit(p.SourceId) is Unit src && p.AbilityIndex < src.abilities.Count
                    && src.abilities[p.AbilityIndex].IsCombo)
                    continue;

                var delta = p.Position - center;
                float distSq = delta.LengthSquared();
                if (distSq > r2) continue;

                var outward = distSq > 1e-6f
                    ? delta / MathF.Sqrt(distSq)
                    : (p.Direction.LengthSquared() > 1e-6f ? -Vector2.Normalize(p.Direction) : Vector2.UnitX);
                if (Vector2.Dot(p.Direction, outward) >= 0.25f) continue;

                p.Direction = outward;
                p.TurnRateRad = 0f;
                p.TurnRemaining = 0f;
                if (p.TargetUnitId >= 0)
                {
                    p.TargetUnitId = -1;
                    var updated = p.Params;
                    updated.DirectOnly = false;
                    updated.TargetUnitId = -1;
                    p.Params = updated;
                    p.Distance = Math.Min(p.Distance, p.Traveled + 1200f);
                    p.Duration = Math.Min(p.Duration, p.Elapsed + 2.5f);
                }
            }
        }

        void BeginProjectileTick()
        {
            FlushPendingProjectileReturns();
            for (int i = 0; i < projectiles.Count; i++)
            {
                projectiles[i].From = projectiles[i].Position;
                projectiles[i].PendingEnd = null;
            }
        }

        /// <summary>Current external speed multiplier applied to <paramref name="p"/> (e.g. projectile-slow zones), in [0.02, 1].</summary>
        public float ProjectileSpeedScale(Projectile p)
        {
            if (p == null) return 1f;
            EnsureAbilityCapabilities();
            if (!anyProjectileSpeedModifier) return 1f;
            float slowScale = 1f;
            for (int uIdx = 0; uIdx < units.Count; uIdx++)
            {
                var u = units[uIdx];
                if (!u.hasProjectileSpeedModifier || !u.IsAlive || u.ArePassivesDisabled) continue;
                for (int aIdx = 0; aIdx < u.abilities.Count; aIdx++)
                {
                    float s = u.abilities[aIdx].ModifyProjectileSpeedScale(this, u, p);
                    if (s < slowScale) slowScale = s;
                }
            }
            return slowScale < 1f ? Math.Clamp(slowScale, 0.02f, 1f) : 1f;
        }

        // Lua ProjectileManagerEx:Move, in launch (id) order.
        void StepProjectiles()
        {
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.PendingEnd != null) continue;
                var source = GetUnit(p.SourceId);
                float slowScale = ProjectileSpeedScale(p);
                float dt = Math.Min(TickDt * (source?.TimeScaleFor(TimeChannel.Projectile) ?? 1f) * p.Clock.Advance(this) * slowScale, Math.Max(0f, p.Duration - p.Elapsed));
                p.Elapsed += dt;
                if (p.TargetUnitId < 0 && p.TurnRemaining > 0f && dt > 0f)
                {
                    float turnDt = Math.Min(dt, p.TurnRemaining);
                    p.TurnRemaining = Math.Max(0f, p.TurnRemaining - turnDt);
                    float rad = p.TurnRateRad * turnDt;
                    float c = MathF.Cos(rad), s = MathF.Sin(rad);
                    var turned = new Vector2(p.Direction.X * c - p.Direction.Y * s, p.Direction.X * s + p.Direction.Y * c);
                    if (turned.LengthSquared() > 1e-6f) p.Direction = Vector2.Normalize(turned);
                }
                float step = Math.Min(p.CurrentSpeed * dt, Math.Max(0f, p.Distance - p.Traveled));
                if (p.TargetUnitId >= 0)
                {
                    var target = GetUnit(p.TargetUnitId);
                    bool isPepsiAnomalyCan = p.SourceItem == ItemId.PepsiCan;
                    bool isColaCan = p.SourceItem == ItemId.ColaCan;
                    var attacker = EffectiveProjectileAttacker(p, GetUnit(p.SourceId));
                    if (!isPepsiAnomalyCan && target != null && attacker != null && IsHarmPrevented(attacker, target))
                    {
                        // Harm-prevented tracking projectiles detach and fly straight past harmlessly.
                        p.TargetUnitId = -1;
                    }
                    else
                    {
                        bool validTarget = target != null && target.IsAlive
                            && (isPepsiAnomalyCan || target.IsTargetable || (p.Params.CanHitWards && target.Kind == UnitKind.Ward));
                        if (!validTarget)
                        {
                            p.PendingEnd = ProjectileEnd.TargetLost;
                            continue;
                        }
                        var to = target.Position - p.Position;
                        float dist = to.Length();
                        if (dist > 0.001f) p.Direction = to / dist;
                        step = Math.Min(step, dist);
                        if (isPepsiAnomalyCan)
                        {
                            if (dist - step <= p.Params.Radius + target.HullRadius)
                            {
                                p.Position = target.Position;
                                p.Traveled += step;
                                p.PendingEnd = ProjectileEnd.Hit;
                                continue;
                            }
                        }
                        else if (dist - step <= p.Params.Radius + target.HullRadius
                            && (target.IsComboProtected || (target.IsProtected && !(p.Params.BypassInvulnerability && target.Kind == UnitKind.Hero))))
                        {
                            // Absorb/disjoint tracking projectiles on contact with invulnerable or combo-protected targets
                            // instead of parking at distance 0 until protection expires.
                            p.Position += p.Direction * step;
                            p.Traveled += step;
                            p.PendingEnd = ProjectileEnd.Blocked;
                            continue;
                        }
                        else if (isColaCan && dist - step <= p.Params.Radius + target.HullRadius)
                        {
                            p.Position = target.Position;
                            p.Traveled += step;
                            p.PendingEnd = ProjectileEnd.Hit;
                            continue;
                        }
                    }
                }
                var nextPos = p.Position + p.Direction * step;
                if ((p.Params.StopOnTerrain || p.Params.StopOnProps) && step > 1e-4f)
                {
                    bool hitTerrain = false;
                    Vector2 terrainHit = nextPos, terrainNormal = -p.Direction;
                    float terrainDistSq = float.PositiveInfinity;
                    if (p.Params.StopOnTerrain && Nav != null && Nav.IsLoaded
                        && !Nav.TraceDashSegment(p.Position, nextPos, out var hitSafe))
                    {
                        // Allow street props anchored on fence plinths / wall curbs to exit their starting blocked cell
                        // smoothly if the flight step moves straight into dash-traversable arena space.
                        bool exitingPropCurb = p.MapPropId >= 0 && p.Traveled < 96f
                            && !Nav.IsDashTraversablePoint(p.Position.X, p.Position.Y)
                            && Nav.IsDashTraversablePoint(nextPos.X, nextPos.Y);
                        if (!exitingPropCurb)
                        {
                            hitTerrain = true;
                            terrainHit = hitSafe;
                            Nav.TraceDashSegmentWithNormal(p.Position, nextPos, out _, out terrainNormal);
                            terrainDistSq = Vector2.DistanceSquared(p.Position, terrainHit);
                        }
                    }

                    bool hitProp = false;
                    int propHitId = -1;
                    Vector2 propHit = nextPos, propNormal = -p.Direction;
                    float propDistSq = float.PositiveInfinity;
                    if (p.Params.StopOnProps)
                    {
                        var srcAb = p.SourceItem == ItemId.None && source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count
                            ? source.abilities[p.AbilityIndex]
                            : null;
                        if (TryFindPropSegmentHitCore(p.Position, nextPos, Math.Max(16f, p.Params.Radius * 0.5f), filter: null, srcAb, source, p, out propHitId, out propHit, out propNormal))
                        {
                            hitProp = true;
                            propDistSq = Vector2.DistanceSquared(p.Position, propHit);
                        }
                    }

                    if (hitTerrain || hitProp)
                    {
                        bool useProp = hitProp && (!hitTerrain || propDistSq < terrainDistSq);
                        var stopPos = useProp ? propHit : terrainHit;
                        var stopNormal = useProp ? propNormal : terrainNormal;
                        if (p.SourceItem == ItemId.None && source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count)
                        {
                            var srcAb = source.abilities[p.AbilityIndex];
                            bool handled;
                            using (Acting(source, p.AbilityIndex))
                            {
                                handled = useProp
                                    ? srcAb.OnProjectilePropHit(this, source, p, propHitId, stopPos, stopNormal)
                                    : srcAb.OnProjectileTerrainHit(this, source, p, stopPos, stopNormal);
                            }
                            if (handled)
                            {
                                SyncInFlightPropPosition(p);
                                continue;
                            }
                        }
                        p.Traveled += Vector2.Distance(p.Position, stopPos);
                        p.Position = stopPos;
                        SyncInFlightPropPosition(p);
                        p.PendingEnd = ProjectileEnd.Blocked;
                        continue;
                    }
                }
                p.Position = nextPos;
                p.Traveled += step;
                SyncInFlightPropPosition(p);
                if (p.PendingEnd == null && p.SourceItem == ItemId.None && source != null
                    && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count)
                {
                    using (Acting(source, p.AbilityIndex)) source.abilities[p.AbilityIndex].OnProjectileStep(this, source, p, p.From, p.Position);
                }
            }
        }

        void SyncInFlightPropPosition(Projectile p)
        {
            if (p.MapPropId >= 0 && FindDynamicProp(p.MapPropId) is DynamicMapProp dp && dp.State == DynamicPropState.InFlight)
                dp.Position = p.Position;
        }

        // Lua ProjectileManagerEx:Parry: mirrors heading (or re-homes tracking projectile on previous sender / redirect target),
        // hands team ownership to the defender, resets hit history to only the parrier, and fires OnProjectileParried.
        internal bool ParryProjectile(Projectile p, int team, Vector2 normal, Unit parrier, Unit redirectTarget = null)
        {
            if (p == null || p.PendingEnd != null) return false;
            if (redirectTarget != null && redirectTarget != parrier && redirectTarget.IsAlive
                && TryDirection(p.Position, redirectTarget.Position, out var toRedirect, out double distToRedirect))
            {
                p.Direction = toRedirect;
                if (p.TargetUnitId >= 0)
                {
                    p.TargetUnitId = redirectTarget.Id;
                    p.Distance = Math.Min(1e9f, p.Traveled + Math.Max(p.Distance, (float)distToRedirect + 200f));
                    p.Elapsed = 0f;
                }
                else
                {
                    float remDist = Math.Max(0f, p.Distance - p.Traveled);
                    float desiredRem = Math.Max(remDist, Math.Min(1200f, (float)distToRedirect + 150f));
                    if (p.Traveled + desiredRem > p.Distance)
                        p.Distance = Math.Min(1e9f, p.Traveled + desiredRem);
                    if (p.Speed > 0f)
                    {
                        float neededDur = p.Elapsed + desiredRem / p.Speed;
                        if (neededDur > p.Duration) p.Duration = neededDur;
                    }
                }
            }
            else
            {
                var n = normal.LengthSquared() >= 1e-6f ? Vector2.Normalize(normal) : -p.Direction;
                float dot = Vector2.Dot(p.Direction, n);
                if (dot < 0f)
                {
                    var reflected = p.Direction - n * (2f * dot);
                    if (reflected.LengthSquared() >= 1e-6f) p.Direction = Vector2.Normalize(reflected);
                }
                else
                {
                    p.Direction = n;
                }

                var sender = GetUnit(p.SenderId);
                bool home = p.TargetUnitId >= 0 && sender != null && sender != parrier && sender.IsAlive;
                if (home)
                {
                    p.TargetUnitId = sender.Id;
                    if (TryDirection(p.Position, sender.Position, out var toSender, out _)) p.Direction = toSender;
                    p.Distance = Math.Min(1e9f, p.Traveled + p.Distance);
                    p.Elapsed = 0f;
                }
                else if (p.TargetUnitId >= 0)
                {
                    p.TargetUnitId = -1;
                    p.Distance = p.Traveled * 2f;
                    var updated = p.Params;
                    updated.DirectOnly = false;
                    updated.TargetUnitId = -1;
                    p.Params = updated;
                }
            }

            p.From = p.Position;
            p.Team = team;
            p.Parried = true;
            p.TurnRateRad = 0f;
            p.TurnRemaining = 0f;
            p.SenderId = parrier?.Id ?? -1;
            p.hitTimes.Clear();
            if (parrier != null) p.hitTimes[parrier.Id] = p.Elapsed;

            EmitEvent(parrier?.Id ?? p.SourceId, SimEventKind.Parry, position: p.Position);

            var source = GetUnit(p.SourceId);
            if (p.SourceItem != ItemId.None)
            {
                if (OnItemProjectileParried(source, p, parrier) && p.PendingEnd == null)
                    p.PendingEnd = ProjectileEnd.Parried;
            }
            else if (source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count)
            {
                bool destroy;
                using (BeginAbilityDamageScope(source, p.AbilityIndex))
                    destroy = source.abilities[p.AbilityIndex].OnProjectileParried(this, source, p, parrier);
                if (destroy && p.PendingEnd == null)
                    p.PendingEnd = ProjectileEnd.Parried;
            }
            return true;
        }

        internal Unit EffectiveProjectileAttacker(Projectile p, Unit fallbackSource) =>
            p != null && p.Parried && GetUnit(p.SenderId) is Unit parrier ? parrier : fallbackSource;

        public bool IsProjectileHostileTo(Projectile p, Unit target)
        {
            if (p == null || target == null) return false;
            var attacker = EffectiveProjectileAttacker(p, GetUnit(p.SourceId));
            int targetTeam = target.EffectiveAttackTeam;
            if (IsFreeForAll)
                return attacker != null ? SkillOpponent(attacker, target) : p.Team != targetTeam;
            if (p.Team != targetTeam) return true;
            return !p.Parried && (p.AbilityIndex >= 0 || p.SourceItem != ItemId.None)
                && attacker != null && attacker.EffectiveAttackTeam == p.Team && SkillOpponent(attacker, target);
        }

        /// <summary>Reflects active enemy unit-hitting projectiles up to <paramref name="maxLevel"/> inside a forward arc.</summary>
        internal int ReflectProjectilesInArc(Unit parrier, Vector2 direction, float radius, float angle, int maxLevel)
        {
            if (parrier == null || !parrier.IsAlive || !(radius > 0f) || maxLevel <= 0) return 0;
            var dir = SafeForwardOr(direction, parrier.Facing);
            float minDot = angle < 360f ? MathF.Cos(angle * MathF.PI / 360f) : -2f;
            int reflected = 0;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.PendingEnd != null || !p.Params.HitUnits || !IsProjectileHostileTo(p, parrier)) continue;
                if (p.Speed <= 1e-4f) continue;
                if (p.Params.Level < 0 || (p.Params.Level == 0 && !p.Params.CollideWithAttacks) || p.Params.Level > maxLevel) continue;
                var seg = p.Position - p.From;
                float segLenSq = seg.LengthSquared();
                float projT = segLenSq > 1e-6f
                    ? Math.Clamp(Vector2.Dot(parrier.Position - p.From, seg) / segLenSq, 0f, 1f)
                    : 1f;
                var closest = p.From + seg * projT;
                var offset = closest - parrier.Position;
                float dist = offset.Length();
                float reach = radius + p.Params.Radius;
                if (dist > reach) continue;
                if (angle < 360f && dist > p.Params.Radius + 1e-4f
                    && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f)
                    continue;
                var normal = angle < 360f ? dir : (dist > 1e-4f ? offset / dist : dir);
                p.Position = closest;
                if (ParryProjectile(p, parrier.Team, normal, parrier))
                    reflected++;
            }
            return reflected;
        }

        /// <summary>
        /// Bats own, allied, and/or enemy projectiles inside an arc along <paramref name="aimDirection"/>,
        /// redirecting and accelerating them with optional distance, duration, and combat-LVL boosts.
        /// </summary>
        internal int BatProjectilesInArc(
            Unit batter,
            Vector2 aimDirection,
            float radius,
            float angle,
            int maxEnemyLevel,
            float minSpeed,
            float speedMultiplier,
            float minRemainingDistance,
            float bonusDuration,
            int levelBonus,
            int maxLevelCap,
            bool includeOwn,
            bool includeAlly,
            bool includeEnemy,
            List<Projectile> outBatted = null,
            bool skipUnitTargetedEnemy = false,
            List<int> skipProjectileIds = null)
        {
            if (batter == null || !batter.IsAlive || !(radius > 0f)) return 0;
            var dir = SafeForwardOr(aimDirection, batter.Facing);
            float minDot = angle < 360f ? MathF.Cos(angle * MathF.PI / 360f) : -2f;
            int count = 0;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.PendingEnd != null || !p.Params.HitUnits || p.LastBattedTick == Tick) continue;
                if (skipProjectileIds != null && skipProjectileIds.Contains(p.Id)) continue;
                var projAttacker = EffectiveProjectileAttacker(p, GetUnit(p.SourceId));
                bool isOwn = projAttacker != null ? projAttacker.SharesOwner(batter) : (p.Team == batter.Team && p.SourceId == batter.Id);
                bool isEnemy = !isOwn && (IsFreeForAll || p.Team != batter.EffectiveAttackTeam);
                bool isAlly = !isOwn && !isEnemy;
                if (isEnemy && !includeEnemy) continue;
                if (isEnemy && skipUnitTargetedEnemy && p.TargetUnitId >= 0) continue;
                if (isOwn && !includeOwn) continue;
                if (isAlly && !includeAlly) continue;
                if (isEnemy && (p.Params.Level < 0 || (p.Params.Level == 0 && !p.Params.CollideWithAttacks) || p.Params.Level > maxEnemyLevel))
                    continue;

                var seg = p.Position - p.From;
                float segLenSq = seg.LengthSquared();
                float projT = segLenSq > 1e-6f
                    ? Math.Clamp(Vector2.Dot(batter.Position - p.From, seg) / segLenSq, 0f, 1f)
                    : 1f;
                var closest = p.From + seg * projT;
                var offset = closest - batter.Position;
                float dist = offset.Length();
                float reach = radius + p.Params.Radius;
                if (dist > reach) continue;
                if (angle < 360f && dist > p.Params.Radius + HullRadius + 8f
                    && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f)
                    continue;

                p.Position = closest;
                if (isEnemy)
                {
                    if (!ParryProjectile(p, batter.Team, dir, batter) || p.PendingEnd != null)
                        continue;
                }
                else
                {
                    p.From = p.Position;
                    p.Team = batter.Team;
                    p.SenderId = batter.Id;
                    p.TurnRateRad = 0f;
                    p.TurnRemaining = 0f;
                    p.hitTimes.Clear();
                    p.hitTimes[batter.Id] = p.Elapsed;
                    EmitEvent(batter.Id, SimEventKind.Parry, position: p.Position);
                }

                // Aimed linear home-run launch
                p.Direction = dir;
                p.TargetUnitId = -1;
                var pr = p.Params;
                pr.TargetUnitId = -1;
                pr.DirectOnly = false;
                if (!pr.LevelLocked && levelBonus > 0 && pr.Level < maxLevelCap)
                    pr.Level = Math.Min(maxLevelCap, pr.Level + levelBonus);
                if (pr.Level > 0) pr.CollideWithAttacks = true;
                p.Params = pr;

                p.Speed = Math.Max(p.Speed * Math.Max(1f, speedMultiplier), Math.Max(0f, minSpeed));
                p.SlowAfter = -1f;
                p.SlowSpeed = 0f;
                p.Traveled = 0f;
                p.Distance = Math.Max(p.Distance, minRemainingDistance);
                p.Duration = Math.Max(p.Duration, p.Elapsed + Math.Max(0.25f, bonusDuration));
                if (p.BatBoostCount < byte.MaxValue) p.BatBoostCount++;
                p.LastBattedTick = Tick;

                outBatted?.Add(p);
                count++;
            }
            return count;
        }

        // Lua ProjectileManagerEx:FinishTick: unit hits first, then distance/duration ends, then on_finish in launch order.
        void FinishProjectiles()
        {
            stepProjectiles.Clear();
            projectiles.CopyTo(stepProjectiles);
            for (int i = 0; i < stepProjectiles.Count; i++)
            {
                var p = stepProjectiles[i];
                if (p.PendingEnd != null || !p.Params.HitUnits || !p.IsActiveInList) continue;
                ResolveProjectileHits(p);
            }

            // Final-tick hits win over distance and lifetime.
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.PendingEnd == null && p.Distance - p.Traveled <= 1e-6f)
                    p.PendingEnd = ProjectileEnd.Distance;
                if (p.PendingEnd == null && p.Elapsed >= p.Duration - Epsilon)
                    p.PendingEnd = ProjectileEnd.Duration;
            }

            stepProjectiles.Clear();
            for (int i = 0; i < projectiles.Count; i++)
                if (projectiles[i].PendingEnd != null) stepProjectiles.Add(projectiles[i]);
            for (int i = 0; i < stepProjectiles.Count; i++)
            {
                var p = stepProjectiles[i];
                if (p.PendingEnd is ProjectileEnd reason && projectiles.Remove(p))
                {
                    NotifyProjectileFinish(p, reason);
                    QueueProjectilePoolReturn(p);
                }
            }
            stepProjectiles.Clear();
        }

        void ResolveProjectileHits(Projectile p)
        {
            var source = GetUnit(p.SourceId);
            var attacker = EffectiveProjectileAttacker(p, source);
            var delta = p.Position - p.From;
            float lengthSq = delta.LengthSquared();
            hitCandidates.Clear();

            bool canHitAllies = !p.Parried && (p.AbilityIndex >= 0 || p.SourceItem != ItemId.None)
                && attacker != null && attacker.Team == p.Team;
            if (p.TargetUnitId >= 0)
            {
                var target = GetUnit(p.TargetUnitId);
                bool canTarget = target != null && target.IsAlive && !target.IsComboProtected
                    && !(!p.Parried && source != null && target.SharesOwner(source))
                    && (IsFreeForAll
                        ? (attacker != null ? SkillOpponent(attacker, target) : target.Team != p.Team)
                        : (target.Team != p.Team || (canHitAllies && SkillOpponent(attacker, target))))
                    && !IsHarmPrevented(attacker, target)
                    && !Rounds.Duel.IsPreFight && !IsBenchedInDuel(target)
                    && (target.IsTargetable || (p.Params.CanHitWards && target.Kind == UnitKind.Ward))
                    && !(target.IsProtected && !(p.Params.BypassInvulnerability && target.Kind == UnitKind.Hero));
                if (canTarget)
                {
                    var at = !p.Parried && source != null ? SeenPosition(source, target) : target.Position;
                    if (Math.Min(DistanceToSegment(target.Position, p.From, p.Position), DistanceToSegment(at, p.From, p.Position)) <= p.Params.Radius + target.HullRadius
                        && CanRehit(p, target.Id))
                        hitCandidates.Add((target, at));
                }
            }
            else
            {
                if (Rounds.Duel.IsPreFight) return;
                float baseQueryRadius = Math.Max(p.Params.Radius, p.Params.ForwardRadius);
                for (int i = 0; i < units.Count; i++)
                {
                    var other = units[i];
                    if (!other.IsAlive) continue;
                    if (!p.Parried && (other.Id == p.SourceId || (source != null && other.SharesOwner(source)))) continue;
                    int otherEffTeam = other.EffectiveAttackTeam;
                    if (IsFreeForAll)
                    {
                        if (attacker != null ? !SkillOpponent(attacker, other) : otherEffTeam == p.Team) continue;
                    }
                    else if (otherEffTeam == p.Team && !(canHitAllies && SkillOpponent(attacker, other)))
                    {
                        continue;
                    }
                    if (IsHarmPrevented(attacker, other)) continue;
                    if (IsBenchedInDuel(other)) continue;
                    var at = !p.Parried && source != null ? SeenPosition(source, other) : other.Position;
                    if (DistanceToSegment(at, p.From, p.Position) > baseQueryRadius + other.HullRadius) continue;
                    if (p.Params.FrontOnly && Vector2.Dot(at - p.From, p.Direction) < 0f) continue;
                    if (p.Params.ForwardRadius >= 0f && !IsInsideProjectileEllipse(p, at, other.HullRadius)) continue;
                    if (!CanRehit(p, other.Id)) continue;
                    bool targetable = other.IsTargetable || (p.Params.CanHitWards && other.Kind == UnitKind.Ward);
                    if (!targetable || other.IsComboProtected) continue;
                    if (other.IsProtected && !(p.Params.BypassInvulnerability && other.Kind == UnitKind.Hero)) continue;
                    if (!p.Params.DirectOnly && (IsFreeForAll ? IsDirectOnlyFrom(other, attacker) : IsDirectOnlyFrom(other, p.Team))) continue;
                    if (!p.Parried && p.SourceItem == ItemId.None && source != null
                        && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count
                        && !source.abilities[p.AbilityIndex].CanProjectileHitTarget(this, source, p, other))
                        continue;
                    hitCandidates.Add((other, at));
                }
                if (hitCandidates.Count > 1)
                    SortHitCandidates(hitCandidates, p.From, delta, lengthSq);
            }

            foreach (var (target, at) in hitCandidates)
            {
                if (p.PendingEnd != null) break;
                if (!CanRehit(p, target.Id)) continue;
                if (!target.IsAlive || IsHarmPrevented(attacker, target)
                    || (!target.IsTargetable && !(p.Params.CanHitWards && target.Kind == UnitKind.Ward))
                    || target.IsComboProtected || Rounds.Duel.IsPreFight || IsBenchedInDuel(target)
                    || (target.IsProtected && !(p.Params.BypassInvulnerability && target.Kind == UnitKind.Hero))
                    || (!p.Params.DirectOnly && (IsFreeForAll ? IsDirectOnlyFrom(target, attacker) : IsDirectOnlyFrom(target, p.Team)))) continue;
                var contact = p.TargetUnitId >= 0 ? p.Position : p.From + delta * HitProgress(at, p.From, delta, lengthSq);
                bool reflectedByAbility = false;
                if (p.Speed > 1e-4f && (p.Params.CollideWithAttacks || p.Params.Level > 0))
                {
                    for (int a = 0; a < target.abilities.Count; a++)
                    {
                        if (target.abilities[a] is IProjectileReflector reflector
                            && reflector.TryReflectIncomingProjectile(this, target, p, contact, at))
                        {
                            reflectedByAbility = true;
                            break;
                        }
                    }
                }
                if (reflectedByAbility || p.PendingEnd != null) break;
                // Lag-compensated projectile hits (SeenPosition) can contact an active clashing dash that missed live ResolveAttackClashes; enforce LVL clash rules before unit damage/stun.
                if (p.Params.CollideWithAttacks && p.Params.Level >= 0
                    && target.Dash is DashState td && (td.Params.Level > 0 || td.Params.ClashesAtZeroLevel)
                    && td.PendingEnd == null && target.IsAlive && !IsEffectivelyStunned(target) && !target.IsHiddenFromMap
                    && !deflectedDashUnitIds.Contains(target.Id)
                    && !td.clashedAttackIds.Contains(p.Clock.Id))
                {
                    int projLvl = EffectiveProjectileLevel(p, attacker, target);
                    int dashLvl = BoostLevelAgainst(target, attacker, td.Params.Level, td.Params.LevelClampDelta, minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
                    DescribeProjectileAttack(p, out var meetAttacker, out int meetAbility, out var meetCast);
                    if (dashLvl >= projLvl && !EvadesClash(target, dashLvl, meetAttacker, meetAbility, meetCast, p.Clock.Id, projLvl))
                    {
                        float hitT = p.TargetUnitId >= 0 ? 1f : HitProgress(at, p.From, delta, lengthSq);
                        if (DashDeflectProjectile(target, p, hitT, dashLvl, projLvl))
                        {
                            FlushClashOutcomes();
                            break;
                        }
                        bool equal = dashLvl == projLvl;
                        bool silent = !equal && NotifyProjectileLostClash(p, null, target, hitT);
                        p.PendingEnd = ProjectileEnd.Collide;
                        p.Position = contact;
                        if (!silent) EmitEvent(p.SourceId, equal ? SimEventKind.AttackClash : SimEventKind.DefensePierced, position: p.Position);
                        if (equal)
                        {
                            if (!KeepsUnbreakableDash(target, lost: false, p.Clock.Id, opponentIsCombo: IsMovingAttackCombo(meetAttacker, meetAbility))) td.PendingEnd = DashEnd.Collide;
                            EmitEvent(target.Id, SimEventKind.AttackClash);
                        }
                        QueueClashOutcome(target, td.AbilityIndex, td.Cast, equal ? ClashOutcome.Tied : ClashOutcome.Won, meetAttacker, meetAbility, meetCast, viaDefense: false);
                        FlushClashOutcomes();
                        break;
                    }
                }
                Ability srcAb = p.SourceItem == ItemId.None && source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count
                    ? source.abilities[p.AbilityIndex]
                    : null;
                if (target.SharesOwnerHealth && srcAb != null && srcAb.IgnoresSharedCompanionHit(this, source))
                    continue;

                p.hitTimes[target.Id] = p.Elapsed;
                if (GetSharedHealthPartner(target) is Unit sharedPartner)
                    p.hitTimes[sharedPartner.Id] = p.Elapsed;
                DescribeProjectileAttack(p, out var projAttacker, out int projAbility, out var projCast);
                var result = ResolveDefenseInternal(target, p.Params.Level, p.Direction, contact, canParry: true, isProjectile: true, out var normal, out var resolvedDefense, at, projAttacker, zeroLevelBlocked: p.Params.CollideWithAttacks, isUnitTargeted: p.TargetUnitId >= 0, isItemAttack: p.SourceItem != ItemId.None, ignoreMatchupLevelBonus: p.Params.LevelLocked, allowDegradedZero: false);
                ReportDefenseClash(target, resolvedDefense, result, projAttacker, projAbility, projCast);
                if (p.PendingEnd != null) break;
                if (result == DefenseResult.Parried || result == DefenseResult.Blocked)
                {
                    float blockedDmg = p.SourceItem != ItemId.None
                        ? EstimateItemProjectileHitDamage(source, p, target)
                        : srcAb?.EstimateProjectileHitDamage(this, source, p, target) ?? 0f;
                    NotifyDefenseBlockedDamage(target, resolvedDefense, blockedDmg, result == DefenseResult.Parried, srcAb, EffectiveProjectileAttacker(p, source),
                        isProjectile: true, isDash: false, attackLevel: p.Params.Level, attackerAbilityOwner: source);
                }
                if (result == DefenseResult.Parried)
                {
                    p.Position = contact;
                    Unit redirectTarget = null;
                    if (resolvedDefense != null && resolvedDefense.SourceAbility >= 0
                        && resolvedDefense.SourceAbility < target.abilities.Count
                        && target.abilities[resolvedDefense.SourceAbility] is IParryRedirectAbility redirector)
                        redirector.TryChooseParryRedirectTarget(this, target, EffectiveProjectileAttacker(p, source), contact, out redirectTarget);
                    if (ParryProjectile(p, target.Team, normal, target, redirectTarget))
                    {
                        if (resolvedDefense != null && resolvedDefense.SourceAbility >= 0
                            && resolvedDefense.SourceAbility < target.abilities.Count
                            && target.abilities[resolvedDefense.SourceAbility] is IParryProjectileHook projHook)
                            projHook.OnDefenseParriedProjectile(this, target, p);
                        break;
                    }
                    result = DefenseResult.Blocked;
                }
                if (result == DefenseResult.Blocked)
                {
                    p.Position = contact;
                    p.PendingEnd = ProjectileEnd.Blocked;
                    break;
                }
                p.HitEnemy = true;
                bool prevProjDmg = activeDamageIsProjectile;
                var prevProjTravel = activeDamageTravelDir;
                activeDamageIsProjectile = true;
                activeDamageTravelDir = p.Direction;
                var prevHit = PushActiveHit(HitVia.Projectile, projAttacker?.Id ?? -1, projAbility, p.Params.Level, projCast, p.Params.LevelLocked);
                try
                {
                    if (p.SourceItem != ItemId.None)
                        OnItemProjectileHit(source, p, target);
                    else if (srcAb != null)
                    {
                        using (BeginAbilityDamageScope(source, p.AbilityIndex))
                            srcAb.OnProjectileHit(this, source, p, target);
                    }
                }
                finally
                {
                    activeDamageIsProjectile = prevProjDmg;
                    activeDamageTravelDir = prevProjTravel;
                    activeHit = prevHit;
                }
                if (p.MapPropId >= 0)
                    NotifyMapPropUnitImpact(p.MapPropId, target, p.Position, p.Direction);
                if (p.PendingEnd != null || !p.IsActiveInList) break;
                if (p.Params.DestroyOnHit)
                {
                    p.PendingEnd = ProjectileEnd.Hit;
                    break;
                }
            }
        }

        static bool CanRehit(Projectile p, int unitId) =>
            !p.hitTimes.TryGetValue(unitId, out float last)
            || (p.Params.RehitDelay >= 0f && p.Elapsed - last >= p.Params.RehitDelay - Epsilon);

        // Lua IsInsideStepEllipse: ellipse with axes ForwardRadius (along flight) and Radius (sideways), plus hull.
        static bool IsInsideProjectileEllipse(Projectile p, Vector2 target, float targetHullRadius = HullRadius)
        {
            float length = Vector2.Distance(p.From, p.Position);
            var offset = target - p.From;
            float along = Vector2.Dot(offset, p.Direction);
            float perpSq = offset.LengthSquared() - along * along;
            return TryStepEllipseEntry(p.Params.Radius, p.Params.ForwardRadius, along, perpSq, length, out _, targetHullRadius);
        }

        void NotifyProjectileFinish(Projectile p, ProjectileEnd reason)
        {
            var source = GetUnit(p.SourceId);
            if (p.SourceItem != ItemId.None)
                OnItemProjectileFinish(source, p, reason);
            else if (source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count)
                using (Acting(source, p.AbilityIndex)) source.abilities[p.AbilityIndex].OnProjectileFinish(this, source, p, reason);
        }
    }
}
