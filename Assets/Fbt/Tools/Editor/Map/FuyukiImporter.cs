using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Fbt.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Fbt.Tools
{
    /// <summary>
    /// Imports the staged Fuyuki export (Temp/FuyukiExport) into native editable Unity assets:
    /// textures, materials, URP shaders, per-layer mesh libraries, reusable Tree Prefabs,
    /// 8 Layer Prefabs, FuyukiMap.prefab, Sky presets, and Assets/Scenes/Fuyuki.unity.
    /// </summary>
    public static class FuyukiImporter
    {
        const string GodotExe = @"C:\Users\glebu\Tools\godot\4.7.2\Godot_v4.7.2-stable_win64_console.exe";
        const string StandaloneClientPath = @"C:\Users\glebu\fate-standalone\client";
        const string GodotExportScript = "Tools/FuyukiExport/export_fuyuki_for_unity.gd";
        const string StagingDir = "Temp/FuyukiExport";

        const string OutRoot = "Assets/Art/Maps/Fuyuki";
        const string TexDir = OutRoot + "/Textures";
        const string MatDir = OutRoot + "/Materials";
        const string MeshDir = OutRoot + "/Meshes";
        const string TreePrefabDir = OutRoot + "/Prefabs/Trees";
        const string LayerPrefabDir = OutRoot + "/Prefabs/Layers";
        const string MapPrefabPath = OutRoot + "/Prefabs/FuyukiMap.prefab";
        const string PresetsDir = OutRoot + "/Presets";
        const string MetadataPath = OutRoot + "/FuyukiMetadata.asset";
        const string NavBytesPath = "Assets/Data/Resources/Maps/fuyuki.nav.bytes";
        const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        const string FuyukiScenePath = "Assets/Scenes/Fuyuki.unity";

        static readonly string[] LayerNames =
        {
            "ArenaBase", "Relief", "River", "CityDress", "Trees", "OutskirtsPort", "ZonesExtra", "StreetLamps"
        };

        sealed class MeshData
        {
            public struct Surface
            {
                public Vector3[] Positions;
                public Vector3[] Normals;
                public Vector4[] Tangents;
                public Vector2[] Uv0;
                public Vector2[] Uv1;
                public Vector4[] Custom0;
                public Color[] Colors;
                public int[] Indices;
            }
            public Surface[] Surfaces;
        }

        [MenuItem("Fbt/Map/Import Fuyuki from fate-standalone")]
        public static void ImportFromGodot()
        {
            if (!File.Exists(GodotExe))
            {
                Debug.LogError($"FuyukiImporter: Godot binary not found at {GodotExe}");
                return;
            }

            var psi = new ProcessStartInfo
            {
                FileName = GodotExe,
                Arguments = $"--headless --path \"{StandaloneClientPath}\" --script \"{Path.GetFullPath(GodotExportScript)}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };

            using var proc = Process.Start(psi);
            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            if (proc.ExitCode != 0)
            {
                Debug.LogError($"FuyukiImporter: Godot export failed (code {proc.ExitCode}):\n{stdout}\n{stderr}");
                return;
            }
            Debug.Log($"FuyukiImporter: Godot export succeeded:\n{stdout.Trim()}");
            ImportFromStaging();
        }

        [MenuItem("Fbt/Map/Rebuild Fuyuki Assets from Staging")]
        public static void ImportFromStaging()
        {
            var sw = Stopwatch.StartNew();
            if (!File.Exists(Path.Combine(StagingDir, "manifest.json")))
            {
                Debug.LogError($"FuyukiImporter: staging files not found at {StagingDir}. Run 'Import Fuyuki from fate-standalone' first.");
                return;
            }

            EnsureDirectories();

            var manifest = (Dictionary<string, object>)MiniJson.Deserialize(File.ReadAllText(Path.Combine(StagingDir, "manifest.json"), Encoding.UTF8));
            var rawMaterials = (List<object>)MiniJson.Deserialize(File.ReadAllText(Path.Combine(StagingDir, "materials.json"), Encoding.UTF8));
            var rawTextures = (List<object>)MiniJson.Deserialize(File.ReadAllText(Path.Combine(StagingDir, "textures.json"), Encoding.UTF8));
            var rawMeshes = ReadMeshesBin(Path.Combine(StagingDir, "meshes.bin"));

            var textures = ImportTextures(rawTextures);
            var (materials, glowEntries) = BuildMaterials(rawMaterials, textures);
            var metadata = BuildMetadata(manifest);
            var skyPresets = BuildSkyPresets();

            var layersList = (List<object>)manifest["layers"];
            var layerPrefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var treePrefabCache = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var layerMeshes = new Dictionary<string, Dictionary<int, Mesh>>(StringComparer.Ordinal);

            foreach (var obj in layersList)
            {
                var layerDict = (Dictionary<string, object>)obj;
                string lname = Str(layerDict, "name");
                var meshesForLayer = SaveLayerMeshLibrary(lname, layerDict, rawMeshes);
                layerMeshes[lname] = meshesForLayer;
                var prefab = BuildLayerPrefab(lname, layerDict, meshesForLayer, materials, treePrefabCache);
                layerPrefabs[lname] = prefab;
            }

            var mapPrefab = BuildMapPrefab(layerPrefabs, metadata, skyPresets, glowEntries, manifest);
            BuildFuyukiScene(mapPrefab, skyPresets);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"FuyukiImporter: completed in {sw.ElapsedMilliseconds} ms | textures={textures.Length}, materials={materials.Length}, layers={layerPrefabs.Count}, treePrefabs={treePrefabCache.Count}");
        }

        static void EnsureDirectories()
        {
            string[] dirs = { OutRoot, TexDir, MatDir, MeshDir, TreePrefabDir, LayerPrefabDir, PresetsDir };
            foreach (var d in dirs) Directory.CreateDirectory(d);
        }

        static Texture2D[] ImportTextures(List<object> rawTextures)
        {
            var srcDir = Path.Combine(StagingDir, "textures");
            var destPaths = new string[rawTextures.Count];
            var metas = new Dictionary<string, object>[rawTextures.Count];

            for (int i = 0; i < rawTextures.Count; i++)
            {
                var td = (Dictionary<string, object>)rawTextures[i];
                metas[i] = td;
                string fname = Str(td, "filename");
                string src = Path.Combine(srcDir, fname);
                string dst = $"{TexDir}/{fname}";
                destPaths[i] = dst;
                if (File.Exists(src)) File.Copy(src, dst, overwrite: true);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < rawTextures.Count; i++)
                {
                    var td = metas[i];
                    var importer = AssetImporter.GetAtPath(destPaths[i]) as TextureImporter;
                    if (importer == null) continue;

                    bool isSrgb = Bool(td, "is_srgb");
                    bool isNormal = Bool(td, "is_normal");
                    bool isPoint = Bool(td, "is_point");
                    bool isClamp = Bool(td, "is_clamp");
                    bool isUncomp = Bool(td, "is_uncomp");

                    importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    importer.sRGBTexture = !isNormal && isSrgb;
                    importer.filterMode = isPoint ? FilterMode.Point : FilterMode.Bilinear;
                    importer.wrapMode = isClamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    importer.mipmapEnabled = !(isPoint || isUncomp);
                    importer.npotScale = isUncomp ? TextureImporterNPOTScale.None : TextureImporterNPOTScale.ToNearest;
                    importer.textureCompression = isUncomp ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
                    importer.maxTextureSize = 2048;
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var result = new Texture2D[rawTextures.Count];
            for (int i = 0; i < rawTextures.Count; i++)
                result[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(destPaths[i]);
            return result;
        }

        static (Material[] materials, MapSky.GlowEntry[] glowEntries) BuildMaterials(List<object> rawMaterials, Texture2D[] textures)
        {
            var matPaths = new string[rawMaterials.Count];
            var sigToPath = new Dictionary<string, string>(StringComparer.Ordinal);
            var pendingGlows = new List<(string path, MapSky.GlowEntry entry)>();
            var seenGlowPaths = new HashSet<string>(StringComparer.Ordinal);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < rawMaterials.Count; i++)
                {
                    var md = (Dictionary<string, object>)rawMaterials[i];
                    string type = Str(md, "type");
                    string sig = BuildMaterialSignature(md);
                    if (sigToPath.TryGetValue(sig, out var existingPath))
                    {
                        matPaths[i] = existingPath;
                        continue;
                    }

                    string rawName = SanitizeName(Str(md, "name"));
                    string shaderTag = type == "shader" ? SanitizeName(Path.GetFileNameWithoutExtension(Str(md, "shader"))) : "lit";
                    string baseName = string.IsNullOrEmpty(rawName) ? $"{shaderTag}_{i:D3}" : $"{rawName}_{i:D3}";
                    string matPath = $"{MatDir}/{baseName}.mat";

                    Material mat;
                    if (type == "standard")
                    {
                        bool unshaded = Int(md, "shading_mode", 1) == 0;
                        mat = new Material(unshaded ? urpUnlit : urpLit);
                        ConfigureStandardMaterial(mat, md, textures, unshaded, out var nightGlow);
                        if (nightGlow.HasValue && seenGlowPaths.Add(matPath))
                            pendingGlows.Add((matPath, nightGlow.Value));
                    }
                    else if (type == "shader")
                    {
                        mat = CreateShaderMaterial(md, textures, urpLit, out var shaderGlow);
                        if (shaderGlow.HasValue && seenGlowPaths.Add(matPath))
                            pendingGlows.Add((matPath, shaderGlow.Value));
                    }
                    else
                    {
                        mat = new Material(urpLit);
                    }

                    AssetDatabase.CreateAsset(mat, matPath);
                    sigToPath[sig] = matPath;
                    matPaths[i] = matPath;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var result = new Material[rawMaterials.Count];
            var loadedByPath = new Dictionary<string, Material>(StringComparer.Ordinal);
            for (int i = 0; i < matPaths.Length; i++)
            {
                string p = matPaths[i];
                if (!loadedByPath.TryGetValue(p, out var m))
                {
                    m = AssetDatabase.LoadAssetAtPath<Material>(p);
                    loadedByPath[p] = m;
                }
                result[i] = m;
            }

            var glowList = new List<MapSky.GlowEntry>(pendingGlows.Count);
            foreach (var g in pendingGlows)
            {
                var entry = g.entry;
                entry.Material = loadedByPath[g.path];
                if (entry.Material != null) glowList.Add(entry);
            }

            return (result, glowList.ToArray());
        }

        static string BuildMaterialSignature(Dictionary<string, object> md)
        {
            var clone = new Dictionary<string, object>(md);
            clone.Remove("id");
            clone.Remove("name");
            // Keep semantic properties only; format cleanly
            var sb = new StringBuilder();
            WriteCanonical(sb, clone);
            return sb.ToString();
        }

        static void WriteCanonical(StringBuilder sb, object obj)
        {
            if (obj == null) { sb.Append("null"); return; }
            if (obj is Dictionary<string, object> dict)
            {
                var keys = new List<string>(dict.Keys);
                keys.Sort(StringComparer.Ordinal);
                sb.Append('{');
                for (int i = 0; i < keys.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(keys[i]).Append(':');
                    WriteCanonical(sb, dict[keys[i]]);
                }
                sb.Append('}');
            }
            else if (obj is List<object> list)
            {
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteCanonical(sb, list[i]);
                }
                sb.Append(']');
            }
            else if (obj is double d)
            {
                sb.Append(d.ToString("G9", System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                sb.Append(obj.ToString());
            }
        }

        static void ConfigureStandardMaterial(
            Material mat,
            Dictionary<string, object> md,
            Texture2D[] textures,
            bool unshaded,
            out MapSky.GlowEntry? nightGlow)
        {
            nightGlow = null;
            Color albedo = ReadColor(md, "albedo_color", Color.white);
            int texId = Int(md, "albedo_texture", -1);
            Texture2D albedoTex = (texId >= 0 && texId < textures.Length) ? textures[texId] : null;
            Vector4 uvScale = ReadVec4(md, "uv1_scale", new Vector4(1f, 1f, 1f, 0f));
            Vector4 uvOffset = ReadVec4(md, "uv1_offset", Vector4.zero);

            mat.SetColor("_BaseColor", albedo);
            if (albedoTex != null) mat.SetTexture("_BaseMap", albedoTex);
            mat.SetTextureScale("_BaseMap", new Vector2(uvScale.x, uvScale.y));
            mat.SetTextureOffset("_BaseMap", new Vector2(uvOffset.x, uvOffset.y));

            int cull = Int(md, "cull_mode", 0); // Godot: 0=Back, 1=Front, 2=Disabled
            float unityCull = cull == 2 ? (float)CullMode.Off : (cull == 1 ? (float)CullMode.Front : (float)CullMode.Back);
            mat.SetFloat("_Cull", unityCull);

            int transparency = Int(md, "transparency", 0); // 0=Disabled, 1=Alpha, 2=AlphaScissor, 4=AlphaDepthPrePass
            float cutoff = Float(md, "alpha_scissor_threshold", 0.5f);
            if (transparency == 2)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", cutoff);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
                mat.SetOverrideTag("RenderType", "TransparentCutout");
            }
            else if (transparency == 1 || transparency == 4)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", transparency == 4 ? 1f : 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetOverrideTag("RenderType", "Transparent");
            }

            if (unshaded) return;

            float roughness = Float(md, "roughness", 1f);
            float metallic = Float(md, "metallic", 0f);
            mat.SetFloat("_Smoothness", Mathf.Clamp01(1f - roughness));
            mat.SetFloat("_Metallic", metallic);

            int nrmId = Int(md, "normal_texture", -1);
            if (Bool(md, "normal_enabled") && nrmId >= 0 && nrmId < textures.Length && textures[nrmId] != null)
            {
                mat.SetTexture("_BumpMap", textures[nrmId]);
                mat.SetFloat("_BumpScale", Float(md, "normal_scale", 1f));
                mat.EnableKeyword("_NORMALMAP");
            }

            if (Bool(md, "emission_enabled"))
            {
                Color emCol = ReadColor(md, "emission", Color.black);
                float emEnergy = Float(md, "emission_energy", 1f);
                int emTexId = Int(md, "emission_texture", -1);
                Texture2D emTex = (emTexId >= 0 && emTexId < textures.Length) ? textures[emTexId] : null;

                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (emTex != null) mat.SetTexture("_EmissionMap", emTex);

                // In Godot day-baked fuyuki.tscn, lit_window & lamp_glass have emission_energy = 0 during day,
                // while vending_front has emission_energy = 0.35 (up to 2.4 at night).
                Color dayHdr = emCol * emEnergy;
                mat.SetColor("_EmissionColor", dayHdr);

                if (emEnergy <= 0.001f)
                {
                    float nightScale = emCol.b > 0.9f && emCol.r > 0.85f ? 3.5f : 2.2f;
                    nightGlow = new MapSky.GlowEntry
                    {
                        Material = mat,
                        UseShaderGlow = false,
                        DayEmission = Color.black,
                        NightEmission = emCol * nightScale,
                    };
                }
                else if (emTex != null && Mathf.Abs(emEnergy - 0.35f) < 0.05f)
                {
                    nightGlow = new MapSky.GlowEntry
                    {
                        Material = mat,
                        UseShaderGlow = false,
                        DayEmission = emCol * 0.35f,
                        NightEmission = emCol * 2.4f,
                    };
                }
            }
        }

        static Material CreateShaderMaterial(
            Dictionary<string, object> md,
            Texture2D[] textures,
            Shader fallbackShader,
            out MapSky.GlowEntry? shaderGlow)
        {
            shaderGlow = null;
            string sname = Str(md, "shader");
            var p = md.TryGetValue("params", out var pObj) ? (Dictionary<string, object>)pObj : new Dictionary<string, object>();

            string unityShaderName = sname switch
            {
                "fuyuki_ground.gdshader" => "Fbt/Map/FuyukiGround",
                "terrain.gdshader" => "Fbt/Map/TerrainBlend",
                "fuyuki_stone.gdshader" => "Fbt/Map/FuyukiStone",
                "road.gdshader" => "Fbt/Map/FuyukiRoad",
                "fuyuki_river.gdshader" => "Fbt/Map/FuyukiRiver",
                "fuyuki_water.gdshader" => "Fbt/Map/FuyukiWater",
                "sea.gdshader" => "Fbt/Map/FuyukiSea",
                "water.gdshader" => "Fbt/Map/WaterSimple",
                "fuyuki_bark.gdshader" => "Fbt/Map/FuyukiBark",
                "fuyuki_leaf.gdshader" => "Fbt/Map/FuyukiLeaf",
                "fuyuki_shopfront.gdshader" => "Fbt/Map/FuyukiShopfront",
                "tinted.gdshader" => "Fbt/Map/Tinted",
                "backdrop.gdshader" => "Fbt/Map/Backdrop",
                _ => null,
            };

            Shader shader = unityShaderName != null ? Shader.Find(unityShaderName) : null;
            if (shader == null)
            {
                Debug.LogWarning($"FuyukiImporter: missing shader '{unityShaderName ?? sname}', falling back to URP Lit.");
                return new Material(fallbackShader);
            }

            var mat = new Material(shader);
            switch (sname)
            {
                case "fuyuki_ground.gdshader":
                    SetTexParam(mat, p, "noise_soft", "_NoiseSoft", textures);
                    SetTexParam(mat, p, "noise_fine", "_NoiseFine", textures);
                    SetTexParam(mat, p, "cells", "_Cells", textures);
                    SetTexParam(mat, p, "ground_map", "_GroundMap", textures);
                    SetTexParam(mat, p, "ground_style", "_GroundStyle", textures);
                    mat.SetVector("_Kinds", ReadVec4(p, "kinds", Vector4.zero));
                    mat.SetVector("_Rotations", ReadVec4(p, "rotations", Vector4.zero));
                    mat.SetFloat("_PaintedShare", Float(p, "painted_share", 0.4f));
                    mat.SetFloat("_SoftCap", Float(p, "soft_cap", 1f));
                    mat.SetFloat("_UseMap", Bool(p, "use_map") ? 1f : 0f);
                    mat.SetVector("_MapOrigin", ReadVec4(p, "map_origin", Vector4.zero));
                    mat.SetVector("_MapExtent", ReadVec4(p, "map_extent", Vector4.one));
                    mat.SetFloat("_SdfRange", Float(p, "sdf_range", 96f));
                    mat.SetFloat("_StyleStep", Float(p, "style_step", 40f));
                    break;

                case "terrain.gdshader":
                    SetTexParam(mat, p, "color0", "_Color0", textures);
                    SetTexParam(mat, p, "color1", "_Color1", textures);
                    SetTexParam(mat, p, "color2", "_Color2", textures);
                    SetTexParam(mat, p, "color3", "_Color3", textures);
                    SetTexParam(mat, p, "tint_masks", "_TintMasks", textures);
                    mat.SetFloat("_UseTintMasks", Bool(p, "use_tint_masks") ? 1f : 0f);
                    mat.SetVector("_Scales", ReadVec4(p, "scales", Vector4.one));
                    mat.SetVector("_Rotations", ReadVec4(p, "rotations", Vector4.zero));
                    mat.SetColor("_Tint0", ReadColor(p, "tint0", Color.white));
                    mat.SetColor("_Tint1", ReadColor(p, "tint1", Color.white));
                    mat.SetColor("_Tint2", ReadColor(p, "tint2", Color.white));
                    mat.SetColor("_Tint3", ReadColor(p, "tint3", Color.white));
                    mat.SetColor("_TintB0", ReadColor(p, "tint_b0", Color.white));
                    mat.SetColor("_TintB1", ReadColor(p, "tint_b1", Color.white));
                    mat.SetColor("_TintB2", ReadColor(p, "tint_b2", Color.white));
                    mat.SetColor("_TintB3", ReadColor(p, "tint_b3", Color.white));
                    break;

                case "fuyuki_stone.gdshader":
                    SetTexParam(mat, p, "noise_soft", "_NoiseSoft", textures);
                    SetTexParam(mat, p, "noise_fine", "_NoiseFine", textures);
                    mat.SetColor("_TreadColor", ReadColor(p, "tread_color", new Color(0.62f, 0.615f, 0.59f)));
                    mat.SetColor("_BlockColor", ReadColor(p, "block_color", new Color(0.5f, 0.495f, 0.47f)));
                    mat.SetColor("_JointColor", ReadColor(p, "joint_color", new Color(0.26f, 0.26f, 0.25f)));
                    mat.SetColor("_MossColor", ReadColor(p, "moss_color", new Color(0.36f, 0.45f, 0.27f)));
                    mat.SetFloat("_Course", Float(p, "course", 0.46f));
                    mat.SetFloat("_BlockLength", Float(p, "block_length", 1.05f));
                    break;

                case "road.gdshader":
                    mat.SetFloat("_Kind", Int(p, "kind", 0));
                    SetTexParam(mat, p, "noise", "_Noise", textures);
                    mat.SetColor("_AsphaltColor", ReadColor(p, "asphalt_color", new Color(0.4f, 0.4f, 0.41f)));
                    mat.SetColor("_MarkingColor", ReadColor(p, "marking_color", new Color(0.86f, 0.86f, 0.82f)));
                    break;

                case "fuyuki_river.gdshader":
                    SetTexParam(mat, p, "noise_soft", "_NoiseSoft", textures);
                    SetTexParam(mat, p, "noise_fine", "_NoiseFine", textures);
                    mat.SetColor("_Shallow", ReadColor(p, "shallow", new Color(0.45f, 0.75f, 0.74f)));
                    mat.SetColor("_Deep", ReadColor(p, "deep", new Color(0.2f, 0.52f, 0.6f)));
                    mat.SetColor("_LineColor", ReadColor(p, "line_color", new Color(0.86f, 0.97f, 0.98f)));
                    mat.SetColor("_FoamColor", ReadColor(p, "foam_color", new Color(0.95f, 0.99f, 1f)));
                    mat.SetVector("_Flow", ReadVec4(p, "flow", new Vector4(0f, -0.45f, 0f, 0f)));
                    mat.SetFloat("_DepthRange", Float(p, "depth_range", 0.55f));
                    mat.SetFloat("_FoamWidth", Float(p, "foam_width", 0.11f));
                    mat.SetFloat("_Opacity", Float(p, "opacity", 0.9f));
                    break;

                case "fuyuki_water.gdshader":
                    mat.SetColor("_Deep", ReadColor(p, "deep", new Color(0.2f, 0.55f, 0.62f)));
                    mat.SetColor("_Shallow", ReadColor(p, "shallow", new Color(0.55f, 0.85f, 0.86f)));
                    mat.SetFloat("_Opacity", Float(p, "opacity", 0.84f));
                    mat.SetFloat("_Falling", Bool(p, "falling") ? 1f : 0f);
                    mat.SetFloat("_Glow", Float(p, "glow", 0f));
                    shaderGlow = new MapSky.GlowEntry
                    {
                        Material = mat,
                        UseShaderGlow = true,
                        DayGlow = 0f,
                        NightGlow = 1f,
                    };
                    break;

                case "sea.gdshader":
                    mat.SetColor("_Shallow", ReadColor(p, "shallow", new Color(0.16f, 0.46f, 0.52f)));
                    mat.SetColor("_Deep", ReadColor(p, "deep", new Color(0.04f, 0.17f, 0.3f)));
                    SetTexParam(mat, p, "wave_a", "_WaveA", textures);
                    SetTexParam(mat, p, "wave_b", "_WaveB", textures);
                    mat.SetFloat("_ShoreZ", Float(p, "shore_z", -201f));
                    mat.SetFloat("_DeepAfter", Float(p, "deep_after", 70f));
                    break;

                case "water.gdshader":
                    mat.SetColor("_Shallow", ReadColor(p, "shallow", new Color(0.1f, 0.42f, 0.45f)));
                    mat.SetColor("_Deep", ReadColor(p, "deep", new Color(0.03f, 0.16f, 0.22f)));
                    SetTexParam(mat, p, "ripples", "_Ripples", textures);
                    mat.SetFloat("_Opacity", Float(p, "opacity", 0.72f));
                    break;

                case "fuyuki_bark.gdshader":
                    mat.SetColor("_Tint", ReadColor(p, "tint", new Color(0.2f, 0.15f, 0.13f)));
                    SetTexParam(mat, p, "noise_fine", "_NoiseFine", textures);
                    mat.SetFloat("_Sway", Float(p, "sway", 0.022f));
                    mat.enableInstancing = true;
                    break;

                case "fuyuki_leaf.gdshader":
                    SetTexParam(mat, p, "atlas", "_Atlas", textures);
                    mat.SetFloat("_Sway", Float(p, "sway", 0.022f));
                    mat.SetFloat("_Cutoff", Float(p, "cutoff", 0.4f));
                    mat.enableInstancing = true;
                    break;

                case "fuyuki_shopfront.gdshader":
                    mat.SetFloat("_Glow", Float(p, "glow", 0.6f));
                    mat.SetColor("_ReflectTint", ReadColor(p, "reflect_tint", new Color(0.3f, 0.34f, 0.4f)));
                    mat.SetColor("_FrameColor", ReadColor(p, "frame_color", new Color(0.34f, 0.36f, 0.39f)));
                    mat.SetFloat("_Seed", Float(p, "seed", 0f));
                    shaderGlow = new MapSky.GlowEntry
                    {
                        Material = mat,
                        UseShaderGlow = true,
                        DayGlow = 0.6f,
                        NightGlow = 1.4f,
                    };
                    break;

                case "tinted.gdshader":
                    SetTexParam(mat, p, "albedo_texture", "_AlbedoTex", textures);
                    SetTexParam(mat, p, "tint_mask", "_TintMask", textures);
                    mat.SetColor("_ObjectTint", ReadColor(p, "object_tint", Color.white));
                    mat.SetColor("_ConstantTint", ReadColor(p, "constant_tint", Color.white));
                    float alphaCut = Float(p, "alpha_cutoff", 0f);
                    mat.SetFloat("_AlphaCutoff", alphaCut);
                    mat.SetFloat("_Cull", Bool(md, "cull_disabled") ? (float)CullMode.Off : (float)CullMode.Back);
                    if (alphaCut > 0f)
                    {
                        mat.renderQueue = (int)RenderQueue.AlphaTest;
                        mat.SetOverrideTag("RenderType", "TransparentCutout");
                    }
                    break;

                case "backdrop.gdshader":
                    mat.SetVector("_InnerRect", ReadVec4(p, "inner_rect", Vector4.zero));
                    mat.SetFloat("_FadeMeters", Float(p, "fade_meters", 60f));
                    mat.SetColor("_NearColor", ReadColor(p, "near_color", new Color(0.1f, 0.14f, 0.09f)));
                    mat.SetColor("_FarColor", ReadColor(p, "far_color", new Color(0.02f, 0.03f, 0.035f)));
                    break;
            }

            return mat;
        }

        static Dictionary<int, Mesh> SaveLayerMeshLibrary(string layerName, Dictionary<string, object> layerNode, MeshData[] rawMeshes)
        {
            var needed = new HashSet<int>();
            CollectMeshIds(layerNode, needed);
            var map = new Dictionary<int, Mesh>();
            if (needed.Count == 0) return map;

            string assetPath = $"{MeshDir}/{layerName}_meshes.asset";
            if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);

            var rootHolder = ScriptableObject.CreateInstance<MapMetadata>();
            rootHolder.name = $"{layerName}_Meshes";
            AssetDatabase.CreateAsset(rootHolder, assetPath);

            foreach (int meshId in needed)
            {
                if (meshId < 0 || meshId >= rawMeshes.Length) continue;
                var unityMesh = BuildUnityMesh(rawMeshes[meshId], $"{layerName}_m{meshId}");
                AssetDatabase.AddObjectToAsset(unityMesh, assetPath);
                map[meshId] = unityMesh;
            }
            EditorUtility.SetDirty(rootHolder);
            return map;
        }

        static void CollectMeshIds(Dictionary<string, object> node, HashSet<int> ids)
        {
            if (node.TryGetValue("mesh_id", out var mObj) && mObj != null)
                ids.Add(Convert.ToInt32(mObj));
            if (node.TryGetValue("children", out var cObj) && cObj is List<object> children)
            {
                foreach (var c in children) CollectMeshIds((Dictionary<string, object>)c, ids);
            }
        }

        static Mesh BuildUnityMesh(MeshData data, string meshName)
        {
            int totalVerts = 0;
            bool anyNrm = false, anyTan = false, anyUv0 = false, anyUv1 = false, anyCustom0 = false, anyCol = false;
            foreach (var s in data.Surfaces)
            {
                totalVerts += s.Positions.Length;
                if (s.Normals != null) anyNrm = true;
                if (s.Tangents != null) anyTan = true;
                if (s.Uv0 != null) anyUv0 = true;
                if (s.Uv1 != null) anyUv1 = true;
                if (s.Custom0 != null) anyCustom0 = true;
                if (s.Colors != null) anyCol = true;
            }

            var mesh = new Mesh { name = meshName };
            if (totalVerts > 65535) mesh.indexFormat = IndexFormat.UInt32;

            var pos = new List<Vector3>(totalVerts);
            var nrm = anyNrm ? new List<Vector3>(totalVerts) : null;
            var tan = anyTan ? new List<Vector4>(totalVerts) : null;
            var uv0 = anyUv0 ? new List<Vector2>(totalVerts) : null;
            var uv1 = anyUv1 ? new List<Vector2>(totalVerts) : null;
            var uv2 = anyCustom0 ? new List<Vector4>(totalVerts) : null;
            var col = anyCol ? new List<Color>(totalVerts) : null;

            foreach (var s in data.Surfaces)
            {
                int vc = s.Positions.Length;
                pos.AddRange(s.Positions);
                if (anyNrm)
                {
                    if (s.Normals != null) nrm.AddRange(s.Normals);
                    else for (int i = 0; i < vc; i++) nrm.Add(Vector3.up);
                }
                if (anyTan)
                {
                    if (s.Tangents != null) tan.AddRange(s.Tangents);
                    else for (int i = 0; i < vc; i++) tan.Add(new Vector4(1f, 0f, 0f, 1f));
                }
                if (anyUv0)
                {
                    if (s.Uv0 != null) uv0.AddRange(s.Uv0);
                    else for (int i = 0; i < vc; i++) uv0.Add(Vector2.zero);
                }
                if (anyUv1)
                {
                    if (s.Uv1 != null) uv1.AddRange(s.Uv1);
                    else for (int i = 0; i < vc; i++) uv1.Add(Vector2.zero);
                }
                if (anyCustom0)
                {
                    if (s.Custom0 != null) uv2.AddRange(s.Custom0);
                    else for (int i = 0; i < vc; i++) uv2.Add(Vector4.zero);
                }
                if (anyCol)
                {
                    if (s.Colors != null) col.AddRange(s.Colors);
                    else for (int i = 0; i < vc; i++) col.Add(Color.white);
                }
            }

            mesh.SetVertices(pos);
            if (anyNrm) mesh.SetNormals(nrm);
            if (anyTan) mesh.SetTangents(tan);
            if (anyUv0) mesh.SetUVs(0, uv0);
            if (anyUv1) mesh.SetUVs(1, uv1);
            if (anyCustom0) mesh.SetUVs(2, uv2);
            if (anyCol) mesh.SetColors(col);

            mesh.subMeshCount = data.Surfaces.Length;
            int vBase = 0;
            for (int s = 0; s < data.Surfaces.Length; s++)
            {
                var surf = data.Surfaces[s];
                var tris = new int[surf.Indices.Length];
                for (int i = 0; i < tris.Length; i++) tris[i] = surf.Indices[i] + vBase;
                mesh.SetTriangles(tris, s, calculateBounds: false);
                vBase += surf.Positions.Length;
            }
            mesh.RecalculateBounds();
            if (!anyNrm) mesh.RecalculateNormals();
            mesh.UploadMeshData(false);
            return mesh;
        }

        static GameObject BuildLayerPrefab(
            string layerName,
            Dictionary<string, object> layerDict,
            Dictionary<int, Mesh> meshes,
            Material[] materials,
            Dictionary<string, GameObject> treePrefabCache)
        {
            var root = BuildNodeRecursive(layerName, layerDict, meshes, materials, treePrefabCache, isRoot: true);
            string prefabPath = $"{LayerPrefabDir}/{layerName}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildNodeRecursive(
            string layerName,
            Dictionary<string, object> nodeDict,
            Dictionary<int, Mesh> meshes,
            Material[] materials,
            Dictionary<string, GameObject> treePrefabCache,
            bool isRoot = false)
        {
            string name = Str(nodeDict, "name");
            var go = new GameObject(string.IsNullOrEmpty(name) ? "Node" : name);
            if (!Bool(nodeDict, "visible", true)) go.SetActive(false);

            if (!isRoot && nodeDict.TryGetValue("transform", out var xfObj) && xfObj is List<object> xfList)
                ApplyTransform(go.transform, xfList);

            string kind = Str(nodeDict, "kind");
            if (kind == "mesh")
            {
                int meshId = Int(nodeDict, "mesh_id", -1);
                if (meshes.TryGetValue(meshId, out var mesh))
                {
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = ResolveMaterials(nodeDict, materials);
                    mr.shadowCastingMode = ToShadowMode(Int(nodeDict, "cast_shadow", 1));
                }
            }
            else if (kind == "multimesh")
            {
                int meshId = Int(nodeDict, "mesh_id", -1);
                if (meshes.TryGetValue(meshId, out var mesh))
                {
                    var mats = ResolveMaterials(nodeDict, materials);
                    var shadowMode = ToShadowMode(Int(nodeDict, "cast_shadow", 1));
                    bool isArenaTree = Bool(nodeDict, "is_arena_tree");
                    var instList = nodeDict.TryGetValue("instances", out var iObj) ? (List<object>)iObj : new List<object>();

                    GameObject treeAsset = null;
                    if (isArenaTree)
                        treeAsset = GetOrCreateTreePrefab(meshId, mesh, mats, shadowMode, treePrefabCache);

                    for (int i = 0; i < instList.Count; i++)
                    {
                        var inst = (Dictionary<string, object>)instList[i];
                        var tintList = (List<object>)inst["c"];
                        Color tint = new Color(
                            Convert.ToSingle(tintList[0]),
                            Convert.ToSingle(tintList[1]),
                            Convert.ToSingle(tintList[2]),
                            Convert.ToSingle(tintList[3]));

                        GameObject child;
                        if (isArenaTree && treeAsset != null)
                        {
                            child = (GameObject)PrefabUtility.InstantiatePrefab(treeAsset);
                            child.name = $"{treeAsset.name}_{i:D2}";
                            child.transform.SetParent(go.transform, false);
                            var treeComp = child.GetComponent<FuyukiTreeInstance>();
                            if (treeComp != null) treeComp.Tint = tint;
                        }
                        else
                        {
                            child = new GameObject($"inst_{i:D3}");
                            child.transform.SetParent(go.transform, false);
                            var mf = child.AddComponent<MeshFilter>();
                            mf.sharedMesh = mesh;
                            var mr = child.AddComponent<MeshRenderer>();
                            mr.sharedMaterials = mats;
                            mr.shadowCastingMode = shadowMode;
                            var treeComp = child.AddComponent<FuyukiTreeInstance>();
                            treeComp.Setup(FindFoliageRenderer(mr), tint);
                        }
                        ApplyTransform(child.transform, (List<object>)inst["t"]);
                    }
                }
            }
            else if (kind == "omni_light")
            {
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = ReadColor(nodeDict, "color", Color.white);
                light.range = Float(nodeDict, "range", 6f);
                light.shadows = Bool(nodeDict, "shadow_enabled") ? LightShadows.Soft : LightShadows.None;
                light.enabled = false;
                light.intensity = 0f;

                // Ensure light GameObject itself is active so MapNightLight can toggle Light.enabled cleanly
                go.SetActive(true);
                var night = go.AddComponent<MapNightLight>();
                night.MaxIntensity = EstimateNightLightIntensity(layerName, light.range);
            }

            if (nodeDict.TryGetValue("children", out var cObj) && cObj is List<object> children)
            {
                foreach (var c in children)
                {
                    var childGo = BuildNodeRecursive(layerName, (Dictionary<string, object>)c, meshes, materials, treePrefabCache);
                    childGo.transform.SetParent(go.transform, false);
                }
            }

            return go;
        }

        static float EstimateNightLightIntensity(string layerName, float unityRange)
        {
            if (layerName == "StreetLamps") return 5f;
            if (layerName == "CityDress") return unityRange < 2.5f ? 1.4f : 3.2f;
            if (layerName == "River") return 2.5f;
            return 3.5f;
        }

        static GameObject GetOrCreateTreePrefab(
            int meshId,
            Mesh mesh,
            Material[] mats,
            ShadowCastingMode shadowMode,
            Dictionary<string, GameObject> cache)
        {
            var sb = new StringBuilder();
            sb.Append(meshId);
            foreach (var m in mats) sb.Append('_').Append(m != null ? m.GetInstanceID() : 0);
            string key = sb.ToString();
            if (cache.TryGetValue(key, out var existing)) return existing;

            string kindLabel = "Tree";
            foreach (var m in mats)
            {
                if (m != null && m.shader != null && m.shader.name == "Fbt/Map/FuyukiLeaf")
                {
                    var atlas = m.GetTexture("_Atlas");
                    if (atlas != null) kindLabel = SanitizeName(atlas.name);
                }
            }

            string prefabPath = $"{TreePrefabDir}/FuyukiTree_{kindLabel}_{cache.Count:D2}.prefab";
            var go = new GameObject($"FuyukiTree_{kindLabel}_{cache.Count:D2}");
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadowMode;
            var tree = go.AddComponent<FuyukiTreeInstance>();
            tree.Setup(FindFoliageRenderer(mr), Color.white);

            var asset = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            cache[key] = asset;
            return asset;
        }

        static Renderer FindFoliageRenderer(MeshRenderer mr)
        {
            foreach (var m in mr.sharedMaterials)
            {
                if (m != null && m.shader != null && m.shader.name == "Fbt/Map/FuyukiLeaf")
                    return mr;
            }
            return null;
        }

        static Material[] ResolveMaterials(Dictionary<string, object> nodeDict, Material[] materials)
        {
            if (!nodeDict.TryGetValue("materials", out var obj) || !(obj is List<object> list))
                return Array.Empty<Material>();
            var arr = new Material[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                int id = Convert.ToInt32(list[i]);
                arr[i] = (id >= 0 && id < materials.Length) ? materials[id] : null;
            }
            return arr;
        }

        static ShadowCastingMode ToShadowMode(int godotShadow) => godotShadow switch
        {
            0 => ShadowCastingMode.Off,
            3 => ShadowCastingMode.ShadowsOnly,
            2 => ShadowCastingMode.TwoSided,
            _ => ShadowCastingMode.On,
        };

        static MapMetadata BuildMetadata(Dictionary<string, object> manifest)
        {
            var meta = ScriptableObject.CreateInstance<MapMetadata>();
            meta.WalkBounds = ReadSimRect(manifest.TryGetValue("walk", out var w) ? w : null, new Rect(-8192f, -1600f, 16192f, 8832f));

            if (manifest.TryGetValue("zones", out var zObj) && zObj is Dictionary<string, object> zDict)
            {
                var zones = new List<MapMetadata.ZoneEntry>();
                foreach (var kv in zDict)
                {
                    var zd = (Dictionary<string, object>)kv.Value;
                    zones.Add(new MapMetadata.ZoneEntry
                    {
                        Name = kv.Key,
                        Id = Int(zd, "id", 1),
                        Bounds = ReadSimRect(zd.TryGetValue("bounds", out var b) ? b : null, default),
                        WalkBounds = ReadSimRect(zd.TryGetValue("walk", out var zw) ? zw : null, default),
                    });
                }
                meta.Zones = zones.ToArray();
            }

            if (manifest.TryGetValue("spawns", out var sObj) && sObj is Dictionary<string, object> sDict)
            {
                meta.LeftSpawns = ReadVec3Array(sDict.TryGetValue("left", out var l) ? l : null);
                meta.RightSpawns = ReadVec3Array(sDict.TryGetValue("right", out var r) ? r : null);
            }

            if (manifest.TryGetValue("nav_header", out var nObj) && nObj is Dictionary<string, object> nd)
            {
                var orig = nd.TryGetValue("origin", out var oObj) ? oObj as List<object> : null;
                meta.NavHeader = new MapMetadata.NavHeaderData
                {
                    Width = Int(nd, "width", 305),
                    Height = Int(nd, "height", 308),
                    Cell = Float(nd, "cell", 64f),
                    Origin = orig != null && orig.Count >= 2 ? new Vector2(Convert.ToSingle(orig[0]), Convert.ToSingle(orig[1])) : new Vector2(-9792f, -8192f),
                    HeightWidth = Int(nd, "height_width", 610),
                    HeightHeight = Int(nd, "height_height", 616),
                    HeightCell = Float(nd, "height_cell", 32f),
                };
            }

            if (File.Exists(MetadataPath)) AssetDatabase.DeleteAsset(MetadataPath);
            AssetDatabase.CreateAsset(meta, MetadataPath);
            return AssetDatabase.LoadAssetAtPath<MapMetadata>(MetadataPath);
        }

        static MapSkyPreset[] BuildSkyPresets()
        {
            var specs = new[]
            {
                ("day", new Vector2(55f, -35f), new Color(1f, 1f, 1f), 1.0f, new Color(0.75f, 0.78f, 0.85f), 0.7f, new Color(0.09f, 0.1f, 0.12f), new Color(0.75f, 0.82f, 0.9f), 0f, 0f),
                ("sunset", new Vector2(30f, -70f), new Color(1f, 0.57f, 0.3f), 1.7f, new Color(0.32f, 0.38f, 0.66f), 0.7f, new Color(0.16f, 0.08f, 0.1f), new Color(1f, 0.68f, 0.45f), 0.0005f, 0.5f),
                ("night", new Vector2(50f, -200f), new Color(0.55f, 0.66f, 1f), 0.38f, new Color(0.26f, 0.32f, 0.56f), 0.38f, new Color(0.02f, 0.03f, 0.06f), new Color(0.08f, 0.1f, 0.2f), 0.0018f, 1f),
                ("dawn", new Vector2(26f, 110f), new Color(1f, 0.8f, 0.68f), 1.25f, new Color(0.46f, 0.55f, 0.8f), 0.7f, new Color(0.12f, 0.1f, 0.14f), new Color(0.78f, 0.84f, 0.95f), 0.001f, 0.3f),
            };

            var list = new MapSkyPreset[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                string assetPath = $"{PresetsDir}/{char.ToUpperInvariant(s.Item1[0]) + s.Item1.Substring(1)}.asset";
                if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
                var p = ScriptableObject.CreateInstance<MapSkyPreset>();
                p.PresetName = s.Item1;
                p.SunAngles = s.Item2;
                p.SunColor = s.Item3;
                p.SunIntensity = s.Item4;
                p.AmbientColor = s.Item5;
                p.AmbientIntensity = s.Item6;
                p.BackgroundColor = s.Item7;
                p.FogColor = s.Item8;
                p.FogDensity = s.Item9 * 2.54f; // Convert exponential density from Godot meters to Unity meters
                p.LampShare = s.Item10;
                AssetDatabase.CreateAsset(p, assetPath);
                list[i] = AssetDatabase.LoadAssetAtPath<MapSkyPreset>(assetPath);
            }
            return list;
        }

        static GameObject BuildMapPrefab(
            Dictionary<string, GameObject> layerPrefabs,
            MapMetadata metadata,
            MapSkyPreset[] skyPresets,
            MapSky.GlowEntry[] glowEntries,
            Dictionary<string, object> manifest)
        {
            var root = new GameObject("FuyukiMap");
            var instLayers = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var lname in LayerNames)
            {
                if (!layerPrefabs.TryGetValue(lname, out var lp)) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(lp);
                inst.transform.SetParent(root.transform, false);
                instLayers[lname] = inst.transform;
            }

            var spawnsRoot = new GameObject("Spawns");
            spawnsRoot.transform.SetParent(root.transform, false);
            CreateSpawnMarkers(spawnsRoot.transform, "Left", metadata.LeftSpawns);
            CreateSpawnMarkers(spawnsRoot.transform, "Right", metadata.RightSpawns);

            var navAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(NavBytesPath);
            var mapWorld = root.AddComponent<MapWorld>();
            mapWorld.Configure(
                navAsset,
                metadata,
                instLayers.GetValueOrDefault("ArenaBase"),
                instLayers.GetValueOrDefault("Relief"),
                instLayers.GetValueOrDefault("River"),
                instLayers.GetValueOrDefault("CityDress"),
                instLayers.GetValueOrDefault("Trees"),
                instLayers.GetValueOrDefault("OutskirtsPort"),
                instLayers.GetValueOrDefault("ZonesExtra"),
                instLayers.GetValueOrDefault("StreetLamps"),
                spawnsRoot.transform);

            var sky = root.AddComponent<MapSky>();
            sky.Configure(null, skyPresets, glowEntries, "day");

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, MapPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static void CreateSpawnMarkers(Transform parent, string groupName, Vector3[] simSpawns)
        {
            var group = new GameObject(groupName);
            group.transform.SetParent(parent, false);
            if (simSpawns == null) return;
            for (int i = 0; i < simSpawns.Length; i++)
            {
                var s = simSpawns[i];
                var marker = new GameObject($"Spawn_{i}");
                marker.transform.SetParent(group.transform, false);
                marker.transform.position = new Vector3(s.x, s.z, s.y) * WorldScale.MetersPerUnit;
            }
        }

        static void BuildFuyukiScene(GameObject mapPrefab, MapSkyPreset[] skyPresets)
        {
            if (!File.Exists(SampleScenePath))
            {
                Debug.LogWarning($"FuyukiImporter: {SampleScenePath} not found; skipping scene creation.");
                return;
            }

            if (File.Exists(FuyukiScenePath)) AssetDatabase.DeleteAsset(FuyukiScenePath);
            AssetDatabase.CopyAsset(SampleScenePath, FuyukiScenePath);
            var scene = EditorSceneManager.OpenScene(FuyukiScenePath, OpenSceneMode.Single);

            string[] removeNames =
            {
                "Ground", "plane_normal", "plane_position",
                "planetest_normal", "planetest_position", "planetest",
                "Particle System", "Particle System (1)", "Particle System (2)", "Visual Effect"
            };
            var toDestroy = new List<GameObject>();
            Light sun = null;
            foreach (var rootGo in scene.GetRootGameObjects())
            {
                if (Array.IndexOf(removeNames, rootGo.name) >= 0)
                    toDestroy.Add(rootGo);
                else if (rootGo.name == "Directional Light")
                    sun = rootGo.GetComponent<Light>();
            }
            foreach (var go in toDestroy) UnityEngine.Object.DestroyImmediate(go);

            var mapInst = (GameObject)PrefabUtility.InstantiatePrefab(mapPrefab, scene);
            var sky = mapInst.GetComponent<MapSky>();
            if (sky != null)
            {
                // Keep imported presets and glowEntries from FuyukiMap.prefab while wiring the scene's Directional Light
                var so = new SerializedObject(sky);
                so.FindProperty("sun").objectReferenceValue = sun;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (skyPresets.Length > 0) sky.ApplyImmediate(skyPresets[0]);
            }

            var cam = Camera.main;
            if (cam != null)
                cam.farClipPlane = 400f;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static MeshData[] ReadMeshesBin(string path)
        {
            using var fs = File.OpenRead(path);
            using var br = new BinaryReader(fs);
            var magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            uint ver = br.ReadUInt32();
            if (magic != "FMSH" || ver != 1)
                throw new InvalidDataException($"Invalid meshes.bin header: {magic} v{ver}");

            int meshCount = (int)br.ReadUInt32();
            var meshes = new MeshData[meshCount];
            for (int m = 0; m < meshCount; m++)
            {
                int surfCount = (int)br.ReadUInt32();
                var surfaces = new MeshData.Surface[surfCount];
                for (int s = 0; s < surfCount; s++)
                {
                    int vc = (int)br.ReadUInt32();
                    int ic = (int)br.ReadUInt32();
                    uint mask = br.ReadUInt32();

                    var surf = new MeshData.Surface
                    {
                        Positions = ReadVec3Buffer(br, vc),
                        Normals = (mask & 1) != 0 ? ReadVec3Buffer(br, vc) : null,
                        Tangents = (mask & 2) != 0 ? ReadVec4Buffer(br, vc) : null,
                        Uv0 = (mask & 4) != 0 ? ReadVec2Buffer(br, vc) : null,
                        Uv1 = (mask & 8) != 0 ? ReadVec2Buffer(br, vc) : null,
                        Custom0 = (mask & 16) != 0 ? ReadVec4Buffer(br, vc) : null,
                        Colors = (mask & 32) != 0 ? ReadColorBuffer(br, vc) : null,
                        Indices = new int[ic],
                    };
                    for (int i = 0; i < ic; i++) surf.Indices[i] = br.ReadInt32();
                    surfaces[s] = surf;
                }
                meshes[m] = new MeshData { Surfaces = surfaces };
            }
            return meshes;
        }

        static Vector3[] ReadVec3Buffer(BinaryReader br, int count)
        {
            var arr = new Vector3[count];
            for (int i = 0; i < count; i++)
                arr[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            return arr;
        }

        static Vector4[] ReadVec4Buffer(BinaryReader br, int count)
        {
            var arr = new Vector4[count];
            for (int i = 0; i < count; i++)
                arr[i] = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            return arr;
        }

        static Vector2[] ReadVec2Buffer(BinaryReader br, int count)
        {
            var arr = new Vector2[count];
            for (int i = 0; i < count; i++)
                arr[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            return arr;
        }

        static Color[] ReadColorBuffer(BinaryReader br, int count)
        {
            var arr = new Color[count];
            for (int i = 0; i < count; i++)
                arr[i] = new Color(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            return arr;
        }

        static void ApplyTransform(Transform t, List<object> m)
        {
            if (m == null || m.Count < 12) return;
            float m00 = Convert.ToSingle(m[0]), m01 = Convert.ToSingle(m[1]), m02 = Convert.ToSingle(m[2]);
            float m10 = Convert.ToSingle(m[3]), m11 = Convert.ToSingle(m[4]), m12 = Convert.ToSingle(m[5]);
            float m20 = Convert.ToSingle(m[6]), m21 = Convert.ToSingle(m[7]), m22 = Convert.ToSingle(m[8]);
            float tx = Convert.ToSingle(m[9]), ty = Convert.ToSingle(m[10]), tz = Convert.ToSingle(m[11]);

            t.localPosition = new Vector3(tx, ty, tz);

            var c0 = new Vector3(m00, m10, m20);
            var c1 = new Vector3(m01, m11, m21);
            var c2 = new Vector3(m02, m12, m22);
            float sx = c0.magnitude;
            float sy = c1.magnitude;
            float sz = c2.magnitude;
            if (sx > 1e-6f) c0 /= sx; else c0 = Vector3.right;
            if (sy > 1e-6f) c1 /= sy; else c1 = Vector3.up;
            if (sz > 1e-6f) c2 /= sz; else c2 = Vector3.forward;

            if (Vector3.Dot(Vector3.Cross(c0, c1), c2) < 0f)
            {
                sx = -sx;
                c0 = -c0;
            }
            t.localScale = new Vector3(sx, sy, sz);

            var rot = new Matrix4x4(
                new Vector4(c0.x, c0.y, c0.z, 0f),
                new Vector4(c1.x, c1.y, c1.z, 0f),
                new Vector4(c2.x, c2.y, c2.z, 0f),
                new Vector4(0f, 0f, 0f, 1f));
            t.localRotation = rot.rotation;
        }

        static void SetTexParam(Material mat, Dictionary<string, object> p, string godotName, string unityName, Texture2D[] textures)
        {
            if (!p.TryGetValue(godotName, out var obj) || !(obj is Dictionary<string, object> d)) return;
            int id = Int(d, "tex", -1);
            if (id >= 0 && id < textures.Length && textures[id] != null)
                mat.SetTexture(unityName, textures[id]);
        }

        static string Str(Dictionary<string, object> d, string key, string fallback = "") =>
            d.TryGetValue(key, out var v) && v != null ? v.ToString() : fallback;

        static bool Bool(Dictionary<string, object> d, string key, bool fallback = false) =>
            d.TryGetValue(key, out var v) && v != null ? Convert.ToBoolean(v) : fallback;

        static int Int(Dictionary<string, object> d, string key, int fallback = 0) =>
            d.TryGetValue(key, out var v) && v != null ? Convert.ToInt32(v) : fallback;

        static float Float(Dictionary<string, object> d, string key, float fallback = 0f) =>
            d.TryGetValue(key, out var v) && v != null ? Convert.ToSingle(v) : fallback;

        static Color ReadColor(Dictionary<string, object> d, string key, Color fallback)
        {
            if (!d.TryGetValue(key, out var v) || !(v is List<object> arr) || arr.Count < 3) return fallback;
            return new Color(
                Convert.ToSingle(arr[0]),
                Convert.ToSingle(arr[1]),
                Convert.ToSingle(arr[2]),
                arr.Count >= 4 ? Convert.ToSingle(arr[3]) : 1f);
        }

        static Vector4 ReadVec4(Dictionary<string, object> d, string key, Vector4 fallback)
        {
            if (!d.TryGetValue(key, out var v) || !(v is List<object> arr) || arr.Count < 2) return fallback;
            return new Vector4(
                Convert.ToSingle(arr[0]),
                Convert.ToSingle(arr[1]),
                arr.Count >= 3 ? Convert.ToSingle(arr[2]) : 0f,
                arr.Count >= 4 ? Convert.ToSingle(arr[3]) : 0f);
        }

        static Rect ReadSimRect(object obj, Rect fallback)
        {
            if (!(obj is List<object> arr) || arr.Count < 4) return fallback;
            float x0 = Convert.ToSingle(arr[0]), y0 = Convert.ToSingle(arr[1]);
            float x1 = Convert.ToSingle(arr[2]), y1 = Convert.ToSingle(arr[3]);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        static Vector3[] ReadVec3Array(object obj)
        {
            if (!(obj is List<object> arr)) return Array.Empty<Vector3>();
            var list = new Vector3[arr.Count];
            for (int i = 0; i < arr.Count; i++)
            {
                if (arr[i] is List<object> pt && pt.Count >= 3)
                    list[i] = new Vector3(Convert.ToSingle(pt[0]), Convert.ToSingle(pt[1]), Convert.ToSingle(pt[2]));
            }
            return list;
        }

        static string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
                sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            return sb.ToString();
        }
    }
}
