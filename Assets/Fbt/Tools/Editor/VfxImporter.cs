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
        // Shared Valve flare textures live in core, outside Dota's VPK.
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

                // Vpcf66 text is already canonical; preserve edits newer than the compiled addon.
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
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(Path.Combine(Cache, path), dst, true);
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

        // Renderer defaults are real dependencies even when omitted from the vpcf.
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

        /// <summary>Effects the scripts and vmdl anim events name, plus their children, as lowercase "particles/....vpcf".</summary>
        static (List<string> found, List<string> missing) Closure(string particleCache)
        {
            var scripts = Directory.GetFiles(Path.Combine(Addon, "game", "scripts"), "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".lua") || f.EndsWith(".kv") || f.EndsWith(".txt"));
            var queue = new Queue<string>();
            foreach (var f in scripts)
                foreach (Match m in Regex.Matches(File.ReadAllText(f), @"particles/[\w/\.\-]+\.vpcf"))
                    queue.Enqueue(m.Value.ToLowerInvariant());

            // Scan non-disabled AE_CL_CREATE_PARTICLE_EFFECT events inside .vmdl models.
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
        /// Copies each m_hOverrideMaterial and m_hMaterial .vmat the addon or Dota VPK has (as name.vmat.txt) with the
        /// textures it names, for model and projected decal renderers; returns the ones neither has.
        /// </summary>
        static List<string> CopyOverrideMaterials(List<string> effects)
        {
            var paths = effects
                .SelectMany(p => Regex.Matches(File.ReadAllText(Path.Combine(Cache, p)), "(?:m_hOverrideMaterial|m_hMaterial) = resource:\"([^\"]+\\.vmat)\"").Cast<Match>())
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

        const string ModelTablePath = OutRoot + "/models.asset";

        /// <summary>
        /// Maps the Source path of every model imported under Assets/Art (a .vmdl with its primary FBX beside it)
        /// to its asset, found by the vmdl's name among the addon's content/models.
        /// </summary>
        static Fbt.View.VfxModelTable WriteModelTable()
        {
            var table = ScriptableObject.CreateInstance<Fbt.View.VfxModelTable>();
            var addedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string content = Path.Combine(Addon, "content");
            string modelsDir = Path.Combine(content, "models");
            if (Directory.Exists(modelsDir))
            {
                var addonModels = Directory.GetFiles(modelsDir, "*.vmdl", SearchOption.AllDirectories)
                    .GroupBy(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant())
                    .ToDictionary(g => g.Key, g => g.First());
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
            }
            else
            {
                var existing = AssetDatabase.LoadAssetAtPath<Fbt.View.VfxModelTable>(ModelTablePath);
                if (existing != null && existing.entries != null)
                {
                    foreach (var e in existing.entries)
                    {
                        if (string.IsNullOrEmpty(e.path) || e.model == null) continue;
                        if (e.model.GetComponent<Fbt.View.ParticleModelSkins>() != null) continue;
                        string key = e.path.ToLowerInvariant();
                        if (addedPaths.Add(key))
                            table.entries.Add(new Fbt.View.VfxModelTable.Entry { path = key, model = e.model });
                    }
                }
            }
            // Converted stock meshes keep their explicit Source path.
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

        // Exports missing stock Dota VPK particle meshes (Rin gem, Kiritsugu bullet, Heracles rock)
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
            Dictionary<string, object> root;
            try { root = Fbt.Core.Kv3.Parse(json); }
            catch { return null; }

            var uris = new List<string>();
            if (root.TryGetValue("images", out var imgsObj) && imgsObj is List<object> imgs)
                foreach (var item in imgs)
                    if (item is Dictionary<string, object> img && img.TryGetValue("uri", out var u) && u is string us)
                        uris.Add(us);
            if (uris.Count == 0) return null;

            if (root.TryGetValue("materials", out var matsObj) && matsObj is List<object> mats
                && root.TryGetValue("textures", out var texsObj) && texsObj is List<object> texs)
            {
                foreach (var item in mats)
                {
                    if (!(item is Dictionary<string, object> mat)
                        || !mat.TryGetValue("pbrMetallicRoughness", out var pbrObj) || !(pbrObj is Dictionary<string, object> pbr)
                        || !pbr.TryGetValue("baseColorTexture", out var bcObj) || !(bcObj is Dictionary<string, object> bc)
                        || !bc.TryGetValue("index", out var idxObj))
                        continue;
                    int texIdx = Convert.ToInt32(idxObj);
                    if (texIdx >= 0 && texIdx < texs.Count && texs[texIdx] is Dictionary<string, object> tex
                        && tex.TryGetValue("source", out var srcObj))
                    {
                        int imgIdx = Convert.ToInt32(srcObj);
                        if (imgIdx >= 0 && imgIdx < uris.Count)
                            return uris[imgIdx];
                    }
                }
            }
            string colorPng = uris.FirstOrDefault(u => u.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                && u.IndexOf("_color", StringComparison.OrdinalIgnoreCase) >= 0);
            return colorPng ?? uris.FirstOrDefault(u => u.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
        }

    }
}
