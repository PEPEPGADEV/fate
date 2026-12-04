using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class BisectedUnitState
        {
            public int UnitId;
            public bool SawDead;
            public float GraceRemaining;
            public float SplitSprayRemaining;
            public Vector3 CutOrigin;
            public Vector3 CutFwd;
            public Vector3 CutRight;
        }

        sealed class BisectedHalfInstance
        {
            public int UnitId;
            public GameObject Root;
            public readonly List<Mesh> OwnedMeshes = new List<Mesh>(6);
            public Vector3[] SupportPoints;
            public float SideSign; // -1 = Left half (-cutRight), +1 = Right half (+cutRight)
            public Vector3 BaseOrigin;
            public Vector3 CutFwd;
            public Vector3 CutRight;
            public float LateralOffset;
            public float LateralVel;
            public float ForwardOffset;
            public float ForwardVel;
            public float RollDeg;
            public float RollVel;
            public float DelayRemaining;
            public int Bounces;
            public int ClockUnitId;
        }

        readonly Dictionary<int, BisectedUnitState> bisectedUnits = new Dictionary<int, BisectedUnitState>(4);
        readonly List<int> bisectCleanupScratch = new List<int>(4);
        readonly List<BisectedHalfInstance> bisectedHalves = new List<BisectedHalfInstance>(8);

        bool IsUnitBisected(int unitId) => bisectedUnits.ContainsKey(unitId);

        static void DisposeBisectionAssets() => MeshBisector.DisposeAssets();

        void TriggerVerticalBisection(Entry victimEntry, Unit victimUnit, Vector3 cutDir)
        {
            if (victimEntry?.Transform == null || victimUnit == null) return;

            var cutFwd = new Vector3(cutDir.x, 0f, cutDir.z);
            if (cutFwd.sqrMagnitude < 1e-4f) { var ef = victimEntry.Transform.forward; cutFwd = new Vector3(ef.x, 0f, ef.z); }
            cutFwd = cutFwd.sqrMagnitude < 1e-4f ? Vector3.forward : cutFwd.normalized;
            var cutRight = Vector3.Cross(Vector3.up, cutFwd).normalized;

            Vector3 basePos = victimEntry.Transform.position;
            float groundY = WorldScale.GroundY(basePos.x, basePos.z);
            var planeOrigin = new Vector3(basePos.x, groundY, basePos.z);

            var leftParts = new List<(Mesh mesh, Material[] mats)>(4);
            var rightParts = new List<(Mesh mesh, Material[] mats)>(4);
            if (!MeshBisector.ExtractHalves(victimEntry.Renderers, victimEntry.Ring, ref planeOrigin, cutFwd, cutRight, leftParts, rightParts))
                return;

            RemoveBisectedHalvesForUnit(victimUnit.Id);
            SpawnBisectedHalf(victimUnit.Id, -1f, planeOrigin, cutFwd, cutRight, leftParts);
            SpawnBisectedHalf(victimUnit.Id, +1f, planeOrigin, cutFwd, cutRight, rightParts);

            bisectedUnits[victimUnit.Id] = new BisectedUnitState
            {
                UnitId = victimUnit.Id,
                SawDead = IsUnitDeadForDecapitation(victimUnit),
                GraceRemaining = 0.5f,
                SplitSprayRemaining = 0.14f,
                CutOrigin = planeOrigin,
                CutFwd = cutFwd,
                CutRight = cutRight,
            };

            victimEntry.MeshHidden = true;
            if (victimEntry.Bodygroups != null) victimEntry.Bodygroups.SetMeshHidden(true, victimEntry.Renderers);
            else if (victimEntry.Renderers != null)
                for (int i = 0; i < victimEntry.Renderers.Length; i++)
                    if (victimEntry.Renderers[i] != null && victimEntry.Renderers[i] != victimEntry.Ring)
                        victimEntry.Renderers[i].enabled = false;

            Vector3 chestPos = planeOrigin + Vector3.up * 1.15f;
            SpawnVespaBlood(victimUnit, chestPos, Vector3.up * 0.9f - cutRight * 0.55f + cutFwd * 0.20f, 2.3f);
            SpawnVespaBlood(victimUnit, chestPos, Vector3.up * 0.9f + cutRight * 0.55f + cutFwd * 0.20f, 2.3f);
        }

        void SpawnBisectedHalf(int unitId, float sideSign, Vector3 origin, Vector3 cutFwd, Vector3 cutRight, List<(Mesh mesh, Material[] mats)> parts)
        {
            if (parts.Count == 0) return;
            var root = new GameObject($"BisectedHalf_{unitId}_{(sideSign < 0f ? "L" : "R")}");
            root.transform.SetPositionAndRotation(origin, Quaternion.identity);

            var inst = new BisectedHalfInstance
            {
                UnitId = unitId,
                Root = root,
                SideSign = sideSign,
                BaseOrigin = origin,
                CutFwd = cutFwd,
                CutRight = cutRight,
                LateralVel = 0.85f,
                ForwardVel = 0.14f,
                RollVel = 28f,
                DelayRemaining = 0.13f,
                ClockUnitId = unitId,
            };

            for (int i = 0; i < parts.Count; i++)
            {
                var (mesh, mats) = parts[i];
                var part = new GameObject($"Part_{i}");
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                inst.OwnedMeshes.Add(mesh);
            }
            inst.SupportPoints = MeshBisector.ComputeSupportPoints(inst.OwnedMeshes, cutRight);
            bisectedHalves.Add(inst);
        }

        void StepBisections()
        {
            if (bisectedUnits.Count > 0)
            {
                bisectCleanupScratch.Clear();
                foreach (var kv in bisectedUnits)
                {
                    int id = kv.Key;
                    var state = kv.Value;
                    var entry = id >= 0 && id < entries.Count ? entries[id] : null;
                    var unit = entry?.CurrentUnit;

                    bool restore = entry == null || entry.Transform == null || unit == null;
                    if (!restore)
                    {
                        if (IsUnitDeadForDecapitation(unit)) state.SawDead = true;
                        else if (state.SawDead) restore = true;
                        else
                        {
                            if (!wasWorldPaused && frameDt > 0f) state.GraceRemaining -= frameDt;
                            if (state.GraceRemaining <= 0f) restore = true;
                        }
                    }

                    if (restore) { bisectCleanupScratch.Add(id); continue; }

                    if (state.SplitSprayRemaining > 0f && !wasWorldPaused && frameDt > 0f)
                    {
                        state.SplitSprayRemaining -= frameDt * ResolveUnitClock(id);
                        if (state.SplitSprayRemaining <= 0f && !entry.HiddenByFog)
                        {
                            Vector3 mid = state.CutOrigin + Vector3.up * 0.95f;
                            SpawnVespaBlood(unit, mid, Vector3.up * 0.7f - state.CutRight * 0.8f, 1.7f);
                            SpawnVespaBlood(unit, mid, Vector3.up * 0.7f + state.CutRight * 0.8f, 1.7f);
                        }
                    }
                }
                for (int i = 0; i < bisectCleanupScratch.Count; i++)
                {
                    int id = bisectCleanupScratch[i];
                    bisectedUnits.Remove(id);
                    RemoveBisectedHalvesForUnit(id);
                }
            }

            if (bisectedHalves.Count == 0) return;
            for (int i = bisectedHalves.Count - 1; i >= 0; i--)
            {
                var h = bisectedHalves[i];
                if (h.Root == null || !bisectedUnits.ContainsKey(h.UnitId))
                {
                    DisposeBisectedHalf(h);
                    bisectedHalves.RemoveAt(i);
                    continue;
                }

                if (!wasWorldPaused && frameDt > 0f)
                {
                    float dt = frameDt * ResolveUnitClock(h.ClockUnitId);
                    if (h.DelayRemaining > 0f)
                    {
                        h.DelayRemaining = Mathf.Max(0f, h.DelayRemaining - dt);
                        h.LateralOffset += 0.24f * dt;
                        h.RollDeg = Mathf.Min(3.5f, h.RollDeg + 22f * dt);
                    }
                    else
                    {
                        const float maxRoll = 85.5f;
                        if (h.RollDeg < maxRoll || h.RollVel != 0f)
                        {
                            float sinR = Mathf.Sin(Mathf.Clamp(h.RollDeg, 4f, 88f) * Mathf.Deg2Rad);
                            h.RollVel += (250f + 580f * sinR) * dt;
                            h.RollDeg += h.RollVel * dt;
                            if (h.RollDeg >= maxRoll)
                            {
                                h.RollDeg = maxRoll;
                                if (h.Bounces == 0 && h.RollVel > 90f) { h.RollVel = -h.RollVel * 0.22f; h.LateralVel *= 0.45f; h.Bounces++; }
                                else h.RollVel = 0f;
                            }
                        }
                        float damp = Mathf.Exp(-(h.Bounces > 0 ? 7.5f : 2.8f) * dt);
                        h.LateralOffset += h.LateralVel * dt;
                        h.LateralVel *= damp;
                        h.ForwardOffset += h.ForwardVel * dt;
                        h.ForwardVel *= damp;
                    }

                    // Left half (sideSign=-1) rotates +rollDeg around cutFwd -> top falls to -cutRight (Left).
                    // Right half (sideSign=+1) rotates -rollDeg around cutFwd -> top falls to +cutRight (Right).
                    float fallT = Mathf.Clamp01(h.RollDeg / 85.5f);
                    Quaternion rot = Quaternion.AngleAxis(h.SideSign * 7.5f * fallT, Vector3.up)
                        * Quaternion.AngleAxis(-h.SideSign * h.RollDeg, h.CutFwd);

                    float minLocalY = 0f;
                    if (h.SupportPoints != null && h.SupportPoints.Length > 0)
                    {
                        minLocalY = float.MaxValue;
                        for (int k = 0; k < h.SupportPoints.Length; k++)
                        {
                            float py = (rot * h.SupportPoints[k]).y;
                            if (py < minLocalY) minLocalY = py;
                        }
                    }

                    Vector3 xzPos = h.BaseOrigin + h.CutRight * (h.SideSign * h.LateralOffset) + h.CutFwd * h.ForwardOffset;
                    xzPos.y = WorldScale.GroundY(xzPos.x, xzPos.z) - minLocalY + 0.02f;
                    h.Root.transform.SetPositionAndRotation(xzPos, rot);
                }

                bool visible = !FogOfWarView.IsActive || IsPointVisible(WorldScale.ToSim(h.Root.transform.position));
                if (h.Root.activeSelf != visible) h.Root.SetActive(visible);
            }
        }

        void ClearBisections()
        {
            bisectedUnits.Clear();
            for (int i = 0; i < bisectedHalves.Count; i++) DisposeBisectedHalf(bisectedHalves[i]);
            bisectedHalves.Clear();
        }

        void RemoveBisectedHalvesForUnit(int unitId)
        {
            for (int i = bisectedHalves.Count - 1; i >= 0; i--)
            {
                if (bisectedHalves[i].UnitId != unitId) continue;
                DisposeBisectedHalf(bisectedHalves[i]);
                bisectedHalves.RemoveAt(i);
            }
        }

        static void DisposeBisectedHalf(BisectedHalfInstance h)
        {
            if (h == null) return;
            if (h.Root != null) Destroy(h.Root);
            for (int i = 0; i < h.OwnedMeshes.Count; i++)
                if (h.OwnedMeshes[i] != null) Destroy(h.OwnedMeshes[i]);
            h.OwnedMeshes.Clear();
        }
    }
}
