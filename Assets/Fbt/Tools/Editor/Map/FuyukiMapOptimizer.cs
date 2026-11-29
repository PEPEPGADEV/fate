using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Fbt.Tools
{
    /// <summary>
    /// Stores original mesh/material bindings before FuyukiMapOptimizer merges palette submeshes,
    /// so optimization is 100% lossless, reversible, and idempotent across repeated runs.
    /// </summary>
    public sealed class FuyukiOrigBindings : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string PrefabPath;
            public string TransformPath;
            public Mesh OrigMesh;
            public Material[] OrigMaterials;
            public ShadowCastingMode OrigShadow;
        }

        public List<Entry> Entries = new List<Entry>();
    }

    /// <summary>
    /// Deterministic, idempotent post-bake render optimizer for Fuyuki:
    /// 1. Merges untextured solid-color/night-window URP/Lit building submeshes into 1 vertex-palette submesh.
    /// 2. Spatially chunks &amp; welds map-wide mega-meshes (poles_and_wires, m_road_*, jp_river_*) for frustum culling.
    /// 3. Bakes Arena &amp; Outskirts MultiMesh trees/props into SRP-Batcher-compatible spatial chunks (0 MPBs),
    ///    preserving FuyukiTreeInstance &amp; source MeshFilters so FuyukiNavBaker and district builders stay intact.
    /// </summary>
    public static partial class FuyukiMapOptimizer
    {
        const string OutRoot = "Assets/Art/Maps/Fuyuki";
        const string MatDir = OutRoot + "/Materials";
        const string MeshDir = OutRoot + "/Meshes";
        const string LayerPrefabDir = OutRoot + "/Prefabs/Layers";
        const string MapPrefabPath = OutRoot + "/Prefabs/FuyukiMap.prefab";
        const string OptMeshesPath = MeshDir + "/FuyukiOptimized_meshes.asset";
        const string OrigBindingsPath = MeshDir + "/FuyukiOrigBindings.asset";
        const string PaletteMatPath = MatDir + "/fuyuki_building_palette.mat";
        const string BarkChunkMatPath = MatDir + "/fuyuki_bark_chunk.mat";
        const string OptChunkContainerSuffix = "_OptChunks";

        static readonly HashSet<string> ChunkedMegaMeshNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "poles_and_wires",
            "m_road_curb",
            "m_road_marking",
            "m_road_walk",
            "m_road_asphalt",
            "jp_river_banks",
            "jp_river_rail",
            "jp_cars",
        };

        [MenuItem("Fbt/Map/Optimize Fuyuki Render Batches & Chunks")]
        public static void OptimizeAll()
        {
            var sw = Stopwatch.StartNew();
            SyncTintedAlphaKeywords();

            var bindings = LoadOrCreateBindings();
            RestoreOriginalBindings(bindings);
            RevertTreesAndOutskirtsChunks($"{LayerPrefabDir}/Trees.prefab");
            RevertTreesAndOutskirtsChunks($"{LayerPrefabDir}/OutskirtsPort.prefab");
            RevertMegaChunks($"{LayerPrefabDir}/CityDress.prefab");
            RevertMegaChunks($"{LayerPrefabDir}/ArenaBase.prefab");
            RevertMegaChunks($"{LayerPrefabDir}/River.prefab");

            if (File.Exists(OptMeshesPath)) AssetDatabase.DeleteAsset(OptMeshesPath);
            var meshHolder = ScriptableObject.CreateInstance<MapMetadata>();
            meshHolder.name = "FuyukiOptimized_Meshes";
            AssetDatabase.CreateAsset(meshHolder, OptMeshesPath);

            var glowMap = CollectSkyGlowEntries();
            var paletteMat = GetOrCreatePaletteMaterial();
            var barkChunkMat = GetOrCreateBarkChunkMaterial();
            var leafChunkMats = new Dictionary<Material, Material>();
            int totalOptMeshes = 0;

            Action<Mesh> registerMesh = m =>
            {
                AssetDatabase.AddObjectToAsset(m, OptMeshesPath);
                totalOptMeshes++;
            };

            int mergedBuildings = 0, savedSubmeshes = 0, megaChunks = 0, treeChunks = 0;

            OptimizeLayerBuildingsAndMegaMeshes(
                $"{LayerPrefabDir}/CityDress.prefab", bindings, glowMap, paletteMat, registerMesh,
                ref mergedBuildings, ref savedSubmeshes, ref megaChunks);
            OptimizeLayerBuildingsAndMegaMeshes(
                $"{LayerPrefabDir}/ArenaBase.prefab", bindings, glowMap, paletteMat, registerMesh,
                ref mergedBuildings, ref savedSubmeshes, ref megaChunks);
            OptimizeLayerBuildingsAndMegaMeshes(
                $"{LayerPrefabDir}/River.prefab", bindings, glowMap, paletteMat, registerMesh,
                ref mergedBuildings, ref savedSubmeshes, ref megaChunks);

            treeChunks += OptimizeArenaTreesPrefab($"{LayerPrefabDir}/Trees.prefab", barkChunkMat, leafChunkMats, registerMesh);
            treeChunks += OptimizeOutskirtsPortPrefab(
                $"{LayerPrefabDir}/OutskirtsPort.prefab", bindings, glowMap, paletteMat, barkChunkMat, leafChunkMats, registerMesh,
                ref mergedBuildings, ref savedSubmeshes);

            EditorUtility.SetDirty(meshHolder);
            EditorUtility.SetDirty(bindings);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            RefreshActiveFuyukiScene();

            Debug.Log($"FuyukiMapOptimizer: finished in {sw.ElapsedMilliseconds} ms | mergedObjects={mergedBuildings} (-{savedSubmeshes} submeshes), megaChunks={megaChunks}, tree/portChunks={treeChunks}, totalOptMeshes={totalOptMeshes}");
        }

        [MenuItem("Fbt/Map/Revert Fuyuki Render Optimizations")]
        public static void RevertAll()
        {
            var bindings = AssetDatabase.LoadAssetAtPath<FuyukiOrigBindings>(OrigBindingsPath);
            if (bindings != null)
            {
                RestoreOriginalBindings(bindings);
                bindings.Entries.Clear();
                EditorUtility.SetDirty(bindings);
            }
            RevertTreesAndOutskirtsChunks($"{LayerPrefabDir}/Trees.prefab");
            RevertTreesAndOutskirtsChunks($"{LayerPrefabDir}/OutskirtsPort.prefab");
            RevertMegaChunks($"{LayerPrefabDir}/CityDress.prefab");
            RevertMegaChunks($"{LayerPrefabDir}/ArenaBase.prefab");
            RevertMegaChunks($"{LayerPrefabDir}/River.prefab");

            if (File.Exists(OptMeshesPath)) AssetDatabase.DeleteAsset(OptMeshesPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            RefreshActiveFuyukiScene();
        }

        static void RefreshActiveFuyukiScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Fuyuki") return;
            var mw = UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            if (mw != null)
            {
                PrefabUtility.RevertPrefabInstance(mw.gameObject, InteractionMode.AutomatedAction);
                var sky = mw.GetComponent<MapSky>();
                if (sky != null)
                {
                    Light sun = null;
                    foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional) { sun = l; break; }
                    var so = new SerializedObject(sky);
                    so.FindProperty("sun").objectReferenceValue = sun;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    sky.CollectReferences();
                    if (sky.Presets != null && sky.Presets.Length > 0) sky.ApplyImmediate(sky.Presets[0]);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        static void SyncTintedAlphaKeywords()
        {
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MatDir });
            foreach (var g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null || m.shader.name != "Fbt/Map/Tinted") continue;
                bool wantClip = m.HasProperty("_AlphaCutoff") && m.GetFloat("_AlphaCutoff") > 0.001f;
                if (wantClip != m.IsKeywordEnabled("_ALPHATEST_ON"))
                {
                    if (wantClip) m.EnableKeyword("_ALPHATEST_ON");
                    else m.DisableKeyword("_ALPHATEST_ON");
                    EditorUtility.SetDirty(m);
                }
            }
        }

        static FuyukiOrigBindings LoadOrCreateBindings()
        {
            var b = AssetDatabase.LoadAssetAtPath<FuyukiOrigBindings>(OrigBindingsPath);
            if (b != null) return b;
            b = ScriptableObject.CreateInstance<FuyukiOrigBindings>();
            AssetDatabase.CreateAsset(b, OrigBindingsPath);
            return b;
        }

        static void RestoreOriginalBindings(FuyukiOrigBindings bindings)
        {
            var byPrefab = new Dictionary<string, List<FuyukiOrigBindings.Entry>>(StringComparer.Ordinal);
            foreach (var e in bindings.Entries)
            {
                if (string.IsNullOrEmpty(e.PrefabPath)) continue;
                if (!byPrefab.TryGetValue(e.PrefabPath, out var list))
                    byPrefab[e.PrefabPath] = list = new List<FuyukiOrigBindings.Entry>();
                list.Add(e);
            }

            foreach (var kv in byPrefab)
            {
                if (!File.Exists(kv.Key)) continue;
                var root = PrefabUtility.LoadPrefabContents(kv.Key);
                try
                {
                    bool changed = false;
                    foreach (var e in kv.Value)
                    {
                        Transform t = string.IsNullOrEmpty(e.TransformPath) ? root.transform : root.transform.Find(e.TransformPath);
                        if (t == null) continue;
                        var mf = t.GetComponent<MeshFilter>();
                        var mr = t.GetComponent<MeshRenderer>();
                        if (mf != null && e.OrigMesh != null) { mf.sharedMesh = e.OrigMesh; changed = true; }
                        if (mr != null && e.OrigMaterials != null && e.OrigMaterials.Length > 0)
                        {
                            mr.sharedMaterials = e.OrigMaterials;
                            mr.shadowCastingMode = e.OrigShadow;
                            mr.enabled = true;
                            changed = true;
                        }
                    }
                    if (changed) PrefabUtility.SaveAsPrefabAsset(root, kv.Key);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            bindings.Entries.Clear();
        }

        static void RevertMegaChunks(string prefabPath)
        {
            if (!File.Exists(prefabPath)) return;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                bool changed = RemoveOptContainers(root.transform);
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (ChunkedMegaMeshNames.Contains(mr.gameObject.name) && !mr.enabled)
                    {
                        mr.enabled = true;
                        changed = true;
                    }
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void RevertTreesAndOutskirtsChunks(string prefabPath)
        {
            if (!File.Exists(prefabPath)) return;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                bool changed = RemoveOptContainers(root.transform);
                foreach (Transform ch in root.GetComponentsInChildren<Transform>(true))
                {
                    if ((ch.name.StartsWith("outskirts_trees_", StringComparison.Ordinal)
                        || ch.name == "Tetrapods" || ch.name == "Containers") && !ch.gameObject.activeSelf)
                    {
                        ch.gameObject.SetActive(true);
                        changed = true;
                    }
                }
                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    var mr = tr.GetComponent<MeshRenderer>();
                    if (mr != null && !mr.enabled) { mr.enabled = true; changed = true; }
                    tr.ApplyTint();
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static bool RemoveOptContainers(Transform root)
        {
            var kill = new List<GameObject>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != root && t.name.EndsWith(OptChunkContainerSuffix, StringComparison.Ordinal))
                    kill.Add(t.gameObject);
            }
            foreach (var go in kill) UnityEngine.Object.DestroyImmediate(go);
            return kill.Count > 0;
        }

        static Dictionary<Material, (Color dayLinear, Color nightLinear)> CollectSkyGlowEntries()
        {
            var dict = new Dictionary<Material, (Color, Color)>();
            var mapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapPrefabPath);
            if (mapPrefab == null) return dict;
            var sky = mapPrefab.GetComponent<MapSky>();
            if (sky == null) return dict;
            var so = new SerializedObject(sky);
            var arr = so.FindProperty("glowEntries");
            if (arr == null || !arr.isArray) return dict;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var el = arr.GetArrayElementAtIndex(i);
                if (el.FindPropertyRelative("UseShaderGlow").boolValue) continue;
                var mat = el.FindPropertyRelative("Material").objectReferenceValue as Material;
                if (mat == null) continue;
                Color day = el.FindPropertyRelative("DayEmission").colorValue.linear;
                Color night = el.FindPropertyRelative("NightEmission").colorValue.linear;
                dict[mat] = (day, night);
            }
            return dict;
        }

        static Material GetOrCreatePaletteMaterial()
        {
            var shader = Shader.Find("Fbt/Map/FuyukiBuilding");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(PaletteMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "fuyuki_building_palette" };
                AssetDatabase.CreateAsset(mat, PaletteMatPath);
            }
            else mat.shader = shader;

            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            mat.EnableKeyword("_VERTEX_PALETTE");
            mat.DisableKeyword("_FBT_DITHER_FADE");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateBarkChunkMaterial()
        {
            var shader = Shader.Find("Fbt/Map/FuyukiBark");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(BarkChunkMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "fuyuki_bark_chunk" };
                AssetDatabase.CreateAsset(mat, BarkChunkMatPath);
            }
            else mat.shader = shader;

            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { MatDir }))
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (src != null && src != mat && src.shader == shader)
                {
                    mat.CopyPropertiesFromMaterial(src);
                    break;
                }
            }
            mat.enableInstancing = false;
            mat.EnableKeyword("_BAKED_CHUNK");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateLeafChunkMaterial(Material srcLeaf, Dictionary<Material, Material> cache)
        {
            if (cache.TryGetValue(srcLeaf, out var cached)) return cached;
            var shader = Shader.Find("Fbt/Map/FuyukiLeaf");
            var atlas = srcLeaf.GetTexture("_Atlas");
            string suffix = atlas != null ? atlas.name : srcLeaf.name;
            string path = $"{MatDir}/fuyuki_leaf_chunk_{suffix}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = $"fuyuki_leaf_chunk_{suffix}" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;

            mat.CopyPropertiesFromMaterial(srcLeaf);
            mat.SetColor("_InstanceColor", Color.white);
            mat.enableInstancing = false;
            mat.EnableKeyword("_BAKED_CHUNK");
            EditorUtility.SetDirty(mat);
            cache[srcLeaf] = mat;
            return mat;
        }

        static bool IsMergeablePaletteMaterial(Material m)
        {
            if (m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit") return false;
            if (m.GetTexture("_BaseMap") != null || m.GetTexture("_BumpMap") != null || m.GetTexture("_EmissionMap") != null) return false;
            if (m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHATEST_ON")) return false;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return false;
            if (m.HasProperty("_Cull") && Mathf.RoundToInt(m.GetFloat("_Cull")) != (int)CullMode.Back) return false;
            if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 0.05f) return false;
            return true;
        }

        static void GetPaletteVectors(
            Material m,
            Dictionary<Material, (Color dayLinear, Color nightLinear)> glowMap,
            out Vector4 pal1,
            out Vector4 pal2)
        {
            Color linCol = (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white).linear;
            float smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0f;
            pal1 = new Vector4(linCol.r, linCol.g, linCol.b, smooth);

            if (glowMap.TryGetValue(m, out var g))
            {
                float maxN = Mathf.Max(g.nightLinear.r, Mathf.Max(g.nightLinear.g, g.nightLinear.b));
                float maxD = Mathf.Max(g.dayLinear.r, Mathf.Max(g.dayLinear.g, g.dayLinear.b));
                if (maxN > 0.0001f)
                    pal2 = new Vector4(g.nightLinear.r, g.nightLinear.g, g.nightLinear.b, Mathf.Clamp01(maxD / maxN));
                else
                    pal2 = new Vector4(g.dayLinear.r, g.dayLinear.g, g.dayLinear.b, 1f);
            }
            else if (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor"))
            {
                Color em = m.GetColor("_EmissionColor").linear;
                pal2 = new Vector4(em.r, em.g, em.b, 1f);
            }
            else
            {
                pal2 = Vector4.zero;
            }
        }

        static string GetRelativePath(Transform root, Transform t)
        {
            if (t == root) return "";
            var parts = new List<string>();
            while (t != null && t != root)
            {
                parts.Add(t.name);
                t = t.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
