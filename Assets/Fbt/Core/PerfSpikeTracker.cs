using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Fbt.Core
{
    /// <summary>Exclusive CPU timing buckets tracked per frame by <see cref="PerfSpikeTracker"/>.</summary>
    public enum PerfScope : byte
    {
        Sim = 0,
        NetWrite = 1,
        NetRead = 2,
        Units = 3,
        FoW = 4,
        VfxStep = 5,
        VfxDraw = 6,
        Hud = 7,
        Map = 8,
        Count = 9,
    }

    /// <summary>Snapshot of one frame exceeding <see cref="PerfSpikeTracker.SpikeThresholdMs"/>.</summary>
    public struct PerfSpikeSample
    {
        public const byte FlagRefract = 1 << 0;
        public const byte FlagHost = 1 << 1;
        public const byte FlagSheetUpload = 1 << 2;
        public const byte FlagNetStarving = 1 << 3;

        public float ElapsedSec;
        public float FrameMs;
        public float GpuMs;
        public float SimMs;
        public float NetWriteMs;
        public float NetReadMs;
        public float UnitsMs;
        public float FoWMs;
        public float VfxStepMs;
        public float VfxDrawMs;
        public float HudMs;
        public float MapMs;
        public float OtherMs;
        public short Gc0;
        public short Gc1;
        public short Gc2;
        public int AllocKb;
        public short SimTicks;
        public short UnitCount;
        public short VfxEffects;
        public short VfxDraws;
        public short VfxLights;
        public int VfxParticles;
        public int SnapRawBytes;
        public int SnapCompBytes;
        public byte SnapChunks;
        public byte Flags;
        public byte TopBlame; // 0..8 = PerfScope, 9 = Other, 10 = GPU

        public bool HasRefract => (Flags & FlagRefract) != 0;
        public bool IsHost => (Flags & FlagHost) != 0;
        public bool HadSheetUpload => (Flags & FlagSheetUpload) != 0;
        public bool IsNetStarving => (Flags & FlagNetStarving) != 0;
    }

    /// <summary>
    /// Zero-allocation per-frame exclusive-scope profiler and >20 ms spike recorder.
    /// Lives in Fbt.Core so Net, View, VFX, and Map can report timings with zero cross-layer coupling.
    /// </summary>
    public static class PerfSpikeTracker
    {
        public const float SpikeThresholdMs = 20f;
        public const float FreezeThresholdMs = 500f;
        public const int RingCapacity = 24;
        public const int FreezeRingCapacity = 8;
        const int ScopeCount = (int)PerfScope.Count;
        const int BlameOther = ScopeCount;
        const int BlameGpu = ScopeCount + 1;
        const int BlameCount = ScopeCount + 2;
        const int MaxStackDepth = 16;

        struct StackEntry
        {
            public PerfScope Scope;
            public long StartStamp;
            public long ChildTicks;
        }

        static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;
        static readonly StackEntry[] scopeStack = new StackEntry[MaxStackDepth];
        static int stackDepth;

        static readonly long[] curScopeTicks = new long[ScopeCount];
        static readonly float[] avgScopeMs = new float[ScopeCount];
        static readonly int[] blameCounts = new int[BlameCount];
        static readonly PerfSpikeSample[] ring = new PerfSpikeSample[RingCapacity];
        static readonly PerfSpikeSample[] freezeRing = new PerfSpikeSample[FreezeRingCapacity];

        static int ringHead;
        static int ringCount;
        static bool hasWorst;
        static PerfSpikeSample worstSpike;
        static int freezeRingHead;
        static int freezeRingCount;
        static bool hasWorstFreeze;
        static PerfSpikeSample worstFreeze;
        static int totalSpikes;
        static int totalFreezes;
        static float avgFrameMs;
        static float avgGpuMs;
        static float avgOtherMs;
        static bool hasAvg;

        static int curSimTicks;
        static int curUnitCount;
        static bool curIsHost;
        static int curVfxEffects;
        static int curVfxDraws;
        static int curVfxParticles;
        static int curVfxLights;
        static bool curVfxRefract;
        static bool curVfxSheetUpload;
        static int curSnapRawBytes;
        static int curSnapCompBytes;
        static int curSnapChunks;
        static bool curNetStarving;

        static bool gcInitialized;
        static int lastGc0, lastGc1, lastGc2;
        static long lastManagedBytes;

        static int lastUnitCount, lastVfxEffects, lastVfxDraws, lastVfxParticles, lastVfxLights;
        static int lastSnapRawBytes, lastSnapCompBytes, lastSnapChunks;
        static bool lastVfxRefract, lastIsHost, lastNetStarving;
        static int lastGc0Delta, lastGc1Delta, lastGc2Delta;

        public static int TotalSpikes => totalSpikes;
        public static int TotalFreezes => totalFreezes;
        public static int RecordedCount => ringCount;
        public static bool HasWorst => hasWorst;
        public static PerfSpikeSample WorstSpike => worstSpike;
        public static int FreezeRecordedCount => freezeRingCount;
        public static bool HasWorstFreeze => hasWorstFreeze;
        public static PerfSpikeSample WorstFreeze => worstFreeze;
        public static float AvgFrameMs => avgFrameMs;
        public static float AvgGpuMs => avgGpuMs;
        public static float AvgOtherMs => avgOtherMs;
        public static int LastUnitCount => lastUnitCount;
        public static int LastVfxEffects => lastVfxEffects;
        public static int LastVfxDraws => lastVfxDraws;
        public static int LastVfxParticles => lastVfxParticles;
        public static int LastVfxLights => lastVfxLights;
        public static bool LastVfxRefract => lastVfxRefract;
        public static bool LastIsHost => lastIsHost;
        public static int LastSnapRawBytes => lastSnapRawBytes;
        public static int LastSnapCompBytes => lastSnapCompBytes;
        public static int LastSnapChunks => lastSnapChunks;
        public static bool LastNetStarving => lastNetStarving;
        public static int LastGcTotalDelta => lastGc0Delta + lastGc1Delta + lastGc2Delta;

        public static float GetAvgScopeMs(PerfScope scope)
        {
            int idx = (int)scope;
            return (uint)idx < (uint)ScopeCount ? avgScopeMs[idx] : 0f;
        }

        public static int GetBlameCount(int blameIndex) =>
            (uint)blameIndex < (uint)BlameCount ? blameCounts[blameIndex] : 0;

        /// <summary>Gets recorded spike by age (0 = newest, RecordedCount - 1 = oldest).</summary>
        public static PerfSpikeSample GetRecentSpike(int ageIndex)
        {
            if ((uint)ageIndex >= (uint)ringCount) return default;
            int idx = ringHead - 1 - ageIndex;
            if (idx < 0) idx += RingCapacity;
            return ring[idx];
        }

        /// <summary>Gets recorded >=500 ms freeze by age (0 = newest, FreezeRecordedCount - 1 = oldest).</summary>
        public static PerfSpikeSample GetRecentFreeze(int ageIndex)
        {
            if ((uint)ageIndex >= (uint)freezeRingCount) return default;
            int idx = freezeRingHead - 1 - ageIndex;
            if (idx < 0) idx += FreezeRingCapacity;
            return freezeRing[idx];
        }

        /// <summary>Pushes an exclusive timing scope. Always pair with <see cref="EndScope"/> in a finally block.</summary>
        public static int BeginScope(PerfScope scope)
        {
            int depth = stackDepth;
            if (depth >= MaxStackDepth) return -1;
            scopeStack[depth] = new StackEntry
            {
                Scope = scope,
                StartStamp = Stopwatch.GetTimestamp(),
                ChildTicks = 0,
            };
            stackDepth = depth + 1;
            return depth;
        }

        /// <summary>Pops an exclusive timing scope and attributes exclusive ticks to <paramref name="scope"/>.</summary>
        public static void EndScope(PerfScope scope, int token)
        {
            if (token < 0 || token >= stackDepth) return;
            long now = Stopwatch.GetTimestamp();
            var entry = scopeStack[token];
            long total = now - entry.StartStamp;
            if (total < 0) total = 0;
            long exclusive = total - entry.ChildTicks;
            if (exclusive < 0) exclusive = 0;
            int idx = (int)entry.Scope;
            if ((uint)idx < (uint)ScopeCount)
                curScopeTicks[idx] += exclusive;
            stackDepth = token;
            if (token > 0)
                scopeStack[token - 1].ChildTicks += total;
        }

        public static void IncrementSimTicks() => curSimTicks++;

        public static void SetFrameCounters(int unitCount, bool isHost)
        {
            curUnitCount = unitCount;
            curIsHost = isHost;
        }

        public static void SetVfxCounters(int activeEffects, int draws, int particles, bool refract, int lights, bool sheetUploaded)
        {
            curVfxEffects = activeEffects;
            curVfxDraws = draws;
            curVfxParticles = particles;
            curVfxRefract = refract;
            curVfxLights = lights;
            if (sheetUploaded) curVfxSheetUpload = true;
        }

        public static void SetNetSnapshotCounters(int rawBytes, int compressedBytes, int chunks, bool starving)
        {
            if (rawBytes > 0)
            {
                curSnapRawBytes = rawBytes;
                curSnapCompBytes = compressedBytes;
                curSnapChunks = chunks;
            }
            if (starving) curNetStarving = true;
        }

        public static void SetNetStarving(bool starving)
        {
            if (starving) curNetStarving = true;
        }

        /// <summary>Finalizes the current frame, updates rolling averages, and records a spike if frameMs >= 20 ms.</summary>
        public static void EndFrame(float frameMs, float gpuMs, float elapsedSec, bool ignoreSpike)
        {
            stackDepth = 0;

            int g0 = GC.CollectionCount(0);
            int g1 = GC.CollectionCount(1);
            int g2 = GC.CollectionCount(2);
            long mem = GC.GetTotalMemory(false);
            int d0 = 0, d1 = 0, d2 = 0, allocKb = 0;
            if (gcInitialized)
            {
                d0 = Math.Max(0, g0 - lastGc0);
                d1 = Math.Max(0, g1 - lastGc1);
                d2 = Math.Max(0, g2 - lastGc2);
                long dMem = mem - lastManagedBytes;
                if (dMem > 0) allocKb = (int)Math.Min(int.MaxValue, dMem >> 10);
            }
            gcInitialized = true;
            lastGc0 = g0;
            lastGc1 = g1;
            lastGc2 = g2;
            lastManagedBytes = mem;

            float simMs = (float)(curScopeTicks[(int)PerfScope.Sim] * TicksToMs);
            float netWriteMs = (float)(curScopeTicks[(int)PerfScope.NetWrite] * TicksToMs);
            float netReadMs = (float)(curScopeTicks[(int)PerfScope.NetRead] * TicksToMs);
            float unitsMs = (float)(curScopeTicks[(int)PerfScope.Units] * TicksToMs);
            float fowMs = (float)(curScopeTicks[(int)PerfScope.FoW] * TicksToMs);
            float vfxStepMs = (float)(curScopeTicks[(int)PerfScope.VfxStep] * TicksToMs);
            float vfxDrawMs = (float)(curScopeTicks[(int)PerfScope.VfxDraw] * TicksToMs);
            float hudMs = (float)(curScopeTicks[(int)PerfScope.Hud] * TicksToMs);
            float mapMs = (float)(curScopeTicks[(int)PerfScope.Map] * TicksToMs);
            Array.Clear(curScopeTicks, 0, ScopeCount);

            float trackedSum = simMs + netWriteMs + netReadMs + unitsMs + fowMs + vfxStepMs + vfxDrawMs + hudMs + mapMs;
            float otherMs = Math.Max(0f, frameMs - trackedSum);

            lastUnitCount = curUnitCount;
            lastVfxEffects = curVfxEffects;
            lastVfxDraws = curVfxDraws;
            lastVfxParticles = curVfxParticles;
            lastVfxLights = curVfxLights;
            lastVfxRefract = curVfxRefract;
            lastIsHost = curIsHost;
            lastSnapRawBytes = curSnapRawBytes;
            lastSnapCompBytes = curSnapCompBytes;
            lastSnapChunks = curSnapChunks;
            lastNetStarving = curNetStarving;
            lastGc0Delta = d0;
            lastGc1Delta = d1;
            lastGc2Delta = d2;

            if (!ignoreSpike && frameMs > 0f && frameMs < FreezeThresholdMs)
            {
                const float alpha = 0.05f;
                if (!hasAvg)
                {
                    hasAvg = true;
                    avgFrameMs = frameMs;
                    avgGpuMs = gpuMs > 0f ? gpuMs : 0f;
                    avgOtherMs = otherMs;
                    avgScopeMs[(int)PerfScope.Sim] = simMs;
                    avgScopeMs[(int)PerfScope.NetWrite] = netWriteMs;
                    avgScopeMs[(int)PerfScope.NetRead] = netReadMs;
                    avgScopeMs[(int)PerfScope.Units] = unitsMs;
                    avgScopeMs[(int)PerfScope.FoW] = fowMs;
                    avgScopeMs[(int)PerfScope.VfxStep] = vfxStepMs;
                    avgScopeMs[(int)PerfScope.VfxDraw] = vfxDrawMs;
                    avgScopeMs[(int)PerfScope.Hud] = hudMs;
                    avgScopeMs[(int)PerfScope.Map] = mapMs;
                }
                else
                {
                    avgFrameMs += (frameMs - avgFrameMs) * alpha;
                    if (gpuMs > 0f) avgGpuMs += (gpuMs - avgGpuMs) * alpha;
                    avgOtherMs += (otherMs - avgOtherMs) * alpha;
                    avgScopeMs[(int)PerfScope.Sim] += (simMs - avgScopeMs[(int)PerfScope.Sim]) * alpha;
                    avgScopeMs[(int)PerfScope.NetWrite] += (netWriteMs - avgScopeMs[(int)PerfScope.NetWrite]) * alpha;
                    avgScopeMs[(int)PerfScope.NetRead] += (netReadMs - avgScopeMs[(int)PerfScope.NetRead]) * alpha;
                    avgScopeMs[(int)PerfScope.Units] += (unitsMs - avgScopeMs[(int)PerfScope.Units]) * alpha;
                    avgScopeMs[(int)PerfScope.FoW] += (fowMs - avgScopeMs[(int)PerfScope.FoW]) * alpha;
                    avgScopeMs[(int)PerfScope.VfxStep] += (vfxStepMs - avgScopeMs[(int)PerfScope.VfxStep]) * alpha;
                    avgScopeMs[(int)PerfScope.VfxDraw] += (vfxDrawMs - avgScopeMs[(int)PerfScope.VfxDraw]) * alpha;
                    avgScopeMs[(int)PerfScope.Hud] += (hudMs - avgScopeMs[(int)PerfScope.Hud]) * alpha;
                    avgScopeMs[(int)PerfScope.Map] += (mapMs - avgScopeMs[(int)PerfScope.Map]) * alpha;
                }
            }

            if (!ignoreSpike && frameMs >= SpikeThresholdMs)
            {
                byte flags = 0;
                if (curVfxRefract) flags |= PerfSpikeSample.FlagRefract;
                if (curIsHost) flags |= PerfSpikeSample.FlagHost;
                if (curVfxSheetUpload) flags |= PerfSpikeSample.FlagSheetUpload;
                if (curNetStarving) flags |= PerfSpikeSample.FlagNetStarving;

                byte topBlame = ResolveTopBlame(simMs, netWriteMs, netReadMs, unitsMs, fowMs, vfxStepMs, vfxDrawMs, hudMs, mapMs, otherMs, gpuMs);
                var sample = new PerfSpikeSample
                {
                    ElapsedSec = elapsedSec,
                    FrameMs = frameMs,
                    GpuMs = gpuMs,
                    SimMs = simMs,
                    NetWriteMs = netWriteMs,
                    NetReadMs = netReadMs,
                    UnitsMs = unitsMs,
                    FoWMs = fowMs,
                    VfxStepMs = vfxStepMs,
                    VfxDrawMs = vfxDrawMs,
                    HudMs = hudMs,
                    MapMs = mapMs,
                    OtherMs = otherMs,
                    Gc0 = (short)Math.Min(short.MaxValue, d0),
                    Gc1 = (short)Math.Min(short.MaxValue, d1),
                    Gc2 = (short)Math.Min(short.MaxValue, d2),
                    AllocKb = allocKb,
                    SimTicks = (short)Math.Min(short.MaxValue, curSimTicks),
                    UnitCount = (short)Math.Min(short.MaxValue, curUnitCount),
                    VfxEffects = (short)Math.Min(short.MaxValue, curVfxEffects),
                    VfxDraws = (short)Math.Min(short.MaxValue, curVfxDraws),
                    VfxLights = (short)Math.Min(short.MaxValue, curVfxLights),
                    VfxParticles = curVfxParticles,
                    SnapRawBytes = curSnapRawBytes,
                    SnapCompBytes = curSnapCompBytes,
                    SnapChunks = (byte)Math.Clamp(curSnapChunks, 0, byte.MaxValue),
                    Flags = flags,
                    TopBlame = topBlame,
                };

                if (frameMs >= FreezeThresholdMs)
                {
                    freezeRing[freezeRingHead] = sample;
                    freezeRingHead = (freezeRingHead + 1) % FreezeRingCapacity;
                    if (freezeRingCount < FreezeRingCapacity) freezeRingCount++;
                    totalFreezes++;
                    if (!hasWorstFreeze || sample.FrameMs > worstFreeze.FrameMs)
                    {
                        hasWorstFreeze = true;
                        worstFreeze = sample;
                    }
                }
                else
                {
                    ring[ringHead] = sample;
                    ringHead = (ringHead + 1) % RingCapacity;
                    if (ringCount < RingCapacity) ringCount++;
                    totalSpikes++;
                    if (topBlame < BlameCount) blameCounts[topBlame]++;
                    if (!hasWorst || sample.FrameMs > worstSpike.FrameMs)
                    {
                        hasWorst = true;
                        worstSpike = sample;
                    }
                }
            }

            curSimTicks = 0;
            curVfxSheetUpload = false;
            curNetStarving = false;
        }

        static byte ResolveTopBlame(
            float sim, float netW, float netR, float units, float fow,
            float vfxS, float vfxD, float hud, float map, float other, float gpu)
        {
            byte best = (byte)PerfScope.Sim;
            float bestVal = sim;
            if (netW > bestVal) { bestVal = netW; best = (byte)PerfScope.NetWrite; }
            if (netR > bestVal) { bestVal = netR; best = (byte)PerfScope.NetRead; }
            if (units > bestVal) { bestVal = units; best = (byte)PerfScope.Units; }
            if (fow > bestVal) { bestVal = fow; best = (byte)PerfScope.FoW; }
            if (vfxS > bestVal) { bestVal = vfxS; best = (byte)PerfScope.VfxStep; }
            if (vfxD > bestVal) { bestVal = vfxD; best = (byte)PerfScope.VfxDraw; }
            if (hud > bestVal) { bestVal = hud; best = (byte)PerfScope.Hud; }
            if (map > bestVal) { bestVal = map; best = (byte)PerfScope.Map; }
            // Attribute to GPU when GPU time dominates tracked CPU work and Other/Present waited on GPU.
            if (gpu > bestVal && gpu >= other * 0.7f)
                return BlameGpu;
            if (other > bestVal)
                return BlameOther;
            return best;
        }

        public static string BlameName(byte blame) => blame switch
        {
            (byte)PerfScope.Sim => "Sim",
            (byte)PerfScope.NetWrite => "NetW",
            (byte)PerfScope.NetRead => "NetR",
            (byte)PerfScope.Units => "Units",
            (byte)PerfScope.FoW => "FoW",
            (byte)PerfScope.VfxStep => "VfxStep",
            (byte)PerfScope.VfxDraw => "VfxDraw",
            (byte)PerfScope.Hud => "Hud",
            (byte)PerfScope.Map => "Map",
            BlameOther => "Other/Render/GC",
            BlameGpu => "GPU",
            _ => "?",
        };

        public static void Reset()
        {
            stackDepth = 0;
            Array.Clear(curScopeTicks, 0, ScopeCount);
            Array.Clear(avgScopeMs, 0, ScopeCount);
            Array.Clear(blameCounts, 0, BlameCount);
            ringHead = 0;
            ringCount = 0;
            hasWorst = false;
            worstSpike = default;
            freezeRingHead = 0;
            freezeRingCount = 0;
            hasWorstFreeze = false;
            worstFreeze = default;
            totalSpikes = 0;
            totalFreezes = 0;
            avgFrameMs = 0f;
            avgGpuMs = 0f;
            avgOtherMs = 0f;
            hasAvg = false;
            curSimTicks = 0;
            curVfxSheetUpload = false;
            curSnapRawBytes = 0;
            curSnapCompBytes = 0;
            curSnapChunks = 0;
            curNetStarving = false;
            lastSnapRawBytes = 0;
            lastSnapCompBytes = 0;
            lastSnapChunks = 0;
            lastNetStarving = false;
        }

        public static string FormatSpikeLine(in PerfSpikeSample s)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(160);
            int totalSec = Math.Max(0, (int)s.ElapsedSec);
            sb.Append('[').Append((totalSec / 60).ToString("00", inv)).Append(':').Append((totalSec % 60).ToString("00", inv)).Append("] ");
            sb.Append(s.FrameMs.ToString("0.0", inv)).Append("ms");
            if (s.GpuMs > 0.05f) sb.Append(" GPU:").Append(s.GpuMs.ToString("0.0", inv));
            sb.Append(" (").Append(BlameName(s.TopBlame)).Append(") |");

            AppendIfNotable(sb, "Sim", s.SimMs, inv);
            AppendIfNotable(sb, "NetW", s.NetWriteMs, inv);
            AppendIfNotable(sb, "NetR", s.NetReadMs, inv);
            AppendIfNotable(sb, "Units", s.UnitsMs, inv);
            AppendIfNotable(sb, "FoW", s.FoWMs, inv);
            AppendIfNotable(sb, "VfxS", s.VfxStepMs, inv);
            AppendIfNotable(sb, "VfxD", s.VfxDrawMs, inv);
            AppendIfNotable(sb, "Hud", s.HudMs, inv);
            AppendIfNotable(sb, "Map", s.MapMs, inv);
            AppendIfNotable(sb, "Other", s.OtherMs, inv);

            if (s.Gc0 + s.Gc1 + s.Gc2 > 0)
                sb.Append(" | GC:").Append(s.Gc0).Append('/').Append(s.Gc1).Append('/').Append(s.Gc2);
            if (s.AllocKb >= 128)
                sb.Append(" +").Append(s.AllocKb).Append("KB");
            if (s.SimTicks > 1)
                sb.Append(" x").Append(s.SimTicks).Append("tick");
            sb.Append(" | u:").Append(s.UnitCount).Append(" dc:").Append(s.VfxDraws).Append(" p:").Append(s.VfxParticles);
            if (s.VfxLights > 0) sb.Append(" lt:").Append(s.VfxLights);
            if (s.SnapCompBytes > 0) sb.Append(" snap:").Append(s.SnapCompBytes).Append("B/").Append(s.SnapChunks).Append('c');
            if (s.IsNetStarving) sb.Append(" STARVE");
            if (s.HasRefract) sb.Append(" REFRACT");
            if (s.HadSheetUpload) sb.Append(" SHEET");
            return sb.ToString();
        }

        static void AppendIfNotable(StringBuilder sb, string label, float ms, CultureInfo inv)
        {
            if (ms < 1.0f) return;
            sb.Append(' ').Append(label).Append(':').Append(ms.ToString("0.0", inv));
        }

        public static string BuildReport()
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(1024);
            sb.AppendLine($"=== FBT Perf Spikes (>{SpikeThresholdMs:0} ms) | Role: {(lastIsHost ? "HOST" : "CLIENT")} ===");
            sb.Append("Avg: Frame=").Append(avgFrameMs.ToString("0.0", inv)).Append("ms");
            if (avgGpuMs > 0.05f) sb.Append(" GPU=").Append(avgGpuMs.ToString("0.0", inv)).Append("ms");
            sb.Append(" | Sim=").Append(avgScopeMs[(int)PerfScope.Sim].ToString("0.0", inv))
              .Append(" NetW=").Append(avgScopeMs[(int)PerfScope.NetWrite].ToString("0.0", inv))
              .Append(" NetR=").Append(avgScopeMs[(int)PerfScope.NetRead].ToString("0.0", inv))
              .Append(" Units=").Append(avgScopeMs[(int)PerfScope.Units].ToString("0.0", inv))
              .Append(" FoW=").Append(avgScopeMs[(int)PerfScope.FoW].ToString("0.0", inv))
              .Append(" VfxS=").Append(avgScopeMs[(int)PerfScope.VfxStep].ToString("0.0", inv))
              .Append(" VfxD=").Append(avgScopeMs[(int)PerfScope.VfxDraw].ToString("0.0", inv))
              .Append(" Hud=").Append(avgScopeMs[(int)PerfScope.Hud].ToString("0.0", inv))
              .Append(" Map=").Append(avgScopeMs[(int)PerfScope.Map].ToString("0.0", inv))
              .Append(" Other=").Append(avgOtherMs.ToString("0.0", inv))
              .AppendLine();

            sb.Append("Spikes >20ms: ").Append(totalSpikes).Append(" | Freezes >=500ms: ").Append(totalFreezes);
            if (totalSpikes > 0)
            {
                sb.Append(" | Blame:");
                for (int i = 0; i < BlameCount; i++)
                    if (blameCounts[i] > 0) sb.Append(' ').Append(BlameName((byte)i)).Append('=').Append(blameCounts[i]);
            }
            sb.AppendLine();

            if (hasWorst)
                sb.Append("Worst: ").AppendLine(FormatSpikeLine(in worstSpike));

            if (hasWorstFreeze)
                sb.Append("Worst freeze: ").AppendLine(FormatSpikeLine(in worstFreeze));

            if (freezeRingCount > 0)
            {
                sb.AppendLine($"Recent freezes (>={FreezeThresholdMs:0}ms, newest first):");
                for (int i = 0; i < freezeRingCount; i++)
                {
                    var f = GetRecentFreeze(i);
                    sb.Append("  ").AppendLine(FormatSpikeLine(in f));
                }
            }

            int count = Math.Min(ringCount, 16);
            if (count > 0)
            {
                sb.AppendLine("Recent spikes (newest first):");
                for (int i = 0; i < count; i++)
                {
                    var s = GetRecentSpike(i);
                    sb.Append("  ").AppendLine(FormatSpikeLine(in s));
                }
            }
            return sb.ToString();
        }
    }
}
