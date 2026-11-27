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
    /// wrought-iron lanterns with night lights, and two framing sakura trees.
    /// </summary>
    public static class FuyukiSWParkBuilder
    {
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string SWParkMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiSWPark_meshes.asset";

        const string WallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string GothicStoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string ParkWoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";
        const string SakuraPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_02.prefab";

        const float ParkY = 2.56f;

        // Trim box for combined Dota foliage meshes overlapping the SW south pocket
        const float TrimMinX = -63.5f;
        const float TrimMaxX = -45.5f;
        const float TrimMinZ = -18.5f;
        const float TrimMaxZ = -10.0f;

        static readonly string[] PropsToDisable =
        {
            "m_creep_camps001_75_-2_-1",
            "m_wood_001a_120_-2_-1",
            "o_harincity_0_45",
        };

        static readonly string[] FoliageToTrim =
        {
            "m_bush_ti10_01_68_-2_-1",
            "m_bush_ti10_01_fade_125_-2_-1",
            "m_bush_journey_01_66_-2_-1",
            "m_plants_journey_001_94_-2_-1",
            "m_journey_ivy001_85_-2_-1",
        };

        sealed class MeshGen
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> norms = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void AddBox(Vector3 center, Vector3 size, float yawDeg = 0f)
            {
                Vector3 h = size * 0.5f;
                Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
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

            public void AddPitchedRoof(Vector3 baseCenter, float widthX, float depthZ, float eaveH, float ridgeH, float yawDeg = 0f)
            {
                Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
                float hx = widthX * 0.5f, hz = depthZ * 0.5f;
                Vector3 Tf(Vector3 l) => baseCenter + rot * l;

                Vector3 fl = Tf(new Vector3(-hx, eaveH, hz));
                Vector3 fr = Tf(new Vector3(hx, eaveH, hz));
                Vector3 bl = Tf(new Vector3(-hx, eaveH, -hz));
                Vector3 br = Tf(new Vector3(hx, eaveH, -hz));
                Vector3 rf = Tf(new Vector3(0f, ridgeH, hz));
                Vector3 rb = Tf(new Vector3(0f, ridgeH, -hz));

                Vector3 nL = Vector3.Cross(rb - fl, rf - fl).normalized;
                if (nL.y < 0f) nL = -nL;
                AddQuad(fl, bl, rb, rf, nL);

                Vector3 nR = Vector3.Cross(fr - br, rb - br).normalized;
                if (nR.y < 0f) nR = -nR;
                AddQuad(br, fr, rf, rb, nR);

                AddTri(fl, rf, fr, rot * Vector3.forward);
                AddTri(br, rb, bl, rot * Vector3.back);
                AddQuad(bl, fl, fr, br, Vector3.down);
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

        [MenuItem("Fbt/Map/Rebuild SW Pocket Park")]
        public static void RebuildAll()
        {
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath);
            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>(GothicStoneMatPath);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            var woodMat = EnsureWoodMaterial();

            if (wallMat == null || copingMat == null || ironMat == null || stoneMat == null || glowMat == null)
            {
                Debug.LogError("FuyukiSWParkBuilder: missing base materials. Run FuyukiChurchRedesignBuilder first.");
                return;
            }

            var wallGen = new MeshGen();
            var copingGen = new MeshGen();
            var ironGen = new MeshGen();
            var stoneGen = new MeshGen();
            var woodGen = new MeshGen();
            var kioskGen = new MeshGen();
            var lanternFrameGen = new MeshGen();
            var lanternGlowGen = new MeshGen();

            // 1. South overlook balustrade (Z = -15.6, X in [-60.8, -46.8])
            BuildSouthBalustrade(wallGen, copingGen, ironGen, new Vector3(-60.8f, ParkY, -15.6f), new Vector3(-46.8f, ParkY, -15.6f));

            // 2. Corner low stone planter curbs (around the two framing sakura trees)
            BuildPlanterCurb(stoneGen, new Vector3(-60.2f, ParkY, -14.7f), 1.75f, 1.55f, 0.30f);
            BuildPlanterCurb(stoneGen, new Vector3(-47.4f, ParkY, -14.7f), 1.75f, 1.55f, 0.30f);

            // 3. Two wooden park benches facing North toward the road & school
            BuildBench(stoneGen, woodGen, new Vector3(-56.6f, ParkY, -14.5f), yawDeg: 0f);
            BuildBench(stoneGen, woodGen, new Vector3(-51.4f, ParkY, -14.5f), yawDeg: 0f);

            // 4. Japanese wooden notice board / kiosk on the east border (facing West)
            BuildNoticeKiosk(kioskGen, stoneGen, new Vector3(-47.3f, ParkY, -12.3f));

            // 5. Two wrought-iron lanterns flanking the balustrade
            var lanternPositions = new[]
            {
                new Vector3(-59.0f, ParkY, -15.35f),
                new Vector3(-48.6f, ParkY, -15.35f),
            };
            foreach (var lp in lanternPositions)
                BuildLanternPost(lanternFrameGen, lanternGlowGen, lp);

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
            };

            // 6. Clean up ArenaBase.prefab & trim combined Dota foliage meshes
            var trimmedMeshes = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var propName in PropsToDisable)
                {
                    var t = root.transform.Find(propName);
                    if (t != null) t.gameObject.SetActive(false);
                }

                // Restore original ArenaBase_meshes references before re-trimming so re-runs stay idempotent
                var arenaLib = LoadArenaBaseMeshLookup();
                foreach (var foliageName in FoliageToTrim)
                {
                    var t = root.transform.Find(foliageName);
                    if (t == null) continue;
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf == null) continue;

                    Mesh sourceMesh = arenaLib.TryGetValue(foliageName, out var orig) ? orig : mf.sharedMesh;
                    if (sourceMesh == null || !sourceMesh.isReadable) continue;

                    var trimmed = TrimMeshOutsideBox(sourceMesh, foliageName + "_sw_trimmed");
                    trimmedMeshes[foliageName] = trimmed;
                    parkMeshes.Add(trimmed);
                }

                SaveMeshLibrary(SWParkMeshesPath, parkMeshes.ToArray());

                foreach (var kv in trimmedMeshes)
                {
                    var t = root.transform.Find(kv.Key);
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf))
                        mf.sharedMesh = kv.Value;
                }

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
                AddNode(container.transform, "SWParkLanternFrames", parkMeshes[6], ironMat, MapSurfaceKind.Ignored, false);
                AddNode(container.transform, "SWParkLanternGlow", parkMeshes[7], glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            UpdateParkTrees();
            UpdateParkLights(lanternPositions);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiSWParkBuilder: rebuilt Miyama SW pocket park and trimmed glitchy SW foliage.");
        }

        static Dictionary<string, Mesh> LoadArenaBaseMeshLookup()
        {
            var dict = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var all = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset");
            foreach (var obj in all)
            {
                if (obj is Mesh m)
                    dict[m.name] = m;
            }
            return dict;
        }

        static Mesh TrimMeshOutsideBox(Mesh src, string newName)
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
                    Vector3 a = verts[tris[t]];
                    Vector3 b = verts[tris[t + 1]];
                    Vector3 c = verts[tris[t + 2]];
                    Vector3 center = (a + b + c) * (1f / 3f);
                    if (center.x >= TrimMinX && center.x <= TrimMaxX && center.z >= TrimMinZ && center.z <= TrimMaxZ)
                        continue;
                    kept.Add(tris[t]);
                    kept.Add(tris[t + 1]);
                    kept.Add(tris[t + 2]);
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

            int segs = 4;
            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.50f, new Vector3(0.42f, 1.00f, 0.42f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.05f, new Vector3(0.52f, 0.10f, 0.52f), yaw);
            }

            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.21f);
                Vector3 p1 = from + dir * ((s + 1) * segLen - 0.21f);
                float span = Vector3.Distance(p0, p1);
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.62f, new Vector3(0.05f, 0.05f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 0.96f, new Vector3(0.05f, 0.05f, span), yaw);

                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.26f));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    ironGen.AddBox(pk + Vector3.up * 0.74f, new Vector3(0.03f, 0.48f, 0.03f), yaw);
                }
            }
        }

        static void BuildPlanterCurb(MeshGen stoneGen, Vector3 center, float sizeX, float sizeZ, float h)
        {
            float t = 0.16f;
            float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
            stoneGen.AddBox(center + new Vector3(0f, h * 0.5f, hz - t * 0.5f), new Vector3(sizeX, h, t));
            stoneGen.AddBox(center + new Vector3(0f, h * 0.5f, -hz + t * 0.5f), new Vector3(sizeX, h, t));
            stoneGen.AddBox(center + new Vector3(-hx + t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, sizeZ - t * 2f));
            stoneGen.AddBox(center + new Vector3(hx - t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, sizeZ - t * 2f));
        }

        static void BuildBench(MeshGen stoneGen, MeshGen woodGen, Vector3 pos, float yawDeg)
        {
            // Stone legs
            stoneGen.AddBox(pos + new Vector3(-0.75f, 0.20f, 0f), new Vector3(0.18f, 0.40f, 0.52f), yawDeg);
            stoneGen.AddBox(pos + new Vector3(0.75f, 0.20f, 0f), new Vector3(0.18f, 0.40f, 0.52f), yawDeg);
            // Wooden seat slats & backrest (facing +Z North)
            woodGen.AddBox(pos + new Vector3(0f, 0.43f, 0.04f), new Vector3(1.95f, 0.07f, 0.52f), yawDeg);
            woodGen.AddBox(pos + new Vector3(0f, 0.74f, -0.22f), new Vector3(1.95f, 0.34f, 0.07f), yawDeg);
            // Backrest posts
            stoneGen.AddBox(pos + new Vector3(-0.78f, 0.58f, -0.22f), new Vector3(0.08f, 0.38f, 0.08f), yawDeg);
            stoneGen.AddBox(pos + new Vector3(0.78f, 0.58f, -0.22f), new Vector3(0.08f, 0.38f, 0.08f), yawDeg);
        }

        static void BuildNoticeKiosk(MeshGen woodGen, MeshGen stoneGen, Vector3 pos)
        {
            // Oriented facing West (-X), ridge along Z
            stoneGen.AddBox(pos + new Vector3(0f, 0.14f, -0.78f), new Vector3(0.24f, 0.28f, 0.24f));
            stoneGen.AddBox(pos + new Vector3(0f, 0.14f, 0.78f), new Vector3(0.24f, 0.28f, 0.24f));
            woodGen.AddBox(pos + new Vector3(0f, 1.15f, -0.78f), new Vector3(0.14f, 1.95f, 0.14f));
            woodGen.AddBox(pos + new Vector3(0f, 1.15f, 0.78f), new Vector3(0.14f, 1.95f, 0.14f));
            woodGen.AddBox(pos + new Vector3(0f, 1.40f, 0f), new Vector3(0.10f, 0.96f, 1.48f));
            woodGen.AddPitchedRoof(pos, widthX: 0.78f, depthZ: 1.96f, eaveH: 2.08f, ridgeH: 2.42f, yawDeg: 0f);
            // Light display board face on west side
            stoneGen.AddBox(pos + new Vector3(-0.055f, 1.40f, 0f), new Vector3(0.02f, 0.76f, 1.28f));
        }

        static void BuildLanternPost(MeshGen frameGen, MeshGen glowGen, Vector3 pos)
        {
            frameGen.AddBox(pos + Vector3.up * 0.18f, new Vector3(0.30f, 0.36f, 0.30f));
            frameGen.AddBox(pos + Vector3.up * 1.32f, new Vector3(0.09f, 1.98f, 0.09f));
            frameGen.AddBox(pos + Vector3.up * 2.34f, new Vector3(0.30f, 0.06f, 0.30f));
            frameGen.AddBox(pos + Vector3.up * 2.68f, new Vector3(0.34f, 0.08f, 0.34f));
            frameGen.AddBox(pos + Vector3.up * 2.79f, new Vector3(0.14f, 0.14f, 0.14f));
            foreach (var sx in new[] { -0.11f, 0.11f })
            foreach (var sz in new[] { -0.11f, 0.11f })
                frameGen.AddBox(pos + new Vector3(sx, 2.51f, sz), new Vector3(0.03f, 0.28f, 0.03f));
            glowGen.AddBox(pos + Vector3.up * 2.51f, new Vector3(0.17f, 0.24f, 0.17f));
        }

        static Material EnsureWoodMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ParkWoodMatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, ParkWoodMatPath);
            }
            mat.SetColor("_BaseColor", new Color(0.46f, 0.30f, 0.18f));
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SaveMeshLibrary(string assetPath, Mesh[] meshes)
        {
            if (File.Exists(assetPath))
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Length; i++)
                AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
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

        static void UpdateParkTrees()
        {
            var sakuraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SakuraPrefabPath);
            if (sakuraPrefab == null) return;

            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var old = root.transform.Find("SWParkTrees");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("SWParkTrees");
                group.transform.SetParent(root.transform, false);

                var spots = new (Vector3 pos, float yaw, float scale)[]
                {
                    (new Vector3(-60.2f, ParkY, -14.7f), 20f, 0.85f),
                    (new Vector3(-47.4f, ParkY, -14.7f), 110f, 0.85f),
                };

                Color sakuraTint = new Color(1f, 0.69f, 0.78f, 0f);
                for (int i = 0; i < spots.Length; i++)
                {
                    var sp = spots[i];
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(sakuraPrefab, group.transform);
                    inst.name = $"SWParkSakura_{i:00}";
                    inst.transform.localPosition = sp.pos;
                    inst.transform.localRotation = Quaternion.Euler(0f, sp.yaw, 0f);
                    inst.transform.localScale = Vector3.one * sp.scale;
                    var tree = inst.GetComponent<FuyukiTreeInstance>();
                    if (tree != null) tree.Tint = sakuraTint;
                }

                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateParkLights(Vector3[] lanternPositions)
        {
            var root = PrefabUtility.LoadPrefabContents(StreetLampsPrefabPath);
            try
            {
                var old = root.transform.Find("SWParkLights");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("SWParkLights");
                group.transform.SetParent(root.transform, false);

                for (int i = 0; i < lanternPositions.Length; i++)
                {
                    var go = new GameObject($"SWParkLamp_{i:00}");
                    go.transform.SetParent(group.transform, false);
                    go.transform.localPosition = lanternPositions[i] + Vector3.up * 2.60f;

                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1.0f, 0.74f, 0.40f, 1f);
                    light.range = 8.5f;
                    light.intensity = 0f;
                    light.enabled = false;
                    light.shadows = LightShadows.None;

                    var nl = go.AddComponent<MapNightLight>();
                    nl.MaxIntensity = 5.0f;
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
