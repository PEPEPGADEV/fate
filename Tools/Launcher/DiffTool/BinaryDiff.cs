using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FbtDiffTool
{
    /// <summary>
    /// Fast hash-anchored binary diff generator producing FBTD1 patches (bsdiff-style CTRL/DIFF/EXTRA over GZip).
    /// Handles both large uncompressed Unity .assets/.resS files (via SIMD CommonPrefixLength) and native IL2CPP binaries
    /// (via bsdiff-style forward/backward fuzzy matching that captures shifted relative call/jump targets).
    /// </summary>
    public static class BinaryDiff
    {
        private const int AnchorLen = 16;
        private const int MaxChain = 12;
        private const int ForwardDropLimit = 64;
        private const int BackwardDropLimit = 48;
        private const int MinRegionLen = 16;

        private readonly struct MatchRegion
        {
            public readonly int NewStart;
            public readonly int OldStart;
            public readonly int Length;

            public MatchRegion(int newStart, int oldStart, int length)
            {
                NewStart = newStart;
                OldStart = oldStart;
                Length = length;
            }
        }

        public static void CreateFile(string oldFilePath, string newFilePath, string patchFilePath)
        {
            byte[] oldData = File.ReadAllBytes(oldFilePath);
            byte[] newData = File.ReadAllBytes(newFilePath);

            var dir = Path.GetDirectoryName(Path.GetFullPath(patchFilePath));
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            using var outFs = new FileStream(patchFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
            Create(oldData, newData, outFs);
        }

        public static void Create(byte[] oldData, byte[] newData, Stream output)
        {
            var regions = FindMatches(oldData, newData);
            WritePatch(oldData, newData, regions, output);
        }

        private static List<MatchRegion> FindMatches(byte[] oldData, byte[] newData)
        {
            var regions = new List<MatchRegion>();
            int oldLen = oldData.Length;
            int newLen = newData.Length;

            if (oldLen < AnchorLen || newLen < AnchorLen)
                return regions;

            // Choose indexing step to keep RAM modest (~30-90 MB) and speed high up to ~500 MB files.
            int step = oldLen <= 64 * 1024 * 1024 ? 8
                : oldLen <= 160 * 1024 * 1024 ? 16
                : 32;

            int numSlots = (oldLen - AnchorLen) / step + 1;
            int tableBits = 12;
            while ((1 << tableBits) < numSlots && tableBits < 24)
                tableBits++;

            int tableSize = 1 << tableBits;
            int tableMask = tableSize - 1;

            var head = new int[tableSize];
            Array.Fill(head, -1);
            var next = new int[numSlots];
            Array.Fill(next, -1);

            ref byte oldRef = ref MemoryMarshal.GetArrayDataReference(oldData);
            ref byte newRef = ref MemoryMarshal.GetArrayDataReference(newData);

            // Build hash index over oldData (skipping uniform 16-byte runs like 0x00*16 or 0xCC*16).
            for (int slot = 0; slot < numSlots; slot++)
            {
                int pos = slot * step;
                ulong lo = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref oldRef, pos));
                ulong hi = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref oldRef, pos + 8));
                if (lo == hi && IsUniformBytes(lo))
                    continue;

                int bucket = (int)(Hash16(lo, hi) & (uint)tableMask);
                next[slot] = head[bucket];
                head[bucket] = slot;
            }

            int lastNew = 0;
            int lastOld = 0;
            int scan = 0;
            int scanLimit = newLen - AnchorLen;

            while (scan <= scanLimit)
            {
                int bestOld = -1;

                // 1) Fast path: check predicted offset from previous match (catches code/asset edits at same delta in O(1)).
                long guessLong = (long)scan + ((long)lastOld - lastNew);
                if (guessLong >= 0 && guessLong <= oldLen - AnchorLen)
                {
                    int guess = (int)guessLong;
                    if (CountEqual16(ref newRef, scan, ref oldRef, guess) >= 11)
                        bestOld = guess;
                }

                // 2) Hash table lookup for exact 16-byte anchor.
                if (bestOld < 0)
                {
                    ulong nLo = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref newRef, scan));
                    ulong nHi = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref newRef, scan + 8));

                    if (!(nLo == nHi && IsUniformBytes(nLo)))
                    {
                        int bucket = (int)(Hash16(nLo, nHi) & (uint)tableMask);
                        int slot = head[bucket];
                        int bestScore = -1;
                        int chain = 0;

                        while (slot >= 0 && chain < MaxChain)
                        {
                            chain++;
                            int candOld = slot * step;
                            ulong oLo = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref oldRef, candOld));
                            ulong oHi = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref oldRef, candOld + 8));

                            if (oLo == nLo && oHi == nHi)
                            {
                                // Score candidate by quick 64-byte lookahead + proximity to lastOld.
                                int lookMax = Math.Min(64, Math.Min(newLen - scan, oldLen - candOld));
                                int eq = AnchorLen;
                                for (int k = AnchorLen; k < lookMax; k++)
                                {
                                    if (Unsafe.Add(ref newRef, scan + k) == Unsafe.Add(ref oldRef, candOld + k))
                                        eq++;
                                }

                                // Prefer higher match density; break ties by closer distance to lastOld.
                                int proxBonus = Math.Abs(candOld - lastOld) < 65536 ? 2 : 0;
                                int candScore = eq * 4 + proxBonus;
                                if (candScore > bestScore)
                                {
                                    bestScore = candScore;
                                    bestOld = candOld;
                                    if (eq == lookMax && proxBonus > 0)
                                        break;
                                }
                            }

                            slot = next[slot];
                        }
                    }
                }

                if (bestOld < 0)
                {
                    scan++;
                    continue;
                }

                // 3) Extend backward from (scan, bestOld) down to lastNew using fuzzy scoring.
                int maxBack = Math.Min(scan - lastNew, bestOld);
                int back = 0;
                int backScore = 0;
                int bestBackScore = 0;
                int bestBack = 0;

                while (back < maxBack)
                {
                    back++;
                    if (Unsafe.Add(ref newRef, scan - back) == Unsafe.Add(ref oldRef, bestOld - back))
                    {
                        backScore++;
                        if (backScore >= bestBackScore)
                        {
                            bestBackScore = backScore;
                            bestBack = back;
                        }
                    }
                    else
                    {
                        backScore--;
                        if (bestBackScore - backScore >= BackwardDropLimit)
                            break;
                    }
                }

                int matchNewStart = scan - bestBack;
                int matchOldStart = bestOld - bestBack;

                // 4) Extend forward from (scan, bestOld) using SIMD CommonPrefixLength + fuzzy scoring.
                int maxFwd = Math.Min(newLen - scan, oldLen - bestOld);
                int fwd = 0;
                int fwdScore = 0;
                int bestFwdScore = 0;
                int bestFwd = 0;
                int consecutiveEq = 0;

                while (fwd < maxFwd)
                {
                    // Fast SIMD jump over exact matching runs.
                    if (consecutiveEq == 0 || consecutiveEq >= 8)
                    {
                        var nSlice = new ReadOnlySpan<byte>(newData, scan + fwd, maxFwd - fwd);
                        var oSlice = new ReadOnlySpan<byte>(oldData, bestOld + fwd, maxFwd - fwd);
                        int exact = nSlice.CommonPrefixLength(oSlice);
                        if (exact > 0)
                        {
                            fwd += exact;
                            fwdScore += exact;
                            if (fwdScore >= bestFwdScore)
                            {
                                bestFwdScore = fwdScore;
                                bestFwd = fwd;
                            }
                            consecutiveEq = 0;
                            if (fwd >= maxFwd)
                                break;
                        }
                    }

                    if (Unsafe.Add(ref newRef, scan + fwd) == Unsafe.Add(ref oldRef, bestOld + fwd))
                    {
                        fwd++;
                        fwdScore++;
                        consecutiveEq++;
                        if (fwdScore >= bestFwdScore)
                        {
                            bestFwdScore = fwdScore;
                            bestFwd = fwd;
                        }
                    }
                    else
                    {
                        fwd++;
                        fwdScore--;
                        consecutiveEq = 0;
                        if (bestFwdScore - fwdScore >= ForwardDropLimit)
                            break;
                    }
                }

                int matchNewEnd = scan + bestFwd;
                int matchLen = matchNewEnd - matchNewStart;
                int totalNetScore = bestBackScore + bestFwdScore;

                if (matchLen >= MinRegionLen && totalNetScore >= MinRegionLen)
                {
                    // Merge adjacent regions with identical offset delta to shrink control stream.
                    if (regions.Count > 0)
                    {
                        var prev = regions[regions.Count - 1];
                        int prevNewEnd = prev.NewStart + prev.Length;
                        int prevOldEnd = prev.OldStart + prev.Length;
                        if (prevNewEnd == matchNewStart && prevOldEnd == matchOldStart)
                        {
                            regions[regions.Count - 1] = new MatchRegion(prev.NewStart, prev.OldStart, prev.Length + matchLen);
                        }
                        else
                        {
                            regions.Add(new MatchRegion(matchNewStart, matchOldStart, matchLen));
                        }
                    }
                    else
                    {
                        regions.Add(new MatchRegion(matchNewStart, matchOldStart, matchLen));
                    }

                    lastNew = matchNewEnd;
                    lastOld = matchOldStart + matchLen;
                    scan = matchNewEnd;
                }
                else
                {
                    scan++;
                }
            }

            return regions;
        }

        private static void WritePatch(byte[] oldData, byte[] newData, List<MatchRegion> regions, Stream output)
        {
            using var ctrlBuf = new MemoryStream();
            using var diffBuf = new MemoryStream();
            using var extraBuf = new MemoryStream();

            using (var ctrlGz = new GZipStream(ctrlBuf, CompressionLevel.SmallestSize, leaveOpen: true))
            using (var diffGz = new GZipStream(diffBuf, CompressionLevel.SmallestSize, leaveOpen: true))
            using (var extraGz = new GZipStream(extraBuf, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                var diffScratch = new byte[65536];
                int curNew = 0;
                long curOld = 0;

                for (int i = 0; i < regions.Count; i++)
                {
                    var r = regions[i];

                    // Leading unmatched bytes before this region go to EXTRA via a (0, extraLen, seekToRegion) command,
                    // or combined with previous region's trailing EXTRA.
                    int gap = r.NewStart - curNew;
                    if (gap > 0)
                    {
                        long seekToMatch = (long)r.OldStart - curOld;
                        FbtLauncher.BinaryPatch.WriteVarUInt(ctrlGz, 0);
                        FbtLauncher.BinaryPatch.WriteVarUInt(ctrlGz, (ulong)gap);
                        FbtLauncher.BinaryPatch.WriteVarInt(ctrlGz, seekToMatch);
                        extraGz.Write(newData, curNew, gap);
                        curNew += gap;
                        curOld = r.OldStart;
                    }
                    else if (curOld != r.OldStart)
                    {
                        long seekToMatch = (long)r.OldStart - curOld;
                        FbtLauncher.BinaryPatch.WriteVarUInt(ctrlGz, 0);
                        FbtLauncher.BinaryPatch.WriteVarUInt(ctrlGz, 0);
                        FbtLauncher.BinaryPatch.WriteVarInt(ctrlGz, seekToMatch);
                        curOld = r.OldStart;
                    }

                    // Look ahead: attach trailing gap after this region directly onto this command's EXTRA + SEEK!
                    int nextExtra = 0;
                    long nextSeek = 0;
                    if (i + 1 < regions.Count)
                    {
                        var nextR = regions[i + 1];
                        nextExtra = nextR.NewStart - (r.NewStart + r.Length);
                        nextSeek = (long)nextR.OldStart - ((long)r.OldStart + r.Length);
                    }
                    else
                    {
                        nextExtra = newData.Length - (r.NewStart + r.Length);
                        nextSeek = 0;
                    }

                    FbtLauncher.BinaryPatch.WriteVarUInt(ctrlGz, (ulong)r.Length);
                    FbtLauncher.BinaryPatch.WriteVarUInt(ctrlGz, (ulong)nextExtra);
                    FbtLauncher.BinaryPatch.WriteVarInt(ctrlGz, nextSeek);

                    // Emit DIFF bytes: new[j] - old[k]
                    int rem = r.Length;
                    int nOff = r.NewStart;
                    int oOff = r.OldStart;
                    while (rem > 0)
                    {
                        int chunk = Math.Min(rem, diffScratch.Length);
                        for (int k = 0; k < chunk; k++)
                            diffScratch[k] = unchecked((byte)(newData[nOff + k] - oldData[oOff + k]));
                        diffGz.Write(diffScratch, 0, chunk);
                        nOff += chunk;
                        oOff += chunk;
                        rem -= chunk;
                    }

                    if (nextExtra > 0)
                        extraGz.Write(newData, r.NewStart + r.Length, nextExtra);

                    curNew = r.NewStart + r.Length + nextExtra;
                    curOld = (long)r.OldStart + r.Length + nextSeek;
                }

                // If there were no matching regions at all (e.g. completely new/tiny file), emit whole file as EXTRA.
                if (curNew < newData.Length)
                {
                    int rem = newData.Length - curNew;
                    FbtLauncher.BinaryPatch.WriteVarUInt(ctrlGz, 0);
                    FbtLauncher.BinaryPatch.WriteVarUInt(ctrlGz, (ulong)rem);
                    FbtLauncher.BinaryPatch.WriteVarInt(ctrlGz, 0);
                    extraGz.Write(newData, curNew, rem);
                }
            }

            // .NET GZipStream writes 0 bytes when no bytes were written to it; emit a valid 20-byte RFC 1952 empty gzip stream.
            EnsureNonEmptyGzip(ctrlBuf);
            EnsureNonEmptyGzip(diffBuf);
            EnsureNonEmptyGzip(extraBuf);

            var header = new FbtLauncher.BinaryPatch.PatchHeader(
                oldData.Length,
                newData.Length,
                ctrlBuf.Length,
                diffBuf.Length,
                extraBuf.Length);

            FbtLauncher.BinaryPatch.WriteHeader(output, header);
            ctrlBuf.Position = 0;
            ctrlBuf.CopyTo(output);
            diffBuf.Position = 0;
            diffBuf.CopyTo(output);
            extraBuf.Position = 0;
            extraBuf.CopyTo(output);
        }

        private static readonly byte[] EmptyGzip =
        {
            0x1f, 0x8b, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x0b,
            0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
        };

        private static void EnsureNonEmptyGzip(MemoryStream ms)
        {
            if (ms.Length == 0)
                ms.Write(EmptyGzip, 0, EmptyGzip.Length);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Hash16(ulong lo, ulong hi)
        {
            ulong h = lo ^ (hi * 0x9E3779B97F4A7C15UL);
            h ^= h >> 30;
            h *= 0xBF58476D1CE4E5B9UL;
            h ^= h >> 27;
            h *= 0x94D049BB133111EBUL;
            return h ^ (h >> 31);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsUniformBytes(ulong v)
        {
            // True if all 8 bytes in v are identical.
            byte b = (byte)v;
            return v == (ulong)b * 0x0101010101010101UL;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CountEqual16(ref byte a, int aOff, ref byte b, int bOff)
        {
            int eq = 0;
            for (int i = 0; i < 16; i++)
            {
                if (Unsafe.Add(ref a, aOff + i) == Unsafe.Add(ref b, bOff + i))
                    eq++;
            }
            return eq;
        }
    }
}
