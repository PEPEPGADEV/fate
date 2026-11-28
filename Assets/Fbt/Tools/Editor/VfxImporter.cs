using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Fbt.Vfx;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Fbt.Tools
{
    /// <summary>
    /// Imports the addon's particle effects: every .vpcf the game scripts name, with its children,
    /// decompiled from the addon's compiled .vpcf_c (one format, vpcf66) by Source2Viewer CLI, and
    /// every texture they use, from the addon or from the Dota install. Output goes to
    /// Assets/Art/Vfx/Resources/vfx so the view loads it by the Source path. Writes a coverage
    /// report of classes the runtime does not implement yet.
    /// </summary>
    static partial class VfxImporter
    {
        // Override per machine via env vars (defaults match the primary author's paths).
        static string Env(string name, string fallback) =>
            Environment.GetEnvironmentVariable(name) is string v && v.Length > 0 ? v : fallback;
        static string Addon => Env("FBT_DOTA_ADDON", @"H:\mcp\fate_balance_tendency");
        static string Cli => Env("FBT_SOURCE2VIEWER_CLI", @"H:\mcp\source2viewer\Source2Viewer-CLI.exe");
        static string DotaDir => Env("FBT_DOTA_DIR", @"H:\SteamLibrary\steamapps\common\dota 2 beta");
        static string DotaPak => Path.Combine(DotaDir, "game", "dota", "pak01_dir.vpk");
        // Created by ChatGPT/Codex: shared Valve flare textures live in core, outside Dota's VPK.
        static string CorePak => Path.Combine(DotaDir, "game", "core", "pak01_dir.vpk");

        const string OutRoot = "Assets/Art/Vfx/Resources/vfx";
        const string ReportPath = "Assets/Art/Vfx/coverage.txt";
        static string Cache => Path.GetFullPath("Library/FbtVfxCache");

        [MenuItem("Fbt/VFX/Import Particles")]
        static void Import()
        {
            if (!Directory.Exists(Addon) || !File.Exists(Cli))
            {
                Debug.LogError($"VFX import: set env vars FBT_DOTA_ADDON (got '{Addon}'), FBT_SOURCE2VIEWER_CLI (got '{Cli}'), and FBT_DOTA_DIR (got '{DotaDir}').");
                return;
            }
            try
            {
                EditorUtility.DisplayProgressBar("VFX import", "Decompiling particles", 0.1f);
                string particleCache = Path.Combine(Cache, "particles");
                if (Directory.Exists(particleCache)) Directory.Delete(particleCache, true);
                RunCli($"-i \"{Path.Combine(Addon, "game", "particles")}\" --recursive -d -o \"{particleCache}\" --threads 8");

                // Created by ChatGPT/Codex: vpcf66 text is already canonical; preserve edits newer than the compiled addon.
                string contentRoot = Path.Combine(Addon, "content");
                foreach (string source in Directory.GetFiles(Path.Combine(contentRoot, "particles"), "*.vpcf", SearchOption.AllDirectories))
                {
                    string text = File.ReadAllText(source);
                    int headerEnd = text.IndexOf('\n');
                    if (headerEnd < 0 || !text.StartsWith("<!-- kv3 ") || !text.Substring(0, headerEnd).Contains("format:vpcf66:")) continue;
                    string destination = Path.Combine(Cache, source.Substring(contentRoot.Length + 1).ToLowerInvariant());
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    File.WriteAllText(destination, text);
                }

                var (effects, missing) = Closure(particleCache);
                EditorUtility.DisplayProgressBar("VFX import", $"Copying {effects.Count} effects", 0.3f);
                foreach (var path in effects)
                {
                    string dst = Path.Combine(OutRoot, path + ".txt");
                    if (File.Exists(dst)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(Path.Combine(Cache, path), dst);
                }

                var textures = effects
                    .SelectMany(p => TextureDependencies(File.ReadAllText(Path.Combine(Cache, p))))
                    .Distinct().ToList();
                EditorUtility.DisplayProgressBar("VFX import", $"Extracting {textures.Count} textures", 0.5f);
                var missingTextures = ExtractTextures(textures);

                EditorUtility.DisplayProgressBar("VFX import", "Models and override materials", 0.8f);
                ImportStockModels();
                var missingMaterials = CopyOverrideMaterials(effects);
                AssetDatabase.Refresh();
                var table = WriteModelTable();

                EditorUtility.DisplayProgressBar("VFX import", "Coverage report", 0.9f);
                WriteReport(effects, missing, missingTextures, table, missingMaterials);
                AssetDatabase.Refresh();
                Debug.Log($"VFX import: {effects.Count} effects, {textures.Count} textures, {missing.Count} missing effects. Report: {ReportPath}");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // Created by ChatGPT/Codex: renderer defaults are real dependencies even when omitted from the vpcf.
        static IEnumerable<string> TextureDependencies(string text)
        {
            var definition = new ParticleSystemDefinition("import textures", text, null);
            var explicitPaths = Regex.Matches(text, "resource:\"([^\"]+\\.vtex)\"").Cast<Match>().Select(m => m.Groups[1].Value);
            return explicitPaths.Concat(definition.Renderers.OfType<SpriteCard>().SelectMany(r => r.Layers).Select(l => l.Texture))
                .Where(p => !string.IsNullOrEmpty(p)).Select(p => p.ToLowerInvariant()).Distinct();
        }

        static readonly string[] StockParticlePrefixes =
        {
            "particles/units/heroes/hero_obsidian_destroyer/",
            "particles/units/heroes/hero_ringmaster/",
            "particles/units/heroes/hero_abaddon/",
            "particles/items2_fx/teleport_",
            "particles/items2_fx/refresher",
            "particles/econ/events/fall_2021/teleport_",
        };

        // Created by ChatGPT/Codex: incrementally extracts missing stock Dota child particles and their textures into OutRoot.
        internal static int ImportMissingStockParticles()
        {
            if (!File.Exists(Cli) || !File.Exists(DotaPak) || !Directory.Exists(OutRoot)) return 0;
            var queue = new Queue<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in Directory.GetFiles(OutRoot, "*.vpcf.txt", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), "m_ChildRef = resource:\"([^\"]+)\""))
                    queue.Enqueue(m.Groups[1].Value.ToLowerInvariant());

            var added = new List<string>();
            while (queue.Count > 0)
            {
                string p = queue.Dequeue();
                if (!seen.Add(p)) continue;
                string dst = Path.Combine(OutRoot, p + ".txt");
                if (File.Exists(dst))
                {
                    foreach (Match m in Regex.Matches(File.ReadAllText(dst), "m_ChildRef = resource:\"([^\"]+)\""))
                        queue.Enqueue(m.Groups[1].Value.ToLowerInvariant());
                    continue;
                }
                if (!StockParticlePrefixes.Any(prefix => p.StartsWith(prefix, StringComparison.Ordinal))) continue;
                string cached = Path.Combine(Cache, p);
                if (!File.Exists(cached))
                    RunCli($"-i \"{DotaPak}\" -f \"{p}_c\" -d -o \"{Cache}\"");
                if (!File.Exists(cached)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(cached, dst, true);
                added.Add(dst);
                foreach (Match m in Regex.Matches(File.ReadAllText(dst), "m_ChildRef = resource:\"([^\"]+)\""))
                    queue.Enqueue(m.Groups[1].Value.ToLowerInvariant());
            }
            if (added.Count > 0)
            {
                var textures = added
                    .SelectMany(f => TextureDependencies(File.ReadAllText(f)))
                    .Where(t => !File.Exists(Path.Combine(OutRoot, t.Substring(0, t.Length - ".vtex".Length) + ".png")))
                    .Distinct().ToList();
                if (textures.Count > 0) ExtractTextures(textures);
                AssetDatabase.Refresh();
            }
            return added.Count;
        }

        /// <summary>Effects the scripts and vmdl anim events name, plus their children, as lowercase "particles/....vpcf".</summary>
        static (List<string> found, List<string> missing) Closure(string particleCache)
        {
            var scripts = Directory.GetFiles(Path.Combine(Addon, "game", "scripts"), "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".lua") || f.EndsWith(".kv") || f.EndsWith(".txt"));
            var queue = new Queue<string>();
            foreach (var f in scripts)
                foreach (Match m in Regex.Matches(File.ReadAllText(f), @"particles/[\w/\.\-]+\.vpcf"))
                    queue.Enqueue(m.Value.ToLowerInvariant());

            // Created by ChatGPT/Codex: scan non-disabled AE_CL_CREATE_PARTICLE_EFFECT events inside .vmdl models.
            string modelsDir = Path.Combine(Addon, "content", "models");
            if (Directory.Exists(modelsDir))
                foreach (var vmdl in Directory.GetFiles(modelsDir, "*.vmdl", SearchOption.AllDirectories))
                    foreach (var ev in Fbt.Core.VmdlModel.Parse(File.ReadAllText(vmdl)).ParticleEvents)
                        if (!string.IsNullOrEmpty(ev.Particle)) queue.Enqueue(ev.Particle.ToLowerInvariant());

            var seen = new HashSet<string>();
            var found = new List<string>();
            var missing = new List<string>();
            while (queue.Count > 0)
            {
                string p = queue.Dequeue();
                if (!seen.Add(p)) continue;
                string file = Path.Combine(Cache, p);
                if (!File.Exists(file) && File.Exists(DotaPak) && StockParticlePrefixes.Any(prefix => p.StartsWith(prefix, StringComparison.Ordinal)))
                    RunCli($"-i \"{DotaPak}\" -f \"{p}_c\" -d -o \"{Cache}\"");
                if (!File.Exists(file)) { missing.Add(p); continue; }
                found.Add(p);
                foreach (Match m in Regex.Matches(File.ReadAllText(file), "m_ChildRef = resource:\"([^\"]+)\""))
                    queue.Enqueue(m.Groups[1].Value.ToLowerInvariant());
            }
            found.Sort();
            missing.Sort();
            return (found, missing);
        }

        /// <summary>
        /// Copies each m_hOverrideMaterial .vmat the addon or Dota VPK has (as name.vmat.txt) with the textures it
        /// names, for the model renderer; returns the ones neither has (drawn as the ghost stand-in).
        /// </summary>
        static List<string> CopyOverrideMaterials(List<string> effects)
        {
            var paths = effects
                .SelectMany(p => Regex.Matches(File.ReadAllText(Path.Combine(Cache, p)), "m_hOverrideMaterial = resource:\"([^\"]+)\"").Cast<Match>())
                .Select(m => m.Groups[1].Value.ToLowerInvariant()).Distinct().OrderBy(p => p).ToList();
            string vmatCache = Path.Combine(Cache, "override_vmats");
            if (Directory.Exists(vmatCache)) Directory.Delete(vmatCache, true);
            Directory.CreateDirectory(vmatCache);

            var fromDota = paths.Where(v => !File.Exists(Path.Combine(Addon, "content", v))).Select(v => v + "_c").ToList();
            if (fromDota.Count > 0 && File.Exists(DotaPak))
                for (int k = 0; k < fromDota.Count; k += 40)
                    RunCli($"-i \"{DotaPak}\" -f \"{string.Join(",", fromDota.Skip(k).Take(40))}\" -d -o \"{vmatCache}\"");

            var missing = new List<string>();
            foreach (var vmat in paths)
            {
                string src = Path.Combine(Addon, "content", vmat);
                bool fromPak = false;
                if (!File.Exists(src))
                {
                    src = Path.Combine(vmatCache, vmat);
                    fromPak = true;
                }
                if (!File.Exists(src)) { missing.Add(vmat); continue; }
                string text = File.ReadAllText(src);
                string dst = Path.Combine(OutRoot, vmat + ".txt");
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.WriteAllText(dst, text);
                string pakDir = Path.GetDirectoryName(src);
                foreach (Match t in Regex.Matches(text, "\"?Texture\\w+\"?\\s+\"([^\"]+\\.(png|tga|jpg))\""))
                {
                    string tex = t.Groups[1].Value.ToLowerInvariant();
                    if (tex.StartsWith("materials/default/", StringComparison.Ordinal)) continue;
                    string texSrc = Path.Combine(Addon, "content", tex);
                    if (!File.Exists(texSrc) && fromPak)
                    {
                        texSrc = Path.Combine(vmatCache, tex);
                        if (!File.Exists(texSrc)) texSrc = Path.Combine(pakDir, Path.GetFileName(tex));
                    }
                    if (!File.Exists(texSrc)) continue;
                    string texDst = Path.Combine(OutRoot, tex);
                    Directory.CreateDirectory(Path.GetDirectoryName(texDst));
                    File.Copy(texSrc, texDst, true);
                }
            }
            return missing;
        }

        /// <summary>Preserves stock skin .vmat.txt and textures referenced by ParticleModelSkins prefabs across full OutRoot rebuilds.</summary>
        static List<(string relPath, string backupPath)> BackupStockSkinAssets()
        {
            var backedUp = new List<(string, string)>();
            if (!Directory.Exists(OutRoot)) return backedUp;
            string backupRoot = Path.Combine(Cache, "stock_skins");
            if (Directory.Exists(backupRoot)) Directory.Delete(backupRoot, true);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Save(string rel)
            {
                rel = rel.Replace('\\', '/').TrimStart('/');
                if (!seen.Add(rel)) return;
                string src = Path.Combine(OutRoot, rel);
                if (!File.Exists(src)) return;
                string dst = Path.Combine(backupRoot, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(src, dst, true);
                backedUp.Add((rel, dst));
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Art" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var skins = prefab != null ? prefab.GetComponent<Fbt.View.ParticleModelSkins>() : null;
                if (skins?.Materials == null) continue;
                foreach (var vmat in skins.Materials)
                {
                    if (string.IsNullOrEmpty(vmat)) continue;
                    string vmatRel = vmat.ToLowerInvariant() + ".txt";
                    Save(vmatRel);
                    string vmatFile = Path.Combine(OutRoot, vmatRel);
                    if (!File.Exists(vmatFile)) continue;
                    string text = File.ReadAllText(vmatFile);
                    foreach (Match t in Regex.Matches(text, "\"?Texture\\w+\"?\\s+\"([^\"]+\\.(png|tga|jpg))\""))
                        Save(t.Groups[1].Value.ToLowerInvariant());
                }
            }
            return backedUp;
        }

        static void RestoreStockSkinAssets(List<(string relPath, string backupPath)> backedUp)
        {
            foreach (var (rel, src) in backedUp)
            {
                string dst = Path.Combine(OutRoot, rel);
                if (File.Exists(dst)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(src, dst, true);
            }
        }

        const string ModelTablePath = OutRoot + "/models.asset";

        /// <summary>
        /// Maps the Source path of every model imported under Assets/Art (a .vmdl with its primary FBX beside it)
        /// to its asset, found by the vmdl's name among the addon's content/models.
        /// </summary>
        static Fbt.View.VfxModelTable WriteModelTable()
        {
            string content = Path.Combine(Addon, "content");
            var addonModels = Directory.GetFiles(Path.Combine(content, "models"), "*.vmdl", SearchOption.AllDirectories)
                .GroupBy(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.First());
            var table = ScriptableObject.CreateInstance<Fbt.View.VfxModelTable>();
            var addedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var vmdlFile in Directory.GetFiles("Assets/Art", "*.vmdl", SearchOption.AllDirectories))
            {
                string stem = Path.GetFileNameWithoutExtension(vmdlFile).ToLowerInvariant();
                if (!addonModels.TryGetValue(stem, out var source)) continue;
                var parsed = Fbt.Core.VmdlModel.Parse(File.ReadAllText(vmdlFile));
                string dir = Path.GetDirectoryName(vmdlFile);
                string fbx = Path.ChangeExtension(vmdlFile, ".fbx");
                if (!File.Exists(fbx) && !string.IsNullOrEmpty(parsed.PrimaryMeshSource))
                    fbx = Path.Combine(dir, parsed.PrimaryMeshSource);
                fbx = fbx.Replace('\\', '/');
                var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (modelAsset == null) continue;
                string path = source.Substring(content.Length + 1).Replace('\\', '/').ToLowerInvariant();
                if (addedPaths.Add(path))
                    table.entries.Add(new Fbt.View.VfxModelTable.Entry { path = path, model = modelAsset });
            }
            // Created by ChatGPT/Codex: converted stock meshes keep their explicit Source path.
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Art" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab == null) continue;
                var stock = prefab.GetComponent<Fbt.View.ParticleModelSkins>();
                if (stock != null && !string.IsNullOrEmpty(stock.SourcePath) && addedPaths.Add(stock.SourcePath.ToLowerInvariant()))
                    table.entries.Add(new Fbt.View.VfxModelTable.Entry { path = stock.SourcePath.ToLowerInvariant(), model = prefab });
            }
            AssetDatabase.DeleteAsset(ModelTablePath);
            AssetDatabase.CreateAsset(table, ModelTablePath);
            return table;
        }

        // Created by ChatGPT/Codex: exports missing stock Dota VPK particle meshes (Rin gem, Kiritsugu bullet, Heracles rock)
        // with the exact SourceSphere conversion: undo 0.0254 glTF scale, apply 0.01 game scale, reflect X, flip V, reverse winding.
        [MenuItem("Fbt/VFX/Import Stock Models")]
        public static void ImportStockModelsAndTable()
        {
            ImportStockModels(refreshMaterials: true);
            AssetDatabase.Refresh();
            WriteModelTable();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        internal static string ResolveGltfBaseColorUri(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var imgBlock = Regex.Match(json, "\"images\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            var uris = new List<string>();
            if (imgBlock.Success)
                foreach (Match m in Regex.Matches(imgBlock.Groups[1].Value, "\"uri\"\\s*:\\s*\"([^\"]+)\""))
                    uris.Add(m.Groups[1].Value);

            var bc = Regex.Match(json, "\"baseColorTexture\"\\s*:\\s*\\{[^}]*\"index\"\\s*:\\s*(\\d+)");
            if (bc.Success && int.TryParse(bc.Groups[1].Value, out int texIdx) && uris.Count > 0)
            {
                var texBlock = Regex.Match(json, "\"textures\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
                if (texBlock.Success)
                {
                    var sources = Regex.Matches(texBlock.Groups[1].Value, "\"source\"\\s*:\\s*(\\d+)");
                    if (texIdx < sources.Count && int.TryParse(sources[texIdx].Groups[1].Value, out int imgIdx)
                        && imgIdx >= 0 && imgIdx < uris.Count)
                        return uris[imgIdx];
                }
            }
            string colorPng = uris.FirstOrDefault(u => u.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                && u.IndexOf("_color", StringComparison.OrdinalIgnoreCase) >= 0);
            if (colorPng != null) return colorPng;
            return uris.FirstOrDefault(u => u.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
        }

    }
}
