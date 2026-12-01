using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class DecapitatedUnitState
        {
            public int UnitId;
            public Transform HeadBone;
            public Vector3 OriginalScale;
            public bool IsDummy;
            public bool SawDead;
            public float GraceRemaining;
            public float RestoreRemaining;
            public float NeckSprayRemaining;
        }

        sealed class SeveredHeadInstance
        {
            public int UnitId;
            public bool IsDummy;
            public GameObject Root;
            public readonly List<Mesh> OwnedMeshes = new List<Mesh>(4);
            public Vector3 Velocity;
            public Vector3 AngularVelocity;
            public float Elapsed;
            public float Lifetime;
            public int Bounces;
            public int ClockUnitId;
        }

        readonly Dictionary<int, DecapitatedUnitState> decapitatedUnits = new Dictionary<int, DecapitatedUnitState>(4);
        readonly List<int> decapCleanupScratch = new List<int>(4);
        readonly List<SeveredHeadInstance> severedHeads = new List<SeveredHeadInstance>(4);

        internal static Transform ResolveHeadBone(Transform root, string loadout)
        {
            if (root == null) return null;

            string exactName = loadout switch
            {
                Loadouts.Vespa => "head",
                Loadouts.Zenitsu => "YDFBip001 Head25",
                Loadouts.Ikki => "bone_005",
                _ => null,
            };

            var all = root.GetComponentsInChildren<Transform>(true);
            if (exactName != null)
            {
                for (int i = 0; i < all.Length; i++)
                    if (all[i].name == exactName) return all[i];
            }

            // Generic fallback for Masters and future heroes: prefer a rigged bone containing "head" (not attachments/end).
            Transform fallback = null;
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (n.IndexOf("head", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (n.IndexOf("overhead", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("attach", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.EndsWith("_end", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(n, "head", StringComparison.OrdinalIgnoreCase)) return all[i];
                if (fallback == null) fallback = all[i];
            }
            return fallback;
        }

        internal static bool ExtractSeveredHeadMeshes(
            Renderer[] renderers,
            Transform headBone,
            out Vector3 pivotWorld,
            List<(Mesh mesh, Material[] materials)> results)
        {
            results.Clear();
            Vector3 pivot = headBone != null ? headBone.position : Vector3.zero;
            pivotWorld = pivot;
            if (renderers == null || headBone == null) return false;

            var headTree = new HashSet<Transform>();
            var sub = headBone.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < sub.Length; i++) headTree.Add(sub[i]);

            var baked = new Mesh { name = "TempDecapBake" };
            try
            {
                for (int r = 0; r < renderers.Length; r++)
                {
                    if (!(renderers[r] is SkinnedMeshRenderer smr)) continue;
                    if (!smr.enabled || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null) continue;

                    var srcMesh = smr.sharedMesh;
                    var bones = smr.bones;
                    if (bones == null || bones.Length == 0) continue;

                    var isHeadBoneIdx = new bool[bones.Length];
                    bool anyHeadBone = false;
                    for (int b = 0; b < bones.Length; b++)
                    {
                        if (bones[b] != null && headTree.Contains(bones[b]))
                        {
                            isHeadBoneIdx[b] = true;
                            anyHeadBone = true;
                        }
                    }
                    if (!anyHeadBone) continue;

                    var weights = srcMesh.boneWeights;
                    if (weights == null || weights.Length == 0) continue;

                    var isHeadVert = new bool[weights.Length];
                    int headVertCount = 0;
                    for (int v = 0; v < weights.Length; v++)
                    {
                        var bw = weights[v];
                        float w = 0f;
                        if (bw.boneIndex0 >= 0 && bw.boneIndex0 < isHeadBoneIdx.Length && isHeadBoneIdx[bw.boneIndex0]) w += bw.weight0;
                        if (bw.boneIndex1 >= 0 && bw.boneIndex1 < isHeadBoneIdx.Length && isHeadBoneIdx[bw.boneIndex1]) w += bw.weight1;
                        if (bw.boneIndex2 >= 0 && bw.boneIndex2 < isHeadBoneIdx.Length && isHeadBoneIdx[bw.boneIndex2]) w += bw.weight2;
                        if (bw.boneIndex3 >= 0 && bw.boneIndex3 < isHeadBoneIdx.Length && isHeadBoneIdx[bw.boneIndex3]) w += bw.weight3;
                        if (w >= 0.35f)
                        {
                            isHeadVert[v] = true;
                            headVertCount++;
                        }
                    }
                    if (headVertCount < 3) continue;

                    // Legacy BakeMesh already includes skeleton scale with useScale=false; transform via pos+rot only.
                    baked.Clear();
                    smr.BakeMesh(baked, false);
                    var bVerts = baked.vertices;
                    if (bVerts == null || bVerts.Length != weights.Length) continue;
                    var bNorms = baked.normals;
                    var bUvs = srcMesh.uv;
                    bool hasNorms = bNorms != null && bNorms.Length == bVerts.Length;
                    bool hasUvs = bUvs != null && bUvs.Length == bVerts.Length;

                    var smrPos = smr.transform.position;
                    var smrRot = smr.transform.rotation;

                    int subCount = srcMesh.subMeshCount;
                    var remap = new int[bVerts.Length];
                    for (int i = 0; i < remap.Length; i++) remap[i] = -1;

                    var newVerts = new List<Vector3>(headVertCount);
                    var newNorms = hasNorms ? new List<Vector3>(headVertCount) : null;
                    var newUvs = hasUvs ? new List<Vector2>(headVertCount) : null;
                    var keptSubTris = new List<int[]>(subCount);
                    var keptMats = new List<Material>(subCount);
                    var srcMats = smr.sharedMaterials;
                    int totalTris = 0;

                    for (int s = 0; s < subCount; s++)
                    {
                        var tris = srcMesh.GetTriangles(s);
                        var outTris = new List<int>(tris.Length / 4);
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                            int hits = (isHeadVert[i0] ? 1 : 0) + (isHeadVert[i1] ? 1 : 0) + (isHeadVert[i2] ? 1 : 0);
                            if (hits < 2) continue;

                            outTris.Add(RemapVert(i0));
                            outTris.Add(RemapVert(i1));
                            outTris.Add(RemapVert(i2));
                        }
                        if (outTris.Count > 0)
                        {
                            keptSubTris.Add(outTris.ToArray());
                            keptMats.Add(srcMats != null && s < srcMats.Length ? srcMats[s] : null);
                            totalTris += outTris.Count;
                        }
                    }

                    if (totalTris == 0) continue;

                    var headMesh = new Mesh
                    {
                        name = $"SeveredHead_{smr.name}",
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                    headMesh.SetVertices(newVerts);
                    if (newNorms != null) headMesh.SetNormals(newNorms);
                    if (newUvs != null) headMesh.SetUVs(0, newUvs);
                    headMesh.subMeshCount = keptSubTris.Count;
                    for (int s = 0; s < keptSubTris.Count; s++)
                        headMesh.SetTriangles(keptSubTris[s], s);
                    if (newNorms == null) headMesh.RecalculateNormals();
                    headMesh.RecalculateBounds();
                    results.Add((headMesh, keptMats.ToArray()));

                    int RemapVert(int oldIdx)
                    {
                        int mapped = remap[oldIdx];
                        if (mapped >= 0) return mapped;
                        mapped = newVerts.Count;
                        remap[oldIdx] = mapped;
                        Vector3 worldV = smrPos + smrRot * bVerts[oldIdx];
                        newVerts.Add(worldV - pivot);
                        if (newNorms != null) newNorms.Add(smrRot * bNorms[oldIdx]);
                        if (newUvs != null) newUvs.Add(bUvs[oldIdx]);
                        return mapped;
                    }
                }
            }
            finally
            {
                DestroyImmediate(baked);
            }

            return results.Count > 0;
        }

        void TriggerDecapitation(Entry victimEntry, Unit victimUnit, Vector3 cutDir, bool isDummy)
        {
            if (victimEntry?.Transform == null || victimUnit == null) return;
            var headBone = ResolveHeadBone(victimEntry.Transform, victimUnit.Loadout);
            if (headBone == null) return;

            // Restore scale briefly if re-decapitating the dummy so the baked head has full scale!
            if (decapitatedUnits.TryGetValue(victimUnit.Id, out var existing) && existing.HeadBone != null)
                existing.HeadBone.localScale = existing.OriginalScale;

            var extracted = new List<(Mesh mesh, Material[] materials)>(4);
            bool hasMesh = ExtractSeveredHeadMeshes(victimEntry.Renderers, headBone, out var pivotWorld, extracted);

            if (hasMesh)
            {
                for (int i = severedHeads.Count - 1; i >= 0; i--)
                {
                    if (severedHeads[i].UnitId == victimUnit.Id)
                    {
                        DisposeSeveredHead(severedHeads[i]);
                        severedHeads.RemoveAt(i);
                    }
                }

                var root = new GameObject($"SeveredHead_{victimUnit.Id}");
                root.transform.position = pivotWorld;
                root.transform.rotation = Quaternion.identity;

                var inst = new SeveredHeadInstance
                {
                    UnitId = victimUnit.Id,
                    IsDummy = isDummy,
                    Root = root,
                    Elapsed = 0f,
                    Lifetime = isDummy ? 3.5f : float.PositiveInfinity,
                    Bounces = 0,
                    ClockUnitId = victimUnit.Id,
                };

                var flatCut = new Vector3(cutDir.x, 0f, cutDir.z);
                if (flatCut.sqrMagnitude < 1e-4f) flatCut = victimEntry.Transform.forward;
                else flatCut.Normalize();
                var side = new Vector3(-flatCut.z, 0f, flatCut.x);

                inst.Velocity = flatCut * 2.35f + side * 1.15f + Vector3.up * 3.65f;
                inst.AngularVelocity = new Vector3(410f, 540f, -310f);

                for (int i = 0; i < extracted.Count; i++)
                {
                    var (mesh, mats) = extracted[i];
                    var part = new GameObject($"Part_{i}");
                    part.transform.SetParent(root.transform, false);
                    var mf = part.AddComponent<MeshFilter>();
                    mf.sharedMesh = mesh;
                    var mr = part.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = mats;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    inst.OwnedMeshes.Add(mesh);
                }

                severedHeads.Add(inst);
            }

            Vector3 originalScale = existing != null ? existing.OriginalScale : headBone.localScale;
            decapitatedUnits[victimUnit.Id] = new DecapitatedUnitState
            {
                UnitId = victimUnit.Id,
                HeadBone = headBone,
                OriginalScale = originalScale,
                IsDummy = isDummy,
                SawDead = !victimUnit.IsAlive,
                GraceRemaining = 1.2f,
                RestoreRemaining = isDummy ? 3.5f : float.PositiveInfinity,
                NeckSprayRemaining = 0.14f,
            };

            headBone.localScale = new Vector3(0.0001f, 0.0001f, 0.0001f);
            SpawnVespaBlood(victimUnit, pivotWorld, Vector3.up + cutDir * 0.35f, 2.2f);
        }

        void StepDecapitations()
        {
            if (decapitatedUnits.Count > 0)
            {
                decapCleanupScratch.Clear();
                foreach (var kv in decapitatedUnits)
                {
                    int id = kv.Key;
                    var state = kv.Value;
                    var entry = id >= 0 && id < entries.Count ? entries[id] : null;
                    var unit = entry?.CurrentUnit;

                    bool restore = entry == null || entry.Transform == null || state.HeadBone == null || unit == null;
                    if (!restore)
                    {
                        if (state.IsDummy)
                        {
                            if (!wasWorldPaused && frameDt > 0f)
                                state.RestoreRemaining -= frameDt * ResolveUnitClock(id);
                            if (state.RestoreRemaining <= 0f) restore = true;
                        }
                        else if (!unit.IsAlive)
                        {
                            // Victim is playing death animation / lying dead -> stay headless until actual respawn.
                            state.SawDead = true;
                        }
                        else if (state.SawDead)
                        {
                            // Victim respawned or round reset after being dead -> restore head cleanly.
                            restore = true;
                        }
                        else
                        {
                            // Predicted killer can trigger 1-2 frames ahead of remote.World death; keep headless during grace window.
                            if (!wasWorldPaused && frameDt > 0f)
                                state.GraceRemaining -= frameDt;
                            if (state.GraceRemaining <= 0f) restore = true;
                        }
                    }

                    if (restore)
                    {
                        if (state.HeadBone != null)
                            state.HeadBone.localScale = state.OriginalScale;
                        decapCleanupScratch.Add(id);
                        continue;
                    }

                    state.HeadBone.localScale = new Vector3(0.0001f, 0.0001f, 0.0001f);
                    if (state.NeckSprayRemaining > 0f && !wasWorldPaused && frameDt > 0f)
                    {
                        state.NeckSprayRemaining -= frameDt * ResolveUnitClock(id);
                        if (state.NeckSprayRemaining <= 0f && !entry.HiddenByFog)
                            SpawnVespaBlood(unit, state.HeadBone.position, Vector3.up, 1.8f);
                    }
                }
                for (int i = 0; i < decapCleanupScratch.Count; i++)
                    decapitatedUnits.Remove(decapCleanupScratch[i]);
            }

            if (severedHeads.Count == 0) return;
            for (int i = severedHeads.Count - 1; i >= 0; i--)
            {
                var h = severedHeads[i];
                if (h.Root == null || !decapitatedUnits.ContainsKey(h.UnitId))
                {
                    DisposeSeveredHead(h);
                    severedHeads.RemoveAt(i);
                    continue;
                }
                if (wasWorldPaused || frameDt <= 0f) continue;

                float dt = frameDt * ResolveUnitClock(h.ClockUnitId);
                h.Elapsed += dt;
                if (float.IsFinite(h.Lifetime) && h.Elapsed >= h.Lifetime)
                {
                    DisposeSeveredHead(h);
                    severedHeads.RemoveAt(i);
                    continue;
                }

                const float gravity = 15.0f;
                const float headRadius = 0.14f;
                h.Velocity.y -= gravity * dt;
                var pos = h.Root.transform.position + h.Velocity * dt;
                float groundY = WorldScale.GroundY(pos.x, pos.z) + headRadius;

                if (pos.y <= groundY)
                {
                    pos.y = groundY;
                    if (h.Bounces < 2 && Mathf.Abs(h.Velocity.y) > 0.85f)
                    {
                        h.Velocity.y = -h.Velocity.y * 0.36f;
                        h.Velocity.x *= 0.62f;
                        h.Velocity.z *= 0.62f;
                        h.AngularVelocity *= 0.58f;
                        h.Bounces++;
                    }
                    else
                    {
                        h.Velocity.y = 0f;
                        float damp = Mathf.Exp(-7.5f * dt);
                        h.Velocity.x *= damp;
                        h.Velocity.z *= damp;
                        h.AngularVelocity *= damp;
                    }
                }

                h.Root.transform.position = pos;
                h.Root.transform.Rotate(h.AngularVelocity * dt, Space.World);

                bool visible = !FogOfWarView.IsActive || IsPointVisible(WorldScale.ToSim(pos));
                if (h.Root.activeSelf != visible) h.Root.SetActive(visible);

                // Smoothly shrink away only for timed dummy heads; real heroes' severed heads remain until respawn/round end.
                if (float.IsFinite(h.Lifetime))
                {
                    float fadeStart = h.Lifetime - 0.45f;
                    if (h.Elapsed > fadeStart)
                    {
                        float s = Mathf.Clamp01(1f - (h.Elapsed - fadeStart) / 0.45f);
                        h.Root.transform.localScale = Vector3.one * s;
                    }
                }
            }
        }

        void ClearDecapitations()
        {
            foreach (var kv in decapitatedUnits)
                if (kv.Value?.HeadBone != null)
                    kv.Value.HeadBone.localScale = kv.Value.OriginalScale;
            decapitatedUnits.Clear();

            for (int i = 0; i < severedHeads.Count; i++)
                DisposeSeveredHead(severedHeads[i]);
            severedHeads.Clear();
        }

        static void DisposeSeveredHead(SeveredHeadInstance h)
        {
            if (h == null) return;
            if (h.Root != null) Destroy(h.Root);
            for (int i = 0; i < h.OwnedMeshes.Count; i++)
                if (h.OwnedMeshes[i] != null) Destroy(h.OwnedMeshes[i]);
            h.OwnedMeshes.Clear();
        }
    }
}
