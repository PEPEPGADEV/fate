using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FbtLauncher;

internal static class LauncherSelfTests
{
    private static async Task<int> Main()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "fbt_launcher_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            TestValidation(tempRoot);
            await TestIncrementalUpdateAndSecurityAsync(tempRoot);
            await TestSelfUpdateSwapAsync(tempRoot);
            Console.WriteLine("ALL LAUNCHER TESTS PASSED");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("TEST FAILED: " + ex);
            return 1;
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }

    private static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception("Assertion failed: " + msg);
    }

    private static void AssertThrows<T>(Action act, string msg) where T : Exception
    {
        try { act(); }
        catch (T) { return; }
        throw new Exception("Expected exception " + typeof(T).Name + ": " + msg);
    }

    private static void TestValidation(string tempRoot)
    {
        var gameDir = Path.Combine(tempRoot, "val_game");
        AssertThrows<InvalidDataException>(() => ManifestCodec.ResolveSafePath(gameDir, "../evil.exe"), "parent traversal");
        AssertThrows<InvalidDataException>(() => ManifestCodec.ResolveSafePath(gameDir, "sub/../../evil.exe"), "nested traversal");
        AssertThrows<InvalidDataException>(() => ManifestCodec.ResolveSafePath(gameDir, "C:\\Windows\\win.ini"), "drive path");
        AssertThrows<InvalidDataException>(() => ManifestCodec.ResolveSafePath(gameDir, "foo.txt:stream"), "ADS colon");
        AssertThrows<InvalidDataException>(() => ManifestCodec.ValidateUrl("http://example.com/a.gz"), "non-https remote");
        AssertThrows<InvalidDataException>(() => ManifestCodec.ValidateUrl("file:///C:/a.gz"), "file scheme");

        ManifestCodec.ValidateUrl("https://github.com/PEPEPGADEV/fate-releases/releases/latest/download/manifest.json");
        ManifestCodec.ValidateUrl("http://127.0.0.1:12345/manifest.json");

        var safe = ManifestCodec.ResolveSafePath(gameDir, "fbt_unity_Data/Resources/unity default resources");
        Assert(safe.StartsWith(Path.GetFullPath(gameDir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "safe nested path");
        Console.WriteLine("  [OK] Validation tests");
    }

    private static async Task TestIncrementalUpdateAndSecurityAsync(string tempRoot)
    {
        var serverDir = Path.Combine(tempRoot, "server");
        var gameDir = Path.Combine(tempRoot, "client_game");
        var localManifestPath = Path.Combine(tempRoot, "local_manifest.json");
        Directory.CreateDirectory(serverDir);

        int port = GetFreePort();
        string baseUrl = $"http://127.0.0.1:{port}/";
        var hitCounts = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        using var listener = new HttpListener();
        listener.Prefixes.Add(baseUrl);
        listener.Start();

        using var serverCts = new CancellationTokenSource();
        var serverTask = ServeLoopAsync(listener, serverDir, hitCounts, serverCts.Token);

        try
        {
            using var http = GameUpdater.CreateHttpClient();
            var updater = new GameUpdater(http);

            // Release 1.0: 3 files (including nested file with spaces in name)
            var exeBytes = Encoding.UTF8.GetBytes("FAKE_EXE_V1");
            var bigAssetBytes = Encoding.UTF8.GetBytes(new string('A', 200_000));
            var oldOnlyBytes = Encoding.UTF8.GetBytes("TO_BE_REMOVED");

            var m1 = new ReleaseManifest
            {
                Version = "1.0.0",
                Exe = "fbt_unity.exe",
                Files = new List<ManifestFile>
                {
                    StageGz(serverDir, baseUrl, "fbt_unity.exe", "v1_exe.gz", exeBytes),
                    StageGz(serverDir, baseUrl, "fbt_unity_Data/Resources/unity default resources", "v1_big.gz", bigAssetBytes),
                    StageGz(serverDir, baseUrl, "old_folder/obsolete.dat", "v1_old.gz", oldOnlyBytes),
                }
            };
            File.WriteAllText(Path.Combine(serverDir, "manifest.json"), ManifestCodec.Serialize(m1), Encoding.UTF8);

            // 1) Fresh install
            var fetched1 = await updater.FetchManifestAsync(baseUrl + "manifest.json", gameDir, CancellationToken.None);
            var plan1 = updater.BuildPlan(fetched1, gameDir, null, forceVerify: false);
            Assert(plan1.FilesToDownload.Count == 3, "fresh install downloads 3 files");
            await updater.ApplyPlanAsync(fetched1, plan1, gameDir, localManifestPath);

            Assert(File.ReadAllText(Path.Combine(gameDir, "fbt_unity.exe")) == "FAKE_EXE_V1", "v1 exe installed");
            Assert(File.Exists(Path.Combine(gameDir, "fbt_unity_Data", "Resources", "unity default resources")), "file with space installed");
            Assert(File.Exists(Path.Combine(gameDir, "old_folder", "obsolete.dat")), "obsolete file installed");

            // Drop an untracked user file inside gameDir to ensure updater never deletes it.
            var userNote = Path.Combine(gameDir, "my_notes.txt");
            File.WriteAllText(userNote, "keep me");

            // 2) Up-to-date fast path (0 downloads)
            var local1 = ManifestCodec.TryLoadLocal(localManifestPath);
            var planNoop = updater.BuildPlan(fetched1, gameDir, local1, forceVerify: false);
            Assert(planNoop.IsUpToDate, "fast path is up to date");

            // 3) Release 1.1: change ONLY fbt_unity.exe, keep bigAsset unchanged, remove obsolete.dat, add new.dat
            hitCounts.Clear();
            var exeBytesV2 = Encoding.UTF8.GetBytes("FAKE_EXE_V2_UPDATED");
            var newFileBytes = Encoding.UTF8.GetBytes("NEW_CONTENT");
            var m2 = new ReleaseManifest
            {
                Version = "1.1.0",
                Exe = "fbt_unity.exe",
                Files = new List<ManifestFile>
                {
                    StageGz(serverDir, baseUrl, "fbt_unity.exe", "v2_exe.gz", exeBytesV2),
                    m1.Files[1], // unchanged big asset!
                    StageGz(serverDir, baseUrl, "sub/new.dat", "v2_new.gz", newFileBytes),
                }
            };
            File.WriteAllText(Path.Combine(serverDir, "manifest.json"), ManifestCodec.Serialize(m2), Encoding.UTF8);

            var fetched2 = await updater.FetchManifestAsync(baseUrl + "manifest.json", gameDir, CancellationToken.None);
            var plan2 = updater.BuildPlan(fetched2, gameDir, local1, forceVerify: false);
            Assert(plan2.FilesToDownload.Count == 2, $"incremental should download 2 files, got {plan2.FilesToDownload.Count}");
            Assert(plan2.FilesToDelete.Count == 1, "should delete 1 obsolete file");
            await updater.ApplyPlanAsync(fetched2, plan2, gameDir, localManifestPath);

            Assert(!hitCounts.ContainsKey("/v1_big.gz"), "unchanged big asset MUST NOT be re-downloaded");
            Assert(hitCounts.GetValueOrDefault("/v2_exe.gz") == 1, "changed exe downloaded once");
            Assert(hitCounts.GetValueOrDefault("/v2_new.gz") == 1, "new file downloaded once");
            Assert(File.ReadAllText(Path.Combine(gameDir, "fbt_unity.exe")) == "FAKE_EXE_V2_UPDATED", "exe updated");
            Assert(!File.Exists(Path.Combine(gameDir, "old_folder", "obsolete.dat")), "obsolete file deleted");
            Assert(!Directory.Exists(Path.Combine(gameDir, "old_folder")), "empty old folder cleaned up");
            Assert(File.Exists(userNote), "untracked user file preserved");

            // 4) Corrupted download rejected without clobbering existing good exe
            var badManifest = new ReleaseManifest
            {
                Version = "1.2.0",
                Exe = "fbt_unity.exe",
                Files = new List<ManifestFile>
                {
                    new ManifestFile
                    {
                        Path = "fbt_unity.exe",
                        Sha256 = new string('0', 64), // wrong hash
                        Size = exeBytesV2.Length,
                        GzSize = 10,
                        Url = baseUrl + "v2_exe.gz"
                    }
                }
            };
            var badPlan = updater.BuildPlan(badManifest, gameDir, ManifestCodec.TryLoadLocal(localManifestPath), forceVerify: true);
            bool threw = false;
            try
            {
                await updater.ApplyPlanAsync(badManifest, badPlan, gameDir, localManifestPath);
            }
            catch (InvalidDataException)
            {
                threw = true;
            }
            Assert(threw, "hash mismatch throws InvalidDataException");
            Assert(File.ReadAllText(Path.Combine(gameDir, "fbt_unity.exe")) == "FAKE_EXE_V2_UPDATED", "existing exe intact after bad download");

            Console.WriteLine("  [OK] Fresh install, incremental diff, delete cleanup, and corruption protection");
        }
        finally
        {
            serverCts.Cancel();
            listener.Stop();
            try { await serverTask; } catch { }
        }
    }

    private static async Task TestSelfUpdateSwapAsync(string tempRoot)
    {
        var serverDir = Path.Combine(tempRoot, "self_server");
        var clientDir = Path.Combine(tempRoot, "self_client");
        Directory.CreateDirectory(serverDir);
        Directory.CreateDirectory(clientDir);

        var fakeExe = Path.Combine(clientDir, "FbtLauncher.exe");
        File.WriteAllText(fakeExe, "LAUNCHER_V1");

        var newExeBytes = Encoding.UTF8.GetBytes("LAUNCHER_V2_NEW_BINARY");
        var serverBin = Path.Combine(serverDir, "FbtLauncher.exe");
        File.WriteAllBytes(serverBin, newExeBytes);
        var newHash = ManifestCodec.ComputeFileSha256(serverBin);

        int port = GetFreePort();
        string baseUrl = $"http://127.0.0.1:{port}/";
        using var listener = new HttpListener();
        listener.Prefixes.Add(baseUrl);
        listener.Start();
        using var cts = new CancellationTokenSource();
        var serverTask = ServeLoopAsync(listener, serverDir, new ConcurrentDictionary<string, int>(), cts.Token);

        try
        {
            using var http = GameUpdater.CreateHttpClient();
            var updater = new GameUpdater(http);
            var manifest = new ReleaseManifest
            {
                Version = "1.0.0",
                LauncherVersion = "1.1.0",
                LauncherUrl = baseUrl + "FbtLauncher.exe",
                LauncherSha256 = newHash
            };

            bool swapped = await updater.TrySelfUpdateAsync(manifest, fakeExe, new Version(1, 0, 0), null, CancellationToken.None);
            Assert(swapped, "self-update performed swap");
            Assert(File.ReadAllText(fakeExe) == "LAUNCHER_V2_NEW_BINARY", "new binary in place");
            Assert(File.ReadAllText(fakeExe + ".old") == "LAUNCHER_V1", "old binary renamed to .old");

            GameUpdater.CleanupOldLauncherBinary(fakeExe);
            Assert(!File.Exists(fakeExe + ".old"), ".old cleaned up on next startup");
            Console.WriteLine("  [OK] Launcher self-update swap and cleanup");
        }
        finally
        {
            cts.Cancel();
            listener.Stop();
            try { await serverTask; } catch { }
        }
    }

    private static ManifestFile StageGz(string serverDir, string baseUrl, string relPath, string assetName, byte[] raw)
    {
        var tmpRaw = Path.Combine(serverDir, "_raw_" + assetName);
        File.WriteAllBytes(tmpRaw, raw);
        var hash = ManifestCodec.ComputeFileSha256(tmpRaw);
        File.Delete(tmpRaw);

        var gzPath = Path.Combine(serverDir, assetName);
        using (var fs = File.Create(gzPath))
        using (var gz = new GZipStream(fs, CompressionLevel.Optimal))
        {
            gz.Write(raw, 0, raw.Length);
        }

        return new ManifestFile
        {
            Path = relPath,
            Sha256 = hash,
            Size = raw.Length,
            GzSize = new FileInfo(gzPath).Length,
            Url = baseUrl + assetName
        };
    }

    private static async Task ServeLoopAsync(HttpListener listener, string dir, ConcurrentDictionary<string, int> hits, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext ctx;
            try { ctx = await listener.GetContextAsync(); }
            catch { break; }

            var reqPath = ctx.Request.Url?.AbsolutePath ?? "/";
            hits.AddOrUpdate(reqPath, 1, (_, c) => c + 1);
            var fileName = reqPath.TrimStart('/');
            var full = Path.Combine(dir, fileName);
            if (File.Exists(full))
            {
                var bytes = await File.ReadAllBytesAsync(full, ct);
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentLength64 = bytes.Length;
                await ctx.Response.OutputStream.WriteAsync(bytes, 0, bytes.Length, ct);
            }
            else
            {
                ctx.Response.StatusCode = 404;
            }
            ctx.Response.Close();
        }
    }

    private static int GetFreePort()
    {
        using var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        return ((IPEndPoint)l.LocalEndpoint).Port;
    }
}
