using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Redesigns the SE Church & Graveyard precinct in ArenaBase.prefab, Trees.prefab, and StreetLamps.prefab:
    /// adds a gothic forecourt medallion, low hill parapet walls, western entry arch, perimeter stone/iron
    /// cemetery fence with western gate, central memorial cross, SE stone mausoleum, varied grave monuments,
    /// wrought-iron night lanterns, and dark cypress trees while preserving wide navigable duel lanes.
    /// </summary>
    public static class FuyukiChurchRedesignBuilder
    {
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string RedesignMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiChurchRedesign_meshes.asset";

        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string GothicStoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        const string MausoleumRoofMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_mausoleum_roof.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string GravestoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/gravestones001_color_001.mat";
        const string StoneWallMatPath = "Assets/Art/Maps/Fuyuki/Materials/good_stonewall001_047.mat";
        const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string CypressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_372_07.prefab";

        const float HillY = 3.84f;
        const float YardY = 2.56f;

        static readonly string[] LegacyToDisable =
        {
            "m_gravestones001_color_83_1_-1",
            "o_gravestones001_color_0_35",
            "o_statue005_0_55",
            "m_good_stonewall001_82_1_-1",
            "m_fence001_77_1_-1",
            "m_leaves_white_ti10_7_1_0",
        };

        sealed class MeshGen
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> norms = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void AddBox(Vector3 center, Vector3 size, float yawDeg = 0f, float tiltDegX = 0f, float tiltDegZ = 0f)
            {
                Vector3 h = size * 0.5f;
                Quaternion rot = Quaternion.Euler(tiltDegX, yawDeg, tiltDegZ);
                Vector3[] p =
                {
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z),
                    new Vector3(h.x, -h.y, h.z),   new Vector3(-h.x, -h.y, h.z),
                    new Vector3(-h.x, h.y, -h.z),  new Vector3(h.x, h.y, -h.z),
                    new Vector3(h.x, h.y, h.z),    new Vector3(-h.x, h.y, h.z),
                };
                for (int i = 0; i < 8; i++) p[i] = center + rot * p[i];

                AddQuad(p[4], p[7], p[6], p[5], rot * Vector3.up);     // +Y
                AddQuad(p[0], p[1], p[2], p[3], rot * Vector3.down);   // -Y
                AddQuad(p[3], p[2], p[6], p[7], rot * Vector3.forward); // +Z
                AddQuad(p[0], p[4], p[5], p[1], rot * Vector3.back);    // -Z
                AddQuad(p[1], p[5], p[6], p[2], rot * Vector3.right);   // +X
                AddQuad(p[0], p[3], p[7], p[4], rot * Vector3.left);    // -X
            }

            public void AddPitchedRoof(Vector3 baseCenter, float widthX, float depthZ, float eaveH, float ridgeH, float yawDeg = 0f)
            {
                Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
                float hx = widthX * 0.5f, hz = depthZ * 0.5f;
                Vector3 Transform(Vector3 l) => baseCenter + rot * l;

                Vector3 fl = Transform(new Vector3(-hx, eaveH, hz));
                Vector3 fr = Transform(new Vector3(hx, eaveH, hz));
                Vector3 bl = Transform(new Vector3(-hx, eaveH, -hz));
                Vector3 br = Transform(new Vector3(hx, eaveH, -hz));
                Vector3 rf = Transform(new Vector3(0f, ridgeH, hz));
                Vector3 rb = Transform(new Vector3(0f, ridgeH, -hz));

                // Left & right roof slopes (ridge runs along Z)
                Vector3 nL = Vector3.Cross(rb - fl, rf - fl).normalized;
                if (nL.y < 0) nL = -nL;
                AddQuad(fl, bl, rb, rf, nL);

                Vector3 nR = Vector3.Cross(fr - br, rb - br).normalized;
                if (nR.y < 0) nR = -nR;
                AddQuad(br, fr, rf, rb, nR);

                // Front & back gables
                AddTri(fl, rf, fr, rot * Vector3.forward);
                AddTri(br, rb, bl, rot * Vector3.back);
                // Bottom soffit
                AddQuad(bl, fl, fr, br, Vector3.down);
            }

            public void AddOctagonPlate(Vector3 center, float radius, float height)
            {
                float y0 = center.y;
                float y1 = center.y + height;
                int sides = 8;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = (i + 0.5f) * Mathf.PI * 2f / sides;
                    float a1 = (i + 1.5f) * Mathf.PI * 2f / sides;
                    Vector3 b0 = new Vector3(center.x + Mathf.Cos(a0) * radius, y0, center.z + Mathf.Sin(a0) * radius);
                    Vector3 b1 = new Vector3(center.x + Mathf.Cos(a1) * radius, y0, center.z + Mathf.Sin(a1) * radius);
                    Vector3 t0 = new Vector3(b0.x, y1, b0.z);
                    Vector3 t1 = new Vector3(b1.x, y1, b1.z);
                    Vector3 tc = new Vector3(center.x, y1, center.z);
                    AddTri(tc, t0, t1, Vector3.up);
                    Vector3 sn = Vector3.Cross(t0 - b0, b1 - b0).normalized;
                    AddQuad(b0, b1, t1, t0, sn);
                }
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                AddTri(a, b, c, normal);
                AddTri(a, c, d, normal);
            }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(normal); norms.Add(normal); norms.Add(normal);
                uvs.Add(ProjUV(a, normal));
                uvs.Add(ProjUV(b, normal));
                uvs.Add(ProjUV(c, normal));

                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
                {
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                }
                else
                {
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                }
            }

            static Vector2 ProjUV(Vector3 p, Vector3 n)
            {
                if (Mathf.Abs(n.y) > 0.5f) return new Vector2(p.x * 0.5f, p.z * 0.5f);
                return new Vector2((p.x + p.z) * 0.5f, p.y * 0.5f);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (verts.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        [MenuItem("Fbt/Map/Rebuild Church & Graveyard")]
        public static void RebuildAll()
        {
            var stoneMat = EnsureMaterial(GothicStoneMatPath, new Color(0.50f, 0.50f, 0.48f), 0.05f, 0.18f);
            var roofMat = EnsureMaterial(MausoleumRoofMatPath, new Color(0.26f, 0.27f, 0.30f), 0.10f, 0.28f);
            var ironMat = EnsureMaterial(IronMatPath, new Color(0.14f, 0.15f, 0.17f), 0.72f, 0.42f);
            var glowMat = EnsureEmissiveMaterial(LanternGlowMatPath, new Color(1.0f, 0.76f, 0.38f), new Color(1.0f, 0.68f, 0.25f) * 2.4f);

            var graveMat = AssetDatabase.LoadAssetAtPath<Material>(GravestoneMatPath) ?? stoneMat;
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(StoneWallMatPath) ?? stoneMat;
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath) ?? stoneMat;

            var parapetGen = new MeshGen();
            var wallGen = new MeshGen();
            var ironGen = new MeshGen();
            var archGen = new MeshGen();
            var gravesGen = new MeshGen();
            var memorialGen = new MeshGen();
            var mausoleumGen = new MeshGen();
            var mausoleumRoofGen = new MeshGen();
            var medallionGen = new MeshGen();
            var lanternFrameGen = new MeshGen();
            var lanternGlowGen = new MeshGen();

            // 1. Church Forecourt Medallion (non-blocking inlaid stonework)
            BuildMedallion(medallionGen, new Vector3(70.4f, HillY + 0.005f, -1.4f));

            // 2. Church Hill Low Parapet Walls (leaving wide openings at West, South, North stairs)
            // West rim X=67.6: Z from -5.0 to -3.6 and +0.8 to +7.2
            AddWallSegment(parapetGen, wallGen, new Vector3(67.6f, HillY, -4.3f), 0.34f, 1.4f, 0.62f, yawDeg: 0f);
            AddWallSegment(parapetGen, wallGen, new Vector3(67.6f, HillY, 4.0f), 0.34f, 6.4f, 0.62f, yawDeg: 0f);
            AddCornerPillar(wallGen, parapetGen, new Vector3(67.6f, HillY, -5.0f), 0.52f, 0.92f);
            AddCornerPillar(wallGen, parapetGen, new Vector3(67.6f, HillY, 7.2f), 0.52f, 0.92f);
            // South rim Z=-5.0: X from 67.6 to 68.9 and 73.1 to 79.8
            AddWallSegment(parapetGen, wallGen, new Vector3(68.25f, HillY, -5.0f), 1.3f, 0.34f, 0.62f, yawDeg: 0f);
            AddWallSegment(parapetGen, wallGen, new Vector3(76.45f, HillY, -5.0f), 6.7f, 0.34f, 0.62f, yawDeg: 0f);
            AddCornerPillar(wallGen, parapetGen, new Vector3(68.9f, HillY, -5.0f), 0.52f, 0.92f);
            AddCornerPillar(wallGen, parapetGen, new Vector3(73.1f, HillY, -5.0f), 0.52f, 0.92f);
            // North rim Z=7.2: X from 67.6 to 72.0 and 75.6 to 79.8
            AddWallSegment(parapetGen, wallGen, new Vector3(69.8f, HillY, 7.2f), 4.4f, 0.34f, 0.62f, yawDeg: 0f);
            AddWallSegment(parapetGen, wallGen, new Vector3(77.7f, HillY, 7.2f), 4.2f, 0.34f, 0.62f, yawDeg: 0f);
            AddCornerPillar(wallGen, parapetGen, new Vector3(72.0f, HillY, 7.2f), 0.52f, 0.92f);
            AddCornerPillar(wallGen, parapetGen, new Vector3(75.6f, HillY, 7.2f), 0.52f, 0.92f);

            // 3. Gothic Entry Arch at top of West Church Stair (X=67.6, Z=-1.4, clear 4.4 m width!)
            BuildEntryArch(wallGen, archGen, ironGen, new Vector3(67.6f, HillY, -1.4f), clearHalfZ: 2.25f);

            // 4. Cemetery Perimeter Fence (Y=2.56m, X=[62.2..79.8], Z=[-15.2..-6.4])
            // West wall along X=62.2 with wide gate at Z=[-9.9..-6.6] (aligned with city walkway at Z=-8.2!)
            BuildIronFenceRun(wallGen, parapetGen, ironGen, new Vector3(62.2f, YardY, -15.2f), new Vector3(62.2f, YardY, -10.1f));
            AddGatePost(wallGen, parapetGen, ironGen, new Vector3(62.2f, YardY, -10.1f), swingOpen: true, openDir: new Vector3(1f, 0f, 0.25f));
            AddGatePost(wallGen, parapetGen, ironGen, new Vector3(62.2f, YardY, -6.5f), swingOpen: true, openDir: new Vector3(1f, 0f, -0.25f));
            // South wall along Z=-15.2 from X=62.2 to 79.8
            BuildIronFenceRun(wallGen, parapetGen, ironGen, new Vector3(62.2f, YardY, -15.2f), new Vector3(79.8f, YardY, -15.2f));
            // East wall along X=79.8 from Z=-15.2 to -6.4
            BuildIronFenceRun(wallGen, parapetGen, ironGen, new Vector3(79.8f, YardY, -15.2f), new Vector3(79.8f, YardY, -6.4f));
            // North-west & north-east short wing fences framing the Church South Stair (X=68.9 and X=73.1)
            BuildIronFenceRun(wallGen, parapetGen, ironGen, new Vector3(62.2f, YardY, -6.5f), new Vector3(68.8f, YardY, -6.5f));
            BuildIronFenceRun(wallGen, parapetGen, ironGen, new Vector3(73.2f, YardY, -6.5f), new Vector3(79.8f, YardY, -6.5f));

            // 5. Central Memorial Cross & Plinth (X=71.0, Z=-11.8)
            BuildCentralMemorial(memorialGen, ironGen, new Vector3(71.0f, YardY, -11.8f));

            // 6. Gothic Stone Mausoleum / Crypt in SE Corner (X=77.6, Z=-12.2, facing West)
            BuildMausoleum(mausoleumGen, mausoleumRoofGen, ironGen, new Vector3(77.6f, YardY, -12.2f));

            // 7. Tidy Graveyard Monuments in Quadrant Plots (leaving wide >= 2.8 m central alleys)
            BuildGraveyardPlots(gravesGen, new Vector3(71.0f, YardY, -11.8f));

            // 8. Gothic Wrought-Iron Lanterns (Hill + Graveyard)
            var lanternPositions = new[]
            {
                new Vector3(67.6f, HillY, -3.7f),
                new Vector3(67.6f, HillY,  0.9f),
                new Vector3(72.0f, HillY, -4.8f),
                new Vector3(72.0f, HillY,  6.8f),
                new Vector3(62.5f, YardY, -10.1f),
                new Vector3(62.5f, YardY, -6.5f),
                new Vector3(69.2f, YardY, -10.2f),
                new Vector3(72.8f, YardY, -13.4f),
            };
            foreach (var lp in lanternPositions)
                BuildLanternPost(lanternFrameGen, lanternGlowGen, lp);

            // Save meshes
            var mParapet = parapetGen.ToMesh("church_parapets_coping");
            var mWall = wallGen.ToMesh("church_stone_walls");
            var mIron = ironGen.ToMesh("church_wrought_iron");
            var mArch = archGen.ToMesh("church_entry_arch");
            var mGraves = gravesGen.ToMesh("church_gravestones");
            var mMem = memorialGen.ToMesh("church_central_memorial");
            var mMaus = mausoleumGen.ToMesh("church_mausoleum");
            var mMausRoof = mausoleumRoofGen.ToMesh("church_mausoleum_roof");
            var mMed = medallionGen.ToMesh("church_forecourt_medallion");
            var mLampFrame = lanternFrameGen.ToMesh("church_lantern_frames");
            var mLampGlow = lanternGlowGen.ToMesh("church_lantern_glow");

            SaveMeshLibrary(RedesignMeshesPath, mParapet, mWall, mIron, mArch, mGraves, mMem, mMaus, mMausRoof, mMed, mLampFrame, mLampGlow);

            // Wire ArenaBase.prefab
            WireArenaBase(
                mParapet, mWall, mIron, mArch, mGraves, mMem, mMaus, mMausRoof, mMed, mLampFrame, mLampGlow,
                copingMat, wallMat, ironMat, stoneMat, roofMat, graveMat, glowMat);

            // Wire Cypress trees in Trees.prefab & Night lights in StreetLamps.prefab
            UpdateCypressTrees();
            UpdateLanternLights(lanternPositions);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiChurchRedesignBuilder: rebuilt Church & Graveyard precinct.");
        }

        static void BuildMedallion(MeshGen mg, Vector3 center)
        {
            mg.AddOctagonPlate(center, 1.85f, 0.008f);
            mg.AddBox(center + Vector3.up * 0.010f, new Vector3(3.1f, 0.006f, 0.18f));
            mg.AddBox(center + Vector3.up * 0.010f, new Vector3(0.18f, 0.006f, 3.1f));
            mg.AddBox(center + Vector3.up * 0.010f, new Vector3(2.4f, 0.006f, 0.14f), 45f);
            mg.AddBox(center + Vector3.up * 0.010f, new Vector3(0.14f, 0.006f, 2.4f), 45f);
        }

        static void AddWallSegment(MeshGen copingGen, MeshGen wallGen, Vector3 baseCenter, float sizeX, float sizeZ, float height, float yawDeg)
        {
            wallGen.AddBox(baseCenter + Vector3.up * (height * 0.5f), new Vector3(sizeX, height, sizeZ), yawDeg);
            copingGen.AddBox(baseCenter + Vector3.up * (height + 0.045f), new Vector3(sizeX + 0.08f, 0.09f, sizeZ + 0.08f), yawDeg);
        }

        static void AddCornerPillar(MeshGen wallGen, MeshGen copingGen, Vector3 basePos, float width, float height)
        {
            wallGen.AddBox(basePos + Vector3.up * (height * 0.5f), new Vector3(width, height, width));
            copingGen.AddBox(basePos + Vector3.up * (height + 0.05f), new Vector3(width + 0.12f, 0.10f, width + 0.12f));
            copingGen.AddBox(basePos + Vector3.up * (height + 0.16f), new Vector3(width * 0.55f, 0.14f, width * 0.55f));
        }

        static void BuildEntryArch(MeshGen pillarGen, MeshGen archBeamGen, MeshGen ironGen, Vector3 center, float clearHalfZ)
        {
            float pillarW = 0.64f;
            float pillarH = 3.25f;
            Vector3 pSouth = center + new Vector3(0f, 0f, -clearHalfZ - pillarW * 0.5f);
            Vector3 pNorth = center + new Vector3(0f, 0f, clearHalfZ + pillarW * 0.5f);

            foreach (var p in new[] { pSouth, pNorth })
            {
                pillarGen.AddBox(p + Vector3.up * 0.30f, new Vector3(pillarW + 0.18f, 0.60f, pillarW + 0.18f));
                pillarGen.AddBox(p + Vector3.up * (pillarH * 0.5f), new Vector3(pillarW, pillarH, pillarW));
                pillarGen.AddBox(p + Vector3.up * (pillarH + 0.12f), new Vector3(pillarW + 0.22f, 0.24f, pillarW + 0.22f));
                pillarGen.AddBox(p + Vector3.up * (pillarH + 0.38f), new Vector3(pillarW * 0.6f, 0.32f, pillarW * 0.6f));
                // Small stone finial cross
                ironGen.AddBox(p + Vector3.up * (pillarH + 0.72f), new Vector3(0.06f, 0.42f, 0.06f));
                ironGen.AddBox(p + Vector3.up * (pillarH + 0.78f), new Vector3(0.06f, 0.06f, 0.28f));
            }

            // Overhead wrought-iron gothic arch span (placed in archBeamGen -> Role=Ignored, IsOccluder=true)
            float spanZ = (clearHalfZ + pillarW * 0.5f) * 2f;
            archBeamGen.AddBox(center + Vector3.up * (pillarH + 0.10f), new Vector3(0.28f, 0.22f, spanZ));
            ironGen.AddBox(center + Vector3.up * (pillarH + 0.48f), new Vector3(0.08f, 0.10f, spanZ * 0.72f));
            // Decorative curved iron bars + central iron cross above gate
            for (int i = -4; i <= 4; i++)
            {
                float zOff = i * (clearHalfZ * 0.2f);
                float archRise = (1f - (i * i) / 20f) * 0.42f;
                ironGen.AddBox(center + new Vector3(0f, pillarH + 0.28f + archRise * 0.5f, zOff), new Vector3(0.05f, 0.22f + archRise, 0.05f));
            }
            ironGen.AddBox(center + Vector3.up * (pillarH + 0.92f), new Vector3(0.07f, 0.68f, 0.07f));
            ironGen.AddBox(center + Vector3.up * (pillarH + 1.02f), new Vector3(0.07f, 0.07f, 0.42f));
        }

        static void BuildIronFenceRun(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < 0.2f) return;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            // Low stone curb wall along full run
            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * 0.24f, new Vector3(0.32f, 0.48f, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * 0.51f, new Vector3(0.40f, 0.08f, totalLen), yaw);

            // Pillars every ~3.2 m
            int segs = Mathf.Max(1, Mathf.RoundToInt(totalLen / 3.2f));
            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.72f, new Vector3(0.44f, 1.44f, 0.44f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.49f, new Vector3(0.54f, 0.12f, 0.54f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.61f, new Vector3(0.32f, 0.14f, 0.32f), yaw);
            }

            // Iron rails + vertical pickets between pillars
            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.22f);
                Vector3 p1 = from + dir * ((s + 1) * segLen - 0.22f);
                float span = Vector3.Distance(p0, p1);
                if (span < 0.2f) continue;
                Vector3 smid = (p0 + p1) * 0.5f;

                ironGen.AddBox(smid + Vector3.up * 0.72f, new Vector3(0.05f, 0.05f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 1.32f, new Vector3(0.05f, 0.05f, span), yaw);

                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.22f));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    ironGen.AddBox(pk + Vector3.up * 1.00f, new Vector3(0.035f, 0.92f, 0.035f), yaw);
                    ironGen.AddBox(pk + Vector3.up * 1.50f, new Vector3(0.055f, 0.10f, 0.055f), yaw + 45f);
                }
            }
        }

        static void AddGatePost(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 pos, bool swingOpen, Vector3 openDir)
        {
            wallGen.AddBox(pos + Vector3.up * 1.05f, new Vector3(0.62f, 2.10f, 0.62f));
            copingGen.AddBox(pos + Vector3.up * 2.18f, new Vector3(0.76f, 0.16f, 0.76f));
            copingGen.AddBox(pos + Vector3.up * 2.38f, new Vector3(0.46f, 0.24f, 0.46f));
            ironGen.AddBox(pos + Vector3.up * 2.66f, new Vector3(0.05f, 0.34f, 0.05f));

            if (swingOpen)
            {
                Vector3 d = openDir.normalized;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float leafLen = 1.45f;
                Vector3 mid = pos + d * (leafLen * 0.5f + 0.30f);
                ironGen.AddBox(mid + Vector3.up * 0.78f, new Vector3(0.06f, 0.06f, leafLen), yaw);
                ironGen.AddBox(mid + Vector3.up * 1.58f, new Vector3(0.06f, 0.06f, leafLen), yaw);
                for (int i = 0; i < 6; i++)
                {
                    Vector3 pk = pos + d * (0.42f + i * 0.22f);
                    ironGen.AddBox(pk + Vector3.up * 1.15f, new Vector3(0.04f, 1.25f, 0.04f), yaw);
                }
            }
        }

        static void BuildCentralMemorial(MeshGen memGen, MeshGen ironGen, Vector3 center)
        {
            // Stepped octagonal/square plinth + carved cross monument
            memGen.AddBox(center + Vector3.up * 0.14f, new Vector3(2.2f, 0.28f, 2.2f));
            memGen.AddBox(center + Vector3.up * 0.40f, new Vector3(1.55f, 0.24f, 1.55f));
            memGen.AddBox(center + Vector3.up * 1.05f, new Vector3(0.86f, 1.06f, 0.86f));
            memGen.AddBox(center + Vector3.up * 1.66f, new Vector3(1.02f, 0.16f, 1.02f));
            // Tall Gothic stone cross
            memGen.AddBox(center + Vector3.up * 2.48f, new Vector3(0.32f, 1.52f, 0.28f));
            memGen.AddBox(center + Vector3.up * 2.78f, new Vector3(0.28f, 0.28f, 1.10f));
            // 4 corner stone bollards
            float bOff = 1.25f;
            foreach (var sx in new[] { -bOff, bOff })
            foreach (var sz in new[] { -bOff, bOff })
            {
                Vector3 bp = center + new Vector3(sx, 0f, sz);
                memGen.AddBox(bp + Vector3.up * 0.28f, new Vector3(0.28f, 0.56f, 0.28f));
                ironGen.AddBox(bp + Vector3.up * 0.62f, new Vector3(0.16f, 0.12f, 0.16f));
            }
        }

        static void BuildMausoleum(MeshGen mausGen, MeshGen roofGen, MeshGen ironGen, Vector3 center)
        {
            // Faces West (-X)
            mausGen.AddBox(center + Vector3.up * 0.14f, new Vector3(3.2f, 0.28f, 3.8f));
            mausGen.AddBox(center + Vector3.up * 0.34f, new Vector3(2.85f, 0.16f, 3.45f));
            // Main stone chamber
            mausGen.AddBox(center + Vector3.up * 1.50f, new Vector3(2.55f, 2.16f, 3.15f));
            // Corner pilasters
            foreach (var sx in new[] { -1.24f, 1.24f })
            foreach (var sz in new[] { -1.54f, 1.54f })
                mausGen.AddBox(center + new Vector3(sx, 1.50f, sz), new Vector3(0.30f, 2.22f, 0.30f));

            // Cornice + dark slate pitched roof (ridge running E-W, so yaw = 90)
            mausGen.AddBox(center + Vector3.up * 2.66f, new Vector3(2.88f, 0.18f, 3.48f));
            roofGen.AddPitchedRoof(center, widthX: 3.60f, depthZ: 3.00f, eaveH: 2.75f, ridgeH: 3.88f, yawDeg: 90f);

            // West portal frame + recessed iron grille door + gable cross
            Vector3 doorPos = center + new Vector3(-1.30f, 0.42f, 0f);
            mausGen.AddBox(doorPos + new Vector3(0f, 0.92f, -0.72f), new Vector3(0.24f, 1.84f, 0.26f));
            mausGen.AddBox(doorPos + new Vector3(0f, 0.92f, 0.72f), new Vector3(0.24f, 1.84f, 0.26f));
            mausGen.AddBox(doorPos + new Vector3(0f, 1.92f, 0f), new Vector3(0.28f, 0.26f, 1.72f));
            // Iron door & bars
            ironGen.AddBox(doorPos + new Vector3(0.05f, 0.90f, 0f), new Vector3(0.06f, 1.78f, 1.18f));
            // Roof finial cross
            roofGen.AddBox(center + new Vector3(-1.25f, 4.12f, 0f), new Vector3(0.14f, 0.56f, 0.14f));
            roofGen.AddBox(center + new Vector3(-1.25f, 4.22f, 0f), new Vector3(0.14f, 0.14f, 0.40f));
        }

        static void BuildGraveyardPlots(MeshGen gGen, Vector3 memCenter)
        {
            // West-South plot: X=[63.6..68.0], Z=[-14.4..-13.4] & [-10.0..-9.8]? Wait:
            // North Walk is Z=[-9.6..-6.8], N-S Walk is X=[69.2..72.8], W-E Walk is Z=[-13.0..-10.6].
            // That creates 2 clean burial beds:
            //   SW Bed: X=[63.4..68.4], Z=[-14.6..-13.4] (1 row) + X=[63.4..68.4], Z=[-10.4..-9.8]
            //   Better: put the burial plots inside Z=[-14.6..-13.2] (South row), X=[63.4..68.4] at Z=[-10.2] & [-14.2],
            //   and NE Bed: X=[73.6..79.0], Z=[-10.2..-7.2] (2 tidy rows!).
            // Let's also check: at Z=[-10.4..-9.6], North Walk is Z=[-9.6..-6.8] and W-E Walk is Z=[-13.0..-10.6].
            // Wait: if we make W-E Walk Z=[-12.8..-10.6] and North Walk Z=[-9.4..-6.8], then between them is only 1.2m.
            // Better: only ONE W-E South Walk at Z=[-12.8..-10.6] + North Walk Z=[-9.4..-6.8]? No, let's place monuments cleanly inside:
            // 1. South-West Plot (X=[63.4..68.2], Z=[-14.4..-13.4]) -> 4 graves
            // 2. Mid-West Plot (X=[63.6..68.0], Z=[-10.3..-9.7]) -> 3 low graves? No, keep Z=[-14.5..-13.3] and shift W-E walk?
            // Let's check: in FuyukiGroundBaker:
            //   North Walk = Z [-9.6..-6.8], N-S Walk = X [69.2..72.8], W-E Walk = Z [-13.0..-10.6], MausoleumCourt = X [73.2..79.6], Z [-14.8..-10.4]
            // That leaves:
            //   A) SW Plot: X [63.2..68.5], Z [-14.6..-13.3] (4 monuments)
            //   B) NW Plot (between North Walk & W-E Walk? No, North Walk is Z -9.6..-6.8, so between -10.6 and -9.6 is 1m — keep it grass!)
            //      Actually, if we put graves in:
            //      - SW Plot (X 63.4..68.4, Z -14.5..-13.4): 4 graves
            //      - SE-South Border (X 73.6..76.0, Z -14.5): 2 graves
            //      - NE Plot (X 73.6..78.8, Z -10.2..-7.2): 2 rows × 4 = 8 graves!
            //      - West-North Lawn edge (X 63.4..68.2, Z -10.1): 3 low plaques/headstones
            //   AND outside the fence along the east & north borders of the Church Hill (X 74..79.5, Z 4..6): 2 historic stone memorials!

            // SW Plot row (facing North toward W-E walk)
            float[] swX = { 63.8f, 65.2f, 66.6f, 68.0f };
            for (int i = 0; i < swX.Length; i++)
                AddMonument(gGen, new Vector3(swX[i], YardY, -14.0f), kind: i % 3, yawDeg: (i % 2 == 0 ? 2f : -2f));

            // Mid-West Plot (between North & W-E walks, compact stones at Z=-10.1)
            float[] mwX = { 64.2f, 66.0f, 67.8f };
            for (int i = 0; i < mwX.Length; i++)
                AddMonument(gGen, new Vector3(mwX[i], YardY, -10.1f), kind: (i + 1) % 3, yawDeg: (i % 2 == 0 ? -1.5f : 1.5f));

            // NE Plot (2 clean rows facing West/South, X=[73.8..78.6], Z=-7.7 and Z=-9.5)
            float[] neX = { 74.0f, 75.5f, 77.0f, 78.5f };
            for (int i = 0; i < neX.Length; i++)
            {
                AddMonument(gGen, new Vector3(neX[i], YardY, -7.6f), kind: (i + 2) % 3, yawDeg: (i % 2 == 0 ? 1.5f : -2f));
                AddMonument(gGen, new Vector3(neX[i], YardY, -9.5f), kind: i % 3, yawDeg: (i % 2 == 0 ? -2f : 1.5f));
            }

            // South-Center flanking tombs near Mausoleum approach
            AddMonument(gGen, new Vector3(74.2f, YardY, -14.3f), kind: 2, yawDeg: 0f);
            AddMonument(gGen, new Vector3(75.8f, YardY, -14.3f), kind: 0, yawDeg: 2f);

            // Church North-East garden graves (on HillY=3.84m, north-east corner near trees)
            AddMonument(gGen, new Vector3(76.4f, HillY, 5.2f), kind: 1, yawDeg: 90f);
            AddMonument(gGen, new Vector3(76.4f, HillY, 3.6f), kind: 2, yawDeg: 90f);
            _ = memCenter;
        }

        static void AddMonument(MeshGen mg, Vector3 pos, int kind, float yawDeg)
        {
            if (kind == 0)
            {
                // Classic arched/stepped headstone + low grave slab
                mg.AddBox(pos + Vector3.up * 0.10f, new Vector3(0.62f, 0.20f, 1.15f), yawDeg);
                mg.AddBox(pos + Quaternion.Euler(0f, yawDeg, 0f) * new Vector3(0f, 0.56f, -0.38f), new Vector3(0.56f, 0.88f, 0.20f), yawDeg);
                mg.AddBox(pos + Quaternion.Euler(0f, yawDeg, 0f) * new Vector3(0f, 1.04f, -0.38f), new Vector3(0.42f, 0.14f, 0.18f), yawDeg);
            }
            else if (kind == 1)
            {
                // Tall Gothic stone cross on plinth
                mg.AddBox(pos + Vector3.up * 0.14f, new Vector3(0.62f, 0.28f, 0.62f), yawDeg);
                mg.AddBox(pos + Vector3.up * 0.72f, new Vector3(0.18f, 0.96f, 0.18f), yawDeg);
                mg.AddBox(pos + Vector3.up * 0.92f, new Vector3(0.58f, 0.16f, 0.16f), yawDeg);
            }
            else
            {
                // Carved stone sarcophagus
                mg.AddBox(pos + Vector3.up * 0.10f, new Vector3(0.84f, 0.20f, 1.56f), yawDeg);
                mg.AddBox(pos + Vector3.up * 0.34f, new Vector3(0.68f, 0.34f, 1.38f), yawDeg);
                mg.AddPitchedRoof(pos, widthX: 0.74f, depthZ: 1.44f, eaveH: 0.50f, ridgeH: 0.66f, yawDeg: yawDeg);
            }
        }

        static void BuildLanternPost(MeshGen frameGen, MeshGen glowGen, Vector3 pos)
        {
            // Stone base + slender wrought-iron post + lantern cage + glowing amber core
            frameGen.AddBox(pos + Vector3.up * 0.18f, new Vector3(0.32f, 0.36f, 0.32f));
            frameGen.AddBox(pos + Vector3.up * 1.35f, new Vector3(0.10f, 2.05f, 0.10f));
            frameGen.AddBox(pos + Vector3.up * 2.40f, new Vector3(0.32f, 0.06f, 0.32f));
            frameGen.AddBox(pos + Vector3.up * 2.74f, new Vector3(0.36f, 0.08f, 0.36f));
            frameGen.AddBox(pos + Vector3.up * 2.86f, new Vector3(0.16f, 0.16f, 0.16f));
            // 4 corner cage bars
            foreach (var sx in new[] { -0.12f, 0.12f })
            foreach (var sz in new[] { -0.12f, 0.12f })
                frameGen.AddBox(pos + new Vector3(sx, 2.57f, sz), new Vector3(0.03f, 0.30f, 0.03f));

            glowGen.AddBox(pos + Vector3.up * 2.57f, new Vector3(0.18f, 0.26f, 0.18f));
        }

        static Material EnsureMaterial(string path, Color baseColor, float metallic, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material EnsureEmissiveMaterial(string path, Color baseColor, Color emission)
        {
            var mat = EnsureMaterial(path, baseColor, 0f, 0.2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SaveMeshLibrary(string assetPath, params Mesh[] meshes)
        {
            if (File.Exists(assetPath))
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Length; i++)
                AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        static void WireArenaBase(
            Mesh mParapet, Mesh mWall, Mesh mIron, Mesh mArch, Mesh mGraves,
            Mesh mMem, Mesh mMaus, Mesh mMausRoof, Mesh mMed, Mesh mLampFrame, Mesh mLampGlow,
            Material copingMat, Material wallMat, Material ironMat, Material stoneMat, Material roofMat, Material graveMat, Material glowMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                // Disable sparse legacy graveyard objects (keep bushes/hedges if outside)
                foreach (var legacyName in LegacyToDisable)
                {
                    var t = root.transform.Find(legacyName);
                    if (t != null) t.gameObject.SetActive(false);
                }

                var old = root.transform.Find("ChurchGraveyardRedesign");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var container = new GameObject("ChurchGraveyardRedesign");
                container.transform.SetParent(root.transform, false);

                AddNode(container.transform, "ChurchForecourtMedallion", mMed, stoneMat, MapSurfaceKind.Ignored, isOccluder: false);
                AddNode(container.transform, "ChurchParapetCoping", mParapet, copingMat, MapSurfaceKind.Ignored, isOccluder: false);
                AddNode(container.transform, "ChurchStoneWalls", mWall, wallMat, MapSurfaceKind.Obstacle, isOccluder: false);
                AddNode(container.transform, "ChurchIronFences", mIron, ironMat, MapSurfaceKind.Ignored, isOccluder: false);
                AddNode(container.transform, "ChurchEntryArch", mArch, stoneMat, MapSurfaceKind.Ignored, isOccluder: true);
                AddNode(container.transform, "GraveyardMonuments", mGraves, graveMat, MapSurfaceKind.Obstacle, isOccluder: false);
                AddNode(container.transform, "GraveyardCentralMemorial", mMem, stoneMat, MapSurfaceKind.Obstacle, isOccluder: true);
                AddNode(container.transform, "GraveyardMausoleum", mMaus, stoneMat, MapSurfaceKind.Obstacle, isOccluder: true);
                AddNode(container.transform, "GraveyardMausoleumRoof", mMausRoof, roofMat, MapSurfaceKind.Ignored, isOccluder: true);
                AddNode(container.transform, "ChurchLanternFrames", mLampFrame, ironMat, MapSurfaceKind.Ignored, isOccluder: false);
                AddNode(container.transform, "ChurchLanternGlow", mLampGlow, glowMat, MapSurfaceKind.Ignored, isOccluder: false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void AddNode(Transform parent, string name, Mesh mesh, Material mat, MapSurfaceKind roleKind, bool isOccluder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var role = go.AddComponent<MapSurfaceRole>();
            role.Role = roleKind;
            role.IsOccluder = isOccluder;
        }

        static void UpdateCypressTrees()
        {
            var cypressPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CypressPrefabPath);
            if (cypressPrefab == null)
            {
                Debug.LogWarning("FuyukiChurchRedesignBuilder: cypress prefab missing at " + CypressPrefabPath);
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var old = root.transform.Find("ChurchCypressTrees");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("ChurchCypressTrees");
                group.transform.SetParent(root.transform, false);

                // Framed only along outer borders/corners so duel lanes remain wide open
                var spots = new (Vector3 pos, float yaw, float scaleY)[]
                {
                    (new Vector3(63.2f, YardY, -14.6f), 15f, 1.35f),
                    (new Vector3(79.1f, YardY, -14.6f), 40f, 1.42f),
                    (new Vector3(79.1f, YardY,  -7.2f), 75f, 1.30f),
                    (new Vector3(63.2f, YardY,  -7.1f), 25f, 1.25f),
                    (new Vector3(68.2f, HillY,   6.4f), 60f, 1.38f),
                    (new Vector3(77.8f, HillY,   6.2f), 10f, 1.45f),
                    (new Vector3(78.2f, HillY,  -4.4f), 50f, 1.35f),
                };

                Color darkCypress = new Color(0.46f, 0.62f, 0.44f, 1f);
                for (int i = 0; i < spots.Length; i++)
                {
                    var sp = spots[i];
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(cypressPrefab, group.transform);
                    inst.name = $"Cypress_{i:00}";
                    inst.transform.localPosition = sp.pos;
                    inst.transform.localRotation = Quaternion.Euler(0f, sp.yaw, 0f);
                    inst.transform.localScale = new Vector3(0.72f, sp.scaleY, 0.72f);
                    var treeComp = inst.GetComponent<FuyukiTreeInstance>();
                    if (treeComp != null)
                        treeComp.Tint = darkCypress;
                }

                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateLanternLights(Vector3[] lanternPositions)
        {
            var root = PrefabUtility.LoadPrefabContents(StreetLampsPrefabPath);
            try
            {
                var old = root.transform.Find("ChurchLanternLights");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("ChurchLanternLights");
                group.transform.SetParent(root.transform, false);

                for (int i = 0; i < lanternPositions.Length; i++)
                {
                    var go = new GameObject($"ChurchLamp_{i:00}");
                    go.transform.SetParent(group.transform, false);
                    go.transform.localPosition = lanternPositions[i] + Vector3.up * 2.65f;

                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1.0f, 0.74f, 0.40f, 1f);
                    light.range = 8.5f;
                    light.intensity = 0f;
                    light.enabled = false;
                    light.shadows = LightShadows.None;

                    var nl = go.AddComponent<MapNightLight>();
                    nl.MaxIntensity = 5.5f;
                }

                PrefabUtility.SaveAsPrefabAsset(root, StreetLampsPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
