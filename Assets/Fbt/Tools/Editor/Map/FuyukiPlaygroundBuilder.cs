using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    /// <summary>
    /// Builds a Japanese neighborhood playground (jidou kouen) on the South Canal / Fountain plaza
    /// (X in [21.1, 29.4], Z in [-2.4, +1.8], Y = 2.56m): safety rubber mat &amp; low granite curb,
    /// low tubular park rail, two-seat A-frame swing set, side-profile stainless-steel slide,
    /// tubular jungle gym climbing cube, cedar sandbox with mounds &amp; toy buckets, seesaw,
    /// spring rider, Japanese park drinking fountain, and a compact corner lantern post.
    /// Non-destructive: only writes its own mesh library, materials, and the single
    /// <c>SouthPlazaPlayground</c> child under <c>ArenaBase.prefab</c>.
    /// </summary>
    public static class FuyukiPlaygroundBuilder
    {
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string PlaygroundMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiPlayground_meshes.asset";
        public const string GroupName = "SouthPlazaPlayground";

        const string CurbMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string StoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        const string WoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";
        const string RedMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_container_red.mat";
        const string BlueMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_container_blue.mat";
        const string YellowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_port_yellow.mat";
        const string CyanMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_pipe_cyan.mat";
        const string WhiteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_buoy_white.mat";
        const string DarkSteelMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_dark_steel.mat";
        const string GlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";

        const string MatAccentPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_playground_turf.mat";
        const string SandMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_playground_sand.mat";
        const string SlideSteelMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_playground_steel.mat";

        const float GroundY = 2.56f;
        const float MatTopY = GroundY;
        const float MinX = 21.10f;
        const float MaxX = 29.40f;
        const float MinZ = -2.40f;
        const float MaxZ = 1.80f;

        [MenuItem("Fbt/Map/Rebuild South Plaza Playground")]
        public static void Rebuild()
        {
            var curbMat = AssetDatabase.LoadAssetAtPath<Material>(CurbMatPath);
            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>(StoneMatPath);
            var woodMat = FuyukiDistrictUtils.EnsureMaterial(WoodMatPath, new Color(0.46f, 0.30f, 0.18f), 0f, 0.25f);
            var redMat = AssetDatabase.LoadAssetAtPath<Material>(RedMatPath);
            var blueMat = AssetDatabase.LoadAssetAtPath<Material>(BlueMatPath);
            var yellowMat = AssetDatabase.LoadAssetAtPath<Material>(YellowMatPath);
            var cyanMat = AssetDatabase.LoadAssetAtPath<Material>(CyanMatPath);
            var whiteMat = AssetDatabase.LoadAssetAtPath<Material>(WhiteMatPath);
            var darkSteelMat = AssetDatabase.LoadAssetAtPath<Material>(DarkSteelMatPath);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(GlowMatPath);

            var turfMat = FuyukiDistrictUtils.EnsureMaterial(MatAccentPath, new Color(0.36f, 0.54f, 0.38f), 0f, 0.08f);
            var sandMat = FuyukiDistrictUtils.EnsureMaterial(SandMatPath, new Color(0.84f, 0.76f, 0.59f), 0f, 0.05f);
            var steelMat = FuyukiDistrictUtils.EnsureMaterial(SlideSteelMatPath, new Color(0.80f, 0.83f, 0.87f), 0.84f, 0.80f);

            if (curbMat == null || stoneMat == null || redMat == null || blueMat == null
                || yellowMat == null || cyanMat == null || whiteMat == null || darkSteelMat == null || glowMat == null)
            {
                Debug.LogError("FuyukiPlaygroundBuilder: missing base Fuyuki materials.");
                return;
            }

            // Walkable / Ignored ground & sandbox layers
            var turfGen = new MeshGen();
            var curbGen = new MeshGen();
            var sandGen = new MeshGen();
            var sandboxWoodGen = new MeshGen();
            var toyRedGen = new MeshGen();
            var toyBlueGen = new MeshGen();

            // Small-obstacle equipment layers (NavDashPassable, IsOccluder = false)
            var obsBlueGen = new MeshGen();
            var obsRedGen = new MeshGen();
            var obsYellowGen = new MeshGen();
            var obsCyanGen = new MeshGen();
            var obsWhiteGen = new MeshGen();
            var obsWoodGen = new MeshGen();
            var obsDarkSteelGen = new MeshGen();
            var obsSteelGen = new MeshGen();
            var obsStoneGen = new MeshGen();
            var obsGlowGen = new MeshGen();

            BuildGroundAndCurb(turfGen, curbGen);
            BuildPerimeterRail(obsWhiteGen, obsYellowGen);
            BuildSwingSet(obsBlueGen, obsYellowGen, obsWoodGen, obsDarkSteelGen, new Vector3(22.65f, MatTopY, 0.62f));
            BuildSlide(obsRedGen, obsYellowGen, obsSteelGen, obsWoodGen, new Vector3(25.45f, MatTopY, 0.58f), yawDeg: -4f);
            BuildJungleGym(obsBlueGen, obsYellowGen, obsRedGen, obsCyanGen, new Vector3(28.32f, MatTopY, 0.68f), yawDeg: 6f);
            BuildSandbox(sandboxWoodGen, sandGen, toyRedGen, toyBlueGen, new Vector3(22.85f, MatTopY, -1.35f));
            BuildSeesaw(obsBlueGen, obsYellowGen, obsRedGen, obsWoodGen, obsDarkSteelGen, new Vector3(27.80f, MatTopY, -1.32f), yawDeg: 4f);
            BuildSpringRider(obsDarkSteelGen, obsRedGen, obsYellowGen, obsWhiteGen, obsWoodGen, new Vector3(25.25f, MatTopY, -1.45f), yawDeg: -14f);
            BuildDrinkingFountain(obsStoneGen, obsSteelGen, new Vector3(21.46f, MatTopY, -0.32f));
            FuyukiDistrictUtils.BuildLanternPost(obsDarkSteelGen, obsGlowGen, new Vector3(29.75f, GroundY, 1.72f), compact: true);

            // Note: CreateAsset renames meshes[0] to the asset file name ("FuyukiPlayground_meshes"),
            // so give meshes[0] that exact name for deterministic lookup.
            var meshes = new List<Mesh>
            {
                curbGen.ToMesh("FuyukiPlayground_meshes"),
                turfGen.ToMesh("pg_turf"),
                sandGen.ToMesh("pg_sand"),
                sandboxWoodGen.ToMesh("pg_sandbox_wood"),
                toyRedGen.ToMesh("pg_toy_red"),
                toyBlueGen.ToMesh("pg_toy_blue"),
                obsBlueGen.ToMesh("pg_obs_blue"),
                obsRedGen.ToMesh("pg_obs_red"),
                obsYellowGen.ToMesh("pg_obs_yellow"),
                obsCyanGen.ToMesh("pg_obs_cyan"),
                obsWhiteGen.ToMesh("pg_obs_white"),
                obsWoodGen.ToMesh("pg_obs_wood"),
                obsDarkSteelGen.ToMesh("pg_obs_darksteel"),
                obsSteelGen.ToMesh("pg_obs_steel"),
                obsStoneGen.ToMesh("pg_obs_stone"),
                obsGlowGen.ToMesh("pg_obs_glow"),
            };

            FuyukiDistrictUtils.SaveMeshLibrary(PlaygroundMeshesPath, meshes.ToArray());
            var saved = FuyukiDistrictUtils.LoadAssetMeshLookup(PlaygroundMeshesPath);

            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                var existing = root.transform.Find(GroupName);
                if (existing != null)
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);

                var group = new GameObject(GroupName);
                group.transform.SetParent(root.transform, false);

                // Walkable / Ignored surfaces & sandbox
                AddSaved(group.transform, saved, "SouthPlayground_Curb", "FuyukiPlayground_meshes", curbMat, MapSurfaceKind.Ignored);
                AddSaved(group.transform, saved, "SouthPlayground_Turf", "pg_turf", turfMat, MapSurfaceKind.Ignored);
                AddSaved(group.transform, saved, "SouthPlayground_Sand", "pg_sand", sandMat, MapSurfaceKind.Ignored);
                AddSaved(group.transform, saved, "SouthPlayground_SandboxWood", "pg_sandbox_wood", woodMat, MapSurfaceKind.Ignored);
                AddSaved(group.transform, saved, "SouthPlayground_ToyRed", "pg_toy_red", redMat, MapSurfaceKind.Ignored);
                AddSaved(group.transform, saved, "SouthPlayground_ToyBlue", "pg_toy_blue", blueMat, MapSurfaceKind.Ignored);

                // Equipment obstacles (NavDashPassable via SouthPlaygroundObs_* prefix, non-occluding)
                AddSaved(group.transform, saved, "SouthPlaygroundObs_Blue", "pg_obs_blue", blueMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlaygroundObs_Red", "pg_obs_red", redMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlaygroundObs_Yellow", "pg_obs_yellow", yellowMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlaygroundObs_Cyan", "pg_obs_cyan", cyanMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlaygroundObs_White", "pg_obs_white", whiteMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlaygroundObs_Wood", "pg_obs_wood", woodMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlaygroundObs_DarkSteel", "pg_obs_darksteel", darkSteelMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlaygroundObs_Steel", "pg_obs_steel", steelMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlaygroundObs_Stone", "pg_obs_stone", stoneMat, MapSurfaceKind.Obstacle);
                AddSaved(group.transform, saved, "SouthPlayground_LanternGlow", "pg_obs_glow", glowMat, MapSurfaceKind.Ignored);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"FuyukiPlaygroundBuilder: rebuilt {GroupName} in {ArenaBasePrefabPath}.");
        }

        static void AddSaved(Transform parent, Dictionary<string, Mesh> saved, string goName, string meshKey, Material mat, MapSurfaceKind role)
        {
            if (saved.TryGetValue(meshKey, out var mesh) && mesh != null && mesh.vertexCount > 0)
                FuyukiDistrictUtils.AddNode(parent, goName, mesh, mat, role, isOccluder: false);
        }

        static void BuildGroundAndCurb(MeshGen turfGen, MeshGen curbGen)
        {
            // Soft safety turf pads under the swing set and jungle gym (sunk slightly below 2.56m, top 2.58m)
            float padTop = GroundY + 0.022f;
            float padBot = GroundY - 0.01f;
            float padY = (padBot + padTop) * 0.5f;
            float padH = padTop - padBot;
            turfGen.AddBox(new Vector3(22.65f, padY, 0.62f), new Vector3(2.85f, padH, 1.85f));
            turfGen.AddBox(new Vector3(28.32f, padY, 0.68f), new Vector3(1.85f, padH, 1.80f));

            // Low granite curb framing north, east, and flanking the wide south/west entrances
            float curbBot = GroundY - 0.02f;
            float curbTop = GroundY + 0.09f;
            float cw = 0.14f;

            // North + East continuous L-curb
            curbGen.AddMiteredWallRun(
                new[]
                {
                    new Vector2(MinX, MaxZ),
                    new Vector2(MaxX, MaxZ),
                    new Vector2(MaxX, MinZ),
                },
                curbBot, curbTop, cw);

            // NW short vertical segment down to west entrance
            curbGen.AddWallSegment(new Vector2(MinX, MaxZ), new Vector2(MinX, 0.35f), curbBot, curbTop, cw);

            // SW corner L-curb flanking south entrance
            curbGen.AddMiteredWallRun(
                new[]
                {
                    new Vector2(MinX, -1.05f),
                    new Vector2(MinX, MinZ),
                    new Vector2(24.05f, MinZ),
                },
                curbBot, curbTop, cw);

            // SE short segment flanking south entrance
            curbGen.AddWallSegment(new Vector2(26.55f, MinZ), new Vector2(MaxX, MinZ), curbBot, curbTop, cw);
        }

        static void BuildPerimeterRail(MeshGen whiteGen, MeshGen yellowGen)
        {
            // Classic Japanese low tubular park safety rail (0.55m tall) along north, east, and front corners
            BuildRailRun(whiteGen, yellowGen, new Vector2(MinX + 0.12f, MaxZ - 0.08f), new Vector2(MaxX - 0.12f, MaxZ - 0.08f), 7);
            BuildRailRun(whiteGen, yellowGen, new Vector2(MaxX - 0.08f, MaxZ - 0.12f), new Vector2(MaxX - 0.08f, MinZ + 0.12f), 3);
            BuildRailRun(whiteGen, yellowGen, new Vector2(MinX + 0.12f, MinZ + 0.08f), new Vector2(23.95f, MinZ + 0.08f), 2);
            BuildRailRun(whiteGen, yellowGen, new Vector2(26.65f, MinZ + 0.08f), new Vector2(MaxX - 0.12f, MinZ + 0.08f), 2);
        }

        static void BuildRailRun(MeshGen whiteGen, MeshGen yellowGen, Vector2 a, Vector2 b, int spans)
        {
            float topY = MatTopY + 0.55f;
            float midY = MatTopY + 0.30f;
            float postR = 0.030f;
            float railR = 0.024f;

            for (int i = 0; i <= spans; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)spans);
                whiteGen.AddVerticalCylinder(new Vector3(p.x, MatTopY, p.y), postR, topY - MatTopY, 8);
                yellowGen.AddVerticalCylinder(new Vector3(p.x, topY - 0.02f, p.y), postR + 0.008f, 0.055f, 8);
            }
            AddRod(yellowGen, new Vector3(a.x, topY, a.y), new Vector3(b.x, topY, b.y), railR, 8);
            AddRod(whiteGen, new Vector3(a.x, midY, a.y), new Vector3(b.x, midY, b.y), railR * 0.85f, 8);
        }

        static void BuildSwingSet(MeshGen blueGen, MeshGen yellowGen, MeshGen woodGen, MeshGen darkSteelGen, Vector3 center)
        {
            float halfW = 1.15f;
            float topY = center.y + 2.10f;
            float legSpreadZ = 0.54f;
            float pipeR = 0.044f;

            foreach (float sx in new[] { -halfW, halfW })
            {
                Vector3 top = new Vector3(center.x + sx, topY, center.z);
                Vector3 fBot = new Vector3(center.x + sx * 1.04f, center.y, center.z - legSpreadZ);
                Vector3 bBot = new Vector3(center.x + sx * 1.04f, center.y, center.z + legSpreadZ);

                AddRod(blueGen, fBot, top, pipeR, 10);
                AddRod(blueGen, bBot, top, pipeR, 10);

                Vector3 fMid = Vector3.Lerp(fBot, top, 0.36f);
                Vector3 bMid = Vector3.Lerp(bBot, top, 0.36f);
                AddRod(blueGen, fMid, bMid, pipeR * 0.72f, 8);

                darkSteelGen.AddVerticalCylinder(fBot, 0.075f, 0.04f, 8);
                darkSteelGen.AddVerticalCylinder(bBot, 0.075f, 0.04f, 8);

                yellowGen.AddHorizontalCylinderX(top, pipeR + 0.022f, 0.16f, 10);
            }

            Vector3 beamL = new Vector3(center.x - halfW - 0.12f, topY, center.z);
            Vector3 beamR = new Vector3(center.x + halfW + 0.12f, topY, center.z);
            AddRod(blueGen, beamL, beamR, pipeR + 0.006f, 10);

            BuildSwingSeat(yellowGen, woodGen, darkSteelGen, new Vector3(center.x - 0.48f, topY, center.z), swingAngleDeg: 0f);
            BuildSwingSeat(yellowGen, woodGen, darkSteelGen, new Vector3(center.x + 0.48f, topY, center.z), swingAngleDeg: 10f);
        }

        static void BuildSwingSeat(MeshGen yellowGen, MeshGen woodGen, MeshGen darkSteelGen, Vector3 pivot, float swingAngleDeg)
        {
            float chainLen = 1.58f;
            float seatW = 0.48f;
            float halfSeatW = seatW * 0.5f - 0.04f;
            float rad = swingAngleDeg * Mathf.Deg2Rad;
            Vector3 swingDir = new Vector3(0f, -Mathf.Cos(rad), -Mathf.Sin(rad));

            foreach (float sx in new[] { -halfSeatW, halfSeatW })
            {
                Vector3 top = pivot + new Vector3(sx, 0f, 0f);
                Vector3 bot = top + swingDir * chainLen;
                yellowGen.AddHorizontalCylinderX(top, 0.062f, 0.055f, 8);
                AddRod(darkSteelGen, top, bot, 0.014f, 6);
                AddRod(yellowGen, Vector3.Lerp(top, bot, 0.72f), bot, 0.020f, 6);
            }

            Vector3 seatPos = pivot + swingDir * chainLen;
            woodGen.AddBox(seatPos, new Vector3(seatW, 0.045f, 0.22f), yawDeg: 0f, tiltDegX: -swingAngleDeg);
        }

        static void BuildSlide(MeshGen redGen, MeshGen yellowGen, MeshGen steelGen, MeshGen woodGen, Vector3 center, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 P(float lx, float ly, float lz) => center + rot * new Vector3(lx, ly, lz);

            float platY = 1.32f;
            float platX0 = -0.68f;
            float platX1 = -0.10f;
            float halfW = 0.30f;
            float guardY = platY + 0.62f;
            float pipeR = 0.032f;

            foreach (float px in new[] { platX0, platX1 })
            foreach (float pz in new[] { -halfW, halfW })
                AddRod(redGen, P(px, 0f, pz), P(px, guardY, pz), pipeR, 8);

            woodGen.AddBox(P((platX0 + platX1) * 0.5f, platY - 0.025f, 0f), new Vector3(platX1 - platX0, 0.05f, halfW * 2f), yawDeg);

            foreach (float pz in new[] { -halfW, halfW })
            {
                AddRod(redGen, P(platX0, guardY, pz), P(platX1, guardY, pz), pipeR * 0.9f, 8);
                AddRod(yellowGen, P(platX0, platY + 0.32f, pz), P(platX1, platY + 0.32f, pz), pipeR * 0.75f, 8);
            }
            AddRod(yellowGen, P(platX1, guardY, -halfW), P(platX1, guardY, halfW), pipeR * 0.85f, 8);

            float ladXBot = -1.20f;
            foreach (float pz in new[] { -halfW, halfW })
            {
                AddRod(redGen, P(ladXBot, 0f, pz), P(platX0, platY, pz), pipeR * 0.95f, 8);
                AddRod(redGen, P(ladXBot, 0.58f, pz), P(platX0, guardY, pz), pipeR * 0.8f, 8);
                AddRod(redGen, P(ladXBot, 0f, pz), P(ladXBot, 0.58f, pz), pipeR * 0.8f, 8);
            }

            int steps = 5;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)(steps + 1);
                float sx = Mathf.Lerp(ladXBot, platX0, t);
                float sy = Mathf.Lerp(0f, platY, t);
                yellowGen.AddBox(P(sx, sy, 0f), new Vector3(0.11f, 0.032f, halfW * 1.92f), yawDeg);
            }

            // Smooth curved stainless steel chute descending east (x = -0.12 -> +1.34)
            var chutePts = new (float x, float y)[]
            {
                (-0.12f, platY),
                ( 0.14f, platY - 0.12f),
                ( 0.54f, 0.74f),
                ( 0.92f, 0.38f),
                ( 1.15f, 0.25f),
                ( 1.34f, 0.23f),
            };

            float chuteHalfW = halfW - 0.03f;
            float sideWallH = 0.16f;
            float bedThick = 0.035f;

            for (int i = 0; i < chutePts.Length - 1; i++)
            {
                Vector3 a0 = P(chutePts[i].x, chutePts[i].y, -chuteHalfW);
                Vector3 a1 = P(chutePts[i].x, chutePts[i].y,  chuteHalfW);
                Vector3 b0 = P(chutePts[i + 1].x, chutePts[i + 1].y, -chuteHalfW);
                Vector3 b1 = P(chutePts[i + 1].x, chutePts[i + 1].y,  chuteHalfW);

                Vector3 nTop = Vector3.Cross(b0 - a0, a1 - a0).normalized;
                if (nTop.y < 0f) nTop = -nTop;

                steelGen.AddQuad(a0, b0, b1, a1, nTop);
                Vector3 off = Vector3.down * bedThick;
                steelGen.AddQuad(a0 + off, a1 + off, b1 + off, b0 + off, -nTop);

                foreach (float sz in new[] { -chuteHalfW, chuteHalfW })
                {
                    Vector3 sA = P(chutePts[i].x, chutePts[i].y + sideWallH * 0.45f, sz);
                    Vector3 sB = P(chutePts[i + 1].x, chutePts[i + 1].y + sideWallH * 0.45f, sz);
                    AddSlopedSideWall(yellowGen, sA, sB, 0.045f, sideWallH, rot * Vector3.forward);
                }
            }

            foreach (float sz in new[] { -chuteHalfW, chuteHalfW })
                AddRod(redGen, P(1.20f, 0f, sz), P(1.20f, 0.24f, sz), pipeR * 0.85f, 8);
            AddRod(redGen, P(1.20f, 0.20f, -chuteHalfW), P(1.20f, 0.20f, chuteHalfW), pipeR * 0.8f, 8);
        }

        static void AddSlopedSideWall(MeshGen gen, Vector3 a, Vector3 b, float thickness, float height, Vector3 sideAxis)
        {
            Vector3 fwd = (b - a).normalized;
            Vector3 right = sideAxis.normalized * (thickness * 0.5f);
            Vector3 up = Vector3.up * (height * 0.5f);

            Vector3 aBL = a - right - up, aBR = a + right - up, aTL = a - right + up, aTR = a + right + up;
            Vector3 bBL = b - right - up, bBR = b + right - up, bTL = b - right + up, bTR = b + right + up;

            Vector3 nRight = sideAxis.normalized;
            Vector3 nTop = Vector3.Cross(fwd, nRight).normalized;
            if (nTop.y < 0f) nTop = -nTop;

            gen.AddQuad(aTL, bTL, bTR, aTR, nTop);
            gen.AddQuad(aBL, aBR, bBR, bBL, -nTop);
            gen.AddQuad(aBR, aTR, bTR, bBR, nRight);
            gen.AddQuad(aBL, bBL, bTL, aTL, -nRight);
            gen.AddQuad(aBL, aTL, aTR, aBR, -fwd);
            gen.AddQuad(bBL, bBR, bTR, bTL, fwd);
        }

        static void BuildJungleGym(MeshGen blueGen, MeshGen yellowGen, MeshGen redGen, MeshGen cyanGen, Vector3 center, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 P(float lx, float ly, float lz) => center + rot * new Vector3(lx, ly, lz);

            float step = 0.68f;
            float height = 1.46f;
            float r = 0.025f;
            float[] xs = { -step, 0f, step };
            float[] zs = { -step, 0f, step };
            float[] ys = { 0.48f, 0.97f, height };

            for (int ix = 0; ix < 3; ix++)
            for (int iz = 0; iz < 3; iz++)
            {
                bool corner = (ix == 0 || ix == 2) && (iz == 0 || iz == 2);
                bool middle = ix == 1 && iz == 1;
                MeshGen target = corner ? blueGen : (middle ? cyanGen : yellowGen);
                AddRod(target, P(xs[ix], 0f, zs[iz]), P(xs[ix], height, zs[iz]), r, 8);
            }

            for (int iy = 0; iy < 3; iy++)
            {
                float y = ys[iy];
                MeshGen tierGen = iy == 0 ? cyanGen : (iy == 1 ? yellowGen : redGen);
                for (int iz = 0; iz < 3; iz++)
                    AddRod(tierGen, P(xs[0], y, zs[iz]), P(xs[2], y, zs[iz]), r * 0.9f, 8);
                for (int ix = 0; ix < 3; ix++)
                    AddRod(tierGen, P(xs[ix], y, zs[0]), P(xs[ix], y, zs[2]), r * 0.9f, 8);
            }
        }

        static void BuildSandbox(MeshGen woodGen, MeshGen sandGen, MeshGen toyRedGen, MeshGen toyBlueGen, Vector3 center)
        {
            float w = 2.36f;
            float d = 1.32f;
            float hw = w * 0.5f;
            float hd = d * 0.5f;
            float wallH = 0.22f;
            float thick = 0.16f;

            woodGen.AddMiteredWallRun(
                new[]
                {
                    new Vector2(center.x - hw, center.z - hd),
                    new Vector2(center.x + hw, center.z - hd),
                    new Vector2(center.x + hw, center.z + hd),
                    new Vector2(center.x - hw, center.z + hd),
                    new Vector2(center.x - hw, center.z - hd),
                },
                center.y - 0.02f, center.y + wallH, thick);

            // Flush corner sitting pads inside the four corners
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                woodGen.AddBox(
                    new Vector3(center.x + sx * (hw - 0.14f), center.y + wallH + 0.015f, center.z + sz * (hd - 0.14f)),
                    new Vector3(0.32f, 0.032f, 0.32f));
            }

            float sandH = 0.15f;
            sandGen.AddBox(
                new Vector3(center.x, center.y + sandH * 0.5f, center.z),
                new Vector3(w - thick * 1.05f, sandH, d - thick * 1.05f));

            // Smooth low sand mounds (16-sided)
            sandGen.AddTaperedCylinder(new Vector3(center.x - 0.45f, center.y + sandH - 0.01f, center.z + 0.08f), 0.44f, 0.16f, 0.11f, 16);
            sandGen.AddTaperedCylinder(new Vector3(center.x + 0.52f, center.y + sandH - 0.01f, center.z - 0.12f), 0.36f, 0.13f, 0.09f, 16);

            // Colorful toy buckets + sand shovel
            toyRedGen.AddTaperedCylinder(new Vector3(center.x - 0.24f, center.y + sandH, center.z - 0.18f), 0.075f, 0.105f, 0.17f, 12);
            toyBlueGen.AddTaperedCylinder(new Vector3(center.x + 0.28f, center.y + sandH, center.z + 0.20f), 0.07f, 0.095f, 0.15f, 12);
            AddRod(toyRedGen,
                new Vector3(center.x - 0.54f, center.y + sandH + 0.05f, center.z + 0.12f),
                new Vector3(center.x - 0.68f, center.y + sandH + 0.29f, center.z + 0.20f),
                0.016f, 6);
        }

        static void BuildSeesaw(MeshGen blueGen, MeshGen yellowGen, MeshGen redGen, MeshGen woodGen, MeshGen darkSteelGen, Vector3 center, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 P(float lx, float ly, float lz) => center + rot * new Vector3(lx, ly, lz);

            float pivotY = 0.42f;
            float tiltDeg = 9f;
            float rad = tiltDeg * Mathf.Deg2Rad;
            float halfLen = 1.08f;

            foreach (float sz in new[] { -0.17f, 0.17f })
            {
                AddRod(blueGen, P(-0.18f, 0f, sz), P(0f, pivotY, sz), 0.032f, 8);
                AddRod(blueGen, P( 0.18f, 0f, sz), P(0f, pivotY, sz), 0.032f, 8);
            }
            AddRod(darkSteelGen, P(0f, pivotY, -0.22f), P(0f, pivotY, 0.22f), 0.028f, 8);

            darkSteelGen.AddVerticalCylinder(P(-0.96f, 0f, 0f), 0.12f, 0.07f, 10);
            darkSteelGen.AddVerticalCylinder(P( 0.96f, 0f, 0f), 0.12f, 0.07f, 10);

            woodGen.AddBox(P(0f, pivotY + 0.045f, 0f), new Vector3(halfLen * 2f, 0.055f, 0.26f), yawDeg: yawDeg, tiltDegZ: tiltDeg);

            foreach (float dir in new[] { -1f, 1f })
            {
                float sx = dir * 0.84f;
                float sy = pivotY + 0.045f + sx * Mathf.Sin(rad);
                yellowGen.AddBox(P(sx, sy + 0.035f, 0f), new Vector3(0.32f, 0.032f, 0.28f), yawDeg: yawDeg, tiltDegZ: tiltDeg);

                float hx = dir * 0.56f;
                float hy = pivotY + 0.05f + hx * Mathf.Sin(rad);
                Vector3 upDir = rot * new Vector3(-Mathf.Sin(rad), Mathf.Cos(rad), 0f);
                Vector3 bL = P(hx, hy, -0.10f);
                Vector3 bR = P(hx, hy,  0.10f);
                Vector3 tL = bL + upDir * 0.22f;
                Vector3 tR = bR + upDir * 0.22f;
                AddRod(redGen, bL, tL, 0.018f, 6);
                AddRod(redGen, bR, tR, 0.018f, 6);
                AddRod(redGen, tL, tR, 0.018f, 6);
            }
        }

        static void BuildSpringRider(MeshGen darkSteelGen, MeshGen redGen, MeshGen yellowGen, MeshGen whiteGen, MeshGen woodGen, Vector3 center, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 P(float lx, float ly, float lz) => center + rot * new Vector3(lx, ly, lz);

            darkSteelGen.AddVerticalCylinder(center, 0.15f, 0.04f, 10);
            for (int i = 0; i < 4; i++)
                darkSteelGen.AddVerticalCylinder(center + Vector3.up * (0.06f + i * 0.072f), 0.088f, 0.030f, 10);

            // Sleeker rocker pony silhouette with ears, white cheek stripe & yellow saddle
            redGen.AddBox(P(0f, 0.43f, 0f), new Vector3(0.15f, 0.22f, 0.52f), yawDeg);
            redGen.AddBox(P(0f, 0.60f, 0.17f), new Vector3(0.14f, 0.20f, 0.17f), yawDeg);
            redGen.AddBox(P(0f, 0.62f, 0.27f), new Vector3(0.11f, 0.11f, 0.10f), yawDeg); // snout
            foreach (float sx in new[] { -0.045f, 0.045f })
                redGen.AddBox(P(sx, 0.72f, 0.15f), new Vector3(0.035f, 0.08f, 0.045f), yawDeg); // ears
            whiteGen.AddBox(P(0f, 0.44f, 0f), new Vector3(0.16f, 0.055f, 0.34f), yawDeg);
            yellowGen.AddBox(P(0f, 0.55f, -0.05f), new Vector3(0.20f, 0.042f, 0.22f), yawDeg);
            AddRod(woodGen, P(-0.17f, 0.64f, 0.16f), P(0.17f, 0.64f, 0.16f), 0.018f, 6);
            AddRod(woodGen, P(-0.15f, 0.36f, 0.04f), P(0.15f, 0.36f, 0.04f), 0.016f, 6);
        }

        static void BuildDrinkingFountain(MeshGen stoneGen, MeshGen steelGen, Vector3 pos)
        {
            stoneGen.AddBox(pos + Vector3.up * 0.04f, new Vector3(0.50f, 0.08f, 0.50f));
            stoneGen.AddBox(pos + Vector3.up * 0.40f, new Vector3(0.36f, 0.68f, 0.36f));
            stoneGen.AddBox(pos + Vector3.up * 0.77f, new Vector3(0.44f, 0.075f, 0.44f));
            steelGen.AddVerticalCylinder(pos + Vector3.up * 0.80f, 0.14f, 0.035f, 12);
            steelGen.AddVerticalCylinder(pos + new Vector3(0.07f, 0.83f, 0.07f), 0.018f, 0.085f, 8);
            steelGen.AddBox(pos + new Vector3(0.21f, 0.52f, 0f), new Vector3(0.09f, 0.04f, 0.05f));
        }

        static void AddRod(MeshGen gen, Vector3 a, Vector3 b, float radius, int sides = 8)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            Vector3 axis = d / len;
            Vector3 refVec = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 u = Vector3.Cross(axis, refVec).normalized * radius;
            Vector3 v = Vector3.Cross(axis, u).normalized * radius;

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 o0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0);
                Vector3 o1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);
                Vector3 p00 = a + o0, p01 = a + o1;
                Vector3 p10 = b + o0, p11 = b + o1;
                Vector3 n = (o0 + o1).normalized;
                gen.AddQuad(p00, p10, p11, p01, n);
                gen.AddTri(a, p01, p00, -axis);
                gen.AddTri(b, p10, p11, axis);
            }
        }
    }
}
