using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace FbtLauncher
{
    public readonly struct UpdateProgress
    {
        public string Status { get; }
        public long BytesDone { get; }
        public long BytesTotal { get; }
        public double BytesPerSecond { get; }
        public bool IsIndeterminate { get; }

        public UpdateProgress(string status, long bytesDone, long bytesTotal, double bytesPerSecond, bool isIndeterminate = false)
        {
            Status = status;
            BytesDone = bytesDone;
            BytesTotal = bytesTotal;
            BytesPerSecond = bytesPerSecond;
            IsIndeterminate = isIndeterminate;
        }
    }

    public sealed class UpdatePlan
    {
        public List<ManifestFile> FilesToDownload { get; } = new List<ManifestFile>();
        public Dictionary<string, List<ManifestPatch>> PatchChains { get; } = new Dictionary<string, List<ManifestPatch>>(StringComparer.OrdinalIgnoreCase);
        public List<string> FilesToDelete { get; } = new List<string>();
        public long TotalDownloadBytes { get; set; }
        public bool IsUpToDate => FilesToDownload.Count == 0 && FilesToDelete.Count == 0;
    }

    public sealed class GameUpdater
    {
        private readonly HttpClient _http;

        public GameUpdater(HttpClient http)
        {
            _http = http;
        }

        public static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FbtLauncher/1.0");
            client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
            return client;
        }

        public async Task<ReleaseManifest> FetchManifestAsync(string manifestUrl, string gameDir, CancellationToken ct)
        {
            ManifestCodec.ValidateUrl(manifestUrl);
            using (var resp = await _http.GetAsync(manifestUrl, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                var json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                var manifest = ManifestCodec.Parse(json);
                ManifestCodec.Validate(manifest, gameDir);
                return manifest;
            }
        }

        public UpdatePlan BuildPlan(
            ReleaseManifest remote,
            string gameDir,
            ReleaseManifest? local,
            bool forceVerify,
            IProgress<UpdateProgress>? progress = null,
            CancellationToken ct = default)
        {
            var plan = new UpdatePlan();
            bool fastPath = !forceVerify
                && local != null
                && string.Equals(local.Version, remote.Version, StringComparison.Ordinal);

            if (fastPath)
            {
                bool allPresent = true;
                foreach (var f in remote.Files)
                {
                    var full = ManifestCodec.ResolveSafePath(gameDir, f.Path);
                    var fi = new FileInfo(full);
                    if (!fi.Exists || fi.Length != f.Size)
                    {
                        allPresent = false;
                        break;
                    }
                }
                if (allPresent)
                    return plan;
            }

            int total = remote.Files.Count;
            for (int i = 0; i < total; i++)
            {
                ct.ThrowIfCancellationRequested();
                var f = remote.Files[i];
                progress?.Report(new UpdateProgress(
                    $"Проверка файлов ({i + 1}/{total}): {Path.GetFileName(f.Path)}",
                    i, total, 0, isIndeterminate: false));

                var full = ManifestCodec.ResolveSafePath(gameDir, f.Path);
                bool matches = false;
                string? localHash = null;
                if (File.Exists(full))
                {
                    var fi = new FileInfo(full);
                    if (fi.Length == f.Size)
                    {
                        localHash = ManifestCodec.ComputeFileSha256(full);
                        matches = string.Equals(localHash, f.Sha256, StringComparison.OrdinalIgnoreCase);
                    }
                    else if (f.Patches != null && f.Patches.Count > 0)
                    {
                        localHash = ManifestCodec.ComputeFileSha256(full);
                    }
                }

                if (!matches)
                {
                    plan.FilesToDownload.Add(f);
                    long fullWireBytes = f.GzSize > 0 ? f.GzSize : f.Size;
                    long maxPatchBytes = (long)(fullWireBytes * 0.85);

                    List<ManifestPatch>? chain = null;
                    long chainBytes = 0;
                    if (!string.IsNullOrEmpty(localHash)
                        && f.Patches != null
                        && f.Patches.Count > 0
                        && maxPatchBytes > 0)
                    {
                        chain = FindBestPatchChain(localHash!, f.Sha256, f.Patches, maxPatchBytes, out chainBytes);
                    }

                    if (chain != null && chain.Count > 0)
                    {
                        plan.PatchChains[ManifestCodec.NormalizeRelPath(f.Path)] = chain;
                        plan.TotalDownloadBytes += chainBytes;
                    }
                    else
                    {
                        plan.TotalDownloadBytes += fullWireBytes;
                    }
                }
            }

            if (local?.Files != null)
            {
                var remotePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in remote.Files)
                    remotePaths.Add(ManifestCodec.NormalizeRelPath(f.Path));

                foreach (var old in local.Files)
                {
                    if (old == null || string.IsNullOrWhiteSpace(old.Path)) continue;
                    var norm = ManifestCodec.NormalizeRelPath(old.Path);
                    if (!remotePaths.Contains(norm))
                    {
                        try
                        {
                            var full = ManifestCodec.ResolveSafePath(gameDir, old.Path);
                            if (File.Exists(full))
                                plan.FilesToDelete.Add(old.Path);
                        }
                        catch
                        {
                            // Ignore malformed legacy paths in local state.
                        }
                    }
                }
            }

            return plan;
        }

        public async Task ApplyPlanAsync(
            ReleaseManifest remote,
            UpdatePlan plan,
            string gameDir,
            string localManifestPath,
            IProgress<UpdateProgress>? progress = null,
            CancellationToken ct = default)
        {
            Directory.CreateDirectory(gameDir);

            long completedBytes = 0;
            long totalBytes = Math.Max(1, plan.TotalDownloadBytes);
            var speedWatch = Stopwatch.StartNew();

            foreach (var file in plan.FilesToDownload)
            {
                ct.ThrowIfCancellationRequested();
                string normPath = ManifestCodec.NormalizeRelPath(file.Path);
                long fullWireBudget = file.GzSize > 0 ? file.GzSize : file.Size;
                long baseCompleted = completedBytes;

                if (plan.PatchChains.TryGetValue(normPath, out var chain) && chain.Count > 0)
                {
                    long chainWireBudget = 0;
                    foreach (var p in chain)
                        chainWireBudget += p.Size;

                    bool patchedOk = false;
                    try
                    {
                        await DownloadAndApplyPatchChainAsync(
                            file,
                            chain,
                            gameDir,
                            (status, wireBytes) =>
                            {
                                long done = Math.Min(totalBytes, baseCompleted + wireBytes);
                                double bps = speedWatch.Elapsed.TotalSeconds > 0.1
                                    ? done / speedWatch.Elapsed.TotalSeconds
                                    : 0;
                                progress?.Report(new UpdateProgress(status, done, totalBytes, bps));
                            },
                            ct).ConfigureAwait(false);
                        patchedOk = true;
                        completedBytes = Math.Min(totalBytes, baseCompleted + chainWireBudget);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch
                    {
                        // Transparent fallback to full file download if any patch in the chain fails.
                        if (fullWireBudget > chainWireBudget)
                            totalBytes += fullWireBudget - chainWireBudget;
                    }

                    if (patchedOk)
                        continue;
                }

                await DownloadAndVerifyWithRetryAsync(
                    file,
                    gameDir,
                    wireBytes =>
                    {
                        long done = Math.Min(totalBytes, baseCompleted + wireBytes);
                        double bps = speedWatch.Elapsed.TotalSeconds > 0.1
                            ? done / speedWatch.Elapsed.TotalSeconds
                            : 0;
                        progress?.Report(new UpdateProgress(
                            $"Скачивание: {Path.GetFileName(file.Path)}",
                            done,
                            totalBytes,
                            bps));
                    },
                    ct).ConfigureAwait(false);

                completedBytes = Math.Min(totalBytes, baseCompleted + fullWireBudget);
            }

            foreach (var relPath in plan.FilesToDelete)
            {
                ct.ThrowIfCancellationRequested();
                var full = ManifestCodec.ResolveSafePath(gameDir, relPath);
                if (File.Exists(full))
                    File.Delete(full);
                TryRemoveEmptyParents(Path.GetDirectoryName(full), gameDir);
            }

            ManifestCodec.SaveLocal(localManifestPath, remote);
            progress?.Report(new UpdateProgress("Обновление завершено", totalBytes, totalBytes, 0));
        }

        public async Task<bool> TrySelfUpdateAsync(
            ReleaseManifest remote,
            string currentExePath,
            Version currentVersion,
            IProgress<UpdateProgress>? progress,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(remote.LauncherVersion)
                || string.IsNullOrWhiteSpace(remote.LauncherUrl)
                || string.IsNullOrWhiteSpace(remote.LauncherSha256))
                return false;

            if (!Version.TryParse(remote.LauncherVersion, out var remoteVer) || remoteVer <= currentVersion)
                return false;

            if (!File.Exists(currentExePath))
                return false;

            var localHash = ManifestCodec.ComputeFileSha256(currentExePath);
            if (string.Equals(localHash, remote.LauncherSha256, StringComparison.OrdinalIgnoreCase))
                return false;

            progress?.Report(new UpdateProgress($"Обновление лаунчера до {remoteVer}...", 0, 1, 0, isIndeterminate: true));

            var newPath = currentExePath + ".new";
            var oldPath = currentExePath + ".old";
            try
            {
                if (File.Exists(newPath)) File.Delete(newPath);
                using (var resp = await _http.GetAsync(remote.LauncherUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    using (var net = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var fs = new FileStream(newPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                    {
                        await net.CopyToAsync(fs, 65536, ct).ConfigureAwait(false);
                    }
                }

                var downloadedHash = ManifestCodec.ComputeFileSha256(newPath);
                if (!string.Equals(downloadedHash, remote.LauncherSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Хеш нового лаунчера не совпал с манифестом.");

                if (File.Exists(oldPath)) File.Delete(oldPath);
                File.Move(currentExePath, oldPath);
                File.Move(newPath, currentExePath);
                return true;
            }
            catch
            {
                TryDeleteQuiet(newPath);
                throw;
            }
        }

        public static void CleanupOldLauncherBinary(string currentExePath)
        {
            TryDeleteQuiet(currentExePath + ".old");
            TryDeleteQuiet(currentExePath + ".new");
        }

        private static List<ManifestPatch>? FindBestPatchChain(
            string startSha256,
            string targetSha256,
            List<ManifestPatch> patches,
            long maxTotalBytes,
            out long totalBytes)
        {
            const int maxHops = 8;
            totalBytes = 0;

            var byFrom = new Dictionary<string, List<ManifestPatch>>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in patches)
            {
                if (p == null || string.IsNullOrWhiteSpace(p.FromSha256) || string.IsNullOrWhiteSpace(p.ToSha256))
                    continue;
                if (p.Size <= 0)
                    continue;
                if (!byFrom.TryGetValue(p.FromSha256, out var list))
                {
                    list = new List<ManifestPatch>();
                    byFrom[p.FromSha256] = list;
                }
                list.Add(p);
            }

            if (!byFrom.ContainsKey(startSha256))
                return null;

            // Dijkstra over small patch graph (weighted by patch wire size, capped at maxHops & maxTotalBytes).
            var bestCost = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var bestHops = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var prevEdge = new Dictionary<string, ManifestPatch>(StringComparer.OrdinalIgnoreCase);
            var unvisited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            bestCost[startSha256] = 0;
            bestHops[startSha256] = 0;
            unvisited.Add(startSha256);

            while (unvisited.Count > 0)
            {
                string? cur = null;
                long curCost = long.MaxValue;
                foreach (var node in unvisited)
                {
                    long c = bestCost[node];
                    if (c < curCost)
                    {
                        curCost = c;
                        cur = node;
                    }
                }

                if (cur == null || curCost > maxTotalBytes)
                    break;

                unvisited.Remove(cur);

                if (string.Equals(cur, targetSha256, StringComparison.OrdinalIgnoreCase))
                {
                    var chain = new List<ManifestPatch>();
                    string walk = cur;
                    while (!string.Equals(walk, startSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        var edge = prevEdge[walk];
                        chain.Add(edge);
                        walk = edge.FromSha256;
                    }
                    chain.Reverse();
                    totalBytes = curCost;
                    return chain;
                }

                int curHop = bestHops[cur];
                if (curHop >= maxHops || !byFrom.TryGetValue(cur, out var edges))
                    continue;

                foreach (var edge in edges)
                {
                    long nextCost = curCost + edge.Size;
                    if (nextCost > maxTotalBytes)
                        continue;

                    if (!bestCost.TryGetValue(edge.ToSha256, out var prevBest) || nextCost < prevBest)
                    {
                        bestCost[edge.ToSha256] = nextCost;
                        bestHops[edge.ToSha256] = curHop + 1;
                        prevEdge[edge.ToSha256] = edge;
                        unvisited.Add(edge.ToSha256);
                    }
                }
            }

            return null;
        }

        private async Task DownloadAndApplyPatchChainAsync(
            ManifestFile file,
            List<ManifestPatch> chain,
            string gameDir,
            Action<string, long> onProgress,
            CancellationToken ct)
        {
            var targetPath = ManifestCodec.ResolveSafePath(gameDir, file.Path);
            if (!File.Exists(targetPath))
                throw new FileNotFoundException("Исходный файл для патча не найден.", targetPath);

            var fileName = Path.GetFileName(file.Path);
            var tempFiles = new List<string>();
            string currentInput = targetPath;
            long downloadedWire = 0;

            try
            {
                for (int i = 0; i < chain.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var step = chain[i];
                    var patchTmp = targetPath + $".p{i}.patch.part";
                    var outTmp = targetPath + $".p{i}.out.part";
                    tempFiles.Add(patchTmp);
                    tempFiles.Add(outTmp);

                    long stepBaseWire = downloadedWire;
                    string dlLabel = chain.Count > 1
                        ? $"Скачивание патча ({i + 1}/{chain.Count}): {fileName}"
                        : $"Скачивание патча: {fileName}";

                    await DownloadRawWithRetryAsync(
                        step.Url,
                        step.Size,
                        step.Sha256,
                        patchTmp,
                        bytes => onProgress(dlLabel, stepBaseWire + bytes),
                        ct).ConfigureAwait(false);

                    downloadedWire = stepBaseWire + step.Size;

                    string applyLabel = chain.Count > 1
                        ? $"Применение патча ({i + 1}/{chain.Count}): {fileName}"
                        : $"Применение патча: {fileName}";
                    onProgress(applyLabel, downloadedWire);

                    string actualHash = BinaryPatch.ApplyFile(currentInput, patchTmp, outTmp, step.ToSize);
                    if (!string.Equals(actualHash, step.ToSha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"SHA-256 после патча {i + 1}/{chain.Count} для {file.Path} не совпал.");

                    TryDeleteQuiet(patchTmp);
                    if (!string.Equals(currentInput, targetPath, StringComparison.OrdinalIgnoreCase))
                        TryDeleteQuiet(currentInput);

                    currentInput = outTmp;
                }

                // Final safety verification against manifest file entry.
                var finalInfo = new FileInfo(currentInput);
                if (!finalInfo.Exists || finalInfo.Length != file.Size)
                    throw new InvalidDataException($"Итоговый размер {file.Path} после патча не совпал.");

                if (File.Exists(targetPath))
                    File.Delete(targetPath);
                File.Move(currentInput, targetPath);
                tempFiles.Remove(currentInput);
            }
            finally
            {
                foreach (var tmp in tempFiles)
                    TryDeleteQuiet(tmp);
            }
        }

        private async Task DownloadRawWithRetryAsync(
            string url,
            long expectedSize,
            string expectedSha256,
            string destPath,
            Action<long> onWireBytes,
            CancellationToken ct)
        {
            const int maxAttempts = 3;
            Exception? lastError = null;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    await DownloadRawOnceAsync(url, expectedSize, expectedSha256, destPath, onWireBytes, ct).ConfigureAwait(false);
                    return;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (InvalidDataException)
                {
                    throw;
                }
                catch (Exception ex) when (attempt < maxAttempts)
                {
                    lastError = ex;
                    await Task.Delay(attempt * 800, ct).ConfigureAwait(false);
                }
            }

            throw lastError ?? new IOException($"Не удалось скачать патч: {url}");
        }

        private async Task DownloadRawOnceAsync(
            string url,
            long expectedSize,
            string expectedSha256,
            string destPath,
            Action<long> onWireBytes,
            CancellationToken ct)
        {
            var dir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            try
            {
                using (var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    using (var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var counted = new CountingStream(netStream, onWireBytes))
                    using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                    using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                    {
                        var buffer = new byte[65536];
                        long written = 0;
                        int read;
                        while ((read = await counted.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                        {
                            await fs.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                            hasher.AppendData(buffer, 0, read);
                            written += read;
                        }

                        if (written != expectedSize)
                            throw new InvalidDataException($"Размер патча не совпал ({written} != {expectedSize}).");

                        var actualHash = ManifestCodec.ToHexLower(hasher.GetHashAndReset());
                        if (!string.Equals(actualHash, expectedSha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("SHA-256 файла патча не совпал.");
                    }
                }
            }
            catch
            {
                TryDeleteQuiet(destPath);
                throw;
            }
        }

        private async Task DownloadAndVerifyWithRetryAsync(
            ManifestFile file,
            string gameDir,
            Action<long> onWireBytes,
            CancellationToken ct)
        {
            const int maxAttempts = 3;
            Exception? lastError = null;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    await DownloadAndVerifyOnceAsync(file, gameDir, onWireBytes, ct).ConfigureAwait(false);
                    return;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (InvalidDataException)
                {
                    throw;
                }
                catch (Exception ex) when (attempt < maxAttempts)
                {
                    lastError = ex;
                    await Task.Delay(attempt * 800, ct).ConfigureAwait(false);
                }
            }

            throw lastError ?? new IOException($"Не удалось скачать {file.Path}");
        }

        private async Task DownloadAndVerifyOnceAsync(
            ManifestFile file,
            string gameDir,
            Action<long> onWireBytes,
            CancellationToken ct)
        {
            var targetPath = ManifestCodec.ResolveSafePath(gameDir, file.Path);
            var dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var partPath = targetPath + ".part";
            bool isGzip = file.Url.EndsWith(".gz", StringComparison.OrdinalIgnoreCase);

            try
            {
                using (var resp = await _http.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    using (var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var counted = new CountingStream(netStream, onWireBytes))
                    using (var source = isGzip ? (Stream)new GZipStream(counted, CompressionMode.Decompress, leaveOpen: true) : counted)
                    using (var fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                    using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                    {
                        var buffer = new byte[65536];
                        long written = 0;
                        int read;
                        while ((read = await source.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                        {
                            await fs.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                            hasher.AppendData(buffer, 0, read);
                            written += read;
                        }

                        if (written != file.Size)
                            throw new InvalidDataException($"Размер {file.Path} не совпал ({written} != {file.Size}).");

                        var actualHash = ManifestCodec.ToHexLower(hasher.GetHashAndReset());
                        if (!string.Equals(actualHash, file.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException($"SHA-256 файла {file.Path} не совпал.");
                    }
                }

                if (File.Exists(targetPath))
                    File.Delete(targetPath);
                File.Move(partPath, targetPath);
            }
            catch
            {
                TryDeleteQuiet(partPath);
                throw;
            }
        }

        private static void TryRemoveEmptyParents(string? dir, string rootDir)
        {
            var rootFull = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar);
            while (!string.IsNullOrEmpty(dir))
            {
                var current = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar);
                if (string.Equals(current, rootFull, StringComparison.OrdinalIgnoreCase))
                    break;
                if (!Directory.Exists(current))
                    break;
                if (Directory.GetFileSystemEntries(current).Length > 0)
                    break;
                try { Directory.Delete(current); }
                catch { break; }
                dir = Path.GetDirectoryName(current);
            }
        }

        private static void TryDeleteQuiet(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // Best-effort cleanup.
            }
        }

        private sealed class CountingStream : Stream
        {
            private readonly Stream _inner;
            private readonly Action<long> _onProgress;
            private long _totalRead;
            private long _lastReported;

            public CountingStream(Stream inner, Action<long> onProgress)
            {
                _inner = inner;
                _onProgress = onProgress;
            }

            public override bool CanRead => _inner.CanRead;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position
            {
                get => _totalRead;
                set => throw new NotSupportedException();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int n = _inner.Read(buffer, offset, count);
                Report(n);
                return n;
            }

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                int n = await _inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
                Report(n);
                return n;
            }

            private void Report(int bytes)
            {
                if (bytes <= 0) return;
                _totalRead += bytes;
                if (_totalRead - _lastReported >= 65536)
                {
                    _lastReported = _totalRead;
                    _onProgress(_totalRead);
                }
            }

            public override void Flush() => _inner.Flush();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}
