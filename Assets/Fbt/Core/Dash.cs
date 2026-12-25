using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public enum DashTerrainMode : byte
    {
        Stop = 0,
        Slide = 1,
        PassThrough = 2,
        PassThroughAndSettle = 3,
    }

    /// <summary>How a dash may hit, from Lua DashManager:Create params. Plain data.</summary>
    public struct DashParams
    {
        /// <summary>Simulated seconds on the dasher's clock before it ends ("duration"); Lua's default is 1.</summary>
        public float Duration;
        /// <summary>Unit hit reach sideways ("radius").</summary>
        public float HitRadius;
        /// <summary>Hit reach ahead ("hit_forward_radius"); negative = none, the reach is HitRadius all round.</summary>
        public float ForwardRadius;
        /// <summary>Ignore units behind the step's start ("hit_front_only").</summary>
        public bool FrontOnly;
        /// <summary>Body size against other attacks ("collision_radius").</summary>
        public float CollisionRadius;
        /// <summary>Combat LVL against defenses and other attacks; 0 ignores both.</summary>
        public int Level;
        /// <summary>Difference between unclamped combat level and clamped <see cref="Level"/> (prevents double-clamping with matchup bonuses like Prey).</summary>
        public sbyte LevelClampDelta;
        /// <summary>When true, a LVL 0 dash still participates in attack clashes and is blocked by defenses.</summary>
        public bool ClashesAtZeroLevel;
        /// <summary>The first hit ends the dash at the contact point ("stop_on_hit").</summary>
        public bool StopOnHit;
        public bool NoUnitHits, KeepFacing;
        public bool HitPerPathSegment;
        public float AccelerationDuration, AccelerationStart;
        public DashTerrainMode TerrainMode;

        public static DashParams Default(float hitRadius) => new DashParams
        {
            Duration = 1f, HitRadius = hitRadius, ForwardRadius = -1f, CollisionRadius = hitRadius, Level = 1,
        };
    }

    /// <summary>Why a dash ended (Lua DashManager on_finish reasons).</summary>
    public enum DashEnd : byte { Completed, Duration, Hit, Blocked, Collide, Stunned, Interrupted, Parried }

    // An active dash: plain data so it survives a snapshot and replays the same way.
    public sealed class DashState
    {
        internal readonly List<int> hitIds = new List<int>();

        internal DashState(Vector2 destination, float speed, int abilityIndex, DashParams p)
        {
            Destination = destination;
            Speed = speed;
            AbilityIndex = abilityIndex;
            Params = p;
        }

        internal void ResetForLaunch(Vector2 destination, float speed, int abilityIndex, DashParams p)
        {
            ResetFromSnapshot(destination, speed, abilityIndex, p, elapsed: 0f, hitSegment: -1);
            Waypoints = null;
        }

        internal void ResetFromSnapshot(Vector2 destination, float speed, int abilityIndex, DashParams p, float elapsed, int hitSegment)
        {
            Destination = destination;
            Speed = speed;
            AbilityIndex = abilityIndex;
            Params = p;
            Elapsed = elapsed;
            HitSegmentIndex = hitSegment;
            Parried = false;
            DealtSkillDamage = false;
            IgnoreId = -1;
            TargetUnitId = -1;
            TargetStopDistance = 0f;
            TargetBehind = false;
            MaxTrackDistance = 0f;
            From = default;
            Moved = Arrived = HitTerrain = false;
            PendingEnd = null;
            hitIds.Clear();
            WaypointIndex = 0;
            RouteEndFacing = default;
            Segments?.Clear();
            StartZone = MapNavGrid.ZoneOutside;
            StartComponent = 0;
            Cast = CastRef.None;
            ClashDamageScale = 1f;
            clashedAttackIds.Clear();
        }

        public Vector2 Destination { get; internal set; }
        /// <summary>Distance per simulated second, on the unit's clock.</summary>
        public float Speed { get; internal set; }
        /// <summary>Index of the ability that receives hits, or -1.</summary>
        public int AbilityIndex { get; private set; }
        public DashParams Params { get; private set; }
        public float HitRadius => Params.HitRadius;

        internal void RefreshLinear(Vector2 newDestination, float minTotalDuration, bool clearArrived = true)
        {
            if (Simulation.IsFinite(newDestination))
                Destination = newDestination;
            if (float.IsFinite(minTotalDuration) && minTotalDuration > Params.Duration)
            {
                var p = Params;
                p.Duration = minTotalDuration;
                Params = p;
            }
            if (clearArrived)
                Arrived = false;
        }

        internal void UpgradeLevel(int level, sbyte clampDelta)
        {
            if (level <= Params.Level) return;
            var p = Params;
            p.Level = System.Math.Clamp(level, 0, 6);
            p.LevelClampDelta = clampDelta;
            Params = p;
        }
        /// <summary>Simulated seconds since the start, on the dasher's clock.</summary>
        public float Elapsed { get; internal set; }
        // A slow belongs to this dash, not the whole hero.
        public AttackClock Clock { get; internal set; }
        /// <summary>A defense deflected it (Lua DashManager:Parry): it now hits both teams except IgnoreId.</summary>
        public bool Parried { get; internal set; }
        /// <summary>True once this dash has successfully dealt skill damage to at least one enemy.</summary>
        internal bool DealtSkillDamage { get; set; }
        public int IgnoreId { get; internal set; } = -1;
        public int TargetUnitId { get; internal set; } = -1;
        public float TargetStopDistance { get; internal set; }
        public bool TargetBehind { get; internal set; }
        public float MaxTrackDistance { get; internal set; }
        public byte StartZone { get; internal set; }
        public ushort StartComponent { get; internal set; }
        public IReadOnlyList<int> HitIds => hitIds;
        /// <summary>The cast that started this dash; every dash of one cast shares it (<see cref="Simulation.CurrentCast(Unit, int)"/>).</summary>
        public CastRef Cast { get; internal set; } = CastRef.None;
        /// <summary>
        /// Damage scale after a lost clash of an <see cref="IUnbreakableAttack"/> dash (1 = none). The owning ability
        /// multiplies its own hit damage by it; the engine never applies it.
        /// </summary>
        public float ClashDamageScale { get; internal set; } = 1f;
        // Attack clock ids this unbreakable dash already resolved a clash against: the pair never clashes twice.
        internal readonly List<int> clashedAttackIds = new List<int>();

        // Within one Step only (not snapshot state): where this tick's move started, whether it moved,
        // reached the destination, and an end decided by a clash.
        internal Vector2 From;
        internal bool Moved, Arrived, HitTerrain;
        internal DashEnd? PendingEnd;

        // Only routed dashes allocate waypoints and per-tick segments.
        public bool IsRouted => Waypoints != null;
        internal Vector2[] Waypoints;
        internal Vector2 RouteEndFacing;
        internal int WaypointIndex;
        internal List<DashSegment> Segments;
        internal int HitSegmentIndex = -1;
    }

    // Start and end are fractions of the current simulation tick.
    internal readonly struct DashSegment
    {
        internal readonly Vector2 From, To;
        internal readonly float Start, End;
        internal readonly int Index;

        internal DashSegment(Vector2 from, Vector2 to, float start, float end, int index)
        {
            From = from; To = to; Start = start; End = end; Index = index;
        }

        internal Vector2 At(float t) => End > Start ? Vector2.Lerp(From, To, (t - Start) / (End - Start)) : To;
    }

    /// <summary>
    /// A straight push from Start to End over Duration seconds of the clock owner's time (the caster's,
    /// as Lua ScaledModifier time_owner), linear (modifier_scaled_knockback, no lift here).
    /// </summary>
    public sealed class KnockbackState
    {
        internal KnockbackState(Vector2 start, Vector2 end, float duration, int clockOwnerId, float elapsed = 0f, float height = 0f,
            int sourceAbilityIndex = -1, bool passThroughTerrain = false, byte startZone = 0, ushort startComponent = 0,
            bool sweepEnemies = false, bool suppressImpactCallback = false, float startHeight = 0f)
        {
            Start = start;
            End = end;
            Duration = duration;
            ClockOwnerId = clockOwnerId;
            Elapsed = elapsed;
            Height = height;
            StartHeight = startHeight;
            SourceAbilityIndex = sourceAbilityIndex;
            PassThroughTerrain = passThroughTerrain;
            StartZone = startZone;
            StartComponent = startComponent;
            SweepEnemies = sweepEnemies;
            SuppressImpactCallback = suppressImpactCallback;
        }

        internal void Reset(Vector2 start, Vector2 end, float duration, int clockOwnerId, float elapsed = 0f, float height = 0f,
            int sourceAbilityIndex = -1, bool passThroughTerrain = false, byte startZone = 0, ushort startComponent = 0,
            bool sweepEnemies = false, bool suppressImpactCallback = false, float startHeight = 0f)
        {
            Start = start;
            End = end;
            Duration = duration;
            ClockOwnerId = clockOwnerId;
            Elapsed = elapsed;
            Height = height;
            StartHeight = startHeight;
            SourceAbilityIndex = sourceAbilityIndex;
            PassThroughTerrain = passThroughTerrain;
            StartZone = startZone;
            StartComponent = startComponent;
            SweepEnemies = sweepEnemies;
            SuppressImpactCallback = suppressImpactCallback;
        }

        public Vector2 Start { get; internal set; }
        public Vector2 End { get; internal set; }
        public float Duration { get; internal set; }
        public int ClockOwnerId { get; internal set; }
        public float Elapsed { get; internal set; }
        public float Height { get; internal set; }
        public float StartHeight { get; internal set; }
        public int SourceAbilityIndex { get; internal set; }
        public bool PassThroughTerrain { get; internal set; }
        public byte StartZone { get; internal set; }
        public ushort StartComponent { get; internal set; }
        public bool SweepEnemies { get; internal set; }
        public bool SuppressImpactCallback { get; internal set; }

        public float CurrentHeight
        {
            get
            {
                if ((Height <= 0f && StartHeight <= 0f) || Duration <= 0f) return 0f;
                float u = System.Math.Clamp(Elapsed / Duration, 0f, 1f);
                return StartHeight * (1f - u) + Height * 4f * u * (1f - u);
            }
        }
    }

    /// <summary>Instant dash toward the target point, capped at Range; damages each enemy it passes once.</summary>
    public sealed class LinearDash : Ability
    {
        public float Speed { get; set; } = 1200f;
        public float Range { get; set; } = 600f;
        public float HitRadius { get; set; } = 120f;
        public float Damage { get; set; } = 100f;

        public override bool AimOnHudClick => true;
        public override float RangeHint => Range;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!Simulation.TryDirection(caster.Position, target.Point, out var dir, out double dist)) return;
            var destination = dist > Range ? caster.Position + dir * Range : target.Point;
            sim.StartDash(caster, this, destination, Speed, DashParams.Default(HitRadius));
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, Damage, magical: false);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
            sim.ApplyDamage(caster, target, Damage);
    }
}
