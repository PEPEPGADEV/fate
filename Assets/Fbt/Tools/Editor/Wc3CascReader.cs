using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Fbt.Tools
{
    /// <summary>
    /// Pure C# reader for local Warcraft III CASC storage (&lt;cascRoot&gt;/.build.info + Data/).
    /// Resolves the active build's TVFS root manifest and classic war3.w3mod sub-manifest, maps
    /// 9-byte encoding keys through Data/data/*.idx V7 indices, and decodes BLTE archives.
    /// </summary>
    public sealed class Wc3CascReader
    {
        readonly struct EKey9 : IEquatable<EKey9>
        {
            public readonly ulong Hi;
            public readonly byte Lo;

            public EKey9(ulong hi, byte lo)
            {
                Hi = hi;
                Lo = lo;
            }

            public bool IsZero => Hi == 0UL && Lo == 0;

            public static bool TryFromBytes(byte[] buf, int offset, out EKey9 key)
            {
                if (buf == null || offset < 0 || offset + 9 > buf.Length)
                {
                    key = default;
                    return false;
                }
                ulong hi = ((ulong)buf[offset] << 56)
                    | ((ulong)buf[offset + 1] << 48)
                    | ((ulong)buf[offset + 2] << 40)
                    | ((ulong)buf[offset + 3] << 32)
                    | ((ulong)buf[offset + 4] << 24)
                    | ((ulong)buf[offset + 5] << 16)
                    | ((ulong)buf[offset + 6] << 8)
                    | buf[offset + 7];
                key = new EKey9(hi, buf[offset + 8]);
                return !key.IsZero;
            }

            public static bool TryFromHex(string hex, out EKey9 key)
            {
                key = default;
                if (string.IsNullOrEmpty(hex) || hex.Length < 18) return false;
                if (!ulong.TryParse(hex.Substring(0, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong hi))
                    return false;
                if (!byte.TryParse(hex.Substring(16, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte lo))
                    return false;
                key = new EKey9(hi, lo);
                return !key.IsZero;
            }

            public bool Equals(EKey9 other) => Hi == other.Hi && Lo == other.Lo;
            public override bool Equals(object obj) => obj is EKey9 other && Equals(other);
            public override int GetHashCode() => unchecked((Hi.GetHashCode() * 397) ^ Lo);
        }

        readonly struct IdxEntry
        {
            public readonly int Archive;
            public readonly long Offset;
            public readonly int Size;

            public IdxEntry(int archive, long offset, int size)
            {
                Archive = archive;
                Offset = offset;
                Size = size;
            }
        }

        readonly struct TvfsSpan
        {
            public readonly EKey9 Key;
            public readonly int Offset;
            public readonly int Length;

            public TvfsSpan(EKey9 key, int offset, int length)
            {
                Key = key;
                Offset = offset;
                Length = length;
            }
        }

        readonly string dataArchiveDir;
        readonly Dictionary<EKey9, IdxEntry> index;
        readonly Dictionary<string, TvfsSpan[]> vfsFiles;

        Wc3CascReader(string dataArchiveDir, Dictionary<EKey9, IdxEntry> index, Dictionary<string, TvfsSpan[]> vfsFiles)
        {
            this.dataArchiveDir = dataArchiveDir;
            this.index = index;
            this.vfsFiles = vfsFiles;
        }

        public static Wc3CascReader TryOpen(string cascRoot, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(cascRoot) || !Directory.Exists(cascRoot))
            {
                error = $"CASC root directory not found: '{cascRoot}'";
                return null;
            }

            string buildInfoPath = Path.Combine(cascRoot, ".build.info");
            string dataRoot = Path.Combine(cascRoot, "Data");
            string dataArchiveDir = Path.Combine(dataRoot, "data");
            if (!File.Exists(buildInfoPath) || !Directory.Exists(dataArchiveDir))
            {
                error = $"Missing .build.info or Data/data under '{cascRoot}'";
                return null;
            }

            try
            {
                string buildConfigPath = ResolveBuildConfigPath(buildInfoPath, dataRoot);
                if (buildConfigPath == null)
                {
                    error = $"Could not resolve active Build Key from '{buildInfoPath}'";
                    return null;
                }

                if (!TryFindVfsRootKey(buildConfigPath, out EKey9 vfsRootKey))
                {
                    error = $"Could not find vfs-1 / vfs-root EKey in '{buildConfigPath}'";
                    return null;
                }

                var idx = LoadIndexFiles(dataArchiveDir);
                var fileMap = new Dictionary<string, TvfsSpan[]>(StringComparer.OrdinalIgnoreCase);

                if (!TryReadByEKey(dataArchiveDir, idx, vfsRootKey, out byte[] rootTvfs) || !IsTvfs(rootTvfs))
                {
                    error = "Failed to read or verify root TVFS manifest from CASC archives";
                    return null;
                }

                var rootEntries = ParseTvfs(rootTvfs);
                foreach (var kv in rootEntries)
                    fileMap[kv.Key] = kv.Value;

                // In Reforged 2.0+, vfs-1 / vfs-root mounts war3.w3mod as a child TVFS manifest.
                if (rootEntries.TryGetValue("war3.w3mod", out var w3Spans)
                    && TryReadSpans(dataArchiveDir, idx, w3Spans, out byte[] w3Tvfs)
                    && IsTvfs(w3Tvfs))
                {
                    var w3Entries = ParseTvfs(w3Tvfs);
                    RegisterModEntries(fileMap, "war3.w3mod:", w3Entries, overwrite: true);

                    if (w3Entries.TryGetValue("_deprecated.w3mod", out var depSpans)
                        && TryReadSpans(dataArchiveDir, idx, depSpans, out byte[] depTvfs)
                        && IsTvfs(depTvfs))
                    {
                        RegisterModEntries(fileMap, "war3.w3mod:", ParseTvfs(depTvfs), overwrite: false);
                    }
                }

                return new Wc3CascReader(dataArchiveDir, idx, fileMap);
            }
            catch (Exception ex)
            {
                error = $"CASC open failed: {ex.Message}";
                return null;
            }
        }

        public bool TryReadFile(string virtualPath, out byte[] data)
        {
            data = null;
            return TryResolveSpans(virtualPath, out var spans) && TryReadSpans(spans, out data);
        }

        bool TryReadSpans(TvfsSpan[] spans, out byte[] data) => TryReadSpans(dataArchiveDir, index, spans, out data);

        static bool TryReadSpans(string dataArchiveDir, Dictionary<EKey9, IdxEntry> idx, TvfsSpan[] spans, out byte[] data)
        {
            data = null;
            if (spans == null || spans.Length == 0) return false;
            if (spans.Length == 1)
            {
                var span = spans[0];
                if (!TryReadByEKey(dataArchiveDir, idx, span.Key, out byte[] part)
                    || !TryGetSpanSlice(in span, part, out int off, out int len))
                    return false;
                if (off == 0 && len == part.Length) { data = part; return true; }
                data = new byte[len];
                Buffer.BlockCopy(part, off, data, 0, len);
                return true;
            }

            using var combined = new MemoryStream();
            for (int i = 0; i < spans.Length; i++)
            {
                var span = spans[i];
                if (!TryReadByEKey(dataArchiveDir, idx, span.Key, out byte[] part)
                    || !TryGetSpanSlice(in span, part, out int off, out int len))
                    return false;
                combined.Write(part, off, len);
            }
            data = combined.ToArray();
            return true;
        }

        static bool TryGetSpanSlice(in TvfsSpan span, byte[] part, out int sliceOffset, out int sliceLength)
        {
            sliceOffset = 0;
            sliceLength = 0;
            if (span.Offset < 0 || span.Length < 0 || (long)span.Offset + span.Length > part.Length)
                return false;
            if (span.Offset > 0 || (span.Length > 0 && span.Offset + span.Length <= part.Length))
            {
                sliceOffset = span.Offset;
                sliceLength = span.Length;
                return true;
            }
            sliceLength = part.Length;
            return true;
        }

        bool TryResolveSpans(string virtualPath, out TvfsSpan[] spans)
        {
            spans = null;
            if (string.IsNullOrWhiteSpace(virtualPath)) return false;
            string norm = NormalizeVfsPath(virtualPath);
            if (vfsFiles.TryGetValue(norm, out spans)) return true;
            if (norm.IndexOf(':') < 0 && vfsFiles.TryGetValue("war3.w3mod:" + norm, out spans)) return true;
            return false;
        }

        static void RegisterModEntries(Dictionary<string, TvfsSpan[]> target, string prefix, Dictionary<string, TvfsSpan[]> source, bool overwrite)
        {
            foreach (var kv in source)
            {
                string prefixed = prefix + kv.Key;
                if (overwrite || !target.ContainsKey(prefixed)) target[prefixed] = kv.Value;
                if (overwrite || !target.ContainsKey(kv.Key)) target[kv.Key] = kv.Value;
            }
        }

        static string NormalizeVfsPath(string path) => path.Trim().Replace('\\', '/').ToLowerInvariant();

        static string ResolveBuildConfigPath(string buildInfoPath, string dataRoot)
        {
            string[] lines = File.ReadAllLines(buildInfoPath);
            if (lines.Length < 2) return null;

            string[] headers = lines[0].Split('|');
            int activeCol = -1, buildKeyCol = -1;
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i].Trim();
                if (h.StartsWith("Active!", StringComparison.OrdinalIgnoreCase)) activeCol = i;
                else if (h.StartsWith("Build Key!", StringComparison.OrdinalIgnoreCase)) buildKeyCol = i;
            }
            if (buildKeyCol < 0) return null;

            string fallbackPath = null;
            for (int r = 1; r < lines.Length; r++)
            {
                if (string.IsNullOrWhiteSpace(lines[r])) continue;
                string[] cols = lines[r].Split('|');
                if (buildKeyCol >= cols.Length) continue;
                string key = cols[buildKeyCol].Trim().ToLowerInvariant();
                if (key.Length < 4) continue;
                string cfgPath = Path.Combine(dataRoot, "config", key.Substring(0, 2), key.Substring(2, 2), key);
                if (!File.Exists(cfgPath)) continue;
                if (fallbackPath == null) fallbackPath = cfgPath;
                if (activeCol < 0 || (activeCol < cols.Length && cols[activeCol].Trim() == "1"))
                    return cfgPath;
            }
            return fallbackPath;
        }

        static bool TryFindVfsRootKey(string buildConfigPath, out EKey9 vfsKey)
        {
            vfsKey = default;
            EKey9 vfsRoot = default;
            foreach (string raw in File.ReadAllLines(buildConfigPath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                if (k != "vfs-1" && k != "vfs-root") continue;

                string[] parts = line.Substring(eq + 1).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                string hex = parts.Length >= 2 ? parts[1] : parts.Length == 1 ? parts[0] : null;
                if (!EKey9.TryFromHex(hex, out EKey9 parsed)) continue;
                if (k == "vfs-1") { vfsKey = parsed; return true; }
                vfsRoot = parsed;
            }
            vfsKey = vfsRoot;
            return !vfsKey.IsZero;
        }

        static Dictionary<EKey9, IdxEntry> LoadIndexFiles(string dataArchiveDir)
        {
            var map = new Dictionary<EKey9, IdxEntry>(65536);
            var idxFiles = Directory.GetFiles(dataArchiveDir, "*.idx")
                .Select(f =>
                {
                    string stem = Path.GetFileNameWithoutExtension(f);
                    int bucket = 0;
                    long ver = 0L;
                    bool ok = stem.Length >= 10
                        && int.TryParse(stem.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bucket)
                        && long.TryParse(stem.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ver);
                    return (file: f, ok, bucket, ver);
                })
                .Where(x => x.ok)
                .OrderBy(x => x.bucket)
                .ThenBy(x => x.ver);

            foreach (var item in idxFiles)
            {
                byte[] b = File.ReadAllBytes(item.file);
                if (b.Length < 40) continue;
                int headerHashSize = BitConverter.ToInt32(b, 0);
                if (b[8] != 7) continue;
                int sizeLen = b[12], offLen = b[13], keyLen = b[14], offBits = b[15];
                if (keyLen < 9 || offLen <= 0 || sizeLen <= 0) continue;

                int entriesHeaderPos = (8 + headerHashSize + 15) & ~15;
                if (entriesHeaderPos + 8 > b.Length) continue;
                int entriesSize = BitConverter.ToInt32(b, entriesHeaderPos);
                int pos = entriesHeaderPos + 8;
                int stride = keyLen + offLen + sizeLen;
                int end = Math.Min(b.Length, pos + entriesSize);
                long offMask = (1L << offBits) - 1L;

                while (pos + stride <= end)
                {
                    if (EKey9.TryFromBytes(b, pos, out EKey9 key))
                    {
                        long rawOff = 0;
                        for (int i = 0; i < offLen; i++) rawOff = (rawOff << 8) | b[pos + keyLen + i];
                        int size = 0;
                        for (int i = 0; i < sizeLen; i++) size |= b[pos + keyLen + offLen + i] << (8 * i);
                        map[key] = new IdxEntry((int)(rawOff >> offBits), rawOff & offMask, size);
                    }
                    pos += stride;
                }
            }
            return map;
        }

        static bool TryReadByEKey(string dataArchiveDir, Dictionary<EKey9, IdxEntry> idx, EKey9 key, out byte[] decoded)
        {
            decoded = null;
            if (!idx.TryGetValue(key, out IdxEntry e) || e.Size <= 30) return false;
            string archivePath = Path.Combine(dataArchiveDir, $"data.{e.Archive:D3}");
            if (!File.Exists(archivePath)) return false;

            byte[] raw = new byte[e.Size];
            using (var fs = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (e.Offset + e.Size > fs.Length) return false;
                fs.Seek(e.Offset, SeekOrigin.Begin);
                int read = 0;
                while (read < raw.Length)
                {
                    int n = fs.Read(raw, read, raw.Length - read);
                    if (n <= 0) return false;
                    read += n;
                }
            }
            return TryDecodeBlte(raw, FindBlteMagic(raw), out decoded);
        }

        static int FindBlteMagic(byte[] raw)
        {
            if (IsMagic(raw, 30, 'B', 'L', 'T', 'E')) return 30;
            int limit = Math.Min(raw.Length - 8, 64);
            for (int i = 0; i <= limit; i++)
                if (IsMagic(raw, i, 'B', 'L', 'T', 'E')) return i;
            return -1;
        }

        static bool TryDecodeBlte(byte[] raw, int blteOffset, out byte[] output)
        {
            output = null;
            if (blteOffset < 0 || blteOffset + 8 > raw.Length) return false;
            int headerSize = ReadBE32(raw, blteOffset + 4);
            using var dst = new MemoryStream();
            if (headerSize == 0)
            {
                if (!TryDecodeBlteChunk(raw, blteOffset + 8, raw.Length - (blteOffset + 8), dst))
                    return false;
            }
            else
            {
                if (blteOffset + 12 > raw.Length || blteOffset + headerSize > raw.Length) return false;
                int chunkCount = (raw[blteOffset + 9] << 16) | (raw[blteOffset + 10] << 8) | raw[blteOffset + 11];
                int descPos = blteOffset + 12;
                int dataPos = blteOffset + headerSize;
                for (int i = 0; i < chunkCount; i++)
                {
                    if (descPos + 24 > raw.Length) return false;
                    int compSize = ReadBE32(raw, descPos);
                    if (compSize <= 0 || dataPos + compSize > raw.Length) return false;
                    if (!TryDecodeBlteChunk(raw, dataPos, compSize, dst)) return false;
                    dataPos += compSize;
                    descPos += 24;
                }
            }
            output = dst.ToArray();
            return true;
        }

        static bool TryDecodeBlteChunk(byte[] buf, int offset, int length, Stream dst)
        {
            if (length <= 0 || offset + length > buf.Length) return false;
            byte mode = buf[offset];
            if (mode == 0x4E) // 'N': uncompressed
            {
                dst.Write(buf, offset + 1, length - 1);
                return true;
            }
            if (mode == 0x5A) // 'Z': zlib (2-byte header, optional 4-byte FDICT, deflate stream, 4-byte Adler32)
            {
                if (length < 4) return false;
                int headerSkip = 3 + ((buf[offset + 2] & 0x20) != 0 ? 4 : 0);
                if (length <= headerSkip) return false;
                using var ms = new MemoryStream(buf, offset + headerSkip, length - headerSkip);
                using var ds = new DeflateStream(ms, CompressionMode.Decompress);
                ds.CopyTo(dst);
                return true;
            }
            if (mode == 0x46) // 'F': nested BLTE frame
            {
                if (!TryDecodeBlte(buf, offset + 1, out byte[] nested)) return false;
                dst.Write(nested, 0, nested.Length);
                return true;
            }
            return false;
        }

        static bool IsTvfs(byte[] b) => b != null && b.Length >= 36 && IsMagic(b, 0, 'T', 'V', 'F', 'S') && b[4] == 1;

        static Dictionary<string, TvfsSpan[]> ParseTvfs(byte[] tvfs)
        {
            int ekeySize = tvfs[6];
            int pathOff = ReadBE32(tvfs, 12), pathSize = ReadBE32(tvfs, 16);
            int vfsOff = ReadBE32(tvfs, 20), vfsSize = ReadBE32(tvfs, 24);
            int cftOff = ReadBE32(tvfs, 28), cftSize = ReadBE32(tvfs, 32);
            int cftOffBytes = cftSize <= 0xFF ? 1 : cftSize <= 0xFFFF ? 2 : cftSize <= 0xFFFFFF ? 3 : 4;

            var result = new Dictionary<string, TvfsSpan[]>(StringComparer.OrdinalIgnoreCase);
            if (ekeySize < 9) return result;
            WalkTvfs(tvfs, pathOff, Math.Min(tvfs.Length, pathOff + pathSize), "",
                vfsOff, vfsOff + vfsSize, cftOff, cftOff + cftSize, cftOffBytes, result);
            return result;
        }

        static void WalkTvfs(byte[] tvfs, int start, int end, string prefix,
            int vfsOff, int vfsEnd, int cftOff, int cftEnd, int cftOffBytes, Dictionary<string, TvfsSpan[]> result)
        {
            int p = start;
            while (p < end)
            {
                string cur = prefix;
                while (p < end && tvfs[p] != 0xFF)
                {
                    bool preSlash = false, postSlash = false;
                    if (tvfs[p] == 0x00) { preSlash = true; p++; }
                    if (p >= end || tvfs[p] == 0xFF)
                    {
                        if (preSlash && cur.Length > 0 && cur[cur.Length - 1] != '/') cur += "/";
                        break;
                    }

                    int nameLen = tvfs[p++];
                    if (p + nameLen > end) { p = end; break; }
                    string name = Encoding.UTF8.GetString(tvfs, p, nameLen);
                    p += nameLen;
                    if (p < end && tvfs[p] == 0x00) { postSlash = true; p++; }

                    if (preSlash && cur.Length > 0 && cur[cur.Length - 1] != '/') cur += "/";
                    cur += name;
                    // Consecutive TVFS segments before 0xFF are unbranched subdirectory components.
                    if ((postSlash || (p < end && tvfs[p] != 0xFF)) && (cur.Length == 0 || cur[cur.Length - 1] != '/'))
                        cur += "/";
                }

                if (p >= end || tvfs[p] != 0xFF) break;
                p++;
                if (p + 4 > end) break;
                uint nodeVal = (uint)ReadBE32(tvfs, p);
                p += 4;

                if ((nodeVal & 0x80000000u) != 0)
                {
                    int dirBytes = (int)(nodeVal & 0x7FFFFFFFu);
                    int dirEnd = Math.Min(end, p - 4 + dirBytes);
                    if (dirEnd > p) WalkTvfs(tvfs, p, dirEnd, cur, vfsOff, vfsEnd, cftOff, cftEnd, cftOffBytes, result);
                    p = Math.Max(p, dirEnd);
                }
                else
                {
                    int vPos = vfsOff + (int)nodeVal;
                    if (vPos < vfsOff || vPos >= vfsEnd) continue;
                    int spanCount = tvfs[vPos++];
                    if (spanCount < 1 || spanCount > 224) continue;
                    int spanStride = 8 + cftOffBytes;
                    if ((long)vPos + (long)spanCount * spanStride > vfsEnd) continue;

                    var spans = new TvfsSpan[spanCount];
                    bool valid = true;
                    for (int s = 0; s < spanCount; s++)
                    {
                        int entryPos = vPos + s * spanStride;
                        int spanOffset = ReadBE32(tvfs, entryPos);
                        int spanLength = ReadBE32(tvfs, entryPos + 4);
                        int cPos = cftOff + ReadBEInt(tvfs, entryPos + 8, cftOffBytes);
                        if (spanOffset < 0 || spanLength < 0 || cPos < cftOff || cPos + 9 > cftEnd
                            || !EKey9.TryFromBytes(tvfs, cPos, out EKey9 ekey))
                        {
                            valid = false;
                            break;
                        }
                        spans[s] = new TvfsSpan(ekey, spanOffset, spanLength);
                    }
                    if (valid && cur.Length > 0)
                        result[NormalizeVfsPath(cur)] = spans;
                }
            }
        }

        static bool IsMagic(byte[] b, int o, char c0, char c1, char c2, char c3) =>
            o >= 0 && o + 4 <= b.Length && b[o] == c0 && b[o + 1] == c1 && b[o + 2] == c2 && b[o + 3] == c3;

        static int ReadBE32(byte[] b, int o) => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];

        static int ReadBEInt(byte[] b, int o, int len)
        {
            int v = 0;
            for (int i = 0; i < len; i++) v = (v << 8) | b[o + i];
            return v;
        }
    }
}
