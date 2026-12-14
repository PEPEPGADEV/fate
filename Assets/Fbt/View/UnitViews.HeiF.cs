using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Perimeter pairs connecting geometrically adjacent vertices when anchors are stored in pentagram order {0,2,4,1,3}:
        // geometric 0=idx0, 1=idx3, 2=idx1, 3=idx4, 4=idx2 -> cycle: 0-3, 3-1, 1-4, 4-2, 2-0.
        static readonly int[] HeiFPerimeterA = { 0, 3, 1, 4, 2 };
        static readonly int[] HeiFPerimeterB = { 3, 1, 4, 2, 0 };

        // Staggered torso attachment heights (meters) so the 5 steel spokes wrap the victim in a true 3D cage.
        static readonly float[] HeiFTorsoAttachY = { 0.62f, 1.18f, 0.88f, 1.34f, 0.76f };

        const int HeiFWebSides = 6;
        const int HeiFSpokeSegs = 8;
        const int HeiFStarSegs = 8;
        const int HeiFOuterWebSegs = 5;
        const int HeiFInnerWebSegs = 4;
        const int HeiFBindLoopCount = 3;

        struct HeiWebTubeSlice
        {
            public int FirstVert;
            public int Rows;
        }

        sealed class HeiWebTrapRig
        {
            public GameObject Root;
            public int VictimUnitId;
            public Transform[] Daggers;
            public Mesh WebTubeMesh;
            public Vector3[] WebVerts;
            public Vector3[] WebNormals;
            public HeiWebTubeSlice[] Slices; // 0..4 spokes, 5..9 star chords, 10..14 outer web ring, 15..19 inner web ring
            public Vector3[] SpineScratch;
            public Vector3[] LastHiltWorld;
            public Vector3[] LastAnchorWorld;
            public Vector3[] SpokeEndWorld;
            public float[] StakeAges;
            public ElectricQuadSlot[] SpokeArcs; // 5 textured zap2x4 impulses racing down steel spokes
            public ElectricQuadSlot RingArc;     // textured zap2x4 impulse tracing the outer web ring
            public ElectricQuadSlot TorsoCoronaA;
            public ElectricQuadSlot TorsoCoronaB;
            public GameObject[] BindTubeGos;
            public Mesh[] BindTubeMeshes;        // 3 real 3D braided steel torso binding coils (zero flat hoops)
            public Vector3[][] BindSpines;
            public Vector3[][] BindVerts;
            public Vector3[][] BindNorms;
            public int LastActiveStakes;
            public float LockAge;
            public bool WasLocked;
            public float Phase;
            public bool SeenThisFrame;
        }

        readonly Dictionary<int, HeiWebTrapRig> heiWebTraps = new Dictionary<int, HeiWebTrapRig>(4);
        readonly List<int> heiWebStaleKeys = new List<int>(4);
        int heiWebSyncedFrame = -1;

        void ClearHeiWebTraps()
        {
            foreach (var kv in heiWebTraps)
                DestroyHeiWebTrapRig(kv.Value);
            heiWebTraps.Clear();
            heiWebStaleKeys.Clear();
            heiWebSyncedFrame = -1;
        }

        static void DestroyHeiWebTrapRig(HeiWebTrapRig rig)
        {
            if (rig == null) return;
            if (rig.BindTubeMeshes != null)
                for (int i = 0; i < rig.BindTubeMeshes.Length; i++)
                    DestroyRuntimeObj(ref rig.BindTubeMeshes[i]);
            if (rig.Root != null) Destroy(rig.Root);
            DestroyRuntimeObj(ref rig.WebTubeMesh);
        }

        void HandleHeiFCue(HeiLoadoutView hv, Entry e, Unit unit, HeiF f, in SimEvent ev, bool own, bool hidden)
        {
            bool spotVisible = own || !hidden || IsPointVisible(ev.Position) || IsPointVisible(f.WebCenter);

            if (ev.SecondaryId == HeiF.CueHitTerrain)
            {
                if (spotVisible)
                {
                    Vector3 hitW = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.92f;
                    SpawnHeiQElectricSnap(hitW, scale: 0.56f, duration: 0.16f, steelRicochet: true);
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, hitW, HeiSfxChannel.WebCue, PickHeiMetalClackClip, 0.46f, allowPositionalWhenHidden: spotVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiF.CueHitUnit)
            {
                hv.HasLastWebBlink = false;
                if (spotVisible)
                {
                    Vector3 hitW = WorldScale.ToWorld(ev.Position) + Vector3.up * 1.00f;
                    const float burstScale = 0.44f;
                    var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.22f,
                        hitW - Vector3.up * (HeiQHitBurstNativeY * burstScale),
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (burst != null)
                    {
                        burst.SetUniformScale(burstScale);
                        burst.BindClock(unit.Id, 1.55f);
                        burst.Mdx?.Step(0.07f);
                    }
                    SpawnHeiQElectricSnap(hitW, scale: 0.82f, duration: 0.20f);
                    PlayHeiCueSfx(e, hv, unit, hidden, hitW, HeiSfxChannel.BladePlant, "Billy/Knives/knife_backstab_metal", 0.64f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, hitW, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_d_mark", 0.50f, allowPositionalWhenHidden: spotVisible);
                }
                if (own) FollowCamera.Shake(1.4f, 0.06f);
                return;
            }

            if (ev.SecondaryId >= HeiF.CueBlinkStakeBase && ev.SecondaryId < HeiF.CueBlinkStakeBase + HeiF.StakeCount)
            {
                int step = ev.SecondaryId - HeiF.CueBlinkStakeBase;
                Vector3 curGround = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                Vector3 curMid = curGround + Vector3.up * 1.02f;
                Vector3 anchorWorld = ResolveHeiFAnchorWorld(f.GetAnchorXY(step), f.GetAnchorZ(step), f.IsAnchorWall(step));
                Vector3 centerWorld = WorldScale.ToWorld(f.WebCenter);

                if (spotVisible)
                {
                    if (hv.HasLastWebBlink)
                        SpawnHeiBlinkTrace(hv.LastWebBlinkWorld, curMid, duration: 0.16f);

                    if (EnsureHeiShadowAssets())
                    {
                        var blinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.28f,
                            curGround, Quaternion.identity, destroyImmediate: true);
                        if (blinkFx != null)
                        {
                            blinkFx.SetUniformScale(0.68f);
                            blinkFx.BindClock(unit.Id, 1.80f);
                        }
                    }

                    // Fleeting obsidian silhouette of Hei at every vertex so all 5 surround the victim at once.
                    if (e?.ModelPrefab != null)
                    {
                        Vector3 toCenter = centerWorld - curGround;
                        toCenter.y = 0f;
                        Quaternion ghostRot = toCenter.sqrMagnitude > 1e-4f
                            ? Quaternion.LookRotation(toCenter.normalized, Vector3.up)
                            : (e.Transform != null ? e.Transform.rotation : Quaternion.identity);
                        SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            curGround,
                            ghostRot,
                            (step & 1) == 0 ? "spell_1" : "attack_2",
                            0.12f,
                            ownerEntryIndex: entries.IndexOf(e),
                            timeScale: unit.TimeScale,
                            animRate: 1.55f,
                            freezeDuration: 0.16f,
                            startAlpha: 0.70f,
                            fadeDelay: 0.07f,
                            fadeDuration: 0.26f,
                            tint: HeiShadowAfterimageTint,
                            glow: new Color(0.14f, 0.58f, 0.96f, 0.72f));
                    }

                    // Crisp metallic glint burst right where the steel dagger bites into wall/prop/asphalt.
                    const float burstScale = 0.36f;
                    var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.20f,
                        anchorWorld - Vector3.up * (HeiQHitBurstNativeY * burstScale),
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (burst != null)
                    {
                        burst.SetUniformScale(burstScale);
                        burst.BindClock(unit.Id, 1.70f);
                        burst.Mdx?.Step(0.07f);
                    }
                    SpawnHeiQElectricSnap(anchorWorld, scale: 0.60f, duration: 0.16f, steelRicochet: true);

                    if (EnsureHeiShadowAssets())
                    {
                        Vector3 outDir = centerWorld - anchorWorld;
                        outDir.y = 0.25f;
                        if (outDir.sqrMagnitude < 1e-4f) outDir = Vector3.up;
                        else outDir.Normalize();
                        for (int k = 0; k < 2; k++)
                        {
                            Vector3 shardDir = (outDir + Random.insideUnitSphere * 0.48f).normalized;
                            SpawnHeiShadowShard(anchorWorld, shardDir * Random.Range(3.4f, 5.8f),
                                length: Random.Range(0.32f, 0.54f), width: Random.Range(0.07f, 0.11f),
                                duration: Random.Range(0.12f, 0.20f), intensity: 0.85f);
                        }
                    }

                    PlayHeiCueSfxVariant(e, hv, unit, hidden, anchorWorld, HeiSfxChannel.WebCue, PickHeiMetalClackClip, 0.42f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, anchorWorld, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.34f, cooldownSec: 0.055f, allowPositionalWhenHidden: spotVisible);
                }

                hv.LastWebBlinkWorld = curMid;
                hv.HasLastWebBlink = true;
                if (own) FollowCamera.Shake(1.0f, 0.05f);
                return;
            }

            if (ev.SecondaryId == HeiF.CueWebLock)
            {
                hv.HasLastWebBlink = false;
                Vector3 centerGround = WorldScale.ToWorld(ev.Position);
                Vector3 chest = centerGround + Vector3.up * 1.02f;

                foreach (var kv in heiWebTraps)
                {
                    var rig = kv.Value;
                    if (rig != null)
                    {
                        rig.LockAge = 0f;
                        rig.WasLocked = true;
                    }
                }

                if (spotVisible)
                {
                    Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    SpawnHeiQElectricSnap(chest, scale: 1.25f, duration: 0.28f);

                    var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.30f, chest, randYaw, destroyImmediate: true);
                    if (jolt != null) { jolt.SetUniformScale(1.12f); jolt.SetHueShift(0.38f); jolt.BindClock(unit.Id, 1.35f); }

                    var discharge = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.32f,
                        centerGround + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
                    if (discharge != null)
                    {
                        discharge.SetUniformScale(0.48f);
                        discharge.BindClock(unit.Id, 1.55f);
                        discharge.Mdx?.Step(0.05f);
                    }
                    var impact = SpawnTimed(AbilityVisual.HeiEImpactFx, unit, -1, null, 0.38f, chest, randYaw, destroyImmediate: true);
                    if (impact != null)
                    {
                        impact.SetUniformScale(0.58f);
                        impact.BindClock(unit.Id, 1.45f);
                    }

                    PlayHeiCueSfx(e, hv, unit, hidden, chest, HeiSfxChannel.WebCue, "Vespa/vespa_r_rip", 0.68f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, chest, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_e_drop", 0.58f, allowPositionalWhenHidden: spotVisible);
                }

                if (own) FollowCamera.Shake(2.6f, 0.10f);
            }
        }

        static Vector3 ResolveHeiFAnchorWorld(System.Numerics.Vector2 anchorXY, float anchorZ, bool isWall)
        {
            float wx = anchorXY.X * WorldScale.MetersPerUnit;
            float wz = anchorXY.Y * WorldScale.MetersPerUnit;
            if (isWall)
                return new Vector3(wx, anchorZ * WorldScale.MetersPerUnit, wz);
            return new Vector3(wx, WorldScale.GroundY(wx, wz) + 0.18f, wz);
        }

        static Mesh CreateHeiWebCombinedMesh(
            string name,
            out Vector3[] verts,
            out Vector3[] norms,
            out HeiWebTubeSlice[] slices)
        {
            const int n = HeiWebTrapModifier.MaxAnchors;
            int totalTubes = n * 4; // 5 spokes + 5 star chords + 5 outer web rings + 5 inner web rings
            slices = new HeiWebTubeSlice[totalTubes];
            int ringVerts = HeiFWebSides + 1;

            int totalVerts = 0;
            int totalTris = 0;
            for (int t = 0; t < totalTubes; t++)
            {
                int segs = t < n ? HeiFSpokeSegs
                    : t < n * 2 ? HeiFStarSegs
                    : t < n * 3 ? HeiFOuterWebSegs
                    : HeiFInnerWebSegs;
                int rows = segs + 1;
                slices[t] = new HeiWebTubeSlice { FirstVert = totalVerts, Rows = rows };
                totalVerts += rows * ringVerts;
                totalTris += segs * HeiFWebSides * 6;
            }

            verts = new Vector3[totalVerts];
            norms = new Vector3[totalVerts];
            var uvs = new Vector2[totalVerts];
            var tris = new int[totalTris];

            int ti = 0;
            for (int t = 0; t < totalTubes; t++)
            {
                var sl = slices[t];
                int segs = sl.Rows - 1;
                float uvRepeat = t < n * 2 ? 22f : 12f;
                for (int row = 0; row < sl.Rows; row++)
                {
                    float v = (float)row / segs;
                    int baseIdx = sl.FirstVert + row * ringVerts;
                    for (int s = 0; s < ringVerts; s++)
                    {
                        uvs[baseIdx + s] = new Vector2((float)s / HeiFWebSides, v * uvRepeat);
                        norms[baseIdx + s] = Vector3.up;
                    }
                }
                for (int row = 0; row < segs; row++)
                {
                    int r0 = sl.FirstVert + row * ringVerts;
                    int r1 = sl.FirstVert + (row + 1) * ringVerts;
                    for (int s = 0; s < HeiFWebSides; s++)
                    {
                        int a = r0 + s;
                        int b = r0 + s + 1;
                        int c = r1 + s;
                        int d = r1 + s + 1;
                        tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                        tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                    }
                }
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 80f);
            return mesh;
        }

        HeiWebTrapRig CreateHeiWebTrapRig(int victimId, HeiLoadoutView casterView)
        {
            EnsureHeiComboElectricAssets();
            const int n = HeiWebTrapModifier.MaxAnchors;
            var root = new GameObject($"HeiSteelWeb_{victimId}");
            root.transform.SetParent(transform, false);

            var steelMat = GetHeiSteelCableMaterial();
            var webMesh = CreateHeiWebCombinedMesh($"HeiSteelWebMesh_{victimId}", out var verts, out var norms, out var slices);
            CreateHeiTubeChild(root.transform, "BraidedSteelWeb", webMesh, steelMat);

            var rig = new HeiWebTrapRig
            {
                Root = root,
                VictimUnitId = victimId,
                Daggers = new Transform[n],
                WebTubeMesh = webMesh,
                WebVerts = verts,
                WebNormals = norms,
                Slices = slices,
                SpineScratch = new Vector3[HeiFSpokeSegs + 1],
                LastHiltWorld = new Vector3[n],
                LastAnchorWorld = new Vector3[n],
                SpokeEndWorld = new Vector3[n],
                StakeAges = new float[n],
                SpokeArcs = new ElectricQuadSlot[n],
                RingArc = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, "WebRingArc", heiElectricBoltMat) : null,
                TorsoCoronaA = heiElectricCoronaMat != null ? CreateElectricQuadSlot(root.transform, "WebTorsoCoronaA", heiElectricCoronaMat) : null,
                TorsoCoronaB = heiElectricCoronaMat != null ? CreateElectricQuadSlot(root.transform, "WebTorsoCoronaB", heiElectricCoronaMat) : null,
                BindTubeGos = new GameObject[HeiFBindLoopCount],
                BindTubeMeshes = new Mesh[HeiFBindLoopCount],
                BindSpines = new Vector3[HeiFBindLoopCount][],
                BindVerts = new Vector3[HeiFBindLoopCount][],
                BindNorms = new Vector3[HeiFBindLoopCount][],
                LockAge = 99f,
            };

            Mesh daggerMesh = casterView?.BakedDaggerMesh;
            Material srcDaggerMat = casterView?.DaggerRenderer != null ? casterView.DaggerRenderer.sharedMaterial : null;
            Material daggerMat = GetHeiHookSteelMaterial(srcDaggerMat);

            for (int i = 0; i < n; i++)
            {
                rig.StakeAges[i] = 99f;
                var dGo = new GameObject($"WebDagger_{i}");
                dGo.transform.SetParent(root.transform, false);
                dGo.transform.localScale = Vector3.one * 1.28f;
                if (daggerMesh != null)
                {
                    dGo.AddComponent<MeshFilter>().sharedMesh = daggerMesh;
                    var mr = dGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = daggerMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                dGo.SetActive(false);
                rig.Daggers[i] = dGo.transform;
                rig.SpokeArcs[i] = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, $"WebSpokeArc_{i}", heiElectricBoltMat) : null;
            }

            for (int b = 0; b < HeiFBindLoopCount; b++)
            {
                var bm = CreateHeiSteelTubeMesh($"HeiFBindTube_{victimId}_{b}", HeiQSnareLoopSegs, out var bv, out var bn);
                var go = new GameObject($"SteelBindTube_{b}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = bm;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = steelMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                rig.BindTubeGos[b] = go;
                rig.BindTubeMeshes[b] = bm;
                rig.BindSpines[b] = new Vector3[HeiQSnareLoopSegs + 1];
                rig.BindVerts[b] = bv;
                rig.BindNorms[b] = bn;
            }

            return rig;
        }

        void SyncHeiWebTraps(Simulation drawnWorld, HeiLoadoutView casterView)
        {
            if (drawnWorld == null || heiWebSyncedFrame == Time.frameCount) return;
            heiWebSyncedFrame = Time.frameCount;

            foreach (var kv in heiWebTraps)
                if (kv.Value != null) kv.Value.SeenThisFrame = false;

            float dt = wasWorldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            var units = drawnWorld.Units;
            for (int u = 0; u < units.Count; u++)
            {
                var victim = units[u];
                if (victim == null || !victim.IsAlive) continue;
                var trap = HeiWebTrapModifier.Of(victim);
                if (trap == null || trap.ActiveStakes <= 0) continue;

                bool visible = IsPointVisible(trap.Center) || IsPointVisible(victim.Position);
                if (!visible) continue;

                if (!heiWebTraps.TryGetValue(victim.Id, out var rig) || rig == null || rig.Root == null)
                {
                    rig = CreateHeiWebTrapRig(victim.Id, casterView);
                    heiWebTraps[victim.Id] = rig;
                }
                rig.SeenThisFrame = true;
                rig.Phase += dt;
                rig.LockAge += dt;

                int prevActive = rig.LastActiveStakes;
                int curActive = Mathf.Clamp(trap.ActiveStakes, 0, HeiWebTrapModifier.MaxAnchors);
                for (int s = 0; s < HeiWebTrapModifier.MaxAnchors; s++)
                {
                    if (s >= prevActive && s < curActive)
                        rig.StakeAges[s] = 0f;
                    else if (s < curActive)
                        rig.StakeAges[s] += dt;
                }
                if (trap.IsLocked && !rig.WasLocked)
                {
                    rig.LockAge = 0f;
                    rig.WasLocked = true;
                }
                rig.LastActiveStakes = curActive;

                UpdateHeiWebTrapRig(rig, victim, trap);
            }

            heiWebStaleKeys.Clear();
            foreach (var kv in heiWebTraps)
                if (kv.Value == null || !kv.Value.SeenThisFrame) heiWebStaleKeys.Add(kv.Key);

            for (int i = 0; i < heiWebStaleKeys.Count; i++)
            {
                int id = heiWebStaleKeys[i];
                if (heiWebTraps.TryGetValue(id, out var deadRig) && deadRig != null)
                {
                    if (deadRig.LastAnchorWorld != null)
                    {
                        for (int k = 0; k < deadRig.LastActiveStakes && k < deadRig.LastAnchorWorld.Length; k++)
                        {
                            Vector3 p = deadRig.LastAnchorWorld[k];
                            if (p.sqrMagnitude > 1e-4f)
                            {
                                SpawnHeiQElectricSnap(p, scale: 0.45f, duration: 0.14f, steelRicochet: true);
                                if (EnsureHeiShadowAssets())
                                    SpawnHeiShadowWisp(p, Vector3.up * 1.0f, scale: 0.32f, duration: 0.22f, intensity: 0.50f);
                            }
                        }
                    }
                    DestroyHeiWebTrapRig(deadRig);
                }
                heiWebTraps.Remove(id);
            }
        }

        void UpdateHeiWebTrapRig(HeiWebTrapRig rig, Unit victim, HeiWebTrapModifier trap)
        {
            const int n = HeiWebTrapModifier.MaxAnchors;
            int active = Mathf.Clamp(trap.ActiveStakes, 0, n);
            bool locked = trap.IsLocked;

            Vector3 victimGround = WorldScale.ToWorld(trap.Center);
            Entry victimEntry = null;
            for (int i = 0; i < entries.Count; i++)
            {
                var cand = entries[i];
                if (cand.CurrentUnit != null && cand.CurrentUnit.Id == victim.Id && cand.Transform != null)
                {
                    victimGround = cand.Transform.position;
                    victimEntry = cand;
                    break;
                }
            }
            Vector3 victimCenter = victimGround + Vector3.up * 0.98f;
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : victimCenter + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);

            float fadeOut = locked && trap.Remaining < 0.24f ? Mathf.Clamp01(trap.Remaining / 0.24f) : 1f;
            float lockSurge = locked && rig.LockAge < 0.44f ? Mathf.Clamp01(1f - rig.LockAge / 0.44f) : 0f;
            float lockTwang = locked && rig.LockAge < 0.26f
                ? 0.052f * Mathf.Exp(-13f * rig.LockAge) * Mathf.Sin(105f * rig.LockAge)
                : 0f;

            Vector3 boundsMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 boundsMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            // 1) Position embedded metallic 3D daggers + build 5 braided steel spoke cables from dagger hilts to victim torso.
            for (int i = 0; i < n; i++)
            {
                bool show = i < active;
                var dTr = rig.Daggers[i];
                if (!show)
                {
                    if (dTr != null && dTr.gameObject.activeSelf) dTr.gameObject.SetActive(false);
                    CollapseHeiWebTubeSlice(rig, i, victimCenter);
                    if (rig.SpokeArcs[i]?.Renderer != null) rig.SpokeArcs[i].Renderer.enabled = false;
                    continue;
                }

                Vector3 anchorW = ResolveHeiFAnchorWorld(trap.AnchorXY[i], trap.AnchorZ[i], trap.AnchorIsWall[i]);
                rig.LastAnchorWorld[i] = anchorW;

                Vector3 toAnchor = anchorW - victimCenter;
                Vector3 flatOut = new Vector3(toAnchor.x, 0f, toAnchor.z);
                if (flatOut.sqrMagnitude < 1e-4f) flatOut = Vector3.forward;
                else flatOut.Normalize();

                Vector3 tipDir = trap.AnchorIsWall[i]
                    ? (flatOut + Vector3.up * 0.06f).normalized
                    : (flatOut * 0.48f - Vector3.up * 0.88f).normalized;
                Vector3 hiltPos = anchorW - tipDir * 0.34f;
                rig.LastHiltWorld[i] = hiltPos;

                if (dTr != null)
                {
                    if (!dTr.gameObject.activeSelf) dTr.gameObject.SetActive(true);
                    dTr.SetPositionAndRotation(anchorW - tipDir * 0.08f, Quaternion.LookRotation(tipDir, Vector3.up));
                }

                Vector3 torsoAttach = victimGround + Vector3.up * HeiFTorsoAttachY[i] + flatOut * 0.24f;
                rig.SpokeEndWorld[i] = torsoAttach;

                float stakeAge = rig.StakeAges[i];
                float shootFrac = Mathf.Clamp01(stakeAge / 0.055f);
                shootFrac = 1f - (1f - shootFrac) * (1f - shootFrac);
                Vector3 liveEnd = Vector3.Lerp(hiltPos, torsoAttach, shootFrac);

                float localTwang = stakeAge < 0.22f
                    ? 0.048f * Mathf.Exp(-15f * stakeAge) * Mathf.Sin(118f * stakeAge)
                    : 0f;
                float sag = locked ? 0.012f : 0.075f;
                float radius = (0.0185f + lockSurge * 0.003f) * fadeOut;

                BuildHeiWebTubeSlice(rig, i, hiltPos, liveEnd, sag, localTwang + lockTwang,
                    startRadius: radius * 1.10f, endRadius: radius * 0.88f, ref boundsMin, ref boundsMax);

                // Travelling crisp zap2x4 electric pulse racing along this steel spoke (or full-length surge on lock/stake).
                UpdateHeiWebSpokeArc(rig.SpokeArcs[i], hiltPos, liveEnd,
                    rig.Phase, stakeIndex: i, stakeAge, lockSurge, fadeOut, victim.Id * 29 + i * 11, camPos);
            }

            // 2) Pentagram braided steel chords connecting dagger hilts in blink order (0->1->2->3->4, +4->0 on lock).
            for (int i = 0; i < n; i++)
            {
                bool closing = i == n - 1;
                bool showStar = closing ? (locked && active >= n) : (i + 1 < active);
                int sliceIdx = n + i;
                if (!showStar)
                {
                    CollapseHeiWebTubeSlice(rig, sliceIdx, victimCenter);
                    continue;
                }
                int aIdx = i;
                int bIdx = (i + 1) % n;
                Vector3 pA = rig.LastHiltWorld[aIdx];
                Vector3 pB = rig.LastHiltWorld[bIdx];
                float age = closing ? rig.LockAge : rig.StakeAges[bIdx];
                float frac = Mathf.Clamp01(age / 0.06f);
                frac = 1f - (1f - frac) * (1f - frac);
                Vector3 liveEnd = Vector3.Lerp(pA, pB, frac);
                float twang = (age < 0.22f ? 0.042f * Mathf.Exp(-14f * age) * Mathf.Sin(108f * age) : 0f) + lockTwang * 0.85f;
                float radius = (0.0145f + lockSurge * 0.0025f) * fadeOut;

                BuildHeiWebTubeSlice(rig, sliceIdx, pA, liveEnd, locked ? 0.018f : 0.055f, twang,
                    radius, radius, ref boundsMin, ref boundsMax);
            }

            // 3) Outer & inner concentric spider-web rings bridging adjacent spokes with an inward spider-web dip.
            float cinch = locked ? Mathf.Clamp01(rig.LockAge / 0.14f) : 0f;
            float outerT = Mathf.Lerp(0.80f, 0.75f, cinch);
            float innerT = Mathf.Lerp(0.47f, 0.40f, cinch);
            bool showRings = locked && active >= n;

            for (int i = 0; i < n; i++)
            {
                int outerSlice = n * 2 + i;
                int innerSlice = n * 3 + i;
                if (!showRings)
                {
                    CollapseHeiWebTubeSlice(rig, outerSlice, victimCenter);
                    CollapseHeiWebTubeSlice(rig, innerSlice, victimCenter);
                    continue;
                }

                int idxA = HeiFPerimeterA[i];
                int idxB = HeiFPerimeterB[i];

                Vector3 outA = Vector3.Lerp(rig.SpokeEndWorld[idxA], rig.LastHiltWorld[idxA], outerT);
                Vector3 outB = Vector3.Lerp(rig.SpokeEndWorld[idxB], rig.LastHiltWorld[idxB], outerT);
                Vector3 outMid = (outA + outB) * 0.5f;
                Vector3 outPull = (victimCenter - outMid);
                outPull = outPull.sqrMagnitude > 1e-4f ? outPull.normalized : Vector3.zero;
                BuildHeiWebCurvedSlice(rig, outerSlice, outA, outB, outPull * 0.18f, lockTwang * 0.7f,
                    0.0125f * fadeOut, ref boundsMin, ref boundsMax);

                Vector3 inA = Vector3.Lerp(rig.SpokeEndWorld[idxA], rig.LastHiltWorld[idxA], innerT);
                Vector3 inB = Vector3.Lerp(rig.SpokeEndWorld[idxB], rig.LastHiltWorld[idxB], innerT);
                Vector3 inMid = (inA + inB) * 0.5f;
                Vector3 inPull = (victimCenter - inMid);
                inPull = inPull.sqrMagnitude > 1e-4f ? inPull.normalized : Vector3.zero;
                BuildHeiWebCurvedSlice(rig, innerSlice, inA, inB, inPull * 0.11f, lockTwang * 0.55f,
                    0.0105f * fadeOut, ref boundsMin, ref boundsMax);
            }

            // Upload single combined 3D braided steel mesh.
            rig.WebTubeMesh.vertices = rig.WebVerts;
            rig.WebTubeMesh.normals = rig.WebNormals;
            if (float.IsFinite(boundsMin.x))
                rig.WebTubeMesh.bounds = new Bounds((boundsMin + boundsMax) * 0.5f, (boundsMax - boundsMin) + Vector3.one * 0.4f);

            // 4) Textured zap2x4 electric spark racing around the outer concentric spider-web ring.
            UpdateHeiWebRingArc(rig, victimCenter, outerT, showRings, lockSurge, fadeOut, victim.Id, camPos);

            // 5) Three real 3D braided steel torso wrap coils + intermittent anime corona crackles around victim.
            UpdateHeiWebBindTubes(rig, victimGround, locked, lockSurge, fadeOut, camPos, camRot);

            // Brief electric-cyan Fresnel rim flash on the ensnared victim on lock/pulse.
            if (locked && victimEntry?.Renderers != null && victimEntry.Renderers.Length > 0 && !victimEntry.HiddenByFog)
            {
                float rimAmt = Mathf.Max(lockSurge * 0.72f, 0.22f * fadeOut);
                statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                {
                    Renderers = victimEntry.Renderers,
                    Skip = victimEntry.Ring,
                    Fill = new Color(0.06f, 0.44f, 0.96f, rimAmt * 0.06f),
                    Rim = new Color(0.28f, 0.92f, 1.00f, rimAmt),
                    RimPower = 3.2f,
                });
            }
        }

        static void CollapseHeiWebTubeSlice(HeiWebTrapRig rig, int sliceIdx, Vector3 pt)
        {
            var sl = rig.Slices[sliceIdx];
            int count = sl.Rows * (HeiFWebSides + 1);
            for (int k = 0; k < count; k++)
            {
                rig.WebVerts[sl.FirstVert + k] = pt;
                rig.WebNormals[sl.FirstVert + k] = Vector3.up;
            }
        }

        static void BuildHeiWebTubeSlice(
            HeiWebTrapRig rig,
            int sliceIdx,
            Vector3 from,
            Vector3 to,
            float sag,
            float twangAmp,
            float startRadius,
            float endRadius,
            ref Vector3 boundsMin,
            ref Vector3 boundsMax)
        {
            var sl = rig.Slices[sliceIdx];
            int rows = sl.Rows;
            Vector3 seg = to - from;
            float len = seg.magnitude;
            if (len < 1e-4f || startRadius <= 1e-5f)
            {
                CollapseHeiWebTubeSlice(rig, sliceIdx, from);
                return;
            }

            Vector3 dir = seg / len;
            Vector3 perpA = Vector3.Cross(dir, Vector3.up);
            if (perpA.sqrMagnitude < 1e-4f) perpA = Vector3.right;
            else perpA.Normalize();
            Vector3 perpB = Vector3.Cross(dir, perpA).normalized;

            var spine = rig.SpineScratch;
            for (int r = 0; r < rows; r++)
            {
                float u = (float)r / (rows - 1);
                float env = Mathf.Sin(u * Mathf.PI);
                Vector3 p = Vector3.Lerp(from, to, u);
                p -= Vector3.up * (sag * env);
                if (Mathf.Abs(twangAmp) > 1e-4f)
                    p += (perpA * 0.65f + perpB * 0.76f) * (twangAmp * env);
                spine[r] = p;
            }

            WriteHeiWebTubeSlice(rig, sl, spine, dir, perpA, startRadius, endRadius, ref boundsMin, ref boundsMax);
        }

        static void BuildHeiWebCurvedSlice(
            HeiWebTrapRig rig,
            int sliceIdx,
            Vector3 from,
            Vector3 to,
            Vector3 midPull,
            float twangAmp,
            float radius,
            ref Vector3 boundsMin,
            ref Vector3 boundsMax)
        {
            var sl = rig.Slices[sliceIdx];
            int rows = sl.Rows;
            Vector3 seg = to - from;
            float len = seg.magnitude;
            if (len < 1e-4f || radius <= 1e-5f)
            {
                CollapseHeiWebTubeSlice(rig, sliceIdx, from);
                return;
            }

            Vector3 dir = seg / len;
            Vector3 perpA = Vector3.Cross(dir, Vector3.up);
            if (perpA.sqrMagnitude < 1e-4f) perpA = Vector3.right;
            else perpA.Normalize();

            var spine = rig.SpineScratch;
            for (int r = 0; r < rows; r++)
            {
                float u = (float)r / (rows - 1);
                float env = Mathf.Sin(u * Mathf.PI);
                Vector3 p = Vector3.Lerp(from, to, u) + midPull * env;
                if (Mathf.Abs(twangAmp) > 1e-4f)
                    p += Vector3.up * (twangAmp * env);
                spine[r] = p;
            }

            WriteHeiWebTubeSlice(rig, sl, spine, dir, perpA, radius, radius, ref boundsMin, ref boundsMax);
        }

        static void WriteHeiWebTubeSlice(
            HeiWebTrapRig rig,
            HeiWebTubeSlice sl,
            Vector3[] spine,
            Vector3 fallbackDir,
            Vector3 fallbackPerpA,
            float startRadius,
            float endRadius,
            ref Vector3 boundsMin,
            ref Vector3 boundsMax)
        {
            int rows = sl.Rows;
            int ringVerts = HeiFWebSides + 1;
            var verts = rig.WebVerts;
            var norms = rig.WebNormals;

            for (int r = 0; r < rows; r++)
            {
                float u = (float)r / (rows - 1);
                float rad = Mathf.Lerp(startRadius, endRadius, u);
                Vector3 tan = r == 0 ? spine[1] - spine[0]
                    : r == rows - 1 ? spine[r] - spine[r - 1]
                    : spine[r + 1] - spine[r - 1];
                if (tan.sqrMagnitude < 1e-6f) tan = fallbackDir;
                else tan.Normalize();

                Vector3 nA = Vector3.Cross(tan, Vector3.up);
                if (nA.sqrMagnitude < 1e-4f) nA = fallbackPerpA;
                else nA.Normalize();
                Vector3 nB = Vector3.Cross(tan, nA).normalized;

                Vector3 center = spine[r];
                int baseIdx = sl.FirstVert + r * ringVerts;
                for (int s = 0; s < ringVerts; s++)
                {
                    float ang = (float)s / HeiFWebSides * Mathf.PI * 2f;
                    Vector3 n = nA * Mathf.Cos(ang) + nB * Mathf.Sin(ang);
                    Vector3 v = center + n * rad;
                    verts[baseIdx + s] = v;
                    norms[baseIdx + s] = n;
                    boundsMin = Vector3.Min(boundsMin, v);
                    boundsMax = Vector3.Max(boundsMax, v);
                }
            }
        }

        static void UpdateHeiWebSpokeArc(ElectricQuadSlot slot, Vector3 from, Vector3 to, float phase,
            int stakeIndex, float stakeAge, float lockSurge, float fadeOut, int seed, Vector3 camPos)
        {
            if (slot == null) return;
            Vector3 seg = to - from;
            if (seg.sqrMagnitude < 0.04f || fadeOut <= 0.01f)
            {
                slot.Renderer.enabled = false;
                return;
            }

            float t0, t1, intensity, width;
            if (lockSurge > 0.02f || stakeAge < 0.18f)
            {
                float burst = Mathf.Max(lockSurge, stakeAge < 0.18f ? 1f - stakeAge / 0.18f : 0f);
                t0 = 0f;
                t1 = 1f;
                intensity = fadeOut * (0.65f + 1.55f * burst);
                width = Mathf.Lerp(0.42f, 0.68f, burst) * fadeOut;
            }
            else
            {
                float cycle = (phase * 1.45f + stakeIndex * 0.23f) % 1.35f;
                if (cycle > 0.68f)
                {
                    slot.Renderer.enabled = false;
                    return;
                }
                float head = Mathf.Clamp01(cycle / 0.62f);
                t0 = Mathf.Max(0f, head - 0.34f);
                t1 = head;
                float env = Mathf.Sin(head * Mathf.PI);
                intensity = fadeOut * (0.45f + 0.95f * env);
                width = 0.46f * fadeOut;
            }

            Vector3 pA = Vector3.Lerp(from, to, t0);
            Vector3 pB = Vector3.Lerp(from, to, t1);
            int tick = Mathf.FloorToInt(phase * 28f) + seed;
            PlaceElectricRibbon(slot, pA, pB, width, camPos, pullTowardCam: 0.12f, lengthPad: 1.20f);
            ApplyElectricBlock(slot, 2f, 4f, (tick * 3) & 7, (tick & 1) != 0, intensity,
                lockSurge > 0.05f ? HeiElecBoltOuter : HeiElecArcOuter,
                lockSurge > 0.05f ? HeiElecBoltCore : HeiElecArcCore);
        }

        static void UpdateHeiWebRingArc(HeiWebTrapRig rig, Vector3 victimCenter, float outerT,
            bool showRings, float lockSurge, float fadeOut, int victimId, Vector3 camPos)
        {
            var slot = rig.RingArc;
            if (slot == null) return;
            if (!showRings || fadeOut <= 0.01f)
            {
                slot.Renderer.enabled = false;
                return;
            }

            const int n = HeiWebTrapModifier.MaxAnchors;
            float ringPhase = (rig.Phase * 2.1f) % n;
            int segIdx = Mathf.FloorToInt(ringPhase) % n;
            float localU = ringPhase - Mathf.Floor(ringPhase);

            int idxA = HeiFPerimeterA[segIdx];
            int idxB = HeiFPerimeterB[segIdx];
            Vector3 pA = Vector3.Lerp(rig.SpokeEndWorld[idxA], rig.LastHiltWorld[idxA], outerT);
            Vector3 pB = Vector3.Lerp(rig.SpokeEndWorld[idxB], rig.LastHiltWorld[idxB], outerT);
            Vector3 mid = (pA + pB) * 0.5f;
            Vector3 pull = (victimCenter - mid);
            pull = pull.sqrMagnitude > 1e-4f ? pull.normalized * 0.18f : Vector3.zero;

            float t0 = Mathf.Max(0f, localU - 0.42f);
            float t1 = Mathf.Min(1f, localU + 0.14f);
            Vector3 a = Vector3.Lerp(pA, pB, t0) + pull * Mathf.Sin(t0 * Mathf.PI);
            Vector3 b = Vector3.Lerp(pA, pB, t1) + pull * Mathf.Sin(t1 * Mathf.PI);
            int tick = Mathf.FloorToInt(rig.Phase * 28f) + victimId * 7;
            PlaceElectricRibbon(slot, a, b, (0.38f + lockSurge * 0.24f) * fadeOut, camPos, pullTowardCam: 0.12f, lengthPad: 1.22f);
            ApplyElectricBlock(slot, 2f, 4f, (tick * 5 + 2) & 7, (tick & 1) != 0, fadeOut * (1.25f + 0.85f * lockSurge),
                HeiElecArcOuter, HeiElecArcCore);
        }

        static void UpdateHeiWebBindTubes(HeiWebTrapRig rig, Vector3 victimGround, bool locked,
            float lockSurge, float fadeOut, Vector3 camPos, Quaternion camRot)
        {
            bool show = locked && fadeOut > 0.01f;
            for (int b = 0; b < HeiFBindLoopCount; b++)
            {
                var go = rig.BindTubeGos[b];
                if (go == null) continue;
                if (!show)
                {
                    if (go.activeSelf) go.SetActive(false);
                    continue;
                }
                if (!go.activeSelf) go.SetActive(true);

                float yBase = b == 0 ? 0.72f : b == 1 ? 1.02f : 1.22f;
                float radius = b == 1 ? 0.30f : 0.32f;
                float tiltSide = b == 0 ? 0.18f : b == 1 ? -0.19f : 0.11f;
                float tiltBack = b == 0 ? -0.09f : b == 1 ? 0.13f : -0.14f;
                float tubeRad = (0.020f + lockSurge * 0.004f) * fadeOut;

                FillHeiSnareLoopTube(rig.BindTubeMeshes[b], rig.BindSpines[b], rig.BindVerts[b], rig.BindNorms[b],
                    victimGround + Vector3.up * yBase, Vector3.forward, Vector3.right, radius, tiltSide, tiltBack, tubeRad);
            }

            Vector3 chest = victimGround + Vector3.up * 0.98f;
            if (!show)
            {
                if (rig.TorsoCoronaA?.Renderer != null) rig.TorsoCoronaA.Renderer.enabled = false;
                if (rig.TorsoCoronaB?.Renderer != null) rig.TorsoCoronaB.Renderer.enabled = false;
                return;
            }
            bool surging = lockSurge > 0.05f;
            UpdateHeiTetherTorsoCorona(rig.TorsoCoronaA, chest + Vector3.right * 0.22f + Vector3.up * 0.12f,
                rig.Phase, 0.48f, 0.11f, true, surging, camPos, camRot, 211);
            UpdateHeiTetherTorsoCorona(rig.TorsoCoronaB, chest - Vector3.right * 0.22f - Vector3.up * 0.08f,
                rig.Phase, 0.56f, 0.54f, true, surging, camPos, camRot, 277);
        }
    }
}
