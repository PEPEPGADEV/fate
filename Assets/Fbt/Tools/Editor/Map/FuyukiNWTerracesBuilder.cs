using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Rebuilds the NW Miyama residential hillside terraces (X in [-69, -29], Z in [44, 73]):
    /// 1. Patches missing 0.32m grid holes in relief_27, relief_28, and relief_38.
    /// 2. Reshapes the 2.56m / 3.84m / 5.12m terrace elevations cleanly behind retaining walls
    ///    (including leveling the eastern 5.12m urban overlook north of steps_0 C04 without widening the stairs).
    /// 3. Strips broken procedural walls_0 / kerbs_1 / relief_45 segments and misaligned steps_0 C01
    ///    idempotently from Relief_meshes.asset originals, replacing C01 with Stair_11_NWMidTerrace.
    /// 4. Trims floating/clipping Dota foliage, rocks, and dead logs in ArenaBase.prefab, fixes clipping trees,
    ///    and builds crisp stone retaining walls, copings, an eastern stone-and-iron overlook balustrade,
    ///    a cedar-and-stone bench, and a wrought-iron night lantern.
    /// </summary>
    public static partial class FuyukiNWTerracesBuilder
    {
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string ReliefMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/Relief_meshes.asset";
        public const string ArenaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset";
        public const string NWMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiNWTerraces_meshes.asset";

        const string WallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string StepsMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_077.mat";
        const string NosingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_080.mat";
        const string GroundMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_ground_076.mat";
        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string GothicStoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string ParkWoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";

        static readonly Rect StairC01TrimXZ = Rect.MinMaxRect(-41.60f, 45.00f, -37.50f, 49.80f);
        static readonly Rect WallsNWTrimXZ = Rect.MinMaxRect(-50.00f, 44.50f, -29.50f, 67.00f);
        static readonly Rect RyuudouReliefTrimXZ = Rect.MinMaxRect(-83.80f, 19.80f, -62.50f, 46.20f);
        static readonly Rect NWEmiyaStairTrimXZ = Rect.MinMaxRect(-75.20f, 42.50f, -71.50f, 49.20f);
        static readonly Rect NWEmiyaWallsTrimXZ = Rect.MinMaxRect(-80.50f, 45.50f, -71.90f, 55.00f);

        static readonly Rect[] ArenaFoliageTrimBoxes =
        {
            Rect.MinMaxRect(-36.40f, 62.70f, -29.60f, 66.40f), // East 5.12m overlook terrace & cliff
            Rect.MinMaxRect(-54.80f, 57.20f, -45.50f, 59.80f), // West 5.12m wall, ivy & restored pocket
            Rect.MinMaxRect(-42.40f, 49.40f, -38.60f, 58.40f), // Mid 3.84m chamfer wall & old flying slope
            Rect.MinMaxRect(-42.80f, 44.80f, -37.40f, 50.60f), // New Stair_11_NWMidTerrace & landings
            Rect.MinMaxRect(-72.40f, 47.45f, -58.30f, 48.45f), // SW 5.12m south cliff wall seam
            Rect.MinMaxRect(-62.10f, 48.20f, -58.30f, 51.90f), // SW 5.12m diagonal stair cheek wall seam
        };

        static readonly Rect MansionLogTrimBox = Rect.MinMaxRect(-70.00f, 48.00f, -40.00f, 73.00f);

        static readonly string[] ArenaPropsToTrim =
        {
            "m_bush_ti10_01_28_-1_1",
            "m_bush_ti10_01_68_-1_1",
            "m_bush_ti10_01_68_-2_1",
            "m_bush_ti10_01_fade_124_-1_1",
            "m_bush_ti10_01_fade_125_-1_1",
            "m_bush_ti10_01_fade_125_-2_1",
            "m_journey_ivy001_85_-1_1",
            "m_journey_ivy001_85_-2_1",
            "m_campfire_rocks001_69_-1_1",
            "m_campfire_rocks001_69_-2_1",
            "m_log002_87_-1_1",
            "m_log002_87_-2_1",
            "m_petals_plumblossom_00_3_-1_1",
            "m_petals_plumblossom_00_3_-2_1",
            "m_flowers_00_79_-1_1",
            "m_flowers_00_79_-2_1",
            "m_tree_oak_leaves_05_114_-1_1",
            "m_tree_oak_leaves_05_114_-2_1",
        };

        [MenuItem("Fbt/Map/Rebuild NW Miyama Terraces")]
        public static void RebuildAll()
        {
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath);
            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>(GothicStoneMatPath);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            var woodMat = AssetDatabase.LoadAssetAtPath<Material>(ParkWoodMatPath);
            var stepsMat = AssetDatabase.LoadAssetAtPath<Material>(StepsMatPath);
            var nosingMat = AssetDatabase.LoadAssetAtPath<Material>(NosingMatPath);
            var groundMat = AssetDatabase.LoadAssetAtPath<Material>(GroundMatPath);

            if (wallMat == null || copingMat == null || ironMat == null || stoneMat == null || glowMat == null || woodMat == null)
            {
                Debug.LogError("FuyukiNWTerracesBuilder: missing base materials.");
                return;
            }

            // 1. Patch missing grid holes & run unified stairs + terrain shaping pass
            EnsureReliefHolesPatched();
            FuyukiStairsBuilder.RebuildAll();

            // 2. Generate NW retaining walls, copings, overlook balustrade, bench & lantern
            var wallGen = new FuyukiMeshGen();
            var copingGen = new FuyukiMeshGen();
            var paraWallGen = new FuyukiMeshGen();
            var ironGen = new FuyukiMeshGen();
            var stoneGen = new FuyukiMeshGen();
            var woodGen = new FuyukiMeshGen();
            var lanternFrameGen = new FuyukiMeshGen();
            var lanternGlowGen = new FuyukiMeshGen();

            BuildRetainingWalls(wallGen, copingGen);
            BuildEastOverlookBalustrade(paraWallGen, copingGen, ironGen);
            FuyukiDistrictUtils.BuildBench(stoneGen, woodGen, new Vector3(-33.07f, 5.12f, 63.74f), yawDeg: 0f);
            var lanternPos = new Vector3(-30.78f, 5.12f, 63.74f);
            FuyukiDistrictUtils.BuildLanternPost(lanternFrameGen, lanternGlowGen, lanternPos, compact: true);

            var allMeshes = new List<Mesh>
            {
                wallGen.ToMesh("nw_retaining_walls"),
                copingGen.ToMesh("nw_retaining_coping"),
                paraWallGen.ToMesh("nw_overlook_plinth"),
                ironGen.ToMesh("nw_overlook_iron"),
                stoneGen.ToMesh("nw_bench_stone"),
                woodGen.ToMesh("nw_bench_wood"),
                lanternFrameGen.ToMesh("nw_lantern_frame"),
                lanternGlowGen.ToMesh("nw_lantern_glow"),
            };

            // 3. Build idempotently trimmed Relief meshes from original Relief_meshes.asset (preserving Ryuudou & Emiya trims)
            var origRelief = LoadOriginalReliefMeshByGoName();
            var trimmedRelief = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            foreach (var (goName, rects) in new[]
            {
                ("steps_0", new[] { StairC01TrimXZ, RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ }),
                ("nosing_0", new[] { StairC01TrimXZ, RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ }),
                ("kerbs_0", new[] { StairC01TrimXZ, RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ }),
                ("walls_0", new[] { WallsNWTrimXZ, RyuudouReliefTrimXZ, NWEmiyaWallsTrimXZ }),
                ("kerbs_1", new[] { WallsNWTrimXZ, RyuudouReliefTrimXZ, NWEmiyaWallsTrimXZ }),
                ("relief_45", new[] { WallsNWTrimXZ, RyuudouReliefTrimXZ }),
            })
            {
                if (!origRelief.TryGetValue(goName, out var src) || src == null) continue;
                var trimmed = FuyukiDistrictUtils.TrimMeshOutsideRects(src, null, goName + "_nw_trimmed", rects, "_nw_trimmed");
                trimmedRelief[goName] = trimmed;
                allMeshes.Add(trimmed);
            }

            // 4. Build idempotently trimmed ArenaBase foliage/rock/log meshes
            var origArena = FuyukiDistrictUtils.LoadAssetMeshLookup(ArenaMeshesPath);
            var trimmedArena = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var arenaCheckRoot = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var propName in ArenaPropsToTrim)
                {
                    var t = arenaCheckRoot.transform.Find(propName);
                    if (t == null || !t.TryGetComponent<MeshFilter>(out var mf)) continue;
                    Mesh src = FuyukiDistrictUtils.FindOriginalMesh(origArena, mf.sharedMesh, ArenaMeshesPath, propName, "_nw_trimmed");
                    if (src == null || !src.isReadable) continue;
                    var boxes = propName == "m_log002_87_-2_1"
                        ? new List<Rect>(ArenaFoliageTrimBoxes) { MansionLogTrimBox }.ToArray()
                        : ArenaFoliageTrimBoxes;
                    var trimmed = FuyukiDistrictUtils.TrimMeshOutsideRects(src, null, propName + "_nw_trimmed", boxes, "_nw_trimmed");
                    trimmedArena[propName] = trimmed;
                    allMeshes.Add(trimmed);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(arenaCheckRoot);
            }

            FuyukiDistrictUtils.SaveMeshLibrary(NWMeshesPath, allMeshes.ToArray());

            // 5. Wire Relief.prefab (trimmed native meshes + NWRetainingWalls)
            WireReliefPrefab(trimmedRelief, allMeshes[0], allMeshes[1], wallMat, copingMat, stepsMat, nosingMat, groundMat);

            // 6. Wire ArenaBase.prefab (trimmed foliage + NWOverlookPlaza props & balustrade)
            WireArenaBasePrefab(trimmedArena, allMeshes[2], allMeshes[3], allMeshes[4], allMeshes[5], allMeshes[6], allMeshes[7],
                wallMat, ironMat, stoneMat, woodMat, glowMat);

            // 7. Fix clipping & sunken trees + add night light
            UpdateNWTrees();
            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath, "NWOverlookLights", "NWOverlookLamp",
                new[] { lanternPos }, 2.60f, new Color(1.0f, 0.74f, 0.40f, 1f), 8.5f, 5.0f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiNWTerracesBuilder: rebuilt NW Miyama terraces, walls, stairs, and overlook.");
        }

        public static void EnsureReliefHolesPatched()
        {
            var patchSpecs = new (string goName, Rect box)[]
            {
                ("relief_27", Rect.MinMaxRect(-69.50f, 46.50f, -67.70f, 49.50f)),
                ("relief_28", Rect.MinMaxRect(-67.80f, 46.50f, -49.00f, 59.30f)),
                ("relief_38", Rect.MinMaxRect(-31.00f, 63.80f, -27.80f, 73.50f)),
            };

            FuyukiDistrictUtils.PatchReliefChunks(ReliefPrefabPath, patchSpecs, fallbackY: 2.56f, averageNeighborY: true, postPass: root =>
            {
                foreach (var goName in new[] { "relief_27", "relief_28" })
                {
                    Mesh mesh = null;
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.gameObject.name == goName) { mesh = mf.sharedMesh; break; }
                    }
                    if (mesh != null)
                        EnsureDiagonalWallTriangulation(mesh);
                }
            });
        }

        static void EnsureDiagonalWallTriangulation(Mesh mesh)
        {
            var verts = mesh.vertices;
            var tris = mesh.GetTriangles(0);
            if (verts.Length == 0 || tris.Length < 6) return;

            const float InvSqrt2 = 0.70710678f;
            bool changed = false;

            for (int t = 0; t + 5 < tris.Length; t += 6)
            {
                Vector3 c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]
                           + verts[tris[t + 3]] + verts[tris[t + 4]] + verts[tris[t + 5]]) * (1f / 6f);
                float s = (-c.x + c.z) * InvSqrt2;
                float d = (c.x + c.z) * InvSqrt2;
                bool inNEBand = s >= 78.2f && s <= 80.3f && d >= 2.6f && d <= 3.6f;
                bool inSWBand = s >= 75.5f && s <= 80.3f && d >= -7.6f && d <= -6.6f;
                if (!inNEBand && !inSWBand) continue;

                // Collect the 4 unique vertex indices of this 0.32m grid quad
                var uniq = new List<int>(4);
                for (int k = 0; k < 6; k++)
                {
                    if (!uniq.Contains(tris[t + k])) uniq.Add(tris[t + k]);
                }
                if (uniq.Count != 4) continue;

                float minX = float.MaxValue, maxX = float.MinValue;
                float minZ = float.MaxValue, maxZ = float.MinValue;
                foreach (var vi in uniq)
                {
                    if (verts[vi].x < minX) minX = verts[vi].x;
                    if (verts[vi].x > maxX) maxX = verts[vi].x;
                    if (verts[vi].z < minZ) minZ = verts[vi].z;
                    if (verts[vi].z > maxZ) maxZ = verts[vi].z;
                }
                if (Mathf.Abs((maxX - minX) - 0.32f) > 0.03f || Mathf.Abs((maxZ - minZ) - 0.32f) > 0.03f)
                    continue;

                int v00 = -1, v10 = -1, v01 = -1, v11 = -1;
                foreach (var vi in uniq)
                {
                    bool hiX = verts[vi].x > (minX + maxX) * 0.5f;
                    bool hiZ = verts[vi].z > (minZ + maxZ) * 0.5f;
                    if (!hiX && !hiZ) v00 = vi;
                    else if (hiX && !hiZ) v10 = vi;
                    else if (!hiX && hiZ) v01 = vi;
                    else v11 = vi;
                }
                if (v00 < 0 || v10 < 0 || v01 < 0 || v11 < 0) continue;

                // Split along v01-v10 (constant X+Z = constant T, parallel to the NW diagonal stair walls)
                if (tris[t] == v00 && tris[t + 1] == v01 && tris[t + 2] == v10
                    && tris[t + 3] == v10 && tris[t + 4] == v01 && tris[t + 5] == v11)
                    continue;

                tris[t] = v00; tris[t + 1] = v01; tris[t + 2] = v10;
                tris[t + 3] = v10; tris[t + 4] = v01; tris[t + 5] = v11;
                changed = true;
            }

            if (changed)
            {
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                EditorUtility.SetDirty(mesh);
            }
        }

        public static void ApplyReliefHeightShaping(float wx, float wz, ref float y)
        {
            if (wx > -27.5f || wx < -82.0f || wz < 44.0f || wz > 73.5f)
                return;
            if (wx < -73.0f && wz < 58.0f)
                return;

            const float InvSqrt2 = 0.70710678f;
            float diagS = (-wx + wz) * InvSqrt2;
            float diagT = (wx + wz) * InvSqrt2;

            // 1. East 5.12m overlook terrace & cliff (Screenshots 7 & 8)
            if (wz >= 63.10f && wz <= 72.42f && wx >= -36.50f && wx <= -28.30f)
            {
                if (wx <= -30.30f) y = 5.12f;
                else if (wx >= -30.02f) y = 2.56f;
            }
            else if (wz > 72.42f && wz <= 73.10f && wx >= -31.75f && wx <= -28.00f)
            {
                y = 1.28f;
            }
            if (wz >= 71.95f && wz <= 72.42f && wx >= -31.75f && wx <= -30.30f)
            {
                y = 5.12f;
            }

            // 2. Upper 5.12m south wall & Screenshot 3 pocket (NE of diagonal stair C02)
            if (diagT >= 3.13f && wx >= -55.0f && wx <= -36.05f && wz >= 55.00f && wz <= 59.80f)
            {
                bool inStairC03 = wx > -39.06f && wx < -37.74f && wz < 58.92f;
                if (!inStairC03)
                {
                    if (wz >= 57.98f)
                    {
                        y = 5.12f;
                    }
                    else if (wz <= 57.70f)
                    {
                        if (wx <= -41.80f) y = 2.56f;
                        else if (wx >= -41.54f && wx <= -39.06f) y = 3.84f;
                        else if (wx >= -37.74f) y = 3.84f;
                    }
                }
            }
            else if (diagT >= 2.82f && diagT < 3.13f && wz >= 55.00f && wz <= 57.70f && wx >= -54.0f && wx <= -49.5f)
            {
                y = 2.56f;
            }

            // 3. Mid 3.84m terrace perimeter (Screenshots 2 & 4)
            if (wx >= -42.90f && wx <= -31.00f && wz >= 44.20f && wz <= 57.70f)
            {
                bool inStairC03 = wz >= 56.28f && wx >= -39.06f && wx <= -37.74f;
                if (!inStairC03)
                {
                    float westEdge = wz <= 51.60f ? -39.28f
                        : (wz < 53.84f ? -39.28f - (wz - 51.60f) : -41.52f);

                    if (wx >= westEdge - 0.02f && wx <= -32.22f && wz >= 45.18f)
                        y = 3.84f;
                    else if (wx <= westEdge - 0.30f && wx >= westEdge - 1.35f && wz >= 44.50f)
                        y = 2.56f;
                    else if (wz <= 44.90f && wx >= -40.20f && wx <= -31.50f)
                        y = 2.56f;
                    else if (wx >= -31.94f && wz >= 44.50f)
                        y = 2.56f;
                }
            }

            // 4. SW 5.12m plateau & diagonal stair C02 left retaining wall (sw0..sw4, bridging extra_stairs to C02)
            if (wx >= -72.05f && wx <= -57.50f && wz >= 46.20f && wz <= 56.00f && diagT <= -6.80f)
            {
                float sumNegXZ = -wx + wz;
                bool insideWestReturn = wx >= -71.70f;
                bool insideSouthWall = wz >= 48.00f;
                bool insideChamfer = sumNegXZ >= 107.66f;
                bool insideStairWall = diagT <= -7.13f;

                if (insideWestReturn && insideSouthWall && insideChamfer && insideStairWall)
                {
                    y = 5.12f;
                }
                else if (wx >= -71.95f && (wz <= 47.85f || sumNegXZ <= 107.42f))
                {
                    y = 2.56f;
                }
            }

            // 5. Depress relief strictly under native stairs C02, C03, C04 & diagonal cheek walls so zero grass clips
            if (wx >= -35.85f && wx <= -30.00f && wz >= 58.18f && wz <= 62.84f)
            {
                float stY = Mathf.Lerp(2.56f, 5.12f, Mathf.InverseLerp(-29.90f, -36.05f, wx)) - 0.24f;
                if (stY < y) y = stY;
            }
            if (wx >= -39.00f && wx <= -37.80f && wz >= 56.32f && wz <= 58.84f)
            {
                float stY = Mathf.Lerp(3.84f, 5.12f, Mathf.InverseLerp(56.28f, 58.88f, wz)) - 0.20f;
                if (stY < y) y = stY;
            }
            if (diagS >= 75.95f && diagS <= 79.88f && diagT >= -7.12f && diagT <= 3.12f)
            {
                float stY = Mathf.Lerp(2.56f, 5.12f, Mathf.InverseLerp(76.02f, 79.85f, diagS)) - 0.24f;
                if (stY < y) y = stY;
            }

            // 6. Emiya Residence 5.12m plateau (X in [-81.00, -65.00], Z in [59.80, 71.60]) with smooth west/south transition
            if (wx >= -82.00f && wx <= -65.00f && wz >= 58.50f && wz <= 71.60f)
            {
                float wxWeight = wx >= -81.00f ? 1f : Mathf.SmoothStep(0f, 1f, (wx + 82.00f) / 1.00f);
                float wzWeight = wz >= 59.80f ? 1f : Mathf.SmoothStep(0f, 1f, (wz - 58.50f) / 1.30f);
                float w = wxWeight * wzWeight;
                if (w >= 0.999f) y = 5.12f;
                else if (w > 0.001f) y = Mathf.Lerp(y, 5.12f, w);
            }
        }

        public static void PostCarveClamp(float wx, float wz, ref float y)
        {
            // Keep terrain strictly flush outside Stair_11_NWMidTerrace's treads so zero seam dips form at kerbs
            if (wx >= -43.80f && wx <= -38.80f && wz >= 45.20f && wz <= 52.20f
                && (Mathf.Abs(wz - 48.70f) >= 1.52f || wx <= -42.28f))
            {
                float target = wx >= -39.32f ? 3.84f : 2.56f;
                if (y < target) y = target;
            }
        }
    }
}
