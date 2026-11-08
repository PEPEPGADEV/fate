using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // Client-only. Other units are drawn slightly in the past, blended between server ticks,
    // so they move smoothly whatever the ping. The delay adapts to how unevenly snapshots
    // arrive: about one tick on a clean link, more when packets bunch up.
    public sealed class RemoteInterpolation
    {
        // Need at least one tick to always have a newer sample to blend toward.
        public const double MinDelayTicks = 1;
        public const double MaxDelayTicks = 0.25 * Simulation.TickRate;
        const double MarginTicks = 0.01 * Simulation.TickRate;
        // ~3 s of snapshots for the jitter estimate.
        const int Window = 3 * Simulation.TickRate;
        // Shrink slowly so one quiet second does not undo the buffer a spike needed.
        const double ShrinkRate = 0.02;
        // Render clock drifts toward its target by at most this fraction of normal speed.
        const double MaxRateCorrection = 0.1;
        const double SnapTicks = Simulation.TickRate / 3.0;
        // One second of samples, well past MaxDelayTicks.
        const int HistoryLength = Simulation.TickRate;

        readonly Dictionary<int, List<(long tick, Vector2 position)>> history =
            new Dictionary<int, List<(long, Vector2)>>();
        // Arrival time minus the tick's nominal time; its spread is the jitter.
        readonly Queue<double> lateness = new Queue<double>();
        double minLateness;
        double lastNow = double.NaN;
        long latestTick = -1;

        public double DelayTicks { get; private set; } = 2;
        public double RenderTick { get; private set; } = double.NaN;

        public void Clear()
        {
            history.Clear();
            lateness.Clear();
            latestTick = -1;
            lastNow = double.NaN;
            RenderTick = double.NaN;
            DelayTicks = 2;
        }

        /// <param name="world">The server state as received, before any local prediction.</param>
        /// <param name="now">Local time in seconds when the snapshot arrived.</param>
        public void Record(Simulation world, int ownUnitId, double now)
        {
            if (world.Tick <= latestTick) return;
            latestTick = world.Tick;
            foreach (var u in world.Units)
            {
                if (u.Id == ownUnitId) continue;
                if (!history.TryGetValue(u.Id, out var samples))
                    history[u.Id] = samples = new List<(long, Vector2)>();
                samples.Add((world.Tick, u.Position));
                if (samples.Count > HistoryLength) samples.RemoveAt(0);
            }

            lateness.Enqueue(now - world.Tick * (double)Simulation.TickDt);
            if (lateness.Count > Window) lateness.Dequeue();
            double min = double.MaxValue, max = double.MinValue;
            foreach (var l in lateness)
            {
                min = Math.Min(min, l);
                max = Math.Max(max, l);
            }
            minLateness = min;

            double target = Clamp((max - min) / Simulation.TickDt + MinDelayTicks + MarginTicks, MinDelayTicks, MaxDelayTicks);
            // Grow at once (a late packet would freeze others), shrink slowly.
            DelayTicks = target > DelayTicks ? target : DelayTicks + (target - DelayTicks) * ShrinkRate;
        }

        /// <param name="now">Local time in seconds, once per rendered frame.</param>
        public void Advance(double now)
        {
            if (latestTick < 0) return;
            double target = (now - minLateness) / Simulation.TickDt - DelayTicks;
            double elapsed = double.IsNaN(lastNow) ? 0 : now - lastNow;
            lastNow = now;

            double error = target - RenderTick;
            if (double.IsNaN(RenderTick) || Math.Abs(error) > SnapTicks)
            {
                RenderTick = target;
                return;
            }
            double correction = Clamp(error * 0.1, -MaxRateCorrection, MaxRateCorrection);
            RenderTick += elapsed * Simulation.TickRate * (1 + correction);
        }

        public bool TryGetPosition(int unitId, out Vector2 position)
        {
            position = default;
            if (double.IsNaN(RenderTick) || !history.TryGetValue(unitId, out var samples) || samples.Count == 0)
                return false;

            // No extrapolation: past the newest sample the unit waits there.
            if (RenderTick <= samples[0].tick) position = samples[0].position;
            else if (RenderTick >= samples[samples.Count - 1].tick) position = samples[samples.Count - 1].position;
            else
            {
                int i = 1;
                while (samples[i].tick < RenderTick) i++;
                var (t0, p0) = samples[i - 1];
                var (t1, p1) = samples[i];
                position = Vector2.Lerp(p0, p1, (float)((RenderTick - t0) / (t1 - t0)));
            }
            return true;
        }

        static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));
    }
}
