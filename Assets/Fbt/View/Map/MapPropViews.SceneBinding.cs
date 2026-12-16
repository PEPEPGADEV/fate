using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    internal sealed partial class MapPropViews
    {
        void Initialize(MapWorld map)
        {
            boundMap = map;
            var navProps = map.Nav.Props;
            int count = navProps.Length;
            boundPropCount = count;
            slots = new PropSlot[count];
            for (int i = 0; i < count; i++)
                slots[i] = new PropSlot
                {
                    Def = navProps[i],
                    ShownMode = 0,
                    ZoneName = ResolvePropZoneName(map, navProps[i].Position),
                };

            rootGo = new GameObject("MapPropViews_Runtime") { hideFlags = HideFlags.DontSave };
            arenaRootGo = new GameObject("ArenaProps") { hideFlags = HideFlags.DontSave };
            arenaRootGo.transform.SetParent(rootGo.transform, false);
            duelRootGo = new GameObject("DuelProps") { hideFlags = HideFlags.DontSave };
            duelRootGo.transform.SetParent(rootGo.transform, false);
            duelRootGo.SetActive(false);

            // Collect night lights across StreetLamps & CityDress for lamp pairing.
            var nightLights = new List<MapNightLight>(96);
            if (map.StreetLamps != null) map.StreetLamps.GetComponentsInChildren(true, nightLights);
            if (map.CityDress != null)
            {
                var cdLights = map.CityDress.GetComponentsInChildren<MapNightLight>(true);
                for (int i = 0; i < cdLights.Length; i++) nightLights.Add(cdLights[i]);
            }

            // 1. Cars & existing vending machines under CityDress.
            if (map.CityDress != null)
            {
                var carFilters = new List<MeshFilter>(16);
                foreach (var mf in map.CityDress.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                    if (mf.gameObject.name.StartsWith("jp_cars_c", StringComparison.Ordinal)) carFilters.Add(mf);
                }
                if (carFilters.Count == 0)
                {
                    foreach (var mf in map.CityDress.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null && mf.gameObject.name == "jp_cars") carFilters.Add(mf);
                }
                for (int i = 0; i < carFilters.Count; i++)
                    SplitAndBindCombinedMesh(carFilters[i], MapPropKind.Car, clusterDistMeters: 0.45f, minVerts: 80, nightLights: null);

                foreach (var mf in map.CityDress.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && mf.gameObject.activeInHierarchy && mf.gameObject.name == "vending_machines")
                        SplitAndBindCombinedMesh(mf, MapPropKind.VendingMachine, clusterDistMeters: -1f, minVerts: 12, nightLights: null);
            }

            // 2. Road street lamps (o_light_pole_*) & HarinCity signs/barriers (o_harincity_0_*).
            if (map.ArenaBase != null)
            {
                foreach (var mf in map.ArenaBase.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                    string nm = mf.gameObject.name;
                    if (!nm.StartsWith("o_light_pole_", StringComparison.Ordinal) && !nm.StartsWith("o_harincity_0_", StringComparison.Ordinal))
                        continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mf.sharedMesh.isReadable) continue;

                    var bounds = mr.bounds;
                    int slotIdx = FindBestUnboundSlot(MapPropKind.StreetLamp, bounds.center, maxHorizDistMeters: 2.8f);
                    if (slotIdx < 0) continue;

                    var flyMesh = BakeCenteredSingleMesh(mf, bounds.center, out _);
                    if (flyMesh == null) continue;
                    ownedMeshes.Add(flyMesh);

                    var slot = slots[slotIdx];
                    slot.LampOriginalRenderer = mr;
                    slot.FlyMesh = flyMesh;
                    slot.Materials = mr.sharedMaterials;
                    slot.StandingCenter = bounds.center;
                    slot.HalfHeightMeters = bounds.extents.y;
                    slot.RestingHalfHeight = ComputeRestingHalfHeight(MapPropKind.StreetLamp, bounds.extents.y);
                    slot.Layer = mf.gameObject.layer;
                    trackedLampRenderers.Add(mr);

                    if (nm.StartsWith("o_light_pole_", StringComparison.Ordinal))
                        PairNearestNightLight(slot, bounds.center, nightLights, maxHorizDistMeters: 4.5f);
                }
            }

            // 3. Combined park/church/fountain/canal/school lantern posts + paired glows.
            Transform[] sceneRoots = { map.ArenaBase, map.CityDress, map.River };
            for (int p = 0; p < CombinedLanternMeshes.Length; p++)
            {
                var (frameName, glowName) = CombinedLanternMeshes[p];
                for (int r = 0; r < sceneRoots.Length; r++)
                {
                    if (sceneRoots[r] == null) continue;
                    foreach (var mf in sceneRoots[r].GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                        if (mf.gameObject.name == frameName)
                            SplitAndBindCombinedMesh(mf, MapPropKind.StreetLamp, clusterDistMeters: 0.30f, minVerts: 12, nightLights);
                    }
                    foreach (var mf in sceneRoots[r].GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                        if (mf.gameObject.name == glowName)
                            SplitAndAttachLampGlows(mf, clusterDistMeters: 0.35f, maxMatchDistMeters: 1.8f);
                    }
                }
            }

            // 4. Benches across all districts.
            var benchNames = new HashSet<string>(BenchWoodMeshNames, StringComparer.Ordinal);
            for (int r = 0; r < sceneRoots.Length; r++)
            {
                if (sceneRoots[r] == null) continue;
                foreach (var mf in sceneRoots[r].GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                    if (benchNames.Contains(mf.gameObject.name))
                        SplitAndBindCombinedMesh(mf, MapPropKind.Bench, clusterDistMeters: 0.25f, minVerts: 12, nightLights: null);
                }
            }

            // 5. Arena trees (lazy chunk unlock on kick/highlight).
            BindArenaTrees(map);

            // 5b. Duel Arena interactive benches & forged-iron lantern posts under ZonesExtra/duel
            // (activeSelf check because ZonesExtra/duel starts inactive during normal rounds).
            var duelRoot = map.ZonesExtra != null ? map.ZonesExtra.Find(MapWorld.DuelZone) : null;
            if (duelRoot != null)
            {
                foreach (var mf in duelRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeSelf) continue;
                    string nm = mf.gameObject.name;
                    if (nm == "m_duel_prop_benches")
                        SplitAndBindCombinedMesh(mf, MapPropKind.Bench, clusterDistMeters: 0.25f, minVerts: 12, nightLights: null, zoneName: MapWorld.DuelZone);
                    else if (nm == "m_duel_prop_lamps")
                        SplitAndBindCombinedMesh(mf, MapPropKind.StreetLamp, clusterDistMeters: 0.30f, minVerts: 12, nightLights: null, zoneName: MapWorld.DuelZone);
                }
                foreach (var mf in duelRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeSelf) continue;
                    if (mf.gameObject.name == "m_duel_prop_lamp_glows")
                        SplitAndAttachLampGlows(mf, clusterDistMeters: 0.35f, maxMatchDistMeters: 1.8f, zoneName: MapWorld.DuelZone);
                }
            }

            // 6. Spawn procedural 3D proxies for all remaining unbound slots (non-blocking urban/cavern clutter!).
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null || slot.FlyMesh != null || slot.TreeSourceFilter != null) continue;
                if (slot.Def.Kind == MapPropKind.Car || slot.Def.Kind == MapPropKind.Tree || slot.Def.Kind == MapPropKind.Bench || slot.Def.Kind == MapPropKind.StreetLamp)
                    continue;

                var tmpl = GetProceduralTemplate(slot.Def.Kind);
                float wx = slot.Def.Position.X * WorldScale.MetersPerUnit;
                float wz = slot.Def.Position.Y * WorldScale.MetersPerUnit;
                float gy = SamplePropGroundY(wx, wz);
                var pos = new Vector3(wx, gy + tmpl.HalfHeightMeters, wz);
                var rot = Quaternion.Euler(0f, slot.Def.YawRad * Mathf.Rad2Deg, 0f);

                var go = new GameObject($"Clutter_{slot.Def.Kind}_{slot.Def.Id}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(GetZoneRootTransform(slot.ZoneName), false);
                go.transform.SetPositionAndRotation(pos, rot);
                go.AddComponent<MeshFilter>().sharedMesh = tmpl.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = tmpl.Materials;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                slot.IsProceduralClutter = true;
                go.SetActive(false); // Enabled dynamically only when a prop-batting hero is in the match!
                slot.StandingProxy = go;
                slot.StandingRenderer = mr;
                slot.FlyMesh = tmpl.Mesh;
                slot.Materials = tmpl.Materials;
                slot.StandingCenter = pos;
                slot.HalfHeightMeters = tmpl.HalfHeightMeters;
                slot.RestingHalfHeight = ComputeRestingHalfHeight(slot.Def.Kind, tmpl.HalfHeightMeters);
            }
        }

        void BindArenaTrees(MapWorld map)
        {
            if (map.Trees == null) return;

            var shadowProxies = new Dictionary<string, MeshRenderer>(StringComparer.Ordinal);
            foreach (var mf in map.Trees.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.gameObject.activeInHierarchy) continue;
                string nm = mf.gameObject.name;
                if (!nm.StartsWith("ArenaTrees_ShadowProxy_c", StringComparison.Ordinal)) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                shadowProxies[nm.Substring("ArenaTrees_ShadowProxy_".Length)] = mr;
            }

            foreach (var mf in map.Trees.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.gameObject.activeInHierarchy || !mf.gameObject.name.StartsWith("ArenaTrees_c", StringComparison.Ordinal))
                    continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                shadowProxies.TryGetValue(mf.gameObject.name.Substring("ArenaTrees_".Length), out var proxyMr);
                treeChunks.Add(new TreeChunkGroup { ChunkRenderer = mr, ShadowProxyRenderer = proxyMr, WorldBounds = mr.bounds });
            }

            var allTrees = map.Trees.GetComponentsInChildren<FuyukiTreeInstance>(false);
            for (int i = 0; i < allTrees.Length; i++)
            {
                var tree = allTrees[i];
                if (tree == null || !tree.gameObject.activeInHierarchy) continue;
                if (tree.transform.parent != null && tree.transform.parent.name == "SouthRiverQuayTrees") continue;

                var mr = tree.GetComponentInChildren<MeshRenderer>(true);
                var mf = tree.GetComponentInChildren<MeshFilter>(true);
                if (mr == null || mf == null || mf.sharedMesh == null) continue;

                TreeChunkGroup ownerChunk = FindContainingTreeChunk(tree.transform.position);
                if (ownerChunk != null)
                {
                    ownerChunk.Trees.Add(tree);
                    ownerChunk.TreeRenderers.Add(mr);
                }

                int slotIdx = FindBestUnboundSlot(MapPropKind.Tree, tree.transform.position, maxHorizDistMeters: 1.8f);
                if (slotIdx < 0) continue;

                var slot = slots[slotIdx];
                slot.TreeInstance = tree;
                slot.TreeSourceFilter = mf;
                slot.TreeSourceRenderer = mr;
                slot.TreeChunk = ownerChunk;
                slot.HasTreeTint = true;
                slot.TreeTint = tree.Tint;
                slot.StandingCenter = tree.transform.position + Vector3.up * 2.2f;
                slot.HalfHeightMeters = Mathf.Max(1.6f, slot.Def.Height * WorldScale.MetersPerUnit * 0.5f);
                slot.RestingHalfHeight = ComputeRestingHalfHeight(MapPropKind.Tree, slot.HalfHeightMeters);
                slot.Layer = mf.gameObject.layer;
            }
        }

        TreeChunkGroup FindContainingTreeChunk(Vector3 pos)
        {
            TreeChunkGroup best = null;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < treeChunks.Count; i++)
            {
                var ch = treeChunks[i];
                var b = ch.WorldBounds;
                if (pos.x >= b.min.x - 1.5f && pos.x <= b.max.x + 1.5f && pos.z >= b.min.z - 1.5f && pos.z <= b.max.z + 1.5f)
                {
                    float dx = pos.x - b.center.x, dz = pos.z - b.center.z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < bestD2) { bestD2 = d2; best = ch; }
                }
            }
            return best;
        }

        void UnlockTreeChunk(TreeChunkGroup chunk)
        {
            if (chunk == null || chunk.Unlocked) return;
            chunk.Unlocked = true;
            if (chunk.ChunkRenderer != null && chunk.ChunkRenderer.enabled)
            {
                chunk.ChunkRenderer.enabled = false;
                disabledOriginals.Add(chunk.ChunkRenderer);
            }
            if (chunk.ShadowProxyRenderer != null && chunk.ShadowProxyRenderer.enabled)
            {
                chunk.ShadowProxyRenderer.enabled = false;
                disabledOriginals.Add(chunk.ShadowProxyRenderer);
            }
            for (int i = 0; i < chunk.TreeRenderers.Count; i++)
            {
                var tr = chunk.TreeRenderers[i];
                if (tr == null) continue;
                if (!tr.enabled)
                {
                    tr.enabled = true;
                    enabledTreeRenderers.Add(tr);
                }
                chunk.Trees[i]?.ApplyTint();
            }
        }

        void EnsureTreeFlyMesh(PropSlot slot)
        {
            if (slot.FlyMesh != null || slot.TreeSourceFilter == null || slot.TreeSourceRenderer == null) return;
            var mf = slot.TreeSourceFilter;
            var src = mf.sharedMesh;
            if (src == null || !src.isReadable) return;

            var l2w = mf.transform.localToWorldMatrix;
            var lb = src.bounds;
            var pivotWorld = l2w.MultiplyPoint3x4(lb.center);
            var mesh = BakeCenteredSingleMesh(mf, pivotWorld, out var bakedBounds);
            if (mesh == null) return;

            ownedMeshes.Add(mesh);
            slot.FlyMesh = mesh;
            slot.Materials = slot.TreeSourceRenderer.sharedMaterials;
            slot.StandingCenter = pivotWorld;
            slot.HalfHeightMeters = bakedBounds.extents.y;
            slot.RestingHalfHeight = ComputeRestingHalfHeight(MapPropKind.Tree, bakedBounds.extents.y);
        }

        void ApplyTreeTintToRenderer(MeshRenderer mr, Color tint)
        {
            if (mr == null) return;
            treeTintBlock ??= new MaterialPropertyBlock();
            treeTintBlock.Clear();
            treeTintBlock.SetColor(InstanceColorId, tint);
            mr.SetPropertyBlock(treeTintBlock);
        }

        void PairNearestNightLight(PropSlot slot, Vector3 center, List<MapNightLight> nightLights, float maxHorizDistMeters)
        {
            if (nightLights == null || slot.LampLight != null) return;
            MapNightLight best = null;
            float bestD2 = maxHorizDistMeters * maxHorizDistMeters;
            for (int i = 0; i < nightLights.Count; i++)
            {
                var nl = nightLights[i];
                if (nl == null) continue;
                var lp = nl.transform.position;
                float dx = lp.x - center.x, dz = lp.z - center.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; best = nl; }
            }
            if (best != null)
            {
                slot.LampLight = best;
                trackedLights.Add(best);
            }
        }

        void SplitAndBindCombinedMesh(MeshFilter mf, MapPropKind kind, float clusterDistMeters, int minVerts, List<MapNightLight> nightLights, string zoneName = MapWorld.ArenaZone)
        {
            var mesh = mf.sharedMesh;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mesh == null || mr == null || !mesh.isReadable) return;

            var verts = mesh.vertices;
            if (verts == null || verts.Length == 0) return;

            var clusters = BuildMeshClusters(mf, mesh, verts, clusterDistMeters, out var worldVerts, out var subTris, out var vertIsland, out var islandCluster);
            int clusterCount = clusters.Count;
            var matchedSlot = new int[clusterCount];
            bool anyMatched = false;
            for (int c = 0; c < clusterCount; c++)
            {
                matchedSlot[c] = -1;
                if (clusters[c].vertCount < minVerts) continue;
                int slotIdx = FindBestUnboundSlot(kind, clusters[c].bounds.center, maxHorizDistMeters: 3.2f);
                if (slotIdx >= 0) { matchedSlot[c] = slotIdx; anyMatched = true; }
            }
            if (!anyMatched) return;

            var srcMats = mr.sharedMaterials;
            var srcAttribs = ReadSourceAttributes(mesh, verts.Length);
            var l2w = mf.transform.localToWorldMatrix;
            var normalMat = l2w.inverse.transpose;
            var remap = new int[verts.Length];

            for (int c = 0; c < clusterCount; c++)
            {
                if (clusters[c].vertCount < 3) continue;
                var bounds = clusters[c].bounds;
                Vector3 pivot = bounds.center;
                var subMesh = ExtractClusterMesh($"{mf.gameObject.name}_Prop_{c}", worldVerts, srcAttribs, l2w, normalMat,
                    subTris, srcMats, vertIsland, islandCluster, c, pivot, remap, out var mats);
                if (subMesh == null) continue;
                ownedMeshes.Add(subMesh);

                var proxyGo = new GameObject($"Prop_{kind}_{c}") { hideFlags = HideFlags.DontSave };
                proxyGo.layer = mf.gameObject.layer;
                proxyGo.transform.SetParent(GetZoneRootTransform(zoneName), false);
                proxyGo.transform.SetPositionAndRotation(pivot, Quaternion.identity);
                proxyGo.AddComponent<MeshFilter>().sharedMesh = subMesh;
                var pmr = proxyGo.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = mats;
                pmr.shadowCastingMode = mr.shadowCastingMode;
                pmr.receiveShadows = mr.receiveShadows;

                int slotIdx = matchedSlot[c];
                if (slotIdx >= 0)
                {
                    var slot = slots[slotIdx];
                    slot.StandingProxy = proxyGo;
                    slot.StandingRenderer = pmr;
                    slot.FlyMesh = subMesh;
                    slot.Materials = mats;
                    slot.StandingCenter = pivot;
                    slot.HalfHeightMeters = bounds.extents.y;
                    slot.RestingHalfHeight = ComputeRestingHalfHeight(kind, bounds.extents.y);
                    slot.Layer = mf.gameObject.layer;
                    if (kind == MapPropKind.StreetLamp && nightLights != null)
                        PairNearestNightLight(slot, pivot, nightLights, maxHorizDistMeters: 3.5f);
                }
            }

            if (mr.enabled)
            {
                mr.enabled = false;
                disabledOriginals.Add(mr);
            }
        }

        void SplitAndAttachLampGlows(MeshFilter mf, float clusterDistMeters, float maxMatchDistMeters, string zoneName = MapWorld.ArenaZone)
        {
            var mesh = mf.sharedMesh;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mesh == null || mr == null || !mesh.isReadable) return;

            var verts = mesh.vertices;
            if (verts == null || verts.Length == 0) return;

            var clusters = BuildMeshClusters(mf, mesh, verts, clusterDistMeters, out var worldVerts, out var subTris, out var vertIsland, out var islandCluster);
            var matchedSlot = new int[clusters.Count];
            bool anyMatched = false;
            for (int c = 0; c < clusters.Count; c++)
            {
                matchedSlot[c] = FindBestBoundLampWithoutGlow(clusters[c].bounds.center, maxMatchDistMeters);
                if (matchedSlot[c] >= 0) anyMatched = true;
            }
            if (!anyMatched) return;

            var srcMats = mr.sharedMaterials;
            var srcAttribs = ReadSourceAttributes(mesh, verts.Length);
            var l2w = mf.transform.localToWorldMatrix;
            var normalMat = l2w.inverse.transpose;
            var remap = new int[verts.Length];

            for (int c = 0; c < clusters.Count; c++)
            {
                if (clusters[c].vertCount < 3) continue;
                Vector3 pivot = clusters[c].bounds.center;
                var subMesh = ExtractClusterMesh($"{mf.gameObject.name}_Glow_{c}", worldVerts, srcAttribs, l2w, normalMat,
                    subTris, srcMats, vertIsland, islandCluster, c, pivot, remap, out var mats);
                if (subMesh == null) continue;
                ownedMeshes.Add(subMesh);

                var proxyGo = new GameObject($"LampGlow_{c}") { hideFlags = HideFlags.DontSave };
                proxyGo.layer = mf.gameObject.layer;
                proxyGo.transform.SetParent(GetZoneRootTransform(zoneName), false);
                proxyGo.transform.SetPositionAndRotation(pivot, Quaternion.identity);
                proxyGo.AddComponent<MeshFilter>().sharedMesh = subMesh;
                var pmr = proxyGo.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = mats;
                pmr.shadowCastingMode = ShadowCastingMode.Off;
                pmr.receiveShadows = false;

                int slotIdx = matchedSlot[c];
                if (slotIdx >= 0 && slots[slotIdx].LampGlowProxy == null)
                    slots[slotIdx].LampGlowProxy = proxyGo;
            }

            if (mr.enabled)
            {
                mr.enabled = false;
                disabledOriginals.Add(mr);
            }
        }

        sealed class MeshSourceAttribs
        {
            public Vector3[] Norms;
            public Vector4[] Tangents;
            public Color32[] Colors;
            public readonly List<Vector4>[] Uvs = new List<Vector4>[4];
        }

        static MeshSourceAttribs ReadSourceAttributes(Mesh mesh, int vertCount)
        {
            var a = new MeshSourceAttribs();
            var norms = mesh.normals;
            var tangents = mesh.tangents;
            var colors = mesh.colors32;
            if (norms != null && norms.Length == vertCount) a.Norms = norms;
            if (tangents != null && tangents.Length == vertCount) a.Tangents = tangents;
            if (colors != null && colors.Length == vertCount) a.Colors = colors;
            // Preserve FULL Vector4 UV channels 0..3 (critical for _VERTEX_PALETTE cars & Fuyuki shaders!).
            for (int ch = 0; ch < 4; ch++)
            {
                var uvList = new List<Vector4>(vertCount);
                mesh.GetUVs(ch, uvList);
                if (uvList.Count == vertCount) a.Uvs[ch] = uvList;
            }
            return a;
        }

        static List<(Bounds bounds, int vertCount)> BuildMeshClusters(
            MeshFilter mf, Mesh mesh, Vector3[] verts, float clusterDistMeters,
            out Vector3[] worldVerts, out int[][] subTris, out int[] vertIsland, out int[] islandCluster)
        {
            var l2w = mf.transform.localToWorldMatrix;
            worldVerts = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) worldVerts[i] = l2w.MultiplyPoint3x4(verts[i]);

            var parent = new int[verts.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }

            int subCount = mesh.subMeshCount;
            subTris = new int[subCount][];
            for (int s = 0; s < subCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                subTris[s] = tris;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Union(tris[t], tris[t + 1]);
                    Union(tris[t + 1], tris[t + 2]);
                }
            }

            var islandIdxByRoot = new Dictionary<int, int>(64);
            var islandBounds = new List<Bounds>(64);
            var islandCounts = new List<int>(64);
            vertIsland = new int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                int r = Find(i);
                if (!islandIdxByRoot.TryGetValue(r, out int idx))
                {
                    idx = islandBounds.Count;
                    islandIdxByRoot[r] = idx;
                    islandBounds.Add(new Bounds(worldVerts[i], Vector3.zero));
                    islandCounts.Add(1);
                }
                else
                {
                    var b = islandBounds[idx];
                    b.Encapsulate(worldVerts[i]);
                    islandBounds[idx] = b;
                    islandCounts[idx]++;
                }
                vertIsland[i] = idx;
            }

            int islandCount = islandBounds.Count;
            islandCluster = new int[islandCount];
            for (int i = 0; i < islandCount; i++) islandCluster[i] = -1;
            var clusters = new List<(Bounds, int)>(32);

            for (int i = 0; i < islandCount; i++)
            {
                if (islandCluster[i] >= 0) continue;
                int cid = clusters.Count;
                islandCluster[i] = cid;
                var b = islandBounds[i];
                int vc = islandCounts[i];
                bool grew = clusterDistMeters >= 0f;
                while (grew)
                {
                    grew = false;
                    var expanded = new Bounds(b.center, b.size + new Vector3(clusterDistMeters * 2f, 1.5f, clusterDistMeters * 2f));
                    for (int j = i + 1; j < islandCount; j++)
                    {
                        if (islandCluster[j] >= 0) continue;
                        if (expanded.Intersects(islandBounds[j]))
                        {
                            islandCluster[j] = cid;
                            b.Encapsulate(islandBounds[j]);
                            vc += islandCounts[j];
                            grew = true;
                        }
                    }
                }
                clusters.Add((b, vc));
            }
            return clusters;
        }

        static Mesh ExtractClusterMesh(
            string name, Vector3[] worldVerts, MeshSourceAttribs a, Matrix4x4 l2w, Matrix4x4 normalMat,
            int[][] subTris, Material[] srcMats, int[] vertIsland, int[] islandCluster,
            int clusterId, Vector3 pivot, int[] remap, out Material[] outMats)
        {
            outMats = null;
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;

            var outVerts = new List<Vector3>(128);
            var outNorms = a.Norms != null ? new List<Vector3>(128) : null;
            var outTangents = a.Tangents != null ? new List<Vector4>(128) : null;
            var outColors = a.Colors != null ? new List<Color32>(128) : null;
            var outUvs = new List<Vector4>[4];
            for (int ch = 0; ch < 4; ch++)
                if (a.Uvs[ch] != null) outUvs[ch] = new List<Vector4>(128);

            int RemapVert(int oldIdx)
            {
                int mapped = remap[oldIdx];
                if (mapped >= 0) return mapped;
                mapped = outVerts.Count;
                remap[oldIdx] = mapped;
                outVerts.Add(worldVerts[oldIdx] - pivot);
                if (outNorms != null) outNorms.Add(normalMat.MultiplyVector(a.Norms[oldIdx]).normalized);
                if (outTangents != null)
                {
                    var tg = a.Tangents[oldIdx];
                    var wt = l2w.MultiplyVector(new Vector3(tg.x, tg.y, tg.z)).normalized;
                    outTangents.Add(new Vector4(wt.x, wt.y, wt.z, tg.w));
                }
                if (outColors != null) outColors.Add(a.Colors[oldIdx]);
                for (int ch = 0; ch < 4; ch++)
                    if (outUvs[ch] != null) outUvs[ch].Add(a.Uvs[ch][oldIdx]);
                return mapped;
            }

            var keptSubs = new List<int[]>(subTris.Length);
            var keptMats = new List<Material>(subTris.Length);
            for (int s = 0; s < subTris.Length; s++)
            {
                var tris = subTris[s];
                var dstTris = new List<int>(64);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    if (islandCluster[vertIsland[i0]] != clusterId) continue;
                    dstTris.Add(RemapVert(i0));
                    dstTris.Add(RemapVert(tris[t + 1]));
                    dstTris.Add(RemapVert(tris[t + 2]));
                }
                if (dstTris.Count > 0)
                {
                    keptSubs.Add(dstTris.ToArray());
                    keptMats.Add(srcMats != null && s < srcMats.Length ? srcMats[s] : null);
                }
            }
            if (keptSubs.Count == 0 || outVerts.Count < 3) return null;

            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(outVerts);
            if (outNorms != null) m.SetNormals(outNorms);
            if (outTangents != null) m.SetTangents(outTangents);
            if (outColors != null) m.SetColors(outColors);
            for (int ch = 0; ch < 4; ch++)
                if (outUvs[ch] != null) m.SetUVs(ch, outUvs[ch]);
            m.subMeshCount = keptSubs.Count;
            for (int s = 0; s < keptSubs.Count; s++) m.SetTriangles(keptSubs[s], s);
            if (outNorms == null) m.RecalculateNormals();
            m.RecalculateBounds();
            outMats = keptMats.ToArray();
            return m;
        }

        static Mesh BakeCenteredSingleMesh(MeshFilter mf, Vector3 pivotWorld, out Bounds localBounds)
        {
            var src = mf.sharedMesh;
            localBounds = default;
            if (src == null || !src.isReadable) return null;

            var verts = src.vertices;
            var a = ReadSourceAttributes(src, verts.Length);
            var l2w = mf.transform.localToWorldMatrix;
            var normalMat = l2w.inverse.transpose;

            var outVerts = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                outVerts[i] = l2w.MultiplyPoint3x4(verts[i]) - pivotWorld;

            var mesh = new Mesh { name = $"{mf.gameObject.name}_Fly", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(outVerts);
            if (a.Norms != null)
            {
                var outNorms = new Vector3[a.Norms.Length];
                for (int i = 0; i < a.Norms.Length; i++) outNorms[i] = normalMat.MultiplyVector(a.Norms[i]).normalized;
                mesh.SetNormals(outNorms);
            }
            if (a.Tangents != null)
            {
                var outTg = new Vector4[a.Tangents.Length];
                for (int i = 0; i < a.Tangents.Length; i++)
                {
                    var tg = a.Tangents[i];
                    var wt = l2w.MultiplyVector(new Vector3(tg.x, tg.y, tg.z)).normalized;
                    outTg[i] = new Vector4(wt.x, wt.y, wt.z, tg.w);
                }
                mesh.SetTangents(outTg);
            }
            if (a.Colors != null) mesh.SetColors(a.Colors);
            for (int ch = 0; ch < 4; ch++)
                if (a.Uvs[ch] != null) mesh.SetUVs(ch, a.Uvs[ch]);

            mesh.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) mesh.SetTriangles(src.GetTriangles(s), s);
            if (a.Norms == null) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            localBounds = mesh.bounds;
            return mesh;
        }

        int FindBestUnboundSlot(MapPropKind kind, Vector3 worldCenter, float maxHorizDistMeters)
        {
            int best = -1;
            float bestD2 = maxHorizDistMeters * maxHorizDistMeters;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null || slot.Def.Kind != kind || slot.FlyMesh != null || slot.TreeSourceFilter != null) continue;
                var wp = WorldScale.ToWorldFlat(slot.Def.Position);
                float dx = wp.x - worldCenter.x, dz = wp.z - worldCenter.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            return best;
        }

        int FindBestBoundLampWithoutGlow(Vector3 worldCenter, float maxHorizDistMeters)
        {
            int best = -1;
            float bestD2 = maxHorizDistMeters * maxHorizDistMeters;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null || slot.Def.Kind != MapPropKind.StreetLamp || slot.FlyMesh == null || slot.LampGlowProxy != null)
                    continue;
                float dx = slot.StandingCenter.x - worldCenter.x, dz = slot.StandingCenter.z - worldCenter.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            return best;
        }
    }
}
