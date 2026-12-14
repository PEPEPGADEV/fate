using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Client-only, one per connection (ClientPrediction.Remote). Under the unified server timeline, ALL units
    // (including the local hero) and projectiles are drawn smoothly slightly in the past, blended between 60 Hz
    // server snapshots. The buffer delay adapts via a trimmed-percentile jitter window (P95 - P5 over 1.5 s) plus
    // an immediate underflow guard, so a single late UDP packet or frame hitch never pins delay high for seconds.
    public sealed class RemoteInterpolation
    {
        // Need at least one snapshot interval to always have a newer sample to blend toward.
        public const double MinDelayTicks = SnapshotChunks.TicksPerSnapshot;
        public const double MaxDelayTicks = 10.0;
        const double MarginTicks = 0.25;
        // 1.5 s of 60 Hz snapshots: long enough to measure real jitter, short enough to drop old spikes quickly.
        const int Window = 90;
        // Smooth exponential recovery (~0.45 s for 90% drop once the jitter window clears).
        const double ShrinkRate = 0.08;
        // Immediate safety bump if RenderTick actually starves against latestTick, decaying smoothly afterward.
        const double UnderflowBoostStep = 0.5;
        const double UnderflowDecayPerSec = 0.75;
        // Render clock drifts toward its target by at most this fraction of normal speed.
        const double MaxRateCorrection = 0.1;
        const double SnapTicks = Simulation.TickRate / 3.0;
        // Distance/height jump beyond a fast single-tick dash (scaled by tick delta up to 6 ticks) snaps instead of gliding.
        const float TeleportDistance = 600f;
        const float TeleportHeightDelta = 600f;
        // Consecutive elevated-lateness samples (~100 ms) required to confirm a sustained upward latency shift.
        const int ShiftConfirmSamples = 6;
        // One second of samples, well past MaxDelayTicks.
        const int HistoryLength = Simulation.TickRate / SnapshotChunks.TicksPerSnapshot + 4;

        readonly struct SamplePoint
        {
            public readonly long Tick;
            public readonly Vector2 Position;
            public readonly float Height;
            public readonly bool Teleported;
            public readonly bool Alive;

            public SamplePoint(long tick, Vector2 position, float height, bool teleported, bool alive)
            {
                Tick = tick;
                Position = position;
                Height = height;
                Teleported = teleported;
                Alive = alive;
            }
        }

        readonly struct ProjectileSamplePoint
        {
            public readonly long Tick;
            public readonly Vector2 Position;
            public readonly Vector2 StepEndPos;
            public readonly bool Teleported;
            public readonly bool PortalTeleported;

            public ProjectileSamplePoint(long tick, Vector2 position, Vector2 stepEndPos, bool teleported, bool portalTeleported)
            {
                Tick = tick;
                Position = position;
                StepEndPos = stepEndPos;
                Teleported = teleported;
                PortalTeleported = portalTeleported;
            }
        }

        readonly Dictionary<int, List<SamplePoint>> history = new Dictionary<int, List<SamplePoint>>();
        readonly Dictionary<int, List<ProjectileSamplePoint>> projectileHistory = new Dictionary<int, List<ProjectileSamplePoint>>();
        readonly List<int> staleProjectileIds = new List<int>(16);
        readonly Dictionary<int, (long blinkTick, long teleportTick, int comboBlink)> lastBlinks =
            new Dictionary<int, (long, long, int)>();
        // Server states as received, oldest first; World is read from the newest one at or before RenderTick.
        readonly List<(long tick, byte[] state)> states = new List<(long, byte[])>();
        // Arrival time minus the tick's nominal time; P95 - P5 gives outlier-resistant jitter.
        readonly double[] latenessRing = new double[Window];
        readonly double[] latenessSorted = new double[Window];
        readonly ByteArrayReadStream readStream = new ByteArrayReadStream();
        readonly BinaryReader readReader;
        int latenessHead;
        int latenessCount;
        int consecutiveShiftSamples;
        double baseLateness;
        double lastJitterTicks;
        double underflowBoost;
        double lastUnderflowBumpNow = double.NegativeInfinity;
        double lastNow = double.NaN;
        double lastRecordNow = double.NaN;
        double freezeResetNow = double.NaN;
        bool inFreezeBurst;
        long latestTick = -1;
        long worldTick = -1;
        bool livePaused;
        sbyte livePauseTeam = -1;

        public RemoteInterpolation()
        {
            readReader = new BinaryReader(readStream, System.Text.Encoding.UTF8, leaveOpen: true);
        }

        public double DelayTicks { get; private set; } = MinDelayTicks + MarginTicks;
        public double RenderTick { get; private set; } = double.NaN;
        public bool IsStarving { get; private set; }

        /// <summary>
        /// The server state at the render tick (the newest received at or before it): all units on remote clients
        /// are drawn from it whole (cast events, dash, facing, projectiles), on the same timeline as their positions.
        /// </summary>
        public Simulation World { get; } = new Simulation(isAuthority: false);

        /// <summary>Ticks RenderTick is past World.Tick (up to a snapshot interval), for drawing motion between snapshots.</summary>
        public float TicksPastWorld =>
            double.IsNaN(RenderTick) ? 0f : (float)Clamp(RenderTick - World.Tick, 0, SnapshotChunks.TicksPerSnapshot);

        /// <summary>Keeps live authoritative pause flags so LoadState crossing an older buffered snapshot never re-pauses World.</summary>
        public void SetLivePaused(bool paused, sbyte pauseTeam = -1)
        {
            livePaused = paused;
            livePauseTeam = paused ? pauseTeam : (sbyte)-1;
            World.Paused = livePaused;
            World.PauseTeam = livePauseTeam;
        }

        /// <param name="world">The server state as received.</param>
        /// <param name="ownUnitId">Retained for signature compatibility; all units (including own) are interpolated on one timeline.</param>
        /// <param name="now">Local monotonic time in seconds when the snapshot arrived.</param>
        /// <param name="rawState">Optional raw snapshot bytes to avoid re-serializing <paramref name="world"/>.</param>
        public void Record(Simulation world, int ownUnitId, double now, byte[] rawState = null)
        {
            if (world.Tick <= latestTick) return;
            RecordCore(world, now, rawState);
        }

        /// <summary>Clears jitter-buffer timing across a match pause so unpausing never spikes DelayTicks or RenderTick.</summary>
        public void NotifyPaused()
        {
            latenessHead = 0;
            latenessCount = 0;
            consecutiveShiftSamples = 0;
            lastJitterTicks = 0.0;
            underflowBoost = 0.0;
            lastUnderflowBumpNow = double.NegativeInfinity;
            lastRecordNow = double.NaN;
            lastNow = double.NaN;
            freezeResetNow = double.NaN;
            inFreezeBurst = false;
            IsStarving = false;
        }

        /// <summary>Resets remote timelines on a control switch, including same-tick switches.</summary>
        internal void ResetForControlSwitch(Simulation world, int ownUnitId, double now, byte[] rawState)
        {
            history.Clear();
            projectileHistory.Clear();
            lastBlinks.Clear();
            states.Clear();
            NotifyPaused();
            DelayTicks = MinDelayTicks + MarginTicks;
            latestTick = -1;
            worldTick = -1;
            RecordCore(world, now, rawState);
            double targetTick = Math.Max(0.0, world.Tick - DelayTicks);
            RenderTick = double.IsNaN(RenderTick) ? targetTick : Math.Min(world.Tick, Math.Max(RenderTick, targetTick));
        }

        void RecordCore(Simulation world, double now, byte[] rawState)
        {
            latestTick = world.Tick;
            var worldUnits = world.Units;
            for (int uIdx = 0; uIdx < worldUnits.Count; uIdx++)
            {
                var u = worldUnits[uIdx];
                if (!history.TryGetValue(u.Id, out var samples))
                    history[u.Id] = samples = new List<SamplePoint>(HistoryLength + 1);
                bool alive = u.IsAlive;
                if (!alive && samples.Count > 0 && !samples[samples.Count - 1].Alive)
                    continue;
                float height = world.UnitHeight(u);
                int comboBlink = u.VisualSnapCount;
                bool teleported = false;
                if (samples.Count > 0)
                {
                    var prev = samples[samples.Count - 1];
                    lastBlinks.TryGetValue(u.Id, out var prevBlinks);
                    long tickDelta = Math.Max(1L, Math.Min(6L, world.Tick - prev.Tick));
                    float maxStepDist = TeleportDistance * tickDelta;
                    teleported = (!prev.Alive && alive)
                        || u.LastBlinkTick > prevBlinks.blinkTick
                        || u.LastTeleportTick > prevBlinks.teleportTick
                        || comboBlink > prevBlinks.comboBlink
                        || Vector2.DistanceSquared(prev.Position, u.Position) > maxStepDist * maxStepDist
                        || MathF.Abs(height - prev.Height) > TeleportHeightDelta;
                }
                lastBlinks[u.Id] = (u.LastBlinkTick, u.LastTeleportTick, comboBlink);
                samples.Add(new SamplePoint(world.Tick, u.Position, height, teleported, alive));
                if (samples.Count > HistoryLength) samples.RemoveAt(0);
            }

            var worldProjectiles = world.Projectiles;
            for (int pIdx = 0; pIdx < worldProjectiles.Count; pIdx++)
            {
                var p = worldProjectiles[pIdx];
                if (!projectileHistory.TryGetValue(p.Id, out var pSamples))
                    projectileHistory[p.Id] = pSamples = new List<ProjectileSamplePoint>(HistoryLength + 1);
                float scale = (world.GetUnit(p.SourceId)?.TimeScaleFor(TimeChannel.Projectile) ?? world.GlobalTimeScale) * p.Clock.Scale;
                float dt = Math.Min(Simulation.TickDt * scale, Math.Max(0f, p.Duration - p.Elapsed));
                float stepDist = Math.Min(p.CurrentSpeed * dt, Math.Max(0f, p.Distance - p.Traveled));
                Vector2 stepEndPos = p.Position + p.Direction * stepDist;
                bool projTeleported = false;
                if (pSamples.Count > 0)
                {
                    var prev = pSamples[pSamples.Count - 1];
                    long dtTicks = Math.Max(1L, Math.Min(6L, world.Tick - prev.Tick));
                    float maxMove = Math.Max(220f, p.CurrentSpeed * dtTicks * Simulation.TickDt * 2.5f);
                    projTeleported = (!prev.PortalTeleported && p.PortalTeleported)
                        || Vector2.DistanceSquared(prev.Position, p.Position) > maxMove * maxMove;
                }
                pSamples.Add(new ProjectileSamplePoint(world.Tick, p.Position, stepEndPos, projTeleported, p.PortalTeleported));
                if (pSamples.Count > HistoryLength) pSamples.RemoveAt(0);
            }
            if (projectileHistory.Count > 0 && (world.Tick & 15) == 0)
            {
                long cutoff = world.Tick - HistoryLength;
                staleProjectileIds.Clear();
                foreach (var kv in projectileHistory)
                {
                    var list = kv.Value;
                    if (list.Count == 0 || list[list.Count - 1].Tick < cutoff)
                        staleProjectileIds.Add(kv.Key);
                }
                for (int i = 0; i < staleProjectileIds.Count; i++)
                    projectileHistory.Remove(staleProjectileIds[i]);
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
            // Hydrate Remote.World unconditionally on the first snapshot so joiners, reconnects, and spectators
            // see the world and HUD immediately instead of waiting DelayTicks for RenderTick to cross the first tick.
            if (worldTick < 0) LoadState(world.Tick, stateBytes);
            // Paused snapshots never advance the jitter window or spike DelayTicks.
            if (world.Paused) return;

            // Reset jitter window after an OS/alt-tab pause so a single freeze does not pin DelayTicks.
            if (!double.IsNaN(lastRecordNow) && now - lastRecordNow > 0.5)
            {
                latenessHead = 0;
                latenessCount = 0;
                underflowBoost = 0.0;
                consecutiveShiftSamples = 0;
                inFreezeBurst = true;
                freezeResetNow = now;
            }

            double sampleLateness = now - world.Tick * (double)Simulation.TickDt;
            bool sameBurstAfterFreeze = inFreezeBurst && (now == freezeResetNow || now - freezeResetNow < 0.05);
            if (sameBurstAfterFreeze)
            {
                // Collapse the entire post-freeze burst arriving on the same wake-up frame to the newest tick.
                latenessRing[0] = sampleLateness;
                latenessHead = 1 % Window;
                latenessCount = 1;
                consecutiveShiftSamples = 0;
            }
            else
            {
                inFreezeBurst = false;
                freezeResetNow = double.NaN;
                bool isRenderHitch = !double.IsNaN(lastNow) && now - lastNow > 0.05;
                bool sameFrameRecord = !double.IsNaN(lastRecordNow)
                    && (now == lastRecordNow
                        || (!double.IsNaN(lastNow) && lastRecordNow > lastNow && now - lastRecordNow < 0.05));
                if (isRenderHitch && sameFrameRecord && latenessCount > 0)
                {
                    // Client render hitch (> 50 ms) draining multiple queued packets in one frame: collapse to newest.
                    int prevIdx = (latenessHead - 1 + Window) % Window;
                    latenessRing[prevIdx] = sampleLateness;
                    consecutiveShiftSamples = 0;
                }
                else
                {
                    bool shifted = latenessCount >= 10 && sampleLateness > baseLateness + 3.0 * Simulation.TickDt;
                    latenessRing[latenessHead] = sampleLateness;
                    latenessHead = (latenessHead + 1) % Window;
                    if (latenessCount < Window) latenessCount++;
                    if (shifted)
                    {
                        if (++consecutiveShiftSamples >= ShiftConfirmSamples)
                        {
                            for (int k = 0; k < ShiftConfirmSamples; k++)
                            {
                                int src = (latenessHead - ShiftConfirmSamples + k + Window) % Window;
                                latenessSorted[k] = latenessRing[src];
                            }
                            Array.Copy(latenessSorted, 0, latenessRing, 0, ShiftConfirmSamples);
                            latenessCount = ShiftConfirmSamples;
                            latenessHead = ShiftConfirmSamples;
                            consecutiveShiftSamples = 0;
                        }
                    }
                    else
                    {
                        consecutiveShiftSamples = 0;
                    }
                }
            }
            lastRecordNow = now;

            Array.Copy(latenessRing, 0, latenessSorted, 0, latenessCount);
            Array.Sort(latenessSorted, 0, latenessCount);
            int trim = latenessCount / 20;
            double pLow = latenessSorted[trim];
            double pHigh = latenessSorted[latenessCount - 1 - trim];
            baseLateness = pLow;
            lastJitterTicks = (pHigh - pLow) / Simulation.TickDt;

            double target = Clamp(lastJitterTicks + MinDelayTicks + MarginTicks + underflowBoost, MinDelayTicks, MaxDelayTicks);
            // Grow at once when jitter rises, recover smoothly once the window clears.
            DelayTicks = target > DelayTicks ? target : DelayTicks + (target - DelayTicks) * ShrinkRate;
        }

        /// <param name="now">Local monotonic time in seconds, once per rendered frame.</param>
        public void Advance(double now)
        {
            inFreezeBurst = false;
            if (latestTick < 0) return;
            double prevRenderTick = RenderTick;
            double elapsed = double.IsNaN(lastNow) ? 0.0 : Math.Max(0.0, now - lastNow);
            lastNow = now;
            bool starved = false;

            if (latenessCount == 0)
            {
                // Waiting for the first post-pause snapshot to anchor wall-clock baseLateness:
                // glide through any remaining pre-pause buffer up to latestTick without snapping.
                if (double.IsNaN(RenderTick)) RenderTick = Math.Max(0.0, latestTick - DelayTicks);
                else RenderTick = Math.Min(latestTick, RenderTick + elapsed * Simulation.TickRate);
            }
            else
            {
                double desiredTarget = Math.Max(0.0, (now - baseLateness) / Simulation.TickDt - DelayTicks);
                double target = Math.Min(desiredTarget, latestTick);
                double rawError = double.IsNaN(RenderTick) ? 0.0 : target - RenderTick;
                double step = elapsed * Simulation.TickRate;
                double phaseError = double.IsNaN(RenderTick) ? 0.0 : target - (RenderTick + step);
                double candidate;
                if (double.IsNaN(RenderTick) || rawError > SnapTicks)
                {
                    candidate = target;
                }
                else if (rawError < -SnapTicks)
                {
                    // Never rewind RenderTick backward into already-rendered history; hold until server catches up.
                    candidate = Math.Min(RenderTick, latestTick);
                }
                else
                {
                    double correction = Clamp(phaseError * 0.1, -MaxRateCorrection, MaxRateCorrection);
                    double adjust = step * correction;
                    if ((phaseError > 0.0 && adjust > phaseError) || (phaseError < 0.0 && adjust < phaseError))
                        adjust = phaseError;
                    candidate = RenderTick + step + adjust;
                }

                if (candidate > latestTick)
                {
                    RenderTick = latestTick;
                    // Only flag starvation once we have at least 2 snapshots and genuinely outran the newest sample.
                    if (states.Count >= 2 && candidate > latestTick + 0.05)
                    {
                        starved = true;
                        if (now - lastUnderflowBumpNow >= Simulation.TickDt)
                        {
                            underflowBoost = Math.Min(MaxDelayTicks - MinDelayTicks, underflowBoost + UnderflowBoostStep);
                            DelayTicks = Math.Min(MaxDelayTicks, Math.Max(DelayTicks, lastJitterTicks + MinDelayTicks + MarginTicks + underflowBoost));
                            lastUnderflowBumpNow = now;
                        }
                    }
                }
                else
                {
                    RenderTick = candidate;
                    if (underflowBoost > 0.0 && elapsed > 0.0)
                        underflowBoost = Math.Max(0.0, underflowBoost - UnderflowDecayPerSec * elapsed);
                }
            }
            IsStarving = starved;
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
            // Live pause flags override historical snapshot bytes so unpausing never re-freezes when crossing a paused tick.
            World.Paused = livePaused;
            World.PauseTeam = livePauseTeam;
            worldTick = tick;
        }

        public bool TryGetPosition(int unitId, out Vector2 position) => Sample(unitId, RenderTick, out position, out _);

        public bool TryGetHeight(int unitId, out float height) => Sample(unitId, RenderTick, out _, out height);

        /// <summary>Samples a projectile's server-interpolated position at exact <see cref="RenderTick"/> (zero phase lag vs units).</summary>
        public bool TryGetProjectilePosition(int projectileId, out Vector2 position)
        {
            position = default;
            if (double.IsNaN(RenderTick) || !projectileHistory.TryGetValue(projectileId, out var samples) || samples.Count == 0)
                return false;
            int lastIdx = samples.Count - 1;
            if (RenderTick <= samples[0].Tick) { position = samples[0].Position; return true; }
            if (RenderTick >= samples[lastIdx].Tick)
            {
                var last = samples[lastIdx];
                double dtTicks = RenderTick - last.Tick;
                if (dtTicks <= 0.0) { position = last.Position; return true; }
                float stepAlpha = dtTicks >= 1.0 ? 1f : (float)dtTicks;
                position = Vector2.Lerp(last.Position, last.StepEndPos, stepAlpha);
                return true;
            }
            int i;
            if (samples[lastIdx - 1].Tick < RenderTick)
            {
                i = lastIdx;
            }
            else
            {
                int lo = 1, hi = lastIdx - 1;
                while (lo < hi)
                {
                    int mid = lo + ((hi - lo) >> 1);
                    if (samples[mid].Tick < RenderTick) lo = mid + 1;
                    else hi = mid;
                }
                i = lo;
            }
            var s0 = samples[i - 1];
            var s1 = samples[i];
            if (s1.Teleported)
            {
                position = RenderTick >= s1.Tick ? s1.Position : s0.Position;
                return true;
            }
            float alpha = (float)((RenderTick - s0.Tick) / (s1.Tick - s0.Tick));
            position = Vector2.Lerp(s0.Position, s1.Position, alpha);
            return true;
        }

        /// <summary>Samples recorded server positions at a specific tick.</summary>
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
                // Fast path: RenderTick almost always queries near the tail.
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
