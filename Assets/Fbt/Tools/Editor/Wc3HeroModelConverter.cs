using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using Fbt.Vfx;
using UnityEditor;

namespace Fbt.Tools
{
    /// <summary>
    /// Bakes a classic WC3 hero `.mdx` and its textures into the hero art layout that `VmdlModelImporter`
    /// reads (the same layout as Li Shuwen's NeoDex export): `name.fbx` (`Wc3FbxWriter`), `.png` textures
    /// (`Wc3BlpDecoder`) and `name.fbtmodel.json` with one clip per sequence. Node tracks are sampled
    /// per sequence at 30 fps with the runtime's `MdxTrackEvaluator`, so playback matches `MdxInstance`.
    /// </summary>
    public static partial class Wc3HeroModelConverter
    {
        const int Fps = 30;
        const int GapFrames = 10;
        const float MinSequenceMs = 50f;
        const float RotTolDeg = 0.02f, PosTol = 0.02f, ScaleTol = 0.0005f, MinScale = 1e-4f;
        public const float DefaultTargetHeight = 230f; // game units (cm): heroes stand 2.2–2.4 m

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [MenuItem("Fbt/Models/Convert WC3 Hero MDX...")]
        static void ConvertMenu()
        {
            string mdx = EditorUtility.OpenFilePanel("WC3 hero model", "", "mdx");
            if (string.IsNullOrEmpty(mdx)) return;
            string dir = EditorUtility.SaveFolderPanel("Hero art folder (name = loadout key)", "Assets/Art/Heroes", "");
            if (string.IsNullOrEmpty(dir)) return;
            try
            {
                UnityEngine.Debug.Log(Convert(mdx, dir, Path.GetFileName(dir)));
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"WC3 hero conversion failed: {ex}");
            }
        }

