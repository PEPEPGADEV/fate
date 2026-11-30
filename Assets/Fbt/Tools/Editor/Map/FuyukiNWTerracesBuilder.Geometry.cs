using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    public static partial class FuyukiNWTerracesBuilder
    {
        static void BuildRetainingWalls(MeshGen wallGen, MeshGen copingGen)
        {
            const float Thick = 0.52f;
            const float CopeW = 0.58f;
            const float CopeH = 0.065f;
            const float DeepBot = 1.85f;

            // --- A0. Sloped stone spandrel cheek walls strictly outside NE & SW kerbs_0 of diagonal stair C02 ---
            // NE kerbs_0 occupies T in [2.719, 2.821]; spandrel sits at T in [2.830, 3.070] (zero encroachment onto treads/kerb).
            wallGen.AddSlopedSpandrel(new Vector2(-51.640f, 55.812f), new Vector2(-54.384f, 58.556f), DeepBot, 2.57f, 5.06f, 0.24f, copingGen, copeH: 0.055f, copeOverhang: 0.005f);
            // SW kerbs_0 occupies T in [-6.821, -6.719]; spandrel sits at T in [-7.070, -6.830], sealing into the SW retaining wall.
            wallGen.AddSlopedSpandrel(new Vector2(-58.640f, 48.812f), new Vector2(-61.384f, 51.556f), DeepBot, 2.57f, 5.06f, 0.24f, copingGen, copeH: 0.055f, copeOverhang: 0.005f);

            // --- A. Upper 5.12m South Wall (parallel to C02 NE kerb at T=3.13 -> miter to Z=57.84 -> Houses 20 & 21 -> C03) ---
            Vector2 w0 = new Vector2(-54.27f, 58.70f);
            Vector2 w1 = new Vector2(-53.41f, 57.84f);
            Vector2 w2 = new Vector2(-41.68f, 57.84f);
            Vector2 w3 = new Vector2(-39.32f, 57.84f);
            Vector2 w4 = new Vector2(-39.32f, 58.95f);

            wallGen.AddMiteredWallRun(new[] { w0, w1, w2 }, DeepBot, 5.125f, Thick);
            wallGen.AddWallSegment(w2, w3, 3.40f, 5.125f, Thick);
            wallGen.AddWallSegment(w3, w4, 3.40f, 5.125f, 0.24f);

            copingGen.AddMiteredCopingRun(new[] { w0, w1, w3 }, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(w3, w4, 5.125f, CopeH, 0.30f, endExtend: 0.02f);

            foreach (var px in new[] { -49.28f, -45.50f, -41.68f, -39.38f })
                wallGen.AddPier(new Vector2(px, 57.84f), px <= -41.68f ? DeepBot : 3.40f, 5.125f, 0.48f, copingGen);

            // --- B. Upper 5.12m Gap Wall between C03 east cheek and C04 south-top kerb ---
            Vector2 g0 = new Vector2(-37.48f, 58.95f);
            Vector2 g1 = new Vector2(-37.48f, 57.84f);
            Vector2 g2 = new Vector2(-36.05f, 57.84f);
            Vector2 g3 = new Vector2(-36.05f, 58.30f);

            wallGen.AddWallSegment(g0, g1, 3.40f, 5.125f, 0.24f);
            wallGen.AddWallSegment(g1, g2, 3.40f, 5.125f, Thick);
            wallGen.AddWallSegment(g2, g3, 3.40f, 5.125f, 0.28f);
            copingGen.AddCopingSegment(g0, g1, 5.125f, CopeH, 0.30f, endExtend: 0.02f);
            copingGen.AddCopingSegment(g1, g2, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            wallGen.AddPier(new Vector2(-37.42f, 57.84f), 3.40f, 5.125f, 0.48f, copingGen);
            wallGen.AddPier(g2, 3.40f, 5.125f, 0.48f, copingGen);

            // --- C. East 5.12m Overlook & Cliff Retaining Wall (Screenshots 7 & 8) ---
            Vector2 e0 = new Vector2(-35.92f, 63.02f);
            Vector2 e1 = new Vector2(-30.16f, 63.02f);
            Vector2 e2 = new Vector2(-30.16f, 72.56f);
            Vector2 e3 = new Vector2(-31.72f, 72.56f);

            wallGen.AddWallSegment(new Vector2(-36.12f, 63.02f), e1, DeepBot, 5.125f, Thick);
            wallGen.AddWallSegment(e1, e2, 1.05f, 5.125f, Thick);
            wallGen.AddWallSegment(e2, e3, 1.05f, 5.125f, Thick);

            copingGen.AddCopingSegment(new Vector2(-36.12f, 63.02f), e1, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(e1, e2, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(e2, e3, 5.125f, CopeH, CopeW, endExtend: 0.02f);

            wallGen.AddPier(e0, 4.65f, 5.125f, 0.46f, copingGen);
            wallGen.AddPier(e1, DeepBot, 5.125f, 0.54f, copingGen);
            wallGen.AddPier(new Vector2(-30.16f, 65.52f), DeepBot, 5.125f, 0.52f, copingGen);
            wallGen.AddPier(new Vector2(-30.16f, 69.00f), DeepBot, 5.125f, 0.52f, copingGen);
            wallGen.AddPier(e2, 1.05f, 5.125f, 0.54f, copingGen);

            // --- D. Mid 3.84m Terrace Retaining Walls (Screenshots 2 & 4, flanking Stair_11 at Z=47.2..50.2) ---
            Vector2 m0 = new Vector2(-41.68f, 57.84f);
            Vector2 m1 = new Vector2(-41.68f, 53.84f);
            Vector2 m2 = new Vector2(-39.44f, 51.60f);
            Vector2 m3 = new Vector2(-39.44f, 50.32f);

            wallGen.AddWallSegment(m0, m1, DeepBot, 3.845f, Thick);
            wallGen.AddWallSegment(m1, m2, DeepBot, 3.845f, Thick);
            wallGen.AddWallSegment(m2, m3, DeepBot, 3.845f, Thick);
            copingGen.AddCopingSegment(m0, m1, 3.845f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(m1, m2, 3.845f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(m2, m3, 3.845f, CopeH, CopeW, endExtend: 0.02f);

            wallGen.AddPier(m1, DeepBot, 3.845f, 0.52f, copingGen);
            wallGen.AddPier(m2, DeepBot, 3.845f, 0.52f, copingGen);
            wallGen.AddPier(m3, DeepBot, 3.845f, 0.52f, copingGen);

            Vector2 m4 = new Vector2(-39.44f, 47.08f);
            Vector2 m5 = new Vector2(-39.44f, 45.04f);
            Vector2 m6 = new Vector2(-32.08f, 45.04f);
            Vector2 m7 = new Vector2(-32.08f, 58.15f);

            wallGen.AddWallSegment(m4, m5, DeepBot, 3.845f, Thick);
            wallGen.AddWallSegment(m5, m6, DeepBot, 3.845f, Thick);
            wallGen.AddWallSegment(m6, m7, DeepBot, 3.845f, Thick);
            copingGen.AddCopingSegment(m4, m5, 3.845f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(m5, m6, 3.845f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(m6, m7, 3.845f, CopeH, CopeW, endExtend: 0.02f);

            wallGen.AddPier(m4, DeepBot, 3.845f, 0.52f, copingGen);
            wallGen.AddPier(m5, DeepBot, 3.845f, 0.54f, copingGen);
            wallGen.AddPier(m6, DeepBot, 3.845f, 0.54f, copingGen);
            wallGen.AddPier(new Vector2(-32.08f, 51.60f), DeepBot, 3.845f, 0.52f, copingGen);

            // --- E. SW 5.12m Plateau Cliff & Diagonal Stair Left Retaining Wall (bridging extra_stairs at X=-72.08 to C02) ---
            Vector2 sw0 = new Vector2(-71.80f, 48.62f);
            Vector2 sw1 = new Vector2(-71.80f, 47.92f);
            Vector2 sw2 = new Vector2(-59.62f, 47.92f);
            Vector2 sw3 = new Vector2(-58.81f, 48.73f);
            Vector2 sw4 = new Vector2(-61.54f, 51.46f);
            var swPts = new[] { sw0, sw1, sw2, sw3, sw4 };
            wallGen.AddMiteredWallRun(swPts, DeepBot, 5.125f, Thick);
            copingGen.AddMiteredCopingRun(swPts, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            wallGen.AddPier(new Vector2(-68.20f, 47.92f), DeepBot, 5.125f, 0.54f, copingGen);
            wallGen.AddPier(new Vector2(-63.90f, 47.92f), DeepBot, 5.125f, 0.54f, copingGen);
        }

        static void BuildEastOverlookBalustrade(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen)
        {
            const float BaseY = 5.12f;
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(-35.92f, BaseY, 63.06f), new Vector3(-30.22f, BaseY, 63.06f), segs: 3);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(-30.22f, BaseY, 63.06f), new Vector3(-30.22f, BaseY, 65.50f), segs: 1);
        }

        static void AddBalustradeRun(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to, int segs)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * 0.21f, new Vector3(0.30f, 0.42f, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * 0.45f, new Vector3(0.38f, 0.08f, totalLen), yaw);

            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.50f, new Vector3(0.42f, 1.00f, 0.42f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.05f, new Vector3(0.52f, 0.10f, 0.52f), yaw);
            }

            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.21f);
                Vector3 p1 = from + dir * ((s + 1) * segLen - 0.21f);
                float span = Vector3.Distance(p0, p1);
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.62f, new Vector3(0.05f, 0.05f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 0.96f, new Vector3(0.05f, 0.05f, span), yaw);

                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.26f));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    ironGen.AddBox(pk + Vector3.up * 0.74f, new Vector3(0.03f, 0.48f, 0.03f), yaw);
                }
            }
        }

        static Dictionary<string, Mesh> LoadOriginalReliefMeshByGoName() =>
            FuyukiDistrictUtils.LoadOriginalReliefMeshByGoName(ReliefPrefabPath, ReliefMeshesPath);

        static void WireReliefPrefab(
            Dictionary<string, Mesh> trimmedRelief,
            Mesh wallsMesh, Mesh copingMesh,
            Material wallMat, Material copingMat, Material stepsMat, Material nosingMat, Material groundMat)
        {
            _ = stepsMat; _ = nosingMat; _ = groundMat;
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (trimmedRelief.TryGetValue(mf.gameObject.name, out var tm))
                        mf.sharedMesh = tm;
                }

                var fuyukiRelief = root.transform.Find("FuyukiRelief") ?? root.transform;
                var old = fuyukiRelief.Find("NWRetainingWalls");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("NWRetainingWalls");
                group.transform.SetParent(fuyukiRelief, false);
                FuyukiDistrictUtils.AddNode(group.transform, "walls_nw_retaining", wallsMesh, wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "kerbs_nw_retaining", copingMesh, copingMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ReliefPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireArenaBasePrefab(
            Dictionary<string, Mesh> trimmedArena,
            Mesh paraWallMesh, Mesh ironMesh, Mesh stoneMesh, Mesh woodMesh, Mesh lanternFrameMesh, Mesh lanternGlowMesh,
            Material wallMat, Material ironMat, Material stoneMat, Material woodMat, Material glowMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var kv in trimmedArena)
                {
                    var t = root.transform.Find(kv.Key);
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf))
                        mf.sharedMesh = kv.Value;
                }

                var old = root.transform.Find("NWOverlookPlaza");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("NWOverlookPlaza");
                group.transform.SetParent(root.transform, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NWOverlookBalustradeWall", paraWallMesh, wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NWOverlookBalustradeIron", ironMesh, ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NWOverlookBenchStone", stoneMesh, stoneMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NWOverlookBenchWood", woodMesh, woodMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NWOverlookLanternFrame", lanternFrameMesh, ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NWOverlookLanternGlow", lanternGlowMesh, glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateNWTrees()
        {
            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                bool changed = false;
                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    Vector3 p = tr.transform.localPosition;
                    string n = tr.gameObject.name;
                    if (p.x >= -36.3f && p.x <= -35.2f && p.z >= 58.4f && p.z <= 61.0f)
                    {
                        if (tr.gameObject.activeSelf) { tr.gameObject.SetActive(false); changed = true; }
                    }
                    else if (Mathf.Abs(p.x - (-51.06f)) < 0.4f && Mathf.Abs(p.z - 58.84f) < 0.4f)
                    {
                        if (Mathf.Abs(p.y - 5.08f) > 0.02f)
                        {
                            tr.transform.localPosition = new Vector3(p.x, 5.08f, p.z);
                            changed = true;
                        }
                    }
                    else if (n == "FuyukiTree_tex_370_02_17")
                    {
                        var target = new Vector3(-62.75f, 5.08f, 48.70f);
                        if ((p - target).sqrMagnitude > 1e-4f) { tr.transform.localPosition = target; changed = true; }
                    }
                    else if (n == "FuyukiTree_tex_370_02_16")
                    {
                        var target = new Vector3(-69.06f, 5.08f, 48.68f);
                        if ((p - target).sqrMagnitude > 1e-4f) { tr.transform.localPosition = target; changed = true; }
                    }
                    else if (n == "FuyukiTree_tex_370_02_15")
                    {
                        var target = new Vector3(-59.75f, 2.52f, 46.95f);
                        if ((p - target).sqrMagnitude > 1e-4f) { tr.transform.localPosition = target; changed = true; }
                    }
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
