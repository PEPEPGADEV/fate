using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly Color HeiWireCoreColor = new Color(0.76f, 0.80f, 0.86f, 0.92f);
        static readonly Color HeiWireArcColor = new Color(0.24f, 0.80f, 1.00f, 0.95f);
        static readonly Color HeiAnchorValidColor = new Color(0.84f, 0.90f, 0.96f, 0.82f);
        static readonly Color HeiAnchorInvalidColor = new Color(0.95f, 0.30f, 0.28f, 0.72f);
        static readonly Color HeiDaggerEmission = new Color(0.18f, 0.82f, 1.95f, 1.00f);

        static Material heiLineMat;
        static Material heiAdditiveLineMat;

        sealed class HeiSparkBurst
        {
            public GameObject Root;
            public LineRenderer[] Bolts;
            public Vector3 Origin;
            public Vector3[] Dirs;
            public float Elapsed;
            public float Duration;
            public float Radius;
        }

        readonly List<HeiSparkBurst> heiSparkBursts = new List<HeiSparkBurst>(8);

        static Material GetHeiLineMaterial(bool additive)
        {
            if (additive)
            {
                if (heiAdditiveLineMat != null) return heiAdditiveLineMat;
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                heiAdditiveLineMat = new Material(sh) { name = "HeiElectricArcMat", hideFlags = HideFlags.DontSave };
                heiAdditiveLineMat.SetColor("_BaseColor", Color.white);
                if (heiAdditiveLineMat.HasProperty("_Surface")) heiAdditiveLineMat.SetFloat("_Surface", 1f);
                if (heiAdditiveLineMat.HasProperty("_Blend")) heiAdditiveLineMat.SetFloat("_Blend", 2f);
                if (heiAdditiveLineMat.HasProperty("_SrcBlend")) heiAdditiveLineMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (heiAdditiveLineMat.HasProperty("_DstBlend")) heiAdditiveLineMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (heiAdditiveLineMat.HasProperty("_ZWrite")) heiAdditiveLineMat.SetFloat("_ZWrite", 0f);
                heiAdditiveLineMat.renderQueue = 3100;
                return heiAdditiveLineMat;
            }
            if (heiLineMat != null) return heiLineMat;
            var s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            heiLineMat = new Material(s) { name = "HeiWireCoreMat", hideFlags = HideFlags.DontSave };
            return heiLineMat;
        }

        static void DisposeSharedHeiAssets()
        {
            DestroyRuntimeObj(ref heiLineMat);
            DestroyRuntimeObj(ref heiAdditiveLineMat);
            DisposeSharedHeiCableAssets();
        }

        void ClearHeiWorldFx()
        {
            for (int i = 0; i < heiSparkBursts.Count; i++)
                if (heiSparkBursts[i].Root != null) Destroy(heiSparkBursts[i].Root);
            heiSparkBursts.Clear();
        }

        void SpawnHeiElectricBurst(Vector3 worldPos, float radius = 0.72f, float duration = 0.22f)
        {
            const int boltCount = 5;
            const int segs = 5;
            var root = new GameObject("HeiElectricBurst");
            root.transform.position = worldPos;
            var bolts = new LineRenderer[boltCount];
            var dirs = new Vector3[boltCount];
            var mat = GetHeiLineMaterial(additive: true);

            for (int i = 0; i < boltCount; i++)
            {
                var go = new GameObject($"Bolt_{i}");
                go.transform.SetParent(root.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = mat;
                lr.positionCount = segs;
                lr.startWidth = 0.055f;
                lr.endWidth = 0.010f;
                lr.startColor = Color.white;
                lr.endColor = HeiWireArcColor;
                bolts[i] = lr;
                dirs[i] = Random.onUnitSphere;
            }

            heiSparkBursts.Add(new HeiSparkBurst
            {
                Root = root,
                Bolts = bolts,
                Origin = worldPos,
                Dirs = dirs,
                Elapsed = 0f,
                Duration = duration,
                Radius = radius,
            });
        }

        void StepHeiWorldFx(bool worldPaused)
        {
            if (heiSparkBursts.Count == 0) return;
            float dt = worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            for (int i = heiSparkBursts.Count - 1; i >= 0; i--)
            {
                var b = heiSparkBursts[i];
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration || b.Root == null)
                {
                    if (b.Root != null) Destroy(b.Root);
                    heiSparkBursts.RemoveAt(i);
                    continue;
                }
                float u = Mathf.Clamp01(b.Elapsed / b.Duration);
                float alpha = 1f - u;
                float reach = b.Radius * (0.35f + 0.65f * Mathf.Sqrt(u));
                for (int k = 0; k < b.Bolts.Length; k++)
                {
                    var lr = b.Bolts[k];
                    if (lr == null) continue;
                    var dir = b.Dirs[k];
                    var perpA = Vector3.Cross(dir, Vector3.up);
                    if (perpA.sqrMagnitude < 1e-4f) perpA = Vector3.right;
                    else perpA.Normalize();
                    var perpB = Vector3.Cross(dir, perpA).normalized;

                    int n = lr.positionCount;
                    for (int p = 0; p < n; p++)
                    {
                        float f = (float)p / (n - 1);
                        float jitter = (p == 0 || p == n - 1) ? 0f : 0.14f * (1f - u * 0.5f);
                        float seed = (i * 19 + k * 7 + p * 13) + Mathf.Floor(Time.unscaledTime * 38f);
                        float ja = Mathf.Sin(seed * 12.9898f) * jitter;
                        float jb = Mathf.Cos(seed * 78.233f) * jitter;
                        lr.SetPosition(p, b.Origin + dir * (reach * f) + perpA * ja + perpB * jb);
                    }
                    lr.startColor = new Color(0.88f, 0.97f, 1f, alpha);
                    lr.endColor = new Color(0.22f, 0.78f, 1f, alpha * 0.4f);
                }
            }
        }

        sealed class HeiFlyingDagger
        {
            public GameObject Root;
            public LineRenderer TrailArc;
            public LineRenderer TrailArc2;
        }

        sealed class HeiLoadoutView : IUnitLoadoutView
        {
            public bool SearchedParts;
            public Renderer DaggerRenderer;
            public Transform HandBone;
            public Mesh BakedDaggerMesh;
            public Material DaggerGlowMat;
            public readonly List<HeiFlyingDagger> DaggerPool = new List<HeiFlyingDagger>(4);

            public HeiSteelCableRig CableRig;
            public HeiWindStreakRig WindRig;
            public HeiPoseRig PoseRig;

            public GameObject PreviewRoot;
            public LineRenderer PreviewRing;

            public bool WasAirborne;
            public bool ShowCableThisFrame;
            public bool ShowWindThisFrame;
            public float BankAngle;
            public float PitchAngle;
            public float LatchAfterimageRemaining;
            public float NextAfterimageIn;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                if (resetActive)
                {
                    WasAirborne = false;
                    ShowCableThisFrame = false;
                    ShowWindThisFrame = false;
                    BankAngle = 0f;
                    PitchAngle = 0f;
                    LatchAfterimageRemaining = 0f;
                    NextAfterimageIn = 0f;
                    if (PoseRig != null)
                    {
                        PoseRig.CastingW = false;
                        PoseRig.HoldingShot = false;
                        PoseRig.CrouchSliding = false;
                        PoseRig.ArmAimWeight = 0f;
                        PoseRig.AirTime = 0f;
                        PoseRig.GlideBlend = 0f;
                        PoseRig.DescendBlend = 0f;
                        PoseRig.AirChainElapsed = 99f;
                    }
                    HideWireAndPreview();
                    HideDaggers();
                }
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                for (int i = 0; i < DaggerPool.Count; i++)
                    if (DaggerPool[i].Root != null) Destroy(DaggerPool[i].Root);
                DaggerPool.Clear();
                if (CableRig != null)
                {
                    if (CableRig.Root != null) Destroy(CableRig.Root);
                    DestroyRuntimeObj(ref CableRig.TubeMesh);
                    CableRig = null;
                }
                if (WindRig != null)
                {
                    if (WindRig.Root != null) Destroy(WindRig.Root);
                    WindRig = null;
                }
                if (PreviewRoot != null) { Destroy(PreviewRoot); PreviewRoot = null; }
                DestroyRuntimeObj(ref BakedDaggerMesh);
                DestroyRuntimeObj(ref DaggerGlowMat);
                PreviewRing = null;
                PoseRig = null;
                DaggerRenderer = null;
                HandBone = null;
                SearchedParts = false;
                WasAirborne = false;
                ShowCableThisFrame = false;
                ShowWindThisFrame = false;
                BankAngle = PitchAngle = 0f;
            }

            public void HideWireAndPreview()
            {
                ShowCableThisFrame = false;
                ShowWindThisFrame = false;
                if (CableRig != null && CableRig.Root != null)
                {
                    CableRig.Retracting = false;
                    CableRig.HadLatched = false;
                    if (CableRig.Root.activeSelf) CableRig.Root.SetActive(false);
                }
                if (WindRig != null && WindRig.Root != null && WindRig.Root.activeSelf)
                    WindRig.Root.SetActive(false);
                if (PreviewRoot != null && PreviewRoot.activeSelf) PreviewRoot.SetActive(false);
            }

            public void HideDaggers()
            {
                for (int i = 0; i < DaggerPool.Count; i++)
                    if (DaggerPool[i].Root != null && DaggerPool[i].Root.activeSelf)
                        DaggerPool[i].Root.SetActive(false);
            }

            // Smoothly rotate in mid-air at 580 deg/s (~0.31s weighted athletic spin on 180 deg reversal — never twitchy!).
            public bool SnapsTurn(Unit unit) => false;
            public float TurnDegreesPerSecondOverride(Unit unit) => HeiW.Of(unit)?.IsAirborne == true ? 580f : -1f;

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var ab = (uint)ev.AbilityIndex < (uint)unit.Abilities.Count ? unit.Abilities[ev.AbilityIndex] : null;
                if (ab is HeiQ && (ev.SecondaryId == HeiQ.CueHitUnit || ev.SecondaryId == HeiQ.CueHitTerrain))
                {
                    if (owner.IsPointVisible(ev.Position))
                        owner.SpawnHeiElectricBurst(WorldScale.ToWorld(ev.Position) + Vector3.up * 1.05f, radius: 0.72f, duration: 0.22f);
                }
                else if (ab is HeiW w)
                {
                    if (ev.SecondaryId == HeiW.CueShoot)
                    {
                        if (CableRig != null) CableRig.Retracting = false;
                        if (w.IsFromAirChain)
                        {
                            TriggerHeiAirChainAnim(e, this, unit, w);
                            if (!hidden && e.ModelPrefab != null && e.Transform != null)
                            {
                                float snapBank = BankAngle;
                                float snapPitch = PitchAngle;
                                owner.SpawnIkkiAfterimage(
                                    e.ModelPrefab,
                                    e.Transform.position,
                                    e.Transform.rotation,
                                    "spell_2",
                                    0f,
                                    ownerEntryIndex: owner.entries.IndexOf(e),
                                    timeScale: unit.TimeScale,
                                    animRate: 0f,
                                    freezeDuration: 0f,
                                    startAlpha: 0.45f,
                                    fadeDelay: 0f,
                                    fadeDuration: 0.24f,
                                    tint: new Color(0.10f, 0.12f, 0.16f, 1f),
                                    glow: new Color(0.03f, 0.04f, 0.06f, 0.25f),
                                    postSamplePose: cloneRoot =>
                                    {
                                        var bip = FindTransformByName(cloneRoot, "Bip01");
                                        if (bip != null)
                                        {
                                            RotateBoneInWorldAxis(bip, cloneRoot.forward, snapBank);
                                            RotateBoneInWorldAxis(bip, cloneRoot.right, snapPitch);
                                        }
                                    });
                            }
                        }
                        if (!hidden) PlaySound(e, "Vespa/vespa_slash_2", w.IsFromAirChain ? 0.56f : 0.48f);
                    }
                    else if (ev.SecondaryId == HeiW.CueLatch)
                    {
                        if (CableRig != null)
                        {
                            CableRig.TwangAge = 0f;
                            CableRig.Retracting = false;
                        }
                        LatchAfterimageRemaining = 0.16f;
                        NextAfterimageIn = 0f;
                        if (!hidden)
                        {
                            PlaySound(e, "Vespa/vespa_r_hit", 0.52f);
                            PlaySound(e, "MetalBat/Sfx/mb_sfx_dash_wind", 0.62f);
                        }
                        if (own && !hidden)
                            FollowCamera.Shake(2.8f, 0.11f);
                    }
                    else if (ev.SecondaryId == HeiW.CueRelease)
                    {
                        if (CableRig != null)
                        {
                            Vector3 anchorW = new Vector3(w.AnchorXY.X, w.AnchorZ, w.AnchorXY.Y) * WorldScale.MetersPerUnit;
                            CableRig.RetractAnchorWorld = CableRig.LastAnchorWorld.sqrMagnitude > 1e-4f ? CableRig.LastAnchorWorld : anchorW;
                            CableRig.RetractAge = 0f;
                            CableRig.Retracting = true;
                            CableRig.HadLatched = false;
                        }
                        if (!hidden) PlaySound(e, "MetalBat/Sfx/mb_sfx_dash_wind", 0.34f);
                    }
                }
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
            {
                if (e?.Transform == null || e.CurrentUnit == null || !e.CurrentUnit.IsAlive) return;

                // Apply stateless Bip01 diagonal pitch/bank, living airborne pose & right-arm alignment before reading HandBone!
                ApplyHeiLatePose(owner, e, this);

                // Update 3D razor-thin steel wire (attached or retracting) & high-speed wind streaks with zero frame lag!
                var w = HeiW.Of(e.CurrentUnit);
                bool wireAttached = ShowCableThisFrame && w != null && w.IsWireAttached;
                bool wireRetracting = ShowCableThisFrame && !wireAttached && CableRig != null && CableRig.Retracting;
                if (wireAttached || wireRetracting)
                {
                    Vector3 handPos = HandBone != null ? HandBone.position : HitPos(e, 1.05f);
                    Vector3 anchorWorld = w != null
                        ? new Vector3(w.AnchorXY.X, w.AnchorZ, w.AnchorXY.Y) * WorldScale.MetersPerUnit
                        : (CableRig != null ? CableRig.RetractAnchorWorld : handPos);
                    owner.UpdateHeiSteelCable(this, w, handPos, anchorWorld, e.CurrentTimeScale, retractingOnly: wireRetracting);
                }
                else if (CableRig != null && CableRig.Root != null && CableRig.Root.activeSelf)
                {
                    CableRig.Root.SetActive(false);
                    CableRig.HadLatched = false;
                    CableRig.Retracting = false;
                }

                owner.UpdateHeiWindStreaks(this, e, w, ShowWindThisFrame, e.CurrentTimeScale);
            }
        }

        static void EnsureHeiParts(Entry e, HeiLoadoutView hv)
        {
            if (hv.SearchedParts || e?.Transform == null) return;
            hv.SearchedParts = true;

            if (e.Renderers != null)
            {
                for (int r = 0; r < e.Renderers.Length; r++)
                {
                    var rend = e.Renderers[r];
                    if (rend == null) continue;
                    string meshName = rend is SkinnedMeshRenderer smr && smr.sharedMesh != null ? smr.sharedMesh.name : null;
                    if (rend.name == "Geoset_1" || meshName == "Geoset_1")
                    {
                        hv.DaggerRenderer = rend;
                        break;
                    }
                }
            }

            hv.HandBone = FindTransformByName(e.Transform, "Bip01 R Hand")
                ?? FindTransformByName(e.Transform, "Bip01 L Hand")
                ?? FindTransformByName(e.Transform, "Bip01 Spine1");

            if (hv.DaggerRenderer != null)
                BuildHeiBakedDaggerMesh(hv);
        }

        static Transform FindTransformByName(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindTransformByName(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        static void BuildHeiBakedDaggerMesh(HeiLoadoutView hv)
        {
            Mesh rawMesh = null;
            bool disposeRaw = false;
            if (hv.DaggerRenderer is SkinnedMeshRenderer smr && smr.sharedMesh != null)
            {
                rawMesh = new Mesh { name = "HeiDaggerTempBake" };
                smr.BakeMesh(rawMesh, useScale: false);
                disposeRaw = true;
            }
            else if (hv.DaggerRenderer.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null)
            {
                rawMesh = mf.sharedMesh;
            }
            if (rawMesh == null || rawMesh.vertexCount == 0)
            {
                if (disposeRaw && rawMesh != null) Destroy(rawMesh);
                return;
            }

            var verts = rawMesh.vertices;
            var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < verts.Length; i++)
            {
                min = Vector3.Min(min, verts[i]);
                max = Vector3.Max(max, verts[i]);
            }
            var size = max - min;
            var center = (min + max) * 0.5f;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            float span = size[axis];

            // Detect sharp dagger tip by sparse vertex count at the two ends of the long axis.
            float tipSign = 1f;
            if (span > 1e-4f)
            {
                float loCut = min[axis] + span * 0.32f;
                float hiCut = max[axis] - span * 0.32f;
                int loCount = 0, hiCount = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    float c = verts[i][axis];
                    if (c <= loCut) loCount++;
                    else if (c >= hiCut) hiCount++;
                }
                tipSign = hiCount <= loCount ? 1f : -1f;
            }

            Vector3 tipDir = axis == 0 ? Vector3.right * tipSign : (axis == 1 ? Vector3.up * tipSign : Vector3.forward * tipSign);
            Vector3 upRef = Mathf.Abs(Vector3.Dot(tipDir, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward;
            var alignRot = Quaternion.Inverse(Quaternion.LookRotation(tipDir, upRef));
            const float targetLength = 0.88f;
            float normScale = span > 1e-4f ? targetLength / span : 1f;

            var aligned = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                aligned[i] = alignRot * ((verts[i] - center) * normScale);

            var normals = rawMesh.normals;
            Vector3[] alignedNormals = null;
            if (normals != null && normals.Length == verts.Length)
            {
                alignedNormals = new Vector3[normals.Length];
                for (int i = 0; i < normals.Length; i++)
                    alignedNormals[i] = alignRot * normals[i];
            }

            var mesh = new Mesh { name = "HeiFlyingDaggerMesh", hideFlags = HideFlags.DontSave };
            mesh.vertices = aligned;
            if (alignedNormals != null) mesh.normals = alignedNormals;
            mesh.uv = rawMesh.uv;
            mesh.triangles = rawMesh.triangles;
            mesh.RecalculateBounds();
            if (alignedNormals == null) mesh.RecalculateNormals();
            hv.BakedDaggerMesh = mesh;

            if (disposeRaw) Destroy(rawMesh);

            var srcMat = hv.DaggerRenderer.sharedMaterial;
            if (srcMat != null)
            {
                var mat = new Material(srcMat) { name = "HeiDaggerElectricMat", hideFlags = HideFlags.DontSave };
                if (mat.HasProperty("_BaseMap") && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", mat.GetTexture("_BaseMap"));
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", HeiDaggerEmission);
                }
                hv.DaggerGlowMat = mat;
            }
        }

        HeiFlyingDagger GetOrCreateHeiDagger(HeiLoadoutView hv, int poolIndex)
        {
            while (hv.DaggerPool.Count <= poolIndex)
            {
                var root = new GameObject($"HeiDaggerProj_{hv.DaggerPool.Count}");
                root.transform.SetParent(transform, false);

                if (hv.BakedDaggerMesh != null)
                {
                    var mf = root.AddComponent<MeshFilter>();
                    mf.sharedMesh = hv.BakedDaggerMesh;
                    var mr = root.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = hv.DaggerGlowMat != null ? hv.DaggerGlowMat : GetHeiLineMaterial(false);
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                var arc1 = CreateHeiArcLine(root.transform, "ElectricTrail1", 9, 0.055f, 0.008f, additive: true);
                var arc2 = CreateHeiArcLine(root.transform, "ElectricTrail2", 7, 0.032f, 0.005f, additive: true);
                hv.DaggerPool.Add(new HeiFlyingDagger { Root = root, TrailArc = arc1, TrailArc2 = arc2 });
            }
            return hv.DaggerPool[poolIndex];
        }

        static LineRenderer CreateHeiArcLine(Transform parent, string name, int points, float startW, float endW, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = GetHeiLineMaterial(additive);
            lr.positionCount = points;
            lr.startWidth = startW;
            lr.endWidth = endW;
            return lr;
        }

        void EnsureHeiPreviewVisuals(HeiLoadoutView hv)
        {
            if (hv.PreviewRoot != null) return;
            hv.PreviewRoot = new GameObject("HeiGrapplePreview");
            hv.PreviewRoot.transform.SetParent(transform, false);
            hv.PreviewRing = CreateHeiArcLine(hv.PreviewRoot.transform, "PreviewRing", 17, 0.022f, 0.022f, additive: false);
            hv.PreviewRing.loop = true;
            hv.PreviewRoot.SetActive(false);
        }

        static void SyncHeiHandDagger(Entry e, Unit unit)
        {
            if (e.LoadoutView is HeiLoadoutView hv && hv.DaggerRenderer != null && !e.MeshHidden)
            {
                var q = HeiQ.Of(unit);
                var w = HeiW.Of(unit);
                bool outOfHand = (q != null && q.ActiveProjectileId >= 0)
                    || (w != null && w.IsWireAttached)
                    || (hv.CableRig != null && hv.CableRig.Retracting);
                if (outOfHand && hv.DaggerRenderer.enabled)
                    hv.DaggerRenderer.enabled = false;
            }
        }

        bool ShowHei(Entry e, int unitIndex, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit, Unit viewer)
        {
            EnsureLoadoutViewForUnit(e, unit);
            if (!(e.LoadoutView is HeiLoadoutView hv)) return false;
            EnsureHeiParts(e, hv);

            SyncHeiDaggerProjectiles(e, hv, drawnWorld, unit, viewer);
            bool wireActing = SyncHeiGrappleWire(e, unitIndex, hv, drawnWorld, unit, hidden, ownHeroUnit);
            return wireActing;
        }

        void SyncHeiDaggerProjectiles(Entry e, HeiLoadoutView hv, Simulation drawnWorld, Unit unit, Unit viewer)
        {
            var q = HeiQ.Of(unit);
            int qIndex = q != null ? IndexOfAbility(unit, q) : -1;

            int activeCount = 0;
            if (qIndex >= 0 && drawnWorld != null)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.AbilityIndex != qIndex) continue;

                    bool ownProj = boundClient != null && IsLocalOwned(drawnWorld, unit, boundClient.OwnUnitId);
                    var simPos = SampleTrackedProjectileSimPos(p, drawnWorld, frameInterpT, ownProj, out _, out _);
                    bool visible = viewer == null || unit.Team == viewer.Team || IsPointVisible(simPos);
                    if (!visible) continue;

                    var dagger = GetOrCreateHeiDagger(hv, activeCount++);
                    if (!dagger.Root.activeSelf) dagger.Root.SetActive(true);

                    var worldPos = WorldScale.ToWorld(simPos) + Vector3.up * 1.05f;
                    var fwd = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                    if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                    else fwd.Normalize();
                    var rot = Quaternion.LookRotation(fwd, Vector3.up);
                    dagger.Root.transform.SetPositionAndRotation(worldPos, rot);

                    var right = Vector3.Cross(Vector3.up, fwd).normalized;
                    float tailLen = Mathf.Min(2.15f, Mathf.Max(0.45f, p.Traveled * WorldScale.MetersPerUnit));
                    UpdateElectricArcStrip(dagger.TrailArc, worldPos, worldPos - fwd * tailLen, right, Vector3.up, 0.14f, activeCount * 17, 1f);
                    UpdateElectricArcStrip(dagger.TrailArc2, worldPos, worldPos - fwd * (tailLen * 0.72f), right, Vector3.up, 0.22f, activeCount * 31 + 5, 0.75f);
                }
            }

            for (int i = activeCount; i < hv.DaggerPool.Count; i++)
                if (hv.DaggerPool[i].Root != null && hv.DaggerPool[i].Root.activeSelf)
                    hv.DaggerPool[i].Root.SetActive(false);

            // Hide Geoset_1 in Hei's hand while his thrown dagger is in flight.
            if (hv.DaggerRenderer != null && !e.MeshHidden)
            {
                bool daggerOut = q != null && q.ActiveProjectileId >= 0;
                if (daggerOut && hv.DaggerRenderer.enabled)
                    hv.DaggerRenderer.enabled = false;
            }
        }

        static int IndexOfAbility(Unit unit, Ability target)
        {
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] == target) return i;
            return -1;
        }

        bool SyncHeiGrappleWire(Entry e, int unitIndex, HeiLoadoutView hv, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit)
        {
            var w = HeiW.Of(unit);
            UpdateHeiWCastState(e, hv, unit, w);

            bool airborne = unit.IsAlive && w != null && w.IsAirborne;
            bool groundShooting = airborne && w.State == HeiGrappleState.Shooting && !w.IsFromAirChain;
            bool inFlightPose = airborne && !groundShooting;
            bool sliding = unit.IsAlive && w != null && w.IsSliding;
            bool crouchSlide = sliding && unit.Casting == null && w.VelXY.LengthSquared() > 300f * 300f
                && (unit.MoveTarget == null || w.PhaseTime < 0.20f);
            float scaledDt = frameDt * Mathf.Max(0.05f, unit.TimeScale);

            if (inFlightPose)
            {
                if (hv.PoseRig != null) hv.PoseRig.CrouchSliding = false;
                if (!hv.WasAirborne || e.Clip != "spell_2")
                {
                    if (e.Animation != null && e.Animation["spell_2"] is AnimationState st)
                    {
                        e.ActionBaseRate = 1f;
                        e.ActionRemaining = float.PositiveInfinity;
                        e.PlayOutRate = -1f;
                        st.time = 0f;
                        st.speed = 1f * unit.TimeScale;
                        e.Bodygroups?.ApplyAt(st.clip, 0f);
                        // Smooth 0.22s ground-to-air takeoff morph from spell_1 f=19 into spell_2 (never a 3-frame snap!).
                        e.Animation.CrossFade("spell_2", ViewClock.ScaledCrossFade(0.22f, unit.TimeScale));
                        e.Clip = "spell_2";
                    }
                }
                hv.WasAirborne = true;

                // True 3D physics-driven bank & smooth weighted takeoff pitch ramp (eases smoothly from 0 deg over 0.22s!).
                float targetBank = 0f;
                float brakePitchBias = 0f;
                if (e.Transform != null)
                {
                    Vector3 fwd = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                    else fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                    if (w.State == HeiGrappleState.Pulling)
                    {
                        Vector3 anchorW = new Vector3(w.AnchorXY.X, w.AnchorZ, w.AnchorXY.Y) * WorldScale.MetersPerUnit;
                        Vector3 toAnchor = anchorW - e.Transform.position;
                        if (toAnchor.sqrMagnitude > 1e-4f)
                        {
                            float latPull = Vector3.Dot(toAnchor.normalized, right);
                            float tensionFactor = Mathf.Clamp01(0.35f + w.WireTension * 0.65f);
                            targetBank = -latPull * 28f * tensionFactor;

                            Vector2 toFlat = new Vector2(w.AnchorXY.X - unit.Position.X, w.AnchorXY.Y - unit.Position.Y);
                            if (toFlat.sqrMagnitude > 16f)
                            {
                                float vProj = Vector2.Dot(new Vector2(w.VelXY.X, w.VelXY.Y), toFlat.normalized);
                                if (vProj < 0f)
                                    brakePitchBias = Mathf.Clamp01(-vProj / 1100f) * 20f;
                            }
                        }
                    }
                    else if (w.State == HeiGrappleState.Gliding && w.HasGlideSteer)
                    {
                        Vector3 toSteer = new Vector3(w.GlideSteerPoint.X - unit.Position.X, 0f, w.GlideSteerPoint.Y - unit.Position.Y);
                        if (toSteer.sqrMagnitude > 100f)
                            targetBank = -Vector3.Dot(toSteer.normalized, right) * 28f;
                    }
                }

                float takeoffRamp = hv.PoseRig != null ? SmoothStep01(hv.PoseRig.AirTime / 0.22f) : 1f;
                float horizSpd = Mathf.Max(220f, w.VelXY.Length());
                float rawPitch = Mathf.Clamp(-Mathf.Atan2(w.VelZ, horizSpd) * Mathf.Rad2Deg * 0.72f, -34f, 32f);
                float targetPitch = Mathf.Clamp(rawPitch + brakePitchBias, -34f, 34f) * takeoffRamp;
                float lerp = 1f - Mathf.Exp(-6.2f * scaledDt);
                hv.BankAngle = Mathf.Lerp(hv.BankAngle, targetBank * takeoffRamp, lerp);
                hv.PitchAngle = Mathf.Lerp(hv.PitchAngle, targetPitch, lerp);

                // Subtle speed camera breath + look-ahead for own Hei during high-speed flight!
                if (ownHeroUnit && !hidden)
                {
                    float spd3 = Mathf.Sqrt(w.VelXY.LengthSquared() + w.VelZ * w.VelZ);
                    float speedFrac = Mathf.Clamp01((spd3 - 850f) / 1150f);
                    float heightFrac = Mathf.Clamp01(drawnWorld.UnitHeight(unit) / 550f);
                    FlightZoomBoost = Mathf.Max(FlightZoomBoost, 0.04f + 0.09f * Mathf.Max(speedFrac, heightFrac * 0.70f));
                    Vector3 velXZ = new Vector3(w.VelXY.X, 0f, w.VelXY.Y);
                    if (velXZ.sqrMagnitude > 100f)
                        FlightLookAhead = velXZ.normalized * (1.65f * speedFrac);
                }

                // 2-3 dark charcoal silhouette afterimages right during the peak 0.16s snap-yank burst!
                if (hv.LatchAfterimageRemaining > 0f && !wasWorldPaused)
                {
                    hv.LatchAfterimageRemaining = Mathf.Max(0f, hv.LatchAfterimageRemaining - scaledDt);
                    hv.NextAfterimageIn -= scaledDt;
                    if (hv.NextAfterimageIn <= 0f && !hidden && e.ModelPrefab != null && e.Transform != null
                        && w.VelXY.LengthSquared() > 1200f * 1200f)
                    {
                        hv.NextAfterimageIn = 0.055f;
                        float snapBank = hv.BankAngle;
                        float snapPitch = hv.PitchAngle;
                        SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            e.Transform.position,
                            e.Transform.rotation,
                            "spell_2",
                            0f,
                            ownerEntryIndex: unitIndex,
                            timeScale: unit.TimeScale,
                            animRate: 0f,
                            freezeDuration: 0f,
                            startAlpha: 0.42f,
                            fadeDelay: 0f,
                            fadeDuration: 0.24f,
                            tint: new Color(0.10f, 0.12f, 0.16f, 1f),
                            glow: new Color(0.03f, 0.04f, 0.06f, 0.25f),
                            postSamplePose: cloneRoot =>
                            {
                                var bip = FindTransformByName(cloneRoot, "Bip01");
                                if (bip != null)
                                {
                                    RotateBoneInWorldAxis(bip, cloneRoot.forward, snapBank);
                                    RotateBoneInWorldAxis(bip, cloneRoot.right, snapPitch);
                                }
                            });
                    }
                }
            }
            else
            {
                hv.LatchAfterimageRemaining = 0f;
                bool justLanded = hv.WasAirborne;
                if (hv.WasAirborne)
                {
                    hv.WasAirborne = false;
                    if (e.Clip == "spell_2") e.ActionRemaining = 0f;
                }

                if (crouchSlide)
                {
                    // Athletic low ninja crouch-slide (spell_4 f=10..17) instead of ice-skating walk cycle!
                    if (e.Animation != null && e.Animation["spell_4"] is AnimationState cst)
                    {
                        if (hv.PoseRig == null || !hv.PoseRig.CrouchSliding || e.Clip != "spell_4")
                        {
                            e.ActionRemaining = 0f;
                            e.PlayOutRate = -1f;
                            cst.time = HeiWLandCrouchStart;
                            cst.speed = 0.85f * unit.TimeScale;
                            e.Bodygroups?.ApplyAt(cst.clip, HeiWLandCrouchStart);
                            e.Animation.CrossFade("spell_4", ViewClock.ScaledCrossFade(0.15f, unit.TimeScale));
                            e.Clip = "spell_4";
                        }
                        if (cst.time < HeiWLandCrouchStart) cst.time = HeiWLandCrouchStart;
                        else if (cst.time > HeiWLandCrouchHold) cst.time = HeiWLandCrouchHold;
                        cst.speed = cst.time < HeiWLandCrouchHold ? 0.85f * unit.TimeScale : 0f;
                    }
                    if (hv.PoseRig != null) hv.PoseRig.CrouchSliding = true;
                }
                else
                {
                    bool exitedCrouch = hv.PoseRig != null && hv.PoseRig.CrouchSliding;
                    if (hv.PoseRig != null) hv.PoseRig.CrouchSliding = false;
                    if ((justLanded || exitedCrouch) && !groundShooting && unit.Casting == null
                        && e.Animation != null && (e.Clip == "spell_2" || e.Clip == "spell_4"))
                    {
                        string landClip = (sliding || unit.MoveTarget.HasValue) ? "walk" : "stand";
                        if (e.Animation[landClip] is AnimationState landSt)
                        {
                            e.Clip = landClip;
                            e.Bodygroups?.ApplyAt(landSt.clip, 0f);
                            landSt.speed = unit.TimeScale;
                            e.Animation.CrossFade(landClip, ViewClock.ScaledCrossFade(0.18f, unit.TimeScale));
                        }
                    }
                }

                float slideSpeed = sliding ? w.VelXY.Length() : 0f;
                float slideLean = sliding ? -Mathf.Clamp01(slideSpeed / 1000f) * 11f : 0f;
                float relax = 1f - Mathf.Exp(-14f * scaledDt);
                hv.BankAngle = Mathf.Lerp(hv.BankAngle, 0f, relax);
                hv.PitchAngle = Mathf.Lerp(hv.PitchAngle, slideLean, relax);
                if (Mathf.Abs(hv.BankAngle) < 0.10f) hv.BankAngle = 0f;
                if (Mathf.Abs(hv.PitchAngle) < 0.10f) hv.PitchAngle = 0f;
            }

            // 3D steel wire (attached or briefly retracting into sleeve) & high-speed wind streaks render in OnLateUpdate!
            bool retracting = hv.CableRig != null && hv.CableRig.Retracting && unit.IsAlive;
            hv.ShowCableThisFrame = !hidden && ((airborne && w.IsWireAttached) || retracting);
            hv.ShowWindThisFrame = !hidden && inFlightPose;
            if (!hv.ShowCableThisFrame && hv.CableRig != null && hv.CableRig.Root != null)
            {
                hv.CableRig.Retracting = false;
                hv.CableRig.HadLatched = false;
                if (hv.CableRig.Root.activeSelf) hv.CableRig.Root.SetActive(false);
            }
            if (!hv.ShowWindThisFrame && hv.WindRig != null && hv.WindRig.Root != null && hv.WindRig.Root.activeSelf)
                hv.WindRig.Root.SetActive(false);

            // Minimal clean 3D aim ring on target obstacle when aiming W.
            bool showReticle = !hidden && ownHeroUnit && unit.IsAlive
                && playerInput != null && playerInput.HasGrapplePreview;

            if (showReticle)
            {
                EnsureHeiPreviewVisuals(hv);
                if (!hv.PreviewRoot.activeSelf) hv.PreviewRoot.SetActive(true);

                var col = playerInput.GrapplePreviewValid ? HeiAnchorValidColor : HeiAnchorInvalidColor;
                hv.PreviewRing.enabled = true;
                hv.PreviewRing.startColor = col;
                hv.PreviewRing.endColor = col;
                Vector3 hitPos = playerInput.GrapplePreviewWorld;
                Vector3 hitNorm = playerInput.GrapplePreviewNormal.sqrMagnitude > 1e-4f
                    ? playerInput.GrapplePreviewNormal.normalized : Vector3.up;
                SetRingPoints(hv.PreviewRing, hitPos + hitNorm * 0.05f, hitNorm, playerInput.GrapplePreviewValid ? 0.18f : 0.13f);
            }
            else if (hv.PreviewRoot != null && hv.PreviewRoot.activeSelf)
            {
                hv.PreviewRoot.SetActive(false);
            }

            return inFlightPose || (hv.PoseRig != null && (hv.PoseRig.CastingW || hv.PoseRig.HoldingShot || hv.PoseRig.CrouchSliding));
        }

        static void UpdateElectricArcStrip(
            LineRenderer lr,
            Vector3 from,
            Vector3 to,
            Vector3 perpA,
            Vector3 perpB,
            float amplitude,
            int seedOffset,
            float alpha)
        {
            if (lr == null) return;
            int n = lr.positionCount;
            float tick = Mathf.Floor(Time.unscaledTime * 32f);
            for (int i = 0; i < n; i++)
            {
                float f = (float)i / (n - 1);
                float env = Mathf.Sin(f * Mathf.PI);
                float h = (i * 17 + seedOffset) + tick * 7.13f;
                float ja = Mathf.Sin(h * 12.9898f) * amplitude * env;
                float jb = Mathf.Cos(h * 78.233f) * amplitude * env;
                lr.SetPosition(i, Vector3.Lerp(from, to, f) + perpA * ja + perpB * jb);
            }
            lr.startColor = new Color(0.86f, 0.97f, 1.00f, alpha);
            lr.endColor = new Color(0.22f, 0.78f, 1.00f, alpha * 0.55f);
        }

        static void SetRingPoints(LineRenderer lr, Vector3 center, Vector3 normal, float radius)
        {
            int n = lr.positionCount;
            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (tangent.sqrMagnitude < 1e-4f) tangent = Vector3.Cross(normal, Vector3.right);
            tangent.Normalize();
            Vector3 bitangent = Vector3.Cross(normal, tangent).normalized;
            for (int i = 0; i < n; i++)
            {
                float ang = (float)i / (n - 1) * Mathf.PI * 2f;
                lr.SetPosition(i, center + (tangent * Mathf.Cos(ang) + bitangent * Mathf.Sin(ang)) * radius);
            }
        }
    }
}
