using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    public static partial class FuyukiNortheastBuilder
    {
        struct PortCornerMeshes
        {
            public Mesh QuayWall;
            public Mesh HazardYellow;
            public Mesh HazardDark;
            public Mesh SafetyRailing;
            public Mesh ContainerRed;
            public Mesh ContainerBlue;
            public Mesh ContainerOchre;
            public Mesh KioskWalls;
            public Mesh CargoWood;
            public Mesh Glow;
        }

        static PortCornerMeshes BuildPortCornerProps(List<Mesh> allMeshes)
        {
            var quayGen = new MeshGen();
            var yellowGen = new MeshGen();
            var darkGen = new MeshGen();
            var railGen = new MeshGen();
            var redGen = new MeshGen();
            var blueGen = new MeshGen();
            var ochreGen = new MeshGen();
            var kioskGen = new MeshGen();
            var woodGen = new MeshGen();
            var glowGen = new MeshGen();

            const float QuayWallBot = 0.80f;
            const float QuayWallTop = ShintoUpperY; // 2.56f
            const float QuayZ = 73.60f;
            const float QuayX0 = 45.80f;
            const float QuayX1 = 74.20f;

            // 1. Concrete North Quay Retaining Wall along Z = 73.60, X in [45.80, 74.20]
            quayGen.AddWallSegment(new Vector2(QuayX0, QuayZ), new Vector2(QuayX1, QuayZ), QuayWallBot, QuayWallTop, 0.52f);

            // 2. Yellow-black hazard curb strip & industrial steel safety pipe railing overlooking the port
            BuildQuayHazardCurbAndRailing(yellowGen, darkGen, railGen, QuayX0, QuayX1, QuayZ, QuayWallTop);

            // 3. Three corrugated painted shipping containers (6.0 x 2.45 x 2.60 m)
            BuildShippingContainer(redGen, darkGen, new Vector3(69.75f, ShintoUpperY, 69.60f), yawDeg: 0f);
            BuildShippingContainer(blueGen, darkGen, new Vector3(72.30f, ShintoUpperY, 69.60f), yawDeg: 0f);
            BuildShippingContainer(ochreGen, darkGen, new Vector3(58.00f, ShintoUpperY, 71.00f), yawDeg: 90f);

            // 4. Port Dispatch Kiosk (X in [50.0, 53.2], Z in [66.4, 69.0], Y = 2.56m)
            BuildPortDispatchKiosk(kioskGen, darkGen, glowGen, new Vector3(51.60f, ShintoUpperY, 67.70f));

            // 5. Wooden cargo pallet crates near container & kiosk
            BuildCargoPalletStack(woodGen, new Vector3(61.95f, ShintoUpperY, 71.15f), yawDeg: 4f, twoHigh: true);
            BuildCargoPalletStack(woodGen, new Vector3(53.95f, ShintoUpperY, 67.20f), yawDeg: -8f, twoHigh: false);

            // 6. Yellow safety bollards framing Stair_19 & Stair_18 landings
            foreach (var bp in new[]
            {
                new Vector3(46.85f, ShintoUpperY, 67.55f),
                new Vector3(46.85f, ShintoUpperY, 71.45f),
                new Vector3(62.85f, ShintoUpperY, 68.70f),
                new Vector3(67.15f, ShintoUpperY, 68.70f),
            }) BuildSafetyBollard(yellowGen, darkGen, bp);

            // 7. Two tall Port Floodlight Masts (height = 6.2 m) with glowing heads
            BuildPortFloodlightMast(railGen, darkGen, glowGen, new Vector3(47.20f, ShintoUpperY, 73.15f), yawDeg: 145f);
            BuildPortFloodlightMast(railGen, darkGen, glowGen, new Vector3(67.60f, ShintoUpperY, 73.15f), yawDeg: -145f);

            var result = new PortCornerMeshes
            {
                QuayWall = quayGen.ToMesh("ne_port_quay_wall"),
                HazardYellow = yellowGen.ToMesh("ne_port_hazard_yellow"),
                HazardDark = darkGen.ToMesh("ne_port_hazard_dark"),
                SafetyRailing = railGen.ToMesh("ne_port_safety_railing"),
                ContainerRed = redGen.ToMesh("ne_port_container_red"),
                ContainerBlue = blueGen.ToMesh("ne_port_container_blue"),
                ContainerOchre = ochreGen.ToMesh("ne_port_container_ochre"),
                KioskWalls = kioskGen.ToMesh("ne_port_kiosk_walls"),
                CargoWood = woodGen.ToMesh("ne_port_cargo_wood"),
                Glow = glowGen.ToMesh("ne_port_glow"),
            };

            allMeshes.Add(result.QuayWall);
            allMeshes.Add(result.HazardYellow);
            allMeshes.Add(result.HazardDark);
            allMeshes.Add(result.SafetyRailing);
            allMeshes.Add(result.ContainerRed);
            allMeshes.Add(result.ContainerBlue);
            allMeshes.Add(result.ContainerOchre);
            allMeshes.Add(result.KioskWalls);
            allMeshes.Add(result.CargoWood);
            allMeshes.Add(result.Glow);
            return result;
        }

        static void BuildQuayHazardCurbAndRailing(
            MeshGen yellowGen, MeshGen darkGen, MeshGen railGen,
            float x0, float x1, float zCenter, float baseY)
        {
            float span = x1 - x0;
            const float segLen = 0.71f;
            int count = Mathf.Max(1, Mathf.RoundToInt(span / segLen));
            float step = span / count;

            for (int i = 0; i < count; i++)
            {
                float cx = x0 + (i + 0.5f) * step;
                var target = (i % 2 == 0) ? yellowGen : darkGen;
                target.AddBox(new Vector3(cx, baseY + 0.03f, zCenter), new Vector3(step, 0.06f, 0.44f));
            }

            float curbTop = baseY + 0.06f;
            int postCount = Mathf.Max(2, Mathf.RoundToInt(span / 1.78f));
            for (int i = 0; i <= postCount; i++)
            {
                float px = Mathf.Lerp(x0 + 0.15f, x1 - 0.15f, i / (float)postCount);
                railGen.AddVerticalCylinder(new Vector3(px, curbTop, zCenter), 0.038f, 1.04f, 8);
                darkGen.AddBox(new Vector3(px, curbTop + 0.02f, zCenter), new Vector3(0.14f, 0.04f, 0.14f));
            }

            float railSpan = span - 0.30f;
            float midX = (x0 + x1) * 0.5f;
            railGen.AddHorizontalCylinderX(new Vector3(midX, curbTop + 0.52f, zCenter), 0.026f, railSpan, 8);
            railGen.AddHorizontalCylinderX(new Vector3(midX, curbTop + 1.00f, zCenter), 0.032f, railSpan, 8);
        }

        static void BuildShippingContainer(MeshGen bodyGen, MeshGen trimGen, Vector3 baseCenter, float yawDeg)
        {
            const float lenZ = 6.00f;
            const float widX = 2.45f;
            const float hgtY = 2.60f;
            const float postT = 0.14f;

            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => baseCenter + rot * new Vector3(lx, ly, lz);

            // Recessed main shell & roof/floor plates
            bodyGen.AddBox(At(0f, hgtY * 0.5f, 0f), new Vector3(widX - 0.10f, hgtY - 0.08f, lenZ - 0.10f), yawDeg);
            bodyGen.AddBox(At(0f, hgtY - 0.06f, 0f), new Vector3(widX, 0.12f, lenZ), yawDeg);
            trimGen.AddBox(At(0f, 0.06f, 0f), new Vector3(widX, 0.12f, lenZ), yawDeg);

            // 4 corner structural posts
            float hx = widX * 0.5f - postT * 0.5f;
            float hz = lenZ * 0.5f - postT * 0.5f;
            foreach (float sx in new[] { -hx, hx })
            foreach (float sz in new[] { -hz, hz })
                bodyGen.AddBox(At(sx, hgtY * 0.5f, sz), new Vector3(postT, hgtY, postT), yawDeg);

            // Vertical corrugation ribs along both long side walls
            const int ribCount = 15;
            for (int i = 0; i < ribCount; i++)
            {
                float lz = Mathf.Lerp(-hz + 0.30f, hz - 0.30f, i / (float)(ribCount - 1));
                bodyGen.AddBox(At(-widX * 0.5f + 0.025f, hgtY * 0.5f, lz), new Vector3(0.05f, hgtY - 0.28f, 0.11f), yawDeg);
                bodyGen.AddBox(At( widX * 0.5f - 0.025f, hgtY * 0.5f, lz), new Vector3(0.05f, hgtY - 0.28f, 0.11f), yawDeg);
            }

            // End door seams & vertical steel locking bars
            foreach (float szEnd in new[] { -lenZ * 0.5f + 0.02f, lenZ * 0.5f - 0.02f })
            {
                trimGen.AddBox(At(0f, hgtY * 0.5f, szEnd), new Vector3(0.03f, hgtY - 0.24f, 0.04f), yawDeg);
                foreach (float bx in new[] { -0.42f, 0.42f })
                    trimGen.AddBox(At(bx, hgtY * 0.5f, szEnd + Mathf.Sign(szEnd) * 0.02f), new Vector3(0.035f, hgtY - 0.30f, 0.035f), yawDeg);
            }
        }

        static void BuildPortDispatchKiosk(MeshGen wallGen, MeshGen trimGen, MeshGen glowGen, Vector3 baseCenter)
        {
            const float sizeX = 3.20f;
            const float sizeZ = 2.60f;
            const float hgtY = 2.68f;

            // Concrete plinth & booth walls
            trimGen.AddBox(baseCenter + new Vector3(0f, 0.09f, 0f), new Vector3(sizeX + 0.14f, 0.18f, sizeZ + 0.14f));
            wallGen.AddBox(baseCenter + new Vector3(0f, 0.18f + (hgtY - 0.18f) * 0.5f, 0f), new Vector3(sizeX, hgtY - 0.18f, sizeZ));

            // Glowing dispatch windows on North, West & East facades with dark sills/frames
            glowGen.AddBox(baseCenter + new Vector3(0f, 1.56f, sizeZ * 0.5f + 0.01f), new Vector3(2.20f, 0.92f, 0.04f));
            trimGen.AddBox(baseCenter + new Vector3(0f, 1.07f, sizeZ * 0.5f + 0.04f), new Vector3(2.36f, 0.07f, 0.10f));
            trimGen.AddBox(baseCenter + new Vector3(0f, 1.56f, sizeZ * 0.5f + 0.035f), new Vector3(0.05f, 0.92f, 0.04f));

            glowGen.AddBox(baseCenter + new Vector3(-sizeX * 0.5f - 0.01f, 1.56f, 0f), new Vector3(0.04f, 0.92f, 1.50f));
            trimGen.AddBox(baseCenter + new Vector3(-sizeX * 0.5f - 0.04f, 1.07f, 0f), new Vector3(0.10f, 0.07f, 1.66f));

            glowGen.AddBox(baseCenter + new Vector3(sizeX * 0.5f + 0.01f, 1.56f, 0f), new Vector3(0.04f, 0.92f, 1.50f));
            trimGen.AddBox(baseCenter + new Vector3(sizeX * 0.5f + 0.04f, 1.07f, 0f), new Vector3(0.10f, 0.07f, 1.66f));

            // Flat overhang industrial roof & fascia trim
            trimGen.AddBox(baseCenter + new Vector3(0f, hgtY + 0.08f, 0f), new Vector3(sizeX + 0.64f, 0.16f, sizeZ + 0.64f));
            wallGen.AddBox(baseCenter + new Vector3(0f, hgtY + 0.19f, 0f), new Vector3(sizeX + 0.48f, 0.06f, sizeZ + 0.48f));
        }

        static void BuildCargoPalletStack(MeshGen woodGen, Vector3 baseCenter, float yawDeg, bool twoHigh)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => baseCenter + rot * new Vector3(lx, ly, lz);

            // Wooden pallet base
            woodGen.AddBox(At(0f, 0.06f, 0f), new Vector3(1.40f, 0.12f, 1.20f), yawDeg);
            // Lower crates
            woodGen.AddBox(At(-0.34f, 0.46f, -0.22f), new Vector3(0.62f, 0.68f, 0.62f), yawDeg);
            woodGen.AddBox(At( 0.34f, 0.42f,  0.18f), new Vector3(0.58f, 0.60f, 0.68f), yawDeg);
            if (twoHigh)
                woodGen.AddBox(At(-0.18f, 1.06f, -0.10f), new Vector3(0.56f, 0.52f, 0.56f), yawDeg + 12f);
        }

        static void BuildSafetyBollard(MeshGen yellowGen, MeshGen darkGen, Vector3 baseCenter)
        {
            darkGen.AddVerticalCylinder(baseCenter, 0.11f, 0.14f, 10);
            yellowGen.AddVerticalCylinder(baseCenter + Vector3.up * 0.14f, 0.085f, 0.56f, 10);
            darkGen.AddVerticalCylinder(baseCenter + Vector3.up * 0.70f, 0.088f, 0.09f, 10);
            yellowGen.AddVerticalCylinder(baseCenter + Vector3.up * 0.79f, 0.085f, 0.06f, 10);
        }

        static void BuildPortFloodlightMast(
            MeshGen poleGen, MeshGen housingGen, MeshGen glowGen,
            Vector3 basePos, float yawDeg)
        {
            const float mastH = 6.20f;
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => basePos + rot * new Vector3(lx, ly, lz);

            housingGen.AddBox(basePos + Vector3.up * 0.18f, new Vector3(0.46f, 0.36f, 0.46f));
            poleGen.AddTaperedCylinder(basePos + Vector3.up * 0.36f, 0.11f, 0.065f, mastH - 0.36f, 10);

            // Top crossarm & twin floodlight heads
            poleGen.AddBox(At(0f, mastH - 0.08f, 0f), new Vector3(0.95f, 0.08f, 0.08f), yawDeg);
            foreach (float lx in new[] { -0.34f, 0.34f })
            {
                housingGen.AddBox(At(lx, mastH - 0.05f, 0.16f), new Vector3(0.28f, 0.18f, 0.24f), yawDeg, tiltDegX: 25f);
                glowGen.AddBox(At(lx, mastH - 0.11f, 0.22f), new Vector3(0.22f, 0.10f, 0.06f), yawDeg, tiltDegX: 25f);
            }
        }

        static void WireArenaBasePortApron(
            in PortCornerMeshes m,
            Material quayMat, Material yellowMat, Material darkMat, Material railBarMat,
            Material redMat, Material blueMat, Material ochreMat,
            Material kioskMat, Material woodMat, Material glowMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var tf in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!tf.gameObject.name.StartsWith("m_stair", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!tf.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                    Vector3 c = tf.TransformPoint(mf.sharedMesh.bounds.center);
                    if ((c.x >= 55.5f && c.x <= 58.5f && c.z >= 56.8f && c.z <= 59.8f)
                        || (c.x >= 63.0f && c.x <= 67.0f && c.z >= 62.8f && c.z <= 67.8f))
                    {
                        tf.gameObject.SetActive(false);
                    }
                }

                var old = root.transform.Find("NEIndustrialPortApron");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("NEIndustrialPortApron");
                group.transform.SetParent(root.transform, false);

                FuyukiDistrictUtils.AddNode(group.transform, "NEPortQuayWall", m.QuayWall, quayMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortHazardYellow", m.HazardYellow, yellowMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortHazardDark", m.HazardDark, darkMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortSafetyRailing", m.SafetyRailing, railBarMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortContainerRed", m.ContainerRed, redMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortContainerBlue", m.ContainerBlue, blueMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortContainerOchre", m.ContainerOchre, ochreMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortDispatchKiosk", m.KioskWalls, kioskMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortCargoWood", m.CargoWood, woodMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "NEPortLightsGlow", m.Glow, glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateNortheastLights()
        {
            var lightPositions = new[]
            {
                new Vector3(22.20f, 4.40f, 49.20f), // Stair_04_NEBridgeEast
                new Vector3(47.40f, 6.20f, 69.50f), // Stair_19_NEHarborQuay
                new Vector3(65.00f, 6.20f, 67.80f), // Stair_18_NEPortApproach
                new Vector3(67.60f, 6.20f, 72.20f), // Port Apron East / Containers
            };
            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath, "NEPortLights", "NEPortLamp",
                lightPositions, 0f, new Color(1.0f, 0.88f, 0.68f, 1f), range: 12.0f, maxIntensity: 16.0f);
        }

        static void CurateNortheastTrees()
        {
            var sakuraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SakuraPrefabPath);
            var greenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GreenTreePrefabPath);

            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var old = root.transform.Find("NortheastTrees");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    string pname = tr.transform.parent != null ? tr.transform.parent.name : string.Empty;
                    if (!string.IsNullOrEmpty(pname) && !pname.StartsWith("arena_trees_", StringComparison.Ordinal))
                        continue;

                    Vector3 p = tr.transform.position;
                    if (p.x < 18.5f || p.x > 74.5f || p.z < 26.5f || p.z > 74.2f)
                        continue;

                    bool inPortApron = p.x >= 45.5f && p.x <= 74.5f && p.z >= 64.5f && p.z <= 74.5f;
                    bool onEastWall = p.x >= 22.0f && p.x <= 25.0f && p.z >= 26.5f && p.z <= 65.5f;
                    bool onNorthWall = p.z >= 63.2f && p.z <= 66.2f && p.x >= 23.5f && p.x <= 46.5f;
                    bool onStair04 = p.x >= 21.0f && p.x <= 25.0f && p.z >= 46.8f && p.z <= 51.6f;
                    bool onStair05 = p.x >= 25.5f && p.x <= 30.5f && p.z >= 63.2f && p.z <= 67.5f;
                    bool onStair19 = p.x >= 42.8f && p.x <= 47.0f && p.z >= 67.2f && p.z <= 71.8f;
                    bool onFountainWall = (p.x >= 55.0f && p.x <= 57.0f && p.z >= 55.5f && p.z <= 66.2f)
                        || (p.z >= 64.2f && p.z <= 66.2f && p.x >= 55.0f && p.x <= 74.5f)
                        || (p.x >= 65.5f && p.x <= 70.8f && p.z >= 34.2f && p.z <= 54.5f)
                        || (p.x >= 55.2f && p.x <= 64.0f && p.z >= 52.8f && p.z <= 58.8f);

                    if (inPortApron || onEastWall || onNorthWall || onStair04 || onStair05 || onStair19 || onFountainWall)
                    {
                        if (tr.gameObject.activeSelf)
                            tr.gameObject.SetActive(false);
                    }
                }

                var group = new GameObject("NortheastTrees");
                group.transform.SetParent(root.transform, false);
                Color sakuraTint = new Color(1f, 0.69f, 0.78f, 0f);
                Color greenTint = new Color(0.31f, 0.50f, 0.22f, 1f);

                var spots = new (Vector3 pos, bool sakura, float yaw, float scale)[]
                {
                    // East Canal Promenade (1.28m)
                    (new Vector3(20.20f, PromenadeY, 30.50f), false,  20f, 0.84f),
                    (new Vector3(20.20f, PromenadeY, 36.50f), true,   95f, 0.82f),
                    (new Vector3(20.20f, PromenadeY, 42.50f), true,  175f, 0.85f),
                    (new Vector3(20.20f, PromenadeY, 55.50f), true,  245f, 0.84f),
                    (new Vector3(20.20f, PromenadeY, 60.50f), false, 315f, 0.82f),
                    // Shinto Upper Loop Plaza (2.56m)
                    (new Vector3(25.20f, ShintoUpperY, 33.50f), true,   40f, 0.85f),
                    (new Vector3(25.20f, ShintoUpperY, 39.50f), true,  130f, 0.88f),
                    (new Vector3(25.20f, ShintoUpperY, 44.50f), true,  210f, 0.84f),
                    (new Vector3(25.20f, ShintoUpperY, 56.50f), false, 290f, 0.86f),
                    (new Vector3(33.50f, ShintoUpperY, 62.00f), false,  65f, 0.84f),
                };

                for (int i = 0; i < spots.Length; i++)
                {
                    var sp = spots[i];
                    var prefab = sp.sakura ? sakuraPrefab : greenPrefab;
                    if (prefab == null) continue;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                    inst.name = $"NortheastTree_{i:00}";
                    inst.transform.SetLocalPositionAndRotation(sp.pos, Quaternion.Euler(0f, sp.yaw, 0f));
                    inst.transform.localScale = Vector3.one * sp.scale;
                    if (inst.TryGetComponent<FuyukiTreeInstance>(out var tree))
                        tree.Tint = sp.sakura ? sakuraTint : greenTint;
                }

                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void AddBalustradeRun(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to, int segs)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < 0.20f) return;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * 0.21f, new Vector3(0.28f, 0.42f, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * 0.45f, new Vector3(0.36f, 0.08f, totalLen), yaw);

            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.48f, new Vector3(0.38f, 0.96f, 0.38f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.00f, new Vector3(0.46f, 0.09f, 0.46f), yaw);
            }

            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.19f);
                Vector3 p1 = from + dir * ((s + 1) * segLen - 0.19f);
                float span = Vector3.Distance(p0, p1);
                if (span < 0.16f) continue;
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.60f, new Vector3(0.045f, 0.045f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 0.92f, new Vector3(0.045f, 0.045f, span), yaw);

                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.26f));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    ironGen.AddBox(pk + Vector3.up * 0.72f, new Vector3(0.028f, 0.46f, 0.028f), yaw);
                }
            }
        }

        static void AddStairFlankHandrail(MeshGen hg, Vector3 bot, Vector3 top)
        {
            const float railH = 0.84f;
            for (int i = 0; i <= 3; i++)
            {
                Vector3 p = Vector3.Lerp(bot, top, i / 3f);
                hg.AddBox(p + Vector3.up * (railH * 0.5f), new Vector3(0.045f, railH, 0.045f));
            }
            Vector3 a = bot + Vector3.up * railH;
            Vector3 b = top + Vector3.up * railH;
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            hg.AddBox(
                (a + b) * 0.5f,
                new Vector3(0.05f, 0.05f, len + 0.08f),
                yawDeg: Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg,
                tiltDegX: -Mathf.Asin(Mathf.Clamp(d.y / len, -1f, 1f)) * Mathf.Rad2Deg);
        }
    }
}
