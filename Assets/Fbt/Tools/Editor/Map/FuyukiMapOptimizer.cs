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
        const string PaletteTwoSidedMatPath = MatDir + "/fuyuki_building_palette_twosided.mat";
        const string BarkChunkMatPath = MatDir + "/fuyuki_bark_chunk.mat";
        const string OptChunkContainerSuffix = "_OptChunks";

        static readonly HashSet<string> DynamicPropExactNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "jp_cars",
            "vending_machines",
            "NorthParkCedarWood",
            "sr_quay_wood",
            "RyuudouCourtyardWoodObs",
            "SchoolCampusWood",
            "MatouCourtyardObs_Timber",
            "NWOverlookBenchWood",
            "NorthParkLanternFrames",
            "NorthParkLanternGlow",
            "ChurchLanternFrames",
            "ChurchLanternGlow",
            "NWOverlookLanternFrame",
            "NWOverlookLanternGlow",
            "SouthFountainLampPoles",
            "SouthFountainLampGlows",
            "sr_lantern_frames",
            "sr_lantern_glow",
            "SchoolCampusLampFrames",
            "SchoolCampusLampGlows",
        };

        static bool IsDynamicPropMesh(string nm) =>
            string.IsNullOrEmpty(nm)
            || DynamicPropExactNames.Contains(nm)
            || nm.StartsWith("jp_cars_c", StringComparison.Ordinal)
            || nm.StartsWith("o_light_pole_", StringComparison.Ordinal)
            || nm.StartsWith("o_harincity_0_", StringComparison.Ordinal);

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
            CaptureActiveSceneChunkOverrides(bindings);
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
            var paletteTwoSidedMat = GetOrCreatePaletteTwoSidedMaterial();
            var barkChunkMat = GetOrCreateBarkChunkMaterial();
            var leafChunkMats = new Dictionary<Material, Material>();
            int totalOptMeshes = 0;

            Action<Mesh> registerMesh = m =>
            {
                AssetDatabase.AddObjectToAsset(m, OptMeshesPath);
                if (IsPureGpuOptMesh(m.name))
                    MarkMeshNonReadableAsset(m);
                totalOptMeshes++;
            };

            int mergedBuildings = 0, savedSubmeshes = 0, megaChunks = 0, treeChunks = 0, shadowProxyChunks = 0, shadowSavedSubmeshes = 0;

            OptimizeLayerBuildingsAndMegaMeshes(
                $"{LayerPrefabDir}/CityDress.prefab", bindings, glowMap, paletteMat, paletteTwoSidedMat, registerMesh,
                ref mergedBuildings, ref savedSubmeshes, ref megaChunks, ref shadowProxyChunks, ref shadowSavedSubmeshes);
            OptimizeLayerBuildingsAndMegaMeshes(
                $"{LayerPrefabDir}/ArenaBase.prefab", bindings, glowMap, paletteMat, paletteTwoSidedMat, registerMesh,
                ref mergedBuildings, ref savedSubmeshes, ref megaChunks, ref shadowProxyChunks, ref shadowSavedSubmeshes);
            OptimizeLayerBuildingsAndMegaMeshes(
                $"{LayerPrefabDir}/River.prefab", bindings, glowMap, paletteMat, paletteTwoSidedMat, registerMesh,
                ref mergedBuildings, ref savedSubmeshes, ref megaChunks, ref shadowProxyChunks, ref shadowSavedSubmeshes);

            treeChunks += OptimizeArenaTreesPrefab($"{LayerPrefabDir}/Trees.prefab", bindings, barkChunkMat, leafChunkMats, paletteMat, registerMesh, ref shadowProxyChunks);
            treeChunks += OptimizeOutskirtsPortPrefab(
                $"{LayerPrefabDir}/OutskirtsPort.prefab", bindings, glowMap, paletteMat, paletteTwoSidedMat, barkChunkMat, leafChunkMats, registerMesh,
                ref mergedBuildings, ref savedSubmeshes, ref shadowProxyChunks, ref shadowSavedSubmeshes);

            EditorUtility.SetDirty(meshHolder);
            EditorUtility.SetDirty(bindings);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            RefreshActiveFuyukiScene();

            Debug.Log($"FuyukiMapOptimizer: finished in {sw.ElapsedMilliseconds} ms | mergedObjects={mergedBuildings} (-{savedSubmeshes} submeshes), megaChunks={megaChunks}, tree/portChunks={treeChunks}, shadowProxies={shadowProxyChunks} (-{shadowSavedSubmeshes} shadow submeshes), totalOptMeshes={totalOptMeshes}");
        }

        [MenuItem("Fbt/Map/Revert Fuyuki Render Optimizations")]
        public static void RevertAll()
        {
            var bindings = AssetDatabase.LoadAssetAtPath<FuyukiOrigBindings>(OrigBindingsPath);
            if ((bindings == null || bindings.Entries.Count == 0) && File.Exists(OptMeshesPath))
            {
                Debug.LogError("FuyukiMapOptimizer.RevertAll: FuyukiOrigBindings is missing or empty while FuyukiOptimized_meshes.asset exists; aborting to prevent broken mesh references.");
                return;
            }
            if (bindings != null)
            {
                CaptureActiveSceneChunkOverrides(bindings);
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
            if (mw == null) return;

            // Never call PrefabUtility.RevertPrefabInstance(mw.gameObject): that wipes manual
            // scene-level layout overrides (moved/rotated/deleted buildings and props in Fuyuki.unity).
            var sky = mw.GetComponent<MapSky>();
            if (sky != null)
            {
                var so = new SerializedObject(sky);
                var sunProp = so.FindProperty("sun");
                if (sunProp != null && sunProp.objectReferenceValue == null)
                {
                    foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    {
                        if (l.type == LightType.Directional)
                        {
                            sunProp.objectReferenceValue = l;
                            so.ApplyModifiedPropertiesWithoutUndo();
                            EditorSceneManager.MarkSceneDirty(scene);
                            break;
                        }
                    }
                }
                sky.CollectReferences();
                if (sky.Presets != null && sky.Presets.Length > 0) sky.ApplyImmediate(sky.Presets[0]);
            }
        }

        static void CaptureActiveSceneChunkOverrides(FuyukiOrigBindings bindings)
        {
            if (bindings == null) return;
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Fuyuki") return;
            var mw = UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            if (mw == null) return;

            var removedChunks = new HashSet<(string layer, string chunk)>();
            foreach (var rem in PrefabUtility.GetRemovedGameObjects(mw.gameObject))
            {
                var parent = rem.parentOfRemovedGameObjectInInstance;
                var src = rem.assetGameObject;
                if (parent == null || src == null) continue;
                if (!parent.name.EndsWith(OptChunkContainerSuffix, StringComparison.Ordinal)) continue;
                string layerName = parent.transform.parent != null ? parent.transform.parent.name : "";
                if (!string.IsNullOrEmpty(layerName))
                    removedChunks.Add((layerName, src.name));
            }

            Transform[] layers = { mw.ArenaBase, mw.CityDress, mw.River, mw.Trees, mw.OutskirtsPort };
            var observedLayers = new HashSet<string>(StringComparer.Ordinal);
            var existingInScene = new HashSet<(string layer, string chunk)>();
            var captured = new List<FuyukiOrigBindings.ChunkOverride>();

            foreach (var layer in layers)
            {
                if (layer == null) continue;
                Transform container = null;
                foreach (Transform child in layer)
                {
                    if (child.name.EndsWith(OptChunkContainerSuffix, StringComparison.Ordinal))
                    {
                        container = child;
                        break;
                    }
                }
                if (container == null) continue;

                observedLayers.Add(layer.name);
                foreach (Transform ch in container)
                {
                    existingInScene.Add((layer.name, ch.name));
                    bool moved = ch.localPosition.sqrMagnitude > 1e-8f
                        || Quaternion.Angle(ch.localRotation, Quaternion.identity) > 1e-4f
                        || (ch.localScale - Vector3.one).sqrMagnitude > 1e-8f;
                    bool inactive = !ch.gameObject.activeSelf;
                    if (!moved && !inactive) continue;
                    captured.Add(new FuyukiOrigBindings.ChunkOverride
                    {
                        LayerName = layer.name,
                        ChunkName = ch.name,
                        LocalPosition = ch.localPosition,
                        LocalRotation = ch.localRotation,
                        LocalScale = ch.localScale,
                        Active = ch.gameObject.activeSelf,
                        Removed = false,
                    });
                }
            }

            foreach (var (layerName, chunkName) in removedChunks)
            {
                if (!observedLayers.Contains(layerName)) continue;
                captured.Add(new FuyukiOrigBindings.ChunkOverride
                {
                    LayerName = layerName,
                    ChunkName = chunkName,
                    LocalPosition = Vector3.zero,
                    LocalRotation = Quaternion.identity,
                    LocalScale = Vector3.one,
                    Active = true,
                    Removed = true,
                });
            }

            if (observedLayers.Count == 0) return;

            var merged = new List<FuyukiOrigBindings.ChunkOverride>();
            if (bindings.ChunkOverrides != null)
            {
                foreach (var prev in bindings.ChunkOverrides)
                {
                    if (!observedLayers.Contains(prev.LayerName))
                        merged.Add(prev);
                    else if (prev.Removed && !existingInScene.Contains((prev.LayerName, prev.ChunkName))
                        && !removedChunks.Contains((prev.LayerName, prev.ChunkName)))
                        merged.Add(prev);
                }
            }
            merged.AddRange(captured);
            bindings.ChunkOverrides = merged;
            EditorUtility.SetDirty(bindings);
        }

        static void ApplyChunkOverridesToContainer(string layerName, Transform chunkRoot, FuyukiOrigBindings bindings)
        {
            if (chunkRoot == null || bindings == null || bindings.ChunkOverrides == null || bindings.ChunkOverrides.Count == 0)
                return;

            foreach (var ov in bindings.ChunkOverrides)
            {
                if (!string.Equals(ov.LayerName, layerName, StringComparison.Ordinal)) continue;
                var ch = chunkRoot.Find(ov.ChunkName);
                if (ch == null) continue;
                if (ov.Removed)
                {
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
                    continue;
                }
                ch.localPosition = ov.LocalPosition;
                ch.localRotation = ov.LocalRotation;
                ch.localScale = ov.LocalScale;
                ch.gameObject.SetActive(ov.Active);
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

        static Material GetOrCreatePaletteMaterial() =>
            GetOrCreatePaletteMaterial(PaletteMatPath, "fuyuki_building_palette", CullMode.Back);

        static Material GetOrCreatePaletteTwoSidedMaterial() =>
            GetOrCreatePaletteMaterial(PaletteTwoSidedMatPath, "fuyuki_building_palette_twosided", CullMode.Off);

        static Material GetOrCreatePaletteMaterial(string path, string matName, CullMode cullMode)
        {
            var shader = Shader.Find("Fbt/Map/FuyukiBuilding");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;

            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Cull", (float)cullMode);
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

        static bool IsMergeablePaletteMaterial(Material m, out bool twoSided)
        {
            twoSided = false;
            if (m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit") return false;
            if (m.GetTexture("_BaseMap") != null || m.GetTexture("_BumpMap") != null || m.GetTexture("_EmissionMap") != null) return false;
            if (m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHATEST_ON")) return false;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return false;
            if (m.HasProperty("_Cull"))
            {
                int cull = Mathf.RoundToInt(m.GetFloat("_Cull"));
                if (cull == (int)CullMode.Off) twoSided = true;
                else if (cull != (int)CullMode.Back) return false;
            }
            if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 0.05f) return false;
            return true;
        }

        static bool IsMaterialOpaqueShadowSafe(Material m, out bool twoSided)
        {
            twoSided = false;
            if (m == null) return false;
            if (m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHATEST_ON")) return false;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return false;
            if (m.renderQueue >= (int)RenderQueue.AlphaTest) return false;
            if (m.HasProperty("_Cull"))
            {
                int cull = Mathf.RoundToInt(m.GetFloat("_Cull"));
                if (cull == (int)CullMode.Off) twoSided = true;
                else if (cull != (int)CullMode.Back) return false;
            }
            return true;
        }

        static bool CanConsolidateShadowProxy(MeshRenderer mr, Mesh mesh)
        {
            if (mr == null || mesh == null || !mr.enabled || !mr.gameObject.activeInHierarchy) return false;
            if (mr.shadowCastingMode != ShadowCastingMode.On) return false;
            if (IsDynamicPropMesh(mr.gameObject.name)) return false;
            var mats = mr.sharedMaterials;
            if (mats == null || mats.Length < 2) return false;
            int subCount = Mathf.Min(mesh.subMeshCount, mats.Length);
            if (subCount < 2) return false;
            for (int s = 0; s < subCount; s++)
                if (!IsMaterialOpaqueShadowSafe(mats[s], out _)) return false;
            return true;
        }

        static bool IsStaticSpatialBatchable(string layerName, MeshRenderer mr)
        {
            if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) return false;
            string nm = mr.gameObject.name;
            if (IsDynamicPropMesh(nm)) return false;
            if (string.Equals(layerName, "ArenaBase", StringComparison.Ordinal))
                return nm.StartsWith("m_petals_plumb", StringComparison.Ordinal);
            if (string.Equals(layerName, "CityDress", StringComparison.Ordinal))
                return nm.StartsWith("jp_yard_", StringComparison.Ordinal);
            return false;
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

        static bool IsPureGpuOptMesh(string meshName) =>
            !string.IsNullOrEmpty(meshName)
            && (meshName.StartsWith("ArenaTrees_", StringComparison.Ordinal)
                || meshName.StartsWith("OutskirtsTrees_", StringComparison.Ordinal)
                || meshName.StartsWith("PortInst_", StringComparison.Ordinal)
                || meshName.Contains("_ShadowProxy_"));

        static void MarkMeshNonReadableAsset(Mesh mesh)
        {
            if (mesh == null) return;
            var so = new SerializedObject(mesh);
            var prop = so.FindProperty("m_IsReadable");
            if (prop != null && prop.boolValue)
            {
                prop.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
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
