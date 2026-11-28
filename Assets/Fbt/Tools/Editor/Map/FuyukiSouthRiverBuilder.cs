using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Rebuilds the Southern Mion River corridor & embankments (Z in [-25, 18], X in [-24, 36]):
    /// 1. Widens the river channel from a 4m ditch to a 13m urban canal matching the North Canal
    ///    and connecting seamlessly into outskirts_water without any southern dam wall.
    /// 2. Shapes 0.00m walkable riverbed, 1.28m lower stone quays, and 2.56m upper promenades
    ///    along exact 0.32m Relief grid lines, and depresses outskirts_ground under the south outflow.
    /// 3. Relocates the 6 riverside FuyukiTowers outward onto the flat 2.56m paved urban promenades.
    /// 4. Builds engineered stone canal walls with circular storm-drain outfalls, monumental sloped
    ///    stair wing-walls & steel handrails, stone-and-bronze river railings, riverside night lamps,
    ///    and a floating maritime buoy boom line marking the Z = -16.0m southern Arena boundary.
    /// </summary>
    public static partial class FuyukiSouthRiverBuilder
    {
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string RiverPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/River.prefab";
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string OutskirtsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";

        public const string ArenaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset";
        public const string OutskirtsMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/OutskirtsPort_meshes.asset";
        public const string SouthRiverMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiSouthRiver_meshes.asset";

        const string CanalWallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_103.mat";
        const string CanalCopeMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_112.mat";
        const string StoneWallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string StoneCopeMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string DrainCollarMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_116.mat";
        const string DrainDarkMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_117.mat";
        const string RailPostMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_109.mat";
        const string RailCapMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_124.mat";
        const string RailBarMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_123.mat";
        const string HandrailMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_110.mat";
        const string WaterMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_river_024.mat";
        const string BuoyRedMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_buoy_red.mat";
        const string BuoyWhiteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_buoy_white.mat";
        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";

        const float BedY = 0.00f;
        const float WaterY = 0.16f;
        const float QuayY = 1.28f;
        const float PromY = 2.56f;

        static readonly string[] LegacyRiverPropsToDisable =
        {
            "m_water_ti10_000_19_0_-1",
            "m_lilypad_ti10_01_86_0_-1",
            "m_lilyflowers_ti10_01_123_0_-1",
            "m_vapor_white_001_29_0_-1",
            "m_vapor_white_001_29_-1_0",
            "m_grass_clump_tintable_02_51_0_-1",
            "m_campfire_rocks001_70_0_-1",
            "m_campfire_rocks001_70_0_0",
        };

        static readonly Rect[] RiverFoliageTrimBoxes =
        {
            Rect.MinMaxRect(-19.50f, -35.00f, 30.50f, 18.20f),
        };

        [MenuItem("Fbt/Map/Rebuild South Mion River")]
        public static void RebuildAll()
        {
            var canalWallMat = AssetDatabase.LoadAssetAtPath<Material>(CanalWallMatPath);
            var canalCopeMat = AssetDatabase.LoadAssetAtPath<Material>(CanalCopeMatPath);
            var stoneWallMat = AssetDatabase.LoadAssetAtPath<Material>(StoneWallMatPath);
            var stoneCopeMat = AssetDatabase.LoadAssetAtPath<Material>(StoneCopeMatPath);
            var drainCollarMat = AssetDatabase.LoadAssetAtPath<Material>(DrainCollarMatPath);
            var drainDarkMat = AssetDatabase.LoadAssetAtPath<Material>(DrainDarkMatPath);
            var railPostMat = AssetDatabase.LoadAssetAtPath<Material>(RailPostMatPath);
            var railCapMat = AssetDatabase.LoadAssetAtPath<Material>(RailCapMatPath);
            var railBarMat = AssetDatabase.LoadAssetAtPath<Material>(RailBarMatPath);
            var handrailMat = AssetDatabase.LoadAssetAtPath<Material>(HandrailMatPath);
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>(WaterMatPath);
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            var buoyRedMat = EnsureMaterial(BuoyRedMatPath, new Color(0.86f, 0.24f, 0.14f), 0.05f, 0.55f);
            var buoyWhiteMat = EnsureMaterial(BuoyWhiteMatPath, new Color(0.95f, 0.95f, 0.93f), 0.05f, 0.55f);

            if (canalWallMat == null || stoneWallMat == null || waterMat == null)
            {
                Debug.LogError("FuyukiSouthRiverBuilder: missing required river/stone materials.");
                return;
            }

            // 1. Patch missing SE/South-River 0.32m relief holes & run unified stairs + height shaping pass
            EnsureReliefHolesPatched();
            FuyukiStairsBuilder.RebuildAll();

            // 2. Build canal walls, storm drains, wing-walls, railings, handrails, water, lanterns & buoys
            var canalWallGen = new MeshGen();
            var canalCopeGen = new MeshGen();
            var upperWallGen = new MeshGen();
            var upperCopeGen = new MeshGen();
            var drainCollarGen = new MeshGen();
            var drainDarkGen = new MeshGen();
            var railPostGen = new MeshGen();
            var railCapGen = new MeshGen();
            var railBarGen = new MeshGen();
            var handrailGen = new MeshGen();
            var buoyRedGen = new MeshGen();
            var buoyWhiteGen = new MeshGen();
            var lanternFrameGen = new MeshGen();
            var lanternGlowGen = new MeshGen();

            BuildCanalAndUpperWalls(canalWallGen, canalCopeGen, upperWallGen, upperCopeGen, drainCollarGen, drainDarkGen, handrailGen);
            BuildPromenadeRailings(railPostGen, railCapGen, railBarGen);
            BuildSouthBuoyBoom(buoyRedGen, buoyWhiteGen, railBarGen);

            var lampPositions = new[]
            {
                new Vector3(-4.88f, PromY, -13.20f),
                new Vector3(-4.88f, PromY,   2.40f),
                new Vector3(-4.88f, PromY,  14.20f),
                new Vector3(17.84f, PromY, -13.20f),
                new Vector3(17.84f, PromY,   2.40f),
                new Vector3(17.84f, PromY,  14.20f),
            };
            foreach (var lp in lampPositions)
                BuildLanternPost(lanternFrameGen, lanternGlowGen, lp);

            // 3. Idempotently shape OutskirtsPort meshes so the south river flows open without a dam wall
            var (outGroundMesh, outFieldsMesh, southWaterSeamlessZ) = BuildShapedOutskirtsMeshes();
            var waterMesh = BuildSouthCanalWaterMesh("south_canal_water", southWaterSeamlessZ);

            var allMeshes = new List<Mesh>
            {
                canalWallGen.ToMesh("sr_canal_walls"),
                canalCopeGen.ToMesh("sr_canal_coping"),
                upperWallGen.ToMesh("sr_upper_walls"),
                upperCopeGen.ToMesh("sr_upper_coping"),
                drainCollarGen.ToMesh("sr_drain_collars"),
                drainDarkGen.ToMesh("sr_drain_bores"),
                railPostGen.ToMesh("sr_rail_posts"),
                railCapGen.ToMesh("sr_rail_caps"),
                railBarGen.ToMesh("sr_rail_bars"),
                handrailGen.ToMesh("sr_stair_handrails"),
                buoyRedGen.ToMesh("sr_buoys_red"),
                buoyWhiteGen.ToMesh("sr_buoys_white"),
                lanternFrameGen.ToMesh("sr_lantern_frames"),
                lanternGlowGen.ToMesh("sr_lantern_glow"),
                waterMesh,
            };
            if (outGroundMesh != null) allMeshes.Add(outGroundMesh);
            if (outFieldsMesh != null) allMeshes.Add(outFieldsMesh);

            // 4. Idempotently trim old narrow water & river-basin weeds in ArenaBase.prefab
            var trimmedArena = BuildTrimmedArenaMeshes(allMeshes);

            SaveMeshLibrary(SouthRiverMeshesPath, allMeshes.ToArray());

            // 5. Wire prefabs: River, OutskirtsPort, ArenaBase, CityDress, Trees, StreetLamps
            WireRiverPrefab(
                allMeshes[0], allMeshes[1], allMeshes[2], allMeshes[3],
                allMeshes[4], allMeshes[5], allMeshes[6], allMeshes[7],
                allMeshes[8], allMeshes[9], allMeshes[10], allMeshes[11],
                allMeshes[12], allMeshes[13],
                canalWallMat, canalCopeMat, stoneWallMat, stoneCopeMat,
                drainCollarMat, drainDarkMat, railPostMat, railCapMat, railBarMat,
                handrailMat, buoyRedMat, buoyWhiteMat, ironMat ?? railBarMat, glowMat);

            WireOutskirtsPrefab(outGroundMesh, outFieldsMesh);
            WireArenaBasePrefab(trimmedArena, waterMesh, waterMat);
            RelocateRiversideTowers();
            UpdateRiversideTrees();
            UpdateRiversideLights(lampPositions);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiSouthRiverBuilder: rebuilt widened South Mion River canal, embankments, buildings, and buoys.");
        }

        public static void EnsureReliefHolesPatched()
        {
            var box = Rect.MinMaxRect(-24.0f, -22.4f, 34.0f, 18.5f);
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var goName in new[] { "relief_3", "relief_4", "relief_5", "relief_13", "relief_14" })
                {
                    Mesh mesh = null;
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.gameObject.name == goName) { mesh = mf.sharedMesh; break; }
                    }
                    if (mesh != null) PatchChunkGridHoles(mesh, box);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        public static void ApplyReliefHeightShaping(float wx, float wz, ref float y)
        {
            if (wx < -24.5f || wx > 35.5f || wz < -22.5f || wz > 17.8f)
                return;

            if (TryEvaluateRiverCorridorY(wx, wz, out float shaped))
                y = shaped;
        }

        public static void PostCarveClamp(float wx, float wz, ref float y)
        {
            if (wx < -24.5f || wx > 35.5f || wz < -22.5f || wz > 17.8f)
                return;

            // Preserve carved stair treads strictly inside the 8 South River stair footprints
            bool inZSouth = wz >= -7.46f && wz <= -3.90f;
            bool inZNorth = wz >= 8.86f && wz <= 12.42f;
            if (inZSouth || inZNorth)
            {
                bool inWestUpper = wx >= -7.48f && wx <= -4.52f;
                bool inWestWater = wx >= -2.68f && wx <= -0.04f;
                bool inEastWater = wx >= 13.00f && wx <= 15.64f;
                bool inEastUpper = wx >= 17.48f && wx <= 20.44f;
                if (inWestUpper || inWestWater || inEastWater || inEastUpper)
                    return;
            }

            if (TryEvaluateRiverCorridorY(wx, wz, out float clamped))
                y = clamped;
        }

        static bool TryEvaluateRiverCorridorY(float wx, float wz, out float targetY)
        {
            // Both canal walls flare symmetrically into the Red Arch Bridge abutments from Z=14.40 to Z=17.76
            float tBridge = Mathf.Clamp01((wz - 14.40f) / 3.36f);
            float westCanalX = wz <= 14.40f ? -0.08f : Mathf.Lerp(-0.08f, -1.68f, tBridge);
            float eastCanalX = wz <= 14.40f ? 13.04f : Mathf.Lerp(13.04f, 19.12f, tBridge);

            // 1. Wide walkable riverbed (0.00m)
            if (wx >= westCanalX + 0.12f && wx <= eastCanalX - 0.12f)
            {
                targetY = BedY;
                return true;
            }

            // 2. Lower 1.28m stone quays (West: [-4.40..westCanalX-0.12], East: [eastCanalX+0.12..17.36])
            if (wz <= 16.50f)
            {
                if ((wx >= -4.44f && wx <= westCanalX - 0.12f) || (wx >= eastCanalX + 0.12f && wx <= 17.40f))
                {
                    targetY = QuayY;
                    return true;
                }
            }

            // 3. Upper 2.56m city promenades & building blocks (eliminating sunken pits & grass slopes)
            if (wz >= -16.40f && wz <= 16.50f)
            {
                if ((wx >= -23.80f && wx <= -4.68f) || (wx >= 17.64f && wx <= 34.20f))
                {
                    targetY = PromY;
                    return true;
                }
            }
            else if (wz < -16.40f)
            {
                // Smooth outer southern banks matching OutskirtsPort (Y=2.05..2.56m)
                if ((wx >= -18.0f && wx <= -4.68f) || (wx >= 17.64f && wx <= 28.0f))
                {
                    targetY = 2.20f;
                    return true;
                }
            }

            targetY = 0f;
            return false;
        }

        static void RelocateRiversideTowers()
        {
            var moves = new (string name, Vector3 localOffset)[]
            {
                ("o_jp_mansion_29", new Vector3(-9.90f,  1.28f, -17.30f)),
                ("o_jp_zakkyo_32",  new Vector3(-8.80f,  1.28f,  -7.80f)),
                ("o_jp_zakkyo_31",  new Vector3(-16.10f, 1.28f,  -1.80f)),
                ("o_jp_mansion_30", new Vector3( 8.55f,  1.28f,  -6.95f)),
                ("o_jp_zakkyo_33",  new Vector3( 6.60f,  1.28f,  -0.80f)),
                ("o_jp_zakkyo_34",  new Vector3( 5.05f,  1.28f,  -0.80f)),
            };

            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                var towers = root.transform.Find("FuyukiTowers");
                if (towers != null)
                {
                    foreach (var (nm, off) in moves)
                    {
                        var t = towers.Find(nm);
                        if (t != null) t.localPosition = off;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, CityDressPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateRiversideTrees()
        {
            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var all = root.GetComponentsInChildren<FuyukiTreeInstance>(true);
                int slot = 0;
                Vector3[] promenadeSpots =
                {
                    new Vector3(-6.20f, 2.52f, -1.20f),
                    new Vector3(-6.20f, 2.52f,  1.80f),
                    new Vector3(-6.20f, 2.52f, 14.50f),
                    new Vector3(19.10f, 2.52f, -1.60f),
                    new Vector3(19.10f, 2.52f,  1.20f),
                    new Vector3(19.10f, 2.52f, 14.50f),
                };

                foreach (var tr in all)
                {
                    Vector3 p = tr.transform.localPosition;
                    if (p.z >= -16.0f && p.z <= 16.0f && p.x >= -5.2f && p.x <= 18.2f)
                    {
                        if (slot < promenadeSpots.Length)
                        {
                            tr.gameObject.SetActive(true);
                            tr.transform.localPosition = promenadeSpots[slot++];
                        }
                        else
                        {
                            tr.gameObject.SetActive(false);
                        }
                    }
                    else if (p.z >= 9.0f && p.z <= 14.0f && p.x >= 22.0f && p.x <= 24.5f && p.y < 2.0f)
                    {
                        tr.transform.localPosition = new Vector3(p.x, 2.52f, p.z);
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateRiversideLights(Vector3[] positions)
        {
            var root = PrefabUtility.LoadPrefabContents(StreetLampsPrefabPath);
            try
            {
                var old = root.transform.Find("SouthRiverLights");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("SouthRiverLights");
                group.transform.SetParent(root.transform, false);
                for (int i = 0; i < positions.Length; i++)
                {
                    var go = new GameObject($"SouthRiverLamp_{i:00}");
                    go.transform.SetParent(group.transform, false);
                    go.transform.localPosition = positions[i] + Vector3.up * 2.65f;
                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1.0f, 0.76f, 0.44f, 1f);
                    light.range = 9.0f;
                    light.intensity = 0f;
                    light.enabled = false;
                    light.shadows = LightShadows.None;
                    var nl = go.AddComponent<MapNightLight>();
                    nl.MaxIntensity = 5.0f;
                }
                PrefabUtility.SaveAsPrefabAsset(root, StreetLampsPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static bool PatchChunkGridHoles(Mesh mesh, Rect patchXZ)
        {
            var verts = new List<Vector3>(mesh.vertices);
            var tris = new List<int>(mesh.GetTriangles(0));
            if (verts.Count == 0) return false;
            float xMin = float.MaxValue, xMax = float.MinValue, zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var v in verts) { if (v.x < xMin) xMin = v.x; if (v.x > xMax) xMax = v.x; if (v.z < zMin) zMin = v.z; if (v.z > zMax) zMax = v.z; }
            xMin = Mathf.Round(xMin * 100f) * 0.01f; zMin = Mathf.Round(zMin * 100f) * 0.01f;
            const float Step = 0.32f;
            int nx = Mathf.RoundToInt((xMax - xMin) / Step) + 1, nz = Mathf.RoundToInt((zMax - zMin) / Step) + 1;
            var gridIdx = new int[nx * nz]; Array.Fill(gridIdx, -1);
            for (int i = 0; i < verts.Count; i++)
                gridIdx[Mathf.Clamp(Mathf.RoundToInt((verts[i].z - zMin) / Step), 0, nz - 1) * nx + Mathf.Clamp(Mathf.RoundToInt((verts[i].x - xMin) / Step), 0, nx - 1)] = i;
            var present = new HashSet<int>();
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                present.Add(Mathf.Clamp(Mathf.RoundToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - zMin) / Step), 0, nz - 2) * nx
                          + Mathf.Clamp(Mathf.RoundToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - xMin) / Step), 0, nx - 2));
            }
            int GetOrCreate(int ci, int ri)
            {
                int key = ri * nx + ci;
                if (gridIdx[key] >= 0) return gridIdx[key];
                int idx = verts.Count;
                verts.Add(new Vector3(xMin + ci * Step, BedY, zMin + ri * Step));
                gridIdx[key] = idx;
                return idx;
            }
            int added = 0;
            for (int ri = 0; ri < nz - 1; ri++)
            {
                float cz = zMin + (ri + 0.5f) * Step;
                if (cz < patchXZ.yMin || cz > patchXZ.yMax) continue;
                for (int ci = 0; ci < nx - 1; ci++)
                {
                    float cx = xMin + (ci + 0.5f) * Step;
                    if (cx < patchXZ.xMin || cx > patchXZ.xMax || present.Contains(ri * nx + ci)) continue;
                    int v00 = GetOrCreate(ci, ri), v10 = GetOrCreate(ci + 1, ri), v01 = GetOrCreate(ci, ri + 1), v11 = GetOrCreate(ci + 1, ri + 1);
                    tris.Add(v00); tris.Add(v01); tris.Add(v11); tris.Add(v00); tris.Add(v11); tris.Add(v10);
                    added++;
                }
            }
            if (added == 0) return false;
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return true;
        }
    }
}
