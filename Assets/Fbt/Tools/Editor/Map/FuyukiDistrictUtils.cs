using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>Centralized Fuyuki prefab, mesh library, and shared material paths for map builders.</summary>
    internal static class FuyukiPaths
    {
        public const string Root = "Assets/Art/Maps/Fuyuki";
        public const string PrefabsDir = Root + "/Prefabs";
        public const string LayersDir = PrefabsDir + "/Layers";
        public const string TreesDir = PrefabsDir + "/Trees";
        public const string MeshesDir = Root + "/Meshes";
        public const string MaterialsDir = Root + "/Materials";
        public const string TexturesDir = Root + "/Textures";
        public const string ModelsDir = Root + "/Models";

        public const string MapPrefab = PrefabsDir + "/FuyukiMap.prefab";
        public const string ReliefPrefab = LayersDir + "/Relief.prefab";
        public const string ArenaBasePrefab = LayersDir + "/ArenaBase.prefab";
        public const string CityDressPrefab = LayersDir + "/CityDress.prefab";
        public const string RiverPrefab = LayersDir + "/River.prefab";
        public const string TreesPrefab = LayersDir + "/Trees.prefab";
        public const string StreetLampsPrefab = LayersDir + "/StreetLamps.prefab";
        public const string OutskirtsPortPrefab = LayersDir + "/OutskirtsPort.prefab";
        public const string ZonesExtraPrefab = LayersDir + "/ZonesExtra.prefab";

        public const string ReliefMeshes = MeshesDir + "/Relief_meshes.asset";
        public const string ArenaMeshes = MeshesDir + "/ArenaBase_meshes.asset";
        public const string CityDressMeshes = MeshesDir + "/CityDress_meshes.asset";
        public const string RiverMeshes = MeshesDir + "/River_meshes.asset";
        public const string OutskirtsMeshes = MeshesDir + "/OutskirtsPort_meshes.asset";
        public const string OrigBindings = MeshesDir + "/FuyukiOrigBindings.asset";

        public const string WallMat = MaterialsDir + "/lit_078.mat";
        public const string CopingMat = MaterialsDir + "/lit_079.mat";
        public const string StepsMat = MaterialsDir + "/lit_103.mat";
        public const string RailPostMat = MaterialsDir + "/lit_109.mat";
        public const string HandrailMat = MaterialsDir + "/lit_110.mat";
        public const string RailBarMat = MaterialsDir + "/lit_123.mat";
        public const string RiverRailGlowMat = MaterialsDir + "/lit_124.mat";
        public const string IronMat = MaterialsDir + "/fuyuki_wrought_iron.mat";
        public const string LanternGlowMat = MaterialsDir + "/fuyuki_lantern_glow.mat";
        public const string GothicStoneMat = MaterialsDir + "/fuyuki_gothic_stone.mat";
        public const string TombGraniteMat = MaterialsDir + "/fuyuki_tomb_granite.mat";
        public const string GraveTurfMat = MaterialsDir + "/fuyuki_grave_turf.mat";
        public const string MausoleumRoofMat = MaterialsDir + "/fuyuki_mausoleum_roof.mat";
        public const string ParkWoodMat = MaterialsDir + "/fuyuki_park_wood.mat";
        public const string BuoyWhiteMat = MaterialsDir + "/fuyuki_buoy_white.mat";
        public const string StreetLampPoleMat = MaterialsDir + "/light_pole_000.mat";
    }

    internal struct NorthCanalLampTemplates
    {
        public FuyukiMeshStamp Pole;
        public FuyukiMeshStamp Plinth;
        public FuyukiMeshStamp Globe;
    }

    internal struct BotanicalTemplates
    {
        public FuyukiMeshStamp BushPeony;
        public FuyukiMeshStamp FernRosette;
        public FuyukiMeshStamp PinkBlossomA;
        public FuyukiMeshStamp PinkBlossomB;
        public FuyukiMeshStamp Wildflowers;
    }

    /// <summary>
    /// Shared asset, prefab, prop, mesh-trimming, and baseline relief-cache utilities for Fuyuki district builders.
    /// </summary>
    internal static class FuyukiDistrictUtils
    {
        public const string OrigReliefCachePath = "Temp/FuyukiReliefOrigPos.bin";

        /// <summary>Loads <paramref name="prefabPath"/> into a prefab contents stage, runs <paramref name="edit"/>, optionally saves, and always unloads.</summary>
        public static void EditPrefab(string prefabPath, Action<GameObject> edit, bool save = true)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;
            try
            {
                edit(root);
                if (save) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Loads <paramref name="prefabPath"/> into a prefab contents stage, saves if <paramref name="edit"/> returns true, and always unloads.</summary>
        public static void EditPrefab(string prefabPath, Func<GameObject, bool> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;
            try
            {
                if (edit(root))
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        public static string GetRelativePath(Transform root, Transform t)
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

        public static void UpsertGlowEntry(SerializedProperty arr, Material mat, Color nightEmission) =>
            UpsertGlowEntry(arr, mat, Color.black, nightEmission);

        public static void UpsertGlowEntry(SerializedProperty arr, Material mat, Color dayEmission, Color nightEmission)
        {
            int idx = -1;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var el = arr.GetArrayElementAtIndex(i);
                if (el.FindPropertyRelative("Material").objectReferenceValue == mat)
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0)
            {
                idx = arr.arraySize;
                arr.arraySize++;
            }
            var entry = arr.GetArrayElementAtIndex(idx);
            entry.FindPropertyRelative("Material").objectReferenceValue = mat;
            entry.FindPropertyRelative("UseShaderGlow").boolValue = false;
            entry.FindPropertyRelative("DayEmission").colorValue = dayEmission;
            entry.FindPropertyRelative("NightEmission").colorValue = nightEmission;
            entry.FindPropertyRelative("DayGlow").floatValue = 0f;
            entry.FindPropertyRelative("NightGlow").floatValue = 0f;
        }

        public static NorthCanalLampTemplates LoadNorthCanalLampTemplates(string riverMeshesPath = FuyukiPaths.RiverMeshes)
        {
            var riverLib = LoadAssetMeshLookup(riverMeshesPath);
            if (!riverLib.TryGetValue("River_m372", out var railMesh) || railMesh == null)
            {
                Debug.LogError("FuyukiDistrictUtils: missing River_m372 in River_meshes.asset.");
                return default;
            }

            var pivot = new Vector3(8.970f, 1.370f, 70.392f);
            var pole = FuyukiMeshStamp.ExtractSubmeshRegion(railMesh, 0, pivot, (a, b, c) =>
            {
                Vector3 mn = Vector3.Min(a, Vector3.Min(b, c));
                Vector3 mx = Vector3.Max(a, Vector3.Max(b, c));
                return mn.x >= 8.80f && mx.x <= 9.14f && mn.z >= 70.23f && mx.z <= 70.56f && mn.y >= 1.705f && (mx.z - mn.z) < 0.35f;
            });
            var plinth = FuyukiMeshStamp.ExtractSubmeshRegion(railMesh, 1, pivot, (a, b, c) =>
            {
                Vector3 mid = (a + b + c) * (1f / 3f);
                return mid.x >= 8.70f && mid.x <= 9.20f && mid.z >= 70.15f && mid.z <= 70.65f;
            });
            var globe = FuyukiMeshStamp.ExtractSubmeshRegion(railMesh, 2, pivot, (a, b, c) =>
            {
                Vector3 mid = (a + b + c) * (1f / 3f);
                return mid.x >= 8.80f && mid.x <= 9.15f && mid.z >= 70.20f && mid.z <= 70.58f;
            });

            if (!pole.IsValid || !plinth.IsValid || !globe.IsValid)
                Debug.LogError($"FuyukiDistrictUtils: River_m372 lamp template incomplete (pole={pole.IsValid}, plinth={plinth.IsValid}, globe={globe.IsValid}).");

            return new NorthCanalLampTemplates { Pole = pole, Plinth = plinth, Globe = globe };
        }

        public static void AddNorthCanalFenceRun(
            FuyukiMeshGen plinthGen, FuyukiMeshGen railBarGen,
            FuyukiMeshGen lanternFrameGen, FuyukiMeshGen lanternGlowGen,
            Vector3 from, Vector3 to, float[] lampStations,
            in NorthCanalLampTemplates lamps, List<Vector3> lightPositions,
            float[] plinthOnlyStations = null)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < 0.20f) return;

            Vector3 dir = delta / totalLen;
            Vector3 horizDir = new Vector3(delta.x, 0f, delta.z);
            float horizLen = horizDir.magnitude;
            float yaw = Mathf.Atan2(horizDir.x, horizDir.z) * Mathf.Rad2Deg;
            float pitch = horizLen > 1e-4f ? -Mathf.Atan2(delta.y, horizLen) * Mathf.Rad2Deg : 0f;

            var allPlinthStations = new List<float>();
            if (lampStations != null) allPlinthStations.AddRange(lampStations);
            if (plinthOnlyStations != null) allPlinthStations.AddRange(plinthOnlyStations);
            allPlinthStations.Sort();

            bool NearPlinth(float s, float pad)
            {
                for (int i = 0; i < allPlinthStations.Count; i++)
                    if (Mathf.Abs(s - allPlinthStations[i]) < pad) return true;
                return false;
            }

            if (lampStations != null)
            {
                foreach (float sLamp in lampStations)
                {
                    Vector3 lp = from + dir * sLamp;
                    lamps.Plinth.Stamp(plinthGen, lp, yaw, Vector3.one);
                    lamps.Pole.Stamp(lanternFrameGen, lp, yaw, Vector3.one);
                    lamps.Globe.Stamp(lanternGlowGen, lp, yaw, Vector3.one);
                    lightPositions?.Add(lp + Vector3.up * 2.32f);
                }
            }
            if (plinthOnlyStations != null)
            {
                foreach (float sPlinth in plinthOnlyStations)
                    lamps.Plinth.Stamp(plinthGen, from + dir * sPlinth, yaw, Vector3.one);
            }

            int postSegs = Mathf.Max(1, Mathf.RoundToInt(totalLen / 1.00f));
            var postStations = new List<float>(postSegs + 1);
            for (int i = 0; i <= postSegs; i++)
            {
                float s = totalLen * (i / (float)postSegs);
                if (NearPlinth(s, 0.21f)) continue;
                postStations.Add(s);
                railBarGen.AddBox(from + dir * s + Vector3.up * 0.305f, new Vector3(0.052f, 0.610f, 0.056f), yaw);
            }

            Vector3 mid = (from + to) * 0.5f;
            railBarGen.AddBox(mid + Vector3.up * 0.580f, new Vector3(0.048f, 0.040f, totalLen), yaw, pitch);
            railBarGen.AddBox(mid + Vector3.up * 0.490f, new Vector3(0.026f, 0.026f, totalLen), yaw, pitch);

            float cur = 0f;
            for (int i = 0; i <= allPlinthStations.Count; i++)
            {
                float segEnd = i < allPlinthStations.Count ? allPlinthStations[i] - 0.185f : totalLen;
                if (segEnd - cur > 0.06f)
                {
                    Vector3 subMid = from + dir * ((cur + segEnd) * 0.5f);
                    railBarGen.AddBox(subMid + Vector3.up * 0.090f, new Vector3(0.026f, 0.026f, segEnd - cur), yaw, pitch);
                }
                if (i < allPlinthStations.Count)
                    cur = Mathf.Max(cur, allPlinthStations[i] + 0.185f);
            }

            int picketCount = Mathf.FloorToInt(totalLen / 0.120f);
            for (int k = 1; k < picketCount; k++)
            {
                float s = k * 0.120f;
                if (s > totalLen - 0.06f || NearPlinth(s, 0.205f)) continue;
                bool nearPost = false;
                for (int p = 0; p < postStations.Count; p++)
                    if (Mathf.Abs(s - postStations[p]) < 0.045f) { nearPost = true; break; }
                if (nearPost) continue;
                railBarGen.AddBox(from + dir * s + Vector3.up * 0.290f, new Vector3(0.018f, 0.400f, 0.018f), yaw);
            }
        }

        public static BotanicalTemplates LoadBotanicalTemplates(string arenaMeshesPath = FuyukiPaths.ArenaMeshes)
        {
            var arenaLib = LoadAssetMeshLookup(arenaMeshesPath);

            FuyukiMeshStamp Extract(string meshName, Vector2 pivotXZ, Func<Vector3, Vector3, Vector3, bool> pred)
            {
                if (!arenaLib.TryGetValue(meshName, out var mesh) || mesh == null)
                {
                    Debug.LogError($"FuyukiDistrictUtils: missing botanical source mesh {meshName}.");
                    return default;
                }
                var stamp = FuyukiMeshStamp.ExtractNormalizedTriRegion(mesh, 0, pivotXZ, pred);
                if (!stamp.IsValid)
                    Debug.LogError($"FuyukiDistrictUtils: botanical region filter matched 0 tris in {meshName}.");
                return stamp;
            }

            return new BotanicalTemplates
            {
                BushPeony = Extract("ArenaBase_m139", new Vector2(7.97f, 47.67f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 7.10f && mid.x <= 8.80f && mid.z >= 46.85f && mid.z <= 48.45f;
                }),
                FernRosette = Extract("ArenaBase_m260", new Vector2(17.94f, 53.44f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 17.00f && mid.x <= 18.90f && mid.z >= 52.40f && mid.z <= 54.50f;
                }),
                PinkBlossomA = Extract("ArenaBase_m254", new Vector2(15.56f, 67.05f), (a, b, c) =>
                {
                    float mz = (a.z + b.z + c.z) * (1f / 3f);
                    return mz >= 66.35f && mz <= 67.70f;
                }),
                PinkBlossomB = Extract("ArenaBase_m254", new Vector2(15.47f, 68.25f), (a, b, c) =>
                {
                    float mz = (a.z + b.z + c.z) * (1f / 3f);
                    return mz >= 67.80f && mz <= 68.70f;
                }),
                Wildflowers = Extract("ArenaBase_m212", new Vector2(1.24f, 59.25f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 0.85f && mid.x <= 1.65f && mid.z >= 58.85f && mid.z <= 59.65f;
                }),
            };
        }

        public static void SaveMeshLibrary(string assetPath, params Mesh[] meshes)
        {
            if (meshes == null || meshes.Length == 0) return;
            if (File.Exists(assetPath))
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Length; i++)
                AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        public static void AddNode(Transform parent, string name, Mesh mesh, Material mat, MapSurfaceKind roleKind, bool isOccluder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var role = go.AddComponent<MapSurfaceRole>();
            role.Role = roleKind;
            role.IsOccluder = isOccluder;
        }

        public static void BuildLanternPost(FuyukiMeshGen frameGen, FuyukiMeshGen glowGen, Vector3 pos, bool compact = false)
        {
            if (compact)
            {
                frameGen.AddBox(pos + Vector3.up * 0.18f, new Vector3(0.30f, 0.36f, 0.30f));
                frameGen.AddBox(pos + Vector3.up * 1.32f, new Vector3(0.09f, 1.98f, 0.09f));
                frameGen.AddBox(pos + Vector3.up * 2.34f, new Vector3(0.30f, 0.06f, 0.30f));
                frameGen.AddBox(pos + Vector3.up * 2.68f, new Vector3(0.34f, 0.08f, 0.34f));
                frameGen.AddBox(pos + Vector3.up * 2.79f, new Vector3(0.14f, 0.14f, 0.14f));
                foreach (var sx in new[] { -0.11f, 0.11f })
                foreach (var sz in new[] { -0.11f, 0.11f })
                    frameGen.AddBox(pos + new Vector3(sx, 2.51f, sz), new Vector3(0.03f, 0.28f, 0.03f));
                glowGen.AddBox(pos + Vector3.up * 2.51f, new Vector3(0.17f, 0.24f, 0.17f));
                return;
            }
            frameGen.AddBox(pos + Vector3.up * 0.18f, new Vector3(0.32f, 0.36f, 0.32f));
            frameGen.AddBox(pos + Vector3.up * 1.35f, new Vector3(0.10f, 2.05f, 0.10f));
            frameGen.AddBox(pos + Vector3.up * 2.40f, new Vector3(0.32f, 0.06f, 0.32f));
            frameGen.AddBox(pos + Vector3.up * 2.74f, new Vector3(0.36f, 0.08f, 0.36f));
            frameGen.AddBox(pos + Vector3.up * 2.86f, new Vector3(0.16f, 0.16f, 0.16f));
            foreach (var sx in new[] { -0.12f, 0.12f })
            foreach (var sz in new[] { -0.12f, 0.12f })
                frameGen.AddBox(pos + new Vector3(sx, 2.57f, sz), new Vector3(0.03f, 0.30f, 0.03f));
            glowGen.AddBox(pos + Vector3.up * 2.57f, new Vector3(0.18f, 0.26f, 0.18f));
        }

        public static void BuildBench(FuyukiMeshGen stoneGen, FuyukiMeshGen woodGen, Vector3 pos, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => pos + rot * new Vector3(lx, ly, lz);

            stoneGen.AddBox(At(-0.56f, 0.18f, 0f), new Vector3(0.12f, 0.36f, 0.42f), yawDeg);
            stoneGen.AddBox(At( 0.56f, 0.18f, 0f), new Vector3(0.12f, 0.36f, 0.42f), yawDeg);
            stoneGen.AddBox(At(-0.56f, 0.54f, -0.18f), new Vector3(0.06f, 0.34f, 0.06f), yawDeg);
            stoneGen.AddBox(At( 0.56f, 0.54f, -0.18f), new Vector3(0.06f, 0.34f, 0.06f), yawDeg);

            foreach (float sz in new[] { 0.13f, 0.02f, -0.09f })
                woodGen.AddBox(At(0f, 0.385f, sz), new Vector3(1.48f, 0.045f, 0.09f), yawDeg);
            foreach (float by in new[] { 0.54f, 0.67f })
                woodGen.AddBox(At(0f, by, -0.18f), new Vector3(1.48f, 0.10f, 0.045f), yawDeg);
        }

        public static void UpdateNightLights(
            string streetLampsPrefabPath,
            string groupName,
            string lampPrefix,
            IReadOnlyList<Vector3> positions,
            float heightOffset,
            Color color,
            float range,
            float maxIntensity)
        {
            EditPrefab(streetLampsPrefabPath, root =>
            {
                var old = root.transform.Find(groupName);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject(groupName);
                group.transform.SetParent(root.transform, false);
                for (int i = 0; i < positions.Count; i++)
                {
                    var go = new GameObject($"{lampPrefix}_{i:00}");
                    go.transform.SetParent(group.transform, false);
                    go.transform.localPosition = positions[i] + Vector3.up * heightOffset;

                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = color;
                    light.range = range;
                    light.intensity = 0f;
                    light.enabled = false;
                    light.shadows = LightShadows.None;

                    var nl = go.AddComponent<MapNightLight>();
                    nl.MaxIntensity = maxIntensity;
                }
            });
        }

        public static Dictionary<string, Mesh> LoadAssetMeshLookup(string assetPath)
        {
            var dict = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                if (obj is Mesh m) dict[m.name] = m;
            return dict;
        }

        public static Transform FindChildByName(Transform root, string targetName)
        {
            foreach (var tf in root.GetComponentsInChildren<Transform>(true))
                if (tf.gameObject.name == targetName) return tf;
            return null;
        }

        static readonly string[] KnownDistrictSuffixes =
        {
            "_ryuudou_trimmed", "_ryuudou_shaped",
            "_sw_trimmed", "_nw_trimmed",
            "_sr_trimmed", "_sr_shaped",
            "_se_trimmed", "_ne_trimmed",
            "_np_trimmed",
            "_castle_trimmed", "_castle_shaped",
        };

        public static string StripDistrictMeshAffixes(string meshName, params string[] extraSuffixes)
        {
            if (string.IsNullOrEmpty(meshName)) return meshName;
            string baseName = meshName;
            int sep = baseName.IndexOf("__", StringComparison.Ordinal);
            if (sep >= 0) baseName = baseName.Substring(sep + 2);
            if (extraSuffixes != null)
            {
                for (int i = 0; i < extraSuffixes.Length; i++)
                    if (!string.IsNullOrEmpty(extraSuffixes[i]))
                        baseName = baseName.Replace(extraSuffixes[i], "");
            }
            for (int i = 0; i < KnownDistrictSuffixes.Length; i++)
                baseName = baseName.Replace(KnownDistrictSuffixes[i], "");
            return baseName;
        }

        public static Mesh FindOriginalMesh(Dictionary<string, Mesh> lib, Mesh cur, string origAssetPath, string propName = null, params string[] stripSuffixes)
        {
            if (!string.IsNullOrEmpty(propName) && lib.TryGetValue(propName, out var byGo))
                return byGo;
            if (cur == null) return null;
            if (AssetDatabase.GetAssetPath(cur) == origAssetPath) return cur;
            string baseName = StripDistrictMeshAffixes(cur.name, stripSuffixes);
            return lib.TryGetValue(baseName, out var orig) ? orig : cur;
        }

        public static Dictionary<string, Mesh> LoadOriginalReliefMeshByGoName(string reliefPrefabPath, string reliefMeshesPath)
        {
            var result = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var reliefAssetMeshes = LoadAssetMeshLookup(reliefMeshesPath);

            EditPrefab(reliefPrefabPath, root =>
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    if (AssetDatabase.GetAssetPath(mf.sharedMesh) == reliefMeshesPath)
                        result[mf.gameObject.name] = mf.sharedMesh;
                }
            }, save: false);

            foreach (var m in reliefAssetMeshes.Values)
            {
                if (!result.ContainsKey("steps_0") && m.vertexCount == 2940 && m.bounds.min.y < 2.50f) result["steps_0"] = m;
                else if (!result.ContainsKey("nosing_0") && m.vertexCount == 2940 && m.bounds.min.y >= 2.50f) result["nosing_0"] = m;
                else if (!result.ContainsKey("kerbs_0") && m.vertexCount == 7026) result["kerbs_0"] = m;
                else if (!result.ContainsKey("kerbs_1") && m.vertexCount == 7596) result["kerbs_1"] = m;
                else if (!result.ContainsKey("walls_0") && m.vertexCount == 2640) result["walls_0"] = m;
                else if (!result.ContainsKey("relief_45") && m.vertexCount == 168) result["relief_45"] = m;
                else if (!result.ContainsKey("extra_stairs") && m.subMeshCount == 4) result["extra_stairs"] = m;
            }
            return result;
        }

        public static bool HasTrianglesInRects(Mesh src, Transform xf, Rect[] boxes)
        {
            var v = src.vertices;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 c = (v[tris[t]] + v[tris[t + 1]] + v[tris[t + 2]]) * (1f / 3f);
                    if (xf != null) c = xf.TransformPoint(c);
                    var pt = new Vector2(c.x, c.z);
                    for (int b = 0; b < boxes.Length; b++)
                        if (boxes[b].Contains(pt)) return true;
                }
            }
            return false;
        }

        public static Mesh TrimMeshOutsideRects(Mesh src, Transform xf, string newName, Rect[] boxes, string suffixIfBasePrefix = null)
        {
            var dst = UnityEngine.Object.Instantiate(src);
            if (!string.IsNullOrEmpty(suffixIfBasePrefix)
                && (src.name.StartsWith("ArenaBase_", StringComparison.Ordinal) || src.name.StartsWith("Outskirts", StringComparison.Ordinal)))
                dst.name = src.name + suffixIfBasePrefix;
            else
                dst.name = newName;

            var v = dst.vertices;
            for (int s = 0; s < dst.subMeshCount; s++)
            {
                var tris = dst.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 c = (v[tris[t]] + v[tris[t + 1]] + v[tris[t + 2]]) * (1f / 3f);
                    if (xf != null) c = xf.TransformPoint(c);
                    var pt = new Vector2(c.x, c.z);
                    bool drop = false;
                    for (int b = 0; b < boxes.Length; b++)
                        if (boxes[b].Contains(pt)) { drop = true; break; }
                    if (drop) continue;
                    kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]);
                }
                dst.SetTriangles(kept, s);
            }
            dst.RecalculateBounds();
            return dst;
        }

        public static Material EnsureMaterial(string path, Color baseColor, float metallic, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material EnsureTexturedMaterial(string path, Texture baseTex, Color baseColor, float metallic, float smoothness)
        {
            var mat = EnsureMaterial(path, baseColor, metallic, smoothness);
            if (baseTex != null)
            {
                mat.SetTexture("_BaseMap", baseTex);
                mat.SetTextureScale("_BaseMap", new Vector2(2.2f, 2.2f));
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        public static Material EnsureEmissiveMaterial(string path, Color baseColor, Color emission, float smoothness = 0.2f)
        {
            var mat = EnsureMaterial(path, baseColor, 0f, smoothness);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material EnsureAlphaCutoutMaterial(string path, string texPath, Color tint, float cutoff)
        {
            var mat = EnsureMaterial(path, tint, 0f, 0.08f);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_MainTex", tex);
            }
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_AlphaToMask", 1f);
            mat.SetFloat("_Cutoff", cutoff);
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = 2450;
            mat.EnableKeyword("_ALPHATEST_ON");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Patches missing 0.32m grid cells inside <paramref name="patchXZ"/> on the named <c>relief_*</c> meshes
        /// and extends <see cref="OrigReliefCachePath"/> in place with only the newly appended hole-fill vertices
        /// so previously carved baseline slopes are never recaptured or double-bent.
        /// </summary>
        public static bool PatchReliefChunks(
            string reliefPrefabPath,
            IReadOnlyList<(string goName, Rect box)> patchSpecs,
            float fallbackY,
            bool averageNeighborY = true,
            Action<GameObject> postPass = null)
        {
            var expanded = new (string goName, Rect box, float fallbackY)[patchSpecs.Count];
            for (int i = 0; i < patchSpecs.Count; i++)
                expanded[i] = (patchSpecs[i].goName, patchSpecs[i].box, fallbackY);
            return PatchReliefChunks(reliefPrefabPath, expanded, averageNeighborY, postPass);
        }

        public static bool PatchReliefChunks(
            string reliefPrefabPath,
            IReadOnlyList<(string goName, Rect box, float fallbackY)> patchSpecs,
            bool averageNeighborY = true,
            Action<GameObject> postPass = null)
        {
            var appendedByKey = new Dictionary<string, (int oldCount, Vector3[] fullVerts)>(StringComparer.Ordinal);
            EditPrefab(reliefPrefabPath, root =>
            {
                var filters = root.GetComponentsInChildren<MeshFilter>(true);
                for (int s = 0; s < patchSpecs.Count; s++)
                {
                    var (goName, box, fillY) = patchSpecs[s];
                    Mesh mesh = null;
                    for (int i = 0; i < filters.Length; i++)
                    {
                        if (filters[i].gameObject.name == goName) { mesh = filters[i].sharedMesh; break; }
                    }
                    if (mesh == null) continue;
                    int oldCount = mesh.vertexCount;
                    if (PatchChunkGridHoles(mesh, box, fillY, averageNeighborY))
                    {
                        if (appendedByKey.TryGetValue(goName, out var prev))
                            oldCount = prev.oldCount;
                        appendedByKey[goName] = (oldCount, mesh.vertices);
                    }
                }
                postPass?.Invoke(root);
            }, save: false);

            if (appendedByKey.Count > 0)
                ExtendBaselineCacheWithAppendedVertices(appendedByKey);
            return appendedByKey.Count > 0;
        }

        public static bool PatchChunkGridHoles(Mesh mesh, Rect patchXZ, float fallbackY, bool averageNeighborY = true)
        {
            var verts = new List<Vector3>(mesh.vertices);
            var tris = new List<int>(mesh.GetTriangles(0));
            if (verts.Count == 0) return false;

            float xMin = float.MaxValue, xMax = float.MinValue;
            float zMin = float.MaxValue, zMax = float.MinValue;
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                if (v.x < xMin) xMin = v.x;
                if (v.x > xMax) xMax = v.x;
                if (v.z < zMin) zMin = v.z;
                if (v.z > zMax) zMax = v.z;
            }
            xMin = Mathf.Round(xMin * 100f) * 0.01f;
            zMin = Mathf.Round(zMin * 100f) * 0.01f;
            const float Step = 0.32f;
            int nx = Mathf.RoundToInt((xMax - xMin) / Step) + 1;
            int nz = Mathf.RoundToInt((zMax - zMin) / Step) + 1;

            var gridIdx = new int[nx * nz];
            Array.Fill(gridIdx, -1);
            for (int i = 0; i < verts.Count; i++)
            {
                int ci = Mathf.Clamp(Mathf.RoundToInt((verts[i].x - xMin) / Step), 0, nx - 1);
                int ri = Mathf.Clamp(Mathf.RoundToInt((verts[i].z - zMin) / Step), 0, nz - 1);
                gridIdx[ri * nx + ci] = i;
            }

            var present = new HashSet<int>();
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                int ci = Mathf.Clamp(Mathf.RoundToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - xMin) / Step), 0, nx - 2);
                int ri = Mathf.Clamp(Mathf.RoundToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - zMin) / Step), 0, nz - 2);
                present.Add(ri * nx + ci);
            }

            int GetOrCreateVert(int ci, int ri)
            {
                int key = ri * nx + ci;
                if (gridIdx[key] >= 0) return gridIdx[key];
                float y = fallbackY;
                if (averageNeighborY)
                {
                    float sumY = 0f;
                    int cnt = 0;
                    for (int r = Mathf.Max(0, ri - 3); r <= Mathf.Min(nz - 1, ri + 3); r++)
                    for (int c = Mathf.Max(0, ci - 3); c <= Mathf.Min(nx - 1, ci + 3); c++)
                    {
                        int vi = gridIdx[r * nx + c];
                        if (vi >= 0) { sumY += verts[vi].y; cnt++; }
                    }
                    if (cnt > 0) y = sumY / cnt;
                }
                int newIdx = verts.Count;
                verts.Add(new Vector3(xMin + ci * Step, y, zMin + ri * Step));
                gridIdx[key] = newIdx;
                return newIdx;
            }

            int added = 0;
            for (int ri = 0; ri < nz - 1; ri++)
            {
                float cz = zMin + (ri + 0.5f) * Step;
                if (cz < patchXZ.yMin || cz > patchXZ.yMax) continue;
                for (int ci = 0; ci < nx - 1; ci++)
                {
                    float cx = xMin + (ci + 0.5f) * Step;
                    if (cx < patchXZ.xMin || cx > patchXZ.xMax) continue;
                    if (present.Contains(ri * nx + ci)) continue;

                    int v00 = GetOrCreateVert(ci, ri);
                    int v10 = GetOrCreateVert(ci + 1, ri);
                    int v01 = GetOrCreateVert(ci, ri + 1);
                    int v11 = GetOrCreateVert(ci + 1, ri + 1);
                    tris.Add(v00); tris.Add(v01); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v10);
                    added++;
                }
            }
            if (added == 0) return false;

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return true;
        }

        public static Dictionary<string, Vector3[]> LoadOrCaptureBaselineVertices(List<(string key, Mesh mesh)> meshes)
        {
            if (TryReadBaselineCache(out var entries) && entries.Count == meshes.Count && entries.Count > 0)
            {
                var dict = new Dictionary<string, Vector3[]>(entries.Count, StringComparer.Ordinal);
                bool valid = true;
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].key != meshes[i].key || entries[i].verts.Length != meshes[i].mesh.vertexCount)
                        valid = false;
                    dict[entries[i].key] = entries[i].verts;
                }
                if (valid) return dict;
            }

            var captured = new List<(string key, Vector3[] verts)>(meshes.Count);
            var result = new Dictionary<string, Vector3[]>(meshes.Count, StringComparer.Ordinal);
            for (int i = 0; i < meshes.Count; i++)
            {
                var v = meshes[i].mesh.vertices;
                captured.Add((meshes[i].key, v));
                result[meshes[i].key] = v;
            }
            WriteBaselineCache(captured);
            return result;
        }

        static void ExtendBaselineCacheWithAppendedVertices(Dictionary<string, (int oldCount, Vector3[] fullVerts)> appendedByKey)
        {
            if (!TryReadBaselineCache(out var entries) || entries.Count == 0)
                return;

            bool updated = false;
            for (int i = 0; i < entries.Count; i++)
            {
                var (key, cached) = entries[i];
                if (!appendedByKey.TryGetValue(key, out var patch)) continue;
                if (cached.Length != patch.oldCount || patch.fullVerts.Length <= cached.Length) continue;

                var merged = new Vector3[patch.fullVerts.Length];
                Array.Copy(cached, 0, merged, 0, cached.Length);
                Array.Copy(patch.fullVerts, cached.Length, merged, cached.Length, patch.fullVerts.Length - cached.Length);
                entries[i] = (key, merged);
                updated = true;
            }

            if (updated)
                WriteBaselineCache(entries);
        }

        static bool TryReadBaselineCache(out List<(string key, Vector3[] verts)> entries)
        {
            entries = null;
            if (!File.Exists(OrigReliefCachePath)) return false;
            try
            {
                using var br = new BinaryReader(File.OpenRead(OrigReliefCachePath));
                int count = br.ReadInt32();
                if (count <= 0) return false;
                entries = new List<(string key, Vector3[] verts)>(count);
                for (int i = 0; i < count; i++)
                {
                    string name = br.ReadString();
                    int vCount = br.ReadInt32();
                    var arr = new Vector3[vCount];
                    for (int k = 0; k < vCount; k++)
                        arr[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    entries.Add((name, arr));
                }
                return true;
            }
            catch
            {
                entries = null;
                return false;
            }
        }

        static void WriteBaselineCache(IReadOnlyList<(string key, Vector3[] verts)> entries)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OrigReliefCachePath) ?? "Temp");
            using var bw = new BinaryWriter(File.Create(OrigReliefCachePath));
            bw.Write(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                var (key, v) = entries[i];
                bw.Write(key);
                bw.Write(v.Length);
                for (int k = 0; k < v.Length; k++)
                {
                    bw.Write(v[k].x);
                    bw.Write(v[k].y);
                    bw.Write(v[k].z);
                }
            }
        }

        // =========================================================================
        // Shared procedural PBR texture & URP/Lit material helpers (Duel / Mansion)
        // =========================================================================

        public static void SaveTexturePair(
            string albPath, string nrmPath, int n, Color32[] albedo, float[] height, float normalStrength,
            out Texture2D albedoTex, out Texture2D normalTex)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(albPath) ?? FuyukiPaths.TexturesDir);
            var albImg = new Texture2D(n, n, TextureFormat.RGBA32, false);
            albImg.SetPixels32(albedo);
            File.WriteAllBytes(albPath, albImg.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(albImg);

            var nrmPixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                int ym = (y - 1 + n) % n;
                int yp = (y + 1) % n;
                for (int x = 0; x < n; x++)
                {
                    int xm = (x - 1 + n) % n;
                    int xp = (x + 1) % n;
                    float tl = height[ym * n + xm], tc = height[ym * n + x], tr = height[ym * n + xp];
                    float ml = height[y * n + xm], mr = height[y * n + xp];
                    float bl = height[yp * n + xm], bc = height[yp * n + x], br = height[yp * n + xp];
                    float dx = (tr + 2f * mr + br) - (tl + 2f * ml + bl);
                    float dy = (bl + 2f * bc + br) - (tl + 2f * tc + tr);
                    Vector3 nrm = new Vector3(-dx * normalStrength, -dy * normalStrength, 1f).normalized;
                    nrmPixels[y * n + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.z * 0.5f + 0.5f) * 255f), 0, 255),
                        255);
                }
            }

            var nrmImg = new Texture2D(n, n, TextureFormat.RGBA32, false);
            nrmImg.SetPixels32(nrmPixels);
            File.WriteAllBytes(nrmPath, nrmImg.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(nrmImg);

            AssetDatabase.ImportAsset(albPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(nrmPath, ImportAssetOptions.ForceSynchronousImport);

            var albImp = AssetImporter.GetAtPath(albPath) as TextureImporter;
            if (albImp != null)
            {
                albImp.textureType = TextureImporterType.Default;
                albImp.wrapMode = TextureWrapMode.Repeat;
                albImp.mipmapEnabled = true;
                albImp.anisoLevel = 8;
                albImp.SaveAndReimport();
            }

            var nrmImp = AssetImporter.GetAtPath(nrmPath) as TextureImporter;
            if (nrmImp != null)
            {
                nrmImp.textureType = TextureImporterType.NormalMap;
                nrmImp.wrapMode = TextureWrapMode.Repeat;
                nrmImp.mipmapEnabled = true;
                nrmImp.anisoLevel = 8;
                nrmImp.SaveAndReimport();
            }

            albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
        }

        public static Material EnsureUrpLitMat(
            string fileName, Shader shader, Color baseColor, Texture2D baseMap, Texture2D bumpMap,
            float bumpScale, Vector2 tiling, float smoothness, float metallic,
            Color? emission = null, Texture2D emissionMap = null)
        {
            string path = FuyukiPaths.MaterialsDir + "/" + fileName;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(fileName) };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTexture("_MainTex", baseMap);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetTextureScale("_MainTex", tiling);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (bumpMap != null)
            {
                mat.SetTexture("_BumpMap", bumpMap);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (emission.HasValue)
            {
                mat.SetColor("_EmissionColor", emission.Value);
                mat.SetTexture("_EmissionMap", emissionMap);
                if (emissionMap != null) mat.SetTextureScale("_EmissionMap", tiling);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static float SeamlessFbm(float u, float v, int octaves, int baseFreq, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int freq = baseFreq;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * SeamlessValueNoise(u, v, freq, seed + o * 59);
                norm += amp;
                amp *= 0.5f;
                freq *= 2;
            }
            return sum / Mathf.Max(1e-4f, norm);
        }

        public static float SeamlessValueNoise(float u, float v, int period, int seed)
        {
            float x = u * period;
            float y = v * period;
            int x0 = ((Mathf.FloorToInt(x) % period) + period) % period;
            int y0 = ((Mathf.FloorToInt(y) % period) + period) % period;
            int x1 = (x0 + 1) % period;
            int y1 = (y0 + 1) % period;
            float tx = x - Mathf.Floor(x);
            float ty = y - Mathf.Floor(y);
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float n00 = Hash01(x0 + y0 * 193 + seed * 997);
            float n10 = Hash01(x1 + y0 * 193 + seed * 997);
            float n01 = Hash01(x0 + y1 * 193 + seed * 997);
            float n11 = Hash01(x1 + y1 * 193 + seed * 997);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, tx), Mathf.Lerp(n01, n11, tx), ty);
        }

        public static float Hash01(int n)
        {
            unchecked
            {
                uint x = (uint)n * 747796405u + 2891336453u;
                x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFu) / 65535f;
            }
        }
    }
}
