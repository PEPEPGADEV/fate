using System;
using System.Collections.Generic;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;
using MeshStamp = Fbt.Tools.FuyukiMeshStamp;

namespace Fbt.Tools
{
    public static partial class FuyukiSouthRiverBuilder
    {
        static List<Vector3> BuildLowerTierQuayProps(
            MeshGen canalWallGen, MeshGen canalCopeGen,
            MeshGen upperWallGen, MeshGen upperCopeGen,
            MeshGen drainDarkGen,
            MeshGen railPostGen, MeshGen railBarGen,
            MeshGen buoyRedGen, MeshGen buoyWhiteGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            MeshGen footbridgeDeckGen, MeshGen quayWoodGen,
            MeshGen planterBushGen, MeshGen planterFernGen,
            MeshGen planterBlossomGen, MeshGen planterWildflowerGen)
        {
            var lightPositions = new List<Vector3>();
            var lamps = FuyukiDistrictUtils.LoadNorthCanalLampTemplates(RiverMeshesPath);
            var flora = FuyukiDistrictUtils.LoadBotanicalTemplates(ArenaMeshesPath);

            // 1. Central Arched Pedestrian Footbridge (Z = 2.48, X in [-0.36, 13.32]) with jp_river_rail fences
            BuildCentralFootbridge(
                canalWallGen, canalCopeGen, upperWallGen, upperCopeGen,
                railPostGen, railBarGen, lanternFrameGen, lanternGlowGen,
                footbridgeDeckGen, in lamps, lightPositions);

            // 2. North-Canal style fences & plinth streetlamps on lower 1.28m canal coping & upper 2.56m promenades
            BuildAllRiverFencesAndLamps(railPostGen, railBarGen, lanternFrameGen, lanternGlowGen, in lamps, lightPositions);

            // 3. Eight Cedar-and-Stone Riverside Benches backed against upper retaining walls
            foreach (float bz in new[] { -11.84f, -0.90f, 5.95f })
            {
                BuildQuayBench(railPostGen, quayWoodGen, new Vector3(-3.88f, QuayY, bz), yawDeg: 90f, length: 1.88f);
                BuildQuayBench(railPostGen, quayWoodGen, new Vector3(16.84f, QuayY, bz), yawDeg: -90f, length: 1.88f);
            }
            BuildQuayBench(railPostGen, quayWoodGen, new Vector3(-3.88f, QuayY, 13.58f), yawDeg: 90f, length: 1.44f);
            BuildQuayBench(railPostGen, quayWoodGen, new Vector3(16.84f, QuayY, 13.58f), yawDeg: -90f, length: 1.44f);

            // 4. Ten Raised Dressed Stone Planters with real 512px textured Fuyuki bushes, ferns, and blossoms
            var planterSpecs = new (float z, float lenZ, bool hasTree, int seed)[]
            {
                (-14.60f, 1.44f, true,  1),
                ( -9.10f, 1.36f, false, 2),
                ( -2.70f, 1.44f, false, 3),
                (  7.75f, 1.44f, true,  4),
                ( 15.15f, 1.12f, true,  5),
            };
            foreach (var ps in planterSpecs)
            {
                BuildQuayPlanter(upperWallGen, upperCopeGen, drainDarkGen,
                    planterBushGen, planterFernGen, planterBlossomGen, planterWildflowerGen,
                    new Vector3(-3.88f, QuayY, ps.z), ps.lenZ, ps.hasTree, ps.seed, in flora);
                BuildQuayPlanter(upperWallGen, upperCopeGen, drainDarkGen,
                    planterBushGen, planterFernGen, planterBlossomGen, planterWildflowerGen,
                    new Vector3(16.84f, QuayY, ps.z), ps.lenZ, ps.hasTree, ps.seed + 10, in flora);
            }

            // 5. Canal Water-Level Depth Gauges (matching North Canal Screenshot 2)
            foreach (float gz in new[] { -0.42f, 13.72f })
            {
                BuildWaterDepthGauge(buoyWhiteGen, buoyRedGen, new Vector3(0.17f, 0.12f, gz), dirX: 1f);
                BuildWaterDepthGauge(buoyWhiteGen, buoyRedGen, new Vector3(12.79f, 0.12f, gz), dirX: -1f);
            }

            return lightPositions;
        }

