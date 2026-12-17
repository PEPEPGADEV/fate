using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Category of an interactive launchable street prop baked into a map or tossed by an ability.</summary>
    public enum MapPropKind : byte
    {
        Car = 0,
        VendingMachine = 1,
        StreetLamp = 2,
        Tree = 3,
        Bench = 4,
        TrashBin = 5,
        Tire = 6,
        Crate = 7,
        Hydrant = 8,
        Cone = 9,
        Manhole = 10,
    }

    /// <summary>Runtime motion/lifecycle state of a moved, flying, or airborne interactive prop.</summary>
    public enum DynamicPropState : byte
    {
        /// <summary>Moved/landed prop resting permanently on the ground (can be batted again).</summary>
        Resting = 0,
        /// <summary>Currently flying as a live <see cref="Projectile"/>.</summary>
        InFlight = 1,
        /// <summary>Tossed into the air; hangs briefly as a combat-level shield before landing.</summary>
        Airborne = 2,
        /// <summary>Shattered after colliding with an enemy hero (hidden until round reset).</summary>
        Broken = 3,
    }

    /// <summary>Immutable map-space definition of an interactive street prop (game units, 100 = 1 m).</summary>
    public readonly struct MapPropDef
    {
        public readonly ushort Id;
        public readonly MapPropKind Kind;
        public readonly Vector2 Position;
        public readonly float GroundZ;
        public readonly float YawRad;
        public readonly float Radius;
        public readonly float HalfLength;
        public readonly float HalfWidth;
        public readonly float Height;

        public MapPropDef(
            ushort id,
            MapPropKind kind,
            Vector2 position,
            float groundZ,
            float yawRad,
            float radius,
            float halfLength,
            float halfWidth,
            float height)
        {
            Id = id;
            Kind = kind;
            Position = position;
            GroundZ = groundZ;
            YawRad = yawRad;
            Radius = radius;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
            Height = height;
        }

        /// <summary>Conservative world-space half-extent covering both circular and oriented-box prop footprints.</summary>
        public float SpatialExtent => MathF.Max(Radius, MathF.Max(HalfLength, HalfWidth));

        /// <summary>Default standing height (game units) used when deserializing props from FNAV trailers.</summary>
        public static float DefaultHeight(MapPropKind kind) => kind switch
        {
            MapPropKind.Car => 135f,
            MapPropKind.VendingMachine => 185f,
            MapPropKind.StreetLamp => 390f,
            MapPropKind.Tree => 520f,
            MapPropKind.Bench => 78f,
            MapPropKind.TrashBin => 92f,
            MapPropKind.Tire => 34f,
            MapPropKind.Crate => 78f,
            MapPropKind.Hydrant => 86f,
            MapPropKind.Cone => 72f,
            MapPropKind.Manhole => 14f,
            _ => 85f,
        };

        /// <summary>True for non-blocking procedural street clutter props spawned only when a prop-batting hero is in the match.</summary>
        public static bool IsProceduralClutterKind(MapPropKind kind) =>
            kind == MapPropKind.TrashBin || kind == MapPropKind.Tire
            || kind == MapPropKind.Crate || kind == MapPropKind.Hydrant
            || kind == MapPropKind.Cone;

        /// <summary>True for metallic or electric street props capable of conducting high-voltage discharges.</summary>
        public static bool IsConductiveKind(MapPropKind kind) =>
            kind == MapPropKind.StreetLamp || kind == MapPropKind.VendingMachine
            || kind == MapPropKind.Car || kind == MapPropKind.TrashBin
            || kind == MapPropKind.Hydrant || kind == MapPropKind.Manhole;

        /// <summary>True for movable small-to-car-sized street props that a cable hook can latch and pull.</summary>
        public static bool IsPullableKind(MapPropKind kind) =>
            kind == MapPropKind.Car || kind == MapPropKind.VendingMachine
            || kind == MapPropKind.Bench || kind == MapPropKind.TrashBin
            || kind == MapPropKind.Tire || kind == MapPropKind.Crate
            || kind == MapPropKind.Hydrant || kind == MapPropKind.Cone;

        /// <summary>True for heavy pullable street props (cars, vending machines, benches) that deal stronger collision impact.</summary>
        public static bool IsHeavyPullableKind(MapPropKind kind) =>
            kind == MapPropKind.Car || kind == MapPropKind.VendingMachine || kind == MapPropKind.Bench;

        /// <summary>Default batting/collision radius (game units) for temporary or clutter props.</summary>
        public static float DefaultRadius(MapPropKind kind) => kind switch
        {
            MapPropKind.Car => 115f,
            MapPropKind.VendingMachine => 70f,
            MapPropKind.StreetLamp => 48f,
            MapPropKind.Tree => 74f,
            MapPropKind.Bench => 68f,
            MapPropKind.TrashBin => 54f,
            MapPropKind.Tire => 54f,
            MapPropKind.Crate => 56f,
            MapPropKind.Hydrant => 50f,
            MapPropKind.Cone => 48f,
            MapPropKind.Manhole => 60f,
            _ => 54f,
        };
    }

    /// <summary>Behavioral and visual flags on a live <see cref="DynamicMapProp"/>.</summary>
    [Flags]
    public enum DynamicPropFlags : byte
    {
        None = 0,
        /// <summary>Stands vertically upright at its resting position instead of tipped sideways on the ground.</summary>
        Upright = 1 << 0,
        /// <summary>Uses winter snow-covered visual variants (e.g. spawned inside Master Len's snowstorm arena).</summary>
        SnowThemed = 1 << 1,
    }

    /// <summary>
    /// Live runtime state of an interactive prop that has been moved/landed, is currently in flight,
    /// or was popped airborne into a temporary shield/batting target.
    /// Static map props have <see cref="Id"/> in <c>0..MapNavGrid.MaxProps-1</c>; temporary spawned props
    /// have <see cref="Id"/> &gt;= <see cref="TempIdBase"/>.
    /// </summary>
    public sealed class DynamicMapProp
    {
        public const int TempIdBase = 1000;

        public int Id;
        public MapPropKind Kind;
        public DynamicPropState State;
        public DynamicPropFlags Flags;
        public Vector2 Position;
        public float YawRad;
        public float Radius;
        public float AirElapsed;
        public float AirDuration;
        public float PeakHeight;
        public byte ShieldLevel;
        public int OwnerId = -1;
        public int Team = -1;

        public bool IsTemporary => Id >= TempIdBase;
        public bool IsUpright => (Flags & DynamicPropFlags.Upright) != 0;
        public bool IsSnowThemed => (Flags & DynamicPropFlags.SnowThemed) != 0;

        public float CurrentHeight => State == DynamicPropState.Airborne
            ? (AirDuration > 1e-4f
                ? ComputeFloatArcHeight(AirElapsed / AirDuration, PeakHeight)
                : MathF.Max(0f, PeakHeight))
            : 0f;

        /// <summary>
        /// Asymmetric pop-up + floaty apex hang + slow descent curve for t in [0..1]:
        /// zips quickly up in the first 24%, hangs near peak through 58%, and glides down softly to ground.
        /// </summary>
        public static float ComputeFloatArcHeight(float t, float peakHeight)
        {
            if (peakHeight <= 0f) return 0f;
            float u = Math.Clamp(t, 0f, 1f);
            if (u <= 0.24f)
            {
                float a = u / 0.24f;
                float inv = 1f - a;
                return peakHeight * (1f - inv * inv * inv);
            }
            if (u <= 0.58f)
            {
                float b = (u - 0.24f) / 0.34f;
                return peakHeight * (1f - 0.08f * b * b);
            }
            float c = (u - 0.58f) / 0.42f;
            return peakHeight * 0.92f * MathF.Max(0f, 1f - MathF.Pow(c, 1.75f));
        }
    }
}
