using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    /// <summary>
    /// Strips outer benches, bushes, and tiny lamp posts (r >= 2.78m) from all three
    /// <c>o_jp_fountain_*</c> meshes in <c>CityDress.prefab</c>, disables orphaned lights
    /// where streetlamps already cover the plaza (<c>fountain_0</c> and <c>fountain_2</c>),
    /// and installs two regular Fuyuki plinth streetlamps flanking <c>o_jp_fountain_1</c>
    /// (reusing <c>@OmniLight3D@149</c> and <c>@OmniLight3D@150</c>).
    /// Non-destructive: requires <c>FuyukiMapOptimizer.RevertAll()</c> first, reads pristine
    /// 15-submesh sources from <c>CityDress_meshes.asset</c>, and writes only
    /// <c>FuyukiFountainsClean_meshes.asset</c> plus updates under <c>FuyukiFountains</c>.
    /// </summary>
    public static class FuyukiFountainCleanupBuilder
    {
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string CityDressMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/CityDress_meshes.asset";
        public const string CleanFountainsMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiFountainsClean_meshes.asset";
        public const string LampsGroupName = "SouthFountainLamps";

        const string OptimizedMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiOptimized_meshes.asset";
        const string OrigBindingsPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiOrigBindings.asset";
        const string RailPostMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_109.mat";
        const string RailBarMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_123.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";

        // Pristine outer stone ring ends at r <= 2.76m; benches, bushes, and tiny lamps all start at r >= 2.80m.
        const float KeepRadiusMeters = 2.78f;

        struct FountainSpec
        {
            public string GoName;
            public string OrigMeshName;
            public string CleanMeshName;
            public Vector2 CenterXZ;
        }

        static readonly FountainSpec[] Fountains =
        {
            new FountainSpec { GoName = "o_jp_fountain_0", OrigMeshName = "CityDress_m514", CleanMeshName = "FuyukiFountainsClean_meshes", CenterXZ = new Vector2(-13.41f, 50.56f) },
            new FountainSpec { GoName = "o_jp_fountain_1", OrigMeshName = "CityDress_m515", CleanMeshName = "o_jp_fountain_1_clean",       CenterXZ = new Vector2( 27.40f, -7.10f) },
            new FountainSpec { GoName = "o_jp_fountain_2", OrigMeshName = "CityDress_m516", CleanMeshName = "o_jp_fountain_2_clean",       CenterXZ = new Vector2( 70.08f, 61.28f) },
        };

        static readonly string[] OrphanLightsToDisable =
        {
            "@OmniLight3D@146",
            "@OmniLight3D@147",
            "@OmniLight3D@152",
            "@OmniLight3D@153",
        };

        static readonly (string lightName, Vector3 basePos)[] SouthFountainLamps =
        {
            ("@OmniLight3D@149", new Vector3(23.60f, 2.56f, -4.40f)),
            ("@OmniLight3D@150", new Vector3(31.10f, 2.56f, -9.80f)),
        };

        [MenuItem("Fbt/Map/Clean Fountains & Add Plaza Lamps")]
        public static void Rebuild()
        {
            var origBindings = AssetDatabase.LoadAssetAtPath<FuyukiOrigBindings>(OrigBindingsPath);
            if (File.Exists(OptimizedMeshesPath) || (origBindings != null && origBindings.Entries.Count > 0))
            {
                Debug.LogError("FuyukiFountainCleanupBuilder: map is currently optimized. Run 'Fbt/Map/Revert Fuyuki Render Optimizations' first, then 'Clean Fountains & Add Plaza Lamps', then 'Optimize Fuyuki Render Batches & Chunks' and 'Bake Nav & Heights from Scene'.");
                return;
            }

            var cityLib = FuyukiDistrictUtils.LoadAssetMeshLookup(CityDressMeshesPath);
            var plinthMat = AssetDatabase.LoadAssetAtPath<Material>(RailPostMatPath);
            var poleMat = AssetDatabase.LoadAssetAtPath<Material>(RailBarMatPath);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            if (plinthMat == null || poleMat == null || glowMat == null)
            {
                Debug.LogError("FuyukiFountainCleanupBuilder: missing streetlamp materials.");
                return;
            }

            var matCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var probe = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                var fRoot = probe.transform.Find("FuyukiFountains");
                foreach (var spec in Fountains)
                {
                    var tf = fRoot?.Find(spec.GoName);
                    if (tf != null && tf.TryGetComponent<MeshRenderer>(out var mr))
                        matCounts[spec.GoName] = mr.sharedMaterials.Length;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(probe); }

            var builtMeshes = new List<Mesh>();
            var meshKeyByGo = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var spec in Fountains)
            {
                if (!matCounts.TryGetValue(spec.GoName, out int wantSubs))
                {
                    Debug.LogError($"FuyukiFountainCleanupBuilder: '{spec.GoName}' not found under FuyukiFountains in {CityDressPrefabPath}.");
                    return;
                }
                if (!cityLib.TryGetValue(spec.OrigMeshName, out var src) || src == null || !src.isReadable)
                {
                    Debug.LogError($"FuyukiFountainCleanupBuilder: missing readable pristine source '{spec.OrigMeshName}' in {CityDressMeshesPath}.");
                    return;
                }
                if (src.subMeshCount != wantSubs)
                {
                    Debug.LogError($"FuyukiFountainCleanupBuilder: '{spec.GoName}' expects {wantSubs} materials, but pristine '{spec.OrigMeshName}' has {src.subMeshCount} submeshes. Run 'Fbt/Map/Revert Fuyuki Render Optimizations' first.");
                    return;
                }
                var trimmed = TrimOuterProps(src, spec.CleanMeshName, spec.CenterXZ, KeepRadiusMeters);
                builtMeshes.Add(trimmed);
                meshKeyByGo[spec.GoName] = spec.CleanMeshName;
            }

            // Build 2 regular Fuyuki plinth streetlamps flanking o_jp_fountain_1 (South Plaza)
            var lamps = FuyukiSWParkBuilder.LoadNorthCanalLampTemplates();
            var plinthGen = new MeshGen();
            var poleGen = new MeshGen();
            var glowGen = new MeshGen();
            foreach (var entry in SouthFountainLamps)
            {
                lamps.Plinth.Stamp(plinthGen, entry.basePos, 0f, Vector3.one);
                lamps.Pole.Stamp(poleGen, entry.basePos, 0f, Vector3.one);
                lamps.Globe.Stamp(glowGen, entry.basePos, 0f, Vector3.one);
            }

            builtMeshes.Add(plinthGen.ToMesh("south_fountain_lamp_plinths"));
            builtMeshes.Add(poleGen.ToMesh("south_fountain_lamp_poles"));
            builtMeshes.Add(glowGen.ToMesh("south_fountain_lamp_glows"));

            FuyukiDistrictUtils.SaveMeshLibrary(CleanFountainsMeshesPath, builtMeshes.ToArray());
            var saved = FuyukiDistrictUtils.LoadAssetMeshLookup(CleanFountainsMeshesPath);

            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                var fRoot = root.transform.Find("FuyukiFountains");
                if (fRoot == null)
                {
                    Debug.LogError("FuyukiFountainCleanupBuilder: FuyukiFountains not found in CityDress.prefab.");
                    return;
                }

                // 1. Rewire all 3 fountain meshes
                foreach (var kv in meshKeyByGo)
                {
                    var tf = fRoot.Find(kv.Key);
                    if (tf != null && tf.TryGetComponent<MeshFilter>(out var mf) && saved.TryGetValue(kv.Value, out var m))
                        mf.sharedMesh = m;
                }

                // 2. Disable orphaned tiny-lamp lights on fountains 0 and 2 (already lit by park/street lamps)
                foreach (var lightName in OrphanLightsToDisable)
                {
                    var lt = fRoot.Find(lightName);
                    if (lt != null) lt.gameObject.SetActive(false);
                }

                // 3. Reposition fountain_1's 2 warm lights into our 2 new regular streetlamp globes
                foreach (var entry in SouthFountainLamps)
                {
                    var lt = fRoot.Find(entry.lightName);
                    if (lt == null) continue;
                    lt.gameObject.SetActive(true);
                    lt.localPosition = entry.basePos + Vector3.up * 2.32f;
                    if (lt.TryGetComponent<Light>(out var comp))
                        comp.range = 10.5f;
                    if (lt.TryGetComponent<MapNightLight>(out var nl))
                        nl.MaxIntensity = 4.2f;
                }

                // 4. Add/replace regular plinth streetlamps under FuyukiFountains
                var oldLamps = fRoot.Find(LampsGroupName);
                if (oldLamps != null) UnityEngine.Object.DestroyImmediate(oldLamps.gameObject);
                var group = new GameObject(LampsGroupName);
                group.transform.SetParent(fRoot, false);

                if (saved.TryGetValue("south_fountain_lamp_plinths", out var plMesh))
                    FuyukiDistrictUtils.AddNode(group.transform, "SouthFountainLampPlinths", plMesh, plinthMat, MapSurfaceKind.Obstacle, isOccluder: false);
                if (saved.TryGetValue("south_fountain_lamp_poles", out var poMesh))
                    FuyukiDistrictUtils.AddNode(group.transform, "SouthFountainLampPoles", poMesh, poleMat, MapSurfaceKind.Ignored, isOccluder: false);
                if (saved.TryGetValue("south_fountain_lamp_glows", out var glMesh))
                    FuyukiDistrictUtils.AddNode(group.transform, "SouthFountainLampGlows", glMesh, glowMat, MapSurfaceKind.Ignored, isOccluder: false);

                PrefabUtility.SaveAsPrefabAsset(root, CityDressPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("FuyukiFountainCleanupBuilder: cleaned all 3 fountains and placed 2 plaza streetlamps by o_jp_fountain_1.");
        }

        static Mesh TrimOuterProps(Mesh orig, string newName, Vector2 centerXZ, float keepRadius)
        {
            var dst = UnityEngine.Object.Instantiate(orig);
            dst.name = newName;
            var verts = dst.vertices;
            float maxR2 = keepRadius * keepRadius;

            for (int s = 0; s < dst.subMeshCount; s++)
            {
                var tris = dst.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) * (1f / 3f);
                    float dx = c.x - centerXZ.x;
                    float dz = c.z - centerXZ.y;
                    if (dx * dx + dz * dz >= maxR2) continue;
                    kept.Add(tris[t]);
                    kept.Add(tris[t + 1]);
                    kept.Add(tris[t + 2]);
                }
                dst.SetTriangles(kept, s);
            }

            dst.RecalculateBounds();
            return dst;
        }
    }
}
