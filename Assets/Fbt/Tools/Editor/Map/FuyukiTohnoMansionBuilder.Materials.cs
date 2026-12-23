using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiTohnoMansionBuilder
    {
        sealed class MansionMaterials
        {
            public Material Plaster, PlasterTrim, Parquet, Mahogany, MahoganyDark;
            public Material CarpetRed, CarpetGold, CurtainGreen, Marble;
            public Material Brass, WindowGlass, DoorGlass, BulbGlow, SunPatch;
            public Material CreamFabric, Terracotta, Foliage, FireEmber;
            public Material BooksRed, BooksBlue, BooksGreen, PaintingCanvas, SlateSkirt;
            public Material CheckeredMarble, Tatami, GardenStone, GardenLawn, ForestFloor, RoseBush, FountainWater, PianoBlack;
            public Material DoorIvory, DoorPanelShadow, ShojiPaper, KitchenTile, Gravel, SlateRoof, WroughtIron;
        }

        static float SmoothStep01(float edge0, float edge1, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        static MansionMaterials BuildMansionMaterials()
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            EnsurePlasterTextures(out var plasterAlb, out var plasterNorm);
            EnsureParquetTextures(out var parquetAlb, out var parquetNorm);
            EnsureMahoganyTextures(out var woodAlb, out var woodNorm);
            EnsureCarpetRedTextures(out var carpetAlb, out var carpetNorm);
            EnsureCarpetGoldTextures(out var goldAlb, out var goldNorm);
            EnsureCurtainTextures(out var curtainAlb, out var curtainNorm);
            EnsureMarbleTextures(out var marbleAlb, out var marbleNorm);
            EnsurePaintingTexture(out var paintingAlb, out var paintingNorm);
            EnsureCheckeredMarbleTextures(out var checkerAlb, out var checkerNorm);
            EnsureTatamiTextures(out var tatamiAlb, out var tatamiNorm);
            EnsureGardenStoneTextures(out var stoneAlb, out var stoneNorm);
            EnsureGardenLawnTextures(out var lawnAlb, out var lawnNorm);
            EnsureForestFloorTextures(out var forestAlb, out var forestNorm);
            EnsureRoseBushTextures(out var roseAlb, out var roseNorm);
            EnsureKitchenTileTextures(out var kitchenAlb, out var kitchenNorm);
            EnsureGravelTextures(out var gravelAlb, out var gravelNorm);
            var windowGlassTex = EnsureWindowGlassTexture();
            var sunPatchTex = EnsureSunPatchTexture();

            var sunPatchMat = BuildSoftSunPatchMaterial(sunPatchTex);

            return new MansionMaterials
            {
                Plaster = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_plaster.mat", litShader,
                    baseColor: new Color(0.95f, 0.94f, 0.92f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.45f,
                    tiling: new Vector2(0.45f, 0.45f), smoothness: 0.16f, metallic: 0.0f),

                PlasterTrim = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_plaster_trim.mat", litShader,
                    baseColor: new Color(0.98f, 0.97f, 0.95f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.22f,
                    tiling: new Vector2(0.60f, 0.60f), smoothness: 0.34f, metallic: 0.0f),

                Parquet = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_parquet.mat", litShader,
                    baseColor: new Color(0.84f, 0.78f, 0.72f, 1f),
                    baseMap: parquetAlb, bumpMap: parquetNorm, bumpScale: 0.60f,
                    tiling: new Vector2(0.85f, 0.85f), smoothness: 0.40f, metallic: 0.02f),

                Mahogany = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_mahogany.mat", litShader,
                    baseColor: new Color(0.88f, 0.84f, 0.80f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.90f,
                    tiling: new Vector2(0.55f, 0.55f), smoothness: 0.34f, metallic: 0.04f),

                MahoganyDark = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_mahogany_dark.mat", litShader,
                    baseColor: new Color(0.58f, 0.54f, 0.50f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.60f,
                    tiling: new Vector2(0.32f, 0.32f), smoothness: 0.28f, metallic: 0.04f),

                CarpetRed = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_carpet_red.mat", litShader,
                    baseColor: new Color(0.94f, 0.90f, 0.90f, 1f),
                    baseMap: carpetAlb, bumpMap: carpetNorm, bumpScale: 0.65f,
                    tiling: new Vector2(0.65f, 0.65f), smoothness: 0.08f, metallic: 0.0f),

                CarpetGold = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_carpet_gold.mat", litShader,
                    baseColor: new Color(0.92f, 0.88f, 0.80f, 1f),
                    baseMap: goldAlb, bumpMap: goldNorm, bumpScale: 0.55f,
                    tiling: new Vector2(0.85f, 0.85f), smoothness: 0.18f, metallic: 0.16f),

                CurtainGreen = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_curtain_green.mat", litShader,
                    baseColor: new Color(0.92f, 0.95f, 0.93f, 1f),
                    baseMap: curtainAlb, bumpMap: curtainNorm, bumpScale: 1.25f,
                    tiling: new Vector2(0.95f, 0.60f), smoothness: 0.14f, metallic: 0.0f),

                Marble = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_marble.mat", litShader,
                    baseColor: new Color(0.94f, 0.93f, 0.90f, 1f),
                    baseMap: marbleAlb, bumpMap: marbleNorm, bumpScale: 0.24f,
                    tiling: new Vector2(0.38f, 0.38f), smoothness: 0.56f, metallic: 0.03f),

                Brass = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_brass.mat", litShader,
                    baseColor: new Color(0.84f, 0.67f, 0.32f, 1f),
                    baseMap: null, bumpMap: null, bumpScale: 1f,
                    tiling: Vector2.one, smoothness: 0.72f, metallic: 0.82f,
                    emission: new Color(0.10f, 0.07f, 0.02f, 1f)),

                // Luminous sunlit sky-daylight window glazing (Refs 2 & 4: soft pale misty daylight so white mullions pop cleanly!).
                WindowGlass = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_window_glass.mat", litShader,
                    baseColor: new Color(0.76f, 0.84f, 0.92f, 1f),
                    baseMap: windowGlassTex, bumpMap: null, bumpScale: 1f,
                    tiling: new Vector2(0.35f, 0.35f), smoothness: 0.28f, metallic: 0.04f,
                    emission: new Color(0.28f, 0.36f, 0.45f, 1f)),

                DoorGlass = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_door_glass.mat", litShader,
                    baseColor: new Color(0.58f, 0.60f, 0.58f, 1f),
                    baseMap: plasterAlb, bumpMap: null, bumpScale: 1f,
                    tiling: new Vector2(0.9f, 0.9f), smoothness: 0.78f, metallic: 0.08f,
                    emission: new Color(0.07f, 0.08f, 0.085f, 1f)),

                BulbGlow = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_bulb_glow.mat", litShader,
                    baseColor: new Color(1.0f, 0.96f, 0.86f, 1f),
                    baseMap: null, bumpMap: null, bumpScale: 1f,
                    tiling: Vector2.one, smoothness: 0.60f, metallic: 0.0f,
                    emission: new Color(1.85f, 1.52f, 1.02f, 1f)),

                SunPatch = sunPatchMat,

                CreamFabric = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_cream_fabric.mat", litShader,
                    baseColor: new Color(0.91f, 0.88f, 0.82f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.35f,
                    tiling: new Vector2(1.2f, 1.2f), smoothness: 0.12f, metallic: 0.0f),

                Terracotta = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_terracotta.mat", litShader,
                    baseColor: new Color(0.76f, 0.36f, 0.26f, 1f),
                    baseMap: carpetAlb, bumpMap: carpetNorm, bumpScale: 0.35f,
                    tiling: new Vector2(1.2f, 1.2f), smoothness: 0.10f, metallic: 0.0f),

                Foliage = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_foliage.mat", litShader,
                    baseColor: new Color(0.14f, 0.34f, 0.16f, 1f),
                    baseMap: curtainAlb, bumpMap: curtainNorm, bumpScale: 0.55f,
                    tiling: new Vector2(1.2f, 1.2f), smoothness: 0.26f, metallic: 0.0f),

                FireEmber = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_fire_ember.mat", litShader,
                    baseColor: new Color(1.0f, 0.55f, 0.14f, 1f),
                    baseMap: null, bumpMap: null, bumpScale: 1f,
                    tiling: Vector2.one, smoothness: 0.15f, metallic: 0.0f,
                    emission: new Color(2.80f, 1.05f, 0.20f, 1f)),

                BooksRed = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_books_red.mat", litShader,
                    baseColor: new Color(0.68f, 0.16f, 0.18f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.40f,
                    tiling: new Vector2(1.4f, 1.4f), smoothness: 0.30f, metallic: 0.06f),
                BooksBlue = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_books_blue.mat", litShader,
                    baseColor: new Color(0.20f, 0.32f, 0.56f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.40f,
                    tiling: new Vector2(1.4f, 1.4f), smoothness: 0.30f, metallic: 0.06f),
                BooksGreen = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_books_green.mat", litShader,
                    baseColor: new Color(0.20f, 0.46f, 0.26f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.40f,
                    tiling: new Vector2(1.4f, 1.4f), smoothness: 0.30f, metallic: 0.06f),

                PaintingCanvas = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_painting.mat", litShader,
                    baseColor: Color.white,
                    baseMap: paintingAlb, bumpMap: paintingNorm, bumpScale: 0.35f,
                    tiling: new Vector2(0.55f, 0.55f), smoothness: 0.30f, metallic: 0.04f),

                SlateSkirt = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_slate_skirt.mat", litShader,
                    baseColor: new Color(0.085f, 0.082f, 0.098f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.35f,
                    tiling: new Vector2(0.15f, 0.15f), smoothness: 0.14f, metallic: 0.02f),

                // Refined travertine-cream & soft warm-slate palace marble tiles for Ballroom & Conservatory.
                CheckeredMarble = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_checker_marble.mat", litShader,
                    baseColor: new Color(0.96f, 0.95f, 0.92f, 1f),
                    baseMap: checkerAlb, bumpMap: checkerNorm, bumpScale: 0.45f,
                    tiling: new Vector2(0.42f, 0.42f), smoothness: 0.48f, metallic: 0.03f),

                // Woven golden straw Japanese 2:1 rectangular tatami mats with deep indigo cloth borders (heri) for Kohaku's Annex!
                Tatami = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_tatami.mat", litShader,
                    baseColor: new Color(0.95f, 0.93f, 0.87f, 1f),
                    baseMap: tatamiAlb, bumpMap: tatamiNorm, bumpScale: 0.85f,
                    tiling: new Vector2(0.42f, 0.42f), smoothness: 0.14f, metallic: 0.0f),

                // Grand square sunlit pale Tohno courtyard limestone flagstones (Ref 1 exterior)!
                GardenStone = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_garden_stone.mat", litShader,
                    baseColor: new Color(0.95f, 0.93f, 0.89f, 1f),
                    baseMap: stoneAlb, bumpMap: stoneNorm, bumpScale: 0.50f,
                    tiling: new Vector2(0.38f, 0.38f), smoothness: 0.18f, metallic: 0.02f),

                // Manicured estate garden lawn turf for the North Rose Garden & inner estate grounds.
                GardenLawn = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_garden_lawn.mat", litShader,
                    baseColor: new Color(0.84f, 0.90f, 0.82f, 1f),
                    baseMap: lawnAlb, bumpMap: lawnNorm, bumpScale: 0.70f,
                    tiling: new Vector2(0.28f, 0.28f), smoothness: 0.06f, metallic: 0.0f),

                // Natural shaded woodland floor (moss, pine needles, dark loam) outside the estate walls.
                ForestFloor = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_forest_floor.mat", litShader,
                    baseColor: new Color(0.82f, 0.84f, 0.78f, 1f),
                    baseMap: forestAlb, bumpMap: forestNorm, bumpScale: 0.95f,
                    tiling: new Vector2(0.11f, 0.11f), smoothness: 0.05f, metallic: 0.0f),

                // Lush rose garden hedges speckled with crimson & blush roses.
                RoseBush = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_rose_bush.mat", litShader,
                    baseColor: Color.white,
                    baseMap: roseAlb, bumpMap: roseNorm, bumpScale: 1.15f,
                    tiling: new Vector2(0.85f, 0.85f), smoothness: 0.16f, metallic: 0.0f),

                // Clear azure-turquoise reflecting pool water in the Rose Garden marble fountain.
                FountainWater = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_fountain_water.mat", litShader,
                    baseColor: new Color(0.14f, 0.52f, 0.76f, 1f),
                    baseMap: null, bumpMap: marbleNorm, bumpScale: 0.20f,
                    tiling: new Vector2(0.45f, 0.45f), smoothness: 0.58f, metallic: 0.12f,
                    emission: new Color(0.05f, 0.20f, 0.30f, 1f)),

                // Polished concert grand piano ebony lacquer.
                PianoBlack = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_piano_black.mat", litShader,
                    baseColor: new Color(0.06f, 0.06f, 0.075f, 1f),
                    baseMap: null, bumpMap: null, bumpScale: 1f,
                    tiling: Vector2.one, smoothness: 0.78f, metallic: 0.12f),

                // Crisp alabaster swinging double door leaves & sculpted recessed panel contrast (matching Ref 4!).
                DoorIvory = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_door_ivory.mat", litShader,
                    baseColor: new Color(0.96f, 0.95f, 0.92f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.20f,
                    tiling: new Vector2(0.75f, 0.75f), smoothness: 0.34f, metallic: 0.02f),

                DoorPanelShadow = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_door_panel_shadow.mat", litShader,
                    baseColor: new Color(0.76f, 0.74f, 0.70f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.32f,
                    tiling: new Vector2(0.75f, 0.75f), smoothness: 0.24f, metallic: 0.02f),

                // Warm translucent washi rice-paper glow for Kohaku's shoji screens & windows.
                ShojiPaper = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_shoji_paper.mat", litShader,
                    baseColor: new Color(0.94f, 0.89f, 0.76f, 1f),
                    baseMap: plasterAlb, bumpMap: null, bumpScale: 1f,
                    tiling: new Vector2(1.4f, 1.4f), smoothness: 0.08f, metallic: 0.0f,
                    emission: new Color(0.28f, 0.22f, 0.12f, 1f)),

                // Warm European mansion terracotta & cream quarry tiles for SE Servants' Kitchen (calm large flagstones, zero strobe!).
                KitchenTile = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_kitchen_tile.mat", litShader,
                    baseColor: new Color(0.95f, 0.92f, 0.88f, 1f),
                    baseMap: kitchenAlb, bumpMap: kitchenNorm, bumpScale: 0.55f,
                    tiling: new Vector2(0.32f, 0.32f), smoothness: 0.24f, metallic: 0.02f),

                // Speckled dark estate carriage gravel & rustic garden borders (Ref 1 exterior foreground!).
                Gravel = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_gravel.mat", litShader,
                    baseColor: new Color(0.86f, 0.86f, 0.88f, 1f),
                    baseMap: gravelAlb, bumpMap: gravelNorm, bumpScale: 1.25f,
                    tiling: new Vector2(0.65f, 0.65f), smoothness: 0.06f, metallic: 0.0f),

                // Cool blue-charcoal Baroque slate roof / stone trim (Ref 1 mansard roof tone!).
                SlateRoof = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_slate_roof.mat", litShader,
                    baseColor: new Color(0.22f, 0.25f, 0.32f, 1f),
                    baseMap: stoneAlb, bumpMap: stoneNorm, bumpScale: 0.45f,
                    tiling: new Vector2(0.55f, 0.55f), smoothness: 0.26f, metallic: 0.14f),

                // Forged dark-charcoal estate wrought iron for perimeter fence pickets, front gates & avenue lamps.
                WroughtIron = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_wrought_iron.mat", litShader,
                    baseColor: new Color(0.10f, 0.11f, 0.13f, 1f),
                    baseMap: null, bumpMap: null, bumpScale: 1f,
                    tiling: Vector2.one, smoothness: 0.42f, metallic: 0.68f),
            };
        }

        static void EnsurePlasterTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 256;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float hv = Mathf.Clamp01(0.55f * FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 4, 101) + 0.45f * FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 18, 211));
                    h[y * N + x] = hv;
                    float shade = 0.93f + 0.07f * hv;
                    c[y * N + x] = new Color(shade, shade * 0.992f, shade * 0.978f, 1f);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_plaster_albedo.png", TexRoot + "tohno_plaster_normal.png", N, c, h, 0.65f, out alb, out nrm);
        }

        static void EnsureParquetTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            // Rich fine dark-walnut hardwood strips matching Refs 2, 3 & 4 (NO chunky cartoon tiles!).
            const int PlanksX = 12, PlanksY = 4;
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float px = u * PlanksX;
                    int colIdx = Mathf.FloorToInt(px) % PlanksX;
                    float fx = px - Mathf.Floor(px);
                    float py = (v + (colIdx % 3) * (1f / (3f * PlanksY))) * PlanksY;
                    int rowIdx = Mathf.FloorToInt(py) % PlanksY;
                    float fy = py - Mathf.Floor(py);
                    float bevel = SmoothStep01(0.012f, 0.048f, Mathf.Min(fx, 1f - fx)) * SmoothStep01(0.006f, 0.026f, Mathf.Min(fy, 1f - fy));
                    int plankId = colIdx * 37 + rowIdx * 17 + 13;
                    float plankTone = 0.88f + 0.22f * FuyukiDistrictUtils.Hash01(plankId);
                    float grain = FuyukiDistrictUtils.SeamlessFbm(u * 4f + plankId * 0.17f, v * 0.6f, 4, 4, 307);
                    float streaks = 0.5f + 0.5f * Mathf.Sin((u * 32f + grain * 2.0f) * Mathf.PI * 2f);
                    h[y * N + x] = Mathf.Clamp01(bevel * (0.76f + 0.16f * grain + 0.08f * streaks));
                    Color deep = new Color(0.175f, 0.105f, 0.064f, 1f);
                    Color warm = new Color(0.38f, 0.235f, 0.138f, 1f) * plankTone;
                    Color wood = Color.Lerp(deep, warm, 0.42f + 0.58f * (0.65f * grain + 0.35f * streaks));
                    c[y * N + x] = Color.Lerp(new Color(0.11f, 0.068f, 0.042f, 1f), wood, 0.35f + 0.65f * bevel);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_parquet_albedo.png", TexRoot + "tohno_parquet_normal.png", N, c, h, 1.15f, out alb, out nrm);
        }

        static void EnsureMahoganyTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float warp = (FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 4, 401) - 0.5f) * 0.12f;
                    float rings = 0.5f + 0.5f * Mathf.Sin((u * 10f + warp * 8f) * Mathf.PI * 2f);
                    float fiber = FuyukiDistrictUtils.SeamlessFbm(u * 2f, v, 4, 8, 433);
                    float fine = FuyukiDistrictUtils.SeamlessFbm(u, v, 2, 28, 467);
                    float hv = Mathf.Clamp01(0.42f * rings + 0.40f * fiber + 0.18f * fine);
                    h[y * N + x] = hv;
                    c[y * N + x] = Color.Lerp(new Color(0.145f, 0.088f, 0.058f, 1f), new Color(0.32f, 0.195f, 0.125f, 1f), hv);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_mahogany_albedo.png", TexRoot + "tohno_mahogany_normal.png", N, c, h, 1.35f, out alb, out nrm);
        }

        static void EnsureCarpetRedTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float velvet = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 6, 509);
                    float pile = FuyukiDistrictUtils.SeamlessFbm(u, v, 2, 42, 541);
                    float du = Mathf.Abs(((u * 6f) % 1f) - 0.5f);
                    float dv = Mathf.Abs(((v * 6f) % 1f) - 0.5f);
                    float damask = SmoothStep01(0.38f, 0.46f, du + dv) * (1f - SmoothStep01(0.47f, 0.54f, du + dv));
                    h[y * N + x] = Mathf.Clamp01(0.50f * velvet + 0.35f * pile + 0.15f * damask);
                    // Rich deep Tsukihime royal burgundy-crimson velvet (matching Ref 2!).
                    Color col = Color.Lerp(new Color(0.28f, 0.026f, 0.044f, 1f), new Color(0.49f, 0.055f, 0.078f, 1f), 0.35f + 0.65f * velvet);
                    c[y * N + x] = col * (0.94f + 0.10f * pile + 0.06f * damask);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_carpet_red_albedo.png", TexRoot + "tohno_carpet_red_normal.png", N, c, h, 0.95f, out alb, out nrm);
        }

        static void EnsureCarpetGoldTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 256;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float hv = Mathf.Clamp01(0.55f * FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 24, 601) + 0.45f * (0.5f + 0.5f * Mathf.Cos(u * 12f * Mathf.PI * 2f)));
                    h[y * N + x] = hv;
                    c[y * N + x] = Color.Lerp(new Color(0.62f, 0.48f, 0.19f, 1f), new Color(0.78f, 0.64f, 0.28f, 1f), hv);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_carpet_gold_albedo.png", TexRoot + "tohno_carpet_gold_normal.png", N, c, h, 0.85f, out alb, out nrm);
        }

        static void EnsureCurtainTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float pleat = 0.5f + 0.5f * Mathf.Sin(u * 8f * Mathf.PI * 2f);
                    float hv = Mathf.Clamp01(0.70f * pleat + 0.30f * FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 18, 701));
                    h[y * N + x] = hv;
                    c[y * N + x] = Color.Lerp(new Color(0.075f, 0.24f, 0.125f, 1f), new Color(0.17f, 0.48f, 0.26f, 1f), hv);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_curtain_green_albedo.png", TexRoot + "tohno_curtain_green_normal.png", N, c, h, 2.2f, out alb, out nrm);
        }

        static void EnsureMarbleTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 256;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    // Soft natural Carrara marble micro-clouding + subtle diagonal mineral veining (NO cartoon grey worms!).
                    float cloud = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 3, 809);
                    float fine = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 12, 853);
                    float vein1 = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u + v + cloud * 1.15f) * Mathf.PI)), 9f);
                    float vein2 = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u * 2f - v + fine * 0.85f) * Mathf.PI)), 12f) * 0.55f;
                    float vein = Mathf.Clamp01(vein1 * 0.48f + vein2 * 0.32f);
                    h[y * N + x] = Mathf.Clamp01(0.86f - 0.18f * vein + 0.12f * fine);
                    Color stone = Color.Lerp(new Color(0.92f, 0.90f, 0.86f, 1f), new Color(0.97f, 0.96f, 0.93f, 1f), 0.5f * cloud + 0.5f * fine);
                    c[y * N + x] = Color.Lerp(stone, new Color(0.73f, 0.71f, 0.68f, 1f), vein * 0.55f);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_marble_albedo.png", TexRoot + "tohno_marble_normal.png", N, c, h, 0.35f, out alb, out nrm);
        }

        static void EnsurePaintingTexture(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 256;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float brush = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 10, 907);
                    float skyGrad = Mathf.Clamp01((v - 0.35f) / 0.65f);
                    float hill = 0.32f + 0.14f * Mathf.Sin(u * Mathf.PI * 2f) + 0.06f * brush;
                    Color sky = Color.Lerp(new Color(0.68f, 0.54f, 0.38f, 1f), new Color(0.24f, 0.30f, 0.42f, 1f), skyGrad);
                    Color land = Color.Lerp(new Color(0.13f, 0.16f, 0.11f, 1f), new Color(0.32f, 0.25f, 0.16f, 1f), brush);
                    Color col = v > hill ? sky : land;
                    float moon = 1f - SmoothStep01(0.05f, 0.16f, Vector2.Distance(new Vector2(u, v), new Vector2(0.68f, 0.74f)));
                    col = Color.Lerp(col, new Color(0.95f, 0.90f, 0.76f, 1f), moon * 0.75f);
                    h[y * N + x] = 0.5f + 0.3f * brush;
                    c[y * N + x] = col;
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_painting_albedo.png", TexRoot + "tohno_painting_normal.png", N, c, h, 0.45f, out alb, out nrm);
        }

        static void EnsureCheckeredMarbleTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            const int Tiles = 4;
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float tx = u * Tiles;
                    float ty = v * Tiles;
                    int ix = Mathf.FloorToInt(tx);
                    int iy = Mathf.FloorToInt(ty);
                    float fx = tx - ix;
                    float fy = ty - iy;
                    float edge = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                    float bevel = SmoothStep01(0.008f, 0.032f, edge);
                    bool lightTile = ((ix + iy) & 1) == 0;
                    float warp = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 6, 1013);
                    float vein = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u * 4f + v * 3f + warp * 1.8f) * Mathf.PI)), 8f);
                    h[y * N + x] = bevel * (0.86f - 0.22f * vein);
                    // Aristocratic cream travertine vs soft warm-charcoal veined marble (high elegance, zero strobe glare).
                    Color baseC = lightTile
                        ? Color.Lerp(new Color(0.90f, 0.87f, 0.81f, 1f), new Color(0.74f, 0.70f, 0.64f, 1f), vein * 0.42f)
                        : Color.Lerp(new Color(0.41f, 0.42f, 0.46f, 1f), new Color(0.56f, 0.57f, 0.60f, 1f), vein * 0.44f);
                    c[y * N + x] = Color.Lerp(new Color(0.28f, 0.28f, 0.30f, 1f), baseC, bevel);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_checker_marble_albedo.png", TexRoot + "tohno_checker_marble_normal.png", N, c, h, 0.95f, out alb, out nrm);
        }

        static void EnsureTatamiTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            // Authentic traditional 2:1 rectangular Japanese tatami layout (classic interlocking horizontal & vertical mats!).
            // Tile divided into 4×4 sub-squares; mats pair up as 2×1 & 1×2 rectangles in the iconic tatami pinwheel!
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float gx = u * 4f, gy = v * 4f;
                    int qx = Mathf.FloorToInt(gx) & 3;
                    int qy = Mathf.FloorToInt(gy) & 3;
                    float fx = gx - Mathf.Floor(gx);
                    float fy = gy - Mathf.Floor(gy);
                    // Pinwheel pairing of 8 rectangular 2:1 tatami mats across the 4×4 grid:
                    // Row pairs: horizontal mats at (0-1,0), (2-3,1), (0-1,2), (2-3,3); vertical mats at (2,0-1), (3,0-1), (0,2-3)...
                    // Even simpler clean traditional staggered 2:1 running-bond tatami: 2 rows of horizontal 2:1 mats alternating offset!
                    float matU = (qy % 2 == 0) ? (u * 2f) % 1f : ((u + 0.25f) * 2f) % 1f;
                    float matV = fy;
                    int matId = ((qy % 2 == 0) ? Mathf.FloorToInt(u * 2f) : Mathf.FloorToInt((u + 0.25f) * 2f)) * 13 + qy * 29;
                    bool isHeri = matV < 0.055f || matV > 0.945f; // Traditional dark cloth heri borders along long edges!
                    bool isEndSeam = matU < 0.014f || matU > 0.986f;
                    float weave = 0.5f + 0.5f * Mathf.Sin(matU * 110f * Mathf.PI * 2f);
                    float reed = FuyukiDistrictUtils.SeamlessFbm(u * 3f, v * 10f, 3, 8, 1109);
                    float matTone = 0.94f + 0.11f * FuyukiDistrictUtils.Hash01(matId);
                    h[y * N + x] = (isHeri || isEndSeam) ? 0.28f : Mathf.Clamp01(0.55f * reed + 0.45f * weave);
                    Color straw = Color.Lerp(new Color(0.64f, 0.62f, 0.41f, 1f), new Color(0.79f, 0.76f, 0.51f, 1f), 0.45f * reed + 0.55f * weave) * matTone;
                    Color heri = new Color(0.11f, 0.16f, 0.14f, 1f);
                    Color seam = new Color(0.32f, 0.30f, 0.20f, 1f);
                    c[y * N + x] = isHeri ? heri : (isEndSeam ? seam : straw);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_tatami_albedo.png", TexRoot + "tohno_tatami_normal.png", N, c, h, 1.25f, out alb, out nrm);
        }

        static void EnsureGardenStoneTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            // Grand square sunlit pale Tohno courtyard limestone flagstones (exact Ref 1 square slab grid!).
            const int Grid = 3;
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float gx = u * Grid;
                    float gy = v * Grid;
                    int ix = Mathf.FloorToInt(gx);
                    int iy = Mathf.FloorToInt(gy);
                    float fx = gx - ix;
                    float fy = gy - iy;
                    float bevel = SmoothStep01(0.008f, 0.032f, Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy)));
                    float tone = 0.93f + 0.12f * FuyukiDistrictUtils.Hash01(ix * 41 + iy * 19 + 5);
                    float grain = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 8, 1217);
                    h[y * N + x] = bevel * (0.74f + 0.26f * grain);
                    Color stone = new Color(0.87f, 0.84f, 0.78f, 1f) * tone * (0.93f + 0.12f * grain);
                    c[y * N + x] = Color.Lerp(new Color(0.60f, 0.57f, 0.52f, 1f), stone, bevel);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_garden_stone_albedo.png", TexRoot + "tohno_garden_stone_normal.png", N, c, h, 1.10f, out alb, out nrm);
        }

        static Texture2D EnsureSunPatchTexture()
        {
            // Soft Gaussian-feathered sunlit 2x2 windowpane pool (authentic Ref 2 sunlight glow on burgundy velvet, zero hard cardboard edges!).
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)(N - 1);
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)(N - 1);
                    // Outer soft window frame falloff.
                    float envX = SmoothStep01(0.06f, 0.17f, u) * SmoothStep01(0.06f, 0.17f, 1f - u);
                    float envY = SmoothStep01(0.06f, 0.17f, v) * SmoothStep01(0.06f, 0.17f, 1f - v);
                    // Soft sunlit mullion cross shadow separating the 4 glowing windowpanes!
                    float barX = SmoothStep01(0.020f, 0.068f, Mathf.Abs(u - 0.5f));
                    float barY = SmoothStep01(0.020f, 0.068f, Mathf.Abs(v - 0.5f));
                    float mask = envX * envY * barX * barY;
                    // Gentle warm directional sunlight gradient brighter near south-east corner (luminous Ref 2 core!).
                    float grad = 0.84f + 0.24f * (1f - v);
                    float core = Mathf.Pow(mask, 0.75f);
                    float alpha = Mathf.Clamp01(core * 0.58f * grad);
                    c[y * N + x] = new Color(1.00f, 0.94f, 0.83f, alpha);
                }
            }
            tex.SetPixels32(c);
            tex.Apply(false, false);
            string path = TexRoot + "tohno_sun_patch_alpha.png";
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material BuildSoftSunPatchMaterial(Texture2D sunTex)
        {
            string matPath = FuyukiPaths.MaterialsDir + "/fuyuki_tohno_sun_patch.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.SetTexture("_BaseMap", sunTex);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetColor("_BaseColor", new Color(1.00f, 0.95f, 0.85f, 1f));
            mat.SetFloat("_Surface", 1f); // Transparent!
            mat.SetFloat("_Blend", 0f);   // Alpha blend!
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void EnsureGardenLawnTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 256;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float macro = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 3, 1301);
                    float tuft = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 11, 1327);
                    float blade = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 30, 1361);
                    h[y * N + x] = Mathf.Clamp01(0.45f * blade + 0.35f * tuft + 0.20f * macro);
                    Color deepTurf = new Color(0.13f, 0.25f, 0.12f, 1f);
                    Color freshTurf = new Color(0.22f, 0.38f, 0.17f, 1f);
                    Color warmClover = new Color(0.25f, 0.36f, 0.16f, 1f);
                    Color baseC = Color.Lerp(deepTurf, freshTurf, 0.42f * macro + 0.33f * tuft + 0.25f * blade);
                    c[y * N + x] = Color.Lerp(baseC, warmClover, SmoothStep01(0.58f, 0.85f, tuft) * 0.32f);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_garden_lawn_albedo.png", TexRoot + "tohno_garden_lawn_normal.png", N, c, h, 1.35f, out alb, out nrm);
        }

        static void EnsureForestFloorTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float macro = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 3, 1801);
                    float patch = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 7, 1847);
                    float litter = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 24, 1889);
                    float fine = FuyukiDistrictUtils.SeamlessFbm(u, v, 2, 56, 1933);
                    float earthMask = SmoothStep01(0.44f, 0.72f, patch * 0.65f + macro * 0.35f);
                    float needleMask = SmoothStep01(0.56f, 0.82f, litter * 0.70f + fine * 0.30f);
                    h[y * N + x] = Mathf.Clamp01(0.35f * macro + 0.35f * litter + 0.30f * fine);
                    Color mossDark = new Color(0.095f, 0.165f, 0.085f, 1f);
                    Color mossOlive = new Color(0.155f, 0.245f, 0.115f, 1f);
                    Color forestLoam = new Color(0.150f, 0.125f, 0.088f, 1f);
                    Color pineNeedles = new Color(0.215f, 0.175f, 0.108f, 1f);
                    Color mossy = Color.Lerp(mossDark, mossOlive, 0.55f * macro + 0.45f * fine);
                    Color ground = Color.Lerp(mossy, forestLoam, earthMask * 0.62f);
                    c[y * N + x] = Color.Lerp(ground, pineNeedles, needleMask * 0.38f);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_forest_floor_albedo.png", TexRoot + "tohno_forest_floor_normal.png", N, c, h, 1.55f, out alb, out nrm);
        }

        static void EnsureRoseBushTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 256;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float leaf = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 14, 1423);
                    float roseMask = FuyukiDistrictUtils.SeamlessFbm(u, v, 2, 16, 1487);
                    bool bloom = roseMask > 0.72f;
                    h[y * N + x] = bloom ? 0.92f : Mathf.Clamp01(0.35f + 0.55f * leaf);
                    Color foliage = Color.Lerp(new Color(0.08f, 0.22f, 0.10f, 1f), new Color(0.18f, 0.38f, 0.17f, 1f), leaf);
                    Color rose = roseMask > 0.79f ? new Color(0.88f, 0.18f, 0.26f, 1f) : new Color(0.72f, 0.10f, 0.18f, 1f);
                    c[y * N + x] = bloom ? rose : foliage;
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_rose_bush_albedo.png", TexRoot + "tohno_rose_bush_normal.png", N, c, h, 1.85f, out alb, out nrm);
        }

        static Texture2D EnsureWindowGlassTexture()
        {
            const int N = 256;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float cloud = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 3, 1511);
                    float mist = FuyukiDistrictUtils.SeamlessFbm(u, v, 2, 7, 1559);
                    float skyWave = 0.5f + 0.5f * Mathf.Sin((v + cloud * 0.35f) * Mathf.PI);
                    Color lowerMist = new Color(0.76f, 0.84f, 0.91f, 1f);
                    Color upperSky = new Color(0.56f, 0.71f, 0.86f, 1f);
                    Color col = Color.Lerp(lowerMist, upperSky, 0.45f * skyWave + 0.35f * cloud + 0.20f * mist);
                    h[y * N + x] = 0.5f;
                    c[y * N + x] = col;
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_window_glass_albedo.png", TexRoot + "tohno_window_glass_normal.png", N, c, h, 0.10f, out var alb, out _);
            return alb;
        }

        static void EnsureKitchenTileTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            // Warm French terracotta & cream-ochre mansion kitchen quarry tiles!
            const int Tiles = 6;
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float tx = u * Tiles, ty = v * Tiles;
                    int ix = Mathf.FloorToInt(tx), iy = Mathf.FloorToInt(ty);
                    float fx = tx - ix, fy = ty - iy;
                    float edge = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                    float bevel = SmoothStep01(0.012f, 0.045f, edge);
                    bool warmTerra = ((ix + iy) & 1) == 0;
                    float tone = 0.92f + 0.14f * FuyukiDistrictUtils.Hash01(ix * 53 + iy * 29 + 11);
                    float clay = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 12, 1609);
                    h[y * N + x] = bevel * (0.76f + 0.24f * clay);
                    Color baseC = warmTerra
                        ? new Color(0.74f, 0.52f, 0.40f, 1f) * tone * (0.94f + 0.10f * clay)
                        : new Color(0.87f, 0.81f, 0.72f, 1f) * tone * (0.95f + 0.09f * clay);
                    c[y * N + x] = Color.Lerp(new Color(0.49f, 0.43f, 0.37f, 1f), baseC, bevel);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_kitchen_tile_albedo.png", TexRoot + "tohno_kitchen_tile_normal.png", N, c, h, 1.15f, out alb, out nrm);
        }

        static void EnsureGravelTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 256;
            var h = new float[N * N];
            var c = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float peb = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 28, 1709);
                    float fine = FuyukiDistrictUtils.SeamlessFbm(u, v, 2, 52, 1747);
                    float hv = Mathf.Clamp01(0.60f * peb + 0.40f * fine);
                    h[y * N + x] = hv;
                    float g = 0.25f + 0.28f * hv;
                    c[y * N + x] = new Color(g * 0.96f, g * 0.98f, g * 1.04f, 1f);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_gravel_albedo.png", TexRoot + "tohno_gravel_normal.png", N, c, h, 1.65f, out alb, out nrm);
        }
    }
}
