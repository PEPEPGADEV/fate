using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Procedurally generates native Unity stair flights for planned high-ground passages in Fuyuki,
    /// carves Relief terrain chunks underneath so grass never clips through steps, and updates
    /// Relief.prefab and Trees.prefab.
    /// </summary>
    public static class FuyukiStairsBuilder
    {
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string RiverPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/River.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string ReliefMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/Relief_meshes.asset";
        public const string AddedStairsMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiAddedStairs_meshes.asset";
        public const string OrigReliefCachePath = "Temp/FuyukiReliefOrigPos.bin";

        const string StepsMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_077.mat";
        const string KerbsMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string NosingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_080.mat";

        const float TargetStepRise = 0.061f;
        const float NoseDepth = 0.035f;
        const float NoseUp = 0.0025f;
        const float NoseDrop = 0.014f;
        const float KerbWidth = 0.14f;
        const float KerbUp = 0.055f;
        const float KerbSink = 0.32f;
        const float TopOverrun = 0.45f;
        const float FirstRiserSink = 0.25f;
        const float CarveDepthBelowWalk = 0.36f;
        const float CarveSideMargin = 0.35f;
        const float CarveFeatherWidth = 0.85f;
        const float CarveEndMargin = 0.45f;

        public struct StairFlightSpec
        {
            public string Name;
            public Vector2 BottomXZ;
            public Vector2 TopXZ;
            public float LowY;
            public float HighY;
            public float Width;
            public int PavingStyle; // Preferred ground style for FuyukiGroundBaker landings

            public Vector2 Dir => (TopXZ - BottomXZ).normalized;
            public float Length => Vector2.Distance(BottomXZ, TopXZ);
        }

        public static readonly StairFlightSpec[] Flights =
        {
            new StairFlightSpec
            {
                Name = "Stair_01_ChurchWest",
                BottomXZ = new Vector2(63.40f, -1.40f),
                TopXZ = new Vector2(67.44f, -1.40f),
                LowY = 2.56f, HighY = 3.84f, Width = 4.2f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_02_ChurchSouth",
                BottomXZ = new Vector2(70.30f, -8.20f),
                TopXZ = new Vector2(70.30f, -5.00f),
                LowY = 2.56f, HighY = 3.84f, Width = 3.4f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_03_ChurchNorth",
                BottomXZ = new Vector2(73.80f, 10.28f),
                TopXZ = new Vector2(73.80f, 7.28f),
                LowY = 2.56f, HighY = 3.84f, Width = 3.0f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_04_NEBridgeEast",
                BottomXZ = new Vector2(21.7f, 49.2f),
                TopXZ = new Vector2(24.9f, 49.2f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.6f, PavingStyle = 0,
            },
            new StairFlightSpec
            {
                Name = "Stair_05_NEHarbor",
                BottomXZ = new Vector2(26.2f, 62.6f),
                TopXZ = new Vector2(28.8f, 60.0f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.6f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_08a_SouthRiverWestSouth",
                BottomXZ = new Vector2(-4.56f, -5.68f),
                TopXZ = new Vector2(-7.44f, -5.68f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.52f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_08b_SouthRiverWestNorth",
                BottomXZ = new Vector2(-4.56f, 10.64f),
                TopXZ = new Vector2(-7.44f, 10.64f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.52f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_09_SouthRiverEastSouth",
                BottomXZ = new Vector2(17.52f, -5.68f),
                TopXZ = new Vector2(20.40f, -5.68f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.52f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_09b_SouthRiverEastNorth",
                BottomXZ = new Vector2(17.52f, 10.64f),
                TopXZ = new Vector2(20.40f, 10.64f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.52f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_12a_SouthRiverWaterWS",
                BottomXZ = new Vector2(-0.08f, -5.68f),
                TopXZ = new Vector2(-2.64f, -5.68f),
                LowY = 0.00f, HighY = 1.28f, Width = 3.52f, PavingStyle = 1,
            },
            new StairFlightSpec
            {
                Name = "Stair_12b_SouthRiverWaterWN",
                BottomXZ = new Vector2(-0.08f, 10.64f),
                TopXZ = new Vector2(-2.64f, 10.64f),
                LowY = 0.00f, HighY = 1.28f, Width = 3.52f, PavingStyle = 1,
            },
            new StairFlightSpec
            {
                Name = "Stair_12c_SouthRiverWaterES",
                BottomXZ = new Vector2(13.04f, -5.68f),
                TopXZ = new Vector2(15.60f, -5.68f),
                LowY = 0.00f, HighY = 1.28f, Width = 3.52f, PavingStyle = 1,
            },
            new StairFlightSpec
            {
                Name = "Stair_12d_SouthRiverWaterEN",
                BottomXZ = new Vector2(13.04f, 10.64f),
                TopXZ = new Vector2(15.60f, 10.64f),
                LowY = 0.00f, HighY = 1.28f, Width = 3.52f, PavingStyle = 1,
            },
            new StairFlightSpec
            {
                Name = "Stair_10_SchoolBack",
                BottomXZ = new Vector2(-60.40f, 22.48f),
                TopXZ = new Vector2(-60.40f, 19.60f),
                LowY = 2.56f, HighY = 3.84f, Width = 2.88f, PavingStyle = 0,
            },
            // Created by ChatGPT/Codex.
            new StairFlightSpec
            {
                Name = "Stair_13_SchoolWestPark",
                BottomXZ = new Vector2(-68.72f, 9.84f),
                TopXZ = new Vector2(-65.84f, 9.84f),
                LowY = 2.56f, HighY = 3.84f, Width = 2.88f, PavingStyle = 0,
            },
            // Created by ChatGPT/Codex.
            new StairFlightSpec
            {
                Name = "Stair_14a_RyuudouEastLower",
                BottomXZ = new Vector2(-63.28f, 24.08f), TopXZ = new Vector2(-67.76f, 24.08f),
                LowY = 2.56f, HighY = 5.12f, Width = 4.48f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_14b_RyuudouEastUpper",
                BottomXZ = new Vector2(-69.04f, 24.08f), TopXZ = new Vector2(-73.20f, 24.08f),
                LowY = 5.12f, HighY = 7.68f, Width = 4.48f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_15a_RyuudouNorthUpper",
                BottomXZ = new Vector2(-77.36f, 38.16f), TopXZ = new Vector2(-77.36f, 34.00f),
                LowY = 5.12f, HighY = 7.68f, Width = 3.52f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_15b_RyuudouNorthLower",
                BottomXZ = new Vector2(-77.36f, 43.92f), TopXZ = new Vector2(-77.36f, 39.76f),
                LowY = 2.56f, HighY = 5.12f, Width = 3.52f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_16_NWEmiyaGrove",
                BottomXZ = new Vector2(-73.20f, 45.52f), TopXZ = new Vector2(-73.20f, 49.68f),
                LowY = 2.56f, HighY = 5.12f, Width = 1.92f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_11_NWMidTerrace",
                BottomXZ = new Vector2(-42.30f, 48.70f),
                TopXZ = new Vector2(-39.30f, 48.70f),
                LowY = 2.56f, HighY = 3.84f, Width = 3.0f, PavingStyle = 3,
            },
        };

        sealed class MeshBuilder
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> norms = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(normal); norms.Add(normal); norms.Add(normal);
                uvs.Add(ComputeUV(a, normal));
                uvs.Add(ComputeUV(b, normal));
                uvs.Add(ComputeUV(c, normal));

                // Ensure Unity clockwise winding when viewed against `normal`
                Vector3 cross = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(cross, normal) < 0f)
                {
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                }
                else
                {
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                }
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                AddTri(a, b, c, normal);
                AddTri(a, c, d, normal);
            }

            static Vector2 ComputeUV(Vector3 p, Vector3 n)
            {
                if (Mathf.Abs(n.y) > 0.5f)
                    return new Vector2(p.x * 0.5f, p.z * 0.5f);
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

        [MenuItem("Fbt/Map/Rebuild Added Stairs")]
        public static void RebuildAll()
        {
            var stepsMat = AssetDatabase.LoadAssetAtPath<Material>(StepsMatPath);
            var kerbsMat = AssetDatabase.LoadAssetAtPath<Material>(KerbsMatPath);
            var nosingMat = AssetDatabase.LoadAssetAtPath<Material>(NosingMatPath);
            if (stepsMat == null || kerbsMat == null || nosingMat == null)
            {
                Debug.LogError("FuyukiStairsBuilder: missing lit_077/lit_079/lit_080 materials.");
                return;
            }

            var stepsMb = new MeshBuilder();
            var nosingMb = new MeshBuilder();
            var kerbsMb = new MeshBuilder();

            foreach (var f in Flights)
                BuildFlight(f, stepsMb, nosingMb, kerbsMb);

            var stepsMesh = stepsMb.ToMesh("added_steps");
            var nosingMesh = nosingMb.ToMesh("added_nosing");
            var kerbsMesh = kerbsMb.ToMesh("added_kerbs");

            SaveMeshLibrary(AddedStairsMeshesPath, stepsMesh, nosingMesh, kerbsMesh);
            CarveReliefUnderFlights();
            ClearBlockingParkTrees();
            WireReliefPrefab(stepsMesh, nosingMesh, kerbsMesh, stepsMat, nosingMat, kerbsMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"FuyukiStairsBuilder: rebuilt {Flights.Length} stair flights and carved relief.");
        }

        static void BuildFlight(StairFlightSpec f, MeshBuilder stepsMb, MeshBuilder nosingMb, MeshBuilder kerbsMb)
        {
            Vector2 dir = f.Dir;
            Vector2 right = new Vector2(dir.y, -dir.x); // perp in XZ
            float len = f.Length;
            float halfW = f.Width * 0.5f;

            int count = Mathf.Max(4, Mathf.RoundToInt(Mathf.Abs(f.HighY - f.LowY) / TargetStepRise));
            float rise = (f.HighY - f.LowY) / count;
            float tread = len / count;

            Vector3 upN = Vector3.up;
            Vector3 backN = new Vector3(-dir.x, 0f, -dir.y);
            Vector3 fwdN = new Vector3(dir.x, 0f, dir.y);
            Vector3 leftN = new Vector3(-right.x, 0f, -right.y);
            Vector3 rightN = new Vector3(right.x, 0f, right.y);

            Vector3 Pt(float s, float t, float y)
            {
                Vector2 xz = f.BottomXZ + dir * s + right * t;
                return new Vector3(xz.x, y, xz.y);
            }

            bool flushTop = IsFlushTopFlight(f.Name);
            float overrun = flushTop ? 0.0f : TopOverrun;

            for (int k = 1; k <= count; k++)
            {
                float s0 = (k - 1) * tread;
                float s1 = k < count ? k * tread : len + overrun;
                float yTop = f.LowY + k * rise - (flushTop && k == count ? 0.002f : 0f);
                float yBot = f.LowY + (k - 1) * rise - (k == 1 ? FirstRiserSink : 0.02f);

                // Tread
                stepsMb.AddQuad(
                    Pt(s0, -halfW, yTop),
                    Pt(s1, -halfW, yTop),
                    Pt(s1, halfW, yTop),
                    Pt(s0, halfW, yTop),
                    upN);

                // Riser
                stepsMb.AddQuad(
                    Pt(s0, -halfW, yBot),
                    Pt(s0, halfW, yBot),
                    Pt(s0, halfW, yTop),
                    Pt(s0, -halfW, yTop),
                    backN);

                // Bright nosing lip
                float nEnd = Mathf.Min(s0 + NoseDepth, s1);
                float yNose = yTop + NoseUp;
                nosingMb.AddQuad(
                    Pt(s0, -halfW, yNose),
                    Pt(nEnd, -halfW, yNose),
                    Pt(nEnd, halfW, yNose),
                    Pt(s0, halfW, yNose),
                    upN);
                nosingMb.AddQuad(
                    Pt(s0 - 0.002f, -halfW, yTop - NoseDrop),
                    Pt(s0 - 0.002f, halfW, yTop - NoseDrop),
                    Pt(s0 - 0.002f, halfW, yNose),
                    Pt(s0 - 0.002f, -halfW, yNose),
                    backN);
            }

            // Left & right sloped kerbs
            float ks0 = -0.05f;
            float ks1 = len + overrun;
            float kyTop0 = f.LowY + rise * 0.5f + KerbUp;
            float kyTop1 = f.HighY + KerbUp;
            float kyBot0 = f.LowY - KerbSink;
            float kyBot1 = f.HighY - KerbSink;

            BuildKerbSide(kerbsMb, Pt, -halfW, -halfW - KerbWidth, ks0, ks1, kyTop0, kyTop1, kyBot0, kyBot1, rightN, leftN, backN, fwdN, upN);
            BuildKerbSide(kerbsMb, Pt, halfW + KerbWidth, halfW, ks0, ks1, kyTop0, kyTop1, kyBot0, kyBot1, rightN, leftN, backN, fwdN, upN);
        }

        static void BuildKerbSide(
            MeshBuilder mb,
            Func<float, float, float, Vector3> pt,
            float tInner, float tOuter,
            float s0, float s1,
            float yt0, float yt1, float yb0, float yb1,
            Vector3 posTNormal, Vector3 negTNormal,
            Vector3 backN, Vector3 fwdN, Vector3 upN)
        {
            float tMin = Mathf.Min(tInner, tOuter);
            float tMax = Mathf.Max(tInner, tOuter);

            // Sloped top
            Vector3 slopeDir = (pt(s1, tMin, yt1) - pt(s0, tMin, yt0)).normalized;
            Vector3 topN = Vector3.Cross(pt(s0, tMax, yt0) - pt(s0, tMin, yt0), slopeDir).normalized;
            if (topN.y < 0f) topN = -topN;

            mb.AddQuad(pt(s0, tMin, yt0), pt(s1, tMin, yt1), pt(s1, tMax, yt1), pt(s0, tMax, yt0), topN);
            // Outer & inner vertical faces
            mb.AddQuad(pt(s0, tMin, yb0), pt(s1, tMin, yb1), pt(s1, tMin, yt1), pt(s0, tMin, yt0), negTNormal);
            mb.AddQuad(pt(s0, tMax, yb0), pt(s0, tMax, yt0), pt(s1, tMax, yt1), pt(s1, tMax, yb1), posTNormal);
            // Front & back caps
            mb.AddQuad(pt(s0, tMin, yb0), pt(s0, tMax, yb0), pt(s0, tMax, yt0), pt(s0, tMin, yt0), backN);
            mb.AddQuad(pt(s1, tMin, yb1), pt(s1, tMin, yt1), pt(s1, tMax, yt1), pt(s1, tMax, yb1), fwdN);
            // Quiet compiler warning for unused upN if not needed
            _ = upN;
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

        static void CarveReliefUnderFlights()
        {
            var reliefMeshes = new List<(string key, Mesh mesh)>();
            var seen = new HashSet<Mesh>();
            var reliefRoot = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var mf in reliefRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.gameObject.name.StartsWith("relief_", StringComparison.Ordinal)) continue;
                    if (mf.sharedMesh != null && seen.Add(mf.sharedMesh))
                        reliefMeshes.Add((mf.gameObject.name, mf.sharedMesh));
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(reliefRoot);
            }
            reliefMeshes.Sort((a, b) => string.CompareOrdinal(a.key, b.key));

            var origVertsByMesh = LoadOrCaptureBaselineVertices(reliefMeshes);
            var nativeLandings = CollectNativeParkStairTopLandings();

            foreach (var (key, mesh) in reliefMeshes)
            {
                if (!origVertsByMesh.TryGetValue(key, out var origVerts)) continue;
                var verts = (Vector3[])origVerts.Clone();
                bool modified = false;

                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 v = verts[i];
                    float targetY = v.y;
                    FuyukiNWTerracesBuilder.ApplyReliefHeightShaping(v.x, v.z, ref targetY);
                    FuyukiChurchRedesignBuilder.ApplyReliefHeightShaping(v.x, v.z, ref targetY);
                    FuyukiSouthRiverBuilder.ApplyReliefHeightShaping(v.x, v.z, ref targetY);
                    // Created by ChatGPT/Codex.
                    FuyukiSWParkBuilder.ApplySchoolAndSWHeightShaping(v.x, v.z, ref targetY);
                    FuyukiRyuudouBuilder.ApplyReliefHeightShaping(v.x, v.z, ref targetY);
                    foreach (var f in Flights)
                    {
                        if (TrySampleCarveY(f, v.x, v.z, targetY, out float carvedY) && carvedY < targetY)
                        {
                            targetY = carvedY;
                        }
                    }
                    FuyukiNWTerracesBuilder.PostCarveClamp(v.x, v.z, ref targetY);
                    FuyukiChurchRedesignBuilder.PostCarveClamp(v.x, v.z, ref targetY);
                    FuyukiSouthRiverBuilder.PostCarveClamp(v.x, v.z, ref targetY);
                    FuyukiSWParkBuilder.PostCarveSchoolAndSWClamp(v.x, v.z, ref targetY);
                    FuyukiRyuudouBuilder.PostCarveClamp(v.x, v.z, ref targetY);
                    foreach (var landing in nativeLandings)
                    {
                        if (TryLiftNativeStairTopDish(landing, v.x, v.z, targetY, out float liftedY) && liftedY > targetY)
                            targetY = liftedY;
                    }

                    if (Mathf.Abs(targetY - v.y) > 0.0005f)
                    {
                        verts[i] = new Vector3(v.x, targetY, v.z);
                        modified = true;
                    }
                }

                if (modified)
                {
                    mesh.vertices = verts;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    EditorUtility.SetDirty(mesh);
                }
            }
        }

        struct NativeParkLanding
        {
            public Vector2 UpDir;
            public Vector2 Right;
            public float TopEdgeS;
            public float LatCenter;
            public float HalfWidth;
        }

        static List<NativeParkLanding> CollectNativeParkStairTopLandings()
        {
            var result = new List<NativeParkLanding>();
            var riverRoot = PrefabUtility.LoadPrefabContents(RiverPrefabPath);
            try
            {
                MeshFilter banksMf = null;
                foreach (var mf in riverRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.gameObject.name == "jp_river_banks")
                    {
                        banksMf = mf;
                        break;
                    }
                }
                if (banksMf == null || banksMf.sharedMesh == null || banksMf.sharedMesh.subMeshCount <= 11)
                    return result;

                var mesh = banksMf.sharedMesh;
                var verts = mesh.vertices;
                var xf = banksMf.transform.localToWorldMatrix;
                var tris = mesh.GetTriangles(11);

                var triVerts = new List<Vector3[]>();
                var boxes = new List<(Rect box, List<Vector3> pts)>();
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = xf.MultiplyPoint3x4(verts[tris[t]]);
                    Vector3 b = xf.MultiplyPoint3x4(verts[tris[t + 1]]);
                    Vector3 c = xf.MultiplyPoint3x4(verts[tris[t + 2]]);
                    Rect r = Rect.MinMaxRect(
                        Mathf.Min(a.x, Mathf.Min(b.x, c.x)),
                        Mathf.Min(a.z, Mathf.Min(b.z, c.z)),
                        Mathf.Max(a.x, Mathf.Max(b.x, c.x)),
                        Mathf.Max(a.z, Mathf.Max(b.z, c.z)));
                    boxes.Add((r, new List<Vector3> { a, b, c }));
                }

                const float MergeGap = 0.8f;
                bool merged = true;
                while (merged)
                {
                    merged = false;
                    for (int i = 0; i < boxes.Count; i++)
                    {
                        Rect ri = boxes[i].box;
                        Rect riPad = Rect.MinMaxRect(ri.xMin - MergeGap, ri.yMin - MergeGap, ri.xMax + MergeGap, ri.yMax + MergeGap);
                        for (int j = i + 1; j < boxes.Count; j++)
                        {
                            if (!riPad.Overlaps(boxes[j].box)) continue;
                            Rect rj = boxes[j].box;
                            Rect comb = Rect.MinMaxRect(
                                Mathf.Min(ri.xMin, rj.xMin),
                                Mathf.Min(ri.yMin, rj.yMin),
                                Mathf.Max(ri.xMax, rj.xMax),
                                Mathf.Max(ri.yMax, rj.yMax));
                            boxes[i].pts.AddRange(boxes[j].pts);
                            boxes[i] = (comb, boxes[i].pts);
                            boxes.RemoveAt(j);
                            merged = true;
                            break;
                        }
                        if (merged) break;
                    }
                }

                foreach (var (_, pts) in boxes)
                {
                    Vector2 topSum = Vector2.zero, botSum = Vector2.zero;
                    int topCnt = 0, botCnt = 0;
                    foreach (var p in pts)
                    {
                        if (p.y > 2.30f) { topSum += new Vector2(p.x, p.z); topCnt++; }
                        else if (p.y < 1.60f) { botSum += new Vector2(p.x, p.z); botCnt++; }
                    }
                    if (topCnt == 0 || botCnt == 0) continue;

                    Vector2 rawDir = (topSum / topCnt) - (botSum / botCnt);
                    Vector2 upDir = Mathf.Abs(rawDir.x) >= Mathf.Abs(rawDir.y)
                        ? new Vector2(Mathf.Sign(rawDir.x), 0f)
                        : new Vector2(0f, Mathf.Sign(rawDir.y));
                    Vector2 right = new Vector2(upDir.y, -upDir.x);

                    float topEdgeS = float.MinValue;
                    float minT = float.MaxValue, maxT = float.MinValue;
                    foreach (var p in pts)
                    {
                        Vector2 xz = new Vector2(p.x, p.z);
                        float s = Vector2.Dot(xz, upDir);
                        float t = Vector2.Dot(xz, right);
                        if (s > topEdgeS) topEdgeS = s;
                        if (t < minT) minT = t;
                        if (t > maxT) maxT = t;
                    }

                    result.Add(new NativeParkLanding
                    {
                        UpDir = upDir,
                        Right = right,
                        TopEdgeS = topEdgeS,
                        LatCenter = (minT + maxT) * 0.5f,
                        HalfWidth = (maxT - minT) * 0.5f,
                    });
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(riverRoot);
            }
            return result;
        }

        static bool TryLiftNativeStairTopDish(in NativeParkLanding l, float wx, float wz, float curY, out float liftedY)
        {
            liftedY = curY;
            if (curY < 1.75f || curY >= 2.56f) return false;

            Vector2 xz = new Vector2(wx, wz);
            float s = Vector2.Dot(xz, l.UpDir) - l.TopEdgeS;
            float t = Mathf.Abs(Vector2.Dot(xz, l.Right) - l.LatCenter);

            const float MinS = -0.30f, MaxS = 3.40f;
            const float FeatherOut = 0.90f, FeatherBack = 0.25f;
            float coreLat = l.HalfWidth + 1.40f;

            if (s < MinS - FeatherBack || s > MaxS + FeatherOut || t > coreLat + FeatherOut)
                return false;

            float sWeight = 1f;
            if (s < MinS) sWeight = Mathf.SmoothStep(0f, 1f, (s - (MinS - FeatherBack)) / FeatherBack);
            else if (s > MaxS) sWeight = 1f - Mathf.SmoothStep(0f, 1f, (s - MaxS) / FeatherOut);

            float tWeight = t <= coreLat ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - coreLat) / FeatherOut);
            float w = sWeight * tWeight;
            if (w <= 0.001f) return false;

            liftedY = Mathf.Lerp(curY, 2.56f, w);
            return true;
        }

        static bool IsFlushTopFlight(string name) =>
            name.StartsWith("Stair_01", StringComparison.Ordinal)
            || name.StartsWith("Stair_02", StringComparison.Ordinal)
            || name.StartsWith("Stair_03", StringComparison.Ordinal)
            || name.StartsWith("Stair_08", StringComparison.Ordinal)
            || name.StartsWith("Stair_09", StringComparison.Ordinal)
            || name.StartsWith("Stair_10", StringComparison.Ordinal)
            || name.StartsWith("Stair_11", StringComparison.Ordinal)
            || name.StartsWith("Stair_12", StringComparison.Ordinal)
            || name.StartsWith("Stair_13", StringComparison.Ordinal)
            || name.StartsWith("Stair_14", StringComparison.Ordinal)
            || name.StartsWith("Stair_15", StringComparison.Ordinal)
            || name.StartsWith("Stair_16", StringComparison.Ordinal);

        static bool TrySampleCarveY(StairFlightSpec f, float wx, float wz, float origY, out float carvedY)
        {
            carvedY = origY;
            Vector2 dir = f.Dir;
            Vector2 right = new Vector2(dir.y, -dir.x);
            Vector2 rel = new Vector2(wx - f.BottomXZ.x, wz - f.BottomXZ.y);
            float s = Vector2.Dot(rel, dir);
            float t = Mathf.Abs(Vector2.Dot(rel, right));

            float len = f.Length;
            float topEnd = len + (IsFlushTopFlight(f.Name) ? 0f : TopOverrun);
            if (s < -CarveEndMargin || s > topEnd + CarveEndMargin)
                return false;

            float halfW = f.Width * 0.5f + KerbWidth + CarveSideMargin;
            if (t > halfW + CarveFeatherWidth)
                return false;

            float frac = Mathf.Clamp01(s / len);
            float walkY = Mathf.Lerp(f.LowY, f.HighY, frac);
            float depressedY = s < 0f ? f.LowY : (s > topEnd ? f.HighY : walkY - CarveDepthBelowWalk);
            if (depressedY >= origY)
                return false;

            float latBlend = t <= halfW ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - halfW) / CarveFeatherWidth);
            float endBlend = 1f;
            if (s < 0f) endBlend = 1f - Mathf.SmoothStep(0f, 1f, -s / CarveEndMargin);
            else if (s > topEnd) endBlend = 1f - Mathf.SmoothStep(0f, 1f, (s - topEnd) / CarveEndMargin);

            float w = latBlend * endBlend;
            carvedY = Mathf.Lerp(origY, depressedY, w);
            return w > 0.001f;
        }

        static Dictionary<string, Vector3[]> LoadOrCaptureBaselineVertices(List<(string key, Mesh mesh)> meshes)
        {
            var dict = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);
            if (File.Exists(OrigReliefCachePath))
            {
                using var br = new BinaryReader(File.OpenRead(OrigReliefCachePath));
                int count = br.ReadInt32();
                if (count == meshes.Count && count > 0)
                {
                    bool valid = true;
                    for (int i = 0; i < count; i++)
                    {
                        string name = br.ReadString();
                        int vCount = br.ReadInt32();
                        var arr = new Vector3[vCount];
                        for (int k = 0; k < vCount; k++)
                            arr[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        if (name != meshes[i].key || vCount != meshes[i].mesh.vertexCount) valid = false;
                        dict[name] = arr;
                    }
                    if (valid) return dict;
                    dict.Clear();
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OrigReliefCachePath) ?? "Temp");
            using var bw = new BinaryWriter(File.Create(OrigReliefCachePath));
            bw.Write(meshes.Count);
            foreach (var (key, m) in meshes)
            {
                var v = m.vertices;
                dict[key] = v;
                bw.Write(key);
                bw.Write(v.Length);
                for (int k = 0; k < v.Length; k++)
                {
                    bw.Write(v[k].x);
                    bw.Write(v[k].y);
                    bw.Write(v[k].z);
                }
            }
            return dict;
        }

        static void ClearBlockingParkTrees()
        {
            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                int disabled = 0;
                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    var p = tr.transform.position;
                    // Clear only trees sitting inside Stair_07_ParkNorth (X in [-17.8, -13.2], Z in [64.5, 72.5])
                    if (p.x >= -17.8f && p.x <= -13.2f && p.z >= 64.5f && p.z <= 72.5f)
                    {
                        if (tr.gameObject.activeSelf)
                        {
                            tr.gameObject.SetActive(false);
                            disabled++;
                        }
                    }
                }
                if (disabled > 0)
                    PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
                Debug.Log($"FuyukiStairsBuilder: cleared {disabled} blocking sakura trees on Stair_07_ParkNorth.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireReliefPrefab(
            Mesh stepsMesh, Mesh nosingMesh, Mesh kerbsMesh,
            Material stepsMat, Material nosingMat, Material kerbsMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                var fuyukiRelief = root.transform.Find("FuyukiRelief") ?? root.transform;
                var old = fuyukiRelief.Find("AddedStairs");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var container = new GameObject("AddedStairs");
                container.transform.SetParent(fuyukiRelief, false);

                CreateMeshNode(container.transform, "AddedStairs_Steps", stepsMesh, stepsMat, MapSurfaceKind.WalkableGround);
                CreateMeshNode(container.transform, "AddedStairs_Nosing", nosingMesh, nosingMat, MapSurfaceKind.Ignored);
                CreateMeshNode(container.transform, "AddedStairs_Kerbs", kerbsMesh, kerbsMat, MapSurfaceKind.Ignored);

                PrefabUtility.SaveAsPrefabAsset(root, ReliefPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void CreateMeshNode(Transform parent, string name, Mesh mesh, Material mat, MapSurfaceKind roleKind)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            var role = go.AddComponent<MapSurfaceRole>();
            role.Role = roleKind;
        }
    }
}
