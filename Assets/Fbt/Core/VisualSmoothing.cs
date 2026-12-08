using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // Client-only, presentation math. Positions are sampled once per sim tick and blended in between.
    // When a snapshot moves a unit away from where it was predicted, the visual keeps its place
    // and the difference fades out over ~0.1 s instead of popping; a large jump snaps.
    public sealed class VisualSmoothing
    {
        /// <summary>Corrections larger than this (2 m) snap instead of sliding.</summary>
        public const float SnapDistance = 200f;
        // Offset shrinks by e every TimeConstant seconds: ~87% gone after 0.1 s.
        const double TimeConstant = 0.05;

        sealed class Track
        {
            public Vector2 Previous;
            public Vector2 Current;
            public Vector2 Offset;
            public float PreviousHeight;
            public float CurrentHeight;
            public float HeightOffset;
            public long LastBlinkTick;
            public long LastTeleportTick;
            public int LastComboBlink;
        }

        readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();

        public void Clear() => tracks.Clear();

        static bool SnapIfTeleported(Unit u, Track t, float height)
        {
            int comboBlink = u.VisualSnapCount;
            bool teleported = u.LastBlinkTick > t.LastBlinkTick
                || u.LastTeleportTick > t.LastTeleportTick
                || comboBlink > t.LastComboBlink;
            t.LastBlinkTick = u.LastBlinkTick;
            t.LastTeleportTick = u.LastTeleportTick;
            t.LastComboBlink = comboBlink;
            if (!teleported) return false;
            t.Offset = Vector2.Zero;
            t.Previous = t.Current = u.Position;
            t.HeightOffset = 0f;
            t.PreviousHeight = t.CurrentHeight = height;
            return true;
        }

        static bool ShouldTrackUnit(Simulation world, Unit u, int onlyUnitId)
        {
            if (onlyUnitId < 0) return true;
            if (u.Id == onlyUnitId) return true;
            var own = world.GetUnit(onlyUnitId);
            return own != null && (own.MasterUnitId == u.Id || u.OwnerUnitId == onlyUnitId);
        }

        /// <summary>Call after each client tick.</summary>
        public void OnTick(Simulation world, int onlyUnitId = -1)
        {
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!ShouldTrackUnit(world, u, onlyUnitId)) continue;
                float height = world.UnitHeight(u);
                if (!tracks.TryGetValue(u.Id, out var t))
                {
                    tracks[u.Id] = new Track
                    {
                        Previous = u.Position,
                        Current = u.Position,
                        PreviousHeight = height,
                        CurrentHeight = height,
                        LastBlinkTick = u.LastBlinkTick,
                        LastTeleportTick = u.LastTeleportTick,
                        LastComboBlink = u.VisualSnapCount,
                    };
                    continue;
                }
                if (SnapIfTeleported(u, t, height)) continue;
                t.Previous = t.Current;
                t.Current = u.Position;
                t.PreviousHeight = t.CurrentHeight;
                t.CurrentHeight = height;
            }
        }

        /// <summary>Call after each snapshot replay: positions may differ from the prediction.</summary>
        public void OnCorrected(Simulation world, int onlyUnitId = -1)
        {
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!ShouldTrackUnit(world, u, onlyUnitId) || !tracks.TryGetValue(u.Id, out var t)) continue;
                float height = world.UnitHeight(u);
                if (SnapIfTeleported(u, t, height)) continue;
                var delta = u.Position - t.Current;
                if (delta != Vector2.Zero)
                {
                    if ((t.Offset - delta).Length() > SnapDistance)
                    {
                        t.Offset = Vector2.Zero;
                        t.Previous = t.Current = u.Position;
                    }
                    else
                    {
                        // Move the blend path to the corrected place and cancel it with the offset: no visible jump now.
                        t.Previous += delta;
                        t.Current += delta;
                        t.Offset -= delta;
                    }
                }
                float deltaHeight = height - t.CurrentHeight;
                if (deltaHeight != 0f)
                {
                    if (Math.Abs(t.HeightOffset - deltaHeight) > SnapDistance)
                    {
                        t.HeightOffset = 0f;
                        t.PreviousHeight = t.CurrentHeight = height;
                    }
                    else
                    {
                        t.PreviousHeight += deltaHeight;
                        t.CurrentHeight += deltaHeight;
                        t.HeightOffset -= deltaHeight;
                    }
                }
            }
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Decay(double deltaSeconds)
        {
            float k = (float)Math.Exp(-deltaSeconds / TimeConstant);
            foreach (var t in tracks.Values)
            {
                t.Offset *= k;
                t.HeightOffset *= k;
            }
        }

        /// <param name="tickFraction">0..1, time since the last client tick.</param>
        public bool TryGetPosition(int unitId, float tickFraction, out Vector2 position)
        {
            if (!tracks.TryGetValue(unitId, out var t))
            {
                position = default;
                return false;
            }
            var path = Vector2.DistanceSquared(t.Previous, t.Current) > SnapDistance * SnapDistance
                ? t.Current
                : Vector2.Lerp(t.Previous, t.Current, tickFraction);
            position = path + t.Offset;
            return true;
        }

        public bool TryGetHeight(int unitId, float tickFraction, out float height)
        {
            if (!tracks.TryGetValue(unitId, out var t))
            {
                height = 0f;
                return false;
            }
            float path = Math.Abs(t.CurrentHeight - t.PreviousHeight) > SnapDistance
                ? t.CurrentHeight
                : t.PreviousHeight + (t.CurrentHeight - t.PreviousHeight) * tickFraction;
            height = Math.Max(0f, path + t.HeightOffset);
            return true;
        }
    }
}
