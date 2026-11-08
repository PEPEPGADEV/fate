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
        }

        readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();

        public void Clear() => tracks.Clear();

        /// <summary>Call after each client tick.</summary>
        public void OnTick(Simulation world)
        {
            foreach (var u in world.Units)
            {
                if (!tracks.TryGetValue(u.Id, out var t))
                {
                    tracks[u.Id] = new Track { Previous = u.Position, Current = u.Position };
                    continue;
                }
                t.Previous = t.Current;
                t.Current = u.Position;
            }
        }

        /// <summary>Call after each snapshot replay: positions may differ from the prediction.</summary>
        public void OnCorrected(Simulation world)
        {
            foreach (var u in world.Units)
            {
                if (!tracks.TryGetValue(u.Id, out var t)) continue;
                var delta = u.Position - t.Current;
                if (delta == Vector2.Zero) continue;

                if ((t.Offset - delta).Length() > SnapDistance)
                {
                    t.Offset = Vector2.Zero;
                    t.Previous = t.Current = u.Position;
                    continue;
                }
                // Move the blend path to the corrected place and cancel it with the offset: no visible jump now.
                t.Previous += delta;
                t.Current += delta;
                t.Offset -= delta;
            }
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Decay(double deltaSeconds)
        {
            float k = (float)Math.Exp(-deltaSeconds / TimeConstant);
            foreach (var t in tracks.Values) t.Offset *= k;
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
    }
}
