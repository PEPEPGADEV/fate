using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal enum BillyTrailStyle : byte
        {
            Normal = 0,
            Empowered = 1,
            Pellet = 2,
            PelletEmpowered = 3,
            HeavySlug = 4,
            HeavySlugEmpowered = 5,
            Highnoon = 6,
            HighnoonEmpowered = 7,
            Thunderer = 8,
        }

        readonly struct BillyTrailSpec
        {
            public readonly float EmpMix, ThunderMix;
            public readonly float SmokeLife, TracerLife;
            public readonly float SmokeStartHW, SmokeEndHW, TracerHW;
            public readonly float SmokeDensity, HeatScale, HelixStrength;
            public readonly float Buoyancy, CurlAmp;
            public readonly float MuzzleConeRad, MidConeSpacing, MidConeRad, ConeLife;
            public readonly float EmberSpacing, EmberSpeedScale;
            public readonly int MuzzleEmbers;

            public BillyTrailSpec(
                float empMix, float thunderMix,
                float smokeLife, float tracerLife,
                float smokeStartHW, float smokeEndHW, float tracerHW,
                float smokeDensity, float heatScale, float helixStrength,
                float buoyancy, float curlAmp,
                float muzzleConeRad, float midConeSpacing, float midConeRad, float coneLife,
                float emberSpacing, float emberSpeedScale, int muzzleEmbers)
            {
                EmpMix = empMix; ThunderMix = thunderMix;
                SmokeLife = smokeLife; TracerLife = tracerLife;
                SmokeStartHW = smokeStartHW; SmokeEndHW = smokeEndHW; TracerHW = tracerHW;
                SmokeDensity = smokeDensity; HeatScale = heatScale; HelixStrength = helixStrength;
                Buoyancy = buoyancy; CurlAmp = curlAmp;
                MuzzleConeRad = muzzleConeRad; MidConeSpacing = midConeSpacing;
                MidConeRad = midConeRad; ConeLife = coneLife;
                EmberSpacing = emberSpacing; EmberSpeedScale = emberSpeedScale;
                MuzzleEmbers = muzzleEmbers;
            }
        }

        static readonly BillyTrailSpec[] BillyTrailSpecs =
        {
            // 0: Normal (basic attack, Q normal + ricochet) — Colt cordite gunsmoke + golden tracer needle
            new BillyTrailSpec(0f, 0f, 0.58f, 0.140f, 0.095f, 0.37f, 0.165f, 1.04f, 1.12f, 0.48f, 0.32f, 0.115f, 0.19f, 0.0f, 0.00f, 0.12f, 1.25f, 1.00f, 2),
            // 1: Empowered (Q D, E 3-bullet fan) — incandescent incendiary + charred cordite + sparks
            new BillyTrailSpec(1f, 0f, 0.66f, 0.170f, 0.115f, 0.44f, 0.220f, 1.14f, 1.28f, 0.84f, 0.36f, 0.130f, 0.25f, 7.0f, 0.29f, 0.15f, 0.68f, 1.15f, 4),
            // 2: Pellet (W normal 6-pellet spread) — slim crisp western rays so 6 pellets read cleanly
            new BillyTrailSpec(0f, 0f, 0.42f, 0.115f, 0.075f, 0.26f, 0.128f, 0.84f, 1.02f, 0.34f, 0.24f, 0.080f, 0.14f, 0.0f, 0.00f, 0.10f, 1.55f, 0.90f, 1),
            // 3: PelletEmpowered (W D-empowered 6-pellet spread)
            new BillyTrailSpec(1f, 0f, 0.48f, 0.140f, 0.092f, 0.32f, 0.165f, 0.96f, 1.20f, 0.66f, 0.28f, 0.095f, 0.18f, 0.0f, 0.00f, 0.12f, 0.95f, 1.05f, 2),
            // 4: HeavySlug (W normal primary breakable heavy round) — cannon cordite smoke + aerodynamic Mach cones
            new BillyTrailSpec(0f, 0f, 0.72f, 0.170f, 0.145f, 0.50f, 0.245f, 1.24f, 1.18f, 0.84f, 0.42f, 0.150f, 0.29f, 4.0f, 0.34f, 0.17f, 0.72f, 0.85f, 4),
            // 5: HeavySlugEmpowered (W D-empowered primary heavy round)
            new BillyTrailSpec(1f, 0f, 0.78f, 0.195f, 0.165f, 0.56f, 0.285f, 1.32f, 1.34f, 0.94f, 0.46f, 0.165f, 0.34f, 3.8f, 0.38f, 0.19f, 0.50f, 0.95f, 5),
            // 6: Highnoon (R normal standoff tracer) — iconic blazing standoff line + billowing smoke
            new BillyTrailSpec(0f, 0f, 0.82f, 0.210f, 0.115f, 0.44f, 0.205f, 1.16f, 1.26f, 0.65f, 0.38f, 0.135f, 0.30f, 5.4f, 0.34f, 0.18f, 0.85f, 1.20f, 4),
            // 7: HighnoonEmpowered (R D-empowered standoff tracer)
            new BillyTrailSpec(1f, 0f, 0.88f, 0.235f, 0.135f, 0.50f, 0.245f, 1.26f, 1.40f, 0.90f, 0.42f, 0.150f, 0.35f, 5.0f, 0.39f, 0.20f, 0.60f, 1.30f, 5),
            // 8: Thunderer (T ambush 3-shot Noble Phantasm) — supersonic arc-cyan + ionized mist + Mach vapor cones
            new BillyTrailSpec(0f, 1f, 0.82f, 0.220f, 0.135f, 0.47f, 0.245f, 1.20f, 1.40f, 0.98f, 0.36f, 0.145f, 0.34f, 4.0f, 0.39f, 0.19f, 0.55f, 1.35f, 5),
        };

        struct BillyTrailNode
        {
            public Vector3 Pos;
            public Vector3 CurlAxis;
            public float Age;
            public float ArcDist;
        }

        sealed class BillyBulletTrail
        {
            public readonly List<BillyTrailNode> Nodes = new List<BillyTrailNode>(48);
            public BillyTrailStyle Style;
            public int ClockUnitId = -1;
            public float ClockMultiplier = 1f;
            public float SlowScale = 1f;
            public float Seed;
            public float Scale = 1f;
            public float NextRingDist;
            public float NextEmberDist;
            public Vector3 HeadPos;
            public Vector3 LastDir = Vector3.forward;
            public float HeadSpin;
            public bool Live, SelfDriven, Hidden, SpawnedMuzzle, ShowBulletModel = true;
            public Vector3 SweepStart, SweepEnd;
            public float SweepElapsed, SweepDuration;
        }

        struct BillyMachRing
        {
            public Vector3 Pos, Dir, Right, Up;
            public float Age, Life, StartRadius, EndRadius;
            public float EmpMix, ThunderMix, Intensity, Alpha, Seed;
            public int ClockUnitId;
            public float ClockMultiplier;
        }

        struct BillySlipstreamEmber
        {
            public Vector3 Pos, Vel;
            public float Age, Life, Length, HalfWidth;
            public float EmpMix, ThunderMix, Intensity, Seed;
            public int ClockUnitId;
            public float ClockMultiplier;
        }

        const int MaxBillyTrails = 96;
        const int MaxBillyMachRings = 160;
        const int MaxBillyEmbers = 360;
        const int BillyMachConeSides = 16;
        const float BillyTrailSubdivStep = 0.42f;
        const float BillyTrailMinStep = 0.05f;
        const float BillyTrailTeleportDistSq = 120f;

        readonly List<BillyBulletTrail> billyTrails = new List<BillyBulletTrail>(32);
        readonly Stack<BillyBulletTrail> billyTrailPool = new Stack<BillyBulletTrail>(32);
        readonly List<BillyMachRing> billyMachRings = new List<BillyMachRing>(64);
        readonly List<BillySlipstreamEmber> billyEmbers = new List<BillySlipstreamEmber>(128);

        [System.NonSerialized] GameObject billyTrailRoot;
        [System.NonSerialized] Mesh billySmokeMesh, billyTracerMesh, billyRingMesh, billySparkMesh;
        [System.NonSerialized] MeshRenderer billySmokeMr, billyTracerMr, billyRingAlphaMr, billyRingAddMr, billySparkMr;
        float billyTrailPhase;
        int billyTrailSeedCounter = 1;

        static Texture2D billyNoiseTex;
        static Material billySmokeMat, billyTracerMat, billyRingAlphaMat, billyRingAddMat, billySparkMat;
        static readonly int BillyNoiseTexId = Shader.PropertyToID("_NoiseTex");
        static readonly int BillyPhaseId = Shader.PropertyToID("_Phase");
        static readonly int BillyIntensityId = Shader.PropertyToID("_Intensity");
        static readonly int BillyAlphaId = Shader.PropertyToID("_Alpha");
        static readonly int BillyModeId = Shader.PropertyToID("_Mode");
        static readonly int BillySrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int BillyDstBlendId = Shader.PropertyToID("_DstBlend");

        static readonly List<BillyTrailNode> btSpineBuf = new List<BillyTrailNode>(96);
        static readonly List<Vector3> btSmokeVerts = new List<Vector3>(1024);
        static readonly List<Vector4> btSmokeUv0 = new List<Vector4>(1024);
        static readonly List<Vector4> btSmokeUv1 = new List<Vector4>(1024);
        static readonly List<Color> btSmokeCols = new List<Color>(1024);
        static readonly List<int> btSmokeTris = new List<int>(3072);

        static readonly List<Vector3> btTracerVerts = new List<Vector3>(1024);
        static readonly List<Vector4> btTracerUv0 = new List<Vector4>(1024);
        static readonly List<Vector4> btTracerUv1 = new List<Vector4>(1024);
        static readonly List<Color> btTracerCols = new List<Color>(1024);
        static readonly List<int> btTracerTris = new List<int>(3072);

        static readonly List<Vector3> btRingVerts = new List<Vector3>(512);
        static readonly List<Vector3> btRingNormals = new List<Vector3>(512);
        static readonly List<Vector4> btRingUv0 = new List<Vector4>(512);
        static readonly List<Color> btRingCols = new List<Color>(512);
        static readonly List<int> btRingTris = new List<int>(1024);

        static readonly List<Vector3> btSparkVerts = new List<Vector3>(512);
        static readonly List<Vector4> btSparkUv0 = new List<Vector4>(512);
        static readonly List<Color> btSparkCols = new List<Color>(512);
        static readonly List<int> btSparkTris = new List<int>(768);

        static void EnsureBillyBulletTrailAssets()
        {
            EnsureBillyBulletAssets();
            if (billySmokeMat != null && billyNoiseTex != null) return;
            var refMat = Resources.Load<Material>("Vfx/BillyBulletTrailRef");
            var sh = (refMat != null && refMat.shader != null) ? refMat.shader : Shader.Find("Fbt/BillyBulletTrail");
            if (sh == null) return;

            if (billyNoiseTex == null) billyNoiseTex = BuildBillyBallisticNoiseTexture(128);
            if (billySmokeMat == null) billySmokeMat = MakeBillyTrailMat(sh, "BillyTrailSmoke", 3049, 0f, "_BILLY_SMOKE", false, 1.0f, 1.0f);
            if (billyRingAlphaMat == null) billyRingAlphaMat = MakeBillyTrailMat(sh, "BillyTrailRingAlpha", 3050, 2f, "_BILLY_RING", false, 1.0f, 1.0f);
            if (billyTracerMat == null) billyTracerMat = MakeBillyTrailMat(sh, "BillyTrailTracer", 3052, 1f, "_BILLY_TRACER", true, 1.12f, 1.0f);
            if (billyRingAddMat == null) billyRingAddMat = MakeBillyTrailMat(sh, "BillyTrailRingAdd", 3053, 2f, "_BILLY_RING", true, 1.00f, 1.0f);
            if (billySparkMat == null) billySparkMat = MakeBillyTrailMat(sh, "BillyTrailSpark", 3054, 3f, "_BILLY_SPARK", true, 1.24f, 1.0f);
        }

        static Material MakeBillyTrailMat(Shader sh, string name, int queue, float mode, string keyword, bool additive, float intensity, float alpha)
        {
            var m = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
            m.SetTexture(BillyNoiseTexId, billyNoiseTex);
            m.SetFloat(BillyModeId, mode);
            m.EnableKeyword(keyword);
            m.SetFloat(BillySrcBlendId, (float)BlendMode.SrcAlpha);
            m.SetFloat(BillyDstBlendId, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat(BillyIntensityId, intensity);
            m.SetFloat(BillyAlphaId, alpha);
            return m;
        }

        static void DisposeBillyBulletTrailAssets()
        {
            DisposeBillyBulletAssets();
            DestroyRuntimeObj(ref billySmokeMat);
            DestroyRuntimeObj(ref billyTracerMat);
            DestroyRuntimeObj(ref billyRingAlphaMat);
            DestroyRuntimeObj(ref billyRingAddMat);
            DestroyRuntimeObj(ref billySparkMat);
            DestroyRuntimeObj(ref billyNoiseTex);
        }

        void EnsureBillyTrailRenderers()
        {
            EnsureBillyBulletTrailAssets();
            if (billySmokeMat == null || billyTrailRoot != null) return;

            billyTrailRoot = new GameObject("BillyBulletTrails");
            billyTrailRoot.transform.SetParent(transform, false);
            billyTrailRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            billySmokeMesh = CreateDynamicBillyMesh("BillyTrailSmokeMesh");
            billyTracerMesh = CreateDynamicBillyMesh("BillyTrailTracerMesh");
            billyRingMesh = CreateDynamicBillyMesh("BillyTrailRingMesh");
            billySparkMesh = CreateDynamicBillyMesh("BillyTrailSparkMesh");

            EnsureBillyBulletRenderer(billyTrailRoot.transform);
            billySmokeMr = CreateBillyTrailRenderer(billyTrailRoot.transform, "SmokePass", billySmokeMesh, billySmokeMat);
            billyRingAlphaMr = CreateBillyTrailRenderer(billyTrailRoot.transform, "RingAlphaPass", billyRingMesh, billyRingAlphaMat);
            billyTracerMr = CreateBillyTrailRenderer(billyTrailRoot.transform, "TracerPass", billyTracerMesh, billyTracerMat);
            billyRingAddMr = CreateBillyTrailRenderer(billyTrailRoot.transform, "RingAddPass", billyRingMesh, billyRingAddMat);
            billySparkMr = CreateBillyTrailRenderer(billyTrailRoot.transform, "SparkPass", billySparkMesh, billySparkMat);
            billyTrailRoot.SetActive(false);
        }

        static Mesh CreateDynamicBillyMesh(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.MarkDynamic();
            return m;
        }

        static MeshRenderer CreateBillyTrailRenderer(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            mr.allowOcclusionWhenDynamic = false;
            return mr;
        }

        void DestroyBillyTrailRenderers()
        {
            DestroyBillyBulletRenderer();
            DestroyRuntimeObj(ref billySmokeMesh);
            DestroyRuntimeObj(ref billyTracerMesh);
            DestroyRuntimeObj(ref billyRingMesh);
            DestroyRuntimeObj(ref billySparkMesh);
            if (billyTrailRoot != null)
            {
                if (Application.isPlaying) Destroy(billyTrailRoot);
                else DestroyImmediate(billyTrailRoot);
                billyTrailRoot = null;
            }
            billySmokeMr = billyTracerMr = billyRingAlphaMr = billyRingAddMr = billySparkMr = null;
        }

        void ClearBillyBulletTrails()
        {
            for (int i = 0; i < billyTrails.Count; i++)
            {
                billyTrails[i].Nodes.Clear();
                billyTrailPool.Push(billyTrails[i]);
            }
            billyTrails.Clear();
            billyMachRings.Clear();
            billyEmbers.Clear();
            ClearBillyBulletMesh();
            if (billySmokeMesh != null) billySmokeMesh.Clear(false);
            if (billyTracerMesh != null) billyTracerMesh.Clear(false);
            if (billyRingMesh != null) billyRingMesh.Clear(false);
            if (billySparkMesh != null) billySparkMesh.Clear(false);
            if (billyTrailRoot != null && billyTrailRoot.activeSelf) billyTrailRoot.SetActive(false);
        }

        BillyBulletTrail StartBillyBulletTrail(
            BillyTrailStyle style, Vector3 startPos, Vector3 initDir, int ownerId, float clockMultiplier,
            float scale, bool hidden, bool selfDriven = false, Vector3 sweepEnd = default, float sweepDuration = 0f,
            bool showBulletModel = true, float slowScale = 1f)
        {
            EnsureBillyTrailRenderers();
            if (billyTrailRoot == null) return null;

            if (billyTrails.Count >= MaxBillyTrails)
            {
                var dropped = billyTrails[0];
                dropped.Nodes.Clear();
                billyTrailPool.Push(dropped);
                billyTrails.RemoveAt(0);
            }

            var trail = billyTrailPool.Count > 0 ? billyTrailPool.Pop() : new BillyBulletTrail();
            trail.Nodes.Clear();
            trail.Style = style;
            trail.ClockUnitId = ownerId;
            trail.ClockMultiplier = Mathf.Max(0.01f, clockMultiplier);
            trail.SlowScale = Mathf.Clamp(slowScale, 0.02f, 1f);
            trail.Seed = ((billyTrailSeedCounter++ * 0.61803399f) % 1f);
            trail.Scale = Mathf.Clamp(scale, 0.5f, 1.8f);
            trail.HeadPos = startPos;
            trail.LastDir = initDir.sqrMagnitude > 1e-6f ? initDir.normalized : Vector3.forward;
            trail.HeadSpin = trail.Seed * Mathf.PI * 2f;
            trail.Live = true;
            trail.SelfDriven = selfDriven;
            trail.Hidden = hidden;
            trail.ShowBulletModel = showBulletModel;
            trail.SweepStart = startPos;
            trail.SweepEnd = sweepEnd;
            trail.SweepElapsed = 0f;
            trail.SweepDuration = Mathf.Max(0.04f, sweepDuration);
            trail.SpawnedMuzzle = false;

            ref readonly var spec = ref BillyTrailSpecs[(int)style];
            trail.NextRingDist = spec.MidConeSpacing > 0f ? Mathf.Max(1.6f, spec.MidConeSpacing * 0.72f) : float.PositiveInfinity;
            trail.NextEmberDist = spec.EmberSpacing > 0f ? spec.EmberSpacing * 0.45f : float.PositiveInfinity;

            if (!hidden)
            {
                AddBillyTrailRootNode(trail, startPos, trail.LastDir);
                if (selfDriven)
                {
                    float initialLead = Mathf.Min(0.45f, Vector3.Distance(startPos, sweepEnd) * 0.25f);
                    if (initialLead > 0.05f)
                    {
                        Vector3 leadPos = startPos + trail.LastDir * initialLead;
                        trail.HeadPos = leadPos;
                        AdvanceBillyTrailTo(trail, leadPos, 0f, spawnMuzzleIfNeeded: true);
                    }
                    else
                    {
                        TrySpawnBillyMuzzleEffects(trail, startPos, trail.LastDir);
                    }
                }
                else
                {
                    TrySpawnBillyMuzzleEffects(trail, startPos, trail.LastDir);
                }
            }

            billyTrails.Add(trail);
            return trail;
        }

        void SpawnBillyTracerTrail(int ownerId, Vector3 gunPos, Vector3 hitPos, bool empowered, bool showBulletModel = true)
        {
            Vector3 delta = hitPos - gunPos;
            float dist = delta.magnitude;
            if (dist <= 0.12f) return;
            var style = empowered ? BillyTrailStyle.HighnoonEmpowered : BillyTrailStyle.Highnoon;
            float sweepDuration = Mathf.Clamp(dist / 90f, 0.065f, 0.22f);
            StartBillyBulletTrail(style, gunPos, delta / dist, ownerId, 1f, 1f, hidden: false,
                selfDriven: true, sweepEnd: hitPos, sweepDuration: sweepDuration, showBulletModel: showBulletModel);
        }

        void UpdateBillyBulletTrail(BillyBulletTrail trail, Vector3 worldPos, Vector3 velWorld, float clockMultiplier, bool hidden, float slowScale = 1f)
        {
            if (trail == null) return;
            trail.ClockMultiplier = Mathf.Max(0.01f, clockMultiplier);
            trail.SlowScale = Mathf.Clamp(slowScale, 0.02f, 1f);
            trail.HeadPos = worldPos;
            if (velWorld.sqrMagnitude > 1e-6f) trail.LastDir = velWorld.normalized;

            if (hidden)
            {
                if (!trail.Hidden && trail.Nodes.Count > 0)
                {
                    trail.Live = false;
                    trail.ClockMultiplier = 1f;
                }
                trail.Hidden = true;
                return;
            }

            if (trail.Hidden)
            {
                trail.Hidden = false;
                if (!trail.Live) return;
                if (trail.Nodes.Count == 0)
                    AddBillyTrailRootNode(trail, worldPos, trail.LastDir);
            }

            if (!trail.Live || trail.SelfDriven) return;

            float dt = wasWorldPaused ? 0f : Mathf.Min(frameDt, 0.05f) * ResolveUnitClock(trail.ClockUnitId) * trail.ClockMultiplier;
            AdvanceBillyTrailTo(trail, worldPos, dt, spawnMuzzleIfNeeded: true);
            if (velWorld.sqrMagnitude > 1e-6f) trail.LastDir = velWorld.normalized;
        }

        void DetachBillyBulletTrail(BillyBulletTrail trail, bool completeSelfDriven = false, Vector3? finalPos = null)
        {
            if (trail == null) return;
            if (finalPos.HasValue && trail.Live && !trail.Hidden && !trail.SelfDriven)
            {
                float dt = wasWorldPaused ? 0f : Mathf.Min(frameDt, 0.05f) * ResolveUnitClock(trail.ClockUnitId) * trail.ClockMultiplier;
                AdvanceBillyTrailTo(trail, finalPos.Value, dt * 0.5f, spawnMuzzleIfNeeded: true);
            }
            if (completeSelfDriven && trail.SelfDriven && trail.Live && !trail.Hidden) return;
            trail.Live = false;
            trail.SelfDriven = false;
            trail.ClockMultiplier = 1f;
            trail.SlowScale = 1f;
        }

        static Vector3 ComputeCurlAxis(Vector3 dir, float seed)
        {
            Vector3 refUp = Mathf.Abs(dir.y) > 0.92f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(refUp, dir);
            right = right.sqrMagnitude < 1e-6f ? Vector3.right : right.normalized;
            Vector3 up = Vector3.Cross(dir, right).normalized;
            float ang = seed * Mathf.PI * 2f;
            return (right * Mathf.Cos(ang) + up * Mathf.Sin(ang)).normalized;
        }

        void AddBillyTrailRootNode(BillyBulletTrail trail, Vector3 pos, Vector3 dir)
        {
            trail.Nodes.Add(new BillyTrailNode { Pos = pos, CurlAxis = ComputeCurlAxis(dir, trail.Seed), Age = 0f, ArcDist = 0f });
        }

        void TrySpawnBillyMuzzleEffects(BillyBulletTrail trail, Vector3 pos, Vector3 dir)
        {
            if (trail.SpawnedMuzzle || trail.Hidden) return;
            trail.SpawnedMuzzle = true;
            ref readonly var spec = ref BillyTrailSpecs[(int)trail.Style];

            // Subtle short-lived muzzle pressure wave expanding gently off the revolver barrel
            if (spec.MuzzleConeRad > 0.01f)
            {
                SpawnBillyMachRing(pos + dir * 0.30f, dir, spec.MuzzleConeRad * trail.Scale, spec.ConeLife * 0.78f,
                    spec.EmpMix, spec.ThunderMix, spec.HeatScale * 0.85f, 0.62f, trail.ClockUnitId, trail.ClockMultiplier);
            }

            // Initial hot gunpowder ember spray bursting forward-cone out of the barrel
            for (int i = 0; i < spec.MuzzleEmbers; i++)
                SpawnBillySlipstreamEmber(pos + dir * Random.Range(0.10f, 0.42f), dir, in spec, trail.Scale,
                    trail.ClockUnitId, trail.ClockMultiplier, forwardMuzzleBurst: true);
        }

        void AdvanceBillyTrailTo(BillyBulletTrail trail, Vector3 newPos, float segDt, bool spawnMuzzleIfNeeded)
        {
            var nodes = trail.Nodes;
            if (nodes.Count == 0)
            {
                trail.HeadPos = newPos;
                AddBillyTrailRootNode(trail, newPos, trail.LastDir);
                if (spawnMuzzleIfNeeded) TrySpawnBillyMuzzleEffects(trail, newPos, trail.LastDir);
                return;
            }

            var last = nodes[nodes.Count - 1];
            Vector3 delta = newPos - last.Pos;
            float distSq = delta.sqrMagnitude;
            if (distSq > BillyTrailTeleportDistSq) { trail.Live = false; return; }
            trail.HeadPos = newPos;
            if (distSq < 1e-6f) return;

            float dist = Mathf.Sqrt(distSq);
            Vector3 segDir = delta / dist;
            trail.LastDir = segDir;

            if (spawnMuzzleIfNeeded && !trail.SpawnedMuzzle)
                TrySpawnBillyMuzzleEffects(trail, nodes[0].Pos, segDir);

            ref readonly var spec = ref BillyTrailSpecs[(int)trail.Style];

            // Keep slow-motion trails (e.g. Metal Bat 0.12x slow) from collapsing to 1 node at high FPS:
            // measure step spacing against the previous committed anchor instead of overwriting the sole node.
            if (nodes.Count >= 2 && Vector3.Distance(nodes[nodes.Count - 2].Pos, newPos) < BillyTrailMinStep)
            {
                var prev = nodes[nodes.Count - 2];
                last.Pos = newPos;
                last.Age = 0f;
                last.ArcDist = prev.ArcDist + Vector3.Distance(prev.Pos, newPos);
                nodes[nodes.Count - 1] = last;
                return;
            }

            float startArc = last.ArcDist;
            float endArc = startArc + dist;

            while (trail.NextRingDist <= endArc && spec.MidConeSpacing > 0f)
            {
                float frac = Mathf.Clamp01((trail.NextRingDist - startArc) / dist);
                Vector3 ringPos = Vector3.Lerp(last.Pos, newPos, frac);
                SpawnBillyMachRing(ringPos, segDir, spec.MidConeRad * trail.Scale, spec.ConeLife,
                    spec.EmpMix, spec.ThunderMix, spec.HeatScale * 0.92f, 0.78f, trail.ClockUnitId, trail.ClockMultiplier);
                trail.NextRingDist += spec.MidConeSpacing;
            }

            while (trail.NextEmberDist <= endArc && spec.EmberSpacing > 0f)
            {
                float frac = Mathf.Clamp01((trail.NextEmberDist - startArc) / dist);
                Vector3 emberPos = Vector3.Lerp(last.Pos, newPos, frac);
                SpawnBillySlipstreamEmber(emberPos, segDir, in spec, trail.Scale, trail.ClockUnitId, trail.ClockMultiplier, forwardMuzzleBurst: false);
                trail.NextEmberDist += spec.EmberSpacing * Random.Range(0.70f, 1.30f);
            }

            int subSteps = Mathf.Clamp(Mathf.CeilToInt(dist / BillyTrailSubdivStep), 1, 14);
            Vector3 curlAxis = ComputeCurlAxis(segDir, trail.Seed + endArc * 0.13f);
            float invSteps = 1f / subSteps;
            for (int k = 1; k <= subSteps; k++)
            {
                float f = k * invSteps;
                nodes.Add(new BillyTrailNode
                {
                    Pos = k == subSteps ? newPos : Vector3.Lerp(last.Pos, newPos, f),
                    CurlAxis = curlAxis,
                    Age = segDt * (1f - f),
                    ArcDist = startArc + dist * f,
                });
            }
        }

        void SpawnBillyMachRing(
            Vector3 pos, Vector3 dir, float endRadius, float life,
            float empMix, float thunderMix, float intensity, float alpha, int ownerId, float clockMult)
        {
            if (billyMachRings.Count >= MaxBillyMachRings) billyMachRings.RemoveAt(0);
            Vector3 fwd = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            Vector3 refUp = Mathf.Abs(fwd.y) > 0.92f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(refUp, fwd).normalized;
            Vector3 up = Vector3.Cross(fwd, right).normalized;
            billyMachRings.Add(new BillyMachRing
            {
                Pos = pos, Dir = fwd, Right = right, Up = up,
                Age = 0f, Life = life,
                StartRadius = endRadius * 0.42f, EndRadius = endRadius,
                EmpMix = empMix, ThunderMix = thunderMix,
                Intensity = intensity, Alpha = alpha, Seed = Random.value,
                ClockUnitId = ownerId, ClockMultiplier = clockMult,
            });
        }

        void SpawnBillySlipstreamEmber(
            Vector3 pos, Vector3 dir, in BillyTrailSpec spec, float scale,
            int ownerId, float clockMult, bool forwardMuzzleBurst)
        {
            if (billyEmbers.Count >= MaxBillyEmbers) billyEmbers.RemoveAt(0);
            Vector3 refUp = Mathf.Abs(dir.y) > 0.92f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(refUp, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right).normalized;

            float rad = Random.Range(0.02f, 0.085f) * scale;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector3 radialDir = right * Mathf.Cos(ang) + up * Mathf.Sin(ang);

            Vector3 vel;
            if (forwardMuzzleBurst)
            {
                float fwdSpd = Random.Range(6.5f, 13.5f) * spec.EmberSpeedScale;
                float latSpd = Random.Range(1.2f, 3.2f);
                vel = dir * fwdSpd + radialDir * latSpd + Vector3.up * Random.Range(-0.2f, 0.8f);
            }
            else
            {
                float backSpd = Random.Range(3.6f, 8.2f) * spec.EmberSpeedScale;
                float latSpd = Random.Range(0.35f, 1.35f);
                vel = -dir * backSpd + radialDir * latSpd + Vector3.up * Random.Range(-0.25f, 0.55f);
            }

            billyEmbers.Add(new BillySlipstreamEmber
            {
                Pos = pos + radialDir * rad, Vel = vel,
                Age = 0f, Life = Random.Range(0.14f, 0.28f),
                Length = Random.Range(0.28f, 0.60f) * scale,
                HalfWidth = Random.Range(0.017f, 0.033f) * scale,
                EmpMix = spec.EmpMix, ThunderMix = spec.ThunderMix,
                Intensity = spec.HeatScale * Random.Range(0.95f, 1.35f),
                Seed = Random.value, ClockUnitId = ownerId, ClockMultiplier = clockMult,
            });
        }

        void StepBillyBulletTrails(bool worldPaused)
        {
            if (billyTrails.Count == 0 && billyMachRings.Count == 0 && billyEmbers.Count == 0)
            {
                if (billyTrailRoot != null && billyTrailRoot.activeSelf) billyTrailRoot.SetActive(false);
                return;
            }
            if (billyTrailRoot == null) return;

            float baseDt = worldPaused ? 0f : Mathf.Min(frameDt, 0.05f);
            if (baseDt > 0f) billyTrailPhase += baseDt * Mathf.Max(0f, ViewClock.GlobalTimeScale);

            for (int i = billyTrails.Count - 1; i >= 0; i--)
            {
                var tr = billyTrails[i];
                float dt = baseDt > 0f ? baseDt * ResolveUnitClock(tr.ClockUnitId) * tr.ClockMultiplier : 0f;
                ref readonly var spec = ref BillyTrailSpecs[(int)tr.Style];

                if (dt > 0f)
                {
                    if (tr.Live)
                        tr.HeadSpin += BillyBulletBodySpecs[(int)tr.Style].SpinRate * dt;
                    AgeBillyTrailNodes(tr.Nodes, dt, spec.SmokeLife);
                    if (tr.SelfDriven && tr.Live && !tr.Hidden)
                    {
                        tr.SweepElapsed += dt;
                        float frac = Mathf.Clamp01(tr.SweepElapsed / tr.SweepDuration);
                        Vector3 nextPos = Vector3.Lerp(tr.SweepStart, tr.SweepEnd, frac);
                        tr.HeadPos = nextPos;
                        AdvanceBillyTrailTo(tr, nextPos, dt, spawnMuzzleIfNeeded: true);
                        if (frac >= 1f) { tr.Live = false; tr.SelfDriven = false; }
                    }
                }

                if (!tr.Live && tr.Nodes.Count < 2)
                {
                    tr.Nodes.Clear();
                    billyTrailPool.Push(tr);
                    billyTrails.RemoveAt(i);
                }
            }

            for (int i = billyMachRings.Count - 1; i >= 0; i--)
            {
                var r = billyMachRings[i];
                if (baseDt > 0f) r.Age += baseDt * ResolveUnitClock(r.ClockUnitId) * r.ClockMultiplier;
                if (r.Age >= r.Life) billyMachRings.RemoveAt(i);
                else billyMachRings[i] = r;
            }

            for (int i = billyEmbers.Count - 1; i >= 0; i--)
            {
                var em = billyEmbers[i];
                if (baseDt > 0f)
                {
                    float dt = baseDt * ResolveUnitClock(em.ClockUnitId) * em.ClockMultiplier;
                    em.Age += dt;
                    em.Pos += em.Vel * dt;
                    float drag = Mathf.Exp(-7.2f * dt);
                    em.Vel.x *= drag; em.Vel.z *= drag;
                    em.Vel.y = em.Vel.y * drag - 2.8f * dt;
                }
                if (em.Age >= em.Life) billyEmbers.RemoveAt(i);
                else billyEmbers[i] = em;
            }

            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : new Vector3(0f, 16f, -12f);
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;
            RebuildBillyTrailMeshes(camPos, camUp);
        }

        static void AgeBillyTrailNodes(List<BillyTrailNode> nodes, float dt, float smokeLife)
        {
            int count = nodes.Count;
            if (count == 0) return;

            for (int i = 0; i < count; i++) { var n = nodes[i]; n.Age += dt; nodes[i] = n; }

            int write = 0;
            for (int i = 0; i < count; i++)
            {
                var cur = nodes[i];
                if (cur.Age < smokeLife) { nodes[write++] = cur; continue; }
                if (i + 1 < count && nodes[i + 1].Age < smokeLife)
                {
                    var next = nodes[i + 1];
                    float span = cur.Age - next.Age;
                    float frac = span > 1e-5f ? Mathf.Clamp01((cur.Age - smokeLife) / span) : 1f;
                    cur.Pos = Vector3.Lerp(cur.Pos, next.Pos, frac);
                    cur.CurlAxis = Vector3.Lerp(cur.CurlAxis, next.CurlAxis, frac);
                    cur.ArcDist = Mathf.Lerp(cur.ArcDist, next.ArcDist, frac);
                    cur.Age = smokeLife;
                    nodes[write++] = cur;
                }
            }
            if (write < count) nodes.RemoveRange(write, count - write);
        }

        void RebuildBillyTrailMeshes(Vector3 camPos, Vector3 camUp)
        {
            btSmokeVerts.Clear(); btSmokeUv0.Clear(); btSmokeUv1.Clear(); btSmokeCols.Clear(); btSmokeTris.Clear();
            btTracerVerts.Clear(); btTracerUv0.Clear(); btTracerUv1.Clear(); btTracerCols.Clear(); btTracerTris.Clear();
            btRingVerts.Clear(); btRingNormals.Clear(); btRingUv0.Clear(); btRingCols.Clear(); btRingTris.Clear();
            btSparkVerts.Clear(); btSparkUv0.Clear(); btSparkCols.Clear(); btSparkTris.Clear();

            Vector3 sMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 sMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            Vector3 tMin = sMin, tMax = sMax, rMin = sMin, rMax = sMax, eMin = sMin, eMax = sMax;

            for (int i = 0; i < billyTrails.Count; i++)
            {
                if (billyTrails[i].Nodes.Count >= 2)
                    EmitBillyTrailRibbon(billyTrails[i], camPos, camUp, ref sMin, ref sMax, ref tMin, ref tMax);
            }
            for (int i = 0; i < billyMachRings.Count; i++) EmitBillyMachCone(billyMachRings[i], ref rMin, ref rMax);
            for (int i = 0; i < billyEmbers.Count; i++) EmitBillySlipstreamEmberQuad(billyEmbers[i], camPos, camUp, ref eMin, ref eMax);

            bool hasBullets = EmitBillyBulletsBatch(camPos, out var bMin, out var bMax);
            bool hasSmoke = btSmokeVerts.Count >= 4 && btSmokeTris.Count >= 6;
            bool hasTracer = btTracerVerts.Count >= 4 && btTracerTris.Count >= 6;
            bool hasRings = btRingVerts.Count >= 4 && btRingTris.Count >= 6;
            bool hasSparks = btSparkVerts.Count >= 4 && btSparkTris.Count >= 6;

            if (!hasBullets && !hasSmoke && !hasTracer && !hasRings && !hasSparks)
            {
                if (billyTrailRoot.activeSelf) billyTrailRoot.SetActive(false);
                return;
            }
            if (!billyTrailRoot.activeSelf) billyTrailRoot.SetActive(true);

            UploadBillyBulletMesh(hasBullets, bMin, bMax);
            UploadBillyRibbonMesh(billySmokeMesh, billySmokeMr, hasSmoke, btSmokeVerts, btSmokeUv0, btSmokeUv1, btSmokeCols, btSmokeTris, sMin, sMax);
            UploadBillyRibbonMesh(billyTracerMesh, billyTracerMr, hasTracer, btTracerVerts, btTracerUv0, btTracerUv1, btTracerCols, btTracerTris, tMin, tMax);
            UploadBillySimpleMesh(billyRingMesh, billyRingAlphaMr, billyRingAddMr, hasRings, btRingVerts, btRingNormals, btRingUv0, btRingCols, btRingTris, rMin, rMax);
            UploadBillySimpleMesh(billySparkMesh, billySparkMr, null, hasSparks, btSparkVerts, null, btSparkUv0, btSparkCols, btSparkTris, eMin, eMax);

            billySmokeMat.SetFloat(BillyPhaseId, billyTrailPhase);
            billyTracerMat.SetFloat(BillyPhaseId, billyTrailPhase);
            billyRingAlphaMat.SetFloat(BillyPhaseId, billyTrailPhase);
            billyRingAddMat.SetFloat(BillyPhaseId, billyTrailPhase);
            billySparkMat.SetFloat(BillyPhaseId, billyTrailPhase);
        }

        static void UploadBillyRibbonMesh(
            Mesh mesh, MeshRenderer mr, bool hasData,
            List<Vector3> verts, List<Vector4> uv0, List<Vector4> uv1, List<Color> cols, List<int> tris,
            Vector3 bMin, Vector3 bMax)
        {
            if (mr != null) mr.enabled = hasData;
            mesh.Clear(false);
            if (!hasData) return;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0, calculateBounds: false);
            mesh.bounds = new Bounds((bMin + bMax) * 0.5f, Vector3.Max(bMax - bMin, Vector3.zero) + new Vector3(1.2f, 1.2f, 1.2f));
        }

        static void UploadBillySimpleMesh(
            Mesh mesh, MeshRenderer mrA, MeshRenderer mrB, bool hasData,
            List<Vector3> verts, List<Vector3> normals, List<Vector4> uv0, List<Color> cols, List<int> tris,
            Vector3 bMin, Vector3 bMax)
        {
            if (mrA != null) mrA.enabled = hasData;
            if (mrB != null) mrB.enabled = hasData;
            mesh.Clear(false);
            if (!hasData) return;
            mesh.SetVertices(verts);
            if (normals != null && normals.Count == verts.Count) mesh.SetNormals(normals);
            mesh.SetUVs(0, uv0);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0, calculateBounds: false);
            mesh.bounds = new Bounds((bMin + bMax) * 0.5f, Vector3.Max(bMax - bMin, Vector3.zero) + new Vector3(1.2f, 1.2f, 1.2f));
        }

        static void EmitBillyTrailRibbon(
            BillyBulletTrail tr, Vector3 camPos, Vector3 camUp,
            ref Vector3 sMin, ref Vector3 sMax, ref Vector3 tMin, ref Vector3 tMax)
        {
            var nodes = tr.Nodes;
            int nCount = nodes.Count;
            btSpineBuf.Clear();
            btSpineBuf.Add(nodes[0]);

            for (int i = 0; i + 1 < nCount; i++)
            {
                var a = nodes[i];
                var b = nodes[i + 1];
                float dist = Vector3.Distance(a.Pos, b.Pos);
                if (dist <= 1e-4f) continue;

                Vector3 chordDir = (b.Pos - a.Pos) / dist;
                bool curved = false;
                if (i > 0)
                {
                    Vector3 prevSeg = a.Pos - nodes[i - 1].Pos;
                    if (prevSeg.sqrMagnitude > 1e-6f && Vector3.Dot(prevSeg.normalized, chordDir) < 0.996f) curved = true;
                }
                if (!curved && i + 2 < nCount)
                {
                    Vector3 nextSeg = nodes[i + 2].Pos - b.Pos;
                    if (nextSeg.sqrMagnitude > 1e-6f && Vector3.Dot(chordDir, nextSeg.normalized) < 0.996f) curved = true;
                }

                if (!curved) { btSpineBuf.Add(b); continue; }

                int steps = dist <= 0.55f ? 2 : 3;
                Vector3 m1 = ClampedTrailTangent(i > 0 ? nodes[i - 1].Pos : a.Pos, a.Pos, b.Pos);
                Vector3 m2 = ClampedTrailTangent(a.Pos, b.Pos, i + 2 < nCount ? nodes[i + 2].Pos : b.Pos);
                float invSteps = 1f / steps;
                for (int k = 1; k <= steps; k++)
                {
                    float f = k * invSteps;
                    btSpineBuf.Add(new BillyTrailNode
                    {
                        Pos = k == steps ? b.Pos : EvalHermite(a.Pos, m1, m2, b.Pos, f),
                        CurlAxis = Vector3.Lerp(a.CurlAxis, b.CurlAxis, f),
                        Age = Mathf.Lerp(a.Age, b.Age, f),
                        ArcDist = Mathf.Lerp(a.ArcDist, b.ArcDist, f),
                    });
                }
            }

            int spCount = btSpineBuf.Count;
            if (spCount < 2) return;

            ref readonly var spec = ref BillyTrailSpecs[(int)tr.Style];
            float invSmokeLife = 1f / Mathf.Max(0.05f, spec.SmokeLife);
            float invTracerLife = 1f / Mathf.Max(0.03f, spec.TracerLife);
            float minArc = btSpineBuf[0].ArcDist;
            float maxArc = btSpineBuf[spCount - 1].ArcDist;
            float totalLen = Mathf.Max(0.02f, maxArc - minArc);

            float tailFadeSpan = Mathf.Min(0.75f, totalLen * 0.35f);
            float headFadeSpan = Mathf.Min(tr.Live ? 0.22f : 0.40f, totalLen * 0.32f);
            float seed = tr.Seed, scale = tr.Scale;

            bool anyTracer = false;
            for (int k = 0; k < spCount; k++)
                if (btSpineBuf[k].Age < spec.TracerLife) { anyTracer = true; break; }

            int smokeBase = btSmokeVerts.Count;
            int tracerBase = btTracerVerts.Count;
            Vector3 prevSide = Vector3.right;
            bool hasPrevSide = false;

            for (int k = 0; k < spCount; k++)
            {
                var sp = btSpineBuf[k];
                Vector3 tan = k == 0 ? (btSpineBuf[1].Pos - sp.Pos)
                    : k == spCount - 1 ? (sp.Pos - btSpineBuf[k - 1].Pos)
                    : (btSpineBuf[k + 1].Pos - btSpineBuf[k - 1].Pos);
                tan = tan.sqrMagnitude < 1e-8f ? tr.LastDir : tan.normalized;

                Vector3 toCam = camPos - sp.Pos;
                toCam = toCam.sqrMagnitude < 1e-6f ? Vector3.up : toCam.normalized;

                Vector3 side = Vector3.Cross(tan, toCam);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(tan, camUp);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                side.Normalize();
                if (hasPrevSide && Vector3.Dot(side, prevSide) < 0f) side = -side;
                prevSide = side;
                hasPrevSide = true;

                float smokeAge = Mathf.Clamp01(sp.Age * invSmokeLife);
                float tracerAge = Mathf.Clamp01(sp.Age * invTracerLife);
                float distFromTail = Mathf.Max(0f, sp.ArcDist - minArc);
                float distFromHead = Mathf.Max(0f, maxArc - sp.ArcDist);

                float tailT = tailFadeSpan > 1e-4f ? Mathf.Clamp01(distFromTail / tailFadeSpan) : 1f;
                float tailSmooth = tailT * tailT * (3f - 2f * tailT);
                float headT = headFadeSpan > 1e-4f ? Mathf.Clamp01(distFromHead / headFadeSpan) : 1f;
                float headSmooth = headT * headT * (3f - 2f * headT);

                // Smoke ribbon: warm cordite buoyancy + dual-frequency organic drift + wider muzzle blast plume
                float driftAge = Mathf.Pow(smokeAge, 1.32f);
                float curlWave = Mathf.Sin(sp.ArcDist * 1.95f + seed * 6.28318f) * 0.65f
                               + Mathf.Sin(sp.ArcDist * 4.35f + seed * 14.13f) * 0.35f;
                Vector3 smokeCenter = sp.Pos
                    + Vector3.up * (spec.Buoyancy * sp.Age * (1f - 0.32f * smokeAge))
                    + sp.CurlAxis * (spec.CurlAmp * curlWave * driftAge);

                float smokeWidth = Mathf.Lerp(spec.SmokeStartHW, spec.SmokeEndHW, Mathf.Pow(smokeAge, 0.70f)) * scale
                    * Mathf.Lerp(0.45f, 1.0f, tailSmooth);
                smokeWidth *= 1f + 0.62f * Mathf.Exp(-sp.ArcDist * 1.15f) * (1f - 0.35f * smokeAge);

                Vector3 sv0 = smokeCenter - side * smokeWidth;
                Vector3 sv1 = smokeCenter + side * smokeWidth;
                sMin = Vector3.Min(sMin, Vector3.Min(sv0, sv1));
                sMax = Vector3.Max(sMax, Vector3.Max(sv0, sv1));

                float smokeEndFade = tailSmooth * (tr.Live ? Mathf.Lerp(0.32f, 1f, headSmooth) : headSmooth);
                var uv0L = new Vector4(smokeAge, 0f, tracerAge, distFromHead);
                var uv0R = new Vector4(smokeAge, 1f, tracerAge, distFromHead);
                var uv1 = new Vector4(sp.ArcDist, seed, sp.ArcDist, spec.HelixStrength);
                var sCol = new Color(spec.EmpMix, spec.ThunderMix, spec.SmokeDensity, smokeEndFade);

                btSmokeVerts.Add(sv0); btSmokeVerts.Add(sv1);
                btSmokeUv0.Add(uv0L);  btSmokeUv0.Add(uv0R);
                btSmokeUv1.Add(uv1);   btSmokeUv1.Add(uv1);
                btSmokeCols.Add(sCol); btSmokeCols.Add(sCol);

                if (k > 0)
                {
                    int pIdx = smokeBase + (k - 1) * 2, cIdx = smokeBase + k * 2;
                    btSmokeTris.Add(pIdx); btSmokeTris.Add(cIdx); btSmokeTris.Add(cIdx + 1);
                    btSmokeTris.Add(pIdx); btSmokeTris.Add(cIdx + 1); btSmokeTris.Add(pIdx + 1);
                }

                if (!anyTracer) continue;

                // Keep physical tracer canvas width smooth right up to the bullet head (no quad pinch distortion!);
                // spearhead nose taper is sculpted cleanly per-pixel in BillyBulletTrail.shader EvalTracer.
                float tracerWidth = spec.TracerHW * scale * Mathf.Lerp(1.0f, 0.55f, Mathf.Pow(tracerAge, 0.85f));
                Vector3 tv0 = sp.Pos - side * tracerWidth;
                Vector3 tv1 = sp.Pos + side * tracerWidth;
                tMin = Vector3.Min(tMin, Vector3.Min(tv0, tv1));
                tMax = Vector3.Max(tMax, Vector3.Max(tv0, tv1));

                float tracerEndFade = tailSmooth * (tr.Live ? Mathf.Lerp(0.75f, 1f, headSmooth) : headSmooth);
                var tCol = new Color(spec.EmpMix, spec.ThunderMix, spec.HeatScale, tracerEndFade);

                btTracerVerts.Add(tv0); btTracerVerts.Add(tv1);
                btTracerUv0.Add(uv0L);  btTracerUv0.Add(uv0R);
                btTracerUv1.Add(uv1);   btTracerUv1.Add(uv1);
                btTracerCols.Add(tCol); btTracerCols.Add(tCol);

                if (k > 0)
                {
                    int pIdx = tracerBase + (k - 1) * 2, cIdx = tracerBase + k * 2;
                    btTracerTris.Add(pIdx); btTracerTris.Add(cIdx); btTracerTris.Add(cIdx + 1);
                    btTracerTris.Add(pIdx); btTracerTris.Add(cIdx + 1); btTracerTris.Add(pIdx + 1);
                }
            }
        }

        static void EmitBillyMachCone(in BillyMachRing r, ref Vector3 bMin, ref Vector3 bMax)
        {
            float t = Mathf.Clamp01(r.Age / Mathf.Max(0.02f, r.Life));
            float easeOut = 1f - (1f - t) * (1f - t) * (1f - t);
            float rad = Mathf.Lerp(r.StartRadius, r.EndRadius, easeOut);

            // Sleek acute supersonic Mach condensation cone hugging the bullet nose and flaring backward
            float coneLen = rad * Mathf.Lerp(2.15f, 1.55f, easeOut);
            float frontRad = rad * Mathf.Lerp(0.055f, 0.16f, easeOut);
            float backRad = rad;
            float slopeRad = backRad - frontRad;

            Vector3 apex = r.Pos - r.Dir * (rad * 0.18f * easeOut);
            Vector3 frontCenter = apex + r.Dir * (coneLen * 0.12f);
            Vector3 backCenter = apex - r.Dir * (coneLen * 0.88f);

            int baseVert = btRingVerts.Count;
            var col = new Color(r.EmpMix, r.ThunderMix, r.Intensity, r.Alpha);
            float invSides = 1f / BillyMachConeSides;

            for (int s = 0; s <= BillyMachConeSides; s++)
            {
                float u = s * invSides;
                float ang = u * Mathf.PI * 2f;
                Vector3 radial = r.Right * Mathf.Cos(ang) + r.Up * Mathf.Sin(ang);
                Vector3 coneNormal = (radial * coneLen + r.Dir * slopeRad).normalized;

                Vector3 vf = frontCenter + radial * frontRad;
                Vector3 vb = backCenter + radial * backRad;
                bMin = Vector3.Min(bMin, Vector3.Min(vf, vb));
                bMax = Vector3.Max(bMax, Vector3.Max(vf, vb));

                btRingVerts.Add(vf);         btRingVerts.Add(vb);
                btRingNormals.Add(coneNormal); btRingNormals.Add(coneNormal);
                btRingUv0.Add(new Vector4(u, 0f, t, r.Seed));
                btRingUv0.Add(new Vector4(u, 1f, t, r.Seed));
                btRingCols.Add(col);         btRingCols.Add(col);

                if (s > 0)
                {
                    int p = baseVert + (s - 1) * 2, c = baseVert + s * 2;
                    btRingTris.Add(p); btRingTris.Add(p + 1); btRingTris.Add(c + 1);
                    btRingTris.Add(p); btRingTris.Add(c + 1); btRingTris.Add(c);
                }
            }
        }

        static void EmitBillySlipstreamEmberQuad(
            in BillySlipstreamEmber em, Vector3 camPos, Vector3 camUp, ref Vector3 bMin, ref Vector3 bMax)
        {
            float t = Mathf.Clamp01(em.Age / Mathf.Max(0.02f, em.Life));
            Vector3 dir = em.Vel.sqrMagnitude > 1e-5f ? em.Vel.normalized : Vector3.forward;
            Vector3 toCam = camPos - em.Pos;
            toCam = toCam.sqrMagnitude < 1e-6f ? Vector3.up : toCam.normalized;

            Vector3 side = Vector3.Cross(dir, toCam);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(dir, camUp);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();

            float len = em.Length * Mathf.Lerp(1.0f, 0.35f, t);
            float hw = em.HalfWidth * Mathf.Lerp(1.0f, 0.45f, t);
            Vector3 tailPos = em.Pos - dir * (len * 0.78f);
            Vector3 headPos = em.Pos + dir * (len * 0.22f);

            Vector3 v0 = tailPos - side * hw, v1 = headPos - side * hw;
            Vector3 v2 = headPos + side * hw, v3 = tailPos + side * hw;
            bMin = Vector3.Min(bMin, Vector3.Min(Vector3.Min(v0, v1), Vector3.Min(v2, v3)));
            bMax = Vector3.Max(bMax, Vector3.Max(Vector3.Max(v0, v1), Vector3.Max(v2, v3)));

            int b = btSparkVerts.Count;
            var col = new Color(em.EmpMix, em.ThunderMix, em.Intensity, 1f);
            btSparkVerts.Add(v0); btSparkVerts.Add(v1); btSparkVerts.Add(v2); btSparkVerts.Add(v3);
            btSparkUv0.Add(new Vector4(0f, 0f, t, em.Seed));
            btSparkUv0.Add(new Vector4(1f, 0f, t, em.Seed));
            btSparkUv0.Add(new Vector4(1f, 1f, t, em.Seed));
            btSparkUv0.Add(new Vector4(0f, 1f, t, em.Seed));
            btSparkCols.Add(col); btSparkCols.Add(col); btSparkCols.Add(col); btSparkCols.Add(col);
            btSparkTris.Add(b); btSparkTris.Add(b + 1); btSparkTris.Add(b + 2);
            btSparkTris.Add(b); btSparkTris.Add(b + 2); btSparkTris.Add(b + 3);
        }

        // Seamless multi-channel procedural ballistic noise (generated once, mipmapped):
        // R = smooth FBM, G = anisotropic wispy streaks, B = shimmer grain, A = puffy Worley billow.
        static Texture2D BuildBillyBallisticNoiseTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = "BillyBallisticNoiseTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[size * size];
            float inv = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) * inv;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) * inv;
                    float fbm = 0.50f * PeriodicValueNoise(u, v, 4, 4, 17)
                              + 0.25f * PeriodicValueNoise(u, v, 8, 8, 53)
                              + 0.15f * PeriodicValueNoise(u, v, 16, 16, 97)
                              + 0.10f * PeriodicValueNoise(u, v, 32, 32, 149);
                    float streak = Mathf.Pow(Mathf.Clamp01(
                        0.62f * PeriodicValueNoise(u, v, 4, 12, 211) +
                        0.38f * PeriodicValueNoise(u, v, 8, 24, 307)), 1.15f);
                    float grain = 0.60f * PeriodicValueNoise(u, v, 12, 20, 419)
                                + 0.40f * PeriodicValueNoise(u, v, 24, 40, 521);
                    float billow = Mathf.Clamp01(
                        0.68f * PeriodicWorleyBillow(u, v, 5, 613) +
                        0.32f * PeriodicWorleyBillow(u, v, 10, 733));
                    px[y * size + x] = new Color(fbm, streak, grain, billow);
                }
            }
            tex.SetPixels(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        static float BillyHash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0x00FFFFFFu) * (1f / 16777216f);
        }

        static float PeriodicValueNoise(float u, float v, int px, int py, int seed)
        {
            float fx = u * px, fy = v * py;
            int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int x0 = ((ix % px) + px) % px, y0 = ((iy % py) + py) % py;
            int x1 = (x0 + 1) % px, y1 = (y0 + 1) % py;
            return Mathf.Lerp(
                Mathf.Lerp(BillyHash(x0, y0, seed), BillyHash(x1, y0, seed), tx),
                Mathf.Lerp(BillyHash(x0, y1, seed), BillyHash(x1, y1, seed), tx), ty);
        }

        static float PeriodicWorleyBillow(float u, float v, int period, int seed)
        {
            float fx = u * period, fy = v * period;
            int cx = Mathf.FloorToInt(fx), cy = Mathf.FloorToInt(fy);
            float minDistSq = 4f;
            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int gx = ((cx + ox) % period + period) % period;
                    int gy = ((cy + oy) % period + period) % period;
                    float dx = (cx + ox) + BillyHash(gx, gy, seed) - fx;
                    float dy = (cy + oy) + BillyHash(gx, gy, seed + 37) - fy;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < minDistSq) minDistSq = d2;
                }
            }
            return Mathf.Clamp01(1f - Mathf.Sqrt(minDistSq) * 0.92f);
        }
    }
}
