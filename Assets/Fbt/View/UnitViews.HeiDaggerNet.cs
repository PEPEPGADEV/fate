using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const int HeiDaggerNetMaxNodes = 6;
        const int HeiDaggerNetMaxPairs = 15; // 6 * 5 / 2
        const int HeiDaggerNetTubeSides = 6;
        const int HeiDaggerNetWireSegs = 8;
        const int HeiDaggerNetPreviewPoints = 6;
        const int HeiDaggerNetMaxFlying = 6;
        const int HeiDaggerNetLinkDashes = 48;
        const float HeiDaggerNetLinkDashFrac = 0.55f;
        const float HeiDaggerNetLinkOverlapMargin = 8f;
        const float HeiDaggerNetLinkNodeClearance = 18f;
        const float HeiDaggerNetLinkRibbonY = 0.085f;
        const float HeiDaggerNetLinkOutlineExtra = 0.044f;
        const int HeiDaggerNetNodeRingSegs = 36;
        const int HeiDaggerNetCursorRingSegs = 40;
        const float HeiDaggerNetHiltHeight = 0.52f;

        static readonly Color HeiDaggerNetIdleRingCol = new Color(1.00f, 0.80f, 0.24f, 0.78f);
        static readonly Color HeiDaggerNetAimRingCol = new Color(1.00f, 0.84f, 0.30f, 0.88f);
        static readonly Color HeiDaggerNetInRangeRingCol = new Color(0.24f, 1.00f, 0.58f, 0.96f);
        static readonly Color HeiDaggerNetOutRangeRingCol = new Color(0.76f, 0.80f, 0.88f, 0.34f);
        static readonly Color HeiDaggerNetNodeRingCol = new Color(0.22f, 0.80f, 1.00f, 0.62f);
        static readonly Color HeiDaggerNetCursorValidCol = new Color(0.24f, 1.00f, 0.60f, 0.95f);
        static readonly Color HeiDaggerNetCursorInvalidCol = new Color(1.00f, 0.34f, 0.24f, 0.95f);
        static readonly Color HeiDaggerNetPreviewLineStart = new Color(0.26f, 1.00f, 0.66f, 0.92f);
        static readonly Color HeiDaggerNetPreviewLineEnd = new Color(0.70f, 1.00f, 0.85f, 0.85f);

        struct HeiDaggerWireSlice { public int FirstVert, Rows; }

        struct HeiLinkDash
        {
            public float CenterX, CenterZ, C0, S0, C1, S1, Y0, Y1, WidthM;
            public Color Col;
        }

        sealed class HeiDaggerNetRig
        {
            public GameObject Root;
            public readonly Transform[] NodeTransforms = new Transform[HeiDaggerNetMaxNodes];
            public readonly MeshFilter[] NodeFilters = new MeshFilter[HeiDaggerNetMaxNodes];
            public readonly MeshRenderer[] NodeRenderers = new MeshRenderer[HeiDaggerNetMaxNodes];
            public readonly ElectricQuadSlot[] NodeSparks = new ElectricQuadSlot[HeiDaggerNetMaxNodes];
            public readonly ElectricQuadSlot[] NodeCoronas = new ElectricQuadSlot[HeiDaggerNetMaxNodes];
            public readonly int[] NodeSeqs = new int[HeiDaggerNetMaxNodes], PrevSeqs = new int[HeiDaggerNetMaxNodes];
            public readonly float[] NodeAges = new float[HeiDaggerNetMaxNodes], PrevAges = new float[HeiDaggerNetMaxNodes], NodeFades = new float[HeiDaggerNetMaxNodes];
            public readonly Vector3[] NodeGroundWorld = new Vector3[HeiDaggerNetMaxNodes], NodeHiltWorld = new Vector3[HeiDaggerNetMaxNodes];
            public readonly bool[] NodeVisible = new bool[HeiDaggerNetMaxNodes];
            public bool UsingBakedMesh;

            public Mesh WireTubeMesh;
            public MeshRenderer WireTubeRenderer;
            public Vector3[] WireVerts, WireNormals;
            public readonly Vector3[] SpineScratch = new Vector3[HeiDaggerNetWireSegs + 1];
            public HeiDaggerWireSlice[] WireSlices;
            public readonly LineRenderer[] WireFilaments = new LineRenderer[HeiDaggerNetMaxPairs];
            public readonly ElectricQuadSlot[] WireArcsPrimary = new ElectricQuadSlot[HeiDaggerNetMaxPairs];
            public readonly ElectricQuadSlot[] WireArcsSecondary = new ElectricQuadSlot[HeiDaggerNetMaxPairs];

            public readonly LineRenderer[] PreviewLines = new LineRenderer[HeiDaggerNetMaxNodes];
            public readonly LineRenderer[] NodeBaseRings = new LineRenderer[HeiDaggerNetMaxNodes];
            public readonly int[] CachedRingSeqs = new int[HeiDaggerNetMaxNodes], CachedLinkSeqs = new int[HeiDaggerNetMaxNodes];
            public Mesh LinkPerimeterMesh;
            public MeshRenderer LinkPerimeterRenderer;
            public readonly List<Vector3> LinkVerts = new List<Vector3>(HeiDaggerNetMaxNodes * HeiDaggerNetLinkDashes * 8);
            public readonly List<Color> LinkColors = new List<Color>(HeiDaggerNetMaxNodes * HeiDaggerNetLinkDashes * 8);
            public readonly List<Vector2> LinkUvs = new List<Vector2>(HeiDaggerNetMaxNodes * HeiDaggerNetLinkDashes * 8);
            public readonly List<int> LinkTris = new List<int>(HeiDaggerNetMaxNodes * HeiDaggerNetLinkDashes * 12);
            public readonly HeiLinkDash[] LinkDashScratch = new HeiLinkDash[HeiDaggerNetMaxNodes * HeiDaggerNetLinkDashes];
            public bool LinkCacheValid, CachedLinkAiming, CachedLinkHasCursor;
            public int CachedLinkNodeCount, CachedLinkVisMask, CachedLinkConnectMask;
            public LineRenderer CursorRing;

            public readonly GameObject[] FlyingRoots = new GameObject[HeiDaggerNetMaxFlying];
            public readonly Transform[] FlyingMeshes = new Transform[HeiDaggerNetMaxFlying];
            public readonly MeshFilter[] FlyingFilters = new MeshFilter[HeiDaggerNetMaxFlying];
            public readonly MeshRenderer[] FlyingRenderers = new MeshRenderer[HeiDaggerNetMaxFlying];
            public readonly ElectricQuadSlot[] FlyingTrails = new ElectricQuadSlot[HeiDaggerNetMaxFlying];
            public readonly ElectricQuadSlot[] FlyingSparks = new ElectricQuadSlot[HeiDaggerNetMaxFlying];

            public float Phase;
        }

        readonly Dictionary<int, HeiDaggerNetRig> heiDaggerNetRigs = new Dictionary<int, HeiDaggerNetRig>(4);
        readonly List<int> heiDaggerNetStaleKeys = new List<int>(4);
        PlayerInput cachedDaggerNetInput;
        int heiDaggerNetPruneFrame = -1;

        void ClearHeiDaggerNetRigs()
        {
            foreach (var kv in heiDaggerNetRigs)
                DestroyHeiDaggerNetRigInstance(kv.Value);
            heiDaggerNetRigs.Clear();
            heiDaggerNetStaleKeys.Clear();
            heiDaggerNetPruneFrame = -1;
            ClearHeiDaggerHoverRigs();
        }

        void DestroyHeiDaggerNetRig(int unitId)
        {
            DestroyHeiDaggerHoverRig(unitId);
            if (heiDaggerNetRigs.TryGetValue(unitId, out var rig))
            {
                DestroyHeiDaggerNetRigInstance(rig);
                heiDaggerNetRigs.Remove(unitId);
            }
        }

        static void DestroyHeiDaggerNetRigInstance(HeiDaggerNetRig rig)
        {
            if (rig == null) return;
            if (rig.Root != null) Destroy(rig.Root);
            DestroyRuntimeObj(ref rig.WireTubeMesh);
            DestroyRuntimeObj(ref rig.LinkPerimeterMesh);
        }

        static void HideHeiDaggerNodeVisuals(HeiDaggerNetRig rig, int i)
        {
            if (rig.NodeTransforms[i] != null && rig.NodeTransforms[i].gameObject.activeSelf)
                rig.NodeTransforms[i].gameObject.SetActive(false);
            if (rig.NodeSparks[i]?.Renderer != null) rig.NodeSparks[i].Renderer.enabled = false;
            if (rig.NodeCoronas[i]?.Renderer != null) rig.NodeCoronas[i].Renderer.enabled = false;
            if (rig.NodeBaseRings[i] != null) rig.NodeBaseRings[i].enabled = false;
        }

        void HideHeiDaggerNetRig(int unitId, HeiDaggerNetRig rig)
        {
            HideHeiDaggerHoverRig(unitId);
            if (rig == null) return;
            if (rig.WireTubeRenderer != null) rig.WireTubeRenderer.enabled = false;
            if (rig.LinkPerimeterRenderer != null) rig.LinkPerimeterRenderer.enabled = false;
            rig.LinkCacheValid = false;
            for (int i = 0; i < HeiDaggerNetMaxNodes; i++)
            {
                HideHeiDaggerNodeVisuals(rig, i);
                if (rig.PreviewLines[i] != null) rig.PreviewLines[i].enabled = false;
                rig.CachedRingSeqs[i] = 0;
                rig.CachedLinkSeqs[i] = 0;
                rig.NodeSeqs[i] = 0;
                rig.NodeAges[i] = 99f;
            }
            if (rig.CursorRing != null) rig.CursorRing.enabled = false;
            for (int i = 0; i < HeiDaggerNetMaxPairs; i++)
            {
                if (rig.WireFilaments[i] != null) rig.WireFilaments[i].enabled = false;
                if (rig.WireArcsPrimary[i]?.Renderer != null) rig.WireArcsPrimary[i].Renderer.enabled = false;
                if (rig.WireArcsSecondary[i]?.Renderer != null) rig.WireArcsSecondary[i].Renderer.enabled = false;
            }
            for (int i = 0; i < HeiDaggerNetMaxFlying; i++)
            {
                if (rig.FlyingRoots[i] != null && rig.FlyingRoots[i].activeSelf)
                    rig.FlyingRoots[i].SetActive(false);
                if (rig.FlyingTrails[i]?.Renderer != null) rig.FlyingTrails[i].Renderer.enabled = false;
                if (rig.FlyingSparks[i]?.Renderer != null) rig.FlyingSparks[i].Renderer.enabled = false;
            }
            if (rig.Root != null && rig.Root.activeSelf) rig.Root.SetActive(false);
        }

        static Mesh CreateHeiDaggerNetCombinedWireMesh(
            string name, out Vector3[] verts, out Vector3[] norms, out HeiDaggerWireSlice[] slices)
        {
            slices = new HeiDaggerWireSlice[HeiDaggerNetMaxPairs];
            int ringVerts = HeiDaggerNetTubeSides + 1;
            int rows = HeiDaggerNetWireSegs + 1;
            int vertsPerWire = rows * ringVerts;
            int totalVerts = HeiDaggerNetMaxPairs * vertsPerWire;
            verts = new Vector3[totalVerts];
            norms = new Vector3[totalVerts];
            var uvs = new Vector2[totalVerts];
            var tris = new int[HeiDaggerNetMaxPairs * HeiDaggerNetWireSegs * HeiDaggerNetTubeSides * 6];

            int ti = 0;
            for (int w = 0; w < HeiDaggerNetMaxPairs; w++)
            {
                int first = w * vertsPerWire;
                slices[w] = new HeiDaggerWireSlice { FirstVert = first, Rows = rows };
                for (int r = 0; r < rows; r++)
                {
                    float v = (float)r / HeiDaggerNetWireSegs * 20f;
                    int rowBase = first + r * ringVerts;
                    for (int s = 0; s < ringVerts; s++)
                    {
                        uvs[rowBase + s] = new Vector2((float)s / HeiDaggerNetTubeSides, v);
                        norms[rowBase + s] = Vector3.up;
                    }
                }
                for (int r = 0; r < HeiDaggerNetWireSegs; r++)
                {
                    int r0 = first + r * ringVerts;
                    int r1 = first + (r + 1) * ringVerts;
                    for (int s = 0; s < HeiDaggerNetTubeSides; s++)
                    {
                        int a = r0 + s, b = r0 + s + 1, c = r1 + s, d = r1 + s + 1;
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

        HeiDaggerNetRig CreateHeiDaggerNetRig(int unitId, HeiLoadoutView hv)
        {
            EnsureHeiComboElectricAssets();
            EnsureSharedGroundDecalAssets();

            var root = new GameObject($"HeiDaggerNetwork_{unitId}");
            root.transform.SetParent(transform, false);

            var wireMesh = CreateHeiDaggerNetCombinedWireMesh($"HeiDaggerNetWires_{unitId}", out var verts, out var norms, out var slices);
            var wireGo = CreateHeiTubeChild(root.transform, "BraidedSteelWires", wireMesh, GetHeiSteelCableMaterial());
            var wireMr = wireGo.GetComponent<MeshRenderer>();
            if (wireMr != null) wireMr.enabled = false;

            var linkMesh = new Mesh { name = $"HeiDaggerLinkPerimeter_{unitId}", hideFlags = HideFlags.DontSave };
            linkMesh.MarkDynamic();
            var linkGo = CreateHeiTubeChild(root.transform, "LinkRangePerimeter", linkMesh, GetHeiLineMaterial(false));
            var linkMr = linkGo.GetComponent<MeshRenderer>();
            if (linkMr != null) linkMr.enabled = false;

            bool hasBaked = hv?.BakedDaggerMesh != null;
            Mesh bladeMesh = hasBaked ? hv.BakedDaggerMesh : GetHeiQSnareDartMesh();
            Material bladeMat = ResolveHeiDaggerNetBladeMaterial(hv, hasBaked);

            var rig = new HeiDaggerNetRig
            {
                Root = root,
                UsingBakedMesh = hasBaked,
                WireTubeMesh = wireMesh,
                WireTubeRenderer = wireMr,
                WireVerts = verts,
                WireNormals = norms,
                WireSlices = slices,
                LinkPerimeterMesh = linkMesh,
                LinkPerimeterRenderer = linkMr,
            };

            for (int i = 0; i < HeiDaggerNetMaxNodes; i++)
            {
                rig.NodeAges[i] = 99f;
                var dGo = CreateHeiDaggerBladeGo(root.transform, $"PlantedDagger_{i}", bladeMesh, bladeMat, hasBaked ? 1.32f : 1.55f, out var mf, out var mr);
                dGo.SetActive(false);
                rig.NodeTransforms[i] = dGo.transform;
                rig.NodeFilters[i] = mf;
                rig.NodeRenderers[i] = mr;
                rig.NodeSparks[i] = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, $"NodeSpark_{i}", heiElectricBoltMat) : null;
                rig.NodeCoronas[i] = heiElectricCoronaMat != null ? CreateElectricQuadSlot(root.transform, $"NodeCorona_{i}", heiElectricCoronaMat) : null;
                var preview = CreateHeiArcLine(root.transform, $"PreviewWire_{i}", HeiDaggerNetPreviewPoints, 0.032f, 0.032f, additive: true);
                preview.enabled = false;
                rig.PreviewLines[i] = preview;
                var baseRing = CreateHeiArcLine(root.transform, $"NodeBaseRing_{i}", HeiDaggerNetNodeRingSegs, 0.032f, 0.032f, additive: false);
                baseRing.loop = true;
                baseRing.enabled = false;
                rig.NodeBaseRings[i] = baseRing;
            }
            rig.CursorRing = CreateHeiArcLine(root.transform, "CursorNodeRing", HeiDaggerNetCursorRingSegs, 0.062f, 0.062f, additive: false);
            rig.CursorRing.loop = true;
            rig.CursorRing.enabled = false;

            for (int p = 0; p < HeiDaggerNetMaxPairs; p++)
            {
                var fil = CreateHeiArcLine(root.transform, $"WireFilament_{p}", HeiDaggerNetWireSegs + 1, 0.011f, 0.011f, additive: true);
                fil.enabled = false;
                rig.WireFilaments[p] = fil;
                rig.WireArcsPrimary[p] = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, $"WireArcA_{p}", heiElectricBoltMat) : null;
                rig.WireArcsSecondary[p] = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, $"WireArcB_{p}", heiElectricBoltMat) : null;
            }

            for (int f = 0; f < HeiDaggerNetMaxFlying; f++)
            {
                var fRoot = new GameObject($"FlyingNetDagger_{f}");
                fRoot.transform.SetParent(root.transform, false);
                var bladeGo = CreateHeiDaggerBladeGo(fRoot.transform, "Blade", bladeMesh, bladeMat, hasBaked ? 1.32f : 1.45f, out var mf, out var mr);
                fRoot.SetActive(false);
                rig.FlyingRoots[f] = fRoot;
                rig.FlyingMeshes[f] = bladeGo.transform;
                rig.FlyingFilters[f] = mf;
                rig.FlyingRenderers[f] = mr;
                rig.FlyingTrails[f] = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, $"FlyingTrail_{f}", heiElectricBoltMat) : null;
                rig.FlyingSparks[f] = heiElectricSparkMat != null ? CreateElectricQuadSlot(root.transform, $"FlyingSpark_{f}", heiElectricSparkMat) : null;
            }

            root.SetActive(false);
            return rig;
        }

        static GameObject CreateHeiDaggerBladeGo(Transform parent, string name, Mesh mesh, Material mat, float scale, out MeshFilter mf, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        static Material ResolveHeiDaggerNetBladeMaterial(HeiLoadoutView hv, bool hasBaked)
        {
            if (hasBaked && hv != null)
            {
                if (hv.DaggerGlowMat != null) return hv.DaggerGlowMat;
                return GetHeiHookSteelMaterial(hv.DaggerRenderer != null ? hv.DaggerRenderer.sharedMaterial : null);
            }
            return GetHeiQDartSteelMaterial();
        }

        static void UpgradeHeiDaggerNetBladeMeshIfReady(HeiDaggerNetRig rig, HeiLoadoutView hv)
        {
            if (rig.UsingBakedMesh || hv?.BakedDaggerMesh == null) return;
            rig.UsingBakedMesh = true;
            var mat = ResolveHeiDaggerNetBladeMaterial(hv, hasBaked: true);
            for (int i = 0; i < HeiDaggerNetMaxNodes; i++)
            {
                if (rig.NodeFilters[i] != null) rig.NodeFilters[i].sharedMesh = hv.BakedDaggerMesh;
                if (rig.NodeRenderers[i] != null) rig.NodeRenderers[i].sharedMaterial = mat;
                if (rig.NodeTransforms[i] != null) rig.NodeTransforms[i].localScale = Vector3.one * 1.32f;
            }
            for (int f = 0; f < HeiDaggerNetMaxFlying; f++)
            {
                if (rig.FlyingFilters[f] != null) rig.FlyingFilters[f].sharedMesh = hv.BakedDaggerMesh;
                if (rig.FlyingRenderers[f] != null) rig.FlyingRenderers[f].sharedMaterial = mat;
                if (rig.FlyingMeshes[f] != null) rig.FlyingMeshes[f].localScale = Vector3.one * 1.32f;
            }
        }

        void PruneStaleHeiDaggerNetRigs(Simulation drawnWorld)
        {
            if (heiDaggerNetRigs.Count == 0 || heiDaggerNetPruneFrame == Time.frameCount) return;
            heiDaggerNetPruneFrame = Time.frameCount;

            heiDaggerNetStaleKeys.Clear();
            foreach (var kv in heiDaggerNetRigs)
            {
                var u = drawnWorld?.GetUnit(kv.Key);
                if (u == null || u.Loadout != Loadouts.Hei || kv.Value == null || kv.Value.Root == null)
                    heiDaggerNetStaleKeys.Add(kv.Key);
            }
            for (int i = 0; i < heiDaggerNetStaleKeys.Count; i++)
                DestroyHeiDaggerNetRig(heiDaggerNetStaleKeys[i]);
        }

        static System.Numerics.Vector2 ClampHeiDaggerPreviewSim(Unit unit, System.Numerics.Vector2 cursorSim, float maxRange)
        {
            var delta = cursorSim - unit.Position;
            float distSq = delta.LengthSquared();
            if (distSq < 32f * 32f) return unit.Position + Simulation.SafeForward(unit) * 90f;
            float dist = Mathf.Sqrt(distSq);
            return dist > maxRange ? unit.Position + delta * (maxRange / dist) : cursorSim;
        }

        static void PlayHeiDaggerThrowAnim(Entry e, Unit unit, float minExistingRemaining, float duration, bool forceRestart)
        {
            if (e?.Animation == null || !unit.IsAlive || unit.Casting != null || unit.Dash != null) return;
            bool alreadyAttack = (e.Clip == "attack_1" || e.Clip == "attack_2") && e.ActionRemaining > minExistingRemaining;
            if (!forceRestart && alreadyAttack) return;
            e.AttackAnimToggle = !e.AttackAnimToggle;
            string clip = ResolveClip(e.Animation, e.AttackAnimToggle ? "attack_1" : "attack_2") ?? ResolveClip(e.Animation, "attack_1");
            if (clip == null) return;
            e.ActionBaseRate = 1.55f;
            e.ActionRemaining = duration;
            e.PlayOutRate = -1f;
            PlayFromStart(e, clip, 1.55f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.03f);
        }

        void SyncHeiDaggerNetwork(Entry e, HeiLoadoutView hv, Simulation drawnWorld, Unit unit, bool ownHeroUnit, Unit viewer)
        {
            if (drawnWorld == null || unit == null) return;
            PruneStaleHeiDaggerNetRigs(drawnWorld);

            var net = HeiDaggerNetwork.Of(unit);
            int nodeCount = net != null ? Mathf.Min(net.Daggers.Count, HeiDaggerNetMaxNodes) : 0;
            int netAbilityIdx = net != null ? IndexOfAbility(unit, net) : -1;

            bool hasFlying = false;
            if (netAbilityIdx >= 0)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                    if (projs[i].SourceId == unit.Id && projs[i].AbilityIndex == netAbilityIdx) { hasFlying = true; break; }
            }

            bool showOwnGuides = ownHeroUnit && unit.IsAlive && net != null && net.Charges > 0;
            bool attackAiming = false;
            bool hasCursor = false;
            System.Numerics.Vector2 previewSim = default;
            if (showOwnGuides)
            {
                var input = playerInput != null ? playerInput : (cachedDaggerNetInput ??= FindFirstObjectByType<PlayerInput>());
                attackAiming = input != null && input.IsAttackArmed && !input.ControllingMaster;
                hasCursor = input != null && input.HasGroundCursor;
                if (hasCursor) previewSim = ClampHeiDaggerPreviewSim(unit, input.GroundCursor, net.GroundAttackRange(unit));
            }

            // Guarantee crisp throw animation for standing & moving ground A-click swings (stored on RunThrowRig so even the first throw never restarts per frame).
            bool inGroundSwing = net != null && net.PendingGroundThrow
                && net.ThrowSwingRemaining > 1e-4f && net.ThrowSwingRemaining <= net.AttackPoint + 0.025f;
            hv.RunThrowRig ??= new HeiRunThrowRig();
            var rt = hv.RunThrowRig;
            bool wasSwing = rt.WasPendingGroundSwing;
            if (inGroundSwing && e != null && !e.HiddenByFog && !e.MeshHidden)
            {
                bool moving = unit.MoveTarget.HasValue || rt.LastUnitSpeed > RunThreshold;
                if (!wasSwing)
                {
                    TriggerHeiGroundDaggerThrowAnim(drawnWorld, e, hv, unit, fromSwing: true, Mathf.Max(0.36f, net.ThrowSwingRemaining + 0.22f), forceRestart: true);
                }
                else if (moving)
                {
                    if (rt.Elapsed >= HeiRunThrowDuration)
                        TriggerHeiGroundDaggerThrowAnim(drawnWorld, e, hv, unit, fromSwing: true, Mathf.Max(0.36f, net.ThrowSwingRemaining + 0.22f), forceRestart: false);
                    else
                        rt.AimWorldDir = ResolveHeiGroundThrowAimDir(drawnWorld, e, unit);
                }
            }
            else if (!inGroundSwing && wasSwing && rt.StartedFromSwing && !rt.Released && rt.Elapsed < 0.12f)
            {
                // Swing cancelled (e.g. Stop order) before projectile release -> ease smoothly back to locomotion.
                rt.Elapsed = Mathf.Max(rt.Elapsed, 0.25f);
            }
            rt.WasPendingGroundSwing = inGroundSwing;

            bool hadPendingRig = heiDaggerNetRigs.TryGetValue(unit.Id, out var existingRig);
            bool showCursorOnly = showOwnGuides && attackAiming && hasCursor;
            if (nodeCount == 0 && !hasFlying && !showCursorOnly)
            {
                if (hadPendingRig && existingRig != null)
                    HideHeiDaggerNetRig(unit.Id, existingRig);
                return;
            }

            EnsureHeiComboElectricAssets();

            if (!heiDaggerNetRigs.TryGetValue(unit.Id, out var rig) || rig == null || rig.Root == null)
            {
                rig = CreateHeiDaggerNetRig(unit.Id, hv);
                heiDaggerNetRigs[unit.Id] = rig;
            }
            UpgradeHeiDaggerNetBladeMeshIfReady(rig, hv);
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);

            float dt = wasWorldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            rig.Phase += dt;

            bool sameTeam = viewer == null || unit.Team == viewer.Team;
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : WorldScale.ToWorld(unit.Position) + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);

            UpdateHeiDaggerNodeAges(rig, net.Daggers, nodeCount, dt);
            UpdateHeiDaggerNodesAndLinkRings(rig, drawnWorld, net, nodeCount, sameTeam, showOwnGuides, attackAiming, hasCursor, previewSim, camPos, camRot);
            UpdateHeiDaggerHoverVisuals(unit.Id, rig, unit, net.Daggers, nodeCount, e != null && e.HiddenByFog);
            UpdateHeiDaggerWires(rig, drawnWorld, unit, net, nodeCount, sameTeam, camPos);
            UpdateHeiDaggerAimPreview(rig, drawnWorld, net, nodeCount, showOwnGuides && attackAiming && hasCursor, previewSim);
            UpdateHeiDaggerFlyingProjectiles(rig, e, drawnWorld, unit, netAbilityIdx, hasFlying, ownHeroUnit, sameTeam, camPos, camRot);
        }

        static void UpdateHeiDaggerNodeAges(HeiDaggerNetRig rig, IReadOnlyList<HeiDaggerNetwork.PlantedDagger> daggers, int nodeCount, float dt)
        {
            for (int i = 0; i < HeiDaggerNetMaxNodes; i++)
            {
                rig.PrevSeqs[i] = rig.NodeSeqs[i];
                rig.PrevAges[i] = rig.NodeAges[i];
            }
            for (int i = 0; i < nodeCount; i++)
            {
                int seq = daggers[i].Seq;
                float age = 0f;
                bool matched = false;
                for (int p = 0; p < HeiDaggerNetMaxNodes; p++)
                {
                    if (rig.PrevSeqs[p] == seq && seq > 0)
                    {
                        age = rig.PrevAges[p] + dt;
                        matched = true;
                        break;
                    }
                }
                rig.NodeSeqs[i] = seq;
                rig.NodeAges[i] = matched ? age : 0f;
            }
            for (int i = nodeCount; i < HeiDaggerNetMaxNodes; i++)
            {
                rig.NodeSeqs[i] = 0;
                rig.NodeAges[i] = 99f;
            }
        }

        void UpdateHeiDaggerNodesAndLinkRings(
            HeiDaggerNetRig rig, Simulation drawnWorld, HeiDaggerNetwork net, int nodeCount,
            bool sameTeam, bool showOwnGuides, bool attackAiming, bool hasCursor, System.Numerics.Vector2 previewSim,
            Vector3 camPos, Quaternion camRot)
        {
            var daggers = net.Daggers;
            float nodeDecalDiam = SimRadiusToDecalDiameter(net.NodeRadius);
            float nodeRadMeters = net.NodeRadius * WorldScale.MetersPerUnit;

            for (int i = 0; i < HeiDaggerNetMaxNodes; i++)
            {
                if (i >= nodeCount)
                {
                    rig.NodeVisible[i] = false;
                    rig.NodeFades[i] = 0f;
                    rig.CachedRingSeqs[i] = 0;
                    HideHeiDaggerNodeVisuals(rig, i);
                    continue;
                }

                var d = daggers[i];
                bool vis = sameTeam || IsPointVisible(d.Position);
                rig.NodeVisible[i] = vis;

                Vector3 groundW = WorldScale.ToWorld(d.Position);
                float fadeOut = d.Remaining < 0.30f ? Mathf.Clamp01(d.Remaining / 0.30f) : 1f;
                rig.NodeFades[i] = fadeOut;
                ApplyHeiDaggerNodePose(rig, i, in d, groundW, fadeOut, vis, out Vector3 hiltW, out Vector3 sparkBot);

                if (!vis)
                {
                    HideHeiDaggerNodeVisuals(rig, i);
                    continue;
                }

                // Rich electric-blue ground glow + crisp cyan shock-zone ring at grounded dagger node (110 u).
                // Airborne/hovering daggers use the dedicated GroundReticle + CountdownArc in UnitViews.HeiDaggerHover.cs.
                bool airborne = IsDaggerAirborneVisual(in d);
                float pulse = 0.88f + 0.12f * Mathf.Sin(rig.Phase * 10f + d.Seq * 1.9f);
                float plantSurge = rig.NodeAges[i] < 0.24f ? (1f - rig.NodeAges[i] / 0.24f) : 0f;
                if (!airborne)
                {
                    EnqueueHeiDaggerDecal(groundW, nodeDecalDiam * 0.96f, 2.40f, 0f, heiComboGroundGlowTex,
                        new Color(0.16f, 0.78f, 1.35f, (0.30f + 0.24f * plantSurge) * pulse * fadeOut), additive: true);
                }

                if (rig.CachedRingSeqs[i] != d.Seq)
                {
                    rig.CachedRingSeqs[i] = d.Seq;
                    FillTerrainRing(rig.NodeBaseRings[i], groundW, nodeRadMeters, HeiDaggerNetNodeRingSegs);
                }

                if (rig.NodeBaseRings[i] != null)
                {
                    rig.NodeBaseRings[i].enabled = !airborne;
                    if (!airborne)
                    {
                        float wNode = 0.032f + 0.014f * plantSurge;
                        rig.NodeBaseRings[i].startWidth = rig.NodeBaseRings[i].endWidth = wNode;
                        var nc = ScaleAlpha(HeiDaggerNetNodeRingCol, (0.92f + 0.38f * plantSurge) * fadeOut);
                        rig.NodeBaseRings[i].startColor = rig.NodeBaseRings[i].endColor = nc;
                    }
                }

                // Vertical electric spark & hilt corona.
                UpdateHeiDaggerNodeSpark(rig.NodeSparks[i], sparkBot, hiltW + Vector3.up * 0.22f,
                    rig.Phase, i, d.Seq, plantSurge, fadeOut, camPos);
                UpdateHeiDaggerNodeCorona(rig.NodeCoronas[i], hiltW + Vector3.up * 0.08f,
                    rig.Phase, i, d.Seq, plantSurge, fadeOut, camPos, camRot);
            }

            UpdateHeiDaggerLinkPerimeter(rig, drawnWorld, net, nodeCount, showOwnGuides, attackAiming, hasCursor, previewSim);
        }

        static void UpdateHeiDaggerLinkPerimeter(
            HeiDaggerNetRig rig, Simulation drawnWorld, HeiDaggerNetwork net, int nodeCount,
            bool showOwnGuides, bool attackAiming, bool hasCursor, System.Numerics.Vector2 previewSim)
        {
            if (rig.LinkPerimeterMesh == null || rig.LinkPerimeterRenderer == null) return;
            if (!showOwnGuides || nodeCount <= 0)
            {
                rig.LinkPerimeterRenderer.enabled = false;
                rig.LinkCacheValid = false;
                return;
            }

            var daggers = net.Daggers;
            int visMask = 0, connectMask = 0;
            bool anyFading = false;
            bool seqChanged = !rig.LinkCacheValid || rig.CachedLinkNodeCount != nodeCount;
            for (int i = 0; i < nodeCount; i++)
            {
                int bit = 1 << i;
                if (rig.NodeVisible[i]) visMask |= bit;
                if (rig.NodeFades[i] < 0.999f) anyFading = true;
                if (rig.CachedLinkSeqs[i] != daggers[i].Seq) seqChanged = true;
                if (attackAiming && hasCursor && rig.NodeVisible[i] && net.CanLinkDaggers(drawnWorld, daggers[i].Position, previewSim))
                    connectMask |= bit;
            }
            if (visMask == 0)
            {
                rig.LinkPerimeterRenderer.enabled = false;
                rig.LinkCacheValid = false;
                return;
            }
            if (!seqChanged && !anyFading && rig.CachedLinkVisMask == visMask
                && rig.CachedLinkConnectMask == connectMask && rig.CachedLinkAiming == attackAiming
                && rig.CachedLinkHasCursor == hasCursor)
            {
                if (!rig.LinkPerimeterRenderer.enabled && rig.LinkTris.Count > 0) rig.LinkPerimeterRenderer.enabled = true;
                return;
            }

            rig.LinkCacheValid = true;
            rig.CachedLinkNodeCount = nodeCount;
            rig.CachedLinkVisMask = visMask;
            rig.CachedLinkConnectMask = connectMask;
            rig.CachedLinkAiming = attackAiming;
            rig.CachedLinkHasCursor = hasCursor;
            for (int i = 0; i < HeiDaggerNetMaxNodes; i++) rig.CachedLinkSeqs[i] = i < nodeCount ? daggers[i].Seq : 0;

            var nav = drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded ? drawnWorld.Nav : null;
            float linkRange = net.MaxLinkRange;
            float linkCut = Mathf.Max(0f, linkRange - HeiDaggerNetLinkOverlapMargin);
            float linkCutSq = linkCut * linkCut;
            float nodeCut = net.NodeRadius + HeiDaggerNetLinkNodeClearance;
            float nodeCutSq = nodeCut * nodeCut;
            float linkRadM = linkRange * WorldScale.MetersPerUnit;
            float stepRad = Mathf.PI * 2f / HeiDaggerNetLinkDashes;
            float halfDashRad = stepRad * HeiDaggerNetLinkDashFrac * 0.5f;

            var dashes = rig.LinkDashScratch;
            int dashCount = 0;
            for (int i = 0; i < nodeCount; i++)
            {
                if (!rig.NodeVisible[i] || rig.NodeFades[i] <= 0.005f) continue;

                Color baseCol;
                float widthM;
                if (!attackAiming) { baseCol = HeiDaggerNetIdleRingCol; widthM = 0.095f; }
                else if (hasCursor)
                {
                    bool connects = (connectMask & (1 << i)) != 0;
                    baseCol = connects ? HeiDaggerNetInRangeRingCol : HeiDaggerNetOutRangeRingCol;
                    widthM = connects ? 0.115f : 0.068f;
                }
                else { baseCol = HeiDaggerNetAimRingCol; widthM = 0.105f; }

                Color dashCol = ScaleAlpha(baseCol, rig.NodeFades[i]);
                var centerSim = daggers[i].Position;
                byte zoneI = nav != null ? nav.ZoneId(centerSim.X, centerSim.Y) : (byte)0;
                Vector3 centerW = rig.NodeGroundWorld[i];

                for (int d = 0; d < HeiDaggerNetLinkDashes && dashCount < dashes.Length; d++)
                {
                    float aMid = (d + 0.5f) * stepRad, a0 = aMid - halfDashRad, a1 = aMid + halfDashRad;
                    float cMid = Mathf.Cos(aMid), sMid = Mathf.Sin(aMid);
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                    var pMid = new System.Numerics.Vector2(centerSim.X + cMid * linkRange, centerSim.Y + sMid * linkRange);
                    var p0 = new System.Numerics.Vector2(centerSim.X + c0 * linkRange, centerSim.Y + s0 * linkRange);
                    var p1 = new System.Numerics.Vector2(centerSim.X + c1 * linkRange, centerSim.Y + s1 * linkRange);

                    bool skip = false;
                    for (int k = 0; k < nodeCount; k++)
                    {
                        if (!rig.NodeVisible[k]) continue;
                        var dk = daggers[k].Position;
                        if (System.Numerics.Vector2.DistanceSquared(pMid, dk) < nodeCutSq
                            || System.Numerics.Vector2.DistanceSquared(p0, dk) < nodeCutSq
                            || System.Numerics.Vector2.DistanceSquared(p1, dk) < nodeCutSq
                            || (k != i && (nav == null || nav.ZoneId(dk.X, dk.Y) == zoneI)
                                && System.Numerics.Vector2.DistanceSquared(pMid, dk) < linkCutSq))
                        {
                            skip = true;
                            break;
                        }
                    }
                    if (skip) continue;

                    dashes[dashCount++] = new HeiLinkDash
                    {
                        CenterX = centerW.x, CenterZ = centerW.z, C0 = c0, S0 = s0, C1 = c1, S1 = s1,
                        Y0 = WorldScale.GroundY(centerW.x + c0 * linkRadM, centerW.z + s0 * linkRadM),
                        Y1 = WorldScale.GroundY(centerW.x + c1 * linkRadM, centerW.z + s1 * linkRadM),
                        WidthM = widthM, Col = dashCol,
                    };
                }
            }

            var verts = rig.LinkVerts; var cols = rig.LinkColors; var uvs = rig.LinkUvs; var tris = rig.LinkTris;
            verts.Clear(); cols.Clear(); uvs.Clear(); tris.Clear();

            for (int pass = 0; pass < 2; pass++)
            {
                bool outline = pass == 0;
                float yOff = outline ? (HeiDaggerNetLinkRibbonY - 0.004f) : HeiDaggerNetLinkRibbonY;
                for (int idx = 0; idx < dashCount; idx++)
                {
                    ref readonly var dash = ref dashes[idx];
                    float halfW = (outline ? dash.WidthM + HeiDaggerNetLinkOutlineExtra : dash.WidthM) * 0.5f;
                    float rIn = Mathf.Max(0.05f, linkRadM - halfW), rOut = linkRadM + halfW;
                    Color c = outline ? new Color(0.03f, 0.05f, 0.09f, dash.Col.a * 0.62f) : dash.Col;
                    float py0 = dash.Y0 + yOff, py1 = dash.Y1 + yOff;
                    int vb = verts.Count;
                    verts.Add(new Vector3(dash.CenterX + dash.C0 * rIn, py0, dash.CenterZ + dash.S0 * rIn));
                    verts.Add(new Vector3(dash.CenterX + dash.C0 * rOut, py0, dash.CenterZ + dash.S0 * rOut));
                    verts.Add(new Vector3(dash.CenterX + dash.C1 * rIn, py1, dash.CenterZ + dash.S1 * rIn));
                    verts.Add(new Vector3(dash.CenterX + dash.C1 * rOut, py1, dash.CenterZ + dash.S1 * rOut));
                    cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);
                    uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(0.5f, 0.5f));
                    uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(0.5f, 0.5f));
                    tris.Add(vb); tris.Add(vb + 2); tris.Add(vb + 1);
                    tris.Add(vb + 1); tris.Add(vb + 2); tris.Add(vb + 3);
                }
            }

            var mesh = rig.LinkPerimeterMesh;
            mesh.Clear();
            if (verts.Count > 0) { mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0, calculateBounds: true); }
            rig.LinkPerimeterRenderer.enabled = verts.Count > 0;
        }

        static void UpdateHeiDaggerNodeSpark(
            ElectricQuadSlot slot, Vector3 bot, Vector3 top, float phase, int idx, int seq, float plantSurge, float fadeOut, Vector3 camPos)
        {
            if (slot == null) return;
            if (plantSurge > 0.02f)
            {
                int tick = Mathf.FloorToInt(phase * 26f) + seq * 5;
                PlaceElectricRibbon(slot, bot, top, (0.26f + 0.14f * plantSurge) * fadeOut, camPos, pullTowardCam: 0.10f, lengthPad: 1.15f);
                ApplyElectricBlock(slot, 2f, 4f, (tick * 3) & 7, (tick & 1) != 0, (1.15f + 0.90f * plantSurge) * fadeOut, HeiElecBoltOuter, HeiElecBoltCore);
            }
            else if (EvalElectricBurst(phase, 0.72f, idx * 0.19f + (seq & 7) * 0.07f, 0.62f, 8, seq * 17 + 5,
                out float burstInt, out int frame, out _, out bool flipX))
            {
                PlaceElectricRibbon(slot, bot, top, 0.25f * fadeOut, camPos, pullTowardCam: 0.10f, lengthPad: 1.15f);
                ApplyElectricBlock(slot, 2f, 4f, frame, flipX, (0.45f + 0.80f * burstInt) * fadeOut, HeiElecArcOuter, HeiElecArcCore);
            }
            else
            {
                slot.Renderer.enabled = false;
            }
        }

        static void UpdateHeiDaggerNodeCorona(
            ElectricQuadSlot slot, Vector3 pos, float phase, int idx, int seq, float plantSurge, float fadeOut, Vector3 camPos, Quaternion camRot)
        {
            if (slot == null) return;
            if (plantSurge > 0.05f)
            {
                int step = Mathf.FloorToInt(phase * 22f) + seq * 7;
                PlaceElectricCard(slot, pos, (0.50f + 0.22f * plantSurge) * fadeOut, camPos, camRot, (step * 83) % 360, pullTowardCam: 0.12f);
                ApplyElectricBlock(slot, 4f, 4f, (step * 3) & 15, (step & 1) != 0, 1.35f * plantSurge * fadeOut, HeiElecCoronaOuter, HeiElecCoronaCore);
            }
            else if (EvalElectricBurst(phase, 0.95f, idx * 0.27f, 0.42f, 16, seq * 23 + 11,
                out float burstInt, out int frame, out int cyc, out bool flipX))
            {
                PlaceElectricCard(slot, pos, 0.48f * fadeOut, camPos, camRot, ((cyc * 67 + seq * 29) & 255) * 1.4f, pullTowardCam: 0.12f);
                ApplyElectricBlock(slot, 4f, 4f, frame, flipX, (0.35f + 0.72f * burstInt) * fadeOut, HeiElecCoronaOuter, HeiElecCoronaCore);
            }
            else
            {
                slot.Renderer.enabled = false;
            }
        }

        void UpdateHeiDaggerWires(
            HeiDaggerNetRig rig, Simulation drawnWorld, Unit unit, HeiDaggerNetwork net, int nodeCount, bool sameTeam, Vector3 camPos)
        {
            var daggers = net.Daggers;
            Vector3 boundsMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 boundsMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            Vector3 collapsePt = nodeCount > 0 ? rig.NodeHiltWorld[0] : WorldScale.ToWorld(unit.Position);
            int pairIdx = 0;
            int activeWires = 0;

            for (int i = 0; i < nodeCount; i++)
            {
                for (int j = i + 1; j < nodeCount && pairIdx < HeiDaggerNetMaxPairs; j++, pairIdx++)
                {
                    var dA = daggers[i];
                    var dB = daggers[j];
                    bool wireVis = net.CanLinkDaggers(drawnWorld, dA.Position, dB.Position)
                        && (sameTeam || rig.NodeVisible[i] || rig.NodeVisible[j] || IsPointVisible((dA.Position + dB.Position) * 0.5f));

                    if (!wireVis)
                    {
                        DisableHeiDaggerWirePair(rig, pairIdx, collapsePt);
                        continue;
                    }

                    activeWires++;
                    Vector3 pA = rig.NodeHiltWorld[i];
                    Vector3 pB = rig.NodeHiltWorld[j];
                    float fade = Mathf.Min(rig.NodeFades[i], rig.NodeFades[j]);
                    float linkAge = Mathf.Min(rig.NodeAges[i], rig.NodeAges[j]);

                    float shootFrac = Mathf.Clamp01(linkAge / 0.055f);
                    shootFrac = 1f - (1f - shootFrac) * (1f - shootFrac);
                    bool iNewer = rig.NodeAges[i] < rig.NodeAges[j];
                    Vector3 drawA = iNewer ? pA : pB;
                    Vector3 drawB = iNewer ? Vector3.Lerp(pA, pB, shootFrac) : Vector3.Lerp(pB, pA, shootFrac);

                    float twang = linkAge < 0.24f ? 0.042f * Mathf.Exp(-14f * linkAge) * Mathf.Sin(112f * linkAge) : 0f;
                    float segLen = Vector3.Distance(drawA, drawB);
                    float sag = 0.05f * Mathf.Clamp01(segLen / 2.2f);
                    float surge = linkAge < 0.26f ? (1f - linkAge / 0.26f) : 0f;
                    float tubeRad = (0.0145f + 0.003f * surge) * fade;

                    BuildHeiDaggerWireSlice(rig, pairIdx, drawA, drawB, sag, twang, tubeRad, ref boundsMin, ref boundsMax);

                    var fil = rig.WireFilaments[pairIdx];
                    if (fil != null)
                    {
                        fil.enabled = true;
                        fil.startWidth = fil.endWidth = 0.011f * fade;
                        var filCol = new Color(0.62f, 0.96f, 1.00f, (0.58f + 0.34f * surge) * fade);
                        fil.startColor = fil.endColor = filCol;
                        var spine = rig.SpineScratch;
                        for (int s = 0; s < spine.Length; s++) fil.SetPosition(s, spine[s]);
                    }

                    UpdateHeiDaggerWireArcs(rig, pairIdx, segLen, surge, fade, dA.Seq * 31 + dB.Seq * 17, camPos);
                }
            }

            for (; pairIdx < HeiDaggerNetMaxPairs; pairIdx++)
                DisableHeiDaggerWirePair(rig, pairIdx, collapsePt);

            if (rig.WireTubeRenderer != null)
            {
                if (activeWires > 0)
                {
                    rig.WireTubeMesh.vertices = rig.WireVerts;
                    rig.WireTubeMesh.normals = rig.WireNormals;
                    if (float.IsFinite(boundsMin.x))
                        rig.WireTubeMesh.bounds = new Bounds((boundsMin + boundsMax) * 0.5f, (boundsMax - boundsMin) + Vector3.one * 0.4f);
                    rig.WireTubeRenderer.enabled = true;
                }
                else
                {
                    rig.WireTubeRenderer.enabled = false;
                }
            }
        }

        static void DisableHeiDaggerWirePair(HeiDaggerNetRig rig, int pairIdx, Vector3 collapsePt)
        {
            CollapseHeiDaggerWireSlice(rig, pairIdx, collapsePt);
            if (rig.WireFilaments[pairIdx] != null) rig.WireFilaments[pairIdx].enabled = false;
            if (rig.WireArcsPrimary[pairIdx]?.Renderer != null) rig.WireArcsPrimary[pairIdx].Renderer.enabled = false;
            if (rig.WireArcsSecondary[pairIdx]?.Renderer != null) rig.WireArcsSecondary[pairIdx].Renderer.enabled = false;
        }

        void UpdateHeiDaggerAimPreview(
            HeiDaggerNetRig rig, Simulation drawnWorld, HeiDaggerNetwork net, int nodeCount, bool showPreview, System.Numerics.Vector2 previewSim)
        {
            int connectCount = 0;
            Vector3 previewGround = showPreview ? WorldScale.ToWorld(previewSim) : Vector3.zero;
            Vector3 previewHilt = previewGround + Vector3.up * HeiDaggerNetHiltHeight;
            var daggers = net.Daggers;

            for (int i = 0; i < HeiDaggerNetMaxNodes; i++)
            {
                var pl = rig.PreviewLines[i];
                if (pl == null) continue;
                if (showPreview && i < nodeCount && net.CanLinkDaggers(drawnWorld, daggers[i].Position, previewSim))
                {
                    connectCount++;
                    pl.enabled = true;
                    float shimmer = 0.84f + 0.16f * Mathf.Sin(rig.Phase * 16f + i * 1.4f);
                    pl.startColor = ScaleAlpha(HeiDaggerNetPreviewLineStart, shimmer);
                    pl.endColor = ScaleAlpha(HeiDaggerNetPreviewLineEnd, shimmer);
                    Vector3 targetHilt = rig.NodeHiltWorld[i];
                    for (int p = 0; p < HeiDaggerNetPreviewPoints; p++)
                    {
                        float u = (float)p / (HeiDaggerNetPreviewPoints - 1);
                        Vector3 pt = Vector3.Lerp(previewHilt, targetHilt, u);
                        pt.y -= 0.04f * Mathf.Sin(u * Mathf.PI);
                        pl.SetPosition(p, pt);
                    }
                }
                else
                {
                    pl.enabled = false;
                }
            }

            if (rig.CursorRing != null)
            {
                if (showPreview)
                {
                    bool valid = nodeCount == 0 || connectCount > 0;
                    rig.CursorRing.enabled = true;
                    rig.CursorRing.startWidth = rig.CursorRing.endWidth = 0.062f;
                    FillTerrainRing(rig.CursorRing, previewGround, net.NodeRadius * WorldScale.MetersPerUnit, HeiDaggerNetCursorRingSegs);
                    var col = valid ? HeiDaggerNetCursorValidCol : HeiDaggerNetCursorInvalidCol;
                    rig.CursorRing.startColor = rig.CursorRing.endColor = col;
                    EnqueueHeiDaggerDecal(previewGround, SimRadiusToDecalDiameter(net.NodeRadius) * 0.90f, 2.20f, 0f, heiComboGroundGlowTex,
                        valid ? new Color(0.20f, 0.96f, 0.58f, 0.22f) : new Color(1.00f, 0.32f, 0.22f, 0.20f), additive: true);
                }
                else
                {
                    rig.CursorRing.enabled = false;
                }
            }
        }

        void UpdateHeiDaggerFlyingProjectiles(
            HeiDaggerNetRig rig, Entry ownerEntry, Simulation drawnWorld, Unit unit, int netAbilityIdx, bool hasFlying,
            bool ownHeroUnit, bool sameTeam, Vector3 camPos, Quaternion camRot)
        {
            int activeFlying = 0;
            if (hasFlying && netAbilityIdx >= 0)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count && activeFlying < HeiDaggerNetMaxFlying; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.AbilityIndex != netAbilityIdx) continue;
                    var simPos = SampleTrackedProjectileSimPos(p, drawnWorld, frameInterpT, ownHeroUnit, out _, out _);
                    if (!sameTeam && !IsPointVisible(simPos)) continue;

                    int slot = activeFlying++;
                    var fRoot = rig.FlyingRoots[slot];
                    if (!fRoot.activeSelf) fRoot.SetActive(true);

                    Vector3 groundPos = WorldScale.ToWorld(simPos);
                    Vector3 fwd = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                    if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                    else fwd.Normalize();
                    Vector3 worldPos = groundPos + Vector3.up * 0.96f;
                    Vector3 aimDir = fwd;
                    if (p.Variant == HeiDaggerNetwork.VariantAirVolley)
                    {
                        float frac = Mathf.Clamp01(p.Traveled / Mathf.Max(80f, p.Distance));
                        float ownerY = ownerEntry?.Transform != null && ownerEntry.Transform.position.y > groundPos.y + 0.5f
                            ? ownerEntry.Transform.position.y + 0.85f : groundPos.y + 3.2f;
                        float startY = Mathf.Max(ownerY, groundPos.y + 2.4f);
                        worldPos = new Vector3(groundPos.x, Mathf.Lerp(startY, groundPos.y + 0.25f, frac), groundPos.z);
                        Vector3 startW = WorldScale.ToWorld(p.From);
                        startW.y = startY;
                        Vector3 endW = WorldScale.ToWorld(p.From + p.Direction * p.Distance) + Vector3.up * 0.25f;
                        if ((endW - startW).sqrMagnitude > 1e-4f) aimDir = (endW - startW).normalized;
                    }
                    fRoot.transform.SetPositionAndRotation(worldPos, Quaternion.LookRotation(aimDir, Vector3.up));
                    if (rig.FlyingMeshes[slot] != null)
                        rig.FlyingMeshes[slot].localRotation = Quaternion.Euler(0f, 0f, p.Traveled * 1.65f);

                    int tick = Mathf.FloorToInt(rig.Phase * 32f) + p.Id * 7;
                    if (rig.FlyingTrails[slot] != null)
                    {
                        PlaceElectricRibbon(rig.FlyingTrails[slot], worldPos - aimDir * 1.15f, worldPos + aimDir * 0.08f,
                            0.36f, camPos, pullTowardCam: 0.12f, lengthPad: 1.14f);
                        ApplyElectricBlock(rig.FlyingTrails[slot], 2f, 4f, (tick * 3) & 7, (tick & 1) != 0, 1.55f, HeiElecBoltOuter, HeiElecBoltCore);
                    }
                    if (rig.FlyingSparks[slot] != null)
                    {
                        PlaceElectricCard(rig.FlyingSparks[slot], worldPos + aimDir * 0.12f, 0.42f, camPos, camRot, (tick * 73) % 360, pullTowardCam: 0.14f);
                        ApplyElectricBlock(rig.FlyingSparks[slot], 2f, 2f, tick & 3, false, 1.35f, HeiElecBoltOuter, HeiElecBoltCore);
                    }
                }
            }

            for (int f = activeFlying; f < HeiDaggerNetMaxFlying; f++)
            {
                if (rig.FlyingRoots[f] != null && rig.FlyingRoots[f].activeSelf)
                    rig.FlyingRoots[f].SetActive(false);
                if (rig.FlyingTrails[f]?.Renderer != null) rig.FlyingTrails[f].Renderer.enabled = false;
                if (rig.FlyingSparks[f]?.Renderer != null) rig.FlyingSparks[f].Renderer.enabled = false;
            }
        }

        void EnqueueHeiDaggerDecal(Vector3 center, float diameter, float height, float yawDeg, Texture2D tex, Color tint, bool additive)
        {
            if (tex == null || tint.a <= 0.002f) return;
            groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
            {
                Center = center, Diameter = diameter, Height = height, YawDeg = yawDeg, Texture = tex, Tint = tint, Additive = additive,
            });
        }

        static void FillTerrainRing(LineRenderer lr, Vector3 centerGround, float radiusMeters, int segments)
        {
            if (lr == null || segments < 8) return;
            float step = Mathf.PI * 2f / segments;
            for (int s = 0; s < segments; s++)
            {
                float a = s * step;
                float wx = centerGround.x + Mathf.Cos(a) * radiusMeters;
                float wz = centerGround.z + Mathf.Sin(a) * radiusMeters;
                float wy = WorldScale.GroundY(wx, wz) + 0.065f;
                lr.SetPosition(s, new Vector3(wx, wy, wz));
            }
        }

        static Color ScaleAlpha(Color c, float scale) => new Color(c.r, c.g, c.b, c.a * scale);

        static void CollapseHeiDaggerWireSlice(HeiDaggerNetRig rig, int sliceIdx, Vector3 pt)
        {
            var sl = rig.WireSlices[sliceIdx];
            int count = sl.Rows * (HeiDaggerNetTubeSides + 1);
            for (int k = 0; k < count; k++)
            {
                rig.WireVerts[sl.FirstVert + k] = pt;
                rig.WireNormals[sl.FirstVert + k] = Vector3.up;
            }
        }

        static void BuildHeiDaggerWireSlice(
            HeiDaggerNetRig rig, int sliceIdx, Vector3 from, Vector3 to, float sag, float twangAmp, float radius,
            ref Vector3 boundsMin, ref Vector3 boundsMax)
        {
            var sl = rig.WireSlices[sliceIdx];
            int rows = sl.Rows;
            Vector3 seg = to - from;
            float len = seg.magnitude;
            if (len < 1e-4f || radius <= 1e-5f)
            {
                CollapseHeiDaggerWireSlice(rig, sliceIdx, from);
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
                p.y -= sag * env;
                if (Mathf.Abs(twangAmp) > 1e-4f)
                    p += (perpA * 0.72f + perpB * 0.69f) * (twangAmp * env);
                spine[r] = p;
            }

            int ringVerts = HeiDaggerNetTubeSides + 1;
            var verts = rig.WireVerts;
            var norms = rig.WireNormals;
            for (int r = 0; r < rows; r++)
            {
                Vector3 tan = r == 0 ? spine[1] - spine[0]
                    : r == rows - 1 ? spine[r] - spine[r - 1]
                    : spine[r + 1] - spine[r - 1];
                if (tan.sqrMagnitude < 1e-6f) tan = dir;
                else tan.Normalize();

                Vector3 nA = Vector3.Cross(tan, Vector3.up);
                if (nA.sqrMagnitude < 1e-4f) nA = perpA;
                else nA.Normalize();
                Vector3 nB = Vector3.Cross(tan, nA).normalized;

                Vector3 center = spine[r];
                int baseIdx = sl.FirstVert + r * ringVerts;
                for (int s = 0; s < ringVerts; s++)
                {
                    float ang = (float)s / HeiDaggerNetTubeSides * Mathf.PI * 2f;
                    Vector3 n = nA * Mathf.Cos(ang) + nB * Mathf.Sin(ang);
                    Vector3 v = center + n * radius;
                    verts[baseIdx + s] = v;
                    norms[baseIdx + s] = n;
                    boundsMin = Vector3.Min(boundsMin, v);
                    boundsMax = Vector3.Max(boundsMax, v);
                }
            }
        }

        static void UpdateHeiDaggerWireArcs(
            HeiDaggerNetRig rig, int pairIdx, float segLen, float surge, float fade, int seed, Vector3 camPos)
        {
            var primary = rig.WireArcsPrimary[pairIdx];
            var secondary = rig.WireArcsSecondary[pairIdx];
            if (primary == null) return;
            if (segLen < 0.14f || fade <= 0.01f)
            {
                primary.Renderer.enabled = false;
                if (secondary?.Renderer != null) secondary.Renderer.enabled = false;
                return;
            }

            var spine = rig.SpineScratch;
            int tick = Mathf.FloorToInt(rig.Phase * 28f) + seed;
            if (surge > 0.03f)
            {
                PlaceElectricRibbon(primary, spine[0], spine[spine.Length - 1],
                    Mathf.Lerp(0.36f, 0.56f, surge) * fade, camPos, pullTowardCam: 0.11f, lengthPad: 1.16f);
                ApplyElectricBlock(primary, 2f, 4f, (tick * 3) & 7, (tick & 1) != 0,
                    (1.15f + 1.10f * surge) * fade, HeiElecBoltOuter, HeiElecBoltCore);
                if (secondary?.Renderer != null) secondary.Renderer.enabled = false;
                return;
            }

            float cycleA = Mathf.Repeat(rig.Phase * 1.15f + pairIdx * 0.29f, 1f);
            float headA = Mathf.Clamp01(cycleA * 1.32f);
            float tailA = Mathf.Clamp01(headA - (segLen > 2.4f ? 0.52f : 0.85f));
            if (headA - tailA > 0.06f)
            {
                float env = 0.55f + 0.45f * Mathf.Sin(cycleA * Mathf.PI);
                PlaceElectricRibbon(primary, SampleSpine(spine, tailA), SampleSpine(spine, headA),
                    0.34f * fade, camPos, pullTowardCam: 0.10f, lengthPad: 1.18f);
                ApplyElectricBlock(primary, 2f, 4f, (tick * 3 + pairIdx) & 7, (tick & 1) != 0,
                    1.05f * env * fade, HeiElecArcOuter, HeiElecArcCore);
            }
            else primary.Renderer.enabled = false;

            if (secondary == null) return;
            if (segLen > 2.0f)
            {
                float cycleB = Mathf.Repeat(rig.Phase * 1.15f + pairIdx * 0.29f + 0.50f, 1f);
                float tailB = Mathf.Clamp01(1f - cycleB * 1.32f);
                float headB = Mathf.Clamp01(tailB + 0.44f);
                if (headB - tailB > 0.06f)
                {
                    float envB = 0.45f + 0.55f * Mathf.Sin(cycleB * Mathf.PI);
                    PlaceElectricRibbon(secondary, SampleSpine(spine, tailB), SampleSpine(spine, headB),
                        0.28f * fade, camPos, pullTowardCam: 0.10f, lengthPad: 1.18f);
                    ApplyElectricBlock(secondary, 2f, 4f, (tick * 5 + 2 + pairIdx) & 7, (tick & 1) == 0,
                        0.88f * envB * fade, HeiElecArcOuter, HeiElecArcCore);
                }
                else secondary.Renderer.enabled = false;
            }
            else secondary.Renderer.enabled = false;
        }

        void HandleHeiDaggerNetCue(HeiLoadoutView hv, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (unit == null) return;

            if (ev.SecondaryId == HeiDaggerNetwork.CueDaggerThrow)
            {
                var w = HeiW.Of(unit);
                bool inAirW = w != null && w.IsAirborne && !w.IsGroundPulling;
                bool airVolley = inAirW && w.DaggerDiveActive;
                bool spotVis = own || IsPointVisible(ev.Position);
                Transform handBone = inAirW && w.IsWireAttached ? (hv?.LeftHandBone ?? hv?.HandBone) : hv?.HandBone;
                Vector3 handW = !hidden && handBone != null ? handBone.position
                    : (!hidden && e?.Transform != null ? e.Transform.position + Vector3.up * 1.05f : WorldScale.ToWorld(ev.Position) + Vector3.up * 1.05f);
                if (inAirW)
                {
                    if (!hidden && (airVolley || !w.IsWireAttached)) TriggerHeiAirDaggerThrowAnim(e, hv, unit);
                    else if (!hidden) SpawnHeiQElectricSnap(handW, scale: 0.42f, duration: 0.13f, steelRicochet: true);
                }
                else
                {
                    if (!hidden) TriggerHeiGroundDaggerThrowAnim(boundClient?.World, e, hv, unit, fromSwing: false, 0.32f, forceRestart: false);
                    if (!hidden || spotVis) SpawnHeiQElectricSnap(handW, scale: 0.42f, duration: 0.13f, steelRicochet: true);
                }
                PlayHeiCueSfxVariant(e, hv, unit, hidden, handW, HeiSfxChannel.BladeThrow, PickHeiKnifeThrowClip,
                    airVolley ? 0.48f : 0.54f, allowPositionalWhenHidden: spotVis);
                return;
            }

            if (ev.SecondaryId == HeiDaggerNetwork.CueDaggerPlant)
            {
                if (!own && !IsPointVisible(ev.Position)) return;
                Vector3 plantW = WorldScale.ToWorld(ev.Position);
                SpawnHeiQElectricSnap(plantW + Vector3.up * 0.45f, scale: 0.72f, duration: 0.22f);
                PlayHeiPosSfx(hv, unit, plantW + Vector3.up * 0.42f, HeiSfxChannel.BladePlant, "Billy/Knives/knife_backstab_metal", 0.48f);
                return;
            }

            if (ev.SecondaryId == HeiDaggerNetwork.CueWireLink)
            {
                if (!own && !IsPointVisible(ev.Position)) return;
                Vector3 linkW = WorldScale.ToWorld(ev.Position) + Vector3.up * HeiDaggerNetHiltHeight;
                PlayHeiPosSfxVariant(hv, unit, linkW, HeiSfxChannel.WireLink, PickHeiElectricClip, 0.40f);
                return;
            }

            if (ev.SecondaryId == HeiDaggerNetwork.CueDaggerShock)
            {
                if (!own && !IsPointVisible(ev.Position)) return;
                Vector3 shockW = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.95f;
                SpawnHeiQElectricSnap(shockW, scale: 0.82f, duration: 0.20f);

                const float burstScale = 0.36f;
                var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.20f,
                    shockW - Vector3.up * (HeiQHitBurstNativeY * burstScale),
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                if (burst != null)
                {
                    burst.SetUniformScale(burstScale);
                    burst.BindClock(unit.Id, 1.55f);
                    burst.Mdx?.Step(0.07f);
                }

                PlayHeiPosSfxVariant(hv, unit, shockW, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.44f);
                return;
            }

            if (ev.SecondaryId == HeiDaggerNetwork.CueDaggerSelfSurge
                || ev.SecondaryId == HeiDaggerNetwork.CueDaggerAirHover
                || ev.SecondaryId == HeiDaggerNetwork.CueDaggerConsume
                || ev.SecondaryId == HeiDaggerNetwork.CueDaggerPropElectrify)
                HandleHeiDaggerHoverCue(e, unit, in ev, own, hidden);
        }
    }
}