        /// <summary>
        /// Writes textures, manifest and FBX into <paramref name="outDir"/> and imports them (textures first,
        /// so the FBX finds them). <paramref name="scaleOverride"/> &gt; 0 replaces the height-normalized scale.
        /// Returns a report: clips, scale, and every simplification made.
        /// </summary>
        public static string Convert(string mdxPath, string outDir, string name, float targetHeight = DefaultTargetHeight, float scaleOverride = 0f)
        {
            var def = MdxDefinition.Parse(Path.GetFileName(mdxPath), File.ReadAllBytes(mdxPath));
            var report = new StringBuilder($"WC3 hero {Path.GetFileName(mdxPath)} → {outDir}/{name}.fbx\n");
            var warnings = new List<string>();
            Directory.CreateDirectory(outDir);

            // Nodes in evaluation order (parents first), unique names.
            var nodes = def.NodesById;
            var pivot = new Vector3[nodes.Length];
            for (int id = 0; id < nodes.Length; id++)
                if (nodes[id] != null) pivot[id] = Face(nodes[id].PivotPoint);
            var order = def.NodeEvalOrder.Where(id => (uint)id < (uint)nodes.Length && nodes[id] != null).ToArray();
            var fbxIndex = new Dictionary<int, int>();
            var writer = new Wc3FbxWriter();
            var usedNames = new HashSet<string>(StringComparer.Ordinal);
            int flagged = 0;
            foreach (int id in order)
            {
                var n = nodes[id];
                const MdxNodeFlags Unsupported = MdxNodeFlags.DontInheritTranslation | MdxNodeFlags.DontInheritRotation
                    | MdxNodeFlags.DontInheritScaling | MdxNodeFlags.Billboarded | MdxNodeFlags.BillboardedLockX
                    | MdxNodeFlags.BillboardedLockY | MdxNodeFlags.BillboardedLockZ | MdxNodeFlags.CameraAnchored;
                if ((n.Flags & Unsupported) != 0) flagged++;
                string nodeName = Unique(string.IsNullOrWhiteSpace(n.Name) ? $"Node{id}" : n.Name.Trim(), usedNames);
                bool hasParent = (uint)n.ParentId < (uint)nodes.Length && nodes[n.ParentId] != null && fbxIndex.ContainsKey(n.ParentId);
                var fn = new Wc3FbxWriter.Node
                {
                    Name = nodeName,
                    Parent = hasParent ? fbxIndex[n.ParentId] : -1,
                    BindPosition = new[] { pivot[id].X, pivot[id].Y, pivot[id].Z },
                };
                fbxIndex[id] = writer.Nodes.Count;
                writer.Nodes.Add(fn);
            }
            if (flagged > 0) warnings.Add($"shortcut: {flagged} nodes use DontInherit/billboard flags, baked as plain inheritance");

            // Sequences laid out on one 30 fps take with gaps; one clip each.
            var seqs = def.Sequences.Where(s => s.EndFrame - s.StartFrame >= MinSequenceMs).ToList();
            foreach (var s in def.Sequences.Except(seqs)) warnings.Add($"skipped sequence '{s.Name}' ({s.EndFrame - s.StartFrame} ms)");
            var seqStart = new int[seqs.Count];
            var seqFrames = new int[seqs.Count];
            int frame = 0, samples = 0;
            for (int i = 0; i < seqs.Count; i++)
            {
                seqStart[i] = frame;
                seqFrames[i] = Math.Max(1, (int)Math.Round((seqs[i].EndFrame - seqs[i].StartFrame) * Fps / 1000.0));
                frame += seqFrames[i] + GapFrames;
                samples += seqFrames[i] + 1;
            }
            writer.TakeFrames = Math.Max(1, frame - GapFrames);

            // Sample every node per sequence frame (WC3 defaults where a track has no key in the sequence).
            int globalTracks = 0;
            var model = new Matrix4x4[nodes.Length];
            int standIndex = seqs.FindIndex(s => s.Name.Trim().StartsWith("stand", StringComparison.OrdinalIgnoreCase));
            if (standIndex < 0) standIndex = 0;
            var tS = new Vector3[order.Length][];
            var rS = new Quaternion[order.Length][];
            var sS = new Vector3[order.Length][];
            for (int oi = 0; oi < order.Length; oi++)
            {
                var n = nodes[order[oi]];
                if (IsGlobal(def, n.Translation) || IsGlobal(def, n.Rotation) || IsGlobal(def, n.Scaling)) globalTracks++;
                tS[oi] = new Vector3[samples];
                rS[oi] = new Quaternion[samples];
                sS[oi] = new Vector3[samples];
                int k = 0;
                for (int si = 0; si < seqs.Count; si++)
                {
                    var seq = seqs[si];
                    float dur = seq.EndFrame - seq.StartFrame;
                    for (int f = 0; f <= seqFrames[si]; f++, k++)
                    {
                        float ms = Math.Min(f * 1000f / Fps, dur);
                        tS[oi][k] = Face(EvalVec3(def, n.Translation, seq, ms, Vector3.Zero));
                        rS[oi][k] = Face(EvalQuat(def, n.Rotation, seq, ms));
                        sS[oi][k] = FaceScale(EvalVec3(def, n.Scaling, seq, ms, Vector3.One));
                    }
                }
            }
            if (globalTracks > 0) warnings.Add($"shortcut: {globalTracks} nodes follow global sequences, baked as restarting with each clip");

            int standSample = 0;
            for (int si = 0; si < standIndex; si++) standSample += seqFrames[si] + 1;
            for (int oi = 0; oi < order.Length; oi++)
            {
                var p = pivot[order[oi]];
                var fn = writer.Nodes[oi];
                Vector3 parentPivot = fn.Parent >= 0 ? pivot[order[fn.Parent]] : Vector3.Zero;
                Vector3 rest = p - parentPivot;
                fn.Translation = new[] { rest.X, rest.Y, rest.Z };
                BakeTranslation(fn, tS[oi], rest, seqFrames, seqStart);
                BakeRotation(fn, rS[oi], seqFrames, seqStart);
                BakeScale(fn, sS[oi], seqFrames, seqStart);

                // Stand pose model matrices (row vectors, as MdxInstance) for height normalization.
                var t = tS[oi][standSample];
                var local = Matrix4x4.CreateTranslation(-p) * Matrix4x4.CreateScale(sS[oi][standSample])
                    * Matrix4x4.CreateFromQuaternion(rS[oi][standSample]) * Matrix4x4.CreateTranslation(p + t);
                model[order[oi]] = fn.Parent >= 0 ? local * model[order[fn.Parent]] : local;
            }

            // Materials and textures (written and imported before the FBX that maps them).
            var materialOf = new int[def.Materials.Length];
            var manifestMaterials = new List<(string name, string texture, bool twoSided, bool alphaClip)>();
            var pngByTexture = new Dictionary<int, string>();
            string mdxDir = Path.GetDirectoryName(mdxPath);
            string blpCli = Environment.GetEnvironmentVariable("FBT_BLP_CLI");
            var usedMaterialNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int mi = 0; mi < def.Materials.Length; mi++)
            {
                var layers = def.Materials[mi].Layers ?? Array.Empty<MdxLayer>();
                var layer = layers.Length > 0 ? layers[0] : null;
                int texId = layer?.TextureId ?? -1;
                string png = texId >= 0 && texId < def.Textures.Count ? ConvertTexture(def.Textures[texId], texId, mdxDir, outDir, blpCli, pngByTexture, warnings) : null;
                string matName = Unique(png != null ? Path.GetFileNameWithoutExtension(png) : $"material_{mi}", usedMaterialNames);
                bool twoSided = layers.Any(l => (l.Shading & MdxShadingFlags.TwoSided) != 0);
                var filter = layer?.FilterMode ?? MdxFilterMode.None;
                bool alphaClip = filter == MdxFilterMode.Transparent || filter == MdxFilterMode.Blend || filter == MdxFilterMode.AlphaKey;
                if (filter >= MdxFilterMode.Additive && filter != MdxFilterMode.AlphaKey)
                    warnings.Add($"shortcut: material {mi} ({matName}) uses {filter}, imported opaque");
                if (layers.Length > 1) warnings.Add($"shortcut: material {mi} ({matName}) keeps only its first of {layers.Length} layers");
                materialOf[mi] = writer.Materials.Count;
                writer.Materials.Add(matName);
                manifestMaterials.Add((matName, png, twoSided, alphaClip));
            }
            if (writer.Materials.Count == 0) writer.Materials.Add("material_0");

