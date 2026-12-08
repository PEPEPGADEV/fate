using System;
using System.Diagnostics;
using System.IO;
using FbtLauncher;

namespace FbtDiffTool
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length < 1)
            {
                PrintUsage();
                return 2;
            }

            try
            {
                string cmd = args[0].ToLowerInvariant();
                if (cmd == "diff" && args.Length >= 4)
                {
                    string oldPath = args[1];
                    string newPath = args[2];
                    string patchPath = args[3];
                    bool verify = args.Length >= 5 && string.Equals(args[4], "--verify", StringComparison.OrdinalIgnoreCase);

                    var sw = Stopwatch.StartNew();
                    BinaryDiff.CreateFile(oldPath, newPath, patchPath);
                    sw.Stop();

                    long oldLen = new FileInfo(oldPath).Length;
                    long newLen = new FileInfo(newPath).Length;
                    long patchLen = new FileInfo(patchPath).Length;

                    if (verify)
                    {
                        var tmpOut = patchPath + ".verify.tmp";
                        try
                        {
                            var swApply = Stopwatch.StartNew();
                            string actualHash = BinaryPatch.ApplyFile(oldPath, patchPath, tmpOut, newLen);
                            swApply.Stop();

                            string expectedHash = ManifestCodec.ComputeFileSha256(newPath);
                            if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException($"Self-verify failed: {actualHash} != {expectedHash}");

                            Console.WriteLine(
                                $"DIFF OK: old={oldLen} new={newLen} patch={patchLen} ({patchLen / (1024.0 * 1024.0):F2} MB) " +
                                $"diff={sw.Elapsed.TotalSeconds:F2}s apply={swApply.Elapsed.TotalSeconds:F2}s");
                        }
                        finally
                        {
                            if (File.Exists(tmpOut)) File.Delete(tmpOut);
                        }
                    }
                    else
                    {
                        Console.WriteLine(
                            $"DIFF OK: old={oldLen} new={newLen} patch={patchLen} ({patchLen / (1024.0 * 1024.0):F2} MB) " +
                            $"diff={sw.Elapsed.TotalSeconds:F2}s");
                    }

                    return 0;
                }

                if (cmd == "apply" && args.Length >= 4)
                {
                    string oldPath = args[1];
                    string patchPath = args[2];
                    string outPath = args[3];
                    var sw = Stopwatch.StartNew();
                    string hash = BinaryPatch.ApplyFile(oldPath, patchPath, outPath);
                    sw.Stop();
                    Console.WriteLine($"APPLY OK: sha256={hash} ({sw.Elapsed.TotalSeconds:F2}s)");
                    return 0;
                }

                PrintUsage();
                return 2;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                return 1;
            }
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage:");
            Console.Error.WriteLine("  FbtDiffTool diff  <oldFile> <newFile> <patchFile> [--verify]");
            Console.Error.WriteLine("  FbtDiffTool apply <oldFile> <patchFile> <outFile>");
        }
    }
}
