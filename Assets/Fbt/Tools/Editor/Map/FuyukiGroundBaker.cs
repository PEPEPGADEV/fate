using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Re-bakes Fuyuki's SDF ground textures (tex_065.png = _GroundMap, tex_066.png = _GroundStyle)
    /// so urban districts (Shinto, harbor, south river commercial, Miyama core, and Church/Graveyard)
    /// have clean, scrap-free architectural paving while keeping parks, embankments, and forests green.
    /// </summary>
    public static partial class FuyukiGroundBaker
    {
        public const string GroundMapPath = "Assets/Art/Maps/Fuyuki/Textures/tex_065.png";
        public const string GroundStylePath = "Assets/Art/Maps/Fuyuki/Textures/tex_066.png";
        public const string OrigMapBackupPath = "Temp/FuyukiGroundOrig_065.png";
        public const string OrigStyleBackupPath = "Temp/FuyukiGroundOrig_066.png";

        const int Width = 1092;
        const int Height = 632;
        const float OriginXSrc = -8832f;
        const float OriginYSrc = -2240f;
        const float CellSrc = 16f;
        const float SdfRangeSrc = 96f;
        const float CellMeters = CellSrc * 0.01f; // 0.16 m per pixel
        const int StyleStep = 40;

        // Ground styles in FuyukiGround.shader
        const byte StyleGranite = 0;   // 0.6 m gray square tiles
        const byte StyleBricks = 1;    // warm running-bond brick pavers
        const byte StyleWhite = 2;     // 0.5 m light courtyard stone
        const byte StyleConcrete = 3;  // 2.4 m concrete slabs
        const byte StyleUrbanDark = 4; // dark urban courtyard asphalt/concrete
        const byte StyleGothic = 5;    // dark weathered church/graveyard flagstones

        [MenuItem("Fbt/Map/Bake Urban Ground Maps")]
        public static void Bake()
        {
            EnsureBaselineBackups();

            var origMapTex = LoadUncompressedPng(OrigMapBackupPath);
            var origStyleTex = LoadUncompressedPng(OrigStyleBackupPath);
            var origMap = origMapTex.GetPixels32();
            var origStyle = origStyleTex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(origMapTex);
            UnityEngine.Object.DestroyImmediate(origStyleTex);

            int n = Width * Height;
            var paved = new bool[n];
            var dirt = new bool[n];
            var pebbles = new bool[n];
            var style = new byte[n];

            // 1. Seed from clean baseline
            for (int i = 0; i < n; i++)
            {
                paved[i] = origMap[i].r > 127;
                dirt[i] = origMap[i].b > 127;
                pebbles[i] = origMap[i].a > 127;
                style[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(origStyle[i].g / (float)StyleStep), 0, 5);
            }

            // 2. Build terrain height grid & steep embankment mask directly from Relief meshes
            float[] reliefH = BuildReliefHeightGrid();
            bool[] roadMask = BuildRoadAndSidewalkMask();
            bool[] stairMask = BuildAllStairMask();
            bool[] embankment = BuildEmbankmentMask(reliefH, stairMask);

            // 3. Apply clean, rectangular/architectural urban zoning
            for (int py = 0; py < Height; py++)
            {
                float wz = PixToWorldZ(py);
                int row = py * Width;
                for (int px = 0; px < Width; px++)
                {
                    float wx = PixToWorldX(px);
                    int idx = row + px;
                    float h = reliefH[idx];

                    // South River canal bed (0.00m) stays natural river-bed (never concrete tiles underwater)
                    if (InRect(wx, wz, -1.80f, 19.20f, -22.5f, 25.8f) && h < 1.00f)
                    {
                        paved[idx] = false; dirt[idx] = false; pebbles[idx] = false;
                        continue;
                    }

                    // Riverbed & low banks stay natural (except bridges / stair landings)
                    if (h < 1.15f && !roadMask[idx])
                        continue;

                    // North Central Park & West Canal Bank (formal stone alleys & lush park lawns)
                    if (TryGetNorthParkSurface(wx, wz, out bool parkPaved, out byte parkStyle))
                    {
                        paved[idx] = parkPaved;
                        if (parkPaved) style[idx] = parkStyle;
                        dirt[idx] = false;
                        pebbles[idx] = false;
                        continue;
                    }
                    if (InRect(wx, wz, -0.8f, 0.6f, 43.0f, 73.6f))
                    {
                        paved[idx] = false; dirt[idx] = false; pebbles[idx] = false;
                        continue;
                    }

                    // Keep Miyama Park, outer western mountain, and outer southern/western forests natural
                    if (InRect(wx, wz, -33.5f, -1.5f, 34.0f, 71.0f) && h < 3.10f) continue; // Fuyuki Park (low 2.56m basin)
                    if (wx < -88.50f && wz < 46.5f) continue; // Outer western mountain remains natural

                    // --- EAST CITY: SHINTO COMMERCIAL DOWNTOWN & HARBOR ---
                    bool inShintoNorthHarbor = InRect(wx, wz, 20.0f, 56.0f, 59.5f, 72.5f) && h >= 1.22f;
                    bool inShintoCore = InRect(wx, wz, 22.0f, 62.5f, -15.5f, 65.5f) && h >= 2.25f;
                    bool inShintoNEPlaza = InRect(wx, wz, 54.0f, 80.5f, 35.0f, 65.5f) && h >= 2.35f;
                    bool inShintoSEFountain = InRect(wx, wz, 21.0f, 36.0f, -15.5f, -1.5f) && h >= 2.25f;

                    // Small dedicated sakura garden pocket in Shinto NW corner (X 19.5..26.0, Z 31.5..46.5)
                    bool inShintoSakuraGrove = InRect(wx, wz, 19.0f, 26.2f, 31.5f, 46.5f);

                    if ((inShintoNorthHarbor || inShintoCore || inShintoNEPlaza || inShintoSEFountain) && !inShintoSakuraGrove)
                    {
                        if (!embankment[idx])
                        {
                            paved[idx] = true;
                            style[idx] = ChooseShintoStyle(wx, wz);
                        }
                    }

                    if (TryGetNortheastHardscapeStyle(wx, wz, out byte neStyle))
                    {
                        paved[idx] = true;
                        style[idx] = neStyle;
                        dirt[idx] = false;
                        pebbles[idx] = false;
                    }

                    // --- SOUTH MION RIVER QUAYS (1.28m) & UPPER PROMENADES / FOUNTAIN PLAZA (2.56m) ---
                    bool inSouthWestQuay = InRect(wx, wz, -4.48f, -0.16f, -16.4f, 16.20f) && h >= 1.15f && h < 2.00f;
                    bool inSouthEastQuay = InRect(wx, wz, 13.12f, 17.44f, -16.4f, 16.05f) && h >= 1.15f && h < 2.00f;
                    bool inSouthWestProm = InRect(wx, wz, -23.5f, -4.64f, -16.4f, 16.6f) && h >= 2.25f;
                    bool inSouthEastProm = InRect(wx, wz, 17.60f, 35.8f, -16.4f, 16.8f) && h >= 2.25f;
                    if (inSouthWestQuay || inSouthEastQuay)
                    {
                        paved[idx] = true; style[idx] = StyleBricks; dirt[idx] = false; pebbles[idx] = false;
                    }
                    else if (inSouthWestProm || inSouthEastProm)
                    {
                        paved[idx] = true; style[idx] = StyleConcrete; dirt[idx] = false; pebbles[idx] = false;
                    }

                    // --- WEST CITY: MIYAMA (Clean commercial core, balanced residential greenery) ---
                    // Central-west avenue plaza, gas station, twin towers south of park
                    bool inMiyamaCommercial = InRect(wx, wz, -35.5f, -8.5f, 13.5f, 33.8f) && h >= 2.35f;
                    // Diagonal road corridor plaza & shop strip
                    bool inMiyamaMidStrip = InRect(wx, wz, -44.5f, -24.0f, 14.0f, 26.0f) && h >= 2.35f;
                    // School courtyard & back passage on 3.84m plateau (including triangular plaza above diagonal stairs)
                    bool inSchoolPlateau = IsInSchoolPlateau(wx, wz, h);

                    if (inSchoolPlateau)
                    {
                        paved[idx] = true;
                        style[idx] = StyleGranite;
                        dirt[idx] = false;
                        pebbles[idx] = false;
                    }
                    else if ((inMiyamaCommercial || inMiyamaMidStrip) && !embankment[idx])
                    {
                        paved[idx] = true;
                        style[idx] = InRect(wx, wz, -27.5f, -9.5f, 19.0f, 31.5f)
                            ? StyleUrbanDark
                            : StyleConcrete;
                    }

                    // North-of-School 2.56m paved court/stair approach & west park stair landing
                    if ((InRect(wx, wz, -63.40f, -58.40f, 19.60f, 25.40f) || InRect(wx, wz, -70.40f, -68.60f, 8.20f, 11.48f)) && h >= 2.35f && h < 3.10f)
                    {
                        paved[idx] = true; style[idx] = StyleGranite; dirt[idx] = false; pebbles[idx] = false;
                    }

                    // Tohsaka & House 24 triangular city block: unified StyleConcrete plaza up to sidewalks, neat lawn strictly inside Tohsaka's fence
                    if (IsInTohsakaBlock(wx, wz, h) && !embankment[idx])
                    {
                        bool inYard = IsInTohsakaYardLawn(wx, wz);
                        paved[idx] = !inYard;
                        if (!inYard) style[idx] = StyleConcrete;
                        dirt[idx] = false;
                        pebbles[idx] = false;
                    }

                    // Clean road/sidewalk under-paving in urban areas so ZERO green slivers leak at curbs
                    if (roadMask[idx] && (wx > 18.0f || (wx > -64.0f && wz > -12.0f && wz < 36.0f)))
                    {
                        paved[idx] = true;
                        if (style[idx] > StyleUrbanDark) style[idx] = StyleConcrete;
                    }

                    // --- SW POCKET PARK (Miyama roadside terrace, Y=2.83m) ---
                    bool inSWPark = InRect(wx, wz, -61.00f, -46.80f, -15.60f, -11.95f);
                    if (inSWPark)
                    {
                        paved[idx] = true;
                        bool onBorder = wx <= -59.5f || wx >= -48.3f || wz <= -14.7f || wz >= -11.4f;
                        style[idx] = onBorder ? StyleGranite : StyleBricks;
                        dirt[idx] = false;
                        pebbles[idx] = false;
                    }

                    // --- NW MIYAMA HILLSIDE RESIDENTIAL TERRACES (Y=5.12m & Y=3.84m) ---
                    if (InRect(wx, wz, -72.0f, -29.80f, 44.5f, 72.65f))
                    {
                        if (wx > -30.42f)
                        {
                            if (wz >= 62.5f) { paved[idx] = false; dirt[idx] = false; pebbles[idx] = false; }
                        }
                        else if (h < 3.55f && InRect(wx, wz, -72.5f, -58.85f, 45.2f, 50.2f))
                        {
                            paved[idx] = false; dirt[idx] = false; pebbles[idx] = false;
                        }
                        else if (h < 3.55f && InRect(wx, wz, -58.85f, -55.0f, 45.2f, 48.55f) && (-wx + wz) <= 107.45f)
                        {
                            paved[idx] = false; dirt[idx] = false; pebbles[idx] = false;
                        }
                        else if (h < 3.55f && InRect(wx, wz, -46.5f, -38.5f, 44.5f, 58.2f))
                        {
                            bool inStair11Approach = InRect(wx, wz, -44.6f, -41.5f, 47.0f, 50.4f);
                            paved[idx] = inStair11Approach;
                            if (inStair11Approach) style[idx] = StyleConcrete;
                            dirt[idx] = false; pebbles[idx] = false;
                        }
                        else if (h >= 3.55f && h < 4.50f && InRect(wx, wz, -41.6f, -32.2f, 45.1f, 58.0f))
                        {
                            bool inChamferGarden = InRect(wx, wz, -41.6f, -39.5f, 51.6f, 55.6f);
                            paved[idx] = !inChamferGarden;
                            if (!inChamferGarden) style[idx] = StyleConcrete;
                            dirt[idx] = false; pebbles[idx] = false;
                        }
                        else if (h >= 4.75f)
                        {
                            bool inMansionForecourt = InRect(wx, wz, -64.8f, -52.2f, 51.8f, 72.5f)
                                || (InRect(wx, wz, -62.05f, -58.6f, 48.20f, 52.0f) && (wx + wz) <= -10.36f && (-wx + wz) >= 107.82f);
                            bool inMainAvenue = InRect(wx, wz, -67.80f, -30.42f, 62.75f, 67.6f);
                            bool inEastOverlook = InRect(wx, wz, -41.4f, -30.42f, 58.0f, 66.2f);
                            bool inHouseDrives = InRect(wx, wz, -51.4f, -49.6f, 66.5f, 71.2f)
                                              || InRect(wx, wz, -47.2f, -45.6f, 66.5f, 71.2f)
                                              || InRect(wx, wz, -42.2f, -40.6f, 66.5f, 71.2f)
                                              || InRect(wx, wz, -37.2f, -35.6f, 66.5f, 71.2f);

                            if (inMansionForecourt || inMainAvenue || inEastOverlook || inHouseDrives)
                            {
                                paved[idx] = true; style[idx] = inMainAvenue ? StyleWhite : StyleConcrete;
                                dirt[idx] = false; pebbles[idx] = false;
                            }
                            else if (InRect(wx, wz, -72.0f, -41.4f, 48.0f, 62.75f))
                            {
                                paved[idx] = false; dirt[idx] = false; pebbles[idx] = false;
                            }
                        }
                    }

                    // --- SE CHURCH & GRAVEYARD PRECINCT ---
                    bool inChurchHill = InRect(wx, wz, 67.50f, 83.20f, -6.10f, 7.22f) && h >= 3.35f;
                    bool inChurchWestApproach = InRect(wx, wz, 60.20f, 67.50f, -3.62f, 0.82f);
                    bool inChurchNorthApproach = InRect(wx, wz, 72.18f, 75.42f, 7.22f, 11.10f);
                    bool inGraveyard = InRect(wx, wz, 62.26f, 79.74f, -15.14f, -6.22f)
                                    || InRect(wx, wz, 60.20f, 62.30f, -10.02f, -6.58f);

                    if (inChurchHill || inChurchWestApproach || inChurchNorthApproach || inGraveyard)
                    {
                        paved[idx] = true;
                        style[idx] = StyleGothic;
                        dirt[idx] = false;
                        pebbles[idx] = false;
                    }
                    else if (InRect(wx, wz, 60.0f, 80.8f, -16.0f, 11.8f) && !roadMask[idx])
                        { paved[idx] = false; dirt[idx] = false; pebbles[idx] = false; }

                    // Ryuudou Temple courtyard, East/North/South stairs & clean SW grove lawns
                    if (IsRyuudouPaved(wx, wz, h))
                        { paved[idx] = true; style[idx] = StyleGothic; dirt[idx] = false; pebbles[idx] = false; }
                    else if (InRect(wx, wz, -84.50f, -61.20f, -16.40f, 61.40f) && !inSchoolPlateau && !inSWPark && !roadMask[idx])
                    {
                        if (wx <= -66.20f && !InRect(wx, wz, -70.40f, -68.60f, 8.20f, 11.48f) && !InRect(wx, wz, -70.00f, -66.20f, 35.50f, 46.60f))
                            paved[idx] = false;
                        if (!paved[idx]) { dirt[idx] = false; pebbles[idx] = false; }
                    }

                    // --- EMIYA RESIDENCE COURTYARD (Y=5.12m) ---
                    bool inEmiyaCourtyard = InRect(wx, wz, -80.30f, -67.60f, 60.20f, 71.20f);
                    if (inEmiyaCourtyard)
                    {
                        paved[idx] = true; style[idx] = StyleWhite;
                        dirt[idx] = false; pebbles[idx] = false;
                    }
                }
            }

            // 4. Clean landings around every added staircase & SW sakura woodland trails
            foreach (var f in FuyukiStairsBuilder.Flights) PaintFlightLanding(f, paved, style, dirt, pebbles);
            PaintWoodlandTrails(paved, dirt, pebbles, roadMask);

            // 5. Morphological cleanup: eliminate tiny scraps and ragged pinholes!
            // Preserve graveyard stone alleys from erosion by backing them up
            var protectedAlleys = new bool[n];
            var protectedLawns = new bool[n];
            for (int py = 0; py < Height; py++)
            {
                float wz = PixToWorldZ(py);
                int row = py * Width;
                for (int px = 0; px < Width; px++)
                {
                    float wx = PixToWorldX(px);
                    float h = reliefH[row + px];
                    bool inGraveyardAlley = InRect(wx, wz, 60.2f, 80.5f, -15.6f, 11.2f) && paved[row + px];
                    bool inSWPark = InRect(wx, wz, -61.00f, -46.80f, -15.60f, -11.95f) && paved[row + px];
                    bool inSchoolProt = (IsInSchoolPlateau(wx, wz, h)
                        || ((InRect(wx, wz, -63.40f, -58.40f, 19.60f, 25.40f) || InRect(wx, wz, -70.40f, -68.60f, 8.20f, 11.48f)) && h >= 2.35f && h < 3.10f)) && paved[row + px];
                    bool inNWTerrace = (InRect(wx, wz, -65.2f, -30.42f, 45.1f, 72.5f) || InRect(wx, wz, -23.5f, 35.8f, -16.4f, 16.8f)) && paved[row + px];
                    bool inEmiyaProt = (InRect(wx, wz, -80.30f, -67.60f, 60.20f, 71.20f) || InRect(wx, wz, -67.80f, -64.80f, 62.75f, 67.6f)) && paved[row + px];
                    bool inNorthParkAlley = (TryGetNorthParkSurface(wx, wz, out bool npPaved, out _) && npPaved
                        || InRect(wx, wz, -0.8f, 0.6f, 47.5f, 51.1f)
                        || InRect(wx, wz, -0.8f, 0.6f, 68.3f, 71.3f)) && paved[row + px];
                    bool inNorthParkGrass = TryGetNorthParkSurface(wx, wz, out bool npPaved2, out _) && !npPaved2 && !paved[row + px];
                    bool inNEHardscape = TryGetNortheastHardscapeStyle(wx, wz, out _) && paved[row + px];
                    bool inTohsakaBlock = IsInTohsakaBlock(wx, wz, h);
                    if (inGraveyardAlley || inSWPark || inSchoolProt || inNWTerrace || inEmiyaProt
                        || inNorthParkAlley || inNEHardscape || IsRyuudouPaved(wx, wz, h)
                        || (inTohsakaBlock && paved[row + px]))
                        protectedAlleys[row + px] = true;
                    if (InRect(wx, wz, 60.15f, 62.16f, -15.6f, -10.12f) || InRect(wx, wz, 60.15f, 67.32f, -6.48f, -3.72f)
                        || inNorthParkGrass || (inTohsakaBlock && IsInTohsakaYardLawn(wx, wz)))
                        protectedLawns[row + px] = true;
                }
            }

            paved = MorphClose(paved, 2);
            paved = MorphOpen(paved, 2);
            RemoveSmallComponents(paved, true, 480);   // drop tiny isolated paving islands (< ~12 m^2)
            RemoveSmallComponents(paved, false, 650);  // fill tiny grass scraps inside paved blocks (< ~16.6 m^2)

            for (int i = 0; i < n; i++)
            {
                if (protectedAlleys[i]) paved[i] = true;
                if (protectedLawns[i]) paved[i] = false;
                if (paved[i])
                {
                    dirt[i] = false;
                    pebbles[i] = false;
                }
            }

            // Fill style onto any newly paved/filled pixels from nearest styled pixel
            PropagateNearestStyle(paved, style, maxRadiusPx: 14);

            // 6. Compute exact Euclidean Signed Distance Fields
            float[] dPave = ComputeSignedDistanceSrc(paved);
            float[] dDirt = ComputeSignedDistanceSrc(dirt);
            float[] dPeb = ComputeSignedDistanceSrc(pebbles);

            // Style propagation within SDF kerb band (6 px) so edges never sample wrong pattern
            byte[] finalStyle = (byte[])style.Clone();
            PropagateNearestStyle(paved, finalStyle, maxRadiusPx: 8);

            // 7. Encode and write PNGs
            var mapPixels = new Color32[n];
            var stylePixels = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                byte r = EncodeSdf(dPave[i]);
                byte b = EncodeSdf(dDirt[i]);
                byte a = EncodeSdf(dPeb[i]);
                mapPixels[i] = new Color32(r, 0, b, a);
                stylePixels[i] = new Color32(0, (byte)(finalStyle[i] * StyleStep), 0, 255);
            }

            WritePng(GroundMapPath, mapPixels, FilterMode.Bilinear);
            WritePng(GroundStylePath, stylePixels, FilterMode.Point);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiGroundBaker: baked clean urban & gothic SDF ground maps (tex_065 / tex_066).");
        }

        static byte ChooseShintoStyle(float wx, float wz)
        {
            // NE Fountain Plaza -> granite tiles; SE Fountain Plaza & South Riverbank -> unified 2.4m concrete slabs
            if (InRect(wx, wz, 63.5f, 77.5f, 54.0f, 65.5f)) return StyleGranite;
            if (wz <= 16.8f && wx <= 36.2f) return StyleConcrete;

            // North Harbor Quay -> concrete slabs
            if (wz >= 57.0f && wx <= 56.0f) return StyleConcrete;

            // Inner commercial blocks -> dark urban courtyard
            if (InRect(wx, wz, 33.5f, 52.0f, 18.0f, 49.0f)) return StyleUrbanDark;
            if (InRect(wx, wz, 28.0f, 44.0f, 44.0f, 57.0f)) return StyleUrbanDark;
            if (InRect(wx, wz, 47.0f, 62.5f, 24.0f, 46.0f)) return StyleUrbanDark;

            // North riverside promenades -> granite
            if (wx < 26.5f) return StyleGranite;
            return StyleConcrete;
        }

        static void PaintFlightLanding(
            FuyukiStairsBuilder.StairFlightSpec f,
            bool[] paved, byte[] style, bool[] dirt, bool[] pebbles)
        {
            Vector2 dir = f.Dir;
            Vector2 right = new Vector2(dir.y, -dir.x);
            float len = f.Length;
            bool hasCheekWalls = f.Name.StartsWith("Stair_01", StringComparison.Ordinal) || f.Name.StartsWith("Stair_02", StringComparison.Ordinal)
                              || f.Name.StartsWith("Stair_03", StringComparison.Ordinal) || f.Name.StartsWith("Stair_08", StringComparison.Ordinal)
                              || f.Name.StartsWith("Stair_09", StringComparison.Ordinal) || f.Name.StartsWith("Stair_10", StringComparison.Ordinal)
                              || f.Name.StartsWith("Stair_11", StringComparison.Ordinal) || f.Name.StartsWith("Stair_12", StringComparison.Ordinal)
                              || f.Name.StartsWith("Stair_13", StringComparison.Ordinal) || f.Name.StartsWith("Stair_14", StringComparison.Ordinal)
                              || f.Name.StartsWith("Stair_15", StringComparison.Ordinal) || f.Name.StartsWith("Stair_17", StringComparison.Ordinal)
                              || f.Name.StartsWith("Stair_20", StringComparison.Ordinal) || f.Name.StartsWith("Stair_21", StringComparison.Ordinal)
                              || f.Name.StartsWith("Stair_22", StringComparison.Ordinal);
            float halfW = f.Width * 0.5f + (hasCheekWalls ? 0.12f : 0.55f);
            float sMin = -1.65f;
            float sMax = len + 1.85f;

            Vector2 center = (f.BottomXZ + f.TopXZ) * 0.5f;
            float rad = len * 0.5f + halfW + 2.5f;
            int px0 = Mathf.Max(0, WorldXToPix(center.x - rad));
            int px1 = Mathf.Min(Width - 1, WorldXToPix(center.x + rad));
            int py0 = Mathf.Max(0, WorldZToPix(center.y - rad));
            int py1 = Mathf.Min(Height - 1, WorldZToPix(center.y + rad));

            for (int py = py0; py <= py1; py++)
            {
                float wz = PixToWorldZ(py);
                int row = py * Width;
                for (int px = px0; px <= px1; px++)
                {
                    float wx = PixToWorldX(px);
                    Vector2 rel = new Vector2(wx - f.BottomXZ.x, wz - f.BottomXZ.y);
                    float s = Vector2.Dot(rel, dir);
                    float t = Mathf.Abs(Vector2.Dot(rel, right));
                    if (s >= sMin && s <= sMax && t <= halfW)
                    {
                        int idx = row + px;
                        paved[idx] = true;
                        style[idx] = (byte)f.PavingStyle;
                        dirt[idx] = false;
                        pebbles[idx] = false;
                    }
                }
            }
        }

        static bool TryGetNorthParkSurface(float wx, float wz, out bool isPaved, out byte surfaceStyle)
        {
            if (InRect(wx, wz, -14.9f, -12.0f, 33.8f, 42.6f))
            {
                isPaved = true;
                surfaceStyle = StyleWhite;
                return true;
            }
            if (InRect(wx, wz, -28.5f, -0.8f, 42.5f, 72.6f))
            {
                float dx = wx + 13.45f, dz = wz - 50.55f;
                bool onFountainRing = dx * dx + dz * dz <= 6.20f * 6.20f;
                bool onEWPromenade = InRect(wx, wz, -28.5f, -0.8f, 48.1f, 51.0f);
                bool onNSAlley = InRect(wx, wz, -14.9f, -12.0f, 42.5f, 72.0f);
                bool onNorthBayfront = InRect(wx, wz, -28.0f, -0.8f, 68.8f, 72.2f);
                bool onPergolaPad = InRect(wx, wz, -23.8f, -18.2f, 58.8f, 63.2f);
                bool onPergolaPath = InRect(wx, wz, -18.5f, -14.5f, 59.85f, 62.15f);
                isPaved = onFountainRing || onEWPromenade || onNSAlley || onNorthBayfront || onPergolaPad || onPergolaPath;
                surfaceStyle = StyleWhite;
                return true;
            }
            if (InRect(wx, wz, 0.6f, 8.5f, 43.0f, 73.6f))
            {
                if (InRect(wx, wz, 0.6f, 8.5f, 67.0f, 73.6f))
                {
                    isPaved = true; surfaceStyle = StyleWhite; return true;
                }
                if (InRect(wx, wz, 5.4f, 8.4f, 43.0f, 73.6f) || InRect(wx, wz, 0.6f, 5.4f, 47.5f, 51.1f))
                {
                    isPaved = true; surfaceStyle = StyleConcrete; return true;
                }
                if (InRect(wx, wz, 0.6f, 5.4f, 43.0f, 67.0f))
                {
                    isPaved = false; surfaceStyle = 0; return true;
                }
            }
            isPaved = false;
            surfaceStyle = 0;
            return false;
        }

        static bool TryGetNortheastHardscapeStyle(float wx, float wz, out byte surfaceStyle)
        {
            if (FuyukiNortheastBuilder.IsInNEUpperTerrace(wx, wz))
            {
                surfaceStyle = wz >= 48.6f ? StyleWhite : StyleConcrete;
                return true;
            }
            if (InRect(wx, wz, 17.0f, 23.4f, 26.2f, 73.6f)
                || InRect(wx, wz, 20.0f, 45.6f, 65.0f, 73.6f)
                || InRect(wx, wz, 24.0f, 55.8f, 44.0f, 64.4f)
                || (InRect(wx, wz, 55.8f, 69.5f, 35.0f, 58.2f) && !FuyukiNortheastBuilder.IsInNEUpperTerrace(wx, wz))
                || InRect(wx, wz, 46.2f, 74.0f, 65.8f, 73.6f))
            {
                surfaceStyle = StyleConcrete;
                return true;
            }
            surfaceStyle = 0;
            return false;
        }

        static float DistSqToSegment(float px, float pz, float ax, float az, float bx, float bz)
        {
            float abx = bx - ax, abz = bz - az;
            float len2 = abx * abx + abz * abz;
            float t = len2 > 1e-6f ? Mathf.Clamp01(((px - ax) * abx + (pz - az) * abz) / len2) : 0f;
            float dx = px - (ax + abx * t), dz = pz - (az + abz * t);
            return dx * dx + dz * dz;
        }

        static bool IsRyuudouPaved(float wx, float wz, float h) =>
            (InRect(wx, wz, -86.00f, -73.16f, 15.40f, 34.08f) && h >= 7.10f)
            || InRect(wx, wz, -73.24f, -61.60f, 21.52f, 26.64f)
            || InRect(wx, wz, -79.50f, -75.22f, 33.96f, 45.80f)
            || InRect(wx, wz, -79.50f, -75.22f,  5.40f, 15.50f)
            || InRect(wx, wz, -80.00f, -73.80f,  1.60f,  5.80f)
            || InRect(wx, wz, -74.00f, -68.60f,  2.60f,  5.20f)
            || InRect(wx, wz, -71.20f, -68.60f,  2.60f, 11.48f)
            || InRect(wx, wz, -79.50f, -71.90f, 43.20f, 45.80f)
            || InRect(wx, wz, -74.32f, -72.08f, 43.92f, 60.60f)
            || (InRect(wx, wz, -74.32f, -64.40f, 56.40f, 58.40f) && h >= 4.75f);

        static bool IsInTohsakaBlock(float wx, float wz, float h) =>
            h >= 2.35f && h < 3.10f
            && InRect(wx, wz, -40.50f, -23.00f, -3.20f, 8.50f)
            && (wx - wz) >= -39.50f;

        static bool IsInTohsakaYardLawn(float wx, float wz)
        {
            float dx = wx - (-27.885f);
            float dz = wz - 0.785f;
            float u = dx * 0.9994f + dz * 0.0336f;
            float v = -dx * 0.0351f + dz * 0.9994f;
            return Mathf.Abs(u) <= 2.48f && Mathf.Abs(v) <= 2.66f;
        }

        static bool IsInSchoolPlateau(float wx, float wz, float h) =>
            h >= 3.40f && (InRect(wx, wz, -65.80f, -43.48f, -1.48f, 19.56f)
                || InRect(wx, wz, -43.48f, -36.68f, 10.20f, 26.36f));

        static bool InRect(float x, float z, float xMin, float xMax, float zMin, float zMax) => x >= xMin && x <= xMax && z >= zMin && z <= zMax;

        static float PixToWorldX(int px) => (OriginXSrc + (px + 0.5f) * CellSrc) * 0.01f;
        static float PixToWorldZ(int py) => (OriginYSrc + (py + 0.5f) * CellSrc) * 0.01f;
        static int WorldXToPix(float wx) => Mathf.FloorToInt((wx * 100f - OriginXSrc) / CellSrc);
        static int WorldZToPix(float wz) => Mathf.FloorToInt((wz * 100f - OriginYSrc) / CellSrc);
    }
}