            // Geoset visibility (GEOA alpha, e.g. a weapon shown only in attacks): a skinned FBX has no per-mesh
            // alpha, so hidden geosets skin to copies of their bones under one node that scales to ~0 while hidden.
            int flippedGeosets = 0, unskinned = 0, staticNode = -1;
            var visible = SampleGeosetVisibility(def, seqs, seqFrames, samples, warnings);
            var visRigs = BuildVisibilityRigs(def, writer, fbxIndex, visible, usedNames, seqFrames, seqStart, ref staticNode, out int[] visSig);

            // Geosets: model-space meshes skinned by averaged matrix groups (v800 hard skinning).
            float minZ = float.MaxValue, maxZ = float.MinValue;
            for (int gi = 0; gi < def.Geosets.Length; gi++)
            {
                var g = def.Geosets[gi];
                int vc = g.Vertices.Length;
                var mesh = new Wc3FbxWriter.Mesh
                {
                    Name = $"Geoset_{gi + 1}",
                    Material = (uint)g.MaterialId < (uint)materialOf.Length ? materialOf[g.MaterialId] : 0,
                    Positions = new float[vc * 3],
                    Normals = new float[vc * 3],
                    Uvs = new float[vc * 2],
                    Triangles = g.Faces.Select(f => (int)f).ToArray(),
                };
                var uv = g.UvSets != null && g.UvSets.Length > 0 ? g.UvSets[0] : null;
                var clusters = new Dictionary<int, Wc3FbxWriter.Cluster>();
                var rig = visSig[gi] >= 0 ? visRigs[visSig[gi]] : null;
                bool hiddenAtStand = rig != null && !visible[gi][standSample];
                for (int v = 0; v < vc; v++)
                {
                    var p = Face(g.Vertices[v]);
                    var nrm = v < g.Normals.Length ? Face(g.Normals[v]) : Vector3.UnitZ;
                    mesh.Positions[v * 3] = p.X; mesh.Positions[v * 3 + 1] = p.Y; mesh.Positions[v * 3 + 2] = p.Z;
                    mesh.Normals[v * 3] = nrm.X; mesh.Normals[v * 3 + 1] = nrm.Y; mesh.Normals[v * 3 + 2] = nrm.Z;
                    if (uv != null && v < uv.Length) { mesh.Uvs[v * 2] = uv[v].X; mesh.Uvs[v * 2 + 1] = 1f - uv[v].Y; }

                    int gIdx = v < g.VertexGroup.Length ? g.VertexGroup[v] : -1;
                    var bones = (uint)gIdx < (uint)g.Groups.Length ? g.Groups[gIdx].Where(b => fbxIndex.ContainsKey(b)).ToArray() : Array.Empty<int>();
                    if (bones.Length == 0)
                    {
                        unskinned++;
                        if (staticNode < 0)
                        {
                            staticNode = writer.Nodes.Count;
                            writer.Nodes.Add(new Wc3FbxWriter.Node { Name = Unique("MdxStatic", usedNames) });
                        }
                        AddWeight(clusters, rig == null ? staticNode : rig[staticNode], v, 1f);
                        continue;
                    }
                    bool hidden = hiddenAtStand;
                    var sum = Vector3.Zero;
                    foreach (int b in bones)
                    {
                        AddWeight(clusters, rig == null ? fbxIndex[b] : rig[fbxIndex[b]], v, 1f / bones.Length);
                        var m = model[b];
                        if (Math.Abs(m.GetDeterminant()) < 1e-6f) hidden = true;
                        sum += Vector3.Transform(p, m);
                    }
                    if (!hidden)
                    {
                        float z = sum.Z / bones.Length;
                        minZ = Math.Min(minZ, z);
                        maxZ = Math.Max(maxZ, z);
                    }
                }
                mesh.Clusters.AddRange(clusters.Values);
                if (FixWinding(mesh)) flippedGeosets++;
                writer.Meshes.Add(mesh);
            }
            int smoothed = SmoothSeamNormals(writer.Meshes);
            if (smoothed > 0) warnings.Add($"{smoothed} seam vertices share averaged normals (WC3 draws these geosets unshaded, URP lights them)");
            if (unskinned > 0) warnings.Add($"{unskinned} unskinned vertices bound to static node MdxStatic");
            if (visRigs.Length > 0) warnings.Add($"{visRigs.Length} visibility rigs ({visRigs.Sum(r => r.Count)} copied bones) scale hidden geosets to ~0 at their bones' common parent; clip fades grow and shrink them");
            if (flippedGeosets > 0) warnings.Add($"{flippedGeosets} geosets had clockwise winding, flipped to match their normals");

