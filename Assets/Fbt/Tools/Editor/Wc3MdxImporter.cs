using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Fbt.Vfx;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Imports Warcraft III .mdx visual effects and their .blp/.dds/.tga textures from the WC3 map
    /// directory and local Reforged CASC storage into Assets/Art/VfxWc3/Resources/wc3/.
    /// </summary>
    public static class Wc3MdxImporter
    {
        public const string OutRoot = "Assets/Art/VfxWc3/Resources/wc3";
        public const string ReportPath = "Assets/Art/VfxWc3/wc3_coverage.txt";

        static string Env(string name, string fallback) =>
            Environment.GetEnvironmentVariable(name) is string v && v.Length > 0 ? v : fallback;

        static string MapDir => Env("FBT_WC3_MAP", @"H:\jo_fbt");
        static string PacksDir => Env("FBT_WC3_PACKS", @"H:\check\all_unzipped");
        static string CascDir => Env("FBT_WC3_CASC", @"H:\reforge");
        static string BlpCli => Env("FBT_BLP_CLI", @"H:\mcp\wc3\blpr2\blp-cli-windows.exe");

        static readonly string[] SeedEffects =
        {
            "war3mapimported/supershinythingy.mdx",
            "war3mapimported/bbb.mdx",
            "war3mapimported/tx_white2.mdx",
            "war3mapimported/ldqs_tx.mdx",
            "war3mapimported/white-qiquan.mdx",
            "abilities/weapons/avengermissile/avengermissile.mdx",
            "war3mapimported/bq-8.mdx",
            "units/critters/packhorse/packhorse.mdx",
            "war3mapimported/tx_paomo1.mdx",
            "war3mapimported/tx_paomo2.mdx",
            "war3mapimported/tx_paomo2213.mdx",
            "abilities/spells/undead/sleep/sleepspecialart.mdx",
            "abilities/spells/undead/sleep/sleeptarget.mdx",
            "war3mapimported/deathanimve.mdx",
            "war3mapimported/sb.mdx",
        };

        // Standalone WC3 textures used by model-attached ribbons (e.g. htyh2222.mdx sword RIBB).
        static readonly string[] SeedTextures =
        {
            "textures/ribbonblur1",
        };

        static readonly string[] MapTexExts = { ".blp", ".tga", ".dds", ".png" };
        static readonly string[] CascTexExts = { ".dds", ".blp", ".tga" };

        sealed class EffectRecord
        {
            public string Path;
            public string SourceLabel;
            public MdxDefinition Definition;
            public readonly List<(MdxTexture Tex, string Stem, string Source)> Textures = new List<(MdxTexture, string, string)>();
        }

        [MenuItem("Fbt/VFX/Import WC3 Effects")]
        public static void ImportAll() => RunImport(overwriteExisting: false);

        [MenuItem("Fbt/VFX/Reimport WC3 Effects (Overwrite All)")]
        public static void ReimportAllOverwrite() => RunImport(overwriteExisting: true);

        public static void RunImport(bool overwriteExisting, IReadOnlyList<string> explicitPaths = null)
        {
            bool hasMap = Directory.Exists(MapDir);
            bool hasPacks = Directory.Exists(PacksDir);
            bool hasCasc = Directory.Exists(CascDir);
            if (!hasMap && !hasPacks && !hasCasc && !Directory.Exists(OutRoot))
            {
                Debug.LogError($"WC3 VFX import: neither FBT_WC3_MAP ('{MapDir}'), FBT_WC3_PACKS ('{PacksDir}'), nor FBT_WC3_CASC ('{CascDir}') exists.");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("WC3 VFX import", "Indexing WC3 map, packs, and CASC", 0.1f);
                var mapIndex = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (hasMap) IndexDirectoryInto(MapDir, mapIndex);
                if (hasPacks)
                {
                    foreach (string packSub in Directory.GetDirectories(PacksDir))
                        IndexDirectoryInto(packSub, mapIndex);
                }
                Wc3CascReader casc = null;
                if (hasCasc)
                {
                    casc = Wc3CascReader.TryOpen(CascDir, out string cascErr);
                    if (casc == null) Debug.LogWarning($"WC3 VFX import: CASC unavailable ({cascErr})");
                }

                var mdxPaths = explicitPaths != null
                    ? explicitPaths.Select(MdxPath.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                    : DiscoverEffects();
                var records = new List<EffectRecord>(mdxPaths.Count);
                var missingEffects = new List<string>();
                var decodedTextures = new Dictionary<string, string>(StringComparer.Ordinal);
                var missingTextures = new SortedSet<string>(StringComparer.Ordinal);
                var writtenPngPaths = new List<string>();

                for (int i = 0; i < mdxPaths.Count; i++)
                {
                    string mdxPath = mdxPaths[i];
                    EditorUtility.DisplayProgressBar("WC3 VFX import", mdxPath, 0.2f + 0.6f * (i / (float)Math.Max(1, mdxPaths.Count)));

                    string mdxStem = MdxPath.StripExtension(mdxPath);
                    string mdxOutPath = $"{OutRoot}/{mdxStem}.mdx.bytes";
                    byte[] mdxBytes;
                    string mdxSource;
                    if (!overwriteExisting && File.Exists(mdxOutPath))
                    {
                        mdxBytes = File.ReadAllBytes(mdxOutPath);
                        mdxSource = $"Local ({mdxOutPath})";
                    }
                    else if (TryResolveMdx(mdxPath, mapIndex, casc, out mdxBytes, out mdxSource))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(mdxOutPath));
                        File.WriteAllBytes(mdxOutPath, mdxBytes);
                    }
                    else if (File.Exists(mdxOutPath))
                    {
                        mdxBytes = File.ReadAllBytes(mdxOutPath);
                        mdxSource = $"Local ({mdxOutPath})";
                    }
                    else
                    {
                        missingEffects.Add(mdxPath);
                        continue;
                    }

                    var def = MdxDefinition.Parse(mdxPath, mdxBytes);

                    var rec = new EffectRecord { Path = mdxPath, SourceLabel = mdxSource, Definition = def };
                    foreach (var tex in def.Textures)
                    {
                        string stem = !string.IsNullOrEmpty(tex.NormalizedStem)
                            ? MdxPath.Normalize(tex.NormalizedStem)
                            : !string.IsNullOrEmpty(tex.Image) ? MdxPath.StripExtension(tex.Image) : "";

                        if (string.IsNullOrEmpty(stem))
                        {
                            string slotNote = tex.ReplaceableId != 0 ? $"ReplaceableId={tex.ReplaceableId}" : "MISSING (empty texture)";
                            rec.Textures.Add((tex, "(replaceable)", slotNote));
                            continue;
                        }

                        if (!decodedTextures.TryGetValue(stem, out string texSource))
                        {
                            string existingPng = $"{OutRoot}/{stem}.png";
                            if (!overwriteExisting && File.Exists(existingPng))
                            {
                                texSource = $"Local ({existingPng})";
                                decodedTextures[stem] = texSource;
                                writtenPngPaths.Add(existingPng);
                            }
                            else if (TryExtractTexture(stem, mapIndex, casc, out texSource, out string pngPath, out string err))
                            {
                                decodedTextures[stem] = texSource;
                                writtenPngPaths.Add(pngPath);
                            }
                            else if (File.Exists(existingPng))
                            {
                                texSource = $"Local ({existingPng})";
                                decodedTextures[stem] = texSource;
                                writtenPngPaths.Add(existingPng);
                            }
                            else
                            {
                                texSource = $"MISSING ({err})";
                                decodedTextures[stem] = texSource;
                                missingTextures.Add($"{stem} ({tex.Image})");
                            }
                        }
                        rec.Textures.Add((tex, stem, texSource));
                    }
                    records.Add(rec);
                }

                for (int i = 0; i < SeedTextures.Length; i++)
                {
                    string stem = MdxPath.StripExtension(SeedTextures[i]);
                    if (string.IsNullOrEmpty(stem) || decodedTextures.ContainsKey(stem)) continue;
                    string existingPng = $"{OutRoot}/{stem}.png";
                    if (!overwriteExisting && File.Exists(existingPng))
                    {
                        decodedTextures[stem] = $"Local ({existingPng})";
                        writtenPngPaths.Add(existingPng);
                    }
                    else if (TryExtractTexture(stem, mapIndex, casc, out string texSource, out string pngPath, out string err))
                    {
                        decodedTextures[stem] = texSource;
                        writtenPngPaths.Add(pngPath);
                    }
                    else if (File.Exists(existingPng))
                    {
                        decodedTextures[stem] = $"Local ({existingPng})";
                        writtenPngPaths.Add(existingPng);
                    }
                    else
                    {
                        decodedTextures[stem] = $"MISSING ({err})";
                        missingTextures.Add(stem);
                    }
                }

                EditorUtility.DisplayProgressBar("WC3 VFX import", "Refreshing Unity assets", 0.85f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                EnsureTextureImporterSettings(writtenPngPaths);
                EnsureShaderReferenceMaterial();

                if (explicitPaths == null)
                {
                    EditorUtility.DisplayProgressBar("WC3 VFX import", "Writing wc3_coverage.txt", 0.95f);
                    WriteCoverageReport(records, missingEffects, decodedTextures, missingTextures);
                }
                AssetDatabase.Refresh();

                int resolvedTexCount = decodedTextures.Values.Count(v => !v.StartsWith("MISSING", StringComparison.Ordinal));
                Debug.Log($"WC3 VFX import: {records.Count}/{mdxPaths.Count} effects, {resolvedTexCount}/{decodedTextures.Count} textures, " +
                    $"{missingEffects.Count} missing effects, {missingTextures.Count} missing textures. Report: {ReportPath}");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        public static List<string> DiscoverEffects()
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (string s in SeedEffects)
                if (MdxPath.IsMdx(s)) found.Add(MdxPath.Normalize(s));

            ScanTypeForMdxStrings(typeof(Fbt.View.AbilityVisual), found);
            ScanTypeForMdxStrings(typeof(Fbt.View.ItemVisual), found);
            ScanTypeForMdxStrings(typeof(Fbt.View.UnitViews), found);

            var list = found.ToList();
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        static void ScanTypeForMdxStrings(Type rootType, HashSet<string> sink)
        {
            const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags instanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var visitedVisuals = new HashSet<Fbt.View.AbilityVisual>();

            void InspectVisual(Fbt.View.AbilityVisual vis)
            {
                if (vis == null || !visitedVisuals.Add(vis)) return;
                foreach (var f in typeof(Fbt.View.AbilityVisual).GetFields(instanceFlags))
                {
                    if (f.FieldType == typeof(string) && f.GetValue(vis) is string s && MdxPath.IsMdx(s))
                        sink.Add(MdxPath.Normalize(s));
                }
                InspectVisual(vis.Boosted);
            }

            void ScanSingleType(Type t)
            {
                foreach (var f in t.GetFields(staticFlags))
                {
                    if (f.FieldType == typeof(string))
                    {
                        string val = (f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null)) as string;
                        if (MdxPath.IsMdx(val)) sink.Add(MdxPath.Normalize(val));
                    }
                    else if (f.FieldType == typeof(Fbt.View.AbilityVisual))
                    {
                        InspectVisual(f.GetValue(null) as Fbt.View.AbilityVisual);
                    }
                }
                foreach (var nested in t.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                    ScanSingleType(nested);
            }

            ScanSingleType(rootType);
        }

        static void IndexDirectoryInto(string rootDir, Dictionary<string, string> index)
        {
            string fullRoot = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            int prefixLen = fullRoot.Length + 1;

            var dirs = new Stack<string>();
            dirs.Push(fullRoot);
            while (dirs.Count > 0)
            {
                string dir = dirs.Pop();
                foreach (string file in Directory.GetFiles(dir))
                {
                    string rel = file.Substring(prefixLen).Replace('\\', '/').ToLowerInvariant();
                    if (!index.ContainsKey(rel)) index[rel] = file;
                }
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string name = Path.GetFileName(sub);
                    if (string.Equals(name, "tools", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(name, ".git", StringComparison.OrdinalIgnoreCase))
                        continue;
                    dirs.Push(sub);
                }
            }
        }

        static bool TryResolveMdx(string normMdxPath, Dictionary<string, string> mapIndex, Wc3CascReader casc,
            out byte[] bytes, out string sourceLabel)
        {
            bytes = null;
            sourceLabel = null;

            bool hasSubdir = normMdxPath.IndexOf('/') >= 0;
            bool isMapImported = normMdxPath.StartsWith("war3mapimported/", StringComparison.Ordinal);
            string fileName = Path.GetFileName(normMdxPath);
            // Explicit non-war3mapimported paths (e.g. abilities/...) must not be shadowed by war3mapimported/<file>.
            string[] mapCandidates = !hasSubdir || isMapImported
                ? new[] { normMdxPath, fileName, "war3mapimported/" + fileName }
                : new[] { normMdxPath };
            foreach (string cand in mapCandidates)
            {
                if (mapIndex.TryGetValue(cand, out string fullPath) && File.Exists(fullPath))
                {
                    bytes = File.ReadAllBytes(fullPath);
                    sourceLabel = $"Map ({cand})";
                    return true;
                }
            }

            string cascKey = "war3.w3mod:" + normMdxPath;
            if (casc != null && casc.TryReadFile(cascKey, out bytes))
            {
                sourceLabel = $"CASC ({cascKey})";
                return true;
            }
            return false;
        }

        static bool TryExtractTexture(string stem, Dictionary<string, string> mapIndex, Wc3CascReader casc,
            out string sourceLabel, out string pngAssetPath, out string error)
        {
            sourceLabel = null;
            pngAssetPath = $"{OutRoot}/{stem}.png";
            string lastError = null;
            var triedMapPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            int slash = stem.LastIndexOf('/');
            string bareStem = slash >= 0 ? stem.Substring(slash + 1) : stem;

            // 1) Exact relative stem under mapDir
            foreach (string ext in MapTexExts)
            {
                string cand = stem + ext;
                if (triedMapPaths.Add(cand) && mapIndex.TryGetValue(cand, out string diskPath) && File.Exists(diskPath))
                {
                    if (Wc3BlpDecoder.ConvertToPng(ext, File.ReadAllBytes(diskPath), diskPath, pngAssetPath, BlpCli, out error))
                    {
                        sourceLabel = $"Map ({cand})";
                        return true;
                    }
                    lastError = error;
                }
            }

            // 2) Exact relative stem in local WC3 CASC when an explicit subdirectory is given (e.g. Textures\Smoke.blp),
            // matching War3.exe VFS lookup so custom root files like Smoke.blp never shadow stock Textures\*.blp assets.
            if (casc != null && slash >= 0)
            {
                foreach (string ext in CascTexExts)
                {
                    string cascKey = $"war3.w3mod:{stem}{ext}";
                    if (casc.TryReadFile(cascKey, out byte[] rawBytes))
                    {
                        if (Wc3BlpDecoder.ConvertToPng(ext, rawBytes, null, pngAssetPath, BlpCli, out error))
                        {
                            sourceLabel = $"CASC ({cascKey})";
                            return true;
                        }
                        lastError = error;
                    }
                }
            }

            // 3) Bare filename fallback in mapDir root, mapDir/war3mapImported, and mapDir/textures
            string[] prefixes = { "", "war3mapimported/", "textures/" };
            foreach (string pfx in prefixes)
            {
                foreach (string ext in MapTexExts)
                {
                    string cand = pfx + bareStem + ext;
                    if (triedMapPaths.Add(cand) && mapIndex.TryGetValue(cand, out string diskPath) && File.Exists(diskPath))
                    {
                        if (Wc3BlpDecoder.ConvertToPng(ext, File.ReadAllBytes(diskPath), diskPath, pngAssetPath, BlpCli, out error))
                        {
                            sourceLabel = $"Map ({cand})";
                            return true;
                        }
                        lastError = error;
                    }
                }
            }

            // 4) Local WC3 CASC fallback (exact root stem or textures/<bareStem>)
            if (casc != null)
            {
                string[] cascStems = slash >= 0
                    ? (!string.Equals(stem, "textures/" + bareStem, StringComparison.OrdinalIgnoreCase)
                        ? new[] { "textures/" + bareStem }
                        : Array.Empty<string>())
                    : new[] { stem, "textures/" + bareStem };
                foreach (string cs in cascStems)
                {
                    foreach (string ext in CascTexExts)
                    {
                        string cascKey = $"war3.w3mod:{cs}{ext}";
                        if (casc.TryReadFile(cascKey, out byte[] rawBytes))
                        {
                            if (Wc3BlpDecoder.ConvertToPng(ext, rawBytes, null, pngAssetPath, BlpCli, out error))
                            {
                                sourceLabel = $"CASC ({cascKey})";
                                return true;
                            }
                            lastError = error;
                        }
                    }
                }
            }

            error = lastError ?? "not found in Map or CASC";
            return false;
        }

        internal static void ApplyTextureSettings(TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 1;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        static void EnsureTextureImporterSettings(List<string> pngAssetPaths)
        {
            foreach (string assetPath in pngAssetPaths)
            {
                if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter ti)) continue;
                bool needsReimport = ti.textureType != TextureImporterType.Default
                    || ti.npotScale != TextureImporterNPOTScale.None
                    || !ti.sRGBTexture
                    || ti.alphaSource != TextureImporterAlphaSource.FromInput
                    || ti.alphaIsTransparency
                    || !ti.mipmapEnabled
                    || ti.wrapMode != TextureWrapMode.Repeat
                    || ti.filterMode != FilterMode.Trilinear
                    || ti.anisoLevel != 1
                    || ti.textureCompression != TextureImporterCompression.CompressedHQ;
                if (needsReimport)
                {
                    ApplyTextureSettings(ti);
                    ti.SaveAndReimport();
                }
            }
        }

        static void WriteCoverageReport(
            List<EffectRecord> records,
            List<string> missingEffects,
            Dictionary<string, string> decodedTextures,
            SortedSet<string> missingTextures)
        {
            int clean = records.Count(r => r.Definition.UnsupportedChunks.Count == 0);
            int resolvedTex = decodedTextures.Values.Count(v => !v.StartsWith("MISSING", StringComparison.Ordinal));

            var byChunk = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var r in records)
                foreach (string ch in r.Definition.UnsupportedChunks.Distinct(StringComparer.Ordinal))
                    byChunk[ch] = byChunk.TryGetValue(ch, out int c) ? c + 1 : 1;

            var sb = new StringBuilder();
            sb.AppendLine("Generated by Fbt/VFX/Import WC3 Effects. Do not edit.");
            sb.AppendLine($"Effects: {records.Count}, fully supported: {clean}. Unique textures: {resolvedTex}/{decodedTextures.Count}. " +
                $"Missing effects: {missingEffects.Count}. Missing textures: {missingTextures.Count}.");
            sb.AppendLine();

            sb.AppendLine("Unsupported MDX chunks, by number of effects using them:");
            if (byChunk.Count == 0)
                sb.AppendLine("  (none)");
            else
                foreach (var kv in byChunk.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal))
                    sb.AppendLine($"{kv.Value,5}  {kv.Key}");
            sb.AppendLine();

            foreach (var r in records.OrderBy(x => x.Path, StringComparer.Ordinal))
            {
                var d = r.Definition;
                sb.AppendLine($"=== {r.Path} ===");
                sb.AppendLine($"  Source: {r.SourceLabel}");
                sb.AppendLine($"  Model: '{d.ModelName}' (MDX v{d.Version})");
                sb.AppendLine($"  Geosets: {d.GeosetCount}, ParticleEmitter2: {d.ParticleEmitter2Count}, " +
                    $"RibbonEmitters: {d.RibbonEmitterCount}, GlobalSequences: {d.GlobalSequences.Count}");
                if (d.Sequences.Count == 0)
                {
                    sb.AppendLine("  Sequences: (none)");
                }
                else
                {
                    sb.AppendLine($"  Sequences ({d.Sequences.Count}):");
                    foreach (var seq in d.Sequences)
                        sb.AppendLine($"    - {seq.Name} [{seq.StartFrame}..{seq.EndFrame}] {(seq.NonLooping ? "non-loop" : "loop")}");
                }

                if (r.Textures.Count == 0)
                {
                    sb.AppendLine("  Textures: (none)");
                }
                else
                {
                    sb.AppendLine($"  Textures ({r.Textures.Count}):");
                    foreach (var (tex, stem, src) in r.Textures)
                        sb.AppendLine($"    - {stem} <- '{tex.Image}' [flags={tex.Flags}, repl={tex.ReplaceableId}] -> {src}");
                }

                string unsupported = d.UnsupportedChunks.Count == 0 ? "(none)" : string.Join(", ", d.UnsupportedChunks);
                sb.AppendLine($"  UnsupportedChunks: {unsupported}");
                sb.AppendLine();
            }

            if (SeedTextures.Length > 0)
            {
                sb.AppendLine("=== Standalone textures ===");
                foreach (string raw in SeedTextures)
                {
                    string stem = MdxPath.StripExtension(raw);
                    string src = decodedTextures.TryGetValue(stem, out string s) ? s : "MISSING";
                    sb.AppendLine($"  - {stem} -> {src}");
                }
                sb.AppendLine();
            }

            if (missingEffects.Count > 0)
            {
                sb.AppendLine("Missing effects:");
                foreach (string m in missingEffects) sb.AppendLine("  " + m);
            }
            if (missingTextures.Count > 0)
            {
                sb.AppendLine("Missing textures:");
                foreach (string m in missingTextures) sb.AppendLine("  " + m);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, sb.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
        }

        static void EnsureShaderReferenceMaterial()
        {
            var shader = Shader.Find("Fbt/Wc3Mdx");
            if (shader == null) return;
            string matPath = $"{OutRoot}/_shader_ref.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null && existing.shader == shader) return;
            if (existing != null)
            {
                existing.shader = shader;
                EditorUtility.SetDirty(existing);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(matPath));
                AssetDatabase.CreateAsset(new Material(shader) { name = "_shader_ref" }, matPath);
            }
            AssetDatabase.SaveAssets();
        }
    }

    sealed class Wc3VfxTexturePostprocessor : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/VfxWc3/", StringComparison.OrdinalIgnoreCase)) return;
            Wc3MdxImporter.ApplyTextureSettings((TextureImporter)assetImporter);
        }
    }
}
