using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Runtime visual controller for interactive map props (cars, vending machines, lamps/lanterns,
    /// benches, arena trees, non-blocking urban clutter, and W/R tossed objects):
    /// preserves all 4 Vector4 UV channels (fixing _VERTEX_PALETTE cars), lazily unlocks tree chunks
    /// on first kick or proximity highlight, keeps moved/landed props permanently at their resting spots,
    /// renders airborne shield halos and tumbling 3D prop projectiles, and restores scene renderers on dispose.
    /// </summary>
    internal sealed partial class MapPropViews
    {
        static readonly int InstanceColorId = Shader.PropertyToID("_InstanceColor");

        static readonly string[] BenchWoodMeshNames =
        {
            "NorthParkCedarWood",
            "sr_quay_wood",
            "RyuudouCourtyardWoodObs",
            "SchoolCampusWood",
            "MatouCourtyardObs_Timber",
            "NWOverlookBenchWood",
        };

        static readonly (string frameName, string glowName)[] CombinedLanternMeshes =
        {
            ("NorthParkLanternFrames", "NorthParkLanternGlow"),
            ("ChurchLanternFrames", "ChurchLanternGlow"),
            ("NWOverlookLanternFrame", "NWOverlookLanternGlow"),
            ("SouthFountainLampPoles", "SouthFountainLampGlows"),
            ("sr_lantern_frames", "sr_lantern_glow"),
            ("SchoolCampusLampFrames", "SchoolCampusLampGlows"),
        };

        sealed class TreeChunkGroup
        {
            public MeshRenderer ChunkRenderer;
            public MeshRenderer ShadowProxyRenderer;
            public Bounds WorldBounds;
            public readonly List<FuyukiTreeInstance> Trees = new List<FuyukiTreeInstance>(16);
            public readonly List<MeshRenderer> TreeRenderers = new List<MeshRenderer>(16);
            public bool Unlocked;
        }

        sealed class PropSlot
        {
            public MapPropDef Def;
            public GameObject StandingProxy;
            public MeshRenderer StandingRenderer;
            public GameObject LampGlowProxy;
            public Mesh LampGlowMesh;
            public Material[] LampGlowMaterials;
            public MeshRenderer LampOriginalRenderer;
            public MapNightLight LampLight;
            public FuyukiTreeInstance TreeInstance;
            public MeshFilter TreeSourceFilter;
            public MeshRenderer TreeSourceRenderer;
            public TreeChunkGroup TreeChunk;
            public bool HasTreeTint;
            public Color TreeTint = Color.white;
            public GameObject RestingProxy;
            public MeshRenderer RestingRenderer;
            public Mesh FlyMesh;
            public Material[] Materials;
            public Vector3 StandingCenter;
            public float HalfHeightMeters = 0.7f;
            public float RestingHalfHeight = 0.45f;
            public int Layer;
            public string ZoneName;
            public bool IsProceduralClutter;
            public byte ShownMode; // 0 = AtOrigin, 1 = InFlight, 2 = Resting/Airborne
            public bool ShownAirborne;
            public Num.Vector2 ShownRestPos;
            public long AirSampleTick = -1;
            public long AirSampleSpan = 1;
            public Num.Vector2 PrevAirPos;
            public Num.Vector2 CurAirPos;
            public float PrevAirHeight;
            public float CurAirHeight;
            public float PrevAirYaw;
            public float CurAirYaw;
            public Renderer[] SingleRendererCache;
            public bool HasMeshAnchors;
            public Vector3 LocalBottomAnchor;
            public Vector3 LocalTopAnchor;
        }

        sealed class TempPropView
        {
            public int PropId;
            public MapPropKind Kind;
            public bool SnowThemed;
            public GameObject Go;
            public MeshRenderer Renderer;
            public GameObject ShieldHaloGo;
            public MeshRenderer ShieldHaloRenderer;
            public float HalfHeightMeters;
            public bool Seen;
            public Renderer[] SingleRendererCache;
        }

        sealed class FlyingPropView
        {
            public int ProjectileId;
            public int PropId;
            public MapPropKind Kind;
            public GameObject Go;
            public MeshRenderer Renderer;
            public VfxPlayer.Effect TrailFx;
            public Color Tint = Color.white;
            public int BatBoostCount;
            public Vector3 LastPos;
            public Quaternion LastRot = Quaternion.identity;
            public bool Seen;
            public bool Hidden;
        }

        MapWorld boundMap;
        int boundPropCount = -1;
        GameObject rootGo;
        GameObject arenaRootGo;
        GameObject duelRootGo;
        PropSlot[] slots = Array.Empty<PropSlot>();
        int[] slotStamp = Array.Empty<int>();
        int[] slotDynIdx = Array.Empty<int>();
        int syncStamp;
        readonly List<TreeChunkGroup> treeChunks = new List<TreeChunkGroup>(32);
        readonly List<MeshRenderer> disabledOriginals = new List<MeshRenderer>(48);
        readonly List<MeshRenderer> enabledTreeRenderers = new List<MeshRenderer>(64);
        readonly List<MeshRenderer> trackedLampRenderers = new List<MeshRenderer>(48);
        readonly List<MapNightLight> trackedLights = new List<MapNightLight>(96);
        readonly List<Mesh> ownedMeshes = new List<Mesh>(128);
        readonly Dictionary<int, FlyingPropView> flying = new Dictionary<int, FlyingPropView>(16);
        readonly Dictionary<int, TempPropView> tempViews = new Dictionary<int, TempPropView>(32);
        readonly List<int> deadIds = new List<int>(16);
        readonly MapBuildingRiftView buildingRiftView = new MapBuildingRiftView();
        MaterialPropertyBlock treeTintBlock;
        bool lastClutterVisible;
        string lastShownZone;

        static string ResolvePropZoneName(MapWorld map, Num.Vector2 simPos)
        {
            if (map != null && map.Nav.IsLoaded)
            {
                byte z = map.Nav.ZoneId(simPos.X, simPos.Y);
                if (z != MapNavGrid.ZoneOutside)
                    return MapWorld.ZoneNameForId(z);
            }
            if (MapWorld.DuelZoneBounds.Contains(new Vector2(simPos.X, simPos.Y)))
                return MapWorld.DuelZone;
            return MapWorld.ArenaZone;
        }

        static bool IsInShownZone(MapWorld map, Num.Vector2 simPos, string activeZone)
        {
            if (!string.Equals(ResolvePropZoneName(map, simPos), activeZone, StringComparison.Ordinal))
                return false;
            if (map != null && string.Equals(activeZone, MapWorld.SnowZone, StringComparison.Ordinal))
            {
                int slot = MapNavGrid.SnowArenaSlotOf(simPos.X, simPos.Y);
                if (slot >= 0 && slot != map.ShownSnowSlot)
                    return false;
            }
            return true;
        }

        Transform GetZoneRootTransform(string zoneName)
        {
            if (string.Equals(zoneName, MapWorld.DuelZone, StringComparison.Ordinal) && duelRootGo != null)
                return duelRootGo.transform;
            return arenaRootGo != null ? arenaRootGo.transform : rootGo.transform;
        }

        public delegate Num.Vector2 ProjectilePosSampler(Projectile p, Simulation world, float t, bool own);

        internal bool TryGetPropVisual(int propId, out Renderer renderer, out Bounds worldBounds, out Vector3 baseAnchor, out Vector3 topAnchor)
        {
            if ((uint)propId < (uint)slots.Length)
            {
                var slot = slots[propId];
                if (slot != null && slot.ShownMode != 1 && slot.ShownMode != 3)
                {
                    bool isResting = slot.ShownMode == 2;
                    var r = GetActiveSlotRenderer(slot, isResting);
                    if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                    {
                        renderer = r;
                        worldBounds = r.bounds;
                        EnsureSlotMeshAnchors(slot, worldBounds);
                        if (isResting && slot.RestingProxy != null)
                        {
                            var tr = slot.RestingProxy.transform;
                            baseAnchor = tr.TransformPoint(slot.LocalBottomAnchor);
                            topAnchor = tr.TransformPoint(slot.LocalTopAnchor);
                        }
                        else
                        {
                            baseAnchor = slot.StandingCenter + slot.LocalBottomAnchor;
                            topAnchor = slot.LampLight != null
                                ? slot.LampLight.transform.position
                                : slot.StandingCenter + slot.LocalTopAnchor;
                        }
                        return true;
                    }
                }
            }
            if (tempViews.TryGetValue(propId, out var tv) && tv?.Renderer != null
                && tv.Renderer.enabled && tv.Renderer.gameObject.activeInHierarchy)
            {
                renderer = tv.Renderer;
                worldBounds = tv.Renderer.bounds;
                baseAnchor = new Vector3(worldBounds.center.x, worldBounds.min.y, worldBounds.center.z);
                topAnchor = new Vector3(worldBounds.center.x, worldBounds.max.y, worldBounds.center.z);
                return true;
            }
            foreach (var kv in flying)
            {
                var fv = kv.Value;
                if (fv == null || fv.PropId != propId || fv.Hidden || fv.Renderer == null
                    || !fv.Renderer.enabled || !fv.Renderer.gameObject.activeInHierarchy)
                    continue;
                renderer = fv.Renderer;
                worldBounds = fv.Renderer.bounds;
                baseAnchor = new Vector3(worldBounds.center.x, worldBounds.min.y, worldBounds.center.z);
                topAnchor = new Vector3(worldBounds.center.x, worldBounds.max.y, worldBounds.center.z);
                return true;
            }
            renderer = null;
            worldBounds = default;
            baseAnchor = default;
            topAnchor = default;
            return false;
        }

        static void EnsureSlotMeshAnchors(PropSlot slot, in Bounds fallbackWorldBounds)
        {
            if (slot.HasMeshAnchors) return;
            slot.HasMeshAnchors = true;
            var mesh = slot.FlyMesh;
            if (mesh != null && mesh.isReadable && mesh.vertexCount > 0)
            {
                var verts = mesh.vertices;
                var lb = mesh.bounds;
                float h = Mathf.Max(0.05f, lb.size.y);
                float botCut = lb.min.y + h * 0.14f;
                float topCut = lb.max.y - h * 0.14f;
                Vector3 botSum = Vector3.zero, topSum = Vector3.zero;
                int botN = 0, topN = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    var v = verts[i];
                    if (v.y <= botCut) { botSum += v; botN++; }
                    if (v.y >= topCut) { topSum += v; topN++; }
                }
                slot.LocalBottomAnchor = botN > 0
                    ? new Vector3(botSum.x / botN, lb.min.y, botSum.z / botN)
                    : new Vector3(0f, lb.min.y, 0f);
                slot.LocalTopAnchor = topN > 0
                    ? new Vector3(topSum.x / topN, lb.max.y, topSum.z / topN)
                    : new Vector3(0f, lb.max.y, 0f);
                return;
            }
            slot.LocalBottomAnchor = new Vector3(0f, -fallbackWorldBounds.extents.y, 0f);
            slot.LocalTopAnchor = new Vector3(0f, fallbackWorldBounds.extents.y, 0f);
        }

        float SamplePropGroundY(float worldX, float worldZ)
        {
            if (MapWorld.Current != null) return WorldScale.GroundY(worldX, worldZ);
            if (boundMap != null && boundMap.Nav.IsLoaded)
                return boundMap.Nav.GroundHeight(worldX / WorldScale.MetersPerUnit, worldZ / WorldScale.MetersPerUnit) * WorldScale.MetersPerUnit;
            return 0f;
        }

        bool backdropHidden;

        internal void SetBackdropHidden(bool hidden)
        {
            if (hidden == backdropHidden) return;
            backdropHidden = hidden;
            if (hidden)
            {
                if (chairIllusionShown) RestoreFromChairIllusion();
                buildingRiftView.HideForBackdrop();
                if (rootGo != null && rootGo.activeSelf) rootGo.SetActive(false);
                foreach (var view in flying.Values)
                {
                    if (view.Go != null && view.Go.activeSelf) view.Go.SetActive(false);
                    if (view.TrailFx != null) view.TrailFx.Hidden = true;
                }
            }
            else if (rootGo != null && !rootGo.activeSelf)
            {
                rootGo.SetActive(true);
            }
        }

        public void Sync(
            MapWorld map,
            Simulation ownWorld,
            float ownT,
            Simulation remoteWorld,
            float remoteT,
            int ownUnitId,
            bool worldPaused,
            ProjectilePosSampler samplePos,
            List<HoverOutlineRenderFeature.StatusDrawEntry> statusOut = null,
            List<HoverOutlineRenderFeature.GroundDecalEntry> decalOut = null)
        {
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.Map);
            try { SyncCore(map, ownWorld, ownT, remoteWorld, remoteT, ownUnitId, worldPaused, samplePos, statusOut, decalOut); }
            finally { PerfSpikeTracker.EndScope(PerfScope.Map, perfTok); }
        }

        void SyncCore(
            MapWorld map,
            Simulation ownWorld,
            float ownT,
            Simulation remoteWorld,
            float remoteT,
            int ownUnitId,
            bool worldPaused,
            ProjectilePosSampler samplePos,
            List<HoverOutlineRenderFeature.StatusDrawEntry> statusOut,
            List<HoverOutlineRenderFeature.GroundDecalEntry> decalOut)
        {
            if (backdropHidden) return;
            if (map == null || !map.Nav.IsLoaded || ownWorld == null)
            {
                if (boundMap != null) Dispose();
                else if (ownWorld != null)
                    StepDebris(worldPaused ? 0f : Mathf.Min(0.05f, Time.deltaTime) * ownWorld.GlobalTimeScale, inArena: true);
                return;
            }

            if (boundMap != map || boundPropCount != map.Nav.PropCount)
            {
                Dispose();
                Initialize(map);
            }

            if (rootGo == null) return;
            string activeZone = string.IsNullOrEmpty(map.ShownZone) ? MapWorld.ArenaZone : map.ShownZone;
            bool zoneChanged = !string.Equals(activeZone, lastShownZone, StringComparison.Ordinal);
            lastShownZone = activeZone;
            if (!rootGo.activeSelf) rootGo.SetActive(true);
            bool inArena = string.Equals(activeZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            bool inDuel = string.Equals(activeZone, MapWorld.DuelZone, StringComparison.Ordinal);
            if (arenaRootGo != null && arenaRootGo.activeSelf != inArena) arenaRootGo.SetActive(inArena);
            if (duelRootGo != null && duelRootGo.activeSelf != inDuel) duelRootGo.SetActive(inDuel);
            if (zoneChanged) ClearDebrisOnly();

            Unit ownUnit = ownUnitId >= 0 ? ownWorld.GetUnit(ownUnitId) : null;
            int ownTeam = ownUnit?.Team ?? -1;
            bool clutterVisible = ownWorld.HasInteractivePropBatter();
            bool clutterChanged = clutterVisible != lastClutterVisible;
            lastClutterVisible = clutterVisible;

            // 1. Sync static baked map props against Simulation.DynamicProps (AtOrigin / InFlight / Resting).
            int slotCount = slots.Length;
            if (slotStamp.Length != slotCount)
            {
                slotStamp = slotCount > 0 ? new int[slotCount] : Array.Empty<int>();
                slotDynIdx = slotCount > 0 ? new int[slotCount] : Array.Empty<int>();
                syncStamp = 0;
            }
            if (++syncStamp == int.MaxValue)
            {
                Array.Clear(slotStamp, 0, slotCount);
                syncStamp = 1;
            }
            var dynProps = ownWorld.DynamicProps;
            for (int d = 0; d < dynProps.Count; d++)
            {
                int id = dynProps[d].Id;
                if ((uint)id < (uint)slotCount && slotStamp[id] != syncStamp)
                {
                    slotStamp[id] = syncStamp;
                    slotDynIdx[id] = d;
                }
            }

            for (int i = 0; i < slotCount; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;

                if (slot.IsProceduralClutter && !clutterVisible)
                {
                    if (slot.StandingProxy != null && slot.StandingProxy.activeSelf) slot.StandingProxy.SetActive(false);
                    if (slot.RestingProxy != null && slot.RestingProxy.activeSelf) slot.RestingProxy.SetActive(false);
                    continue;
                }

                var dp = slotStamp[i] == syncStamp ? dynProps[slotDynIdx[i]] : null;
                byte desiredMode = dp == null ? (byte)0
                    : dp.State == DynamicPropState.InFlight ? (byte)1
                    : dp.State == DynamicPropState.Broken ? (byte)3
                    : (byte)2;

                bool isAirborne = desiredMode == 2 && dp != null && dp.State == DynamicPropState.Airborne;
                bool modeChanged = desiredMode != slot.ShownMode || isAirborne != slot.ShownAirborne
                    || (slot.IsProceduralClutter && clutterChanged);
                bool restMoved = desiredMode == 2 && dp != null
                    && (isAirborne || Num.Vector2.DistanceSquared(dp.Position, slot.ShownRestPos) > 1e-2f);

                if (!modeChanged && !restMoved) continue;

                byte prevMode = slot.ShownMode;
                bool wasAirborne = slot.ShownAirborne;
                slot.ShownMode = desiredMode;
                slot.ShownAirborne = isAirborne;

                // Ensure tree chunk is unlocked & tree fly mesh is baked the first time a tree moves.
                if (desiredMode != 0 && slot.Def.Kind == MapPropKind.Tree)
                {
                    if (slot.TreeChunk != null && !slot.TreeChunk.Unlocked)
                        UnlockTreeChunk(slot.TreeChunk);
                    EnsureTreeFlyMesh(slot);
                }

                bool atOrigin = desiredMode == 0;
                if (slot.StandingProxy != null) slot.StandingProxy.SetActive(atOrigin);
                if (slot.LampOriginalRenderer != null) slot.LampOriginalRenderer.enabled = atOrigin;
                if (slot.LampGlowProxy != null) slot.LampGlowProxy.SetActive(atOrigin);
                if (slot.LampLight != null) slot.LampLight.gameObject.SetActive(atOrigin);
                if (slot.TreeSourceRenderer != null && (slot.TreeChunk == null || slot.TreeChunk.Unlocked))
                {
                    slot.TreeSourceRenderer.enabled = atOrigin;
                    if (atOrigin) slot.TreeInstance?.ApplyTint();
                }

                if (desiredMode == 2 && dp != null)
                {
                    slot.ShownRestPos = dp.Position;
                    EnsureRestingProxy(slot);
                    if (slot.RestingProxy != null)
                    {
                        Num.Vector2 drawSimPos = dp.Position;
                        float drawHeight = isAirborne ? dp.CurrentHeight : 0f;
                        float drawYaw = dp.YawRad;
                        if (isAirborne)
                        {
                            if (ownWorld.Tick != slot.AirSampleTick)
                            {
                                long dt = ownWorld.Tick - slot.AirSampleTick;
                                if (wasAirborne && slot.AirSampleTick >= 0 && dt >= 1 && dt <= SnapshotChunks.TicksPerSnapshot * 2)
                                {
                                    slot.PrevAirPos = slot.CurAirPos;
                                    slot.PrevAirHeight = slot.CurAirHeight;
                                    slot.PrevAirYaw = slot.CurAirYaw;
                                    slot.AirSampleSpan = dt;
                                }
                                else
                                {
                                    slot.PrevAirPos = dp.Position;
                                    slot.PrevAirHeight = dp.CurrentHeight;
                                    slot.PrevAirYaw = dp.YawRad;
                                    slot.AirSampleSpan = 1;
                                }
                                slot.CurAirPos = dp.Position;
                                slot.CurAirHeight = dp.CurrentHeight;
                                slot.CurAirYaw = dp.YawRad;
                                slot.AirSampleTick = ownWorld.Tick;
                            }
                            float interpT = Mathf.Clamp01(ownT / slot.AirSampleSpan);
                            drawSimPos = Num.Vector2.Lerp(slot.PrevAirPos, slot.CurAirPos, interpT);
                            drawHeight = Mathf.Lerp(slot.PrevAirHeight, slot.CurAirHeight, interpT);
                            float dYawDeg = Mathf.DeltaAngle(slot.PrevAirYaw * Mathf.Rad2Deg, slot.CurAirYaw * Mathf.Rad2Deg);
                            drawYaw = slot.PrevAirYaw + dYawDeg * Mathf.Deg2Rad * interpT;
                        }
                        else
                        {
                            slot.AirSampleTick = -1;
                            slot.AirSampleSpan = 1;
                        }

                        float wx = drawSimPos.X * WorldScale.MetersPerUnit;
                        float wz = drawSimPos.Y * WorldScale.MetersPerUnit;
                        float gy = SamplePropGroundY(wx, wz);
                        float liftM = isAirborne ? drawHeight * WorldScale.MetersPerUnit : 0f;
                        var restPos = new Vector3(wx, gy + slot.RestingHalfHeight + liftM, wz);
                        Quaternion rot = isAirborne
                            ? ComputeCarriedAirRotation(drawYaw)
                            : ComputeLandedRotation(dp.Kind, dp.YawRad, dp.Id);
                        slot.RestingProxy.transform.SetPositionAndRotation(restPos, rot);
                        slot.RestingProxy.SetActive(true);
                    }
                }
                else
                {
                    slot.AirSampleTick = -1;
                    if (slot.RestingProxy != null)
                        slot.RestingProxy.SetActive(false);
                }

                // Launch burst when plucked directly from origin.
                if (prevMode == 0 && desiredMode == 1 && !worldPaused
                    && string.Equals(slot.ZoneName, activeZone, StringComparison.Ordinal)
                    && IsPointVisible(ownWorld, slot.Def.Position, ownTeam, ownUnit))
                {
                    var fx = VfxPlayer.Play(AbilityVisual.MetalBatBlinkMdx, slot.StandingCenter, Quaternion.identity);
                    if (fx != null)
                    {
                        fx.SetUniformScale(slot.Def.Kind == MapPropKind.Car || slot.Def.Kind == MapPropKind.Tree ? 0.95f : 0.62f);
                        var launchTint = ResolvePropLaunchTint(ownWorld, remoteWorld, i);
                        if (launchTint != Color.white) fx.SetTint(launchTint);
                    }
                }
            }

            // 2. Sync temporary W / R airborne & resting dynamic props.
            SyncTemporaryProps(map, ownWorld, ownUnit, ownTeam, activeZone);

            // 3. Sync flying 3D prop projectiles (both own and enemy on the unified world timeline).
            foreach (var v in flying.Values) v.Seen = false;
            SyncFlyingFromWorld(map, ownWorld, ownWorld, ownT, ownUnitId, ownUnit, ownTeam, own: true, activeZone, samplePos, decalOut);
            if (remoteWorld != null)
                SyncFlyingFromWorld(map, remoteWorld, ownWorld, remoteT, ownUnitId, ownUnit, ownTeam, own: false, activeZone, samplePos, decalOut);

            deadIds.Clear();
            foreach (var kv in flying)
            {
                if (kv.Value.Seen) continue;
                deadIds.Add(kv.Key);
                var v = kv.Value;
                if (v.TrailFx != null && v.TrailFx.IsAlive) v.TrailFx.Stop();
                if (!v.Hidden && !worldPaused)
                {
                    var dp = ownWorld.FindDynamicProp(v.PropId);
                    bool shattered = v.Kind != MapPropKind.Car && (dp == null || dp.State == DynamicPropState.Broken);
                    SpawnPropImpactVisuals(v.Kind, v.LastPos, v.LastRot, shattered, v.Tint);
                }
                SafeDestroy(v.Go);
            }
            for (int i = 0; i < deadIds.Count; i++)
                flying.Remove(deadIds[i]);

            float debrisDt = worldPaused ? 0f : Mathf.Min(0.05f, Time.deltaTime) * ownWorld.GlobalTimeScale;
            StepDebris(debrisDt, inArena: true);
            SyncChairIllusion(map, ownWorld, ownUnit, activeZone);
            buildingRiftView.Sync(map, ownWorld, ownUnit, activeZone);

            // 4. Proximity indicators & cold silver-chrome rim highlights for heroes that bat interactive props.
            float batReach = 0f;
            if (ownUnit != null && ownUnit.IsAlive)
            {
                var abs = ownUnit.Abilities;
                for (int i = 0; i < abs.Count; i++)
                    batReach = Mathf.Max(batReach, abs[i].InteractivePropReach(ownUnit));
            }
            AppendProximityIndicators(map, ownWorld, ownUnit, batReach, activeZone, clutterVisible, statusOut, decalOut);
        }

        void SyncTemporaryProps(MapWorld map, Simulation world, Unit ownUnit, int ownTeam, string activeZone)
        {
            foreach (var tv in tempViews.Values) tv.Seen = false;

            var dyn = world.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (!dp.IsTemporary) continue;

                if (!tempViews.TryGetValue(dp.Id, out var tv))
                {
                    var tmpl = GetProceduralTemplate(dp.Kind, dp.IsSnowThemed);
                    EnsureShieldHaloAssets();

                    var go = new GameObject($"TempProp_{dp.Kind}_{dp.Id}") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(rootGo.transform, false);
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = tmpl.Mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = tmpl.Materials;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;

                    var haloGo = new GameObject("ShieldHalo") { hideFlags = HideFlags.DontSave };
                    haloGo.transform.SetParent(go.transform, false);
                    var hmf = haloGo.AddComponent<MeshFilter>();
                    hmf.sharedMesh = shieldHaloMesh;
                    var hmr = haloGo.AddComponent<MeshRenderer>();
                    hmr.sharedMaterial = dp.ShieldLevel >= 2 ? shieldHaloLvl2Mat : shieldHaloLvl1Mat;
                    hmr.shadowCastingMode = ShadowCastingMode.Off;
                    hmr.receiveShadows = false;
                    haloGo.SetActive(false);

                    tv = new TempPropView
                    {
                        PropId = dp.Id,
                        Kind = dp.Kind,
                        SnowThemed = dp.IsSnowThemed,
                        Go = go,
                        Renderer = mr,
                        ShieldHaloGo = haloGo,
                        ShieldHaloRenderer = hmr,
                        HalfHeightMeters = tmpl.HalfHeightMeters,
                    };
                    tempViews.Add(dp.Id, tv);
                }

                tv.Seen = true;
                bool alwaysVisibleSnowProp = dp.IsSnowThemed && dp.State == DynamicPropState.Resting;
                bool ownTeamProp = !world.IsFreeForAll && dp.Team == ownTeam;
                bool visible = IsInShownZone(map, dp.Position, activeZone)
                    && dp.State != DynamicPropState.InFlight && dp.State != DynamicPropState.Broken
                    && (alwaysVisibleSnowProp || ownTeamProp || IsPointVisible(world, dp.Position, ownTeam, ownUnit));

                if (tv.Go.activeSelf != visible) tv.Go.SetActive(visible);
                if (!visible) continue;

                float wx = dp.Position.X * WorldScale.MetersPerUnit;
                float wz = dp.Position.Y * WorldScale.MetersPerUnit;
                float gy = SamplePropGroundY(wx, wz);

                if (dp.State == DynamicPropState.Airborne)
                {
                    float liftM = dp.CurrentHeight * WorldScale.MetersPerUnit;
                    var pos = new Vector3(wx, gy + tv.HalfHeightMeters + liftM, wz);
                    float yawDeg = dp.YawRad * Mathf.Rad2Deg;
                    float t = dp.AirElapsed;
                    var rot = dp.Kind == MapPropKind.Manhole
                        ? Quaternion.Euler(0f, yawDeg + t * 260f, 0f)
                        : dp.Kind == MapPropKind.Tire
                            ? Quaternion.Euler(78f + Mathf.Sin(t * 5.2f) * 10f, yawDeg + t * 210f, 0f)
                            : Quaternion.Euler(Mathf.Sin(t * 5.8f) * 14f, yawDeg + t * 165f, Mathf.Cos(t * 4.9f) * 10f);
                    tv.Go.transform.SetPositionAndRotation(pos, rot);

                    if (tv.ShieldHaloGo != null)
                    {
                        bool showHalo = dp.ShieldLevel > 0;
                        if (tv.ShieldHaloGo.activeSelf != showHalo) tv.ShieldHaloGo.SetActive(showHalo);
                        if (showHalo)
                        {
                            float scale = Mathf.Max(0.88f, dp.Radius * WorldScale.MetersPerUnit * 2.15f);
                            if (dp.ShieldLevel >= 2) scale *= 1.16f;
                            tv.ShieldHaloRenderer.sharedMaterial = dp.ShieldLevel >= 2 ? shieldHaloLvl2Mat : shieldHaloLvl1Mat;
                            tv.ShieldHaloGo.transform.localScale = new Vector3(scale, scale, scale);
                            tv.ShieldHaloGo.transform.rotation = dp.Kind == MapPropKind.Manhole
                                ? Quaternion.Euler(0f, t * 240f, 0f)
                                : Quaternion.Euler(14f * Mathf.Sin(t * 4f), t * 240f, 12f * Mathf.Cos(t * 3.5f));
                        }
                    }
                }
                else // Resting on the street or standing upright in snowstorm arena
                {
                    if (tv.ShieldHaloGo != null && tv.ShieldHaloGo.activeSelf) tv.ShieldHaloGo.SetActive(false);
                    if (dp.IsUpright)
                    {
                        float yawDeg = -dp.YawRad * Mathf.Rad2Deg;
                        tv.Go.transform.SetPositionAndRotation(
                            new Vector3(wx, gy + tv.HalfHeightMeters, wz),
                            Quaternion.Euler(0f, yawDeg, 0f));
                    }
                    else
                    {
                        float restH = ComputeRestingHalfHeight(dp.Kind, tv.HalfHeightMeters);
                        tv.Go.transform.SetPositionAndRotation(new Vector3(wx, gy + restH, wz), ComputeLandedRotation(dp.Kind, dp.YawRad, dp.Id));
                    }
                }
            }

            deadIds.Clear();
            foreach (var kv in tempViews)
            {
                if (kv.Value.Seen) continue;
                deadIds.Add(kv.Key);
                SafeDestroy(kv.Value.Go);
            }
            for (int i = 0; i < deadIds.Count; i++)
                tempViews.Remove(deadIds[i]);
        }

        void SyncFlyingFromWorld(
            MapWorld map,
            Simulation sim,
            Simulation visionWorld,
            float t,
            int ownUnitId,
            Unit ownUnit,
            int ownTeam,
            bool own,
            string activeZone,
            ProjectilePosSampler samplePos,
            List<HoverOutlineRenderFeature.GroundDecalEntry> decalOut)
        {
            if (sim == null) return;
            EnsurePropIndicatorTextures();
            var projectiles = sim.Projectiles;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.MapPropId < 0) continue;
                var source = sim.GetUnit(p.SourceId);
                bool localOwned = ownUnitId >= 0 && source != null
                    && (source.Id == ownUnitId || sim.GetHero(source)?.Id == ownUnitId);
                if (localOwned != own) continue;

                Mesh flyMesh;
                Material[] flyMats;
                MapPropKind kind;
                float halfHeight;
                float restHalfHeight;
                bool isStaticSlot = false;
                int layer = 0;
                bool hasTreeTint = false;
                Color treeTint = Color.white;

                if (p.MapPropId < slots.Length && slots[p.MapPropId] != null)
                {
                    var slot = slots[p.MapPropId];
                    if (slot.Def.Kind == MapPropKind.Tree && slot.FlyMesh == null) EnsureTreeFlyMesh(slot);
                    if (slot.FlyMesh == null) continue;
                    flyMesh = slot.FlyMesh;
                    flyMats = slot.Materials;
                    kind = slot.Def.Kind;
                    halfHeight = slot.HalfHeightMeters;
                    restHalfHeight = slot.RestingHalfHeight;
                    isStaticSlot = true;
                    layer = slot.Layer;
                    hasTreeTint = slot.HasTreeTint;
                    treeTint = slot.TreeTint;
                }
                else
                {
                    var flyDp = sim.FindDynamicProp(p.MapPropId);
                    kind = flyDp != null ? flyDp.Kind : sim.GetMapPropKind(p.MapPropId);
                    var tmpl = GetProceduralTemplate(kind, flyDp?.IsSnowThemed == true);
                    if (tmpl == null || tmpl.Mesh == null) continue;
                    flyMesh = tmpl.Mesh;
                    flyMats = tmpl.Materials;
                    halfHeight = tmpl.HalfHeightMeters;
                    restHalfHeight = tmpl.HalfHeightMeters;
                }

                var simPos = samplePos != null ? samplePos(p, sim, t, own) : p.Position;
                float traveled = p.Traveled;
                if (p.Direction.LengthSquared() > 1e-4f)
                {
                    float backDelta = Num.Vector2.Dot(p.Position - simPos, p.Direction);
                    traveled = Mathf.Clamp(p.Traveled - backDelta, 0f, p.Distance);
                }
                float progress = p.Distance > 1e-3f ? Mathf.Clamp01(traveled / p.Distance) : 0f;
                // Keep flying props at hero chest-level line-drive altitude (minimal isometric parallax against 2D hitbox!),
                // except high-altitude air-throws (Variant != 0), which descend cleanly from their exact carried release altitude!
                bool electricPull = sim.IsPropElectrified(p.MapPropId);
                bool airThrow = p.Variant != 0;
                float baseLift = electricPull
                    ? Mathf.Clamp(halfHeight * 0.42f, 0.34f, 0.56f)
                    : kind switch
                    {
                        MapPropKind.Car => Mathf.Clamp(halfHeight * 0.50f, 0.48f, 0.74f),
                        MapPropKind.Tree => 0.80f,
                        MapPropKind.VendingMachine => 0.62f,
                        MapPropKind.Bench => 0.54f,
                        MapPropKind.Manhole => 0.76f,
                        _ => Mathf.Clamp(halfHeight * 0.55f, 0.52f, 0.74f),
                    };
                float arcHeight = electricPull
                    ? 0.12f
                    : kind switch
                    {
                        MapPropKind.Car => 0.26f,
                        MapPropKind.Tree => 0.28f,
                        MapPropKind.VendingMachine => 0.22f,
                        MapPropKind.Bench => 0.20f,
                        _ => 0.18f,
                    };
                var flatGround = WorldScale.ToWorldFlat(simPos);
                float groundY;
                float y;
                var airDp = airThrow ? sim.FindDynamicProp(p.MapPropId) : null;
                if (airThrow)
                {
                    groundY = SamplePropGroundY(flatGround.x, flatGround.z);
                    var startSim = p.Position - p.Direction * p.Traveled;
                    var endSim = p.Position + p.Direction * Mathf.Max(0f, p.Distance - p.Traveled);
                    float startGroundY = SamplePropGroundY(startSim.X * WorldScale.MetersPerUnit, startSim.Y * WorldScale.MetersPerUnit);
                    float endGroundY = SamplePropGroundY(endSim.X * WorldScale.MetersPerUnit, endSim.Y * WorldScale.MetersPerUnit);
                    float startAboveM = airDp != null && airDp.PeakHeight > 1e-2f
                        ? airDp.PeakHeight * WorldScale.MetersPerUnit
                        : 0f;
                    float endRestHalfH = isStaticSlot ? restHalfHeight : ComputeRestingHalfHeight(kind, halfHeight);
                    float startWorldY = startGroundY + restHalfHeight + startAboveM;
                    float endWorldY = endGroundY + endRestHalfH;
                    float crown = Mathf.Min(0.75f, 0.35f + p.Distance * WorldScale.MetersPerUnit * 0.04f);
                    float curHalfH = Mathf.Lerp(restHalfHeight, endRestHalfH, progress);
                    y = Mathf.Max(groundY + curHalfH,
                        Mathf.Lerp(startWorldY, endWorldY, progress * progress) + Mathf.Sin(progress * Mathf.PI) * crown);
                }
                else
                {
                    groundY = UnitViews.SampleGroundY(simPos, p.Direction);
                    y = groundY + baseLift + Mathf.Sin(progress * Mathf.PI) * arcHeight;
                }
                var worldPos = flatGround + Vector3.up * y;
                var dir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                var moveRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;

                float spinRate = kind switch
                {
                    MapPropKind.Car => 340f,
                    MapPropKind.Tree => 290f,
                    MapPropKind.VendingMachine => 510f,
                    MapPropKind.Bench => 540f,
                    _ => 680f,
                };
                float spinBoost = p.BatBoostCount > 0 ? 1.40f : 1f;
                float angle = p.Elapsed * spinRate * spinBoost;
                Quaternion tumbleRot = airThrow
                    ? Quaternion.Slerp(
                        ComputeCarriedAirRotation(airDp != null ? airDp.YawRad : 0f),
                        moveRot * Quaternion.Euler(angle * 0.48f, angle * 0.75f, angle * 0.34f),
                        Mathf.Clamp01(p.Elapsed / 0.06f))
                    : electricPull
                        ? moveRot * Quaternion.Euler(Mathf.Sin(p.Elapsed * 14f) * 8f, angle * 0.32f, Mathf.Cos(p.Elapsed * 12f) * 11f)
                        : kind == MapPropKind.Manhole
                            ? moveRot * Quaternion.Euler(0f, angle * 1.4f, 0f)
                            : kind == MapPropKind.Tire
                                ? moveRot * Quaternion.Euler(angle * 1.55f, 0f, 90f)
                                : kind == MapPropKind.StreetLamp || kind == MapPropKind.Tree
                                    ? moveRot * Quaternion.Euler(78f, angle, angle * 0.35f)
                                    : moveRot * Quaternion.Euler(angle * 0.65f, angle, angle * 0.45f);

                bool isEnemyShot = ownUnit != null
                    ? (visionWorld != null && visionWorld.IsProjectileHostileTo(p, ownUnit))
                    : (ownTeam >= 0 && p.Team != ownTeam);
                bool hidden = !IsInShownZone(map, simPos, activeZone)
                    || (isEnemyShot && visionWorld != null && !IsPointVisible(visionWorld, simPos, ownTeam, ownUnit));

                if (!flying.TryGetValue(p.Id, out var view))
                {
                    var go = new GameObject($"FlyingProp_{p.MapPropId}_{p.Id}") { hideFlags = HideFlags.DontSave };
                    go.layer = layer;
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = flyMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = flyMats;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    FuyukiWinterTheme.RefreshDynamicRenderer(mr);
                    if (hasTreeTint) ApplyTreeTintToRenderer(mr, treeTint);

                    var batter = sim.GetUnit(p.SenderId) ?? source;
                    var spiritTint = UnitViews.MetalBatEffectTintFor(batter);
                    var trail = electricPull ? null : VfxPlayer.Play(AbilityVisual.MetalBatProjTrailMdx, worldPos, moveRot);
                    if (trail != null)
                    {
                        trail.SetUniformScale(Mathf.Clamp(p.Params.Radius / 92f, 0.85f, 1.55f));
                        if (spiritTint != Color.white) trail.SetTint(spiritTint);
                        trail.BindClock(p.SourceId, p.Clock.Scale);
                        trail.Hidden = hidden;
                    }

                    view = new FlyingPropView
                    {
                        ProjectileId = p.Id,
                        PropId = p.MapPropId,
                        Kind = kind,
                        Go = go,
                        Renderer = mr,
                        TrailFx = trail,
                        Tint = spiritTint,
                        BatBoostCount = p.BatBoostCount,
                    };
                    flying.Add(p.Id, view);
                }
                else if (p.BatBoostCount != view.BatBoostCount)
                {
                    view.BatBoostCount = p.BatBoostCount;
                    view.Tint = UnitViews.MetalBatEffectTintFor(sim.GetUnit(p.SenderId) ?? source);
                    if (view.TrailFx != null && view.TrailFx.IsAlive) view.TrailFx.SetTint(view.Tint);
                }

                view.Seen = true;
                view.Hidden = hidden;
                view.LastPos = worldPos;
                view.LastRot = moveRot;

                if (view.Go != null)
                {
                    if (view.Go.activeSelf == hidden) view.Go.SetActive(!hidden);
                    view.Go.transform.SetPositionAndRotation(worldPos, tumbleRot);
                }
                if (view.TrailFx != null && view.TrailFx.IsAlive)
                {
                    view.TrailFx.Hidden = hidden;
                    view.TrailFx.ClockMultiplier = p.Clock.Scale;
                    view.TrailFx.SetControlPoint(0, worldPos, moveRot);
                }

                // Exact 1:1 ground hitbox footprint & kinetic bow-shock ring directly beneath the flying prop!
                if (!hidden && decalOut != null && p.Params.Radius > 1f)
                {
                    float hitDiam = p.Params.Radius * WorldScale.MetersPerUnit * 2f / PropFlightZoneRimNorm;
                    float yawDeg = Mathf.Atan2(p.Direction.X, p.Direction.Y) * Mathf.Rad2Deg;
                    var groundCenter = new Vector3(flatGround.x, groundY, flatGround.z);
                    decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = groundCenter,
                        Diameter = hitDiam * 0.92f,
                        Height = 3.0f,
                        YawDeg = 0f,
                        Texture = propFlightShadowTex,
                        Tint = PropFlightShadowColor,
                        Additive = false,
                    });
                    if (!airThrow)
                    {
                        decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = groundCenter,
                            Diameter = hitDiam,
                            Height = 3.0f,
                            YawDeg = yawDeg,
                            Texture = propFlightZoneTex,
                            Tint = isEnemyShot ? PropFlightEnemyColor : PropFlightAllyColor,
                            Additive = true,
                        });
                    }
                }
            }
        }

        void EnsureRestingProxy(PropSlot slot)
        {
            if (slot.RestingProxy != null || slot.FlyMesh == null) return;
            var go = new GameObject($"RestProp_{slot.Def.Kind}_{slot.Def.Id}") { hideFlags = HideFlags.DontSave };
            go.layer = slot.Layer;
            go.transform.SetParent(GetZoneRootTransform(slot.ZoneName), false);
            go.AddComponent<MeshFilter>().sharedMesh = slot.FlyMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = slot.Materials;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            FuyukiWinterTheme.RefreshDynamicRenderer(mr);
            if (slot.HasTreeTint) ApplyTreeTintToRenderer(mr, slot.TreeTint);
            go.SetActive(false);
            slot.RestingProxy = go;
            slot.RestingRenderer = mr;
        }

        static float ComputeRestingHalfHeight(MapPropKind kind, float standingHalfHeight) => kind switch
        {
            MapPropKind.Car => Mathf.Clamp(standingHalfHeight * 0.72f, 0.36f, 0.72f),
            MapPropKind.Tree => 0.48f,
            MapPropKind.StreetLamp => 0.24f,
            MapPropKind.VendingMachine => 0.36f,
            MapPropKind.Bench => 0.28f,
            MapPropKind.Manhole => standingHalfHeight,
            MapPropKind.Tire => standingHalfHeight,
            _ => Mathf.Clamp(standingHalfHeight * 0.56f, 0.18f, 0.38f),
        };

        static Quaternion ComputeCarriedAirRotation(float yawRad) =>
            Quaternion.Euler(Mathf.Sin(yawRad * 1.7f) * 14f, -yawRad * Mathf.Rad2Deg, Mathf.Cos(yawRad * 1.3f) * 16f);

        static Quaternion ComputeLandedRotation(MapPropKind kind, float yawRad, int propId)
        {
            float yawDeg = yawRad * Mathf.Rad2Deg;
            float sign = (propId & 1) == 0 ? 1f : -1f;
            return kind switch
            {
                MapPropKind.Car => Quaternion.Euler(14f * sign, yawDeg + 22f * sign, 18f * sign),
                MapPropKind.Tree => Quaternion.Euler(86f, yawDeg + 15f * sign, 6f * sign),
                MapPropKind.StreetLamp => Quaternion.Euler(88f, yawDeg, 10f * sign),
                MapPropKind.VendingMachine => Quaternion.Euler(-84f, yawDeg + 12f * sign, 4f * sign),
                MapPropKind.Bench => Quaternion.Euler(76f * sign, yawDeg + 28f * sign, 16f),
                MapPropKind.Crate => Quaternion.Euler(8f * sign, yawDeg + 35f * sign, 6f * sign),
                MapPropKind.Manhole => Quaternion.Euler(0f, yawDeg + 30f * sign, 0f),
                MapPropKind.Tire => Quaternion.Euler(0f, yawDeg + 25f * sign, 0f),
                _ => Quaternion.Euler(82f, yawDeg + 25f * sign, 12f * sign), // TrashBin, Hydrant, Cone knocked sideways
            };
        }

        static Color ResolvePropLaunchTint(Simulation ownWorld, Simulation remoteWorld, int propId)
        {
            var tint = TryFindPropProjectileTint(ownWorld, propId);
            if (tint != Color.white) return tint;
            return remoteWorld != null && !ReferenceEquals(remoteWorld, ownWorld)
                ? TryFindPropProjectileTint(remoteWorld, propId)
                : Color.white;
        }

        static Color TryFindPropProjectileTint(Simulation world, int propId)
        {
            if (world == null) return Color.white;
            var projs = world.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                if (projs[i].MapPropId != propId) continue;
                return UnitViews.MetalBatEffectTintFor(world.GetUnit(projs[i].SourceId));
            }
            return Color.white;
        }

        static void SafeDestroy(UnityEngine.Object obj) => ViewRuntimeUtils.DestroySafe(obj);

        public void ClearFlyingOnly()
        {
            foreach (var v in flying.Values)
            {
                if (v.TrailFx != null && v.TrailFx.IsAlive) v.TrailFx.Destroy();
                SafeDestroy(v.Go);
            }
            flying.Clear();
            ClearDebrisOnly();
        }

        static bool IsPointVisible(Simulation world, Num.Vector2 simPos, int ownTeam, Unit ownUnit = null) =>
            ownTeam < 0 || world == null
            || (FogOfWarView.TrySampleSimPointVisible(simPos, out bool vis, ownTeam)
                ? vis
                : (ownUnit != null ? world.HasSightFor(ownUnit, simPos) : world.HasTeamSight(simPos, ownTeam)));

        public void Dispose()
        {
            buildingRiftView.Dispose();
            DisposeChairIllusion();
            ClearFlyingOnly();
            DisposeDebrisAssets();

            foreach (var tv in tempViews.Values) SafeDestroy(tv.Go);
            tempViews.Clear();

            for (int i = 0; i < enabledTreeRenderers.Count; i++)
                if (enabledTreeRenderers[i] != null) enabledTreeRenderers[i].enabled = false;
            enabledTreeRenderers.Clear();

            for (int i = 0; i < disabledOriginals.Count; i++)
                if (disabledOriginals[i] != null) disabledOriginals[i].enabled = true;
            disabledOriginals.Clear();

            for (int i = 0; i < trackedLampRenderers.Count; i++)
                if (trackedLampRenderers[i] != null) trackedLampRenderers[i].enabled = true;
            trackedLampRenderers.Clear();

            for (int i = 0; i < trackedLights.Count; i++)
                if (trackedLights[i] != null) trackedLights[i].gameObject.SetActive(true);
            trackedLights.Clear();

            FuyukiWinterTheme.SetDynamicPropsRoot(null);
            SafeDestroy(rootGo);
            rootGo = null;
            arenaRootGo = null;
            duelRootGo = null;
            lastShownZone = null;

            for (int i = 0; i < ownedMeshes.Count; i++) SafeDestroy(ownedMeshes[i]);
            ownedMeshes.Clear();

            DisposeProceduralTemplates();
            DisposePropIndicatorTextures();

            treeChunks.Clear();
            slots = Array.Empty<PropSlot>();
            slotStamp = Array.Empty<int>();
            slotDynIdx = Array.Empty<int>();
            syncStamp = 0;
            boundMap = null;
            boundPropCount = -1;
            lastClutterVisible = false;
            backdropHidden = false;
        }
    }
}
