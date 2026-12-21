using System;
using System.Buffers.Binary;

namespace Fbt.Core
{
    /// <summary>
    /// Fast zero-allocation pure-C# LZ4 block codec for network snapshots.
    /// Compresses full binary snapshots (typically 2.5–3.5×) so 1v1–3v3 frames fit in 1 UDP chunk below VPN MTU,
    /// with strict bounds checking against malformed/crafted unreliable UDP payloads.
    /// </summary>
    public sealed class SnapshotCompressor
    {
        public const int MaxUncompressedBytes = 65536;
        const int HashLog = 12;
        const int HashSize = 1 << HashLog;
        const int MinMatch = 4;
        const int LastLiterals = 5;
        const int MfLimit = 12;
        const int MaxDistance = 65535;

        readonly int[] hashTable = new int[HashSize];
        byte[] scratch = new byte[4096];

        /// <summary>
        /// Attempts to compress <paramref name="src"/>[0..<paramref name="srcLength"/>) into an internal reusable buffer
        /// with a 4-byte little-endian uncompressed-length prefix. Returns false if the input does not shrink.
        /// </summary>
        public bool TryCompress(byte[] src, int srcLength, out byte[] buffer, out int compressedTotalLength)
        {
            buffer = null;
            compressedTotalLength = 0;
            if (src == null || srcLength < MfLimit || srcLength > MaxUncompressedBytes || srcLength > src.Length)
                return false;

            if (scratch.Length < srcLength)
                scratch = new byte[Math.Max(srcLength, scratch.Length * 2)];

            // Budget must stay strictly below raw srcLength so compression never expands wire payload.
            int maxPayload = srcLength - 4;
            int payloadLen = CompressBlock(src, srcLength, scratch, 4, maxPayload);
            if (payloadLen <= 0 || 4 + payloadLen >= srcLength)
                return false;

            BinaryPrimitives.WriteInt32LittleEndian(scratch.AsSpan(0, 4), srcLength);
            buffer = scratch;
            compressedTotalLength = 4 + payloadLen;
            return true;
        }

        int CompressBlock(byte[] src, int srcLen, byte[] dst, int dstOffset, int maxOutLen)
        {
            Array.Clear(hashTable, 0, HashSize);
            int dstEnd = dstOffset + maxOutLen;
            int dstPos = dstOffset;
            int srcEnd = srcLen;
            int mflimit = srcEnd - MfLimit;
            int matchLimit = srcEnd - LastLiterals;

            int anchor = 0;
            int pos = 0;

            while (pos <= mflimit)
            {
                uint seq = ReadUInt32(src, pos);
                int h = (int)((seq * 2654435761u) >> (32 - HashLog));
                int refPos = hashTable[h] - 1;
                hashTable[h] = pos + 1;

                if (refPos < 0 || pos - refPos > MaxDistance || ReadUInt32(src, refPos) != seq)
                {
                    pos += 1 + ((pos - anchor) >> 6);
                    continue;
                }

                // Extend match backward over any bytes skipped during accelerated search.
                while (pos > anchor && refPos > 0 && src[pos - 1] == src[refPos - 1])
                {
                    pos--;
                    refPos--;
                }

                // Extend match forward.
                int matchLen = MinMatch;
                while (pos + matchLen < matchLimit && src[refPos + matchLen] == src[pos + matchLen])
                    matchLen++;

                int litLen = pos - anchor;
                int tokenPos = dstPos++;
                if (dstPos >= dstEnd) return 0;

                int litCode = litLen >= 15 ? 15 : litLen;
                if (litLen >= 15)
                {
                    int rem = litLen - 15;
                    while (rem >= 255)
                    {
                        if (dstPos >= dstEnd) return 0;
                        dst[dstPos++] = 255;
                        rem -= 255;
                    }
                    if (dstPos >= dstEnd) return 0;
                    dst[dstPos++] = (byte)rem;
                }

                if (dstPos + litLen + 2 >= dstEnd) return 0;
                if (litLen > 0)
                {
                    Buffer.BlockCopy(src, anchor, dst, dstPos, litLen);
                    dstPos += litLen;
                }

                int offset = pos - refPos;
                dst[dstPos++] = (byte)(offset & 0xFF);
                dst[dstPos++] = (byte)(offset >> 8);

                int ml = matchLen - MinMatch;
                int matchCode = ml >= 15 ? 15 : ml;
                dst[tokenPos] = (byte)((litCode << 4) | matchCode);
                if (ml >= 15)
                {
                    int rem = ml - 15;
                    while (rem >= 255)
                    {
                        if (dstPos >= dstEnd) return 0;
                        dst[dstPos++] = 255;
                        rem -= 255;
                    }
                    if (dstPos >= dstEnd) return 0;
                    dst[dstPos++] = (byte)rem;
                }

                pos += matchLen;
                anchor = pos;
                if (pos <= mflimit)
                {
                    // Index one byte before the new anchor to catch adjacent repeated structures.
                    int prev = pos - 2;
                    if (prev >= 0)
                    {
                        uint prevSeq = ReadUInt32(src, prev);
                        int prevH = (int)((prevSeq * 2654435761u) >> (32 - HashLog));
                        hashTable[prevH] = prev + 1;
                    }
                }
            }

            // Emit final trailing literals.
            int lastLit = srcEnd - anchor;
            if (dstPos >= dstEnd) return 0;
            int lastCode = lastLit >= 15 ? 15 : lastLit;
            dst[dstPos++] = (byte)(lastCode << 4);
            if (lastLit >= 15)
            {
                int rem = lastLit - 15;
                while (rem >= 255)
                {
                    if (dstPos >= dstEnd) return 0;
                    dst[dstPos++] = 255;
                    rem -= 255;
                }
                if (dstPos >= dstEnd) return 0;
                dst[dstPos++] = (byte)rem;
            }
            if (dstPos + lastLit > dstEnd) return 0;
            if (lastLit > 0)
            {
                Buffer.BlockCopy(src, anchor, dst, dstPos, lastLit);
                dstPos += lastLit;
            }
            return dstPos - dstOffset;
        }

