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
        /// <summary>1/4 s of frames (~250 ms): covers 150 ms RTT + multi-packet loss bursts within 1 MTU (~500 B).</summary>
        public const int MaxFrames = Simulation.TickRate / 4;
        const int FrameBytes = 4 + 1 + 8 + 4 + 4 + 4 + 8;
        const byte MasterFlag = 0x80;
        const byte NoCancelFlag = 0x40;
        const byte VectorFlag = 0x20;
        const byte KindMask = 0x1F;

        /// <param name="frames">Oldest first; the last <see cref="MaxFrames"/> are written.</param>
        public static byte[] Write(IReadOnlyList<InputFrame> frames)
        {
            int start = Math.Max(0, frames.Count - MaxFrames);
            int count = frames.Count - start;
            var buffer = new byte[1 + count * FrameBytes];
            buffer[0] = (byte)count;
            int at = 1;
            var span = buffer.AsSpan();
            for (int i = start; i < frames.Count; i++)
            {
                var f = frames[i];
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
                BinaryPrimitives.WriteInt64LittleEndian(span.Slice(at, 8), BitConverter.DoubleToInt64Bits(f.ViewTick)); at += 8;
            }
            return buffer;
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
                if (kind > OrderKind.Aim || (kind == OrderKind.None && (forMaster || noCancel || isVector))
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
                double viewTick = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(span.Slice(at, 8))); at += 8;
                into.Add(new InputFrame(seq, new Order(kind, new Vector2(px, py), ability, target, angle, forMaster, noCancel, isVector), viewTick));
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
        /// <summary>
        /// The server sends a snapshot every tick (60 Hz) so remote interpolation needs only 1 tick of baseline
        /// delay and rewind history hydration stays exact per tick.
        /// </summary>
        public const int TicksPerSnapshot = Simulation.TickRate / 60;

        /// <summary>Reads the snapshot tick from a chunk header without allocating; false if malformed.</summary>
        public static bool TryReadTick(byte[] chunk, out long tick)
        {
            if (chunk == null || chunk.Length < HeaderBytes) { tick = -1; return false; }
            tick = BinaryPrimitives.ReadInt64LittleEndian(chunk);
            return chunk[9] > 0 && chunk[8] < chunk[9];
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

        public static void Split(byte[] stateBuffer, int stateLength, int maxChunk, List<byte[]> into)
        {
            if (stateBuffer == null) throw new ArgumentNullException(nameof(stateBuffer));
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            int payload = maxChunk - HeaderBytes;
            if (payload <= 0) throw new ArgumentOutOfRangeException(nameof(maxChunk));
            if (stateLength < 8 || stateLength > stateBuffer.Length)
                throw new ArgumentOutOfRangeException(nameof(stateLength));
            int count = Math.Max(1, (stateLength + payload - 1) / payload);
            if (count > byte.MaxValue) throw new InvalidOperationException($"Snapshot of {stateLength} bytes needs {count} chunks.");
            if (into.Capacity < count) into.Capacity = count;
            long tick = BinaryPrimitives.ReadInt64LittleEndian(stateBuffer.AsSpan(0, 8));
            for (int i = 0; i < count; i++)
            {
                int offset = i * payload;
                int length = Math.Min(payload, stateLength - offset);
                var chunk = new byte[HeaderBytes + length];
                BinaryPrimitives.WriteInt64LittleEndian(chunk, tick);
                chunk[8] = (byte)i;
                chunk[9] = (byte)count;
                Buffer.BlockCopy(stateBuffer, offset, chunk, HeaderBytes, length);
                into.Add(chunk);
            }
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
            public byte[][] Parts;
            public int Received;
            public uint Sequence;
        }

        readonly SortedDictionary<long, Partial> partials = new SortedDictionary<long, Partial>();
        long completed = -1;
        uint completedSeq;

        public long CompletedTick => completed;

        /// <summary>Allows reassembling a same-tick snapshot when out-of-band control metadata (e.g. OwnUnit) changed.</summary>
        public void AllowRetransmit(long tick)
        {
            if (tick >= 0 && completed == tick && !partials.ContainsKey(tick))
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
            int index = chunk[8], count = chunk[9];
            if (count == 0 || index >= count || tick < completed) return null;
            if (tick == completed && (snapshotSeq == 0 || (int)(snapshotSeq - completedSeq) <= 0)) return null;
            if (count == 1)
            {
                accepted = true;
                completed = tick;
                completedSeq = snapshotSeq;
                while (partials.Count > 0 && FirstKey() <= tick) partials.Remove(FirstKey());
                int singleLen = chunk.Length - SnapshotChunks.HeaderBytes;
                var singleState = new byte[singleLen];
                Buffer.BlockCopy(chunk, SnapshotChunks.HeaderBytes, singleState, 0, singleLen);
                return singleState;
            }
            if (!partials.TryGetValue(tick, out var partial))
            {
                partials.Add(tick, partial = new Partial { Parts = new byte[count][], Sequence = snapshotSeq });
                while (partials.Count > MaxPartial) partials.Remove(FirstKey());
                if (!partials.ContainsKey(tick)) return null;
            }
            else if (snapshotSeq != 0 && partial.Sequence != snapshotSeq)
            {
                // Newer broadcast on the same tick replaces stale partial chunks so different world states never splice.
                if (partial.Sequence != 0 && (int)(snapshotSeq - partial.Sequence) < 0) return null;
                partial.Parts = new byte[count][];
                partial.Received = 0;
                partial.Sequence = snapshotSeq;
            }
            var parts = partial.Parts;
            if (parts.Length != count || parts[index] != null) return null;
            accepted = true;
            parts[index] = chunk;
            if (++partial.Received < count) return null;

            completed = tick;
            completedSeq = snapshotSeq;
            // Older unfinished snapshots can no longer be used.
            while (partials.Count > 0 && FirstKey() <= tick) partials.Remove(FirstKey());
            int length = 0;
            foreach (var p in parts) length += p.Length - SnapshotChunks.HeaderBytes;
            var state = new byte[length];
            int at = 0;
            foreach (var p in parts)
            {
                Buffer.BlockCopy(p, SnapshotChunks.HeaderBytes, state, at, p.Length - SnapshotChunks.HeaderBytes);
                at += p.Length - SnapshotChunks.HeaderBytes;
            }
            return state;
        }

        long FirstKey()
        {
            foreach (var k in partials.Keys) return k;
            return long.MaxValue;
        }
    }
}
