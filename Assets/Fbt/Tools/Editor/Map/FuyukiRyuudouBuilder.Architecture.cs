using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    public static partial class FuyukiRyuudouBuilder
    {
        struct ArchMeshes
        {
            public Mesh RetainingWalls, RetainingCoping, MidLandings, Handrails;
            public Mesh KidanAndSandoGranite, CourtyardGraniteObs, SandoAndStepKerbs, GraniteSteps;
            public Mesh TsuijibeiBase, TsuijibeiPlaster, CourtyardWoodObs, CourtyardWoodIgnored;
            public Mesh TiledRoofs, BronzeAndIron, ChozuyaWater, CourtyardStoneObs, LanternGlow, PlanterSoil, PlanterBlossom;
            public Vector3[] LightPositions;
        }

        static ArchMeshes BuildArchitecture()
        {
            MeshGen wallGen = new MeshGen(), copingGen = new MeshGen(), midLandingGen = new MeshGen(), handrailGen = new MeshGen(),
                kidanSandoGen = new MeshGen(), graniteObsGen = new MeshGen(), kerbsIgnoreGen = new MeshGen(),
                stepsGen = new MeshGen(), tBaseGen = new MeshGen(), tPlasterGen = new MeshGen(),
                woodObsGen = new MeshGen(), woodIgnoreGen = new MeshGen(), roofGen = new MeshGen(),
                ironGen = new MeshGen(), waterGen = new MeshGen(), stoneObsGen = new MeshGen(),
                glowGen = new MeshGen(), soilGen = new MeshGen(), blossomGen = new MeshGen();

            BuildRetainingWallsAndHandrails(wallGen, copingGen, midLandingGen, handrailGen);
            BuildKidanStepsAndSando(kidanSandoGen, kerbsIgnoreGen, stepsGen);
            BuildTsuijibeiWalls(tBaseGen, tPlasterGen, woodIgnoreGen, roofGen, kerbsIgnoreGen);
            BuildTempleGate(graniteObsGen, woodObsGen, woodIgnoreGen, roofGen, kerbsIgnoreGen, 33.84f);
            BuildTempleGate(graniteObsGen, woodObsGen, woodIgnoreGen, roofGen, kerbsIgnoreGen, 15.60f);
            BuildChozuya(stoneObsGen, graniteObsGen, woodObsGen, woodIgnoreGen, roofGen, kerbsIgnoreGen, waterGen);
            BuildShoro(graniteObsGen, woodObsGen, woodIgnoreGen, roofGen, kerbsIgnoreGen, ironGen);
            BuildSaisenbakoAndEma(stoneObsGen, woodObsGen, woodIgnoreGen, roofGen, kerbsIgnoreGen, ironGen);
            BuildCornerPlanters(stoneObsGen, soilGen, blossomGen);
            BuildSouthForecourtAndAlleyProps(stoneObsGen, graniteObsGen, woodObsGen, kerbsIgnoreGen);
            var lightPositions = BuildIshiDoroLanterns(stoneObsGen, glowGen);
            return new ArchMeshes
            {
                RetainingWalls = wallGen.ToMesh("ryuudou_retaining_walls"), RetainingCoping = copingGen.ToMesh("ryuudou_retaining_coping"),
                MidLandings = midLandingGen.ToMesh("ryuudou_stair_mid_landings"),
                Handrails = handrailGen.ToMesh("ryuudou_stair_handrails"), KidanAndSandoGranite = kidanSandoGen.ToMesh("ryuudou_kidan_sando"),
                CourtyardGraniteObs = graniteObsGen.ToMesh("ryuudou_granite_obs"), SandoAndStepKerbs = kerbsIgnoreGen.ToMesh("ryuudou_sando_step_kerbs"),
                GraniteSteps = stepsGen.ToMesh("ryuudou_front_steps"), TsuijibeiBase = tBaseGen.ToMesh("ryuudou_tsuijibei_base"),
                TsuijibeiPlaster = tPlasterGen.ToMesh("ryuudou_tsuijibei_plaster"), CourtyardWoodObs = woodObsGen.ToMesh("ryuudou_wood_obs"),
                CourtyardWoodIgnored = woodIgnoreGen.ToMesh("ryuudou_wood_high"), TiledRoofs = roofGen.ToMesh("ryuudou_tiled_roofs"),
                BronzeAndIron = ironGen.ToMesh("ryuudou_bronze_iron"), ChozuyaWater = waterGen.ToMesh("ryuudou_chozuya_water"),
                CourtyardStoneObs = stoneObsGen.ToMesh("ryuudou_stone_obs"), LanternGlow = glowGen.ToMesh("ryuudou_lantern_glow"),
                PlanterSoil = soilGen.ToMesh("ryuudou_planter_soil"), PlanterBlossom = blossomGen.ToMesh("ryuudou_planter_blossom"),
                LightPositions = lightPositions,
            };
        }

        static void BuildRetainingWallsAndHandrails(MeshGen wallGen, MeshGen copingGen, MeshGen midLandingGen, MeshGen handrailGen)
        {
            const float Thick = 0.52f, RearThick = 0.40f, CopeW = 0.58f, CopeH = 0.065f;
            const float HighBot = 4.75f, WestBot = 2.20f, RearBot = 4.50f, BastionBot = 2.15f;
            const float HighTop = TempleY + 0.005f, MidTop = BastionY + 0.005f;

            // Upper 7.68m Retaining Walls (west of -88.30 closes behind Main Hall down to 4.50m; -88.30..-81.52 drops to 2.20m; east sits on 5.12m bastion; open at South Gate [-79.44, -75.28])
            var rearLoop = new[]
            {
                new Vector2(-88.30f, 15.44f),
                new Vector2(-94.36f, 15.44f),
                new Vector2(-94.36f, 34.00f),
                new Vector2(-88.30f, 34.00f),
            };
            wallGen.AddMiteredWallRun(rearLoop, RearBot, HighTop, RearThick);
            wallGen.AddMiteredWallRun(new[] { new Vector2(-88.30f, 15.44f), new Vector2(-81.52f, 15.44f) }, WestBot, HighTop, Thick);
            wallGen.AddMiteredWallRun(new[] { new Vector2(-81.52f, 15.44f), new Vector2(-79.44f, 15.44f) }, HighBot, HighTop, Thick);
            var upperSE = new[] { new Vector2(-75.28f, 15.44f), new Vector2(-73.24f, 15.44f), new Vector2(-73.24f, 21.56f) };
            wallGen.AddMiteredWallRun(upperSE, HighBot, HighTop, Thick);
            copingGen.AddMiteredCopingRun(upperSE, HighTop, CopeH, CopeW);
            var upperNE = new[] { new Vector2(-73.24f, 26.60f), new Vector2(-73.24f, 34.00f), new Vector2(-75.28f, 34.00f) };
            wallGen.AddMiteredWallRun(upperNE, HighBot, HighTop, Thick);
            copingGen.AddMiteredCopingRun(upperNE, HighTop, CopeH, CopeW);
            wallGen.AddMiteredWallRun(new[] { new Vector2(-79.44f, 34.00f), new Vector2(-81.52f, 34.00f) }, HighBot, HighTop, Thick);
            wallGen.AddMiteredWallRun(new[] { new Vector2(-81.52f, 34.00f), new Vector2(-88.30f, 34.00f) }, WestBot, HighTop, Thick);
            copingGen.AddMiteredCopingRun(
                new[]
                {
                    new Vector2(-79.44f, 15.44f),
                    new Vector2(-94.36f, 15.44f),
                    new Vector2(-94.36f, 34.00f),
                    new Vector2(-79.44f, 34.00f),
                },
                HighTop, CopeH, CopeW);

            // Mid 5.12m Bastion Retaining Walls & Low Cliff-Edge Parapets (open at South Stair_17a [-79.44, -75.28])
            var bastionSegments = new[]
            {
                new[] { new Vector2(-81.52f, 15.44f), new Vector2(-81.52f, 12.28f), new Vector2(-79.44f, 12.28f) },
                new[] { new Vector2(-75.28f, 12.28f), new Vector2(-67.80f, 12.28f), new Vector2(-67.80f, 21.56f) },
                new[] { new Vector2(-67.80f, 26.60f), new Vector2(-67.80f, 38.12f), new Vector2(-75.28f, 38.12f) },
                new[] { new Vector2(-79.44f, 38.12f), new Vector2(-81.52f, 38.12f), new Vector2(-81.52f, 34.00f) },
            };
            foreach (var seg in bastionSegments)
            {
                wallGen.AddMiteredWallRun(seg, BastionBot, MidTop, Thick);
                wallGen.AddMiteredWallRun(seg, MidTop, MidTop + 0.56f, 0.34f);
                copingGen.AddMiteredCopingRun(seg, MidTop + 0.56f, CopeH, 0.42f);
            }
            foreach (var px in new[]
            {
                new Vector2(-81.52f, 12.28f), new Vector2(-79.44f, 12.28f), new Vector2(-75.28f, 12.28f), new Vector2(-67.80f, 12.28f),
                new Vector2(-67.80f, 21.56f), new Vector2(-67.80f, 26.60f), new Vector2(-67.80f, 38.12f),
                new Vector2(-75.28f, 38.12f), new Vector2(-79.44f, 38.12f), new Vector2(-81.52f, 38.12f),
            }) wallGen.AddPier(px, BastionBot, MidTop + 0.68f, 0.56f, copingGen);

            // Enclosed Sloped Stair Cheek Walls & 5.12m Mid-Landing Balustrades
            foreach (float sz in new[] { 21.56f, 26.60f })
            {
                wallGen.AddSlopedWingBlock(new Vector2(-63.28f, sz), new Vector2(-67.80f, sz), BastionBot, ParkY + 0.06f, MidTop, 0.36f, copingGen);
                wallGen.AddMiteredWallRun(new[] { new Vector2(-67.80f, sz), new Vector2(-69.04f, sz) }, BastionBot, MidTop + 0.56f, 0.36f);
                copingGen.AddMiteredCopingRun(new[] { new Vector2(-67.80f, sz), new Vector2(-69.04f, sz) }, MidTop + 0.56f, CopeH, 0.44f);
                wallGen.AddSlopedWingBlock(new Vector2(-69.04f, sz), new Vector2(-73.24f, sz), HighBot, BastionY + 0.06f, HighTop, 0.36f, copingGen);
            }
            foreach (float sx in new[] { -79.44f, -75.28f })
            {
                wallGen.AddSlopedWingBlock(new Vector2(sx, 43.92f), new Vector2(sx, 39.76f), BastionBot, ParkY + 0.06f, MidTop, 0.36f, copingGen);
                wallGen.AddMiteredWallRun(new[] { new Vector2(sx, 39.76f), new Vector2(sx, 38.12f) }, BastionBot, MidTop + 0.56f, 0.36f);
                copingGen.AddMiteredCopingRun(new[] { new Vector2(sx, 39.76f), new Vector2(sx, 38.12f) }, MidTop + 0.56f, CopeH, 0.44f);
                wallGen.AddSlopedWingBlock(new Vector2(sx, 38.12f), new Vector2(sx, 34.00f), HighBot, BastionY + 0.06f, HighTop, 0.36f, copingGen);

                wallGen.AddSlopedWingBlock(new Vector2(sx, 5.52f), new Vector2(sx, 9.68f), BastionBot, ParkY + 0.06f, MidTop, 0.36f, copingGen);
                wallGen.AddMiteredWallRun(new[] { new Vector2(sx, 9.68f), new Vector2(sx, 11.28f) }, BastionBot, MidTop + 0.56f, 0.36f);
                copingGen.AddMiteredCopingRun(new[] { new Vector2(sx, 9.68f), new Vector2(sx, 11.28f) }, MidTop + 0.56f, CopeH, 0.44f);
                wallGen.AddSlopedWingBlock(new Vector2(sx, 11.28f), new Vector2(sx, 15.44f), BastionBot, BastionY + 0.06f, HighTop, 0.36f, copingGen);
            }

            // Flat monolithic granite 5.12m mid-landing slabs & continuous side kerbs
            midLandingGen.AddBox(new Vector3(-68.41f, 4.92f, 24.08f), new Vector3(1.30f, 0.40f, 4.68f));
            copingGen.AddBox(new Vector3(-68.40f, 5.148f, 21.77f), new Vector3(1.32f, 0.056f, 0.14f));
            copingGen.AddBox(new Vector3(-68.40f, 5.148f, 26.39f), new Vector3(1.32f, 0.056f, 0.14f));

            midLandingGen.AddBox(new Vector3(-77.36f, 4.92f, 38.95f), new Vector3(3.80f, 0.40f, 1.62f));
            copingGen.AddBox(new Vector3(-79.19f, 5.148f, 38.95f), new Vector3(0.14f, 0.056f, 1.64f));
            copingGen.AddBox(new Vector3(-75.53f, 5.148f, 38.95f), new Vector3(0.14f, 0.056f, 1.64f));

            wallGen.AddBox(new Vector3(-77.36f, 3.45f, 10.48f), new Vector3(3.80f, 2.60f, 1.64f));
            midLandingGen.AddBox(new Vector3(-77.36f, 4.92f, 10.48f), new Vector3(3.80f, 0.40f, 1.64f));
            copingGen.AddBox(new Vector3(-79.19f, 5.148f, 10.48f), new Vector3(0.14f, 0.056f, 1.66f));
            copingGen.AddBox(new Vector3(-75.53f, 5.148f, 10.48f), new Vector3(0.14f, 0.056f, 1.66f));

            // 5.12m West Emiya Grove Retaining Wall + Parapet & enclosed Stair_16_NWEmiyaGrove cheek walls
            var nwWest = new[] { new Vector2(-79.52f, 54.00f), new Vector2(-79.52f, 47.92f), new Vector2(-74.32f, 47.92f) };
            wallGen.AddMiteredWallRun(nwWest, BastionBot, MidTop + 0.46f, 0.48f);
            copingGen.AddMiteredCopingRun(nwWest, MidTop + 0.46f, CopeH, 0.56f);
            wallGen.AddPier(new Vector2(-79.52f, 47.92f), BastionBot, MidTop + 0.56f, 0.56f, copingGen);
            wallGen.AddPier(new Vector2(-74.32f, 47.92f), BastionBot, MidTop + 0.56f, 0.54f, copingGen);
            foreach (float sx in new[] { -74.32f, -72.08f })
            {
                wallGen.AddSlopedWingBlock(new Vector2(sx, 45.52f), new Vector2(sx, 48.12f), BastionBot, ParkY + 0.06f, MidTop, 0.28f, copingGen);
                wallGen.AddBox(new Vector3(sx, 4.46f, 48.90f), new Vector3(0.24f, 1.33f, 1.56f));
                copingGen.AddBox(new Vector3(sx, MidTop + 0.025f, 48.90f), new Vector3(0.30f, 0.05f, 1.58f));
            }

            // Center Steel/Bronze Handrails on Stair_14a/b, Stair_15a/b, Stair_16_NWEmiyaGrove and Stair_17a/b
            AddStairCenterHandrail(handrailGen, new Vector3(-63.28f, ParkY, 24.08f), new Vector3(-67.76f, BastionY, 24.08f));
            AddStairCenterHandrail(handrailGen, new Vector3(-69.04f, BastionY, 24.08f), new Vector3(-73.24f, TempleY, 24.08f));
            AddStairCenterHandrail(handrailGen, new Vector3(-77.36f, BastionY, 38.16f), new Vector3(-77.36f, TempleY, 34.00f));
            AddStairCenterHandrail(handrailGen, new Vector3(-77.36f, ParkY, 43.92f), new Vector3(-77.36f, BastionY, 39.76f));
            AddStairCenterHandrail(handrailGen, new Vector3(-73.20f, ParkY, 45.52f), new Vector3(-73.20f, BastionY, 49.68f));
            AddStairCenterHandrail(handrailGen, new Vector3(-77.36f, BastionY, 11.28f), new Vector3(-77.36f, TempleY, 15.44f));
            AddStairCenterHandrail(handrailGen, new Vector3(-77.36f, ParkY, 5.52f), new Vector3(-77.36f, BastionY, 9.68f));
        }

        static void AddStairCenterHandrail(MeshGen hg, Vector3 bot, Vector3 top)
        {
            const float railH = 0.78f;
            for (int i = 0; i <= 3; i++)
                hg.AddBox(Vector3.Lerp(bot, top, i / 3f) + Vector3.up * (railH * 0.5f), new Vector3(0.045f, railH, 0.045f));
            Vector3 a = bot + Vector3.up * railH, b = top + Vector3.up * railH, d = b - a;
            float len = d.magnitude;
            hg.AddBox((a + b) * 0.5f, new Vector3(0.05f, 0.05f, len + 0.08f),
                yawDeg: Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, tiltDegX: -Mathf.Asin(d.y / len) * Mathf.Rad2Deg);
        }

        static void BuildKidanStepsAndSando(MeshGen graniteGen, MeshGen kerbGen, MeshGen stepGen)
        {
            // Rear granite deck paving the extended western hall precinct (X in [-94.36, -88.00], Z in [15.44, 34.00], Y = 7.20..7.68m)
            graniteGen.AddBox(new Vector3(-91.18f, 7.44f, 24.72f), new Vector3(6.36f, 0.48f, 18.56f));

            // Main Hall Kidan stone plinth (X in [-93.65, -85.56], Z in [16.15, 33.80], Y = 7.60..7.86m) & front steps
            graniteGen.AddBox(new Vector3(-89.605f, 7.73f, 24.975f), new Vector3(8.09f, 0.26f, 17.65f));
            kerbGen.AddBox(new Vector3(-85.54f, 7.835f, 24.975f), new Vector3(0.14f, 0.07f, 17.72f));

            float stepRise = (8.05f - TempleY) / 3f;
            for (int i = 0; i < 3; i++)
            {
                float xMax = -84.16f - i * 0.32f, xMin = xMax - (i == 2 ? 0.44f : 0.32f);
                float yTop = TempleY + (i + 1) * stepRise, h = yTop - (TempleY - 0.04f);
                stepGen.AddBox(new Vector3((xMin + xMax) * 0.5f, (TempleY - 0.04f) + h * 0.5f, 25.08f), new Vector3(xMax - xMin, h, 3.76f));
            }
            foreach (float cz in new[] { 23.12f, 27.04f })
                kerbGen.AddBox(new Vector3(-84.86f, 7.87f, cz), new Vector3(1.42f, 0.38f, 0.16f));

            // Ceremonial Sando Ishidatami granite flagstones (E-W + North & South branches)
            for (int ix = 0; ix < 10; ix++)
            {
                float x = -84.16f + (ix + 0.5f) * 1.078f;
                for (int iz = 0; iz < 3; iz++)
                    stepGen.AddBox(new Vector3(x, 7.692f, 22.87f + (iz + 0.5f) * 1.153f), new Vector3(1.038f, 0.024f, 1.113f));
            }
            kerbGen.AddBox(new Vector3(-81.37f, 7.698f, 22.69f), new Vector3(5.58f, 0.028f, 0.18f));
            kerbGen.AddBox(new Vector3(-74.76f, 7.698f, 22.69f), new Vector3(2.76f, 0.028f, 0.18f));
            kerbGen.AddBox(new Vector3(-81.41f, 7.698f, 26.51f), new Vector3(5.50f, 0.028f, 0.18f));
            kerbGen.AddBox(new Vector3(-74.72f, 7.698f, 26.51f), new Vector3(2.68f, 0.028f, 0.18f));

            for (int iz = 0; iz < 7; iz++)
            {
                float z = 26.60f + (iz + 0.5f) * 1.057f;
                for (int ix = 0; ix < 2; ix++)
                    stepGen.AddBox(new Vector3(-78.42f + (ix + 0.5f) * 1.06f, 7.692f, z), new Vector3(1.02f, 0.024f, 1.017f));
            }
            kerbGen.AddBox(new Vector3(-78.58f, 7.698f, 30.30f), new Vector3(0.16f, 0.028f, 7.40f));
            kerbGen.AddBox(new Vector3(-76.14f, 7.698f, 30.30f), new Vector3(0.16f, 0.028f, 7.40f));

            for (int iz = 0; iz < 7; iz++)
            {
                float z = 15.44f + (iz + 0.5f) * 1.047f;
                for (int ix = 0; ix < 2; ix++)
                    stepGen.AddBox(new Vector3(-78.42f + (ix + 0.5f) * 1.06f, 7.692f, z), new Vector3(1.02f, 0.024f, 1.007f));
            }
            kerbGen.AddBox(new Vector3(-78.58f, 7.698f, 19.12f), new Vector3(0.16f, 0.028f, 7.16f));
            kerbGen.AddBox(new Vector3(-76.14f, 7.698f, 19.12f), new Vector3(0.16f, 0.028f, 7.16f));
        }

        static void BuildTsuijibeiWalls(MeshGen baseGen, MeshGen plasterGen, MeshGen woodGen, MeshGen roofGen, MeshGen ridgeGen)
        {
            var runs = new (Vector2 a, Vector2 b)[]
            {
                (new Vector2(-94.36f, 15.44f), new Vector2(-79.32f, 15.44f)),
                (new Vector2(-75.40f, 15.44f), new Vector2(-73.24f, 15.44f)),
                (new Vector2(-73.24f, 15.44f), new Vector2(-73.24f, 21.40f)),
                (new Vector2(-73.24f, 26.76f), new Vector2(-73.24f, 34.00f)),
                (new Vector2(-73.24f, 34.00f), new Vector2(-75.40f, 34.00f)),
                (new Vector2(-79.32f, 34.00f), new Vector2(-94.36f, 34.00f)),
                (new Vector2(-94.36f, 15.44f), new Vector2(-94.36f, 34.00f)),
            };
            foreach (var (a, b) in runs)
            {
                Vector2 d = b - a; float len = d.magnitude; if (len < 0.2f) continue;
                Vector2 mid = (a + b) * 0.5f; float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                baseGen.AddBox(new Vector3(mid.x, TempleY + 0.32f, mid.y), new Vector3(0.42f, 0.64f, len + 0.16f), yaw);
                plasterGen.AddBox(new Vector3(mid.x, TempleY + 1.34f, mid.y), new Vector3(0.34f, 1.40f, len), yaw);
                woodGen.AddBox(new Vector3(mid.x, TempleY + 0.66f, mid.y), new Vector3(0.38f, 0.07f, len + 0.08f), yaw);
                woodGen.AddBox(new Vector3(mid.x, TempleY + 2.04f, mid.y), new Vector3(0.42f, 0.09f, len + 0.12f), yaw);
                roofGen.AddPitchedRoof(new Vector3(mid.x, TempleY, mid.y), 0.90f, len + 0.28f, 2.08f, 2.52f, yaw);
                ridgeGen.AddBox(new Vector3(mid.x, TempleY + 2.54f, mid.y), new Vector3(0.16f, 0.10f, len + 0.30f), yaw);
                int posts = Mathf.Max(2, Mathf.RoundToInt(len / 2.4f) + 1);
                for (int i = 0; i < posts; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)(posts - 1));
                    woodGen.AddBox(new Vector3(p.x, TempleY + 1.35f, p.y), new Vector3(0.40f, 1.38f, 0.12f), yaw);
                }
            }
        }

        static void BuildTempleGate(MeshGen graniteObsGen, MeshGen woodObsGen, MeshGen woodHighGen, MeshGen roofGen, MeshGen ridgeGen, float gateZ)
        {
            float Z = gateZ;
            const float LeftX = -79.24f, RightX = -75.48f, MidX = -77.36f;
            foreach (float px in new[] { LeftX, RightX })
            {
                graniteObsGen.AddBox(new Vector3(px, TempleY + 0.21f, Z), new Vector3(0.54f, 0.42f, 0.54f));
                woodObsGen.AddTaperedCylinder(new Vector3(px, TempleY + 0.42f, Z), 0.19f, 0.17f, 3.60f, 12);
                foreach (float dz in new[] { -0.46f, 0.46f })
                {
                    graniteObsGen.AddBox(new Vector3(px, TempleY + 0.16f, Z + dz), new Vector3(0.32f, 0.32f, 0.32f));
                    woodObsGen.AddBox(new Vector3(px, TempleY + 1.66f, Z + dz), new Vector3(0.16f, 2.70f, 0.16f));
                }
                woodHighGen.AddBox(new Vector3(px, TempleY + 2.95f, Z), new Vector3(0.18f, 0.20f, 1.18f));
            }
            woodHighGen.AddBox(new Vector3(MidX, TempleY + 3.02f, Z), new Vector3(5.30f, 0.24f, 0.24f));
            woodHighGen.AddBox(new Vector3(MidX, TempleY + 3.82f, Z), new Vector3(5.65f, 0.28f, 0.34f));
            roofGen.AddPitchedRoof(new Vector3(MidX, TempleY, Z), 2.10f, 6.20f, 3.92f, 4.72f, 90f);
            ridgeGen.AddBox(new Vector3(MidX, TempleY + 4.75f, Z), new Vector3(6.30f, 0.14f, 0.22f));
            foreach (float sx in new[] { -3.08f, 3.08f })
                ridgeGen.AddBox(new Vector3(MidX + sx, TempleY + 4.86f, Z), new Vector3(0.18f, 0.22f, 0.26f));
        }

        static void AddRectRing(MeshGen g, Vector3 c, float y, float spanX, float spanZ, float t, float h)
        {
            g.AddBox(c + new Vector3(0f, y, -(spanZ - t) * 0.5f), new Vector3(spanX, h, t));
            g.AddBox(c + new Vector3(0f, y,  (spanZ - t) * 0.5f), new Vector3(spanX, h, t));
            g.AddBox(c + new Vector3(-(spanX - t) * 0.5f, y, 0f), new Vector3(t, h, spanZ - t * 2f));
            g.AddBox(c + new Vector3( (spanX - t) * 0.5f, y, 0f), new Vector3(t, h, spanZ - t * 2f));
        }

        static void BuildChozuya(
            MeshGen stoneObsGen, MeshGen graniteObsGen, MeshGen woodObsGen,
            MeshGen woodHighGen, MeshGen roofGen, MeshGen ridgeGen, MeshGen waterGen)
        {
            Vector3 c = new Vector3(-81.80f, TempleY, 18.20f);
            stoneObsGen.AddBox(c + Vector3.up * 0.07f, new Vector3(3.00f, 0.14f, 2.40f));
            foreach (float sx in new[] { -1.15f, 1.15f })
            foreach (float sz in new[] { -0.85f, 0.85f })
                woodObsGen.AddBox(c + new Vector3(sx, 1.34f, sz), new Vector3(0.16f, 2.40f, 0.16f));
            AddRectRing(woodHighGen, c, 2.48f, 2.46f, 1.86f, 0.16f, 0.16f);
            roofGen.AddPitchedRoof(c, 2.85f, 3.55f, 2.54f, 3.35f, 90f);
            ridgeGen.AddBox(c + Vector3.up * 3.37f, new Vector3(3.60f, 0.11f, 0.16f));
            graniteObsGen.AddBox(c + Vector3.up * 0.44f, new Vector3(1.65f, 0.60f, 1.05f));
            AddRectRing(graniteObsGen, c, 0.80f, 1.65f, 1.05f, 0.17f, 0.14f);
            waterGen.AddBox(c + Vector3.up * 0.79f, new Vector3(1.30f, 0.02f, 0.71f));
        }

        static void BuildShoro(
            MeshGen graniteObsGen, MeshGen woodObsGen, MeshGen woodHighGen,
            MeshGen roofGen, MeshGen ridgeGen, MeshGen ironGen)
        {
            Vector3 c = new Vector3(-81.60f, TempleY, 31.40f);
            graniteObsGen.AddBox(c + Vector3.up * 0.12f, new Vector3(3.20f, 0.24f, 3.20f));
            graniteObsGen.AddBox(c + Vector3.up * 0.32f, new Vector3(2.70f, 0.16f, 2.70f));
            foreach (float sx in new[] { -1.05f, 1.05f })
            foreach (float sz in new[] { -1.05f, 1.05f })
                woodObsGen.AddBox(c + new Vector3(sx, 1.75f, sz), new Vector3(0.20f, 2.70f, 0.20f));
            AddRectRing(woodHighGen, c, 3.00f, 2.30f, 2.30f, 0.20f, 0.20f);
            woodHighGen.AddBox(c + Vector3.up * 3.02f, new Vector3(0.22f, 0.22f, 2.20f));
            roofGen.AddPitchedRoof(c, 3.80f, 3.80f, 3.05f, 4.15f, 0f);
            ridgeGen.AddBox(c + Vector3.up * 4.18f, new Vector3(0.18f, 0.14f, 3.85f));
            ironGen.AddBox(c + Vector3.up * 2.74f, new Vector3(0.14f, 0.42f, 0.14f));
            ironGen.AddTaperedCylinder(c + Vector3.up * 1.48f, 0.46f, 0.34f, 1.08f, 12);
            woodHighGen.AddBox(c + new Vector3(0.95f, 1.72f, 0f), new Vector3(0.14f, 0.14f, 1.65f));
        }

        static void BuildSaisenbakoAndEma(
            MeshGen stoneObsGen, MeshGen woodObsGen, MeshGen woodHighGen,
            MeshGen roofGen, MeshGen ridgeGen, MeshGen ironGen)
        {
            Vector3 s = new Vector3(-84.62f, 7.86f, 25.08f);
            stoneObsGen.AddBox(s + Vector3.up * 0.06f, new Vector3(0.96f, 0.12f, 1.92f));
            woodObsGen.AddBox(s + Vector3.up * 0.47f, new Vector3(0.86f, 0.70f, 1.80f));
            for (int k = -3; k <= 3; k++)
                woodHighGen.AddBox(s + new Vector3(0f, 0.85f, k * 0.24f), new Vector3(0.88f, 0.06f, 0.07f));
            foreach (float sz in new[] { -0.87f, 0.87f })
                ironGen.AddBox(s + new Vector3(0f, 0.50f, sz), new Vector3(0.89f, 0.08f, 0.05f));

            Vector3 e = new Vector3(-75.20f, TempleY, 32.40f);
            foreach (float sx in new[] { -0.85f, 0.85f })
            {
                stoneObsGen.AddBox(e + new Vector3(sx, 0.12f, 0f), new Vector3(0.28f, 0.24f, 0.28f));
                woodObsGen.AddBox(e + new Vector3(sx, 1.12f, 0f), new Vector3(0.14f, 1.76f, 0.14f));
            }
            foreach (float ry in new[] { 0.62f, 1.04f, 1.46f })
            {
                woodObsGen.AddBox(e + new Vector3(0f, ry, 0f), new Vector3(1.76f, 0.06f, 0.08f));
                for (int p = -3; p <= 3; p++)
                    woodHighGen.AddBox(e + new Vector3(p * 0.21f, ry - 0.13f, 0.04f), new Vector3(0.14f, 0.16f, 0.03f));
            }
            roofGen.AddPitchedRoof(e, 0.76f, 2.08f, 1.98f, 2.34f, 90f);
            ridgeGen.AddBox(e + Vector3.up * 2.35f, new Vector3(2.12f, 0.08f, 0.12f));
        }

        static void BuildCornerPlanters(MeshGen stoneObsGen, MeshGen soilGen, MeshGen blossomGen)
        {
            foreach (var p in new[] { new Vector3(-74.65f, TempleY, 19.60f), new Vector3(-74.65f, TempleY, 29.20f) })
            {
                AddRectRing(stoneObsGen, p, 0.13f, 1.80f, 1.80f, 0.18f, 0.26f);
                soilGen.AddBox(p + Vector3.up * 0.09f, new Vector3(1.44f, 0.18f, 1.44f));
                blossomGen.AddBox(p + new Vector3(0.22f, 0.185f, -0.18f), new Vector3(0.45f, 0.015f, 0.40f), 25f);
                blossomGen.AddBox(p + new Vector3(-0.26f, 0.185f, 0.24f), new Vector3(0.38f, 0.015f, 0.36f), -18f);
            }
        }

        static Vector3[] BuildIshiDoroLanterns(MeshGen stoneGen, MeshGen glowGen)
        {
            var baseSpots = new[]
            {
                new Vector3(-63.10f, ParkY,    21.40f), new Vector3(-63.10f, ParkY,    26.76f),
                new Vector3(-68.60f, BastionY, 20.80f), new Vector3(-68.60f, BastionY, 27.36f),
                new Vector3(-74.00f, TempleY,  22.15f), new Vector3(-74.00f, TempleY,  27.05f),
                new Vector3(-83.40f, TempleY,  22.15f), new Vector3(-83.40f, TempleY,  27.05f),
                new Vector3(-79.45f, TempleY,  28.60f), new Vector3(-75.35f, TempleY,  30.20f),
                new Vector3(-79.45f, TempleY,  20.60f), new Vector3(-75.35f, TempleY,  17.40f),
                new Vector3(-80.05f, ParkY,    44.10f), new Vector3(-75.40f, ParkY,    47.20f),
                new Vector3(-74.65f, BastionY, 53.60f), new Vector3(-69.20f, BastionY, 58.85f),
            };
            var groveSpots = SouthGroveLanternSpots();
            var spots = new Vector3[baseSpots.Length + groveSpots.Length];
            baseSpots.CopyTo(spots, 0);
            groveSpots.CopyTo(spots, baseSpots.Length);
            var lights = new Vector3[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 p = spots[i];
                stoneGen.AddBox(p + Vector3.up * 0.08f, new Vector3(0.56f, 0.16f, 0.56f));
                stoneGen.AddBox(p + Vector3.up * 0.62f, new Vector3(0.24f, 0.92f, 0.24f));
                stoneGen.AddBox(p + Vector3.up * 1.15f, new Vector3(0.48f, 0.14f, 0.48f));
                foreach (float sx in new[] { -0.14f, 0.14f }) foreach (float sz in new[] { -0.14f, 0.14f })
                    stoneGen.AddBox(p + new Vector3(sx, 1.39f, sz), new Vector3(0.06f, 0.34f, 0.06f));
                glowGen.AddBox(p + Vector3.up * 1.39f, new Vector3(0.24f, 0.28f, 0.24f));
                stoneGen.AddBox(p + Vector3.up * 1.63f, new Vector3(0.68f, 0.14f, 0.68f));
                stoneGen.AddBox(p + Vector3.up * 1.76f, new Vector3(0.42f, 0.12f, 0.42f));
                stoneGen.AddBox(p + Vector3.up * 1.90f, new Vector3(0.14f, 0.16f, 0.14f));
                lights[i] = p + Vector3.up * 1.42f;
            }
            return lights;
        }

        static void WireReliefPrefab(Dictionary<string, Mesh> trimmedRelief, in ArchMeshes arch, Material wallMat, Material copingMat, Material stepMat, Material ironMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    if (trimmedRelief.TryGetValue(mf.gameObject.name, out var tm)) mf.sharedMesh = tm;
                var fuyukiRelief = root.transform.Find("FuyukiRelief") ?? root.transform;
                var old = fuyukiRelief.Find("RyuudouWalls");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var group = new GameObject("RyuudouWalls");
                group.transform.SetParent(fuyukiRelief, false);
                FuyukiDistrictUtils.AddNode(group.transform, "RyuudouRetainingWalls", arch.RetainingWalls, wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "RyuudouRetainingCoping", arch.RetainingCoping, copingMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "RyuudouStairMidLandings", arch.MidLandings, stepMat, MapSurfaceKind.WalkableGround, false);
                FuyukiDistrictUtils.AddNode(group.transform, "RyuudouStairHandrails", arch.Handrails, ironMat, MapSurfaceKind.Ignored, false);
                PrefabUtility.SaveAsPrefabAsset(root, ReliefPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void WireArenaBasePrefab(
            Dictionary<string, Mesh> trimmedArena, in ArchMeshes arch,
            Material wallMat, Material copingMat, Material stepMat, Material plasterMat,
            Material woodMat, Material roofMat, Material darkGraniteMat, Material ironMat,
            Material waterMat, Material glowMat, Material soilMat, Material blossomMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var nm in ArenaDisableProps)
                {
                    var t = FuyukiDistrictUtils.FindChildByName(root.transform, nm);
                    if (t != null) t.gameObject.SetActive(false);
                }
                foreach (var kv in trimmedArena)
                {
                    var t = FuyukiDistrictUtils.FindChildByName(root.transform, kv.Key);
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf)) mf.sharedMesh = kv.Value;
                }
                var old = root.transform.Find("RyuudouCourtyard");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var g = new GameObject("RyuudouCourtyard");
                g.transform.SetParent(root.transform, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouKidanAndSando", arch.KidanAndSandoGranite, wallMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouCourtyardGraniteObs", arch.CourtyardGraniteObs, wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouSandoAndStepKerbs", arch.SandoAndStepKerbs, copingMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouFrontGraniteSteps", arch.GraniteSteps, stepMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouTsuijibeiBase", arch.TsuijibeiBase, wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouTsuijibeiPlaster", arch.TsuijibeiPlaster, plasterMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouCourtyardWoodObs", arch.CourtyardWoodObs, woodMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouCourtyardWoodHigh", arch.CourtyardWoodIgnored, woodMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouTiledRoofs", arch.TiledRoofs, roofMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouBronzeAndIron", arch.BronzeAndIron, ironMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouChozuyaWater", arch.ChozuyaWater, waterMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouCourtyardStoneObs", arch.CourtyardStoneObs, copingMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouLanternGlow", arch.LanternGlow, glowMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouPlanterSoil", arch.PlanterSoil, soilMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "RyuudouPlanterBlossom", arch.PlanterBlossom, blossomMat, MapSurfaceKind.Ignored, false);
                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void WireOutskirtsPrefab(Mesh outGround)
        {
            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                bool dirty = false;
                if (outGround != null)
                {
                    var gt = root.transform.Find("FuyukiOutskirts/outskirts_ground");
                    if (gt != null && gt.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != outGround)
                    {
                        mf.sharedMesh = outGround;
                        dirty = true;
                    }
                }

                // Suppress OutskirtsPort inst_* trees overlapping the Ryuudou West hall perimeter without touching other regions.
                foreach (var tf in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!tf.gameObject.name.StartsWith("inst_", StringComparison.Ordinal)) continue;
                    Vector3 p = tf.position;
                    if (p.x >= -96.5f && p.x <= -84.2f && p.z >= 13.8f && p.z <= 36.2f && tf.gameObject.activeSelf)
                    {
                        tf.gameObject.SetActive(false);
                        dirty = true;
                    }
                }

                if (dirty) PrefabUtility.SaveAsPrefabAsset(root, OutskirtsPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void UpdateRyuudouTrees()
        {
            var sakuraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SakuraPrefabPath);
            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var old = root.transform.Find("RyuudouTempleTrees");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    Vector3 p = tr.transform.position;
                    bool inBlocked = (p.x >= -74.0f && p.x <= -62.5f && p.z >= 21.2f && p.z <= 27.0f)
                        || (p.x >= -80.0f && p.x <= -74.7f && p.z >= 33.5f && p.z <= 46.2f)
                        || (p.x >= -80.0f && p.x <= -74.7f && p.z >= 5.0f && p.z <= 15.6f)
                        || (p.x >= -88.0f && p.x <= -73.0f && p.z >= 15.4f && p.z <= 34.1f)
                        || (p.x >= -74.7f && p.x <= -71.7f && p.z >= 42.4f && p.z <= 61.2f)
                        || (p.x >= -74.5f && p.x <= -64.5f && p.z >= 56.2f && p.z <= 58.6f);
                    if (inBlocked) { if (tr.gameObject.activeSelf) tr.gameObject.SetActive(false); continue; }
                    if (!tr.gameObject.activeSelf || p.x < -83.0f || p.x > -60.0f || p.z < -1.5f || p.z > 55.2f) continue;
                    bool inSchool = (p.x >= -65.96f && p.z <= 22.60f)
                        || (p.x >= -70.50f && p.x <= -65.50f && p.z >= 8.20f && p.z <= 11.50f);
                    if (inSchool) continue;
                    if (p.z > 46.2f && (p.x < -79.5f || p.x > -71.8f)) continue;
                    float targetY = (p.x >= -79.5f && p.x <= -71.8f && p.z >= 48.0f && p.z <= 55.2f)
                        ? BastionY
                        : ((p.x >= -81.52f && p.x <= -67.76f && p.z >= 12.24f && p.z <= 38.16f) ? BastionY : ParkY);
                    if (Mathf.Abs(p.y - targetY) > 0.02f) tr.transform.position = new Vector3(p.x, targetY, p.z);
                }
                if (sakuraPrefab != null)
                {
                    var group = new GameObject("RyuudouTempleTrees");
                    group.transform.SetParent(root.transform, false);
                    Color sakuraTint = new Color(1f, 0.69f, 0.78f, 0f);
                    var spots = new[] { (new Vector3(-74.65f, TempleY, 19.60f), 35f), (new Vector3(-74.65f, TempleY, 29.20f), 145f) };
                    for (int i = 0; i < spots.Length; i++)
                    {
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(sakuraPrefab, group.transform);
                        inst.name = $"RyuudouCourtyardSakura_{i:00}";
                        inst.transform.SetLocalPositionAndRotation(spots[i].Item1, Quaternion.Euler(0f, spots[i].Item2, 0f));
                        inst.transform.localScale = Vector3.one * 0.78f;
                        if (inst.TryGetComponent<FuyukiTreeInstance>(out var tree)) tree.Tint = sakuraTint;
                    }
                }
                CurateSouthGroveTrees(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