        /// <summary>
        /// Safely decompresses a length-prefixed LZ4 block from <paramref name="src"/>[<paramref name="srcOffset"/>..<paramref name="srcOffset"/>+<paramref name="srcLength"/>).
        /// Returns false on any truncated, overflowing, or malformed payload.
        /// </summary>
        public static bool TryDecompress(byte[] src, int srcOffset, int srcLength, out byte[] output)
        {
            output = null;
            if (!TryReadUncompressedLength(src, srcOffset, srcLength, out int expectedLen))
                return false;

            var dst = new byte[expectedLen];
            if (!TryDecompressCore(src, srcOffset, srcLength, dst, expectedLen))
                return false;
            output = dst;
            return true;
        }

        /// <summary>
        /// Safely decompresses a length-prefixed LZ4 block into a caller-owned reusable <paramref name="buffer"/>,
        /// growing it only when smaller than the uncompressed payload.
        /// </summary>
        internal static bool TryDecompressInto(byte[] src, int srcOffset, int srcLength, ref byte[] buffer, out int outputLength)
        {
            outputLength = 0;
            if (!TryReadUncompressedLength(src, srcOffset, srcLength, out int expectedLen))
                return false;

            if (buffer == null || buffer.Length < expectedLen)
                buffer = new byte[Math.Max(expectedLen, buffer != null ? buffer.Length * 2 : 2048)];

            if (!TryDecompressCore(src, srcOffset, srcLength, buffer, expectedLen))
                return false;
            outputLength = expectedLen;
            return true;
        }

        static bool TryReadUncompressedLength(byte[] src, int srcOffset, int srcLength, out int expectedLen)
        {
            expectedLen = 0;
            if (src == null || srcOffset < 0 || srcLength < 5 || srcOffset + srcLength > src.Length)
                return false;

            expectedLen = BinaryPrimitives.ReadInt32LittleEndian(src.AsSpan(srcOffset, 4));
            return expectedLen >= 8 && expectedLen <= MaxUncompressedBytes;
        }

        static bool TryDecompressCore(byte[] src, int srcOffset, int srcLength, byte[] dst, int expectedLen)
        {
            int srcPos = srcOffset + 4;
            int srcEnd = srcOffset + srcLength;
            int dstPos = 0;

            while (srcPos < srcEnd)
            {
                byte token = src[srcPos++];
                int litLen = token >> 4;
                if (litLen == 15)
                {
                    while (true)
                    {
                        if (srcPos >= srcEnd) return false;
                        byte extra = src[srcPos++];
                        if (litLen > expectedLen - dstPos - extra) return false;
                        litLen += extra;
                        if (extra != 255) break;
                    }
                }

                if (litLen < 0 || srcPos + litLen > srcEnd || dstPos + litLen > expectedLen)
                    return false;

                if (litLen > 0)
                {
                    Buffer.BlockCopy(src, srcPos, dst, dstPos, litLen);
                    srcPos += litLen;
                    dstPos += litLen;
                }

                if (srcPos == srcEnd) break;

                if (srcPos + 2 > srcEnd) return false;
                int offset = src[srcPos] | (src[srcPos + 1] << 8);
                srcPos += 2;
                if (offset <= 0 || offset > dstPos) return false;

                int matchLen = (token & 0x0F) + MinMatch;
                if ((token & 0x0F) == 15)
                {
                    while (true)
                    {
                        if (srcPos >= srcEnd) return false;
                        byte extra = src[srcPos++];
                        if (matchLen > expectedLen - dstPos - extra) return false;
                        matchLen += extra;
                        if (extra != 255) break;
                    }
                }

                if (matchLen < MinMatch || dstPos + matchLen > expectedLen)
                    return false;

                int matchSrc = dstPos - offset;
                if (offset >= matchLen)
                {
                    Buffer.BlockCopy(dst, matchSrc, dst, dstPos, matchLen);
                    dstPos += matchLen;
                }
                else
                {
                    for (int i = 0; i < matchLen; i++)
                        dst[dstPos++] = dst[matchSrc + i];
                }
            }

            return dstPos == expectedLen;
        }

        static uint ReadUInt32(byte[] buf, int offset) =>
            (uint)buf[offset]
            | ((uint)buf[offset + 1] << 8)
            | ((uint)buf[offset + 2] << 16)
            | ((uint)buf[offset + 3] << 24);
    }
}
