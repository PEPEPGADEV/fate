using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    internal enum KiraBlastTier : byte
    {
        Small = 0,   // Contact cascade / pinball chain / BTD echo
        Medium = 1,  // Vector D mine / R explosive palm / E drifting collision
        Heavy = 2,   // T Blast 1 & 2 / Prop detonation / Sheer Heart Attack
        Massive = 3, // T Blast 3 Climax / G Final Cataclysm
    }

    /// <summary>
    /// True 3D volumetric JoJo ASBR Killer Queen explosion &amp; Stand impact VFX renderer.
    /// Combines:
    /// <list type="bullet">
    /// <item>3D boiling volumetric plasma core sphere &amp; hemispherical heat dome (<c>Fbt/KiraShaBlast</c>);</item>
    /// <item>depth-sorted multi-plume 32-frame <c>exp01.png</c> (ground) &amp; 31-frame <c>exp02.png</c> (air) billowing fire-and-inked-smoke clusters;</item>
    /// <item>3D flared radial <c>firbomsymbol00.png</c> blast shock cones &amp; soft blinding ignition core flash;</item>
    /// <item>3D tumbling molten jagged shrapnel &amp; ballistic <c>dust01.png</c> ember debris;</item>
    /// <item>3D oriented <c>firbomsymbol02.png</c> Stand slash arcs, charred scorch craters, and dynamic URP point lights.</item>
    /// </list>
    /// Zero flat 2D sticker explosions and zero neon yellow-purple circles.
    /// </summary>
    internal sealed class KiraExplosionVfx
    {
        const int MaxCores = 16;
        const int MaxPuffs = 96;
        const int MaxShards = 64;
        const int MaxDebris = 128;
        const int MaxCones = 20;
        const int MaxFlashes = 16;
        const int MaxScorches = 16;
        const int MaxSlashes = 28;

        struct VolumetricCore
        {
            public Vector3 Position;
            public Vector3 GroundPos;
            public float Radius;
            public float Elapsed;
            public float Duration;
            public float Seed;
            public float Intensity;
            public bool DrawDome;
            public Color Primary;
            public Color Secondary;
        }

        struct VolumetricPuff
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Drag;
            public float Buoyancy;
            public float Delay;
            public float Elapsed;
            public float Duration;
            public float StartSize;
            public float PeakSize;
            public float EndSize;
            public float RollDeg;
            public float RollSpeedDeg;
            public float FireBoost;
            public float SmokeOpacity;
            public Color Tint;
            public bool GroundFlipbook; // true = exp01 (8x4), false = exp02 (4x8)
            public float CamDistSq;
        }

        struct MoltenShard3D
        {
            public Vector3 Pos;
            public Vector3 Vel;
            public Vector3 Axis;
            public float Angle;
            public float Spin;
            public float Scale;
            public float Elapsed;
            public float Duration;
            public float Seed;
        }

        struct DebrisChunk
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Gravity;
            public float Drag;
            public float Elapsed;
            public float Duration;
            public float Size;
            public float RollDeg;
            public float RollSpeedDeg;
            public byte CellIndex; // 0..3 inside dust01 2x2
            public Color HotColor;
            public Color CoolColor;
        }

        struct RadialBlastCone
        {
            public Vector3 Origin;
            public Quaternion Rotation;
            public float StartRadius;
            public float EndRadius;
            public float Length;
            public float Elapsed;
            public float Duration;
            public float ScrollSeed;
            public Color Color;
        }

        struct CoreFlash
        {
            public Vector3 Position;
            public float Size;
            public float Elapsed;
            public float Duration;
            public Color Color;
        }

        struct GroundScorch
        {
            public Vector3 GroundPos;
            public float Radius;
            public float Seed;
            public float EmberHeat;
            public float Elapsed;
            public float Duration;
        }

        struct StandSlashArc
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float StartScale;
            public float EndScale;
            public float Elapsed;
            public float Duration;
            public Color Color;
        }

        static readonly int IdBaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdSecondColor = Shader.PropertyToID("_SecondColor");
        static readonly int IdInkColor = Shader.PropertyToID("_InkColor");
        static readonly int IdFlipbook = Shader.PropertyToID("_Flipbook");
        static readonly int IdParams = Shader.PropertyToID("_Params");
        static readonly int IdBlastParams = Shader.PropertyToID("_BlastParams");

        static Material exp01Mat;
        static Material exp02Mat;
        static Material dustMat;
        static Material blastConeMat;
        static Material coreFlashMat;
        static Material slashArcMat;
        static Material volCoreMat;

        static Texture2D texExp01;
        static Texture2D texExp02;
        static Texture2D texDust01;
        static Texture2D texSymbol00;
        static Texture2D texSymbol02;

        static Mesh blastConeMesh;
        static Mesh domeMesh;
        static Mesh shardMesh;
        static MaterialPropertyBlock mpb;
        static bool assetsLoaded;
        static bool reloadHooked;

        readonly List<VolumetricCore> cores = new List<VolumetricCore>(MaxCores);
        readonly List<VolumetricPuff> puffs = new List<VolumetricPuff>(MaxPuffs);
        readonly List<MoltenShard3D> shards = new List<MoltenShard3D>(MaxShards);
        readonly List<DebrisChunk> debris = new List<DebrisChunk>(MaxDebris);
        readonly List<RadialBlastCone> cones = new List<RadialBlastCone>(MaxCones);
        readonly List<CoreFlash> flashes = new List<CoreFlash>(MaxFlashes);
        readonly List<GroundScorch> scorches = new List<GroundScorch>(MaxScorches);
        readonly List<StandSlashArc> slashes = new List<StandSlashArc>(MaxSlashes);
        readonly List<int> puffSortIndices = new List<int>(MaxPuffs);

        uint rng = 0x514B4952u;

        public static void PrewarmAssets()
        {
            EnsureSharedAssets();
            if (exp01Mat != null) VfxPlayer.EnqueueMaterialWarmup(exp01Mat);
            if (exp02Mat != null) VfxPlayer.EnqueueMaterialWarmup(exp02Mat);
            if (dustMat != null) VfxPlayer.EnqueueMaterialWarmup(dustMat);
            if (blastConeMat != null) VfxPlayer.EnqueueMaterialWarmup(blastConeMat);
            if (coreFlashMat != null) VfxPlayer.EnqueueMaterialWarmup(coreFlashMat);
            if (slashArcMat != null) VfxPlayer.EnqueueMaterialWarmup(slashArcMat);
            if (volCoreMat != null) VfxPlayer.EnqueueMaterialWarmup(volCoreMat);
        }

        public static void DisposeSharedAssets()
        {
            assetsLoaded = false;
            ViewRuntimeUtils.DestroySafe(ref exp01Mat);
            ViewRuntimeUtils.DestroySafe(ref exp02Mat);
            ViewRuntimeUtils.DestroySafe(ref dustMat);
            ViewRuntimeUtils.DestroySafe(ref blastConeMat);
            ViewRuntimeUtils.DestroySafe(ref coreFlashMat);
            ViewRuntimeUtils.DestroySafe(ref slashArcMat);
            ViewRuntimeUtils.DestroySafe(ref volCoreMat);
            ViewRuntimeUtils.DestroySafe(ref blastConeMesh);
            ViewRuntimeUtils.DestroySafe(ref domeMesh);
            ViewRuntimeUtils.DestroySafe(ref shardMesh);
            texExp01 = null;
            texExp02 = null;
            texDust01 = null;
            texSymbol00 = null;
            texSymbol02 = null;
            mpb = null;
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        public static void EnsureSharedAssets()
        {
            HookReload();
            KiraWorldVfx.EnsureSharedAssets();
            if (assetsLoaded && exp02Mat != null && blastConeMesh != null) return;
            assetsLoaded = true;

            var alphaShader = Resources.Load<Shader>("Vfx/Kira/AsbrExplosion");
            var addShader = Resources.Load<Shader>("Vfx/Kira/AsbrBlastAdditive");
            var volShader = Resources.Load<Shader>("Vfx/Kira/ShaBlast");

            if (texExp01 == null) texExp01 = HudAssets.LoadTexture("Vfx/Kira/exp01");
            if (texExp02 == null) texExp02 = HudAssets.LoadTexture("Vfx/Kira/exp02");
            if (texDust01 == null) texDust01 = HudAssets.LoadTexture("Vfx/Kira/dust01");
            if (texSymbol00 == null) texSymbol00 = HudAssets.LoadTexture("Vfx/Kira/firbomsymbol00");
            if (texSymbol02 == null) texSymbol02 = HudAssets.LoadTexture("Vfx/Kira/firbomsymbol02");

            if (blastConeMesh == null) blastConeMesh = BuildRadialBurstMesh("FbtKiraBlastCone", 24);
            if (domeMesh == null) domeMesh = BuildHemisphereMesh("FbtKiraVolDome", 24, 10);
            if (shardMesh == null) shardMesh = BuildShardMesh("FbtKiraVolShard");

            if (alphaShader != null)
            {
                if (exp01Mat == null && texExp01 != null)
                    exp01Mat = MakeShaderMat("FbtKiraExp01Vol", alphaShader, texExp01, (int)RenderQueue.Transparent + 47);
                if (exp02Mat == null && texExp02 != null)
                    exp02Mat = MakeShaderMat("FbtKiraExp02Vol", alphaShader, texExp02, (int)RenderQueue.Transparent + 48);
                if (dustMat == null && texDust01 != null)
                    dustMat = MakeShaderMat("FbtKiraDustVol", alphaShader, texDust01, (int)RenderQueue.Transparent + 50);
                if (slashArcMat == null && texSymbol02 != null)
                    slashArcMat = MakeShaderMat("FbtKiraSlashArcMat", alphaShader, texSymbol02, (int)RenderQueue.Transparent + 49);
            }

            if (addShader != null)
            {
                if (blastConeMat == null && texSymbol00 != null)
                    blastConeMat = MakeShaderMat("FbtKiraBlastConeMat", addShader, texSymbol00, (int)RenderQueue.Transparent + 51);
                if (coreFlashMat == null)
                    coreFlashMat = MakeShaderMat("FbtKiraCoreFlashMat", addShader, null, (int)RenderQueue.Transparent + 52);
            }

            if (volShader != null && volCoreMat == null)
            {
                volCoreMat = new Material(volShader)
                {
                    name = "FbtKiraVolCoreMat",
                    hideFlags = HideFlags.HideAndDontSave,
                    renderQueue = (int)RenderQueue.Transparent + 45,
                };
            }
        }

        static Material MakeShaderMat(string name, Shader shader, Texture2D tex, int queue)
        {
            var m = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = queue,
            };
            if (tex != null && m.HasProperty(IdBaseMap))
                m.SetTexture(IdBaseMap, tex);
            return m;
        }

        public void Clear()
        {
            cores.Clear();
            puffs.Clear();
            shards.Clear();
            debris.Clear();
            cones.Clear();
            flashes.Clear();
            scorches.Clear();
            slashes.Clear();
        }

        public void Dispose() => Clear();

        /// <summary>
        /// Spawns a full 3D volumetric Killer Queen ASBR explosion cluster at <paramref name="centerWorld"/>.
        /// Set <paramref name="directionalDir"/> non-zero for vector launches (D / T Blast 3 / R finisher) to bias
        /// the flame tongue, shock cones, and flying shrapnel along the knockback axis.
        /// </summary>
        public void SpawnExplosion(
            Vector3 centerWorld,
            float radiusMeters,
            KiraBlastTier tier,
            Vector3 directionalDir = default,
            bool grounded = true,
            float durationScale = 1f)
        {
            EnsureSharedAssets();
            float r = Mathf.Clamp(radiusMeters, 1.15f, 6.2f);
            bool hasDir = directionalDir.sqrMagnitude > 1e-4f;
            Vector3 dir = hasDir ? directionalDir.normalized : Vector3.up;
            float groundY = WorldScale.GroundY(centerWorld.x, centerWorld.z);
            Vector3 groundPos = new Vector3(centerWorld.x, groundY, centerWorld.z);
            float heightAboveGround = centerWorld.y - groundY;
            bool nearGround = grounded || heightAboveGround < r * 0.90f;
            float durMul = Mathf.Clamp(durationScale, 0.55f, 1.85f);

            // 1. Short intense 3D boiling plasma ignition punch (0.15..0.24s) that dissolves rapidly into the ASBR fireballs!
            // Zero flat ground-ring dome!
            float coreDur = tier switch
            {
                KiraBlastTier.Small => 0.14f,
                KiraBlastTier.Medium => 0.17f,
                KiraBlastTier.Heavy => 0.21f,
                _ => 0.26f,
            } * durMul;
            PushCore(new VolumetricCore
            {
                Position = centerWorld,
                GroundPos = groundPos,
                Radius = r * 0.78f,
                Elapsed = 0f,
                Duration = coreDur,
                Seed = NextRange(0.5f, 19.5f),
                Intensity = tier == KiraBlastTier.Massive ? 2.15f : 1.85f,
                DrawDome = false,
                Primary = new Color(2.15f, 1.05f, 0.22f, 0.92f),
                Secondary = new Color(1.65f, 0.22f, 0.24f, 0.92f),
            });

            // 2. Blinding ignition core flash + pooled URP dynamic point light!
            float flashDur = tier switch
            {
                KiraBlastTier.Small => 0.16f,
                KiraBlastTier.Medium => 0.22f,
                KiraBlastTier.Heavy => 0.28f,
                _ => 0.36f,
            };
            float lightIntensity = tier switch
            {
                KiraBlastTier.Small => 6.5f,
                KiraBlastTier.Medium => 10.5f,
                KiraBlastTier.Heavy => 16.0f,
                _ => 22.0f,
            };
            Color flashCol = tier == KiraBlastTier.Massive
                ? new Color(1.00f, 0.50f, 0.22f, 0.72f)
                : new Color(1.00f, 0.56f, 0.20f, 0.64f);
            PushFlash(new CoreFlash
            {
                Position = centerWorld,
                Size = r * (tier == KiraBlastTier.Massive ? 1.48f : 1.32f),
                Elapsed = 0f,
                Duration = flashDur,
                Color = flashCol,
            });
            KiraWorldVfx.FlashLight(centerWorld, flashCol, lightIntensity, r * 3.8f, flashDur * 1.15f);

            // 3. Depth-Sorted 3D Multi-Plume ASBR Fireball & Heavy Dark-Inked Smoke Cluster!
            int puffCount = tier switch
            {
                KiraBlastTier.Small => 5,
                KiraBlastTier.Medium => 7,
                KiraBlastTier.Heavy => 9,
                _ => 11,
            };
            float baseDur = tier switch
            {
                KiraBlastTier.Small => 0.64f,
                KiraBlastTier.Medium => 0.84f,
                KiraBlastTier.Heavy => 1.02f,
                _ => 1.20f,
            } * durMul;

            // Core central billowing fireball (dense, rich fiery heart!)
            PushPuff(new VolumetricPuff
            {
                Position = centerWorld,
                Velocity = (hasDir ? dir * (r * 0.44f) : Vector3.zero) + Vector3.up * (r * 0.34f),
                Drag = 2.6f,
                Buoyancy = 0.88f,
                Delay = 0f,
                Elapsed = 0f,
                Duration = baseDur * 1.04f,
                StartSize = r * 0.82f,
                PeakSize = r * 1.72f,
                EndSize = r * 2.08f,
                RollDeg = NextRange(-24f, 24f),
                RollSpeedDeg = NextRange(-20f, 20f),
                FireBoost = tier == KiraBlastTier.Massive ? 2.25f : 1.95f,
                SmokeOpacity = 1.0f,
                Tint = Color.white,
                GroundFlipbook = false,
            });

            // Ground-hugging wide eruption crown (exp01 8x4) raised cleanly so bottom never clips sharply into the pavement!
            if (nearGround)
            {
                Vector3 baseGround = new Vector3(centerWorld.x, groundY + r * 0.74f, centerWorld.z);
                PushPuff(new VolumetricPuff
                {
                    Position = baseGround,
                    Velocity = Vector3.up * (r * 0.22f),
                    Drag = 3.0f,
                    Buoyancy = 0.42f,
                    Delay = 0.01f,
                    Elapsed = 0f,
                    Duration = baseDur * 1.10f,
                    StartSize = r * 1.05f,
                    PeakSize = r * 2.05f,
                    EndSize = r * 2.40f,
                    RollDeg = NextRange(-6f, 6f),
                    RollSpeedDeg = 0f,
                    FireBoost = tier == KiraBlastTier.Massive ? 2.15f : 1.88f,
                    SmokeOpacity = 1.0f,
                    Tint = new Color(1.0f, 0.96f, 0.92f, 0.98f),
                    GroundFlipbook = true,
                });
            }

            // Orbiting 3D volumetric fireballs forming a dense, roiling 3D mushroom/sphere explosion!
            for (int i = 0; i < puffCount - 1; i++)
            {
                float azimuth = (i / (float)Mathf.Max(1, puffCount - 1)) * Mathf.PI * 2f + NextRange(-0.26f, 0.26f);
                float elev = nearGround ? NextRange(0.14f, 1.15f) : NextRange(-0.62f, 0.95f);
                float cosE = Mathf.Cos(elev);
                Vector3 radial = new Vector3(Mathf.Cos(azimuth) * cosE, Mathf.Sin(elev), Mathf.Sin(azimuth) * cosE);

                if (hasDir && i < 3)
                    radial = (radial * 0.52f + dir * 0.88f).normalized;

                float spreadDist = r * NextRange(0.18f, 0.50f);
                float speed = r * NextRange(1.05f, 2.05f);
                float sizeMul = NextRange(0.84f, 1.28f);
                bool useGroundSheet = false; // exp02 spherical plumes never have flat horizontal floor-clipped bases
                float delay = (i * 0.012f) + NextRange(0f, 0.022f);

                Color lobeTint = (i % 3 == 0)
                    ? new Color(1.00f, 0.90f, 0.88f, 0.98f)
                    : new Color(1.00f, 0.97f, 0.92f, 0.98f);

                Vector3 spawnPos = centerWorld + radial * spreadDist;
                float minY = groundY + r * 0.52f;
                if (spawnPos.y < minY) spawnPos.y = minY;

                PushPuff(new VolumetricPuff
                {
                    Position = spawnPos,
                    Velocity = radial * speed + Vector3.up * (r * NextRange(0.24f, 0.62f)),
                    Drag = NextRange(2.8f, 4.1f),
                    Buoyancy = NextRange(0.75f, 1.50f),
                    Delay = delay,
                    Elapsed = 0f,
                    Duration = baseDur * NextRange(0.86f, 1.16f),
                    StartSize = r * 0.54f * sizeMul,
                    PeakSize = r * 1.28f * sizeMul,
                    EndSize = r * 1.66f * sizeMul,
                    RollDeg = NextRange(0f, 360f),
                    RollSpeedDeg = NextRange(-36f, 36f),
                    FireBoost = (tier == KiraBlastTier.Massive ? 2.10f : 1.85f) * NextRange(0.92f, 1.14f),
                    SmokeOpacity = 1.0f,
                    Tint = lobeTint,
                    GroundFlipbook = useGroundSheet,
                });
            }

            // Extra rising upper fireball column on Heavy / Massive blasts (kept below MOBA camera height so smoke never blinds the viewport).
            if (tier >= KiraBlastTier.Heavy)
            {
                int pillarCount = tier == KiraBlastTier.Massive ? 2 : 1;
                for (int k = 0; k < pillarCount; k++)
                {
                    PushPuff(new VolumetricPuff
                    {
                        Position = centerWorld + Vector3.up * (r * (0.26f + k * 0.28f)),
                        Velocity = Vector3.up * (r * (0.95f + k * 0.36f)) + (hasDir ? dir * (r * 0.44f) : Vector3.zero),
                        Drag = 2.8f,
                        Buoyancy = 0.72f,
                        Delay = 0.03f + k * 0.048f,
                        Elapsed = 0f,
                        Duration = baseDur * (1.02f + k * 0.08f),
                        StartSize = r * (0.48f + k * 0.08f),
                        PeakSize = r * (1.06f + k * 0.12f),
                        EndSize = r * (1.38f + k * 0.14f),
                        RollDeg = NextRange(-32f, 32f),
                        RollSpeedDeg = NextRange(-24f, 24f),
                        FireBoost = 1.95f,
                        SmokeOpacity = 1.0f,
                        Tint = Color.white,
                        GroundFlipbook = false,
                    });
                }
            }

            // 4. 3D Flared Radial Blast Shock Cones (ASBR firbomsymbol00.png — sharp fiery speed streaks in 3D!)
            if (tier >= KiraBlastTier.Medium)
            {
                Quaternion coneRot = hasDir
                    ? Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f)
                    : Quaternion.Euler(NextRange(-16f, 16f), NextRange(0f, 360f), NextRange(-16f, 16f));
                PushCone(new RadialBlastCone
                {
                    Origin = centerWorld,
                    Rotation = coneRot,
                    StartRadius = r * 0.20f,
                    EndRadius = r * (tier == KiraBlastTier.Massive ? 1.65f : 1.42f),
                    Length = r * (tier == KiraBlastTier.Massive ? 1.80f : 1.38f),
                    Elapsed = 0f,
                    Duration = tier == KiraBlastTier.Massive ? 0.26f : 0.22f,
                    ScrollSeed = Next01() * 4f,
                    Color = new Color(1.00f, 0.54f, 0.22f, 0.90f),
                });
                if (tier >= KiraBlastTier.Heavy)
                {
                    PushCone(new RadialBlastCone
                    {
                        Origin = centerWorld,
                        Rotation = Quaternion.Euler(NextRange(62f, 118f), NextRange(0f, 360f), 0f),
                        StartRadius = r * 0.24f,
                        EndRadius = r * (tier == KiraBlastTier.Massive ? 1.56f : 1.36f),
                        Length = r * 1.15f,
                        Elapsed = 0f,
                        Duration = tier == KiraBlastTier.Massive ? 0.24f : 0.19f,
                        ScrollSeed = Next01() * 4f,
                        Color = new Color(1.00f, 0.38f, 0.36f, 0.72f),
                    });
                }
            }

            // 5. Real 3D Tumbling Molten Jagged Shrapnel bouncing off Fuyuki pavement!
            int shard3DCount = tier switch
            {
                KiraBlastTier.Small => 4,
                KiraBlastTier.Medium => 7,
                KiraBlastTier.Heavy => 10,
                _ => 14,
            };
            for (int i = 0; i < shard3DCount; i++)
            {
                float az = (i / (float)shard3DCount) * Mathf.PI * 2f + NextRange(-0.3f, 0.3f);
                float el = NextRange(nearGround ? 0.24f : -0.20f, 1.15f);
                Vector3 vDir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                if (hasDir && i < shard3DCount / 2)
                    vDir = (vDir * 0.58f + dir * 0.82f).normalized;

                float spd = r * NextRange(2.4f, 5.2f);
                PushShard(new MoltenShard3D
                {
                    Pos = centerWorld + vDir * (r * NextRange(0.10f, 0.28f)),
                    Vel = vDir * spd + Vector3.up * NextRange(2.0f, 5.5f),
                    Axis = new Vector3(NextRange(-1f, 1f), NextRange(-1f, 1f), NextRange(-1f, 1f)).normalized,
                    Angle = NextRange(0f, 360f),
                    Spin = (i % 2 == 0 ? 1f : -1f) * NextRange(300f, 680f),
                    Scale = r * NextRange(0.055f, 0.115f),
                    Elapsed = 0f,
                    Duration = baseDur * NextRange(0.55f, 0.92f),
                    Seed = i * 0.71f,
                });
            }

            // 6. Ballistic ASBR dust01.png ember sparks & smoke flecks!
            int dustCount = tier switch
            {
                KiraBlastTier.Small => 8,
                KiraBlastTier.Medium => 14,
                KiraBlastTier.Heavy => 20,
                _ => 28,
            };
            for (int i = 0; i < dustCount; i++)
            {
                float az = Next01() * Mathf.PI * 2f;
                float el = NextRange(nearGround ? 0.14f : -0.40f, 1.26f);
                Vector3 vDir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                if (hasDir && i < dustCount / 2)
                    vDir = (vDir * 0.62f + dir * 0.78f).normalized;

                float spd = r * NextRange(2.8f, 6.2f);
                bool hotEmber = (i % 3) != 0;
                PushDebris(new DebrisChunk
                {
                    Position = centerWorld + vDir * (r * NextRange(0.10f, 0.34f)),
                    Velocity = vDir * spd + Vector3.up * NextRange(0.8f, 3.2f),
                    Gravity = hotEmber ? NextRange(6.5f, 10.5f) : NextRange(12f, 16f),
                    Drag = hotEmber ? 1.45f : 0.85f,
                    Elapsed = 0f,
                    Duration = baseDur * NextRange(0.52f, 1.00f),
                    Size = r * NextRange(0.14f, 0.30f),
                    RollDeg = NextRange(0f, 360f),
                    RollSpeedDeg = NextRange(-320f, 320f),
                    CellIndex = (byte)(i & 3),
                    HotColor = hotEmber ? new Color(2.6f, 1.28f, 0.32f, 1f) : new Color(1.55f, 0.42f, 0.56f, 0.95f),
                    CoolColor = new Color(0.16f, 0.13f, 0.18f, 0.85f),
                });
            }

            // 7. Charred ground scorch crater with brief cooling ember fissures when near ground!
            if (nearGround && tier >= KiraBlastTier.Medium)
            {
                PushScorch(new GroundScorch
                {
                    GroundPos = groundPos,
                    Radius = r * (tier == KiraBlastTier.Massive ? 1.18f : 0.90f),
                    Seed = NextRange(0.5f, 9.5f),
                    EmberHeat = tier == KiraBlastTier.Massive ? 1.75f : 1.30f,
                    Elapsed = 0f,
                    Duration = tier == KiraBlastTier.Massive ? 2.6f : 1.65f,
                });
            }
        }

        /// <summary>Spawns a crisp 3D Killer Queen ASBR pink-violet Stand strike / punch arc (<c>firbomsymbol02.png</c>).</summary>
        public void SpawnStandSlash(Vector3 centerWorld, Vector3 forward, float scale, float duration = 0.22f, float rollDeg = 0f, bool goldTint = false)
        {
            EnsureSharedAssets();
            Vector3 fwd = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(82f, 0f, rollDeg);
            if (slashes.Count >= MaxSlashes) slashes.RemoveAt(0);
            slashes.Add(new StandSlashArc
            {
                Position = centerWorld,
                Rotation = rot,
                StartScale = scale * 0.60f,
                EndScale = scale * 1.26f,
                Elapsed = 0f,
                Duration = Mathf.Max(0.08f, duration),
                Color = goldTint
                    ? new Color(1.85f, 1.28f, 0.58f, 0.95f)
                    : new Color(1.55f, 0.72f, 1.48f, 0.96f),
            });
        }

        public void StepAndDraw(float dt, bool paused)
        {
            if (!paused && dt > 0f)
                StepOnly(dt);
            DrawOnly();
        }

        internal void StepOnly(float dt)
        {
            if (dt <= 0f) return;
            for (int i = scorches.Count - 1; i >= 0; i--)
            {
                var s = scorches[i];
                s.Elapsed += dt;
                if (s.Elapsed >= s.Duration) scorches.RemoveAt(i);
                else scorches[i] = s;
            }
            for (int i = cores.Count - 1; i >= 0; i--)
            {
                var c = cores[i];
                c.Elapsed += dt;
                if (c.Elapsed >= c.Duration) cores.RemoveAt(i);
                else cores[i] = c;
            }
            for (int i = slashes.Count - 1; i >= 0; i--)
            {
                var s = slashes[i];
                s.Elapsed += dt;
                if (s.Elapsed >= s.Duration) slashes.RemoveAt(i);
                else slashes[i] = s;
            }
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                if (p.Delay > 0f)
                {
                    p.Delay -= dt;
                    if (p.Delay > 0f) { puffs[i] = p; continue; }
                    p.Elapsed = -p.Delay;
                    p.Delay = 0f;
                }
                else
                {
                    p.Elapsed += dt;
                }
                if (p.Elapsed >= p.Duration) { puffs.RemoveAt(i); continue; }
                float damp = Mathf.Exp(-p.Drag * dt);
                p.Velocity *= damp;
                p.Velocity.y += p.Buoyancy * dt;
                p.Position += p.Velocity * dt;
                p.RollDeg += p.RollSpeedDeg * dt;
                float gy = WorldScale.GroundY(p.Position.x, p.Position.z) + p.PeakSize * 0.42f;
                if (p.Position.y < gy) p.Position.y = gy;
                puffs[i] = p;
            }
            for (int i = shards.Count - 1; i >= 0; i--)
            {
                var s = shards[i];
                s.Elapsed += dt;
                if (s.Elapsed >= s.Duration) { shards.RemoveAt(i); continue; }
                s.Vel.y -= 16.0f * dt;
                s.Pos += s.Vel * dt;
                s.Angle += s.Spin * dt;
                float gy = WorldScale.GroundY(s.Pos.x, s.Pos.z) + s.Scale * 0.45f;
                if (s.Pos.y < gy && s.Vel.y < 0f)
                {
                    s.Pos.y = gy;
                    s.Vel.y = -s.Vel.y * 0.36f;
                    s.Vel.x *= 0.62f;
                    s.Vel.z *= 0.62f;
                    s.Spin *= 0.65f;
                }
                shards[i] = s;
            }
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var d = debris[i];
                d.Elapsed += dt;
                if (d.Elapsed >= d.Duration) { debris.RemoveAt(i); continue; }
                float damp = Mathf.Exp(-d.Drag * dt);
                d.Velocity *= damp;
                d.Velocity.y -= d.Gravity * dt;
                d.Position += d.Velocity * dt;
                float gy = WorldScale.GroundY(d.Position.x, d.Position.z) + 0.06f;
                if (d.Position.y < gy)
                {
                    d.Position.y = gy;
                    d.Velocity.y = Mathf.Abs(d.Velocity.y) * 0.35f;
                    d.Velocity.x *= 0.65f;
                    d.Velocity.z *= 0.65f;
                }
                d.RollDeg += d.RollSpeedDeg * dt;
                debris[i] = d;
            }
            for (int i = cones.Count - 1; i >= 0; i--)
            {
                var c = cones[i];
                c.Elapsed += dt;
                if (c.Elapsed >= c.Duration) cones.RemoveAt(i);
                else cones[i] = c;
            }
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var f = flashes[i];
                f.Elapsed += dt;
                if (f.Elapsed >= f.Duration) flashes.RemoveAt(i);
                else flashes[i] = f;
            }
        }

        internal void DrawOnly()
        {
            if (cores.Count == 0 && puffs.Count == 0 && shards.Count == 0 && debris.Count == 0
                && cones.Count == 0 && flashes.Count == 0 && scorches.Count == 0 && slashes.Count == 0)
            {
                return;
            }

            EnsureSharedAssets();
            var cam = KiraWorldVfx.ActiveCamera;
            var previewCam = KiraWorldVfx.PreviewCamera;
            var camRot = KiraWorldVfx.CameraRotation;
            var camPos = cam != null ? cam.transform.position : Vector3.zero;
            var quadXY = KiraWorldVfx.QuadXYMesh;
            mpb ??= new MaterialPropertyBlock();

            DrawScorches();
            DrawCores(previewCam);
            DrawSlashes(quadXY, previewCam);
            DrawPuffs(camPos, camRot, quadXY, previewCam);
            DrawShards(previewCam);
            DrawDebris(camRot, quadXY, previewCam);
            DrawCones(previewCam);
            DrawFlashes(camRot, quadXY, previewCam);
        }

        void DrawScorches()
        {
            for (int i = 0; i < scorches.Count; i++)
            {
                var s = scorches[i];
                float age = Mathf.Clamp01(s.Elapsed / Mathf.Max(0.1f, s.Duration));
                KiraWorldVfx.DrawScorchCrater(
                    s.GroundPos,
                    s.Radius,
                    age,
                    s.Seed,
                    s.EmberHeat,
                    KiraWorldVfx.HdrBrightGold,
                    KiraWorldVfx.HdrCrimson);
            }
        }

        void DrawCores(Camera previewCam)
        {
            if (cores.Count == 0 || volCoreMat == null || KiraWorldVfx.SphereMesh == null) return;
            for (int i = 0; i < cores.Count; i++)
            {
                var c = cores[i];
                float t = Mathf.Clamp01(c.Elapsed / c.Duration);
                float ease = 1f - (1f - t) * (1f - t);
                float coreDiameter = Mathf.Lerp(c.Radius * 0.42f, c.Radius * 1.42f, ease);

                mpb.Clear();
                mpb.SetVector(IdBlastParams, new Vector4(0f, t, c.Seed, c.Intensity * 0.85f));
                mpb.SetColor(IdBaseColor, c.Primary);
                mpb.SetColor(IdSecondColor, c.Secondary);
                mpb.SetColor(IdInkColor, new Color(0.12f, 0.03f, 0.06f, 1.0f));
                Graphics.DrawMesh(
                    KiraWorldVfx.SphereMesh,
                    Matrix4x4.TRS(c.Position + Vector3.up * (ease * 0.25f), Quaternion.Euler(0f, c.Seed * 37f + t * 42f, 0f), new Vector3(coreDiameter, coreDiameter * 0.90f, coreDiameter)),
                    volCoreMat, 0, previewCam, 0, mpb, ShadowCastingMode.Off, false);

                if (c.DrawDome && domeMesh != null)
                {
                    float domeR = Mathf.Lerp(c.Radius * 0.35f, c.Radius * 1.04f, 1f - Mathf.Pow(1f - t, 2.6f));
                    float domeH = domeR * Mathf.Lerp(0.70f, 0.48f, ease);
                    mpb.Clear();
                    mpb.SetVector(IdBlastParams, new Vector4(1f, t, c.Seed * 1.3f, c.Intensity * 0.68f));
                    mpb.SetColor(IdBaseColor, new Color(1.85f, 1.05f, 0.30f, 0.78f));
                    mpb.SetColor(IdSecondColor, new Color(1.45f, 0.26f, 0.34f, 0.78f));
                    mpb.SetColor(IdInkColor, new Color(0.14f, 0.03f, 0.06f, 0.78f));
                    Graphics.DrawMesh(
                        domeMesh,
                        Matrix4x4.TRS(c.GroundPos + Vector3.up * 0.03f, Quaternion.Euler(0f, c.Seed * 29f, 0f), new Vector3(domeR, domeH, domeR)),
                        volCoreMat, 0, previewCam, 0, mpb, ShadowCastingMode.Off, false);
                }
            }
        }

        void DrawSlashes(Mesh quadXY, Camera previewCam)
        {
            if (slashes.Count == 0 || slashArcMat == null || quadXY == null) return;
            for (int i = 0; i < slashes.Count; i++)
            {
                var s = slashes[i];
                float t = Mathf.Clamp01(s.Elapsed / s.Duration);
                float ease = 1f - (1f - t) * (1f - t) * (1f - t);
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 1f, t));
                float sc = Mathf.Lerp(s.StartScale, s.EndScale, ease);
                var col = s.Color;
                col.a *= fade;

                mpb.Clear();
                mpb.SetColor(IdBaseColor, col);
                mpb.SetVector(IdParams, new Vector4(1.35f, 1f, 0.05f, 3f));
                Graphics.DrawMesh(
                    quadXY,
                    Matrix4x4.TRS(s.Position, s.Rotation, new Vector3(sc, sc, 1f)),
                    slashArcMat, 0, previewCam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        void DrawPuffs(Vector3 camPos, Quaternion camRot, Mesh quadXY, Camera previewCam)
        {
            if (puffs.Count == 0 || quadXY == null) return;
            puffSortIndices.Clear();

            int count = puffs.Count;
            for (int i = 0; i < count; i++)
            {
                var p = puffs[i];
                if (p.Delay > 0f) continue;
                p.CamDistSq = (p.Position - camPos).sqrMagnitude;
                float gy = WorldScale.GroundY(p.Position.x, p.Position.z) + p.PeakSize * 0.42f;
                if (p.Position.y < gy) p.Position.y = gy;
                puffs[i] = p;
                puffSortIndices.Add(i);
            }

            // Insertion sort back-to-front so overlapping volumetric fire & smoke plumes composite cleanly in 3D!
            for (int i = 1; i < puffSortIndices.Count; i++)
            {
                int keyIdx = puffSortIndices[i];
                float keyDist = puffs[keyIdx].CamDistSq;
                int j = i - 1;
                while (j >= 0 && puffs[puffSortIndices[j]].CamDistSq < keyDist)
                {
                    puffSortIndices[j + 1] = puffSortIndices[j];
                    j--;
                }
                puffSortIndices[j + 1] = keyIdx;
            }

            for (int s = 0; s < puffSortIndices.Count; s++)
            {
                var p = puffs[puffSortIndices[s]];
                var mat = p.GroundFlipbook ? exp01Mat : exp02Mat;
                if (mat == null) continue;

                float t = Mathf.Clamp01(p.Elapsed / p.Duration);
                float size = t < 0.16f
                    ? Mathf.Lerp(p.StartSize, p.PeakSize, 1f - Mathf.Pow(1f - t / 0.16f, 3f))
                    : Mathf.Lerp(p.PeakSize, p.EndSize, (t - 0.16f) / 0.84f);

                float alpha = p.Tint.a * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.76f, 1.0f, t)));
                if (alpha <= 0.01f) continue;

                float cols = p.GroundFlipbook ? 8f : 4f;
                float rows = p.GroundFlipbook ? 4f : 8f;
                float maxFrame = p.GroundFlipbook ? 31f : 30f; // exp02 has 31 populated cells (32nd blank)
                float framePos = Mathf.Pow(t, 0.86f) * maxFrame;

                var rot = camRot * Quaternion.AngleAxis(p.RollDeg, Vector3.forward);
                Vector3 scale = p.GroundFlipbook
                    ? new Vector3(size * 1.18f, size * 0.90f, 1f)
                    : new Vector3(size, size, 1f);

                var col = p.Tint;
                col.a = alpha;

                mpb.Clear();
                mpb.SetColor(IdBaseColor, col);
                mpb.SetVector(IdFlipbook, new Vector4(cols, rows, framePos, 1f));
                mpb.SetVector(IdParams, new Vector4(p.FireBoost, p.SmokeOpacity, 0.14f, 0f));

                Graphics.DrawMesh(
                    quadXY,
                    Matrix4x4.TRS(p.Position, rot, scale),
                    mat, 0, previewCam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        void DrawShards(Camera previewCam)
        {
            if (shards.Count == 0 || volCoreMat == null || shardMesh == null) return;
            for (int i = 0; i < shards.Count; i++)
            {
                var s = shards[i];
                float t = Mathf.Clamp01(s.Elapsed / s.Duration);
                mpb.Clear();
                mpb.SetVector(IdBlastParams, new Vector4(2f, t, s.Seed, 2.0f));
                mpb.SetColor(IdBaseColor, new Color(2.1f, 1.22f, 0.30f, 1f));
                mpb.SetColor(IdSecondColor, new Color(1.65f, 0.28f, 0.34f, 1f));
                mpb.SetColor(IdInkColor, new Color(0.10f, 0.05f, 0.07f, 1f));
                Graphics.DrawMesh(
                    shardMesh,
                    Matrix4x4.TRS(s.Pos, Quaternion.AngleAxis(s.Angle, s.Axis), new Vector3(s.Scale * 1.15f, s.Scale * 0.72f, s.Scale * 1.35f)),
                    volCoreMat, 0, previewCam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        void DrawDebris(Quaternion camRot, Mesh quadXY, Camera previewCam)
        {
            if (debris.Count == 0 || dustMat == null || quadXY == null) return;
            for (int i = 0; i < debris.Count; i++)
            {
                var d = debris[i];
                float t = Mathf.Clamp01(d.Elapsed / d.Duration);
                Color col = Color.Lerp(d.HotColor, d.CoolColor, Mathf.Clamp01(t * 1.55f));
                col.a *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, t));
                if (col.a <= 0.01f) continue;

                float sz = d.Size * Mathf.Lerp(1.0f, 0.55f, t);
                var rot = camRot * Quaternion.AngleAxis(d.RollDeg, Vector3.forward);

                mpb.Clear();
                mpb.SetColor(IdBaseColor, col);
                mpb.SetVector(IdFlipbook, new Vector4(2f, 2f, d.CellIndex, 0f));
                mpb.SetVector(IdParams, new Vector4(1.3f, 1f, 0.05f, 2f));
                Graphics.DrawMesh(
                    quadXY,
                    Matrix4x4.TRS(d.Position, rot, new Vector3(sz, sz, 1f)),
                    dustMat, 0, previewCam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        void DrawCones(Camera previewCam)
        {
            if (cones.Count == 0 || blastConeMat == null || blastConeMesh == null) return;
            for (int i = 0; i < cones.Count; i++)
            {
                var c = cones[i];
                float t = Mathf.Clamp01(c.Elapsed / c.Duration);
                float ease = 1f - Mathf.Pow(1f - t, 3.2f);
                float fade = (1f - t) * (1f - t);
                float rad = Mathf.Lerp(c.StartRadius, c.EndRadius, ease);
                float len = c.Length * Mathf.Lerp(0.35f, 1.05f, ease);
                var col = c.Color;
                col.a *= fade * 0.78f;

                mpb.Clear();
                mpb.SetColor(IdBaseColor, col);
                mpb.SetVector(IdFlipbook, new Vector4(1f, 1f, c.ScrollSeed + t * 0.6f, 0f));
                mpb.SetVector(IdParams, new Vector4(1.65f, 1f, 0f, 0f));
                Graphics.DrawMesh(
                    blastConeMesh,
                    Matrix4x4.TRS(c.Origin, c.Rotation, new Vector3(rad, len, rad)),
                    blastConeMat, 0, previewCam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        void DrawFlashes(Quaternion camRot, Mesh quadXY, Camera previewCam)
        {
            if (flashes.Count == 0 || coreFlashMat == null || quadXY == null) return;
            for (int i = 0; i < flashes.Count; i++)
            {
                var f = flashes[i];
                float t = Mathf.Clamp01(f.Elapsed / f.Duration);
                float flashFade = Mathf.Pow(1f - t, 2.8f);
                if (flashFade <= 0.01f) continue;

                float sc = f.Size * Mathf.Lerp(0.55f, 1.25f, 1f - (1f - t) * (1f - t));
                var col = f.Color;
                col.a *= flashFade;
                mpb.Clear();
                mpb.SetColor(IdBaseColor, col);
                mpb.SetVector(IdParams, new Vector4(1.45f, 1f, 0f, 1f));
                Graphics.DrawMesh(
                    quadXY,
                    Matrix4x4.TRS(f.Position, camRot, new Vector3(sc, sc, 1f)),
                    coreFlashMat, 0, previewCam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        void PushCore(in VolumetricCore c)
        {
            if (cores.Count >= MaxCores) cores.RemoveAt(0);
            cores.Add(c);
        }

        void PushPuff(in VolumetricPuff p)
        {
            if (puffs.Count >= MaxPuffs) puffs.RemoveAt(0);
            puffs.Add(p);
        }

        void PushShard(in MoltenShard3D s)
        {
            if (shards.Count >= MaxShards) shards.RemoveAt(0);
            shards.Add(s);
        }

        void PushDebris(in DebrisChunk d)
        {
            if (debris.Count >= MaxDebris) debris.RemoveAt(0);
            debris.Add(d);
        }

        void PushCone(in RadialBlastCone c)
        {
            if (cones.Count >= MaxCones) cones.RemoveAt(0);
            cones.Add(c);
        }

        void PushFlash(in CoreFlash f)
        {
            if (flashes.Count >= MaxFlashes) flashes.RemoveAt(0);
            flashes.Add(f);
        }

        void PushScorch(in GroundScorch s)
        {
            if (scorches.Count >= MaxScorches) scorches.RemoveAt(0);
            scorches.Add(s);
        }

        float Next01()
        {
            uint x = rng;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rng = x == 0 ? 0x514B4952u : x;
            return (rng & 0x00FFFFFFu) / 16777216f;
        }

        float NextRange(float min, float max) => min + (max - min) * Next01();

        static Mesh BuildRadialBurstMesh(string name, int segs)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                int v = i * 2;
                verts[v] = new Vector3(ca * 0.14f, 0f, sa * 0.14f);
                verts[v + 1] = new Vector3(ca * 1.0f, 1.0f, sa * 1.0f);
                uvs[v] = new Vector2(u * 2f, 0f);
                uvs[v + 1] = new Vector2(u * 2f, 1f);
                if (i < segs)
                {
                    int t = i * 6;
                    tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                    tris[t + 3] = v + 2; tris[t + 4] = v + 1; tris[t + 5] = v + 3;
                }
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildHemisphereMesh(string name, int lonSegs, int latSegs)
        {
            var verts = new Vector3[(lonSegs + 1) * (latSegs + 1)];
            var norms = new Vector3[verts.Length];
            var tris = new int[lonSegs * latSegs * 6];
            int vi = 0;
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float phi = (lat / (float)latSegs) * (Mathf.PI * 0.5f);
                float sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float theta = (lon / (float)lonSegs) * Mathf.PI * 2f;
                    var dir = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta));
                    norms[vi] = dir;
                    verts[vi++] = dir;
                }
            }
            int ti = 0, stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * stride + lon, b = a + stride;
                    tris[ti++] = a; tris[ti++] = a + 1; tris[ti++] = b;
                    tris[ti++] = a + 1; tris[ti++] = b + 1; tris[ti++] = b;
                }
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildShardMesh(string name)
        {
            var p = new[]
            {
                new Vector3( 0.00f,  0.55f,  0.04f),
                new Vector3( 0.02f, -0.45f, -0.04f),
                new Vector3( 0.52f,  0.05f,  0.10f),
                new Vector3(-0.46f, -0.04f,  0.14f),
                new Vector3( 0.08f,  0.08f,  0.58f),
                new Vector3(-0.06f, -0.06f, -0.48f),
            };
            int[] idx =
            {
                0, 4, 2,  0, 2, 5,  0, 5, 3,  0, 3, 4,
                1, 2, 4,  1, 5, 2,  1, 3, 5,  1, 4, 3,
            };
            var verts = new Vector3[idx.Length];
            var norms = new Vector3[idx.Length];
            var tris = new int[idx.Length];
            for (int i = 0; i < idx.Length; i += 3)
            {
                Vector3 a = p[idx[i]], b = p[idx[i + 1]], c = p[idx[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                verts[i] = a; verts[i + 1] = b; verts[i + 2] = c;
                norms[i] = n; norms[i + 1] = n; norms[i + 2] = n;
                tris[i] = i; tris[i + 1] = i + 1; tris[i + 2] = i + 2;
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }
    }
}