            float scale = 1f;
            if (scaleOverride > 0f) scale = scaleOverride;
            else if (targetHeight > 0f && maxZ > 1f) scale = (float)Math.Round(targetHeight / maxZ, 2);

            // Manifest before FBX: VmdlModelImporter reads it while importing the FBX.
            var clipNames = new HashSet<string>(StringComparer.Ordinal);
            var json = new StringBuilder();
            json.Append("{\n");
            json.Append($"  \"primaryMeshSource\": \"{name}.fbx\",\n");
            json.Append($"  \"scale\": {scale.ToString("0.0###", Inv)},\n");
            json.Append("  \"materials\": [\n");
            var withTexture = manifestMaterials.Where(m => m.texture != null).ToList();
            for (int i = 0; i < withTexture.Count; i++)
            {
                var m = withTexture[i];
                json.Append($"    {{ \"from\": \"{m.name}\", \"texture\": \"{m.texture}\", \"twoSided\": {Bool(m.twoSided)}, \"alphaClip\": {Bool(m.alphaClip)} }}{(i + 1 < withTexture.Count ? "," : "")}\n");
            }
            json.Append("  ],\n");
            json.Append("  \"hiddenNodes\": [],\n");
            json.Append("  \"clips\": [\n");
            report.Append("clips (frames at 30 fps):\n");
            for (int i = 0; i < seqs.Count; i++)
            {
                string clip = UniqueClip(ClipName(seqs[i].Name), clipNames);
                bool loop = clip.StartsWith("stand") || clip.StartsWith("walk") || clip.StartsWith("run");
                json.Append("    {\n");
                json.Append($"      \"name\": \"{clip}\",\n");
                json.Append($"      \"source\": \"{name}.fbx\",\n");
                json.Append($"      \"startFrame\": {seqStart[i]},\n");
                json.Append($"      \"endFrame\": {seqStart[i] + seqFrames[i]},\n");
                json.Append($"      \"looping\": {Bool(loop)},\n");
                json.Append("      \"fadeIn\": 0.2,\n");
                json.Append("      \"fadeOut\": 0.2,\n");
                json.Append("      \"bodygroups\": []\n");
                json.Append($"    }}{(i + 1 < seqs.Count ? "," : "")}\n");
                report.Append($"  {clip} ← '{seqs[i].Name}' {seqFrames[i] / (float)Fps:0.00}s{(loop ? " loop" : "")}\n");
            }
            json.Append("  ]\n}\n");

            string assetDir = ToAssetPath(outDir);
            if (assetDir != null) AssetDatabase.Refresh();
            File.WriteAllText(Path.Combine(outDir, name + ".fbtmodel.json"), json.ToString(), new UTF8Encoding(false));
            writer.Write(Path.Combine(outDir, name + ".fbx"));
            if (assetDir != null) AssetDatabase.Refresh();

            report.Append($"nodes {writer.Nodes.Count}, geosets {writer.Meshes.Count}, materials {writer.Materials.Count}, textures {pngByTexture.Count}\n");
            report.Append($"stand height {maxZ:0.#} (min z {minZ:0.#}) → scale {scale.ToString("0.0###", Inv)} ({maxZ * scale / 100f:0.00} m)\n");
            foreach (var wn in warnings) report.Append("- ").Append(wn).Append('\n');
            return report.ToString();
        }

        // WC3 units face +X; Unity's FBX import mirrors X, which turned converted heroes to face -X (sideways to
        // the view's LookRotation). The whole model turns -90° about the up axis (+X → -Y), so the imported hero
        // faces Unity +Z like every other hero. Applied to pivots, vertices, normals and every track sample, it is
        // a rigid rotation of the skinned result; scale axes X/Y swap under the quarter turn.
        static readonly Quaternion FaceTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2f);
        static Vector3 Face(Vector3 v) => new Vector3(v.Y, -v.X, v.Z);
        static Quaternion Face(Quaternion q) => FaceTurn * q * Quaternion.Conjugate(FaceTurn);
        static Vector3 FaceScale(Vector3 s) => new Vector3(s.Y, s.X, s.Z);

