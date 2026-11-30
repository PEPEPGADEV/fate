using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    public static partial class FuyukiSouthRiverBuilder
    {
        static void BuildCanalAndUpperWalls(
            MeshGen canalWallGen, MeshGen canalCopeGen,
            MeshGen upperWallGen, MeshGen upperCopeGen,
            MeshGen drainCollarGen, MeshGen drainDarkGen,
            MeshGen handrailGen, MeshGen railPostGen)
        {
            const float CanalBot = -0.45f, CanalTop = 1.285f, UpperBot = 0.85f, UpperTop = 2.565f;
            const float Thick = 0.48f, CopeW = 0.56f, CopeH = 0.065f;

            // --- 1. West Lower Canal Wall (X = -0.08, U-recessed around water stairs & orthogonal into West Bridge Abutment) ---
            var wSeg1 = new[] { new Vector2(-0.08f, -24.50f), new Vector2(-0.08f, -7.68f), new Vector2(-2.72f, -7.68f) };
            var wSeg2 = new[] { new Vector2(-2.72f,  -3.68f), new Vector2(-0.08f, -3.68f), new Vector2(-0.08f,  8.64f), new Vector2(-2.72f, 8.64f) };
            var wSeg3 = new[] { new Vector2(-2.72f,  12.64f), new Vector2(-0.08f, 12.64f), new Vector2(-0.08f, 16.24f) };
            foreach (var seg in new[] { wSeg1, wSeg2, wSeg3 })
            {
                canalWallGen.AddMiteredWallRun(seg, CanalBot, CanalTop, Thick);
                canalCopeGen.AddMiteredCopingRun(seg, CanalTop, CopeH, CopeW);
            }

            // --- 2. East Lower Canal Wall (X = +13.04, U-recessed around water stairs & orthogonal 90° return at Z = 16.00) ---
            var eSeg1 = new[] { new Vector2(13.04f, -24.50f), new Vector2(13.04f, -7.68f), new Vector2(15.68f, -7.68f) };
            var eSeg2 = new[] { new Vector2(15.68f,  -3.68f), new Vector2(13.04f, -3.68f), new Vector2(13.04f,  8.64f), new Vector2(15.68f, 8.64f) };
            var eSeg3 = new[] { new Vector2(15.68f,  12.64f), new Vector2(13.04f, 12.64f), new Vector2(13.04f, 16.00f), new Vector2(17.52f, 16.00f) };
            foreach (var seg in new[] { eSeg1, eSeg2, eSeg3 })
            {
                canalWallGen.AddMiteredWallRun(seg, CanalBot, CanalTop, Thick);
                canalCopeGen.AddMiteredCopingRun(seg, CanalTop, CopeH, CopeW);
            }

            // --- 3. Circular Storm-Drain Outfalls (стоки) on both canal walls (matching Screenshot 2) ---
            foreach (float dz in new[] { -14.30f, -0.80f, 4.80f, 14.10f })
            {
                AddStormDrain(drainCollarGen, drainDarkGen, new Vector3(0.16f, 0.72f, dz), dirX: 1f);
                if (dz < 14.5f)
                    AddStormDrain(drainCollarGen, drainDarkGen, new Vector3(12.80f, 0.72f, dz), dirX: -1f);
            }

            // --- 4. Center Steel Handrails on all 8 South River Staircases (matching Screenshot 2) ---
            foreach (float sz in new[] { -5.68f, 10.64f })
            {
                AddStairCenterHandrail(handrailGen, new Vector3(-0.20f, 0.06f, sz), new Vector3(-2.64f, 1.28f, sz));
                AddStairCenterHandrail(handrailGen, new Vector3(13.16f, 0.06f, sz), new Vector3(15.60f, 1.28f, sz));
                AddStairCenterHandrail(handrailGen, new Vector3(-4.56f, 1.28f, sz), new Vector3(-7.44f, 2.56f, sz));
                AddStairCenterHandrail(handrailGen, new Vector3(17.52f, 1.28f, sz), new Vector3(20.40f, 2.56f, sz));
            }

            // --- 5. Upper 1.28 -> 2.56m Retaining Walls (U-recessed around upper stairs) ---
            var wu1 = new[] { new Vector2(-4.56f, -18.50f), new Vector2(-4.56f, -7.68f), new Vector2(-7.52f, -7.68f) };
            var wu2 = new[] { new Vector2(-7.52f,  -3.68f), new Vector2(-4.56f, -3.68f), new Vector2(-4.56f,  8.64f), new Vector2(-7.52f, 8.64f) };
            var wu3 = new[] { new Vector2(-7.52f,  12.64f), new Vector2(-4.56f, 12.64f), new Vector2(-4.56f, 16.24f) };
            var eu1 = new[] { new Vector2(17.52f, -18.50f), new Vector2(17.52f, -7.68f), new Vector2(20.48f, -7.68f) };
            var eu2 = new[] { new Vector2(20.48f,  -3.68f), new Vector2(17.52f, -3.68f), new Vector2(17.52f,  8.64f), new Vector2(20.48f, 8.64f) };
            var eu3 = new[] { new Vector2(20.48f,  12.64f), new Vector2(17.52f, 12.64f), new Vector2(17.52f, 16.22f) };
            foreach (var seg in new[] { wu1, wu2, wu3, eu1, eu2, eu3 })
            {
                upperWallGen.AddMiteredWallRun(seg, UpperBot, UpperTop, Thick);
                upperCopeGen.AddMiteredCopingRun(seg, UpperTop, CopeH, CopeW);
            }

            // --- 6. Central Red Bridge Masonry Abutment Piers & Sidewalk Ramp Retaining Walls (kept strictly under road asphalt) ---
            upperWallGen.AddWallSegment(new Vector2(-0.32f, 16.24f), new Vector2(-0.32f, 25.92f), -0.45f, 3.52f, Thick);
            upperWallGen.AddWallSegment(new Vector2(17.52f, 16.22f), new Vector2(17.52f, 25.92f), -0.45f, 3.52f, Thick);
            foreach (float pz in new[] { 16.24f, 25.92f })
            {
                upperWallGen.AddSlopedWingBlock(new Vector2(-4.56f, pz), new Vector2(-0.32f, pz), -0.45f, 3.32f, 3.56f, Thick, upperCopeGen);
                upperWallGen.AddSlopedWingBlock(new Vector2(17.52f, pz), new Vector2(22.00f, pz), -0.45f, 3.56f, 3.36f, Thick, upperCopeGen);
            }
            upperWallGen.AddBox(new Vector3(-2.40f, 3.12f, 21.08f), new Vector3(4.00f, 0.20f, 9.88f));
            upperWallGen.AddBox(new Vector3(19.72f, 3.12f, 21.07f), new Vector3(4.25f, 0.20f, 9.90f));
            railPostGen.AddBox(new Vector3(-4.48f, 1.80f, 16.16f), new Vector3(0.54f, 3.76f, 0.54f));
            railPostGen.AddBox(new Vector3(-0.24f, 1.60f, 16.16f), new Vector3(0.54f, 4.16f, 0.54f));
            railPostGen.AddBox(new Vector3(17.44f, 1.60f, 16.14f), new Vector3(0.54f, 4.16f, 0.54f));
            railPostGen.AddBox(new Vector3(17.44f, 1.60f, 25.84f), new Vector3(0.54f, 4.16f, 0.54f));

            upperWallGen.AddSlopedWingBlock(new Vector2(-9.60f, 16.32f), new Vector2(-4.56f, 16.26f), yBot: 2.15f, yTop0: 2.58f, yTop1: 3.52f, width: 0.46f, upperCopeGen);
            upperWallGen.AddSlopedWingBlock(new Vector2(17.52f, 16.24f), new Vector2(26.00f, 16.36f), yBot: 2.15f, yTop0: 3.60f, yTop1: 2.62f, width: 0.46f, upperCopeGen);
        }

        static void AddStormDrain(MeshGen collarGen, MeshGen darkGen, Vector3 wallFacePos, float dirX)
        {
            collarGen.AddHorizontalCylinderX(wallFacePos + new Vector3(dirX * 0.04f, 0f, 0f), radius: 0.31f, lengthX: 0.14f, sides: 12);
            darkGen.AddHorizontalCylinderX(wallFacePos + new Vector3(dirX * 0.055f, 0f, 0f), radius: 0.22f, lengthX: 0.13f, sides: 12);
            // Subtle dark spill apron down to waterline
            collarGen.AddBox(wallFacePos + new Vector3(dirX * 0.01f, -0.34f, 0f), new Vector3(0.03f, 0.36f, 0.34f));
        }

        static void AddStairCenterHandrail(MeshGen hg, Vector3 bot, Vector3 top)
        {
            const float railH = 0.78f;
            for (int i = 0; i <= 3; i++)
            {
                Vector3 p = Vector3.Lerp(bot, top, i / 3f);
                hg.AddBox(p + Vector3.up * (railH * 0.5f), new Vector3(0.045f, railH, 0.045f));
            }
            Vector3 a = bot + Vector3.up * railH, b = top + Vector3.up * railH;
            Vector3 d = b - a;
            float len = d.magnitude;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(d.y / len) * Mathf.Rad2Deg;
            hg.AddBox((a + b) * 0.5f, new Vector3(0.05f, 0.05f, len + 0.08f), yawDeg: yaw, tiltDegX: pitch);
        }

        static void BuildSouthBuoyBoom(MeshGen redGen, MeshGen whiteGen, MeshGen cableGen)
        {
            const float bz = -16.00f;
            const float x0 = 0.16f, x1 = 12.80f;

            // Mooring brackets on West & East canal walls + taut boom cable skimming above water
            cableGen.AddBox(new Vector3(x0 + 0.06f, 0.34f, bz), new Vector3(0.16f, 0.22f, 0.22f));
            cableGen.AddBox(new Vector3(x1 - 0.06f, 0.34f, bz), new Vector3(0.16f, 0.22f, 0.22f));
            cableGen.AddBox(new Vector3((x0 + x1) * 0.5f, 0.25f, bz), new Vector3(x1 - x0, 0.045f, 0.045f));

            // 8 alternating red-orange & white floating maritime buoys across the 12.64m channel
            const int count = 8;
            for (int i = 0; i < count; i++)
            {
                float bx = Mathf.Lerp(x0 + 0.95f, x1 - 0.95f, i / (float)(count - 1));
                float bzOff = (i % 2 == 0 ? -0.05f : 0.05f);
                Vector3 pos = new Vector3(bx, 0.02f, bz + bzOff);
                var body = (i % 2 == 0) ? redGen : whiteGen;
                var band = (i % 2 == 0) ? whiteGen : redGen;

                body.AddVerticalCylinder(pos, radius: 0.27f, height: 0.34f, sides: 14);
                band.AddVerticalCylinder(pos + Vector3.up * 0.14f, radius: 0.285f, height: 0.09f, sides: 14);
                body.AddVerticalCylinder(pos + Vector3.up * 0.34f, radius: 0.16f, height: 0.10f, sides: 12);
                cableGen.AddVerticalCylinder(pos + Vector3.up * 0.44f, radius: 0.04f, height: 0.10f, sides: 8);
            }
        }

        static Mesh BuildSouthCanalWaterMesh(string name, float southZ)
        {
            var mg = new MeshGen();
            // Main straight channel Z in [southZ, 16.00], X in [-0.15, 13.15] (butt-joins outskirts_water seamlessly)
            mg.AddQuad(
                new Vector3(-0.15f, WaterY, southZ),
                new Vector3(-0.15f, WaterY, 16.00f),
                new Vector3(13.15f, WaterY, 16.00f),
                new Vector3(13.15f, WaterY, southZ),
                Vector3.up);
            // Orthogonal widening under Red Arch Bridge Z in [16.00, 17.92], X in [-0.20, 17.40] (butt-joins m_water_ti10_000_19_*)
            mg.AddQuad(
                new Vector3(-0.20f, WaterY, 16.00f),
                new Vector3(-0.20f, WaterY, 17.92f),
                new Vector3(17.40f, WaterY, 17.92f),
                new Vector3(17.40f, WaterY, 16.00f),
                Vector3.up);
            return mg.ToMesh(name);
        }

        static (Mesh ground, Mesh fields, float northWaterZ) BuildShapedOutskirtsMeshes()
        {
            var origLookup = FuyukiDistrictUtils.LoadAssetMeshLookup(OutskirtsMeshesPath);
            Mesh outGround = null, outFields = null;
            float northWaterZ = -20.00f;
            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                var fo = root.transform.Find("FuyukiOutskirts");
                if (fo != null)
                {
                    var wt = fo.Find("outskirts_water");
                    if (wt != null && wt.TryGetComponent<MeshFilter>(out var wmf) && wmf.sharedMesh != null)
                    {
                        float maxSouthChannelZ = float.MinValue;
                        foreach (var wv in wmf.sharedMesh.vertices)
                        {
                            Vector3 wp = wt.TransformPoint(wv);
                            if (wp.z < -5.0f && wp.x >= -1.0f && wp.x <= 14.0f && wp.z > maxSouthChannelZ)
                                maxSouthChannelZ = wp.z;
                        }
                        if (maxSouthChannelZ > -40.0f)
                            northWaterZ = maxSouthChannelZ;
                    }

                    var gt = fo.Find("outskirts_ground");
                    if (gt != null && gt.TryGetComponent<MeshFilter>(out var gmf))
                    {
                        var src = FuyukiDistrictUtils.FindOriginalMesh(origLookup, gmf.sharedMesh, OutskirtsMeshesPath, null, "_sr_trimmed", "_sr_shaped");
                        if (src != null && src.isReadable)
                        {
                            outGround = UnityEngine.Object.Instantiate(src);
                            outGround.name = src.name + "_sr_shaped";
                            var v = outGround.vertices;
                            for (int i = 0; i < v.Length; i++)
                            {
                                Vector3 wp = gt.TransformPoint(v[i]);
                                if (wp.z >= -60.0f && wp.z <= -14.0f)
                                {
                                    if (wp.x >= -0.25f && wp.x <= 13.20f)
                                        wp.y = -0.35f;
                                    else if (wp.z >= -24.5f && ((wp.x >= -4.60f && wp.x < -0.25f) || (wp.x > 13.20f && wp.x <= 17.60f)))
                                        wp.y = Mathf.Min(wp.y, QuayY);
                                    v[i] = gt.InverseTransformPoint(wp);
                                }
                            }
                            outGround.vertices = v;
                            outGround.RecalculateNormals();
                            outGround.RecalculateBounds();
                        }
                    }

                    var ft = fo.Find("outskirts_fields");
                    if (ft != null && ft.TryGetComponent<MeshFilter>(out var fmf))
                    {
                        var src = FuyukiDistrictUtils.FindOriginalMesh(origLookup, fmf.sharedMesh, OutskirtsMeshesPath, null, "_sr_trimmed", "_sr_shaped");
                        if (src != null && src.isReadable)
                        {
                            outFields = FuyukiDistrictUtils.TrimMeshOutsideRects(src, ft, src.name + "_sr_trimmed",
                                new[] { Rect.MinMaxRect(-4.80f, -26.00f, 17.80f, -14.00f) }, "_sr_trimmed");
                        }
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return (outGround, outFields, northWaterZ);
        }

        static Dictionary<string, Mesh> BuildTrimmedArenaMeshes(List<Mesh> allMeshes)
        {
            var origArena = FuyukiDistrictUtils.LoadAssetMeshLookup(ArenaMeshesPath);
            var trimmed = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    string n = mf.gameObject.name;
                    if (mf.sharedMesh == null) continue;
                    if (n == "m_water_ti10_000_19_0_0" || n == "m_water_ti10_000_19_-1_0")
                    {
                        var src = FuyukiDistrictUtils.FindOriginalMesh(origArena, mf.sharedMesh, ArenaMeshesPath, null, "_sr_trimmed", "_sr_shaped");
                        if (src != null && src.isReadable)
                        {
                            var boxes = n == "m_water_ti10_000_19_0_0"
                                ? new[] { Rect.MinMaxRect(-5.0f, -5.0f, 22.0f, 17.92f), Rect.MinMaxRect(17.30f, 16.00f, 22.50f, 26.00f) }
                                : new[] { Rect.MinMaxRect(-5.0f, -5.0f, 22.0f, 17.92f) };
                            var tm = FuyukiDistrictUtils.TrimMeshOutsideRects(src, mf.transform, n + "_sr_trimmed", boxes, "_sr_trimmed");
                            trimmed[n] = tm;
                            allMeshes.Add(tm);
                        }
                    }
                    else if (n == "m_lilypad_ti10_01_86_0_0" || n == "m_lilyflowers_ti10_01_123_0_0")
                    {
                        var src = FuyukiDistrictUtils.FindOriginalMesh(origArena, mf.sharedMesh, ArenaMeshesPath, null, "_sr_trimmed", "_sr_shaped");
                        var lilyBoxes = new[] { RiverFoliageTrimBoxes[0], Rect.MinMaxRect(17.20f, 16.00f, 22.50f, 26.00f) };
                        if (src != null && src.isReadable && FuyukiDistrictUtils.HasTrianglesInRects(src, mf.transform, lilyBoxes))
                        {
                            var tm = FuyukiDistrictUtils.TrimMeshOutsideRects(src, mf.transform, n + "_sr_trimmed", lilyBoxes, "_sr_trimmed");
                            trimmed[n] = tm;
                            allMeshes.Add(tm);
                        }
                    }
                    else if (IsRiverWeedProp(n))
                    {
                        var src = FuyukiDistrictUtils.FindOriginalMesh(origArena, mf.sharedMesh, ArenaMeshesPath, null, "_sr_trimmed", "_sr_shaped");
                        if (src != null && src.isReadable && FuyukiDistrictUtils.HasTrianglesInRects(src, mf.transform, RiverFoliageTrimBoxes))
                        {
                            var tm = FuyukiDistrictUtils.TrimMeshOutsideRects(src, mf.transform, n + "_sr_trimmed", RiverFoliageTrimBoxes, "_sr_trimmed");
                            trimmed[n] = tm;
                            allMeshes.Add(tm);
                        }
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return trimmed;
        }

        static bool IsRiverWeedProp(string n) =>
            (n.EndsWith("_-1_0", StringComparison.Ordinal) || n.EndsWith("_-1_-1", StringComparison.Ordinal) || n.EndsWith("_0_0", StringComparison.Ordinal) || n.EndsWith("_0_-1", StringComparison.Ordinal))
            && (n.StartsWith("m_campfire_rocks", StringComparison.Ordinal)
                || n.StartsWith("m_journey_ivy", StringComparison.Ordinal)
                || n.StartsWith("m_tree_oak_leaves", StringComparison.Ordinal)
                || n.StartsWith("m_bush_", StringComparison.Ordinal)
                || n.StartsWith("m_flowers_", StringComparison.Ordinal)
                || n.StartsWith("m_plants", StringComparison.Ordinal)
                || n.StartsWith("m_petals_", StringComparison.Ordinal)
                || n.StartsWith("m_leaves_", StringComparison.Ordinal)
                || n.StartsWith("m_grass_clump", StringComparison.Ordinal)
                || n.StartsWith("m_lily", StringComparison.Ordinal));

        static void WireRiverPrefab(
            List<Mesh> meshes,
            Material canalWallMat, Material canalCopeMat, Material stoneWallMat, Material stoneCopeMat,
            Material drainColMat, Material drainDarkMat, Material railPostMat, Material railBarMat,
            Material handrailMat, Material buoyRedMat, Material buoyWhiteMat, Material glowMat,
            Material bridgeDeckMat, Material woodMat, Material bushMat, Material fernMat,
            Material blossomMat, Material wildflowerMat)
        {
            var root = PrefabUtility.LoadPrefabContents(RiverPrefabPath);
            try
            {
                var fr = root.transform.Find("FuyukiRiver") ?? root.transform;
                var old = fr.Find("SouthCanalExtension");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var g = new GameObject("SouthCanalExtension");
                g.transform.SetParent(fr, false);

                FuyukiDistrictUtils.AddNode(g.transform, "sr_canal_walls", meshes[0], canalWallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_canal_coping", meshes[1], canalCopeMat != null ? canalCopeMat : stoneCopeMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_upper_walls", meshes[2], stoneWallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_upper_coping", meshes[3], stoneCopeMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_drain_collars", meshes[4], drainColMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_drain_bores", meshes[5], drainDarkMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_rail_posts", meshes[6], railPostMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_rail_bars", meshes[7], railBarMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_stair_handrails", meshes[8], handrailMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_buoys_red", meshes[9], buoyRedMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_buoys_white", meshes[10], buoyWhiteMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_lantern_frames", meshes[11], railBarMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_lantern_glow", meshes[12], glowMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_footbridge_deck", meshes[13], bridgeDeckMat, MapSurfaceKind.WalkableGround, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_quay_wood", meshes[14], woodMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_planter_bushes", meshes[15], bushMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_planter_ferns", meshes[16], fernMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_planter_blossom", meshes[17], blossomMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "sr_planter_wildflowers", meshes[18], wildflowerMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, RiverPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireOutskirtsPrefab(Mesh outGround, Mesh outFields)
        {
            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                var fo = root.transform.Find("FuyukiOutskirts");
                if (fo != null)
                {
                    if (outGround != null)
                    {
                        var gt = fo.Find("outskirts_ground");
                        if (gt != null && gt.TryGetComponent<MeshFilter>(out var gmf)) gmf.sharedMesh = outGround;
                    }
                    if (outFields != null)
                    {
                        var ft = fo.Find("outskirts_fields");
                        if (ft != null && ft.TryGetComponent<MeshFilter>(out var fmf)) fmf.sharedMesh = outFields;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, OutskirtsPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireArenaBasePrefab(Dictionary<string, Mesh> trimmedArena, Mesh waterMesh, Material waterMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var nm in LegacyRiverPropsToDisable)
                {
                    var t = root.transform.Find(nm);
                    if (t != null) t.gameObject.SetActive(false);
                }
                foreach (var kv in trimmedArena)
                {
                    var t = root.transform.Find(kv.Key);
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf)) mf.sharedMesh = kv.Value;
                }

                var old = root.transform.Find("SouthCanalWater");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                FuyukiDistrictUtils.AddNode(root.transform, "SouthCanalWater", waterMesh, waterMat, MapSurfaceKind.Water, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
