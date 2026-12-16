using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Client-only, one per connection (ClientPrediction.Remote). Under the unified server timeline, ALL units
    // (including the local hero) and projectiles are drawn smoothly slightly in the past, blended between
    // server snapshots. The buffer delay adapts via a trimmed-percentile jitter window (P95 - P5 over 1.5 s) plus
    // an immediate underflow guard, so a single late UDP packet or frame hitch never pins delay high for seconds.
    public sealed class RemoteInterpolation
    {
        // Need at least one snapshot interval to always have a newer sample to blend toward.
        public const double MinDelayTicks = SnapshotChunks.TicksPerSnapshot;
        public const double MaxDelayTicks = 10.0;
        const double MarginTicks = 0.25;
        // 1.5 s of snapshots at the configured snapshot rate: long enough to measure real jitter, short enough to drop old spikes quickly.
        const int Window = Simulation.TickRate * 3 / (2 * SnapshotChunks.TicksPerSnapshot);
        // Smooth exponential recovery (~0.45 s for 90% drop once the jitter window clears).
        const double ShrinkRate = 0.08 * SnapshotChunks.TicksPerSnapshot;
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
        const int ShiftConfirmSamples = 6 / SnapshotChunks.TicksPerSnapshot;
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

        readonly struct StateEntry
        {
            public readonly long Tick;
            public readonly byte[] Bytes;
            public readonly int Length;
            public readonly bool Pooled;

            public StateEntry(long tick, byte[] bytes, int length, bool pooled)
            {
                Tick = tick;
                Bytes = bytes;
                Length = length;
                Pooled = pooled;
            }
        }

        const int StatePoolMinBytes = 2048;
        const int StatePoolBucketCount = 6;
        const int StatePoolMaxPerBucket = 24;
        const int MaxPooledProjectileLists = 64;

        readonly Dictionary<int, List<SamplePoint>> history = new Dictionary<int, List<SamplePoint>>();
        readonly Dictionary<int, List<ProjectileSamplePoint>> projectileHistory = new Dictionary<int, List<ProjectileSamplePoint>>();
        readonly List<List<ProjectileSamplePoint>> projectileListPool = new List<List<ProjectileSamplePoint>>(16);
        readonly List<int> staleProjectileIds = new List<int>(16);
        readonly Dictionary<int, (long blinkTick, long teleportTick, int comboBlink)> lastBlinks =
            new Dictionary<int, (long, long, int)>();
        // Server states as received, oldest first; World is read from the newest one at or before RenderTick,
        // and entries strictly older than worldTick are pruned immediately so snapshots don't linger into Gen2.
        readonly List<StateEntry> states = new List<StateEntry>(16);
        readonly List<byte[]>[] stateBufferBuckets = new List<byte[]>[StatePoolBucketCount];
        // Arrival time minus the tick's nominal time; P95 - P5 gives outlier-resistant jitter.
        readonly double[] latenessRing = new double[Window];
        readonly double[] latenessSorted = new double[Window];
        readonly ByteArrayReadStream readStream = new ByteArrayReadStream();
        readonly BinaryReader readReader;
        readonly MemoryStream writeStream = new MemoryStream(4096);
        readonly BinaryWriter writeWriter;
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
        int recordedSnapshots;
        bool livePaused;
        sbyte livePauseTeam = -1;

        public RemoteInterpolation()
        {
            readReader = new BinaryReader(readStream, System.Text.Encoding.UTF8, leaveOpen: true);
            writeWriter = new BinaryWriter(writeStream, System.Text.Encoding.UTF8, leaveOpen: true);
        }

        public double DelayTicks { get; private set; } = MinDelayTicks + MarginTicks;
        public double RenderTick { get; private set; } = double.NaN;
        public bool IsStarving { get; private set; }
        internal long LatestTick => latestTick;
        internal int BufferedStateCount => states.Count;
        internal int PooledProjectileListCount => projectileListPool.Count;
        internal int WorldReadCount { get; private set; }
        internal int PooledStateBufferCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < stateBufferBuckets.Length; i++)
                    if (stateBufferBuckets[i] != null) total += stateBufferBuckets[i].Count;
                return total;
            }
        }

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

        /// <summary>Clears active Event Briefing on <see cref="World"/> immediately once a newer server snapshot confirms it ended.</summary>
        internal void ClearLiveEventBriefing() => World.Rounds.EventBriefing.ClearActive();

        /// <summary>
        /// Refreshes the latest buffered tick when the server sends a newer-sequence snapshot at the same tick
        /// (e.g. Event Briefing readiness/close during pause, or between-tick UI/match actions).
        /// </summary>
        internal void UpdateSameTickState(Simulation world, ArraySegment<byte> rawState)
        {
            if (world == null || world.Tick != latestTick || latestTick < 0) return;

            var worldUnits = world.Units;
            for (int uIdx = 0; uIdx < worldUnits.Count; uIdx++)
            {
                var u = worldUnits[uIdx];
                float height = world.UnitHeight(u);
                bool alive = u.IsAlive;
                if (!history.TryGetValue(u.Id, out var samples) || samples.Count == 0)
                {
                    history[u.Id] = samples = new List<SamplePoint>(HistoryLength + 1);
                    samples.Add(new SamplePoint(world.Tick, u.Position, height, teleported: true, alive));
                }
                else
                {
                    int lastIdx = samples.Count - 1;
                    var prev = samples[lastIdx];
                    if (prev.Tick == world.Tick)
                    {
                        bool changed = Vector2.DistanceSquared(prev.Position, u.Position) > 1e-2f
                            || MathF.Abs(prev.Height - height) > 1e-2f
                            || prev.Alive != alive;
                        if (changed)
                            samples[lastIdx] = new SamplePoint(world.Tick, u.Position, height, prev.Teleported || changed, alive);
                    }
                }
                lastBlinks[u.Id] = (u.LastBlinkTick, u.LastTeleportTick, u.VisualSnapCount);
            }

            StateEntry entry;
            if (rawState.Array != null)
            {
                entry = CreatePooledEntry(world.Tick, rawState);
            }
            else
            {
                writeStream.SetLength(0);
                world.WriteState(writeWriter);
                writeWriter.Flush();
                int len = (int)writeStream.Length;
                byte[] buf = RentStateBuffer(len, out bool pooled);
                Buffer.BlockCopy(writeStream.GetBuffer(), 0, buf, 0, len);
                entry = new StateEntry(world.Tick, buf, len, pooled);
            }

            ApplySameTickEntry(world.Tick, entry);
        }

        internal void UpdateSameTickFromTrailer(long tick, ArraySegment<byte> rawState, int trailerOffset, int trailerLen)
        {
            if (tick != latestTick || latestTick < 0) return;
            var span = rawState.Array.AsSpan(trailerOffset, trailerLen);
            int at = 2; // skip pauseFlags, pauseTeam
            int unitCount = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(at, 2)); at += 2;
            for (int uId = 0; uId < unitCount; uId++)
            {
                byte uFlags = span[at++];
                bool alive = (uFlags & Simulation.TrailerUnitAlive) != 0;
                bool hasPos = (uFlags & Simulation.TrailerUnitPos) != 0;
                Vector2 pos = hasPos ? ReadVec2(span, ref at) : default;
                float height = (uFlags & Simulation.TrailerUnitHeight) != 0 ? ReadSingle(span, ref at) : 0f;
                long blinkTick = (uFlags & Simulation.TrailerUnitBlink) != 0 ? ReadInt64(span, ref at) : -1;
                long tpTick = (uFlags & Simulation.TrailerUnitTeleport) != 0 ? ReadInt64(span, ref at) : -1;
                int comboBlink = (uFlags & Simulation.TrailerUnitSnap) != 0 ? ReadInt32(span, ref at) : 0;
                if (!hasPos)
                {
                    if (!history.TryGetValue(uId, out var existing) || existing.Count == 0) continue;
                    pos = existing[existing.Count - 1].Position;
                }
                if (!history.TryGetValue(uId, out var samples) || samples.Count == 0)
                {
                    history[uId] = samples = new List<SamplePoint>(HistoryLength + 1);
                    samples.Add(new SamplePoint(tick, pos, height, teleported: true, alive));
                }
                else
                {
                    int lastIdx = samples.Count - 1;
                    var prev = samples[lastIdx];
                    if (prev.Tick == tick)
                    {
                        bool changed = Vector2.DistanceSquared(prev.Position, pos) > 1e-2f
                            || MathF.Abs(prev.Height - height) > 1e-2f
                            || prev.Alive != alive;
                        if (changed)
                            samples[lastIdx] = new SamplePoint(tick, pos, height, prev.Teleported || changed, alive);
                    }
                }
                lastBlinks[uId] = (blinkTick, tpTick, comboBlink);
            }

            ApplySameTickEntry(tick, CreatePooledEntry(tick, rawState));
        }

        void ApplySameTickEntry(long tick, in StateEntry entry)
        {
            if (states.Count > 0 && states[states.Count - 1].Tick == tick)
            {
                ReleaseStateEntry(states[states.Count - 1]);
                states[states.Count - 1] = entry;
            }
            else
            {
                states.Add(entry);
                if (states.Count > HistoryLength)
                {
                    ReleaseStateEntry(states[0]);
                    states.RemoveAt(0);
                }
            }

            if (worldTick < 0 || worldTick == tick)
                LoadState(entry.Tick, entry.Bytes, entry.Length);
        }

        /// <param name="world">The server state as received.</param>
        /// <param name="ownUnitId">Retained for signature compatibility; all units (including own) are interpolated on one timeline.</param>
        /// <param name="now">Local monotonic time in seconds when the snapshot arrived.</param>
        /// <param name="rawState">Optional raw snapshot bytes to avoid re-serializing <paramref name="world"/>.</param>
        public void Record(Simulation world, int ownUnitId, double now, byte[] rawState = null)
        {
            if (world.Tick <= latestTick) return;
            RecordCore(world, now, rawState != null ? new ArraySegment<byte>(rawState, 0, rawState.Length) : default);
        }

        internal void Record(Simulation world, int ownUnitId, double now, ArraySegment<byte> rawState)
        {
            if (world.Tick <= latestTick) return;
            RecordCore(world, now, rawState);
        }

        internal void RecordFromTrailer(long tick, bool isSimPaused, ArraySegment<byte> rawState, int trailerOffset, int trailerLen, double now)
        {
            if (tick <= latestTick) return;
            RecordFromTrailerCore(tick, isSimPaused, rawState, trailerOffset, trailerLen, now);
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
        internal void ResetForControlSwitch(Simulation world, int ownUnitId, double now, ArraySegment<byte> rawState)
        {
            ResetTimelinesForControlSwitch();
            RecordCore(world, now, rawState);
            double targetTick = Math.Max(0.0, world.Tick - DelayTicks);
            RenderTick = double.IsNaN(RenderTick) ? targetTick : Math.Min(world.Tick, Math.Max(RenderTick, targetTick));
        }

        internal void ResetForControlSwitchFromTrailer(long tick, bool isSimPaused, ArraySegment<byte> rawState, int trailerOffset, int trailerLen, double now)
        {
            ResetTimelinesForControlSwitch();
            RecordFromTrailerCore(tick, isSimPaused, rawState, trailerOffset, trailerLen, now);
            double targetTick = Math.Max(0.0, tick - DelayTicks);
            RenderTick = double.IsNaN(RenderTick) ? targetTick : Math.Min(tick, Math.Max(RenderTick, targetTick));
        }

        void ResetTimelinesForControlSwitch()
        {
            history.Clear();
            foreach (var list in projectileHistory.Values)
                ReturnProjectileList(list);
            projectileHistory.Clear();
            lastBlinks.Clear();
            for (int i = 0; i < states.Count; i++)
                ReleaseStateEntry(states[i]);
            states.Clear();
            NotifyPaused();
            DelayTicks = MinDelayTicks + MarginTicks;
            latestTick = -1;
            worldTick = -1;
            recordedSnapshots = 0;
        }

        void RecordCore(Simulation world, double now, ArraySegment<byte> rawState)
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
                RecordUnitSample(u.Id, world.Tick, u.Position, height, alive, u.LastBlinkTick, u.LastTeleportTick, comboBlink, samples);
            }

            var worldProjectiles = world.Projectiles;
            for (int pIdx = 0; pIdx < worldProjectiles.Count; pIdx++)
            {
                var p = worldProjectiles[pIdx];
                float scale = (world.GetUnit(p.SourceId)?.TimeScaleFor(TimeChannel.Projectile) ?? world.GlobalTimeScale) * p.Clock.Scale;
                float dt = Math.Min(Simulation.TickDt * scale, Math.Max(0f, p.Duration - p.Elapsed));
                float stepDist = Math.Min(p.CurrentSpeed * dt, Math.Max(0f, p.Distance - p.Traveled));
                Vector2 stepEndPos = p.Position + p.Direction * stepDist;
                RecordProjectileSample(p.Id, world.Tick, p.Position, stepEndPos, p.CurrentSpeed, p.PortalTeleported);
            }
            PruneStaleProjectileHistories(world.Tick);

            StateEntry entry;
            if (rawState.Array != null)
            {
                entry = CreatePooledEntry(world.Tick, rawState);
            }
            else
            {
                writeStream.SetLength(0);
                world.WriteState(writeWriter);
                writeWriter.Flush();
                int len = (int)writeStream.Length;
                byte[] buf = RentStateBuffer(len, out bool pooled);
                Buffer.BlockCopy(writeStream.GetBuffer(), 0, buf, 0, len);
                entry = new StateEntry(world.Tick, buf, len, pooled);
            }
            FinishRecordEntry(world.Tick, world.IsSimulationPaused, entry, now);
        }

        void RecordFromTrailerCore(long tick, bool isSimPaused, ArraySegment<byte> rawState, int trailerOffset, int trailerLen, double now)
        {
            latestTick = tick;
            var span = rawState.Array.AsSpan(trailerOffset, trailerLen);
            int at = 2; // skip pauseFlags, pauseTeam
            int unitCount = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(at, 2)); at += 2;
            for (int uId = 0; uId < unitCount; uId++)
            {
                byte uFlags = span[at++];
                bool alive = (uFlags & Simulation.TrailerUnitAlive) != 0;
                bool hasPos = (uFlags & Simulation.TrailerUnitPos) != 0;
                Vector2 pos = hasPos ? ReadVec2(span, ref at) : default;
                float height = (uFlags & Simulation.TrailerUnitHeight) != 0 ? ReadSingle(span, ref at) : 0f;
                long blinkTick = (uFlags & Simulation.TrailerUnitBlink) != 0 ? ReadInt64(span, ref at) : -1;
                long tpTick = (uFlags & Simulation.TrailerUnitTeleport) != 0 ? ReadInt64(span, ref at) : -1;
                int comboBlink = (uFlags & Simulation.TrailerUnitSnap) != 0 ? ReadInt32(span, ref at) : 0;

                if (!hasPos)
                {
                    if (!history.TryGetValue(uId, out var deadSamples) || deadSamples.Count == 0 || !deadSamples[deadSamples.Count - 1].Alive)
                        continue;
                    pos = deadSamples[deadSamples.Count - 1].Position;
                    RecordUnitSample(uId, tick, pos, 0f, alive: false, blinkTick, tpTick, comboBlink, deadSamples);
                    continue;
                }

                if (!history.TryGetValue(uId, out var samples))
                    history[uId] = samples = new List<SamplePoint>(HistoryLength + 1);
                if (!alive && samples.Count > 0 && !samples[samples.Count - 1].Alive)
                    continue;
                RecordUnitSample(uId, tick, pos, height, alive, blinkTick, tpTick, comboBlink, samples);
            }

            int projCount = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(at, 2)); at += 2;
            for (int i = 0; i < projCount; i++)
            {
                byte pFlags = span[at++];
                int pid = ReadInt32(span, ref at);
                Vector2 pos = ReadVec2(span, ref at);
                float speed = ReadSingle(span, ref at);
                Vector2 stepEndPos = (pFlags & Simulation.TrailerProjStepEnd) != 0 ? ReadVec2(span, ref at) : pos;
                bool portalTeleported = (pFlags & Simulation.TrailerProjPortal) != 0;
                RecordProjectileSample(pid, tick, pos, stepEndPos, speed, portalTeleported);
            }
            PruneStaleProjectileHistories(tick);

            FinishRecordEntry(tick, isSimPaused, CreatePooledEntry(tick, rawState), now);
        }

        void RecordUnitSample(int unitId, long tick, Vector2 pos, float height, bool alive, long blinkTick, long tpTick, int comboBlink, List<SamplePoint> samples)
        {
            bool teleported = false;
            if (samples.Count > 0)
            {
                var prev = samples[samples.Count - 1];
                lastBlinks.TryGetValue(unitId, out var prevBlinks);
                long tickDelta = Math.Max(1L, Math.Min(6L, tick - prev.Tick));
                float maxStepDist = TeleportDistance * tickDelta;
                teleported = (!prev.Alive && alive)
                    || blinkTick > prevBlinks.blinkTick
                    || tpTick > prevBlinks.teleportTick
                    || comboBlink > prevBlinks.comboBlink
                    || Vector2.DistanceSquared(prev.Position, pos) > maxStepDist * maxStepDist
                    || MathF.Abs(height - prev.Height) > TeleportHeightDelta * tickDelta;
            }
            lastBlinks[unitId] = (blinkTick, tpTick, comboBlink);
            samples.Add(new SamplePoint(tick, pos, height, teleported, alive));
            if (samples.Count > HistoryLength) samples.RemoveAt(0);
        }

        void RecordProjectileSample(int projectileId, long tick, Vector2 pos, Vector2 stepEndPos, float speed, bool portalTeleported)
        {
            if (!projectileHistory.TryGetValue(projectileId, out var pSamples))
                projectileHistory[projectileId] = pSamples = RentProjectileList();
            bool projTeleported = false;
            if (pSamples.Count > 0)
            {
                var prev = pSamples[pSamples.Count - 1];
                long dtTicks = Math.Max(1L, Math.Min(6L, tick - prev.Tick));
                float maxMove = Math.Max(220f, speed * dtTicks * Simulation.TickDt * 2.5f);
                projTeleported = (!prev.PortalTeleported && portalTeleported)
                    || Vector2.DistanceSquared(prev.Position, pos) > maxMove * maxMove;
            }
            pSamples.Add(new ProjectileSamplePoint(tick, pos, stepEndPos, projTeleported, portalTeleported));
            if (pSamples.Count > HistoryLength) pSamples.RemoveAt(0);
        }

        void PruneStaleProjectileHistories(long tick)
        {
            if (projectileHistory.Count == 0 || (recordedSnapshots & 15) != 0) return;
            long cutoff = tick - HistoryLength * SnapshotChunks.TicksPerSnapshot;
            staleProjectileIds.Clear();
            foreach (var kv in projectileHistory)
            {
                var list = kv.Value;
                if (list.Count == 0 || list[list.Count - 1].Tick < cutoff)
                    staleProjectileIds.Add(kv.Key);
            }
            for (int i = 0; i < staleProjectileIds.Count; i++)
            {
                int staleId = staleProjectileIds[i];
                if (projectileHistory.TryGetValue(staleId, out var staleList))
                {
                    projectileHistory.Remove(staleId);
                    ReturnProjectileList(staleList);
                }
            }
        }

        void FinishRecordEntry(long tick, bool isSimPaused, in StateEntry entry, double now)
        {
            states.Add(entry);
            recordedSnapshots++;
            if (states.Count > HistoryLength)
            {
                ReleaseStateEntry(states[0]);
                states.RemoveAt(0);
            }
            // Hydrate Remote.World unconditionally on the first snapshot so joiners, reconnects, and spectators
            // see the world and HUD immediately instead of waiting DelayTicks for RenderTick to cross the first tick.
            if (worldTick < 0) LoadState(entry.Tick, entry.Bytes, entry.Length);
            // Paused snapshots (manual pause or Event Briefing pause) never advance the jitter window or spike DelayTicks.
            if (isSimPaused) return;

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

            double sampleLateness = now - tick * (double)Simulation.TickDt;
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

        StateEntry CreatePooledEntry(long tick, ArraySegment<byte> rawState)
        {
            int len = rawState.Count;
            byte[] buf = RentStateBuffer(len, out bool pooled);
            Buffer.BlockCopy(rawState.Array, rawState.Offset, buf, 0, len);
            return new StateEntry(tick, buf, len, pooled);
        }

        static float ReadSingle(ReadOnlySpan<byte> span, ref int at)
        {
            float v = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4)));
            at += 4;
            return v;
        }

        static int ReadInt32(ReadOnlySpan<byte> span, ref int at)
        {
            int v = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4));
            at += 4;
            return v;
        }

        static long ReadInt64(ReadOnlySpan<byte> span, ref int at)
        {
            long v = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(at, 8));
            at += 8;
            return v;
        }

        static Vector2 ReadVec2(ReadOnlySpan<byte> span, ref int at)
        {
            float x = ReadSingle(span, ref at);
            float y = ReadSingle(span, ref at);
            return new Vector2(x, y);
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
                    if (recordedSnapshots >= 2 && candidate > latestTick + 0.05)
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
                var entry = states[i];
                if (entry.Tick > RenderTick) continue;
                if (entry.Tick > worldTick) LoadState(entry.Tick, entry.Bytes, entry.Length);
                return;
            }
        }

        void LoadState(long tick, byte[] state, int length)
        {
            readStream.Reset(state, 0, length);
            try
            {
                World.ReadState(readReader);
                WorldReadCount++;
            }
            finally
            {
                readStream.ClearReference();
            }
            // Live pause flags override historical snapshot bytes so unpausing never re-freezes when crossing a paused tick.
            World.Paused = livePaused;
            World.PauseTeam = livePauseTeam;
            worldTick = tick;
            PruneStatesBefore(tick);
        }

        void PruneStatesBefore(long minTick)
        {
            int drop = 0;
            while (drop < states.Count && states[drop].Tick < minTick)
            {
                ReleaseStateEntry(states[drop]);
                drop++;
            }
            if (drop > 0)
                states.RemoveRange(0, drop);
        }

        static int BucketIndexForSize(int size)
        {
            int cap = StatePoolMinBytes;
            for (int i = 0; i < StatePoolBucketCount; i++)
            {
                if (size <= cap) return i;
                cap <<= 1;
            }
            return -1;
        }

        byte[] RentStateBuffer(int minLength, out bool pooled)
        {
            int bucketIdx = BucketIndexForSize(minLength);
            if (bucketIdx < 0)
            {
                pooled = false;
                return new byte[minLength];
            }
            pooled = true;
            var bucket = stateBufferBuckets[bucketIdx];
            if (bucket != null && bucket.Count > 0)
            {
                int last = bucket.Count - 1;
                var buf = bucket[last];
                bucket.RemoveAt(last);
                return buf;
            }
            return new byte[StatePoolMinBytes << bucketIdx];
        }

        void ReleaseStateEntry(in StateEntry entry)
        {
            if (!entry.Pooled || entry.Bytes == null) return;
            int bucketIdx = BucketIndexForSize(entry.Bytes.Length);
            if (bucketIdx < 0 || entry.Bytes.Length != (StatePoolMinBytes << bucketIdx)) return;
            var bucket = stateBufferBuckets[bucketIdx];
            if (bucket == null) stateBufferBuckets[bucketIdx] = bucket = new List<byte[]>(StatePoolMaxPerBucket);
            if (bucket.Count < StatePoolMaxPerBucket)
                bucket.Add(entry.Bytes);
        }

        List<ProjectileSamplePoint> RentProjectileList()
        {
            if (projectileListPool.Count > 0)
            {
                int last = projectileListPool.Count - 1;
                var list = projectileListPool[last];
                projectileListPool.RemoveAt(last);
                list.Clear();
                return list;
            }
            return new List<ProjectileSamplePoint>(HistoryLength + 1);
        }

        void ReturnProjectileList(List<ProjectileSamplePoint> list)
        {
            if (list == null) return;
            list.Clear();
            if (projectileListPool.Count < MaxPooledProjectileLists)
                projectileListPool.Add(list);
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
