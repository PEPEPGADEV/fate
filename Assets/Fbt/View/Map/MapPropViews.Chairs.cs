using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    internal sealed partial class MapPropViews
    {
        const string WoodenChairResourcePath = "Props/WoodenChair";

        sealed class ChairBuildingSlot
        {
            public List<MeshRenderer> Renderers;
            public Bounds WorldBounds;
            public float YawDeg;
            public int Layer;
        }

        static readonly string[] MausoleumMeshNames =
        {
            "GraveyardMausoleum",
            "GraveyardMausoleumRoof",
        };

        static readonly string[] RyuudouHallMeshNames =
        {
            "o_ryuu4_0_52",
            "o_ryuu5_0_53",
        };

        static readonly string[] EmiyaBuildingMeshNames =
        {
            "EmiyaBuildingsAndWallStone",
            "EmiyaPlasterWalls",
            "EmiyaKawaraRoofs",
            "EmiyaRidgeTiles",
            "EmiyaTimberStructure",
            "EmiyaTimberBeamsHigh",
            "EmiyaEngawaDeck",
            "EmiyaShojiAndLanternGlow",
        };

        static readonly string[] MatouMansionMeshNames =
        {
            "MatouMansion_Brick",
            "MatouMansion_Limestone",
            "MatouMansion_Roof",
            "MatouMansion_Timber",
            "MatouMansion_Glass",
            "MatouMansion_DomeGlass",
            "MatouMansion_AmberGlow",
            "MatouMansion_RoofIron",
            "MatouMansion_Ivy",
        };

        static Mesh cachedChairMesh;
        static Material[] cachedChairMaterials;
        static bool chairAssetAttempted;
        static float cachedChairBaseHeight = 1f;
        static float cachedChairBaseFoot = 0.54f;
        static float cachedChairMinY;
#if UNITY_EDITOR
        static bool chairReloadHooked;
#endif

        GameObject chairRootGo;
        readonly List<GameObject> chairPool = new List<GameObject>(256);
        readonly List<MeshRenderer> chairHiddenRenderers = new List<MeshRenderer>(256);
        readonly List<GameObject> chairHiddenObjects = new List<GameObject>(128);
        readonly List<ChairBuildingSlot> chairBuildings = new List<ChairBuildingSlot>(140);
        readonly List<MeshRenderer> chairBuildingShadowProxies = new List<MeshRenderer>(24);
        MapWorld chairBuildingsMap;
        bool chairIllusionShown;
        string chairIllusionZone;
        int chairPoolActiveCount;

        static bool EnsureChairTemplate()
        {
            if (cachedChairMesh != null && cachedChairMaterials != null && cachedChairMaterials.Length > 0)
                return true;
            if (chairAssetAttempted)
                return false;
            chairAssetAttempted = true;
#if UNITY_EDITOR
            if (!chairReloadHooked)
            {
                chairReloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += () =>
                {
                    cachedChairMesh = null;
                    cachedChairMaterials = null;
                    chairAssetAttempted = false;
                };
            }
#endif

            var prefab = Resources.Load<GameObject>(WoodenChairResourcePath);
            if (prefab == null) return false;
            var mf = prefab.GetComponentInChildren<MeshFilter>(true);
            var mr = prefab.GetComponentInChildren<MeshRenderer>(true);
            if (mf == null || mf.sharedMesh == null || mr == null || mr.sharedMaterials == null || mr.sharedMaterials.Length == 0)
                return false;

            cachedChairMesh = mf.sharedMesh;
            cachedChairMaterials = mr.sharedMaterials;
            var b = cachedChairMesh.bounds;
            cachedChairBaseHeight = Mathf.Max(0.05f, b.size.y);
            cachedChairBaseFoot = Mathf.Max(0.05f, Mathf.Max(b.size.x, b.size.z));
            cachedChairMinY = b.min.y;
            return true;
        }

        static bool HasChairIllusion(Unit ownUnit)
        {
            if (ownUnit == null || !ownUnit.IsAlive) return false;
            var abilities = ownUnit.Abilities;
            for (int i = 0; i < abilities.Count; i++)
            {
                if (abilities[i] is ILocalIllusionAbility ill
                    && ill.TryGetLocalIllusionState(ownUnit, out var state)
                    && state.Active && state.ReplacePropsWithChairs)
                    return true;
            }
            return false;
        }

        static float ChairTargetHeightMeters(MapPropKind kind) => kind switch
        {
            MapPropKind.Car => 1.50f,
            MapPropKind.Tree => 1.55f,
            MapPropKind.StreetLamp => 1.40f,
            MapPropKind.VendingMachine => 1.35f,
            MapPropKind.Bench => 1.20f,
            _ => 1.05f,
        };

        void EnsureChairBuildingsCollected(MapWorld map)
        {
            if (chairBuildingsMap == map && map != null) return;
            chairBuildingsMap = map;
            chairBuildings.Clear();
            chairBuildingShadowProxies.Clear();
            if (map == null) return;

            var consumed = new HashSet<MeshRenderer>();
            var arenaBase = map.transform.Find("ArenaBase");
            var cityDress = map.transform.Find("CityDress");

            // Group multi-mesh Fate landmarks into one chair each so roofs/glass/timber never float around a wall chair.
            CollectCompoundChairBuilding(arenaBase != null ? arenaBase.Find("ChurchGraveyardRedesign") : null, MausoleumMeshNames, consumed);
            CollectCompoundChairBuilding(arenaBase, RyuudouHallMeshNames, consumed);
            CollectCompoundChairBuilding(cityDress != null ? cityDress.Find("EmiyaResidence") : null, EmiyaBuildingMeshNames, consumed);
            CollectCompoundChairBuilding(cityDress != null ? cityDress.Find("MatouMansion") : null, MatouMansionMeshNames, consumed);

            CollectChairBuildingsUnder(arenaBase, consumed);
            CollectChairBuildingsUnder(cityDress, consumed);
            CollectChairBuildingsUnder(map.transform.Find("OutskirtsPort"), consumed, castleOnly: true);
        }

        void CollectCompoundChairBuilding(Transform root, string[] meshNames, HashSet<MeshRenderer> consumed)
        {
            if (root == null || meshNames == null || meshNames.Length == 0) return;
            List<MeshRenderer> parts = null;
            Bounds combined = default;
            int layer = 0;
            for (int i = 0; i < meshNames.Length; i++)
            {
                var child = root.Find(meshNames[i]);
                if (child == null || !child.gameObject.activeInHierarchy) continue;
                var mr = child.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                if (parts == null)
                {
                    parts = new List<MeshRenderer>(meshNames.Length);
                    combined = mr.bounds;
                    layer = mr.gameObject.layer;
                }
                else
                {
                    combined.Encapsulate(mr.bounds);
                }
                parts.Add(mr);
                consumed.Add(mr);
            }
            if (parts == null || parts.Count == 0) return;
            if (combined.size.y < 1.8f || combined.size.x < 0.35f || combined.size.z < 0.35f) return;

            chairBuildings.Add(new ChairBuildingSlot
            {
                Renderers = parts,
                WorldBounds = combined,
                YawDeg = (chairBuildings.Count % 4) * 90f,
                Layer = layer,
            });
        }

        void CollectChairBuildingsUnder(Transform root, HashSet<MeshRenderer> consumed, bool castleOnly = false)
        {
            if (root == null) return;
            var mrs = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                var mr = mrs[i];
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                if (consumed.Contains(mr)) continue;
                string nm = mr.gameObject.name;

                if (nm.StartsWith("CityDress_ShadowProxy_", StringComparison.Ordinal)
                    || nm.StartsWith("CityDress_StaticShadowBatch_", StringComparison.Ordinal)
                    || nm.StartsWith("ArenaBase_ShadowProxy_", StringComparison.Ordinal)
                    || (castleOnly && string.Equals(nm, "OutskirtsPort_ShadowProxy_c-4_-2__opt", StringComparison.Ordinal)))
                {
                    chairBuildingShadowProxies.Add(mr);
                    continue;
                }

                if (castleOnly)
                {
                    if (!string.Equals(nm, "outskirts_castle", StringComparison.Ordinal))
                        continue;
                }
                else
                {
                    // Skip bridges, road overpasses, walk-through arches, fountains, and street lamps (lamps are handled as props).
                    bool excluded = nm.StartsWith("o_light_pole", StringComparison.Ordinal)
                        || nm.StartsWith("o_jp_fountain", StringComparison.Ordinal)
                        || nm.StartsWith("o_jp_arch_bridge", StringComparison.Ordinal)
                        || nm.StartsWith("o_jp_miyama_arcade", StringComparison.Ordinal)
                        || nm.StartsWith("o_unnamed_7226_7_hammer_mesh_", StringComparison.Ordinal)
                        || string.Equals(nm, "o_unnamed_7235_8_hammer_mesh_0_653", StringComparison.Ordinal)
                        || nm.StartsWith("jp_", StringComparison.Ordinal);
                    if (excluded) continue;
                    var role = mr.GetComponent<MapSurfaceRole>();
                    bool isBuilding = role != null
                        ? role.IsOccluder
                        : nm.StartsWith("o_", StringComparison.Ordinal);
                    if (!isBuilding) continue;
                }

                var wb = mr.bounds;
                if (wb.size.y < 1.8f || wb.size.x < 0.35f || wb.size.z < 0.35f) continue;

                float yaw = mr.transform.eulerAngles.y;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, 0f)) < 1.5f)
                    yaw = (chairBuildings.Count % 4) * 90f;

                chairBuildings.Add(new ChairBuildingSlot
                {
                    Renderers = new List<MeshRenderer>(1) { mr },
                    WorldBounds = wb,
                    YawDeg = yaw,
                    Layer = mr.gameObject.layer,
                });
            }
        }

        void SyncChairIllusion(MapWorld map, Simulation ownWorld, Unit ownUnit, string activeZone)
        {
            bool active = !backdropHidden && HasChairIllusion(ownUnit);
            if (!active)
            {
                if (chairIllusionShown)
                    RestoreFromChairIllusion();
                return;
            }

            if (!EnsureChairTemplate() || rootGo == null)
                return;

            bool inArena = string.Equals(activeZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            if (inArena) EnsureChairBuildingsCollected(map);

            if (chairRootGo == null)
            {
                chairRootGo = new GameObject("ChairIllusionProps") { hideFlags = HideFlags.DontSave };
                chairRootGo.transform.SetParent(rootGo.transform, false);
            }
            if (!chairRootGo.activeSelf)
                chairRootGo.SetActive(true);

            // First activation or zone switch: restore any prior hidden renderers and re-capture cleanly.
            if (!chairIllusionShown || !string.Equals(chairIllusionZone, activeZone, StringComparison.Ordinal))
            {
                if (chairIllusionShown)
                    RestoreHiddenRenderersForChairs();
                chairIllusionShown = true;
                chairIllusionZone = activeZone;
                HideOriginalPropsForChairs(map, activeZone, includeBuildings: inArena);
            }

            // Re-hide any prop or building renderers that SyncCore or occluder passes may have touched.
            KeepOriginalPropsHiddenForChairs(map, activeZone);

            // Place pooled wooden chairs at every visible static, resting, and temporary prop in the active zone.
            int used = 0;
            bool clutterVisible = ownWorld != null && ownWorld.HasInteractivePropBatter();
            var dynProps = ownWorld?.DynamicProps;

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;
                if (slot.IsProceduralClutter && !clutterVisible) continue;
                if (!string.Equals(slot.ZoneName, activeZone, StringComparison.Ordinal)) continue;
                if (slot.ShownMode == 1 || slot.ShownMode == 3) continue; // InFlight or Broken

                Vector3 worldPos;
                float yawDeg;
                if (slot.ShownMode == 2 && dynProps != null && slotStamp.Length == slots.Length && slotStamp[i] == syncStamp)
                {
                    var dp = dynProps[slotDynIdx[i]];
                    var p = WorldScale.ToWorld(dp.Position);
                    float y = SamplePropGroundY(p.x, p.z) + dp.CurrentHeight * WorldScale.MetersPerUnit;
                    worldPos = new Vector3(p.x, y, p.z);
                    yawDeg = -dp.YawRad * Mathf.Rad2Deg;
                }
                else
                {
                    var p = WorldScale.ToWorld(slot.Def.Position);
                    float y = SamplePropGroundY(p.x, p.z);
                    worldPos = new Vector3(p.x, y, p.z);
                    yawDeg = -slot.Def.YawRad * Mathf.Rad2Deg;
                }

                float s = ChairTargetHeightMeters(slot.Def.Kind) / cachedChairBaseHeight;
                PlaceChairInstance(used++, worldPos, yawDeg, new Vector3(s, s, s), slot.Layer);
            }

            foreach (var tv in tempViews.Values)
            {
                if (tv == null || tv.Go == null) continue;
                var pos = tv.Go.transform.position;
                float y = SamplePropGroundY(pos.x, pos.z);
                float yawDeg = tv.Go.transform.eulerAngles.y;
                float s = ChairTargetHeightMeters(tv.Kind) / cachedChairBaseHeight;
                PlaceChairInstance(used++, new Vector3(pos.x, y, pos.z), yawDeg, new Vector3(s, s, s), tv.Go.layer);
            }

            // Also replace all Fuyuki Arena buildings with giant building-sized wooden chairs!
            if (inArena)
            {
                for (int i = 0; i < chairBuildings.Count; i++)
                {
                    var b = chairBuildings[i];
                    if (b == null || b.Renderers == null || b.Renderers.Count == 0 || b.Renderers[0] == null) continue;
                    var wb = b.WorldBounds;
                    float footXZ = Mathf.Lerp(Mathf.Min(wb.size.x, wb.size.z), Mathf.Max(wb.size.x, wb.size.z), 0.35f);
                    float scaleXZ = Mathf.Clamp((footXZ * 0.86f) / cachedChairBaseFoot, 1.5f, 22f);
                    float scaleY = Mathf.Clamp((wb.size.y * 0.96f) / cachedChairBaseHeight, scaleXZ * 0.65f, scaleXZ * 2.15f);
                    var basePos = new Vector3(wb.center.x, wb.min.y, wb.center.z);
                    PlaceChairInstance(used++, basePos, b.YawDeg, new Vector3(scaleXZ, scaleY, scaleXZ), b.Layer);
                }
            }

            for (int i = used; i < chairPoolActiveCount; i++)
            {
                if (i < chairPool.Count && chairPool[i] != null && chairPool[i].activeSelf)
                    chairPool[i].SetActive(false);
            }
            chairPoolActiveCount = used;
        }

        void HideOriginalPropsForChairs(MapWorld map, string activeZone, bool includeBuildings)
        {
            chairHiddenRenderers.Clear();
            chairHiddenObjects.Clear();

            for (int i = 0; i < treeChunks.Count; i++)
            {
                var ch = treeChunks[i];
                if (ch == null) continue;
                HideChairRenderer(ch.ChunkRenderer);
                HideChairRenderer(ch.ShadowProxyRenderer);
                for (int t = 0; t < ch.TreeRenderers.Count; t++)
                    HideChairRenderer(ch.TreeRenderers[t]);
            }

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;
                if (!string.Equals(slot.ZoneName, activeZone, StringComparison.Ordinal)) continue;
                HideChairObject(slot.StandingProxy);
                HideChairObject(slot.LampGlowProxy);
                HideChairObject(slot.RestingProxy);
                HideChairRenderer(slot.LampOriginalRenderer);
                HideChairRenderer(slot.TreeSourceRenderer);
            }

            foreach (var tv in tempViews.Values)
            {
                if (tv?.Go != null)
                    HideChairObject(tv.Go);
            }

            if (includeBuildings)
            {
                for (int i = 0; i < chairBuildings.Count; i++)
                {
                    var rs = chairBuildings[i]?.Renderers;
                    if (rs == null) continue;
                    for (int r = 0; r < rs.Count; r++)
                        HideChairRenderer(rs[r]);
                }
                for (int i = 0; i < chairBuildingShadowProxies.Count; i++)
                    HideChairRenderer(chairBuildingShadowProxies[i]);
            }
        }

        void KeepOriginalPropsHiddenForChairs(MapWorld map, string activeZone)
        {
            for (int i = 0; i < chairHiddenRenderers.Count; i++)
            {
                var r = chairHiddenRenderers[i];
                if (r != null && r.enabled) r.enabled = false;
            }
            for (int i = 0; i < chairHiddenObjects.Count; i++)
            {
                var go = chairHiddenObjects[i];
                if (go != null && go.activeSelf) go.SetActive(false);
            }
            foreach (var tv in tempViews.Values)
            {
                if (tv?.Go != null && tv.Go.activeSelf)
                    HideChairObject(tv.Go);
            }
        }

        void HideChairRenderer(MeshRenderer r)
        {
            if (r == null || !r.enabled) return;
            r.enabled = false;
            chairHiddenRenderers.Add(r);
        }

        void HideChairObject(GameObject go)
        {
            if (go == null || !go.activeSelf) return;
            go.SetActive(false);
            chairHiddenObjects.Add(go);
        }

        void PlaceChairInstance(int index, Vector3 groundPos, float yawDeg, Vector3 scale, int layer)
        {
            GameObject go;
            if (index < chairPool.Count)
            {
                go = chairPool[index];
            }
            else
            {
                go = new GameObject($"ChairIllusion_{index}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(chairRootGo.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = cachedChairMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = cachedChairMaterials;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                chairPool.Add(go);
            }

            if (go.layer != layer) go.layer = layer;
            float yOffset = -cachedChairMinY * scale.y;
            go.transform.SetPositionAndRotation(
                new Vector3(groundPos.x, groundPos.y + yOffset, groundPos.z),
                Quaternion.Euler(0f, yawDeg, 0f));
            go.transform.localScale = scale;
            if (!go.activeSelf) go.SetActive(true);
        }

        void RestoreHiddenRenderersForChairs()
        {
            for (int i = 0; i < chairHiddenRenderers.Count; i++)
            {
                var r = chairHiddenRenderers[i];
                if (r != null) r.enabled = true;
            }
            chairHiddenRenderers.Clear();

            for (int i = 0; i < chairHiddenObjects.Count; i++)
            {
                var go = chairHiddenObjects[i];
                if (go != null) go.SetActive(true);
            }
            chairHiddenObjects.Clear();
        }

        void RestoreFromChairIllusion()
        {
            chairIllusionShown = false;
            chairIllusionZone = null;
            RestoreHiddenRenderersForChairs();
            if (chairRootGo != null && chairRootGo.activeSelf)
                chairRootGo.SetActive(false);
            for (int i = 0; i < chairPoolActiveCount && i < chairPool.Count; i++)
            {
                if (chairPool[i] != null && chairPool[i].activeSelf)
                    chairPool[i].SetActive(false);
            }
            chairPoolActiveCount = 0;
        }

        void DisposeChairIllusion()
        {
            if (chairIllusionShown)
                RestoreFromChairIllusion();
            chairHiddenRenderers.Clear();
            chairHiddenObjects.Clear();
            chairBuildings.Clear();
            chairBuildingShadowProxies.Clear();
            chairBuildingsMap = null;
            chairPool.Clear();
            chairPoolActiveCount = 0;
            SafeDestroy(chairRootGo);
            chairRootGo = null;
        }
    }
}
