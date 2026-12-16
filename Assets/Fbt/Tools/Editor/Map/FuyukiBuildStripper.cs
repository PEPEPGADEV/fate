using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Fbt.Tools
{
    /// <summary>
    /// Build-time-only scene stripper for Fuyuki: removes inactive FuyukiMapOptimizer backup source
    /// renderers/containers (OutskirtsTrees, Tetrapods, Containers, replaced mega-meshes, batched yards/petals)
    /// from the temporary build scene copy so standalone builds do not ship ~100+ MB of unused backup meshes.
    /// Never modifies Editor prefabs/scenes and strictly preserves Trees (needed by MapPropViews chunk unlock),
    /// ZonesExtra (AOTK/UBW/Duel/Snow), StreetLamps, and all MapNightLight subtrees.
    /// </summary>
    public sealed class FuyukiBuildStripper : IProcessSceneWithReport
    {
        static readonly HashSet<string> ReplacedMegaMeshNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "poles_and_wires",
            "m_road_curb",
            "m_road_marking",
            "m_road_walk",
            "m_road_asphalt",
            "jp_river_banks",
            "jp_river_rail",
            "jp_cars",
        };

        public int callbackOrder => 100;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!BuildPipeline.isBuildingPlayer || !scene.IsValid() || !string.Equals(scene.name, "Fuyuki", StringComparison.Ordinal))
                return;

            var mw = FindMapWorld(scene);
            if (mw == null) return;

            CollectStripTargets(mw, out var objectsToDestroy, out var renderersToStrip);

            int strippedObjects = 0;
            int strippedRenderers = 0;
            for (int i = 0; i < objectsToDestroy.Count; i++)
            {
                var go = objectsToDestroy[i];
                if (go == null) continue;
                strippedRenderers += go.GetComponentsInChildren<MeshRenderer>(true).Length;
                UnityEngine.Object.DestroyImmediate(go);
                strippedObjects++;
            }

            for (int i = 0; i < renderersToStrip.Count; i++)
            {
                var mr = renderersToStrip[i];
                if (mr == null) continue;
                var mf = mr.GetComponent<MeshFilter>();
                UnityEngine.Object.DestroyImmediate(mr);
                if (mf != null) UnityEngine.Object.DestroyImmediate(mf);
                strippedRenderers++;
            }

            if (strippedObjects > 0 || strippedRenderers > 0)
            {
                Debug.Log($"FuyukiBuildStripper: stripped {strippedObjects} inactive backup objects ({strippedRenderers} MeshRenderers) from Fuyuki build scene.");
            }
        }

        internal static void CollectStripTargets(
            MapWorld mw,
            out List<GameObject> objectsToDestroy,
            out List<MeshRenderer> renderersToStrip)
        {
            objectsToDestroy = new List<GameObject>();
            renderersToStrip = new List<MeshRenderer>();
            if (mw == null) return;

            // 1. OutskirtsPort: inactive outskirts_trees_*, Tetrapods, Containers replaced by OutskirtsPort_OptChunks.
            if (mw.OutskirtsPort != null && HasPopulatedOptChunks(mw.OutskirtsPort, "OutskirtsPort_OptChunks"))
            {
                foreach (Transform ch in mw.OutskirtsPort.GetComponentsInChildren<Transform>(true))
                {
                    if (ch == mw.OutskirtsPort) continue;
                    string nm = ch.name;
                    bool isBackupContainer = nm.StartsWith("outskirts_trees_", StringComparison.Ordinal)
                        || nm == "Tetrapods"
                        || nm == "Containers";
                    if (!isBackupContainer || ch.gameObject.activeSelf) continue;
                    if (HasProtectedDescendant(ch)) continue;
                    objectsToDestroy.Add(ch.gameObject);
                }
            }

            // 2. CityDress, ArenaBase, River: disabled mega-mesh & static-batch backup renderers.
            // Strictly skip Trees (MapPropViews unlocks FuyukiTreeInstance) and ZonesExtra / StreetLamps.
            CollectReplacedLayerRenderers(mw.CityDress, "CityDress_OptChunks", objectsToDestroy, renderersToStrip);
            CollectReplacedLayerRenderers(mw.ArenaBase, "ArenaBase_OptChunks", objectsToDestroy, renderersToStrip);
            CollectReplacedLayerRenderers(mw.River, "River_OptChunks", objectsToDestroy, renderersToStrip);
        }

        static void CollectReplacedLayerRenderers(
            Transform layerRoot,
            string optChunkName,
            List<GameObject> objectsToDestroy,
            List<MeshRenderer> renderersToStrip)
        {
            if (layerRoot == null) return;
            var optRoot = layerRoot.Find(optChunkName);
            if (optRoot == null || optRoot.childCount == 0) return;

            bool hasChunkedCars = false;
            foreach (Transform ch in optRoot)
            {
                if (ch.name.StartsWith("jp_cars_c", StringComparison.Ordinal))
                {
                    hasChunkedCars = true;
                    break;
                }
            }

            foreach (var mr in layerRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null || mr.enabled || mr.transform.IsChildOf(optRoot)) continue;
                string nm = mr.gameObject.name;
                if (nm == "jp_cars" && !hasChunkedCars) continue;

                bool isReplaced = ReplacedMegaMeshNames.Contains(nm)
                    || nm.StartsWith("jp_yard_", StringComparison.Ordinal)
                    || nm.StartsWith("m_petals_plumb", StringComparison.Ordinal);
                if (!isReplaced) continue;

                if (HasProtectedDescendant(mr.transform))
                {
                    // Keep hierarchy/lights intact; only remove the unused disabled MeshRenderer/MeshFilter.
                    renderersToStrip.Add(mr);
                    continue;
                }

                if (mr.transform.childCount == 0 && !HasActiveSiblingDependentComponent(mr.gameObject))
                    objectsToDestroy.Add(mr.gameObject);
                else
                    renderersToStrip.Add(mr);
            }
        }

        static bool HasPopulatedOptChunks(Transform layerRoot, string optChunkName)
        {
            var opt = layerRoot.Find(optChunkName);
            return opt != null && opt.childCount > 0;
        }

        static bool HasProtectedDescendant(Transform root)
        {
            if (root.GetComponentInChildren<MapNightLight>(true) != null) return true;
            if (root.GetComponentInChildren<Light>(true) != null) return true;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.transform != root && mr.enabled && mr.gameObject.activeInHierarchy)
                    return true;
            }
            return false;
        }

        static bool HasActiveSiblingDependentComponent(GameObject go) =>
            go.GetComponent<MapNightLight>() != null
            || go.GetComponent<Light>() != null
            || go.GetComponent<FuyukiTreeInstance>() != null;

        static MapWorld FindMapWorld(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                var mw = roots[i].GetComponentInChildren<MapWorld>(true);
                if (mw != null) return mw;
            }
            return null;
        }
    }
}
