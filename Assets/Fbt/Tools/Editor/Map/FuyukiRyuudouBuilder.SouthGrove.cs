using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    public static partial class FuyukiRyuudouBuilder
    {
        static readonly string[] SakuraTreePrefabs =
        {
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_00.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_02.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_03.prefab",
        };

        static readonly string[] GreenTreePrefabs =
        {
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_371_01.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_371_04.prefab",
        };

        static Vector3[] SouthGroveLanternSpots() => new[]
        {
            // Foot of Stair_17b
            new Vector3(-79.95f, ParkY,  5.30f), new Vector3(-74.77f, ParkY,  5.30f),
            // South Forecourt Plaza corners
            new Vector3(-79.40f, ParkY,  1.85f), new Vector3(-75.32f, ParkY,  1.85f),
            // School-West Connector corners
            new Vector3(-71.60f, ParkY,  5.55f), new Vector3(-71.60f, ParkY, 11.45f),
            // Main Sakura Castle Alley (road mouth & mid-alley)
            new Vector3(-66.60f, ParkY, -4.75f), new Vector3(-66.60f, ParkY, -9.85f),
            new Vector3(-73.40f, ParkY, -5.20f), new Vector3(-73.40f, ParkY, -9.85f),
            // Castle Road Threshold at west map edge
            new Vector3(-80.90f, ParkY, -4.45f), new Vector3(-80.90f, ParkY, -8.80f),
            // South Grove Trail bend
            new Vector3(-71.50f, ParkY, -14.55f),
        };

        static void BuildSouthForecourtAndAlleyProps(
            MeshGen stoneObsGen, MeshGen graniteObsGen, MeshGen woodObsGen, MeshGen copingGen)
        {
            // Rest benches around South Forecourt & woodland trails
            AddRotatedBench(stoneObsGen, woodObsGen, new Vector3(-73.30f, ParkY,  6.20f), 180f);
            AddRotatedBench(stoneObsGen, woodObsGen, new Vector3(-80.25f, ParkY,  3.60f),  90f);
            AddRotatedBench(stoneObsGen, woodObsGen, new Vector3(-71.20f, ParkY, -5.15f), 180f);
            AddRotatedBench(stoneObsGen, woodObsGen, new Vector3(-71.50f, ParkY, -10.80f), 180f);

            // Castle Threshold Stone Bollards flanking the west map exit onto outskirts_roads
            foreach (float bz in new[] { -4.85f, -8.35f })
            {
                var p = new Vector3(-81.35f, ParkY, bz);
                graniteObsGen.AddBox(p + Vector3.up * 0.08f, new Vector3(0.52f, 0.16f, 0.52f));
                graniteObsGen.AddBox(p + Vector3.up * 0.52f, new Vector3(0.36f, 0.72f, 0.36f));
                copingGen.AddBox(p + Vector3.up * 0.92f, new Vector3(0.44f, 0.08f, 0.44f));
            }

            // Sheltered garden nook planter curb east of Stair_17b
            AddRectRing(stoneObsGen, new Vector3(-73.30f, ParkY, 9.60f), 0.11f, 1.60f, 1.60f, 0.16f, 0.22f);
        }

        static void AddRotatedBench(MeshGen stoneGen, MeshGen woodGen, Vector3 pos, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => pos + rot * new Vector3(lx, ly, lz);

            stoneGen.AddBox(At(-0.75f, 0.20f,  0.00f), new Vector3(0.18f, 0.40f, 0.52f), yawDeg);
            stoneGen.AddBox(At( 0.75f, 0.20f,  0.00f), new Vector3(0.18f, 0.40f, 0.52f), yawDeg);
            woodGen.AddBox( At( 0.00f, 0.43f,  0.04f), new Vector3(1.95f, 0.07f, 0.52f), yawDeg);
            woodGen.AddBox( At( 0.00f, 0.74f, -0.22f), new Vector3(1.95f, 0.34f, 0.07f), yawDeg);
            stoneGen.AddBox(At(-0.78f, 0.58f, -0.22f), new Vector3(0.08f, 0.38f, 0.08f), yawDeg);
            stoneGen.AddBox(At( 0.78f, 0.58f, -0.22f), new Vector3(0.08f, 0.38f, 0.08f), yawDeg);
        }

        static void CurateSouthGroveTrees(Transform treesRoot)
        {
            var old = treesRoot.Find("RyuudouSouthGroveTrees");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            // Disable legacy dense grove clutter inside X in [-82.80, -62.40], Z in [-16.20, 15.50],
            // preserving School campus trees, SWParkTrees, and RyuudouTempleTrees.
            foreach (var tr in treesRoot.GetComponentsInChildren<FuyukiTreeInstance>(true))
            {
                string pname = tr.transform.parent != null ? tr.transform.parent.name : "";
                if (pname == "SWParkTrees" || pname == "RyuudouTempleTrees") continue;

                Vector3 p = tr.transform.position;
                bool inSWGrove = p.x >= -83.50f && p.x <= -61.80f && p.z >= -17.00f && p.z <= 15.50f;
                if (!inSWGrove) continue;
                if (p.x >= -65.96f && p.z >= -1.60f) continue;

                if (tr.gameObject.activeSelf)
                    tr.gameObject.SetActive(false);
            }

            var sakPrefabs = new GameObject[SakuraTreePrefabs.Length];
            for (int i = 0; i < SakuraTreePrefabs.Length; i++)
                sakPrefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(SakuraTreePrefabs[i]);
            var grnPrefabs = new GameObject[GreenTreePrefabs.Length];
            for (int i = 0; i < GreenTreePrefabs.Length; i++)
                grnPrefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(GreenTreePrefabs[i]);

            var group = new GameObject("RyuudouSouthGroveTrees");
            group.transform.SetParent(treesRoot, false);
            Color sakuraTint = new Color(1f, 0.69f, 0.78f, 0f);
            Color greenTint = new Color(0.31f, 0.50f, 0.22f, 1f);

            var specs = new (Vector3 pos, bool sakura, float scale, float yaw)[]
            {
                // South 5.12m Bastion (3 sakura)
                (new Vector3(-80.35f, BastionY,  13.75f), true,  0.88f,  25f),
                (new Vector3(-73.40f, BastionY,  13.85f), true,  0.84f, 115f),
                (new Vector3(-69.30f, BastionY,  13.95f), true,  0.90f, 205f),
                // South Forecourt & School-West framing (5 trees)
                (new Vector3(-73.30f, ParkY,  9.60f), true,  0.82f,  40f),
                (new Vector3(-81.05f, ParkY,  9.60f), true,  0.88f, 130f),
                (new Vector3(-81.15f, ParkY,  5.40f), false, 0.86f, 220f),
                (new Vector3(-67.15f, ParkY,  5.90f), true,  0.85f, 310f),
                (new Vector3(-67.15f, ParkY,  1.40f), true,  0.88f,  75f),
                // Main Sakura Castle Alley north & south rows (7 sakura)
                (new Vector3(-68.60f, ParkY, -4.40f), true,  0.88f,  15f),
                (new Vector3(-73.70f, ParkY, -4.15f), true,  0.90f, 105f),
                (new Vector3(-75.20f, ParkY, -1.20f), true,  0.84f, 195f),
                (new Vector3(-80.40f, ParkY, -3.50f), true,  0.88f, 285f),
                (new Vector3(-68.60f, ParkY, -10.20f), true, 0.88f,  55f),
                (new Vector3(-73.40f, ParkY, -10.25f), true, 0.92f, 145f),
                (new Vector3(-76.80f, ParkY,  -9.40f), true, 0.86f, 235f),
                // Mid-grove & Outer South/West Perimeter (9 trees blending sakura into forest)
                (new Vector3(-72.60f, ParkY,  -0.40f), true,  0.84f, 325f),
                (new Vector3(-80.70f, ParkY,   0.20f), false, 0.88f,  85f),
                (new Vector3(-63.40f, ParkY, -14.80f), true,  0.88f, 175f),
                (new Vector3(-67.60f, ParkY, -15.10f), true,  0.90f, 265f),
                (new Vector3(-72.20f, ParkY, -15.15f), false, 0.88f, 355f),
                (new Vector3(-76.40f, ParkY, -14.60f), true,  0.88f,  60f),
                (new Vector3(-80.30f, ParkY, -13.20f), false, 0.90f, 150f),
                (new Vector3(-80.90f, ParkY, -10.40f), true,  0.86f, 240f),
                (new Vector3(-64.20f, ParkY, -11.40f), true,  0.82f, 330f),
            };

            int sakIdx = 0, grnIdx = 0;
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                var pool = sp.sakura ? sakPrefabs : grnPrefabs;
                var prefab = pool[(sp.sakura ? sakIdx++ : grnIdx++) % pool.Length];
                if (prefab == null) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                inst.name = $"RyuudouSouthGroveTree_{i:00}";
                inst.transform.SetLocalPositionAndRotation(sp.pos, Quaternion.Euler(0f, sp.yaw, 0f));
                inst.transform.localScale = Vector3.one * sp.scale;
                if (inst.TryGetComponent<FuyukiTreeInstance>(out var tree))
                    tree.Tint = sp.sakura ? sakuraTint : greenTint;
            }
        }
    }
}
