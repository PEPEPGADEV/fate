using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Rebuilds the SE Church & Graveyard precinct (X in [60, 84], Z in [-16, 12]):
    /// 1. Patches missing 0.32m grid holes in SE relief chunks and levels the Church Hill (3.84m)
    ///    and Graveyard / street approaches (2.56m) strictly behind solid stone retaining walls
    ///    so zero unretained grass/cobblestone slopes remain around the stairs or fences.
    /// 2. Builds full-depth architectural stone retaining walls (lit_078 + lit_079), sloped stair
    ///    spandrel cheek walls, upper stone-and-iron hill balustrades, western entry arch, flat 2.56m
    ///    cemetery iron fence with western gate, central memorial cross, SE stone mausoleum, raised
    ///    stone-kerbed burial beds with manicured dark turf, wrought-iron night lanterns, and cypresses.
    /// </summary>
    public static partial class FuyukiChurchRedesignBuilder
    {
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string ArenaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset";
        public const string RedesignMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiChurchRedesign_meshes.asset";

        const string WallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string GothicStoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        const string MausoleumRoofMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_mausoleum_roof.mat";
        const string GraveTurfMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_grave_turf.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string TombGraniteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat";
        const string CypressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_372_07.prefab";

        const float HillY = 3.84f;
        const float YardY = 2.56f;

        static readonly string[] LegacyToDisable =
        {
            "m_gravestones001_color_83_1_-1",
            "o_gravestones001_color_0_35",
            "o_statue005_0_55",
            "m_good_stonewall001_82_1_-1",
            "m_fence001_77_1_-1",
            "m_leaves_white_ti10_7_1_0",
        };

        static readonly Rect[] SEFoliageTrimBoxes =
        {
            Rect.MinMaxRect(61.80f, -16.90f, 80.50f, -5.80f), // Graveyard interior & south/west fence seams
            Rect.MinMaxRect(63.00f, -6.50f, 80.50f, 10.60f),  // Church hill retaining walls, stairs & forecourt
        };

        [MenuItem("Fbt/Map/Rebuild Church & Graveyard")]
        public static void RebuildAll()
        {
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var stoneMat = EnsureMaterial(GothicStoneMatPath, new Color(0.50f, 0.50f, 0.48f), 0.05f, 0.18f);
            var roofMat = EnsureMaterial(MausoleumRoofMatPath, new Color(0.26f, 0.27f, 0.30f), 0.10f, 0.28f);
            var turfMat = EnsureMaterial(GraveTurfMatPath, new Color(0.21f, 0.33f, 0.19f), 0.00f, 0.08f);
            var ironMat = EnsureMaterial(IronMatPath, new Color(0.14f, 0.15f, 0.17f), 0.72f, 0.42f);
            var glowMat = EnsureEmissiveMaterial(LanternGlowMatPath, new Color(1.0f, 0.76f, 0.38f), new Color(1.0f, 0.68f, 0.25f) * 2.4f);

            if (wallMat == null || copingMat == null)
            {
                Debug.LogError("FuyukiChurchRedesignBuilder: missing lit_078 / lit_079 stone materials.");
                return;
            }
            var graveMat = EnsureTexturedMaterial(TombGraniteMatPath, wallMat.GetTexture("_BaseMap"), new Color(0.40f, 0.42f, 0.45f), 0.06f, 0.28f);

            // 1. Patch SE relief holes & run unified stair + relief height shaping pass
            EnsureReliefHolesPatched();
            FuyukiStairsBuilder.RebuildAll();

            // 2. Generate retaining walls, balustrades, fences, arch, mausoleum, memorial, burial beds & lanterns
            var copingGen = new MeshGen();
            var wallGen = new MeshGen();
            var ironGen = new MeshGen();
            var archGen = new MeshGen();
            var gravesGen = new MeshGen();
            var turfGen = new MeshGen();
            var memorialGen = new MeshGen();
            var mausoleumGen = new MeshGen();
            var mausoleumRoofGen = new MeshGen();
            var lanternFrameGen = new MeshGen();
            var lanternGlowGen = new MeshGen();

            BuildHillRetainingWallsAndBalustrades(wallGen, copingGen, ironGen);
            BuildEntryArch(wallGen, copingGen, archGen, ironGen, new Vector3(67.44f, HillY, -1.40f), clearHalfZ: 2.25f);
            BuildGraveyardFence(wallGen, copingGen, ironGen);
            BuildCentralMemorial(memorialGen, ironGen, new Vector3(70.30f, YardY, -11.80f));
            BuildMausoleum(mausoleumGen, mausoleumRoofGen, ironGen, new Vector3(77.60f, YardY, -12.20f));
            BuildGraveyardPlots(gravesGen, copingGen, turfGen, ironGen);

            var lanternPositions = new[]
            {
                new Vector3(68.25f, HillY, -3.70f),
                new Vector3(68.25f, HillY,  0.90f),
                new Vector3(68.32f, HillY, -4.60f),
                new Vector3(72.00f, HillY,  6.70f),
                new Vector3(62.55f, YardY, -10.10f),
                new Vector3(62.55f, YardY, -6.50f),
                new Vector3(68.85f, YardY, -10.20f),
                new Vector3(73.15f, YardY, -13.40f),
            };
            foreach (var lp in lanternPositions)
                BuildLanternPost(lanternFrameGen, lanternGlowGen, lp);

            var allMeshes = new List<Mesh>
            {
                copingGen.ToMesh("church_parapets_coping"),
                wallGen.ToMesh("church_stone_walls"),
                ironGen.ToMesh("church_wrought_iron"),
                archGen.ToMesh("church_entry_arch"),
                gravesGen.ToMesh("church_gravestones"),
                turfGen.ToMesh("church_grave_turf"),
                memorialGen.ToMesh("church_central_memorial"),
                mausoleumGen.ToMesh("church_mausoleum"),
                mausoleumRoofGen.ToMesh("church_mausoleum_roof"),
                lanternFrameGen.ToMesh("church_lantern_frames"),
                lanternGlowGen.ToMesh("church_lantern_glow"),
            };

            // 3. Idempotently trim floating SE Dota foliage/rocks in ArenaBase.prefab
            var origArena = LoadAssetMeshLookup(ArenaMeshesPath);
            var trimmedArena = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var arenaCheck = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var mf in arenaCheck.GetComponentsInChildren<MeshFilter>(true))
                {
                    string n = mf.gameObject.name;
                    if (!IsSEFoliageProp(n) || mf.sharedMesh == null) continue;
                    Mesh src = FindOriginalArenaMesh(origArena, mf.sharedMesh, n);
                    if (src == null || !src.isReadable) continue;
                    if (!HasTrianglesInRects(src, mf.transform, SEFoliageTrimBoxes)) continue;
                    var trimmed = TrimMeshOutsideRects(src, mf.transform, n + "_se_trimmed", SEFoliageTrimBoxes);
                    trimmedArena[n] = trimmed;
                    allMeshes.Add(trimmed);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(arenaCheck);
            }

            SaveMeshLibrary(RedesignMeshesPath, allMeshes.ToArray());

            WireArenaBase(
                trimmedArena,
                allMeshes[0], allMeshes[1], allMeshes[2], allMeshes[3], allMeshes[4],
                allMeshes[5], allMeshes[6], allMeshes[7], allMeshes[8], allMeshes[9], allMeshes[10],
                copingMat, wallMat, ironMat, stoneMat, roofMat, graveMat, turfMat, glowMat);

            UpdateCypressTrees();
            UpdateLanternLights(lanternPositions);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiChurchRedesignBuilder: rebuilt SE Church & Graveyard walls, terrain, and plots.");
        }

        public static void EnsureReliefHolesPatched()
        {
            var box = Rect.MinMaxRect(59.50f, -16.20f, 81.20f, 12.20f);
            bool anyPatched = false;
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var goName in new[] { "relief_7", "relief_8", "relief_16", "relief_17" })
                {
                    Mesh mesh = null;
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.gameObject.name == goName) { mesh = mf.sharedMesh; break; }
                    }
                    if (mesh != null && PatchChunkGridHoles(mesh, box))
                        anyPatched = true;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            if (anyPatched && File.Exists(FuyukiStairsBuilder.OrigReliefCachePath))
                File.Delete(FuyukiStairsBuilder.OrigReliefCachePath);
        }

        static bool PatchChunkGridHoles(Mesh mesh, Rect patchXZ)
        {
            var verts = new List<Vector3>(mesh.vertices);
            var tris = new List<int>(mesh.GetTriangles(0));
            if (verts.Count == 0) return false;

            float xMin = float.MaxValue, xMax = float.MinValue;
            float zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var v in verts)
            {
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
                float sumY = 0f; int cnt = 0;
                for (int r = Mathf.Max(0, ri - 3); r <= Mathf.Min(nz - 1, ri + 3); r++)
                for (int c = Mathf.Max(0, ci - 3); c <= Mathf.Min(nx - 1, ci + 3); c++)
                {
                    int vi = gridIdx[r * nx + c];
                    if (vi >= 0) { sumY += verts[vi].y; cnt++; }
                }
                int newIdx = verts.Count;
                verts.Add(new Vector3(xMin + ci * Step, cnt > 0 ? sumY / cnt : YardY, zMin + ri * Step));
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

        public static void ApplyReliefHeightShaping(float wx, float wz, ref float y)
        {
            if (wx < 59.80f || wx > 85.20f || wz < -15.80f || wz > 12.20f)
                return;

            if (TryEvaluateTargetY(wx, wz, out float shaped))
                y = shaped;
        }

        public static void PostCarveClamp(float wx, float wz, ref float y)
        {
            if (wx < 59.80f || wx > 85.20f || wz < -15.80f || wz > 12.20f)
                return;

            // Keep carved stair treads untouched inside the exact footprints of Stair_01, Stair_02, Stair_03
            bool inStair01 = wx >= 63.36f && wx <= 67.50f && wz >= -3.52f && wz <= 0.78f;
            bool inStair02 = wx >= 68.50f && wx <= 72.12f && wz >= -8.24f && wz <= -4.96f;
            bool inStair03 = wx >= 72.25f && wx <= 75.35f && wz >= 7.24f && wz <= 10.32f;
            if (inStair01 || inStair02 || inStair03)
                return;

            if (TryEvaluateTargetY(wx, wz, out float clamped))
                y = clamped;
        }

        static bool TryEvaluateTargetY(float wx, float wz, out float targetY)
        {
            // Church Hill 3.84m terrace (grid: X >= 67.60, Z in [-6.00, 7.12]; East extends under church at Z <= 3.18)
            bool inEastChurchWing = wx > 79.82f && wx <= 85.00f && wz >= -6.05f && wz <= 3.20f;
            bool inMainHill = wx >= 67.55f && wx <= 79.82f && wz >= -6.05f && wz <= 7.18f;
            if (inMainHill || inEastChurchWing)
            {
                targetY = HillY;
                return true;
            }

            // Flat 2.56m Graveyard, West Street Approach, North Yard, and NE Corner outside the retaining walls
            bool inGraveyard = wx >= 60.00f && wx <= 80.15f && wz >= -15.65f && wz <= -6.25f;
            bool inWestApproach = wx >= 60.00f && wx <= 67.35f && wz >= -6.25f && wz <= 12.00f;
            bool inNorthApproach = wx >= 67.35f && wx <= 80.15f && wz >= 7.38f && wz <= 12.00f;
            bool inNEOuterStrip = wx >= 80.02f && wx <= 80.50f && wz >= 3.25f && wz <= 7.38f;
            if (inGraveyard || inWestApproach || inNorthApproach || inNEOuterStrip)
            {
                targetY = YardY;
                return true;
            }

            targetY = 0f;
            return false;
        }
    }
}
