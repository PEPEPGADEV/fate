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
    static class VfxImporter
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
                var preservedStock = BackupStockSkinAssets();
                EditorUtility.DisplayProgressBar("VFX import", $"Copying {effects.Count} effects", 0.3f);
                if (Directory.Exists(OutRoot)) Directory.Delete(OutRoot, true);
                foreach (var path in effects)
                {
                    string dst = Path.Combine(OutRoot, path + ".txt");
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(Path.Combine(Cache, path), dst);
                }

                var textures = effects
                    .SelectMany(p => TextureDependencies(File.ReadAllText(Path.Combine(Cache, p))))
                    .Distinct().ToList();
                EditorUtility.DisplayProgressBar("VFX import", $"Extracting {textures.Count} textures", 0.5f);
                var missingTextures = ExtractTextures(textures);

                EditorUtility.DisplayProgressBar("VFX import", "Models and override materials", 0.8f);
                var missingMaterials = CopyOverrideMaterials(effects);
                RestoreStockSkinAssets(preservedStock);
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

        /// <summary>Effects the scripts name, plus their children, as lowercase "particles/....vpcf".</summary>
        static (List<string> found, List<string> missing) Closure(string particleCache)
        {
            var scripts = Directory.GetFiles(Path.Combine(Addon, "game", "scripts"), "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".lua") || f.EndsWith(".kv") || f.EndsWith(".txt"));
            var queue = new Queue<string>();
            foreach (var f in scripts)
                foreach (Match m in Regex.Matches(File.ReadAllText(f), @"particles/[\w/\.\-]+\.vpcf"))
                    queue.Enqueue(m.Value.ToLowerInvariant());

            var seen = new HashSet<string>();
            var found = new List<string>();
            var missing = new List<string>();
            while (queue.Count > 0)
            {
                string p = queue.Dequeue();
                if (!seen.Add(p)) continue;
                string file = Path.Combine(Cache, p);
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
        /// Copies each m_hOverrideMaterial .vmat the addon has (as name.vmat.txt) with the textures it
        /// names, for the model renderer; returns the ones it does not have (drawn as the ghost stand-in).
        /// </summary>
        static List<string> CopyOverrideMaterials(List<string> effects)
        {
            var paths = effects
                .SelectMany(p => Regex.Matches(File.ReadAllText(Path.Combine(Cache, p)), "m_hOverrideMaterial = resource:\"([^\"]+)\"").Cast<Match>())
                .Select(m => m.Groups[1].Value.ToLowerInvariant()).Distinct().OrderBy(p => p).ToList();
            var missing = new List<string>();
            foreach (var vmat in paths)
            {
                string src = Path.Combine(Addon, "content", vmat);
                if (!File.Exists(src)) { missing.Add(vmat); continue; }
                string text = File.ReadAllText(src);
                string dst = Path.Combine(OutRoot, vmat + ".txt");
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.WriteAllText(dst, text);
                foreach (Match t in Regex.Matches(text, "\"?Texture\\w+\"?\\s+\"([^\"]+\\.(png|tga|jpg))\""))
                {
                    string tex = t.Groups[1].Value.ToLowerInvariant();
                    string texSrc = Path.Combine(Addon, "content", tex);
                    if (!File.Exists(texSrc)) continue; // materials/default/* textures: the shader's defaults stand in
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
        /// Maps the Source path of every model imported under Assets/Art (an FBX with its .vmdl beside it)
        /// to its asset, found by the vmdl's name among the addon's content/models.
        /// </summary>
        static Fbt.View.VfxModelTable WriteModelTable()
        {
            string content = Path.Combine(Addon, "content");
            var addonModels = Directory.GetFiles(Path.Combine(content, "models"), "*.vmdl", SearchOption.AllDirectories)
                .GroupBy(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.First());
            var table = ScriptableObject.CreateInstance<Fbt.View.VfxModelTable>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art" }))
            {
                string fbx = AssetDatabase.GUIDToAssetPath(guid);
                if (!File.Exists(Path.ChangeExtension(fbx, ".vmdl"))) continue;
                if (!addonModels.TryGetValue(Path.GetFileNameWithoutExtension(fbx).ToLowerInvariant(), out var source)) continue;
                string path = source.Substring(content.Length + 1).Replace('\\', '/').ToLowerInvariant();
                table.entries.Add(new Fbt.View.VfxModelTable.Entry { path = path, model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx) });
            }
            // Created by ChatGPT/Codex: converted stock meshes keep their explicit Source path.
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Art" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab == null) continue;
                var stock = prefab.GetComponent<Fbt.View.ParticleModelSkins>();
                if (stock != null && !string.IsNullOrEmpty(stock.SourcePath))
                    table.entries.Add(new Fbt.View.VfxModelTable.Entry { path = stock.SourcePath.ToLowerInvariant(), model = prefab });
            }
            AssetDatabase.DeleteAsset(ModelTablePath);
            AssetDatabase.CreateAsset(table, ModelTablePath);
            return table;
        }

        /// <summary>Writes each texture as png (sprite sheets packed into one atlas plus a .sheet.txt); returns those not found.</summary>
        static List<string> ExtractTextures(List<string> textures)
        {
            string texCache = Path.Combine(Cache, "textures");
            if (Directory.Exists(texCache)) Directory.Delete(texCache, true);
            Directory.CreateDirectory(texCache);

            var fromDota = new List<string>();
            foreach (var t in textures)
            {
                string compiled = Path.Combine(Addon, "game", t + "_c");
                if (File.Exists(compiled))
                    RunCli($"-i \"{compiled}\" -d -o \"{Path.Combine(texCache, t)}\"");
                else
                    fromDota.Add(t + "_c");
            }
            // One call per batch keeps the command line short.
            for (int k = 0; k < fromDota.Count; k += 40)
                RunCli($"-i \"{DotaPak}\" -f \"{string.Join(",", fromDota.Skip(k).Take(40))}\" -d -o \"{texCache}\"");

            // Created by ChatGPT/Codex: retry unresolved stock dependencies in the engine's shared package.
            var fromCore = fromDota.Where(t =>
            {
                string stem = Path.Combine(texCache, t.Substring(0, t.Length - ".vtex_c".Length));
                return !File.Exists(stem + ".png") && !File.Exists(stem + ".mks");
            }).ToList();
            for (int k = 0; k < fromCore.Count; k += 40)
                RunCli($"-i \"{CorePak}\" -f \"{string.Join(",", fromCore.Skip(k).Take(40))}\" -d -o \"{texCache}\"");

            var missing = new List<string>();
            foreach (var t in textures)
            {
                string stem = Path.Combine(texCache, t.Substring(0, t.Length - ".vtex".Length));
                string dst = Path.Combine(OutRoot, t.Substring(0, t.Length - ".vtex".Length));
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                if (File.Exists(stem + ".mks")) PackSheet(stem, dst, t);
                else if (File.Exists(stem + ".png")) File.Copy(stem + ".png", dst + ".png", true);
                else missing.Add(t);
            }
            return missing;
        }

        /// <summary>
        /// Rebuilds a sprite sheet as the compiled vtex holds it. The sheet data (VTEX_EXTRA_DATA_SHEET:
        /// sequences, clamp, frame display times, cropped and uncropped UV rects) comes from the CLI's
        /// DATA block dump; the decompiled frame PNGs (listed in name.mks, in the same order) are each a
        /// cropped rect, so they are placed back at it in an atlas of the vtex's size. Writes name.png
        /// and name.sheet.txt: "sequence id clamp totalTime", then per frame "frame displayTime" and the
        /// cropped and uncropped rects (minX minY maxX maxY, Source UV: v down).
        /// </summary>
        static void PackSheet(string stem, string dst, string vtexPath)
        {
            string compiled = Path.Combine(Addon, "game", vtexPath + "_c");
            string dump = File.Exists(compiled)
                ? RunCliOutput($"-i \"{compiled}\" --block DATA")
                : RunCliOutput($"-i \"{DotaPak}\" --vpk_filepath \"{vtexPath}_c\" --block DATA");
            var sheet = ParseSheetDump(dump, out int width, out int height);
            // Created by ChatGPT/Codex: core can also supply animated sprite sheets.
            if (sheet.Count == 0 && !File.Exists(compiled))
                sheet = ParseSheetDump(RunCliOutput($"-i \"{CorePak}\" --vpk_filepath \"{vtexPath}_c\" --block DATA"), out width, out height);
            if (sheet.Count == 0) { Debug.LogWarning($"VFX: no sheet data in {vtexPath}"); return; }

            // Frame files per sequence, in .mks order (the order of the sheet's sequences); "sequence N" carries the id.
            var files = new List<List<string>>();
            var ids = new List<int>();
            foreach (var line in File.ReadAllLines(stem + ".mks"))
            {
                var parts = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && parts[0].StartsWith("sequence")) { files.Add(new List<string>()); ids.Add(int.TryParse(parts[1], out int id) ? id : files.Count - 1); }
                else if (parts.Length >= 2 && parts[0] == "frame" && files.Count > 0) files[files.Count - 1].Add(parts[1]);
            }

            var atlas = new Texture2D(width, height, TextureFormat.RGBA32, false);
            atlas.SetPixels32(new Color32[width * height]);
            string dir = Path.GetDirectoryName(stem);
            var sb = new StringBuilder();
            for (int s = 0; s < sheet.Count; s++)
            {
                var seq = sheet[s];
                sb.AppendLine(FormattableString.Invariant($"sequence {LookupId(seq, s < ids.Count ? ids[s] : s)} {(seq.clamp ? 1 : 0)} {seq.totalTime}"));
                for (int f = 0; f < seq.frames.Count; f++)
                {
                    var fr = seq.frames[f];
                    sb.AppendLine(FormattableString.Invariant(
                        $"frame {fr.time} {fr.c.x} {fr.c.y} {fr.c.z} {fr.c.w} {fr.u.x} {fr.u.y} {fr.u.z} {fr.u.w}"));
                    if (s >= files.Count || f >= files[s].Count) continue;
                    var img = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    img.LoadImage(File.ReadAllBytes(Path.Combine(dir, files[s][f])));
                    // Source UV has v down; Unity textures start at the bottom row.
                    int x = Mathf.RoundToInt(fr.c.x * width), top = Mathf.RoundToInt(fr.c.y * height);
                    int w = Math.Min(img.width, width - x), h = Math.Min(img.height, height - top);
                    if (w > 0 && h > 0)
                        atlas.SetPixels(x, height - top - h, w, h, img.GetPixels(0, img.height - h, w, h));
                    UnityEngine.Object.DestroyImmediate(img);
                }
            }
            atlas.Apply();
            File.WriteAllBytes(dst + ".png", atlas.EncodeToPNG());
            File.WriteAllText(dst + ".sheet.txt", sb.ToString());
            UnityEngine.Object.DestroyImmediate(atlas);
        }

        /// <summary>VRF SpritesheetData.GetLookupId: an unnamed sequence answers to its id, a digits-only name to that number, others to none.</summary>
        static int LookupId(SheetSequence seq, int id)
        {
            if (seq.name == "CDmeSheetSequence") return id;
            if (seq.name.Length == 0 || !seq.name.All(c => c >= '0' && c <= '9')) return -1;
            return int.TryParse(seq.name, out int n) ? n : -1;
        }

        sealed class SheetSequence { public int id; public string name = "CDmeSheetSequence"; public bool clamp; public float totalTime; public readonly List<(float time, Vector4 c, Vector4 u)> frames = new List<(float, Vector4, Vector4)>(); }

        /// <summary>Parses the CLI's text dump of a vtex DATA block (VRF Texture.WriteText).</summary>
        static List<SheetSequence> ParseSheetDump(string dump, out int width, out int height)
        {
            width = height = 0;
            var result = new List<SheetSequence>();
            SheetSequence seq = null;
            float time = 0f;
            Vector4 cropped = default;
            var num = @"(-?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)";
            var rect = new Regex($@"\{{ \( {num}, {num} \), \( {num}, {num} \) \}}");
            foreach (var raw in dump.Split('\n'))
            {
                string line = raw.Trim();
                Match m;
                if ((m = Regex.Match(line, @"^Width\s+=\s+(\d+)")).Success) width = int.Parse(m.Groups[1].Value);
                else if ((m = Regex.Match(line, @"^Height\s+=\s+(\d+)")).Success) height = int.Parse(m.Groups[1].Value);
                else if (Regex.IsMatch(line, @"^\[Sequence \d+\]:$")) { seq = new SheetSequence { id = result.Count }; result.Add(seq); }
                else if (seq == null) continue;
                else if ((m = Regex.Match(line, @"^m_name\s+=\s+'(.*)'$")).Success) seq.name = m.Groups[1].Value;
                else if ((m = Regex.Match(line, @"^m_bClamp\s+=\s+(\w+)")).Success) seq.clamp = m.Groups[1].Value == "True";
                else if ((m = Regex.Match(line, @"^m_flTotalTime\s+=\s+" + num)).Success) seq.totalTime = F(m.Groups[1].Value);
                else if ((m = Regex.Match(line, @"^m_flDisplayTime\s+=\s+" + num)).Success) time = F(m.Groups[1].Value);
                else if (line.Contains("uvCropped") && line.Contains(".0]") && (m = rect.Match(line)).Success) cropped = Rect(m);
                else if (line.Contains("uvUncropped") && line.Contains(".0]") && (m = rect.Match(line)).Success) seq.frames.Add((time, cropped, Rect(m)));
            }
            return result;

            float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
            Vector4 Rect(Match m) => new Vector4(F(m.Groups[1].Value), F(m.Groups[2].Value), F(m.Groups[3].Value), F(m.Groups[4].Value));
        }

        /// <summary>Runs the CLI and returns its standard output (block dumps exit with 255 and are still complete).</summary>
        static string RunCliOutput(string args)
        {
            var psi = new ProcessStartInfo(Cli, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = Process.Start(psi);
            p.ErrorDataReceived += (_, __) => { };
            p.BeginErrorReadLine();
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return output;
        }

        static void WriteReport(List<string> effects, List<string> missing, List<string> missingTextures,
            Fbt.View.VfxModelTable table, List<string> missingMaterials)
        {
            var missingModels = new SortedDictionary<string, HashSet<string>>();
            var byClass = new Dictionary<string, List<string>>();
            FloatInput.Unsupported.Clear();
            VectorInput.Unsupported.Clear();
            TransformInput.Unsupported.Clear();
            int clean = 0;
            // Fields set in the data that the port never reads, by "class: field" → effects.
            var unread = new Dictionary<string, HashSet<string>>();
            void Note(string key, string effect)
            {
                if (!unread.TryGetValue(key, out var set)) unread[key] = set = new HashSet<string>();
                set.Add(effect);
            }
            KvAudit.Enabled = true;
            try
            {
                foreach (var p in effects)
                {
                    var def = new ParticleSystemDefinition(p, File.ReadAllText(Path.Combine(Cache, p)), null);
                    if (def.Unsupported.Count == 0) clean++;
                    foreach (var r in def.Renderers.OfType<RenderModels>())
                        foreach (var m in r.ModelPaths)
                        {
                            if (table.Find(m) != null) continue;
                            if (!missingModels.TryGetValue(m, out var users)) missingModels[m] = users = new HashSet<string>();
                            users.Add(p);
                        }
                    foreach (var cls in def.Unsupported.Distinct())
                    {
                        if (!byClass.TryGetValue(cls, out var list)) byClass[cls] = list = new List<string>();
                        list.Add(p);
                    }
                    foreach (var u in KvAudit.Unread(def.Source, "", ParticleSystemDefinition.FunctionLists)) Note("system: " + u, p);
                    foreach (var listKey in ParticleSystemDefinition.FunctionLists)
                        foreach (var fn in new Kv(def.Source).List(listKey).OfType<Dictionary<string, object>>())
                        {
                            var f = new Kv(fn);
                            string cls = f.Str("_class");
                            if (!Functions.IsSupported(cls) || f.Bool("m_bDisableOperator")) continue;
                            foreach (var u in KvAudit.Unread(fn)) Note(cls + ": " + u, p);
                        }
                }
            }
            finally { KvAudit.Enabled = false; }

            var sb = new StringBuilder();
            sb.AppendLine("Generated by Fbt/VFX/Import Particles. Do not edit.");
            sb.AppendLine($"Effects: {effects.Count}, fully supported: {clean}. Missing (Dota stock, replace by hand): {missing.Count}. Missing textures: {missingTextures.Count}.");
            sb.AppendLine();
            sb.AppendLine("Unsupported classes, by number of effects using them:");
            foreach (var kv in byClass.OrderByDescending(k => k.Value.Count))
                sb.AppendLine($"{kv.Value.Count,5}  {kv.Key}");
            sb.AppendLine();
            sb.AppendLine("Unsupported input types: " + string.Join(", ", FloatInput.Unsupported.Concat(VectorInput.Unsupported).Concat(TransformInput.Unsupported)));
            sb.AppendLine();
            sb.AppendLine("Fields set in the data but not read by an implemented class (port them or Kv.Ignore with a reason):");
            foreach (var kv in unread.OrderByDescending(k => k.Value.Count).ThenBy(k => k.Key))
                sb.AppendLine($"{kv.Value.Count,5}  {kv.Key}");
            sb.AppendLine();
            sb.AppendLine("Missing effects:");
            foreach (var m in missing) sb.AppendLine("  " + m);
            sb.AppendLine("Missing textures:");
            foreach (var m in missingTextures) sb.AppendLine("  " + m);
            sb.AppendLine("Models not imported under Assets/Art (C_OP_RenderModels skips them), with the effects using them:");
            foreach (var kv in missingModels) sb.AppendLine($"  {kv.Key}  ({kv.Value.Count})");
            sb.AppendLine("Override materials the addon does not have (drawn as the ghost stand-in):");
            foreach (var m in missingMaterials) sb.AppendLine("  " + m);
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, sb.ToString());
        }

        static void RunCli(string args)
        {
            var psi = new ProcessStartInfo(Cli, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var p = Process.Start(psi);
            var err = new StringBuilder();
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) err.AppendLine(e.Data); };
            p.BeginErrorReadLine();
            p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) Debug.LogWarning($"Source2Viewer-CLI {args}\n{err}");
        }
    }
}
