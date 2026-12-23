using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.Tools
{
    public static partial class FuyukiTohnoMansionBuilder
    {
        static readonly string[] BroadleafOakPrefabs =
        {
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_370_00.prefab",
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_370_02.prefab",
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_370_03.prefab",
        };

        static readonly string[] WoodlandTreePrefabs =
        {
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_371_01.prefab",
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_371_04.prefab",
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_371_05.prefab",
        };

        static readonly string[] CypressTreePrefabs =
        {
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_372_06.prefab",
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_372_07.prefab",
            FuyukiPaths.TreesDir + "/FuyukiTree_tex_372_08.prefab",
        };

        static readonly Color[] BroadleafForestTints =
        {
            new Color(0.22f, 0.39f, 0.18f, 1f),
            new Color(0.26f, 0.44f, 0.20f, 1f),
            new Color(0.19f, 0.35f, 0.17f, 1f),
            new Color(0.29f, 0.45f, 0.19f, 1f),
            new Color(0.24f, 0.40f, 0.17f, 1f),
        };

        static readonly Color[] CypressForestTints =
        {
            new Color(0.14f, 0.28f, 0.16f, 1f),
            new Color(0.17f, 0.33f, 0.17f, 1f),
            new Color(0.16f, 0.30f, 0.19f, 1f),
            new Color(0.20f, 0.35f, 0.18f, 1f),
        };

        sealed class TreePrefabTemplate
        {
            public Mesh Mesh;
            public Material[] Materials;
        }

        // =========================================================================
        // EXTERIOR ESTATE GROUNDS, CLOSED PERIMETER FENCE, GRAND GATES,
        // SOUTH APPROACH AVENUE, NORTH FOREST TRAIL, ZEN GARDEN & BAKED 3D FOREST
        // =========================================================================

        static void BuildExteriorEstateGrounds(MansionMeshes m, float cx, float cz, float y0)
        {
            const float FenceX = 71.0f;
            const float FenceN = 53.5f;
            const float FenceS = -53.5f;
            const float SouthGateHalfW = 7.10f;
            const float NorthGateHalfW = 3.10f;

            // 1. Wide woodland forest floor base (304 × 256 m, top at y0 - 0.14 m) — eliminates pure-green void completely!
            m.ForestFloor.AddBox(new Vector3(cx, y0 - 0.58f, cz - 8f), new Vector3(304f, 0.88f, 256f));

            // 2. Manicured inner estate lawn strictly inside the perimeter fence (top at y0 - 0.11 m, 3 cm above ForestFloor).
            m.GardenLawn.AddBox(new Vector3(cx, y0 - 0.54f, cz), new Vector3(FenceX * 2f, 0.86f, FenceN - FenceS));

            // 3. Stone foundation plinth grounding the 115.2 × 79.4 m mansion footprint cleanly onto the estate lawn.
            m.Marble.AddBox(new Vector3(cx, y0 - 0.34f, cz), new Vector3(116.4f, 0.52f, 80.6f));
            for (int side = -1; side <= 1; side += 2)
                m.SlateRoof.AddBox(new Vector3(cx + side * 57.62f, y0 + 3.84f, cz - 14.50f), new Vector3(0.28f, 0.14f, 47.00f));

            // 4. Subtle sculpted woodland earth mounds tucked outside the perimeter fence for organic hillside feel.
            AddForestEmbankmentMounds(m, cx, cz, y0);

            // 5. Grand South Approach Avenue running continuously from Forecourt Gate (-39.36 m) through Outer Gate (-53.5 m) into deep south forest (-128 m)!
            BuildSouthApproachAvenue(m, cx, cz, y0, FenceS, SouthGateHalfW);

            // 6. North Rose Garden Forest Trail running from North Garden Gate (+39.36 m) through North Estate Gate (+53.5 m) into northern woods (+98 m)!
            BuildNorthGardenForestTrail(m, cx, cz, y0, FenceN);

            // 7. Closed 4-sided Baroque Marble & Wrought-Iron Estate Perimeter Fence + Grand South & North Estate Gates!
            BuildClosedEstatePerimeterAndGates(m, cx, cz, y0, FenceX, FenceN, FenceS, SouthGateHalfW, NorthGateHalfW);

            // 8. Tranquil Japanese Bamboo & Zen Stone Pocket outside Kohaku's SE Tatami Windows (+58..+67.4, -38..-18).
            BuildKohakuZenGarden(m, cx, cz, y0);
        }

        static void AddForestEmbankmentMounds(MansionMeshes m, float cx, float cz, float y0)
        {
            // Gentle mossy woodland swells beneath the outer forest groves (never overlapping avenues or fences).
            (float lx, float lz, float r, float h)[] mounds =
            {
                (-96f,  28f, 16f, 0.58f), (-102f, -22f, 18f, 0.65f), (-92f, -76f, 17f, 0.60f), (-50f, -84f, 16f, 0.54f),
                ( 96f,  28f, 16f, 0.58f), ( 102f, -22f, 18f, 0.65f), ( 92f, -76f, 17f, 0.60f), ( 50f, -84f, 16f, 0.54f),
                (-68f,  78f, 17f, 0.62f), ( -24f,  80f, 15f, 0.52f), ( 24f,  80f, 15f, 0.52f), ( 68f,  78f, 17f, 0.62f),
            };
            for (int i = 0; i < mounds.Length; i++)
            {
                var md = mounds[i];
                m.ForestFloor.AddTaperedCylinder(
                    new Vector3(cx + md.lx, y0 - 0.18f, cz + md.lz),
                    md.r, md.r * 0.42f, md.h, 12);
            }
        }

        static void BuildSouthApproachAvenue(MansionMeshes m, float cx, float cz, float y0, float fenceS, float southGateHalfW)
        {
            const float AveNorthZ = -39.36f;
            const float AveSouthZ = -128.0f;
            float aveLen = AveNorthZ - AveSouthZ;
            float aveMidZ = (AveNorthZ + AveSouthZ) * 0.5f;

            // Main pale limestone flagstone approach driveway (top at y0 - 0.02 m, flush below Forecourt gate sill!).
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.06f, cz + aveMidZ), new Vector3(8.40f, 0.08f, aveLen));
            // Subtle slate axial paver cross-bands & marble inner road runner curbs leading the eye straight to the entrance!
            for (float z = -43.0f; z >= AveSouthZ + 2f; z -= 6.0f)
                m.SlateRoof.AddBox(new Vector3(cx, y0 - 0.017f, cz + z), new Vector3(8.34f, 0.012f, 0.16f));

            // Inside estate (lz ∈ [-53.5, -39.5]): slightly elevated formal gravel border & sculpted marble walls + flowering hedges.
            float innerLen = AveNorthZ - fenceS;
            float innerMidZ = (AveNorthZ + fenceS) * 0.5f;
            float outerLen = fenceS - AveSouthZ;
            float outerMidZ = (fenceS + AveSouthZ) * 0.5f;

            for (int side = -1; side <= 1; side += 2)
            {
                // Inner marble curb lining the limestone carriageway all the way down the avenue.
                m.Marble.AddBox(new Vector3(cx + side * 4.34f, y0 - 0.02f, cz + aveMidZ), new Vector3(0.28f, 0.10f, aveLen));
                // Dark carriage gravel shoulders on both sides of the flagstone road.
                m.Gravel.AddBox(new Vector3(cx + side * 5.62f, y0 - 0.08f, cz + aveMidZ), new Vector3(2.30f, 0.08f, aveLen));

                // Formal low ashlar marble border walls inside the estate grounds (between Forecourt gate & Outer Estate gate).
                m.Marble.AddBox(new Vector3(cx + side * 6.96f, y0 + 0.24f, cz + innerMidZ), new Vector3(0.52f, 0.72f, innerLen));
                m.Marble.AddBox(new Vector3(cx + side * 6.96f, y0 + 0.62f, cz + innerMidZ), new Vector3(0.64f, 0.10f, innerLen + 0.08f));

                // Lower weathered curbstones edging the gravel driveway outside the outer gate into the forest.
                m.Marble.AddBox(new Vector3(cx + side * 6.92f, y0 + 0.03f, cz + outerMidZ), new Vector3(0.36f, 0.30f, outerLen));
                m.Marble.AddBox(new Vector3(cx + side * 6.92f, y0 + 0.20f, cz + outerMidZ), new Vector3(0.44f, 0.06f, outerLen));

                // Lush continuous flowering rose hedge border along the inner approach court (base hedge + overlapping rounded blooms).
                m.Marble.AddBox(new Vector3(cx + side * 8.95f, y0 + 0.06f, cz + innerMidZ), new Vector3(3.20f, 0.34f, innerLen - 1.4f));
                m.RoseBush.AddBox(new Vector3(cx + side * 8.95f, y0 + 0.44f, cz + innerMidZ), new Vector3(2.40f, 0.56f, innerLen - 2.2f));
                for (float hz = -41.2f; hz >= -51.6f; hz -= 1.65f)
                {
                    float jx = (FuyukiDistrictUtils.Hash01((int)(hz * -13f) + side * 7) - 0.5f) * 0.45f;
                    float r = 0.72f + FuyukiDistrictUtils.Hash01((int)(hz * -29f) + side * 19) * 0.24f;
                    AddGlobe(m.RoseBush, new Vector3(cx + side * (8.95f + jx), y0 + 0.66f, cz + hz), r);
                }

                // Classical wrought-iron estate avenue streetlamps guiding the entire approach from the deep woods up to the gate!
                float[] lampZs = { -46.4f, -62.5f, -76.5f, -90.5f, -104.5f, -118.5f };
                for (int i = 0; i < lampZs.Length; i++)
                    AddAvenueStreetLamp(m, new Vector3(cx + side * (southGateHalfW + 0.25f), y0 - 0.04f, cz + lampZs[i]));
            }
        }

        static void BuildNorthGardenForestTrail(MansionMeshes m, float cx, float cz, float y0, float fenceN)
        {
            // Neat flagstone & gravel path from the North Rose Garden Gate (+39.36 m) to the North Perimeter Fence Gate (+53.5 m).
            float innerMidZ = (39.36f + fenceN) * 0.5f;
            float innerLen = fenceN - 39.36f;
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.06f, cz + innerMidZ), new Vector3(3.40f, 0.08f, innerLen + 0.30f));
            for (int side = -1; side <= 1; side += 2)
            {
                m.Marble.AddBox(new Vector3(cx + side * 1.82f, y0 - 0.02f, cz + innerMidZ), new Vector3(0.24f, 0.09f, innerLen));
                m.Gravel.AddBox(new Vector3(cx + side * 2.42f, y0 - 0.08f, cz + innerMidZ), new Vector3(0.96f, 0.07f, innerLen));
            }
            AddAvenueStreetLamp(m, new Vector3(cx - 3.30f, y0 - 0.06f, cz + 46.5f));
            AddAvenueStreetLamp(m, new Vector3(cx + 3.30f, y0 - 0.06f, cz + 46.5f));

            // Natural gravel & stone-slab woodland trail meandering gently north past the estate gate into the northern forest (+54..+98 m).
            for (int step = 0; step < 19; step++)
            {
                float z = fenceN + 1.4f + step * 2.25f;
                float curveX = Mathf.Sin(step * 0.26f) * 1.65f;
                float yaw = Mathf.Cos(step * 0.26f) * 14f;
                m.Gravel.AddBox(new Vector3(cx + curveX, y0 - 0.11f, cz + z), new Vector3(2.85f, 0.06f, 2.55f), yawDeg: yaw);
                float stoneOff = (step % 2 == 0 ? -0.32f : 0.32f);
                m.GardenStone.AddBox(new Vector3(cx + curveX + stoneOff, y0 - 0.06f, cz + z), new Vector3(1.18f, 0.07f, 0.86f), yawDeg: yaw + (step % 2 == 0 ? 5f : -6f));
            }
        }

        static void BuildClosedEstatePerimeterAndGates(
            MansionMeshes m, float cx, float cz, float y0,
            float fenceX, float fenceN, float fenceS,
            float southGateHalfW, float northGateHalfW)
        {
            float baseY = y0 - 0.11f;

            // West & East perimeter fences (10 bays each, cleanly meeting all 4 corner piers).
            AddWroughtIronFenceRun(m, new Vector3(cx - fenceX, baseY, cz + fenceS), new Vector3(cx - fenceX, baseY, cz + fenceN), 10, includeStartPier: true, includeEndPier: true);
            AddWroughtIronFenceRun(m, new Vector3(cx + fenceX, baseY, cz + fenceS), new Vector3(cx + fenceX, baseY, cz + fenceN), 10, includeStartPier: true, includeEndPier: true);

            // North perimeter fence split cleanly around the central North Garden Forest Gate (±northGateHalfW).
            AddWroughtIronFenceRun(m, new Vector3(cx - fenceX, baseY, cz + fenceN), new Vector3(cx - northGateHalfW, baseY, cz + fenceN), 6, includeStartPier: false, includeEndPier: false);
            AddWroughtIronFenceRun(m, new Vector3(cx + northGateHalfW, baseY, cz + fenceN), new Vector3(cx + fenceX, baseY, cz + fenceN), 6, includeStartPier: false, includeEndPier: false);
            BuildNorthPerimeterGate(m, cx, cz + fenceN, baseY, northGateHalfW);

            // NEW South perimeter fence closing the entire South side into the Grand Tohno Estate Entrance Gate (±southGateHalfW)!
            AddWroughtIronFenceRun(m, new Vector3(cx - fenceX, baseY, cz + fenceS), new Vector3(cx - southGateHalfW, baseY, cz + fenceS), 6, includeStartPier: false, includeEndPier: false);
            AddWroughtIronFenceRun(m, new Vector3(cx + southGateHalfW, baseY, cz + fenceS), new Vector3(cx + fenceX, baseY, cz + fenceS), 6, includeStartPier: false, includeEndPier: false);
            BuildGrandSouthEstateGate(m, cx, cz + fenceS, baseY, southGateHalfW);
        }

        static void AddWroughtIronFenceRun(MansionMeshes m, Vector3 a, Vector3 b, int bays, bool includeStartPier, bool includeEndPier)
        {
            Vector3 delta = b - a;
            float totalLen = delta.magnitude;
            if (totalLen < 0.2f || bays < 1) return;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 mid = (a + b) * 0.5f;

            // Continuous marble plinth wall & coping + upper/lower wrought-iron rails.
            m.Marble.AddBox(mid + Vector3.up * 0.28f, new Vector3(0.46f, 0.56f, totalLen), yawDeg: yaw);
            m.Marble.AddBox(mid + Vector3.up * 0.58f, new Vector3(0.56f, 0.08f, totalLen + 0.04f), yawDeg: yaw);
            m.WroughtIron.AddBox(mid + Vector3.up * 0.80f, new Vector3(0.08f, 0.07f, totalLen), yawDeg: yaw);
            m.WroughtIron.AddBox(mid + Vector3.up * 1.98f, new Vector3(0.08f, 0.07f, totalLen), yawDeg: yaw);

            // Vertical wrought-iron pickets along every bay (clean aristocratic silhouette, light tri budget).
            int pickets = Mathf.Max(2, Mathf.RoundToInt(totalLen / 0.62f));
            for (int i = 1; i < pickets; i++)
            {
                float t = i / (float)pickets;
                float bayPhase = (t * bays) % 1f;
                if (bayPhase < 0.045f || bayPhase > 0.955f) continue; // skip inside stone piers
                Vector3 p = Vector3.Lerp(a, b, t);
                m.WroughtIron.AddBox(p + Vector3.up * 1.38f, new Vector3(0.055f, 1.56f, 0.055f), yawDeg: yaw);
                if (i % 2 == 0)
                    m.Brass.AddBox(p + Vector3.up * 2.18f, new Vector3(0.065f, 0.11f, 0.065f), yawDeg: yaw);
            }

            // Sculpted stone masonry piers at every bay division.
            for (int pIdx = 0; pIdx <= bays; pIdx++)
            {
                if (pIdx == 0 && !includeStartPier) continue;
                if (pIdx == bays && !includeEndPier) continue;
                Vector3 pp = Vector3.Lerp(a, b, pIdx / (float)bays);
                m.Marble.AddBox(pp + Vector3.up * 1.16f, new Vector3(0.76f, 2.32f, 0.76f), yawDeg: yaw);
                m.Marble.AddBox(pp + Vector3.up * 2.38f, new Vector3(0.90f, 0.14f, 0.90f), yawDeg: yaw);
                m.Brass.AddBox(pp + Vector3.up * 2.50f, new Vector3(0.24f, 0.12f, 0.24f), yawDeg: yaw);
            }
        }

        static void BuildGrandSouthEstateGate(MansionMeshes m, float cx, float gateZ, float baseY, float halfW)
        {
            // Monumental twin classical Tohno Estate gatehouse piers flanking the South Approach Avenue!
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(cx + side * halfW, baseY, gateZ);
                m.Marble.AddBox(p + Vector3.up * 0.22f, new Vector3(1.68f, 0.44f, 1.68f));
                m.Marble.AddBox(p + Vector3.up * 1.72f, new Vector3(1.34f, 2.70f, 1.34f));
                m.Brass.AddBox(p + Vector3.up * 2.74f, new Vector3(1.42f, 0.08f, 1.42f));
                m.Marble.AddBox(p + Vector3.up * 3.16f, new Vector3(1.58f, 0.22f, 1.58f));
                m.Marble.AddBox(p + Vector3.up * 3.36f, new Vector3(1.18f, 0.18f, 1.18f));
                // Ornate brass-and-iron estate gate lantern atop each main pier!
                m.WroughtIron.AddTaperedCylinder(p + Vector3.up * 3.45f, 0.24f, 0.10f, 0.26f, 8);
                AddGlobe(m.BulbGlow, p + Vector3.up * 3.92f, 0.28f);
                m.WroughtIron.AddTaperedCylinder(p + Vector3.up * 4.18f, 0.30f, 0.04f, 0.24f, 8);

                // Grand openwork wrought-iron gate leaf swung gracefully wide open parallel to the inner marble avenue wall!
                float leafLen = 4.65f;
                float swingYaw = side < 0 ? 4f : -4f; // nestled neatly along the inner gravel shoulder, zero road/curb clipping
                Vector3 hinge = new Vector3(cx + side * (halfW - 0.74f), baseY, gateZ + 0.40f);
                Vector3 leafDir = Quaternion.Euler(0f, swingYaw, 0f) * Vector3.forward;
                Vector3 leafMid = hinge + leafDir * (leafLen * 0.5f);
                float leafBoxYaw = Mathf.Atan2(leafDir.x, leafDir.z) * Mathf.Rad2Deg;

                m.WroughtIron.AddBox(leafMid + Vector3.up * 0.48f, new Vector3(0.09f, 0.10f, leafLen), yawDeg: leafBoxYaw);
                m.WroughtIron.AddBox(leafMid + Vector3.up * 1.48f, new Vector3(0.08f, 0.08f, leafLen), yawDeg: leafBoxYaw);
                m.WroughtIron.AddBox(leafMid + Vector3.up * 2.46f, new Vector3(0.09f, 0.10f, leafLen), yawDeg: leafBoxYaw);
                m.WroughtIron.AddBox(hinge + Vector3.up * 1.46f, new Vector3(0.11f, 2.58f, 0.11f), yawDeg: leafBoxYaw);
                m.WroughtIron.AddBox(hinge + leafDir * leafLen + Vector3.up * 1.54f, new Vector3(0.11f, 2.74f, 0.11f), yawDeg: leafBoxYaw);
                for (int b = 1; b <= 9; b++)
                {
                    float u = b / 10f;
                    float barH = Mathf.Lerp(2.32f, 2.66f, u);
                    Vector3 bp = hinge + leafDir * (leafLen * u);
                    m.WroughtIron.AddBox(bp + Vector3.up * (0.28f + barH * 0.5f), new Vector3(0.05f, barH, 0.05f), yawDeg: leafBoxYaw);
                    m.Brass.AddBox(bp + Vector3.up * (0.34f + barH), new Vector3(0.07f, 0.14f, 0.07f), yawDeg: leafBoxYaw);
                }
            }

            // Graceful overhead wrought-iron Baroque archway uniting both grand estate piers (crowned by golden Tohno crest!).
            const int ArchSegs = 12;
            float span = halfW - 0.60f;
            float archSpringY = baseY + 3.16f;
            float archRise = 1.65f;
            for (int i = 0; i < ArchSegs; i++)
            {
                float a0 = i * Mathf.PI / ArchSegs;
                float a1 = (i + 1) * Mathf.PI / ArchSegs;
                Vector3 p0 = new Vector3(cx - Mathf.Cos(a0) * span, archSpringY + Mathf.Sin(a0) * archRise, gateZ);
                Vector3 p1 = new Vector3(cx - Mathf.Cos(a1) * span, archSpringY + Mathf.Sin(a1) * archRise, gateZ);
                Vector3 p0Low = new Vector3(p0.x, p0.y - 0.34f, gateZ);
                Vector3 p1Low = new Vector3(p1.x, p1.y - 0.34f, gateZ);
                m.WroughtIron.AddRod(p0, p1, 0.075f, 6);
                m.WroughtIron.AddRod(p0Low, p1Low, 0.055f, 6);
                if (i > 0)
                    m.WroughtIron.AddRod(p0Low, p0, 0.042f, 6);
            }
            // Golden diamond crest medallion crowning the wrought-iron archway apex.
            Vector3 apex = new Vector3(cx, archSpringY + archRise + 0.14f, gateZ);
            m.Brass.AddBox(apex, new Vector3(0.76f, 0.76f, 0.14f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: 45f);
            m.WroughtIron.AddBox(apex, new Vector3(0.46f, 0.46f, 0.16f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: 45f);
            AddGlobe(m.Brass, apex + Vector3.up * 0.62f, 0.12f);
        }

        static void BuildNorthPerimeterGate(MansionMeshes m, float cx, float gateZ, float baseY, float halfW)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(cx + side * halfW, baseY, gateZ);
                m.Marble.AddBox(p + Vector3.up * 1.32f, new Vector3(0.96f, 2.64f, 0.96f));
                m.Marble.AddBox(p + Vector3.up * 2.72f, new Vector3(1.12f, 0.16f, 1.12f));
                AddGlobe(m.BulbGlow, p + Vector3.up * 3.02f, 0.20f);
            }
            // Openwork wrought-iron garden gate across the northern trail opening (see-through bars, cohesive with perimeter!).
            AddWroughtIronGateSpan(m, new Vector3(cx, baseY, gateZ), (halfW - 0.50f) * 2f, edgeH: 1.72f, centerH: 2.18f, barsPerLeaf: 6);
        }

        static void AddWroughtIronGateSpan(MansionMeshes m, Vector3 centerBase, float totalWidth, float edgeH, float centerH, int barsPerLeaf)
        {
            float halfW = totalWidth * 0.5f;
            // Lower, mid & arched upper rails + vertical bars with brass finial tips.
            m.WroughtIron.AddBox(centerBase + Vector3.up * 0.24f, new Vector3(totalWidth, 0.07f, 0.07f));
            m.WroughtIron.AddBox(centerBase + Vector3.up * (edgeH * 0.54f), new Vector3(totalWidth, 0.06f, 0.06f));

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pEdge = centerBase + new Vector3(side * halfW, edgeH, 0f);
                Vector3 pMid = centerBase + new Vector3(side * 0.08f, centerH, 0f);
                m.WroughtIron.AddRod(pEdge, pMid, 0.055f, 6);
                m.WroughtIron.AddBox(centerBase + new Vector3(side * 0.08f, centerH * 0.5f, 0f), new Vector3(0.08f, centerH, 0.08f));

                for (int i = 1; i <= barsPerLeaf; i++)
                {
                    float u = i / (float)(barsPerLeaf + 1);
                    float x = side * Mathf.Lerp(halfW, 0.08f, u);
                    float h = Mathf.Lerp(edgeH, centerH, u);
                    m.WroughtIron.AddBox(centerBase + new Vector3(x, h * 0.5f + 0.06f, 0f), new Vector3(0.048f, h - 0.08f, 0.048f));
                    m.Brass.AddBox(centerBase + new Vector3(x, h + 0.06f, 0f), new Vector3(0.065f, 0.12f, 0.065f));
                }
            }
            // Central brass Tohno crest diamond where the two gate leaves meet.
            m.Brass.AddBox(centerBase + Vector3.up * (centerH * 0.54f), new Vector3(0.42f, 0.42f, 0.09f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: 45f);
        }

        static void AddAvenueStreetLamp(MansionMeshes m, Vector3 basePos)
        {
            m.Marble.AddBox(basePos + Vector3.up * 0.16f, new Vector3(0.56f, 0.32f, 0.56f));
            m.WroughtIron.AddTaperedCylinder(basePos + Vector3.up * 0.32f, 0.16f, 0.065f, 3.35f, 8);
            m.Brass.AddVerticalCylinder(basePos + Vector3.up * 1.10f, 0.135f, 0.08f, 8);
            AddGlobe(m.BulbGlow, basePos + Vector3.up * 3.84f, 0.21f);
            m.WroughtIron.AddTaperedCylinder(basePos + Vector3.up * 4.04f, 0.22f, 0.03f, 0.16f, 8);
            for (int a = -1; a <= 1; a += 2)
            {
                Vector3 armTip = basePos + new Vector3(0f, 3.44f, a * 0.42f);
                m.Brass.AddRod(basePos + Vector3.up * 3.16f, armTip, 0.022f, 6);
                AddGlobe(m.BulbGlow, armTip + Vector3.up * 0.14f, 0.14f);
            }
        }

        static void BuildKohakuZenGarden(MansionMeshes m, float cx, float cz, float y0)
        {
            // Tranquil Japanese Bamboo & Zen Stone Pocket outside Kohaku's SE Tatami Windows (+58..+67.4, -38..-18).
            m.Gravel.AddBox(new Vector3(cx + 62.60f, y0 - 0.08f, cz - 28.00f), new Vector3(9.60f, 0.10f, 19.80f));
            m.MahoganyDark.AddBox(new Vector3(cx + 67.45f, y0 + 0.18f, cz - 28.00f), new Vector3(0.22f, 0.62f, 20.00f));
            m.MahoganyDark.AddBox(new Vector3(cx + 62.60f, y0 + 0.06f, cz - 18.05f), new Vector3(9.80f, 0.34f, 0.26f));
            m.MahoganyDark.AddBox(new Vector3(cx + 62.60f, y0 + 0.06f, cz - 37.95f), new Vector3(9.80f, 0.34f, 0.26f));

            // Staggered rectangular Japanese stepping stones (tobi-ishi) & carved stone toro lantern.
            for (int st = 0; st < 7; st++)
            {
                float sx = cx + 59.55f + (st % 2) * 0.44f;
                float sz = cz - 20.80f - st * 2.40f;
                float sw = 0.88f + (st % 3) * 0.14f;
                float sd = 0.62f + ((st + 1) % 2) * 0.16f;
                m.GardenStone.AddBox(new Vector3(sx, y0 - 0.02f, sz), new Vector3(sw, 0.08f, sd), yawDeg: (st % 2 == 0 ? 7f : -9f));
            }

            Vector3 toro = new Vector3(cx + 61.95f, y0 - 0.06f, cz - 28.00f);
            m.Marble.AddBox(toro + Vector3.up * 0.22f, new Vector3(0.76f, 0.44f, 0.76f));
            m.Marble.AddVerticalCylinder(toro + Vector3.up * 0.44f, 0.18f, 0.90f, 8);
            m.Marble.AddBox(toro + Vector3.up * 1.40f, new Vector3(0.68f, 0.14f, 0.68f));
            m.ShojiPaper.AddBox(toro + Vector3.up * 1.66f, new Vector3(0.42f, 0.40f, 0.42f));
            m.Marble.AddTaperedCylinder(toro + Vector3.up * 1.88f, 0.62f, 0.12f, 0.36f, 6);

            // Sculpted Zen mossy rocks nestled in raked gravel.
            m.SlateRoof.AddTaperedCylinder(new Vector3(cx + 63.60f, y0 - 0.06f, cz - 26.20f), 0.78f, 0.46f, 0.56f, 7);
            m.SlateRoof.AddTaperedCylinder(new Vector3(cx + 64.45f, y0 - 0.06f, cz - 27.10f), 0.52f, 0.30f, 0.38f, 6);
            m.SlateRoof.AddTaperedCylinder(new Vector3(cx + 63.40f, y0 - 0.06f, cz - 30.20f), 0.68f, 0.36f, 0.44f, 7);

            // Slender natural Japanese bamboo clusters (layered feathery leaf sprays instead of spheres!).
            float[] bamZs = { -20.2f, -23.6f, -32.2f, -35.8f };
            for (int b = 0; b < bamZs.Length; b++)
            {
                Vector3 clump = new Vector3(cx + 64.8f + (b % 2) * 0.75f, y0 - 0.04f, cz + bamZs[b]);
                m.GardenLawn.AddTaperedCylinder(clump, 1.05f, 0.72f, 0.24f, 8); // soft mossy mound base
                for (int stalk = 0; stalk < 6; stalk++)
                {
                    float h0 = FuyukiDistrictUtils.Hash01(b * 31 + stalk * 17 + 3);
                    float h1 = FuyukiDistrictUtils.Hash01(b * 43 + stalk * 23 + 11);
                    float ang = stalk * Mathf.PI * 2f / 6f + b * 0.5f;
                    float rad = 0.22f + h0 * 0.52f;
                    Vector3 bot = new Vector3(clump.x + Mathf.Cos(ang) * rad, y0 - 0.04f, clump.z + Mathf.Sin(ang) * rad);
                    float bh = 2.85f + h1 * 1.95f;
                    Vector3 top = bot + new Vector3(Mathf.Cos(ang) * 0.22f, bh, Mathf.Sin(ang) * 0.22f);
                    m.Foliage.AddRod(bot, top, 0.048f, 6);
                    // Layered wispy bamboo leaf fronds along the upper third of each culm!
                    for (int tier = 0; tier < 3; tier++)
                    {
                        Vector3 node = Vector3.Lerp(bot, top, 0.62f + tier * 0.18f);
                        float leafYaw = (ang * Mathf.Rad2Deg) + tier * 115f;
                        m.Foliage.AddBox(node + new Vector3(Mathf.Cos(leafYaw * Mathf.Deg2Rad) * 0.26f, 0.04f, Mathf.Sin(leafYaw * Mathf.Deg2Rad) * 0.26f),
                            new Vector3(0.46f, 0.045f, 0.22f), yawDeg: leafYaw, tiltDegX: 16f);
                        m.Foliage.AddBox(node - new Vector3(Mathf.Cos(leafYaw * Mathf.Deg2Rad) * 0.22f, -0.06f, Mathf.Sin(leafYaw * Mathf.Deg2Rad) * 0.22f),
                            new Vector3(0.38f, 0.045f, 0.20f), yawDeg: leafYaw + 55f, tiltDegX: -18f);
                    }
                }
            }
        }

        // =========================================================================
        // DENSE REAL FUYUKI 3D FOREST SURROUND (BAKED INTO _BAKED_CHUNK MESHES)
        // =========================================================================

        static List<BakedTreeChunk> BuildMansionForestChunks(float cx, float cz, float y0, Material shadowProxyMat)
        {
            var oaks = LoadTreeTemplates(BroadleafOakPrefabs);
            var woods = LoadTreeTemplates(WoodlandTreePrefabs);
            var cypress = LoadTreeTemplates(CypressTreePrefabs);
            if (oaks.Count == 0 && woods.Count == 0 && cypress.Count == 0)
            {
                Debug.LogWarning("FuyukiTohnoMansionBuilder: no FuyukiTree_tex_* prefabs found; skipping 3D forest bake.");
                return new List<BakedTreeChunk>();
            }

            var specs = new List<TreeBakeSpec>(560);
            float groundY = y0 - 0.14f;
            float lawnY = y0 - 0.11f;

            void AddTree(List<TreePrefabTemplate> pool, Color[] palette, float lx, float lz, float baseY, float scale, int seed, bool castShadow)
            {
                if (pool == null || pool.Count == 0)
                    pool = oaks.Count > 0 ? oaks : (woods.Count > 0 ? woods : cypress);
                if (pool.Count == 0) return;
                int pIdx = Mathf.Abs(seed) % pool.Count;
                var tmpl = pool[pIdx];
                float yaw = FuyukiDistrictUtils.Hash01(seed * 71 + 19) * 360f;
                int cIdx = Mathf.FloorToInt(FuyukiDistrictUtils.Hash01(seed * 37 + 13) * palette.Length) % palette.Length;
                var pos = new Vector3(cx + lx, baseY, cz + lz);
                var xf = Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
                specs.Add(new TreeBakeSpec(tmpl.Mesh, tmpl.Materials, xf, pos, scale, palette[cIdx], castShadow));
            }

            // 1. Curated courtyard & Rose Garden corner trees (matching exact MapNavGrid.Mansion obstacle corners!).
            AddTree(oaks, BroadleafForestTints, -14.55f, -38.00f, y0 - 0.04f, 1.08f, 101, castShadow: true);
            AddTree(oaks, BroadleafForestTints,  14.55f, -38.00f, y0 - 0.04f, 1.10f, 102, castShadow: true);
            AddTree(cypress, CypressForestTints, -16.30f,  37.40f, y0 - 0.04f, 1.08f, 103, castShadow: true);
            AddTree(cypress, CypressForestTints,  16.30f,  37.40f, y0 - 0.04f, 1.10f, 104, castShadow: true);

            // 2. South Grand Approach Avenue Tree Allee (stately broadleafs & tall evergreens lining BOTH sides from -43 to -124 m!).
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 12; i++)
                {
                    float lz = -43.2f - i * 7.2f;
                    // Keep clear of the South Estate Gate piers at lz = -53.5 m!
                    if (Mathf.Abs(lz + 53.5f) < 3.4f) continue;
                    int seed = 300 + (side > 0 ? 50 : 0) + i * 7;
                    float jitterX = (FuyukiDistrictUtils.Hash01(seed + 1) - 0.5f) * 1.6f;
                    float lx = side * (12.8f + (i % 2) * 1.4f + jitterX);
                    bool isCyp = (i % 3 == 2);
                    var pool = isCyp ? cypress : (i % 2 == 0 ? woods : oaks);
                    var pal = isCyp ? CypressForestTints : BroadleafForestTints;
                    float scale = (isCyp ? 1.85f : 2.15f) + FuyukiDistrictUtils.Hash01(seed + 3) * 0.45f;
                    float ty = lz >= -53.5f ? lawnY : groundY;
                    AddTree(pool, pal, lx, lz, ty, scale, seed, castShadow: lz >= -96f);
                }
            }

            // 3. Inner Estate Park Belt (between Mansion walls & Perimeter Fence: manicured oaks, woodland trees & cypresses!).
            for (int side = -1; side <= 1; side += 2)
            {
                // West & East inner park lawns (|lx| ∈ [63.4, 67.8], lz ∈ [-47, +48])
                for (int i = 0; i < 11; i++)
                {
                    float lz = -46.5f + i * 9.3f;
                    // Keep Kohaku's SE Zen Garden (+57.5..+68.8, -39..-17) unobstructed!
                    if (side > 0 && lz >= -40.2f && lz <= -15.8f) continue;
                    int seed = 600 + (side > 0 ? 100 : 0) + i * 11;
                    float lx = side * (63.8f + (i % 2) * 3.0f + (FuyukiDistrictUtils.Hash01(seed + 2) - 0.5f) * 1.1f);
                    bool isCyp = (i % 3 == 1);
                    var pool = isCyp ? cypress : (i % 2 == 0 ? oaks : woods);
                    var pal = isCyp ? CypressForestTints : BroadleafForestTints;
                    float scale = (isCyp ? 1.55f : 1.78f) + FuyukiDistrictUtils.Hash01(seed + 5) * 0.36f;
                    AddTree(pool, pal, lx, lz, lawnY, scale, seed, castShadow: true);
                }

                // South inner front lawn flanking the South Forecourt & Approach Avenue (|lx| ∈ [20, 62], lz ∈ [-50.0, -46.0], clean of south walls!)
                float[] southLawnXs = { 21.5f, 30.5f, 39.5f, 48.5f, 57.5f };
                for (int i = 0; i < southLawnXs.Length; i++)
                {
                    int seed = 850 + (side > 0 ? 50 : 0) + i * 13;
                    float lx = side * (southLawnXs[i] + (FuyukiDistrictUtils.Hash01(seed + 1) - 0.5f) * 1.8f);
                    float lz = -47.8f + (i % 2 == 0 ? -1.8f : 1.4f);
                    bool isCyp = (i % 2 == 1);
                    var pool = isCyp ? cypress : (i % 4 == 0 ? oaks : woods);
                    var pal = isCyp ? CypressForestTints : BroadleafForestTints;
                    float scale = (isCyp ? 1.55f : 1.82f) + FuyukiDistrictUtils.Hash01(seed + 4) * 0.34f;
                    AddTree(pool, pal, lx, lz, lawnY, scale, seed, castShadow: true);
                }
            }

            // North inner garden grove behind Rose Garden & 2F Suites (lz ∈ [+44.8, +49.6], |lx| ∈ [6.5, 64])
            for (int side = -1; side <= 1; side += 2)
            {
                float[] northLawnXs = { 8.0f, 16.0f, 24.5f, 33.5f, 42.5f, 51.5f, 60.5f };
                for (int i = 0; i < northLawnXs.Length; i++)
                {
                    int seed = 1050 + (side > 0 ? 70 : 0) + i * 17;
                    float lx = side * (northLawnXs[i] + (FuyukiDistrictUtils.Hash01(seed + 1) - 0.5f) * 1.8f);
                    float lz = 46.6f + (i % 2 == 0 ? -1.4f : 2.1f);
                    bool isCyp = (i % 3 == 0);
                    var pool = isCyp ? cypress : (i % 2 == 0 ? woods : oaks);
                    var pal = isCyp ? CypressForestTints : BroadleafForestTints;
                    float scale = (isCyp ? 1.65f : 1.92f) + FuyukiDistrictUtils.Hash01(seed + 6) * 0.38f;
                    AddTree(pool, pal, lx, lz, lawnY, scale, seed, castShadow: true);
                }
            }

            // 4. Dense Multi-Ring Woodland Forest surrounding the ENTIRE estate outside the perimeter fence (zero bare green anywhere!).
            // Ring A (Near-fence lush dense woodland: within 33 m outside the fence, ~7.8 m hex spacing, shadows enabled).
            // Ring B (Deep outer backdrop forest: 33..75 m outside the fence, ~10.8 m hex spacing, larger overlapping canopies).
            const float NearStep = 7.8f;
            const float FarStep = 10.8f;

            void ScatterForestBand(float minX, float maxX, float minZ, float maxZ, float step, bool isNearRing, int seedBase)
            {
                float rowH = step * 0.866f;
                int row = 0;
                for (float z = minZ; z <= maxZ; z += rowH, row++)
                {
                    float xOff = (row & 1) != 0 ? step * 0.5f : 0f;
                    int col = 0;
                    for (float x = minX + xOff; x <= maxX; x += step, col++)
                    {
                        int seed = seedBase + row * 97 + col * 31;
                        float jx = (FuyukiDistrictUtils.Hash01(seed + 1) - 0.5f) * step * 0.56f;
                        float jz = (FuyukiDistrictUtils.Hash01(seed + 2) - 0.5f) * rowH * 0.56f;
                        float lx = x + jx;
                        float lz = z + jz;

                        // Keep strictly outside perimeter fence + 3.6 m trunk clearance buffer!
                        if (Mathf.Abs(lx) < 74.6f && lz > -57.1f && lz < 57.1f) continue;

                        // Keep South Grand Approach Avenue & its allee trees clear!
                        if (lz < -38f && Mathf.Abs(lx) < 16.4f) continue;
                        // Keep North Forest Stepping-Stone Trail clear!
                        if (lz > 38f && lz < 101f && Mathf.Abs(lx) < 5.2f) continue;

                        // Distance outside the estate fence determines Ring A vs Ring B ownership so rings don't double-pack.
                        float dxOut = Mathf.Max(0f, Mathf.Abs(lx) - 71.0f);
                        float dzOut = lz > 53.5f ? (lz - 53.5f) : (lz < -53.5f ? (-53.5f - lz) : 0f);
                        float distOut = Mathf.Sqrt(dxOut * dxOut + dzOut * dzOut);
                        if (isNearRing && distOut > 33.5f) continue;
                        if (!isNearRing && distOut <= 33.5f) continue;

                        float pick = FuyukiDistrictUtils.Hash01(seed + 3);
                        List<TreePrefabTemplate> pool;
                        Color[] pal;
                        float scale;
                        if (pick < 0.34f)
                        {
                            pool = cypress;
                            pal = CypressForestTints;
                            scale = (isNearRing ? 1.95f : 2.55f) + FuyukiDistrictUtils.Hash01(seed + 4) * 0.65f;
                        }
                        else if (pick < 0.68f)
                        {
                            pool = oaks;
                            pal = BroadleafForestTints;
                            scale = (isNearRing ? 2.40f : 3.15f) + FuyukiDistrictUtils.Hash01(seed + 4) * 0.78f;
                        }
                        else
                        {
                            pool = woods;
                            pal = BroadleafForestTints;
                            scale = (isNearRing ? 2.20f : 2.85f) + FuyukiDistrictUtils.Hash01(seed + 4) * 0.70f;
                        }

                        AddTree(pool, pal, lx, lz, groundY, scale, seed, castShadow: isNearRing && distOut <= 24.0f);
                    }
                }
            }

            ScatterForestBand(-106f, 106f, -90f, 88f, NearStep, isNearRing: true, seedBase: 2000);
            ScatterForestBand(-146f, 146f, -130f, 112f, FarStep, isNearRing: false, seedBase: 9000);

            var barkChunkMat = FuyukiMapOptimizer.GetOrCreateBarkChunkMaterial();
            var leafChunkCache = new Dictionary<Material, Material>();
            var baked = FuyukiTreeBakeHelper.BakeTreeSpecsIntoChunks(
                specs,
                cellMeters: 48f,
                shadowMode: ShadowCastingMode.Off,
                prefix: "m_mansion_forest",
                barkLodMode: TreeBarkLodMode.OutskirtsTrunkAndLowerLimbs,
                barkChunkMat: barkChunkMat,
                resolveLeafChunkMat: srcLeaf => FuyukiMapOptimizer.GetOrCreateLeafChunkMaterial(srcLeaf, leafChunkCache),
                shadowProxyMat: shadowProxyMat,
                skipFallingPetals: true,
                meshSuffix: "");

            Debug.Log($"FuyukiTohnoMansionBuilder: baked {specs.Count} Fuyuki 3D estate & forest trees into {baked.Count} chunks.");
            return baked;
        }

        static List<TreePrefabTemplate> LoadTreeTemplates(string[] prefabPaths)
        {
            var list = new List<TreePrefabTemplate>(prefabPaths.Length);
            for (int i = 0; i < prefabPaths.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPaths[i]);
                if (pf == null) continue;
                var mf = pf.GetComponentInChildren<MeshFilter>();
                var mr = pf.GetComponentInChildren<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null || mr == null || mr.sharedMaterials == null) continue;
                list.Add(new TreePrefabTemplate { Mesh = mf.sharedMesh, Materials = mr.sharedMaterials });
            }
            return list;
        }
    }
}
