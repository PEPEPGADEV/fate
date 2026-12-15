using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // Wire formats for the unreliable channel: nothing waits for a lost packet, the next one covers it.

    /// <summary>
    /// Client → server, every tick: the newest input frames not yet acked (up to <see cref="MaxFrames"/>), so a
    /// lost packet's frames arrive with the next one. The server keeps the frames it has not queued yet.
    /// </summary>
    public static class InputPacket
    {
        /// <summary>24 frames (~400 ms at 60 Hz continuous moves, ~601 B): covers high RTT + loss bursts well inside 1 MTU.</summary>
        public const int MaxFrames = 24;
        const int FrameBytes = 4 + 1 + 8 + 4 + 4 + 4;
        const byte MasterFlag = 0x80;
        const byte NoCancelFlag = 0x40;
        const byte VectorFlag = 0x20;
        const byte KindMask = 0x1F;

        /// <summary>True for discrete player actions that must never be dropped or overwritten by continuous Move/Aim/None frames.</summary>
        internal static bool IsDiscreteOrder(OrderKind k) =>
            k != OrderKind.None && k != OrderKind.Move && k != OrderKind.Aim;

        /// <summary>Exact encoded byte length of <paramref name="frames"/> (capped at <see cref="MaxFrames"/>).</summary>
        public static int EncodedLength(IReadOnlyList<InputFrame> frames) =>
            1 + Math.Min(frames.Count, MaxFrames) * FrameBytes;

        /// <param name="frames">Oldest first; up to <see cref="MaxFrames"/> are written, prioritizing discrete orders over continuous frames.</param>
        public static byte[] Write(IReadOnlyList<InputFrame> frames)
        {
            var buffer = new byte[EncodedLength(frames)];
            WriteTo(frames, buffer);
            return buffer;
        }

        /// <summary>
        /// Writes up to <see cref="MaxFrames"/> frames into a caller-supplied buffer of at least <see cref="EncodedLength"/> bytes.
        /// When <paramref name="frames"/> exceeds <see cref="MaxFrames"/>, discrete orders in the newest 64 frames are
        /// selected first (zero-allocation bitmask) and remaining slots are filled with the newest continuous frames,
        /// emitted in ascending sequence order.
        /// </summary>
        public static void WriteTo(IReadOnlyList<InputFrame> frames, byte[] destination)
        {
            int count = Math.Min(frames.Count, MaxFrames);
            int expectedLen = 1 + count * FrameBytes;
            if (destination == null || destination.Length < expectedLen)
                throw new ArgumentException($"Destination buffer must be at least {expectedLen} bytes.", nameof(destination));
            destination[0] = (byte)count;
            int at = 1;
            var span = destination.AsSpan();
            if (frames.Count <= MaxFrames)
            {
                for (int i = 0; i < frames.Count; i++)
                    WriteFrame(span, ref at, frames[i]);
                return;
            }

            int windowStart = Math.Max(0, frames.Count - 64);
            int windowLen = frames.Count - windowStart;
            ulong selectedMask = 0;
            int selected = 0;
            for (int i = windowLen - 1; i >= 0 && selected < MaxFrames; i--)
            {
                if (!IsDiscreteOrder(frames[windowStart + i].Order.Kind)) continue;
                selectedMask |= 1UL << i;
                selected++;
            }
            for (int i = windowLen - 1; i >= 0 && selected < MaxFrames; i--)
            {
                ulong bit = 1UL << i;
                if ((selectedMask & bit) != 0) continue;
                selectedMask |= bit;
                selected++;
            }
            for (int i = 0; i < windowLen; i++)
            {
                if ((selectedMask & (1UL << i)) != 0)
                    WriteFrame(span, ref at, frames[windowStart + i]);
            }
        }

        static void WriteFrame(Span<byte> span, ref int at, in InputFrame f)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(at, 4), f.Seq); at += 4;
            byte kindByte = (byte)f.Order.Kind;
            if (f.Order.Kind != OrderKind.None)
            {
                if (f.Order.ForMaster) kindByte |= MasterFlag;
                if (f.Order.NoCancel && f.Order.Kind != OrderKind.Stop) kindByte |= NoCancelFlag;
                if (f.Order.IsVector && f.Order.Kind == OrderKind.Cast) kindByte |= VectorFlag;
            }
            span[at++] = kindByte;
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(f.Order.Point.X)); at += 4;
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(f.Order.Point.Y)); at += 4;
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), f.Order.AbilityIndex); at += 4;
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), f.Order.TargetUnitId); at += 4;
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(f.Order.Angle)); at += 4;
        }

        /// <summary>Client data: false for a malformed packet. Order values are validated later by Simulation.Apply.</summary>
        public static bool TryRead(byte[] bytes, List<InputFrame> into)
        {
            into.Clear();
            if (bytes == null || bytes.Length < 1) return false;
            int count = bytes[0];
            if (count > MaxFrames || bytes.Length != 1 + count * FrameBytes) return false;
            var span = bytes.AsSpan();
            int at = 1;
            for (int i = 0; i < count; i++)
            {
                uint seq = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(at, 4)); at += 4;
                byte rawKind = span[at++];
                bool forMaster = (rawKind & MasterFlag) != 0;
                bool noCancel = (rawKind & NoCancelFlag) != 0;
                bool isVector = (rawKind & VectorFlag) != 0;
                var kind = (OrderKind)(rawKind & KindMask);
                if (kind > OrderKind.WeaponSwitch || (kind == OrderKind.None && (forMaster || noCancel || isVector))
                    || (kind == OrderKind.Stop && noCancel) || (isVector && kind != OrderKind.Cast))
                {
                    into.Clear();
                    return false;
                }
                float px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                float py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                int ability = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4)); at += 4;
                int target = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4)); at += 4;
                float angle = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                into.Add(new InputFrame(seq, new Order(kind, new Vector2(px, py), ability, target, angle, forMaster, noCancel, isVector)));
            }
            return true;
        }
    }

    /// <summary>
    /// Server → client: a snapshot cut into chunks that each fit one unreliable packet (FishNet sends anything over
    /// the MTU on the reliable channel instead). Chunk: tick (8), index (1), count (1), then a slice of the state.
    /// </summary>
    public static class SnapshotChunks
    {
        public const int HeaderBytes = 10;
        internal const byte CompressedFlag = 0x80;
        internal const byte CountMask = 0x7F;
        const int MaxChunkPoolSize = 64;
        /// <summary>
        /// The server sends a snapshot every tick (60 Hz) so remote interpolation needs only 1 tick of baseline
        /// delay.
        /// </summary>
        public const int TicksPerSnapshot = Simulation.TickRate / 60;

        /// <summary>Reads the snapshot tick from a chunk header without allocating; false if malformed.</summary>
        public static bool TryReadTick(byte[] chunk, out long tick)
        {
            if (chunk == null || chunk.Length < HeaderBytes) { tick = -1; return false; }
            tick = BinaryPrimitives.ReadInt64LittleEndian(chunk);
            int count = chunk[9] & CountMask;
            return count > 0 && chunk[8] < count;
        }

        /// <param name="state">Simulation.WriteState bytes: they start with the tick.</param>
        /// <param name="maxChunk">Largest chunk, header included.</param>
        public static List<byte[]> Split(byte[] state, int maxChunk)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var chunks = new List<byte[]>();
            Split(state, state.Length, maxChunk, chunks);
            return chunks;
        }

        public static void Split(byte[] stateBuffer, int stateLength, int maxChunk, List<byte[]> into) =>
            Split(stateBuffer, stateLength, maxChunk, into, chunkPool: null, compressor: null);

        /// <summary>
        /// Splits snapshot bytes into chunks. When <paramref name="chunkPool"/> is provided, exact-length chunk
        /// buffers are reused across calls; callers must consume/serialize all chunks before the next call.
        /// When <paramref name="compressor"/> is provided, the payload is LZ4-compressed if it shrinks.
        /// </summary>
        public static void Split(byte[] stateBuffer, int stateLength, int maxChunk, List<byte[]> into, List<byte[]> chunkPool, SnapshotCompressor compressor = null)
        {
            if (stateBuffer == null) throw new ArgumentNullException(nameof(stateBuffer));
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            int payload = maxChunk - HeaderBytes;
            if (payload <= 0) throw new ArgumentOutOfRangeException(nameof(maxChunk));
            if (stateLength < 8 || stateLength > stateBuffer.Length)
                throw new ArgumentOutOfRangeException(nameof(stateLength));

            long tick = BinaryPrimitives.ReadInt64LittleEndian(stateBuffer.AsSpan(0, 8));
            byte[] srcBuffer = stateBuffer;
            int srcLength = stateLength;
            byte countFlags = 0;
            if (compressor != null && compressor.TryCompress(stateBuffer, stateLength, out var compressed, out int compressedLen))
            {
                srcBuffer = compressed;
                srcLength = compressedLen;
                countFlags = CompressedFlag;
            }

            int count = Math.Max(1, (srcLength + payload - 1) / payload);
            if (count > CountMask) throw new InvalidOperationException($"Snapshot of {srcLength} bytes needs {count} chunks.");
            if (into.Capacity < count) into.Capacity = count;
            for (int i = 0; i < count; i++)
            {
                int offset = i * payload;
                int length = Math.Min(payload, srcLength - offset);
                int chunkSize = HeaderBytes + length;
                byte[] chunk = chunkPool != null ? RentExactChunk(chunkPool, i, chunkSize) : new byte[chunkSize];
                BinaryPrimitives.WriteInt64LittleEndian(chunk, tick);
                chunk[8] = (byte)i;
                chunk[9] = (byte)(count | countFlags);
                Buffer.BlockCopy(srcBuffer, offset, chunk, HeaderBytes, length);
                into.Add(chunk);
            }
        }

        // Keeps exact-length chunk arrays in chunkPool with a bounded tail LRU cache so fluctuating
        // LZ4 last-chunk sizes hit cached arrays instead of allocating a new byte[] every tick.
        static byte[] RentExactChunk(List<byte[]> pool, int slot, int chunkSize)
        {
            if (slot < pool.Count)
            {
                var current = pool[slot];
                if (current != null && current.Length == chunkSize)
                    return current;
                for (int j = slot + 1; j < pool.Count; j++)
                {
                    var cand = pool[j];
                    if (cand != null && cand.Length == chunkSize)
                    {
                        pool[j] = current;
                        pool[slot] = cand;
                        return cand;
                    }
                }
                var fresh = new byte[chunkSize];
                pool[slot] = fresh;
                if (current != null)
                {
                    int insertAt = slot + 1;
                    if (pool.Count < MaxChunkPoolSize)
                    {
                        pool.Insert(insertAt, current);
                    }
                    else if (insertAt < pool.Count)
                    {
                        for (int k = pool.Count - 1; k > insertAt; k--)
                            pool[k] = pool[k - 1];
                        pool[insertAt] = current;
                    }
                }
                return fresh;
            }
            while (pool.Count < slot) pool.Add(null);
            var added = new byte[chunkSize];
            pool.Add(added);
            return added;
        }
    }

    /// <summary>
    /// Client: rebuilds snapshots from chunks that may arrive lost, doubled or out of order. Up to
    /// <see cref="MaxPartial"/> ticks assemble at once, so a newer snapshot overtaking an older one does not lose it;
    /// a snapshot completes only if it is newer than the last one completed.
    /// </summary>
    public sealed class SnapshotAssembler
    {
        /// <summary>Unfinished snapshots kept (~100 ms of reordering at 60 Hz); past it the oldest is given up.</summary>
        public const int MaxPartial = 6;

        sealed class Partial
        {
            public long Tick;
            public byte[][] Parts;
            public int Count;
            public int Received;
            public uint Sequence;
            public bool Compressed;
        }

        // Fixed-capacity sorted active slots + free pool (at most MaxPartial entries, zero per-snapshot node/array churn).
        readonly Partial[] active = new Partial[MaxPartial];
        readonly Partial[] freePool = new Partial[MaxPartial];
        byte[] assembleScratch;
        int activeCount;
        int freeCount;
        long completed = -1;
        uint completedSeq;

        public long CompletedTick => completed;

        /// <summary>Allows reassembling a same-tick snapshot when out-of-band control metadata (e.g. OwnUnit) changed.</summary>
        public void AllowRetransmit(long tick)
        {
            if (tick >= 0 && completed == tick && FindPartialIndex(tick) < 0)
                completed = tick - 1;
        }

        /// <summary>The whole snapshot when this chunk completes it, else null.</summary>
        public byte[] Add(byte[] chunk, uint snapshotSeq = 0) => Add(chunk, snapshotSeq, out _);

        /// <summary>The whole snapshot when this chunk completes it, else null. <paramref name="accepted"/> is true only if this chunk was not stale/duplicate/malformed.</summary>
        public byte[] Add(byte[] chunk, uint snapshotSeq, out bool accepted)
        {
            accepted = false;
            if (chunk == null || chunk.Length < SnapshotChunks.HeaderBytes) return null;
            long tick = BinaryPrimitives.ReadInt64LittleEndian(chunk);
            int index = chunk[8];
            bool compressed = (chunk[9] & SnapshotChunks.CompressedFlag) != 0;
            int count = chunk[9] & SnapshotChunks.CountMask;
            if (count == 0 || index >= count || tick < completed) return null;
            if (tick == completed && (snapshotSeq == 0 || (int)(snapshotSeq - completedSeq) <= 0)) return null;
            if (count == 1)
            {
                int singleLen = chunk.Length - SnapshotChunks.HeaderBytes;
                byte[] singleState;
                if (compressed)
                {
                    if (!SnapshotCompressor.TryDecompress(chunk, SnapshotChunks.HeaderBytes, singleLen, out singleState)
                        || BinaryPrimitives.ReadInt64LittleEndian(singleState) != tick)
                        return null;
                }
                else
                {
                    singleState = new byte[singleLen];
                    Buffer.BlockCopy(chunk, SnapshotChunks.HeaderBytes, singleState, 0, singleLen);
                }
                accepted = true;
                completed = tick;
                completedSeq = snapshotSeq;
                PruneThrough(tick);
                return singleState;
            }
            int slot = FindPartialIndex(tick);
            Partial partial;
            if (slot < 0)
            {
                if (activeCount == MaxPartial)
                {
                    if (tick < active[0].Tick) return null;
                    ReleasePartial(active[0]);
                    for (int i = 1; i < activeCount; i++) active[i - 1] = active[i];
                    active[--activeCount] = null;
                }
                partial = RentPartial(tick, count, snapshotSeq, compressed);
                int insertAt = activeCount;
                while (insertAt > 0 && active[insertAt - 1].Tick > tick)
                {
                    active[insertAt] = active[insertAt - 1];
                    insertAt--;
                }
                active[insertAt] = partial;
                activeCount++;
            }
            else
            {
                partial = active[slot];
                if (snapshotSeq != 0 && partial.Sequence != snapshotSeq)
                {
                    // Newer broadcast on the same tick replaces stale partial chunks so different world states never splice.
                    if (partial.Sequence != 0 && (int)(snapshotSeq - partial.Sequence) < 0) return null;
                    if (partial.Parts != null && partial.Count > 0) Array.Clear(partial.Parts, 0, partial.Count);
                    if (partial.Parts == null || partial.Parts.Length < count) partial.Parts = new byte[count][];
                    partial.Count = count;
                    partial.Received = 0;
                    partial.Sequence = snapshotSeq;
                    partial.Compressed = compressed;
                }
            }
            var parts = partial.Parts;
            if (partial.Count != count || partial.Compressed != compressed || parts[index] != null) return null;
            accepted = true;
            parts[index] = chunk;
            if (++partial.Received < count) return null;

            int length = 0;
            for (int i = 0; i < count; i++) length += parts[i].Length - SnapshotChunks.HeaderBytes;
            byte[] target;
            if (compressed)
            {
                if (assembleScratch == null || assembleScratch.Length < length)
                    assembleScratch = new byte[Math.Max(length, assembleScratch != null ? assembleScratch.Length * 2 : 2048)];
                target = assembleScratch;
            }
            else
            {
                target = new byte[length];
            }
            int at = 0;
            for (int i = 0; i < count; i++)
            {
                var p = parts[i];
                int payloadLen = p.Length - SnapshotChunks.HeaderBytes;
                Buffer.BlockCopy(p, SnapshotChunks.HeaderBytes, target, at, payloadLen);
                at += payloadLen;
            }

            byte[] state = target;
            if (compressed)
            {
                if (!SnapshotCompressor.TryDecompress(target, 0, length, out state)
                    || BinaryPrimitives.ReadInt64LittleEndian(state) != tick)
                {
                    accepted = false;
                    PruneThrough(tick);
                    return null;
                }
            }

            completed = tick;
            completedSeq = snapshotSeq;
            // Older unfinished snapshots can no longer be used.
            PruneThrough(tick);
            return state;
        }

        int FindPartialIndex(long tick)
        {
            for (int i = 0; i < activeCount; i++)
                if (active[i].Tick == tick) return i;
            return -1;
        }

        Partial RentPartial(long tick, int count, uint sequence, bool compressed)
        {
            Partial p;
            if (freeCount > 0)
            {
                p = freePool[--freeCount];
                freePool[freeCount] = null;
            }
            else
            {
                p = new Partial();
            }
            if (p.Parts == null || p.Parts.Length < count)
                p.Parts = new byte[count][];
            p.Tick = tick;
            p.Count = count;
            p.Received = 0;
            p.Sequence = sequence;
            p.Compressed = compressed;
            return p;
        }

        void ReleasePartial(Partial p)
        {
            if (p.Parts != null && p.Count > 0)
                Array.Clear(p.Parts, 0, p.Count);
            p.Tick = -1;
            p.Count = 0;
            p.Received = 0;
            p.Sequence = 0;
            p.Compressed = false;
            if (freeCount < MaxPartial)
                freePool[freeCount++] = p;
        }

        void PruneThrough(long tick)
        {
            int removeCount = 0;
            while (removeCount < activeCount && active[removeCount].Tick <= tick)
            {
                ReleasePartial(active[removeCount]);
                removeCount++;
            }
            if (removeCount == 0) return;
            int remaining = activeCount - removeCount;
            for (int i = 0; i < remaining; i++) active[i] = active[i + removeCount];
            for (int i = remaining; i < activeCount; i++) active[i] = null;
            activeCount = remaining;
        }
    }
}