        static string ToAssetPath(string dir)
        {
            string full = Path.GetFullPath(dir).Replace('\\', '/');
            string root = Path.GetFullPath(UnityEngine.Application.dataPath).Replace('\\', '/');
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? "Assets" + full.Substring(root.Length) : null;
        }

        static string Bool(bool b) => b ? "true" : "false";

        static string Unique(string name, HashSet<string> used)
        {
            string result = name;
            for (int i = 1; !used.Add(result); i++) result = $"{name} {i}";
            return result;
        }

        // Two sequences with one name (Cartethyia's two 'spell 1'): spell_1, spell_1b, spell_1c. A letter, not
        // "_2", which would read as WC3's multi-part 'Spell 1-2'.
        static string UniqueClip(string name, HashSet<string> used)
        {
            string result = name;
            for (char c = 'b'; !used.Add(result); c++) result = name + c;
            return result;
        }

        static string ClipName(string seqName)
        {
            var sb = new StringBuilder();
            foreach (char ch in (seqName ?? "").Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
            }
            string s = sb.ToString().TrimEnd('_');
            return s.Length > 0 ? s : "clip";
        }

        static void AddWeight(Dictionary<int, Wc3FbxWriter.Cluster> clusters, int node, int vertex, float weight)
        {
            if (!clusters.TryGetValue(node, out var c)) clusters[node] = c = new Wc3FbxWriter.Cluster { Node = node };
            int at = c.Indexes.Count - 1;
            if (at >= 0 && c.Indexes[at] == vertex) { c.Weights[at] += weight; return; }
            c.Indexes.Add(vertex);
            c.Weights.Add(weight);
        }

