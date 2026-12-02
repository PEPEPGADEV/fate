using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    public static partial class FuyukiSWParkBuilder
    {
        internal static readonly Rect SchoolFoliageTrimBox = Rect.MinMaxRect(-66.60f, -2.60f, -42.00f, 26.50f);

        internal static readonly string[] SchoolFoliageToTrim =
        {
            "m_bush_ti10_01_68_-2_0",
            "m_bush_ti10_01_fade_125_-2_0",
            "m_campfire_rocks001_69_-2_0",
            "m_campfire_rocks001_69_-2_-1",
            "m_flowers_00_79_-2_0",
            "m_plants001_92_-2_0",
            "m_tree_oak_leaves_05_114_-2_0",
            "m_bush_ti10_01_28_-2_0",
        };

        const float SchoolY = 3.84f;
        const float TerracesY = 2.56f;
        const float SchoolWallBot = 2.15f;
        const float SchoolWallTop = 3.845f;
        const float SchoolCopeH = 0.065f;
        const float SchoolFenceY = SchoolWallTop + SchoolCopeH; // 3.910m

        static bool IsExtendedFrontStairNECorner(float wx, float wz) =>
            wx > -38.80f && wx <= -36.68f && wz >= 14.50f && wz <= 17.70f
            && (wx - wz) > -54.34f && (wx - wz) <= -51.34f
            && ((wx + 36.577f) * 1.033f + (wz - 14.766f) * 1.983f) > -0.15f;

        static bool IsNativeFrontSchoolStairs(float wx, float wz) =>
            (wx >= -59.55f && wx <= -53.65f && wz >= -2.40f && wz <= 0.25f)
            || (wx >= -54.25f && wx <= -36.50f && wz >= -2.40f && wz <= 15.85f
                && (wx - wz) >= -54.30f && (wx - wz) <= -51.38f
                && !IsExtendedFrontStairNECorner(wx, wz));

        public static void ApplySchoolAndSWHeightShaping(float wx, float wz, ref float y)
        {
            if (wx < -70.60f || wx > -35.20f || wz < -17.00f || wz > 28.00f)
                return;
            if (IsNativeFrontSchoolStairs(wx, wz))
                return;

            TryEvaluateSchoolAndSWY(wx, wz, ref y);
        }

        public static void PostCarveSchoolAndSWClamp(float wx, float wz, ref float y)
        {
            if (wx < -70.60f || wx > -35.20f || wz < -17.00f || wz > 28.00f)
                return;

            // Preserve stair treads for Stair_10_SchoolBack, Stair_13_SchoolWestPark, and native steps_0
            if (wx >= -61.90f && wx <= -58.90f && wz >= 19.56f && wz <= 22.52f)
                return;
            if (wx >= -68.76f && wx <= -65.80f && wz >= 8.36f && wz <= 11.32f)
                return;
            if (IsNativeFrontSchoolStairs(wx, wz))
                return;

            TryEvaluateSchoolAndSWY(wx, wz, ref y);
        }

        static void TryEvaluateSchoolAndSWY(float wx, float wz, ref float y)
        {
            // 1. SW Pocket Park plateau + outer U-wall skirt
            if (wx >= -60.96f && wx <= -46.84f && wz >= -15.56f && wz <= -11.95f)
            {
                y = ParkY;
                return;
            }
            if (y > TerracesY && wx >= -62.20f && wx <= -45.60f && wz >= -16.80f && wz <= -12.00f)
            {
                y = TerracesY;
                return;
            }

            // 2. School 3.84m plateau (West/SW dome platform, North & Court plateau, Konbini & Zakkyo 39 corner)
            if (wx >= -65.72f && wx <= -59.50f && wz >= -1.44f && wz <= 7.12f)
            {
                y = SchoolY;
                return;
            }
            if (wx >= -65.72f && wx <= -43.56f && wz > 7.12f && wz <= 19.48f
                && !((wx - wz) > -53.60f && wz < 16.00f))
            {
                y = SchoolY;
                return;
            }
            // 2a. Carve Relief cleanly beneath the extended NE diagonal school stair corner
            if (IsExtendedFrontStairNECorner(wx, wz))
            {
                float t = Mathf.InverseLerp(-51.343f, -54.020f, wx - wz);
                y = Mathf.Lerp(2.8865f, SchoolY, t) - 0.24f;
                return;
            }

            if (wx > -43.56f && wx <= -36.84f && wz >= 10.20f && wz <= 26.20f && (wx - wz) <= -54.34f)
            {
                y = SchoolY;
                return;
            }

            // 3. Surrounding 2.56m terraces (leaving Ryuudou extra_stairs at X in [-72..-63.36], Z in [22.98..25.34] intact)
            if (wx >= -70.40f && wx <= -65.96f && wz >= -2.60f && wz <= 21.80f)
            {
                y = TerracesY;
                return;
            }
            if (wx >= -66.20f && wx <= -59.60f && wz >= -2.50f && wz <= -1.64f)
            {
                y = TerracesY;
                return;
            }
            if (wx >= -63.20f && wx <= -43.60f && wz >= 19.72f && wz <= 26.60f)
            {
                y = TerracesY;
                return;
            }
            if (wx >= -66.00f && wx < -63.20f && wz >= 19.72f && wz <= 22.20f)
            {
                y = TerracesY;
                return;
            }
            if (wx > -43.60f && wx <= -36.60f && wz >= 26.44f && wz <= 28.00f)
            {
                y = TerracesY;
                return;
            }
            // Keep Relief cleanly below 2.83m pink sidewalk behind Konbini/Zakkyo & NE stair cheek
            if (wx >= -36.60f && wx <= -35.40f && wz >= 14.50f && wz <= 27.80f)
            {
                if (y > 2.76f) y = 2.76f;
                return;
            }

            // 4. Keep NW 135-deg intersection roadbed & sidewalk Relief comfortably below 2.60m asphalt (prevents grass poke-through)
            if (wx >= -56.00f && wx <= -45.40f && wz >= -10.50f && wz <= 4.70f
                && (wz < -2.38f || (wx - wz) > -51.38f))
            {
                if (y > 2.54f) y = 2.54f;
            }
        }

        internal static SchoolCampusResult BuildSchoolCampusAndSportsCourt(
            List<Mesh> allMeshes, in LampTemplates lamps, List<Vector3> lightPositions)
        {
            var wallGen = new MeshGen();
            var copingGen = new MeshGen();
            var stepsGen = new MeshGen();
            var plinthGen = new MeshGen();
            var barGen = new MeshGen();
            var handrailGen = new MeshGen();
            var courtGen = new MeshGen();
            var markGen = new MeshGen();
            var goalsGen = new MeshGen();
            var woodGen = new MeshGen();
            var stoneGen = new MeshGen();
            var frameGen = new MeshGen();
            var glowGen = new MeshGen();

            BuildRetainingWallsAndStairs(wallGen, copingGen, handrailGen, stepsGen);
            BuildPerimeterFencesAndLamps(plinthGen, barGen, frameGen, glowGen, in lamps, lightPositions);
            BuildAthleticCourtAndProps(courtGen, markGen, goalsGen, woodGen, stoneGen);

            var frontStairCorner = stepsGen.ToMesh("sw_school_front_stair_ne");
            frontStairCorner.uv = null; // Match native steps_0 (no UVs) so lit_077 shades identically without seam

            var result = new SchoolCampusResult
            {
                TrimmedArena = null,
                RetainingWalls = wallGen.ToMesh("sw_school_retaining_walls"),
                RetainingCoping = copingGen.ToMesh("sw_school_retaining_coping"),
                FrontStairCornerSteps = frontStairCorner,
                FencePlinths = plinthGen.ToMesh("sw_school_fence_plinths"),
                FenceBars = barGen.ToMesh("sw_school_fence_bars"),
                Handrails = handrailGen.ToMesh("sw_school_handrails"),
                CourtSurface = courtGen.ToMesh("sw_school_court_surface"),
                CourtMarkings = markGen.ToMesh("sw_school_court_markings"),
                CourtGoalsAndBars = goalsGen.ToMesh("sw_school_court_goals"),
                CampusWood = woodGen.ToMesh("sw_school_campus_wood"),
                CampusStone = stoneGen.ToMesh("sw_school_campus_stone"),
                LampFrames = frameGen.ToMesh("sw_school_lamp_frames"),
                LampGlows = glowGen.ToMesh("sw_school_lamp_glows"),
            };

            allMeshes.Add(result.RetainingWalls);
            allMeshes.Add(result.RetainingCoping);
            allMeshes.Add(result.FrontStairCornerSteps);
            allMeshes.Add(result.FencePlinths);
            allMeshes.Add(result.FenceBars);
            allMeshes.Add(result.Handrails);
            allMeshes.Add(result.CourtSurface);
            allMeshes.Add(result.CourtMarkings);
            allMeshes.Add(result.CourtGoalsAndBars);
            allMeshes.Add(result.CampusWood);
            allMeshes.Add(result.CampusStone);
            allMeshes.Add(result.LampFrames);
            allMeshes.Add(result.LampGlows);
            return result;
        }

        static void BuildRetainingWallsAndStairs(MeshGen wallGen, MeshGen copingGen, MeshGen handrailGen, MeshGen stepsGen)
        {
            const float Thick = 0.48f;
            const float CopeW = 0.56f;

            // Front school stair West spandrel
            wallGen.AddSlopedWingBlock(
                new Vector2(-59.56f, -2.35f), new Vector2(-59.56f, -1.52f),
                yBot: 2.30f, yTop0: 2.76f, yTop1: SchoolWallTop, width: 0.44f, copingGen);

            var southSW = new[]
            {
                new Vector2(-59.44f, -1.52f),
                new Vector2(-65.84f, -1.52f),
                new Vector2(-65.84f,  8.36f),
            };
            var westNW = new[]
            {
                new Vector2(-65.84f, 11.32f),
                new Vector2(-65.84f, 19.60f),
                new Vector2(-61.96f, 19.60f),
            };
            var northKonbini = new[]
            {
                new Vector2(-58.84f, 19.60f),
                new Vector2(-43.44f, 19.60f),
                new Vector2(-43.44f, 26.32f),
                new Vector2(-36.72f, 26.32f),
                new Vector2(-36.72f, 17.64f),
            };

            foreach (var seg in new[] { southSW, westNW, northKonbini })
            {
                wallGen.AddMiteredWallRun(seg, SchoolWallBot, SchoolWallTop, Thick);
                copingGen.AddMiteredCopingRun(seg, SchoolWallTop, SchoolCopeH, CopeW);
            }

            // Straight collinear NE sloped cheek wall along X = -36.72 flanking the extended diagonal stairs
            wallGen.AddSlopedSpandrel(
                new Vector2(-36.72f, 14.62f), new Vector2(-36.72f, 17.64f),
                yBot: SchoolWallBot, yTop0: 2.91f, yTop1: SchoolWallTop,
                width: Thick, copingGen, copeH: SchoolCopeH, copeOverhang: 0.04f);

            // Extend the diagonal steps_0 treads flush into the X = -36.72 east cheek wall
            BuildFrontStairNEExtension(stepsGen);

            // Cheek/wing walls for Stair_10_SchoolBack
            wallGen.AddSlopedWingBlock(new Vector2(-61.96f, 22.48f), new Vector2(-61.96f, 19.60f), SchoolWallBot, 2.62f, SchoolWallTop, 0.38f, copingGen);
            wallGen.AddSlopedWingBlock(new Vector2(-58.84f, 22.48f), new Vector2(-58.84f, 19.60f), SchoolWallBot, 2.62f, SchoolWallTop, 0.38f, copingGen);

            // Cheek/wing walls for Stair_13_SchoolWestPark
            wallGen.AddSlopedWingBlock(new Vector2(-68.72f, 8.36f), new Vector2(-65.84f, 8.36f), SchoolWallBot, 2.62f, SchoolWallTop, 0.38f, copingGen);
            wallGen.AddSlopedWingBlock(new Vector2(-68.72f, 11.32f), new Vector2(-65.84f, 11.32f), SchoolWallBot, 2.62f, SchoolWallTop, 0.38f, copingGen);

            // Center steel handrails on Stair_10_SchoolBack and Stair_13_SchoolWestPark
            AddStairCenterHandrail(handrailGen, new Vector3(-60.40f, TerracesY, 22.48f), new Vector3(-60.40f, SchoolY, 19.60f));
            AddStairCenterHandrail(handrailGen, new Vector3(-68.72f, TerracesY, 9.84f), new Vector3(-65.84f, SchoolY, 9.84f));
        }

        static void BuildPerimeterFencesAndLamps(
            MeshGen plinthGen, MeshGen barGen, MeshGen frameGen, MeshGen glowGen,
            in LampTemplates lamps, List<Vector3> lightPositions)
        {
            var runs = new (Vector3 from, Vector3 to, float[] lamps)[]
            {
                (new Vector3(-59.52f, SchoolFenceY, -1.52f), new Vector3(-65.84f, SchoolFenceY, -1.52f), new[] { 3.16f }),
                (new Vector3(-65.84f, SchoolFenceY, -1.52f), new Vector3(-65.84f, SchoolFenceY,  8.36f), new[] { 4.94f }),
                (new Vector3(-65.84f, SchoolFenceY, 11.32f), new Vector3(-65.84f, SchoolFenceY, 19.60f), new[] { 4.14f }),
                (new Vector3(-65.84f, SchoolFenceY, 19.60f), new Vector3(-61.96f, SchoolFenceY, 19.60f), new[] { 3.64f }),
                (new Vector3(-58.84f, SchoolFenceY, 19.60f), new Vector3(-43.44f, SchoolFenceY, 19.60f), new[] { 0.24f, 7.70f, 15.10f }),
                (new Vector3(-43.44f, SchoolFenceY, 19.60f), new Vector3(-43.44f, SchoolFenceY, 26.32f), new[] { 3.36f }),
                (new Vector3(-43.44f, SchoolFenceY, 26.32f), new Vector3(-36.72f, SchoolFenceY, 26.32f), new[] { 3.36f }),
                (new Vector3(-36.72f, SchoolFenceY, 26.32f), new Vector3(-36.72f, SchoolFenceY, 17.64f), new[] { 4.34f }),
            };

            foreach (var r in runs)
            {
                AddNorthCanalFenceRun(plinthGen, barGen, frameGen, glowGen, r.from, r.to, r.lamps, in lamps, lightPositions);
            }
        }

        static void BuildFrontStairNEExtension(MeshGen stepsGen)
        {
            const float XEnd = -36.62f; // 14 cm inside the X in [-36.96, -36.48] east cheek wall
            const float Y0 = 2.8865f;
            const float Rise = (SchoolY - Y0) / 16f;
            const float D0 = -51.343f;
            const float StepD = 0.16725f;
            Vector3 riserN = new Vector3(0.7071068f, 0f, -0.7071068f);

            for (int k = 1; k <= 16; k++)
            {
                float yTop = Y0 + k * Rise;
                float yPrev = Y0 + (k - 1) * Rise - 0.02f;
                float dFront = D0 - k * StepD;
                float dBack = k < 16 ? D0 - (k + 1) * StepD : -54.359f;

                float xFrontOld = -36.577f - k * 0.1100f;
                float xBackOld = k < 16 ? -36.577f - (k + 1) * 0.1100f : -38.560f;

                Vector3 pFrontSW = new Vector3(xFrontOld, yTop, xFrontOld - dFront);
                Vector3 pBackSW = new Vector3(xBackOld, yTop, xBackOld - dBack);
                Vector3 pFrontNE = new Vector3(XEnd, yTop, XEnd - dFront);
                Vector3 pBackNE = new Vector3(XEnd, yTop, XEnd - dBack);

                // Tread (flush with steps_0)
                stepsGen.AddQuad(pFrontSW, pBackSW, pBackNE, pFrontNE, Vector3.up);

                // Riser (facing SE)
                Vector3 rBotSW = new Vector3(xFrontOld, yPrev, xFrontOld - dFront);
                Vector3 rBotNE = new Vector3(XEnd, yPrev, XEnd - dFront);
                stepsGen.AddQuad(rBotSW, pFrontSW, pFrontNE, rBotNE, riserN);
            }
        }

        static void BuildAthleticCourtAndProps(
            MeshGen courtGen, MeshGen markGen, MeshGen goalsGen, MeshGen woodGen, MeshGen stoneGen)
        {
            // 1. Flush terracotta court surface (X in [-65.08, -56.12], Z in [13.48, 19.00]) + 0.04m skirt
            const float surfMinX = -65.08f, surfMaxX = -56.12f;
            const float surfMinZ = 13.48f, surfMaxZ = 19.00f;
            const float surfTopY = 3.845f;
            courtGen.AddBox(
                new Vector3((surfMinX + surfMaxX) * 0.5f, surfTopY - 0.02f, (surfMinZ + surfMaxZ) * 0.5f),
                new Vector3(surfMaxX - surfMinX, 0.04f, surfMaxZ - surfMinZ));

            // Stone court curb frame (0.14m wide, Y = 3.845..3.880m)
            const float curbW = 0.14f;
            const float curbH = 0.035f;
            float curbCY = surfTopY + curbH * 0.5f;
            float fullCurbX = (surfMaxX - surfMinX) + curbW * 2f;
            stoneGen.AddBox(new Vector3((surfMinX + surfMaxX) * 0.5f, curbCY, surfMinZ - curbW * 0.5f), new Vector3(fullCurbX, curbH, curbW));
            stoneGen.AddBox(new Vector3((surfMinX + surfMaxX) * 0.5f, curbCY, surfMaxZ + curbW * 0.5f), new Vector3(fullCurbX, curbH, curbW));
            stoneGen.AddBox(new Vector3(surfMinX - curbW * 0.5f, curbCY, (surfMinZ + surfMaxZ) * 0.5f), new Vector3(curbW, curbH, surfMaxZ - surfMinZ));
            stoneGen.AddBox(new Vector3(surfMaxX + curbW * 0.5f, curbCY, (surfMinZ + surfMaxZ) * 0.5f), new Vector3(curbW, curbH, surfMaxZ - surfMinZ));

            // 2. Crisp white court markings at Y = 3.849f
            const float cx = -60.60f, cz = 16.24f;
            const float halfLenX = 4.20f, halfWidZ = 2.50f;
            const float lineW = 0.07f, hw = lineW * 0.5f;
            const float lineY = 3.849f;
            float x0 = cx - halfLenX, x1 = cx + halfLenX;
            float z0 = cz - halfWidZ, z1 = cz + halfWidZ;

            // Outer boundary + half-court centerline
            AddCourtRectLine(markGen, x0 - hw, z1 - hw, x1 + hw, z1 + hw, lineY);
            AddCourtRectLine(markGen, x0 - hw, z0 - hw, x1 + hw, z0 + hw, lineY);
            AddCourtRectLine(markGen, x0 - hw, z0 + hw, x0 + hw, z1 - hw, lineY);
            AddCourtRectLine(markGen, x1 - hw, z0 + hw, x1 + hw, z1 - hw, lineY);
            AddCourtRectLine(markGen, cx - hw, z0 + hw, cx + hw, z1 - hw, lineY);

            // Center kickoff circle (R = 1.05m, 24 segments) + center dot
            AddCourtCircle(markGen, cx, cz, 1.05f, lineW, lineY, 24);
            AddCourtDisc(markGen, cx, cz, 0.14f, lineY);

            // West & East goal creases (1.65m deep x 2.90m wide)
            const float creaseDepth = 1.65f, creaseHalfW = 1.45f;
            float crZ0 = cz - creaseHalfW, crZ1 = cz + creaseHalfW;
            AddCourtRectLine(markGen, x0 + creaseDepth - hw, crZ0 - hw, x0 + creaseDepth + hw, crZ1 + hw, lineY);
            AddCourtRectLine(markGen, x0 + hw, crZ1 - hw, x0 + creaseDepth - hw, crZ1 + hw, lineY);
            AddCourtRectLine(markGen, x0 + hw, crZ0 - hw, x0 + creaseDepth - hw, crZ0 + hw, lineY);

            AddCourtRectLine(markGen, x1 - creaseDepth - hw, crZ0 - hw, x1 - creaseDepth + hw, crZ1 + hw, lineY);
            AddCourtRectLine(markGen, x1 - creaseDepth + hw, crZ1 - hw, x1 - hw, crZ1 + hw, lineY);
            AddCourtRectLine(markGen, x1 - creaseDepth + hw, crZ0 - hw, x1 - hw, crZ0 + hw, lineY);

            // 3. Two Mini-Goals behind X = -64.80 ([-65.24..-64.80]) and X = -56.40 ([-56.40..-55.96])
            BuildMiniGoal(goalsGen, frontX: -64.80f, backDirX: -1f, centerZ: cz, baseY: surfTopY);
            BuildMiniGoal(goalsGen, frontX: -56.40f, backDirX: 1f, centerZ: cz, baseY: surfTopY);

            // 4. Two wooden team benches on South sideline facing North toward the court
            BuildCampusBench(stoneGen, woodGen, new Vector3(-62.90f, SchoolY, 12.92f), yawDeg: 0f);
            BuildCampusBench(stoneGen, woodGen, new Vector3(-58.30f, SchoolY, 12.92f), yawDeg: 0f);

            // 5. Stepped 3-bay Japanese school horizontal bars (1.15m / 1.45m / 1.75m) + mat at (-53.20, 3.84, 16.80)
            courtGen.AddBox(new Vector3(-53.20f, 3.855f, 16.80f), new Vector3(1.80f, 0.03f, 3.60f));
            float[] postZs = { 15.22f, 16.27f, 17.33f, 18.38f };
            float[] postHs = { 1.22f, 1.52f, 1.82f, 1.82f };
            for (int i = 0; i < 4; i++)
                goalsGen.AddBox(new Vector3(-53.20f, SchoolY + postHs[i] * 0.5f, postZs[i]), new Vector3(0.065f, postHs[i], 0.065f));
            float[] barHs = { 1.15f, 1.45f, 1.75f };
            for (int i = 0; i < 3; i++)
                goalsGen.AddBox(new Vector3(-53.20f, SchoolY + barHs[i], (postZs[i] + postZs[i + 1]) * 0.5f), new Vector3(0.042f, 0.042f, 1.05f));

            // 6. Low stone tree-curbs (1.20 x 0.22 x 1.20m) around sakura & 4 conifers
            var curbSpots = new[]
            {
                new Vector3(-64.72f, SchoolY, -0.40f),
                new Vector3(-60.80f, SchoolY,  8.33f),
                new Vector3(-59.51f, SchoolY, 10.23f),
                new Vector3(-61.20f, SchoolY, 11.20f),
                new Vector3(-55.60f, SchoolY, 12.40f),
            };
            foreach (var sp in curbSpots)
                BuildTreeCurb(stoneGen, sp, 1.20f, 0.22f);
        }

        static void BuildMiniGoal(MeshGen goalsGen, float frontX, float backDirX, float centerZ, float baseY)
        {
            const float openW = 1.80f, height = 1.08f, rearH = 0.90f, depth = 0.44f, t = 0.06f;
            float zMin = centerZ - openW * 0.5f; // 15.34
            float zMax = centerZ + openW * 0.5f; // 17.14
            float fX = frontX + backDirX * (t * 0.5f);
            float bX = frontX + backDirX * (depth - t * 0.5f);

            // Front posts + crossbar
            goalsGen.AddBox(new Vector3(fX, baseY + height * 0.5f, zMin), new Vector3(t, height, t));
            goalsGen.AddBox(new Vector3(fX, baseY + height * 0.5f, zMax), new Vector3(t, height, t));
            goalsGen.AddBox(new Vector3(fX, baseY + height - t * 0.5f, centerZ), new Vector3(t, t, openW + t));

            // Rear posts + top/bottom ground frame
            goalsGen.AddBox(new Vector3(bX, baseY + rearH * 0.5f, zMin), new Vector3(t * 0.85f, rearH, t * 0.85f));
            goalsGen.AddBox(new Vector3(bX, baseY + rearH * 0.5f, zMax), new Vector3(t * 0.85f, rearH, t * 0.85f));
            goalsGen.AddBox(new Vector3(bX, baseY + rearH - t * 0.4f, centerZ), new Vector3(t * 0.85f, t * 0.85f, openW + t));
            goalsGen.AddBox(new Vector3(bX, baseY + t * 0.4f, centerZ), new Vector3(t * 0.85f, t * 0.85f, openW + t));

            // Side braces (sloped top + ground bar)
            float midX = (fX + bX) * 0.5f;
            foreach (float sz in new[] { zMin, zMax })
            {
                AddBeam(goalsGen, new Vector3(fX, baseY + height - t * 0.5f, sz), new Vector3(bX, baseY + rearH - t * 0.4f, sz), t * 0.8f);
                goalsGen.AddBox(new Vector3(midX, baseY + t * 0.4f, sz), new Vector3(depth, t * 0.8f, t * 0.8f));
                goalsGen.AddBox(new Vector3(midX, baseY + rearH * 0.5f, sz), new Vector3(0.025f, rearH - t, 0.025f));
            }

            // Rear net bars
            for (int i = 1; i <= 4; i++)
            {
                float nz = Mathf.Lerp(zMin, zMax, i / 5f);
                goalsGen.AddBox(new Vector3(bX, baseY + rearH * 0.5f, nz), new Vector3(0.022f, rearH - t, 0.022f));
            }
            goalsGen.AddBox(new Vector3(bX, baseY + rearH * 0.5f, centerZ), new Vector3(0.022f, 0.022f, openW));
        }

        static void BuildCampusBench(MeshGen stoneGen, MeshGen woodGen, Vector3 pos, float yawDeg)
        {
            const float length = 1.95f;
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => pos + rot * new Vector3(lx, ly, lz);
            float legX = length * 0.5f - 0.22f;

            stoneGen.AddBox(At(-legX, 0.21f, 0f), new Vector3(0.16f, 0.42f, 0.52f), yawDeg);
            stoneGen.AddBox(At(legX, 0.21f, 0f), new Vector3(0.16f, 0.42f, 0.52f), yawDeg);
            stoneGen.AddBox(At(-legX - 0.02f, 0.60f, -0.22f), new Vector3(0.08f, 0.40f, 0.08f), yawDeg);
            stoneGen.AddBox(At(legX + 0.02f, 0.60f, -0.22f), new Vector3(0.08f, 0.40f, 0.08f), yawDeg);

            woodGen.AddBox(At(0f, 0.44f, 0.12f), new Vector3(length, 0.06f, 0.22f), yawDeg);
            woodGen.AddBox(At(0f, 0.44f, -0.10f), new Vector3(length, 0.06f, 0.20f), yawDeg);
            woodGen.AddBox(At(0f, 0.68f, -0.20f), new Vector3(length, 0.14f, 0.06f), yawDeg);
            woodGen.AddBox(At(0f, 0.84f, -0.20f), new Vector3(length, 0.14f, 0.06f), yawDeg);
        }

        static void BuildTreeCurb(MeshGen stoneGen, Vector3 center, float size, float h)
        {
            const float t = 0.14f;
            float half = size * 0.5f;
            stoneGen.AddBox(center + new Vector3(0f, h * 0.5f, half - t * 0.5f), new Vector3(size, h, t));
            stoneGen.AddBox(center + new Vector3(0f, h * 0.5f, -half + t * 0.5f), new Vector3(size, h, t));
            stoneGen.AddBox(center + new Vector3(-half + t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, size - t * 2f));
            stoneGen.AddBox(center + new Vector3(half - t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, size - t * 2f));
        }

        static void AddStairCenterHandrail(MeshGen hg, Vector3 bot, Vector3 top)
        {
            const float railH = 0.78f;
            for (int i = 0; i <= 3; i++)
            {
                Vector3 p = Vector3.Lerp(bot, top, i / 3f);
                hg.AddBox(p + Vector3.up * (railH * 0.5f), new Vector3(0.045f, railH, 0.045f));
            }
            AddBeam(hg, bot + Vector3.up * railH, top + Vector3.up * railH, 0.05f, endPad: 0.08f);
        }

        static void AddBeam(MeshGen gen, Vector3 a, Vector3 b, float thickness, float endPad = 0f)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(d.y / len, -1f, 1f)) * Mathf.Rad2Deg;
            gen.AddBox((a + b) * 0.5f, new Vector3(thickness, thickness, len + endPad), yawDeg: yaw, tiltDegX: pitch);
        }

        static void AddNorthCanalFenceRun(
            MeshGen plinthGen, MeshGen barGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            Vector3 from, Vector3 to, float[] lampStations,
            in LampTemplates lamps, List<Vector3> lightPositions)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < 0.20f) return;

            Vector3 dir = delta / totalLen;
            Vector3 horizDir = new Vector3(delta.x, 0f, delta.z);
            float horizLen = horizDir.magnitude;
            float yaw = Mathf.Atan2(horizDir.x, horizDir.z) * Mathf.Rad2Deg;
            float pitch = horizLen > 1e-4f ? -Mathf.Atan2(delta.y, horizLen) * Mathf.Rad2Deg : 0f;

            var allPlinthStations = new List<float>();
            if (lampStations != null) allPlinthStations.AddRange(lampStations);
            allPlinthStations.Sort();

            bool NearPlinth(float s, float pad)
            {
                for (int i = 0; i < allPlinthStations.Count; i++)
                    if (Mathf.Abs(s - allPlinthStations[i]) < pad) return true;
                return false;
            }

            if (lampStations != null)
            {
                foreach (float sLamp in lampStations)
                {
                    Vector3 lp = from + dir * sLamp;
                    lamps.Plinth.Stamp(plinthGen, lp, yaw, Vector3.one);
                    lamps.Pole.Stamp(lanternFrameGen, lp, yaw, Vector3.one);
                    lamps.Globe.Stamp(lanternGlowGen, lp, yaw, Vector3.one);
                    lightPositions.Add(lp + Vector3.up * 2.32f);
                }
            }

            // Main ~1.0m vertical posts (0.052 x 0.610 x 0.056m)
            int postSegs = Mathf.Max(1, Mathf.RoundToInt(totalLen / 1.00f));
            var postStations = new List<float>(postSegs + 1);
            for (int i = 0; i <= postSegs; i++)
            {
                float s = totalLen * (i / (float)postSegs);
                if (NearPlinth(s, 0.21f)) continue;
                postStations.Add(s);
                barGen.AddBox(from + dir * s + Vector3.up * 0.305f, new Vector3(0.052f, 0.610f, 0.056f), yaw);
            }

            // Continuous top rail (+0.580m) & upper-mid rail (+0.490m)
            Vector3 mid = (from + to) * 0.5f;
            barGen.AddBox(mid + Vector3.up * 0.580f, new Vector3(0.048f, 0.040f, totalLen), yaw, pitch);
            barGen.AddBox(mid + Vector3.up * 0.490f, new Vector3(0.026f, 0.026f, totalLen), yaw, pitch);

            // Bottom rail (+0.090m) split at plinth edges (+-0.185m)
            float cur = 0f;
            for (int i = 0; i <= allPlinthStations.Count; i++)
            {
                float segEnd = i < allPlinthStations.Count ? allPlinthStations[i] - 0.185f : totalLen;
                if (segEnd - cur > 0.06f)
                {
                    Vector3 subMid = from + dir * ((cur + segEnd) * 0.5f);
                    barGen.AddBox(subMid + Vector3.up * 0.090f, new Vector3(0.026f, 0.026f, segEnd - cur), yaw, pitch);
                }
                if (i < allPlinthStations.Count)
                    cur = Mathf.Max(cur, allPlinthStations[i] + 0.185f);
            }

            // Dense 0.120m vertical pickets
            int picketCount = Mathf.FloorToInt(totalLen / 0.120f);
            for (int k = 1; k < picketCount; k++)
            {
                float s = k * 0.120f;
                if (s > totalLen - 0.06f || NearPlinth(s, 0.205f)) continue;
                bool nearPost = false;
                for (int p = 0; p < postStations.Count; p++)
                    if (Mathf.Abs(s - postStations[p]) < 0.045f) { nearPost = true; break; }
                if (nearPost) continue;
                barGen.AddBox(from + dir * s + Vector3.up * 0.290f, new Vector3(0.018f, 0.400f, 0.018f), yaw);
            }
        }

        static void AddCourtRectLine(MeshGen gen, float x0, float z0, float x1, float z1, float y)
        {
            gen.AddQuad(
                new Vector3(x0, y, z0),
                new Vector3(x0, y, z1),
                new Vector3(x1, y, z1),
                new Vector3(x1, y, z0),
                Vector3.up);
        }

        static void AddCourtCircle(MeshGen gen, float cx, float cz, float radius, float width, float y, int segs)
        {
            float rIn = radius - width * 0.5f;
            float rOut = radius + width * 0.5f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                gen.AddQuad(
                    new Vector3(cx + c0 * rIn, y, cz + s0 * rIn),
                    new Vector3(cx + c0 * rOut, y, cz + s0 * rOut),
                    new Vector3(cx + c1 * rOut, y, cz + s1 * rOut),
                    new Vector3(cx + c1 * rIn, y, cz + s1 * rIn),
                    Vector3.up);
            }
        }

        static void AddCourtDisc(MeshGen gen, float cx, float cz, float radius, float y)
        {
            float d = radius * 0.7071f;
            gen.AddQuad(
                new Vector3(cx - d, y, cz - d),
                new Vector3(cx - d, y, cz + d),
                new Vector3(cx + d, y, cz + d),
                new Vector3(cx + d, y, cz - d),
                Vector3.up);
            gen.AddQuad(
                new Vector3(cx - radius, y, cz),
                new Vector3(cx, y, cz + radius),
                new Vector3(cx + radius, y, cz),
                new Vector3(cx, y, cz - radius),
                Vector3.up);
        }

        internal static void RelocateSchoolTrees(GameObject treesRoot)
        {
            if (treesRoot == null) return;

            static bool NearPair(Vector3 p, Vector2 orig, Vector2 dst, float tol = 0.8f) =>
                (Mathf.Abs(p.x - orig.x) < tol && Mathf.Abs(p.z - orig.y) < tol)
                || (Mathf.Abs(p.x - dst.x) < tol && Mathf.Abs(p.z - dst.y) < tol);

            foreach (var tr in treesRoot.GetComponentsInChildren<FuyukiTreeInstance>(true))
            {
                Vector3 p = tr.transform.position;
                if (NearPair(p, new Vector2(-62.17f, 3.90f), new Vector2(-64.72f, -0.40f)))
                    tr.transform.position = new Vector3(-64.72f, SchoolY, -0.40f);
                else if (NearPair(p, new Vector2(-58.90f, 12.18f), new Vector2(-61.20f, 11.20f)))
                    tr.transform.position = new Vector3(-61.20f, SchoolY, 11.20f);
                else if (NearPair(p, new Vector2(-56.94f, 12.82f), new Vector2(-55.60f, 12.40f)))
                    tr.transform.position = new Vector3(-55.60f, SchoolY, 12.40f);
                else if (NearPair(p, new Vector2(-60.80f, 8.33f), new Vector2(-60.80f, 8.33f)))
                    tr.transform.position = new Vector3(-60.80f, SchoolY, 8.33f);
                else if (NearPair(p, new Vector2(-59.51f, 10.23f), new Vector2(-59.51f, 10.23f)))
                    tr.transform.position = new Vector3(-59.51f, SchoolY, 10.23f);
            }
        }
    }
}
