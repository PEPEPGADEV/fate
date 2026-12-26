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
        /// <summary>24 frames (~400 ms at 60 Hz continuous moves, <= 601 B worst-case Casts): covers high RTT + loss bursts well inside 1 MTU.</summary>
        public const int MaxFrames = 24;
        /// <summary>Sub-tick fixed-point scale for wire <see cref="InputFrame.ViewTick"/> (1/16 tick = 1.04 ms precision inside the existing 4-byte Int32).</summary>
        public const int ViewTickScale = 16;
        const int MaxFrameBytes = 4 + 1 + 1 + 8 + 1 + 2 + 4 + 4; // Companion Cast: Seq(4) + Prefix(1) + Kind(1) + Point(8) + Ability(1) + Target(2) + Angle(4) + ViewTick(4) = 25 B
        /// <summary>Maximum encoded byte size of one <see cref="InputPacket"/>.</summary>
        public const int MaxEncodedBytes = 1 + MaxFrames * MaxFrameBytes;
        const byte MasterFlag = 0x80;
        const byte NoCancelFlag = 0x40;
        // On Cast: IsVector; on Move: first-person MoveFacing/StandFacing (carries AbilityIndex + Angle);
        // on AttackMove: AttackUnit (carries AbilityIndex + TargetUnitId); on Aim: hovered TargetUnitId. Forbidden on all other kinds.
        const byte ExtraFlag = 0x20;
        const byte KindMask = 0x1F;
        // 1-byte escape prefix emitted only on ForCompanion orders (0 extra bytes for normal Hero/Master frames).
        const byte CompanionPrefix = 0x1F;

        /// <summary>True for discrete player actions that must never be dropped or overwritten by continuous Move/Aim/None frames.</summary>
        internal static bool IsDiscreteOrder(OrderKind k) =>
            k != OrderKind.None && k != OrderKind.Move && k != OrderKind.Aim;

        static bool HasExtraFields(in Order o) => o.Kind switch
        {
            OrderKind.Cast => o.IsVector,
            OrderKind.Move => o.AbilityIndex != -1 || o.Angle != 0f,
            OrderKind.AttackMove => o.TargetUnitId != -1 || o.AbilityIndex != -1,
            OrderKind.Interact => o.AbilityIndex != -1,
            OrderKind.Aim => o.TargetUnitId != -1,
            _ => false,
        };

        static int FrameByteLength(in Order o) => (o.ForCompanion ? 1 : 0) + (o.Kind switch
        {
            OrderKind.None or OrderKind.Stop => 4 + 1 + 4, // 9 B
            OrderKind.WeaponSwitch or OrderKind.QteInput => 4 + 1 + 1 + 4, // 10 B
            OrderKind.Aim => HasExtraFields(o) ? (4 + 1 + 8 + 2 + 4) : (4 + 1 + 8 + 4), // 19 B / 17 B
            OrderKind.Interact => HasExtraFields(o) ? (4 + 1 + 8 + 1 + 4) : (4 + 1 + 8 + 4), // 18 B / 17 B
            OrderKind.RemoveZone => 4 + 1 + 8 + 4, // 17 B
            OrderKind.Move => HasExtraFields(o) ? (4 + 1 + 8 + 1 + 4 + 4) : (4 + 1 + 8 + 4), // 22 B / 17 B
            OrderKind.AttackMove => HasExtraFields(o) ? (4 + 1 + 8 + 1 + 2 + 4) : (4 + 1 + 8 + 4), // 20 B / 17 B
            OrderKind.ReleaseCast or OrderKind.DrawStroke => 4 + 1 + 8 + 1 + 4, // 18 B
            OrderKind.UseItem => 4 + 1 + 8 + 1 + 2 + 4, // 20 B
            OrderKind.Cast => 4 + 1 + 8 + 1 + 2 + 4 + 4, // 24 B
            _ => MaxFrameBytes - 1,
        });

        static ulong SelectWindowMask(IReadOnlyList<InputFrame> frames, out int windowStart, out int windowLen)
        {
            windowStart = Math.Max(0, frames.Count - 64);
            windowLen = frames.Count - windowStart;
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
            return selectedMask;
        }

        /// <summary>Exact encoded byte length of <paramref name="frames"/> (capped at <see cref="MaxFrames"/>).</summary>
        public static int EncodedLength(IReadOnlyList<InputFrame> frames)
        {
            int len = 1;
            if (frames.Count <= MaxFrames)
            {
                for (int i = 0; i < frames.Count; i++)
                    len += FrameByteLength(frames[i].Order);
                return len;
            }
            ulong mask = SelectWindowMask(frames, out int windowStart, out int windowLen);
            for (int i = 0; i < windowLen; i++)
                if ((mask & (1UL << i)) != 0)
                    len += FrameByteLength(frames[windowStart + i].Order);
            return len;
        }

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
            int expectedLen = EncodedLength(frames);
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

            ulong selectedMask = SelectWindowMask(frames, out int windowStart, out int windowLen);
            for (int i = 0; i < windowLen; i++)
            {
                if ((selectedMask & (1UL << i)) != 0)
                    WriteFrame(span, ref at, frames[windowStart + i]);
            }
        }

        static bool IsSupersededByNext(IReadOnlyList<InputFrame> frames, int index)
        {
            if (index + 1 >= frames.Count) return false;
            var cur = frames[index].Order;
            var k = cur.Kind;
            if ((k != OrderKind.Move && k != OrderKind.Aim) || cur.RequestsJump) return false;
            var next = frames[index + 1].Order;
            return next.Kind == k && next.ForMaster == cur.ForMaster && next.ForCompanion == cur.ForCompanion && next.NoCancel == cur.NoCancel;
        }

        /// <summary>
        /// Coalesces consecutive identical-kind continuous <see cref="OrderKind.Move"/>/<see cref="OrderKind.Aim"/> frames
        /// (matching <see cref="Order.ForMaster"/> and <see cref="Order.NoCancel"/>, preserving first-person jump requests and
        /// all discrete orders) to the newest sequence number, caps at <see cref="MaxFrames"/>, writes into
        /// <paramref name="destination"/>, and returns the exact byte count written.
        /// </summary>
        public static int WriteCoalescedTo(IReadOnlyList<InputFrame> frames, byte[] destination)
        {
            if (frames == null) throw new ArgumentNullException(nameof(frames));
            if (destination == null || destination.Length < 1)
                throw new ArgumentException("Destination buffer must be at least 1 byte.", nameof(destination));
            int n = frames.Count;
            if (n == 0)
            {
                destination[0] = 0;
                return 1;
            }

            // First count non-superseded frames; fast path when <= MaxFrames (typical steady state: 1-4 frames).
            int keptCount = 0;
            int totalBytes = 1;
            for (int i = 0; i < n; i++)
            {
                if (IsSupersededByNext(frames, i)) continue;
                keptCount++;
                totalBytes += FrameByteLength(frames[i].Order);
            }

            var span = destination.AsSpan();
            if (keptCount <= MaxFrames)
            {
                if (destination.Length < totalBytes)
                    throw new ArgumentException($"Destination buffer must be at least {totalBytes} bytes.", nameof(destination));
                span[0] = (byte)keptCount;
                int at = 1;
                for (int i = 0; i < n; i++)
                {
                    if (IsSupersededByNext(frames, i)) continue;
                    WriteFrame(span, ref at, frames[i]);
                }
                return at;
            }

            // Exceeds MaxFrames: select newest discrete frames first, then newest continuous frames (zero-alloc stack buffer).
            Span<int> chosen = stackalloc int[MaxFrames];
            int chosenCount = 0;
            for (int i = n - 1; i >= 0 && chosenCount < MaxFrames; i--)
            {
                if (IsSupersededByNext(frames, i)) continue;
                if (!IsDiscreteOrder(frames[i].Order.Kind)) continue;
                chosen[chosenCount++] = i;
            }
            for (int i = n - 1; i >= 0 && chosenCount < MaxFrames; i--)
            {
                if (IsSupersededByNext(frames, i)) continue;
                if (IsDiscreteOrder(frames[i].Order.Kind)) continue;
                chosen[chosenCount++] = i;
            }
            // Insertion sort <= 24 indices back into ascending sequence order.
            for (int i = 1; i < chosenCount; i++)
            {
                int key = chosen[i];
                int j = i - 1;
                while (j >= 0 && chosen[j] > key)
                {
                    chosen[j + 1] = chosen[j];
                    j--;
                }
                chosen[j + 1] = key;
            }

            int expectedLen = 1;
            for (int i = 0; i < chosenCount; i++)
                expectedLen += FrameByteLength(frames[chosen[i]].Order);
            if (destination.Length < expectedLen)
                throw new ArgumentException($"Destination buffer must be at least {expectedLen} bytes.", nameof(destination));
            span[0] = (byte)chosenCount;
            int outAt = 1;
            for (int i = 0; i < chosenCount; i++)
                WriteFrame(span, ref outAt, frames[chosen[i]]);
            return outAt;
        }

        static void WriteFrame(Span<byte> span, ref int at, in InputFrame f)
        {
            var o = f.Order;
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(at, 4), f.Seq); at += 4;
            if (o.ForCompanion && o.Kind != OrderKind.None)
                span[at++] = CompanionPrefix;
            byte kindByte = (byte)o.Kind;
            bool extra = HasExtraFields(o);
            if (o.Kind != OrderKind.None)
            {
                if (o.ForMaster) kindByte |= MasterFlag;
                if (o.NoCancel && o.Kind != OrderKind.Stop) kindByte |= NoCancelFlag;
                if (extra) kindByte |= ExtraFlag;
            }
            span[at++] = kindByte;
            switch (o.Kind)
            {
                case OrderKind.None:
                case OrderKind.Stop:
                    break;
                case OrderKind.WeaponSwitch:
                case OrderKind.QteInput:
                    span[at++] = (byte)(sbyte)o.AbilityIndex;
                    break;
                case OrderKind.Aim:
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.X)); at += 4;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.Y)); at += 4;
                    if (extra)
                    {
                        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(at, 2), (short)o.TargetUnitId); at += 2;
                    }
                    break;
                case OrderKind.RemoveZone:
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.X)); at += 4;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.Y)); at += 4;
                    break;
                case OrderKind.Interact:
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.X)); at += 4;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.Y)); at += 4;
                    if (extra)
                        span[at++] = (byte)(sbyte)o.AbilityIndex;
                    break;
                case OrderKind.Move:
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.X)); at += 4;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.Y)); at += 4;
                    if (extra)
                    {
                        span[at++] = (byte)(sbyte)o.AbilityIndex;
                        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Angle)); at += 4;
                    }
                    break;
                case OrderKind.AttackMove:
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.X)); at += 4;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.Y)); at += 4;
                    if (extra)
                    {
                        span[at++] = (byte)(sbyte)o.AbilityIndex;
                        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(at, 2), (short)o.TargetUnitId); at += 2;
                    }
                    break;
                case OrderKind.ReleaseCast:
                case OrderKind.DrawStroke:
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.X)); at += 4;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.Y)); at += 4;
                    span[at++] = (byte)(sbyte)o.AbilityIndex;
                    break;
                case OrderKind.UseItem:
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.X)); at += 4;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.Y)); at += 4;
                    span[at++] = (byte)(sbyte)o.AbilityIndex;
                    BinaryPrimitives.WriteInt16LittleEndian(span.Slice(at, 2), (short)o.TargetUnitId); at += 2;
                    break;
                case OrderKind.Cast:
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.X)); at += 4;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Point.Y)); at += 4;
                    span[at++] = (byte)(sbyte)o.AbilityIndex;
                    BinaryPrimitives.WriteInt16LittleEndian(span.Slice(at, 2), (short)o.TargetUnitId); at += 2;
                    BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), BitConverter.SingleToInt32Bits(o.Angle)); at += 4;
                    break;
            }
            int encodedViewTick = f.ViewTick >= 0.0 && f.ViewTick <= int.MaxValue / (double)ViewTickScale
                ? (int)Math.Round(f.ViewTick * ViewTickScale)
                : -1;
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(at, 4), encodedViewTick); at += 4;
        }

        /// <summary>Client data: false for a malformed packet. Order values are validated later by Simulation.Apply.</summary>
        public static bool TryRead(byte[] bytes, List<InputFrame> into) =>
            TryRead(bytes != null ? new ArraySegment<byte>(bytes) : default, into);

        /// <summary>Zero-allocation slice overload for FishNet <see cref="ArraySegment{T}"/> broadcasts.</summary>
        public static bool TryRead(ArraySegment<byte> bytes, List<InputFrame> into)
        {
            into.Clear();
            if (bytes.Array == null || bytes.Count < 1) return false;
            var span = bytes.Array.AsSpan(bytes.Offset, bytes.Count);
            int count = span[0];
            if (count > MaxFrames) return false;
            int at = 1;
            for (int i = 0; i < count; i++)
            {
                if (at + 5 > span.Length) { into.Clear(); return false; }
                uint seq = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(at, 4)); at += 4;
                bool forCompanion = false;
                byte rawKind = span[at++];
                if (rawKind == CompanionPrefix)
                {
                    if (at + 1 > span.Length) { into.Clear(); return false; }
                    forCompanion = true;
                    rawKind = span[at++];
                }
                bool forMaster = (rawKind & MasterFlag) != 0;
                bool noCancel = (rawKind & NoCancelFlag) != 0;
                bool extra = (rawKind & ExtraFlag) != 0;
                var kind = (OrderKind)(rawKind & KindMask);
                bool extraAllowed = kind == OrderKind.Cast || kind == OrderKind.Move || kind == OrderKind.AttackMove || kind == OrderKind.Interact || kind == OrderKind.Aim;
                if (kind > OrderKind.RemoveZone || (kind == OrderKind.None && (forMaster || forCompanion || noCancel || extra))
                    || (forCompanion && forMaster)
                    || (kind == OrderKind.Stop && noCancel) || (extra && !extraAllowed))
                {
                    into.Clear();
                    return false;
                }
                float px = 0f, py = 0f, angle = 0f;
                int ability = kind == OrderKind.None ? 0 : -1;
                int target = kind == OrderKind.None ? 0 : -1;
                bool isVector = kind == OrderKind.Cast && extra;
                switch (kind)
                {
                    case OrderKind.None:
                    case OrderKind.Stop:
                        break;
                    case OrderKind.WeaponSwitch:
                    case OrderKind.QteInput:
                        if (at + 1 > span.Length) { into.Clear(); return false; }
                        ability = (sbyte)span[at++];
                        break;
                    case OrderKind.Aim:
                        if (at + (extra ? 10 : 8) > span.Length) { into.Clear(); return false; }
                        px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        if (extra)
                        {
                            target = BinaryPrimitives.ReadInt16LittleEndian(span.Slice(at, 2)); at += 2;
                        }
                        break;
                    case OrderKind.RemoveZone:
                        if (at + 8 > span.Length) { into.Clear(); return false; }
                        px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        break;
                    case OrderKind.Interact:
                        if (at + (extra ? 9 : 8) > span.Length) { into.Clear(); return false; }
                        px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        if (extra)
                            ability = (sbyte)span[at++];
                        break;
                    case OrderKind.Move:
                        if (at + (extra ? 13 : 8) > span.Length) { into.Clear(); return false; }
                        px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        if (extra)
                        {
                            ability = (sbyte)span[at++];
                            angle = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        }
                        break;
                    case OrderKind.AttackMove:
                        if (at + (extra ? 11 : 8) > span.Length) { into.Clear(); return false; }
                        px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        if (extra)
                        {
                            ability = (sbyte)span[at++];
                            target = BinaryPrimitives.ReadInt16LittleEndian(span.Slice(at, 2)); at += 2;
                        }
                        break;
                    case OrderKind.ReleaseCast:
                    case OrderKind.DrawStroke:
                        if (at + 9 > span.Length) { into.Clear(); return false; }
                        px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        ability = (sbyte)span[at++];
                        break;
                    case OrderKind.UseItem:
                        if (at + 11 > span.Length) { into.Clear(); return false; }
                        px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        ability = (sbyte)span[at++];
                        target = BinaryPrimitives.ReadInt16LittleEndian(span.Slice(at, 2)); at += 2;
                        break;
                    case OrderKind.Cast:
                        if (at + 15 > span.Length) { into.Clear(); return false; }
                        px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        ability = (sbyte)span[at++];
                        target = BinaryPrimitives.ReadInt16LittleEndian(span.Slice(at, 2)); at += 2;
                        angle = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                        break;
                }
                if (at + 4 > span.Length) { into.Clear(); return false; }
                int rawViewTick = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4)); at += 4;
                double viewTick = rawViewTick >= 0 ? rawViewTick / (double)ViewTickScale : -1.0;
                into.Add(new InputFrame(seq, new Order(kind, new Vector2(px, py), ability, target, angle, forMaster, noCancel, isVector, forCompanion), viewTick));
            }
            if (at != span.Length)
            {
                into.Clear();
                return false;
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
        /// The server sends snapshots at 30 Hz (every 2 ticks of the 60 Hz simulation) to halve host upload
        /// bandwidth, UDP PPS, and LZ4/ReadState CPU load in 4v4 while remote interpolation blends smoothly
        /// across the 2-tick interval.
        /// </summary>
        public const int TicksPerSnapshot = Simulation.TickRate / 30;

        /// <summary>Reads the snapshot tick from a chunk header without allocating; false if malformed.</summary>
        public static bool TryReadTick(byte[] chunk, out long tick) =>
            TryReadTick(chunk != null ? new ArraySegment<byte>(chunk) : default, out tick);

        /// <summary>Reads the snapshot tick from a chunk slice header without allocating; false if malformed.</summary>
        public static bool TryReadTick(ArraySegment<byte> chunk, out long tick)
        {
            if (chunk.Array == null || chunk.Count < HeaderBytes) { tick = -1; return false; }
            var span = chunk.Array.AsSpan(chunk.Offset, chunk.Count);
            tick = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(0, 8));
            int count = span[9] & CountMask;
            return count > 0 && span[8] < count;
        }

        static void PrepareSplitSource(
            byte[] stateBuffer, int stateLength, int maxChunk, SnapshotCompressor compressor,
            out long tick, out int payload, out byte[] srcBuffer, out int srcLength, out byte countFlags, out int count)
        {
            if (stateBuffer == null) throw new ArgumentNullException(nameof(stateBuffer));
            payload = maxChunk - HeaderBytes;
            if (payload <= 0) throw new ArgumentOutOfRangeException(nameof(maxChunk));
            if (stateLength < 8 || stateLength > stateBuffer.Length)
                throw new ArgumentOutOfRangeException(nameof(stateLength));

            tick = BinaryPrimitives.ReadInt64LittleEndian(stateBuffer.AsSpan(0, 8));
            srcBuffer = stateBuffer;
            srcLength = stateLength;
            countFlags = 0;
            if (compressor != null && compressor.TryCompress(stateBuffer, stateLength, out var compressed, out int compressedLen))
            {
                srcBuffer = compressed;
                srcLength = compressedLen;
                countFlags = CompressedFlag;
            }
            count = Math.Max(1, (srcLength + payload - 1) / payload);
            if (count > CountMask) throw new InvalidOperationException($"Snapshot of {srcLength} bytes needs {count} chunks.");
        }

        /// <summary>
        /// Splits snapshot bytes into <see cref="ArraySegment{T}"/> chunks backed by fixed-capacity reusable buffers
        /// in <paramref name="chunkBuffers"/> (zero exact-length allocation misses on variable LZ4 tail chunks).
        /// Callers must serialize/consume all segments before the next call.
        /// </summary>
        public static void SplitSegments(
            byte[] stateBuffer,
            int stateLength,
            int maxChunk,
            List<ArraySegment<byte>> into,
            List<byte[]> chunkBuffers,
            SnapshotCompressor compressor = null)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            if (chunkBuffers == null) throw new ArgumentNullException(nameof(chunkBuffers));
            into.Clear();
            PrepareSplitSource(stateBuffer, stateLength, maxChunk, compressor,
                out long tick, out int payload, out var srcBuffer, out int srcLength, out byte countFlags, out int count);
            if (into.Capacity < count) into.Capacity = count;
            for (int i = 0; i < count; i++)
            {
                int offset = i * payload;
                int length = Math.Min(payload, srcLength - offset);
                int chunkSize = HeaderBytes + length;
                byte[] chunk;
                if (i < chunkBuffers.Count)
                {
                    chunk = chunkBuffers[i];
                    if (chunk == null || chunk.Length < chunkSize)
                        chunkBuffers[i] = chunk = new byte[Math.Max(maxChunk, chunkSize)];
                }
                else
                {
                    chunk = new byte[Math.Max(maxChunk, chunkSize)];
                    chunkBuffers.Add(chunk);
                }
                BinaryPrimitives.WriteInt64LittleEndian(chunk, tick);
                chunk[8] = (byte)i;
                chunk[9] = (byte)(count | countFlags);
                Buffer.BlockCopy(srcBuffer, offset, chunk, HeaderBytes, length);
                into.Add(new ArraySegment<byte>(chunk, 0, chunkSize));
            }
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
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            PrepareSplitSource(stateBuffer, stateLength, maxChunk, compressor,
                out long tick, out int payload, out var srcBuffer, out int srcLength, out byte countFlags, out int count);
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
            public byte[][] PartBuffers;
            public int[] PartLengths;
            public int Count;
            public int Received;
            public uint Sequence;
            public bool Compressed;
        }

        // Fixed-capacity sorted active slots + free pool (at most MaxPartial entries, zero per-snapshot node/array churn).
        readonly Partial[] active = new Partial[MaxPartial];
        readonly Partial[] freePool = new Partial[MaxPartial];
        byte[] assembleScratch;
        byte[] decompressScratch;
        int activeCount;
        int freeCount;
        long completed = -1;
        uint completedSeq;

        public long CompletedTick => completed;
        internal byte[] DecompressScratchBuffer => decompressScratch;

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
            if (!TryAdd(chunk != null ? new ArraySegment<byte>(chunk) : default, snapshotSeq, out var slice, out accepted))
                return null;
            var copy = new byte[slice.Count];
            Buffer.BlockCopy(slice.Array, slice.Offset, copy, 0, slice.Count);
            return copy;
        }

        /// <summary>
        /// Zero-allocation chunk assembly into internal reusable scratch/decompression buffers.
        /// Returned <paramref name="state"/> is valid until the next <see cref="TryAdd"/> call and safe to use
        /// with transient FishNet <see cref="ArraySegment{T}"/> buffers (multi-chunk payloads are copied into pooled storage).
        /// </summary>
        public bool TryAdd(ArraySegment<byte> chunk, uint snapshotSeq, out ArraySegment<byte> state, out bool accepted)
        {
            state = default;
            accepted = false;
            if (chunk.Array == null || chunk.Count < SnapshotChunks.HeaderBytes) return false;
            var span = chunk.Array.AsSpan(chunk.Offset, chunk.Count);
            long tick = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(0, 8));
            int index = span[8];
            bool compressed = (span[9] & SnapshotChunks.CompressedFlag) != 0;
            int count = span[9] & SnapshotChunks.CountMask;
            if (count == 0 || index >= count || tick < completed) return false;
            if (tick == completed && (snapshotSeq == 0 || (int)(snapshotSeq - completedSeq) <= 0)) return false;

            if (count == 1)
            {
                int singleLen = chunk.Count - SnapshotChunks.HeaderBytes;
                if (compressed)
                {
                    if (!SnapshotCompressor.TryDecompressInto(
                            chunk.Array, chunk.Offset + SnapshotChunks.HeaderBytes, singleLen,
                            ref decompressScratch, out int outLen)
                        || outLen < 8
                        || BinaryPrimitives.ReadInt64LittleEndian(decompressScratch.AsSpan(0, 8)) != tick)
                        return false;
                    state = new ArraySegment<byte>(decompressScratch, 0, outLen);
                }
                else
                {
                    if (singleLen < 8) return false;
                    state = new ArraySegment<byte>(chunk.Array, chunk.Offset + SnapshotChunks.HeaderBytes, singleLen);
                }
                accepted = true;
                completed = tick;
                completedSeq = snapshotSeq;
                PruneThrough(tick);
                return true;
            }

            int slot = FindPartialIndex(tick);
            Partial partial;
            if (slot < 0)
            {
                if (activeCount == MaxPartial)
                {
                    if (tick < active[0].Tick) return false;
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
                    if (partial.Sequence != 0 && (int)(snapshotSeq - partial.Sequence) < 0) return false;
                    EnsurePartialCapacity(partial, count);
                    for (int i = 0; i < partial.PartLengths.Length; i++) partial.PartLengths[i] = -1;
                    partial.Count = count;
                    partial.Received = 0;
                    partial.Sequence = snapshotSeq;
                    partial.Compressed = compressed;
                }
            }

            if (partial.Count != count || partial.Compressed != compressed || partial.PartLengths[index] >= 0) return false;
            int payloadLen = chunk.Count - SnapshotChunks.HeaderBytes;
            var partBuf = partial.PartBuffers[index];
            if (partBuf == null || partBuf.Length < payloadLen)
                partial.PartBuffers[index] = partBuf = new byte[Math.Max(payloadLen, 1100)];
            if (payloadLen > 0)
                Buffer.BlockCopy(chunk.Array, chunk.Offset + SnapshotChunks.HeaderBytes, partBuf, 0, payloadLen);
            partial.PartLengths[index] = payloadLen;
            accepted = true;
            if (++partial.Received < count) return false;

            int length = 0;
            for (int i = 0; i < count; i++) length += partial.PartLengths[i];
            if (assembleScratch == null || assembleScratch.Length < length)
                assembleScratch = new byte[Math.Max(length, assembleScratch != null ? assembleScratch.Length * 2 : 2048)];
            int at = 0;
            for (int i = 0; i < count; i++)
            {
                int pLen = partial.PartLengths[i];
                if (pLen > 0)
                {
                    Buffer.BlockCopy(partial.PartBuffers[i], 0, assembleScratch, at, pLen);
                    at += pLen;
                }
            }

            if (compressed)
            {
                if (!SnapshotCompressor.TryDecompressInto(assembleScratch, 0, length, ref decompressScratch, out int outLen)
                    || outLen < 8
                    || BinaryPrimitives.ReadInt64LittleEndian(decompressScratch.AsSpan(0, 8)) != tick)
                {
                    accepted = false;
                    PruneThrough(tick);
                    return false;
                }
                state = new ArraySegment<byte>(decompressScratch, 0, outLen);
            }
            else
            {
                if (length < 8)
                {
                    accepted = false;
                    PruneThrough(tick);
                    return false;
                }
                state = new ArraySegment<byte>(assembleScratch, 0, length);
            }

            completed = tick;
            completedSeq = snapshotSeq;
            // Older unfinished snapshots can no longer be used.
            PruneThrough(tick);
            return true;
        }

        static void EnsurePartialCapacity(Partial p, int count)
        {
            if (p.PartBuffers == null || p.PartBuffers.Length < count)
                Array.Resize(ref p.PartBuffers, count);
            if (p.PartLengths == null || p.PartLengths.Length < count)
            {
                int oldLen = p.PartLengths?.Length ?? 0;
                Array.Resize(ref p.PartLengths, count);
                for (int i = oldLen; i < count; i++) p.PartLengths[i] = -1;
            }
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
            EnsurePartialCapacity(p, count);
            for (int i = 0; i < count; i++) p.PartLengths[i] = -1;
            p.Tick = tick;
            p.Count = count;
            p.Received = 0;
            p.Sequence = sequence;
            p.Compressed = compressed;
            return p;
        }

        void ReleasePartial(Partial p)
        {
            // Retain allocated PartBuffers for zero-GC reuse across future multi-chunk snapshots.
            if (p.PartLengths != null && p.Count > 0)
                for (int i = 0; i < p.Count; i++) p.PartLengths[i] = -1;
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
