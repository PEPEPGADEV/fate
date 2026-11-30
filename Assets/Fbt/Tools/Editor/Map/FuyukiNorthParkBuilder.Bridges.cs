using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    public static partial class FuyukiNorthParkBuilder
    {
        const string PipeCyanMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_pipe_cyan.mat";
        const string DarkSteelMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_dark_steel.mat";
        const string AsphaltMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_bridge_asphalt.mat";
        const string RoadYellowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_bridge_yellow.mat";

        static readonly string[] SakuraTreePrefabs =
        {
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_02.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_00.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_03.prefab",
        };
        static readonly string[] GreenTreePrefabs =
        {
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_371_01.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_371_04.prefab",
        };

        static Vector3[] RebuildBridgesAndTrimBanks(
            Material wallMat, Material copingMat, Material concreteMat, Material ironMat, Material glowMat)
        {
            var pipeMat = AssetDatabase.LoadAssetAtPath<Material>(PipeCyanMatPath)
                ?? FuyukiDistrictUtils.EnsureMaterial(PipeCyanMatPath, new Color(0.14f, 0.56f, 0.72f), 0.35f, 0.50f);
            var steelMat = AssetDatabase.LoadAssetAtPath<Material>(DarkSteelMatPath)
                ?? FuyukiDistrictUtils.EnsureMaterial(DarkSteelMatPath, new Color(0.17f, 0.19f, 0.22f), 0.75f, 0.45f);
            var asphaltMat = AssetDatabase.LoadAssetAtPath<Material>(AsphaltMatPath)
                ?? FuyukiDistrictUtils.EnsureMaterial(AsphaltMatPath, new Color(0.18f, 0.19f, 0.21f), 0.02f, 0.14f);
            var yellowMat = AssetDatabase.LoadAssetAtPath<Material>(RoadYellowMatPath)
                ?? FuyukiDistrictUtils.EnsureMaterial(RoadYellowMatPath, new Color(0.92f, 0.72f, 0.16f), 0f, 0.20f);
            var deckMat = AssetDatabase.LoadAssetAtPath<Material>(BridgeDeckMatPath) ?? concreteMat;
            var waterMat = ResolveCanalWaterMaterial();

            // 1. Build FuyukiPipeBridgeClean
            var pipeDeckGen = new MeshGen();
            var pipeTubeGen = new MeshGen();
            var pipeSteelObsGen = new MeshGen();
            var pipeSteelIgnGen = new MeshGen();
            var pipeAbutIgnGen = new MeshGen();
            var pipeAbutObsGen = new MeshGen();
            var pipeGlowGen = new MeshGen();
            BuildPipeBridgeGeometry(pipeDeckGen, pipeTubeGen, pipeSteelObsGen, pipeSteelIgnGen, pipeAbutIgnGen, pipeAbutObsGen, pipeGlowGen);

            // 2. Inspect OutskirtsPort for exact road bridge Zmin/Zmax/roadY and build NorthRiverRoadBridge
            SampleNorthRoadBridgeBounds(out float roadZMin, out float roadZMax, out float roadY);
            var roadAsphaltGen = new MeshGen();
            var roadYellowGen = new MeshGen();
            var roadSidewalkGen = new MeshGen();
            var roadParapetObsGen = new MeshGen();
            var roadParapetCopingGen = new MeshGen();
            var roadIronGen = new MeshGen();
            var roadSubstructGen = new MeshGen();
            var roadLampGlowGen = new MeshGen();
            BuildNorthRoadBridgeGeometry(
                roadZMin, roadZMax, roadY,
                roadAsphaltGen, roadYellowGen, roadSidewalkGen, roadParapetObsGen,
                roadParapetCopingGen, roadIronGen, roadSubstructGen, roadLampGlowGen);

            // 3. Build NorthRiverMouthWater
            var waterGen = new MeshGen();
            waterGen.AddQuad(
                new Vector3(8.60f, 0.16f, 73.80f),
                new Vector3(8.60f, 0.16f, 79.60f),
                new Vector3(17.00f, 0.16f, 79.60f),
                new Vector3(17.00f, 0.16f, 73.80f),
                Vector3.up);

            var allMeshes = new List<Mesh>
            {
                pipeDeckGen.ToMesh("np_pipe_bridge_deck"),
                pipeTubeGen.ToMesh("np_pipe_bridge_tubes"),
                pipeSteelObsGen.ToMesh("np_pipe_bridge_steel_obs"),
                pipeSteelIgnGen.ToMesh("np_pipe_bridge_steel_ign"),
                pipeAbutIgnGen.ToMesh("np_pipe_bridge_abut_ign"),
                pipeAbutObsGen.ToMesh("np_pipe_bridge_abut_obs"),
                pipeGlowGen.ToMesh("np_pipe_bridge_glow"),
                roadAsphaltGen.ToMesh("np_road_bridge_asphalt"),
                roadYellowGen.ToMesh("np_road_bridge_lines"),
                roadSidewalkGen.ToMesh("np_road_bridge_sidewalks"),
                roadParapetObsGen.ToMesh("np_road_bridge_parapets"),
                roadParapetCopingGen.ToMesh("np_road_bridge_coping"),
                roadIronGen.ToMesh("np_road_bridge_iron"),
                roadSubstructGen.ToMesh("np_road_bridge_girders"),
                roadLampGlowGen.ToMesh("np_road_bridge_glow"),
                waterGen.ToMesh("np_north_river_mouth_water"),
            };

            // 4. Trim jp_river_banks and jp_river_rail at PipeBridge entrances while preserving earlier district trims
            Mesh trimmedBanks = null;
            Mesh trimmedRail = null;
            var riverLib = FuyukiDistrictUtils.LoadAssetMeshLookup(RiverMeshesPath);
            var riverRoot = PrefabUtility.LoadPrefabContents(RiverPrefabPath);
            try
            {
                var banksTf = FuyukiDistrictUtils.FindChildByName(riverRoot.transform, "jp_river_banks");
                if (banksTf != null && banksTf.TryGetComponent<MeshFilter>(out var banksMf))
                {
                    Mesh src = banksMf.sharedMesh;
                    if (src == null || !src.isReadable)
                        riverLib.TryGetValue("River_m371", out src);
                    if (src != null && src.isReadable)
                    {
                        trimmedBanks = FuyukiDistrictUtils.TrimMeshOutsideRects(
                            src, banksMf.transform, "jp_river_banks_np_trimmed", RiverBanksTrimRects);
                        allMeshes.Add(trimmedBanks);
                    }
                }

                var railTf = FuyukiDistrictUtils.FindChildByName(riverRoot.transform, "jp_river_rail");
                if (railTf != null && railTf.TryGetComponent<MeshFilter>(out var railMf))
                {
                    Mesh railSrc = FuyukiDistrictUtils.FindOriginalMesh(
                        riverLib, railMf.sharedMesh, RiverMeshesPath, null, "_np_trimmed");
                    if (railSrc == null || !railSrc.isReadable)
                        railSrc = railMf.sharedMesh;
                    if (railSrc != null && railSrc.isReadable)
                    {
                        trimmedRail = ClipRiverRailOpeningZ(
                            railSrc, railMf.transform, "jp_river_rail_np_trimmed", 68.35f, 71.45f);
                        allMeshes.Add(trimmedRail);
                    }
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(riverRoot); }

            FuyukiDistrictUtils.SaveMeshLibrary(NorthBridgesMeshesPath, allMeshes.ToArray());

            // 5. Wire River.prefab (save trimmed jp_river_banks/rail, disable legacy pipe bridge, add clean bridges + water)
            WireRiverPrefab(
                allMeshes, trimmedBanks, trimmedRail,
                deckMat, pipeMat, steelMat, concreteMat, glowMat,
                asphaltMat, yellowMat, wallMat, copingMat, ironMat, waterMat);

            float walkTop = roadY + 0.15f;
            const float xMin = 6.75f, xMax = 17.90f;
            return new[]
            {
                new Vector3(xMin + 0.45f, walkTop, roadZMin + 0.16f),
                new Vector3(xMin + 0.45f, walkTop, roadZMax - 0.16f),
                new Vector3(xMax - 0.45f, walkTop, roadZMin + 0.16f),
                new Vector3(xMax - 0.45f, walkTop, roadZMax - 0.16f),
            };
        }

        static void BuildPipeBridgeGeometry(
            MeshGen deckGen, MeshGen tubeGen, MeshGen steelObsGen, MeshGen steelIgnGen,
            MeshGen abutIgnGen, MeshGen abutObsGen, MeshGen glowGen)
        {
            const float xStart = 8.30f, xEnd = 17.30f, zCenter = 69.90f;
            const float halfClearW = 1.25f; // 2.50m clear walkway
            const float deckThick = 0.26f;
            const float archRise = 0.72f;
            const int segs = 16;

            float DeckY(float x)
            {
                float t = Mathf.Clamp01((x - xStart) / (xEnd - xStart));
                return 1.37f + archRise * 4f * t * (1f - t);
            }

            float zDeckMin = zCenter - halfClearW; // 68.65f
            float zDeckMax = zCenter + halfClearW; // 71.15f
            float[] pipeZs = { 68.12f, 71.68f };
            const float pipeR = 0.42f, pipeOffsetY = 0.48f;

            // Concrete bank abutments down to Y = -0.80f (top kept 2cm under bank deck so WalkableGround stays clean)
            foreach (float ax in new[] { 8.25f, 17.35f })
            {
                abutIgnGen.AddBox(new Vector3(ax, (-0.80f + 1.35f) * 0.5f, zCenter), new Vector3(0.90f, 2.15f, 4.55f));
                foreach (float pz in pipeZs)
                    abutObsGen.AddBox(new Vector3(ax, 1.56f, pz), new Vector3(0.86f, 0.54f, 0.92f));
            }

            // 16-segment solid enclosed walkway deck (full top, soffit, fascias, and end caps)
            for (int i = 0; i < segs; i++)
            {
                float x0 = Mathf.Lerp(xStart, xEnd, i / (float)segs);
                float x1 = Mathf.Lerp(xStart, xEnd, (i + 1) / (float)segs);
                float y0 = DeckY(x0), y1 = DeckY(x1);
                AddArchSegmentBox(deckGen, x0, x1, y0, y1, deckThick, zDeckMin, zDeckMax, i == 0, i == segs - 1);

                // Cantilevered steel cross-beam under deck & vertical support struts up to pipes
                float xm = (x0 + x1) * 0.5f, ym = DeckY(xm);
                steelIgnGen.AddBox(new Vector3(xm, ym - deckThick - 0.07f, zCenter), new Vector3(0.14f, 0.14f, 3.95f));

                foreach (float pz in pipeZs)
                {
                    AddArchedTubeSegmentX(tubeGen, x0, y0 + pipeOffsetY, x1, y1 + pipeOffsetY, pz, pipeR, 12, i == 0, i == segs - 1);
                    float strutBot = ym - deckThick;
                    float strutTop = ym + pipeOffsetY - pipeR * 0.85f;
                    steelIgnGen.AddBox(new Vector3(xm, (strutBot + strutTop) * 0.5f, pz), new Vector3(0.12f, strutTop - strutBot, 0.12f));
                }

                // Arch handrails & balusters along Z = 68.65 & 71.15 (Ignored for nav so hero clearance stays wide; pipes & water bound sides)
                foreach (float rz in new[] { zDeckMin, zDeckMax })
                {
                    AddSlopedRailSegment(steelIgnGen, new Vector3(x0, y0 + 0.90f, rz), new Vector3(x1, y1 + 0.90f, rz), 0.055f);
                    AddSlopedRailSegment(steelIgnGen, new Vector3(x0, y0 + 0.48f, rz), new Vector3(x1, y1 + 0.48f, rz), 0.036f);
                    steelIgnGen.AddBox(new Vector3(x0, y0 + 0.45f, rz), new Vector3(0.05f, 0.90f, 0.05f));
                }
            }

            // Segment rib collars around twin pipes + final handrail post at xEnd
            for (int i = 0; i <= segs; i++)
            {
                float xi = Mathf.Lerp(xStart, xEnd, i / (float)segs);
                float yi = DeckY(xi);
                foreach (float pz in pipeZs)
                    steelIgnGen.AddHorizontalCylinderX(new Vector3(xi, yi + pipeOffsetY, pz), pipeR + 0.045f, 0.10f, 12);
            }
            foreach (float rz in new[] { zDeckMin, zDeckMax })
                steelIgnGen.AddBox(new Vector3(xEnd, DeckY(xEnd) + 0.45f, rz), new Vector3(0.05f, 0.90f, 0.05f));

            // 4 entrance lantern bollards (fuyuki_lantern_glow.mat)
            foreach (float bx in new[] { 8.45f, 17.15f })
            foreach (float bz in new[] { zDeckMin, zDeckMax })
            {
                float by = DeckY(bx);
                steelIgnGen.AddBox(new Vector3(bx, by + 0.46f, bz), new Vector3(0.24f, 0.92f, 0.24f));
                steelIgnGen.AddBox(new Vector3(bx, by + 1.18f, bz), new Vector3(0.28f, 0.08f, 0.28f));
                glowGen.AddBox(new Vector3(bx, by + 1.03f, bz), new Vector3(0.16f, 0.22f, 0.16f));
            }
        }

        static void BuildNorthRoadBridgeGeometry(
            float zMin, float zMax, float roadY,
            MeshGen asphaltGen, MeshGen yellowGen, MeshGen sidewalkGen,
            MeshGen parapetObsGen, MeshGen parapetCopingGen, MeshGen ironGen,
            MeshGen substructGen, MeshGen glowGen)
        {
            const float xMin = 6.75f, xMax = 17.90f;
            float cx = (xMin + xMax) * 0.5f, spanX = xMax - xMin;
            const float sideW = 0.63f;
            float zRoadMin = zMin + sideW, zRoadMax = zMax - sideW;
            float zMid = (zRoadMin + zRoadMax) * 0.5f;

            // Dark structural underside slab strictly below the continuous 0.410m PortGeometry asphalt & single yellow line
            asphaltGen.AddBox(new Vector3(cx, 0.310f, zMid), new Vector3(spanX, 0.18f, zRoadMax - zRoadMin));

            // North & South raised concrete sidewalks (+0.15m, WalkableGround) + parapets (+0.88m) framing [76.00..78.00] road
            float walkTop = roadY + 0.15f;
            float walkBot = 0.22f;
            foreach (float sz in new[] { zMin + sideW * 0.5f, zMax - sideW * 0.5f })
                sidewalkGen.AddBox(new Vector3(cx, (walkBot + walkTop) * 0.5f, sz), new Vector3(spanX, walkTop - walkBot, sideW));

            foreach (float pz in new[] { zMin + 0.15f, zMax - 0.15f })
            {
                parapetObsGen.AddBox(new Vector3(cx, walkTop + 0.17f, pz), new Vector3(spanX, 0.34f, 0.28f));
                parapetCopingGen.AddBox(new Vector3(cx, walkTop + 0.36f, pz), new Vector3(spanX + 0.04f, 0.05f, 0.34f));

                const int bays = 4;
                for (int i = 0; i <= bays; i++)
                {
                    float px = Mathf.Lerp(xMin + 0.22f, xMax - 0.22f, i / (float)bays);
                    parapetObsGen.AddBox(new Vector3(px, walkTop + 0.44f, pz), new Vector3(0.38f, 0.88f, 0.38f));
                    parapetCopingGen.AddBox(new Vector3(px, walkTop + 0.91f, pz), new Vector3(0.46f, 0.07f, 0.46f));
                }

                ironGen.AddBox(new Vector3(cx, walkTop + 0.56f, pz), new Vector3(spanX - 0.44f, 0.045f, 0.045f));
                ironGen.AddBox(new Vector3(cx, walkTop + 0.82f, pz), new Vector3(spanX - 0.44f, 0.055f, 0.055f));
                int pickets = Mathf.FloorToInt((spanX - 0.6f) / 0.26f);
                for (int k = 1; k < pickets; k++)
                {
                    float px = Mathf.Lerp(xMin + 0.35f, xMax - 0.35f, k / (float)pickets);
                    ironGen.AddBox(new Vector3(px, walkTop + 0.61f, pz), new Vector3(0.028f, 0.44f, 0.028f));
                }
            }

            // Solid concrete bridge girders (shallow beams above 0.16m water) & end abutments below road deck
            foreach (float gz in new[] { zMin + 0.55f, zMid, zMax - 0.55f })
                substructGen.AddBox(new Vector3(cx, 0.19f, gz), new Vector3(spanX - 1.20f, 0.14f, 0.34f));
            foreach (float ax in new[] { xMin + 0.45f, xMax - 0.45f })
                substructGen.AddBox(new Vector3(ax, (-1.40f + roadY - 0.02f) * 0.5f, (zMin + zMax) * 0.5f),
                    new Vector3(0.90f, (roadY - 0.02f) + 1.40f, (zMax - zMin) + 0.08f));

            // 4 bridge streetlamp posts (fuyuki_lantern_glow.mat)
            foreach (float lx in new[] { xMin + 0.45f, xMax - 0.45f })
            foreach (float lz in new[] { zMin + 0.16f, zMax - 0.16f })
                FuyukiDistrictUtils.BuildLanternPost(ironGen, glowGen, new Vector3(lx, walkTop, lz), compact: false);
        }

        static void SampleNorthRoadBridgeBounds(out float zMin, out float zMax, out float roadY)
        {
            // Flush with continuous OutskirtsPort coastal road asphalt (Y = 0.410 m, Z in [76.00..78.00])
            zMin = 75.35f;
            zMax = 78.65f;
            roadY = 0.410f;
        }

        static Material ResolveCanalWaterMaterial()
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                var wt = FuyukiDistrictUtils.FindChildByName(root.transform, "m_water_journey_000_23_0_1");
                if (wt != null && wt.TryGetComponent<MeshRenderer>(out var mr) && mr.sharedMaterial != null)
                    return mr.sharedMaterial;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return AssetDatabase.LoadAssetAtPath<Material>(WaterFallbackMatPath);
        }

        static void AddArchSegmentBox(
            MeshGen g, float x0, float x1, float y0, float y1, float thickY,
            float zMin, float zMax, bool capStart, bool capEnd)
        {
            Vector3 slopeDir = new Vector3(x1 - x0, y1 - y0, 0f).normalized;
            Vector3 upN = Vector3.Cross(Vector3.forward, slopeDir).normalized;
            if (upN.y < 0f) upN = -upN;

            Vector3 t00 = new Vector3(x0, y0, zMin), t01 = new Vector3(x0, y0, zMax);
            Vector3 t10 = new Vector3(x1, y1, zMin), t11 = new Vector3(x1, y1, zMax);
            Vector3 b00 = new Vector3(x0, y0 - thickY, zMin), b01 = new Vector3(x0, y0 - thickY, zMax);
            Vector3 b10 = new Vector3(x1, y1 - thickY, zMin), b11 = new Vector3(x1, y1 - thickY, zMax);

            g.AddQuad(t00, t01, t11, t10, upN);          // Top walkable deck
            g.AddQuad(b01, b00, b10, b11, -upN);         // Full bottom soffit
            g.AddQuad(b00, t00, t10, b10, Vector3.back); // South fascia
            g.AddQuad(b01, b11, t11, t01, Vector3.forward); // North fascia
            if (capStart) g.AddQuad(b00, b01, t01, t00, Vector3.left);
            if (capEnd) g.AddQuad(b10, t10, t11, b11, Vector3.right);
        }

        static void AddArchedTubeSegmentX(
            MeshGen g, float x0, float y0, float x1, float y1, float zCenter,
            float radius, int sides, bool capStart, bool capEnd)
        {
            Vector3 tangent = new Vector3(x1 - x0, y1 - y0, 0f).normalized;
            Vector3 upPerp = Vector3.Cross(Vector3.forward, tangent).normalized;
            if (upPerp.y < 0f) upPerp = -upPerp;
            Vector3 c0 = new Vector3(x0, y0, zCenter), c1 = new Vector3(x1, y1, zCenter);

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 r0 = upPerp * Mathf.Sin(a0) * radius + Vector3.forward * Mathf.Cos(a0) * radius;
                Vector3 r1 = upPerp * Mathf.Sin(a1) * radius + Vector3.forward * Mathf.Cos(a1) * radius;
                Vector3 p00 = c0 + r0, p01 = c0 + r1, p10 = c1 + r0, p11 = c1 + r1;
                Vector3 n = (r0 + r1).normalized;
                g.AddQuad(p00, p01, p11, p10, n);
                if (capStart) g.AddTri(c0, p01, p00, -tangent);
                if (capEnd) g.AddTri(c1, p10, p11, tangent);
            }
        }

        static void AddSlopedRailSegment(MeshGen g, Vector3 a, Vector3 b, float thick)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            g.AddBox((a + b) * 0.5f, new Vector3(thick, thick, len + 0.02f),
                yawDeg: Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg,
                tiltDegX: -Mathf.Asin(Mathf.Clamp(d.y / len, -1f, 1f)) * Mathf.Rad2Deg);
        }

        static void WireRiverPrefab(
            List<Mesh> meshes, Mesh trimmedBanks, Mesh trimmedRail,
            Material deckMat, Material pipeMat, Material steelMat, Material concreteMat, Material glowMat,
            Material asphaltMat, Material yellowMat, Material wallMat, Material copingMat, Material ironMat,
            Material waterMat)
        {
            var root = PrefabUtility.LoadPrefabContents(RiverPrefabPath);
            try
            {
                var fr = root.transform.Find("FuyukiRiver") ?? root.transform;

                if (trimmedBanks != null)
                {
                    var banksTf = FuyukiDistrictUtils.FindChildByName(root.transform, "jp_river_banks");
                    if (banksTf != null && banksTf.TryGetComponent<MeshFilter>(out var banksMf))
                        banksMf.sharedMesh = trimmedBanks;
                }
                if (trimmedRail != null)
                {
                    var railTf = FuyukiDistrictUtils.FindChildByName(root.transform, "jp_river_rail");
                    if (railTf != null && railTf.TryGetComponent<MeshFilter>(out var railMf))
                        railMf.sharedMesh = trimmedRail;
                }

                foreach (var legacyName in new[] { "FuyukiPipeBridge", "jp_pipe_bridge" })
                {
                    var lt = FuyukiDistrictUtils.FindChildByName(root.transform, legacyName);
                    if (lt != null) lt.gameObject.SetActive(false);
                }

                foreach (var oldName in new[] { "FuyukiPipeBridgeClean", "NorthRiverRoadBridge", "NorthRiverMouthWater" })
                {
                    var old = fr.Find(oldName);
                    if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                }

                var pipeGroup = new GameObject("FuyukiPipeBridgeClean");
                pipeGroup.transform.SetParent(fr, false);
                FuyukiDistrictUtils.AddNode(pipeGroup.transform, "FuyukiPipeBridgeDeck", meshes[0], deckMat, MapSurfaceKind.WalkableGround, false);
                FuyukiDistrictUtils.AddNode(pipeGroup.transform, "FuyukiPipeBridgePipes", meshes[1], pipeMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(pipeGroup.transform, "FuyukiPipeBridgeSteelObs", meshes[2], steelMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(pipeGroup.transform, "FuyukiPipeBridgeSteelIgn", meshes[3], steelMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(pipeGroup.transform, "FuyukiPipeBridgeAbutIgn", meshes[4], concreteMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(pipeGroup.transform, "FuyukiPipeBridgeAbutObs", meshes[5], concreteMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(pipeGroup.transform, "FuyukiPipeBridgeGlow", meshes[6], glowMat, MapSurfaceKind.Ignored, false);

                var roadGroup = new GameObject("NorthRiverRoadBridge");
                roadGroup.transform.SetParent(fr, false);
                FuyukiDistrictUtils.AddNode(roadGroup.transform, "NorthRiverRoadBridgeDeck", meshes[7], asphaltMat, MapSurfaceKind.WalkableGround, false);
                FuyukiDistrictUtils.AddNode(roadGroup.transform, "NorthRiverRoadBridgeLines", meshes[8], yellowMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(roadGroup.transform, "NorthRiverRoadBridgeSidewalks", meshes[9], concreteMat, MapSurfaceKind.WalkableGround, false);
                FuyukiDistrictUtils.AddNode(roadGroup.transform, "NorthRiverRoadBridgeParapets", meshes[10], wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(roadGroup.transform, "NorthRiverRoadBridgeCoping", meshes[11], copingMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(roadGroup.transform, "NorthRiverRoadBridgeIron", meshes[12], ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(roadGroup.transform, "NorthRiverRoadBridgeGirders", meshes[13], concreteMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(roadGroup.transform, "NorthRiverRoadBridgeGlow", meshes[14], glowMat, MapSurfaceKind.Ignored, false);

                if (waterMat != null)
                    FuyukiDistrictUtils.AddNode(fr, "NorthRiverMouthWater", meshes[15], waterMat, MapSurfaceKind.Water, false);

                PrefabUtility.SaveAsPrefabAsset(root, RiverPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void UpdateNorthParkTrees()
        {
            var sakPrefabs = new GameObject[SakuraTreePrefabs.Length];
            for (int i = 0; i < SakuraTreePrefabs.Length; i++)
                sakPrefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(SakuraTreePrefabs[i]);
            var grnPrefabs = new GameObject[GreenTreePrefabs.Length];
            for (int i = 0; i < GreenTreePrefabs.Length; i++)
                grnPrefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(GreenTreePrefabs[i]);

            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var old = root.transform.Find("NorthParkTrees");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    Vector3 p = tr.transform.position;
                    if (p.x >= -29.2f && p.x <= 8.2f && p.z >= 41.8f && p.z <= 73.8f && tr.gameObject.activeSelf)
                        tr.gameObject.SetActive(false);
                }

                var group = new GameObject("NorthParkTrees");
                group.transform.SetParent(root.transform, false);
                Color sakuraTint = new Color(1f, 0.69f, 0.78f, 0f);
                Color greenTint = new Color(0.31f, 0.50f, 0.22f, 1f);

                // 26 curated trees framing NW Pergola, Fountain Plaza outer lawns, Bayfront promenade, and Waterfront Overlook
                var specs = new (Vector3 pos, bool sakura, float scale, float yaw)[]
                {
                    (new Vector3(-26.80f, ParkY, 67.15f), true,  0.86f,  25f),
                    (new Vector3(-26.60f, ParkY, 63.80f), false, 0.88f, 110f),
                    (new Vector3(-26.50f, ParkY, 56.20f), true,  0.85f, 200f),
                    (new Vector3(-26.50f, ParkY, 47.40f), false, 0.88f, 290f),
                    (new Vector3(-24.60f, ParkY, 57.60f), true,  0.80f,  55f),
                    (new Vector3(-17.40f, ParkY, 64.10f), true,  0.82f, 145f),
                    (new Vector3(-18.20f, ParkY, 67.15f), true,  0.84f,  35f),
                    (new Vector3(-11.20f, ParkY, 67.15f), false, 0.86f, 125f),
                    (new Vector3(-4.60f,  ParkY, 67.15f), true,  0.84f, 215f),
                    (new Vector3(-5.20f,  ParkY, 63.60f), false, 0.85f, 305f),
                    (new Vector3(-10.80f, ParkY, 62.80f), true,  0.82f,  80f),
                    (new Vector3(-20.60f, ParkY, 55.60f), true,  0.86f,  15f),
                    (new Vector3(-6.40f,  ParkY, 56.40f), true,  0.86f, 105f),
                    (new Vector3(-20.40f, ParkY, 44.80f), true,  0.86f, 195f),
                    (new Vector3(-6.40f,  ParkY, 44.80f), true,  0.86f, 285f),
                    (new Vector3(-3.80f,  ParkY, 59.60f), true,  0.82f,  65f),
                    (new Vector3(-3.80f,  ParkY, 44.60f), false, 0.84f, 155f),
                    (new Vector3(-24.20f, ParkY, 51.80f), false, 0.86f, 245f),
                    (new Vector3(1.60f, BankY, 65.20f), true,  0.76f,  30f),
                    (new Vector3(5.80f, BankY, 65.40f), false, 0.78f, 120f),
                    (new Vector3(2.20f, BankY, 59.00f), true,  0.76f, 210f),
                    (new Vector3(5.80f, BankY, 58.20f), true,  0.78f, 300f),
                    (new Vector3(2.20f, BankY, 54.00f), false, 0.76f,  45f),
                    (new Vector3(5.80f, BankY, 46.80f), true,  0.78f, 135f),
                    (new Vector3(2.20f, BankY, 44.80f), true,  0.76f, 225f),
                    (new Vector3(6.20f, BankY, 43.80f), false, 0.76f, 315f),
                };

                int sakIdx = 0, grnIdx = 0;
                for (int i = 0; i < specs.Length; i++)
                {
                    var sp = specs[i];
                    var pool = sp.sakura ? sakPrefabs : grnPrefabs;
                    var prefab = pool[(sp.sakura ? sakIdx++ : grnIdx++) % pool.Length];
                    if (prefab == null) continue;

                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                    inst.name = $"NorthParkTree_{i:00}";
                    inst.transform.SetLocalPositionAndRotation(sp.pos, Quaternion.Euler(0f, sp.yaw, 0f));
                    inst.transform.localScale = Vector3.one * sp.scale;
                    if (inst.TryGetComponent<FuyukiTreeInstance>(out var tree))
                        tree.Tint = sp.sakura ? sakuraTint : greenTint;
                }

                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        struct RailVert
        {
            public Vector3 pos, norm;
            public Vector2 uv, uv2;
            public Vector4 tang;
            public Color col;
            public float worldZ;

            public static RailVert Lerp(RailVert a, RailVert b, float t) => new RailVert
            {
                pos = Vector3.Lerp(a.pos, b.pos, t),
                norm = Vector3.Lerp(a.norm, b.norm, t).normalized,
                uv = Vector2.Lerp(a.uv, b.uv, t),
                uv2 = Vector2.Lerp(a.uv2, b.uv2, t),
                tang = Vector4.Lerp(a.tang, b.tang, t),
                col = Color.Lerp(a.col, b.col, t),
                worldZ = Mathf.Lerp(a.worldZ, b.worldZ, t),
            };
        }

        static Mesh ClipRiverRailOpeningZ(Mesh src, Transform xf, string newName, float zOpenMin, float zOpenMax)
        {
            Vector3[] srcPos = src.vertices, srcNorm = src.normals;
            Vector2[] srcUv = src.uv, srcUv2 = src.uv2;
            Vector4[] srcTang = src.tangents;
            Color[] srcCol = src.colors;
            bool hasN = srcNorm != null && srcNorm.Length == srcPos.Length;
            bool hasU = srcUv != null && srcUv.Length == srcPos.Length;
            bool hasU2 = srcUv2 != null && srcUv2.Length == srcPos.Length;
            bool hasT = srcTang != null && srcTang.Length == srcPos.Length;
            bool hasC = srcCol != null && srcCol.Length == srcPos.Length;

            var worldPos = new Vector3[srcPos.Length];
            for (int i = 0; i < srcPos.Length; i++) worldPos[i] = xf.TransformPoint(srcPos[i]);

            RailVert ReadVert(int i) => new RailVert
            {
                pos = srcPos[i],
                norm = hasN ? srcNorm[i] : Vector3.up,
                uv = hasU ? srcUv[i] : Vector2.zero,
                uv2 = hasU2 ? srcUv2[i] : Vector2.zero,
                tang = hasT ? srcTang[i] : new Vector4(1f, 0f, 0f, 1f),
                col = hasC ? srcCol[i] : Color.white,
                worldZ = worldPos[i].z,
            };

            var outPos = new List<Vector3>(srcPos.Length);
            var outNorm = hasN ? new List<Vector3>(srcPos.Length) : null;
            var outUv = hasU ? new List<Vector2>(srcPos.Length) : null;
            var outUv2 = hasU2 ? new List<Vector2>(srcPos.Length) : null;
            var outTang = hasT ? new List<Vector4>(srcPos.Length) : null;
            var outCol = hasC ? new List<Color>(srcPos.Length) : null;

            int EmitVert(RailVert v)
            {
                int idx = outPos.Count;
                outPos.Add(v.pos);
                outNorm?.Add(v.norm.sqrMagnitude > 1e-6f ? v.norm.normalized : Vector3.up);
                outUv?.Add(v.uv);
                outUv2?.Add(v.uv2);
                outTang?.Add(v.tang);
                outCol?.Add(v.col);
                return idx;
            }

            void EmitTri(List<int> dst, RailVert a, RailVert b, RailVert c)
            {
                dst.Add(EmitVert(a));
                dst.Add(EmitVert(b));
                dst.Add(EmitVert(c));
            }

            int subCount = src.subMeshCount;
            var subTris = new List<int>[subCount];
            for (int s = 0; s < subCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                var dst = new List<int>(tris.Length);
                subTris[s] = dst;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector3 w0 = worldPos[i0], w1 = worldPos[i1], w2 = worldPos[i2];
                    float cx = (w0.x + w1.x + w2.x) * (1f / 3f), cz = (w0.z + w1.z + w2.z) * (1f / 3f);
                    if (cx >= -2.6f && cx <= 0.2f && cz >= 40.6f && cz <= 43.2f) continue;

                    float minX = Mathf.Min(w0.x, Mathf.Min(w1.x, w2.x));
                    float maxX = Mathf.Max(w0.x, Mathf.Max(w1.x, w2.x));
                    float minZ = Mathf.Min(w0.z, Mathf.Min(w1.z, w2.z));
                    float maxZ = Mathf.Max(w0.z, Mathf.Max(w1.z, w2.z));

                    bool inEntranceX = (maxX >= 8.35f && minX <= 9.45f) || (maxX >= 16.15f && minX <= 17.25f);
                    if (!inEntranceX || maxZ <= zOpenMin || minZ >= zOpenMax)
                    {
                        EmitTri(dst, ReadVert(i0), ReadVert(i1), ReadVert(i2));
                        continue;
                    }
                    if (minZ >= zOpenMin && maxZ <= zOpenMax) continue;

                    RailVert v0 = ReadVert(i0), v1 = ReadVert(i1), v2 = ReadVert(i2);
                    EmitClippedHalfSpace(v0, v1, v2, zOpenMin, true, dst, EmitTri);
                    EmitClippedHalfSpace(v0, v1, v2, zOpenMax, false, dst, EmitTri);
                }
            }

            var mesh = new Mesh { name = newName };
            if (outPos.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(outPos);
            if (outNorm != null) mesh.SetNormals(outNorm);
            if (outUv != null) mesh.SetUVs(0, outUv);
            if (outUv2 != null) mesh.SetUVs(1, outUv2);
            if (outTang != null) mesh.SetTangents(outTang);
            if (outCol != null) mesh.SetColors(outCol);
            mesh.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++) mesh.SetTriangles(subTris[s], s);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void EmitClippedHalfSpace(
            RailVert v0, RailVert v1, RailVert v2, float zPlane, bool keepLess,
            List<int> dst, Action<List<int>, RailVert, RailVert, RailVert> emitTri)
        {
            float d0 = keepLess ? zPlane - v0.worldZ : v0.worldZ - zPlane;
            float d1 = keepLess ? zPlane - v1.worldZ : v1.worldZ - zPlane;
            float d2 = keepLess ? zPlane - v2.worldZ : v2.worldZ - zPlane;
            int mask = (d0 >= 0f ? 1 : 0) | (d1 >= 0f ? 2 : 0) | (d2 >= 0f ? 4 : 0);
            if (mask == 0) return;
            if (mask == 7) { emitTri(dst, v0, v1, v2); return; }

            if (mask == 1 || mask == 2 || mask == 4)
            {
                RailVert a = mask == 1 ? v0 : mask == 2 ? v1 : v2;
                RailVert b = mask == 1 ? v1 : mask == 2 ? v2 : v0;
                RailVert c = mask == 1 ? v2 : mask == 2 ? v0 : v1;
                float da = mask == 1 ? d0 : mask == 2 ? d1 : d2;
                float db = mask == 1 ? d1 : mask == 2 ? d2 : d0;
                float dc = mask == 1 ? d2 : mask == 2 ? d0 : d1;
                RailVert ab = RailVert.Lerp(a, b, da / (da - db));
                RailVert ac = RailVert.Lerp(a, c, da / (da - dc));
                emitTri(dst, a, ab, ac);
                return;
            }

            // Two inside: rotate so C is the sole outside vertex
            bool cIs0 = (mask & 1) == 0, cIs1 = (mask & 2) == 0;
            RailVert va = cIs0 ? v1 : cIs1 ? v2 : v0;
            RailVert vb = cIs0 ? v2 : cIs1 ? v0 : v1;
            RailVert vc = cIs0 ? v0 : cIs1 ? v1 : v2;
            float dda = cIs0 ? d1 : cIs1 ? d2 : d0;
            float ddb = cIs0 ? d2 : cIs1 ? d0 : d1;
            float ddc = cIs0 ? d0 : cIs1 ? d1 : d2;
            RailVert vbc = RailVert.Lerp(vb, vc, ddb / (ddb - ddc));
            RailVert vca = RailVert.Lerp(va, vc, dda / (dda - ddc));
            emitTri(dst, va, vb, vbc);
            emitTri(dst, va, vbc, vca);
        }
    }
}
