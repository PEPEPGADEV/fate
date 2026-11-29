using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Cleans up glitchy Dota foliage/camp artifacts in the SW south pocket (X in [-63, -46], Z in [-18, -10])
    /// and replaces the awkward mound with a flat, walkable Miyama roadside pocket park featuring
    /// a southern stone-and-iron overlook balustrade, corner planters, cedar benches, a notice board kiosk,
    /// River_m372 plinth streetlamps with night lights, framing sakura trees, plus SW road/wire repairs and school campus.
    /// </summary>
    public static partial class FuyukiSWParkBuilder
    {
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string SWParkMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiSWPark_meshes.asset";
        public const string ArenaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset";
        public const string RiverMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset";
        public const string CityDressMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/CityDress_meshes.asset";

        internal const string WallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        internal const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        internal const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        internal const string GothicStoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        internal const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        internal const string ParkWoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";
        internal const string SakuraPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_02.prefab";

        // Created by ChatGPT/Codex.
        internal const string RailPostMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_109.mat";
        internal const string RailBarMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_123.mat";
        internal const string HandrailMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_110.mat";
        internal const string WhiteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_buoy_white.mat";
        internal const string CourtMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_school_court.mat";

        internal const float ParkY = 2.83f;
        static readonly Rect SWPocketTrimBox = Rect.MinMaxRect(-63.5f, -18.5f, -45.5f, -10.0f);

        static readonly string[] PropsToDisable =
        {
            "m_creep_camps001_75_-2_-1",
            "m_wood_001a_120_-2_-1",
            "o_harincity_0_45",
            "m_vapor_white_001_29_-2_0",
        };

        static readonly Rect SchoolWestLandingTrimBox = Rect.MinMaxRect(-71.50f, 5.00f, -65.50f, 18.50f);
        // Created by ChatGPT/Codex.
        internal static readonly Rect KonbiniSlopeTrimBox = Rect.MinMaxRect(-43.60f, 14.40f, -35.40f, 27.60f);

        static readonly string[] FoliageToTrim =
        {
            "m_bush_ti10_01_68_-2_-1",
            "m_bush_ti10_01_fade_125_-2_-1",
            "m_bush_journey_01_66_-2_-1",
            "m_plants_journey_001_94_-2_-1",
            "m_journey_ivy001_85_-2_-1",
            "m_log002_87_-2_0",
            "m_campfire_rocks001_71_-2_0",
        };

        // Created by ChatGPT/Codex.
        static readonly string[] KonbiniFoliageToTrim =
        {
            "m_bush_ti10_01_68_-1_0",
            "m_bush_ti10_01_fade_124_-1_0",
            "m_bush_ti10_01_fade_124_-2_0",
            "m_bush_ti10_01_fade_125_-1_0",
        };

        // Created by ChatGPT/Codex.
        internal struct SchoolCampusResult
        {
            public Dictionary<string, Mesh> TrimmedArena;
            public Mesh RetainingWalls;
            public Mesh RetainingCoping;
            public Mesh FencePlinths;
            public Mesh FenceBars;
            public Mesh Handrails;
            public Mesh CourtSurface;
            public Mesh CourtMarkings;
            public Mesh CourtGoalsAndBars;
            public Mesh CampusWood;
            public Mesh CampusStone;
            public Mesh LampFrames;
            public Mesh LampGlows;
        }

        internal sealed class MeshGen
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> norms = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void AddBox(Vector3 center, Vector3 size, float yawDeg = 0f, float tiltDegX = 0f)
            {
                Vector3 h = size * 0.5f;
                Quaternion rot = Quaternion.Euler(tiltDegX, yawDeg, 0f);
                Vector3[] p =
                {
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z),
                    new Vector3(h.x, -h.y, h.z),   new Vector3(-h.x, -h.y, h.z),
                    new Vector3(-h.x, h.y, -h.z),  new Vector3(h.x, h.y, -h.z),
                    new Vector3(h.x, h.y, h.z),    new Vector3(-h.x, h.y, h.z),
                };
                for (int i = 0; i < 8; i++) p[i] = center + rot * p[i];

                AddQuad(p[4], p[7], p[6], p[5], rot * Vector3.up);
                AddQuad(p[0], p[1], p[2], p[3], rot * Vector3.down);
                AddQuad(p[3], p[2], p[6], p[7], rot * Vector3.forward);
                AddQuad(p[0], p[4], p[5], p[1], rot * Vector3.back);
                AddQuad(p[1], p[5], p[6], p[2], rot * Vector3.right);
                AddQuad(p[0], p[3], p[7], p[4], rot * Vector3.left);
            }

            // Created by ChatGPT/Codex.
            public void AddMiteredWallRun(Vector2[] pts, float yBot, float yTop, float thickness)
            {
                if (pts == null || pts.Length < 2) return;
                int n = pts.Length;
                var dirs = new Vector2[n - 1];
                var rights = new Vector2[n - 1];
                for (int i = 0; i < n - 1; i++)
                {
                    dirs[i] = (pts[i + 1] - pts[i]).normalized;
                    rights[i] = new Vector2(dirs[i].y, -dirs[i].x);
                }
                float hw = thickness * 0.5f;
                var left = new Vector2[n];
                var right = new Vector2[n];
                for (int k = 0; k < n; k++)
                {
                    Vector2 miter;
                    if (k == 0) miter = rights[0] * hw;
                    else if (k == n - 1) miter = rights[n - 2] * hw;
                    else
                    {
                        Vector2 sum = rights[k - 1] + rights[k];
                        Vector2 t = sum.sqrMagnitude > 1e-6f ? sum.normalized : rights[k];
                        miter = t * (hw / Mathf.Max(0.35f, Vector2.Dot(t, rights[k])));
                    }
                    left[k] = pts[k] - miter;
                    right[k] = pts[k] + miter;
                }
                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 l0b = new Vector3(left[i].x, yBot, left[i].y), l1b = new Vector3(left[i + 1].x, yBot, left[i + 1].y);
                    Vector3 r0b = new Vector3(right[i].x, yBot, right[i].y), r1b = new Vector3(right[i + 1].x, yBot, right[i + 1].y);
                    Vector3 l0t = new Vector3(left[i].x, yTop, left[i].y), l1t = new Vector3(left[i + 1].x, yTop, left[i + 1].y);
                    Vector3 r0t = new Vector3(right[i].x, yTop, right[i].y), r1t = new Vector3(right[i + 1].x, yTop, right[i + 1].y);
                    Vector3 rn = new Vector3(rights[i].x, 0f, rights[i].y);
                    AddQuad(l0t, l1t, r1t, r0t, Vector3.up);
                    AddQuad(r0b, r1b, l1b, l0b, Vector3.down);
                    AddQuad(r0b, r0t, r1t, r1b, rn);
                    AddQuad(l0b, l1b, l1t, l0t, -rn);
                    if (i == 0) AddQuad(l0b, l0t, r0t, r0b, new Vector3(-dirs[0].x, 0f, -dirs[0].y));
                    if (i == n - 2) AddQuad(r1b, r1t, l1t, l1b, new Vector3(dirs[n - 2].x, 0f, dirs[n - 2].y));
                }
            }

            // Created by ChatGPT/Codex.
            public void AddMiteredCopingRun(Vector2[] pts, float yBot, float height, float width, float endExtend = 0.02f)
            {
                if (pts == null || pts.Length < 2) return;
                var ext = (Vector2[])pts.Clone();
                ext[0] -= (ext[1] - ext[0]).normalized * endExtend;
                ext[ext.Length - 1] += (ext[ext.Length - 1] - ext[ext.Length - 2]).normalized * endExtend;
                AddMiteredWallRun(ext, yBot, yBot + height, width);
            }

            // Created by ChatGPT/Codex.
            public void AddSlopedWingBlock(Vector2 botXZ, Vector2 topXZ, float yBot, float yTop0, float yTop1, float width, MeshGen copingGen)
            {
                Vector2 d = topXZ - botXZ;
                float len = d.magnitude;
                if (len < 1e-4f) return;
                Vector2 dir = d / len, right = new Vector2(dir.y, -dir.x);
                float hw = width * 0.5f;
                Vector3 Pt(float s, float t, float y) => new Vector3(botXZ.x + dir.x * s + right.x * t, y, botXZ.y + dir.y * s + right.y * t);

                Vector3 rightN = new Vector3(right.x, 0f, right.y), leftN = -rightN;
                Vector3 backN = new Vector3(-dir.x, 0f, -dir.y), fwdN = -backN;
                Vector3 slopeDir = (Pt(len, 0f, yTop1) - Pt(0f, 0f, yTop0)).normalized;
                Vector3 topN = Vector3.Cross(rightN, slopeDir).normalized;
                if (topN.y < 0f) topN = -topN;

                AddQuad(Pt(0f, -hw, yBot), Pt(len, -hw, yBot), Pt(len, -hw, yTop1), Pt(0f, -hw, yTop0), leftN);
                AddQuad(Pt(0f, hw, yBot), Pt(0f, hw, yTop0), Pt(len, hw, yTop1), Pt(len, hw, yBot), rightN);
                AddQuad(Pt(0f, -hw, yBot), Pt(0f, -hw, yTop0), Pt(0f, hw, yTop0), Pt(0f, hw, yBot), backN);
                AddQuad(Pt(len, -hw, yBot), Pt(len, hw, yBot), Pt(len, hw, yTop1), Pt(len, -hw, yTop1), fwdN);
                AddQuad(Pt(0f, -hw, yTop0), Pt(len, -hw, yTop1), Pt(len, hw, yTop1), Pt(0f, hw, yTop0), topN);

                if (copingGen == null) return;
                const float copeH = 0.06f;
                float chw = hw + 0.025f;
                copingGen.AddQuad(Pt(0f, -chw, yTop0 + copeH), Pt(len, -chw, yTop1 + copeH), Pt(len, chw, yTop1 + copeH), Pt(0f, chw, yTop0 + copeH), topN);
                copingGen.AddQuad(Pt(0f, -chw, yTop0), Pt(len, -chw, yTop1), Pt(len, -chw, yTop1 + copeH), Pt(0f, -chw, yTop0 + copeH), leftN);
                copingGen.AddQuad(Pt(0f, chw, yTop0), Pt(0f, chw, yTop0 + copeH), Pt(len, chw, yTop1 + copeH), Pt(len, chw, yTop1), rightN);
                copingGen.AddQuad(Pt(0f, -chw, yTop0), Pt(0f, -chw, yTop0 + copeH), Pt(0f, chw, yTop0 + copeH), Pt(0f, chw, yTop0), backN);
                copingGen.AddQuad(Pt(len, -chw, yTop1), Pt(len, chw, yTop1), Pt(len, chw, yTop1 + copeH), Pt(len, -chw, yTop1 + copeH), fwdN);
            }

            // Created by ChatGPT/Codex.
            public void AddVerticalCylinder(Vector3 baseCenter, float radius, float height, int sides = 12)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    float x0 = Mathf.Cos(a0) * radius, z0 = Mathf.Sin(a0) * radius;
                    float x1 = Mathf.Cos(a1) * radius, z1 = Mathf.Sin(a1) * radius;
                    Vector3 b0 = baseCenter + new Vector3(x0, 0f, z0), b1 = baseCenter + new Vector3(x1, 0f, z1);
                    Vector3 t0 = b0 + Vector3.up * height, t1 = b1 + Vector3.up * height;
                    AddQuad(b0, t0, t1, b1, new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f).normalized);
                    AddTri(baseCenter + Vector3.up * height, t1, t0, Vector3.up);
                }
            }

            public void AddPitchedRoof(Vector3 baseCenter, float widthX, float depthZ, float eaveH, float ridgeH, float yawDeg = 0f)
            {
                Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
                float hx = widthX * 0.5f, hz = depthZ * 0.5f;
                Vector3 Tf(Vector3 l) => baseCenter + rot * l;
                Vector3 fl = Tf(new Vector3(-hx, eaveH, hz)), fr = Tf(new Vector3(hx, eaveH, hz));
                Vector3 bl = Tf(new Vector3(-hx, eaveH, -hz)), br = Tf(new Vector3(hx, eaveH, -hz));
                Vector3 rf = Tf(new Vector3(0f, ridgeH, hz)), rb = Tf(new Vector3(0f, ridgeH, -hz));

                Vector3 nL = Vector3.Cross(rb - fl, rf - fl).normalized; if (nL.y < 0f) nL = -nL;
                Vector3 nR = Vector3.Cross(fr - br, rb - br).normalized; if (nR.y < 0f) nR = -nR;
                AddQuad(fl, bl, rb, rf, nL);
                AddQuad(br, fr, rf, rb, nR);
                AddTri(fl, rf, fr, rot * Vector3.forward);
                AddTri(br, rb, bl, rot * Vector3.back);
                AddQuad(bl, fl, fr, br, Vector3.down);
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal) { AddTri(a, b, c, normal); AddTri(a, c, d, normal); }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(normal); norms.Add(normal); norms.Add(normal);
                uvs.Add(ProjUV(a, normal)); uvs.Add(ProjUV(b, normal)); uvs.Add(ProjUV(c, normal));
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); }
                else { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
            }

            // Created by ChatGPT/Codex.
            public void AddRawTri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 uva, Vector2 uvb, Vector2 uvc)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(na); norms.Add(nb); norms.Add(nc);
                uvs.Add(uva); uvs.Add(uvb); uvs.Add(uvc);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            static Vector2 ProjUV(Vector3 p, Vector3 n)
            {
                if (Mathf.Abs(n.y) > 0.5f) return new Vector2(p.x * 0.5f, p.z * 0.5f);
                Vector2 h = new Vector2(-n.z, n.x);
                if (h.sqrMagnitude > 1e-6f) h.Normalize();
                return new Vector2((p.x * h.x + p.z * h.y) * 0.5f, p.y * 0.5f);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (verts.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        [MenuItem("Fbt/Map/Rebuild SW Pocket Park")]
        public static void RebuildAll()
        {
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath);
            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>(GothicStoneMatPath);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            var railPostMat = AssetDatabase.LoadAssetAtPath<Material>(RailPostMatPath);
            var railBarMat = AssetDatabase.LoadAssetAtPath<Material>(RailBarMatPath);
            var handrailMat = AssetDatabase.LoadAssetAtPath<Material>(HandrailMatPath);
            var whiteMat = AssetDatabase.LoadAssetAtPath<Material>(WhiteMatPath);
            var woodMat = EnsureWoodMaterial();
            var courtMat = EnsureCourtMaterial();

            if (wallMat == null || copingMat == null || ironMat == null || stoneMat == null || glowMat == null
                || railPostMat == null || railBarMat == null || handrailMat == null || whiteMat == null)
            {
                Debug.LogError("FuyukiSWParkBuilder: missing base materials.");
                return;
            }

            // Created by ChatGPT/Codex: unified stairs + Relief height shaping pass
            FuyukiStairsBuilder.RebuildAll();

            var lamps = LoadNorthCanalLampTemplates();
            var lightPositions = new List<Vector3>();

            var wallGen = new MeshGen();
            var copingGen = new MeshGen();
            var ironGen = new MeshGen();
            var stoneGen = new MeshGen();
            var woodGen = new MeshGen();
            var kioskGen = new MeshGen();
            var lanternFrameGen = new MeshGen();
            var lanternGlowGen = new MeshGen();
            var railPostGen = new MeshGen();

            // 1. Continuous U-shaped stone retaining plinth & coping under SW Pocket Park
            wallGen.AddMiteredWallRun(
                new[] { new Vector2(-61.00f, -12.05f), new Vector2(-61.00f, -15.60f), new Vector2(-46.80f, -15.60f), new Vector2(-46.80f, -12.05f) },
                2.30f, ParkY, 0.36f);
            copingGen.AddMiteredCopingRun(
                new[] { new Vector2(-61.00f, -12.30f), new Vector2(-61.00f, -15.60f), new Vector2(-46.80f, -15.60f), new Vector2(-46.80f, -12.30f) },
                ParkY, 0.055f, 0.42f, 0.02f);

            // 2. South overlook balustrade, planters, benches, notice kiosk
            BuildSouthBalustrade(wallGen, copingGen, ironGen, new Vector3(-60.8f, ParkY, -15.6f), new Vector3(-46.8f, ParkY, -15.6f));
            BuildPlanterCurb(stoneGen, new Vector3(-60.2f, ParkY, -14.7f), 1.75f, 1.55f, 0.30f);
            BuildPlanterCurb(stoneGen, new Vector3(-47.4f, ParkY, -14.7f), 1.75f, 1.55f, 0.30f);
            BuildBench(stoneGen, woodGen, new Vector3(-56.6f, ParkY, -14.5f), 0f);
            BuildBench(stoneGen, woodGen, new Vector3(-51.4f, ParkY, -14.5f), 0f);
            BuildNoticeKiosk(kioskGen, stoneGen, new Vector3(-47.3f, ParkY, -12.3f));

            // 3. Two River_m372 plinth streetlamps flanking the balustrade
            foreach (var lp in new[] { new Vector3(-59.0f, ParkY, -15.35f), new Vector3(-48.6f, ParkY, -15.35f) })
            {
                lamps.Plinth.Stamp(railPostGen, lp, 0f, Vector3.one);
                lamps.Pole.Stamp(lanternFrameGen, lp, 0f, Vector3.one);
                lamps.Globe.Stamp(lanternGlowGen, lp, 0f, Vector3.one);
                lightPositions.Add(lp + Vector3.up * 2.32f);
            }

            var parkMeshes = new List<Mesh>
            {
                wallGen.ToMesh("swpark_wall"),
                copingGen.ToMesh("swpark_coping"),
                ironGen.ToMesh("swpark_iron"),
                stoneGen.ToMesh("swpark_stone"),
                woodGen.ToMesh("swpark_wood"),
                kioskGen.ToMesh("swpark_kiosk"),
                lanternFrameGen.ToMesh("swpark_lantern_frames"),
                lanternGlowGen.ToMesh("swpark_lantern_glow"),
                railPostGen.ToMesh("swpark_rail_plinths"),
            };

            // 4. SW road geometry, utility poles/wires, and school campus & sports court
            var roadMeshes = BuildSWCorrectedRoadMeshes(parkMeshes);
            var polesMesh = BuildSWConnectedPolesAndWires(parkMeshes);
            var schoolResult = BuildSchoolCampusAndSportsCourt(parkMeshes, in lamps, lightPositions);
            CollectUniqueSchoolMeshes(parkMeshes, in schoolResult);

            // 5. Wire ArenaBase, CityDress, Relief, Trees, and StreetLamps prefabs
            WireArenaBasePrefab(parkMeshes, roadMeshes, in schoolResult,
                wallMat, copingMat, ironMat, stoneMat, woodMat, glowMat, railPostMat, railBarMat, whiteMat, courtMat);
            WireCityDressPrefab(polesMesh);
            WireReliefPrefab(in schoolResult, wallMat, copingMat, railPostMat, railBarMat, handrailMat);
            UpdateParkTrees();
            UpdateParkLights(lightPositions.ToArray());

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiSWParkBuilder: rebuilt SW pocket park, roads, utility wires, and school campus.");
        }

        // Created by ChatGPT/Codex.
        static void CollectUniqueSchoolMeshes(List<Mesh> parkMeshes, in SchoolCampusResult s)
        {
            void Add(Mesh m) { if (m != null && !parkMeshes.Contains(m)) parkMeshes.Add(m); }
            Add(s.RetainingWalls); Add(s.RetainingCoping);
            Add(s.FencePlinths); Add(s.FenceBars); Add(s.Handrails);
            Add(s.CourtSurface); Add(s.CourtMarkings); Add(s.CourtGoalsAndBars);
            Add(s.CampusWood); Add(s.CampusStone);
            Add(s.LampFrames); Add(s.LampGlows);
            if (s.TrimmedArena != null) foreach (var kv in s.TrimmedArena) Add(kv.Value);
        }

        // Created by ChatGPT/Codex.
        static void WireArenaBasePrefab(
            List<Mesh> parkMeshes, Dictionary<string, Mesh> roadMeshes, in SchoolCampusResult schoolResult,
            Material wallMat, Material copingMat, Material ironMat, Material stoneMat, Material woodMat,
            Material glowMat, Material railPostMat, Material railBarMat, Material whiteMat, Material courtMat)
        {
            var trimmedMeshes = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var propName in PropsToDisable)
                {
                    var t = FindChildByName(root.transform, propName);
                    if (t != null) t.gameObject.SetActive(false);
                }

                var arenaLib = LoadAssetMeshLookup(ArenaMeshesPath);
                // Created by ChatGPT/Codex.
                var srLib = LoadAssetMeshLookup(FuyukiSouthRiverBuilder.SouthRiverMeshesPath);
                var trimBoxes = new[] { SWPocketTrimBox, SchoolFoliageTrimBox, SchoolWestLandingTrimBox, KonbiniSlopeTrimBox };
                var foliageNames = new HashSet<string>(FoliageToTrim, StringComparer.Ordinal);
                if (SchoolFoliageToTrim != null)
                    foreach (var nm in SchoolFoliageToTrim) foliageNames.Add(nm);
                if (KonbiniFoliageToTrim != null)
                    foreach (var nm in KonbiniFoliageToTrim) foliageNames.Add(nm);

                foreach (var foliageName in foliageNames)
                {
                    var t = FindChildByName(root.transform, foliageName);
                    if (t == null || !t.TryGetComponent<MeshFilter>(out var mf)) continue;
                    Mesh sourceMesh = ResolveFoliageSourceMesh(arenaLib, srLib, mf.sharedMesh, foliageName);
                    if (sourceMesh == null || !sourceMesh.isReadable) continue;
                    string outMeshName = sourceMesh.name.StartsWith("ArenaBase_", StringComparison.Ordinal)
                        ? sourceMesh.name.Replace("_sr_trimmed", "") + "_sw_trimmed"
                        : foliageName + "_sw_trimmed";
                    var trimmed = TrimMeshOutsideRects(sourceMesh, outMeshName, trimBoxes);
                    trimmedMeshes[foliageName] = trimmed;
                    parkMeshes.Add(trimmed);
                }

                if (schoolResult.TrimmedArena != null)
                    foreach (var kv in schoolResult.TrimmedArena)
                        if (!trimmedMeshes.ContainsKey(kv.Key) && kv.Value != null) trimmedMeshes[kv.Key] = kv.Value;

                SaveMeshLibrary(SWParkMeshesPath, parkMeshes.ToArray());

                void ApplyMeshes(Dictionary<string, Mesh> dict)
                {
                    if (dict == null) return;
                    foreach (var kv in dict)
                    {
                        var t = FindChildByName(root.transform, kv.Key);
                        if (t != null && t.TryGetComponent<MeshFilter>(out var mf)) mf.sharedMesh = kv.Value;
                    }
                }
                ApplyMeshes(trimmedMeshes);
                ApplyMeshes(roadMeshes);

                var old = root.transform.Find("SWPocketPark");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var container = new GameObject("SWPocketPark");
                container.transform.SetParent(root.transform, false);

                AddNode(container.transform, "SWParkBalustradeWall", parkMeshes[0], wallMat, MapSurfaceKind.Obstacle, false);
                AddNode(container.transform, "SWParkBalustradeCoping", parkMeshes[1], copingMat, MapSurfaceKind.Ignored, false);
                AddNode(container.transform, "SWParkBalustradeIron", parkMeshes[2], ironMat, MapSurfaceKind.Ignored, false);
                AddNode(container.transform, "SWParkStoneDetails", parkMeshes[3], stoneMat, MapSurfaceKind.Ignored, false);
                AddNode(container.transform, "SWParkWoodBenches", parkMeshes[4], woodMat, MapSurfaceKind.Ignored, false);
                AddNode(container.transform, "SWParkNoticeKiosk", parkMeshes[5], woodMat, MapSurfaceKind.Obstacle, true);
                AddNode(container.transform, "SWParkLanternFrames", parkMeshes[6], railBarMat, MapSurfaceKind.Ignored, false);
                AddNode(container.transform, "SWParkLanternGlow", parkMeshes[7], glowMat, MapSurfaceKind.Ignored, false);
                AddNode(container.transform, "SWRailPlinths", parkMeshes[8], railPostMat, MapSurfaceKind.Obstacle, false);

                if (schoolResult.CourtSurface != null) AddNode(container.transform, "SchoolAthleticCourtSurface", schoolResult.CourtSurface, courtMat, MapSurfaceKind.WalkableGround, false);
                if (schoolResult.CourtMarkings != null) AddNode(container.transform, "SchoolAthleticCourtMarkings", schoolResult.CourtMarkings, whiteMat, MapSurfaceKind.Ignored, false);
                if (schoolResult.CourtGoalsAndBars != null) AddNode(container.transform, "SchoolAthleticGoalsAndBars", schoolResult.CourtGoalsAndBars, whiteMat, MapSurfaceKind.Obstacle, false);
                if (schoolResult.CampusWood != null) AddNode(container.transform, "SchoolCampusWood", schoolResult.CampusWood, woodMat, MapSurfaceKind.Ignored, false);
                if (schoolResult.CampusStone != null) AddNode(container.transform, "SchoolCampusStone", schoolResult.CampusStone, copingMat, MapSurfaceKind.Ignored, false);
                if (schoolResult.LampFrames != null) AddNode(container.transform, "SchoolCampusLampFrames", schoolResult.LampFrames, railBarMat, MapSurfaceKind.Ignored, false);
                if (schoolResult.LampGlows != null) AddNode(container.transform, "SchoolCampusLampGlows", schoolResult.LampGlows, glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // Created by ChatGPT/Codex.
        static void WireCityDressPrefab(Mesh polesMesh)
        {
            if (polesMesh == null) return;
            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                var t = FindChildByName(root.transform, "poles_and_wires");
                if (t != null && t.TryGetComponent<MeshFilter>(out var mf))
                {
                    mf.sharedMesh = polesMesh;
                    PrefabUtility.SaveAsPrefabAsset(root, CityDressPrefabPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // Created by ChatGPT/Codex.
        static void WireReliefPrefab(in SchoolCampusResult s, Material wallMat, Material copingMat, Material railPostMat, Material railBarMat, Material handrailMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                var fuyukiRelief = root.transform.Find("FuyukiRelief") ?? root.transform;
                var old = fuyukiRelief.Find("SchoolRetainingWalls");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("SchoolRetainingWalls");
                group.transform.SetParent(fuyukiRelief, false);
                if (s.RetainingWalls != null) AddNode(group.transform, "SchoolRetainingWalls", s.RetainingWalls, wallMat, MapSurfaceKind.Obstacle, false);
                if (s.RetainingCoping != null) AddNode(group.transform, "SchoolRetainingCoping", s.RetainingCoping, copingMat, MapSurfaceKind.Ignored, false);
                if (s.FencePlinths != null) AddNode(group.transform, "SchoolFencePlinths", s.FencePlinths, railPostMat, MapSurfaceKind.Obstacle, false);
                if (s.FenceBars != null) AddNode(group.transform, "SchoolFenceBars", s.FenceBars, railBarMat, MapSurfaceKind.Obstacle, false);
                if (s.Handrails != null) AddNode(group.transform, "SchoolStairHandrails", s.Handrails, handrailMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ReliefPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // Created by ChatGPT/Codex.
        static Mesh ResolveFoliageSourceMesh(
            Dictionary<string, Mesh> arenaLib,
            Dictionary<string, Mesh> srLib,
            Mesh currentMesh,
            string foliageName)
        {
            if (currentMesh != null)
            {
                string curName = currentMesh.name;
                string baseName = curName.Replace("_sw_trimmed", "").Replace("_sr_trimmed", "");
                if (srLib.TryGetValue(baseName + "_sr_trimmed", out var srMesh))
                    return srMesh;
                if (curName.EndsWith("_sr_trimmed", StringComparison.Ordinal)
                    && !curName.EndsWith("_sw_trimmed", StringComparison.Ordinal))
                    return currentMesh;
                if (arenaLib.TryGetValue(baseName, out var arenaOrig))
                    return arenaOrig;
            }
            return arenaLib.TryGetValue(foliageName, out var orig) ? orig : currentMesh;
        }

        internal static Dictionary<string, Mesh> LoadAssetMeshLookup(string assetPath)
        {
            var dict = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                if (obj is Mesh m) dict[m.name] = m;
            return dict;
        }

        static Transform FindChildByName(Transform root, string targetName)
        {
            foreach (var tf in root.GetComponentsInChildren<Transform>(true))
                if (tf.gameObject.name == targetName) return tf;
            return null;
        }

        static Mesh TrimMeshOutsideRects(Mesh src, string newName, Rect[] boxes)
        {
            var dst = UnityEngine.Object.Instantiate(src);
            dst.name = newName;
            var verts = dst.vertices;
            for (int s = 0; s < dst.subMeshCount; s++)
            {
                var tris = dst.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 center = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) * (1f / 3f);
                    var pt = new Vector2(center.x, center.z);
                    bool drop = false;
                    for (int b = 0; b < boxes.Length; b++)
                        if (boxes[b].Contains(pt)) { drop = true; break; }
                    if (drop) continue;
                    kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]);
                }
                dst.SetTriangles(kept, s);
            }
            dst.RecalculateBounds();
            return dst;
        }

        static void BuildSouthBalustrade(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * 0.21f, new Vector3(0.30f, 0.42f, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * 0.45f, new Vector3(0.38f, 0.08f, totalLen), yaw);

            const int segs = 4;
            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.50f, new Vector3(0.42f, 1.00f, 0.42f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.05f, new Vector3(0.52f, 0.10f, 0.52f), yaw);
            }
            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.21f), p1 = from + dir * ((s + 1) * segLen - 0.21f);
                float span = Vector3.Distance(p0, p1);
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.62f, new Vector3(0.05f, 0.05f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 0.96f, new Vector3(0.05f, 0.05f, span), yaw);
                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.26f));
                for (int k = 1; k < pickets; k++)
                    ironGen.AddBox(Vector3.Lerp(p0, p1, k / (float)pickets) + Vector3.up * 0.74f, new Vector3(0.03f, 0.48f, 0.03f), yaw);
            }
        }

        static void BuildPlanterCurb(MeshGen stoneGen, Vector3 center, float sizeX, float sizeZ, float h)
        {
            float t = 0.16f, hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
            stoneGen.AddBox(center + new Vector3(0f, h * 0.5f, hz - t * 0.5f), new Vector3(sizeX, h, t));
            stoneGen.AddBox(center + new Vector3(0f, h * 0.5f, -hz + t * 0.5f), new Vector3(sizeX, h, t));
            stoneGen.AddBox(center + new Vector3(-hx + t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, sizeZ - t * 2f));
            stoneGen.AddBox(center + new Vector3(hx - t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, sizeZ - t * 2f));
        }

        static void BuildBench(MeshGen stoneGen, MeshGen woodGen, Vector3 pos, float yawDeg)
        {
            stoneGen.AddBox(pos + new Vector3(-0.75f, 0.20f, 0f), new Vector3(0.18f, 0.40f, 0.52f), yawDeg);
            stoneGen.AddBox(pos + new Vector3(0.75f, 0.20f, 0f), new Vector3(0.18f, 0.40f, 0.52f), yawDeg);
            woodGen.AddBox(pos + new Vector3(0f, 0.43f, 0.04f), new Vector3(1.95f, 0.07f, 0.52f), yawDeg);
            woodGen.AddBox(pos + new Vector3(0f, 0.74f, -0.22f), new Vector3(1.95f, 0.34f, 0.07f), yawDeg);
            stoneGen.AddBox(pos + new Vector3(-0.78f, 0.58f, -0.22f), new Vector3(0.08f, 0.38f, 0.08f), yawDeg);
            stoneGen.AddBox(pos + new Vector3(0.78f, 0.58f, -0.22f), new Vector3(0.08f, 0.38f, 0.08f), yawDeg);
        }

        static void BuildNoticeKiosk(MeshGen woodGen, MeshGen stoneGen, Vector3 pos)
        {
            stoneGen.AddBox(pos + new Vector3(0f, 0.14f, -0.78f), new Vector3(0.24f, 0.28f, 0.24f));
            stoneGen.AddBox(pos + new Vector3(0f, 0.14f, 0.78f), new Vector3(0.24f, 0.28f, 0.24f));
            woodGen.AddBox(pos + new Vector3(0f, 1.15f, -0.78f), new Vector3(0.14f, 1.95f, 0.14f));
            woodGen.AddBox(pos + new Vector3(0f, 1.15f, 0.78f), new Vector3(0.14f, 1.95f, 0.14f));
            woodGen.AddBox(pos + new Vector3(0f, 1.40f, 0f), new Vector3(0.10f, 0.96f, 1.48f));
            woodGen.AddPitchedRoof(pos, widthX: 0.78f, depthZ: 1.96f, eaveH: 2.08f, ridgeH: 2.42f, yawDeg: 0f);
            stoneGen.AddBox(pos + new Vector3(-0.055f, 1.40f, 0f), new Vector3(0.02f, 0.76f, 1.28f));
        }

        static Material EnsureWoodMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ParkWoodMatPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, ParkWoodMatPath); }
            mat.SetColor("_BaseColor", new Color(0.46f, 0.30f, 0.18f));
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Created by ChatGPT/Codex.
        static Material EnsureCourtMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CourtMatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, CourtMatPath);
                mat.SetColor("_BaseColor", new Color(0.64f, 0.53f, 0.40f));
                mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.08f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static void SaveMeshLibrary(string assetPath, Mesh[] meshes)
        {
            if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Length; i++) AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        static void AddNode(Transform parent, string name, Mesh mesh, Material mat, MapSurfaceKind roleKind, bool isOccluder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var role = go.AddComponent<MapSurfaceRole>();
            role.Role = roleKind; role.IsOccluder = isOccluder;
        }

        static void UpdateParkTrees()
        {
            var sakuraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SakuraPrefabPath);
            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                if (sakuraPrefab != null)
                {
                    var old = root.transform.Find("SWParkTrees");
                    if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                    var group = new GameObject("SWParkTrees");
                    group.transform.SetParent(root.transform, false);
                    var spots = new (Vector3 pos, float yaw, float scale)[] { (new Vector3(-60.2f, ParkY, -14.7f), 20f, 0.85f), (new Vector3(-47.4f, ParkY, -14.7f), 110f, 0.85f) };
                    Color sakuraTint = new Color(1f, 0.69f, 0.78f, 0f);
                    for (int i = 0; i < spots.Length; i++)
                    {
                        var sp = spots[i];
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(sakuraPrefab, group.transform);
                        inst.name = $"SWParkSakura_{i:00}";
                        inst.transform.SetLocalPositionAndRotation(sp.pos, Quaternion.Euler(0f, sp.yaw, 0f));
                        inst.transform.localScale = Vector3.one * sp.scale;
                        if (inst.TryGetComponent<FuyukiTreeInstance>(out var tree)) tree.Tint = sakuraTint;
                    }
                }
                RelocateSchoolTrees(root);
                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void UpdateParkLights(Vector3[] lightWorldPositions)
        {
            var root = PrefabUtility.LoadPrefabContents(StreetLampsPrefabPath);
            try
            {
                var old = root.transform.Find("SWParkLights");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var group = new GameObject("SWParkLights");
                group.transform.SetParent(root.transform, false);
                for (int i = 0; i < lightWorldPositions.Length; i++)
                {
                    var go = new GameObject($"SWParkLamp_{i:00}");
                    go.transform.SetParent(group.transform, false);
                    go.transform.localPosition = lightWorldPositions[i];
                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1.0f, 0.74f, 0.40f, 1f);
                    light.range = 8.5f; light.intensity = 0f; light.enabled = false;
                    light.shadows = LightShadows.None;
                    var nl = go.AddComponent<MapNightLight>();
                    nl.MaxIntensity = 5.0f;
                }
                PrefabUtility.SaveAsPrefabAsset(root, StreetLampsPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
