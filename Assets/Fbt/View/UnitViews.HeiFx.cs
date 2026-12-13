using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class HeiBlinkTraceFx
        {
            public GameObject Root;
            public LineRenderer Beam;
            public ElectricQuadSlot BoltSlot;
            public Vector3 From;
            public Vector3 To;
            public float Elapsed;
            public float Duration;
            public int Seed;
        }

        readonly List<HeiBlinkTraceFx> heiBlinkTraces = new List<HeiBlinkTraceFx>(6);
        int heiBlinkTraceSeed;

        sealed class HeiDustPuff
        {
            public GameObject Root;
            public LineRenderer Ring;
            public LineRenderer[] Wisps;
            public Vector3 Origin;
            public Vector3 BackDir;
            public Vector3[] WispDirs;
            public float Elapsed;
            public float Duration;
            public float MaxRadius;
            public bool IsTakeoff;
        }

        readonly List<HeiDustPuff> heiDustPuffs = new List<HeiDustPuff>(8);

        void ClearHeiDustPuffs()
        {
            for (int i = 0; i < heiDustPuffs.Count; i++)
                if (heiDustPuffs[i].Root != null) Destroy(heiDustPuffs[i].Root);
            heiDustPuffs.Clear();
        }

        void SpawnHeiDustPuff(Vector3 worldGroundPos, Vector3 moveDirXZ, bool isTakeoff)
        {
            Vector3 backDir = moveDirXZ.sqrMagnitude > 1e-4f
                ? -new Vector3(moveDirXZ.x, 0f, moveDirXZ.z).normalized
                : Vector3.back;
            int wispCount = isTakeoff ? 5 : 3;
            var root = new GameObject(isTakeoff ? "HeiTakeoffDust" : "HeiSlideDust");
            root.transform.position = worldGroundPos;

            LineRenderer ring = null;
            if (isTakeoff)
            {
                ring = CreateHeiArcLine(root.transform, "AirRing", 19, 0.045f, 0.045f, additive: false);
                ring.loop = true;
            }

            var wisps = new LineRenderer[wispCount];
            var dirs = new Vector3[wispCount];
            Vector3 right = Vector3.Cross(Vector3.up, backDir).normalized;
            for (int i = 0; i < wispCount; i++)
            {
                bool frictionSpark = !isTakeoff && i == 0;
                wisps[i] = CreateHeiArcLine(
                    root.transform,
                    $"Wisp_{i}",
                    3,
                    frictionSpark ? 0.020f : (isTakeoff ? 0.075f : 0.055f),
                    frictionSpark ? 0.004f : 0.018f,
                    additive: frictionSpark);
                float spread = ((float)i / Mathf.Max(1, wispCount - 1) - 0.5f) * (isTakeoff ? 1.55f : 0.85f);
                float lift = isTakeoff ? 0.30f + (i % 2) * 0.20f : 0.14f + (i % 2) * 0.12f;
                dirs[i] = (backDir + right * spread + Vector3.up * lift).normalized;
            }

            heiDustPuffs.Add(new HeiDustPuff
            {
                Root = root,
                Ring = ring,
                Wisps = wisps,
                Origin = worldGroundPos + Vector3.up * 0.08f,
                BackDir = backDir,
                WispDirs = dirs,
                Elapsed = 0f,
                Duration = isTakeoff ? 0.28f : 0.22f,
                MaxRadius = isTakeoff ? 1.15f : 0.65f,
                IsTakeoff = isTakeoff,
            });
        }

        void StepHeiDustPuffs(bool worldPaused)
        {
            if (heiDustPuffs.Count == 0) return;
            float dt = worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            for (int i = heiDustPuffs.Count - 1; i >= 0; i--)
            {
                var p = heiDustPuffs[i];
                p.Elapsed += dt;
                if (p.Elapsed >= p.Duration || p.Root == null)
                {
                    if (p.Root != null) Destroy(p.Root);
                    heiDustPuffs.RemoveAt(i);
                    continue;
                }

                float u = Mathf.Clamp01(p.Elapsed / p.Duration);
                float easeOut = 1f - (1f - u) * (1f - u);
                float fade = (1f - u) * (1f - u);

                if (p.Ring != null)
                {
                    float rad = Mathf.Lerp(0.18f, p.MaxRadius, easeOut);
                    var ringCol = new Color(0.84f, 0.86f, 0.90f, fade * 0.42f);
                    p.Ring.startColor = ringCol;
                    p.Ring.endColor = ringCol;
                    SetRingPoints(p.Ring, p.Origin + Vector3.up * (0.04f + 0.18f * easeOut), Vector3.up, rad);
                }

                for (int k = 0; k < p.Wisps.Length; k++)
                {
                    var lr = p.Wisps[k];
                    if (lr == null) continue;
                    bool spark = !p.IsTakeoff && k == 0;
                    Vector3 d = p.WispDirs[k];
                    float headDist = p.MaxRadius * (0.18f + 0.95f * easeOut);
                    float tailDist = Mathf.Max(0f, headDist - (spark ? 0.24f : 0.36f));
                    Vector3 a = p.Origin + d * tailDist;
                    Vector3 c = p.Origin + d * headDist;
                    Vector3 mid = (a + c) * 0.5f + Vector3.up * (0.06f * easeOut);
                    lr.SetPosition(0, a);
                    lr.SetPosition(1, mid);
                    lr.SetPosition(2, c);
                    if (spark)
                    {
                        lr.startColor = new Color(1.00f, 0.93f, 0.78f, fade * 0.85f);
                        lr.endColor = new Color(0.95f, 0.72f, 0.42f, 0f);
                    }
                    else
                    {
                        float alpha = fade * (p.IsTakeoff ? 0.42f : 0.30f);
                        lr.startColor = new Color(0.76f, 0.76f, 0.78f, alpha);
                        lr.endColor = new Color(0.72f, 0.74f, 0.78f, 0f);
                    }
                }
            }
        }

        void ClearHeiExtraFx()
        {
            for (int i = 0; i < heiBlinkTraces.Count; i++)
                if (heiBlinkTraces[i].Root != null) Destroy(heiBlinkTraces[i].Root);
            heiBlinkTraces.Clear();
        }

        void SpawnHeiBlinkTrace(Vector3 fromWorld, Vector3 toWorld, float duration = 0.18f)
        {
            Vector3 seg = toWorld - fromWorld;
            if (seg.sqrMagnitude < 0.16f) return;

            var root = new GameObject("HeiBlinkTrace");
            root.transform.position = fromWorld;

            var beam = CreateHeiArcLine(root.transform, "BlinkBeam", 2, 0.14f, 0.025f, additive: false);
            beam.SetPosition(0, fromWorld);
            beam.SetPosition(1, toWorld);

            EnsureHeiComboElectricAssets();
            var boltSlot = heiElectricBoltMat != null
                ? CreateElectricQuadSlot(root.transform, "BlinkBolt", heiElectricBoltMat)
                : null;

            heiBlinkTraces.Add(new HeiBlinkTraceFx
            {
                Root = root,
                Beam = beam,
                BoltSlot = boltSlot,
                From = fromWorld,
                To = toWorld,
                Elapsed = 0f,
                Duration = duration,
                Seed = ++heiBlinkTraceSeed * 29 + 11,
            });
        }

        void StepHeiExtraFx(bool worldPaused)
        {
            if (heiBlinkTraces.Count == 0) return;
            float dt = worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.up * 12f;

            for (int i = heiBlinkTraces.Count - 1; i >= 0; i--)
            {
                var tr = heiBlinkTraces[i];
                tr.Elapsed += dt;
                if (tr.Elapsed >= tr.Duration || tr.Root == null)
                {
                    if (tr.Root != null) Destroy(tr.Root);
                    heiBlinkTraces.RemoveAt(i);
                    continue;
                }
                float u = Mathf.Clamp01(tr.Elapsed / tr.Duration);
                float fade = (1f - u) * (1f - u);

                tr.Beam.startWidth = 0.14f * fade;
                tr.Beam.endWidth = 0.025f * fade;
                tr.Beam.startColor = new Color(0.02f, 0.03f, 0.06f, fade * 0.72f);
                tr.Beam.endColor = new Color(0.05f, 0.14f, 0.24f, fade * 0.48f);

                if (tr.BoltSlot != null)
                {
                    int step = Mathf.FloorToInt(tr.Elapsed * 24f);
                    PlaceElectricRibbon(tr.BoltSlot, tr.From, tr.To, Mathf.Lerp(0.42f, 0.18f, u), camPos, pullTowardCam: 0.16f, lengthPad: 1.12f);
                    ApplyElectricBlock(tr.BoltSlot, 2f, 4f, (tr.Seed + step * 3) & 7, ((tr.Seed + step) & 1) != 0, fade * 1.45f, HeiElecArcOuter, HeiElecArcCore);
                }
            }
        }

        // Measured Geoset_1 blade axis in Bip01 R Hand local space on hei.fbx (extends straight from hilt to tip).
        static readonly Vector3 HeiHandBladeLocalDir = new Vector3(0.02f, -1.00f, -0.04f).normalized;

        void UpdateHeiAmbushChargeFx(HeiLoadoutView hv, Entry e, Unit unit, bool hidden)
        {
            bool active = !hidden && unit != null && unit.IsAlive
                && (HeiAmbushModifier.Of(unit) != null || unit.Casting is HeiR);
            if (!active || e?.Transform == null)
            {
                bool hadOverlay = hv.AmbushDaggerOverlay != null && hv.AmbushDaggerOverlay.enabled;
                hv.StopAmbushFx();
                if (hadOverlay && hv.DaggerRenderer != null && !e.MeshHidden && !IsHeiHandDaggerOut(hv, unit))
                    hv.DaggerRenderer.enabled = true;
                return;
            }

            bool outOfHand = IsHeiHandDaggerOut(hv, unit);
            bool showGlowDagger = !outOfHand && !e.UsingTranslucentMaterials && hv.AmbushDaggerOverlay != null;
            if (hv.AmbushDaggerOverlay != null && hv.AmbushDaggerOverlay.enabled != showGlowDagger)
                hv.AmbushDaggerOverlay.enabled = showGlowDagger;
            if (hv.DaggerRenderer != null && !e.MeshHidden)
            {
                bool showBaseDagger = !outOfHand && !showGlowDagger;
                if (hv.DaggerRenderer.enabled != showBaseDagger)
                    hv.DaggerRenderer.enabled = showBaseDagger;
            }

            if (outOfHand || e.UsingTranslucentMaterials || !EnsureHeiComboElectricAssets())
            {
                hv.HideAmbushBladeElectric();
                return;
            }

            if (hv.AmbushBladeRoot == null)
            {
                var root = new GameObject("HeiAmbushBladeElectric");
                root.transform.SetParent(transform, false);
                hv.AmbushBladeRoot = root;
                hv.AmbushBladeArc = CreateElectricQuadSlot(root.transform, "BladeArc", heiElectricBoltMat);
                hv.AmbushBladeSpark = CreateElectricQuadSlot(root.transform, "BladeSpark", heiElectricSparkMat);
            }
            if (!hv.AmbushBladeRoot.activeSelf) hv.AmbushBladeRoot.SetActive(true);
            if (!wasWorldPaused) hv.AmbushBladePhase += frameDt * Mathf.Max(0.05f, unit.TimeScale);

            Vector3 handPos = hv.HandBone != null ? hv.HandBone.position : HitPos(e, 1.05f);
            Vector3 bladeDir = hv.HandBone != null
                ? hv.HandBone.TransformDirection(HeiHandBladeLocalDir)
                : e.Transform.forward;
            if (bladeDir.sqrMagnitude < 1e-4f) bladeDir = e.Transform.forward;
            else bladeDir.Normalize();

            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : handPos + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            int step = Mathf.FloorToInt(hv.AmbushBladePhase * 18f);
            float pulse = 0.78f + 0.22f * Mathf.Abs(Mathf.Sin(hv.AmbushBladePhase * 24f));

            Vector3 hilt = handPos - bladeDir * 0.04f;
            Vector3 tip = handPos + bladeDir * 0.56f;
            PlaceElectricRibbon(hv.AmbushBladeArc, hilt, tip, 0.24f, camPos, pullTowardCam: 0.14f, lengthPad: 1.15f);
            ApplyElectricBlock(hv.AmbushBladeArc, 2f, 4f, (step * 3) & 7, (step & 1) != 0, 1.45f * pulse, HeiElecArcOuter, HeiElecArcCore);

            Vector3 midBlade = Vector3.Lerp(hilt, tip, 0.62f);
            PlaceElectricCard(hv.AmbushBladeSpark, midBlade, 0.36f, camPos, camRot, (step * 79) % 360, pullTowardCam: 0.16f);
            ApplyElectricBlock(hv.AmbushBladeSpark, 2f, 2f, step & 3, (step & 2) != 0, 1.20f * pulse, HeiElecArcOuter, HeiElecArcCore);
        }

        // Shared target torso height and measured scale-1 native +Y pivot of hit-blue-shandian.mdx.
        const float HeiQTargetChestY = 0.92f;
        const float HeiQHitBurstNativeY = 0.52f;

        void SpawnHeiWSlamLandFx(Unit unit, Vector3 landGround, Vector3 facingDir)
        {
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            // 1) Crisp asphalt fracture + upward radial debris/dust burst right under Hei's boots (fbt-dilie3.mdx).
            var crack = SpawnTimed(AbilityVisual.HeiWSlamCrackFx, unit, -1, null, 0.95f,
                landGround + Vector3.up * 0.05f, randYaw, destroyImmediate: false);
            if (crack != null)
            {
                crack.SetUniformScale(0.42f);
                crack.BindClock(unit.Id, 1.35f);
            }

            // 2) Clean expanding air-pressure shockwave ring on touchdown (white-qiquan.mdx).
            var ring = SpawnTimed(AbilityVisual.HeiWSlamRingFx, unit, -1, null, 0.44f,
                landGround + Vector3.up * 0.14f, randYaw, destroyImmediate: true);
            if (ring != null)
            {
                ring.SetUniformScale(0.36f);
                ring.BindClock(unit.Id, 1.45f);
            }

            // 3) Low obsidian ground impact pulse + crisp dust streaks around landing point.
            var impact = SpawnTimed(AbilityVisual.HeiEImpactFx, unit, -1, null, 0.28f,
                landGround + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
            if (impact != null)
            {
                impact.SetUniformScale(0.40f);
                impact.BindClock(unit.Id, 1.50f);
            }
            SpawnHeiDustPuff(landGround, facingDir, isTakeoff: true);
        }

        const int HeiThrowWireSegs = 12;

        sealed class HeiFlyingDagger
        {
            public GameObject Root;
            public GameObject WireRoot;
            public Transform MeshSpin;
            public Transform RibbonLeft;
            public Transform RibbonRight;
            public Transform CoreLeft;
            public Transform CoreRight;
            public VfxPlayer.BladeRibbon OuterRibbon;
            public VfxPlayer.BladeRibbon CoreRibbon;
            public Mesh WireTubeMesh;
            public Vector3[] WireSpine;
            public Vector3[] WireVerts;
            public Vector3[] WireNormals;
            public ElectricQuadSlot WireArcFront;
            public ElectricQuadSlot WireArcBack;
            public ElectricQuadSlot TipSpark;
            public int ProjectileId = -1;
            public float Phase;
            public bool Active;
            public bool ShowWire;
            public bool Boosted;
            public Vector3 LastWorldPos;
            public Vector3 LastForward;
        }

        static void DeactivateHeiDagger(HeiFlyingDagger dagger)
        {
            if (dagger == null) return;
            dagger.Active = false;
            dagger.ShowWire = false;
            dagger.Boosted = false;
            dagger.ProjectileId = -1;
            if (dagger.Root != null) dagger.Root.transform.localScale = Vector3.one;
            if (dagger.OuterRibbon != null) { dagger.OuterRibbon.Emitting = false; dagger.OuterRibbon.Clear(); }
            if (dagger.CoreRibbon != null) { dagger.CoreRibbon.Emitting = false; dagger.CoreRibbon.Clear(); }
            if (dagger.WireArcFront?.Renderer != null) dagger.WireArcFront.Renderer.enabled = false;
            if (dagger.WireArcBack?.Renderer != null) dagger.WireArcBack.Renderer.enabled = false;
            if (dagger.TipSpark?.Renderer != null) dagger.TipSpark.Renderer.enabled = false;
            if (dagger.WireRoot != null && dagger.WireRoot.activeSelf) dagger.WireRoot.SetActive(false);
            if (dagger.Root != null && dagger.Root.activeSelf) dagger.Root.SetActive(false);
        }

        static void DestroyHeiDagger(HeiFlyingDagger dagger)
        {
            if (dagger == null) return;
            DeactivateHeiDagger(dagger);
            dagger.OuterRibbon?.Destroy();
            dagger.OuterRibbon = null;
            dagger.CoreRibbon?.Destroy();
            dagger.CoreRibbon = null;
            DestroyRuntimeObj(ref dagger.WireTubeMesh);
            if (dagger.WireRoot != null) Destroy(dagger.WireRoot);
            dagger.WireRoot = null;
            if (dagger.Root != null) Destroy(dagger.Root);
            dagger.Root = null;
        }

        HeiFlyingDagger GetOrCreateHeiDagger(HeiLoadoutView hv, int poolIndex)
        {
            EnsureHeiComboElectricAssets();
            while (hv.DaggerPool.Count <= poolIndex)
            {
                var root = new GameObject($"HeiDaggerProj_{hv.DaggerPool.Count}");
                root.transform.SetParent(transform, false);

                var meshGo = new GameObject("BladeMesh");
                meshGo.transform.SetParent(root.transform, false);
                meshGo.transform.localScale = Vector3.one * 1.38f;
                if (hv.BakedDaggerMesh != null)
                {
                    var mf = meshGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = hv.BakedDaggerMesh;
                    var mr = meshGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = hv.DaggerGlowMat != null ? hv.DaggerGlowMat : GetHeiLineMaterial(false);
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                var rLeft = new GameObject("RibbonL").transform;
                rLeft.SetParent(root.transform, false);
                rLeft.localPosition = new Vector3(-0.13f, 0f, -0.04f);
                var rRight = new GameObject("RibbonR").transform;
                rRight.SetParent(root.transform, false);
                rRight.localPosition = new Vector3(0.13f, 0f, -0.04f);

                var cLeft = new GameObject("CoreL").transform;
                cLeft.SetParent(root.transform, false);
                cLeft.localPosition = new Vector3(-0.045f, 0f, 0.22f);
                var cRight = new GameObject("CoreR").transform;
                cRight.SetParent(root.transform, false);
                cRight.localPosition = new Vector3(0.045f, 0f, 0.22f);

                var outerRibbon = VfxPlayer.CreateBladeRibbon(rLeft, rRight, "textures/ribbonblur1",
                    lifeSpan: 0.13f, emissionRate: 90f, alpha: 0.72f, baseLerp: 0f, tipLerp: 1f);
                if (outerRibbon != null)
                {
                    outerRibbon.Color = new Color(0.24f, 0.84f, 1.00f, 0.74f);
                    outerRibbon.Emitting = false;
                }

                var coreRibbon = VfxPlayer.CreateBladeRibbon(cLeft, cRight, "textures/ribbonblur1",
                    lifeSpan: 0.08f, emissionRate: 100f, alpha: 0.88f, baseLerp: 0f, tipLerp: 1f);
                if (coreRibbon != null)
                {
                    coreRibbon.Color = new Color(0.86f, 0.98f, 1.00f, 0.90f);
                    coreRibbon.Emitting = false;
                }

                // World-space 3D braided steel trailing wire + textured zap2x4 surges (matches Q/W steel cable craft).
                var wireRoot = new GameObject($"HeiDaggerWire_{hv.DaggerPool.Count}");
                wireRoot.transform.SetParent(transform, false);
                var wireMesh = CreateHeiSteelTubeMesh($"HeiThrowWireTube_{hv.DaggerPool.Count}", HeiThrowWireSegs, out var wVerts, out var wNorms);
                CreateHeiTubeChild(wireRoot.transform, "SteelTube", wireMesh, GetHeiSteelCableMaterial());
                var arcFront = heiElectricBoltMat != null ? CreateElectricQuadSlot(wireRoot.transform, "ThrowArcFront", heiElectricBoltMat) : null;
                var arcBack = heiElectricBoltMat != null ? CreateElectricQuadSlot(wireRoot.transform, "ThrowArcBack", heiElectricBoltMat) : null;
                var tipSpark = heiElectricSparkMat != null ? CreateElectricQuadSlot(wireRoot.transform, "ThrowTipSpark", heiElectricSparkMat) : null;
                wireRoot.SetActive(false);

                hv.DaggerPool.Add(new HeiFlyingDagger
                {
                    Root = root,
                    WireRoot = wireRoot,
                    MeshSpin = meshGo.transform,
                    RibbonLeft = rLeft,
                    RibbonRight = rRight,
                    CoreLeft = cLeft,
                    CoreRight = cRight,
                    OuterRibbon = outerRibbon,
                    CoreRibbon = coreRibbon,
                    WireTubeMesh = wireMesh,
                    WireSpine = new Vector3[HeiThrowWireSegs + 1],
                    WireVerts = wVerts,
                    WireNormals = wNorms,
                    WireArcFront = arcFront,
                    WireArcBack = arcBack,
                    TipSpark = tipSpark,
                });
            }
            return hv.DaggerPool[poolIndex];
        }

        void SyncHeiDaggerProjectiles(Entry e, HeiLoadoutView hv, Simulation drawnWorld, Unit unit, Unit viewer)
        {
            var f = HeiF.Of(unit);
            int fIndex = f != null ? IndexOfAbility(unit, f) : -1;
            bool casterVisible = unit.IsAlive && !e.HiddenByFog && !e.MeshHidden && e.Transform != null;
            Vector3 handPos = casterVisible
                ? (hv.HandBone != null ? hv.HandBone.position : HitPos(e, 1.05f))
                : Vector3.zero;
            float ribbonTimeScale = wasWorldPaused ? 0f : Mathf.Max(0.05f, unit.TimeScale);
            var cam = Camera.main;

            int activeCount = 0;
            if (fIndex >= 0 && drawnWorld != null)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.AbilityIndex != fIndex) continue;

                    bool ownProj = boundClient != null && IsLocalOwned(drawnWorld, unit, boundClient.OwnUnitId);
                    var simPos = SampleTrackedProjectileSimPos(p, drawnWorld, frameInterpT, ownProj, out _, out _);
                    bool visible = viewer == null || unit.Team == viewer.Team || IsPointVisible(simPos);
                    if (!visible) continue;

                    var dagger = GetOrCreateHeiDagger(hv, activeCount++);
                    bool projSwitched = !dagger.Active || dagger.ProjectileId != p.Id;
                    bool boosted = p.Variant == HeiF.VariantDaggerBoosted;
                    dagger.Active = true;
                    dagger.ProjectileId = p.Id;
                    dagger.ShowWire = casterVisible;
                    dagger.Boosted = boosted;
                    if (!dagger.Root.activeSelf) dagger.Root.SetActive(true);
                    dagger.Root.transform.localScale = Vector3.one * (boosted ? 1.25f : 1.0f);

                    var worldPos = WorldScale.ToWorld(simPos) + Vector3.up * 1.05f;
                    var fwd = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                    if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                    else fwd.Normalize();
                    var rot = Quaternion.LookRotation(fwd, Vector3.up);
                    dagger.Root.transform.SetPositionAndRotation(worldPos, rot);
                    if (dagger.MeshSpin != null)
                        dagger.MeshSpin.localRotation = Quaternion.Euler(0f, 0f, p.Traveled * 1.45f);
                    dagger.LastWorldPos = worldPos;
                    dagger.LastForward = fwd;

                    if (projSwitched)
                    {
                        dagger.Phase = 0f;
                        dagger.OuterRibbon?.Clear();
                        dagger.CoreRibbon?.Clear();
                    }
                    if (!wasWorldPaused)
                        dagger.Phase += frameDt * Mathf.Max(0.05f, unit.TimeScale);

                    if (dagger.OuterRibbon != null)
                    {
                        dagger.OuterRibbon.TimeScale = ribbonTimeScale;
                        dagger.OuterRibbon.Emitting = true;
                    }
                    if (dagger.CoreRibbon != null)
                    {
                        dagger.CoreRibbon.TimeScale = ribbonTimeScale;
                        dagger.CoreRibbon.Emitting = true;
                    }

                    UpdateHeiDaggerWire(dagger, casterVisible, handPos, activeCount, cam);
                }
            }

            for (int i = activeCount; i < hv.DaggerPool.Count; i++)
                DeactivateHeiDagger(hv.DaggerPool[i]);
        }

        void UpdateHeiDaggerWires(HeiLoadoutView hv, Entry e)
        {
            if (hv.DaggerPool.Count == 0) return;
            bool casterVisible = e?.Transform != null && !e.HiddenByFog && !e.MeshHidden;
            Vector3 handPos = casterVisible
                ? (hv.HandBone != null ? hv.HandBone.position : HitPos(e, 1.05f))
                : Vector3.zero;
            var cam = Camera.main;
            for (int i = 0; i < hv.DaggerPool.Count; i++)
            {
                var d = hv.DaggerPool[i];
                if (d == null || !d.Active) continue;
                UpdateHeiDaggerWire(d, casterVisible && d.ShowWire, handPos, i + 1, cam);
            }
        }

        static void UpdateHeiDaggerWire(HeiFlyingDagger dagger, bool showWire, Vector3 handPos, int seedIndex, Camera cam)
        {
            if (dagger.WireRoot == null || dagger.WireTubeMesh == null) return;
            Vector3 tailPos = dagger.LastWorldPos - dagger.LastForward * 0.24f;
            Vector3 startPos = showWire ? handPos : tailPos - dagger.LastForward * 2.2f;
            Vector3 seg = tailPos - startPos;
            float len = seg.magnitude;
            if (len < 0.20f)
            {
                if (dagger.WireRoot.activeSelf) dagger.WireRoot.SetActive(false);
                return;
            }

            if (!dagger.WireRoot.activeSelf) dagger.WireRoot.SetActive(true);
            Vector3 dir = seg / len;
            Vector3 perpA = Vector3.Cross(dir, Vector3.up);
            if (perpA.sqrMagnitude < 1e-4f) perpA = Vector3.right;
            else perpA.Normalize();

            var spine = dagger.WireSpine;
            int rows = spine.Length;
            float sag = Mathf.Min(0.14f, len * 0.018f);
            float whipPhase = dagger.Phase * 44f + seedIndex * 2.7f;
            for (int i = 0; i < rows; i++)
            {
                float f = (float)i / (rows - 1);
                float env = Mathf.Sin(f * Mathf.PI);
                float whip = Mathf.Sin(f * Mathf.PI * 2.5f - whipPhase) * 0.020f * env;
                spine[i] = Vector3.Lerp(startPos, tailPos, f) - Vector3.up * (sag * env) + perpA * whip;
            }
            FillHeiSteelTubeMesh(dagger.WireTubeMesh, spine, dagger.WireVerts, dagger.WireNormals, dir, perpA, 0.022f, 0.017f);

            Vector3 camPos = cam != null ? cam.transform.position : tailPos + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            int tick = Mathf.FloorToInt(dagger.Phase * 30f) + seedIndex * 7;

            float arcMul = dagger.Boosted ? 1.35f : 1f;
            float arcWidthMul = dagger.Boosted ? 1.22f : 1f;
            float tipMul = dagger.Boosted ? 1.45f : 1f;
            if (dagger.WireArcFront != null)
            {
                if (len > 0.35f)
                {
                    PlaceElectricRibbon(dagger.WireArcFront, SampleSpine(spine, 0.35f), tailPos, 0.48f * arcWidthMul, camPos, pullTowardCam: 0.11f, lengthPad: 1.18f);
                    ApplyElectricBlock(dagger.WireArcFront, 2f, 4f, (tick * 3 + 1) & 7, (tick & 1) != 0, 1.65f * arcMul, HeiElecArcOuter, HeiElecArcCore);
                }
                else dagger.WireArcFront.Renderer.enabled = false;
            }
            if (dagger.WireArcBack != null)
            {
                if (len > 1.35f)
                {
                    PlaceElectricRibbon(dagger.WireArcBack, spine[0], SampleSpine(spine, 0.65f), 0.38f * arcWidthMul, camPos, pullTowardCam: 0.10f, lengthPad: 1.16f);
                    ApplyElectricBlock(dagger.WireArcBack, 2f, 4f, (tick * 5 + 4) & 7, (tick & 1) == 0, 1.25f * arcMul, HeiElecArcOuter, HeiElecArcCore);
                }
                else dagger.WireArcBack.Renderer.enabled = false;
            }
            if (dagger.TipSpark != null)
            {
                PlaceElectricCard(dagger.TipSpark, dagger.LastWorldPos + dagger.LastForward * 0.08f, 0.48f * tipMul, camPos, camRot, (tick * 73) % 360, pullTowardCam: 0.12f);
                ApplyElectricBlock(dagger.TipSpark, 2f, 2f, tick & 3, false, 1.35f * tipMul, HeiElecBoltOuter, HeiElecBoltCore);
            }
        }
    }
}
