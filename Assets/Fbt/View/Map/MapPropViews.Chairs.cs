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
        static Material[] cachedChairTintedMaterials;
        static bool chairAssetAttempted;
        static float cachedChairBaseHeight = 1f;
        static float cachedChairBaseFoot = 0.54f;
        static float cachedChairMinY;
        static readonly int ChairBaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ChairEmissionId = Shader.PropertyToID("_EmissionColor");
#if UNITY_EDITOR
        static bool chairReloadHooked;
#endif

        struct ChairPoolEntry
        {
            public GameObject Go;
            public MeshRenderer Renderer;
        }

        GameObject chairRootGo;
        readonly List<ChairPoolEntry> chairPool = new List<ChairPoolEntry>(256);
        readonly List<MeshRenderer> chairHiddenPropRenderers = new List<MeshRenderer>(256);
        readonly List<GameObject> chairHiddenPropObjects = new List<GameObject>(128);
        readonly List<MeshRenderer> chairHiddenBuildingRenderers = new List<MeshRenderer>(256);
        readonly List<ChairBuildingSlot> chairBuildings = new List<ChairBuildingSlot>(140);
        readonly List<MeshRenderer> chairBuildingShadowProxies = new List<MeshRenderer>(24);
        MaterialPropertyBlock chairPropBlock;
        MapWorld chairBuildingsMap;
        bool chairIllusionShown;
        bool chairBuildingsHidden;
        bool chairGlitchRealityFlash;
        bool chairExiting;
        float chairTransClock;
        float chairExitClock;
        string chairIllusionZone;
        int chairPoolActiveCount;

        // Ambient 3rd-route street omen (70+ Nanaya, outside full Chairs vision):
        // quietly replaces 1-2 distant peripheral benches/lamps with an uncanny wooden chair that snaps back when approached.
        const int MaxOmenChairs = 4;
        readonly int[] omenSlotIndices = { -1, -1, -1, -1 };
        readonly ChairPoolEntry[] omenChairEntries = new ChairPoolEntry[MaxOmenChairs];
        GameObject omenChairRootGo;
        int omenWindowId = -1;
        string omenZone;

        // Ambient 3rd-route parked-car headlight flickers (65+ madness, purely visual lightweight ground beams, 0 URP lights).
        static Mesh sharedCarBeamMesh;
        static Material sharedCarBeamMat;
        static readonly int CarBeamColorId = Shader.PropertyToID("_Color");
        GameObject carFlashRootGo;
        MeshRenderer carFlashRenderer;
        MaterialPropertyBlock carFlashPropBlock;
        int carFlashSlotIdx = -1;
        float carFlashTimer;
        float carFlashCooldown = 9.5f;
        int carFlashSeed = 31;

        static bool EnsureChairTemplate()
        {
            if (cachedChairMesh != null && cachedChairTintedMaterials != null && cachedChairTintedMaterials.Length > 0)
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
                    DisposeChairStaticMaterials();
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
            cachedChairTintedMaterials = new Material[cachedChairMaterials.Length];
            for (int i = 0; i < cachedChairMaterials.Length; i++)
            {
                var src = cachedChairMaterials[i];
                if (src == null) continue;
                var clone = new Material(src) { hideFlags = HideFlags.HideAndDontSave };
                clone.EnableKeyword("_EMISSION");
                clone.SetColor(ChairEmissionId, Color.black);
                cachedChairTintedMaterials[i] = clone;
            }
            var b = cachedChairMesh.bounds;
            cachedChairBaseHeight = Mathf.Max(0.05f, b.size.y);
            cachedChairBaseFoot = Mathf.Max(0.05f, Mathf.Max(b.size.x, b.size.z));
            cachedChairMinY = b.min.y;
            return true;
        }

        static void DisposeChairStaticMaterials()
        {
            if (cachedChairTintedMaterials == null) return;
            for (int i = 0; i < cachedChairTintedMaterials.Length; i++)
            {
                var m = cachedChairTintedMaterials[i];
                if (m == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(m);
                else UnityEngine.Object.DestroyImmediate(m);
            }
            cachedChairTintedMaterials = null;
        }

        static bool TryGetAmbientMadnessState(Unit ownUnit, out LocalIllusionState state)
        {
            if (ownUnit != null && ownUnit.IsAlive)
            {
                var abilities = ownUnit.Abilities;
                for (int i = 0; i < abilities.Count; i++)
                {
                    if (abilities[i] is ILocalIllusionAbility ill
                        && ill.TryGetLocalIllusionState(ownUnit, out state)
                        && state.SchizoRouteAmbient)
                        return true;
                }
            }
            state = default;
            return false;
        }

        static bool TryGetChairIllusionState(Unit ownUnit, out LocalIllusionState state)
        {
            if (ownUnit != null && ownUnit.IsAlive)
            {
                var abilities = ownUnit.Abilities;
                for (int i = 0; i < abilities.Count; i++)
                {
                    if (abilities[i] is ILocalIllusionAbility ill
                        && ill.TryGetLocalIllusionState(ownUnit, out state)
                        && state.Active && state.ReplacePropsWithChairs)
                        return true;
                }
            }
            state = default;
            return false;
        }

        static float ChairHash01(int seed)
        {
            unchecked
            {
                uint x = (uint)seed * 747796405u + 2891336453u;
                x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFu) / 65535f;
            }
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
            LocalIllusionState state = default;
            bool active = !backdropHidden && TryGetChairIllusionState(ownUnit, out state);
            if (!active)
            {
                if (chairIllusionShown)
                {
                    bool canExitGlitch = !backdropHidden && ownUnit != null && ownUnit.IsAlive
                        && string.Equals(chairIllusionZone, activeZone, StringComparison.Ordinal);
                    if (canExitGlitch)
                    {
                        if (!chairExiting)
                        {
                            chairExiting = true;
                            chairExitClock = 0f;
                        }
                        chairExitClock += Time.deltaTime;
                        const float ExitDuration = 0.24f;
                        if (chairExitClock < ExitDuration)
                        {
                            bool showReality = (chairExitClock < 0.06f)
                                || (chairExitClock >= 0.11f && chairExitClock < 0.17f)
                                || (chairExitClock >= 0.21f);
                            ApplyChairRealityGlitchFlash(showReality);
                            return;
                        }
                    }
                    RestoreFromChairIllusion();
                }
                SyncAmbientOmenChairs(ownWorld, ownUnit, activeZone);
                return;
            }

            ClearAmbientOmenChairs();
            if (!EnsureChairTemplate() || rootGo == null)
                return;

            chairExiting = false;
            chairExitClock = 0f;
            bool inArena = string.Equals(activeZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            bool hideBuildings = inArena && !state.ChairsCombatPaused;
            if (inArena) EnsureChairBuildingsCollected(map);

            if (chairRootGo == null)
            {
                chairRootGo = new GameObject("ChairIllusionProps") { hideFlags = HideFlags.DontSave };
                chairRootGo.transform.SetParent(rootGo.transform, false);
            }

            // First activation or zone switch: restore any prior hidden renderers and re-capture cleanly.
            if (!chairIllusionShown || !string.Equals(chairIllusionZone, activeZone, StringComparison.Ordinal))
            {
                if (chairIllusionShown)
                    RestoreAllHiddenForChairs();
                chairIllusionShown = true;
                chairIllusionZone = activeZone;
                chairTransClock = 0f;
                chairGlitchRealityFlash = false;
                HideOriginalPropsForChairs(activeZone);
                if (hideBuildings)
                    HideChairBuildings();
                else
                    chairBuildingsHidden = false;
            }
            else
            {
                chairTransClock += Time.deltaTime;
                if (hideBuildings && !chairBuildingsHidden)
                    HideChairBuildings();
                else if (!hideBuildings && chairBuildingsHidden)
                    RestoreChairBuildings();
            }

            // Rapid reality <-> chair stutter during the first 0.34 s so the hallucination snaps in like a Tsukihime perception break.
            bool enterRealityFlash = (chairTransClock >= 0.055f && chairTransClock < 0.105f)
                || (chairTransClock >= 0.175f && chairTransClock < 0.22f);
            ApplyChairRealityGlitchFlash(enterRealityFlash);
            if (!enterRealityFlash)
            {
                if (!chairRootGo.activeSelf)
                    chairRootGo.SetActive(true);
                // Re-hide any prop or building renderers that SyncCore or occluder passes may have touched.
                KeepOriginalPropsHiddenForChairs(hideBuildings);
            }

            Vector3 heroWorld = ownUnit != null ? WorldScale.ToWorld(ownUnit.Position) : Vector3.zero;
            float dangerMeters = state.ChairDangerRadius > 1f
                ? state.ChairDangerRadius * WorldScale.MetersPerUnit
                : 2.6f;
            float stackRatio = state.ChairsStacksMax > 0
                ? Mathf.Clamp01(state.ChairsStacksGained / (float)state.ChairsStacksMax)
                : 0f;
            float strain01 = Mathf.Clamp01(state.ChairStrain01);
            float now = Time.time;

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
                float propExtentMeters;
                if (slot.ShownMode == 2 && dynProps != null && slotStamp.Length == slots.Length && slotStamp[i] == syncStamp)
                {
                    var dp = dynProps[slotDynIdx[i]];
                    var p = WorldScale.ToWorld(dp.Position);
                    float y = SamplePropGroundY(p.x, p.z) + dp.CurrentHeight * WorldScale.MetersPerUnit;
                    worldPos = new Vector3(p.x, y, p.z);
                    yawDeg = -dp.YawRad * Mathf.Rad2Deg;
                    propExtentMeters = dp.Radius * WorldScale.MetersPerUnit;
                }
                else
                {
                    var p = WorldScale.ToWorld(slot.Def.Position);
                    float y = SamplePropGroundY(p.x, p.z);
                    worldPos = new Vector3(p.x, y, p.z);
                    yawDeg = -slot.Def.YawRad * Mathf.Rad2Deg;
                    propExtentMeters = slot.Def.SpatialExtent * WorldScale.MetersPerUnit;
                }

                float s = ChairTargetHeightMeters(slot.Def.Kind) / cachedChairBaseHeight;
                float edgeDist = ComputeChairHorizDist(heroWorld, worldPos) - propExtentMeters;
                PlaceHauntedChair(used++, slot.Def.Id, worldPos, yawDeg, new Vector3(s, s, s), slot.Layer,
                    heroWorld, edgeDist, dangerMeters, stackRatio, strain01, state.ChairsCombatPaused, isBuilding: false, now);
            }

            int tempSeed = 9001;
            foreach (var tv in tempViews.Values)
            {
                if (tv == null || tv.Go == null) continue;
                var pos = tv.Go.transform.position;
                float y = SamplePropGroundY(pos.x, pos.z);
                float yawDeg = tv.Go.transform.eulerAngles.y;
                float s = ChairTargetHeightMeters(tv.Kind) / cachedChairBaseHeight;
                var worldPos = new Vector3(pos.x, y, pos.z);
                float edgeDist = ComputeChairHorizDist(heroWorld, worldPos) - 0.55f;
                PlaceHauntedChair(used++, tempSeed++, worldPos, yawDeg, new Vector3(s, s, s), tv.Go.layer,
                    heroWorld, edgeDist, dangerMeters, stackRatio, strain01, state.ChairsCombatPaused, isBuilding: false, now);
            }

            // Replace Fuyuki Arena buildings with giant building-sized wooden chairs outside combat (restore real walls during combat for dash/wall-kick readability).
            if (hideBuildings)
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
                    var closestWall = wb.ClosestPoint(new Vector3(heroWorld.x, wb.center.y, heroWorld.z));
                    float edgeDist = ComputeChairHorizDist(heroWorld, closestWall);
                    PlaceHauntedChair(used++, 50000 + i, basePos, b.YawDeg, new Vector3(scaleXZ, scaleY, scaleXZ), b.Layer,
                        heroWorld, edgeDist, dangerMeters, stackRatio, strain01, combatPaused: false, isBuilding: true, now);
                }
            }

            for (int i = used; i < chairPoolActiveCount; i++)
            {
                if (i < chairPool.Count && chairPool[i].Go != null && chairPool[i].Go.activeSelf)
                    chairPool[i].Go.SetActive(false);
            }
            chairPoolActiveCount = used;
        }

        static float ComputeChairHorizDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void ApplyChairRealityGlitchFlash(bool showReality)
        {
            if (chairGlitchRealityFlash == showReality) return;
            chairGlitchRealityFlash = showReality;
            if (chairRootGo != null)
                chairRootGo.SetActive(!showReality);

            for (int i = 0; i < chairHiddenPropRenderers.Count; i++)
            {
                var r = chairHiddenPropRenderers[i];
                if (r != null) r.enabled = showReality;
            }
            for (int i = 0; i < chairHiddenPropObjects.Count; i++)
            {
                var go = chairHiddenPropObjects[i];
                if (go != null) go.SetActive(showReality);
            }
            if (chairBuildingsHidden)
            {
                for (int i = 0; i < chairHiddenBuildingRenderers.Count; i++)
                {
                    var r = chairHiddenBuildingRenderers[i];
                    if (r != null) r.enabled = showReality;
                }
            }
        }

        void HideOriginalPropsForChairs(string activeZone)
        {
            chairHiddenPropRenderers.Clear();
            chairHiddenPropObjects.Clear();

            for (int i = 0; i < treeChunks.Count; i++)
            {
                var ch = treeChunks[i];
                if (ch == null) continue;
                HideChairPropRenderer(ch.ChunkRenderer);
                HideChairPropRenderer(ch.ShadowProxyRenderer);
                for (int t = 0; t < ch.TreeRenderers.Count; t++)
                    HideChairPropRenderer(ch.TreeRenderers[t]);
            }

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;
                if (!string.Equals(slot.ZoneName, activeZone, StringComparison.Ordinal)) continue;
                HideChairPropObject(slot.StandingProxy);
                HideChairPropObject(slot.LampGlowProxy);
                HideChairPropObject(slot.RestingProxy);
                HideChairPropRenderer(slot.LampOriginalRenderer);
                HideChairPropRenderer(slot.TreeSourceRenderer);
            }

            foreach (var tv in tempViews.Values)
            {
                if (tv?.Go != null)
                    HideChairPropObject(tv.Go);
            }
        }

        void HideChairBuildings()
        {
            chairHiddenBuildingRenderers.Clear();
            for (int i = 0; i < chairBuildings.Count; i++)
            {
                var rs = chairBuildings[i]?.Renderers;
                if (rs == null) continue;
                for (int r = 0; r < rs.Count; r++)
                    HideChairBuildingRenderer(rs[r]);
            }
            for (int i = 0; i < chairBuildingShadowProxies.Count; i++)
                HideChairBuildingRenderer(chairBuildingShadowProxies[i]);
            chairBuildingsHidden = true;
        }

        void RestoreChairBuildings()
        {
            for (int i = 0; i < chairHiddenBuildingRenderers.Count; i++)
            {
                var r = chairHiddenBuildingRenderers[i];
                if (r != null) r.enabled = true;
            }
            chairHiddenBuildingRenderers.Clear();
            chairBuildingsHidden = false;
        }

        void KeepOriginalPropsHiddenForChairs(bool hideBuildings)
        {
            for (int i = 0; i < chairHiddenPropRenderers.Count; i++)
            {
                var r = chairHiddenPropRenderers[i];
                if (r != null && r.enabled) r.enabled = false;
            }
            for (int i = 0; i < chairHiddenPropObjects.Count; i++)
            {
                var go = chairHiddenPropObjects[i];
                if (go != null && go.activeSelf) go.SetActive(false);
            }
            foreach (var tv in tempViews.Values)
            {
                if (tv?.Go != null && tv.Go.activeSelf)
                    HideChairPropObject(tv.Go);
            }
            if (hideBuildings && chairBuildingsHidden)
            {
                for (int i = 0; i < chairHiddenBuildingRenderers.Count; i++)
                {
                    var r = chairHiddenBuildingRenderers[i];
                    if (r != null && r.enabled) r.enabled = false;
                }
            }
        }

        void HideChairPropRenderer(MeshRenderer r)
        {
            if (r == null || !r.enabled) return;
            r.enabled = false;
            chairHiddenPropRenderers.Add(r);
        }

        void HideChairBuildingRenderer(MeshRenderer r)
        {
            if (r == null || !r.enabled) return;
            r.enabled = false;
            chairHiddenBuildingRenderers.Add(r);
        }

        void HideChairPropObject(GameObject go)
        {
            if (go == null || !go.activeSelf) return;
            go.SetActive(false);
            chairHiddenPropObjects.Add(go);
        }

        void PlaceHauntedChair(
            int index, int seed, Vector3 groundPos, float baseYawDeg, Vector3 baseScale, int layer,
            Vector3 heroWorld, float edgeDist, float dangerMeters, float stackRatio, float strain01,
            bool combatPaused, bool isBuilding, float now)
        {
            ChairPoolEntry entry;
            if (index < chairPool.Count)
            {
                entry = chairPool[index];
            }
            else
            {
                var go = new GameObject($"ChairIllusion_{index}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(chairRootGo.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = cachedChairMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = cachedChairTintedMaterials ?? cachedChairMaterials;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                entry = new ChairPoolEntry { Go = go, Renderer = mr };
                chairPool.Add(entry);
            }

            if (entry.Go.layer != layer) entry.Go.layer = layer;

            float h1 = ChairHash01(seed * 73 + 11);
            float h2 = ChairHash01(seed * 137 + 29);

            // Staggered elastic pop-in during entry so chairs ripple across the street.
            float stagger = (index % 7) * 0.022f;
            float popT = Mathf.Clamp01((chairTransClock - stagger) / 0.28f);
            float popScale = popT < 1f
                ? (popT < 0.55f
                    ? Mathf.Lerp(0.84f, 1.08f, popT / 0.55f)
                    : Mathf.Lerp(1.08f, 1.0f, (popT - 0.55f) / 0.45f))
                : 1f;

            float danger01 = combatPaused
                ? 0f
                : Mathf.Clamp01(1f - Mathf.InverseLerp(dangerMeters - 0.35f, dangerMeters + (isBuilding ? 1.35f : 1.15f), edgeDist));

            float yaw = baseYawDeg;
            float pitch = 0f;
            float roll = 0f;
            float hopY = 0f;

            if (!isBuilding)
            {
                // Uncanny crooked posture + slow swivel toward Tohno when he steps nearby.
                pitch = (h1 * 2f - 1f) * 5.2f;
                roll = (h2 * 2f - 1f) * 5.2f;

                float watch01 = combatPaused
                    ? 0f
                    : Mathf.Clamp01(1f - Mathf.InverseLerp(dangerMeters * 0.75f, dangerMeters + 3.4f, edgeDist));
                if (watch01 > 0.01f)
                {
                    float dx = heroWorld.x - groundPos.x;
                    float dz = heroWorld.z - groundPos.z;
                    if (dx * dx + dz * dz > 0.04f)
                    {
                        float toHeroYaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                        yaw = Mathf.LerpAngle(baseYawDeg, toHeroYaw, watch01 * (0.42f + 0.48f * stackRatio));
                    }
                }

                if (danger01 > 0.01f)
                {
                    float vib = danger01 * (0.35f + 0.65f * stackRatio) * (0.35f + 0.65f * strain01);
                    float freq = 24f + h1 * 14f;
                    yaw += Mathf.Sin(now * freq + seed) * (3.8f * vib);
                    roll += Mathf.Cos(now * (freq * 1.17f) + seed * 0.7f) * (3.2f * vib);
                    hopY = Mathf.Abs(Mathf.Sin(now * 19f + seed)) * 0.032f * vib;
                }
            }
            else if (danger01 > 0.05f)
            {
                float vib = danger01 * (0.30f + 0.70f * stackRatio);
                roll = Mathf.Sin(now * (15f + h1 * 6f) + seed) * (0.95f * vib);
            }

            Vector3 scale = baseScale * popScale;
            float yOffset = -cachedChairMinY * scale.y;
            entry.Go.transform.SetPositionAndRotation(
                new Vector3(groundPos.x, groundPos.y + yOffset + hopY, groundPos.z),
                Quaternion.Euler(pitch, yaw, roll));
            entry.Go.transform.localScale = scale;

            if (entry.Renderer != null)
            {
                chairPropBlock ??= new MaterialPropertyBlock();
                var eerieWood = new Color(0.58f, 0.50f, 0.45f, 1f);
                var bloodWood = new Color(0.30f, 0.06f, 0.07f, 1f);
                float tintT = combatPaused ? stackRatio * 0.25f : Mathf.Clamp01(stackRatio * 0.45f + danger01 * 0.58f);
                var baseCol = Color.Lerp(eerieWood, bloodWood, tintT);

                float pulse = 0.55f + 0.45f * Mathf.Sin(now * (5.2f + stackRatio * 5.5f) + h1 * 6.283f);
                float emitStrength = combatPaused
                    ? stackRatio * 0.03f
                    : danger01 * (0.22f + 0.36f * stackRatio) * pulse + stackRatio * 0.04f;
                var emitCol = new Color(0.76f, 0.01f, 0.03f, 1f) * emitStrength;

                chairPropBlock.SetColor(ChairBaseColorId, baseCol);
                chairPropBlock.SetColor(ChairEmissionId, emitCol);
                entry.Renderer.SetPropertyBlock(chairPropBlock);
            }

            if (!entry.Go.activeSelf) entry.Go.SetActive(true);
        }

        void RestoreAllHiddenForChairs()
        {
            for (int i = 0; i < chairHiddenPropRenderers.Count; i++)
            {
                var r = chairHiddenPropRenderers[i];
                if (r != null) r.enabled = true;
            }
            chairHiddenPropRenderers.Clear();

            for (int i = 0; i < chairHiddenPropObjects.Count; i++)
            {
                var go = chairHiddenPropObjects[i];
                if (go != null) go.SetActive(true);
            }
            chairHiddenPropObjects.Clear();

            RestoreChairBuildings();
            chairGlitchRealityFlash = false;
        }

        void RestoreFromChairIllusion()
        {
            chairIllusionShown = false;
            chairExiting = false;
            chairExitClock = 0f;
            chairTransClock = 0f;
            chairIllusionZone = null;
            RestoreAllHiddenForChairs();
            if (chairRootGo != null && chairRootGo.activeSelf)
                chairRootGo.SetActive(false);
            for (int i = 0; i < chairPoolActiveCount && i < chairPool.Count; i++)
            {
                if (chairPool[i].Go != null && chairPool[i].Go.activeSelf)
                    chairPool[i].Go.SetActive(false);
            }
            chairPoolActiveCount = 0;
        }

        void SyncAmbientOmenChairs(Simulation ownWorld, Unit ownUnit, string activeZone)
        {
            if (backdropHidden || ownUnit == null || !ownUnit.IsAlive
                || !string.Equals(activeZone, MapWorld.ArenaZone, StringComparison.Ordinal)
                || !TryGetAmbientMadnessState(ownUnit, out var amb)
                || amb.MansionFlashbackActive)
            {
                ClearAmbientOmenChairs();
                ClearAmbientCarHeadlights();
                return;
            }
            SyncAmbientCarHeadlights(ownUnit, activeZone, amb);
            if (amb.MadnessLevel01 < 0.24f)
            {
                ClearAmbientOmenChairs();
                return;
            }
            // Opening Mystic Eyes (Glasses OFF) cuts through peripheral omen chairs cleanly!
            if (amb.GlassesOffActive)
            {
                ClearAmbientOmenChairs();
                return;
            }
            if (!EnsureChairTemplate() || rootGo == null || slots == null || slots.Length == 0)
            {
                ClearAmbientOmenChairs();
                return;
            }

            float now = Time.time;
            int winId = Mathf.FloorToInt(now / 11.5f);
            Vector3 heroWorld = WorldScale.ToWorld(ownUnit.Position);
            bool needReselect = winId != omenWindowId || !string.Equals(omenZone, activeZone, StringComparison.Ordinal);

            if (needReselect)
            {
                ClearAmbientOmenChairs();
                omenWindowId = winId;
                omenZone = activeZone;
                int desired = amb.MadnessLevel01 >= 0.64f ? 4 : (amb.MadnessLevel01 >= 0.44f ? 3 : 2);
                int picked = 0;
                int stride = Mathf.Max(1, slots.Length / 17);
                int start = Mathf.Abs(winId * 37 + 13) % slots.Length;
                for (int step = 0; step < slots.Length && picked < desired; step++)
                {
                    int idx = (start + step * stride) % slots.Length;
                    var sl = slots[idx];
                    if (sl == null || sl.IsProceduralClutter) continue;
                    if (!string.Equals(sl.ZoneName, activeZone, StringComparison.Ordinal)) continue;
                    if (sl.ShownMode != 0) continue; // Static untouched only
                    if (sl.Def.Kind != MapPropKind.Bench && sl.Def.Kind != MapPropKind.StreetLamp && sl.Def.Kind != MapPropKind.VendingMachine)
                        continue;
                    var p = WorldScale.ToWorld(sl.Def.Position);
                    float dist = ComputeChairHorizDist(heroWorld, p);
                    if (dist < 6.8f || dist > 19.5f) continue;
                    bool dup = false;
                    for (int k = 0; k < picked; k++)
                        if (omenSlotIndices[k] == idx) { dup = true; break; }
                    if (dup) continue;
                    omenSlotIndices[picked++] = idx;
                    SetOmenSlotHidden(sl, hidden: true);
                }
            }

            if (omenChairRootGo == null)
            {
                omenChairRootGo = new GameObject("OmenChairProps") { hideFlags = HideFlags.DontSave };
                omenChairRootGo.transform.SetParent(rootGo.transform, false);
            }
            if (!omenChairRootGo.activeSelf) omenChairRootGo.SetActive(true);

            for (int i = 0; i < MaxOmenChairs; i++)
            {
                int idx = omenSlotIndices[i];
                if (idx < 0 || idx >= slots.Length)
                {
                    if (omenChairEntries[i].Go != null && omenChairEntries[i].Go.activeSelf)
                        omenChairEntries[i].Go.SetActive(false);
                    continue;
                }
                var sl = slots[idx];
                if (sl == null || sl.ShownMode != 0)
                {
                    ReleaseOmenSlot(i);
                    continue;
                }
                var p = WorldScale.ToWorld(sl.Def.Position);
                float dist = ComputeChairHorizDist(heroWorld, p);
                // Snap back to reality the instant Tohno approaches closely ("did I just imagine that?").
                if (dist < 5.6f || dist > 26f)
                {
                    ReleaseOmenSlot(i);
                    continue;
                }
                SetOmenSlotHidden(sl, hidden: true);

                var entry = omenChairEntries[i];
                if (entry.Go == null)
                {
                    var go = new GameObject($"OmenChair_{i}") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(omenChairRootGo.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = cachedChairMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = cachedChairTintedMaterials ?? cachedChairMaterials;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    entry = new ChairPoolEntry { Go = go, Renderer = mr };
                    omenChairEntries[i] = entry;
                }
                if (entry.Go.layer != sl.Layer) entry.Go.layer = sl.Layer;
                float y = SamplePropGroundY(p.x, p.z);
                float s = ChairTargetHeightMeters(sl.Def.Kind) / cachedChairBaseHeight;
                float dx = heroWorld.x - p.x;
                float dz = heroWorld.z - p.z;
                float toHeroYaw = dx * dx + dz * dz > 0.04f ? Mathf.Atan2(dx, dz) * Mathf.Rad2Deg : (-sl.Def.YawRad * Mathf.Rad2Deg);
                float yOff = -cachedChairMinY * s;
                entry.Go.transform.SetPositionAndRotation(
                    new Vector3(p.x, y + yOff, p.z),
                    Quaternion.Euler(3.5f, toHeroYaw, -3.0f));
                entry.Go.transform.localScale = new Vector3(s, s, s);
                if (entry.Renderer != null)
                {
                    chairPropBlock ??= new MaterialPropertyBlock();
                    chairPropBlock.SetColor(ChairBaseColorId, new Color(0.50f, 0.36f, 0.34f, 1f));
                    float pulse = 0.45f + 0.55f * Mathf.Sin(now * 3.8f + i * 2.1f);
                    chairPropBlock.SetColor(ChairEmissionId, new Color(0.76f, 0.01f, 0.03f, 1f) * (0.10f * pulse));
                    entry.Renderer.SetPropertyBlock(chairPropBlock);
                }
                if (!entry.Go.activeSelf) entry.Go.SetActive(true);
            }
        }

        static void SetOmenSlotHidden(PropSlot slot, bool hidden)
        {
            if (slot == null) return;
            if (slot.StandingProxy != null && slot.StandingProxy.activeSelf == hidden)
                slot.StandingProxy.SetActive(!hidden);
            if (slot.LampGlowProxy != null && slot.LampGlowProxy.activeSelf == hidden)
                slot.LampGlowProxy.SetActive(!hidden);
            if (slot.LampOriginalRenderer != null && slot.LampOriginalRenderer.enabled == hidden)
                slot.LampOriginalRenderer.enabled = !hidden;
        }

        void ReleaseOmenSlot(int omenIdx)
        {
            int idx = omenSlotIndices[omenIdx];
            if (idx >= 0 && slots != null && idx < slots.Length)
                SetOmenSlotHidden(slots[idx], hidden: false);
            omenSlotIndices[omenIdx] = -1;
            if (omenChairEntries[omenIdx].Go != null && omenChairEntries[omenIdx].Go.activeSelf)
                omenChairEntries[omenIdx].Go.SetActive(false);
        }

        void ClearAmbientOmenChairs()
        {
            for (int i = 0; i < MaxOmenChairs; i++)
                ReleaseOmenSlot(i);
            omenWindowId = -1;
            omenZone = null;
            if (omenChairRootGo != null && omenChairRootGo.activeSelf)
                omenChairRootGo.SetActive(false);
        }

        void SyncAmbientCarHeadlights(Unit ownUnit, string activeZone, in LocalIllusionState amb)
        {
            if (amb.MadnessLevel01 < 0.30f || rootGo == null || slots == null || slots.Length == 0)
            {
                ClearAmbientCarHeadlights();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            var heroWorld = WorldScale.ToWorld(ownUnit.Position);

            if (carFlashSlotIdx >= 0)
            {
                carFlashTimer += dt;
                bool validSlot = carFlashSlotIdx < slots.Length && slots[carFlashSlotIdx] != null && slots[carFlashSlotIdx].ShownMode == 0;
                if (!validSlot || carFlashTimer >= 0.82f)
                {
                    ClearAmbientCarHeadlights();
                    return;
                }
                if (carFlashRenderer != null)
                {
                    // Two quick eerie headlight/hazard blinks in the dark street.
                    float t = carFlashTimer;
                    float blink = (t < 0.16f || (t >= 0.28f && t < 0.56f)) ? 1f : 0.12f;
                    float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.56f) / 0.26f));
                    float alpha = 0.42f * blink * fadeOut;
                    carFlashPropBlock ??= new MaterialPropertyBlock();
                    var beamCol = amb.BloodEclipseActive
                        ? new Color(1.00f, 0.26f, 0.22f, alpha)
                        : new Color(1.00f, 0.92f, 0.68f, alpha);
                    carFlashPropBlock.SetColor(CarBeamColorId, beamCol);
                    carFlashRenderer.SetPropertyBlock(carFlashPropBlock);
                }
                return;
            }

            carFlashCooldown -= dt;
            if (carFlashCooldown > 0f) return;
            carFlashCooldown = Mathf.Lerp(15.5f, 9.0f, Mathf.Clamp01((amb.MadnessLevel01 - 0.30f) / 0.70f));
            carFlashSeed = unchecked(carFlashSeed * 1103515245 + 12345);

            int bestSlot = -1;
            float bestDist = float.PositiveInfinity;
            int start = Mathf.Abs(carFlashSeed) % slots.Length;
            for (int step = 0; step < slots.Length; step++)
            {
                int idx = (start + step) % slots.Length;
                var sl = slots[idx];
                if (sl == null || sl.Def.Kind != MapPropKind.Car || sl.ShownMode != 0) continue;
                if (!string.Equals(sl.ZoneName, activeZone, StringComparison.Ordinal)) continue;
                var p = WorldScale.ToWorld(sl.Def.Position);
                float d = ComputeChairHorizDist(heroWorld, p);
                if (d >= 5.5f && d <= 16.5f && d < bestDist)
                {
                    bestDist = d;
                    bestSlot = idx;
                }
            }
            if (bestSlot < 0) return;

            EnsureCarBeamAssets();
            if (sharedCarBeamMesh == null || sharedCarBeamMat == null) return;
            if (carFlashRootGo == null)
            {
                carFlashRootGo = new GameObject("AmbientCarHeadlights") { hideFlags = HideFlags.DontSave };
                carFlashRootGo.transform.SetParent(rootGo.transform, false);
                carFlashRootGo.AddComponent<MeshFilter>().sharedMesh = sharedCarBeamMesh;
                carFlashRenderer = carFlashRootGo.AddComponent<MeshRenderer>();
                carFlashRenderer.sharedMaterial = sharedCarBeamMat;
                carFlashRenderer.shadowCastingMode = ShadowCastingMode.Off;
                carFlashRenderer.receiveShadows = false;
            }

            var chosen = slots[bestSlot];
            var cp = WorldScale.ToWorld(chosen.Def.Position);
            float gy = SamplePropGroundY(cp.x, cp.z);
            float yawDeg = -chosen.Def.YawRad * Mathf.Rad2Deg;
            carFlashRootGo.layer = chosen.Layer;
            carFlashRootGo.transform.SetPositionAndRotation(
                new Vector3(cp.x, gy + 0.09f, cp.z),
                Quaternion.Euler(0f, yawDeg, 0f));
            if (!carFlashRootGo.activeSelf) carFlashRootGo.SetActive(true);
            carFlashSlotIdx = bestSlot;
            carFlashTimer = 0f;
        }

        void ClearAmbientCarHeadlights()
        {
            carFlashSlotIdx = -1;
            carFlashTimer = 0f;
            if (carFlashRootGo != null && carFlashRootGo.activeSelf)
                carFlashRootGo.SetActive(false);
        }

        static void EnsureCarBeamAssets()
        {
            if (sharedCarBeamMesh == null)
            {
                // Twin feathered trapezoidal headlight cones projecting forward (+Z) from a parked car's bumper (fading to 0 alpha at far tip).
                var m = new Mesh { name = "AmbientCarHeadlightCones", hideFlags = HideFlags.DontSave };
                m.vertices = new[]
                {
                    // Left headlight cone (near bumper -> far faded edge)
                    new Vector3(-0.62f, 0f, 1.85f), new Vector3(-0.22f, 0f, 1.85f),
                    new Vector3(-1.45f, 0f, 6.20f), new Vector3(-0.08f, 0f, 6.20f),
                    // Right headlight cone
                    new Vector3(0.22f, 0f, 1.85f), new Vector3(0.62f, 0f, 1.85f),
                    new Vector3(0.08f, 0f, 6.20f), new Vector3(1.45f, 0f, 6.20f),
                };
                m.colors = new[]
                {
                    new Color(1f, 1f, 1f, 0.85f), new Color(1f, 1f, 1f, 0.85f),
                    new Color(1f, 1f, 1f, 0.00f), new Color(1f, 1f, 1f, 0.00f),
                    new Color(1f, 1f, 1f, 0.85f), new Color(1f, 1f, 1f, 0.85f),
                    new Color(1f, 1f, 1f, 0.00f), new Color(1f, 1f, 1f, 0.00f),
                };
                m.triangles = new[] { 0, 2, 3, 0, 3, 1, 4, 6, 7, 4, 7, 5 };
                m.RecalculateNormals();
                sharedCarBeamMesh = m;
            }
            if (sharedCarBeamMat == null)
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "AmbientCarHeadlightMat", hideFlags = HideFlags.DontSave };
                    mat.renderQueue = (int)RenderQueue.Transparent + 10;
                    sharedCarBeamMat = mat;
                }
            }
        }

        void DisposeChairIllusion()
        {
            ClearAmbientOmenChairs();
            ClearAmbientCarHeadlights();
            if (chairIllusionShown)
                RestoreFromChairIllusion();
            chairHiddenPropRenderers.Clear();
            chairHiddenPropObjects.Clear();
            chairHiddenBuildingRenderers.Clear();
            chairBuildings.Clear();
            chairBuildingShadowProxies.Clear();
            chairBuildingsMap = null;
            chairPool.Clear();
            chairPoolActiveCount = 0;
            for (int i = 0; i < MaxOmenChairs; i++)
                omenChairEntries[i] = default;
            SafeDestroy(omenChairRootGo);
            omenChairRootGo = null;
            SafeDestroy(carFlashRootGo);
            carFlashRootGo = null;
            carFlashRenderer = null;
            SafeDestroy(chairRootGo);
            chairRootGo = null;
        }
    }
}
