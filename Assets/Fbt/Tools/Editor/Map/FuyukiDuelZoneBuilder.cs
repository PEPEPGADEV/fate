using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Deterministic procedural builder for the Round 8 Subterranean Cavern Duel Sanctum (<c>ZonesExtra/duel</c>):
    /// a spacious 79.4×53.8 m subterranean Grail cavern arena (<see cref="MapNavGrid.ZoneDuel"/>) with far-end
    /// duelist shrines (65.2 m apart), custom seamless Voronoi-rock &amp; cracked-stone PBR normal-mapped materials,
    /// sculpted multi-tiered basalt cliffs, ruined ancient temple columns &amp; spawn archways, glossy cavern rim pools,
    /// luminous tilted crystal formations, forged-iron fire braziers with real URP point lights, and two sealed
    /// cavern waiting chambers with Pig Merchant stalls ("БОЛЬШИЕ ВЫИГРЫШИ").
    /// </summary>
    public static class FuyukiDuelZoneBuilder
    {
        public const string ZonesExtraPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ZonesExtra.prefab";
        public const string MeshAssetPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiDuelZone_meshes.asset";
        public const string SignTexturePath = "Assets/Art/Maps/Fuyuki/Textures/duel_pig_sign.png";
        public const string SignMaterialPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_duel_pig_sign.mat";

        const string TexRoot = "Assets/Art/Maps/Fuyuki/Textures/";
        const string MatRoot = "Assets/Art/Maps/Fuyuki/Materials/";
        const string PigMeshPath = "Assets/Art/Vfx/Models/PigBalloon/pig_balloon_fx.asset";
        const string PigMatPath = "Assets/Art/Vfx/Models/PigBalloon/pig_balloon_fx.mat";
        const string CrackedStoneSrcPath = TexRoot + "tex_024.png";
        const string EmbersSrcPath = TexRoot + "tex_429.png";
        const float S = WorldScale.MetersPerUnit;

        struct CavernLightSpec
        {
            public string Name;
            public Vector3 Pos;
            public Color Color;
            public float Range;
            public float Intensity;
        }

        sealed class CavernMaterials
        {
            public Material Floor, Cliff, DeepCliff, Abyss, Ruin, Water;
            public Material Iron, WoodDark, WoodWarm, Lantern, RedCloth, GoldCloth, Sign;
            public Material Ember, RuneGold, CrystalBlue, CrystalViolet, CrystalRed;
        }

        [MenuItem("Fbt/Map/Rebuild Duel Zone")]
        public static void Rebuild()
        {
            if (!File.Exists(ZonesExtraPrefabPath))
            {
                Debug.LogError($"FuyukiDuelZoneBuilder: missing {ZonesExtraPrefabPath}.");
                return;
            }

            var mats = BuildCavernMaterials();

            // Spatial chunks for floor & cliffs so URP Forward's 4-lights-per-object limit illuminates every sector richly.
            var floorW = new FuyukiMeshGen();
            var floorC = new FuyukiMeshGen();
            var floorE = new FuyukiMeshGen();
            var floorLobby = new FuyukiMeshGen();

            var cliffW = new FuyukiMeshGen();
            var cliffC = new FuyukiMeshGen();
            var cliffE = new FuyukiMeshGen();
            var cliffLobby = new FuyukiMeshGen();

            var deepCliff = new FuyukiMeshGen();
            var abyss = new FuyukiMeshGen();
            var ruinW = new FuyukiMeshGen();
            var ruinC = new FuyukiMeshGen();
            var ruinE = new FuyukiMeshGen();
            var water = new FuyukiMeshGen();
            var iron = new FuyukiMeshGen();
            var woodDark = new FuyukiMeshGen();
            var woodWarm = new FuyukiMeshGen();
            var ember = new FuyukiMeshGen();
            var runeGold = new FuyukiMeshGen();
            var crystalBlue = new FuyukiMeshGen();
            var crystalViolet = new FuyukiMeshGen();
            var crystalRed = new FuyukiMeshGen();
            var lantern = new FuyukiMeshGen();
            var redCloth = new FuyukiMeshGen();
            var goldCloth = new FuyukiMeshGen();
            var propBenches = new FuyukiMeshGen();
            var propLamps = new FuyukiMeshGen();
            var propLampGlows = new FuyukiMeshGen();
            var arenaPillars = new FuyukiMeshGen[MapNavGrid.DuelArenaPillarCenters.Length];
            for (int i = 0; i < arenaPillars.Length; i++)
                arenaPillars[i] = new FuyukiMeshGen();

            var lights = new List<CavernLightSpec>(16);

            float y0 = MapNavGrid.DuelZoneGroundHeight * S; // 2.56 m
            float yAbyss = y0 - 7.8f;

            Vector2 arenaC = new Vector2(MapNavGrid.DuelArenaCenter.X * S, MapNavGrid.DuelArenaCenter.Y * S);
            float arenaRx = MapNavGrid.DuelArenaWalkRadiusX * S; // 39.68 m
            float arenaRy = MapNavGrid.DuelArenaWalkRadiusY * S; // 26.88 m

            BuildCavernArena(
                arenaC, arenaRx, arenaRy, y0, yAbyss,
                floorW, floorC, floorE, cliffW, cliffC, cliffE, deepCliff,
                ruinW, ruinC, ruinE, water, iron, ember, runeGold,
                crystalBlue, crystalViolet, crystalRed, lights);

            BuildDuelArenaPillarsAndProps(arenaC, y0, arenaPillars, propBenches, propLamps, propLampGlows);

            BuildCavernWaitingRoom(
                0, y0, yAbyss,
                floorLobby, cliffLobby, deepCliff, ruinW, iron, woodDark, woodWarm,
                ember, runeGold, crystalBlue, crystalViolet, lantern, redCloth, goldCloth, lights);

            BuildCavernWaitingRoom(
                1, y0, yAbyss,
                floorLobby, cliffLobby, deepCliff, ruinE, iron, woodDark, woodWarm,
                ember, runeGold, crystalRed, crystalViolet, lantern, redCloth, goldCloth, lights);

            // Deep dark subterranean chasm floor far beneath all 3 chambers (velvety low-contrast void, zero harsh grid).
            abyss.AddBox(new Vector3(arenaC.x, yAbyss - 0.30f, arenaC.y), new Vector3(440f, 0.60f, 280f));

            Mesh signMesh = BuildPigSignboardsMesh(y0);

            var partsList = new List<(string name, Mesh mesh, Material mat, bool castShadows)>
            {
                ("m_duel_floor_w", floorW.ToMesh("duel_floor_w"), mats.Floor, false),
                ("m_duel_floor_c", floorC.ToMesh("duel_floor_c"), mats.Floor, false),
                ("m_duel_floor_e", floorE.ToMesh("duel_floor_e"), mats.Floor, false),
                ("m_duel_floor_lobby", floorLobby.ToMesh("duel_floor_lobby"), mats.Floor, false),
                ("m_duel_cliff_w", cliffW.ToMesh("duel_cliff_w"), mats.Cliff, true),
                ("m_duel_cliff_c", cliffC.ToMesh("duel_cliff_c"), mats.Cliff, true),
                ("m_duel_cliff_e", cliffE.ToMesh("duel_cliff_e"), mats.Cliff, true),
                ("m_duel_cliff_lobby", cliffLobby.ToMesh("duel_cliff_lobby"), mats.Cliff, true),
                ("m_duel_cliff_deep", deepCliff.ToMesh("duel_cliff_deep"), mats.DeepCliff, true),
                ("m_duel_abyss", abyss.ToMesh("duel_abyss"), mats.Abyss, false),
                ("m_duel_ruin_w", ruinW.ToMesh("duel_ruin_w"), mats.Ruin, true),
                ("m_duel_ruin_c", ruinC.ToMesh("duel_ruin_c"), mats.Ruin, true),
                ("m_duel_ruin_e", ruinE.ToMesh("duel_ruin_e"), mats.Ruin, true),
                ("m_duel_water", water.ToMesh("duel_water"), mats.Water, false),
                ("m_duel_iron", iron.ToMesh("duel_iron"), mats.Iron, true),
                ("m_duel_wood_dark", woodDark.ToMesh("duel_wood_dark"), mats.WoodDark, true),
                ("m_duel_wood_warm", woodWarm.ToMesh("duel_wood_warm"), mats.WoodWarm, true),
                ("m_duel_ember", ember.ToMesh("duel_ember"), mats.Ember, false),
                ("m_duel_rune_gold", runeGold.ToMesh("duel_rune_gold"), mats.RuneGold, false),
                ("m_duel_crystal_blue", crystalBlue.ToMesh("duel_crystal_blue"), mats.CrystalBlue, false),
                ("m_duel_crystal_violet", crystalViolet.ToMesh("duel_crystal_violet"), mats.CrystalViolet, false),
                ("m_duel_crystal_red", crystalRed.ToMesh("duel_crystal_red"), mats.CrystalRed, false),
                ("m_duel_lanterns", lantern.ToMesh("duel_lanterns"), mats.Lantern, false),
                ("m_duel_red_cloth", redCloth.ToMesh("duel_red_cloth"), mats.RedCloth, true),
                ("m_duel_gold_cloth", goldCloth.ToMesh("duel_gold_cloth"), mats.GoldCloth, true),
                ("m_duel_pig_signs", signMesh, mats.Sign, false),
                ("m_duel_prop_benches", propBenches.ToMesh("duel_prop_benches"), mats.WoodDark, true),
                ("m_duel_prop_lamps", propLamps.ToMesh("duel_prop_lamps"), mats.Iron, true),
                ("m_duel_prop_lamp_glows", propLampGlows.ToMesh("duel_prop_lamp_glows"), mats.Lantern, false),
            };
            for (int i = 0; i < arenaPillars.Length; i++)
                partsList.Add(($"m_duel_pillar_{i}", arenaPillars[i].ToMesh($"duel_pillar_{i}"), mats.Ruin, true));
            var parts = partsList.ToArray();

            SaveMeshesAsset(parts);

            var pigMesh = AssetDatabase.LoadAssetAtPath<Mesh>(PigMeshPath);
            var pigMat = AssetDatabase.LoadAssetAtPath<Material>(PigMatPath);

            var root = PrefabUtility.LoadPrefabContents(ZonesExtraPrefabPath);
            try
            {
                var existing = root.transform.Find(MapWorld.DuelZone);
                if (existing != null)
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);

                var duelGo = new GameObject(MapWorld.DuelZone);
                duelGo.transform.SetParent(root.transform, false);

                for (int i = 0; i < parts.Length; i++)
                {
                    var p = parts[i];
                    if (p.mesh == null || p.mesh.vertexCount == 0) continue;
                    var go = new GameObject(p.name);
                    go.transform.SetParent(duelGo.transform, false);
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = p.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = p.mat;
                    mr.shadowCastingMode = p.castShadows
                        ? UnityEngine.Rendering.ShadowCastingMode.On
                        : UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (p.name.StartsWith("m_duel_pillar_", StringComparison.Ordinal))
                    {
                        var role = go.AddComponent<MapSurfaceRole>();
                        role.Role = MapSurfaceKind.Obstacle;
                        role.IsOccluder = true;
                    }
                    else if (p.name == "m_duel_prop_lamp_glows")
                    {
                        var role = go.AddComponent<MapSurfaceRole>();
                        role.Role = MapSurfaceKind.Ignored;
                    }
                }

                // Baked URP point lights inside the cavern (cost 0 ms outside Round 8 because ZonesExtra/duel is inactive).
                for (int i = 0; i < lights.Count; i++)
                {
                    var ls = lights[i];
                    var lgo = new GameObject(ls.Name);
                    lgo.transform.SetParent(duelGo.transform, false);
                    lgo.transform.localPosition = ls.Pos;
                    var l = lgo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = ls.Color;
                    l.range = ls.Range;
                    l.intensity = ls.Intensity;
                    l.shadows = LightShadows.None;
                    l.renderMode = LightRenderMode.Auto;
                }

                // Place 3D Fate Pig merchants right behind both waiting-room stall counters.
                if (pigMesh != null && pigMat != null)
                {
                    for (int team = 0; team < 2; team++)
                    {
                        var mSim = MapNavGrid.DuelLobbyMerchantCenter(team);
                        var pigGo = new GameObject($"m_duel_pig_{team}");
                        pigGo.transform.SetParent(duelGo.transform, false);

                        var b = pigMesh.bounds;
                        float meshH = Mathf.Max(0.01f, b.size.y);
                        float scale = 1.85f / meshH;
                        float feetY = y0 + 0.42f;
                        float posY = feetY - b.min.y * scale;
                        pigGo.transform.localPosition = new Vector3(mSim.X * S, posY, mSim.Y * S + 0.55f);
                        pigGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        pigGo.transform.localScale = Vector3.one * scale;

                        var mf = pigGo.AddComponent<MeshFilter>();
                        mf.sharedMesh = pigMesh;
                        var mr = pigGo.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = pigMat;
                    }
                }
                else
                {
                    Debug.LogWarning($"FuyukiDuelZoneBuilder: PigBalloon mesh/mat not found at {PigMeshPath}.");
                }

                PrefabUtility.SaveAsPrefabAsset(root, ZonesExtraPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"FuyukiDuelZoneBuilder: rebuilt subterranean cavern ZonesExtra/duel ({arenaRx * 2f:F1}×{arenaRy * 2f:F1} m arena, spawns ±{DuelState.ArenaSpawnOffset * S:F1} m, {lights.Count} cavern lights).");
        }

        // =========================================================================
        // 1. CAVERN ARENA GEOMETRY (79.4 × 53.8 m)
        // =========================================================================

        static void BuildCavernArena(
            Vector2 c, float rx, float ry, float y0, float yAbyss,
            FuyukiMeshGen floorW, FuyukiMeshGen floorC, FuyukiMeshGen floorE,
            FuyukiMeshGen cliffW, FuyukiMeshGen cliffC, FuyukiMeshGen cliffE,
            FuyukiMeshGen deepCliff,
            FuyukiMeshGen ruinW, FuyukiMeshGen ruinC, FuyukiMeshGen ruinE,
            FuyukiMeshGen water, FuyukiMeshGen iron, FuyukiMeshGen ember, FuyukiMeshGen runeGold,
            FuyukiMeshGen crystalBlue, FuyukiMeshGen crystalViolet, FuyukiMeshGen crystalRed,
            List<CavernLightSpec> lights)
        {
            FuyukiMeshGen FloorSector(float x) => x < c.x - 14f ? floorW : (x > c.x + 14f ? floorE : floorC);
            FuyukiMeshGen CliffSector(float x) => x < c.x - 14f ? cliffW : (x > c.x + 14f ? cliffE : cliffC);
            FuyukiMeshGen RuinSector(float x) => x < c.x - 14f ? ruinW : (x > c.x + 14f ? ruinE : ruinC);

            // Organic cavern floor plateau split into 3 spatial chunks (West / Center / East) for full URP point-light fidelity.
            BuildOrganicCavernFloor(c, rx, ry, y0, FloorSector);

            // Craggy cliff skirt dropping down into the dark cavern abyss.
            AddIrregularChasmSkirt(deepCliff, c, rx + 3.6f, ry + 3.4f, yAbyss, y0 - 0.14f, 72);

            // Ancient weathered Grail Sanctuary duel courtyard in the center (r = 7.0 m) — authentic carved stone, zero Pokeball lines!
            BuildAncientDuelSanctuary(c, y0, ruinC, runeGold);

            // Far-end duelist spawn shrines (X = ±32.6 m) + broken ancient stone road fragments + monumental ruined stone arches!
            for (int team = 0; team < 2; team++)
            {
                var spSim = DuelState.ArenaSpawnOf(team);
                Vector2 sp = new Vector2(spSim.X * S, spSim.Y * S);
                float inwardDir = team == 0 ? 1f : -1f;
                var teamCrystal = team == 0 ? crystalBlue : crystalRed;
                var cliffSec = CliffSector(sp.x);
                var ruinSec = RuinSector(sp.x);

                BuildSpawnShrine(sp, inwardDir, y0, ruinSec, teamCrystal, runeGold);

                // Monumental ruined cavern gateway flanking just behind each spawn (clearly IN FRONT of the cliff wall!).
                Vector2 gateBack = c + new Vector2(-inwardDir * (rx + 0.95f), 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 pillarPos = gateBack + new Vector2(-inwardDir * 0.45f, side * 5.0f);
                    AddBrokenTemplePillar(ruinSec, pillarPos, y0 - 0.15f, 1.05f, 6.1f, team * 17 + side + 10);

                    // Blazing forged-iron fire brazier standing proudly in front of the pillar!
                    Vector2 brazierPos = c + new Vector2(-inwardDir * (rx - 0.55f), side * 3.85f);
                    AddCavernBrazier(cliffSec, iron, ember, brazierPos, y0, 1.55f);

                    // Tall tilted team-colored crystal formation emerging cleanly in front of the cliff!
                    Vector2 cryPos = c + new Vector2(-inwardDir * (rx + 0.25f), side * 7.8f);
                    AddTiltedCrystalCluster(teamCrystal, cryPos, y0 - 0.05f, 2.15f, team * 71 + side * 13);
                }

                // Heavy weathered stone architrave resting squarely atop BOTH twin gate pillars + crumbled upper blocks.
                ruinSec.AddBox(
                    new Vector3(gateBack.x - inwardDir * 0.45f, y0 + 6.35f, gateBack.y),
                    new Vector3(1.75f, 1.15f, 12.2f));
                ruinSec.AddBox(
                    new Vector3(gateBack.x - inwardDir * 0.45f, y0 + 7.20f, gateBack.y - 3.6f),
                    new Vector3(1.50f, 0.65f, 3.8f), 0f, 0f, inwardDir * 4f);
                ruinSec.AddBox(
                    new Vector3(gateBack.x - inwardDir * 0.45f, y0 + 7.10f, gateBack.y + 3.9f),
                    new Vector3(1.45f, 0.52f, 3.2f), 0f, 0f, -inwardDir * 3f);

                // Warm fiery point light bathing the far-end spawn shrine, ruined gate pillars & cracked stone floor!
                lights.Add(new CavernLightSpec
                {
                    Name = $"m_duel_light_brazier_spawn_{team}",
                    Pos = new Vector3(sp.x - inwardDir * 2.5f, y0 + 4.8f, sp.y),
                    Color = new Color(1.00f, 0.58f, 0.22f),
                    Range = 30f,
                    Intensity = 62f,
                });
            }

            // 4 glossy dark subterranean water pools nestled visibly along rocky perimeter coves (strictly outside walkable ellipse!).
            float[] poolAnglesDeg = { 132f, 48f, 224f, 316f };
            for (int i = 0; i < poolAnglesDeg.Length; i++)
            {
                float rad = poolAnglesDeg[i] * Mathf.Deg2Rad;
                float cosA = Mathf.Cos(rad), sinA = Mathf.Sin(rad);
                Vector2 poolC = c + new Vector2(cosA * (rx + 1.55f), sinA * (ry + 1.45f));
                AddIrregularPool(water, poolC, 5.8f, 2.6f, rad * Mathf.Rad2Deg + 90f, y0 + 0.012f, 20, i * 41 + 7);
            }

            // 72-segment multi-tiered sculpted basalt cave walls pushed cleanly outside the prop belt so NOTHING buries props!
            const int Segs = 72;
            for (int i = 0; i < Segs; i++)
            {
                float a = i * Mathf.PI * 2f / Segs;
                float cosA = Mathf.Cos(a);
                float sinA = Mathf.Sin(a);
                float hNoise = Hash01(i * 17 + 5);
                float hNoise2 = Hash01(i * 31 + 11);
                float wave = 0.5f + 0.5f * Mathf.Sin(a * 5f + 0.9f);
                float wave2 = 0.5f + 0.5f * Mathf.Cos(a * 9f - 0.4f);

                // Smoothly taper south rim height down (sinA < -0.16) so isometric camera sightline is 100% clear.
                float southT = Mathf.InverseLerp(-0.14f, -0.70f, sinA);

                // Tier 0: Low rocky talus rim OUTSIDE the prop ring (rx + 2.75 m so braziers/crystals/pillars stay 100% unburied!).
                float talusR = 1.75f + hNoise * 0.95f;
                float talusH = Mathf.Lerp(1.85f + wave2 * 1.55f, 0.45f + hNoise * 0.28f, southT);
                Vector2 talusPos = c + new Vector2(cosA * (rx + 2.75f + (hNoise2 - 0.5f) * 0.7f), sinA * (ry + 2.55f + (hNoise2 - 0.5f) * 0.7f));
                var cliffSec = CliffSector(talusPos.x);
                AddSculptedRock(cliffSec, talusPos, y0 - 0.55f, talusR, talusH, i * 23 + 3);

                // Tier 1: Main massive multi-tiered basalt cave cliff wall (rx + 5.2 m).
                float cliffH = Mathf.Lerp(5.4f + wave * 3.6f + hNoise * 2.4f, 0.70f + hNoise * 0.45f, southT);
                float cliffR = Mathf.Lerp(3.6f + hNoise2 * 1.5f, 1.95f + hNoise2 * 0.6f, southT);
                Vector2 cliffPos = c + new Vector2(cosA * (rx + 5.2f + (hNoise - 0.5f) * 1.4f), sinA * (ry + 4.8f + (hNoise - 0.5f) * 1.2f));
                bool useDeep = (Mathf.Sin(a * 4f + 0.8f) + (hNoise2 - 0.5f) * 0.55f) < -0.10f;
                AddSculptedRock(useDeep ? deepCliff : cliffSec, cliffPos, y0 - 1.4f, cliffR, cliffH, i * 43 + 17);

                // Tier 2: Towering jagged subterranean stalagmite peaks & backdrop crags (West / North / East).
                if (southT < 0.35f && (i % 2 == 0))
                {
                    float spireH = 9.5f + wave * 4.5f + Hash01(i * 53 + 19) * 4.8f;
                    float spireR = 2.8f + hNoise * 1.6f;
                    Vector2 spirePos = c + new Vector2(cosA * (rx + 8.4f + hNoise2 * 2.2f), sinA * (ry + 7.6f + hNoise2 * 2.0f));
                    AddNaturalStalagmite(deepCliff, spirePos, y0 - 2.2f, spireR, spireH, i * 61 + 29);
                }

                // Tier 3: Dramatic overhanging northern cave-ceiling arches & stalactite teeth (far north only — never blocks play!).
                if (sinA > 0.52f && (i % 5 == 0))
                {
                    Vector2 archBase = c + new Vector2(cosA * (rx + 7.2f), sinA * (ry + 6.8f));
                    Vector2 inward = new Vector2(-cosA, -sinA).normalized;
                    AddCavernOverhangRib(deepCliff, archBase, inward, y0 + 7.2f + hNoise * 2.0f, 6.2f + hNoise2 * 2.4f, 2.2f, i * 79 + 3);
                }

                // Weathered ancient broken temple pillars clearly visible in front of the northern & upper side cliffs!
                if (sinA > 0.28f && (i % 8 == 3))
                {
                    Vector2 colPos = c + new Vector2(cosA * (rx + 1.05f), sinA * (ry + 0.95f));
                    AddBrokenTemplePillar(RuinSector(colPos.x), colPos, y0 - 0.15f, 0.92f, 4.8f + hNoise * 3.0f, i * 37 + 11);
                }

                // Prominent forged-iron standing fire braziers & tall glowing tilted crystal veins clearly inside the rim!
                if (i % 6 == 0 && Mathf.Abs(sinA) > 0.14f)
                {
                    Vector2 propPos = c + new Vector2(cosA * (rx + 0.35f), sinA * (ry + 0.35f));
                    if (i % 12 == 0)
                    {
                        float bh = southT > 0.5f ? 0.78f : 1.75f;
                        AddCavernBrazier(cliffSec, iron, ember, propPos, y0, bh);
                    }
                    else
                    {
                        var cryGen = cosA < -0.25f ? crystalBlue : (cosA > 0.25f ? crystalRed : crystalViolet);
                        float cScale = southT > 0.5f ? 1.05f : 2.15f;
                        AddTiltedCrystalCluster(cryGen, propPos, y0 - 0.05f, cScale, i * 29 + 7);
                    }
                }
            }

            // Scattered weathered fallen stone debris & mossy flat flagstones near outer rim (non-obstructive, adds lived-in cave storytelling!).
            for (int k = 0; k < 28; k++)
            {
                float ang = Hash01(k * 73 + 11) * Mathf.PI * 2f;
                float rFrac = 0.78f + Hash01(k * 37 + 5) * 0.17f;
                Vector2 p = c + new Vector2(Mathf.Cos(ang) * rx * rFrac, Mathf.Sin(ang) * ry * rFrac);
                float w = 1.0f + Hash01(k * 19 + 3) * 1.35f;
                float d = 0.85f + Hash01(k * 29 + 7) * 1.15f;
                float yaw = Hash01(k * 43 + 9) * 180f;
                RuinSector(p.x).AddBox(new Vector3(p.x, y0 + 0.007f, p.y), new Vector3(w, 0.014f, d), yaw);
            }

            // Real physically-scaled URP Point Lights (warm torchlight pools + cool subterranean crystal rim glows!).
            lights.Add(new CavernLightSpec
            {
                Name = "m_duel_light_brazier_nw",
                Pos = new Vector3(c.x - 16.0f, y0 + 5.8f, c.y + 16.0f),
                Color = new Color(1.00f, 0.56f, 0.20f),
                Range = 36f,
                Intensity = 68f,
            });
            lights.Add(new CavernLightSpec
            {
                Name = "m_duel_light_brazier_ne",
                Pos = new Vector3(c.x + 16.0f, y0 + 5.8f, c.y + 16.0f),
                Color = new Color(1.00f, 0.56f, 0.20f),
                Range = 36f,
                Intensity = 68f,
            });
            lights.Add(new CavernLightSpec
            {
                Name = "m_duel_light_brazier_center",
                Pos = new Vector3(c.x, y0 + 7.2f, c.y + 1.0f),
                Color = new Color(1.00f, 0.76f, 0.42f),
                Range = 34f,
                Intensity = 52f,
            });
            lights.Add(new CavernLightSpec
            {
                Name = "m_duel_light_brazier_s",
                Pos = new Vector3(c.x, y0 + 4.8f, c.y - 20.5f),
                Color = new Color(1.00f, 0.56f, 0.22f),
                Range = 32f,
                Intensity = 44f,
            });
            lights.Add(new CavernLightSpec
            {
                Name = "m_duel_light_crystal_west",
                Pos = new Vector3(c.x - 24.5f, y0 + 4.5f, c.y - 12.5f),
                Color = new Color(0.24f, 0.76f, 1.00f),
                Range = 30f,
                Intensity = 48f,
            });
            lights.Add(new CavernLightSpec
            {
                Name = "m_duel_light_crystal_east",
                Pos = new Vector3(c.x + 24.5f, y0 + 4.5f, c.y - 12.5f),
                Color = new Color(0.96f, 0.30f, 0.44f),
                Range = 30f,
                Intensity = 48f,
            });
        }

        static void BuildDuelArenaPillarsAndProps(
            Vector2 arenaC,
            float y0,
            FuyukiMeshGen[] arenaPillars,
            FuyukiMeshGen propBenches,
            FuyukiMeshGen propLamps,
            FuyukiMeshGen propLampGlows)
        {
            // 1. 4 compact ancient stone grapple pillars matching MapNavGrid.DuelArenaPillarCenters.
            for (int i = 0; i < arenaPillars.Length; i++)
            {
                var pSim = MapNavGrid.DuelArenaPillarCenters[i];
                var pW = new Vector2(pSim.X * S, pSim.Y * S);
                bool northSide = pSim.Y >= MapNavGrid.DuelArenaCenter.Y;
                float height = northSide ? 4.65f : 3.95f;
                AddDuelArenaPillar(arenaPillars[i], pW, y0, height, seed: 401 + i * 29);
            }

            // 2. 4 interactive sanctuary timber benches (heavy pullable for Hei Q/W, battable for Metal Bat).
            var benchSpecs = new (float dx, float dz, float yawDeg)[]
            {
                (-21.5f, +13.5f,  28f),
                (+21.5f, +13.5f, -28f),
                (-21.5f, -13.5f, -28f),
                (+21.5f, -13.5f,  28f),
            };
            for (int i = 0; i < benchSpecs.Length; i++)
            {
                var b = benchSpecs[i];
                AddDuelArenaBench(propBenches, new Vector2(arenaC.x + b.dx, arenaC.y + b.dz), y0, b.yawDeg);
            }

            // 3. 4 interactive forged-iron lantern posts (conductive for Hei, battable for Metal Bat, grappleable).
            var lampSpecs = new (float dx, float dz)[]
            {
                (-8.0f, +15.5f),
                (+8.0f, +15.5f),
                (-8.0f, -15.5f),
                (+8.0f, -15.5f),
            };
            for (int i = 0; i < lampSpecs.Length; i++)
            {
                var pos = new Vector2(arenaC.x + lampSpecs[i].dx, arenaC.y + lampSpecs[i].dz);
                Vector2 toCenter = (arenaC - pos).normalized;
                float yawDeg = Mathf.Atan2(toCenter.x, toCenter.y) * Mathf.Rad2Deg;
                AddDuelArenaLanternPost(propLamps, propLampGlows, pos, y0, yawDeg);
            }
        }

        static void AddDuelArenaPillar(FuyukiMeshGen ruin, Vector2 pos, float y0, float height, int seed)
        {
            float baseYaw = Hash01(seed) * 14f - 7f;
            float yBot = y0 - 0.08f;

            // Stepped weathered square stone plinth (2.06 m base matching 1.12 m nav radius).
            ruin.AddBox(new Vector3(pos.x, yBot + 0.22f, pos.y), new Vector3(2.06f, 0.44f, 2.06f), baseYaw);
            ruin.AddBox(new Vector3(pos.x, yBot + 0.56f, pos.y), new Vector3(1.66f, 0.28f, 1.66f), baseYaw);

            // Octagonal carved stone column shaft with a subtle upper capital cap for crisp grapple silhouettes.
            const int Sides = 8;
            float colBot = yBot + 0.68f;
            float shaftTop = y0 + height - 0.34f;
            float rBot = 0.64f;
            float rTop = 0.57f;
            var botPts = new Vector3[Sides];
            var topPts = new Vector3[Sides];
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides + baseYaw * Mathf.Deg2Rad;
                botPts[i] = new Vector3(pos.x + Mathf.Cos(a) * rBot, colBot, pos.y + Mathf.Sin(a) * rBot);
                topPts[i] = new Vector3(pos.x + Mathf.Cos(a) * rTop, shaftTop, pos.y + Mathf.Sin(a) * rTop);
            }
            for (int i = 0; i < Sides; i++)
            {
                int i1 = (i + 1) % Sides;
                AddFacetQuad(ruin, botPts[i], topPts[i], topPts[i1], botPts[i1], pos);
            }

            // Weathered square stone capital + slightly chipped crown stone on top.
            ruin.AddBox(new Vector3(pos.x, shaftTop + 0.14f, pos.y), new Vector3(1.48f, 0.28f, 1.48f), baseYaw);
            ruin.AddBox(
                new Vector3(pos.x + (Hash01(seed + 11) - 0.5f) * 0.14f, shaftTop + 0.34f, pos.y + (Hash01(seed + 19) - 0.5f) * 0.14f),
                new Vector3(1.16f, 0.16f, 1.08f), baseYaw + 6f);
        }

        static void AddDuelArenaBench(FuyukiMeshGen wood, Vector2 pos, float y0, float yawDeg)
        {
            float rad = yawDeg * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
            Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 center = new Vector3(pos.x, y0, pos.y);

            // Sturdy dark-timber bench (~2.05 m long × 0.62 m deep × 0.90 m back height), all pieces connected.
            wood.AddBox(center + Vector3.up * 0.46f, new Vector3(2.04f, 0.11f, 0.54f), yawDeg);
            wood.AddBox(center + Vector3.up * 0.78f - fwd * 0.24f, new Vector3(2.00f, 0.24f, 0.10f), yawDeg);
            wood.AddBox(center + Vector3.up * 0.26f, new Vector3(1.76f, 0.08f, 0.14f), yawDeg);

            float[] legX = { -0.82f, 0f, 0.82f };
            for (int i = 0; i < legX.Length; i++)
            {
                Vector3 lx = right * legX[i];
                wood.AddBox(center + lx + Vector3.up * 0.23f, new Vector3(0.14f, 0.46f, 0.52f), yawDeg);
                if (i != 1)
                    wood.AddBox(center + lx - fwd * 0.23f + Vector3.up * 0.66f, new Vector3(0.12f, 0.48f, 0.12f), yawDeg);
            }
        }

        static void AddDuelArenaLanternPost(FuyukiMeshGen iron, FuyukiMeshGen glow, Vector2 pos, float y0, float yawDeg)
        {
            float rad = yawDeg * Mathf.Deg2Rad;
            Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 basePos = new Vector3(pos.x, y0, pos.y);

            // Forged-iron pedestal + tall post (3.18 m) + inward lantern arm + hanging lantern cage.
            iron.AddTaperedCylinder(basePos, 0.30f, 0.18f, 0.42f, 8);
            iron.AddTaperedCylinder(basePos + Vector3.up * 0.40f, 0.11f, 0.075f, 2.66f, 8);
            iron.AddBox(basePos + Vector3.up * 3.04f + fwd * 0.22f, new Vector3(0.10f, 0.10f, 0.62f), yawDeg);
            iron.AddBox(basePos + Vector3.up * 2.86f + fwd * 0.14f, new Vector3(0.08f, 0.08f, 0.34f), yawDeg, 42f, 0f);

            Vector3 lanternCenter = basePos + Vector3.up * 2.72f + fwd * 0.46f;
            iron.AddBox(lanternCenter + Vector3.up * 0.22f, new Vector3(0.32f, 0.08f, 0.32f), yawDeg);
            iron.AddBox(lanternCenter - Vector3.up * 0.22f, new Vector3(0.26f, 0.07f, 0.26f), yawDeg);
            iron.AddBox(lanternCenter + Vector3.up * 0.30f, new Vector3(0.12f, 0.12f, 0.12f), yawDeg);
            glow.AddBox(lanternCenter, new Vector3(0.20f, 0.34f, 0.20f), yawDeg);
        }

        static void BuildOrganicCavernFloor(Vector2 c, float rx, float ry, float y0, Func<float, FuyukiMeshGen> sectorOf)
        {
            const int Rings = 10;
            const int Segs = 72;
            var ringPts = new Vector3[Rings + 1, Segs];

            for (int s = 0; s < Segs; s++)
            {
                float a = s * Mathf.PI * 2f / Segs;
                float cosA = Mathf.Cos(a), sinA = Mathf.Sin(a);
                float rimWave = 3.1f + 1.25f * Mathf.Sin(a * 5f + 0.7f) + 0.65f * Mathf.Cos(a * 9f - 0.3f);
                float maxRx = rx + rimWave;
                float maxRy = ry + rimWave;
                for (int r = 0; r <= Rings; r++)
                {
                    float frac = r / (float)Rings;
                    ringPts[r, s] = new Vector3(c.x + cosA * maxRx * frac, y0, c.y + sinA * maxRy * frac);
                }
            }

            Vector3 ctr = new Vector3(c.x, y0, c.y);
            for (int s = 0; s < Segs; s++)
            {
                int s1 = (s + 1) % Segs;
                Vector3 p0 = ringPts[1, s], p1 = ringPts[1, s1];
                sectorOf((ctr.x + p0.x + p1.x) / 3f).AddTri(ctr, p1, p0, Vector3.up);

                for (int r = 1; r < Rings; r++)
                {
                    Vector3 a0 = ringPts[r, s], a1 = ringPts[r, s1];
                    Vector3 b0 = ringPts[r + 1, s], b1 = ringPts[r + 1, s1];
                    float midX = (a0.x + a1.x + b0.x + b1.x) * 0.25f;
                    sectorOf(midX).AddQuad(a0, a1, b1, b0, Vector3.up);
                }
            }
        }

        static void BuildAncientDuelSanctuary(Vector2 c, float y0, FuyukiMeshGen ruin, FuyukiMeshGen runeGold)
        {
            float capR = DuelState.ZoneRadius * S; // 7.00 m

            // Weathered ancient broken stone ring pavers marking the 7.0 m capture circle naturally.
            const int Slabs = 28;
            for (int i = 0; i < Slabs; i++)
            {
                float aMid = (i + 0.5f) * Mathf.PI * 2f / Slabs;
                float jitterR = (Hash01(i * 19 + 3) - 0.5f) * 0.20f;
                float slabW = (Mathf.PI * 2f * capR / Slabs) * 0.80f;
                float slabD = 1.05f + Hash01(i * 29 + 7) * 0.35f;
                float slabH = 0.014f + Hash01(i * 37 + 11) * 0.008f;
                Vector2 p = c + new Vector2(Mathf.Cos(aMid) * (capR + jitterR), Mathf.Sin(aMid) * (capR + jitterR));
                float yaw = Mathf.Atan2(Mathf.Cos(aMid), Mathf.Sin(aMid)) * Mathf.Rad2Deg;
                ruin.AddBox(new Vector3(p.x, y0 + slabH * 0.5f, p.y), new Vector3(slabW, slabH, slabD), yaw);
            }

            // Inner scattered ring of weathered ancient courtyard flagstones (broken/sunken look!).
            const int InnerSlabs = 16;
            for (int i = 0; i < InnerSlabs; i++)
            {
                if (Hash01(i * 53 + 7) < 0.22f) continue; // natural missing/buried stone gaps
                float aMid = (i + 0.5f) * Mathf.PI * 2f / InnerSlabs;
                float r = 4.25f + (Hash01(i * 13 + 9) - 0.5f) * 0.45f;
                Vector2 p = c + new Vector2(Mathf.Cos(aMid) * r, Mathf.Sin(aMid) * r);
                float yaw = Mathf.Atan2(Mathf.Cos(aMid), Mathf.Sin(aMid)) * Mathf.Rad2Deg + (Hash01(i * 17) - 0.5f) * 12f;
                ruin.AddBox(new Vector3(p.x, y0 + 0.007f, p.y), new Vector3(1.45f, 0.014f, 1.05f), yaw);
            }

            // Subtle sunken antique-gold arcane inlays (segmented 8-arc ring + 8 subtle corner rune stones — zero neon Pokeball!).
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector2 marker = c + new Vector2(Mathf.Cos(a) * capR, Mathf.Sin(a) * capR);
                float yaw = a * Mathf.Rad2Deg;
                ruin.AddBox(new Vector3(marker.x, y0 + 0.018f, marker.y), new Vector3(0.68f, 0.036f, 0.68f), yaw + 45f);
                runeGold.AddBox(new Vector3(marker.x, y0 + 0.038f, marker.y), new Vector3(0.32f, 0.006f, 0.32f), yaw + 45f);
            }
            AddSegmentedAnnulus(runeGold, c, capR - 0.045f, capR + 0.045f, y0 + 0.022f, arcs: 8, arcFrac: 0.72f, segsPerArc: 6);

            // Subtle weathered carved 8-sided ancient medallion at the exact center (flush, understated).
            AddDiscTop(ruin, c, 2.05f, y0 + 0.012f, 8);
            AddSegmentedAnnulus(runeGold, c, 1.88f, 1.96f, y0 + 0.019f, arcs: 8, arcFrac: 0.65f, segsPerArc: 3);
        }

        static void BuildSpawnShrine(Vector2 sp, float inwardDir, float y0, FuyukiMeshGen ruin, FuyukiMeshGen teamCrystal, FuyukiMeshGen goldRune)
        {
            // Weathered ancient stone ritual octagon dais + subtle segmented rune inlay (not blinding solid neon!).
            AddDiscTop(ruin, sp, 2.75f, y0 + 0.014f, 8);
            AddSegmentedAnnulus(teamCrystal, sp, 2.52f, 2.66f, y0 + 0.022f, arcs: 8, arcFrac: 0.66f, segsPerArc: 3);
            AddSegmentedAnnulus(goldRune, sp, 1.45f, 1.52f, y0 + 0.020f, arcs: 4, arcFrac: 0.55f, segsPerArc: 4);

            // Broken half-buried weathered flagstones trailing 14 m inward toward the center.
            for (int i = 0; i < 10; i++)
            {
                float dist = 3.8f + i * 1.40f + (Hash01(i * 23 + (int)sp.x) - 0.5f) * 0.40f;
                float offZ = (Hash01(i * 41 + (int)sp.x + 7) - 0.5f) * 2.6f;
                float w = 1.25f + Hash01(i * 13 + 3) * 0.90f;
                float d = 0.90f + Hash01(i * 17 + 9) * 0.75f;
                float yaw = (Hash01(i * 31 + 5) - 0.5f) * 28f;
                ruin.AddBox(new Vector3(sp.x + inwardDir * dist, y0 + 0.008f, sp.y + offZ), new Vector3(w, 0.016f, d), yaw);
            }
        }

        // =========================================================================
        // 2. CAVERN WAITING CHAMBERS + PIG MERCHANT ("БОЛЬШИЕ ВЫИГРЫШИ")
        // =========================================================================

        static void BuildCavernWaitingRoom(
            int team, float y0, float yAbyss,
            FuyukiMeshGen floor, FuyukiMeshGen cliff, FuyukiMeshGen deepCliff, FuyukiMeshGen ruin,
            FuyukiMeshGen iron, FuyukiMeshGen woodDark, FuyukiMeshGen woodWarm,
            FuyukiMeshGen ember, FuyukiMeshGen runeGold, FuyukiMeshGen teamCrystal, FuyukiMeshGen violetCrystal,
            FuyukiMeshGen lantern, FuyukiMeshGen redCloth, FuyukiMeshGen goldCloth,
            List<CavernLightSpec> lights)
        {
            var centerSim = MapNavGrid.DuelLobbyCenter(team);
            Vector2 c = new Vector2(centerSim.X * S, centerSim.Y * S);
            float half = MapNavGrid.DuelLobbyHalfSize * S; // 9.60 m
            float floorHalf = half + 1.55f;
            float plinthHalf = floorHalf + 2.4f;

            floor.AddBox(new Vector3(c.x, y0 - 0.12f, c.y), new Vector3(floorHalf * 2f, 0.24f, floorHalf * 2f));
            deepCliff.AddBox(new Vector3(c.x, (yAbyss + y0 - 0.20f) * 0.5f, c.y),
                new Vector3(plinthHalf * 2f, (y0 - 0.20f) - yAbyss, plinthHalf * 2f));

            // Subtle weathered carved stone gathering pad under team spawn.
            float spawnDir = team == 0 ? -1f : 1f;
            Vector2 spawnMedallion = c + new Vector2(spawnDir * 2.85f, -1.40f);
            AddDiscTop(ruin, spawnMedallion, 2.35f, y0 + 0.012f, 8);
            AddSegmentedAnnulus(runeGold, spawnMedallion, 2.24f, 2.34f, y0 + 0.019f, arcs: 8, arcFrac: 0.62f, segsPerArc: 2);

            // Entry Seal weathered stone dais (DuelZoneView renders the animated glowing arcane ring atop this!).
            var sealSim = MapNavGrid.DuelLobbySealCenter(team);
            Vector2 sealC = new Vector2(sealSim.X * S, sealSim.Y * S);
            float sealR = DuelState.SealRadius * S; // 2.40 m
            AddDiscTop(ruin, sealC, sealR + 0.20f, y0 + 0.015f, 12);
            AddSegmentedAnnulus(teamCrystal, sealC, sealR + 0.14f, sealR + 0.24f, y0 + 0.022f, arcs: 8, arcFrac: 0.68f, segsPerArc: 3);

            float dirToArena = team == 0 ? 1f : -1f;
            AddTiltedCrystalCluster(teamCrystal, sealC + new Vector2(dirToArena * (sealR + 0.90f), -2.55f), y0 - 0.05f, 1.35f, team * 97 + 11);
            AddTiltedCrystalCluster(teamCrystal, sealC + new Vector2(dirToArena * (sealR + 0.90f), +2.55f), y0 - 0.05f, 1.35f, team * 97 + 23);

            // Sculpted organic basalt cave walls around all 4 sides (pushed slightly outward so crystals/braziers stay crisp!).
            float wallSpan = half + 1.55f;
            const int PerSide = 12;
            for (int side = 0; side < 4; side++)
            {
                bool isSouth = side == 0;
                for (int i = 0; i <= PerSide; i++)
                {
                    float t = (i / (float)PerSide) * 2f - 1f;
                    int seed = team * 500 + side * 47 + i * 13;
                    float jitter = (Hash01(seed) - 0.5f) * 0.55f;
                    Vector2 p = side switch
                    {
                        0 => c + new Vector2(t * wallSpan, -wallSpan + jitter),
                        1 => c + new Vector2(t * wallSpan, +wallSpan + jitter),
                        2 => c + new Vector2(-wallSpan + jitter, t * wallSpan),
                        _ => c + new Vector2(+wallSpan + jitter, t * wallSpan),
                    };

                    if (side == 1 && Mathf.Abs(p.x - c.x) < 3.8f)
                        p.y += 1.25f;

                    float h = isSouth
                        ? 0.55f + Hash01(seed + 3) * 0.35f
                        : 3.10f + Mathf.Sin(t * 2.4f + side) * 1.0f + Hash01(seed + 3) * 2.20f;
                    float rad = isSouth
                        ? 1.45f + Hash01(seed + 7) * 0.45f
                        : 2.20f + Hash01(seed + 7) * 0.85f;
                    AddSculptedRock(((i / 2 + side) & 1) == 0 ? cliff : deepCliff, p, y0 - 0.65f, rad, h, seed);

                    if (!isSouth && i % 3 == 1)
                    {
                        Vector2 backDir = side == 1 ? Vector2.up : (side == 2 ? Vector2.left : Vector2.right);
                        AddNaturalStalagmite(deepCliff, p + backDir * 1.95f, y0 - 0.9f, 1.55f, h + 2.8f, seed + 19);
                    }
                }
            }

            Vector2[] corners =
            {
                c + new Vector2(-half + 0.95f, +half - 0.95f),
                c + new Vector2(+half - 0.95f, +half - 0.95f),
                c + new Vector2(-half + 0.95f, -half + 0.95f),
                c + new Vector2(+half - 0.95f, -half + 0.95f),
            };
            for (int i = 0; i < corners.Length; i++)
            {
                bool isNorth = i < 2;
                AddCavernBrazier(cliff, iron, ember, corners[i], y0, isNorth ? 1.50f : 0.80f);
                Vector2 shift = new Vector2(corners[i].x < c.x ? 1.35f : -1.35f, isNorth ? -0.35f : 0.35f);
                AddTiltedCrystalCluster(violetCrystal, corners[i] + shift, y0 - 0.05f, isNorth ? 1.30f : 0.82f, team * 300 + i * 31);
            }

            BuildPigMerchantStall(team, y0, ruin, iron, woodDark, woodWarm, runeGold, lantern, redCloth, goldCloth);
            var mSim = MapNavGrid.DuelLobbyMerchantCenter(team);
            lights.Add(new CavernLightSpec
            {
                Name = $"m_duel_light_brazier_lobby_{team}",
                Pos = new Vector3(mSim.X * S, y0 + 4.4f, mSim.Y * S - 2.8f),
                Color = new Color(1.00f, 0.72f, 0.34f),
                Range = 28f,
                Intensity = 56f,
            });
        }

        static void BuildPigMerchantStall(
            int team, float y0,
            FuyukiMeshGen stone, FuyukiMeshGen iron, FuyukiMeshGen woodDark, FuyukiMeshGen woodWarm,
            FuyukiMeshGen goldCoins, FuyukiMeshGen lantern, FuyukiMeshGen redCloth, FuyukiMeshGen goldCloth)
        {
            var mSim = MapNavGrid.DuelLobbyMerchantCenter(team);
            Vector2 m = new Vector2(mSim.X * S, mSim.Y * S);

            woodDark.AddBox(new Vector3(m.x, y0 + 0.08f, m.y + 0.45f), new Vector3(5.40f, 0.16f, 2.70f));
            stone.AddBox(new Vector3(m.x, y0 + 0.03f, m.y - 1.05f), new Vector3(5.60f, 0.06f, 0.42f));

            woodDark.AddBox(new Vector3(m.x, y0 + 0.56f, m.y - 0.42f), new Vector3(4.60f, 0.92f, 0.68f));
            woodWarm.AddBox(new Vector3(m.x, y0 + 1.06f, m.y - 0.42f), new Vector3(4.84f, 0.12f, 0.86f));

            woodDark.AddBox(new Vector3(m.x, y0 + 1.45f, m.y + 1.52f), new Vector3(4.70f, 2.65f, 0.22f));
            woodWarm.AddBox(new Vector3(m.x, y0 + 1.35f, m.y + 1.35f), new Vector3(4.40f, 0.10f, 0.34f));
            woodWarm.AddBox(new Vector3(m.x, y0 + 2.05f, m.y + 1.35f), new Vector3(4.40f, 0.10f, 0.34f));

            woodWarm.AddBox(new Vector3(m.x, y0 + 0.28f, m.y + 0.55f), new Vector3(1.10f, 0.28f, 1.05f));

            const float postH = 3.05f;
            Vector2[] posts =
            {
                new Vector2(m.x - 2.28f, m.y - 0.68f),
                new Vector2(m.x + 2.28f, m.y - 0.68f),
                new Vector2(m.x - 2.28f, m.y + 1.55f),
                new Vector2(m.x + 2.28f, m.y + 1.55f),
            };
            for (int i = 0; i < posts.Length; i++)
                woodDark.AddBox(new Vector3(posts[i].x, y0 + 0.16f + postH * 0.5f, posts[i].y), new Vector3(0.22f, postH, 0.22f));
            woodDark.AddBox(new Vector3(m.x, y0 + postH + 0.10f, m.y - 0.68f), new Vector3(4.90f, 0.20f, 0.22f));
            woodDark.AddBox(new Vector3(m.x, y0 + postH + 0.22f, m.y + 1.55f), new Vector3(4.90f, 0.20f, 0.22f));

            const int Stripes = 7;
            float roofW = 5.10f;
            float stripeW = roofW / Stripes;
            for (int s = 0; s < Stripes; s++)
            {
                float sx = m.x - roofW * 0.5f + (s + 0.5f) * stripeW;
                var cloth = (s & 1) == 0 ? redCloth : goldCloth;
                cloth.AddBox(new Vector3(sx, y0 + postH + 0.34f, m.y + 0.42f), new Vector3(stripeW - 0.02f, 0.14f, 2.86f));
                cloth.AddBox(new Vector3(sx, y0 + postH + 0.10f, m.y - 0.98f), new Vector3(stripeW - 0.03f, 0.32f, 0.08f));
            }

            float signY = y0 + postH + 1.02f;
            float signZ = m.y - 0.88f;
            woodDark.AddBox(new Vector3(m.x, signY, signZ + 0.26f), new Vector3(5.04f, 1.32f, 0.14f));
            iron.AddBox(new Vector3(m.x - 1.80f, y0 + postH + 0.40f, signZ + 0.18f), new Vector3(0.10f, 0.55f, 0.10f));
            iron.AddBox(new Vector3(m.x + 1.80f, y0 + postH + 0.40f, signZ + 0.18f), new Vector3(0.10f, 0.55f, 0.10f));

            for (int side = -1; side <= 1; side += 2)
            {
                float lx = m.x + side * 2.52f;
                float lz = m.y - 0.72f;
                iron.AddBox(new Vector3(lx - side * 0.14f, y0 + postH - 0.18f, lz), new Vector3(0.36f, 0.08f, 0.08f));
                lantern.AddBox(new Vector3(lx, y0 + postH - 0.46f, lz), new Vector3(0.28f, 0.36f, 0.28f));

                woodWarm.AddBox(new Vector3(m.x + side * 3.10f, y0 + 0.38f, m.y + 0.10f), new Vector3(0.84f, 0.76f, 0.84f));
                woodDark.AddBox(new Vector3(m.x + side * 3.10f, y0 + 0.98f, m.y + 0.16f), new Vector3(0.58f, 0.52f, 0.58f));
                goldCoins.AddTaperedCylinder(new Vector3(m.x + side * 1.72f, y0 + 1.12f, m.y - 0.42f), 0.24f, 0.16f, 0.24f, 8);
                goldCoins.AddTaperedCylinder(new Vector3(m.x + side * 1.42f, y0 + 1.12f, m.y - 0.52f), 0.16f, 0.12f, 0.16f, 8);
            }
        }

        // =========================================================================
        // 3. SCULPTED ANGULAR CAVE PRIMITIVES
        // =========================================================================

        static void AddSculptedRock(FuyukiMeshGen gen, Vector2 pos, float yBot, float radius, float height, int seed)
        {
            const int Sides = 9;
            const int Rings = 4;
            float baseTwist = Hash01(seed) * Mathf.PI * 2f;
            float leanX = (Hash01(seed + 1) - 0.5f) * radius * 0.30f;
            float leanZ = (Hash01(seed + 2) - 0.5f) * radius * 0.30f;
            float aspectX = 0.84f + Hash01(seed + 3) * 0.40f;
            float aspectZ = 0.84f + Hash01(seed + 4) * 0.40f;

            var rings = new Vector3[Rings, Sides];
            float[] ringFracY = { 0.00f, 0.34f, 0.70f, 0.96f };
            float[] ringFracR = { 1.06f, 0.96f, 0.68f, 0.34f };

            for (int r = 0; r < Rings; r++)
            {
                float fy = ringFracY[r];
                float twist = baseTwist + r * 0.24f;
                for (int s = 0; s < Sides; s++)
                {
                    float a = twist + s * (Mathf.PI * 2f / Sides);
                    float nR = 0.74f + 0.46f * Hash01(seed * 19 + r * 31 + s * 7);
                    float ledge = (r == 1 && (s % 2 == 0)) ? 1.12f : 1f;
                    float rad = radius * ringFracR[r] * nR * ledge;
                    float yJit = r == 0 ? 0f : (Hash01(seed * 29 + r * 13 + s * 11) - 0.5f) * height * 0.10f;
                    float px = pos.x + leanX * fy + Mathf.Cos(a) * rad * aspectX;
                    float pz = pos.y + leanZ * fy + Mathf.Sin(a) * rad * aspectZ;
                    float py = yBot + height * fy + yJit;
                    rings[r, s] = new Vector3(px, py, pz);
                }
            }

            Vector3 apex = new Vector3(
                pos.x + leanX * 1.15f + (Hash01(seed + 9) - 0.5f) * radius * 0.25f,
                yBot + height * (1.02f + Hash01(seed + 10) * 0.08f),
                pos.y + leanZ * 1.15f + (Hash01(seed + 11) - 0.5f) * radius * 0.25f);

            for (int r = 0; r < Rings - 1; r++)
            {
                for (int s = 0; s < Sides; s++)
                {
                    int s1 = (s + 1) % Sides;
                    AddFacetQuad(gen, rings[r, s], rings[r + 1, s], rings[r + 1, s1], rings[r, s1], pos);
                }
            }
            for (int s = 0; s < Sides; s++)
            {
                int s1 = (s + 1) % Sides;
                AddFacetTri(gen, rings[Rings - 1, s], apex, rings[Rings - 1, s1], pos);
            }
        }

        static void AddNaturalStalagmite(FuyukiMeshGen gen, Vector2 pos, float yBot, float radius, float height, int seed)
        {
            AddSculptedRock(gen, pos, yBot, radius, height, seed);
            for (int k = 0; k < 2; k++)
            {
                float ang = Hash01(seed + k * 13 + 7) * Mathf.PI * 2f;
                float dist = radius * (0.48f + Hash01(seed + k * 7) * 0.30f);
                Vector2 sub = pos + new Vector2(Mathf.Cos(ang) * dist, Mathf.Sin(ang) * dist);
                AddSculptedRock(gen, sub, yBot, radius * 0.56f, height * (0.55f + Hash01(seed + k * 19) * 0.22f), seed + 101 + k * 23);
            }
        }

        static void AddCavernOverhangRib(FuyukiMeshGen gen, Vector2 baseXZ, Vector2 inwardDir, float yBase, float reach, float thickness, int seed)
        {
            Vector2 right = new Vector2(-inwardDir.y, inwardDir.x);
            Vector2 cur = baseXZ;
            float curY = yBase;
            for (int seg = 0; seg < 3; seg++)
            {
                float t0 = seg / 3f, t1 = (seg + 1) / 3f;
                Vector2 next = baseXZ + inwardDir * (reach * t1) + right * ((Hash01(seed + seg * 7) - 0.5f) * 1.4f);
                float nextY = yBase + Mathf.Sin(t1 * Mathf.PI * 0.65f) * 2.4f - t1 * 0.6f;
                Vector3 mid = new Vector3((cur.x + next.x) * 0.5f, (curY + nextY) * 0.5f, (cur.y + next.y) * 0.5f);
                float segLen = Vector2.Distance(cur, next) + 0.5f;
                float w = thickness * (1.15f - t0 * 0.32f);
                float h = thickness * (1.05f - t0 * 0.25f);
                float yaw = Mathf.Atan2(next.x - cur.x, next.y - cur.y) * Mathf.Rad2Deg;
                float pitch = -Mathf.Atan2(nextY - curY, Mathf.Max(0.1f, segLen)) * Mathf.Rad2Deg;
                gen.AddBox(mid, new Vector3(w, h, segLen), yaw, pitch, (Hash01(seed + seg * 11) - 0.5f) * 18f);

                if (seg >= 1)
                {
                    float toothH = 1.65f + Hash01(seed + seg * 23) * 1.35f;
                    gen.AddTaperedCylinder(new Vector3(next.x, nextY - h * 0.35f - toothH, next.y), 0.08f, 0.44f, toothH, 6);
                }
                cur = next;
                curY = nextY;
            }
        }

        static void AddBrokenTemplePillar(FuyukiMeshGen ruin, Vector2 pos, float yBot, float radius, float height, int seed)
        {
            float baseYaw = Hash01(seed) * 18f - 9f;
            ruin.AddBox(new Vector3(pos.x, yBot + 0.38f, pos.y), new Vector3(radius * 2.75f, 0.76f, radius * 2.75f), baseYaw);
            ruin.AddBox(new Vector3(pos.x, yBot + 0.90f, pos.y), new Vector3(radius * 2.30f, 0.34f, radius * 2.30f), baseYaw);

            const int Sides = 8;
            float colBot = yBot + 1.05f;
            float colH = Mathf.Max(2.0f, height - 1.05f);
            float breakAng = Hash01(seed + 5) * Mathf.PI * 2f;
            var botPts = new Vector3[Sides];
            var topPts = new Vector3[Sides];
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                float slant = Mathf.Cos(a - breakAng) * 0.70f + (Hash01(seed + i * 7) - 0.5f) * 0.25f;
                botPts[i] = new Vector3(pos.x + Mathf.Cos(a) * radius, colBot, pos.y + Mathf.Sin(a) * radius);
                topPts[i] = new Vector3(pos.x + Mathf.Cos(a) * (radius * 0.90f), colBot + colH + slant, pos.y + Mathf.Sin(a) * (radius * 0.90f));
            }
            Vector3 topCenter = new Vector3(pos.x, colBot + colH - 0.12f, pos.y);
            for (int i = 0; i < Sides; i++)
            {
                int i1 = (i + 1) % Sides;
                AddFacetQuad(ruin, botPts[i], topPts[i], topPts[i1], botPts[i1], pos);
                AddFacetTri(ruin, topPts[i], topCenter, topPts[i1], pos, forceUp: true);
            }
        }

        static void AddTiltedCrystalCluster(FuyukiMeshGen gen, Vector2 pos, float y0, float scale, int seed)
        {
            int count = 4 + (seed & 1);
            for (int k = 0; k < count; k++)
            {
                float yaw = (k * (360f / count)) + Hash01(seed + k * 7) * 42f;
                float tilt = k == 0 ? (6f + Hash01(seed + 3) * 8f) : (16f + Hash01(seed + k * 13) * 20f);
                float r = (k == 0 ? 0.28f : 0.15f + Hash01(seed + k * 5) * 0.08f) * scale;
                float h = (k == 0 ? 1.50f : 0.78f + Hash01(seed + k * 11) * 0.55f) * scale;
                float offset = k == 0 ? 0f : 0.24f * scale;
                float radYaw = yaw * Mathf.Deg2Rad;
                Vector3 basePos = new Vector3(pos.x + Mathf.Sin(radYaw) * offset, y0, pos.y + Mathf.Cos(radYaw) * offset);
                AddTiltedCrystalShard(gen, basePos, r, h, yaw, tilt);
            }
        }

        static void AddTiltedCrystalShard(FuyukiMeshGen gen, Vector3 basePos, float radius, float height, float yawDeg, float tiltDeg)
        {
            const int Sides = 6;
            Quaternion rot = Quaternion.Euler(tiltDeg, yawDeg, 0f);
            float shoulderY = height * 0.72f;
            var bPts = new Vector3[Sides];
            var sPts = new Vector3[Sides];
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                bPts[i] = basePos + rot * new Vector3(ca * radius, 0f, sa * radius);
                sPts[i] = basePos + rot * new Vector3(ca * (radius * 0.86f), shoulderY, sa * (radius * 0.86f));
            }
            Vector3 tip = basePos + rot * new Vector3(0f, height, 0f);
            Vector2 center2 = new Vector2(basePos.x, basePos.z);
            for (int i = 0; i < Sides; i++)
            {
                int i1 = (i + 1) % Sides;
                AddFacetQuad(gen, bPts[i], sPts[i], sPts[i1], bPts[i1], center2);
                AddFacetTri(gen, sPts[i], tip, sPts[i1], center2);
            }
        }

        static void AddCavernBrazier(FuyukiMeshGen rock, FuyukiMeshGen iron, FuyukiMeshGen ember, Vector2 pos, float y0, float h)
        {
            AddSculptedRock(rock, pos, y0 - 0.18f, 0.88f, h, (int)(pos.x * 13 + pos.y * 7));
            float bowlY = y0 - 0.10f + h;
            iron.AddTaperedCylinder(new Vector3(pos.x, bowlY, pos.y), 0.36f, 0.78f, 0.42f, 8);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + 0.4f;
                iron.AddBox(
                    new Vector3(pos.x + Mathf.Cos(a) * 0.66f, bowlY + 0.32f, pos.y + Mathf.Sin(a) * 0.66f),
                    new Vector3(0.10f, 0.50f, 0.10f), a * Mathf.Rad2Deg, 18f, 0f);
            }
            ember.AddTaperedCylinder(new Vector3(pos.x, bowlY + 0.32f, pos.y), 0.62f, 0.18f, 0.75f, 6);
            ember.AddTaperedCylinder(new Vector3(pos.x + 0.16f, bowlY + 0.36f, pos.y - 0.10f), 0.30f, 0.06f, 0.86f, 5);
            ember.AddTaperedCylinder(new Vector3(pos.x - 0.14f, bowlY + 0.34f, pos.y + 0.12f), 0.28f, 0.06f, 0.78f, 5);
        }

        static void AddIrregularPool(FuyukiMeshGen water, Vector2 c, float rx, float ry, float yawDeg, float y, int segs, int seed)
        {
            float radYaw = yawDeg * Mathf.Deg2Rad;
            float cy = Mathf.Cos(radYaw), sy = Mathf.Sin(radYaw);
            Vector3 ctr = new Vector3(c.x, y, c.y);
            var pts = new Vector3[segs];
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                float n = 0.78f + 0.36f * Mathf.Sin(a * 3f + seed) + 0.18f * Mathf.Cos(a * 5f - seed * 0.7f);
                float lx = Mathf.Cos(a) * rx * n;
                float lz = Mathf.Sin(a) * ry * n;
                pts[i] = new Vector3(c.x + lx * cy - lz * sy, y, c.y + lx * sy + lz * cy);
            }
            for (int i = 0; i < segs; i++)
                water.AddTri(ctr, pts[(i + 1) % segs], pts[i], Vector3.up);
        }

        static void AddIrregularChasmSkirt(FuyukiMeshGen gen, Vector2 c, float rx, float ry, float yBot, float yTop, int segs)
        {
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                float w0 = 0.9f * Mathf.Sin(a0 * 5f + 0.7f) + 0.5f * Mathf.Cos(a0 * 9f - 0.3f);
                float w1 = 0.9f * Mathf.Sin(a1 * 5f + 0.7f) + 0.5f * Mathf.Cos(a1 * 9f - 0.3f);
                Vector3 t0 = new Vector3(c.x + Mathf.Cos(a0) * (rx + w0), yTop, c.y + Mathf.Sin(a0) * (ry + w0));
                Vector3 t1 = new Vector3(c.x + Mathf.Cos(a1) * (rx + w1), yTop, c.y + Mathf.Sin(a1) * (ry + w1));
                Vector3 b0 = new Vector3(c.x + Mathf.Cos(a0) * (rx + w0 + 3.2f), yBot, c.y + Mathf.Sin(a0) * (ry + w0 + 3.2f));
                Vector3 b1 = new Vector3(c.x + Mathf.Cos(a1) * (rx + w1 + 3.2f), yBot, c.y + Mathf.Sin(a1) * (ry + w1 + 3.2f));
                AddFacetQuad(gen, b0, t0, t1, b1, c);
            }
        }

        static void AddFacetTri(FuyukiMeshGen gen, Vector3 a, Vector3 b, Vector3 c, Vector2 refCenter, bool forceUp = false)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return;
            n.Normalize();
            if (forceUp)
            {
                if (n.y < 0f) n = -n;
            }
            else
            {
                Vector3 mid = (a + b + c) / 3f;
                Vector3 outDir = new Vector3(mid.x - refCenter.x, 0.25f, mid.z - refCenter.y);
                if (Vector3.Dot(n, outDir) < 0f) n = -n;
            }
            gen.AddTri(a, b, c, n);
        }

        static void AddFacetQuad(FuyukiMeshGen gen, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 refCenter)
        {
            AddFacetTri(gen, a, b, c, refCenter);
            AddFacetTri(gen, a, c, d, refCenter);
        }

        // =========================================================================
        // 4. PROCEDURAL SEAMLESS VORONOI ROCK & CRACKED STONE PBR MATERIALS
        // =========================================================================

        static CavernMaterials BuildCavernMaterials()
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            EnsureCavernFloorTextures(out var floorAlb, out var floorNorm);
            EnsureCavernCliffTextures(out var cliffAlb, out var cliffNorm);
            EnsureCavernRuinTextures(out var ruinAlb, out var ruinNorm);

            var embersTex = AssetDatabase.LoadAssetAtPath<Texture2D>(EmbersSrcPath);

            // Natural earthy dark granite-slate cavern floor (larger 13 m tile scale, balanced bump, crisp rock grain!).
            var floorMat = EnsureUrpLitMat("fuyuki_duel_cave_floor.mat", litShader,
                baseColor: new Color(0.86f, 0.85f, 0.84f, 1f),
                baseMap: floorAlb, bumpMap: floorNorm, bumpScale: 1.05f,
                tiling: new Vector2(0.15f, 0.15f), smoothness: 0.24f, metallic: 0.03f);

            // Natural angular basalt cliff walls (no zebra stripes — genuine Voronoi rock planes!).
            var cliffMat = EnsureUrpLitMat("fuyuki_duel_cave_cliff.mat", litShader,
                baseColor: new Color(0.82f, 0.80f, 0.78f, 1f),
                baseMap: cliffAlb, bumpMap: cliffNorm, bumpScale: 1.35f,
                tiling: new Vector2(0.16f, 0.16f), smoothness: 0.16f, metallic: 0.02f);

            var deepCliffMat = EnsureUrpLitMat("fuyuki_duel_cave_deep.mat", litShader,
                baseColor: new Color(0.50f, 0.50f, 0.54f, 1f),
                baseMap: cliffAlb, bumpMap: cliffNorm, bumpScale: 1.40f,
                tiling: new Vector2(0.12f, 0.12f), smoothness: 0.14f, metallic: 0.03f);

            // Deep velvety cavern abyss void (zero harsh tiling grid!).
            var abyssMat = EnsureUrpLitMat("fuyuki_duel_cave_abyss.mat", litShader,
                baseColor: new Color(0.04f, 0.045f, 0.065f, 1f),
                baseMap: null, bumpMap: null, bumpScale: 1f,
                tiling: Vector2.one, smoothness: 0.08f, metallic: 0f);

            // Weathered warm-charcoal ancient temple stone for pillars, ruined arches, and sanctuary pavers.
            var ruinMat = EnsureUrpLitMat("fuyuki_duel_cave_ruin.mat", litShader,
                baseColor: new Color(0.82f, 0.79f, 0.74f, 1f),
                baseMap: ruinAlb, bumpMap: ruinNorm, bumpScale: 1.25f,
                tiling: new Vector2(0.36f, 0.36f), smoothness: 0.20f, metallic: 0.03f);

            var waterMat = EnsureUrpLitMat("fuyuki_duel_cave_water.mat", litShader,
                baseColor: new Color(0.05f, 0.14f, 0.20f, 1f),
                baseMap: null, bumpMap: floorNorm, bumpScale: 0.14f,
                tiling: new Vector2(0.16f, 0.16f), smoothness: 0.94f, metallic: 0.28f,
                emission: new Color(0.03f, 0.11f, 0.16f, 1f));

            var emberMat = EnsureUrpLitMat("fuyuki_duel_ember_glow.mat", litShader,
                baseColor: new Color(1.0f, 0.62f, 0.18f, 1f),
                baseMap: embersTex, bumpMap: null, bumpScale: 1f,
                tiling: new Vector2(0.6f, 0.6f), smoothness: 0.20f, metallic: 0f,
                emission: new Color(2.8f, 1.05f, 0.22f, 1f), emissionMap: embersTex);

            // Understated warm antique bronze-gold (not neon yellow!).
            var runeGoldMat = EnsureUrpLitMat("fuyuki_duel_rune_gold.mat", litShader,
                baseColor: new Color(0.76f, 0.58f, 0.28f, 1f),
                baseMap: null, bumpMap: null, bumpScale: 1f,
                tiling: Vector2.one, smoothness: 0.55f, metallic: 0.45f,
                emission: new Color(0.42f, 0.28f, 0.08f, 1f));

            var crystalBlueMat = EnsureUrpLitMat("fuyuki_duel_crystal_blue.mat", litShader,
                baseColor: new Color(0.16f, 0.68f, 0.96f, 1f),
                baseMap: null, bumpMap: null, bumpScale: 1f,
                tiling: Vector2.one, smoothness: 0.92f, metallic: 0.20f,
                emission: new Color(0.10f, 0.44f, 0.78f, 1f));

            var crystalVioletMat = EnsureUrpLitMat("fuyuki_duel_crystal_violet.mat", litShader,
                baseColor: new Color(0.66f, 0.26f, 0.86f, 1f),
                baseMap: null, bumpMap: null, bumpScale: 1f,
                tiling: Vector2.one, smoothness: 0.92f, metallic: 0.20f,
                emission: new Color(0.42f, 0.14f, 0.62f, 1f));

            var crystalRedMat = EnsureUrpLitMat("fuyuki_duel_crystal_red.mat", litShader,
                baseColor: new Color(0.92f, 0.26f, 0.22f, 1f),
                baseMap: null, bumpMap: null, bumpScale: 1f,
                tiling: Vector2.one, smoothness: 0.92f, metallic: 0.20f,
                emission: new Color(0.68f, 0.16f, 0.12f, 1f));

            return new CavernMaterials
            {
                Floor = floorMat,
                Cliff = cliffMat,
                DeepCliff = deepCliffMat,
                Abyss = abyssMat,
                Ruin = ruinMat,
                Water = waterMat,
                Ember = emberMat,
                RuneGold = runeGoldMat,
                CrystalBlue = crystalBlueMat,
                CrystalViolet = crystalVioletMat,
                CrystalRed = crystalRedMat,
                Iron = LoadMat("fuyuki_wrought_iron.mat", "fuyuki_dark_steel.mat"),
                WoodDark = LoadMat("fuyuki_dark_timber.mat", "fuyuki_park_wood.mat"),
                WoodWarm = LoadMat("fuyuki_park_wood.mat", "fuyuki_dark_timber.mat"),
                Lantern = LoadMat("fuyuki_lantern_glow.mat", "fuyuki_matou_amber_glow.mat"),
                RedCloth = LoadMat("fuyuki_port_container_red.mat", "fuyuki_buoy_red.mat"),
                GoldCloth = LoadMat("fuyuki_port_yellow.mat", "fuyuki_matou_amber_glow.mat"),
                Sign = EnsureSignMaterial(),
            };
        }

        static void EnsureCavernFloorTextures(out Texture2D albedoTex, out Texture2D normalTex)
        {
            const int N = 512;
            string albPath = TexRoot + "duel_cave_floor_albedo.png";
            string nrmPath = TexRoot + "duel_cave_floor_normal.png";

            Texture2D srcStone = null;
            if (File.Exists(CrackedStoneSrcPath))
            {
                srcStone = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                srcStone.LoadImage(File.ReadAllBytes(CrackedStoneSrcPath));
            }

            var height = new float[N * N];
            var albedo = new Color32[N * N];

            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float macroRock = SeamlessFbm(u, v, 4, 3, 17);
                    float midRock = SeamlessFbm(u, v, 4, 8, 53);
                    float fineGrit = SeamlessFbm(u, v, 2, 24, 91);

                    // Subtle natural Voronoi stone flag fractures (wide & organic, not noisy gravel!).
                    SeamlessVoronoiEdge(u, v, 5, 29, out float vEdge, out float vCell);
                    float fissure = 1f - Mathf.SmoothStep(0.015f, 0.085f, vEdge);

                    float srcLuma = 0.5f;
                    if (srcStone != null)
                    {
                        Color sc = srcStone.GetPixelBilinear(u, v);
                        srcLuma = sc.r * 0.299f + sc.g * 0.587f + sc.b * 0.114f;
                    }

                    float hVal = Mathf.Clamp01(0.38f * macroRock + 0.26f * midRock + 0.24f * srcLuma + 0.12f * fineGrit - 0.24f * fissure);
                    height[y * N + x] = hVal;

                    // Earthy subterranean granite-basalt stone & dusty cavern mineral earth (warm-grey + cool slate crevices!).
                    float warmDirt = SeamlessFbm(u, v, 3, 2, 131);
                    Color deepCrevice = new Color(0.16f, 0.16f, 0.19f, 1f);
                    Color slateStone = new Color(0.32f, 0.33f, 0.36f, 1f);
                    Color warmEarth = new Color(0.39f, 0.35f, 0.31f, 1f);
                    Color rockCol = Color.Lerp(deepCrevice, Color.Lerp(slateStone, warmEarth, warmDirt * 0.55f), hVal);
                    rockCol *= (0.90f + 0.18f * vCell);

                    float srcCrack = Mathf.Clamp01((srcLuma - 0.20f) * 2.5f);
                    rockCol *= Mathf.Lerp(0.48f, 1.05f, srcCrack) * (1f - fissure * 0.38f);
                    albedo[y * N + x] = rockCol;
                }
            }

            if (srcStone != null) UnityEngine.Object.DestroyImmediate(srcStone);
            SaveTexturePair(albPath, nrmPath, N, albedo, height, normalStrength: 2.1f, out albedoTex, out normalTex);
        }

        static void EnsureCavernCliffTextures(out Texture2D albedoTex, out Texture2D normalTex)
        {
            const int N = 512;
            string albPath = TexRoot + "duel_cave_cliff_albedo.png";
            string nrmPath = TexRoot + "duel_cave_cliff_normal.png";

            var height = new float[N * N];
            var albedo = new Color32[N * N];

            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    // Real angular Voronoi basalt rock faces (ZERO zebra stripes!) blended with subtle earthy mineral noise.
                    float warpU = u + (SeamlessFbm(u, v, 3, 4, 211) - 0.5f) * 0.08f;
                    float warpV = v + (SeamlessFbm(u, v, 3, 4, 263) - 0.5f) * 0.08f;
                    SeamlessVoronoiEdge(warpU, warpV, 5, 317, out float edgeA, out float cellA);
                    SeamlessVoronoiEdge(warpU, warpV, 11, 419, out float edgeB, out float cellB);

                    float bevelA = Mathf.SmoothStep(0.01f, 0.14f, edgeA);
                    float bevelB = Mathf.SmoothStep(0.01f, 0.11f, edgeB);
                    float surfaceNoise = SeamlessFbm(u, v, 4, 6, 307);
                    float micro = SeamlessFbm(u, v, 2, 22, 503);

                    float hVal = Mathf.Clamp01(0.44f * bevelA + 0.22f * bevelB + 0.24f * surfaceNoise + 0.10f * micro);
                    height[y * N + x] = hVal;

                    Color crevice = new Color(0.12f, 0.12f, 0.15f, 1f);
                    Color slateRock = new Color(0.30f, 0.30f, 0.33f, 1f);
                    Color warmOchreRock = new Color(0.38f, 0.34f, 0.30f, 1f);
                    Color mossDark = new Color(0.18f, 0.24f, 0.18f, 1f);

                    Color faceTint = Color.Lerp(slateRock, warmOchreRock, cellA * 0.55f);
                    Color col = Color.Lerp(crevice, faceTint * (0.85f + 0.28f * cellB), hVal);
                    float mossMask = Mathf.Clamp01((SeamlessFbm(u, v, 3, 4, 613) - 0.56f) * 3.0f);
                    col = Color.Lerp(col, mossDark, mossMask * 0.32f);
                    albedo[y * N + x] = col;
                }
            }

            SaveTexturePair(albPath, nrmPath, N, albedo, height, normalStrength: 3.1f, out albedoTex, out normalTex);
        }

        static void EnsureCavernRuinTextures(out Texture2D albedoTex, out Texture2D normalTex)
        {
            const int N = 512;
            string albPath = TexRoot + "duel_cave_ruin_albedo.png";
            string nrmPath = TexRoot + "duel_cave_ruin_normal.png";

            var height = new float[N * N];
            var albedo = new Color32[N * N];
            const int Rows = 4;
            const int Cols = 4;

            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N;
                float ry = v * Rows;
                int rowIdx = Mathf.FloorToInt(ry) % Rows;
                float fy = ry - Mathf.Floor(ry);
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N;
                    float rx = (u + (rowIdx % 2 == 0 ? 0f : 0.5f / Cols)) * Cols;
                    int colIdx = Mathf.FloorToInt(rx) % Cols;
                    float fx = rx - Mathf.Floor(rx);

                    float edgeX = Mathf.Min(fx, 1f - fx);
                    float edgeY = Mathf.Min(fy, 1f - fy);
                    float edge = Mathf.Min(edgeX, edgeY);
                    float wobble = (SeamlessFbm(u, v, 3, 12, 709) - 0.5f) * 0.032f;
                    float bevel = Mathf.Clamp01((edge + wobble - 0.025f) / 0.055f);

                    float blockTone = 0.86f + 0.28f * Hash01(rowIdx * 31 + colIdx * 17 + 5);
                    float grain = SeamlessFbm(u, v, 4, 14, 821);
                    float hVal = Mathf.Clamp01(bevel * (0.65f + 0.35f * grain));
                    height[y * N + x] = hVal;

                    Color mortar = new Color(0.13f, 0.13f, 0.14f, 1f);
                    Color stone = new Color(0.36f, 0.35f, 0.33f, 1f) * blockTone * (0.84f + 0.30f * grain);
                    albedo[y * N + x] = Color.Lerp(mortar, stone, bevel);
                }
            }

            SaveTexturePair(albPath, nrmPath, N, albedo, height, normalStrength: 2.8f, out albedoTex, out normalTex);
        }

        static void SeamlessVoronoiEdge(float u, float v, int cells, int seed, out float edgeDist, out float cellValue)
        {
            float px = (u - Mathf.Floor(u)) * cells;
            float py = (v - Mathf.Floor(v)) * cells;
            int ix = Mathf.FloorToInt(px);
            int iy = Mathf.FloorToInt(py);

            float d1 = 10f, d2 = 10f;
            float cVal = 0.5f;

            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int nx = ((ix + ox) % cells + cells) % cells;
                    int ny = ((iy + oy) % cells + cells) % cells;
                    int h = seed + nx * 131 + ny * 317;
                    float fx = ix + ox + 0.15f + 0.70f * Hash01(h);
                    float fy = iy + oy + 0.15f + 0.70f * Hash01(h + 19);
                    float dx = fx - px;
                    float dy = fy - py;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < d1)
                    {
                        d2 = d1;
                        d1 = d;
                        cVal = Hash01(h + 47);
                    }
                    else if (d < d2)
                    {
                        d2 = d;
                    }
                }
            }

            edgeDist = d2 - d1;
            cellValue = cVal;
        }

        static void SaveTexturePair(
            string albPath, string nrmPath, int n, Color32[] albedo, float[] height, float normalStrength,
            out Texture2D albedoTex, out Texture2D normalTex)
        {
            var albImg = new Texture2D(n, n, TextureFormat.RGBA32, false);
            albImg.SetPixels32(albedo);
            File.WriteAllBytes(albPath, albImg.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(albImg);

            var nrmPixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                int ym = (y - 1 + n) % n;
                int yp = (y + 1) % n;
                for (int x = 0; x < n; x++)
                {
                    int xm = (x - 1 + n) % n;
                    int xp = (x + 1) % n;
                    float tl = height[ym * n + xm], tc = height[ym * n + x], tr = height[ym * n + xp];
                    float ml = height[y * n + xm], mr = height[y * n + xp];
                    float bl = height[yp * n + xm], bc = height[yp * n + x], br = height[yp * n + xp];
                    float dx = (tr + 2f * mr + br) - (tl + 2f * ml + bl);
                    float dy = (bl + 2f * bc + br) - (tl + 2f * tc + tr);
                    Vector3 nrm = new Vector3(-dx * normalStrength, -dy * normalStrength, 1f).normalized;
                    nrmPixels[y * n + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.z * 0.5f + 0.5f) * 255f), 0, 255),
                        255);
                }
            }

            var nrmImg = new Texture2D(n, n, TextureFormat.RGBA32, false);
            nrmImg.SetPixels32(nrmPixels);
            File.WriteAllBytes(nrmPath, nrmImg.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(nrmImg);

            AssetDatabase.ImportAsset(albPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(nrmPath, ImportAssetOptions.ForceSynchronousImport);

            var albImp = AssetImporter.GetAtPath(albPath) as TextureImporter;
            if (albImp != null)
            {
                albImp.textureType = TextureImporterType.Default;
                albImp.wrapMode = TextureWrapMode.Repeat;
                albImp.mipmapEnabled = true;
                albImp.anisoLevel = 8;
                albImp.SaveAndReimport();
            }

            var nrmImp = AssetImporter.GetAtPath(nrmPath) as TextureImporter;
            if (nrmImp != null)
            {
                nrmImp.textureType = TextureImporterType.NormalMap;
                nrmImp.wrapMode = TextureWrapMode.Repeat;
                nrmImp.mipmapEnabled = true;
                nrmImp.anisoLevel = 8;
                nrmImp.SaveAndReimport();
            }

            albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
        }

        static Material EnsureUrpLitMat(
            string fileName, Shader shader, Color baseColor, Texture2D baseMap, Texture2D bumpMap,
            float bumpScale, Vector2 tiling, float smoothness, float metallic,
            Color? emission = null, Texture2D emissionMap = null)
        {
            string path = MatRoot + fileName;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(fileName) };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTexture("_MainTex", baseMap);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetTextureScale("_MainTex", tiling);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (bumpMap != null)
            {
                mat.SetTexture("_BumpMap", bumpMap);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (emission.HasValue)
            {
                mat.SetColor("_EmissionColor", emission.Value);
                mat.SetTexture("_EmissionMap", emissionMap);
                if (emissionMap != null) mat.SetTextureScale("_EmissionMap", tiling);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        static float SeamlessFbm(float u, float v, int octaves, int baseFreq, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int freq = baseFreq;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * SeamlessValueNoise(u, v, freq, seed + o * 59);
                norm += amp;
                amp *= 0.5f;
                freq *= 2;
            }
            return sum / Mathf.Max(1e-4f, norm);
        }

        static float SeamlessValueNoise(float u, float v, int period, int seed)
        {
            float x = u * period;
            float y = v * period;
            int x0 = ((Mathf.FloorToInt(x) % period) + period) % period;
            int y0 = ((Mathf.FloorToInt(y) % period) + period) % period;
            int x1 = (x0 + 1) % period;
            int y1 = (y0 + 1) % period;
            float tx = x - Mathf.Floor(x);
            float ty = y - Mathf.Floor(y);
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float c00 = Hash01(seed + x0 * 73 + y0 * 179);
            float c10 = Hash01(seed + x1 * 73 + y0 * 179);
            float c01 = Hash01(seed + x0 * 73 + y1 * 179);
            float c11 = Hash01(seed + x1 * 73 + y1 * 179);
            return Mathf.Lerp(Mathf.Lerp(c00, c10, tx), Mathf.Lerp(c01, c11, tx), ty);
        }

        static Mesh BuildPigSignboardsMesh(float y0)
        {
            const float postH = 3.05f;
            float signY = y0 + postH + 1.02f;
            float halfW = 2.40f;
            float halfH = 0.60f;
            float tiltRad = 22f * Mathf.Deg2Rad;
            Vector3 upDir = new Vector3(0f, Mathf.Cos(tiltRad), Mathf.Sin(tiltRad));
            Vector3 normal = new Vector3(0f, Mathf.Sin(tiltRad), -Mathf.Cos(tiltRad));

            var verts = new Vector3[8];
            var norms = new Vector3[8];
            var uvs = new Vector2[8];
            var tris = new int[12];

            for (int team = 0; team < 2; team++)
            {
                var mSim = MapNavGrid.DuelLobbyMerchantCenter(team);
                Vector3 center = new Vector3(mSim.X * S, signY, mSim.Y * S - 1.02f);
                int v = team * 4;
                int t = team * 6;
                verts[v + 0] = center + new Vector3(-halfW, 0f, 0f) - upDir * halfH;
                verts[v + 1] = center + new Vector3(+halfW, 0f, 0f) - upDir * halfH;
                verts[v + 2] = center + new Vector3(+halfW, 0f, 0f) + upDir * halfH;
                verts[v + 3] = center + new Vector3(-halfW, 0f, 0f) + upDir * halfH;
                norms[v + 0] = norms[v + 1] = norms[v + 2] = norms[v + 3] = normal;
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);
                tris[t + 0] = v + 0; tris[t + 1] = v + 3; tris[t + 2] = v + 2;
                tris[t + 3] = v + 0; tris[t + 4] = v + 2; tris[t + 5] = v + 1;
            }

            var mesh = new Mesh { name = "duel_pig_signs" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material EnsureSignMaterial()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SignTexturePath);
            if (tex == null)
            {
                AssetDatabase.ImportAsset(SignTexturePath, ImportAssetOptions.ForceSynchronousImport);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SignTexturePath);
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SignMaterialPath);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            if (mat == null)
            {
                mat = new Material(shader) { name = "fuyuki_duel_pig_sign" };
                AssetDatabase.CreateAsset(mat, SignMaterialPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_MainTex", tex);
            }
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static float Hash01(int n)
        {
            unchecked
            {
                uint x = (uint)n * 747796405u + 2891336453u;
                x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFu) / 65535f;
            }
        }

        static void AddDiscTop(FuyukiMeshGen gen, Vector2 c, float r, float y, int segs)
        {
            Vector3 ctr = new Vector3(c.x, y, c.y);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = new Vector3(c.x + Mathf.Cos(a0) * r, y, c.y + Mathf.Sin(a0) * r);
                Vector3 p1 = new Vector3(c.x + Mathf.Cos(a1) * r, y, c.y + Mathf.Sin(a1) * r);
                gen.AddTri(ctr, p1, p0, Vector3.up);
            }
        }

        static void AddSegmentedAnnulus(FuyukiMeshGen gen, Vector2 c, float rIn, float rOut, float y, int arcs, float arcFrac, int segsPerArc)
        {
            float step = Mathf.PI * 2f / arcs;
            float span = step * arcFrac;
            float margin = (step - span) * 0.5f;
            for (int aIdx = 0; aIdx < arcs; aIdx++)
            {
                float aStart = aIdx * step + margin;
                for (int s = 0; s < segsPerArc; s++)
                {
                    float a0 = aStart + span * (s / (float)segsPerArc);
                    float a1 = aStart + span * ((s + 1) / (float)segsPerArc);
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                    float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                    Vector3 i0 = new Vector3(c.x + c0 * rIn, y, c.y + s0 * rIn);
                    Vector3 o0 = new Vector3(c.x + c0 * rOut, y, c.y + s0 * rOut);
                    Vector3 o1 = new Vector3(c.x + c1 * rOut, y, c.y + s1 * rOut);
                    Vector3 i1 = new Vector3(c.x + c1 * rIn, y, c.y + s1 * rIn);
                    gen.AddQuad(i0, i1, o1, o0, Vector3.up);
                }
            }
        }

        static Material LoadMat(string primary, string fallback = null)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + primary);
            if (m != null) return m;
            if (!string.IsNullOrEmpty(fallback))
                m = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + fallback);
            return m;
        }

        static void SaveMeshesAsset((string name, Mesh mesh, Material mat, bool castShadows)[] parts)
        {
            if (File.Exists(MeshAssetPath))
                AssetDatabase.DeleteAsset(MeshAssetPath);

            Mesh main = null;
            for (int i = 0; i < parts.Length; i++)
            {
                var mesh = parts[i].mesh;
                if (mesh == null || mesh.vertexCount == 0) continue;
                if (main == null)
                {
                    main = mesh;
                    AssetDatabase.CreateAsset(main, MeshAssetPath);
                }
                else
                {
                    AssetDatabase.AddObjectToAsset(mesh, main);
                }
            }
            AssetDatabase.SaveAssets();
        }
    }
}
