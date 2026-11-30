using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Fbt.Core;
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
    public static partial class FuyukiImporter
    {
        static string Env(string name, string fallback = "") =>
            Environment.GetEnvironmentVariable(name) is string v && v.Length > 0 ? v : fallback;

        static string GodotExe => Env("FBT_GODOT_EXE");
        static string StandaloneClientPath => Env("FBT_STANDALONE_CLIENT");
        const string GodotExportScript = "Tools/FuyukiExport/export_fuyuki_for_unity.gd";
        static string StagingDir => Env("FBT_FUYUKI_STAGING", "Temp/FuyukiExport");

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
            if (string.IsNullOrEmpty(GodotExe) || !File.Exists(GodotExe)
                || string.IsNullOrEmpty(StandaloneClientPath) || !Directory.Exists(StandaloneClientPath))
            {
                Debug.LogError($"FuyukiImporter: set env vars FBT_GODOT_EXE (got '{GodotExe}') and FBT_STANDALONE_CLIENT (got '{StandaloneClientPath}').");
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
            psi.EnvironmentVariables["FBT_FUYUKI_STAGING"] = Path.GetFullPath(StagingDir).Replace('\\', '/');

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
            if (File.Exists(FuyukiDistrictUtils.OrigReliefCachePath))
                File.Delete(FuyukiDistrictUtils.OrigReliefCachePath);

            var manifest = Kv3.Parse(File.ReadAllText(Path.Combine(StagingDir, "manifest.json"), Encoding.UTF8));
            var rawMaterials = (List<object>)Kv3.ParseValue(File.ReadAllText(Path.Combine(StagingDir, "materials.json"), Encoding.UTF8));
            var rawTextures = (List<object>)Kv3.ParseValue(File.ReadAllText(Path.Combine(StagingDir, "textures.json"), Encoding.UTF8));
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
