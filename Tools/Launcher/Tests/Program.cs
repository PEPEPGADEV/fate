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
using FbtDiffTool;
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
            TestBinaryDiffEdgeCases(tempRoot);
            await TestIncrementalUpdateAndSecurityAsync(tempRoot);
            await TestDeltaPatchChainAndFallbackAsync(tempRoot);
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

    private static void TestBinaryDiffEdgeCases(string tempRoot)
    {
        var dir = Path.Combine(tempRoot, "diff_edge");
        Directory.CreateDirectory(dir);

        var rng = new Random(42);
        byte[] RandomBytes(int n)
        {
            var b = new byte[n];
            rng.NextBytes(b);
            return b;
        }

        void RoundTrip(string label, byte[] oldB, byte[] newB, bool expectCompact = false)
        {
            var oldP = Path.Combine(dir, label + "_old.bin");
            var newP = Path.Combine(dir, label + "_new.bin");
            var patP = Path.Combine(dir, label + ".fbtd");
            var outP = Path.Combine(dir, label + "_out.bin");

            File.WriteAllBytes(oldP, oldB);
            File.WriteAllBytes(newP, newB);
            BinaryDiff.CreateFile(oldP, newP, patP);

            string actualHash = BinaryPatch.ApplyFile(oldP, patP, outP, newB.Length);
            string expectedHash = ManifestCodec.ComputeFileSha256(newP);
            Assert(string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase), $"roundtrip hash mismatch: {label}");

            var outBytes = File.ReadAllBytes(outP);
            Assert(outBytes.Length == newB.Length, $"roundtrip length mismatch: {label}");
            if (expectCompact)
            {
                long patchLen = new FileInfo(patP).Length;
                Assert(patchLen < newB.Length / 10, $"expected compact patch for {label}, got {patchLen} vs {newB.Length}");
            }
        }

        // 1) Identical files (0 extra bytes -> empty gzip edge case)
        var base200k = RandomBytes(200_000);
        RoundTrip("identical", base200k, base200k, expectCompact: true);

        // 2) Completely different files (0 diff bytes -> empty gzip edge case)
        RoundTrip("disjoint", RandomBytes(4096), RandomBytes(4096));

        // 3) Empty files in all combinations
        RoundTrip("empty_both", Array.Empty<byte>(), Array.Empty<byte>());
        RoundTrip("empty_to_data", Array.Empty<byte>(), RandomBytes(512));
        RoundTrip("data_to_empty", RandomBytes(512), Array.Empty<byte>());

        // 4) Insertion + deletion + scattered byte tweaks (simulating .assets + IL2CPP edits)
        var edited = new List<byte>(base200k);
        edited.InsertRange(50_000, RandomBytes(333));
        edited.RemoveRange(120_000, 177);
        for (int i = 1000; i < 180_000; i += 4000)
            edited[i] ^= 0x5A;
        RoundTrip("shifted_and_tweaked", base200k, edited.ToArray(), expectCompact: true);

        // 5) Corrupted patch rejected
        var badPatch = Path.Combine(dir, "bad.fbtd");
        File.WriteAllBytes(badPatch, Encoding.ASCII.GetBytes("NOT_A_PATCH_HEADER_AT_ALL_000000000000000000000000"));
        AssertThrows<InvalidDataException>(
            () => BinaryPatch.ApplyFile(Path.Combine(dir, "identical_old.bin"), badPatch, Path.Combine(dir, "bad_out.bin")),
            "bad magic rejected");

        Console.WriteLine("  [OK] Binary diff/patch edge cases & corruption checks");
    }

    private static async Task TestDeltaPatchChainAndFallbackAsync(string tempRoot)
    {
        var serverDir = Path.Combine(tempRoot, "delta_server");
        var gameDir = Path.Combine(tempRoot, "delta_game");
        var localManifestPath = Path.Combine(tempRoot, "delta_local_manifest.json");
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

            // Create 4 versions of a 300 KB pseudo-random asset (poorly compressible by raw gzip, great for binary diff).
            var rng = new Random(1337);
            var v1 = new byte[300_000];
            rng.NextBytes(v1);

            byte[] Mutate(byte[] src, int insertAt, int tweakSeed)
            {
                var r = new Random(tweakSeed);
                var list = new List<byte>(src);
                var ins = new byte[256];
                r.NextBytes(ins);
                list.InsertRange(insertAt, ins);
                for (int i = 200; i < list.Count; i += 10_000)
                    list[i] = (byte)(list[i] + 7);
                return list.ToArray();
            }

            var v2 = Mutate(v1, 40_000, 2);
            var v3 = Mutate(v2, 110_000, 3);
            var v4 = Mutate(v3, 200_000, 4);

            var f1 = StageGz(serverDir, baseUrl, "fbt_unity_Data/sharedassets0.assets", "full_v1.gz", v1);
            var f2 = StageGz(serverDir, baseUrl, "fbt_unity_Data/sharedassets0.assets", "full_v2.gz", v2);
            var f3 = StageGz(serverDir, baseUrl, "fbt_unity_Data/sharedassets0.assets", "full_v3.gz", v3);
            var f4 = StageGz(serverDir, baseUrl, "fbt_unity_Data/sharedassets0.assets", "full_v4.gz", v4);

            var p12 = StagePatch(serverDir, baseUrl, "p_1_2.fbtd", v1, f1.Sha256, v2, f2.Sha256);
            var p23 = StagePatch(serverDir, baseUrl, "p_2_3.fbtd", v2, f2.Sha256, v3, f3.Sha256);
            var p34 = StagePatch(serverDir, baseUrl, "p_3_4.fbtd", v3, f3.Sha256, v4, f4.Sha256);

            f2.Patches = new List<ManifestPatch> { p12 };
            f4.Patches = new List<ManifestPatch> { p34, p23, p12 };

            // 1) Fresh install v1
            var m1 = new ReleaseManifest { Version = "1.0.0", Exe = "fbt_unity_Data/sharedassets0.assets", Files = new List<ManifestFile> { f1 } };
            var plan1 = updater.BuildPlan(m1, gameDir, null, forceVerify: false);
            await updater.ApplyPlanAsync(m1, plan1, gameDir, localManifestPath);

            // 2) Single-hop delta v1 -> v2 (must download ONLY p_1_2.fbtd, NOT full_v2.gz!)
            hitCounts.Clear();
            var m2 = new ReleaseManifest { Version = "1.1.0", Exe = "fbt_unity_Data/sharedassets0.assets", Files = new List<ManifestFile> { f2 } };
            var plan2 = updater.BuildPlan(m2, gameDir, ManifestCodec.TryLoadLocal(localManifestPath), forceVerify: false);
            Assert(plan2.PatchChains.Count == 1, "single-hop plan uses patch");
            Assert(plan2.TotalDownloadBytes == p12.Size, $"expected download budget {p12.Size}, got {plan2.TotalDownloadBytes}");
            await updater.ApplyPlanAsync(m2, plan2, gameDir, localManifestPath);

            Assert(!hitCounts.ContainsKey("/full_v2.gz"), "single-hop must NOT download full_v2.gz");
            Assert(hitCounts.GetValueOrDefault("/p_1_2.fbtd") == 1, "single-hop downloaded p_1_2.fbtd");
            Assert(ManifestCodec.ComputeFileSha256(Path.Combine(gameDir, "fbt_unity_Data", "sharedassets0.assets")) == f2.Sha256, "v2 file matches");

            // 3) Multi-hop delta chain v2 -> v4 (skipping v3: applies p_2_3 then p_3_4!)
            hitCounts.Clear();
            var m4 = new ReleaseManifest { Version = "1.3.0", Exe = "fbt_unity_Data/sharedassets0.assets", Files = new List<ManifestFile> { f4 } };
            var plan4 = updater.BuildPlan(m4, gameDir, ManifestCodec.TryLoadLocal(localManifestPath), forceVerify: false);
            Assert(plan4.PatchChains.Count == 1, "multi-hop plan uses patch chain");
            Assert(plan4.TotalDownloadBytes == p23.Size + p34.Size, "multi-hop budget equals sum of 2 patches");
            await updater.ApplyPlanAsync(m4, plan4, gameDir, localManifestPath);

            Assert(!hitCounts.ContainsKey("/full_v4.gz"), "multi-hop must NOT download full_v4.gz");
            Assert(hitCounts.GetValueOrDefault("/p_2_3.fbtd") == 1, "multi-hop downloaded p_2_3.fbtd");
            Assert(hitCounts.GetValueOrDefault("/p_3_4.fbtd") == 1, "multi-hop downloaded p_3_4.fbtd");
            Assert(ManifestCodec.ComputeFileSha256(Path.Combine(gameDir, "fbt_unity_Data", "sharedassets0.assets")) == f4.Sha256, "v4 file matches");

            // Verify no leftover .part files
            var leftoverParts = Directory.GetFiles(Path.Combine(gameDir, "fbt_unity_Data"), "*.part");
            Assert(leftoverParts.Length == 0, "no leftover .part files after patching");

            // 4) Fallback to full file when patch URL returns 404
            hitCounts.Clear();
            File.WriteAllBytes(Path.Combine(gameDir, "fbt_unity_Data", "sharedassets0.assets"), v1);
            File.Delete(Path.Combine(serverDir, "p_1_2.fbtd")); // break the patch on server!

            var planFallback = updater.BuildPlan(m2, gameDir, null, forceVerify: true);
            Assert(planFallback.PatchChains.Count == 1, "fallback plan initially selects patch");
            await updater.ApplyPlanAsync(m2, planFallback, gameDir, localManifestPath);

            Assert(hitCounts.GetValueOrDefault("/full_v2.gz") == 1, "broken patch cleanly fell back to full_v2.gz");
            Assert(ManifestCodec.ComputeFileSha256(Path.Combine(gameDir, "fbt_unity_Data", "sharedassets0.assets")) == f2.Sha256, "file valid after fallback");

            Console.WriteLine("  [OK] Binary delta single-hop, multi-hop chain, and automatic full-file fallback");
        }
        finally
        {
            serverCts.Cancel();
            listener.Stop();
            try { await serverTask; } catch { }
        }
    }

    private static ManifestPatch StagePatch(
        string serverDir,
        string baseUrl,
        string patchName,
        byte[] oldBytes,
        string fromSha,
        byte[] newBytes,
        string toSha)
    {
        var patchPath = Path.Combine(serverDir, patchName);
        using (var fs = File.Create(patchPath))
        {
            BinaryDiff.Create(oldBytes, newBytes, fs);
        }

        return new ManifestPatch
        {
            FromSha256 = fromSha,
            ToSha256 = toSha,
            ToSize = newBytes.Length,
            Size = new FileInfo(patchPath).Length,
            Sha256 = ManifestCodec.ComputeFileSha256(patchPath),
            Url = baseUrl + patchName
        };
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
