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
    public static partial class FuyukiImporter
    {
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

                if (transparency == 1)
                {
                    mat.SetFloat("_BlendModePreserveSpecular", 0f);
                    mat.SetFloat("_EnvironmentReflections", 0f);
                    mat.SetFloat("_SpecularHighlights", 0f);
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                    mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

                    if (!unshaded)
                    {
                        Shader decalShader = Shader.Find("Fbt/Map/FuyukiDecal");
                        if (decalShader != null)
                        {
                            mat.shader = decalShader;
                            mat.SetColor("_BaseColor", albedo);
                            if (albedoTex != null) mat.SetTexture("_BaseMap", albedoTex);
                            mat.SetTextureScale("_BaseMap", new Vector2(uvScale.x, uvScale.y));
                            mat.SetTextureOffset("_BaseMap", new Vector2(uvOffset.x, uvOffset.y));
                            mat.SetFloat("_Cull", unityCull);
                            mat.renderQueue = (int)RenderQueue.Transparent;
                            return;
                        }
                    }
                }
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
                "fuyuki_stone.gdshader" => "Fbt/Map/FuyukiGround",
                "road.gdshader" => "Fbt/Map/FuyukiRoad",
                "fuyuki_river.gdshader" => "Fbt/Map/FuyukiRiver",
                "fuyuki_water.gdshader" => "Fbt/Map/FuyukiWater",
                "sea.gdshader" => "Fbt/Map/FuyukiSea",
                "water.gdshader" => "Fbt/Map/FuyukiWater",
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
                        mat.EnableKeyword("_ALPHATEST_ON");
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


        static void SetTexParam(Material mat, Dictionary<string, object> p, string godotName, string unityName, Texture2D[] textures)
        {
            if (!p.TryGetValue(godotName, out var obj) || !(obj is Dictionary<string, object> d)) return;
            int id = Int(d, "tex", -1);
            if (id >= 0 && id < textures.Length && textures[id] != null)
                mat.SetTexture(unityName, textures[id]);
        }

    }
}
