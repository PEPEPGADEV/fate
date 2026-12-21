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
            float midWallH = 4.60f;
            float outerH = 5.60f;

            // Floors: polished parquet in West Parlor (-39.04..-16.64) & sunlit checkered marble in West Conservatory (-56.96..-39.68).
            m.Parquet[2].AddBox(new Vector3(cx - 27.84f, y0 - 0.14f, cz - 3.84f), new Vector3(23.00f, 0.28f, 25.00f));
            m.CheckeredMarble.AddBox(new Vector3(cx - 48.32f, y0 - 0.14f, cz - 3.84f), new Vector3(18.00f, 0.28f, 25.00f));

            // Outer West Wall (-57.28 m) along Conservatory (-16.00..+8.96 m) + tall glass Conservatory windows!
            m.Plaster[2].AddBox(new Vector3(cx - 57.28f, y0 + outerH * 0.5f, cz - 3.52f), new Vector3(0.64f, outerH, 25.60f));
            m.MahoganyDark.AddBox(new Vector3(cx - 57.28f, y0 + outerH + 0.05f, cz - 3.52f), new Vector3(0.74f, 0.10f, 25.68f));
            float[] consWinZs = { -12.0f, -6.5f, -1.0f, 4.5f };
            for (int i = 0; i < consWinZs.Length; i++)
                AddMultiPaneWindow(m.Trim[2], m.WindowGlass, new Vector3(cx - 56.94f, y0 + 2.55f, cz + consWinZs[i]), Vector3.right, 3.60f, 3.30f, cols: 6, rows: 6);

            // Dividing walls with REAL SWINGING DOORS:
            // - Parlor <-> Conservatory (lx = -39.36 m, doors at -10.88 & +3.20)
            AddSegmentedWallZ(m, cx, cz, -39.36f, -16.00f, 8.32f, y0, y0 + midWallH, new[] { (-10.88f, 2.56f), (3.20f, 2.56f) });
            // - Mid West <-> SW Ballroom (lz = -16.32 m, doors at -48.64 & -28.16)
            AddSegmentedWallX(m, cx, cz, -56.96f, -16.64f, -16.32f, y0, y0 + midWallH, new[] { (-48.64f, 2.56f), (-28.16f, 2.56f) });
            // - Mid West <-> NW Stairwell Hallway (lz = +8.64 m, doors at -48.64 & -35.20)
            AddSegmentedWallX(m, cx, cz, -56.96f, -16.64f, 8.64f, y0, y0 + midWallH, new[] { (-48.64f, 2.56f), (-35.20f, 2.56f) });

            // --- GRAND TOHNO PARLOR (lx ∈ [-39.04, -16.64], lz ∈ [-16.00, +8.32]) ---
            AddFramedCarpet(m.CarpetRed[2], m.CarpetGold, cx, cz, -36.50f, -19.00f, -13.60f, 5.80f, y0, borderW: 0.24f);

            // Monumental Carrara Marble Fireplace centered against lx = -39.04 m, lz = -3.84 m (nav hearth [-39.04..-37.12, -5.76..-1.92]).
            float fpX = cx - 39.04f;
            float fpZ = cz - 3.84f;
            m.Marble.AddBox(new Vector3(fpX + 0.78f, y0 + 0.10f, fpZ), new Vector3(1.56f, 0.20f, 3.60f));
            for (int s = -1; s <= 1; s += 2)
            {
                m.Marble.AddBox(new Vector3(fpX + 0.54f, y0 + 1.05f, fpZ + s * 1.24f), new Vector3(1.08f, 1.80f, 0.56f));
                m.Brass.AddBox(new Vector3(fpX + 1.08f, y0 + 1.05f, fpZ + s * 1.24f), new Vector3(0.06f, 1.35f, 0.26f));
            }
            m.Marble.AddBox(new Vector3(fpX + 0.60f, y0 + 2.08f, fpZ), new Vector3(1.20f, 0.28f, 3.55f));
            m.Marble.AddBox(new Vector3(fpX + 0.68f, y0 + 2.26f, fpZ), new Vector3(1.36f, 0.12f, 3.74f));
            m.Plaster[2].AddBox(new Vector3(fpX + 0.42f, y0 + 3.45f, fpZ), new Vector3(0.84f, 2.35f, 2.90f));
            m.SlateSkirt.AddBox(new Vector3(fpX + 0.22f, y0 + 0.88f, fpZ), new Vector3(0.44f, 1.48f, 1.88f));
            m.FireEmber.AddBox(new Vector3(fpX + 0.48f, y0 + 0.34f, fpZ), new Vector3(0.56f, 0.26f, 1.36f));
            m.FireEmber.AddBox(new Vector3(fpX + 0.46f, y0 + 0.56f, fpZ - 0.22f), new Vector3(0.28f, 0.36f, 0.30f), yawDeg: 22f);
            m.FireEmber.AddBox(new Vector3(fpX + 0.48f, y0 + 0.62f, fpZ + 0.24f), new Vector3(0.26f, 0.42f, 0.26f), yawDeg: -16f);
            m.Brass.AddBox(new Vector3(fpX + 1.32f, y0 + 0.26f, fpZ), new Vector3(0.07f, 0.18f, 2.45f));
            // Mantel clock, twin candlesticks & gilded Baroque painting above the fireplace!
            m.MahoganyDark.AddBox(new Vector3(fpX + 0.72f, y0 + 2.48f, fpZ), new Vector3(0.28f, 0.36f, 0.56f));
            m.CreamFabric.AddBox(new Vector3(fpX + 0.87f, y0 + 2.50f, fpZ), new Vector3(0.03f, 0.22f, 0.22f));
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 cs = new Vector3(fpX + 0.76f, y0 + 2.32f, fpZ + s * 1.25f);
                m.Brass.AddTaperedCylinder(cs, 0.09f, 0.035f, 0.34f, 8);
                AddGlobe(m.BulbGlow, cs + Vector3.up * 0.42f, 0.075f);
            }
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(fpX + 0.86f, y0 + 3.55f, fpZ), Vector3.right, 1.95f, 1.35f);

            // Central Victorian tea table (matches nav obstacle lx ∈ [-29.44, -26.88], lz ∈ [-5.12, -2.56]).
            AddCoffeeTable(m.Mahogany[2], m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx - 28.16f, y0, cz - 3.84f), 2.15f, 2.15f, 0.60f, addTeaSet: true);

            // Perimeter parlor sofas, credenzas, portraits, standing lamps, bookshelves & potted palms along safe wall margins!
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, new Vector3(cx - 21.80f, y0, cz - 15.10f), yawDeg: 0f, width: 3.10f);
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, new Vector3(cx - 33.40f, y0, cz - 15.10f), yawDeg: 0f, width: 3.10f);
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, new Vector3(cx - 23.20f, y0, cz + 7.40f), yawDeg: 180f, width: 3.10f);
            AddParlorSofa(m.Mahogany[2], m.CreamFabric, m.Terracotta, new Vector3(cx - 29.80f, y0, cz + 7.40f), yawDeg: 180f, width: 2.80f);
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 19.70f, y0, cz - 15.05f));
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 35.60f, y0, cz - 15.05f));
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 20.90f, y0, cz + 7.40f));
            AddBookshelfUnit(m.Mahogany[2], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 16.70f, y0, cz - 2.60f), Vector3.left, 3.40f, 3.20f);
            AddBookshelfUnit(m.Mahogany[2], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 16.70f, y0, cz + 2.60f), Vector3.left, 3.40f, 3.20f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 23.20f, y0 + 2.65f, cz + 8.30f), Vector3.back, 2.40f, 1.45f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 29.80f, y0 + 2.65f, cz + 8.30f), Vector3.back, 2.10f, 1.35f);
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 17.50f, y0, cz + 7.50f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 38.20f, y0, cz + 7.50f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 38.20f, y0, cz - 15.10f));

            // --- WEST SUNROOM GLASS CONSERVATORY (lx ∈ [-56.96, -39.68], lz ∈ [-16.00, +8.32]) ---
            // Central octagonal botanical palm planter island (matches nav obstacle lx ∈ [-49.92, -46.72], lz ∈ [-5.76, -1.92]).
            Vector3 island = new Vector3(cx - 48.32f, y0, cz - 3.84f);
            m.Marble.AddBox(island + Vector3.up * 0.28f, new Vector3(2.90f, 0.56f, 3.50f));
            m.MahoganyDark.AddBox(island + Vector3.up * 0.52f, new Vector3(2.50f, 0.14f, 3.10f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, island + new Vector3(0f, 0.50f, -0.85f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, island + new Vector3(0f, 0.50f, 0.85f));
            m.RoseBush.AddBox(island + Vector3.up * 0.78f, new Vector3(2.25f, 0.52f, 2.85f));
            // Lush perimeter conservatory flowerbeds, stone garden benches & tropical palms along safe walls!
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
            // Marble benches beside the North & South conservatory bays (clear of doors at -48.64!).
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 bn = new Vector3(cx - 43.20f, y0, cz + (sz < 0 ? -15.20f : 7.50f));
                m.Marble.AddBox(bn + Vector3.up * 0.48f, new Vector3(2.40f, 0.12f, 0.72f));
                m.Marble.AddBox(bn + new Vector3(-0.85f, 0.24f, 0f), new Vector3(0.24f, 0.48f, 0.60f));
                m.Marble.AddBox(bn + new Vector3(0.85f, 0.24f, 0f), new Vector3(0.24f, 0.48f, 0.60f));
            }
            AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx - 39.80f, y0 + 2.40f, cz - 5.40f), Vector3.left);
            AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx - 39.80f, y0 + 2.40f, cz - 2.20f), Vector3.left);

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_parlor_fire", Pos = new Vector3(fpX + 2.40f, y0 + 1.60f, fpZ), Color = new Color(1.00f, 0.62f, 0.28f), Range = 15.0f, Intensity = 13.5f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_parlor_center", Pos = new Vector3(cx - 27.50f, y0 + 6.00f, cz - 3.80f), Color = new Color(1.00f, 0.92f, 0.78f), Range = 22.0f, Intensity = 13.5f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_conservatory", Pos = new Vector3(cx - 48.30f, y0 + 6.40f, cz - 3.80f), Color = new Color(0.92f, 0.97f, 1.00f), Range = 22.0f, Intensity = 11.0f });
        }

        // =========================================================================
        // 9. EAST MID WING — GRAND BANQUET DINING HALL + GREAT TOHNO LIBRARY (1F)
        // =========================================================================

        static void BuildEastMidWings(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            float midWallH = 4.60f;
            float outerH = 5.60f;

            // Floors: rich parquet across both Dining Hall & Great Library.
            m.Parquet[4].AddBox(new Vector3(cx + 36.80f, y0 - 0.14f, cz - 3.84f), new Vector3(41.00f, 0.28f, 25.00f));

            // Outer East Wall (+57.28 m) with tall emerald-curtained library windows!
            m.Plaster[4].AddBox(new Vector3(cx + 57.28f, y0 + outerH * 0.5f, cz - 3.52f), new Vector3(0.64f, outerH, 25.60f));
            m.MahoganyDark.AddBox(new Vector3(cx + 57.28f, y0 + outerH + 0.05f, cz - 3.52f), new Vector3(0.74f, 0.10f, 25.68f));
            float[] libWinZs = { -11.5f, -3.8f, 3.8f };
            for (int i = 0; i < libWinZs.Length; i++)
                AddCurtainedWindow(m.Trim[4], m.WindowGlass, m.CurtainGreen, m.Brass, new Vector3(cx + 56.94f, y0 + 2.65f, cz + libWinZs[i]), Vector3.left, 2.50f, 2.85f);

            // Dividing walls with REAL SWINGING DOORS:
            AddSegmentedWallZ(m, cx, cz, 39.36f, -16.00f, 8.32f, y0, y0 + midWallH, new[] { (-10.88f, 2.56f), (3.20f, 2.56f) });
            AddSegmentedWallX(m, cx, cz, 16.64f, 56.96f, -16.32f, y0, y0 + midWallH, new[] { (28.16f, 2.56f), (48.64f, 2.56f) });
            AddSegmentedWallX(m, cx, cz, 16.64f, 56.96f, 8.64f, y0, y0 + midWallH, new[] { (35.20f, 2.56f), (48.64f, 2.56f) });

            // --- GRAND BANQUET DINING HALL (lx ∈ [+16.64, +39.04], lz ∈ [-16.00, +8.32]) ---
            AddFramedCarpet(m.CarpetRed[4], m.CarpetGold, cx, cz, 19.00f, 36.60f, -13.60f, 5.80f, y0, borderW: 0.24f);

            // Monumental 8.6 m Mahogany Banquet Table (matches nav obstacle lx ∈ [+26.88, +29.44], lz ∈ [-8.32, +0.64]).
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
            // Grand Baroque oil paintings, mahogany serving buffet & wall sconces lining the Dining Hall walls.
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + 39.00f, y0 + 2.70f, cz - 3.84f), Vector3.left, 2.80f, 1.65f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + 26.50f, y0 + 2.70f, cz + 8.30f), Vector3.back, 2.60f, 1.50f);
            // Mahogany serving sideboard credenza along North Dining wall (clear of doorway at +35.20!).
            m.Mahogany[4].AddBox(new Vector3(cx + 26.50f, y0 + 0.50f, cz + 7.65f), new Vector3(4.20f, 1.00f, 0.95f));
            m.Marble.AddBox(new Vector3(cx + 26.50f, y0 + 1.04f, cz + 7.65f), new Vector3(4.36f, 0.08f, 1.08f));
            AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + 38.94f, y0 + 2.40f, cz - 6.00f), Vector3.left);
            AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + 38.94f, y0 + 2.40f, cz - 1.68f), Vector3.left);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 16.70f, y0, cz - 2.60f), Vector3.right, 3.40f, 3.20f);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 16.70f, y0, cz + 2.60f), Vector3.right, 3.40f, 3.20f);
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 17.50f, y0, cz + 7.50f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 38.20f, y0, cz - 15.10f));

            // --- GREAT TOHNO LIBRARY (lx ∈ [+39.68, +56.96], lz ∈ [-16.00, +8.32]) ---
            AddFramedCarpet(m.CarpetRed[4], m.CarpetGold, cx, cz, 41.20f, 55.40f, -14.20f, 6.40f, y0, borderW: 0.20f);

            // Two monumental double-sided freestanding library bookcase stacks (matches sight-blocking nav obstacles
            // lx ∈ [+46.72, +49.92], lz ∈ [-10.88, -5.12] and lz ∈ [-0.64, +4.48]) — tactical FoW cover in combat!
            float[] stackZs = { -8.00f, 1.92f };
            float[] stackLens = { 5.40f, 4.80f };
            for (int i = 0; i < stackZs.Length; i++)
            {
                float sz = cz + stackZs[i];
                AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 48.32f, y0, sz), Vector3.left, stackLens[i], 3.40f);
                AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 48.32f, y0, sz), Vector3.right, stackLens[i], 3.40f);
                m.MahoganyDark.AddBox(new Vector3(cx + 48.32f, y0 + 1.70f, sz), new Vector3(2.10f, 3.40f, stackLens[i] + 0.08f));
            }
            // Perimeter library bookshelves lining West, North & South walls (respecting all doorway cutouts!).
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 39.72f, y0, cz - 3.84f), Vector3.right, 5.20f, 3.50f);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 43.20f, y0, cz + 8.26f), Vector3.back, 4.40f, 3.40f);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 53.60f, y0, cz + 8.26f), Vector3.back, 4.40f, 3.40f);
            AddBookshelfUnit(m.Mahogany[4], m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 43.20f, y0, cz - 15.94f), Vector3.forward, 4.40f, 3.20f);
            AddParlorSofa(m.Mahogany[4], m.CreamFabric, m.Terracotta, new Vector3(cx + 53.60f, y0, cz - 15.00f), yawDeg: 0f, width: 2.80f);
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 44.20f, y0, cz - 3.84f));
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 52.60f, y0, cz - 3.84f));

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_dining", Pos = new Vector3(dtX, y0 + 5.20f, dtZ), Color = new Color(1.00f, 0.87f, 0.62f), Range = 22.0f, Intensity = 15.0f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_library", Pos = new Vector3(cx + 48.30f, y0 + 5.60f, cz - 3.40f), Color = new Color(1.00f, 0.90f, 0.72f), Range = 22.0f, Intensity = 13.5f });
        }

        // =========================================================================
        // 10. SOUTH WINGS — SW GRAND BALLROOM + SE SERVANTS' HALL & KOHAKU'S TATAMI PAVILION (1F)
        // =========================================================================

        static void BuildSouthWings(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            float midWallH = 4.50f;
            float outerH = 5.40f;
            float southCutawayH = 1.25f;

            // --- SW GRAND ARISTOCRATIC BALLROOM (lx ∈ [-56.96, -16.64], lz ∈ [-39.04, -16.64], 40.3 × 22.4 m!) ---
            m.CheckeredMarble.AddBox(new Vector3(cx - 36.80f, y0 - 0.14f, cz - 27.84f), new Vector3(41.00f, 0.28f, 23.20f));
            // Crimson velvet perimeter runner carpet framing the checkered marble dance floor.
            AddRunnerX(m.CarpetRed[3], m.CarpetGold, cx, cz, -50.50f, -18.50f, -20.20f, 2.20f, y0, 0.15f);
            AddRunnerX(m.CarpetRed[3], m.CarpetGold, cx, cz, -50.50f, -18.50f, -35.40f, 2.20f, y0, 0.15f);

            // Outer West Wall along SW Ballroom + low cutaway South perimeter wall (unobstructed 55° camera!).
            m.Plaster[3].AddBox(new Vector3(cx - 57.28f, y0 + outerH * 0.5f, cz - 27.84f), new Vector3(0.64f, outerH, 23.40f));
            m.MahoganyDark.AddBox(new Vector3(cx - 57.28f, y0 + outerH + 0.05f, cz - 27.84f), new Vector3(0.74f, 0.10f, 23.48f));
            AddCurtainedWindow(m.Trim[3], m.WindowGlass, m.CurtainGreen, m.Brass, new Vector3(cx - 56.94f, y0 + 2.75f, cz - 22.20f), Vector3.right, 2.80f, 3.00f);
            AddCurtainedWindow(m.Trim[3], m.WindowGlass, m.CurtainGreen, m.Brass, new Vector3(cx - 56.94f, y0 + 2.75f, cz - 33.40f), Vector3.right, 2.80f, 3.00f);
            m.Plaster[3].AddBox(new Vector3(cx - 36.80f, y0 + southCutawayH * 0.5f, cz - 39.36f), new Vector3(41.60f, southCutawayH, 0.64f));
            m.MahoganyDark.AddBox(new Vector3(cx - 36.80f, y0 + southCutawayH + 0.05f, cz - 39.36f), new Vector3(41.70f, 0.10f, 0.74f));

            // Dividing wall SW Ballroom <-> South Forecourt at lx = -16.32 m with SWINGING DOOR at lz = -29.44 m (3.20 m wide!).
            AddSegmentedWallZ(m, cx, cz, -16.32f, -39.04f, -21.12f, y0, y0 + midWallH, new[] { (-29.44f, 3.20f) });

            // Twin classical Ballroom Colonnade Pillars (matches sight-blocking nav pillars at lx = -36.80 m, lz = -23.36 & -32.32 m).
            float[] pilZs = { -23.36f, -32.32f };
            for (int i = 0; i < pilZs.Length; i++)
            {
                Vector3 pp = new Vector3(cx - 36.80f, y0, cz + pilZs[i]);
                m.Marble.AddBox(pp + Vector3.up * 0.45f, new Vector3(1.55f, 0.90f, 1.55f));
                m.Trim[3].AddTaperedCylinder(pp + Vector3.up * 0.90f, 0.62f, 0.54f, 3.60f, 12);
                m.Brass.AddBox(pp + Vector3.up * 4.55f, new Vector3(1.52f, 0.24f, 1.52f));
                m.Marble.AddBox(pp + Vector3.up * 4.75f, new Vector3(1.70f, 0.16f, 1.70f));
            }

            // Iconic Ebony Concert Grand Piano on a crimson recital dais at West Ballroom end (lx ∈ [-56.96, -51.20], lz ∈ [-30.08, -25.60])!
            Vector3 dais = new Vector3(cx - 54.00f, y0, cz - 27.84f);
            m.MahoganyDark.AddBox(dais + Vector3.up * 0.14f, new Vector3(5.20f, 0.28f, 4.30f));
            m.CarpetRed[3].AddBox(dais + Vector3.up * 0.29f, new Vector3(4.80f, 0.03f, 3.90f));
            AddGrandPiano(m.PianoBlack, m.CreamFabric, m.Brass, dais + new Vector3(0.25f, 0.30f, 0f));

            // Ballroom velvet banquettes, framed oil paintings, corner palms & twin golden chandeliers!
            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 26.00f, y0, cz - 37.90f), yawDeg: 0f, width: 3.40f);
            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 36.80f, y0, cz - 37.90f), yawDeg: 0f, width: 3.40f);
            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 46.80f, y0, cz - 37.90f), yawDeg: 0f, width: 3.40f);
            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 38.40f, y0, cz - 17.60f), yawDeg: 180f, width: 3.40f);
            AddParlorSofa(m.Mahogany[3], m.CreamFabric, m.Terracotta, new Vector3(cx - 21.60f, y0, cz - 17.60f), yawDeg: 180f, width: 3.00f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 38.40f, y0 + 2.60f, cz - 16.68f), Vector3.back, 3.00f, 1.65f);
            AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 21.60f, y0 + 2.60f, cz - 16.68f), Vector3.back, 2.40f, 1.45f);
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 17.60f, y0, cz - 17.60f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 55.80f, y0, cz - 17.60f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 55.80f, y0, cz - 37.90f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 17.60f, y0, cz - 37.90f));
            AddOrnateChandelier(m.ChandelierBrass, m.ChandelierBulbs, new Vector3(cx - 26.80f, y0 + 5.60f, cz - 27.84f), scale: 0.85f);
            AddOrnateChandelier(m.ChandelierBrass, m.ChandelierBulbs, new Vector3(cx - 45.20f, y0 + 5.60f, cz - 27.84f), scale: 0.85f);

            // --- SE SERVANTS' HALL & KITCHEN + KOHAKU'S JAPANESE TATAMI PAVILION (lx ∈ [+16.64, +56.96], lz ∈ [-39.04, -16.64]) ---
            // Floors: warm courtyard stone in Servants' Hall (+16.64..+36.48) & authentic woven Japanese TATAMI in Kohaku's Annex (+37.12..+56.96)!
            m.GardenStone.AddBox(new Vector3(cx + 26.56f, y0 - 0.14f, cz - 27.84f), new Vector3(20.40f, 0.28f, 23.20f));
            m.Tatami.AddBox(new Vector3(cx + 47.04f, y0 - 0.14f, cz - 27.84f), new Vector3(20.40f, 0.28f, 23.20f));

            // Outer East Wall along SE Tatami Pavilion + low cutaway South perimeter wall.
            m.Plaster[5].AddBox(new Vector3(cx + 57.28f, y0 + outerH * 0.5f, cz - 27.84f), new Vector3(0.64f, outerH, 23.40f));
            m.MahoganyDark.AddBox(new Vector3(cx + 57.28f, y0 + outerH + 0.05f, cz - 27.84f), new Vector3(0.74f, 0.10f, 23.48f));
            m.Plaster[5].AddBox(new Vector3(cx + 36.80f, y0 + southCutawayH * 0.5f, cz - 39.36f), new Vector3(41.60f, southCutawayH, 0.64f));
            m.MahoganyDark.AddBox(new Vector3(cx + 36.80f, y0 + southCutawayH + 0.05f, cz - 39.36f), new Vector3(41.70f, 0.10f, 0.74f));

            // Dividing walls with SWINGING DOORS:
            // - South Forecourt <-> SE Servants' Hall (lx = +16.32 m, door at -29.44, 3.20 m)
            AddSegmentedWallZ(m, cx, cz, 16.32f, -39.04f, -21.12f, y0, y0 + midWallH, new[] { (-29.44f, 3.20f) });
            // - SE Servants' Hall <-> Kohaku's Tatami Pavilion (lx = +36.80 m, door at -28.16, 2.56 m)
            AddSegmentedWallZ(m, cx, cz, 36.80f, -39.04f, -16.64f, y0, y0 + midWallH, new[] { (-28.16f, 2.56f) });

            // Servants' Kitchen Island Counter (matches nav obstacle lx ∈ [+24.96, +28.80], lz ∈ [-29.44, -26.24]).
            Vector3 isl = new Vector3(cx + 26.88f, y0, cz - 27.84f);
            m.Mahogany[5].AddBox(isl + Vector3.up * 0.45f, new Vector3(3.40f, 0.90f, 2.70f));
            m.Marble.AddBox(isl + Vector3.up * 0.94f, new Vector3(3.60f, 0.09f, 2.90f));
            // Brass tea kettles, porcelain platters & copper pots atop the kitchen island!
            m.Brass.AddTaperedCylinder(isl + new Vector3(-0.85f, 0.98f, 0.35f), 0.18f, 0.22f, 0.28f, 10);
            m.Brass.AddTaperedCylinder(isl + new Vector3(0.75f, 0.98f, -0.45f), 0.22f, 0.18f, 0.22f, 10);
            m.CreamFabric.AddVerticalCylinder(isl + new Vector3(0.05f, 0.98f, 0.20f), 0.34f, 0.04f, 12);
            AddBookshelfUnit(m.Mahogany[5], m.MahoganyDark, m.CreamFabric, m.Brass, m.Terracotta, m.Brass, new Vector3(cx + 36.42f, y0, cz - 22.00f), Vector3.left, 4.40f, 2.90f);
            // Servants' Kitchen oak wall counters, glowing iron hearth range & wine cellar racks along safe walls!
            m.Mahogany[5].AddBox(new Vector3(cx + 21.80f, y0 + 0.48f, cz - 17.45f), new Vector3(4.80f, 0.96f, 1.05f));
            m.Marble.AddBox(new Vector3(cx + 21.80f, y0 + 1.00f, cz - 17.45f), new Vector3(4.96f, 0.08f, 1.16f));
            m.SlateSkirt.AddBox(new Vector3(cx + 33.40f, y0 + 0.52f, cz - 17.50f), new Vector3(3.20f, 1.04f, 1.15f));
            m.FireEmber.AddBox(new Vector3(cx + 33.40f, y0 + 0.56f, cz - 18.08f), new Vector3(1.60f, 0.34f, 0.08f));
            m.MahoganyDark.AddBox(new Vector3(cx + 26.80f, y0 + 0.48f, cz - 38.30f), new Vector3(6.80f, 0.96f, 1.05f));
            m.Brass.AddTaperedCylinder(new Vector3(cx + 21.20f, y0 + 1.04f, cz - 17.45f), 0.22f, 0.20f, 0.32f, 10);
            m.Brass.AddTaperedCylinder(new Vector3(cx + 22.40f, y0 + 1.04f, cz - 17.45f), 0.18f, 0.16f, 0.26f, 10);

            // --- KOHAKU'S JAPANESE TATAMI TEA PAVILION (lx ∈ [+37.12, +56.96], lz ∈ [-39.04, -16.64]) ---
            // Low polished mahogany chabudai tea table (matches nav obstacle lx ∈ [+46.08, +48.64], lz ∈ [-29.44, -26.88]) + 4 crimson zabuton cushions!
            Vector3 chab = new Vector3(cx + 47.36f, y0, cz - 28.16f);
            AddCoffeeTable(m.Mahogany[5], m.MahoganyDark, m.CreamFabric, m.Brass, chab, 2.10f, 2.10f, 0.42f, addTeaSet: true);
            for (int z = -1; z <= 1; z += 2)
            {
                m.CarpetRed[5].AddBox(chab + new Vector3(z * 1.55f, 0.05f, 0f), new Vector3(0.68f, 0.10f, 0.72f));
                m.CarpetRed[5].AddBox(chab + new Vector3(0f, 0.05f, z * 1.55f), new Vector3(0.72f, 0.10f, 0.68f));
            }
            // Traditional Japanese Tokonoma Alcove against East wall + lacquered tansu tea chests + gilded folding byobu screen + paper andon floor lanterns!
            m.MahoganyDark.AddBox(new Vector3(cx + 56.25f, y0 + 0.12f, cz - 28.16f), new Vector3(1.30f, 0.24f, 5.20f));
            AddFramedPainting(m.MahoganyDark, m.PaintingCanvas, new Vector3(cx + 56.86f, y0 + 2.35f, cz - 28.16f), Vector3.left, 1.45f, 2.45f);
            AddPottedPalm(m.MahoganyDark, m.MahoganyDark, m.Foliage, new Vector3(cx + 56.20f, y0 + 0.24f, cz - 26.40f));
            // Lacquered Japanese tansu tea cabinet along North wall & gilded folding screen in NE corner (clear of doorway at +48.64!).
            m.MahoganyDark.AddBox(new Vector3(cx + 42.20f, y0 + 0.62f, cz - 17.45f), new Vector3(3.40f, 1.24f, 0.86f));
            m.Brass.AddBox(new Vector3(cx + 42.20f, y0 + 0.62f, cz - 17.90f), new Vector3(2.90f, 0.08f, 0.04f));
            m.CarpetGold.AddBox(new Vector3(cx + 54.40f, y0 + 1.05f, cz - 17.60f), new Vector3(2.40f, 2.10f, 0.10f), yawDeg: 28f);
            m.MahoganyDark.AddBox(new Vector3(cx + 54.40f, y0 + 1.05f, cz - 17.60f), new Vector3(2.50f, 0.10f, 0.14f), yawDeg: 28f);
            // Glowing paper andon floor lanterns flanking the tokonoma!
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 an = new Vector3(cx + 55.90f, y0, cz - 28.16f + s * 3.20f);
                m.MahoganyDark.AddBox(an + Vector3.up * 0.08f, new Vector3(0.46f, 0.16f, 0.46f));
                m.BulbGlow.AddBox(an + Vector3.up * 0.56f, new Vector3(0.32f, 0.76f, 0.32f));
                m.MahoganyDark.AddBox(an + Vector3.up * 0.98f, new Vector3(0.42f, 0.08f, 0.42f));
            }
            // Traditional warm glowing Japanese paper shoji windows along East wall of Tatami Pavilion!
            AddMultiPaneWindow(m.Mahogany[5], m.BulbGlow, new Vector3(cx + 56.92f, y0 + 2.20f, cz - 21.50f), Vector3.left, 3.20f, 2.50f, cols: 6, rows: 5);
            AddMultiPaneWindow(m.Mahogany[5], m.BulbGlow, new Vector3(cx + 56.92f, y0 + 2.20f, cz - 34.40f), Vector3.left, 3.20f, 2.50f, cols: 6, rows: 5);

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
            // Ebony concert grand piano body + curved tail + propped lid + white keyboard + 3 legs + brass pedals!
            black.AddBox(basePos + new Vector3(0f, 0.92f, 0f), new Vector3(1.85f, 0.34f, 2.35f));
            black.AddTaperedCylinder(basePos + new Vector3(-0.35f, 0.75f, 1.05f), 0.86f, 0.86f, 0.34f, 12);
            // Propped grand lid angled open toward the Ballroom!
            black.AddBox(basePos + new Vector3(0.08f, 1.48f, 0.10f), new Vector3(1.75f, 0.06f, 2.25f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: -26f);
            brass.AddRod(basePos + new Vector3(0.70f, 1.08f, 0.10f), basePos + new Vector3(0.74f, 1.82f, 0.10f), 0.022f, 6);
            // Ivory keyboard facing East (+X) toward the ballroom floor.
            keys.AddBox(basePos + new Vector3(1.02f, 0.86f, -0.15f), new Vector3(0.32f, 0.08f, 1.48f));
            // 3 legs & brass pedal lyre.
            black.AddVerticalCylinder(basePos + new Vector3(0.72f, 0f, -0.95f), 0.075f, 0.78f, 8);
            black.AddVerticalCylinder(basePos + new Vector3(0.72f, 0f, 0.85f), 0.075f, 0.78f, 8);
            black.AddVerticalCylinder(basePos + new Vector3(-0.65f, 0f, 1.35f), 0.075f, 0.78f, 8);
            brass.AddBox(basePos + new Vector3(0.55f, 0.18f, -0.15f), new Vector3(0.14f, 0.36f, 0.28f));
            // Piano bench.
            black.AddBox(basePos + new Vector3(1.62f, 0.52f, -0.15f), new Vector3(0.46f, 0.08f, 0.96f));
            for (int s = -1; s <= 1; s += 2)
                black.AddBox(basePos + new Vector3(1.62f, 0.25f, -0.15f + s * 0.40f), new Vector3(0.38f, 0.50f, 0.07f));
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
            const float seatY = 0.46f;
            darkWood.AddBox(basePos + Vector3.up * seatY, new Vector3(0.48f, 0.06f, 0.48f));
            cushion.AddBox(basePos + Vector3.up * (seatY + 0.045f), new Vector3(0.42f, 0.05f, 0.42f));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    darkWood.AddBox(basePos + new Vector3(sx * 0.19f, seatY * 0.5f, sz * 0.19f), new Vector3(0.055f, seatY, 0.055f));
            float backX = -facingX * 0.21f;
            wood.AddBox(basePos + new Vector3(backX, seatY + 0.34f, 0f), new Vector3(0.065f, 0.66f, 0.46f));
            cushion.AddBox(basePos + new Vector3(backX + facingX * 0.03f, seatY + 0.35f, 0f), new Vector3(0.04f, 0.46f, 0.34f));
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
            brass.AddVerticalCylinder(basePos + new Vector3(0f, 0.92f, -0.20f), 0.015f, 0.62f, 6);
            brass.AddBox(basePos + new Vector3(0f, 0.90f, -0.21f), new Vector3(0.16f, 0.16f, 0.05f));
            brass.AddBox(basePos + new Vector3(0f, 1.98f, -0.23f), new Vector3(0.44f, 0.44f, 0.04f));
            dial.AddBox(basePos + new Vector3(0f, 1.98f, -0.25f), new Vector3(0.36f, 0.36f, 0.03f));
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
            pot.AddTaperedCylinder(potPos, 0.18f, 0.26f, 0.48f, 10);
            soil.AddVerticalCylinder(potPos + Vector3.up * 0.44f, 0.22f, 0.04f, 10);
            for (int f = 0; f < 7; f++)
            {
                float a = f * Mathf.PI * 2f / 7f;
                Vector3 frondBase = potPos + Vector3.up * 0.46f;
                Vector3 frondMid = frondBase + new Vector3(Mathf.Cos(a) * 0.24f, 0.56f, Mathf.Sin(a) * 0.24f);
                Vector3 frondTip = frondBase + new Vector3(Mathf.Cos(a) * 0.52f, 0.84f + (f % 2) * 0.18f, Mathf.Sin(a) * 0.52f);
                foliage.AddRod(frondBase, frondMid, 0.032f, 5);
                foliage.AddRod(frondMid, frondTip, 0.046f, 5);
            }
        }
    }
}
