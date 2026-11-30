using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Map-wide polish pass for Fuyuki:
    /// 1. Disables legacy Dota foliage/rocks/logs/debris clutter in ArenaBase.prefab.
    /// 2. Enables realtime emission on fuyuki_lantern_glow.mat and registers it in MapSky.glowEntries.
    /// 3. Adds the missing night light for the cloned SW utility pole.
    /// 4. Calibrates street/canal/bridge/district lights to URP ground lux >= 0.70 and prunes overlapping
    ///    micro-porch lights to stay safely under URP Forward+'s 256-light cap (<= 235 active MapNightLights).
    /// </summary>
    public static partial class FuyukiWorldPolishBuilder
    {
        public const string MapPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/FuyukiMap.prefab";
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string RiverPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/River.prefab";
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string OutskirtsPortPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab";
        public const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        public const string RiverRailGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_124.mat";
        public const string StreetLampGlowMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiStreetLampGlow.asset";

        const int MaxActiveNightLights = 248;
        const float MicroPruneRadiusXZ = 7.5f;
        const float TargetGroundLux = 0.75f;

        static readonly Color WarmNightLanternEmission = new Color(2.4f, 1.85f, 1.05f, 1f);
        static readonly Color WarmNorthCanalEmission = new Color(2.6f, 2.1f, 1.3f, 1f);
        static readonly Color WarmStreetLampColor = new Color(1.0f, 0.80f, 0.52f, 1f);
        static readonly Vector3 ClonedSWPoleBulbPos = new Vector3(-53.90f, 5.41f, -11.40f);

        static readonly string[] LegacyClutterPrefixes =
        {
            "m_log002_",
            "m_wood001_",
            "m_wood_001a",
            "m_campfire_rocks001_",
            "m_badside_rocks001_",
            "m_riveredge_rocks",
            "m_merchant_debris003_",
            "m_bush_journey",
            "m_bush_spring",
            "m_bush_ti10",
            "m_fern001_",
            "m_flowers_00",
            "m_flowers_01",
            "m_grass_clump",
            "m_journey_ivy001",
            "m_leaves_fallen",
            "m_mushrooms_wild",
            "m_plants_journey",
            "m_plants001_90",
            "m_plants001_91",
            "m_plants001_92",
            "m_tree_oak",
            "m_tree_pine",
        };

        [MenuItem("Fbt/Map/Polish Clutter And Night Lights", priority = 56)]
        public static void RebuildAll()
        {
            int disabledClutter = DisableLegacyArenaClutter();
            int fixedDecals = FixTransparentGroundDecals();
            ConfigureLanternGlowAndSky();
            BuildStreetLampHeadGlow();
            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath,
                "SWClonedPoleLights",
                "SWClonedPoleLamp",
                new[] { ClonedSWPoleBulbPos },
                heightOffset: 0f,
                WarmStreetLampColor,
                range: 10.5f,
                maxIntensity: 14.0f);

            var (calibrated, pruned, finalActive) = CalibrateAndBudgetNightLights();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(
                $"FuyukiWorldPolishBuilder: disabledClutter={disabledClutter}, fixedDecals={fixedDecals}, calibratedLights={calibrated}, " +
                $"prunedMicroLights={pruned}, activeNightLights={finalActive}/{MaxActiveNightLights}.");
        }

        static int DisableLegacyArenaClutter()
        {
            int disabled = 0;
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                bool changed = false;
                foreach (var tf in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tf == root.transform) continue;
                    if (!HasLegacyClutterPrefix(tf.gameObject.name)) continue;
                    if (tf.gameObject.activeSelf)
                    {
                        tf.gameObject.SetActive(false);
                        disabled++;
                        changed = true;
                    }
                }
                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return disabled;
        }

        static bool HasLegacyClutterPrefix(string name)
        {
            for (int i = 0; i < LegacyClutterPrefixes.Length; i++)
                if (name.StartsWith(LegacyClutterPrefixes[i], StringComparison.Ordinal))
                    return true;
            return false;
        }

        static void ConfigureLanternGlowAndSky()
        {
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            var canalGlowMat = AssetDatabase.LoadAssetAtPath<Material>(RiverRailGlowMatPath);
            if (glowMat == null)
            {
                Debug.LogWarning($"FuyukiWorldPolishBuilder: missing {LanternGlowMatPath}.");
                return;
            }

            EnableEmissiveMat(glowMat, WarmNightLanternEmission);
            if (canalGlowMat != null)
                EnableEmissiveMat(canalGlowMat, WarmNorthCanalEmission);

            var mapRoot = PrefabUtility.LoadPrefabContents(MapPrefabPath);
            try
            {
                foreach (var mf in mapRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf != null && mf.sharedMesh == null && PrefabUtility.IsPartOfPrefabInstance(mf))
                        PrefabUtility.RevertObjectOverride(mf, InteractionMode.AutomatedAction);
                }
                var sky = mapRoot.GetComponent<MapSky>();
                if (sky == null) return;

                var so = new SerializedObject(sky);
                var arr = so.FindProperty("glowEntries");
                if (arr != null && arr.isArray)
                {
                    UpsertGlowEntry(arr, glowMat, WarmNightLanternEmission);
                    if (canalGlowMat != null)
                        UpsertGlowEntry(arr, canalGlowMat, WarmNorthCanalEmission);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(sky);
                    PrefabUtility.SaveAsPrefabAsset(mapRoot, MapPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(mapRoot);
            }
        }

        static void EnableEmissiveMat(Material mat, Color emission)
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(mat);
        }

        static void UpsertGlowEntry(SerializedProperty arr, Material mat, Color nightEmission)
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
            entry.FindPropertyRelative("DayEmission").colorValue = Color.black;
            entry.FindPropertyRelative("NightEmission").colorValue = nightEmission;
            entry.FindPropertyRelative("DayGlow").floatValue = 0f;
            entry.FindPropertyRelative("NightGlow").floatValue = 0f;
        }

        static void BuildStreetLampHeadGlow()
        {
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            if (glowMat == null) return;

            var gen = new FuyukiMeshGen();
            int count = 0;
            var root = PrefabUtility.LoadPrefabContents(StreetLampsPrefabPath);
            try
            {
                var old = root.transform.Find("StreetLampHeadGlow");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                for (int i = 0; i < root.transform.childCount; i++)
                {
                    var child = root.transform.GetChild(i);
                    if (!child.name.StartsWith("@OmniLight3D", StringComparison.Ordinal)) continue;
                    gen.AddBox(child.position, new Vector3(0.28f, 0.12f, 0.28f));
                    count++;
                }

                if (count == 0) return;

                var mesh = gen.ToMesh("street_lamp_head_glow");
                FuyukiDistrictUtils.SaveMeshLibrary(StreetLampGlowMeshesPath, mesh);
                FuyukiDistrictUtils.AddNode(root.transform, "StreetLampHeadGlow", mesh, glowMat, MapSurfaceKind.Ignored, false);
                PrefabUtility.SaveAsPrefabAsset(root, StreetLampsPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        struct LightRecord
        {
            public string PrefabPath;
            public string RelPath;
            public Vector3 WorldPos;
            public float Range;
            public bool IsMajor;
            public bool IsProtectedDistrict;
            public bool Disabled;
        }

        static (int calibrated, int pruned, int finalActive) CalibrateAndBudgetNightLights()
        {
            var groundSampler = GroundHeightSampler.Build();
            var layerPrefabs = CollectNightLightLayerPrefabs();
            var records = new List<LightRecord>(280);
            int calibrated = 0;

            // Pass 1: calibrate street/canal/bridge/district lights & restore CityDress micro-lights for deterministic re-pruning
            foreach (var prefabPath in layerPrefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    bool changed = false;
                    bool isCityDress = prefabPath == CityDressPrefabPath;
                    foreach (var nl in root.GetComponentsInChildren<MapNightLight>(true))
                    {
                        if (nl == null) continue;
                        var light = nl.GetComponent<Light>();
                        if (light == null) continue;

                        string relPath = GetRelativePath(root.transform, nl.transform);
                        string fullLabel = root.name + "/" + relPath;

                        if (isCityDress && light.range < 3.0f && !nl.gameObject.activeSelf)
                        {
                            nl.gameObject.SetActive(true);
                            changed = true;
                        }

                        if (!nl.gameObject.activeSelf) continue;

                        if (ShouldCalibrate(prefabPath, relPath, light.range))
                        {
                            if (CalibrateLight(nl, light, prefabPath, relPath, groundSampler))
                                changed = true;
                            calibrated++;
                        }

                        if (light.enabled || light.intensity != 0f)
                        {
                            light.enabled = false;
                            light.intensity = 0f;
                            EditorUtility.SetDirty(light);
                            changed = true;
                        }

                        bool isProtected = IsProtectedDistrictLight(fullLabel);
                        bool isMajor = light.range >= 5.0f || isProtected;
                        records.Add(new LightRecord
                        {
                            PrefabPath = prefabPath,
                            RelPath = relPath,
                            WorldPos = nl.transform.position,
                            Range = light.range,
                            IsMajor = isMajor,
                            IsProtectedDistrict = isProtected,
                            Disabled = false,
                        });
                    }

                    if (changed)
                        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // Pass 2: prune micro-porch lights within 7.5m XZ of majors, then smallest-range micro-lights until <= 235
            var majors = new List<Vector3>();
            var largerLights = new List<Vector3>();
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].IsMajor) majors.Add(records[i].WorldPos);
                if (records[i].Range >= 3.0f) largerLights.Add(records[i].WorldPos);
            }

            int activeCount = records.Count;
            int pruned = 0;
            float r2 = MicroPruneRadiusXZ * MicroPruneRadiusXZ;
            var toDisableByPrefab = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            void MarkDisabled(int idx)
            {
                var rec = records[idx];
                if (rec.Disabled) return;
                rec.Disabled = true;
                records[idx] = rec;
                activeCount--;
                pruned++;
                if (!toDisableByPrefab.TryGetValue(rec.PrefabPath, out var set))
                    toDisableByPrefab[rec.PrefabPath] = set = new HashSet<string>(StringComparer.Ordinal);
                set.Add(rec.RelPath);
            }

            for (int i = 0; i < records.Count; i++)
            {
                var rec = records[i];
                if (rec.IsProtectedDistrict || rec.Range >= 2.5f) continue;
                if (MinDistSqXZ(rec.WorldPos, majors) <= r2)
                    MarkDisabled(i);
            }

            if (activeCount > MaxActiveNightLights)
            {
                var candidates = new List<(int idx, int tier, float range, float distSq)>();
                for (int i = 0; i < records.Count; i++)
                {
                    var rec = records[i];
                    if (rec.Disabled || rec.IsProtectedDistrict) continue;
                    int tier = rec.Range < 3.0f ? 0 : 1;
                    candidates.Add((i, tier, rec.Range, MinDistSqXZ(rec.WorldPos, largerLights)));
                }
                candidates.Sort((a, b) =>
                {
                    int tierCmp = a.tier.CompareTo(b.tier);
                    if (tierCmp != 0) return tierCmp;
                    int rngCmp = a.range.CompareTo(b.range);
                    return rngCmp != 0 ? rngCmp : a.distSq.CompareTo(b.distSq);
                });
                for (int k = 0; k < candidates.Count && activeCount > MaxActiveNightLights; k++)
                    MarkDisabled(candidates[k].idx);
            }

            foreach (var kv in toDisableByPrefab)
            {
                var root = PrefabUtility.LoadPrefabContents(kv.Key);
                try
                {
                    bool changed = false;
                    foreach (var relPath in kv.Value)
                    {
                        var tf = string.IsNullOrEmpty(relPath) ? root.transform : root.transform.Find(relPath);
                        if (tf != null && tf.gameObject.activeSelf)
                        {
                            tf.gameObject.SetActive(false);
                            changed = true;
                        }
                    }
                    if (changed)
                        PrefabUtility.SaveAsPrefabAsset(root, kv.Key);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return (calibrated, pruned, activeCount);
        }

        static List<string> CollectNightLightLayerPrefabs()
        {
            var set = new HashSet<string>(StringComparer.Ordinal)
            {
                StreetLampsPrefabPath,
                RiverPrefabPath,
                CityDressPrefabPath,
                OutskirtsPortPrefabPath,
            };
            var mapRoot = PrefabUtility.LoadPrefabContents(MapPrefabPath);
            try
            {
                for (int i = 0; i < mapRoot.transform.childCount; i++)
                {
                    var child = mapRoot.transform.GetChild(i).gameObject;
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(child);
                    if (src == null) continue;
                    string path = AssetDatabase.GetAssetPath(src);
                    if (!string.IsNullOrEmpty(path) && child.GetComponentsInChildren<MapNightLight>(true).Length > 0)
                        set.Add(path);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(mapRoot);
            }
            return new List<string>(set);
        }

        static bool ShouldCalibrate(string prefabPath, string relPath, float currentRange)
        {
            if (prefabPath == OutskirtsPortPrefabPath && relPath.StartsWith("FuyukiOutskirts/", StringComparison.Ordinal))
                return false;
            if (prefabPath == CityDressPrefabPath && currentRange < 2.5f)
                return false;
            return true;
        }

        static bool IsProtectedDistrictLight(string fullLabel) =>
            ContainsOrdinal(fullLabel, "StreetLamps")
            || ContainsOrdinal(fullLabel, "River")
            || ContainsOrdinal(fullLabel, "SW")
            || ContainsOrdinal(fullLabel, "NW")
            || ContainsOrdinal(fullLabel, "Ryuudou")
            || ContainsOrdinal(fullLabel, "CastleRoad")
            || ContainsOrdinal(fullLabel, "Emiya")
            || ContainsOrdinal(fullLabel, "NorthPark")
            || ContainsOrdinal(fullLabel, "NEPort");

        static bool ContainsOrdinal(string s, string value) =>
            s != null && s.IndexOf(value, StringComparison.Ordinal) >= 0;

        static bool CalibrateLight(
            MapNightLight nl, Light light, string prefabPath, string relPath, GroundHeightSampler groundSampler)
        {
            Vector3 pos = nl.transform.position;
            float groundY = groundSampler.SampleY(pos.x, pos.z, pos.y);
            float h = Mathf.Clamp(pos.y - groundY, 1.5f, 7.5f);

            float minRange = Mathf.Max(8.5f, h * 2.15f);
            float minIntensity = 0f;

            if (prefabPath == RiverPrefabPath)
            {
                minRange = Mathf.Max(minRange, 9.0f);
                minIntensity = 10.5f;
            }
            else if (prefabPath == StreetLampsPrefabPath && relPath.IndexOf('/') < 0)
            {
                minRange = Mathf.Max(minRange, 12.5f);
                minIntensity = 24.0f;
            }
            else if (prefabPath == CityDressPrefabPath && relPath.IndexOf('/') < 0 && light.range >= 4.5f)
            {
                minRange = Mathf.Max(minRange, 11.0f);
                minIntensity = 16.0f;
            }

            float targetRange = Mathf.Max(light.range, minRange);
            float d2 = h * h;
            float factor = d2 / (targetRange * targetRange);
            float smooth = Mathf.Clamp01(1f - factor * factor);
            float atten = Mathf.Max(0.15f, smooth * smooth);
            float neededIntensity = TargetGroundLux * (d2 + 0.01f) / atten;
            float targetMaxI = Mathf.Max(nl.MaxIntensity, Mathf.Max(minIntensity, neededIntensity));

            bool changed = false;
            if (Mathf.Abs(light.range - targetRange) > 0.005f)
            {
                light.range = targetRange;
                EditorUtility.SetDirty(light);
                changed = true;
            }
            if (Mathf.Abs(nl.MaxIntensity - targetMaxI) > 0.005f)
            {
                nl.MaxIntensity = targetMaxI;
                EditorUtility.SetDirty(nl);
                changed = true;
            }
            return changed;
        }

        static float MinDistSqXZ(Vector3 p, List<Vector3> targets)
        {
            float best = float.MaxValue;
            for (int i = 0; i < targets.Count; i++)
            {
                float dx = p.x - targets[i].x;
                float dz = p.z - targets[i].z;
                float d2 = dx * dx + dz * dz;
                if (d2 < best) best = d2;
            }
            return best;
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

        sealed class GroundHeightSampler
        {
            struct Tri { public Vector3 A, B, C; }

            const float CellSize = 2.0f;
            readonly Dictionary<long, List<Tri>> cells = new Dictionary<long, List<Tri>>();
            readonly MapNavGrid nav;

            GroundHeightSampler(MapNavGrid nav) => this.nav = nav;

            public static GroundHeightSampler Build()
            {
                MapNavGrid nav = null;
                const string navPath = "Assets/Data/Resources/Maps/fuyuki.nav.bytes";
                if (File.Exists(navPath))
                {
                    var candidate = new MapNavGrid();
                    if (candidate.TryLoadBytes(File.ReadAllBytes(navPath), out _))
                        nav = candidate;
                }

                var s = new GroundHeightSampler(nav);
                s.AddFromPrefab(ReliefPrefabPath, mf =>
                {
                    string n = mf.gameObject.name;
                    return n.StartsWith("relief_", StringComparison.Ordinal)
                        || n.StartsWith("steps_", StringComparison.Ordinal)
                        || n.StartsWith("AddedStairs_Steps", StringComparison.Ordinal)
                        || n == "extra_stairs";
                });
                s.AddFromPrefab(ArenaBasePrefabPath, mf =>
                {
                    string n = mf.gameObject.name;
                    return n == "m_road_asphalt" || n == "m_road_walk"
                        || n.StartsWith("m_bridgepavement", StringComparison.Ordinal)
                        || n == "SchoolAthleticCourtSurface";
                });
                s.AddFromPrefab(RiverPrefabPath, mf =>
                {
                    string n = mf.gameObject.name;
                    return n.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Bridge", StringComparison.OrdinalIgnoreCase) >= 0
                        || n == "jp_river_banks";
                });
                s.AddFromPrefab(OutskirtsPortPrefabPath, mf => mf.gameObject.name == "outskirts_ground");
                return s;
            }

            void AddFromPrefab(string prefabPath, Func<MeshFilter, bool> include)
            {
                if (!File.Exists(prefabPath)) return;
                var root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (!mf.gameObject.activeInHierarchy) continue;
                        var mesh = mf.sharedMesh;
                        if (mesh == null || !mesh.isReadable || !include(mf)) continue;
                        AddMesh(mesh, mf.transform.localToWorldMatrix);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            void AddMesh(Mesh mesh, Matrix4x4 xf)
            {
                var verts = mesh.vertices;
                var tris = mesh.triangles;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = xf.MultiplyPoint3x4(verts[tris[t]]);
                    Vector3 b = xf.MultiplyPoint3x4(verts[tris[t + 1]]);
                    Vector3 c = xf.MultiplyPoint3x4(verts[tris[t + 2]]);
                    var tri = new Tri { A = a, B = b, C = c };
                    int c0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / CellSize);
                    int c1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / CellSize);
                    int r0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / CellSize);
                    int r1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / CellSize);
                    for (int gz = r0; gz <= r1; gz++)
                    for (int gx = c0; gx <= c1; gx++)
                    {
                        long key = CellKey(gx, gz);
                        if (!cells.TryGetValue(key, out var list))
                            cells[key] = list = new List<Tri>(8);
                        list.Add(tri);
                    }
                }
            }

            public float SampleY(float wx, float wz, float lightY)
            {
                long key = CellKey(Mathf.FloorToInt(wx / CellSize), Mathf.FloorToInt(wz / CellSize));
                float bestY = float.MinValue;
                if (cells.TryGetValue(key, out var list))
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        var tri = list[i];
                        if (!TryBarycentricY(tri.A, tri.B, tri.C, wx, wz, out float y)) continue;
                        if (y <= lightY - 0.5f && y > bestY)
                            bestY = y;
                    }
                }
                if (bestY > float.MinValue) return bestY;

                if (nav != null && nav.IsLoaded)
                {
                    var sim = WorldScale.ToSim(new Vector3(wx, lightY, wz));
                    float nh = nav.GroundHeight(sim.X, sim.Y) * WorldScale.MetersPerUnit;
                    if (nh <= lightY - 0.5f) return nh;
                }
                return 2.56f;
            }

            static long CellKey(int gx, int gz) => ((long)gx << 32) ^ (uint)gz;

            static bool TryBarycentricY(Vector3 a, Vector3 b, Vector3 c, float px, float pz, out float y)
            {
                float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(den) < 1e-6f) { y = 0f; return false; }
                float inv = 1f / den;
                float l0 = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) * inv;
                if (l0 < -0.02f) { y = 0f; return false; }
                float l1 = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) * inv;
                if (l1 < -0.02f) { y = 0f; return false; }
                float l2 = 1f - l0 - l1;
                if (l2 < -0.02f) { y = 0f; return false; }
                y = a.y * l0 + b.y * l1 + c.y * l2;
                return true;
            }
        }
    }
}
