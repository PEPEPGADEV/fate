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
    /// 2. Enables realtime emission on fuyuki_lantern_glow.mat, lit_124.mat, and light_pole_000.mat
    ///    (via a generated diffuser-lens emission mask) and registers them in MapSky.glowEntries.
    /// 3. Removes legacy floating StreetLampHeadGlow cubes and aligns StreetLamps/@OmniLight3D* point
    ///    lights directly under each o_light_pole_* diffuser lens; adds the cloned SW utility pole light.
    /// 4. Calibrates street/canal/bridge/district lights to URP ground lux >= 0.75 and prunes overlapping
    ///    micro-porch lights to stay safely under URP Forward+'s 256-light cap (<= 248 active MapNightLights).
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
        public const string StreetLampPoleMatPath = "Assets/Art/Maps/Fuyuki/Materials/light_pole_000.mat";
        public const string StreetLampPoleTexPath = "Assets/Art/Maps/Fuyuki/Textures/tex_000.png";
        public const string StreetLampPoleEmissionPath = "Assets/Art/Maps/Fuyuki/Textures/light_pole_000_emission.png";
        public const string LegacyStreetLampGlowMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiStreetLampGlow.asset";

        const int MaxActiveNightLights = 248;
        const float MicroPruneRadiusXZ = 7.5f;
        const float TargetGroundLux = 0.75f;
        const float StreetLampLightDropBelowDiffuser = 0.05f;
        const float StreetLampPoleMatchMaxDistXZ = 2.5f;
        const float UtilityPoleSpotOuterAngle = 100f;
        const float UtilityPoleSpotInnerAngle = 30f;

        static readonly Color WarmNightLanternEmission = new Color(2.4f, 1.85f, 1.05f, 1f);
        static readonly Color WarmNorthCanalEmission = new Color(2.6f, 2.1f, 1.3f, 1f);
        static readonly Color WarmNightStreetLampEmission = new Color(2.6f, 2.05f, 1.25f, 1f);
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
            int alignedStreetLamps = AlignStreetLampLightsAndRemoveGlowBoxes();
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
            RefreshActiveFuyukiSky();
            Debug.Log(
                $"FuyukiWorldPolishBuilder: disabledClutter={disabledClutter}, fixedDecals={fixedDecals}, alignedStreetLamps={alignedStreetLamps}, " +
                $"calibratedLights={calibrated}, prunedMicroLights={pruned}, activeNightLights={finalActive}/{MaxActiveNightLights}.");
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
            var poleMat = AssetDatabase.LoadAssetAtPath<Material>(StreetLampPoleMatPath);
            if (glowMat == null)
            {
                Debug.LogWarning($"FuyukiWorldPolishBuilder: missing {LanternGlowMatPath}.");
                return;
            }

            EnableEmissiveMat(glowMat, WarmNightLanternEmission);
            if (canalGlowMat != null)
                EnableEmissiveMat(canalGlowMat, WarmNorthCanalEmission);

            if (poleMat != null)
            {
                var poleEmissionMask = EnsureStreetLampEmissionMask();
                if (poleEmissionMask != null)
                    poleMat.SetTexture("_EmissionMap", poleEmissionMask);
                EnableEmissiveMat(poleMat, WarmNightStreetLampEmission);
            }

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
                    if (poleMat != null)
                        UpsertGlowEntry(arr, poleMat, WarmNightStreetLampEmission);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(sky);
                    PrefabUtility.SaveAsPrefabAsset(mapRoot, MapPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(mapRoot);
            }
            FuyukiVendingMachinesBuilder.ConfigureSkyGlow();
        }

        static Texture2D EnsureStreetLampEmissionMask()
        {
            if (!File.Exists(StreetLampPoleTexPath))
            {
                Debug.LogWarning($"FuyukiWorldPolishBuilder: missing {StreetLampPoleTexPath} for streetlamp emission mask.");
                return AssetDatabase.LoadAssetAtPath<Texture2D>(StreetLampPoleEmissionPath);
            }

            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var mask = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                if (!src.LoadImage(File.ReadAllBytes(StreetLampPoleTexPath)))
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(StreetLampPoleEmissionPath);

                int w = src.width;
                int h = src.height;
                mask.Reinitialize(w, h, TextureFormat.RGB24, false);
                var srcPixels = src.GetPixels32();
                var dstPixels = new Color32[srcPixels.Length];
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h;
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w;
                        byte m = 0;
                        if (u >= 0.68f && v >= 0.55f)
                        {
                            Color32 c = srcPixels[row + x];
                            float lum = (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) / 255f;
                            float t = Mathf.Clamp01((lum - 0.55f) / 0.30f);
                            t = t * t * (3f - 2f * t);
                            m = (byte)Mathf.RoundToInt(t * 255f);
                        }
                        dstPixels[row + x] = new Color32(m, m, m, 255);
                    }
                }
                mask.SetPixels32(dstPixels);
                mask.Apply(false, false);

                byte[] png = mask.EncodeToPNG();
                bool writeFile = !File.Exists(StreetLampPoleEmissionPath);
                if (!writeFile)
                {
                    byte[] existing = File.ReadAllBytes(StreetLampPoleEmissionPath);
                    writeFile = existing.Length != png.Length;
                    for (int i = 0; !writeFile && i < png.Length; i++)
                        if (existing[i] != png[i]) writeFile = true;
                }
                if (writeFile)
                {
                    File.WriteAllBytes(StreetLampPoleEmissionPath, png);
                    AssetDatabase.ImportAsset(StreetLampPoleEmissionPath, ImportAssetOptions.ForceUpdate);
                }

                if (AssetImporter.GetAtPath(StreetLampPoleEmissionPath) is TextureImporter ti)
                {
                    bool dirty = false;
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                    if (ti.alphaSource != TextureImporterAlphaSource.None) { ti.alphaSource = TextureImporterAlphaSource.None; dirty = true; }
                    if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                    if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
                    if (dirty) ti.SaveAndReimport();
                }

                return AssetDatabase.LoadAssetAtPath<Texture2D>(StreetLampPoleEmissionPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(src);
                UnityEngine.Object.DestroyImmediate(mask);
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

        struct StreetLampPoleTarget
        {
            public string Name;
            public Vector3 BoundsCenter;
            public Vector3 LightTargetPos;
        }

        static List<StreetLampPoleTarget> CollectStreetLampPoleTargets()
        {
            var targets = new List<StreetLampPoleTarget>(32);
            if (!File.Exists(ArenaBasePrefabPath) || !File.Exists(StreetLampPoleTexPath))
                return targets;

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var arenaRoot = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(StreetLampPoleTexPath)))
                    return targets;

                foreach (var mf in arenaRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.gameObject.activeInHierarchy) continue;
                    if (!mf.gameObject.name.StartsWith("o_light_pole_", StringComparison.Ordinal)) continue;
                    var mesh = mf.sharedMesh;
                    if (mesh == null || !mesh.isReadable) continue;

                    var verts = mesh.vertices;
                    var uvs = mesh.uv;
                    var tris = mesh.triangles;
                    if (uvs == null || uvs.Length != verts.Length) continue;

                    Matrix4x4 xf = mf.transform.localToWorldMatrix;
                    Vector3 lensSum = Vector3.zero;
                    float lensArea = 0f;
                    float lensMinY = float.MaxValue;
                    Vector3 bMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                    Vector3 bMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 w = xf.MultiplyPoint3x4(verts[i]);
                        bMin = Vector3.Min(bMin, w);
                        bMax = Vector3.Max(bMax, w);
                    }

                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                        Vector2 uv = (uvs[i0] + uvs[i1] + uvs[i2]) / 3f;
                        if (uv.x < 0.68f || uv.y < 0.55f) continue;

                        Color col = tex.GetPixelBilinear(uv.x, uv.y);
                        float lum = col.r * 0.299f + col.g * 0.587f + col.b * 0.114f;
                        if (lum <= 0.55f) continue;

                        Vector3 a = xf.MultiplyPoint3x4(verts[i0]);
                        Vector3 b = xf.MultiplyPoint3x4(verts[i1]);
                        Vector3 c = xf.MultiplyPoint3x4(verts[i2]);
                        float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                        if (area <= 1e-7f) continue;

                        lensSum += ((a + b + c) / 3f) * area;
                        lensArea += area;
                        lensMinY = Mathf.Min(lensMinY, Mathf.Min(a.y, Mathf.Min(b.y, c.y)));
                    }

                    if (lensArea <= 1e-6f) continue;
                    Vector3 lensCenter = lensSum / lensArea;
                    targets.Add(new StreetLampPoleTarget
                    {
                        Name = mf.gameObject.name,
                        BoundsCenter = (bMin + bMax) * 0.5f,
                        LightTargetPos = new Vector3(lensCenter.x, lensMinY - StreetLampLightDropBelowDiffuser, lensCenter.z),
                    });
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(arenaRoot);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            return targets;
        }

        static int AlignStreetLampLightsAndRemoveGlowBoxes()
        {
            var poles = CollectStreetLampPoleTargets();
            int aligned = 0;
            var root = PrefabUtility.LoadPrefabContents(StreetLampsPrefabPath);
            try
            {
                bool changed = false;
                var old = root.transform.Find("StreetLampHeadGlow");
                if (old != null)
                {
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                    changed = true;
                }

                var lights = new List<Transform>(32);
                for (int i = 0; i < root.transform.childCount; i++)
                {
                    var child = root.transform.GetChild(i);
                    if (child.name.StartsWith("@OmniLight3D", StringComparison.Ordinal))
                        lights.Add(child);
                }

                // Greedy closest-pair 1-to-1 matching by XZ distance so each road lamp light snaps to its own pole.
                var pairs = new List<(int lightIdx, int poleIdx, float distSq)>(lights.Count * 2);
                float maxDistSq = StreetLampPoleMatchMaxDistXZ * StreetLampPoleMatchMaxDistXZ;
                for (int li = 0; li < lights.Count; li++)
                {
                    Vector3 lp = lights[li].position;
                    for (int pi = 0; pi < poles.Count; pi++)
                    {
                        float dx = lp.x - poles[pi].BoundsCenter.x;
                        float dz = lp.z - poles[pi].BoundsCenter.z;
                        float d2 = dx * dx + dz * dz;
                        if (d2 <= maxDistSq)
                            pairs.Add((li, pi, d2));
                    }
                }
                pairs.Sort((a, b) => a.distSq.CompareTo(b.distSq));

                var lightUsed = new bool[lights.Count];
                var poleUsed = new bool[poles.Count];
                for (int i = 0; i < pairs.Count; i++)
                {
                    var (li, pi, _) = pairs[i];
                    if (lightUsed[li] || poleUsed[pi]) continue;
                    lightUsed[li] = true;
                    poleUsed[pi] = true;

                    var tf = lights[li];
                    Vector3 targetPos = poles[pi].LightTargetPos;
                    if ((tf.position - targetPos).sqrMagnitude > 1e-6f)
                    {
                        tf.position = targetPos;
                        EditorUtility.SetDirty(tf);
                        changed = true;
                    }
                    aligned++;
                }

                if (aligned != lights.Count || aligned != poles.Count)
                    Debug.LogWarning($"FuyukiWorldPolishBuilder: streetlamp alignment mismatch (aligned={aligned}, lights={lights.Count}, poles={poles.Count}).");

                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, StreetLampsPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            if (File.Exists(LegacyStreetLampGlowMeshesPath))
                AssetDatabase.DeleteAsset(LegacyStreetLampGlowMeshesPath);

            return aligned;
        }

        static void RefreshActiveFuyukiSky()
        {
            var sky = UnityEngine.Object.FindFirstObjectByType<MapSky>();
            if (sky == null) return;
            sky.CollectReferences();
            if (sky.Presets != null && sky.Presets.Length > 0)
                sky.ApplyImmediate(sky.Presets[0]);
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

        /// <summary>Re-runs night light calibration &amp; budgeting on layer prefabs without touching geometry.</summary>
        public static void RecalibrateNightLightsOnly()
        {
            var (calibrated, pruned, finalActive) = CalibrateAndBudgetNightLights();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            RefreshActiveFuyukiSky();
            Debug.Log(
                $"FuyukiWorldPolishBuilder.RecalibrateNightLightsOnly: calibrated={calibrated}, pruned={pruned}, active={finalActive}/{MaxActiveNightLights}.");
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

            bool isUtilityPoleLamp = (prefabPath == CityDressPrefabPath && relPath.IndexOf('/') < 0 && light.range >= 4.5f)
                || (prefabPath == StreetLampsPrefabPath && relPath.StartsWith("SWClonedPoleLights/", StringComparison.Ordinal));

            float targetRange = Mathf.Max(light.range, minRange);
            float d2 = h * h;
            float factor = d2 / (targetRange * targetRange);
            float smooth = Mathf.Clamp01(1f - factor * factor);
            float atten = Mathf.Max(0.15f, smooth * smooth);
            float neededIntensity = TargetGroundLux * (d2 + 0.01f) / atten;
            float targetMaxI = Mathf.Max(nl.MaxIntensity, Mathf.Max(minIntensity, neededIntensity));

            bool changed = false;
            if (isUtilityPoleLamp)
            {
                // Utility pole lamps hang 12–43 cm from the concrete shaft and adjacent house roofs:
                // aim a downward Spot cone onto the road/sidewalk so omnidirectional falloff doesn't overexpose the pole.
                if (light.type != LightType.Spot)
                {
                    light.type = LightType.Spot;
                    EditorUtility.SetDirty(light);
                    changed = true;
                }
                if (Mathf.Abs(light.spotAngle - UtilityPoleSpotOuterAngle) > 0.01f)
                {
                    light.spotAngle = UtilityPoleSpotOuterAngle;
                    EditorUtility.SetDirty(light);
                    changed = true;
                }
                if (Mathf.Abs(light.innerSpotAngle - UtilityPoleSpotInnerAngle) > 0.01f)
                {
                    light.innerSpotAngle = UtilityPoleSpotInnerAngle;
                    EditorUtility.SetDirty(light);
                    changed = true;
                }
                var downRot = Quaternion.Euler(90f, 0f, 0f);
                if (Quaternion.Angle(nl.transform.rotation, downRot) > 0.1f)
                {
                    nl.transform.rotation = downRot;
                    EditorUtility.SetDirty(nl.transform);
                    changed = true;
                }
            }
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
