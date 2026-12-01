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
                if (File.Exists(full))
                {
                    var fi = new FileInfo(full);
                    if (fi.Length == f.Size)
                    {
                        var localHash = ManifestCodec.ComputeFileSha256(full);
                        matches = string.Equals(localHash, f.Sha256, StringComparison.OrdinalIgnoreCase);
                    }
                }

                if (!matches)
                {
                    plan.FilesToDownload.Add(f);
                    plan.TotalDownloadBytes += f.GzSize > 0 ? f.GzSize : f.Size;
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
                long fileWireBudget = file.GzSize > 0 ? file.GzSize : file.Size;
                long baseCompleted = completedBytes;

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

                completedBytes = Math.Min(totalBytes, baseCompleted + fileWireBudget);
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
