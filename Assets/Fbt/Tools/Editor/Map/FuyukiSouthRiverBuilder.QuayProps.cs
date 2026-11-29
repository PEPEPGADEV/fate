// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiSouthRiverBuilder
    {
        struct MeshStamp
        {
            public Vector3[] Verts;
            public Vector3[] Norms;
            public Vector2[] UVs;
            public int[] Tris;

            public static MeshStamp ExtractSubmeshRegion(Mesh src, int subMesh, Vector3 pivot, Func<Vector3, Vector3, Vector3, bool> triFilter)
            {
                if (src == null || subMesh < 0 || subMesh >= src.subMeshCount)
                    return default;
                var sv = src.vertices;
                var sn = src.normals;
                var suv = src.uv;
                var st = src.GetTriangles(subMesh);
                bool hasNorm = sn != null && sn.Length == sv.Length;
                bool hasUv = suv != null && suv.Length == sv.Length;

                var vOut = new List<Vector3>();
                var nOut = new List<Vector3>();
                var uvOut = new List<Vector2>();
                var tOut = new List<int>();
                var map = new Dictionary<int, int>();

                int MapVert(int idx)
                {
                    if (map.TryGetValue(idx, out int mapped)) return mapped;
                    mapped = vOut.Count;
                    map[idx] = mapped;
                    vOut.Add(sv[idx] - pivot);
                    nOut.Add(hasNorm ? sn[idx] : Vector3.up);
                    uvOut.Add(hasUv ? suv[idx] : Vector2.zero);
                    return mapped;
                }

                for (int t = 0; t + 2 < st.Length; t += 3)
                {
                    Vector3 a = sv[st[t]], b = sv[st[t + 1]], c = sv[st[t + 2]];
                    if (!triFilter(a, b, c)) continue;
                    tOut.Add(MapVert(st[t]));
                    tOut.Add(MapVert(st[t + 1]));
                    tOut.Add(MapVert(st[t + 2]));
                }

                return new MeshStamp
                {
                    Verts = vOut.ToArray(),
                    Norms = nOut.ToArray(),
                    UVs = uvOut.ToArray(),
                    Tris = tOut.ToArray(),
                };
            }

            public static MeshStamp ExtractNormalizedTriRegion(Mesh src, int subMesh, Vector2 pivotXZ, Func<Vector3, Vector3, Vector3, bool> triFilter)
            {
                if (src == null || subMesh < 0 || subMesh >= src.subMeshCount)
                    return default;
                var sv = src.vertices;
                var st = src.GetTriangles(subMesh);
                float minY = float.MaxValue;
                int matched = 0;
                for (int t = 0; t + 2 < st.Length; t += 3)
                {
                    Vector3 a = sv[st[t]], b = sv[st[t + 1]], c = sv[st[t + 2]];
                    if (!triFilter(a, b, c)) continue;
                    minY = Mathf.Min(minY, Mathf.Min(a.y, Mathf.Min(b.y, c.y)));
                    matched++;
                }
                if (matched == 0) return default;
                return ExtractSubmeshRegion(src, subMesh, new Vector3(pivotXZ.x, minY, pivotXZ.y), triFilter);
            }

            public bool IsValid => Tris != null && Tris.Length >= 3;

            public void Stamp(MeshGen dst, Vector3 pos, float yawDeg, Vector3 scale, float tiltDegX = 0f)
            {
                if (!IsValid) return;
                Quaternion rot = Quaternion.Euler(tiltDegX, yawDeg, 0f);
                Vector3 invScale = new Vector3(
                    Mathf.Abs(scale.x) > 1e-4f ? 1f / scale.x : 1f,
                    Mathf.Abs(scale.y) > 1e-4f ? 1f / scale.y : 1f,
                    Mathf.Abs(scale.z) > 1e-4f ? 1f / scale.z : 1f);
                bool flipWinding = (scale.x * scale.y * scale.z) < 0f;

                for (int t = 0; t + 2 < Tris.Length; t += 3)
                {
                    int i0 = Tris[t];
                    int i1 = flipWinding ? Tris[t + 2] : Tris[t + 1];
                    int i2 = flipWinding ? Tris[t + 1] : Tris[t + 2];

                    Vector3 a = pos + rot * Vector3.Scale(Verts[i0], scale);
                    Vector3 b = pos + rot * Vector3.Scale(Verts[i1], scale);
                    Vector3 c = pos + rot * Vector3.Scale(Verts[i2], scale);
                    Vector3 na = (rot * Vector3.Scale(Norms[i0], invScale)).normalized;
                    Vector3 nb = (rot * Vector3.Scale(Norms[i1], invScale)).normalized;
                    Vector3 nc = (rot * Vector3.Scale(Norms[i2], invScale)).normalized;
                    dst.AddRawTri(a, b, c, na, nb, nc, UVs[i0], UVs[i1], UVs[i2]);
                }
            }
        }

        struct LampTemplates
        {
            public MeshStamp Pole;
            public MeshStamp Plinth;
            public MeshStamp Globe;
        }

        struct BotanicalTemplates
        {
            public MeshStamp BushPeony;
            public MeshStamp FernRosette;
            public MeshStamp PinkBlossomA;
            public MeshStamp PinkBlossomB;
            public MeshStamp Wildflowers;
        }

        static List<Vector3> BuildLowerTierQuayProps(
            MeshGen canalWallGen, MeshGen canalCopeGen,
            MeshGen upperWallGen, MeshGen upperCopeGen,
            MeshGen drainDarkGen,
            MeshGen railPostGen, MeshGen railBarGen,
            MeshGen buoyRedGen, MeshGen buoyWhiteGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            MeshGen footbridgeDeckGen, MeshGen quayWoodGen,
            MeshGen planterBushGen, MeshGen planterFernGen,
            MeshGen planterBlossomGen, MeshGen planterWildflowerGen)
        {
            var lightPositions = new List<Vector3>();
            var lamps = LoadNorthCanalLampTemplates();
            var flora = LoadBotanicalTemplates();

            // 1. Central Arched Pedestrian Footbridge (Z = 2.48, X in [-0.36, 13.32]) with jp_river_rail fences
            BuildCentralFootbridge(
                canalWallGen, canalCopeGen, upperWallGen, upperCopeGen,
                railPostGen, railBarGen, lanternFrameGen, lanternGlowGen,
                footbridgeDeckGen, in lamps, lightPositions);

            // 2. North-Canal style fences & plinth streetlamps on lower 1.28m canal coping & upper 2.56m promenades
            BuildAllRiverFencesAndLamps(railPostGen, railBarGen, lanternFrameGen, lanternGlowGen, in lamps, lightPositions);

            // 3. Eight Cedar-and-Stone Riverside Benches backed against upper retaining walls
            foreach (float bz in new[] { -11.84f, -0.90f, 5.95f })
            {
                BuildQuayBench(railPostGen, quayWoodGen, new Vector3(-3.88f, QuayY, bz), yawDeg: 90f, length: 1.88f);
                BuildQuayBench(railPostGen, quayWoodGen, new Vector3(16.84f, QuayY, bz), yawDeg: -90f, length: 1.88f);
            }
            BuildQuayBench(railPostGen, quayWoodGen, new Vector3(-3.88f, QuayY, 13.58f), yawDeg: 90f, length: 1.44f);
            BuildQuayBench(railPostGen, quayWoodGen, new Vector3(16.84f, QuayY, 13.58f), yawDeg: -90f, length: 1.44f);

            // 4. Ten Raised Dressed Stone Planters with real 512px textured Fuyuki bushes, ferns, and blossoms
            var planterSpecs = new (float z, float lenZ, bool hasTree, int seed)[]
            {
                (-14.60f, 1.44f, true,  1),
                ( -9.10f, 1.36f, false, 2),
                ( -2.70f, 1.44f, false, 3),
                (  7.75f, 1.44f, true,  4),
                ( 15.15f, 1.12f, true,  5),
            };
            foreach (var ps in planterSpecs)
            {
                BuildQuayPlanter(upperWallGen, upperCopeGen, drainDarkGen,
                    planterBushGen, planterFernGen, planterBlossomGen, planterWildflowerGen,
                    new Vector3(-3.88f, QuayY, ps.z), ps.lenZ, ps.hasTree, ps.seed, in flora);
                BuildQuayPlanter(upperWallGen, upperCopeGen, drainDarkGen,
                    planterBushGen, planterFernGen, planterBlossomGen, planterWildflowerGen,
                    new Vector3(16.84f, QuayY, ps.z), ps.lenZ, ps.hasTree, ps.seed + 10, in flora);
            }

            // 5. Canal Water-Level Depth Gauges (matching North Canal Screenshot 2)
            foreach (float gz in new[] { -0.42f, 13.72f })
            {
                BuildWaterDepthGauge(buoyWhiteGen, buoyRedGen, new Vector3(0.17f, 0.12f, gz), dirX: 1f);
                BuildWaterDepthGauge(buoyWhiteGen, buoyRedGen, new Vector3(12.79f, 0.12f, gz), dirX: -1f);
            }

            return lightPositions;
        }

        static LampTemplates LoadNorthCanalLampTemplates()
        {
            var riverLib = LoadAssetMeshLookup(RiverMeshesPath);
            if (!riverLib.TryGetValue("River_m372", out var railMesh) || railMesh == null)
            {
                Debug.LogError("FuyukiSouthRiverBuilder: missing River_m372 in River_meshes.asset.");
                return default;
            }

            var pivot = new Vector3(8.970f, 1.370f, 70.392f);
            var pole = MeshStamp.ExtractSubmeshRegion(railMesh, 0, pivot, (a, b, c) =>
            {
                Vector3 mn = Vector3.Min(a, Vector3.Min(b, c));
                Vector3 mx = Vector3.Max(a, Vector3.Max(b, c));
                return mn.x >= 8.80f && mx.x <= 9.14f && mn.z >= 70.23f && mx.z <= 70.56f && mn.y >= 1.705f && (mx.z - mn.z) < 0.35f;
            });
            var plinth = MeshStamp.ExtractSubmeshRegion(railMesh, 1, pivot, (a, b, c) =>
            {
                Vector3 mid = (a + b + c) * (1f / 3f);
                return mid.x >= 8.70f && mid.x <= 9.20f && mid.z >= 70.15f && mid.z <= 70.65f;
            });
            var globe = MeshStamp.ExtractSubmeshRegion(railMesh, 2, pivot, (a, b, c) =>
            {
                Vector3 mid = (a + b + c) * (1f / 3f);
                return mid.x >= 8.80f && mid.x <= 9.15f && mid.z >= 70.20f && mid.z <= 70.58f;
            });

            if (!pole.IsValid || !plinth.IsValid || !globe.IsValid)
                Debug.LogError($"FuyukiSouthRiverBuilder: River_m372 lamp template incomplete (pole={pole.IsValid}, plinth={plinth.IsValid}, globe={globe.IsValid}).");

            return new LampTemplates { Pole = pole, Plinth = plinth, Globe = globe };
        }

        static BotanicalTemplates LoadBotanicalTemplates()
        {
            var arenaLib = LoadAssetMeshLookup(ArenaMeshesPath);

            MeshStamp Extract(string meshName, Vector2 pivotXZ, Func<Vector3, Vector3, Vector3, bool> pred)
            {
                if (!arenaLib.TryGetValue(meshName, out var mesh) || mesh == null)
                {
                    Debug.LogError($"FuyukiSouthRiverBuilder: missing botanical source mesh {meshName}.");
                    return default;
                }
                var stamp = MeshStamp.ExtractNormalizedTriRegion(mesh, 0, pivotXZ, pred);
                if (!stamp.IsValid)
                    Debug.LogError($"FuyukiSouthRiverBuilder: botanical region filter matched 0 tris in {meshName}.");
                return stamp;
            }

            return new BotanicalTemplates
            {
                BushPeony = Extract("ArenaBase_m139", new Vector2(7.97f, 47.67f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 7.10f && mid.x <= 8.80f && mid.z >= 46.85f && mid.z <= 48.45f;
                }),
                FernRosette = Extract("ArenaBase_m260", new Vector2(17.94f, 53.44f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 17.00f && mid.x <= 18.90f && mid.z >= 52.40f && mid.z <= 54.50f;
                }),
                PinkBlossomA = Extract("ArenaBase_m254", new Vector2(15.56f, 67.05f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.z >= 66.35f && mid.z <= 67.70f;
                }),
                PinkBlossomB = Extract("ArenaBase_m254", new Vector2(15.47f, 68.25f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.z >= 67.80f && mid.z <= 68.70f;
                }),
                Wildflowers = Extract("ArenaBase_m212", new Vector2(1.24f, 59.25f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 0.85f && mid.x <= 1.65f && mid.z >= 58.85f && mid.z <= 59.65f;
                }),
            };
        }

        static void BuildAllRiverFencesAndLamps(
            MeshGen plinthGen, MeshGen railBarGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            in LampTemplates lamps, List<Vector3> lightPositions)
        {
            const float LowerCopeTopY = 1.350f;
            const float UpperCopeTopY = 2.630f;

            // 1. Lower 1.28m Canal Coping Fences (exact jp_river_rail + plinth lamps along water edge)
            var lowerRuns = new (float z0, float z1, float[] lamps)[]
            {
                (-15.88f, -7.84f, new[] { 1.80f, 6.24f }),
                ( -3.52f,  0.76f, new[] { 2.14f }),
                (  4.20f,  8.48f, new[] { 2.14f }),
                ( 12.80f, 15.84f, new[] { 1.52f }),
            };
            foreach (var r in lowerRuns)
            {
                AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                    new Vector3(-0.08f, LowerCopeTopY, r.z0), new Vector3(-0.08f, LowerCopeTopY, r.z1),
                    r.lamps, in lamps, lightPositions);
                AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                    new Vector3(13.04f, LowerCopeTopY, r.z0), new Vector3(13.04f, LowerCopeTopY, r.z1),
                    r.lamps, in lamps, lightPositions);
            }

            // East North-Quay return & South quay end fences
            AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                new Vector3(13.04f, LowerCopeTopY, 16.00f), new Vector3(17.36f, LowerCopeTopY, 16.00f),
                new[] { 2.16f }, in lamps, lightPositions);
            AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                new Vector3(-4.40f, QuayY, -15.96f), new Vector3(-0.28f, QuayY, -15.96f),
                Array.Empty<float>(), in lamps, lightPositions);
            AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                new Vector3(13.24f, QuayY, -15.96f), new Vector3(17.36f, QuayY, -15.96f),
                Array.Empty<float>(), in lamps, lightPositions);

            // 2. Upper 2.56m Promenade Fences unified with the North-Canal profile
            var upperRuns = new (float z0, float z1, float[] lamps)[]
            {
                (-15.88f, -7.84f, new[] { 4.02f }),
                ( -3.52f,  8.48f, new[] { 3.00f, 9.00f }),
                ( 12.80f, 15.88f, new[] { 1.54f }),
            };
            foreach (var r in upperRuns)
            {
                AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                    new Vector3(-4.56f, UpperCopeTopY, r.z0), new Vector3(-4.56f, UpperCopeTopY, r.z1),
                    r.lamps, in lamps, lightPositions);
                AddNorthCanalFenceRun(plinthGen, railBarGen, lanternFrameGen, lanternGlowGen,
                    new Vector3(17.52f, UpperCopeTopY, r.z0), new Vector3(17.52f, UpperCopeTopY, r.z1),
                    r.lamps, in lamps, lightPositions);
            }
        }

        static void AddNorthCanalFenceRun(
            MeshGen plinthGen, MeshGen railBarGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            Vector3 from, Vector3 to, float[] lampStations,
            in LampTemplates lamps, List<Vector3> lightPositions,
            float[] plinthOnlyStations = null)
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
            if (plinthOnlyStations != null) allPlinthStations.AddRange(plinthOnlyStations);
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
            if (plinthOnlyStations != null)
            {
                foreach (float sPlinth in plinthOnlyStations)
                    lamps.Plinth.Stamp(plinthGen, from + dir * sPlinth, yaw, Vector3.one);
            }

            // Main ~1.0m vertical posts (lit_123, 0.052 x 0.610 x 0.056m)
            int postSegs = Mathf.Max(1, Mathf.RoundToInt(totalLen / 1.00f));
            var postStations = new List<float>(postSegs + 1);
            for (int i = 0; i <= postSegs; i++)
            {
                float s = totalLen * (i / (float)postSegs);
                if (NearPlinth(s, 0.21f)) continue;
                postStations.Add(s);
                railBarGen.AddBox(from + dir * s + Vector3.up * 0.305f, new Vector3(0.052f, 0.610f, 0.056f), yaw);
            }

            // Continuous top rail (+0.580m) & upper-middle rail (+0.490m) passing above 0.343m stone plinths
            Vector3 mid = (from + to) * 0.5f;
            railBarGen.AddBox(mid + Vector3.up * 0.580f, new Vector3(0.048f, 0.040f, totalLen), yaw, pitch);
            railBarGen.AddBox(mid + Vector3.up * 0.490f, new Vector3(0.026f, 0.026f, totalLen), yaw, pitch);

            // Bottom rail (+0.090m) split neatly at stone plinth edges (+-0.185m)
            float cur = 0f;
            for (int i = 0; i <= allPlinthStations.Count; i++)
            {
                float segEnd = i < allPlinthStations.Count ? allPlinthStations[i] - 0.185f : totalLen;
                if (segEnd - cur > 0.06f)
                {
                    Vector3 subMid = from + dir * ((cur + segEnd) * 0.5f);
                    railBarGen.AddBox(subMid + Vector3.up * 0.090f, new Vector3(0.026f, 0.026f, segEnd - cur), yaw, pitch);
                }
                if (i < allPlinthStations.Count)
                    cur = Mathf.Max(cur, allPlinthStations[i] + 0.185f);
            }

            // Dense 0.120m vertical pickets (0.018m square bars between bottom & upper-middle rails)
            int picketCount = Mathf.FloorToInt(totalLen / 0.120f);
            for (int k = 1; k < picketCount; k++)
            {
                float s = k * 0.120f;
                if (s > totalLen - 0.06f || NearPlinth(s, 0.205f)) continue;
                bool nearPost = false;
                for (int p = 0; p < postStations.Count; p++)
                    if (Mathf.Abs(s - postStations[p]) < 0.045f) { nearPost = true; break; }
                if (nearPost) continue;
                railBarGen.AddBox(from + dir * s + Vector3.up * 0.290f, new Vector3(0.018f, 0.400f, 0.018f), yaw);
            }
        }

        static void BuildCentralFootbridge(
            MeshGen canalWallGen, MeshGen canalCopeGen,
            MeshGen upperWallGen, MeshGen upperCopeGen,
            MeshGen railPostGen, MeshGen railBarGen,
            MeshGen lanternFrameGen, MeshGen lanternGlowGen,
            MeshGen deckGen, in LampTemplates lamps, List<Vector3> lightPositions)
        {
            const float xStart = -0.36f, xEnd = 13.32f;
            const float zMin = 0.96f, zMax = 4.00f;
            const float archRise = 0.24f;
            const int segs = 10;

            float DeckY(float x)
            {
                float t = Mathf.Clamp01((x - xStart) / (xEnd - xStart));
                return QuayY + 0.005f + archRise * 4f * t * (1f - t);
            }

            // Walkable arched deck + underside masonry soffit & side arch fascia beams
            for (int i = 0; i < segs; i++)
            {
                float x0 = Mathf.Lerp(xStart, xEnd, i / (float)segs);
                float x1 = Mathf.Lerp(xStart, xEnd, (i + 1) / (float)segs);
                float y0 = DeckY(x0);
                float y1 = DeckY(x1);

                Vector3 slopeDir = new Vector3(x1 - x0, y1 - y0, 0f).normalized;
                Vector3 upN = Vector3.Cross(Vector3.forward, slopeDir).normalized;
                if (upN.y < 0f) upN = -upN;

                deckGen.AddQuad(
                    new Vector3(x0, y0, zMin),
                    new Vector3(x0, y0, zMax),
                    new Vector3(x1, y1, zMax),
                    new Vector3(x1, y1, zMin),
                    upN);

                upperWallGen.AddQuad(
                    new Vector3(x0, y0 - 0.28f, zMax - 0.02f),
                    new Vector3(x0, y0 - 0.28f, zMin + 0.02f),
                    new Vector3(x1, y1 - 0.28f, zMin + 0.02f),
                    new Vector3(x1, y1 - 0.28f, zMax - 0.02f),
                    -upN);

                upperWallGen.AddSlopedWingBlock(new Vector2(x0, zMin - 0.02f), new Vector2(x1, zMin - 0.02f),
                    yBot: Mathf.Min(y0, y1) - 0.34f, yTop0: y0 - 0.01f, yTop1: y1 - 0.01f, width: 0.24f, upperCopeGen);
                upperWallGen.AddSlopedWingBlock(new Vector2(x0, zMax + 0.02f), new Vector2(x1, zMax + 0.02f),
                    yBot: Mathf.Min(y0, y1) - 0.34f, yTop0: y0 - 0.01f, yTop1: y1 - 0.01f, width: 0.24f, upperCopeGen);
            }

            // Two river cutwater piers supporting the triple-arch span
            foreach (float px in new[] { 4.20f, 8.76f })
            {
                canalWallGen.AddBox(new Vector3(px, 0.46f, (zMin + zMax) * 0.5f), new Vector3(0.68f, 1.82f, (zMax - zMin) + 0.36f));
                canalCopeGen.AddBox(new Vector3(px, 1.38f, (zMin + zMax) * 0.5f), new Vector3(0.76f, 0.08f, (zMax - zMin) + 0.44f));
                canalWallGen.AddBox(new Vector3(px, 0.42f, zMin - 0.22f), new Vector3(0.46f, 1.74f, 0.46f), yawDeg: 45f);
                canalWallGen.AddBox(new Vector3(px, 0.42f, zMax + 0.22f), new Vector3(0.46f, 1.74f, 0.46f), yawDeg: 45f);
            }

            // Authentic jp_river_rail fences following DeckY(x), with entrance plinth streetlamps & pier plinths
            float[] spanXs = { -0.08f, 4.20f, 8.76f, 13.04f };
            foreach (float rz in new[] { zMin - 0.04f, zMax + 0.04f })
            {
                for (int s = 0; s < spanXs.Length - 1; s++)
                {
                    float sx0 = spanXs[s], sx1 = spanXs[s + 1];
                    const int arcSub = 2;
                    for (int k = 0; k < arcSub; k++)
                    {
                        float xA = Mathf.Lerp(sx0, sx1, k / (float)arcSub);
                        float xB = Mathf.Lerp(sx0, sx1, (k + 1) / (float)arcSub);
                        float segLen = Mathf.Sqrt((xB - xA) * (xB - xA) + Mathf.Pow(DeckY(xB) - DeckY(xA), 2f));
                        float[] lampS = null;
                        float[] plinthS = null;
                        if (s == 0 && k == 0) lampS = new[] { 0.00f };
                        else if (s == 2 && k == arcSub - 1) lampS = new[] { segLen };
                        else if (k == 0) plinthS = new[] { 0.00f };

                        AddNorthCanalFenceRun(railPostGen, railBarGen, lanternFrameGen, lanternGlowGen,
                            new Vector3(xA, DeckY(xA), rz), new Vector3(xB, DeckY(xB), rz),
                            lampS, in lamps, lightPositions, plinthS);
                    }
                }
            }
        }

        static void BuildQuayBench(MeshGen stoneGen, MeshGen woodGen, Vector3 pos, float yawDeg, float length = 1.88f)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => pos + rot * new Vector3(lx, ly, lz);
            float legX = length * 0.5f - 0.22f;

            stoneGen.AddBox(At(-legX, 0.21f, 0f), new Vector3(0.16f, 0.42f, 0.52f), yawDeg);
            stoneGen.AddBox(At( legX, 0.21f, 0f), new Vector3(0.16f, 0.42f, 0.52f), yawDeg);
            stoneGen.AddBox(At(-legX - 0.02f, 0.60f, -0.22f), new Vector3(0.08f, 0.40f, 0.08f), yawDeg);
            stoneGen.AddBox(At( legX + 0.02f, 0.60f, -0.22f), new Vector3(0.08f, 0.40f, 0.08f), yawDeg);

            woodGen.AddBox(At(0f, 0.44f,  0.12f), new Vector3(length, 0.06f, 0.22f), yawDeg);
            woodGen.AddBox(At(0f, 0.44f, -0.10f), new Vector3(length, 0.06f, 0.20f), yawDeg);
            woodGen.AddBox(At(0f, 0.68f, -0.20f), new Vector3(length, 0.14f, 0.06f), yawDeg);
            woodGen.AddBox(At(0f, 0.84f, -0.20f), new Vector3(length, 0.14f, 0.06f), yawDeg);
        }

        static void BuildQuayPlanter(
            MeshGen wallGen, MeshGen rimGen, MeshGen soilGen,
            MeshGen bushGen, MeshGen fernGen, MeshGen blossomGen, MeshGen wildflowerGen,
            Vector3 center, float sz, bool hasTree, int seed, in BotanicalTemplates flora)
        {
            const float sx = 0.80f, wallH = 0.26f, rimH = 0.05f, t = 0.10f;
            float hx = sx * 0.5f, hz = sz * 0.5f;

            // Dressed stone planter walls (lit_078), overhanging beveled rim (lit_079), and dark soil bed (lit_117)
            wallGen.AddBox(center + new Vector3(0f, wallH * 0.5f, hz - t * 0.5f), new Vector3(sx, wallH, t));
            wallGen.AddBox(center + new Vector3(0f, wallH * 0.5f, -hz + t * 0.5f), new Vector3(sx, wallH, t));
            wallGen.AddBox(center + new Vector3(-hx + t * 0.5f, wallH * 0.5f, 0f), new Vector3(t, wallH, sz - t * 2f));
            wallGen.AddBox(center + new Vector3( hx - t * 0.5f, wallH * 0.5f, 0f), new Vector3(t, wallH, sz - t * 2f));

            const float rimT = 0.13f, rimSz = 0.06f;
            rimGen.AddBox(center + new Vector3(0f, wallH + rimH * 0.5f, hz + rimSz * 0.5f - rimT * 0.5f), new Vector3(sx + rimSz, rimH, rimT));
            rimGen.AddBox(center + new Vector3(0f, wallH + rimH * 0.5f, -hz - rimSz * 0.5f + rimT * 0.5f), new Vector3(sx + rimSz, rimH, rimT));
            rimGen.AddBox(center + new Vector3(-hx - rimSz * 0.5f + rimT * 0.5f, wallH + rimH * 0.5f, 0f), new Vector3(rimT, rimH, sz + rimSz - rimT * 2f));
            rimGen.AddBox(center + new Vector3( hx + rimSz * 0.5f - rimT * 0.5f, wallH + rimH * 0.5f, 0f), new Vector3(rimT, rimH, sz + rimSz - rimT * 2f));

            float soilY = center.y + 0.24f;
            soilGen.AddBox(new Vector3(center.x, soilY - 0.02f, center.z), new Vector3(sx - t * 2f, 0.04f, sz - t * 2f));

            // Real textured botanical tufts inside the soil bed
            float baseAngle = (seed * 53f) % 360f;
            float endOff = Mathf.Max(0.26f, hz - 0.36f);
            float[] zSlots = hasTree ? new[] { -endOff, endOff } : new[] { -endOff, 0f, endOff };

            for (int i = 0; i < zSlots.Length; i++)
            {
                float yaw = baseAngle + i * 112f;
                float xOff = ((i + seed) % 2 == 0 ? 0.04f : -0.04f);
                Vector3 p = new Vector3(center.x + xOff, soilY - 0.02f, center.z + zSlots[i]);
                flora.BushPeony.Stamp(bushGen, p, yaw, new Vector3(0.46f, 0.90f, 0.46f));
                flora.FernRosette.Stamp(fernGen, p + Vector3.up * 0.02f, yaw + 38f, new Vector3(0.36f, 0.62f, 0.36f));

                var bl = ((i + seed) % 2 == 0) ? flora.PinkBlossomA : flora.PinkBlossomB;
                bl.Stamp(blossomGen, p + new Vector3(-0.04f, 0.14f, 0.02f), yaw + 15f, new Vector3(0.48f, 1.35f, 0.48f), tiltDegX: 8f);
                bl.Stamp(blossomGen, p + new Vector3(0.05f, 0.18f, -0.03f), yaw - 68f, new Vector3(0.44f, 1.30f, 0.44f), tiltDegX: -7f);
            }

            if (!hasTree)
            {
                flora.Wildflowers.Stamp(wildflowerGen, new Vector3(center.x - 0.03f, soilY + 0.08f, center.z - 0.12f), baseAngle + 24f, new Vector3(0.85f, 1.35f, 0.85f), tiltDegX: 6f);
                flora.Wildflowers.Stamp(wildflowerGen, new Vector3(center.x + 0.04f, soilY + 0.10f, center.z + 0.14f), baseAngle + 148f, new Vector3(0.80f, 1.30f, 0.80f), tiltDegX: -6f);
            }
            else
            {
                flora.Wildflowers.Stamp(wildflowerGen, new Vector3(center.x + 0.05f, soilY + 0.07f, center.z + endOff * 0.55f), baseAngle + 70f, new Vector3(0.75f, 1.25f, 0.75f));
                flora.Wildflowers.Stamp(wildflowerGen, new Vector3(center.x - 0.05f, soilY + 0.07f, center.z - endOff * 0.55f), baseAngle + 210f, new Vector3(0.75f, 1.25f, 0.75f));
            }
        }

        static void BuildWaterDepthGauge(MeshGen whiteGen, MeshGen redGen, Vector3 basePos, float dirX)
        {
            const float boardH = 1.06f;
            whiteGen.AddBox(basePos + new Vector3(dirX * 0.015f, boardH * 0.5f, 0f), new Vector3(0.03f, boardH, 0.22f));
            for (int i = 0; i < 6; i++)
            {
                float ty = 0.10f + i * 0.17f;
                redGen.AddBox(basePos + new Vector3(dirX * 0.025f, ty, -0.04f), new Vector3(0.025f, 0.06f, 0.11f));
            }
        }
    }
}
