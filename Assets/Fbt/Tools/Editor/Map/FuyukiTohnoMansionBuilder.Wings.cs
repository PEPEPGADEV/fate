using System.Collections.Generic;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiTohnoMansionBuilder
    {
        // =========================================================================
        // 8. WEST MID WING — GRAND TOHNO PARLOR + SUNROOM GLASS CONSERVATORY (1F)
        // =========================================================================

        static void BuildWestMidWings(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            // Sleek cutaway wall heights: 3.15 m interior dividers (cleanly frames 2.52 m doors!), 3.85 m outer window wall.
            float midWallH = 3.15f;
            float outerH = 3.85f;

            // Floors: polished walnut parquet in West Parlor (-39.04..-16.64) & sunlit pale limestone courtyard slabs in Glass Conservatory (-56.96..-39.68)!
            m.Parquet[2].AddBox(new Vector3(cx - 27.84f, y0 - 0.14f, cz - 3.84f), new Vector3(23.00f, 0.28f, 25.00f));
            m.GardenStone.AddBox(new Vector3(cx - 48.32f, y0 - 0.14f, cz - 3.84f), new Vector3(18.00f, 0.28f, 25.00f));
            // Elegant inlaid white marble conservatory walkway border framing the botanical atrium!
            m.Marble.AddBox(new Vector3(cx - 48.32f, y0 + 0.008f, cz + 5.80f), new Vector3(13.60f, 0.016f, 0.22f));
            m.Marble.AddBox(new Vector3(cx - 48.32f, y0 + 0.008f, cz - 13.48f), new Vector3(13.60f, 0.016f, 0.22f));
            m.Marble.AddBox(new Vector3(cx - 55.02f, y0 + 0.008f, cz - 3.84f), new Vector3(0.22f, 0.016f, 19.50f));
            m.Marble.AddBox(new Vector3(cx - 41.62f, y0 + 0.008f, cz - 3.84f), new Vector3(0.22f, 0.016f, 19.50f));

            // Outer West Wall (-57.28 m) cleanly butt-joined from z = -16.32 to +8.64 (ZERO overlap with South or North walls!)
            m.Plaster[2].AddBox(new Vector3(cx - 57.28f, y0 + outerH * 0.5f, cz - 3.84f), new Vector3(0.64f, outerH, 24.96f));
            m.MahoganyDark.AddBox(new Vector3(cx - 57.28f, y0 + outerH + 0.05f, cz - 3.84f), new Vector3(0.74f, 0.10f, 25.04f));
            float[] consWinZs = { -12.0f, -6.5f, -1.0f, 4.5f };
            for (int i = 0; i < consWinZs.Length; i++)
                AddMultiPaneWindow(m.Trim[2], m.WindowGlass, new Vector3(cx - 56.94f, y0 + 2.05f, cz + consWinZs[i]), Vector3.right, 3.60f, 2.75f, cols: 6, rows: 5);

            // Dividing walls with REAL SWINGING DOORS (horizontal walls registered as independent dither-fading occluders #1 & #3!):
            AddSegmentedWallZ(m, cx, cz, -39.36f, -16.00f, 8.32f, y0, y0 + midWallH, new[] { (-10.88f, 2.56f), (3.20f, 2.56f) });
            AddSegmentedWallX(m, cx, cz, -56.96f, -16.64f, -16.32f, y0, y0 + midWallH, new[] { (-48.64f, 2.56f), (-28.16f, 2.56f) }, occWallIndex: 1);
            AddSegmentedWallX(m, cx, cz, -56.96f, -16.64f, 8.64f, y0, y0 + midWallH, new[] { (-48.64f, 2.56f), (-35.20f, 2.56f) }, occWallIndex: 3);

            // --- GRAND TOHNO PARLOR (lx ∈ [-39.04, -16.64], lz ∈ [-16.00, +8.32]) ---
            AddInsetFramedCarpet(m.CarpetRed[2], m.CarpetGold, cx, cz, -36.50f, -19.00f, -13.60f, 5.80f, y0, outerRim: 0.24f, goldW: 0.14f);
            // Rich dark mahogany wainscoting along the North Parlor wall!
            m.MahoganyDark.AddBox(new Vector3(cx - 25.80f, y0 + 0.52f, cz + 8.30f), new Vector3(14.80f, 1.04f, 0.08f));
            m.Mahogany[2].AddBox(new Vector3(cx - 25.80f, y0 + 1.06f, cz + 8.28f), new Vector3(14.90f, 0.07f, 0.12f));

            // Monumental Carrara Marble Fireplace (proportioned cleanly under 3.15 m wall height — zero poke-through!).
            float fpX = cx - 39.04f;
            float fpZ = cz - 3.84f;
            m.Marble.AddBox(new Vector3(fpX + 0.78f, y0 + 0.10f, fpZ), new Vector3(1.56f, 0.20f, 3.60f));
            for (int s = -1; s <= 1; s += 2)
            {
                m.Marble.AddBox(new Vector3(fpX + 0.54f, y0 + 0.92f, fpZ + s * 1.24f), new Vector3(1.08f, 1.56f, 0.56f));
                m.Brass.AddBox(new Vector3(fpX + 1.08f, y0 + 0.92f, fpZ + s * 1.24f), new Vector3(0.06f, 1.18f, 0.24f));
            }
            m.Marble.AddBox(new Vector3(fpX + 0.60f, y0 + 1.82f, fpZ), new Vector3(1.20f, 0.24f, 3.55f));
            m.Marble.AddBox(new Vector3(fpX + 0.68f, y0 + 1.98f, fpZ), new Vector3(1.36f, 0.10f, 3.74f));
            m.Plaster[2].AddBox(new Vector3(fpX + 0.42f, y0 + 2.60f, fpZ), new Vector3(0.84f, 1.14f, 2.90f));
            m.SlateSkirt.AddBox(new Vector3(fpX + 0.22f, y0 + 0.78f, fpZ), new Vector3(0.44f, 1.32f, 1.88f));
            m.FireEmber.AddBox(new Vector3(fpX + 0.48f, y0 + 0.34f, fpZ), new Vector3(0.56f, 0.26f, 1.36f));
            m.FireEmber.AddBox(new Vector3(fpX + 0.46f, y0 + 0.54f, fpZ - 0.22f), new Vector3(0.28f, 0.34f, 0.30f), yawDeg: 22f);
            m.FireEmber.AddBox(new Vector3(fpX + 0.48f, y0 + 0.58f, fpZ + 0.24f), new Vector3(0.26f, 0.38f, 0.26f), yawDeg: -16f);
            m.Brass.AddBox(new Vector3(fpX + 1.32f, y0 + 0.26f, fpZ), new Vector3(0.07f, 0.18f, 2.45f));
            // Mantel clock, twin candlesticks & gilded Baroque painting neatly framed below the 3.15 m cornice!
            m.MahoganyDark.AddBox(new Vector3(fpX + 0.72f, y0 + 2.18f, fpZ), new Vector3(0.26f, 0.32f, 0.52f));
            m.CreamFabric.AddBox(new Vector3(fpX + 0.86f, y0 + 2.20f, fpZ), new Vector3(0.03f, 0.20f, 0.20f));
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 cs = new Vector3(fpX + 0.76f, y0 + 2.04f, fpZ + s * 1.25f);
                m.Brass.AddTaperedCylinder(cs, 0.085f, 0.032f, 0.30f, 8);
                AddGlobe(m.BulbGlow, cs + Vector3.up * 0.38f, 0.07f);
            }
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(fpX + 0.86f, y0 + 2.74f, fpZ), Vector3.right, 1.75f, 0.82f);

            // Cohesive Aristocratic Parlor Salon Seating Circle around Victorian Tea Table (matches nav [-29.44..-25.60, -6.40..-1.28]!):
            Vector3 pTab = new Vector3(cx - 28.16f, y0, cz - 3.84f);
            AddCarpetMedallion(m.CarpetGold, m.CarpetRed[2], pTab, outerRadius: 3.90f);
            AddCoffeeTable(m.Mahogany[2], m.MahoganyDark, m.CreamFabric, m.Brass, pTab, 2.25f, 2.25f, 0.60f, addTeaSet: true);
            // Main salon sofa facing West toward the roaring fireplace + flanking North & South plush armchairs + glowing end-tables!
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, pTab + new Vector3(2.15f, 0f, 0f), yawDeg: -90f, width: 3.30f);
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, pTab + new Vector3(0f, 0f, 2.08f), yawDeg: 180f, width: 1.65f);
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, pTab + new Vector3(0f, 0f, -2.08f), yawDeg: 0f, width: 1.65f);
            // Twin mahogany end-tables with glowing parlor lamps framing the sofa corners!
            for (int es = -1; es <= 1; es += 2)
            {
                Vector3 et = pTab + new Vector3(2.15f, 0f, es * 2.15f);
                m.Mahogany[2].AddBox(et + Vector3.up * 0.34f, new Vector3(0.68f, 0.68f, 0.68f));
                m.Marble.AddBox(et + Vector3.up * 0.70f, new Vector3(0.76f, 0.05f, 0.76f));
                m.Brass.AddTaperedCylinder(et + Vector3.up * 0.73f, 0.09f, 0.035f, 0.24f, 8);
                m.CreamFabric.AddTaperedCylinder(et + Vector3.up * 0.92f, 0.19f, 0.11f, 0.24f, 10);
                AddGlobe(m.BulbGlow, et + Vector3.up * 1.00f, 0.075f);
            }
            AddFloorCandelabra(m.Brass, m.BulbGlow, new Vector3(cx - 37.80f, y0, cz - 6.80f));
            AddFloorCandelabra(m.Brass, m.BulbGlow, new Vector3(cx - 37.80f, y0, cz - 0.88f));

            // Perimeter parlor sofas, tea sideboard, portraits, standing lamps, bookshelves & potted palms along safe wall margins!
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, new Vector3(cx - 21.80f, y0, cz - 15.10f), yawDeg: 0f, width: 3.10f);
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, new Vector3(cx - 33.40f, y0, cz - 15.10f), yawDeg: 0f, width: 3.10f);
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, new Vector3(cx - 23.20f, y0, cz + 7.40f), yawDeg: 180f, width: 3.10f);
            // Marble-topped tea credenza along North Parlor wall (between sofa & Door #13 at -35.20!)
            m.Mahogany[2].AddBox(new Vector3(cx - 29.60f, y0 + 0.46f, cz + 7.65f), new Vector3(3.20f, 0.92f, 0.90f));
            m.Marble.AddBox(new Vector3(cx - 29.60f, y0 + 0.96f, cz + 7.65f), new Vector3(3.35f, 0.08f, 1.02f));
            m.Brass.AddTaperedCylinder(new Vector3(cx - 29.60f, y0 + 1.00f, cz + 7.65f), 0.16f, 0.22f, 0.36f, 10);
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 19.70f, y0, cz - 15.05f));
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 35.60f, y0, cz - 15.05f));
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 20.90f, y0, cz + 7.40f));
            AddBookshelfUnit(m.Mahogany[2], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 16.70f, y0, cz - 2.60f), Vector3.left, 3.40f, 2.85f);
            AddBookshelfUnit(m.Mahogany[2], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 16.70f, y0, cz + 2.60f), Vector3.left, 3.40f, 2.85f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 23.20f, y0 + 2.10f, cz + 8.30f), Vector3.back, 2.40f, 1.25f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 29.60f, y0 + 2.10f, cz + 8.30f), Vector3.back, 2.10f, 1.20f);
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 17.50f, y0, cz + 7.50f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 38.20f, y0, cz + 7.50f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 38.20f, y0, cz - 15.10f));

            // --- WEST SUNROOM GLASS CONSERVATORY (lx ∈ [-56.96, -39.68], lz ∈ [-16.00, +8.32]) ---
            // Central botanical palm, rose & carved marble fountain basin island (matches nav obstacle [-49.92..-46.72, -5.76..-1.92]).
            Vector3 island = new Vector3(cx - 48.32f, y0, cz - 3.84f);
            m.Marble.AddBox(island + Vector3.up * 0.28f, new Vector3(2.96f, 0.56f, 3.56f));
            m.Marble.AddBox(island + Vector3.up * 0.58f, new Vector3(3.12f, 0.08f, 3.72f));
            m.MahoganyDark.AddBox(island + Vector3.up * 0.54f, new Vector3(2.54f, 0.14f, 3.14f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, island + new Vector3(0f, 0.52f, -1.10f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, island + new Vector3(0f, 0.52f, 1.10f));
            m.RoseBush.AddBox(island + new Vector3(-0.78f, 0.78f, 0f), new Vector3(0.76f, 0.52f, 2.75f));
            m.RoseBush.AddBox(island + new Vector3(0.78f, 0.78f, 0f), new Vector3(0.76f, 0.52f, 2.75f));
            // Graceful tiered marble conservatory birdbath/water basin centerpiece between the twin palms!
            m.Marble.AddTaperedCylinder(island + Vector3.up * 0.62f, 0.28f, 0.16f, 0.68f, 12);
            m.Marble.AddTaperedCylinder(island + Vector3.up * 1.24f, 0.22f, 0.68f, 0.24f, 16);
            m.FountainWater.AddVerticalCylinder(island + Vector3.up * 1.46f, 0.58f, 0.03f, 16);
            m.Brass.AddTaperedCylinder(island + Vector3.up * 1.48f, 0.09f, 0.02f, 0.36f, 8);
            // Delicate inlaid octagonal marble floor rosette ringing the central atrium!
            AddHorizontalRing(m.Marble, island + Vector3.up * 0.012f, 3.85f, 0.014f, 0.24f, 16);
            // White Victorian wrought-iron glasshouse pilasters framing the Conservatory perimeter walls!
            float[] ghPilZs = { -14.2f, -8.8f, -3.84f, 1.2f, 6.4f };
            for (int gp = 0; gp < ghPilZs.Length; gp++)
            {
                m.Trim[2].AddBox(new Vector3(cx - 56.82f, y0 + 1.85f, cz + ghPilZs[gp]), new Vector3(0.20f, 3.65f, 0.22f));
                if (gp == 0 || gp == 2 || gp == 4)
                    m.Trim[2].AddBox(new Vector3(cx - 39.78f, y0 + 1.85f, cz + ghPilZs[gp]), new Vector3(0.20f, 3.05f, 0.22f));
            }
            // Terracotta botanical urns with lush ferns flanking the Conservatory inner garden border!
            float[] urnZs = { -7.6f, 0.0f };
            for (int u = 0; u < urnZs.Length; u++)
            {
                Vector3 up = new Vector3(cx - 40.40f, y0, cz + urnZs[u]);
                m.Terracotta.AddTaperedCylinder(up, 0.24f, 0.34f, 0.56f, 10);
                m.RoseBush.AddBox(up + Vector3.up * 0.72f, new Vector3(0.68f, 0.44f, 0.68f));
            }
            // 4 graceful brass conservatory corner lantern posts crowning the central planter!
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 post = island + new Vector3(sx * 1.38f, 0.62f, sz * 1.68f);
                    m.Brass.AddVerticalCylinder(post, 0.025f, 1.35f, 6);
                    AddGlobe(m.BulbGlow, post + Vector3.up * 1.44f, 0.11f);
                }
            // Wrought-iron conservatory bistro tea tables & chairs in all 4 sunlit glasshouse corners (clear of landmark (-43, -3.84) & doors!)
            AddBistroSet(m.MahoganyDark, m.Marble, m.CreamFabric, new Vector3(cx - 53.40f, y0, cz + 4.20f));
            AddBistroSet(m.MahoganyDark, m.Marble, m.CreamFabric, new Vector3(cx - 53.40f, y0, cz - 11.40f));
            AddBistroSet(m.MahoganyDark, m.Marble, m.CreamFabric, new Vector3(cx - 43.20f, y0, cz + 4.20f));
            AddBistroSet(m.MahoganyDark, m.Marble, m.CreamFabric, new Vector3(cx - 43.20f, y0, cz - 11.40f));

            float[] planterZs = { -11.8f, -3.84f, 4.2f };
            for (int i = 0; i < planterZs.Length; i++)
            {
                Vector3 bp = new Vector3(cx - 56.10f, y0, cz + planterZs[i]);
                m.Marble.AddBox(bp + Vector3.up * 0.26f, new Vector3(1.10f, 0.52f, 3.20f));
                m.RoseBush.AddBox(bp + Vector3.up * 0.68f, new Vector3(0.92f, 0.44f, 2.95f));
            }
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 56.00f, y0, cz - 15.00f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 56.00f, y0, cz + 7.40f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 40.50f, y0, cz - 3.84f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 40.50f, y0, cz + 7.40f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 40.50f, y0, cz - 15.00f));
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 bn = new Vector3(cx - 43.20f, y0, cz + (sz < 0 ? -15.20f : 7.50f));
                m.Marble.AddBox(bn + Vector3.up * 0.48f, new Vector3(2.40f, 0.12f, 0.72f));
                m.Marble.AddBox(bn + new Vector3(-0.85f, 0.24f, 0f), new Vector3(0.24f, 0.48f, 0.60f));
                m.Marble.AddBox(bn + new Vector3(0.85f, 0.24f, 0f), new Vector3(0.24f, 0.48f, 0.60f));
            }
            AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx - 39.80f, y0 + 2.20f, cz - 5.40f), Vector3.left);
            AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx - 39.80f, y0 + 2.20f, cz - 2.20f), Vector3.left);

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_parlor_fire", Pos = new Vector3(fpX + 2.40f, y0 + 1.60f, fpZ), Color = new Color(1.00f, 0.62f, 0.28f), Range = 15.0f, Intensity = 13.5f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_parlor_center", Pos = new Vector3(cx - 27.50f, y0 + 6.00f, cz - 3.80f), Color = new Color(1.00f, 0.92f, 0.78f), Range = 22.0f, Intensity = 13.5f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_conservatory", Pos = new Vector3(cx - 48.30f, y0 + 6.40f, cz - 3.80f), Color = new Color(0.92f, 0.97f, 1.00f), Range = 22.0f, Intensity = 11.0f });
        }

        // =========================================================================
        // 9. EAST MID WING — GRAND BANQUET DINING HALL + GREAT TOHNO LIBRARY (1F)
        // =========================================================================

        static void BuildEastMidWings(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            float midWallH = 3.15f;
            float outerH = 3.85f;

            // Floors: rich parquet across both Dining Hall & Great Library.
            m.Parquet[4].AddBox(new Vector3(cx + 36.80f, y0 - 0.14f, cz - 3.84f), new Vector3(41.00f, 0.28f, 25.00f));

            // Outer East Wall (+57.28 m) cleanly butt-joined from z = -16.32 to +8.64 (ZERO overlap with South or North walls!)
            m.Plaster[4].AddBox(new Vector3(cx + 57.28f, y0 + outerH * 0.5f, cz - 3.84f), new Vector3(0.64f, outerH, 24.96f));
            m.MahoganyDark.AddBox(new Vector3(cx + 57.28f, y0 + outerH + 0.05f, cz - 3.84f), new Vector3(0.74f, 0.10f, 25.04f));
            float[] libWinZs = { -11.5f, -3.8f, 3.8f };
            for (int i = 0; i < libWinZs.Length; i++)
                AddCurtainedWindow(m.Trim[4], m.WindowGlass, m.CurtainGreen, m.Brass, new Vector3(cx + 56.94f, y0 + 2.10f, cz + libWinZs[i]), Vector3.left, 2.50f, 2.55f);

            // Dividing walls with REAL SWINGING DOORS (horizontal walls registered as independent occluders #2 & #4!):
            AddSegmentedWallZ(m, cx, cz, 39.36f, -16.00f, 8.32f, y0, y0 + midWallH, new[] { (-10.88f, 2.56f), (3.20f, 2.56f) });
            AddSegmentedWallX(m, cx, cz, 16.64f, 56.96f, -16.32f, y0, y0 + midWallH, new[] { (28.16f, 2.56f), (48.64f, 2.56f) }, occWallIndex: 2);
            AddSegmentedWallX(m, cx, cz, 16.64f, 56.96f, 8.64f, y0, y0 + midWallH, new[] { (35.20f, 2.56f), (48.64f, 2.56f) }, occWallIndex: 4);

            // --- GRAND BANQUET DINING HALL (lx ∈ [+16.64, +39.04], lz ∈ [-16.00, +8.32]) ---
            AddInsetFramedCarpet(m.CarpetRed[4], m.CarpetGold, cx, cz, 19.00f, 36.60f, -13.60f, 5.80f, y0, outerRim: 0.24f, goldW: 0.14f);
            // Dark mahogany wainscoting along the North Dining Hall wall!
            m.MahoganyDark.AddBox(new Vector3(cx + 25.60f, y0 + 0.52f, cz + 8.30f), new Vector3(15.20f, 1.04f, 0.08f));
            m.Mahogany[4].AddBox(new Vector3(cx + 25.60f, y0 + 1.06f, cz + 8.28f), new Vector3(15.30f, 0.07f, 0.12f));

            // Monumental 8.4 m Mahogany Banquet Table (matches nav obstacle lx ∈ [+26.88, +29.44], lz ∈ [-8.32, +0.64]).
            float dtX = cx + 28.16f;
            float dtZ = cz - 3.84f;
            float dtW = 1.90f;
            float dtL = 8.40f;
            float dtTopY = y0 + 0.86f;
            m.Mahogany[4].AddBox(new Vector3(dtX, dtTopY - 0.04f, dtZ), new Vector3(dtW, 0.08f, dtL));
            m.MahoganyDark.AddBox(new Vector3(dtX, dtTopY - 0.14f, dtZ), new Vector3(dtW - 0.16f, 0.12f, dtL - 0.16f));
            for (int p = -1; p <= 1; p++)
            {
                float lz = dtZ + p * 2.70f;
                m.MahoganyDark.AddBox(new Vector3(dtX, y0 + 0.07f, lz), new Vector3(1.25f, 0.14f, 0.38f));
                m.Mahogany[4].AddTaperedCylinder(new Vector3(dtX, y0 + 0.14f, lz), 0.20f, 0.13f, 0.64f, 10);
            }
            m.MahoganyDark.AddBox(new Vector3(dtX, y0 + 0.25f, dtZ), new Vector3(0.16f, 0.12f, 5.40f));

            // Crimson & gold table runner + 3 glowing 3-branch brass candelabras + 12 chairs & porcelain place settings!
            m.CarpetRed[4].AddBox(new Vector3(dtX, dtTopY + 0.008f, dtZ), new Vector3(0.62f, 0.014f, dtL + 0.04f));
            for (int s = -1; s <= 1; s += 2)
                m.CarpetGold.AddBox(new Vector3(dtX + s * 0.36f, dtTopY + 0.008f, dtZ), new Vector3(0.10f, 0.014f, dtL + 0.04f));
            for (int c = -1; c <= 1; c++)
            {
                Vector3 cb = new Vector3(dtX, dtTopY + 0.01f, dtZ + c * 2.40f);
                m.Brass.AddTaperedCylinder(cb, 0.12f, 0.038f, 0.48f, 8);
                AddGlobe(m.BulbGlow, cb + Vector3.up * 0.56f, 0.075f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 arm = cb + new Vector3(s * 0.22f, 0.42f, 0f);
                    m.Brass.AddRod(cb + Vector3.up * 0.26f, arm, 0.016f, 6);
                    AddGlobe(m.BulbGlow, arm + Vector3.up * 0.08f, 0.065f);
                }
            }
            for (int r = 0; r < 6; r++)
            {
                float czChair = dtZ - 3.25f + r * 1.30f;
                for (int s = -1; s <= 1; s += 2)
                {
                    float chX = dtX + s * (dtW * 0.5f + 0.26f);
                    AddDiningChair(m.Mahogany[4], m.MahoganyDark, m.CarpetRed[4], new Vector3(chX, y0, czChair), facingX: -s);
                    float px = dtX + s * (dtW * 0.5f - 0.26f);
                    m.CreamFabric.AddVerticalCylinder(new Vector3(px, dtTopY + 0.004f, czChair), 0.15f, 0.018f, 10);
                    m.Brass.AddTaperedCylinder(new Vector3(px - s * 0.15f, dtTopY + 0.004f, czChair + 0.14f), 0.032f, 0.044f, 0.12f, 8);
                }
            }
            // Head-of-table Master Chairs at North & South ends of the banquet table!
            AddChairYaw(m.Mahogany[4], m.MahoganyDark, m.CarpetRed[4], new Vector3(dtX, y0, dtZ + dtL * 0.5f + 0.34f), yawDeg: 180f);
            AddChairYaw(m.Mahogany[4], m.MahoganyDark, m.CarpetRed[4], new Vector3(dtX, y0, dtZ - dtL * 0.5f - 0.34f), yawDeg: 0f);

            // 4 tall standing brass floor candelabras anchoring the corners of the Dining Hall carpet!
            AddFloorCandelabra(m.Brass, m.BulbGlow, new Vector3(cx + 20.20f, y0, cz - 12.20f));
            AddFloorCandelabra(m.Brass, m.BulbGlow, new Vector3(cx + 35.40f, y0, cz - 12.20f));
            AddFloorCandelabra(m.Brass, m.BulbGlow, new Vector3(cx + 20.20f, y0, cz + 4.40f));
            AddFloorCandelabra(m.Brass, m.BulbGlow, new Vector3(cx + 35.40f, y0, cz + 4.40f));

            // Grand Baroque oil paintings, marble serving buffet & wine credenzas lining the Dining Hall walls.
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + 39.00f, y0 + 2.05f, cz - 3.84f), Vector3.left, 2.80f, 1.35f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + 26.50f, y0 + 2.05f, cz + 8.30f), Vector3.back, 2.60f, 1.30f);
            // North marble-topped serving buffet with brass punch bowl & decanters!
            m.Mahogany[4].AddBox(new Vector3(cx + 26.50f, y0 + 0.50f, cz + 7.65f), new Vector3(4.60f, 1.00f, 0.95f));
            m.Marble.AddBox(new Vector3(cx + 26.50f, y0 + 1.04f, cz + 7.65f), new Vector3(4.78f, 0.08f, 1.08f));
            m.Brass.AddTaperedCylinder(new Vector3(cx + 26.50f, y0 + 1.08f, cz + 7.65f), 0.16f, 0.28f, 0.34f, 12);
            m.CreamFabric.AddVerticalCylinder(new Vector3(cx + 25.10f, y0 + 1.08f, cz + 7.65f), 0.30f, 0.06f, 10);
            m.CreamFabric.AddVerticalCylinder(new Vector3(cx + 27.90f, y0 + 1.08f, cz + 7.65f), 0.30f, 0.06f, 10);
            // South wall twin wine & dessert credenzas flanking Door #6 (+28.16)!
            for (int cs = -1; cs <= 1; cs += 2)
            {
                float credX = cx + 28.16f + cs * 5.60f;
                m.Mahogany[4].AddBox(new Vector3(credX, y0 + 0.48f, cz - 15.35f), new Vector3(3.60f, 0.96f, 0.88f));
                m.Marble.AddBox(new Vector3(credX, y0 + 1.00f, cz - 15.35f), new Vector3(3.76f, 0.08f, 1.00f));
                m.Brass.AddTaperedCylinder(new Vector3(credX - 0.80f, y0 + 1.04f, cz - 15.35f), 0.10f, 0.14f, 0.32f, 8);
                m.Brass.AddTaperedCylinder(new Vector3(credX + 0.80f, y0 + 1.04f, cz - 15.35f), 0.10f, 0.14f, 0.32f, 8);
            }
            AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + 38.94f, y0 + 2.15f, cz - 6.00f), Vector3.left);
            AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + 38.94f, y0 + 2.15f, cz - 1.68f), Vector3.left);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.CreamFabric, m.Brass, m.BooksRed, m.Brass, new Vector3(cx + 16.70f, y0, cz - 2.60f), Vector3.right, 3.40f, 2.85f);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.CreamFabric, m.Brass, m.BooksBlue, m.Brass, new Vector3(cx + 16.70f, y0, cz + 2.60f), Vector3.right, 3.40f, 2.85f);
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 17.50f, y0, cz + 7.50f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 38.20f, y0, cz - 15.10f));

            // --- GREAT TOHNO LIBRARY (lx ∈ [+39.68, +56.96], lz ∈ [-16.00, +8.32]) ---
            AddInsetFramedCarpet(m.CarpetRed[4], m.CarpetGold, cx, cz, 41.20f, 55.40f, -14.20f, 6.40f, y0, outerRim: 0.22f, goldW: 0.13f);

            // FIXED DOUBLE-SIDED FREESTANDING LIBRARY BOOKCASE STACKS (NO LONGER BURIED IN A 2.1 m SOLID BROWN COFFIN!):
            // Slender 0.56 m central spine + vibrant outward-facing bookcases on BOTH West & East sides + brass gallery cornice!
            float[] stackZs = { -8.00f, 1.92f };
            float[] stackLens = { 5.40f, 4.80f };
            for (int i = 0; i < stackZs.Length; i++)
            {
                float sz = cz + stackZs[i];
                float sLen = stackLens[i];
                float stackH = 2.85f;
                m.MahoganyDark.AddBox(new Vector3(cx + 48.32f, y0 + stackH * 0.5f, sz), new Vector3(0.56f, stackH, sLen));
                AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 48.04f, y0, sz), Vector3.left, sLen, stackH);
                AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 48.60f, y0, sz), Vector3.right, sLen, stackH);
                // Refined stepped carved mahogany crown molding + antique brass urn finials at the ends (NO glaring yellow seam bar!).
                m.MahoganyDark.AddBox(new Vector3(cx + 48.32f, y0 + stackH + 0.05f, sz), new Vector3(1.56f, 0.10f, sLen + 0.12f));
                m.Mahogany[4].AddBox(new Vector3(cx + 48.32f, y0 + stackH + 0.13f, sz), new Vector3(1.32f, 0.08f, sLen - 0.12f));
                for (int es = -1; es <= 1; es += 2)
                {
                    Vector3 finPos = new Vector3(cx + 48.32f, y0 + stackH + 0.17f, sz + es * (sLen * 0.5f - 0.24f));
                    m.Brass.AddTaperedCylinder(finPos, 0.11f, 0.06f, 0.14f, 8);
                    AddGlobe(m.Brass, finPos + Vector3.up * 0.20f, 0.095f);
                    Vector3 endPos = new Vector3(cx + 48.32f, y0 + 2.15f, sz + es * (sLen * 0.5f + 0.06f));
                    AddTwinWallSconce(m.Brass, m.BulbGlow, endPos, new Vector3(0f, 0f, es));
                }
            }
            // Rolling oak Victorian library ladder leaning cleanly against the West perimeter bookcase!
            Vector3 ladBot = new Vector3(cx + 40.58f, y0, cz - 3.84f);
            Vector3 ladTop = new Vector3(cx + 40.16f, y0 + 2.76f, cz - 3.84f);
            for (int ls = -1; ls <= 1; ls += 2)
                m.Mahogany[4].AddRod(ladBot + new Vector3(0f, 0f, ls * 0.26f), ladTop + new Vector3(0f, 0f, ls * 0.26f), 0.030f, 6);
            for (int rg = 1; rg <= 7; rg++)
            {
                Vector3 rp = Vector3.Lerp(ladBot, ladTop, rg / 8f);
                m.MahoganyDark.AddBox(rp, new Vector3(0.05f, 0.035f, 0.52f));
            }
            m.Brass.AddBox(new Vector3(cx + 40.18f, y0 + 2.74f, cz - 3.84f), new Vector3(0.05f, 0.05f, 5.10f)); // Top brass rolling rail!

            // Four mahogany scholar reading tables (BOTH East & West library bays!) with emerald banker lamps, tomes & chairs!
            // Matches nav obstacles [52.48..55.04] & [41.60..44.16] at [-9.60..-6.40] & [+0.64..+3.84] (keeping eastLibrary (+43,-3.84) wide open!).
            float[] readXs = { 53.76f, 42.88f };
            float[] readZs = { -8.00f, 2.24f };
            for (int rx = 0; rx < readXs.Length; rx++)
            {
                float chairSide = rx == 0 ? -1f : 1f;
                for (int i = 0; i < readZs.Length; i++)
                {
                    Vector3 rtPos = new Vector3(cx + readXs[rx], y0, cz + readZs[i]);
                    m.Mahogany[4].AddBox(rtPos + Vector3.up * 0.78f, new Vector3(1.55f, 0.08f, 2.50f));
                    m.MahoganyDark.AddBox(rtPos + Vector3.up * 0.70f, new Vector3(1.42f, 0.10f, 2.36f));
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            m.MahoganyDark.AddBox(rtPos + new Vector3(sx * 0.62f, 0.36f, sz * 1.06f), new Vector3(0.09f, 0.72f, 0.09f));
                    AddBankerDeskLamp(m.Brass, m.CurtainGreen, m.BulbGlow, rtPos + Vector3.up * 0.82f);
                    m.CreamFabric.AddBox(rtPos + new Vector3(-0.28f, 0.835f, 0.52f), new Vector3(0.46f, 0.025f, 0.34f), yawDeg: 8f); // open parchment folio!
                    m.BooksRed.AddBox(rtPos + new Vector3(0.28f, 0.86f, 0.68f), new Vector3(0.36f, 0.09f, 0.28f), yawDeg: 12f);
                    m.BooksBlue.AddBox(rtPos + new Vector3(-0.22f, 0.86f, -0.60f), new Vector3(0.34f, 0.08f, 0.26f), yawDeg: -15f);
                    m.Brass.AddVerticalCylinder(rtPos + new Vector3(0.34f, 0.82f, -0.45f), 0.045f, 0.075f, 8); // brass inkwell!
                    AddDiningChair(m.Mahogany[4], m.MahoganyDark, m.CurtainGreen, rtPos + new Vector3(chairSide * 1.02f, 0f, 0.55f), facingX: -chairSide);
                    AddDiningChair(m.Mahogany[4], m.MahoganyDark, m.CurtainGreen, rtPos + new Vector3(chairSide * 1.02f, 0f, -0.55f), facingX: -chairSide);
                }
            }
            // Ornate antique brass & parchment terrestrial globe stand in the Library South reading alcove!
            AddGlobeStand(m.Mahogany[4], m.Brass, m.Marble, new Vector3(cx + 42.40f, y0, cz - 14.40f));

            // Perimeter library bookshelves lining West, North & South walls (respecting all doorway cutouts!).
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 39.72f, y0, cz - 3.84f), Vector3.right, 5.20f, 2.95f);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 43.20f, y0, cz + 8.26f), Vector3.back, 4.40f, 2.95f);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 53.60f, y0, cz + 8.26f), Vector3.back, 4.40f, 2.95f);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 43.20f, y0, cz - 15.94f), Vector3.forward, 4.40f, 2.85f);
            AddParlorSofa(m.Mahogany[4], m.CreamFabric, m.Terracotta, new Vector3(cx + 53.60f, y0, cz - 15.00f), yawDeg: 0f, width: 2.80f);
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 44.20f, y0, cz - 3.84f));
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 55.60f, y0, cz - 3.84f));

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_dining", Pos = new Vector3(dtX, y0 + 5.20f, dtZ), Color = new Color(1.00f, 0.87f, 0.62f), Range = 22.0f, Intensity = 15.0f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_library", Pos = new Vector3(cx + 48.30f, y0 + 5.60f, cz - 3.40f), Color = new Color(1.00f, 0.90f, 0.72f), Range = 22.0f, Intensity = 13.5f });
        }

        // =========================================================================
        // 10. SOUTH WINGS — SW GRAND BALLROOM + SE SERVANTS' KITCHEN & KOHAKU'S TATAMI ANNEX (1F)
        // =========================================================================

        static void BuildSouthWings(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            float forecourtWingWallH = 3.35f;
            float midWallH = 3.15f;
            float outerH = 3.85f;
            float southCutawayH = 1.15f;

            // --- SW GRAND ARISTOCRATIC BALLROOM (lx ∈ [-56.96, -16.64], lz ∈ [-39.04, -16.64], 40.3 × 22.4 m!) ---
            m.CheckeredMarble.AddBox(new Vector3(cx - 36.80f, y0 - 0.14f, cz - 27.84f), new Vector3(41.00f, 0.28f, 23.20f));
            // Grand solid burgundy-velvet & antique-gold royal ballroom carpets anchoring the West & East dance bays!
            AddInsetFramedCarpet(m.CarpetRed[3], m.CarpetGold, cx, cz, -47.60f, -39.40f, -31.80f, -23.88f, y0, outerRim: 0.20f, goldW: 0.12f);
            AddInsetFramedCarpet(m.CarpetRed[3], m.CarpetGold, cx, cz, -33.60f, -22.80f, -31.80f, -23.88f, y0, outerRim: 0.20f, goldW: 0.12f);
            AddCarpetMedallion(m.CarpetGold, m.CarpetRed[3], new Vector3(cx - 43.50f, y0, cz - 27.84f), outerRadius: 2.85f);
            AddCarpetMedallion(m.CarpetGold, m.CarpetRed[3], new Vector3(cx - 28.20f, y0, cz - 27.84f), outerRadius: 2.85f);
            // Elegant continuous framed perimeter burgundy carpet border framing the Ballroom dance floor!
            AddRunnerX(m.CarpetRed[3], m.CarpetGold, cx, cz, -50.20f, -18.80f, -19.80f, 2.00f, y0, 0.13f);
            AddRunnerX(m.CarpetRed[3], m.CarpetGold, cx, cz, -50.20f, -18.80f, -35.80f, 2.00f, y0, 0.13f);

            // Outer West Wall along SW Ballroom (cleanly butt-joined to -16.32, ZERO overlap!) + low cutaway South perimeter wall.
            m.Plaster[3].AddBox(new Vector3(cx - 57.28f, y0 + outerH * 0.5f, cz - 28.00f), new Vector3(0.64f, outerH, 23.36f));
            m.MahoganyDark.AddBox(new Vector3(cx - 57.28f, y0 + outerH + 0.05f, cz - 28.00f), new Vector3(0.74f, 0.10f, 23.44f));
            AddCurtainedWindow(m.Trim[3], m.WindowGlass, m.CurtainGreen, m.Brass, new Vector3(cx - 56.94f, y0 + 2.10f, cz - 22.20f), Vector3.right, 2.80f, 2.60f);
            AddCurtainedWindow(m.Trim[3], m.WindowGlass, m.CurtainGreen, m.Brass, new Vector3(cx - 56.94f, y0 + 2.10f, cz - 33.40f), Vector3.right, 2.80f, 2.60f);
            m.Plaster[3].AddBox(new Vector3(cx - 36.80f, y0 + southCutawayH * 0.5f, cz - 39.36f), new Vector3(41.60f, southCutawayH, 0.64f));
            m.MahoganyDark.AddBox(new Vector3(cx - 36.80f, y0 + southCutawayH + 0.05f, cz - 39.36f), new Vector3(41.70f, 0.10f, 0.74f));

            // Dividing wall SW Ballroom <-> South Forecourt at lx = -16.32 m with SWINGING DOOR at lz = -29.44 m (3.20 m wide!).
            AddSegmentedWallZ(m, cx, cz, -16.32f, -39.04f, -21.12f, y0, y0 + forecourtWingWallH, new[] { (-29.44f, 3.20f) });

            // Twin sculpted Ballroom Colonnade Pillars (matches sight-blocking nav pillars at lx = -36.80 m, lz = -23.36 & -32.32 m)
            // crowned cleanly at 3.85 m with mounted glowing ballroom sconces on all 4 sides (NO sky-piercing floating chandeliers!).
            float[] pilZs = { -23.36f, -32.32f };
            for (int i = 0; i < pilZs.Length; i++)
            {
                Vector3 pp = new Vector3(cx - 36.80f, y0, cz + pilZs[i]);
                m.Marble.AddBox(pp + Vector3.up * 0.42f, new Vector3(1.52f, 0.84f, 1.52f));
                m.Trim[3].AddTaperedCylinder(pp + Vector3.up * 0.84f, 0.60f, 0.52f, 2.95f, 14);
                m.Brass.AddBox(pp + Vector3.up * 3.82f, new Vector3(1.48f, 0.20f, 1.48f));
                m.Marble.AddBox(pp + Vector3.up * 3.98f, new Vector3(1.68f, 0.14f, 1.68f));
                AddTwinWallSconce(m.Brass, m.BulbGlow, pp + new Vector3(0.58f, 2.35f, 0f), Vector3.right);
                AddTwinWallSconce(m.Brass, m.BulbGlow, pp + new Vector3(-0.58f, 2.35f, 0f), Vector3.left);
                AddTwinWallSconce(m.Brass, m.BulbGlow, pp + new Vector3(0f, 2.35f, 0.58f), Vector3.forward);
                AddTwinWallSconce(m.Brass, m.BulbGlow, pp + new Vector3(0f, 2.35f, -0.58f), Vector3.back);
            }

            // Iconic Ebony Concert Grand Piano on a crimson recital stage dais at West Ballroom end (nav [-56.96..-51.20, -30.08..-25.60])!
            Vector3 dais = new Vector3(cx - 54.00f, y0, cz - 27.84f);
            m.MahoganyDark.AddBox(dais + Vector3.up * 0.15f, new Vector3(5.30f, 0.30f, 4.40f));
            m.CarpetRed[3].AddBox(dais + Vector3.up * 0.31f, new Vector3(4.90f, 0.03f, 4.00f));
            m.CarpetGold.AddBox(dais + new Vector3(2.48f, 0.31f, 0f), new Vector3(0.14f, 0.03f, 4.00f));
            AddGrandPiano(m.PianoBlack, m.CreamFabric, m.Brass, dais + new Vector3(0.25f, 0.32f, 0f));
            // Tall gilt floor candelabras framing the recital stage & ballroom floor!
            AddFloorCandelabra(m.Brass, m.BulbGlow, dais + new Vector3(2.85f, 0f, -2.25f));
            AddFloorCandelabra(m.Brass, m.BulbGlow, dais + new Vector3(2.85f, 0f, 2.25f));
            AddFloorCandelabra(m.Brass, m.BulbGlow, new Vector3(cx - 22.00f, y0, cz - 21.80f));
            AddFloorCandelabra(m.Brass, m.BulbGlow, new Vector3(cx - 22.00f, y0, cz - 33.80f));

            // Ballroom velvet banquettes, draped refreshment banquet tables, framed oil paintings & corner palms!
            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 24.50f, y0, cz - 37.90f), yawDeg: 0f, width: 3.40f);
            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 46.80f, y0, cz - 37.90f), yawDeg: 0f, width: 3.40f);
            // White-draped ballroom refreshment table centered along the South balustrade!
            Vector3 refTab = new Vector3(cx - 36.00f, y0, cz - 37.95f);
            m.CreamFabric.AddBox(refTab + Vector3.up * 0.44f, new Vector3(5.60f, 0.88f, 1.10f));
            m.CarpetRed[3].AddBox(refTab + Vector3.up * 0.89f, new Vector3(5.20f, 0.02f, 0.46f));
            m.Brass.AddTaperedCylinder(refTab + new Vector3(-1.60f, 0.90f, 0f), 0.14f, 0.24f, 0.34f, 10);
            m.Brass.AddTaperedCylinder(refTab + new Vector3(1.60f, 0.90f, 0f), 0.14f, 0.24f, 0.34f, 10);
            m.CreamFabric.AddVerticalCylinder(refTab + new Vector3(0f, 0.90f, 0f), 0.32f, 0.08f, 12);

            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 38.40f, y0, cz - 17.60f), yawDeg: 180f, width: 3.60f);
            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 21.60f, y0, cz - 17.60f), yawDeg: 180f, width: 3.20f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 38.40f, y0 + 2.05f, cz - 16.68f), Vector3.back, 3.00f, 1.35f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 21.60f, y0 + 2.05f, cz - 16.68f), Vector3.back, 2.40f, 1.25f);
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 17.60f, y0, cz - 17.60f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 55.80f, y0, cz - 17.60f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 55.80f, y0, cz - 37.90f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 17.60f, y0, cz - 37.90f));

            // --- SE SERVANTS' KITCHEN & PANTRY + KOHAKU'S JAPANESE TATAMI ANNEX (lx ∈ [+16.64, +56.96], lz ∈ [-39.04, -16.64]) ---
            // Warm French terracotta & cream quarry tiles dedicated exclusively to the Servants' Kitchen!
            m.KitchenTile.AddBox(new Vector3(cx + 26.56f, y0 - 0.14f, cz - 27.84f), new Vector3(20.40f, 0.28f, 23.20f));
            // Polished cedar wood engawa perimeter framing authentic Japanese Tatami mats in Kohaku's Annex!
            m.Parquet[5].AddBox(new Vector3(cx + 47.04f, y0 - 0.14f, cz - 27.84f), new Vector3(20.40f, 0.28f, 23.20f));
            m.Tatami.AddBox(new Vector3(cx + 47.04f, y0 + 0.008f, cz - 27.84f), new Vector3(16.20f, 0.018f, 18.60f));
            // Dark cedar rim framing the raised tatami mat border cleanly!
            m.MahoganyDark.AddBox(new Vector3(cx + 47.04f, y0 + 0.014f, cz - 18.48f), new Vector3(16.40f, 0.028f, 0.14f));
            m.MahoganyDark.AddBox(new Vector3(cx + 47.04f, y0 + 0.014f, cz - 37.20f), new Vector3(16.40f, 0.028f, 0.14f));
            m.MahoganyDark.AddBox(new Vector3(cx + 38.88f, y0 + 0.014f, cz - 27.84f), new Vector3(0.14f, 0.028f, 18.86f));
            m.MahoganyDark.AddBox(new Vector3(cx + 55.20f, y0 + 0.014f, cz - 27.84f), new Vector3(0.14f, 0.028f, 18.86f));

            // Outer East Wall along SE Tatami Annex (butt-joined to -16.32!) + low cutaway South perimeter wall.
            m.Plaster[5].AddBox(new Vector3(cx + 57.28f, y0 + outerH * 0.5f, cz - 28.00f), new Vector3(0.64f, outerH, 23.36f));
            m.MahoganyDark.AddBox(new Vector3(cx + 57.28f, y0 + outerH + 0.05f, cz - 28.00f), new Vector3(0.74f, 0.10f, 23.44f));
            m.Plaster[5].AddBox(new Vector3(cx + 36.80f, y0 + southCutawayH * 0.5f, cz - 39.36f), new Vector3(41.60f, southCutawayH, 0.64f));
            m.MahoganyDark.AddBox(new Vector3(cx + 36.80f, y0 + southCutawayH + 0.05f, cz - 39.36f), new Vector3(41.70f, 0.10f, 0.74f));

            // Dividing walls with SWINGING DOORS:
            AddSegmentedWallZ(m, cx, cz, 16.32f, -39.04f, -21.12f, y0, y0 + forecourtWingWallH, new[] { (-29.44f, 3.20f) });
            AddSegmentedWallZ(m, cx, cz, 36.80f, -39.04f, -16.64f, y0, y0 + midWallH, new[] { (-28.16f, 2.56f) });

            // --- SE SERVANTS' KITCHEN & PANTRY (lx ∈ [+16.64, +36.48], lz ∈ [-39.04, -16.64]) ---
            // Central butcher-block & marble prep island (warm walnut wood + marble slab — zero blown-out white glare!).
            Vector3 isl = new Vector3(cx + 26.88f, y0, cz - 27.84f);
            m.Mahogany[5].AddBox(isl + Vector3.up * 0.45f, new Vector3(3.40f, 0.90f, 2.70f));
            m.Mahogany[5].AddBox(isl + new Vector3(-0.88f, 0.95f, 0f), new Vector3(1.80f, 0.10f, 2.86f));
            m.Marble.AddBox(isl + new Vector3(0.90f, 0.945f, 0f), new Vector3(1.76f, 0.09f, 2.86f));
            m.MahoganyDark.AddBox(isl + new Vector3(-0.92f, 1.02f, -0.55f), new Vector3(0.76f, 0.04f, 0.52f)); // chopping board
            m.Terracotta.AddBox(isl + new Vector3(-0.92f, 1.09f, -0.55f), new Vector3(0.42f, 0.12f, 0.24f), yawDeg: 14f); // fresh sourdough loaf
            m.Brass.AddTaperedCylinder(isl + new Vector3(-0.85f, 1.00f, 0.50f), 0.18f, 0.22f, 0.28f, 10); // copper stockpot
            m.Brass.AddTaperedCylinder(isl + new Vector3(0.85f, 0.99f, -0.45f), 0.22f, 0.18f, 0.22f, 10);
            m.PianoBlack.AddVerticalCylinder(isl + new Vector3(0.10f, 0.99f, -0.78f), 0.24f, 0.06f, 12); // cast-iron skillet
            m.PianoBlack.AddBox(isl + new Vector3(0.42f, 1.02f, -0.78f), new Vector3(0.32f, 0.03f, 0.05f));
            m.BooksGreen.AddVerticalCylinder(isl + new Vector3(-0.28f, 1.00f, 0.88f), 0.065f, 0.34f, 8); // olive oil / wine bottles
            m.BooksGreen.AddVerticalCylinder(isl + new Vector3(-0.46f, 1.00f, 0.78f), 0.06f, 0.30f, 8);
            m.CreamFabric.AddVerticalCylinder(isl + new Vector3(0.18f, 0.99f, 0.25f), 0.34f, 0.05f, 12);
            m.Terracotta.AddVerticalCylinder(isl + new Vector3(0.90f, 0.99f, 0.65f), 0.20f, 0.14f, 10);
            m.Brass.AddBox(isl + new Vector3(0f, 0.78f, -1.46f), new Vector3(2.80f, 0.035f, 0.04f)); // brass side utensil rail!

            // Grand Victorian Cast-Iron Hearth Range + Stone Chimney Hood + Wall Brass Copper-Pot Rack along the North Kitchen Wall!
            Vector3 stove = new Vector3(cx + 33.40f, y0, cz - 17.45f);
            m.SlateSkirt.AddBox(stove + Vector3.up * 0.52f, new Vector3(3.50f, 1.04f, 1.25f));
            m.FireEmber.AddBox(stove + new Vector3(0f, 0.56f, -0.64f), new Vector3(1.80f, 0.34f, 0.06f));
            m.Brass.AddBox(stove + new Vector3(0f, 0.96f, -0.70f), new Vector3(3.30f, 0.06f, 0.08f));
            m.Marble.AddBox(stove + new Vector3(0f, 2.38f, 0.12f), new Vector3(3.80f, 0.95f, 1.35f)); // Chimney hood!
            m.Brass.AddBox(stove + new Vector3(0f, 1.92f, -0.58f), new Vector3(3.30f, 0.045f, 0.045f));
            for (int kp = -2; kp <= 2; kp++)
                m.Brass.AddVerticalCylinder(stove + new Vector3(kp * 0.62f, 1.62f, -0.58f), 0.14f, 0.22f, 10); // Hanging copper pots!
            m.Brass.AddTaperedCylinder(stove + new Vector3(-0.80f, 1.04f, 0f), 0.22f, 0.24f, 0.28f, 10);
            m.Brass.AddTaperedCylinder(stove + new Vector3(0.75f, 1.04f, 0f), 0.18f, 0.20f, 0.24f, 10);

            // Long oak kitchen prep counters, overhead dish shelves, wine barrels & pantry shelving!
            m.Mahogany[5].AddBox(new Vector3(cx + 21.60f, y0 + 0.48f, cz - 17.45f), new Vector3(5.60f, 0.96f, 1.05f));
            m.Marble.AddBox(new Vector3(cx + 21.60f, y0 + 1.00f, cz - 17.45f), new Vector3(5.76f, 0.08f, 1.16f));
            m.Brass.AddTaperedCylinder(new Vector3(cx + 20.60f, y0 + 1.04f, cz - 17.45f), 0.22f, 0.20f, 0.32f, 10);
            m.Brass.AddTaperedCylinder(new Vector3(cx + 22.00f, y0 + 1.04f, cz - 17.45f), 0.18f, 0.16f, 0.26f, 10);
            m.CreamFabric.AddVerticalCylinder(new Vector3(cx + 23.40f, y0 + 1.04f, cz - 17.45f), 0.26f, 0.16f, 10);
            AddBookshelfUnit(m.Mahogany[5], m.MahoganyDark, m.CreamFabric, m.Brass, m.Terracotta, m.Brass, new Vector3(cx + 36.42f, y0, cz - 21.80f), Vector3.left, 4.40f, 2.75f);
            AddBookshelfUnit(m.Mahogany[5], m.MahoganyDark, m.CreamFabric, m.Terracotta, m.Brass, m.Brass, new Vector3(cx + 36.42f, y0, cz - 34.40f), Vector3.left, 4.40f, 2.75f);
            // Wine & pantry oak casks along the South-West kitchen wall + South counter!
            m.MahoganyDark.AddBox(new Vector3(cx + 25.40f, y0 + 0.48f, cz - 38.30f), new Vector3(7.60f, 0.96f, 1.05f));
            m.Marble.AddBox(new Vector3(cx + 25.40f, y0 + 1.00f, cz - 38.30f), new Vector3(7.76f, 0.08f, 1.16f));
            for (int b = 0; b < 3; b++)
            {
                Vector3 cask = new Vector3(cx + 17.40f, y0, cz - 34.20f - b * 1.45f);
                m.Mahogany[5].AddTaperedCylinder(cask, 0.44f, 0.48f, 0.56f, 10);
                m.Mahogany[5].AddTaperedCylinder(cask + Vector3.up * 0.56f, 0.48f, 0.44f, 0.56f, 10);
                m.Brass.AddVerticalCylinder(cask + Vector3.up * 0.28f, 0.49f, 0.05f, 10);
                m.Brass.AddVerticalCylinder(cask + Vector3.up * 0.80f, 0.49f, 0.05f, 10);
            }
            // Servants' Wooden Dining Table & Twin Benches in the SE kitchen alcove (matches nav [+30.08..+33.92, -34.56..-32.00]!).
            Vector3 sTab = new Vector3(cx + 32.00f, y0, cz - 33.28f);
            AddCoffeeTable(m.Mahogany[5], m.MahoganyDark, m.CreamFabric, m.Brass, sTab, 3.20f, 1.45f, 0.78f, addTeaSet: true);
            for (int bs = -1; bs <= 1; bs += 2)
                m.Mahogany[5].AddBox(sTab + new Vector3(0f, 0.42f, bs * 1.02f), new Vector3(2.85f, 0.08f, 0.38f));

            // --- KOHAKU'S JAPANESE TATAMI TEA ANNEX (lx ∈ [+37.12, +56.96], lz ∈ [-39.04, -16.64]) ---
            // Low polished mahogany chabudai tea table (matches nav obstacle lx ∈ [+46.08, +48.64], lz ∈ [-29.44, -26.88]) + cast-iron tetsubin + matcha cups + 4 crimson zabuton cushions!
            Vector3 chab = new Vector3(cx + 47.36f, y0, cz - 28.16f);
            AddCoffeeTable(m.Mahogany[5], m.MahoganyDark, m.CreamFabric, m.Brass, chab, 2.15f, 2.15f, 0.42f, addTeaSet: false);
            m.MahoganyDark.AddBox(chab + Vector3.up * 0.43f, new Vector3(0.78f, 0.025f, 0.58f)); // lacquered tray
            m.PianoBlack.AddTaperedCylinder(chab + new Vector3(-0.14f, 0.44f, 0f), 0.13f, 0.10f, 0.15f, 10); // Japanese cast-iron tetsubin kettle
            m.BooksGreen.AddVerticalCylinder(chab + new Vector3(0.18f, 0.44f, -0.12f), 0.055f, 0.08f, 8); // green ceramic matcha cups
            m.BooksGreen.AddVerticalCylinder(chab + new Vector3(0.18f, 0.44f, 0.12f), 0.055f, 0.08f, 8);
            m.CreamFabric.AddVerticalCylinder(chab + new Vector3(0.02f, 0.44f, 0.20f), 0.06f, 0.04f, 8); // wagashi sweet plate
            for (int z = -1; z <= 1; z += 2)
            {
                m.CarpetRed[5].AddBox(chab + new Vector3(z * 1.55f, 0.05f, 0f), new Vector3(0.68f, 0.10f, 0.72f));
                m.CarpetRed[5].AddBox(chab + new Vector3(0f, 0.05f, z * 1.55f), new Vector3(0.72f, 0.10f, 0.68f));
            }
            // Traditional Japanese translucent Shoji lattice privacy screens + low fuzukue calligraphy desk & andon corner lanterns!
            AddShojiScreen(m.MahoganyDark, m.ShojiPaper, new Vector3(cx + 40.80f, y0, cz - 20.60f), yawDeg: 28f, width: 3.40f, height: 2.15f);
            AddShojiScreen(m.MahoganyDark, m.ShojiPaper, new Vector3(cx + 40.80f, y0, cz - 35.40f), yawDeg: -28f, width: 3.40f, height: 2.15f);
            // Low Japanese lacquered fuzukue writing desk with scroll, zabuton & warm andon lantern on the South tatami flank!
            Vector3 fuz = new Vector3(cx + 47.36f, y0, cz - 35.20f);
            AddCoffeeTable(m.MahoganyDark, m.MahoganyDark, m.CreamFabric, m.Brass, fuz, 2.00f, 0.95f, 0.38f, addTeaSet: false);
            m.CreamFabric.AddBox(fuz + new Vector3(0f, 0.40f, 0f), new Vector3(0.85f, 0.015f, 0.45f)); // calligraphy paper scroll
            m.CarpetRed[5].AddBox(fuz + new Vector3(0f, 0.05f, 0.92f), new Vector3(0.74f, 0.10f, 0.68f));
            Vector3 fuzLantern = fuz + new Vector3(1.55f, 0f, 0f);
            m.MahoganyDark.AddBox(fuzLantern + Vector3.up * 0.08f, new Vector3(0.42f, 0.16f, 0.42f));
            m.ShojiPaper.AddBox(fuzLantern + Vector3.up * 0.52f, new Vector3(0.28f, 0.70f, 0.28f));
            m.MahoganyDark.AddBox(fuzLantern + Vector3.up * 0.90f, new Vector3(0.38f, 0.08f, 0.38f));

            // Traditional Elevated Japanese Tokonoma Alcove against East wall + authentic vertical kakejiku calligraphy scroll + ikebana!
            m.MahoganyDark.AddBox(new Vector3(cx + 56.25f, y0 + 0.12f, cz - 28.16f), new Vector3(1.30f, 0.24f, 5.40f));
            Vector3 scr = new Vector3(cx + 56.90f, y0 + 2.05f, cz - 28.16f);
            m.CarpetGold.AddBox(scr, new Vector3(0.03f, 2.15f, 1.10f)); // silk brocade border
            m.CreamFabric.AddBox(scr + Vector3.left * 0.02f, new Vector3(0.02f, 1.56f, 0.78f)); // washi calligraphy paper
            m.MahoganyDark.AddBox(scr + new Vector3(-0.035f, 0.30f, 0f), new Vector3(0.015f, 0.34f, 0.10f), yawDeg: 0f, tiltDegX: 12f); // sumi ink brush stroke
            m.MahoganyDark.AddBox(scr + new Vector3(-0.035f, -0.12f, 0.06f), new Vector3(0.015f, 0.32f, 0.10f), yawDeg: 0f, tiltDegX: -16f);
            m.BooksRed.AddBox(scr + new Vector3(-0.035f, -0.54f, -0.18f), new Vector3(0.015f, 0.11f, 0.11f)); // crimson hanko seal!
            m.MahoganyDark.AddBox(scr + new Vector3(-0.02f, 1.09f, 0f), new Vector3(0.07f, 0.07f, 1.24f)); // top roller rod
            m.MahoganyDark.AddBox(scr + new Vector3(-0.02f, -1.09f, 0f), new Vector3(0.08f, 0.08f, 1.28f)); // weighted bottom roller rod!
            AddPottedPalm(m.MahoganyDark, m.MahoganyDark, m.Foliage, new Vector3(cx + 56.20f, y0 + 0.24f, cz - 26.20f));
            m.RoseBush.AddBox(new Vector3(cx + 56.20f, y0 + 0.56f, cz - 30.00f), new Vector3(0.56f, 0.62f, 0.56f)); // Ikebana arrangement!
            m.CreamFabric.AddTaperedCylinder(new Vector3(cx + 56.20f, y0 + 0.24f, cz - 30.00f), 0.14f, 0.20f, 0.34f, 10);

            // Lacquered Japanese tansu tea chests along North & South engawa + gilded multi-panel folding byobu screen!
            m.MahoganyDark.AddBox(new Vector3(cx + 42.20f, y0 + 0.62f, cz - 17.45f), new Vector3(3.60f, 1.24f, 0.86f));
            m.Brass.AddBox(new Vector3(cx + 42.20f, y0 + 0.62f, cz - 17.90f), new Vector3(3.00f, 0.08f, 0.04f));
            m.MahoganyDark.AddBox(new Vector3(cx + 47.40f, y0 + 0.42f, cz - 38.30f), new Vector3(4.20f, 0.84f, 0.82f));
            m.Brass.AddBox(new Vector3(cx + 47.40f, y0 + 0.42f, cz - 37.88f), new Vector3(3.60f, 0.07f, 0.04f));
            // Seamless 3-panel gilded Japanese folding byobu screen in accordion fold (zero gaps between hinged panels!)
            Vector3 byoCur = new Vector3(cx + 52.65f, y0, cz - 17.70f);
            float[] byoYaws = { 16f, -26f, 22f };
            const float byoPanelW = 0.96f;
            for (int bp = 0; bp < byoYaws.Length; bp++)
            {
                float yaw = byoYaws[bp];
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                Vector3 mid = byoCur + dir * (byoPanelW * 0.5f) + Vector3.up * 1.02f;
                m.CarpetGold.AddBox(mid, new Vector3(byoPanelW - 0.06f, 1.92f, 0.055f), yawDeg: yaw);
                m.MahoganyDark.AddBox(mid + Vector3.up * 0.98f, new Vector3(byoPanelW, 0.07f, 0.08f), yawDeg: yaw);
                m.MahoganyDark.AddBox(mid - Vector3.up * 0.98f, new Vector3(byoPanelW, 0.07f, 0.08f), yawDeg: yaw);
                m.MahoganyDark.AddVerticalCylinder(byoCur + Vector3.up * 0.02f, 0.042f, 2.00f, 6);
                byoCur += dir * byoPanelW;
            }
            m.MahoganyDark.AddVerticalCylinder(byoCur + Vector3.up * 0.02f, 0.042f, 2.00f, 6);
            // Warm paper andon floor lanterns flanking the tokonoma & tatami corners!
            float[] andonZs = { -24.80f, -31.50f };
            for (int s = 0; s < andonZs.Length; s++)
            {
                Vector3 an = new Vector3(cx + 55.85f, y0, cz + andonZs[s]);
                m.MahoganyDark.AddBox(an + Vector3.up * 0.08f, new Vector3(0.46f, 0.16f, 0.46f));
                m.ShojiPaper.AddBox(an + Vector3.up * 0.56f, new Vector3(0.32f, 0.76f, 0.32f));
                m.MahoganyDark.AddBox(an + Vector3.up * 0.98f, new Vector3(0.42f, 0.08f, 0.42f));
            }
            // Warm glowing translucent Japanese washi shoji windows along the East wall (NO blinding BulbGlow!).
            AddMultiPaneWindow(m.Mahogany[5], m.ShojiPaper, new Vector3(cx + 56.92f, y0 + 1.95f, cz - 21.50f), Vector3.left, 3.20f, 2.30f, cols: 6, rows: 5);
            AddMultiPaneWindow(m.Mahogany[5], m.ShojiPaper, new Vector3(cx + 56.92f, y0 + 1.95f, cz - 34.40f), Vector3.left, 3.20f, 2.30f, cols: 6, rows: 5);

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_ballroom_e", Pos = new Vector3(cx - 26.80f, y0 + 6.40f, cz - 27.84f), Color = new Color(1.00f, 0.90f, 0.70f), Range = 24.0f, Intensity = 13.0f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_ballroom_w", Pos = new Vector3(cx - 45.20f, y0 + 6.40f, cz - 27.84f), Color = new Color(1.00f, 0.90f, 0.70f), Range = 24.0f, Intensity = 13.0f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_kitchen", Pos = new Vector3(cx + 26.88f, y0 + 5.60f, cz - 27.84f), Color = new Color(1.00f, 0.93f, 0.80f), Range = 22.0f, Intensity = 12.5f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_tatami", Pos = new Vector3(cx + 47.36f, y0 + 5.20f, cz - 28.16f), Color = new Color(1.00f, 0.84f, 0.56f), Range = 22.0f, Intensity = 13.5f });
        }

        // =========================================================================
        // 11. FURNITURE & PROP HELPERS
        // =========================================================================

        static void AddGrandPiano(FuyukiMeshGen black, FuyukiMeshGen keys, FuyukiMeshGen brass, Vector3 basePos)
        {
            black.AddBox(basePos + new Vector3(0f, 0.92f, 0f), new Vector3(1.85f, 0.34f, 2.35f));
            black.AddTaperedCylinder(basePos + new Vector3(-0.35f, 0.75f, 1.05f), 0.86f, 0.86f, 0.34f, 12);
            black.AddBox(basePos + new Vector3(0.08f, 1.48f, 0.10f), new Vector3(1.75f, 0.06f, 2.25f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: -26f);
            brass.AddRod(basePos + new Vector3(0.70f, 1.08f, 0.10f), basePos + new Vector3(0.74f, 1.82f, 0.10f), 0.022f, 6);
            keys.AddBox(basePos + new Vector3(1.02f, 0.86f, -0.15f), new Vector3(0.32f, 0.08f, 1.48f));
            black.AddVerticalCylinder(basePos + new Vector3(0.72f, 0f, -0.95f), 0.075f, 0.78f, 8);
            black.AddVerticalCylinder(basePos + new Vector3(0.72f, 0f, 0.85f), 0.075f, 0.78f, 8);
            black.AddVerticalCylinder(basePos + new Vector3(-0.65f, 0f, 1.35f), 0.075f, 0.78f, 8);
            brass.AddBox(basePos + new Vector3(0.55f, 0.18f, -0.15f), new Vector3(0.14f, 0.36f, 0.28f));
            black.AddBox(basePos + new Vector3(1.62f, 0.52f, -0.15f), new Vector3(0.46f, 0.08f, 0.96f));
            for (int s = -1; s <= 1; s += 2)
                black.AddBox(basePos + new Vector3(1.62f, 0.25f, -0.15f + s * 0.40f), new Vector3(0.38f, 0.50f, 0.07f));
        }

        static void AddFloorCandelabra(FuyukiMeshGen brass, FuyukiMeshGen bulbs, Vector3 basePos)
        {
            brass.AddTaperedCylinder(basePos, 0.26f, 0.08f, 0.18f, 10);
            brass.AddVerticalCylinder(basePos + Vector3.up * 0.18f, 0.036f, 1.56f, 8);
            Vector3 top = basePos + Vector3.up * 1.74f;
            AddGlobe(bulbs, top + Vector3.up * 0.14f, 0.095f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 armEnd = top + new Vector3(Mathf.Cos(a) * 0.28f, -0.02f, Mathf.Sin(a) * 0.28f);
                brass.AddRod(top + Vector3.down * 0.18f, armEnd, 0.018f, 6);
                AddGlobe(bulbs, armEnd + Vector3.up * 0.10f, 0.078f);
            }
        }

        static void AddBankerDeskLamp(FuyukiMeshGen brass, FuyukiMeshGen shade, FuyukiMeshGen bulbs, Vector3 basePos)
        {
            brass.AddTaperedCylinder(basePos, 0.11f, 0.045f, 0.06f, 10);
            brass.AddVerticalCylinder(basePos + Vector3.up * 0.06f, 0.022f, 0.28f, 8);
            shade.AddBox(basePos + Vector3.up * 0.36f, new Vector3(0.34f, 0.13f, 0.20f));
            brass.AddBox(basePos + Vector3.up * 0.43f, new Vector3(0.36f, 0.02f, 0.06f));
            AddGlobe(bulbs, basePos + Vector3.up * 0.30f, 0.06f);
        }

        static void AddGlobeStand(FuyukiMeshGen wood, FuyukiMeshGen brass, FuyukiMeshGen globeMat, Vector3 basePos)
        {
            wood.AddTaperedCylinder(basePos, 0.30f, 0.09f, 0.14f, 10);
            wood.AddVerticalCylinder(basePos + Vector3.up * 0.14f, 0.048f, 0.62f, 8);
            AddHorizontalRing(brass, basePos + Vector3.up * 1.06f, 0.35f, 0.04f, 0.04f, 14);
            AddGlobe(globeMat, basePos + Vector3.up * 1.06f, 0.29f);
        }

        static void AddBistroSet(FuyukiMeshGen iron, FuyukiMeshGen marble, FuyukiMeshGen cushion, Vector3 center)
        {
            iron.AddTaperedCylinder(center, 0.24f, 0.06f, 0.12f, 8);
            iron.AddVerticalCylinder(center + Vector3.up * 0.12f, 0.04f, 0.66f, 8);
            marble.AddVerticalCylinder(center + Vector3.up * 0.78f, 0.54f, 0.05f, 14);
            for (int s = -1; s <= 1; s += 2)
                AddDiningChair(iron, iron, cushion, center + new Vector3(s * 0.82f, 0f, 0f), facingX: -s);
        }

        static void AddShojiScreen(FuyukiMeshGen darkWood, FuyukiMeshGen paper, Vector3 basePos, float yawDeg, float width, float height)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 right = rot * Vector3.right;
            paper.AddBox(basePos + Vector3.up * (height * 0.5f), new Vector3(width - 0.12f, height - 0.14f, 0.035f), yawDeg: yawDeg);
            darkWood.AddBox(basePos + Vector3.up * (height - 0.04f), new Vector3(width, 0.08f, 0.075f), yawDeg: yawDeg);
            darkWood.AddBox(basePos + Vector3.up * 0.18f, new Vector3(width, 0.36f, 0.075f), yawDeg: yawDeg);
            for (int s = -1; s <= 1; s += 2)
                darkWood.AddBox(basePos + Vector3.up * (height * 0.5f) + right * (s * (width * 0.5f - 0.04f)), new Vector3(0.08f, height, 0.075f), yawDeg: yawDeg);
            // Crisp Japanese kumiko lattice bars!
            const int Cols = 5, Rows = 4;
            for (int c = 1; c < Cols; c++)
                darkWood.AddBox(basePos + Vector3.up * (height * 0.55f) + right * (-width * 0.5f + width * (c / (float)Cols)), new Vector3(0.032f, height - 0.36f, 0.055f), yawDeg: yawDeg);
            for (int r = 1; r <= Rows; r++)
                darkWood.AddBox(basePos + Vector3.up * (0.36f + (height - 0.44f) * (r / (float)(Rows + 1))), new Vector3(width - 0.10f, 0.030f, 0.055f), yawDeg: yawDeg);
        }

        static void AddCoffeeTable(FuyukiMeshGen wood, FuyukiMeshGen darkWood, FuyukiMeshGen porcelain, FuyukiMeshGen brass, Vector3 basePos, float w, float d, float h, bool addTeaSet)
        {
            wood.AddBox(basePos + Vector3.up * (h - 0.03f), new Vector3(w, 0.06f, d));
            darkWood.AddBox(basePos + Vector3.up * (h - 0.09f), new Vector3(w - 0.10f, 0.07f, d - 0.10f));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    darkWood.AddBox(basePos + new Vector3(sx * (w * 0.5f - 0.09f), (h - 0.06f) * 0.5f, sz * (d * 0.5f - 0.09f)), new Vector3(0.08f, h - 0.06f, 0.08f));
            if (addTeaSet)
            {
                brass.AddBox(basePos + Vector3.up * (h + 0.01f), new Vector3(0.56f, 0.02f, 0.42f));
                porcelain.AddTaperedCylinder(basePos + new Vector3(-0.10f, h + 0.02f, 0f), 0.075f, 0.095f, 0.16f, 8);
                porcelain.AddVerticalCylinder(basePos + new Vector3(0.13f, h + 0.02f, 0.09f), 0.048f, 0.07f, 8);
                porcelain.AddVerticalCylinder(basePos + new Vector3(0.13f, h + 0.02f, -0.09f), 0.048f, 0.07f, 8);
            }
        }

        static void AddDiningChair(FuyukiMeshGen wood, FuyukiMeshGen darkWood, FuyukiMeshGen cushion, Vector3 basePos, float facingX)
        {
            AddChairYaw(wood, darkWood, cushion, basePos, facingX >= 0f ? 90f : -90f);
        }

        static void AddChairYaw(FuyukiMeshGen wood, FuyukiMeshGen darkWood, FuyukiMeshGen cushion, Vector3 basePos, float yawDeg)
        {
            const float seatY = 0.46f;
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            darkWood.AddBox(basePos + Vector3.up * seatY, new Vector3(0.48f, 0.06f, 0.48f), yawDeg: yawDeg);
            cushion.AddBox(basePos + Vector3.up * (seatY + 0.045f), new Vector3(0.42f, 0.05f, 0.42f), yawDeg: yawDeg);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    darkWood.AddBox(basePos + right * (sx * 0.19f) + fwd * (sz * 0.19f) + Vector3.up * (seatY * 0.5f), new Vector3(0.055f, seatY, 0.055f), yawDeg: yawDeg);
            wood.AddBox(basePos - fwd * 0.21f + Vector3.up * (seatY + 0.34f), new Vector3(0.46f, 0.66f, 0.065f), yawDeg: yawDeg);
            cushion.AddBox(basePos - fwd * 0.18f + Vector3.up * (seatY + 0.35f), new Vector3(0.34f, 0.46f, 0.04f), yawDeg: yawDeg);
        }

        static void AddBookshelfUnit(FuyukiMeshGen wood, FuyukiMeshGen darkWood, FuyukiMeshGen booksR, FuyukiMeshGen booksB, FuyukiMeshGen booksG, FuyukiMeshGen brass, Vector3 baseCenter, Vector3 normal, float width, float height)
        {
            float yaw = Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            float depth = 0.48f;
            Vector3 c = baseCenter + normal * (depth * 0.5f);
            darkWood.AddBox(c + Vector3.up * (height * 0.5f) - normal * (depth * 0.42f), new Vector3(width, height, 0.08f), yawDeg: yaw);
            darkWood.AddBox(c + Vector3.up * 0.10f, new Vector3(width + 0.08f, 0.20f, depth + 0.06f), yawDeg: yaw);
            darkWood.AddBox(c + Vector3.up * (height - 0.08f), new Vector3(width + 0.14f, 0.16f, depth + 0.12f), yawDeg: yaw);
            for (int s = -1; s <= 1; s += 2)
                wood.AddBox(c + Vector3.up * (height * 0.5f) + right * (s * (width * 0.5f - 0.05f)), new Vector3(0.10f, height, depth), yawDeg: yaw);

            const int Shelves = 5;
            float shelfStep = (height - 0.40f) / Shelves;
            int clusters = Mathf.Max(4, Mathf.RoundToInt(width * 2f));
            float clusterW = (width - 0.26f) / clusters;
            for (int sh = 0; sh < Shelves; sh++)
            {
                float sy = 0.24f + sh * shelfStep;
                wood.AddBox(c + Vector3.up * sy, new Vector3(width - 0.14f, 0.05f, depth - 0.04f), yawDeg: yaw);
                for (int k = 0; k < clusters; k++)
                {
                    float ox = -(width - 0.26f) * 0.5f + (k + 0.5f) * clusterW;
                    int pick = (sh * 5 + k * 3) % 3;
                    var bk = pick == 0 ? booksR : (pick == 1 ? booksB : booksG);
                    float bh = shelfStep * (0.64f + 0.18f * FuyukiDistrictUtils.Hash01(sh * 29 + k * 13 + 7));
                    bk.AddBox(c + Vector3.up * (sy + 0.025f + bh * 0.5f) + right * ox + normal * 0.02f, new Vector3(clusterW - 0.03f, bh, depth * 0.62f), yawDeg: yaw);
                    if ((sh + k) % 3 == 0)
                        brass.AddBox(c + Vector3.up * (sy + 0.025f + bh * 0.55f) + right * ox + normal * (depth * 0.34f), new Vector3(clusterW * 0.60f, 0.028f, 0.02f), yawDeg: yaw);
                }
            }
        }

        static void AddGrandfatherClock(FuyukiMeshGen wood, FuyukiMeshGen darkWood, FuyukiMeshGen dial, FuyukiMeshGen brass, Vector3 basePos)
        {
            darkWood.AddBox(basePos + Vector3.up * 0.32f, new Vector3(0.68f, 0.64f, 0.48f));
            wood.AddBox(basePos + Vector3.up * 1.18f, new Vector3(0.52f, 1.12f, 0.38f));
            darkWood.AddBox(basePos + Vector3.up * 1.98f, new Vector3(0.66f, 0.58f, 0.46f));
            darkWood.AddBox(basePos + Vector3.up * 2.34f, new Vector3(0.74f, 0.14f, 0.52f));
            // Decorative baroque pediment crest & brass finial crowning the grandfather clock (matching Ref 4!).
            darkWood.AddBox(basePos + Vector3.up * 2.48f, new Vector3(0.50f, 0.14f, 0.44f));
            AddGlobe(brass, basePos + Vector3.up * 2.62f, 0.065f);
            brass.AddVerticalCylinder(basePos + new Vector3(0f, 0.92f, -0.20f), 0.015f, 0.62f, 6);
            brass.AddBox(basePos + new Vector3(0f, 0.90f, -0.21f), new Vector3(0.16f, 0.16f, 0.05f));
            brass.AddBox(basePos + new Vector3(0f, 1.98f, -0.23f), new Vector3(0.44f, 0.44f, 0.04f));
            dial.AddBox(basePos + new Vector3(0f, 1.98f, -0.25f), new Vector3(0.36f, 0.36f, 0.03f));
            // Classic dark clock hands (10:10 iconic pose) so it reads instantly as an antique clock face!
            darkWood.AddBox(basePos + new Vector3(-0.045f, 2.02f, -0.27f), new Vector3(0.12f, 0.022f, 0.014f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: -32f);
            darkWood.AddBox(basePos + new Vector3(0.055f, 2.03f, -0.27f), new Vector3(0.15f, 0.018f, 0.014f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: 38f);
        }

        static void AddParlorSofa(FuyukiMeshGen wood, FuyukiMeshGen fabric, FuyukiMeshGen accent, Vector3 basePos, float yawDeg, float width)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 right = rot * Vector3.right, back = rot * Vector3.back;
            wood.AddBox(basePos + Vector3.up * 0.12f, new Vector3(width, 0.18f, 0.84f), yawDeg: yawDeg);
            fabric.AddBox(basePos + Vector3.up * 0.34f, new Vector3(width - 0.10f, 0.28f, 0.78f), yawDeg: yawDeg);
            fabric.AddBox(basePos + Vector3.up * 0.68f + back * 0.28f, new Vector3(width - 0.10f, 0.58f, 0.22f), yawDeg: yawDeg);
            for (int arm = -1; arm <= 1; arm += 2)
                fabric.AddBox(basePos + Vector3.up * 0.52f + right * (arm * (width * 0.5f - 0.10f)), new Vector3(0.20f, 0.44f, 0.80f), yawDeg: yawDeg);
            accent.AddBox(basePos + Vector3.up * 0.60f + right * (width * 0.22f) + back * 0.08f, new Vector3(0.36f, 0.32f, 0.18f), yawDeg: yawDeg - 14f, tiltDegX: 12f);
            accent.AddBox(basePos + Vector3.up * 0.60f - right * (width * 0.22f) + back * 0.08f, new Vector3(0.36f, 0.32f, 0.18f), yawDeg: yawDeg + 14f, tiltDegX: 12f);
        }

        static void AddStandingFloorLamp(FuyukiMeshGen brass, FuyukiMeshGen shade, FuyukiMeshGen bulbs, Vector3 lampPos)
        {
            brass.AddTaperedCylinder(lampPos, 0.18f, 0.05f, 0.12f, 10);
            brass.AddVerticalCylinder(lampPos + Vector3.up * 0.12f, 0.024f, 1.38f, 8);
            shade.AddTaperedCylinder(lampPos + Vector3.up * 1.32f, 0.28f, 0.16f, 0.38f, 12);
            AddGlobe(bulbs, lampPos + Vector3.up * 1.46f, 0.11f);
        }

        static void AddPottedPalm(FuyukiMeshGen pot, FuyukiMeshGen soil, FuyukiMeshGen foliage, Vector3 potPos)
        {
            pot.AddTaperedCylinder(potPos, 0.18f, 0.27f, 0.50f, 10);
            soil.AddVerticalCylinder(potPos + Vector3.up * 0.46f, 0.23f, 0.04f, 10);
            // Lush 2-tier arching tropical palm fronds (wide botanical leaf blades instead of thin bare twigs!).
            Vector3 crown = potPos + Vector3.up * 0.48f;
            for (int f = 0; f < 8; f++)
            {
                float a = f * Mathf.PI * 2f / 8f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float yaw = Mathf.Atan2(ca, sa) * Mathf.Rad2Deg;
                // Lower arching frond tier
                Vector3 mid = crown + new Vector3(ca * 0.30f, 0.42f, sa * 0.30f);
                Vector3 tip = crown + new Vector3(ca * 0.64f, 0.50f + (f % 2) * 0.12f, sa * 0.64f);
                foliage.AddRod(crown, mid, 0.032f, 5);
                foliage.AddBox((mid + tip) * 0.5f, new Vector3(0.24f, 0.045f, 0.46f), yawDeg: yaw, tiltDegX: 22f);
            }
            for (int f = 0; f < 5; f++)
            {
                float a = (f + 0.5f) * Mathf.PI * 2f / 5f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float yaw = Mathf.Atan2(ca, sa) * Mathf.Rad2Deg;
                // Upper upright lush crown fronds
                Vector3 mid = crown + new Vector3(ca * 0.18f, 0.66f, sa * 0.18f);
                Vector3 tip = crown + new Vector3(ca * 0.42f, 0.98f, sa * 0.42f);
                foliage.AddRod(crown, mid, 0.028f, 5);
                foliage.AddBox((mid + tip) * 0.5f, new Vector3(0.22f, 0.045f, 0.44f), yawDeg: yaw, tiltDegX: -28f);
            }
        }
    }
}
