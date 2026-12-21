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
            public Material CheckeredMarble, Tatami, GardenStone, GardenLawn, RoseBush, FountainWater, PianoBlack;
            public Material DoorIvory, DoorPanelShadow;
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
            EnsureRoseBushTextures(out var roseAlb, out var roseNorm);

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
                    baseColor: new Color(0.96f, 0.92f, 0.86f, 1f),
                    baseMap: parquetAlb, bumpMap: parquetNorm, bumpScale: 0.85f,
                    tiling: new Vector2(0.45f, 0.45f), smoothness: 0.34f, metallic: 0.02f),

                Mahogany = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_mahogany.mat", litShader,
                    baseColor: new Color(0.88f, 0.84f, 0.80f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.90f,
                    tiling: new Vector2(0.55f, 0.55f), smoothness: 0.34f, metallic: 0.04f),

                MahoganyDark = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_mahogany_dark.mat", litShader,
                    baseColor: new Color(0.58f, 0.54f, 0.50f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.60f,
                    tiling: new Vector2(0.32f, 0.32f), smoothness: 0.28f, metallic: 0.04f),

                CarpetRed = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_carpet_red.mat", litShader,
                    baseColor: new Color(0.96f, 0.94f, 0.94f, 1f),
                    baseMap: carpetAlb, bumpMap: carpetNorm, bumpScale: 0.65f,
                    tiling: new Vector2(0.65f, 0.65f), smoothness: 0.08f, metallic: 0.0f),

                CarpetGold = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_carpet_gold.mat", litShader,
                    baseColor: new Color(0.98f, 0.96f, 0.92f, 1f),
                    baseMap: goldAlb, bumpMap: goldNorm, bumpScale: 0.55f,
                    tiling: new Vector2(0.80f, 0.80f), smoothness: 0.16f, metallic: 0.12f),

                CurtainGreen = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_curtain_green.mat", litShader,
                    baseColor: new Color(0.95f, 0.96f, 0.95f, 1f),
                    baseMap: curtainAlb, bumpMap: curtainNorm, bumpScale: 1.15f,
                    tiling: new Vector2(0.80f, 0.55f), smoothness: 0.12f, metallic: 0.0f),

                Marble = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_marble.mat", litShader,
                    baseColor: new Color(0.96f, 0.95f, 0.93f, 1f),
                    baseMap: marbleAlb, bumpMap: marbleNorm, bumpScale: 0.35f,
                    tiling: new Vector2(0.50f, 0.50f), smoothness: 0.74f, metallic: 0.04f),

                Brass = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_brass.mat", litShader,
                    baseColor: new Color(0.84f, 0.67f, 0.32f, 1f),
                    baseMap: null, bumpMap: null, bumpScale: 1f,
                    tiling: Vector2.one, smoothness: 0.72f, metallic: 0.82f,
                    emission: new Color(0.10f, 0.07f, 0.02f, 1f)),

                WindowGlass = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_window_glass.mat", litShader,
                    baseColor: new Color(0.58f, 0.72f, 0.88f, 1f),
                    baseMap: null, bumpMap: null, bumpScale: 1f,
                    tiling: Vector2.one, smoothness: 0.32f, metallic: 0.02f,
                    emission: new Color(0.24f, 0.36f, 0.50f, 1f)),

                DoorGlass = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_door_glass.mat", litShader,
                    baseColor: new Color(0.70f, 0.69f, 0.65f, 1f),
                    baseMap: plasterAlb, bumpMap: null, bumpScale: 1f,
                    tiling: new Vector2(0.9f, 0.9f), smoothness: 0.78f, metallic: 0.08f,
                    emission: new Color(0.08f, 0.08f, 0.075f, 1f)),

                BulbGlow = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_bulb_glow.mat", litShader,
                    baseColor: new Color(1.0f, 0.96f, 0.86f, 1f),
                    baseMap: null, bumpMap: null, bumpScale: 1f,
                    tiling: Vector2.one, smoothness: 0.60f, metallic: 0.0f,
                    emission: new Color(1.85f, 1.52f, 1.02f, 1f)),

                SunPatch = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_sun_patch.mat", litShader,
                    baseColor: new Color(0.84f, 0.28f, 0.24f, 1f),
                    baseMap: carpetAlb, bumpMap: carpetNorm, bumpScale: 0.45f,
                    tiling: new Vector2(0.65f, 0.65f), smoothness: 0.14f, metallic: 0.0f,
                    emission: new Color(0.30f, 0.15f, 0.12f, 1f)),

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
                    baseColor: new Color(0.46f, 0.12f, 0.14f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.40f,
                    tiling: new Vector2(1.4f, 1.4f), smoothness: 0.28f, metallic: 0.05f),
                BooksBlue = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_books_blue.mat", litShader,
                    baseColor: new Color(0.14f, 0.20f, 0.36f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.40f,
                    tiling: new Vector2(1.4f, 1.4f), smoothness: 0.28f, metallic: 0.05f),
                BooksGreen = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_books_green.mat", litShader,
                    baseColor: new Color(0.15f, 0.30f, 0.18f, 1f),
                    baseMap: woodAlb, bumpMap: woodNorm, bumpScale: 0.40f,
                    tiling: new Vector2(1.4f, 1.4f), smoothness: 0.28f, metallic: 0.05f),

                PaintingCanvas = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_painting.mat", litShader,
                    baseColor: Color.white,
                    baseMap: paintingAlb, bumpMap: paintingNorm, bumpScale: 0.35f,
                    tiling: new Vector2(0.55f, 0.55f), smoothness: 0.30f, metallic: 0.04f),

                SlateSkirt = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_slate_skirt.mat", litShader,
                    baseColor: new Color(0.085f, 0.082f, 0.098f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.35f,
                    tiling: new Vector2(0.15f, 0.15f), smoothness: 0.14f, metallic: 0.02f),

                // Classic ivory & slate-marble checkerboard floor for the SW Grand Ballroom & Conservatory.
                CheckeredMarble = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_checker_marble.mat", litShader,
                    baseColor: new Color(0.96f, 0.95f, 0.93f, 1f),
                    baseMap: checkerAlb, bumpMap: checkerNorm, bumpScale: 0.55f,
                    tiling: new Vector2(0.28f, 0.28f), smoothness: 0.34f, metallic: 0.03f),

                // Woven golden straw Japanese tatami flooring with deep indigo-black borders for Kohaku's Annex!
                Tatami = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_tatami.mat", litShader,
                    baseColor: new Color(0.96f, 0.94f, 0.88f, 1f),
                    baseMap: tatamiAlb, bumpMap: tatamiNorm, bumpScale: 0.85f,
                    tiling: new Vector2(0.55f, 0.55f), smoothness: 0.14f, metallic: 0.0f),

                // Sunlit manor stone courtyard flagstones for South Forecourt, Conservatory & North Rose Garden.
                GardenStone = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_garden_stone.mat", litShader,
                    baseColor: new Color(0.95f, 0.93f, 0.88f, 1f),
                    baseMap: stoneAlb, bumpMap: stoneNorm, bumpScale: 0.85f,
                    tiling: new Vector2(0.32f, 0.32f), smoothness: 0.18f, metallic: 0.02f),

                // Manicured estate garden lawn turf for the North Rose Garden & outer estate fringe.
                GardenLawn = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_garden_lawn.mat", litShader,
                    baseColor: new Color(0.90f, 0.94f, 0.88f, 1f),
                    baseMap: lawnAlb, bumpMap: lawnNorm, bumpScale: 0.70f,
                    tiling: new Vector2(0.35f, 0.35f), smoothness: 0.08f, metallic: 0.0f),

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

                // Warm antique ivory swinging door leaves & sculpted deeper-taupe molded panels (high readability against plaster walls!).
                DoorIvory = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_door_ivory.mat", litShader,
                    baseColor: new Color(0.91f, 0.86f, 0.77f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.25f,
                    tiling: new Vector2(0.70f, 0.70f), smoothness: 0.28f, metallic: 0.02f),

                DoorPanelShadow = FuyukiDistrictUtils.EnsureUrpLitMat("fuyuki_tohno_door_panel_shadow.mat", litShader,
                    baseColor: new Color(0.72f, 0.66f, 0.58f, 1f),
                    baseMap: plasterAlb, bumpMap: plasterNorm, bumpScale: 0.35f,
                    tiling: new Vector2(0.70f, 0.70f), smoothness: 0.22f, metallic: 0.02f),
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
            const int PlanksX = 8, PlanksY = 4;
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float px = u * PlanksX;
                    int colIdx = Mathf.FloorToInt(px) % PlanksX;
                    float fx = px - Mathf.Floor(px);
                    float py = (v + (colIdx % 2 == 0 ? 0f : 0.5f / PlanksY)) * PlanksY;
                    int rowIdx = Mathf.FloorToInt(py) % PlanksY;
                    float fy = py - Mathf.Floor(py);
                    float bevel = SmoothStep01(0.015f, 0.055f, Mathf.Min(fx, 1f - fx)) * SmoothStep01(0.008f, 0.032f, Mathf.Min(fy, 1f - fy));
                    int plankId = colIdx * 37 + rowIdx * 17 + 13;
                    float plankTone = 0.84f + 0.30f * FuyukiDistrictUtils.Hash01(plankId);
                    float grain = FuyukiDistrictUtils.SeamlessFbm(u * 4f + plankId * 0.17f, v * 0.6f, 4, 4, 307);
                    float streaks = 0.5f + 0.5f * Mathf.Sin((u * 26f + grain * 2.2f) * Mathf.PI * 2f);
                    h[y * N + x] = Mathf.Clamp01(bevel * (0.72f + 0.18f * grain + 0.10f * streaks));
                    Color deep = new Color(0.28f, 0.175f, 0.105f, 1f);
                    Color warm = new Color(0.58f, 0.39f, 0.23f, 1f) * plankTone;
                    Color wood = Color.Lerp(deep, warm, 0.45f + 0.55f * (0.65f * grain + 0.35f * streaks));
                    c[y * N + x] = Color.Lerp(new Color(0.15f, 0.095f, 0.058f, 1f), wood, bevel);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_parquet_albedo.png", TexRoot + "tohno_parquet_normal.png", N, c, h, 1.55f, out alb, out nrm);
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
                    Color col = Color.Lerp(new Color(0.44f, 0.045f, 0.068f, 1f), new Color(0.66f, 0.085f, 0.115f, 1f), 0.35f + 0.65f * velvet);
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
                    c[y * N + x] = Color.Lerp(new Color(0.76f, 0.61f, 0.24f, 1f), new Color(0.90f, 0.77f, 0.35f, 1f), hv);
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
                    float warp = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 4, 809);
                    float vein = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u * 3f + v * 2f + warp * 2.4f) * Mathf.PI)), 7f);
                    h[y * N + x] = Mathf.Clamp01(0.85f - 0.35f * vein + 0.15f * warp);
                    c[y * N + x] = Color.Lerp(new Color(0.95f, 0.93f, 0.89f, 1f), new Color(0.62f, 0.59f, 0.55f, 1f), vein * 0.65f);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_marble_albedo.png", TexRoot + "tohno_marble_normal.png", N, c, h, 0.60f, out alb, out nrm);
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
                    Color baseC = lightTile
                        ? Color.Lerp(new Color(0.95f, 0.92f, 0.87f, 1f), new Color(0.74f, 0.71f, 0.66f, 1f), vein * 0.42f)
                        : Color.Lerp(new Color(0.20f, 0.21f, 0.25f, 1f), new Color(0.38f, 0.39f, 0.43f, 1f), vein * 0.42f);
                    c[y * N + x] = Color.Lerp(new Color(0.14f, 0.14f, 0.16f, 1f), baseC, bevel);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_checker_marble_albedo.png", TexRoot + "tohno_checker_marble_normal.png", N, c, h, 1.15f, out alb, out nrm);
        }

        static void EnsureTatamiTextures(out Texture2D alb, out Texture2D nrm)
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
                    // 2x1 classic tatami mat grid with dark indigo cloth borders (heri).
                    float mx = (u * 2f) % 1f;
                    float my = (v * 2f) % 1f;
                    bool isBorder = mx < 0.045f || mx > 0.955f || my < 0.03f || my > 0.97f;
                    float weave = 0.5f + 0.5f * Mathf.Sin(v * 96f * Mathf.PI * 2f);
                    float reed = FuyukiDistrictUtils.SeamlessFbm(u * 2f, v * 12f, 3, 8, 1109);
                    h[y * N + x] = isBorder ? 0.30f : Mathf.Clamp01(0.55f * reed + 0.45f * weave);
                    Color straw = Color.Lerp(new Color(0.66f, 0.64f, 0.42f, 1f), new Color(0.82f, 0.78f, 0.53f, 1f), 0.45f * reed + 0.55f * weave);
                    Color heri = new Color(0.11f, 0.15f, 0.14f, 1f);
                    c[y * N + x] = isBorder ? heri : straw;
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_tatami_albedo.png", TexRoot + "tohno_tatami_normal.png", N, c, h, 1.25f, out alb, out nrm);
        }

        static void EnsureGardenStoneTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 512;
            var h = new float[N * N];
            var c = new Color32[N * N];
            const int Grid = 4;
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float gy = v * Grid;
                    int iy = Mathf.FloorToInt(gy);
                    float fy = gy - iy;
                    float gx = (u + (iy % 2 == 0 ? 0f : 0.5f / Grid)) * Grid;
                    int ix = Mathf.FloorToInt(gx);
                    float fx = gx - ix;
                    float bevel = SmoothStep01(0.018f, 0.06f, Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy)));
                    float tone = 0.88f + 0.20f * FuyukiDistrictUtils.Hash01(ix * 41 + iy * 19 + 5);
                    float grain = FuyukiDistrictUtils.SeamlessFbm(u, v, 4, 10, 1217);
                    h[y * N + x] = bevel * (0.65f + 0.35f * grain);
                    Color stone = new Color(0.84f, 0.80f, 0.72f, 1f) * tone * (0.88f + 0.18f * grain);
                    c[y * N + x] = Color.Lerp(new Color(0.36f, 0.34f, 0.31f, 1f), stone, bevel);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_garden_stone_albedo.png", TexRoot + "tohno_garden_stone_normal.png", N, c, h, 1.80f, out alb, out nrm);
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
                    float macro = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 4, 1301);
                    float blade = FuyukiDistrictUtils.SeamlessFbm(u, v, 3, 28, 1361);
                    float stripe = 0.5f + 0.5f * Mathf.Sin(u * 4f * Mathf.PI * 2f);
                    h[y * N + x] = Mathf.Clamp01(0.55f * blade + 0.45f * macro);
                    Color darkGrass = new Color(0.14f, 0.30f, 0.14f, 1f);
                    Color freshGrass = new Color(0.24f, 0.46f, 0.21f, 1f);
                    c[y * N + x] = Color.Lerp(darkGrass, freshGrass, 0.35f * macro + 0.45f * blade + 0.20f * stripe);
                }
            }
            FuyukiDistrictUtils.SaveTexturePair(TexRoot + "tohno_garden_lawn_albedo.png", TexRoot + "tohno_garden_lawn_normal.png", N, c, h, 1.35f, out alb, out nrm);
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
    }
}