        // Coincident vertices (UV seams, geoset borders) whose normals differ by under 60° get their mean, so
        // lit shading has no seam lines; harder creases stay split.
        static int SmoothSeamNormals(List<Wc3FbxWriter.Mesh> meshes)
        {
            var groups = new Dictionary<(long, long, long), List<(Wc3FbxWriter.Mesh mesh, int vertex)>>();
            foreach (var m in meshes)
                for (int v = 0; v < m.Positions.Length / 3; v++)
                {
                    var key = ((long)Math.Round(m.Positions[v * 3] * 100f), (long)Math.Round(m.Positions[v * 3 + 1] * 100f), (long)Math.Round(m.Positions[v * 3 + 2] * 100f));
                    if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<(Wc3FbxWriter.Mesh, int)>();
                    list.Add((m, v));
                }
            int changed = 0;
            foreach (var list in groups.Values)
            {
                if (list.Count < 2) continue;
                var normals = list.Select(e => Vector3.Normalize(new Vector3(e.mesh.Normals[e.vertex * 3], e.mesh.Normals[e.vertex * 3 + 1], e.mesh.Normals[e.vertex * 3 + 2]))).ToArray();
                for (int i = 0; i < list.Count; i++)
                {
                    var sum = Vector3.Zero;
                    foreach (var other in normals)
                        if (Vector3.Dot(normals[i], other) >= 0.5f) sum += other;
                    if (sum.LengthSquared() < 1e-8f) continue;
                    var n = Vector3.Normalize(sum);
                    if (Vector3.Dot(n, normals[i]) > 0.99999f) continue;
                    var (mesh, vertex) = list[i];
                    mesh.Normals[vertex * 3] = n.X; mesh.Normals[vertex * 3 + 1] = n.Y; mesh.Normals[vertex * 3 + 2] = n.Z;
                    changed++;
                }
            }
            return changed;
        }

