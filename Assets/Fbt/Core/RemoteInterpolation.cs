using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Client-only, one per connection (ClientPrediction.Remote). Other units are drawn slightly in the past,
    // blended between server ticks, so they move smoothly whatever the ping. The delay adapts to how unevenly
    // snapshots arrive: about one tick on a clean link, more when packets bunch up. RenderTick goes to the
    // server with each input: hits are tested where this client drew their targets.
    public sealed class RemoteInterpolation
    {
        // Need at least one snapshot interval to always have a newer sample to blend toward.
        public const double MinDelayTicks = SnapshotChunks.TicksPerSnapshot;
        public const double MaxDelayTicks = 0.25 * Simulation.TickRate;
        const double MarginTicks = 0.01 * Simulation.TickRate;
        // ~3 s of snapshots at actual snapshot cadence (30 Hz).
        const int Window = 3 * (Simulation.TickRate / SnapshotChunks.TicksPerSnapshot);
        // Shrink slowly so one quiet second does not undo the buffer a spike needed.
        const double ShrinkRate = 0.02;
        // Render clock drifts toward its target by at most this fraction of normal speed.
        const double MaxRateCorrection = 0.1;
        const double SnapTicks = Simulation.TickRate / 3.0;
        // Distance/height jump beyond a fast 2-tick dash (10000 u/s * 2/60 s = 333 u) snaps instead of gliding.
        const float TeleportDistanceSq = 600f * 600f;
        const float TeleportHeightDelta = 600f;
        // One second of samples, well past MaxDelayTicks.
        const int HistoryLength = Simulation.TickRate / SnapshotChunks.TicksPerSnapshot + 4;

        readonly struct SamplePoint
        {
            public readonly long Tick;
            public readonly Vector2 Position;
            public readonly float Height;
            public readonly bool Teleported;

            public SamplePoint(long tick, Vector2 position, float height, bool teleported)
            {
                Tick = tick;
                Position = position;
                Height = height;
                Teleported = teleported;
            }
        }

        readonly Dictionary<int, List<SamplePoint>> history = new Dictionary<int, List<SamplePoint>>();
        readonly Dictionary<int, (long blinkTick, long teleportTick, int comboBlink)> lastBlinks =
            new Dictionary<int, (long, long, int)>();
        // Server states as received, oldest first; World is read from the newest one at or before RenderTick.
        readonly List<(long tick, byte[] state)> states = new List<(long, byte[])>();
        // Arrival time minus the tick's nominal time; its spread is the jitter.
        readonly Queue<double> lateness = new Queue<double>();
        readonly ByteArrayReadStream readStream = new ByteArrayReadStream();
        readonly BinaryReader readReader;
        double minLateness;
        double lastNow = double.NaN;
        double lastRecordNow = double.NaN;
        long latestTick = -1;
        long worldTick = -1;

        public RemoteInterpolation()
        {
            readReader = new BinaryReader(readStream, System.Text.Encoding.UTF8, leaveOpen: true);
        }

        public double DelayTicks { get; private set; } = MinDelayTicks + 1;
        public double RenderTick { get; private set; } = double.NaN;

        /// <summary>
        /// The server state at the render tick (the newest received at or before it): other units are drawn
        /// from it whole (cast events, dash, facing, projectiles), on the same timeline as their positions.
        /// Never stepped; empty until the render tick reaches the first snapshot.
        /// </summary>
        public Simulation World { get; } = new Simulation(isAuthority: false);

        /// <summary>Ticks RenderTick is past World.Tick (up to a snapshot interval), for drawing motion between snapshots.</summary>
        public float TicksPastWorld =>
            double.IsNaN(RenderTick) ? 0f : (float)Clamp(RenderTick - World.Tick, 0, SnapshotChunks.TicksPerSnapshot);

        /// <param name="world">The server state as received, before any local prediction.</param>
        /// <param name="now">Local time in seconds when the snapshot arrived.</param>
        /// <param name="rawState">Optional raw snapshot bytes to avoid re-serializing <paramref name="world"/>.</param>
        public void Record(Simulation world, int ownUnitId, double now, byte[] rawState = null)
        {
            if (world.Tick <= latestTick) return;
            RecordCore(world, ownUnitId, now, rawState);
        }

        /// <summary>Clears jitter-buffer timing across a match pause so unpausing never spikes DelayTicks or RenderTick.</summary>
        public void NotifyPaused()
        {
            lateness.Clear();
            lastRecordNow = double.NaN;
            lastNow = double.NaN;
        }

        /// <summary>Resets remote timelines on a local training hero switch, including same-tick switches.</summary>
        internal void ResetForControlSwitch(Simulation world, int ownUnitId, double now, byte[] rawState)
        {
            history.Clear();
            lastBlinks.Clear();
            states.Clear();
            NotifyPaused();
            DelayTicks = MinDelayTicks + 1;
            latestTick = -1;
            worldTick = -1;
            RecordCore(world, ownUnitId, now, rawState);
            RenderTick = Math.Max(0.0, world.Tick - DelayTicks);
            var initial = states[states.Count - 1];
            LoadState(initial.tick, initial.state);
        }

        void RecordCore(Simulation world, int ownUnitId, double now, byte[] rawState)
        {
            latestTick = world.Tick;
            var worldUnits = world.Units;
            for (int uIdx = 0; uIdx < worldUnits.Count; uIdx++)
            {
                var u = worldUnits[uIdx];
                if (u.Id == ownUnitId) continue;
                if (!history.TryGetValue(u.Id, out var samples))
                    history[u.Id] = samples = new List<SamplePoint>(HistoryLength + 1);
                float height = world.UnitHeight(u);
                int comboBlink = u.VisualSnapCount;
                bool teleported = false;
                if (samples.Count > 0)
                {
                    var prev = samples[samples.Count - 1];
                    lastBlinks.TryGetValue(u.Id, out var prevBlinks);
                    teleported = u.LastBlinkTick > prevBlinks.blinkTick
                        || u.LastTeleportTick > prevBlinks.teleportTick
                        || comboBlink > prevBlinks.comboBlink
                        || Vector2.DistanceSquared(prev.Position, u.Position) > TeleportDistanceSq
                        || MathF.Abs(height - prev.Height) > TeleportHeightDelta;
                }
                lastBlinks[u.Id] = (u.LastBlinkTick, u.LastTeleportTick, comboBlink);
                samples.Add(new SamplePoint(world.Tick, u.Position, height, teleported));
                if (samples.Count > HistoryLength) samples.RemoveAt(0);
            }

            byte[] stateBytes = rawState;
            if (stateBytes == null)
            {
                var stream = new MemoryStream();
                using (var w = new BinaryWriter(stream)) world.WriteState(w);
                stateBytes = stream.ToArray();
            }
            states.Add((world.Tick, stateBytes));
            if (states.Count > HistoryLength) states.RemoveAt(0);
            // Hydrate Remote.World immediately on the first snapshot so reconnecting players and spectators
            // joining a paused match (where Advance is skipped) still see all units.
            if (worldTick < 0 && world.Paused) LoadState(world.Tick, stateBytes);

            // Reset jitter window after an OS/alt-tab pause so a single freeze does not pin DelayTicks for seconds.
            if (!double.IsNaN(lastRecordNow) && now - lastRecordNow > 0.5) lateness.Clear();
            lastRecordNow = now;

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
            double prevRenderTick = RenderTick;
            double elapsed = double.IsNaN(lastNow) ? 0.0 : Math.Max(0.0, now - lastNow);
            lastNow = now;

            if (lateness.Count == 0)
            {
                // Waiting for the first post-pause snapshot to anchor wall-clock minLateness:
                // glide through any remaining pre-pause buffer up to latestTick without snapping.
                if (double.IsNaN(RenderTick)) RenderTick = Math.Max(0.0, latestTick - DelayTicks);
                else RenderTick = Math.Min(latestTick, RenderTick + elapsed * Simulation.TickRate);
            }
            else
            {
                double target = Math.Min((now - minLateness) / Simulation.TickDt - DelayTicks, latestTick);
                double error = target - RenderTick;
                if (double.IsNaN(RenderTick) || error > SnapTicks) RenderTick = target;
                else if (error < -SnapTicks)
                {
                    // Never rewind RenderTick backward into already-rendered history; hold until server catches up.
                    RenderTick = Math.Min(RenderTick, latestTick);
                }
                else
                {
                    double correction = Clamp(error * 0.1, -MaxRateCorrection, MaxRateCorrection);
                    RenderTick = Math.Min(latestTick, RenderTick + elapsed * Simulation.TickRate * (1 + correction));
                }
            }
            if (!double.IsNaN(prevRenderTick) && RenderTick < prevRenderTick)
                RenderTick = prevRenderTick;
            UpdateWorld();
        }

        // Only forward: an older state can have fewer units (ReadState refuses), and events already shown stay shown.
        void UpdateWorld()
        {
            for (int i = states.Count - 1; i >= 0; i--)
            {
                var (tick, state) = states[i];
                if (tick > RenderTick) continue;
                if (tick > worldTick) LoadState(tick, state);
                return;
            }
        }

        void LoadState(long tick, byte[] state)
        {
            readStream.Reset(state, 0, state.Length);
            try
            {
                World.ReadState(readReader);
            }
            finally
            {
                readStream.ClearReference();
            }
            worldTick = tick;
        }

        public bool TryGetPosition(int unitId, out Vector2 position) => Sample(unitId, RenderTick, out position, out _);

        public bool TryGetHeight(int unitId, out float height) => Sample(unitId, RenderTick, out _, out height);

        /// <summary>Samples recorded server positions at a specific tick so ClientPrediction can hydrate rewind history.</summary>
        internal bool SamplePositionAtTick(int unitId, long tick, out Vector2 position) =>
            Sample(unitId, tick, out position, out _);

        /// <summary>Fills a unit's circular rewind history buffer backwards from <paramref name="latestTick"/> in one lookup.</summary>
        internal void FillUnitHistory(int unitId, long latestTick, Vector2[] dst, int headSlot, Vector2 fallback)
        {
            int count = dst.Length;
            if (!history.TryGetValue(unitId, out var samples) || samples.Count == 0)
            {
                for (int k = 0; k < count; k++) dst[k] = fallback;
                return;
            }

            int lastIdx = samples.Count - 1;
            long firstTick = samples[0].Tick;
            long lastTick = samples[lastIdx].Tick;
            var firstPos = samples[0].Position;
            var lastPos = samples[lastIdx].Position;

            int i = lastIdx;
            int slot = headSlot;
            for (int back = 0; back < count; back++)
            {
                long t = latestTick - back;
                Vector2 pos;
                if (t <= firstTick)
                {
                    pos = firstPos;
                }
                else if (t >= lastTick)
                {
                    pos = lastPos;
                }
                else
                {
                    while (i > 1 && samples[i - 1].Tick >= t) i--;
                    var s0 = samples[i - 1];
                    var s1 = samples[i];
                    if (s1.Teleported)
                    {
                        pos = t >= s1.Tick ? s1.Position : s0.Position;
                    }
                    else
                    {
                        float alpha = (float)(((double)t - s0.Tick) / (s1.Tick - s0.Tick));
                        pos = Vector2.Lerp(s0.Position, s1.Position, alpha);
                    }
                }
                dst[slot] = pos;
                if (--slot < 0) slot = count - 1;
            }
        }

        bool Sample(int unitId, double sampleTick, out Vector2 position, out float height)
        {
            position = default;
            height = 0f;
            if (double.IsNaN(sampleTick) || !history.TryGetValue(unitId, out var samples) || samples.Count == 0)
                return false;

            int lastIdx = samples.Count - 1;
            // No extrapolation: past the newest sample the unit waits there.
            if (sampleTick <= samples[0].Tick) { position = samples[0].Position; height = samples[0].Height; }
            else if (sampleTick >= samples[lastIdx].Tick)
            {
                var last = samples[lastIdx];
                position = last.Position;
                height = last.Height;
            }
            else
            {
                int i;
                // Fast path: RenderTick and SyncHistoryFrom almost always query near the tail.
                if (samples[lastIdx - 1].Tick < sampleTick)
                {
                    i = lastIdx;
                }
                else
                {
                    int lo = 1;
                    int hi = lastIdx - 1;
                    while (lo < hi)
                    {
                        int mid = lo + ((hi - lo) >> 1);
                        if (samples[mid].Tick < sampleTick) lo = mid + 1;
                        else hi = mid;
                    }
                    i = lo;
                }
                var s0 = samples[i - 1];
                var s1 = samples[i];
                if (s1.Teleported)
                {
                    position = sampleTick >= s1.Tick ? s1.Position : s0.Position;
                    height = sampleTick >= s1.Tick ? s1.Height : s0.Height;
                }
                else
                {
                    float alpha = (float)((sampleTick - s0.Tick) / (s1.Tick - s0.Tick));
                    position = Vector2.Lerp(s0.Position, s1.Position, alpha);
                    height = s0.Height + (s1.Height - s0.Height) * alpha;
                }
            }
            return true;
        }

        static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));
    }
}
