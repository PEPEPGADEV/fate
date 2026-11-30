using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    /// <summary>
    /// Rebuilds the NE Shinto walls/stairs, NE Fountain upper terrace, Industrial Port approach &amp; apron
    /// (X in [17.0, 80.5], Z in [26.2, 75.5]), and fixes the OutskirtsPort gantry crane Z-fighting.
    /// </summary>
    public static partial class FuyukiNortheastBuilder
    {
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string OutskirtsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";

        public const string OutskirtsMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/OutskirtsPort_meshes.asset";
        public const string ReliefMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/Relief_meshes.asset";
        public const string NortheastMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiNortheast_meshes.asset";

        const string WallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string RailBarMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_123.mat";
        const string HandrailMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_110.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string WoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";
        const string QuayConcreteMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_103.mat";

        const string ContainerRedMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_container_red.mat";
        const string ContainerBlueMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_container_blue.mat";
        const string ContainerOchreMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_container_ochre.mat";
        const string HazardYellowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_yellow.mat";
        const string HazardDarkMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_dark.mat";
        const string KioskWallMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_kiosk.mat";

        const string SakuraPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_02.prefab";
        const string GreenTreePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_371_01.prefab";

        const float PromenadeY = 1.28f;
        const float ShintoUpperY = 2.56f;
        const float FountainUpperY = 3.84f;

        static readonly Rect NEExtraStairsTrimBox = Rect.MinMaxRect(63.4f, 63.0f, 66.6f, 67.6f);
        static readonly Rect NEHousesExtraStairsTrimBox = Rect.MinMaxRect(63.0f, 38.0f, 69.8f, 41.5f);
        static readonly Rect NEFountainStepsTrimBox = Rect.MinMaxRect(52.2f, 51.2f, 63.6f, 61.5f);
        static readonly Rect NESteps0LoopTrimBox = Rect.MinMaxRect(35.8f, 64.4f, 42.6f, 68.5f);
        static readonly Rect NECliffWallsTrimBox = Rect.MinMaxRect(55.5f, 34.5f, 81.2f, 58.2f);

        static readonly Rect NWWallsTrimXZ = Rect.MinMaxRect(-50.00f, 44.50f, -29.50f, 67.00f);
        static readonly Rect RyuudouReliefTrimXZ = Rect.MinMaxRect(-83.80f, 19.80f, -62.50f, 46.20f);
        static readonly Rect NWEmiyaStairTrimXZ = Rect.MinMaxRect(-75.20f, 42.50f, -71.50f, 49.20f);
        static readonly Rect NWEmiyaWallsTrimXZ = Rect.MinMaxRect(-80.50f, 45.50f, -71.90f, 55.00f);
        static readonly Rect NWC01TrimXZ = Rect.MinMaxRect(-41.60f, 45.00f, -37.50f, 49.80f);

        [MenuItem("Fbt/Map/Rebuild Northeast And Port Approach", priority = 58)]
        public static void RebuildAll()
        {
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var ironMat = FuyukiDistrictUtils.EnsureMaterial(IronMatPath, new Color(0.14f, 0.15f, 0.17f), 0.72f, 0.42f);
            var railBarMat = AssetDatabase.LoadAssetAtPath<Material>(RailBarMatPath) ?? ironMat;
            var handrailMat = AssetDatabase.LoadAssetAtPath<Material>(HandrailMatPath) ?? railBarMat;
            var glowMat = FuyukiDistrictUtils.EnsureEmissiveMaterial(
                LanternGlowMatPath, new Color(1.0f, 0.96f, 0.86f), new Color(2.4f, 1.85f, 1.05f), 0.25f);
            var woodMat = FuyukiDistrictUtils.EnsureMaterial(WoodMatPath, new Color(0.46f, 0.30f, 0.18f), 0f, 0.25f);
            var quayMat = AssetDatabase.LoadAssetAtPath<Material>(QuayConcreteMatPath) ?? wallMat;

            var redMat = FuyukiDistrictUtils.EnsureMaterial(ContainerRedMatPath, new Color(0.66f, 0.18f, 0.15f), 0.28f, 0.36f);
            var blueMat = FuyukiDistrictUtils.EnsureMaterial(ContainerBlueMatPath, new Color(0.15f, 0.33f, 0.58f), 0.28f, 0.36f);
            var ochreMat = FuyukiDistrictUtils.EnsureMaterial(ContainerOchreMatPath, new Color(0.76f, 0.54f, 0.18f), 0.26f, 0.34f);
            var yellowMat = FuyukiDistrictUtils.EnsureMaterial(HazardYellowMatPath, new Color(0.92f, 0.74f, 0.12f), 0.18f, 0.40f);
            var darkMat = FuyukiDistrictUtils.EnsureMaterial(HazardDarkMatPath, new Color(0.14f, 0.15f, 0.16f), 0.30f, 0.32f);
            var kioskMat = FuyukiDistrictUtils.EnsureMaterial(KioskWallMatPath, new Color(0.68f, 0.71f, 0.73f), 0.15f, 0.30f);

            if (wallMat == null || copingMat == null)
            {
                Debug.LogError("FuyukiNortheastBuilder: missing lit_078 / lit_079 base materials.");
                return;
            }

            // 1. Safely patch any interior Relief grid holes under removed NE legacy stairs & run stairs pass
            EnsureReliefHolesPatched();
            FuyukiStairsBuilder.RebuildAll();

            // 2. Build NE Shinto retaining walls, balustrades & enclosed stair cheeks first so meshes[0] isn't renamed over PortGeometry
            var allMeshes = new List<Mesh>();
            var wallMeshes = BuildTerraceWallsAndStairCheeks(allMeshes);

            // 3. Fix Port Gantry Crane Z-fighting in OutskirtsPort.prefab (submesh 35 vs 36)
            var fixedPortMesh = BuildFixedPortCraneMesh(allMeshes);

            // 4. Idempotently trim old NE corner stairs in Relief.prefab while preserving earlier district trims
            var trimmedRelief = BuildTrimmedReliefMeshes(allMeshes);

            // 5. Build NE Industrial Port Logistics Apron, containers, kiosk, crates, bollards & floodlights
            var portProps = BuildPortCornerProps(allMeshes);

            // 6. Save mesh library & wire OutskirtsPort, Relief, ArenaBase, Trees, and StreetLamps
            FuyukiDistrictUtils.SaveMeshLibrary(NortheastMeshesPath, allMeshes.ToArray());

            WireOutskirtsPortPrefab(fixedPortMesh);
            WireReliefPrefab(trimmedRelief, in wallMeshes, wallMat, copingMat, ironMat, handrailMat);
            WireArenaBasePortApron(
                in portProps, quayMat, yellowMat, darkMat, railBarMat,
                redMat, blueMat, ochreMat, kioskMat, woodMat, glowMat);
            CurateNortheastTrees();
            UpdateNortheastLights();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiNortheastBuilder: rebuilt NE Shinto walls/stairs, Industrial Port Apron, and fixed Port Crane Z-fighting.");
        }

        static void EnsureReliefHolesPatched()
        {
            var patchSpecs = new (string goName, Rect box)[]
            {
                ("relief_25", NEHousesExtraStairsTrimBox),
                ("relief_26", NEHousesExtraStairsTrimBox),
                ("relief_34", NEFountainStepsTrimBox),
                ("relief_34", NEHousesExtraStairsTrimBox),
                ("relief_35", NEFountainStepsTrimBox),
                ("relief_35", NEHousesExtraStairsTrimBox),
                ("relief_42", NEExtraStairsTrimBox),
                ("relief_42", NESteps0LoopTrimBox),
                ("relief_43", NEExtraStairsTrimBox),
                ("relief_44", NEExtraStairsTrimBox),
            };
            FuyukiDistrictUtils.PatchReliefChunks(ReliefPrefabPath, patchSpecs, ShintoUpperY, averageNeighborY: true);
        }

        public static void ApplyReliefHeightShaping(float wx, float wz, ref float targetY)
        {
            if (TryEvaluateNortheastY(wx, wz, out float shaped))
                targetY = shaped;
        }

        public static void PostCarveClamp(float wx, float wz, ref float targetY)
        {
            if (IsInNortheastCarveFootprint(wx, wz))
                return;
            if (TryEvaluateNortheastY(wx, wz, out float clamped))
                targetY = clamped;
        }

        static bool IsInNortheastCarveFootprint(float wx, float wz)
        {
            // Stair_04_NEBridgeEast: (21.60, 49.20) -> (24.40, 49.20), Width 3.40
            if (wx > 21.55f && wx < 24.45f && wz >= 47.34f && wz <= 51.06f) return true;
            // Stair_05_NEHarbor: (28.00, 66.80) -> (28.00, 64.00), Width 3.40
            if (wx >= 26.14f && wx <= 29.86f && wz > 63.95f && wz < 66.85f) return true;
            // Stair_18_NEPortApproach: (65.00, 68.40) -> (65.00, 65.20), Width 3.40
            if (wx >= 63.14f && wx <= 66.86f && wz > 65.15f && wz < 68.45f) return true;
            // Stair_19_NEHarborQuay: (43.40, 69.50) -> (46.20, 69.50), Width 3.20
            if (wx > 43.35f && wx < 46.25f && wz >= 67.74f && wz <= 71.26f) return true;
            // Stair_22_NEHousesTerrace: (66.80, 40.20) -> (69.60, 40.20), Width 3.40
            if (wx > 66.75f && wx < 69.65f && wz >= 38.34f && wz <= 42.06f) return true;
            return false;
        }

        public static bool IsInNEUpperTerrace(float wx, float wz)
        {
            if (wz < 35.00f || wz > 65.08f || wx < 56.00f || wx > 80.50f)
                return false;
            if (wz >= 58.20f)
                return wx >= 56.00f;
            if (wz >= 53.60f)
            {
                float minX = Mathf.Lerp(63.20f, 56.00f, (wz - 53.60f) / (58.20f - 53.60f));
                return wx >= minX;
            }
            return wx >= 69.60f;
        }

        static bool TryEvaluateNortheastY(float wx, float wz, out float y)
        {
            y = 0f;
            if (wx < 17.0f || wx > 80.5f || wz < 26.2f || wz > 75.5f)
                return false;

            // 1. East Canal Promenade (1.28m): wx in [17.0, 23.4], wz in [26.2, 73.8]
            if (wx <= 23.45f && wz <= 73.8f)
            {
                y = PromenadeY;
                return true;
            }

            // 2. North Harbor Tower Terrace (1.28m, around o_jp_office_35/36): wx in [20.0, 45.4], wz in [65.2, 73.8]
            if (wx >= 20.0f && wx <= 45.55f && wz >= 64.70f && wz <= 73.8f)
            {
                y = PromenadeY;
                return true;
            }

            // 3. Chamfered NE Fountain & Houses Upper Terrace (3.84m, clears curved road & o_jp_zakkyo_25)
            if (IsInNEUpperTerrace(wx, wz))
            {
                y = FountainUpperY;
                return true;
            }

            // 4. NE Industrial Port Logistics Apron (2.56m): wx in [46.2, 74.0], wz in [65.8, 73.8] (drops to 1.28m north of 73.8)
            if (wx >= 45.80f && wx <= 74.0f && wz >= 65.34f)
            {
                y = wz <= 73.45f ? ShintoUpperY : PromenadeY;
                return true;
            }

            // 5. Shinto Upper Loop Plaza + Lower Houses/Zakkyo Plaza (2.56m) + Port Apron connector
            if (wx >= 23.75f && wx <= 69.60f && wz >= 35.00f && wz <= 64.45f)
            {
                y = ShintoUpperY;
                return true;
            }
            if (wx >= 23.75f && wx <= 55.80f && wz >= 26.50f && wz < 35.00f)
            {
                y = ShintoUpperY;
                return true;
            }
            if (wx >= 63.00f && wx <= 80.50f && wz >= 33.50f && wz < 35.00f)
            {
                y = ShintoUpperY;
                return true;
            }
            if (wx >= 45.80f && wx <= 55.80f && wz > 64.45f && wz < 65.34f)
            {
                y = ShintoUpperY;
                return true;
            }

            return false;
        }

        static Mesh BuildFixedPortCraneMesh(List<Mesh> allMeshes)
        {
            var outLib = FuyukiDistrictUtils.LoadAssetMeshLookup(OutskirtsMeshesPath);
            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                var portTf = root.transform.Find("FuyukiPort/PortGeometry")
                    ?? FuyukiDistrictUtils.FindChildByName(root.transform, "PortGeometry");
                if (portTf == null || !portTf.TryGetComponent<MeshFilter>(out var pgMf))
                {
                    Debug.LogWarning("FuyukiNortheastBuilder: FuyukiPort/PortGeometry not found in OutskirtsPort.prefab.");
                    return null;
                }

                Mesh orig = FuyukiDistrictUtils.FindOriginalMesh(
                    outLib, pgMf.sharedMesh, OutskirtsMeshesPath, "OutskirtsPort_m554", "_cranes_fixed");
                if (orig == null || !orig.isReadable)
                {
                    Debug.LogWarning("FuyukiNortheastBuilder: OutskirtsPort_m554 missing or unreadable.");
                    return null;
                }

                var dst = UnityEngine.Object.Instantiate(orig);
                dst.name = "OutskirtsPort_m554_cranes_fixed";

                if (dst.subMeshCount > 35)
                {
                    int[] tris35 = dst.GetTriangles(35);
                    var verts = new List<Vector3>(dst.vertices);
                    int origCount = verts.Count;

                    var norms = dst.normals;
                    bool hasNorm = norms != null && norms.Length == origCount;
                    var normList = hasNorm ? new List<Vector3>(norms) : null;

                    var tans = dst.tangents;
                    bool hasTan = tans != null && tans.Length == origCount;
                    var tanList = hasTan ? new List<Vector4>(tans) : null;

                    var uv0 = dst.uv;
                    bool hasUv0 = uv0 != null && uv0.Length == origCount;
                    var uv0List = hasUv0 ? new List<Vector2>(uv0) : null;

                    var uv1 = dst.uv2;
                    bool hasUv1 = uv1 != null && uv1.Length == origCount;
                    var uv1List = hasUv1 ? new List<Vector2>(uv1) : null;

                    var cols = dst.colors32;
                    bool hasCol = cols != null && cols.Length == origCount;
                    var colList = hasCol ? new List<Color32>(cols) : null;

                    var remap = new Dictionary<int, int>();
                    for (int i = 0; i < tris35.Length; i++)
                    {
                        int oldIdx = tris35[i];
                        if (!remap.TryGetValue(oldIdx, out int newIdx))
                        {
                            newIdx = verts.Count;
                            remap[oldIdx] = newIdx;

                            Vector3 wp = portTf.TransformPoint(verts[oldIdx]);
                            wp.y = Mathf.Min(wp.y, 12.17f);
                            if (wp.z < 79.46f) wp.z = 79.46f;
                            verts.Add(portTf.InverseTransformPoint(wp));

                            if (hasNorm) normList.Add(normList[oldIdx]);
                            if (hasTan) tanList.Add(tanList[oldIdx]);
                            if (hasUv0) uv0List.Add(uv0List[oldIdx]);
                            if (hasUv1) uv1List.Add(uv1List[oldIdx]);
                            if (hasCol) colList.Add(colList[oldIdx]);
                        }
                        tris35[i] = newIdx;
                    }

                    if (verts.Count > 65535 && dst.indexFormat == IndexFormat.UInt16)
                    {
                        var savedSubmeshes = new int[dst.subMeshCount][];
                        for (int s = 0; s < dst.subMeshCount; s++)
                            savedSubmeshes[s] = s == 35 ? tris35 : dst.GetTriangles(s);
                        dst.indexFormat = IndexFormat.UInt32;
                        dst.SetVertices(verts);
                        for (int s = 0; s < savedSubmeshes.Length; s++)
                            dst.SetTriangles(savedSubmeshes[s], s);
                    }
                    else
                    {
                        dst.SetVertices(verts);
                        dst.SetTriangles(tris35, 35);
                    }

                    if (hasNorm) dst.SetNormals(normList);
                    if (hasTan) dst.SetTangents(tanList);
                    if (hasUv0) dst.SetUVs(0, uv0List);
                    if (hasUv1) dst.SetUVs(1, uv1List);
                    if (hasCol) dst.SetColors(colList);
                }

                // Strip legacy mini-bridge cross-bars & white side barriers poking through NorthRiverRoadBridge
                var fVerts = dst.vertices;
                var worldVerts = new Vector3[fVerts.Length];
                for (int i = 0; i < fVerts.Length; i++) worldVerts[i] = portTf.TransformPoint(fVerts[i]);
                for (int s = 0; s < dst.subMeshCount; s++)
                {
                    var sTris = dst.GetTriangles(s);
                    var kept = new List<int>(sTris.Length);
                    for (int t = 0; t + 2 < sTris.Length; t += 3)
                    {
                        Vector3 wa = worldVerts[sTris[t]], wb = worldVerts[sTris[t + 1]], wc = worldVerts[sTris[t + 2]];
                        float minX = Mathf.Min(wa.x, Mathf.Min(wb.x, wc.x)), maxX = Mathf.Max(wa.x, Mathf.Max(wb.x, wc.x));
                        float minZ = Mathf.Min(wa.z, Mathf.Min(wb.z, wc.z)), maxZ = Mathf.Max(wa.z, Mathf.Max(wb.z, wc.z));
                        float maxY = Mathf.Max(wa.y, Mathf.Max(wb.y, wc.y));

                        bool isWestBar = minX >= 9.55f && maxX <= 10.05f && minZ >= 75.35f && maxZ <= 81.30f && maxY <= 0.55f;
                        bool isEastBar = minX >= 15.55f && maxX <= 16.05f && minZ >= 75.35f && maxZ <= 81.30f && maxY <= 0.55f;
                        bool isSouthBarrier = minX >= 9.70f && maxX <= 15.90f && minZ >= 75.80f && maxZ <= 76.00f && maxY >= 0.42f && maxY <= 0.90f;
                        bool isNorthBarrier = minX >= 9.70f && maxX <= 15.90f && minZ >= 78.00f && maxZ <= 78.20f && maxY >= 0.42f && maxY <= 0.90f;
                        bool isOldBridgeDeck = minX >= 9.70f && maxX <= 15.90f && minZ >= 75.70f && maxZ <= 78.30f && maxY <= 0.45f;
                        if (isWestBar || isEastBar || isSouthBarrier || isNorthBarrier || isOldBridgeDeck) continue;
                        kept.Add(sTris[t]); kept.Add(sTris[t + 1]); kept.Add(sTris[t + 2]);
                    }
                    if (kept.Count != sTris.Length) dst.SetTriangles(kept, s);
                }
                dst.RecalculateBounds();

                allMeshes.Add(dst);
                return dst;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Dictionary<string, Mesh> BuildTrimmedReliefMeshes(List<Mesh> allMeshes)
        {
            var origRelief = FuyukiDistrictUtils.LoadOriginalReliefMeshByGoName(ReliefPrefabPath, ReliefMeshesPath);
            var trimmed = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var neStairBoxes = new[] { NEExtraStairsTrimBox, NEHousesExtraStairsTrimBox, NEFountainStepsTrimBox, NESteps0LoopTrimBox };

            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var targetName in new[] { "extra_stairs", "steps_0", "nosing_0", "kerbs_0", "walls_0", "kerbs_1" })
                {
                    var tf = FuyukiDistrictUtils.FindChildByName(root.transform, targetName);
                    if (tf == null || !tf.TryGetComponent<MeshFilter>(out var mf)) continue;

                    Mesh cur = mf.sharedMesh;
                    if (cur == null) continue;

                    bool isWallsOrKerb1 = targetName == "walls_0" || targetName == "kerbs_1";
                    Rect[] checkBoxes = isWallsOrKerb1 ? new[] { NECliffWallsTrimBox } : neStairBoxes;
                    Mesh src = cur;
                    Rect[] trimRects = isWallsOrKerb1
                        ? new[] { NECliffWallsTrimBox }
                        : targetName == "extra_stairs"
                            ? new[] { NEExtraStairsTrimBox, NEHousesExtraStairsTrimBox, NEFountainStepsTrimBox, NESteps0LoopTrimBox }
                            : new[] { NEFountainStepsTrimBox, NESteps0LoopTrimBox };

                    if (!src.isReadable && origRelief.TryGetValue(targetName, out var fallbackOrig) && fallbackOrig != null)
                    {
                        src = fallbackOrig;
                        trimRects = isWallsOrKerb1
                            ? new[] { NWWallsTrimXZ, RyuudouReliefTrimXZ, NWEmiyaWallsTrimXZ, NECliffWallsTrimBox }
                            : targetName == "extra_stairs"
                                ? new[] { RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ, NEExtraStairsTrimBox, NEHousesExtraStairsTrimBox, NEFountainStepsTrimBox, NESteps0LoopTrimBox }
                                : new[] { NWC01TrimXZ, RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ, NEFountainStepsTrimBox, NESteps0LoopTrimBox };
                    }
                    if (!src.isReadable) continue;

                    // Preserve existing trims on cur; only trim auxiliary/walls if they actually overlap NE boxes
                    bool isAuxiliary = targetName == "nosing_0" || targetName == "kerbs_0" || isWallsOrKerb1;
                    bool alreadyOwned = src.name.EndsWith("_ne_trimmed", StringComparison.Ordinal);
                    if (isAuxiliary && !alreadyOwned && !FuyukiDistrictUtils.HasTrianglesInRects(src, tf, checkBoxes))
                        continue;

                    var m = FuyukiDistrictUtils.TrimMeshOutsideRects(src, tf, targetName + "_ne_trimmed", trimRects);
                    trimmed[targetName] = m;
                    allMeshes.Add(m);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return trimmed;
        }

        struct TerraceWallMeshes
        {
            public Mesh RetainingWalls, RetainingCoping, BalustradeIron, Handrails;
        }

        static TerraceWallMeshes BuildTerraceWallsAndStairCheeks(List<Mesh> allMeshes)
        {
            var wallGen = new MeshGen();
            var copingGen = new MeshGen();
            var ironGen = new MeshGen();
            var handrailGen = new MeshGen();

            const float Thick = 0.52f;
            const float CheekThick = 0.28f;
            const float CopeW = 0.58f;
            const float CopeH = 0.065f;
            const float LowBot = 0.85f;
            const float LowTop = PromenadeY + 1.285f;   // 2.565f
            const float HighBot = 2.15f;
            const float HighTop = FountainUpperY + 0.005f; // 3.845f

            // 1. East Canal -> Stair_04_NEBridgeEast -> North Shinto -> Stair_05 -> Port Apron West -> Stair_19
            var seg1 = new[]
            {
                new Vector2(23.60f, 26.40f),
                new Vector2(23.60f, 47.18f),
                new Vector2(24.48f, 47.18f),
            };
            var seg2 = new[]
            {
                new Vector2(24.48f, 51.22f),
                new Vector2(23.60f, 51.22f),
                new Vector2(23.60f, 64.60f),
                new Vector2(25.98f, 64.60f),
                new Vector2(25.98f, 63.92f),
            };
            var seg3 = new[]
            {
                new Vector2(30.02f, 63.92f),
                new Vector2(30.02f, 64.60f),
                new Vector2(45.80f, 64.60f),
                new Vector2(45.80f, 67.58f),
                new Vector2(46.28f, 67.58f),
            };
            var seg4 = new[]
            {
                new Vector2(46.28f, 71.42f),
                new Vector2(45.80f, 71.42f),
                new Vector2(45.80f, 73.60f),
            };

            foreach (var seg in new[] { seg1, seg2, seg3, seg4 })
            {
                wallGen.AddMiteredWallRun(seg, LowBot, LowTop, Thick);
                copingGen.AddMiteredCopingRun(seg, LowTop, CopeH, CopeW);
            }

            foreach (var p in new[]
            {
                new Vector2(23.60f, 26.40f), new Vector2(23.60f, 36.80f),
                new Vector2(23.60f, 57.90f), new Vector2(23.60f, 64.60f),
                new Vector2(37.90f, 64.60f), new Vector2(45.80f, 64.60f),
            }) wallGen.AddPier(p, LowBot, LowTop, 0.56f, copingGen);

            foreach (var p in new[]
            {
                new Vector2(23.60f, 47.18f), new Vector2(23.60f, 51.22f),
                new Vector2(25.98f, 64.60f), new Vector2(30.02f, 64.60f),
                new Vector2(45.80f, 67.58f), new Vector2(45.80f, 71.42f),
            }) wallGen.AddPier(p, LowBot, LowTop, 0.36f, copingGen);

            // Sloped cheek spandrels & handrails flanking Stair_04, Stair_05, Stair_19
            foreach (float sz in new[] { 47.18f, 51.22f })
            {
                wallGen.AddSlopedSpandrel(new Vector2(21.60f, sz), new Vector2(23.60f, sz), LowBot, 1.34f, 2.25f, CheekThick, copingGen);
                AddStairFlankHandrail(handrailGen, new Vector3(21.60f, PromenadeY, sz), new Vector3(24.40f, ShintoUpperY, sz));
            }
            foreach (float sx in new[] { 25.98f, 30.02f })
            {
                wallGen.AddSlopedSpandrel(new Vector2(sx, 66.80f), new Vector2(sx, 64.60f), LowBot, 1.34f, 2.30f, CheekThick, copingGen);
                AddStairFlankHandrail(handrailGen, new Vector3(sx, PromenadeY, 66.80f), new Vector3(sx, ShintoUpperY, 64.00f));
            }
            foreach (float sz in new[] { 67.58f, 71.42f })
            {
                wallGen.AddSlopedSpandrel(new Vector2(43.40f, sz), new Vector2(45.80f, sz), LowBot, 1.34f, 2.38f, CheekThick, copingGen);
                AddStairFlankHandrail(handrailGen, new Vector3(43.40f, PromenadeY, sz), new Vector3(46.20f, ShintoUpperY, sz));
            }

            // Balustrades crowning East Canal, North Shinto & Port Apron West 2.56m edges
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(23.60f, ShintoUpperY, 26.40f), new Vector3(23.60f, ShintoUpperY, 47.18f), 8);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(23.60f, ShintoUpperY, 47.18f), new Vector3(24.48f, ShintoUpperY, 47.18f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(24.48f, ShintoUpperY, 51.22f), new Vector3(23.60f, ShintoUpperY, 51.22f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(23.60f, ShintoUpperY, 51.22f), new Vector3(23.60f, ShintoUpperY, 64.60f), 5);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(23.60f, ShintoUpperY, 64.60f), new Vector3(25.98f, ShintoUpperY, 64.60f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(25.98f, ShintoUpperY, 64.60f), new Vector3(25.98f, ShintoUpperY, 63.92f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(30.02f, ShintoUpperY, 63.92f), new Vector3(30.02f, ShintoUpperY, 64.60f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(30.02f, ShintoUpperY, 64.60f), new Vector3(45.80f, ShintoUpperY, 64.60f), 6);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(45.80f, ShintoUpperY, 64.60f), new Vector3(45.80f, ShintoUpperY, 67.58f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(45.80f, ShintoUpperY, 67.58f), new Vector3(46.28f, ShintoUpperY, 67.58f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(46.28f, ShintoUpperY, 71.42f), new Vector3(45.80f, ShintoUpperY, 71.42f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(45.80f, ShintoUpperY, 71.42f), new Vector3(45.80f, ShintoUpperY, 73.60f), 1);

            // 2. NE Fountain & Houses Upper Retaining Wall (2.56 -> 3.84 m) + Stair_18 & Stair_22 cheeks/handrails
            var ftnNorthWest = new[]
            {
                new Vector2(69.60f, 42.10f), new Vector2(69.60f, 53.60f),
                new Vector2(63.20f, 53.60f), new Vector2(56.00f, 58.20f),
                new Vector2(56.00f, 65.20f), new Vector2(62.98f, 65.20f),
            };
            var ftnNorthEast = new[] { new Vector2(67.02f, 65.20f), new Vector2(74.20f, 65.20f) };
            var ftnSouthVert = new[] { new Vector2(69.60f, 38.30f), new Vector2(69.60f, 35.02f) };
            var ftnSouthEdge = new[] { new Vector2(69.60f, 35.02f), new Vector2(80.30f, 35.02f) };
            foreach (var seg in new[] { ftnNorthWest, ftnNorthEast, ftnSouthVert })
            {
                wallGen.AddMiteredWallRun(seg, HighBot, HighTop, Thick);
                copingGen.AddMiteredCopingRun(seg, HighTop, CopeH, CopeW);
            }
            wallGen.AddMiteredWallRun(ftnSouthEdge, HighBot, HighTop, 0.32f);
            copingGen.AddMiteredCopingRun(ftnSouthEdge, HighTop, CopeH, 0.38f);

            foreach (var p in new[]
            {
                new Vector2(69.60f, 35.02f), new Vector2(75.00f, 35.02f), new Vector2(80.30f, 35.02f),
                new Vector2(69.60f, 47.85f), new Vector2(69.60f, 53.60f), new Vector2(63.20f, 53.60f),
                new Vector2(56.00f, 58.20f), new Vector2(56.00f, 61.70f), new Vector2(56.00f, 65.20f),
                new Vector2(59.50f, 65.20f), new Vector2(70.60f, 65.20f), new Vector2(74.20f, 65.20f),
            }) wallGen.AddPier(p, HighBot, HighTop, 0.56f, copingGen);

            foreach (var p in new[]
            {
                new Vector2(69.60f, 38.30f), new Vector2(69.60f, 42.10f),
                new Vector2(62.98f, 65.20f), new Vector2(67.02f, 65.20f),
            }) wallGen.AddPier(p, HighBot, HighTop, 0.36f, copingGen);

            foreach (float sz in new[] { 38.30f, 42.10f })
            {
                wallGen.AddSlopedSpandrel(new Vector2(66.80f, sz), new Vector2(69.60f, sz), HighBot, 2.62f, HighTop, CheekThick, copingGen);
                AddStairFlankHandrail(handrailGen, new Vector3(66.80f, ShintoUpperY, sz), new Vector3(69.60f, FountainUpperY, sz));
            }
            foreach (float sx in new[] { 62.98f, 67.02f })
            {
                wallGen.AddSlopedSpandrel(new Vector2(sx, 68.40f), new Vector2(sx, 65.20f), HighBot, 2.62f, HighTop, CheekThick, copingGen);
                AddStairFlankHandrail(handrailGen, new Vector3(sx, ShintoUpperY, 68.40f), new Vector3(sx, FountainUpperY, 65.20f));
            }

            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(80.30f, FountainUpperY, 35.02f), new Vector3(69.60f, FountainUpperY, 35.02f), 4);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(69.60f, FountainUpperY, 35.02f), new Vector3(69.60f, FountainUpperY, 38.30f), 1);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(69.60f, FountainUpperY, 42.10f), new Vector3(69.60f, FountainUpperY, 53.60f), 5);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(69.60f, FountainUpperY, 53.60f), new Vector3(63.20f, FountainUpperY, 53.60f), 3);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(63.20f, FountainUpperY, 53.60f), new Vector3(56.00f, FountainUpperY, 58.20f), 3);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(56.00f, FountainUpperY, 58.20f), new Vector3(56.00f, FountainUpperY, 65.20f), 3);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(56.00f, FountainUpperY, 65.20f), new Vector3(62.98f, FountainUpperY, 65.20f), 3);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(67.02f, FountainUpperY, 65.20f), new Vector3(74.20f, FountainUpperY, 65.20f), 3);

            var result = new TerraceWallMeshes
            {
                RetainingWalls = wallGen.ToMesh("ne_retaining_walls"),
                RetainingCoping = copingGen.ToMesh("ne_retaining_coping"),
                BalustradeIron = ironGen.ToMesh("ne_balustrade_iron"),
                Handrails = handrailGen.ToMesh("ne_stair_handrails"),
            };
            allMeshes.Add(result.RetainingWalls);
            allMeshes.Add(result.RetainingCoping);
            allMeshes.Add(result.BalustradeIron);
            allMeshes.Add(result.Handrails);
            return result;
        }

        static void WireOutskirtsPortPrefab(Mesh fixedPortMesh)
        {
            if (fixedPortMesh == null) return;
            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                var portTf = root.transform.Find("FuyukiPort/PortGeometry")
                    ?? FuyukiDistrictUtils.FindChildByName(root.transform, "PortGeometry");
                if (portTf != null && portTf.TryGetComponent<MeshFilter>(out var mf))
                {
                    mf.sharedMesh = fixedPortMesh;
                    PrefabUtility.SaveAsPrefabAsset(root, OutskirtsPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireReliefPrefab(
            Dictionary<string, Mesh> trimmedRelief,
            in TerraceWallMeshes m,
            Material wallMat, Material copingMat, Material ironMat, Material handrailMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (trimmedRelief.TryGetValue(mf.gameObject.name, out var tm))
                        mf.sharedMesh = tm;
                }

                // Disable any stray legacy m_stair objects near (56.9, 58.2) or (65.0, 65.2)
                foreach (var tf in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!tf.gameObject.name.StartsWith("m_stair", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!tf.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                    Vector3 c = tf.TransformPoint(mf.sharedMesh.bounds.center);
                    if ((c.x >= 55.5f && c.x <= 58.5f && c.z >= 56.8f && c.z <= 59.8f)
                        || (c.x >= 63.0f && c.x <= 67.0f && c.z >= 62.8f && c.z <= 67.8f))
                    {
                        tf.gameObject.SetActive(false);
                    }
                }

                var fuyukiRelief = root.transform.Find("FuyukiRelief") ?? root.transform;
                var old = fuyukiRelief.Find("NortheastTerraceWalls");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("NortheastTerraceWalls");
                group.transform.SetParent(fuyukiRelief, false);
                FuyukiDistrictUtils.AddNode(group.transform, "walls_ne_retaining", m.RetainingWalls, wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "kerbs_ne_retaining", m.RetainingCoping, copingMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "iron_ne_balustrade", m.BalustradeIron, ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "handrails_ne_stairs", m.Handrails, handrailMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ReliefPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