        static void BuildAllRiverFencesAndLamps(
            MeshGen plinthGen, MeshGen railBarGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            in NorthCanalLampTemplates lamps, List<Vector3> lightPositions)
        {
            const float LowerCopeTopY = 1.350f;
            const float UpperCopeTopY = 2.630f;

            // 1. Lower 1.28m Canal Coping Fences (exact jp_river_rail + plinth lamps along water edge)
            var lowerRuns = new (float z0, float z1, float[] lamps)[]
            {
                (-15.88f, -7.84f, new[] { 1.80f, 6.24f }),
                ( -3.52f,  0.76f, new[] { 2.14f }),
                (  4.20f,  8.48f, new[] { 2.14f }),
                ( 12.80f, 15.84f, new[] { 1.52f }),
            };
            foreach (var r in lowerRuns)
            {
                AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                    new Vector3(-0.08f, LowerCopeTopY, r.z0), new Vector3(-0.08f, LowerCopeTopY, r.z1),
                    r.lamps, in lamps, lightPositions);
                AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                    new Vector3(13.04f, LowerCopeTopY, r.z0), new Vector3(13.04f, LowerCopeTopY, r.z1),
                    r.lamps, in lamps, lightPositions);
            }

            // East North-Quay return & South quay end fences
            AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                new Vector3(13.04f, LowerCopeTopY, 16.00f), new Vector3(17.36f, LowerCopeTopY, 16.00f),
                new[] { 2.16f }, in lamps, lightPositions);
            AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                new Vector3(-4.40f, QuayY, -15.96f), new Vector3(-0.28f, QuayY, -15.96f),
                Array.Empty<float>(), in lamps, lightPositions);
            AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                new Vector3(13.24f, QuayY, -15.96f), new Vector3(17.36f, QuayY, -15.96f),
                Array.Empty<float>(), in lamps, lightPositions);

            // 2. Upper 2.56m Promenade Fences unified with the North-Canal profile
            var upperRuns = new (float z0, float z1, float[] lamps)[]
            {
                (-15.88f, -7.84f, new[] { 4.02f }),
                ( -3.52f,  8.48f, new[] { 3.00f, 9.00f }),
                ( 12.80f, 15.88f, new[] { 1.54f }),
            };
            foreach (var r in upperRuns)
            {
                AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                    new Vector3(-4.56f, UpperCopeTopY, r.z0), new Vector3(-4.56f, UpperCopeTopY, r.z1),
                    r.lamps, in lamps, lightPositions);
                AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                    new Vector3(17.52f, UpperCopeTopY, r.z0), new Vector3(17.52f, UpperCopeTopY, r.z1),
                    r.lamps, in lamps, lightPositions);
            }
        }

        static void AddNorthCanalFenceRun(
            MeshGen plinthGen, MeshGen railBarGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            Vector3 from, Vector3 to, float[] lampStations,
            in NorthCanalLampTemplates lamps, List<Vector3> lightPositions,
            float[] plinthOnlyStations = null) =>
            FuyukiDistrictUtils.AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                from, to, lampStations, in lamps, lightPositions, plinthOnlyStations);

        static void BuildCentralFootbridge(
            MeshGen canalWallGen, MeshGen canalCopeGen,
            MeshGen upperWallGen, MeshGen upperCopeGen,
            MeshGen railPostGen, MeshGen railBarGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            MeshGen deckGen, in NorthCanalLampTemplates lamps, List<Vector3> lightPositions)
        {
            const float xStart = -0.36f, xEnd = 13.32f;
            const float zMin = 0.96f, zMax = 4.00f;
            const float archRise = 0.24f;
            const int segs = 10;

            float DeckY(float x)
            {
                float t = Mathf.Clamp01((x - xStart) / (xEnd - xStart));
                return QuayY + 0.005f + archRise * 4f * t * (1f - t);
            }

            // Walkable arched deck + underside masonry soffit & side arch fascia beams
            for (int i = 0; i < segs; i++)
            {
                float x0 = Mathf.Lerp(xStart, xEnd, i / (float)segs);
                float x1 = Mathf.Lerp(xStart, xEnd, (i + 1) / (float)segs);
                float y0 = DeckY(x0);
                float y1 = DeckY(x1);

                Vector3 slopeDir = new Vector3(x1 - x0, y1 - y0, 0f).normalized;
                Vector3 upN = Vector3.Cross(Vector3.forward, slopeDir).normalized;
                if (upN.y < 0f) upN = -upN;

                deckGen.AddQuad(
                    new Vector3(x0, y0, zMin),
                    new Vector3(x0, y0, zMax),
                    new Vector3(x1, y1, zMax),
                    new Vector3(x1, y1, zMin),
                    upN);

                upperWallGen.AddQuad(
                    new Vector3(x0, y0 - 0.28f, zMax - 0.02f),
                    new Vector3(x0, y0 - 0.28f, zMin + 0.02f),
                    new Vector3(x1, y1 - 0.28f, zMin + 0.02f),
                    new Vector3(x1, y1 - 0.28f, zMax - 0.02f),
                    -upN);

                upperWallGen.AddSlopedWingBlock(new Vector2(x0, zMin - 0.02f), new Vector2(x1, zMin - 0.02f),
                    yBot: Mathf.Min(y0, y1) - 0.34f, yTop0: y0 - 0.01f, yTop1: y1 - 0.01f, width: 0.24f, upperCopeGen);
                upperWallGen.AddSlopedWingBlock(new Vector2(x0, zMax + 0.02f), new Vector2(x1, zMax + 0.02f),
                    yBot: Mathf.Min(y0, y1) - 0.34f, yTop0: y0 - 0.01f, yTop1: y1 - 0.01f, width: 0.24f, upperCopeGen);
            }

            // Two river cutwater piers supporting the triple-arch span
            foreach (float px in new[] { 4.20f, 8.76f })
            {
                canalWallGen.AddBox(new Vector3(px, 0.46f, (zMin + zMax) * 0.5f), new Vector3(0.68f, 1.82f, (zMax - zMin) + 0.36f));
                canalCopeGen.AddBox(new Vector3(px, 1.38f, (zMin + zMax) * 0.5f), new Vector3(0.76f, 0.08f, (zMax - zMin) + 0.44f));
                canalWallGen.AddBox(new Vector3(px, 0.42f, zMin - 0.22f), new Vector3(0.46f, 1.74f, 0.46f), yawDeg: 45f);
                canalWallGen.AddBox(new Vector3(px, 0.42f, zMax + 0.22f), new Vector3(0.46f, 1.74f, 0.46f), yawDeg: 45f);
            }

            // Authentic jp_river_rail fences following DeckY(x), with entrance plinth streetlamps & pier plinths
            float[] spanXs = { -0.08f, 4.20f, 8.76f, 13.04f };
            foreach (float rz in new[] { zMin - 0.04f, zMax + 0.04f })
            {
                for (int s = 0; s < spanXs.Length - 1; s++)
                {
                    float sx0 = spanXs[s], sx1 = spanXs[s + 1];
                    const int arcSub = 2;
                    for (int k = 0; k < arcSub; k++)
                    {
                        float xA = Mathf.Lerp(sx0, sx1, k / (float)arcSub);
                        float xB = Mathf.Lerp(sx0, sx1, (k + 1) / (float)arcSub);
                        float segLen = Mathf.Sqrt((xB - xA) * (xB - xA) + Mathf.Pow(DeckY(xB) - DeckY(xA), 2f));
                        float[] lampS = null;
                        float[] plinthS = null;
                        if (s == 0 && k == 0) lampS = new[] { 0.00f };
                        else if (s == 2 && k == arcSub - 1) lampS = new[] { segLen };
                        else if (k == 0) plinthS = new[] { 0.00f };

                        AddNorthCanalFenceRun(railPostGen, railBarGen, lanternFrameGen, lanternGlowGen,
                            new Vector3(xA, DeckY(xA), rz), new Vector3(xB, DeckY(xB), rz),
                            lampS, in lamps, lightPositions, plinthS);
                    }
                }
            }
        }

        static void BuildQuayBench(MeshGen stoneGen, MeshGen woodGen, Vector3 pos, float yawDeg, float length = 1.88f)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => pos + rot * new Vector3(lx, ly, lz);
            float legX = length * 0.5f - 0.22f;

            stoneGen.AddBox(At(-legX, 0.21f, 0f), new Vector3(0.16f, 0.42f, 0.52f), yawDeg);
            stoneGen.AddBox(At( legX, 0.21f, 0f), new Vector3(0.16f, 0.42f, 0.52f), yawDeg);
            stoneGen.AddBox(At(-legX - 0.02f, 0.60f, -0.22f), new Vector3(0.08f, 0.40f, 0.08f), yawDeg);
            stoneGen.AddBox(At( legX + 0.02f, 0.60f, -0.22f), new Vector3(0.08f, 0.40f, 0.08f), yawDeg);

            woodGen.AddBox(At(0f, 0.44f,  0.12f), new Vector3(length, 0.06f, 0.22f), yawDeg);
            woodGen.AddBox(At(0f, 0.44f, -0.10f), new Vector3(length, 0.06f, 0.20f), yawDeg);
            woodGen.AddBox(At(0f, 0.68f, -0.20f), new Vector3(length, 0.14f, 0.06f), yawDeg);
            woodGen.AddBox(At(0f, 0.84f, -0.20f), new Vector3(length, 0.14f, 0.06f), yawDeg);
        }

        static void BuildQuayPlanter(
            MeshGen wallGen, MeshGen rimGen, MeshGen soilGen,
            MeshGen bushGen, MeshGen fernGen, MeshGen blossomGen, MeshGen wildflowerGen,
            Vector3 center, float sz, bool hasTree, int seed, in BotanicalTemplates flora)
        {
            const float sx = 0.80f, wallH = 0.26f, rimH = 0.05f, t = 0.10f;
            float hx = sx * 0.5f, hz = sz * 0.5f;

            // Dressed stone planter walls (lit_078), overhanging beveled rim (lit_079), and dark soil bed (lit_117)
            wallGen.AddBox(center + new Vector3(0f, wallH * 0.5f, hz - t * 0.5f), new Vector3(sx, wallH, t));
            wallGen.AddBox(center + new Vector3(0f, wallH * 0.5f, -hz + t * 0.5f), new Vector3(sx, wallH, t));
            wallGen.AddBox(center + new Vector3(-hx + t * 0.5f, wallH * 0.5f, 0f), new Vector3(t, wallH, sz - t * 2f));
            wallGen.AddBox(center + new Vector3( hx - t * 0.5f, wallH * 0.5f, 0f), new Vector3(t, wallH, sz - t * 2f));

            const float rimT = 0.13f, rimSz = 0.06f;
            rimGen.AddBox(center + new Vector3(0f, wallH + rimH * 0.5f, hz + rimSz * 0.5f - rimT * 0.5f), new Vector3(sx + rimSz, rimH, rimT));
            rimGen.AddBox(center + new Vector3(0f, wallH + rimH * 0.5f, -hz - rimSz * 0.5f + rimT * 0.5f), new Vector3(sx + rimSz, rimH, rimT));
            rimGen.AddBox(center + new Vector3(-hx - rimSz * 0.5f + rimT * 0.5f, wallH + rimH * 0.5f, 0f), new Vector3(rimT, rimH, sz + rimSz - rimT * 2f));
            rimGen.AddBox(center + new Vector3( hx + rimSz * 0.5f - rimT * 0.5f, wallH + rimH * 0.5f, 0f), new Vector3(rimT, rimH, sz + rimSz - rimT * 2f));

            float soilY = center.y + 0.24f;
            soilGen.AddBox(new Vector3(center.x, soilY - 0.02f, center.z), new Vector3(sx - t * 2f, 0.04f, sz - t * 2f));

            // Real textured botanical tufts inside the soil bed
            float baseAngle = (seed * 53f) % 360f;
            float endOff = Mathf.Max(0.26f, hz - 0.36f);
            float[] zSlots = hasTree ? new[] { -endOff, endOff } : new[] { -endOff, 0f, endOff };

            for (int i = 0; i < zSlots.Length; i++)
            {
                float yaw = baseAngle + i * 112f;
                float xOff = ((i + seed) % 2 == 0 ? 0.04f : -0.04f);
                Vector3 p = new Vector3(center.x + xOff, soilY - 0.02f, center.z + zSlots[i]);
                flora.BushPeony.Stamp(bushGen, p, yaw, new Vector3(0.46f, 0.90f, 0.46f));
                flora.FernRosette.Stamp(fernGen, p + Vector3.up * 0.02f, yaw + 38f, new Vector3(0.36f, 0.62f, 0.36f));

                var bl = ((i + seed) % 2 == 0) ? flora.PinkBlossomA : flora.PinkBlossomB;
                bl.Stamp(blossomGen, p + new Vector3(-0.04f, 0.14f, 0.02f), yaw + 15f, new Vector3(0.48f, 1.35f, 0.48f), tiltDegX: 8f);
                bl.Stamp(blossomGen, p + new Vector3(0.05f, 0.18f, -0.03f), yaw - 68f, new Vector3(0.44f, 1.30f, 0.44f), tiltDegX: -7f);
            }

            if (!hasTree)
            {
                flora.Wildflowers.Stamp(wildflowerGen, new Vector3(center.x - 0.03f, soilY + 0.08f, center.z - 0.12f), baseAngle + 24f, new Vector3(0.85f, 1.35f, 0.85f), tiltDegX: 6f);
                flora.Wildflowers.Stamp(wildflowerGen, new Vector3(center.x + 0.04f, soilY + 0.10f, center.z + 0.14f), baseAngle + 148f, new Vector3(0.80f, 1.30f, 0.80f), tiltDegX: -6f);
            }
            else
            {
                flora.Wildflowers.Stamp(wildflowerGen, new Vector3(center.x + 0.05f, soilY + 0.07f, center.z + endOff * 0.55f), baseAngle + 70f, new Vector3(0.75f, 1.25f, 0.75f));
                flora.Wildflowers.Stamp(wildflowerGen, new Vector3(center.x - 0.05f, soilY + 0.07f, center.z - endOff * 0.55f), baseAngle + 210f, new Vector3(0.75f, 1.25f, 0.75f));
            }
        }

        static void BuildWaterDepthGauge(MeshGen whiteGen, MeshGen redGen, Vector3 basePos, float dirX)
        {
            const float boardH = 1.06f;
            whiteGen.AddBox(basePos + new Vector3(dirX * 0.015f, boardH * 0.5f, 0f), new Vector3(0.03f, boardH, 0.22f));
            for (int i = 0; i < 6; i++)
            {
                float ty = 0.10f + i * 0.17f;
                redGen.AddBox(basePos + new Vector3(dirX * 0.025f, ty, -0.04f), new Vector3(0.025f, 0.06f, 0.11f));
            }
        }
    }
}