        // FBX front faces are counter-clockwise; flip a geoset whose faces point against its vertex normals.
        static bool FixWinding(Wc3FbxWriter.Mesh m)
        {
            double score = 0;
            var p = m.Positions;
            var n = m.Normals;
            var tri = m.Triangles;
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                int a = tri[i] * 3, b = tri[i + 1] * 3, c = tri[i + 2] * 3;
                var e1 = new Vector3(p[b] - p[a], p[b + 1] - p[a + 1], p[b + 2] - p[a + 2]);
                var e2 = new Vector3(p[c] - p[a], p[c + 1] - p[a + 1], p[c + 2] - p[a + 2]);
                var avg = new Vector3(n[a] + n[b] + n[c], n[a + 1] + n[b + 1] + n[c + 1], n[a + 2] + n[b + 2] + n[c + 2]);
                score += Vector3.Dot(Vector3.Cross(e1, e2), avg);
            }
            if (score >= 0) return false;
            for (int i = 0; i + 2 < tri.Length; i += 3) (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]);
            return true;
        }

        static string ConvertTexture(MdxTexture tex, int texId, string mdxDir, string outDir, string blpCli,
            Dictionary<int, string> pngByTexture, List<string> warnings)
        {
            if (pngByTexture.TryGetValue(texId, out var done)) return done;
            if (tex.ReplaceableId != 0 || string.IsNullOrWhiteSpace(tex.Image))
            {
                warnings.Add($"texture {texId} is replaceable #{tex.ReplaceableId}: no file, material left untextured");
                return pngByTexture[texId] = null;
            }
            string src = ResolveTexture(mdxDir, tex.Image);
            if (src == null)
            {
                warnings.Add($"texture {tex.Image} not found beside the model");
                return pngByTexture[texId] = null;
            }
            string png = Path.GetFileNameWithoutExtension(src) + ".png";
            if (!Wc3BlpDecoder.ConvertToPng(Path.GetExtension(src), File.ReadAllBytes(src), src, Path.Combine(outDir, png), blpCli, out string error))
            {
                warnings.Add($"texture {tex.Image}: {error}");
                return pngByTexture[texId] = null;
            }
            return pngByTexture[texId] = png;
        }

        static string ResolveTexture(string mdxDir, string image)
        {
            string rel = image.Replace('\\', '/');
            string stem = Path.GetFileNameWithoutExtension(rel);
            foreach (var ext in new[] { Path.GetExtension(rel), ".blp", ".dds", ".tga", ".png" })
            {
                if (string.IsNullOrEmpty(ext)) continue;
                string relExt = Path.ChangeExtension(rel, ext);
                foreach (var candidate in new[] { Path.Combine(mdxDir, relExt), Path.Combine(mdxDir, stem + ext) })
                    if (File.Exists(candidate)) return candidate;
                var found = Directory.GetFiles(mdxDir, stem + ext, SearchOption.AllDirectories).FirstOrDefault();
                if (found != null) return found;
            }
            return null;
        }

        static bool IsGlobal<T>(MdxDefinition def, MdxTrack<T> track) =>
            track != null && track.Keys.Length > 0 && (uint)track.GlobalSeqId < (uint)def.GlobalSequences.Count;

        static Vector3 EvalVec3(MdxDefinition def, MdxTrack<Vector3> track, MdxSequence seq, float ms, Vector3 fallback)
        {
            if (track == null || track.Keys.Length == 0) return fallback;
            if (IsGlobal(def, track))
            {
                int dur = def.GlobalSequences[track.GlobalSeqId];
                return MdxTrackEvaluator.TryEvalVector3At(track, dur > 0 ? ms % dur : 0f, 0, dur, out var g, true) ? g : fallback;
            }
            return MdxTrackEvaluator.TryEvalVector3At(track, seq.StartFrame + ms, seq.StartFrame, seq.EndFrame, out var v) ? v : fallback;
        }

        static Quaternion EvalQuat(MdxDefinition def, MdxTrack<Quaternion> track, MdxSequence seq, float ms)
        {
            if (track == null || track.Keys.Length == 0) return Quaternion.Identity;
            if (IsGlobal(def, track))
            {
                int dur = def.GlobalSequences[track.GlobalSeqId];
                return MdxTrackEvaluator.TryEvalQuaternionAt(track, dur > 0 ? ms % dur : 0f, 0, dur, out var g, true) ? g : Quaternion.Identity;
            }
            return MdxTrackEvaluator.TryEvalQuaternionAt(track, seq.StartFrame + ms, seq.StartFrame, seq.EndFrame, out var q) ? q : Quaternion.Identity;
        }

        static void BakeTranslation(Wc3FbxWriter.Node fn, Vector3[] t, Vector3 rest, int[] seqFrames, int[] seqStart)
        {
            var x = new float[t.Length]; var y = new float[t.Length]; var z = new float[t.Length];
            for (int i = 0; i < t.Length; i++) { x[i] = rest.X + t[i].X; y[i] = rest.Y + t[i].Y; z[i] = rest.Z + t[i].Z; }
            fn.T = Channel(new[] { x, y, z }, fn.Translation, PosTol, seqFrames, seqStart);
        }

        static void BakeScale(Wc3FbxWriter.Node fn, Vector3[] s, int[] seqFrames, int[] seqStart)
        {
            var x = new float[s.Length]; var y = new float[s.Length]; var z = new float[s.Length];
            for (int i = 0; i < s.Length; i++) { x[i] = Clamp(s[i].X); y[i] = Clamp(s[i].Y); z[i] = Clamp(s[i].Z); }
            fn.S = Channel(new[] { x, y, z }, fn.Scale, ScaleTol, seqFrames, seqStart);
        }

        static float Clamp(float s) => Math.Abs(s) >= MinScale ? s : (s < 0f ? -MinScale : MinScale);

        static void BakeRotation(Wc3FbxWriter.Node fn, Quaternion[] q, int[] seqFrames, int[] seqStart)
        {
            var x = new float[q.Length]; var y = new float[q.Length]; var z = new float[q.Length];
            var prev = Vector3.Zero;
            for (int i = 0; i < q.Length; i++)
            {
                var e = Continuous(EulerXyz(q[i]), prev);
                prev = e;
                const float Deg = 180f / MathF.PI;
                x[i] = e.X * Deg; y[i] = e.Y * Deg; z[i] = e.Z * Deg;
            }
            fn.R = Channel(new[] { x, y, z }, fn.RotationDeg, RotTolDeg, seqFrames, seqStart);
        }

        // A channel constant over every sample becomes the node's static value; otherwise reduced linear keys.
        static Wc3FbxWriter.Curve[] Channel(float[][] axes, float[] staticValue, float tol, int[] seqFrames, int[] seqStart)
        {
            bool animated = false;
            for (int a = 0; a < 3 && !animated; a++)
                foreach (float v in axes[a])
                    if (Math.Abs(v - axes[a][0]) > tol) { animated = true; break; }
            if (!animated)
            {
                for (int a = 0; a < 3; a++) staticValue[a] = axes[a].Length > 0 ? axes[a][0] : staticValue[a];
                return null;
            }
            var curves = new Wc3FbxWriter.Curve[3];
            for (int a = 0; a < 3; a++)
            {
                var frames = new List<int>();
                var values = new List<float>();
                int k = 0;
                for (int si = 0; si < seqFrames.Length; si++)
                {
                    int n = seqFrames[si] + 1;
                    Reduce(axes[a], k, n, tol, seqStart[si], frames, values);
                    k += n;
                }
                curves[a] = new Wc3FbxWriter.Curve { Frames = frames.ToArray(), Values = values.ToArray() };
            }
            return curves;
        }

        // Greedy linear key reduction inside one sequence; its first and last frames are always kept.
        static void Reduce(float[] v, int start, int count, float tol, int firstFrame, List<int> frames, List<float> values)
        {
            frames.Add(firstFrame);
            values.Add(v[start]);
            int anchor = 0;
            for (int i = 1; i < count - 1; i++)
            {
                int next = i + 1;
                for (int j = anchor + 1; j <= i; j++)
                {
                    float lerp = v[start + anchor] + (v[start + next] - v[start + anchor]) * (j - anchor) / (float)(next - anchor);
                    if (Math.Abs(lerp - v[start + j]) > tol)
                    {
                        frames.Add(firstFrame + i);
                        values.Add(v[start + i]);
                        anchor = i;
                        break;
                    }
                }
            }
            if (count > 1)
            {
                frames.Add(firstFrame + count - 1);
                values.Add(v[start + count - 1]);
            }
        }

        // FBX eEulerXYZ: R = Rz * Ry * Rx (X applied first), radians.
        static Vector3 EulerXyz(Quaternion q)
        {
            q = q.LengthSquared() > 1e-12f ? Quaternion.Normalize(q) : Quaternion.Identity;
            float r00 = 1 - 2 * (q.Y * q.Y + q.Z * q.Z), r01 = 2 * (q.X * q.Y - q.Z * q.W), r02 = 2 * (q.X * q.Z + q.Y * q.W);
            float r10 = 2 * (q.X * q.Y + q.Z * q.W), r20 = 2 * (q.X * q.Z - q.Y * q.W);
            float r21 = 2 * (q.Y * q.Z + q.X * q.W), r22 = 1 - 2 * (q.X * q.X + q.Y * q.Y);
            if (r20 < -0.99999f) return new Vector3(MathF.Atan2(r01, r02), MathF.PI / 2f, 0f);
            if (r20 > 0.99999f) return new Vector3(MathF.Atan2(-r01, -r02), -MathF.PI / 2f, 0f);
            return new Vector3(MathF.Atan2(r21, r22), MathF.Asin(-r20), MathF.Atan2(r10, r00));
        }

        // Picks the equivalent Euler triple nearest the previous key so linear curves never spin the long way.
        static Vector3 Continuous(Vector3 e, Vector3 prev)
        {
            var a = Wrap(e, prev);
            var b = Wrap(new Vector3(e.X + MathF.PI, MathF.PI - e.Y, e.Z + MathF.PI), prev);
            float da = Math.Abs(a.X - prev.X) + Math.Abs(a.Y - prev.Y) + Math.Abs(a.Z - prev.Z);
            float db = Math.Abs(b.X - prev.X) + Math.Abs(b.Y - prev.Y) + Math.Abs(b.Z - prev.Z);
            return da <= db ? a : b;
        }

        static Vector3 Wrap(Vector3 e, Vector3 prev) => new Vector3(Near(e.X, prev.X), Near(e.Y, prev.Y), Near(e.Z, prev.Z));

        static float Near(float angle, float target)
        {
            const float TwoPi = MathF.PI * 2f;
            return angle + TwoPi * MathF.Round((target - angle) / TwoPi);
        }
    }
}
