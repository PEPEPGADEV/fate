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
    static partial class VfxImporter
    {
        static void ImportStockModels(bool refreshMaterials = false)
        {
            if (!File.Exists(DotaPak)) return;
            var specs = new (string Folder, string SourcePath, int MeshLimit, bool SplitMeshes, string[] RendererMaterials)[]
            {
                ("GemLina", "models/events/crownfall/match3/gems/gem_lina.vmdl", 2, false, null),
                ("CharlieBullet", "models/items/sniper/machine_gun_charlie/machine_gun_charlie_bullet.vmdl", 1, false, null),
                ("LandRock", "models/props_rock/land_rock002a.vmdl", 1, false, null),
                ("EffigyPedestal", "models/heroes/pedestal/effigy_aghs_standard_pedestal.vmdl", 4, false, null),
                ("DefaultWard", "models/props_gameplay/default_ward.vmdl", 4, false, null),
                ("NeutralStash", "models/props_gameplay/neutral_stash.vmdl", 4, false, null),
                ("PigBalloon", "models/props_gameplay/pig_balloon_fx.vmdl", 4, false, null),
                ("TechiesExplosion", "particles/units/heroes/hero_techies/techies_explosion_fx.vmdl", 4, false, null),
                ("SoilRupture", "models/particle/soil_rupture.vmdl", 4, false, null),
                ("RiverRocks", "models/props_nature/river_rocks002.vmdl", 4, false, null),
                ("BadAncientSphere", "models/props_structures/bad_ancient_sphere.vmdl", 4, false, null),
                ("WindrangerArcs", "models/items/windrunner/windrunner_arcana/windranger_arcana_fx_arcs.vmdl", 4, true,
                    new[]
                    {
                        "materials/models/items/windrunner/windrunner_arcana/windranger_arcana_fx_model_arcs_01.vmat",
                        "materials/models/items/windrunner/windrunner_arcana/windranger_arcana_fx_model_arc_06.vmat",
                    }),
                ("GenericSphere", "models/props_generic/sphere.vmdl", 4, false, null),
            };
            string gltfRoot = Path.Combine(Cache, "stock_gltf");
            bool anyMissing = specs.Any(s => !File.Exists($"Assets/Art/Vfx/Models/{s.Folder}/{Path.GetFileNameWithoutExtension(s.SourcePath)}.prefab"));
            if (!anyMissing && !refreshMaterials) return;
            bool cacheReady = specs.All(s => File.Exists(Path.Combine(gltfRoot, Path.ChangeExtension(s.SourcePath, ".gltf"))));
            if (!cacheReady)
            {
                if (Directory.Exists(gltfRoot)) Directory.Delete(gltfRoot, true);
                Directory.CreateDirectory(gltfRoot);
                RunCli($"-i \"{DotaPak}\" -f \"{string.Join(",", specs.Select(s => s.SourcePath + "_c"))}\" -d --gltf_export_format gltf --gltf_export_materials -o \"{gltfRoot}\"");
            }

            const float GltfToUnity = 0.01f / 0.0254f;
            foreach (var (folder, sourcePath, meshLimit, splitMeshes, rendererMaterials) in specs)
            {
                string stem = Path.GetFileNameWithoutExtension(sourcePath);
                string dstDir = $"Assets/Art/Vfx/Models/{folder}";
                string prefabPath = $"{dstDir}/{stem}.prefab";
                string gltfPath = Path.Combine(gltfRoot, Path.ChangeExtension(sourcePath, ".gltf"));
                if (!File.Exists(gltfPath)) continue;
                string gltfDir = Path.GetDirectoryName(gltfPath);
                string json = File.ReadAllText(gltfPath);
                string pngName = ResolveGltfBaseColorUri(json);

                if (File.Exists(prefabPath))
                {
                    if (refreshMaterials && !string.IsNullOrEmpty(pngName))
                    {
                        var existingMat = AssetDatabase.LoadAssetAtPath<Material>($"{dstDir}/{stem}.mat");
                        string pngSrc = Path.Combine(gltfDir, pngName);
                        string pngDst = $"{dstDir}/{pngName}";
                        if (existingMat != null && File.Exists(pngSrc))
                        {
                            var cur = existingMat.GetTexture("_BaseMap");
                            string curPath = cur != null ? AssetDatabase.GetAssetPath(cur) : null;
                            if (!string.Equals(curPath, pngDst, StringComparison.OrdinalIgnoreCase))
                            {
                                File.Copy(pngSrc, pngDst, true);
                                AssetDatabase.ImportAsset(pngDst);
                                existingMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pngDst));
                                EditorUtility.SetDirty(existingMat);
                                if (!string.IsNullOrEmpty(curPath) && curPath.StartsWith(dstDir + "/", StringComparison.OrdinalIgnoreCase))
                                    AssetDatabase.DeleteAsset(curPath);
                            }
                        }
                    }
                    continue;
                }

                Directory.CreateDirectory(dstDir);

                RunCli($"-i \"{DotaPak}\" -f \"{sourcePath}_c\" -d -o \"{gltfRoot}/vmdl\"");
                string vmdlSrc = Path.Combine(gltfRoot, "vmdl", sourcePath);
                if (File.Exists(vmdlSrc)) File.Copy(vmdlSrc, $"{dstDir}/{stem}.vmdl", true);

                string binPath = Path.Combine(gltfDir, stem + ".bin");
                if (!File.Exists(binPath)) continue;
                byte[] bin = File.ReadAllBytes(binPath);

                Texture2D baseTex = null;
                if (!string.IsNullOrEmpty(pngName))
                {
                    string pngSrc = Path.Combine(gltfDir, pngName);
                    if (File.Exists(pngSrc))
                    {
                        string pngDst = $"{dstDir}/{pngName}";
                        File.Copy(pngSrc, pngDst, true);
                        AssetDatabase.ImportAsset(pngDst);
                        baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngDst);
                    }
                }

                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = stem };
                if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0f);
                string matPath = $"{dstDir}/{stem}.mat";
                AssetDatabase.CreateAsset(mat, matPath);

                var go = new GameObject(stem);
                var skins = go.AddComponent<Fbt.View.ParticleModelSkins>();
                skins.SourcePath = sourcePath;
                skins.Materials = Array.Empty<string>();
                skins.RendererMaterials = rendererMaterials ?? Array.Empty<string>();

                if (splitMeshes)
                {
                    var parts = BuildMeshesFromGltf(json, bin, stem, meshLimit, GltfToUnity);
                    if (parts.Count == 0) { UnityEngine.Object.DestroyImmediate(go); continue; }
                    for (int pi = 0; pi < parts.Count; pi++)
                    {
                        var partMesh = parts[pi];
                        AssetDatabase.CreateAsset(partMesh, $"{dstDir}/{partMesh.name}.asset");
                        var child = new GameObject(partMesh.name);
                        child.transform.SetParent(go.transform, false);
                        child.AddComponent<MeshFilter>().sharedMesh = partMesh;
                        child.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    }
                    skins.RenderersAsBodyGroup = parts.Count > 1;
                }
                else
                {
                    var mesh = BuildMeshFromGltf(json, bin, stem, meshLimit, GltfToUnity);
                    if (mesh == null) { UnityEngine.Object.DestroyImmediate(go); continue; }
                    AssetDatabase.CreateAsset(mesh, $"{dstDir}/{stem}.asset");
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Serializable]
        sealed class GltfDoc { public GltfAccessor[] accessors; public GltfBufferView[] bufferViews; public GltfMesh[] meshes; public GltfNode[] nodes; }
        [Serializable]
        sealed class GltfNode { public int mesh = -1; public float[] matrix; public float[] translation; public float[] rotation; public float[] scale; public int[] children; }
        [Serializable]
        sealed class GltfAccessor { public int bufferView; public int byteOffset; public int count; public int componentType = 5126; }
        [Serializable]
        sealed class GltfBufferView { public int byteOffset; public int byteStride; }
        [Serializable]
        sealed class GltfMesh { public string name; public GltfPrimitive[] primitives; }
        [Serializable]
        sealed class GltfPrimitive { public GltfAttributes attributes; public int indices = -1; }
        [Serializable]
        sealed class GltfAttributes { public int POSITION = -1; public int NORMAL = -1; public int TEXCOORD_0 = -1; }

        static Matrix4x4[] ResolveGltfMeshMatrices(GltfDoc root)
        {
            var result = new Matrix4x4[root.meshes.Length];
            for (int i = 0; i < result.Length; i++) result[i] = Matrix4x4.identity;
            if (root.nodes == null || root.nodes.Length == 0) return result;
            var local = new Matrix4x4[root.nodes.Length];
            var parent = new int[root.nodes.Length];
            for (int i = 0; i < root.nodes.Length; i++) parent[i] = -1;
            for (int i = 0; i < root.nodes.Length; i++)
            {
                var n = root.nodes[i];
                if (n == null) { local[i] = Matrix4x4.identity; continue; }
                if (n.matrix != null && n.matrix.Length == 16)
                {
                    var m = new Matrix4x4();
                    for (int col = 0; col < 4; col++)
                        for (int row = 0; row < 4; row++)
                            m[row, col] = n.matrix[col * 4 + row];
                    local[i] = m;
                }
                else
                {
                    var t = n.translation != null && n.translation.Length == 3 ? new Vector3(n.translation[0], n.translation[1], n.translation[2]) : Vector3.zero;
                    var r = n.rotation != null && n.rotation.Length == 4 ? new Quaternion(n.rotation[0], n.rotation[1], n.rotation[2], n.rotation[3]) : Quaternion.identity;
                    var s = n.scale != null && n.scale.Length == 3 ? new Vector3(n.scale[0], n.scale[1], n.scale[2]) : Vector3.one;
                    local[i] = Matrix4x4.TRS(t, r, s);
                }
                if (n.children != null)
                    foreach (int c in n.children)
                        if ((uint)c < (uint)parent.Length) parent[c] = i;
            }
            var world = new Matrix4x4[root.nodes.Length];
            var done = new bool[root.nodes.Length];
            Matrix4x4 World(int idx)
            {
                if (done[idx]) return world[idx];
                done[idx] = true;
                return world[idx] = parent[idx] >= 0 ? World(parent[idx]) * local[idx] : local[idx];
            }
            for (int i = 0; i < root.nodes.Length; i++)
            {
                var n = root.nodes[i];
                if (n != null && (uint)n.mesh < (uint)result.Length)
                    result[n.mesh] = World(i);
            }
            return result;
        }

        static List<Mesh> BuildMeshesFromGltf(string json, byte[] bin, string stem, int meshLimit, float scale)
        {
            var list = new List<Mesh>();
            var root = JsonUtility.FromJson<GltfDoc>(json);
            if (root?.accessors == null || root.bufferViews == null || root.meshes == null) return list;
            var meshMatrices = ResolveGltfMeshMatrices(root);
            int take = Math.Min(root.meshes.Length, meshLimit);
            for (int m = 0; m < take; m++)
            {
                var mesh = BuildMeshRangeFromGltf(root, meshMatrices, bin, $"{stem}_{m}", m, 1, scale);
                if (mesh != null) list.Add(mesh);
            }
            return list;
        }

        static Mesh BuildMeshFromGltf(string json, byte[] bin, string name, int meshLimit, float scale)
        {
            var root = JsonUtility.FromJson<GltfDoc>(json);
            if (root?.accessors == null || root.bufferViews == null || root.meshes == null) return null;
            var meshMatrices = ResolveGltfMeshMatrices(root);
            return BuildMeshRangeFromGltf(root, meshMatrices, bin, name, 0, Math.Min(root.meshes.Length, meshLimit), scale);
        }

        static Mesh BuildMeshRangeFromGltf(GltfDoc root, Matrix4x4[] meshMatrices, byte[] bin, string name, int firstMesh, int meshCount, float scale)
        {
            (int offset, int stride, int count, int compType) Accessor(int idx)
            {
                var a = root.accessors[idx];
                var bv = root.bufferViews[a.bufferView];
                return (bv.byteOffset + a.byteOffset, bv.byteStride, a.count, a.componentType != 0 ? a.componentType : 5126);
            }

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int endMesh = Math.Min(root.meshes.Length, firstMesh + meshCount);
            for (int m = firstMesh; m < endMesh; m++)
            {
                var prims = root.meshes[m]?.primitives;
                if (prims == null) continue;
                Matrix4x4 nodeMat = meshMatrices[m];
                // Normal matrix is inverse-transpose of nodeMat; guard singular matrices.
                Matrix4x4 normMat = Mathf.Abs(nodeMat.determinant) > 1e-12f ? nodeMat.inverse.transpose : Matrix4x4.identity;
                bool flipWinding = nodeMat.determinant >= 0f;
                foreach (var primObj in prims)
                {
                    var attrs = primObj?.attributes;
                    if (attrs == null || attrs.POSITION < 0) continue;
                    int baseVertex = verts.Count;
                    var (pOff, pStride, vCount, _) = Accessor(attrs.POSITION);
                    if (pStride == 0) pStride = 12;
                    for (int i = 0; i < vCount; i++)
                    {
                        int o = pOff + i * pStride;
                        var pRaw = new Vector3(BitConverter.ToSingle(bin, o), BitConverter.ToSingle(bin, o + 4), BitConverter.ToSingle(bin, o + 8));
                        var g = nodeMat.MultiplyPoint3x4(pRaw);
                        verts.Add(new Vector3(-g.x * scale, g.y * scale, g.z * scale));
                    }
                    if (attrs.NORMAL >= 0)
                    {
                        var (nOff, nStride, nCount, _) = Accessor(attrs.NORMAL);
                        if (nStride == 0) nStride = 12;
                        for (int i = 0; i < nCount; i++)
                        {
                            int o = nOff + i * nStride;
                            var nRaw = new Vector3(BitConverter.ToSingle(bin, o), BitConverter.ToSingle(bin, o + 4), BitConverter.ToSingle(bin, o + 8));
                            var gn = normMat.MultiplyVector(nRaw);
                            if (gn.sqrMagnitude > 1e-12f) gn.Normalize();
                            norms.Add(new Vector3(-gn.x, gn.y, gn.z));
                        }
                    }
                    else for (int i = 0; i < vCount; i++) norms.Add(Vector3.up);

                    if (attrs.TEXCOORD_0 >= 0)
                    {
                        var (uOff, uStride, uCount, _) = Accessor(attrs.TEXCOORD_0);
                        if (uStride == 0) uStride = 8;
                        for (int i = 0; i < uCount; i++)
                        {
                            int o = uOff + i * uStride;
                            float u = BitConverter.ToSingle(bin, o), v = BitConverter.ToSingle(bin, o + 4);
                            uvs.Add(new Vector2(u, 1f - v));
                        }
                    }
                    else for (int i = 0; i < vCount; i++) uvs.Add(Vector2.zero);

                    if (primObj.indices >= 0)
                    {
                        var (iOff, iStride, iCount, ct) = Accessor(primObj.indices);
                        int elemSize = ct == 5123 ? 2 : ct == 5121 ? 1 : 4;
                        if (iStride == 0) iStride = elemSize;
                        int ReadIdx(int k)
                        {
                            int o = iOff + k * iStride;
                            return ct == 5123 ? BitConverter.ToUInt16(bin, o) : ct == 5121 ? bin[o] : (int)BitConverter.ToUInt32(bin, o);
                        }
                        for (int k = 0; k + 2 < iCount; k += 3)
                        {
                            tris.Add(baseVertex + ReadIdx(k));
                            tris.Add(baseVertex + ReadIdx(flipWinding ? k + 2 : k + 1));
                            tris.Add(baseVertex + ReadIdx(flipWinding ? k + 1 : k + 2));
                        }
                    }
                }
            }
            if (verts.Count == 0 || tris.Count == 0) return null;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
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

            // Retry unresolved stock dependencies in the engine's shared package.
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
            // Core can also supply animated sprite sheets.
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
