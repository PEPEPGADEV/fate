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
    public static class FuyukiGroundBaker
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
                    // School courtyard & back passage on 3.84m plateau
                    // Created by ChatGPT/Codex.
                    bool inSchoolPlateau = (InRect(wx, wz, -65.80f, -43.48f, -1.48f, 19.56f) || InRect(wx, wz, -43.48f, -36.68f, 15.55f, 26.36f)) && h >= 3.40f;

                    if ((inMiyamaCommercial || inMiyamaMidStrip || inSchoolPlateau) && !embankment[idx])
                    {
                        paved[idx] = true;
                        if (inSchoolPlateau)
                            style[idx] = StyleGranite;
                        else if (InRect(wx, wz, -27.5f, -9.5f, 19.0f, 31.5f))
                            style[idx] = StyleUrbanDark;
                        else
                            style[idx] = StyleConcrete;
                    }

                    // North-of-School 2.56m paved court/stair approach & west park stair landing
                    if ((InRect(wx, wz, -63.40f, -58.40f, 19.60f, 25.40f) || InRect(wx, wz, -70.40f, -68.60f, 8.20f, 11.48f)) && h >= 2.35f && h < 3.10f)
                    {
                        paved[idx] = true; style[idx] = StyleGranite; dirt[idx] = false; pebbles[idx] = false;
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
                            bool inMainAvenue = InRect(wx, wz, -64.8f, -30.42f, 62.75f, 67.6f);
                            bool inEastOverlook = InRect(wx, wz, -41.4f, -30.42f, 58.0f, 66.2f);
                            bool inHouseDrives = InRect(wx, wz, -51.4f, -49.6f, 66.5f, 71.2f)
                                              || InRect(wx, wz, -47.2f, -45.6f, 66.5f, 71.2f)
                                              || InRect(wx, wz, -42.2f, -40.6f, 66.5f, 71.2f)
                                              || InRect(wx, wz, -37.2f, -35.6f, 66.5f, 71.2f);

                            if (inMansionForecourt || inMainAvenue || inEastOverlook || inHouseDrives)
                            {
                                paved[idx] = true; style[idx] = StyleConcrete;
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

                    // Created by ChatGPT/Codex: Ryuudou Temple courtyard, East/North stairs & clean western lawns
                    if (IsRyuudouPaved(wx, wz, h))
                        { paved[idx] = true; style[idx] = StyleGothic; dirt[idx] = false; pebbles[idx] = false; }
                    else if (InRect(wx, wz, -84.50f, -61.20f, -2.00f, 61.40f) && !inSchoolPlateau && !roadMask[idx])
                    {
                        if (wx <= -66.20f && !InRect(wx, wz, -70.40f, -68.60f, 8.20f, 11.48f) && !InRect(wx, wz, -70.00f, -66.20f, 35.50f, 46.60f))
                            paved[idx] = false;
                        if (!paved[idx]) { dirt[idx] = false; pebbles[idx] = false; }
                    }
                }
            }

            // 4. Clean landings around every added staircase
            foreach (var f in FuyukiStairsBuilder.Flights) PaintFlightLanding(f, paved, style, dirt, pebbles);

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
                    bool inSchoolProt = ((InRect(wx, wz, -65.80f, -43.48f, -1.48f, 19.56f) || InRect(wx, wz, -43.48f, -36.68f, 15.55f, 26.36f)) && h >= 3.40f
                        || ((InRect(wx, wz, -63.40f, -58.40f, 19.60f, 25.40f) || InRect(wx, wz, -70.40f, -68.60f, 8.20f, 11.48f)) && h >= 2.35f && h < 3.10f)) && paved[row + px];
                    bool inNWTerrace = (InRect(wx, wz, -65.2f, -30.42f, 45.1f, 72.5f) || InRect(wx, wz, -23.5f, 35.8f, -16.4f, 16.8f)) && paved[row + px];
                    if (inGraveyardAlley || inSWPark || inSchoolProt || inNWTerrace || IsRyuudouPaved(wx, wz, h))
                        protectedAlleys[row + px] = true;
                    if (InRect(wx, wz, 60.15f, 62.16f, -15.6f, -10.12f) || InRect(wx, wz, 60.15f, 67.32f, -6.48f, -3.72f))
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
                              || f.Name.StartsWith("Stair_15", StringComparison.Ordinal);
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

        static float[] BuildReliefHeightGrid()
        {
            var grid = new float[Width * Height];
            Array.Fill(grid, -999f);

            var reliefRoot = PrefabUtility.LoadPrefabContents(FuyukiStairsBuilder.ReliefPrefabPath);
            var seen = new HashSet<Mesh>();
            try
            {
                foreach (var mf in reliefRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.gameObject.name.StartsWith("relief_", StringComparison.Ordinal)) continue;
                    var mesh = mf.sharedMesh;
                    if (mesh == null || !seen.Add(mesh)) continue;
                    var verts = mesh.vertices;
                    var tris = mesh.triangles;
                    RasterizeTrianglesXZ(verts, tris, null, grid, null);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(reliefRoot);
            }

            // Fill any missed boundary pixel from neighbor
            for (int i = 0; i < grid.Length; i++)
                if (grid[i] <= -500f) grid[i] = 2.56f;
            return grid;
        }

        static bool[] BuildRoadAndSidewalkMask()
        {
            var mask = new bool[Width * Height];
            var arenaRoot = PrefabUtility.LoadPrefabContents("Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab");
            try
            {
                foreach (var mf in arenaRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    string nm = mf.gameObject.name;
                    if (nm != "m_road_asphalt" && nm != "m_road_walk" && !nm.StartsWith("m_bridgepavement", StringComparison.Ordinal))
                        continue;
                    RasterizeMeshXZ(mf, mask);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(arenaRoot);
            }
            return mask;
        }

        static bool[] BuildAllStairMask()
        {
            var mask = new bool[Width * Height];
            var reliefRoot = PrefabUtility.LoadPrefabContents(FuyukiStairsBuilder.ReliefPrefabPath);
            try
            {
                foreach (var mf in reliefRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    string nm = mf.gameObject.name;
                    if (nm.StartsWith("steps_", StringComparison.Ordinal)
                        || nm == "extra_stairs"
                        || nm.StartsWith("AddedStairs_", StringComparison.Ordinal))
                    {
                        RasterizeMeshXZ(mf, mask);
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(reliefRoot);
            }
            // Dilate stair mask slightly so embankments don't encroach on stair edges
            return MorphDilate(mask, 6);
        }

        static bool[] BuildEmbankmentMask(float[] reliefH, bool[] stairMask)
        {
            var raw = new bool[Width * Height];
            float span = 2f * CellMeters;
            for (int py = 1; py < Height - 1; py++)
            {
                int row = py * Width;
                for (int px = 1; px < Width - 1; px++)
                {
                    int idx = row + px;
                    if (stairMask[idx]) continue;
                    float dx = (reliefH[idx + 1] - reliefH[idx - 1]) / span;
                    float dz = (reliefH[idx + Width] - reliefH[idx - Width]) / span;
                    float slope = Mathf.Sqrt(dx * dx + dz * dz);
                    if (slope > 0.24f) raw[idx] = true;
                }
            }
            // Smooth embankments so tiny ripples don't create grass dots inside flat blocks
            var cleaned = MorphOpen(raw, 2);
            cleaned = MorphClose(cleaned, 3);
            RemoveSmallComponents(cleaned, true, 160);
            for (int i = 0; i < cleaned.Length; i++)
            {
                if (stairMask[i]) cleaned[i] = false;
            }
            return cleaned;
        }

        static void RasterizeMeshXZ(MeshFilter mf, bool[] mask)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            RasterizeTrianglesXZ(mesh.vertices, mesh.triangles, mf.transform.localToWorldMatrix, null, mask);
        }

        // Created by ChatGPT/Codex.
        static void RasterizeTrianglesXZ(Vector3[] verts, int[] tris, Matrix4x4? xf, float[] heightGrid, bool[] boolMask)
        {
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                if (xf.HasValue)
                {
                    var m = xf.Value;
                    a = m.MultiplyPoint3x4(a); b = m.MultiplyPoint3x4(b); c = m.MultiplyPoint3x4(c);
                }
                int c0 = Mathf.Max(0, WorldXToPix(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int c1 = Mathf.Min(Width - 1, WorldXToPix(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int r0 = Mathf.Max(0, WorldZToPix(Mathf.Min(a.z, Mathf.Min(b.z, c.z))));
                int r1 = Mathf.Min(Height - 1, WorldZToPix(Mathf.Max(a.z, Mathf.Max(b.z, c.z))));
                float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(den) < 1e-6f) continue;
                float invDen = 1f / den;
                for (int py = r0; py <= r1; py++)
                {
                    float wz = PixToWorldZ(py);
                    int row = py * Width;
                    for (int px = c0; px <= c1; px++)
                    {
                        float wx = PixToWorldX(px);
                        float l0 = ((b.z - c.z) * (wx - c.x) + (c.x - b.x) * (wz - c.z)) * invDen;
                        if (l0 < -0.02f) continue;
                        float l1 = ((c.z - a.z) * (wx - c.x) + (a.x - c.x) * (wz - c.z)) * invDen;
                        if (l1 < -0.02f) continue;
                        float l2 = 1f - l0 - l1;
                        if (l2 < -0.02f) continue;
                        int idx = row + px;
                        if (heightGrid != null)
                        {
                            float wy = a.y * l0 + b.y * l1 + c.y * l2;
                            if (wy > heightGrid[idx]) heightGrid[idx] = wy;
                        }
                        if (boolMask != null) boolMask[idx] = true;
                    }
                }
            }
        }

        static bool[] MorphDilate(bool[] src, int r)
        {
            var dst = new bool[src.Length];
            int r2 = r * r;
            for (int py = 0; py < Height; py++)
            for (int px = 0; px < Width; px++)
            {
                if (!src[py * Width + px]) continue;
                int y0 = Mathf.Max(0, py - r), y1 = Mathf.Min(Height - 1, py + r);
                int x0 = Mathf.Max(0, px - r), x1 = Mathf.Min(Width - 1, px + r);
                for (int yy = y0; yy <= y1; yy++)
                {
                    int dy = yy - py;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        int dx = xx - px;
                        if (dx * dx + dy * dy <= r2) dst[yy * Width + xx] = true;
                    }
                }
            }
            return dst;
        }

        static bool[] MorphErode(bool[] src, int r)
        {
            var inv = new bool[src.Length];
            for (int i = 0; i < src.Length; i++) inv[i] = !src[i];
            var dil = MorphDilate(inv, r);
            for (int i = 0; i < dil.Length; i++) dil[i] = !dil[i];
            return dil;
        }

        static bool[] MorphOpen(bool[] src, int r) => MorphDilate(MorphErode(src, r), r);
        static bool[] MorphClose(bool[] src, int r) => MorphErode(MorphDilate(src, r), r);

        static void RemoveSmallComponents(bool[] mask, bool targetVal, int minArea)
        {
            int n = mask.Length;
            var visited = new bool[n];
            var q = new int[n];
            var comp = new List<int>(1024);
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            for (int i = 0; i < n; i++)
            {
                if (visited[i] || mask[i] != targetVal) continue;
                int qh = 0, qt = 0;
                q[qt++] = i;
                visited[i] = true;
                comp.Clear();
                while (qh < qt)
                {
                    int cur = q[qh++];
                    comp.Add(cur);
                    int r = cur / Width, c = cur % Width;
                    for (int d = 0; d < 4; d++)
                    {
                        int nr = r + dy[d], nc = c + dx[d];
                        if (nr < 0 || nr >= Height || nc < 0 || nc >= Width) continue;
                        int ni = nr * Width + nc;
                        if (!visited[ni] && mask[ni] == targetVal)
                        {
                            visited[ni] = true;
                            q[qt++] = ni;
                        }
                    }
                }
                if (comp.Count < minArea)
                {
                    bool flip = !targetVal;
                    for (int k = 0; k < comp.Count; k++)
                        mask[comp[k]] = flip;
                }
            }
        }

        static void PropagateNearestStyle(bool[] paved, byte[] style, int maxRadiusPx)
        {
            int n = paved.Length;
            var dist = new int[n];
            Array.Fill(dist, int.MaxValue);
            var q = new int[n];
            int qh = 0, qt = 0;
            for (int i = 0; i < n; i++)
            {
                if (paved[i])
                {
                    dist[i] = 0;
                    q[qt++] = i;
                }
            }
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (qh < qt)
            {
                int cur = q[qh++];
                int dCur = dist[cur];
                if (dCur >= maxRadiusPx) continue;
                int r = cur / Width, c = cur % Width;
                byte st = style[cur];
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + dy[d], nc = c + dx[d];
                    if (nr < 0 || nr >= Height || nc < 0 || nc >= Width) continue;
                    int ni = nr * Width + nc;
                    if (dCur + 1 < dist[ni])
                    {
                        dist[ni] = dCur + 1;
                        style[ni] = st;
                        q[qt++] = ni;
                    }
                }
            }
        }

        // Exact 2D Euclidean Distance Transform (Felzenszwalb & Huttenlocher)
        static float[] ComputeSignedDistanceSrc(bool[] mask)
        {
            float[] inDist = Edt2D(mask, target: false);
            float[] outDist = Edt2D(mask, target: true);
            var sdf = new float[mask.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                float d = mask[i] ? (inDist[i] - 0.5f) * CellSrc : -(outDist[i] - 0.5f) * CellSrc;
                sdf[i] = d;
            }
            return sdf;
        }

        static float[] Edt2D(bool[] mask, bool target)
        {
            const float Inf = 1e12f;
            int n = Width * Height;
            var f = new float[n];
            for (int i = 0; i < n; i++) f[i] = (mask[i] == target) ? 0f : Inf;

            int maxDim = Mathf.Max(Width, Height);
            var v = new int[maxDim];
            var z = new float[maxDim + 1];
            var d = new float[maxDim];
            var colBuf = new float[Height];

            // Transform columns
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++) colBuf[y] = f[y * Width + x];
                Edt1D(colBuf, Height, v, z, d);
                for (int y = 0; y < Height; y++) f[y * Width + x] = d[y];
            }

            // Transform rows
            var rowBuf = new float[Width];
            for (int y = 0; y < Height; y++)
            {
                int row = y * Width;
                for (int x = 0; x < Width; x++) rowBuf[x] = f[row + x];
                Edt1D(rowBuf, Width, v, z, d);
                for (int x = 0; x < Width; x++) f[row + x] = Mathf.Sqrt(d[x]);
            }
            return f;
        }

        static void Edt1D(float[] f, int n, int[] v, float[] z, float[] d)
        {
            int k = 0;
            v[0] = 0;
            z[0] = -1e12f;
            z[1] = 1e12f;
            for (int q = 1; q < n; q++)
            {
                float s;
                while (true)
                {
                    s = ((f[q] + q * (float)q) - (f[v[k]] + v[k] * (float)v[k])) / (2f * q - 2f * v[k]);
                    if (s > z[k]) break;
                    k--;
                }
                k++;
                v[k] = q;
                z[k] = s;
                z[k + 1] = 1e12f;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                float dx = q - v[k];
                d[q] = dx * dx + f[v[k]];
            }
        }

        static byte EncodeSdf(float dSrc) =>
            (byte)Mathf.Clamp(Mathf.RoundToInt(127.5f + dSrc / SdfRangeSrc * 127.5f), 0, 255);

        static void EnsureBaselineBackups()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OrigMapBackupPath) ?? "Temp");
            if (!File.Exists(OrigMapBackupPath))
                File.Copy(GroundMapPath, OrigMapBackupPath);
            if (!File.Exists(OrigStyleBackupPath))
                File.Copy(GroundStylePath, OrigStyleBackupPath);
        }

        static Texture2D LoadUncompressedPng(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            tex.LoadImage(File.ReadAllBytes(path));
            return tex;
        }

        static void WritePng(string assetPath, Color32[] pixels, FilterMode filterMode)
        {
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                ti.sRGBTexture = false;
                ti.mipmapEnabled = false;
                ti.filterMode = filterMode;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.SaveAndReimport();
            }
        }

        // Created by ChatGPT/Codex.
        static bool IsRyuudouPaved(float wx, float wz, float h) =>
            (InRect(wx, wz, -86.00f, -73.16f, 16.00f, 34.08f) && h >= 7.10f)
            || InRect(wx, wz, -73.24f, -61.60f, 21.52f, 26.64f)
            || InRect(wx, wz, -79.50f, -75.22f, 33.96f, 45.80f)
            || InRect(wx, wz, -79.50f, -71.90f, 43.20f, 45.80f)
            || InRect(wx, wz, -74.32f, -72.08f, 43.92f, 60.60f)
            || (InRect(wx, wz, -74.32f, -64.40f, 56.40f, 58.40f) && h >= 4.75f);

        static bool InRect(float x, float z, float xMin, float xMax, float zMin, float zMax) => x >= xMin && x <= xMax && z >= zMin && z <= zMax;

        static float PixToWorldX(int px) => (OriginXSrc + (px + 0.5f) * CellSrc) * 0.01f;
        static float PixToWorldZ(int py) => (OriginYSrc + (py + 0.5f) * CellSrc) * 0.01f;
        static int WorldXToPix(float wx) => Mathf.FloorToInt((wx * 100f - OriginXSrc) / CellSrc);
        static int WorldZToPix(float wz) => Mathf.FloorToInt((wz * 100f - OriginYSrc) / CellSrc);
    }
}
