using System.Collections.Generic;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiTohnoMansionBuilder
    {
        // =========================================================================
        // 12. SOUTH GRAND ENTRANCE FORECOURT & CARRIAGE PORTICO (1F, lx ∈ [-16, +16], lz ∈ [-39, -21.76])
        // =========================================================================

        static void BuildSouthForecourt(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            // Sunlit flagstone carriage court (reminiscent of Tsukihime Exterior Image 1!).
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.14f, cz - 30.40f), new Vector3(32.80f, 0.28f, 18.00f));
            // Grand red-and-gold arrival approach carpet strip leading straight up to the Grand Mahogany Entrance Doors!
            AddRunnerZ(m.CarpetRed[0], m.CarpetGold, cx, cz, -37.80f, -21.60f, 0f, 3.60f, y0, 0.18f);

            // Low classical stone balustrade bounding the South arrival court (cutaway height 1.05 m for crisp camera view!).
            m.Marble.AddBox(new Vector3(cx, y0 + 0.48f, cz - 39.36f), new Vector3(32.80f, 0.96f, 0.64f));
            m.Marble.AddBox(new Vector3(cx, y0 + 1.02f, cz - 39.36f), new Vector3(33.00f, 0.12f, 0.78f));

            // Sleek classical marble portico architrave bridging the twin columns cleanly without obstructing the Main Entrance Doors from the 55° camera!
            m.Marble.AddBox(new Vector3(cx, y0 + 3.55f, cz - 23.60f), new Vector3(7.60f, 0.36f, 0.86f));
            m.Marble.AddBox(new Vector3(cx, y0 + 3.78f, cz - 23.60f), new Vector3(7.90f, 0.12f, 1.04f));
            m.Brass.AddBox(new Vector3(cx, y0 + 3.42f, cz - 24.06f), new Vector3(7.50f, 0.06f, 0.06f));

            // Flanking estate carriage lamp posts, sculpted stone urns & manicured rose hedges framing the grand entrance portico (Image 1!).
            for (int side = -1; side <= 1; side += 2)
            {
                // Twin portico classical columns flanking the grand entrance doors (lz = -23.6 m).
                AddClassicalColumn(m.Marble, m.Marble, m.Brass, new Vector3(cx + side * 3.40f, y0, cz - 23.60f), 3.38f, radius: 0.24f);
                // Flanking trimmed boxwood topiary planters beside the arrival carpet!
                Vector3 urn = new Vector3(cx + side * 3.40f, y0, cz - 30.80f);
                m.Marble.AddBox(urn + Vector3.up * 0.34f, new Vector3(0.95f, 0.68f, 0.95f));
                m.RoseBush.AddBox(urn + Vector3.up * 1.05f, new Vector3(0.84f, 0.82f, 0.84f));
                // Estate iron-and-brass multi-globe forecourt streetlamps!
                Vector3 lp = new Vector3(cx + side * 9.80f, y0, cz - 26.20f);
                m.MahoganyDark.AddTaperedCylinder(lp, 0.22f, 0.08f, 3.20f, 8);
                AddGlobe(m.BulbGlow, lp + Vector3.up * 3.40f, 0.22f);
                for (int a = -1; a <= 1; a += 2)
                {
                    m.Brass.AddRod(lp + Vector3.up * 2.85f, lp + new Vector3(a * 0.45f, 3.12f, 0f), 0.025f, 6);
                    AddGlobe(m.BulbGlow, lp + new Vector3(a * 0.45f, 3.28f, 0f), 0.16f);
                }
                // Low decorative manicured rose hedges flanking the far South corners of the forecourt.
                m.RoseBush.AddBox(new Vector3(cx + side * 11.40f, y0 + 0.46f, cz - 37.80f), new Vector3(7.40f, 0.92f, 1.35f));
                m.Marble.AddBox(new Vector3(cx + side * 11.40f, y0 + 0.14f, cz - 37.80f), new Vector3(7.70f, 0.28f, 1.65f));
                // Classical stone gate piers flanking the South arrival promenade.
                m.Marble.AddBox(new Vector3(cx + side * 3.20f, y0 + 1.15f, cz - 39.36f), new Vector3(0.95f, 2.30f, 0.95f));
                AddGlobe(m.BulbGlow, new Vector3(cx + side * 3.20f, y0 + 2.52f, cz - 39.36f), 0.22f);
            }

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_forecourt", Pos = new Vector3(cx, y0 + 6.40f, cz - 29.00f), Color = new Color(1.00f, 0.95f, 0.84f), Range = 26.0f, Intensity = 13.0f });
        }

        // =========================================================================
        // 13. NORTH REAR ROSE GARDEN & MARBLE FOUNTAIN COURTYARD (1F, lx ∈ [-18.56, +18.56], lz ∈ [+16.64, +39.04])
        // =========================================================================

        static void BuildNorthRoseGarden(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            // Lush sunlit lawn base + crisp cross-axial flagstone promenade & circular central fountain plaza!
            m.GardenLawn.AddBox(new Vector3(cx, y0 - 0.15f, cz + 27.84f), new Vector3(38.00f, 0.28f, 23.00f));
            // Stone flagstone walkways (E–W connecting the two Garden French Doors at lz = +32.96, plus central promenade!).
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.01f, cz + 32.96f), new Vector3(37.40f, 0.04f, 4.40f));
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.01f, cz + 28.16f), new Vector3(11.60f, 0.04f, 11.60f));
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.01f, cz + 27.84f), new Vector3(4.20f, 0.04f, 21.80f));
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.01f, cz + 19.60f), new Vector3(36.00f, 0.04f, 4.20f));

            // Flanking masonry walls separating Rose Garden from NW/NE Garden Terrace Stairs (|lx| = 18.88 m, SWINGING DOORS at lz = +32.96 m, 3.20 m wide!).
            for (int side = -1; side <= 1; side += 2)
                AddSegmentedWallZ(m, cx, cz, side * 18.88f, 16.64f, 39.04f, y0, y0 + 4.40f, new[] { (32.96f, 3.20f) });

            // North Rear Perimeter Garden Wall with classical stone balustrade & iron finials (lz = +39.36 m).
            m.Marble.AddBox(new Vector3(cx, y0 + 0.90f, cz + 39.36f), new Vector3(38.40f, 1.80f, 0.64f));
            m.Marble.AddBox(new Vector3(cx, y0 + 1.88f, cz + 39.36f), new Vector3(38.60f, 0.16f, 0.80f));
            for (int p = -4; p <= 4; p++)
            {
                Vector3 post = new Vector3(cx + p * 4.40f, y0, cz + 39.36f);
                m.Marble.AddBox(post + Vector3.up * 1.25f, new Vector3(0.74f, 2.50f, 0.82f));
                AddGlobe(m.BulbGlow, post + Vector3.up * 2.74f, 0.18f);
            }

            // --- CENTRAL CIRCULAR MARBLE FOUNTAIN (matches nav obstacle center lx = 0, lz = +28.16 m, R = 3.20 m!) ---
            Vector3 fc = new Vector3(cx, y0, cz + 28.16f);
            m.Marble.AddTaperedCylinder(fc, 3.12f, 3.24f, 0.68f, 24);
            // Sparkling azure water surface sits cleanly 2 cm above the marble basin top so the white stone curb frames the turquoise pool!
            m.FountainWater.AddVerticalCylinder(fc + Vector3.up * 0.685f, 2.74f, 0.025f, 24);
            m.Marble.AddTaperedCylinder(fc + Vector3.up * 0.68f, 0.64f, 0.42f, 1.15f, 14);
            m.Marble.AddTaperedCylinder(fc + Vector3.up * 1.72f, 0.55f, 1.48f, 0.34f, 18);
            m.FountainWater.AddVerticalCylinder(fc + Vector3.up * 2.065f, 1.24f, 0.025f, 18);
            m.Marble.AddTaperedCylinder(fc + Vector3.up * 2.06f, 0.30f, 0.18f, 0.92f, 12);
            m.Brass.AddTaperedCylinder(fc + Vector3.up * 2.95f, 0.24f, 0.08f, 0.48f, 10);

            // Symmetrical low blooming rose hedges, estate cypress trees & marble garden benches framing the 4 lawn quadrants!
            for (int side = -1; side <= 1; side += 2)
            {
                m.RoseBush.AddBox(new Vector3(cx + side * 12.00f, y0 + 0.52f, cz + 25.40f), new Vector3(7.20f, 1.04f, 3.80f));
                m.Marble.AddBox(new Vector3(cx + side * 12.00f, y0 + 0.15f, cz + 25.40f), new Vector3(7.50f, 0.30f, 4.10f));
                m.RoseBush.AddBox(new Vector3(cx + side * 12.00f, y0 + 0.52f, cz + 37.60f), new Vector3(7.40f, 1.04f, 1.60f));
                // Sculpted estate garden trees in the North-West & North-East garden lawn corners!
                Vector3 tr = new Vector3(cx + side * 16.20f, y0, cz + 37.40f);
                m.MahoganyDark.AddTaperedCylinder(tr, 0.28f, 0.16f, 2.20f, 8);
                m.Foliage.AddTaperedCylinder(tr + Vector3.up * 1.90f, 1.45f, 0.85f, 1.60f, 10);
                m.Foliage.AddTaperedCylinder(tr + Vector3.up * 3.10f, 1.05f, 0.20f, 1.35f, 10);
                // Garden stone benches facing the fountain!
                Vector3 bn = new Vector3(cx + side * 6.40f, y0, cz + 28.16f);
                m.Marble.AddBox(bn + Vector3.up * 0.48f, new Vector3(0.68f, 0.12f, 2.20f));
                m.Marble.AddBox(bn + new Vector3(0f, 0.24f, -0.78f), new Vector3(0.56f, 0.48f, 0.24f));
                m.Marble.AddBox(bn + new Vector3(0f, 0.24f, 0.78f), new Vector3(0.56f, 0.48f, 0.24f));
                // Classical stone walkway lanterns flanking the fountain square!
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 gl = new Vector3(cx + side * 5.80f, y0, cz + 28.16f + sz * 5.80f);
                    m.MahoganyDark.AddTaperedCylinder(gl, 0.16f, 0.07f, 2.50f, 8);
                    AddGlobe(m.BulbGlow, gl + Vector3.up * 2.66f, 0.18f);
                }
            }

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_rose_garden", Pos = new Vector3(cx, y0 + 7.60f, cz + 28.16f), Color = new Color(0.92f, 0.96f, 1.00f), Range = 28.0f, Intensity = 12.0f });
        }

        // =========================================================================
        // 14. UPPER SUITES (NW AKIHA SALON & STUDY + NE GUEST SUITE & SHIKI BEDROOM)
        //     + ALL 4 SECONDARY STAIRCASES (NW/NE WING STAIRS + NW/NE GARDEN TERRACE STAIRS)
        // =========================================================================

        static void BuildUpperSuitesAndAllSecondaryStairs(
            MansionMeshes m, float cx, float cz, float y0, float y2, List<MansionLightSpec> lights)
        {
            float railH = 0.94f;
            float rise = y2 - y0; // 3.20 m
            const int Steps = 24;
            float stepH = rise / Steps;

            for (int side = -1; side <= 1; side += 2)
            {
                int sec = side < 0 ? 2 : 4; // NW=2, NE=4
                var parquet = m.Parquet[sec];
                var wood = m.Mahogany[sec];
                var red = m.CarpetRed[sec];
                var plaster = m.Plaster[sec];
                var trim = m.Trim[sec];

                // --- 1F NW/NE Ground Stairwell Hallways (|lx| ∈ [32.00, 56.96], lz ∈ [+8.96, +16.64], y0) ---
                parquet.AddBox(new Vector3(cx + side * 44.48f, y0 - 0.14f, cz + 12.80f), new Vector3(25.40f, 0.28f, 8.20f));
                AddRunnerX(red, m.CarpetGold, cx, cz, side < 0 ? -55.40f : 32.20f, side < 0 ? -32.20f : 55.40f, 12.80f, 2.40f, y0, 0.15f);

                // --- 2F Upper Vestibules (L-shaped deck matching nav exactly: [16.64..24.32, 9.60..16.32] + [19.20..24.32, 16.32..21.12], zero garden overhang!) ---
                parquet.AddBox(new Vector3(cx + side * 20.48f, y2 - 0.14f, cz + 12.96f), new Vector3(7.68f, 0.28f, 6.72f));
                parquet.AddBox(new Vector3(cx + side * 21.76f, y2 - 0.14f, cz + 18.72f), new Vector3(5.12f, 0.28f, 4.80f));
                AddRunnerX(red, m.CarpetGold, cx, cz, side < 0 ? -24.32f : 16.64f, side < 0 ? -16.64f : 24.32f, 12.80f, 2.20f, y2, 0.14f);
                AddRunnerZ(red, m.CarpetGold, cx, cz, 12.80f, 21.12f, side * 21.76f, 2.20f, y2, 0.14f);
                // Grandfather clock standing proudly in each 2F Upper Vestibule!
                AddGrandfatherClock(wood, m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx + side * 17.65f, y2, cz + 15.55f));

                // --- NW & NE INTERIOR WING STAIRCASES (|lx| ∈ [24.32, 32.00], lz ∈ [+10.24, +14.72], 4.48 m wide, 24 steps!) ---
                float wStairD = 7.68f / Steps; // 0.32 m
                float wMidZ = cz + 12.48f;
                for (int i = 0; i < Steps; i++)
                {
                    float ax0 = 32.00f - i * wStairD;
                    float ax1 = ax0 - wStairD;
                    float axMid = (ax0 + ax1) * 0.5f;
                    float yt = y0 + (i + 1) * stepH;
                    float yb = y0 + i * stepH;
                    float wx = cx + side * axMid;

                    wood.AddBox(new Vector3(wx, (y0 + yt) * 0.5f, wMidZ), new Vector3(wStairD + 0.01f, yt - y0, 4.48f));
                    red.AddBox(new Vector3(wx, yt + 0.008f, wMidZ), new Vector3(wStairD + 0.012f, 0.014f, 2.80f));
                    for (int s = -1; s <= 1; s += 2)
                        m.CarpetGold.AddBox(new Vector3(wx, yt + 0.008f, wMidZ + s * 1.54f), new Vector3(wStairD + 0.012f, 0.014f, 0.24f));
                    m.Brass.AddBox(new Vector3(cx + side * (ax0 + 0.015f), yb + 0.022f, wMidZ), new Vector3(0.028f, 0.028f, 3.40f));
                }
                // Sloped balustrades flanking BOTH South (+10.00 m) and North (+14.96 m) edges of the Wing Staircase!
                float[] wsRailZs = { cz + 10.00f, cz + 14.96f };
                for (int r = 0; r < wsRailZs.Length; r++)
                {
                    Vector3 rb = new Vector3(cx + side * 32.00f, y0 + 0.14f, wsRailZs[r]);
                    Vector3 rt = new Vector3(cx + side * 24.32f, y2, wsRailZs[r]);
                    m.MahoganyDark.AddSlopedSpandrel(new Vector2(rb.x, wsRailZs[r]), new Vector2(rt.x, wsRailZs[r]),
                        y0, y0 + 0.14f, y2 + 0.08f, 0.34f, wood, 0.05f, 0.02f);
                    AddNewelPost(m.MahoganyDark, wood, m.Brass, new Vector3(rb.x, y0, wsRailZs[r]), 1.18f, 0.32f);
                    AddProfiledHandrailSegment(m.MahoganyDark, wood, rb + Vector3.up * railH, rt + Vector3.up * railH, 0.15f, 0.09f);
                    for (int k = 1; k <= 20; k++)
                        AddTurnedBaluster(wood, Vector3.Lerp(rb, rt, k / 21f), railH - 0.06f);
                }

                // --- NW & NE GARDEN TERRACE STAIRCASES (|lx| ∈ [19.20, 24.32], lz ∈ [+21.12, +28.80], 5.12 m wide, 24 stone steps!) ---
                float gMidX = cx + side * 21.76f;
                float gStairD = 7.68f / Steps;
                for (int i = 0; i < Steps; i++)
                {
                    float z0 = 28.80f - i * gStairD; // bottom at +28.80, top at +21.12!
                    float z1 = z0 - gStairD;
                    float yt = y0 + (i + 1) * stepH;
                    m.GardenStone.AddBox(new Vector3(gMidX, (y0 + yt) * 0.5f, cz + (z0 + z1) * 0.5f), new Vector3(5.12f, yt - y0, gStairD + 0.01f));
                }
                // Lower 1F Garden Terrace Landing (+28.80..+39.04 m, y0) leading straight into the Rose Garden French Doors (+32.96 m)!
                m.GardenStone.AddBox(new Vector3(gMidX, y0 - 0.14f, cz + 33.92f), new Vector3(5.40f, 0.28f, 10.60f));
                m.Marble.AddBox(new Vector3(gMidX, y0 + 0.90f, cz + 39.36f), new Vector3(5.80f, 1.80f, 0.64f));

                // --- 2F UPPER SUITES DECK & WALLS (|lx| ∈ [24.96, 56.96], lz ∈ [+17.28, +39.04], y2 = 5.76 m, 32.0 × 21.8 m!) ---
                parquet.AddBox(new Vector3(cx + side * 40.96f, y2 - 0.14f, cz + 28.16f), new Vector3(32.60f, 0.28f, 22.40f));

                // South Suite Wall separating 1F NW/NE Ground Hallway from 2F Suites (lz = +16.96 m, solid y0..y2+3.3 m).
                float suiteTopY = y2 + 3.40f;
                AddSolidWallSegmentX(m, cx, cz, side < 0 ? -56.96f : 24.32f, side < 0 ? -24.32f : 56.96f, 16.96f, y0, suiteTopY);

                // Inner Suite Wall separating 2F Vestibule/Garden Stair from Akiha Salon / East Guest Suite (|lx| = 24.64 m, SWINGING DOOR at lz = +19.20 m, y2!).
                AddSegmentedWallZ(m, cx, cz, side * 24.64f, 16.96f, 39.04f, y0, suiteTopY, new[] { (19.20f, 2.56f) }, doorBaseY: y2);

                // Mid Suite Dividing Wall (Akiha Salon <-> Akiha Study & Guest Suite <-> Shiki's Bedroom at |lx| = 39.36 m, SWINGING DOOR at lz = +28.16 m, y2!).
                AddSegmentedWallZ(m, cx, cz, side * 39.36f, 17.28f, 39.04f, y2, suiteTopY, new[] { (28.16f, 2.56f) }, doorBaseY: y2);

                // Outer North & Side Suite Walls (|lx| = 57.28 m & lz = +39.36 m) with tall emerald-curtained windows & gilded pilasters!
                plaster.AddBox(new Vector3(cx + side * 57.28f, (y0 + suiteTopY + 0.50f) * 0.5f, cz + 24.20f), new Vector3(0.64f, (suiteTopY + 0.50f) - y0, 31.20f));
                plaster.AddBox(new Vector3(cx + side * 40.96f, (y0 + suiteTopY + 0.50f) * 0.5f, cz + 39.36f), new Vector3(33.28f, (suiteTopY + 0.50f) - y0, 0.64f));
                m.MahoganyDark.AddBox(new Vector3(cx + side * 40.96f, suiteTopY + 0.55f, cz + 39.36f), new Vector3(33.36f, 0.12f, 0.74f));
                m.MahoganyDark.AddBox(new Vector3(cx + side * 57.28f, suiteTopY + 0.55f, cz + 24.20f), new Vector3(0.74f, 0.12f, 31.30f));

                float[] nWinXs = { 29.0f, 34.8f, 44.5f, 51.5f };
                for (int i = 0; i < nWinXs.Length; i++)
                {
                    AddCurtainedWindow(trim, m.WindowGlass, m.CurtainGreen, m.Brass,
                        new Vector3(cx + side * nWinXs[i], y2 + 2.05f, cz + 39.02f), Vector3.back, 2.40f, 2.55f);
                }
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 31.90f, y2 + 2.25f, cz + 38.94f), Vector3.back);
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 48.00f, y2 + 2.25f, cz + 38.94f), Vector3.back);

                // Crimson-and-gold luxury suite carpets in BOTH inner & outer 2F suites!
                AddFramedCarpet(red, m.CarpetGold, cx, cz, side < 0 ? -37.20f : 26.80f, side < 0 ? -26.80f : 37.20f, 19.60f, 36.40f, y2, 0.22f);
                AddFramedCarpet(red, m.CarpetGold, cx, cz, side < 0 ? -54.80f : 41.60f, side < 0 ? -41.60f : 54.80f, 19.60f, 36.40f, y2, 0.22f);

                // --- ROOM-SPECIFIC ICONIC TSUKIHIME FURNISHINGS ---
                if (side < 0)
                {
                    // NW Inner: Akiha's Private Salon (crimson velvet tea table matching nav [-33.28..-30.72, +26.88..+29.44], plush velvet sofas, bookshelves, portraits, palms!).
                    AddCoffeeTable(wood, m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx - 32.00f, y2, cz + 28.16f), 2.25f, 2.25f, 0.58f, addTeaSet: true);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx - 32.00f, y2, cz + 18.20f), yawDeg: 0f, width: 3.40f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx - 32.00f, y2, cz + 38.00f), yawDeg: 180f, width: 3.40f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx - 25.90f, y2, cz + 28.16f), yawDeg: -90f, width: 3.20f);
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 29.70f, y2, cz + 18.30f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 34.40f, y2, cz + 38.00f));
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 39.00f, y2, cz + 22.00f), Vector3.right, 4.40f, 3.00f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 39.00f, y2, cz + 34.20f), Vector3.right, 4.40f, 3.00f);
                    AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 25.00f, y2 + 2.00f, cz + 33.40f), Vector3.left, 2.20f, 1.35f);
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 25.80f, y2, cz + 38.00f));

                    // NW Outer: Akiha's Private Study (grand mahogany desk matching nav [-50.56..-46.72, +28.80..+31.36], wall-to-wall archives, lounge sofa, grandfather clock!).
                    Vector3 desk = new Vector3(cx - 48.64f, y2, cz + 30.08f);
                    wood.AddBox(desk + Vector3.up * 0.44f, new Vector3(3.30f, 0.88f, 1.90f));
                    m.MahoganyDark.AddBox(desk + Vector3.up * 0.90f, new Vector3(3.50f, 0.08f, 2.10f));
                    // Velvet executive study armchair behind Akiha's desk.
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, desk + new Vector3(0f, 0f, 1.30f), yawDeg: 180f, width: 1.05f);
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, desk + new Vector3(-1.20f, 0.94f, -0.50f));
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 56.88f, y2, cz + 24.50f), Vector3.right, 5.20f, 3.10f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 56.88f, y2, cz + 32.50f), Vector3.right, 5.20f, 3.10f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 39.72f, y2, cz + 22.00f), Vector3.left, 4.40f, 3.00f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 39.72f, y2, cz + 34.20f), Vector3.left, 4.40f, 3.00f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx - 48.20f, y2, cz + 18.20f), yawDeg: 0f, width: 3.40f);
                    AddGrandfatherClock(wood, m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx - 42.20f, y2, cz + 38.40f));
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 55.90f, y2, cz + 18.20f));
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 55.90f, y2, cz + 38.00f));
                }
                else
                {
                    // NE Inner: East Guest Suite (lounge sofa group, credenza, bookshelves, grandfather clock, framed paintings, palms!).
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx + 32.00f, y2, cz + 18.20f), yawDeg: 0f, width: 3.40f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx + 32.00f, y2, cz + 38.00f), yawDeg: 180f, width: 3.40f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx + 25.90f, y2, cz + 28.16f), yawDeg: 90f, width: 3.20f);
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 29.70f, y2, cz + 18.30f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 34.40f, y2, cz + 38.00f));
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 39.00f, y2, cz + 22.00f), Vector3.left, 4.40f, 3.00f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 39.00f, y2, cz + 34.20f), Vector3.left, 4.40f, 3.00f);
                    AddGrandfatherClock(wood, m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx + 26.20f, y2, cz + 38.20f));
                    AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + 25.00f, y2 + 2.00f, cz + 33.40f), Vector3.right, 2.20f, 1.35f);
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 38.00f, y2, cz + 18.20f));

                    // NE Outer: SHIKI'S BEDROOM (canopy bed matching nav [+51.84..+56.96, +28.80..+33.28], wooden desk, wardrobe, bookshelves, sofa & lamps!).
                    Vector3 bed = new Vector3(cx + 54.40f, y2, cz + 31.04f);
                    m.MahoganyDark.AddBox(bed + Vector3.up * 0.24f, new Vector3(4.30f, 0.48f, 3.60f));
                    m.CreamFabric.AddBox(bed + Vector3.up * 0.56f, new Vector3(4.00f, 0.34f, 3.30f));
                    m.Terracotta.AddBox(bed + new Vector3(-0.60f, 0.74f, 0f), new Vector3(2.40f, 0.10f, 3.36f));
                    m.CreamFabric.AddBox(bed + new Vector3(1.55f, 0.84f, -0.80f), new Vector3(0.62f, 0.24f, 1.10f));
                    m.CreamFabric.AddBox(bed + new Vector3(1.55f, 0.84f, 0.80f), new Vector3(0.62f, 0.24f, 1.10f));
                    // 4 tall mahogany canopy bedposts + top canopy frame + headboard against East wall!
                    m.MahoganyDark.AddBox(bed + new Vector3(2.05f, 1.25f, 0f), new Vector3(0.22f, 2.50f, 3.70f));
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            wood.AddVerticalCylinder(bed + new Vector3(sx * 2.02f, 0f, sz * 1.72f), 0.085f, 2.65f, 8);
                    m.MahoganyDark.AddBox(bed + new Vector3(0f, 2.65f, -1.72f), new Vector3(4.15f, 0.12f, 0.12f));
                    m.MahoganyDark.AddBox(bed + new Vector3(0f, 2.65f, 1.72f), new Vector3(4.15f, 0.12f, 0.12f));
                    m.MahoganyDark.AddBox(bed + new Vector3(-2.02f, 2.65f, 0f), new Vector3(0.12f, 0.12f, 3.55f));
                    m.MahoganyDark.AddBox(bed + new Vector3(2.02f, 2.65f, 0f), new Vector3(0.12f, 0.12f, 3.55f));
                    // Shiki's student writing desk along the North window + wardrobe & bookshelf + reading lounge sofa!
                    wood.AddBox(new Vector3(cx + 47.20f, y2 + 0.42f, cz + 38.20f), new Vector3(2.80f, 0.84f, 1.20f));
                    m.MahoganyDark.AddBox(new Vector3(cx + 47.20f, y2 + 0.86f, cz + 38.20f), new Vector3(2.96f, 0.07f, 1.32f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 55.60f, y2, cz + 27.60f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 45.40f, y2, cz + 38.10f));
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx + 48.00f, y2, cz + 18.20f), yawDeg: 0f, width: 3.40f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 39.72f, y2, cz + 22.00f), Vector3.right, 4.40f, 3.00f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 39.72f, y2, cz + 34.20f), Vector3.right, 4.40f, 3.00f);
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 55.80f, y2, cz + 18.20f));
                }

                // Lighting for Upper Suites & Wing Stairwell Hallways.
                lights.Add(new MansionLightSpec
                {
                    Name = side < 0 ? "m_mansion_light_suite_nw_in" : "m_mansion_light_suite_ne_in",
                    Pos = new Vector3(cx + side * 32.00f, y2 + 3.40f, cz + 28.16f),
                    Color = new Color(1.00f, 0.90f, 0.72f),
                    Range = 20.0f,
                    Intensity = 14.0f,
                });
                lights.Add(new MansionLightSpec
                {
                    Name = side < 0 ? "m_mansion_light_suite_nw_out" : "m_mansion_light_suite_ne_out",
                    Pos = new Vector3(cx + side * 48.20f, y2 + 3.40f, cz + 28.16f),
                    Color = new Color(1.00f, 0.90f, 0.72f),
                    Range = 20.0f,
                    Intensity = 14.0f,
                });
                lights.Add(new MansionLightSpec
                {
                    Name = side < 0 ? "m_mansion_light_hall_nw" : "m_mansion_light_hall_ne",
                    Pos = new Vector3(cx + side * 38.00f, y0 + 4.40f, cz + 12.80f),
                    Color = new Color(1.00f, 0.89f, 0.70f),
                    Range = 22.0f,
                    Intensity = 13.5f,
                });
            }
        }
    }
}
