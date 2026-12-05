using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly int BisectHeatId = Shader.PropertyToID("_Heat");
        static readonly int BisectPhaseId = Shader.PropertyToID("_Phase");

        sealed class BisectedUnitState
        {
            public int UnitId;
            public bool SawDead;
            public float GraceRemaining;
            public float SplitSprayRemaining;
            public Vector3 CutOrigin;
            public Vector3 CutFwd;
            public Vector3 CutUp;
            public Vector3 CutRight;
            public float MidHeight;
        }

        sealed class BisectedHalfInstance
        {
            public int UnitId;
            public GameObject Root;
            public readonly List<Mesh> OwnedMeshes = new List<Mesh>(6);
            public readonly List<MeshRenderer> CutRenderers = new List<MeshRenderer>(4);
            public Vector3[] SupportPoints;
            public float SideSign; // -1 = Left half (-cutRight), +1 = Right half (+cutRight)
            public Vector3 BaseOrigin;
            public Vector3 CutFwd;
            public Vector3 CutUp;
            public Vector3 CutRight;
            public float LateralOffset;
            public float LateralVel;
            public float ForwardOffset;
            public float ForwardVel;
            public float SlipSpeed;
            public float RollDeg;
            public float RollVel;
            public float TargetRoll;
            public float TargetYaw;
            public float TargetPitch;
            public float DelayRemaining;
            public float Elapsed;
            public float SmolderAccum;
            public float MidHeight;
            public int Bounces;
            public int ClockUnitId;
        }

        struct PendingBisection
        {
            public int UnitId;
            public Vector3 CutDir;
        }

        readonly Dictionary<int, BisectedUnitState> bisectedUnits = new Dictionary<int, BisectedUnitState>(4);
        readonly List<int> bisectCleanupScratch = new List<int>(4);
        readonly List<PendingBisection> pendingBisections = new List<PendingBisection>(4);
        readonly List<BisectedHalfInstance> bisectedHalves = new List<BisectedHalfInstance>(8);
        MaterialPropertyBlock bisectMpb;

        bool IsUnitBisected(int unitId) => bisectedUnits.ContainsKey(unitId);

        static void DisposeBisectionAssets() => MeshBisector.DisposeAssets();

        bool IsBisectionHiddenForPhase() =>
            net == null || net.CurrentLobbyPhase != LobbyPhase.InMatch
            || (boundClient?.World?.Rounds.Enabled == true && boundClient.World.Rounds.MatchEnded)
            || (net.CanPreview && net.PreviewPodium);

        bool HasPendingBisection(int unitId)
        {
            for (int i = 0; i < pendingBisections.Count; i++)
                if (pendingBisections[i].UnitId == unitId) return true;
            return false;
        }

        void RestoreBisectedUnitMesh(int unitId)
        {
            if ((uint)unitId >= (uint)entries.Count) return;
            var e = entries[unitId];
            if (e == null || !e.MeshHidden || e.HiddenByFog || e.HiddenInSky) return;
            e.MeshHidden = false;
            if (e.Bodygroups != null) e.Bodygroups.SetMeshHidden(false, e.Renderers);
            else if (e.Renderers != null)
                for (int r = 0; r < e.Renderers.Length; r++)
                    if (e.Renderers[r] != null && e.Renderers[r] != e.Ring)
                        e.Renderers[r].enabled = true;
        }

        void TriggerVerticalBisection(Entry victimEntry, Unit victimUnit, Vector3 cutDir)
        {
            if (victimEntry?.Transform == null || victimUnit == null) return;
            int id = victimUnit.Id;
            if (IsUnitBisected(id) || HasPendingBisection(id)) return;
            // Defer bake to LateUpdate (StepBisections) so victim Transform, Animation, Bodygroups,
            // and HiddenByFog are fresh for this frame even when casterIndex < victimId.
            pendingBisections.Add(new PendingBisection { UnitId = id, CutDir = cutDir });
        }

        void FlushPendingBisections(bool hideForPhase)
        {
            if (pendingBisections.Count == 0) return;
            for (int i = 0; i < pendingBisections.Count; i++)
            {
                if (hideForPhase) continue;
                var req = pendingBisections[i];
                if ((uint)req.UnitId >= (uint)entries.Count || IsUnitBisected(req.UnitId)) continue;
                var entry = entries[req.UnitId];
                var unit = entry?.CurrentUnit ?? ResolveDrawnUnit(req.UnitId);
                if (entry?.Transform == null || unit == null || entry.HiddenByFog || entry.HiddenInSky) continue;
                ExecuteVerticalBisection(entry, unit, req.CutDir);
            }
            pendingBisections.Clear();
        }

        void ExecuteVerticalBisection(Entry victimEntry, Unit victimUnit, Vector3 cutDir)
        {
            if (victimEntry?.Transform == null || victimUnit == null) return;

            // Guard against delayed network triggers baking an already-collapsed death clip.
            if (victimEntry.DeathElapsed > 0.14f && victimEntry.Animation != null)
            {
                string upright = ResolveClip(victimEntry.Animation, "stand")
                    ?? ResolveClip(victimEntry.Animation, "idle")
                    ?? ResolveClip(victimEntry.Animation, "lancer2_idle");
                var st = upright != null ? victimEntry.Animation[upright] : null;
                if (st != null)
                {
                    victimEntry.Bodygroups?.ApplyAt(st.clip, 0f);
                    victimEntry.Animation.Play(upright);
                    st.time = 0f;
                    victimEntry.Animation.Sample();
                }
            }

            var cutFwd = new Vector3(cutDir.x, 0f, cutDir.z);
            if (cutFwd.sqrMagnitude < 1e-4f) { var ef = victimEntry.Transform.forward; cutFwd = new Vector3(ef.x, 0f, ef.z); }
            cutFwd = cutFwd.sqrMagnitude < 1e-4f ? Vector3.forward : cutFwd.normalized;

            Vector3 basePos = victimEntry.Transform.position;
            float groundY = WorldScale.GroundY(basePos.x, basePos.z);
            var groundOrigin = new Vector3(basePos.x, groundY, basePos.z);

            var leftParts = new List<MeshBisector.BisectPart>(8);
            var rightParts = new List<MeshBisector.BisectPart>(8);
            var defaultMats = victimEntry.UsingTranslucentMaterials ? victimEntry.DefaultMaterials : null;
            if (!MeshBisector.ExtractHalves(victimEntry.Transform, victimUnit.Loadout, victimEntry.Renderers, victimEntry.Ring,
                groundOrigin, cutFwd, out var frame, leftParts, rightParts, defaultMats))
                return;

            RemoveBisectedHalvesForUnit(victimUnit.Id);
            float midHeight = Mathf.Clamp((frame.MinHeight + frame.MaxHeight) * 0.52f, 0.72f, 1.35f);
            SpawnBisectedHalf(victimUnit.Id, -1f, frame, midHeight, leftParts);
            SpawnBisectedHalf(victimUnit.Id, +1f, frame, midHeight, rightParts);

            bisectedUnits[victimUnit.Id] = new BisectedUnitState
            {
                UnitId = victimUnit.Id,
                SawDead = IsUnitDeadForDecapitation(victimUnit),
                GraceRemaining = 0.5f,
                SplitSprayRemaining = 0.16f,
                CutOrigin = frame.Origin,
                CutFwd = frame.Fwd,
                CutUp = frame.Up,
                CutRight = frame.Right,
                MidHeight = midHeight,
            };

            victimEntry.MeshHidden = true;
            if (victimEntry.Bodygroups != null) victimEntry.Bodygroups.SetMeshHidden(true, victimEntry.Renderers);
            else if (victimEntry.Renderers != null)
                for (int i = 0; i < victimEntry.Renderers.Length; i++)
                    if (victimEntry.Renderers[i] != null && victimEntry.Renderers[i] != victimEntry.Ring)
                        victimEntry.Renderers[i].enabled = false;

            // Incandescent Tigermark cleave seam burst + blood spray along the vertical torso cut.
            Vector3 chestPos = frame.Origin + frame.Up * midHeight;
            Vector3 neckPos = frame.Origin + frame.Up * Mathf.Clamp(frame.MaxHeight * 0.80f, 1.15f, 1.65f);
            SpawnVespaBlood(victimUnit, chestPos, frame.Up * 0.95f - frame.Right * 0.60f + frame.Fwd * 0.22f, 2.25f);
            SpawnVespaBlood(victimUnit, chestPos, frame.Up * 0.95f + frame.Right * 0.60f + frame.Fwd * 0.22f, 2.25f);
            SpawnVespaBlood(victimUnit, neckPos, frame.Up * 1.10f + frame.Fwd * 0.28f, 1.55f);
            SpawnLeiHengComboEmbers(victimUnit.Id, chestPos, frame.Up * 3.8f + frame.Fwd * 1.6f, count: 10, spread: 0.36f, scale: 1.20f);
            SpawnLeiHengFlashLight(victimUnit.Id, chestPos, new Color(1.0f, 0.32f, 0.14f), 9.5f, 5.2f, 0.24f);
        }

        void SpawnBisectedHalf(int unitId, float sideSign, in MeshBisector.CutFrame frame, float midHeight, List<MeshBisector.BisectPart> parts)
        {
            if (parts.Count == 0) return;
            bool isLeft = sideSign < 0f;
            var root = new GameObject($"BisectedHalf_{unitId}_{(isLeft ? "L" : "R")}");
            root.transform.SetPositionAndRotation(frame.Origin, Quaternion.identity);

            var inst = new BisectedHalfInstance
            {
                UnitId = unitId,
                Root = root,
                SideSign = sideSign,
                BaseOrigin = frame.Origin,
                CutFwd = frame.Fwd,
                CutUp = frame.Up,
                CutRight = frame.Right,
                // Asymmetric anime split: compact weighty collapse keeping both halves clearly readable inside the crater.
                LateralVel = isLeft ? 0.56f : 0.44f,
                ForwardVel = isLeft ? 0.22f : -0.15f,
                SlipSpeed = isLeft ? 0.08f : -0.14f,
                RollVel = isLeft ? 34f : 28f,
                TargetRoll = isLeft ? 82.0f : 85.5f,
                TargetYaw = isLeft ? -11.5f : 16.5f,
                TargetPitch = isLeft ? 4.2f : -3.4f,
                DelayRemaining = isLeft ? 0.14f : 0.21f,
                MidHeight = midHeight,
                ClockUnitId = unitId,
            };

            bisectMpb ??= new MaterialPropertyBlock();
            bisectMpb.Clear();
            bisectMpb.SetFloat(BisectHeatId, 1f);
            bisectMpb.SetFloat(BisectPhaseId, 0f);

            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var part = new GameObject($"Part_{i}");
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterials = p.Materials;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                inst.OwnedMeshes.Add(p.Mesh);
                if (p.UsesCutMaterial)
                {
                    mr.SetPropertyBlock(bisectMpb);
                    inst.CutRenderers.Add(mr);
                }
            }
            inst.SupportPoints = MeshBisector.ComputeSupportPoints(parts, frame.Right);
            bisectedHalves.Add(inst);
        }

        void StepBisections()
        {
            bool hideForPhase = IsBisectionHiddenForPhase();
            FlushPendingBisections(hideForPhase);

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
                        if (state.SplitSprayRemaining <= 0f && !hideForPhase && !entry.HiddenByFog)
                        {
                            Vector3 mid = state.CutOrigin + state.CutUp * state.MidHeight;
                            SpawnVespaBlood(unit, mid, state.CutUp * 0.72f - state.CutRight * 0.85f, 1.80f);
                            SpawnVespaBlood(unit, mid, state.CutUp * 0.72f + state.CutRight * 0.85f, 1.80f);
                            SpawnLeiHengComboEmbers(id, mid, state.CutUp * 2.8f, count: 6, spread: 0.30f, scale: 0.90f);
                        }
                    }
                }
                for (int i = 0; i < bisectCleanupScratch.Count; i++)
                {
                    int id = bisectCleanupScratch[i];
                    bisectedUnits.Remove(id);
                    RemoveBisectedHalvesForUnit(id);
                    RestoreBisectedUnitMesh(id);
                }
            }

            if (bisectedHalves.Count == 0) return;
            bisectMpb ??= new MaterialPropertyBlock();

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
                    h.Elapsed += dt;
                    bool justBounced = false;

                    if (h.DelayRemaining > 0f)
                    {
                        // Hairline tension beat: tiny glow-crack separation + subtle samurai slip along the cleave plane.
                        h.DelayRemaining = Mathf.Max(0f, h.DelayRemaining - dt);
                        h.LateralOffset += 0.14f * dt;
                        h.ForwardOffset += h.SlipSpeed * dt;
                        h.RollDeg = Mathf.Min(2.4f, h.RollDeg + 14f * dt);
                    }
                    else
                    {
                        if (h.RollDeg < h.TargetRoll || h.RollVel != 0f)
                        {
                            float sinR = Mathf.Sin(Mathf.Clamp(h.RollDeg, 4f, 88f) * Mathf.Deg2Rad);
                            h.RollVel += (260f + 620f * sinR) * dt;
                            h.RollDeg += h.RollVel * dt;
                            if (h.RollDeg >= h.TargetRoll)
                            {
                                h.RollDeg = h.TargetRoll;
                                if (h.Bounces == 0 && h.RollVel > 85f)
                                {
                                    h.RollVel = -h.RollVel * 0.19f;
                                    h.LateralVel *= 0.40f;
                                    h.ForwardVel *= 0.45f;
                                    h.Bounces++;
                                    justBounced = true;
                                }
                                else h.RollVel = 0f;
                            }
                        }
                        float damp = Mathf.Exp(-(h.Bounces > 0 ? 8.0f : 2.6f) * dt);
                        h.LateralOffset += h.LateralVel * dt;
                        h.LateralVel *= damp;
                        h.ForwardOffset += h.ForwardVel * dt;
                        h.ForwardVel *= damp;
                    }

                    // Left half (sideSign=-1) rolls +RollDeg around CutFwd -> top falls to -CutRight (Left).
                    // Right half (sideSign=+1) rolls -RollDeg around CutFwd -> top falls to +CutRight (Right).
                    float fallT = Mathf.Clamp01(h.RollDeg / Mathf.Max(1f, h.TargetRoll));
                    Quaternion rot = Quaternion.AngleAxis(h.TargetYaw * fallT, Vector3.up)
                        * Quaternion.AngleAxis(h.TargetPitch * fallT, h.CutRight)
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

                    Vector3 flatRight = new Vector3(h.CutRight.x, 0f, h.CutRight.z);
                    flatRight = flatRight.sqrMagnitude > 1e-4f ? flatRight.normalized : Vector3.right;
                    Vector3 xzPos = h.BaseOrigin + flatRight * (h.SideSign * h.LateralOffset) + h.CutFwd * h.ForwardOffset;
                    xzPos.y = WorldScale.GroundY(xzPos.x, xzPos.z) - minLocalY + 0.015f;
                    h.Root.transform.SetPositionAndRotation(xzPos, rot);

                    // Cool seared cut cross-section smoothly from blazing orange-gold (1.0) down to charred dark crimson (0.0).
                    if (h.CutRenderers.Count > 0)
                    {
                        float heat = Mathf.Clamp01(1f - h.Elapsed / 2.10f);
                        bisectMpb.Clear();
                        bisectMpb.SetFloat(BisectHeatId, heat);
                        bisectMpb.SetFloat(BisectPhaseId, h.Elapsed);
                        for (int r = 0; r < h.CutRenderers.Count; r++)
                            if (h.CutRenderers[r] != null) h.CutRenderers[r].SetPropertyBlock(bisectMpb);
                    }

                    bool isVisible = !hideForPhase && (!FogOfWarView.IsActive || IsPointVisible(WorldScale.ToSim(xzPos)));
                    if (justBounced && isVisible)
                    {
                        Vector3 torsoPos = xzPos + rot * (h.CutUp * h.MidHeight);
                        var unit = ResolveDrawnUnit(h.UnitId);
                        if (unit != null)
                            SpawnVespaBlood(unit, torsoPos + Vector3.up * 0.08f, Vector3.up * 0.6f + flatRight * (h.SideSign * 0.7f), 1.35f);
                        SpawnLeiHengComboEmbers(h.ClockUnitId, torsoPos + Vector3.up * 0.06f, Vector3.up * 2.0f + flatRight * (h.SideSign * 1.4f), 4, 0.25f, 0.75f);
                    }
                    else if (isVisible && h.Elapsed < 1.15f && (h.SmolderAccum += dt) >= 0.16f)
                    {
                        h.SmolderAccum = 0f;
                        Vector3 cutFacePos = xzPos + rot * (h.CutUp * (h.MidHeight * Random.Range(0.45f, 1.35f)));
                        SpawnLeiHengComboEmbers(h.ClockUnitId, cutFacePos + Vector3.up * 0.05f, Vector3.up * 1.9f, 2, 0.18f, 0.62f);
                    }
                }

                bool visible = !hideForPhase && (!FogOfWarView.IsActive || IsPointVisible(WorldScale.ToSim(h.Root.transform.position)));
                if (h.Root.activeSelf != visible) h.Root.SetActive(visible);
            }
        }

        void ClearBisections()
        {
            pendingBisections.Clear();
            foreach (var id in bisectedUnits.Keys) RestoreBisectedUnitMesh(id);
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
            h.CutRenderers.Clear();
        }
    }
}
