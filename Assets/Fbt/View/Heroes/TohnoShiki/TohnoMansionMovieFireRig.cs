using System.Collections.Generic;
using UnityEngine;
using static Fbt.View.MansionCinemaFireBatch;

namespace Fbt.View
{
    /// <summary>
    /// Cinematic fluid-simulated burning-mansion inferno rig for <see cref="TohnoMansionMovieStage"/> (Movie 1 &amp; Movie 2).
    /// Uses shared Valve FumeFX/Maya fluid-simulation sprite sheets and <c>MansionCinemaFire.shader</c> via
    /// <see cref="MansionCinemaFireBatch"/> (<c>_UseFow = 0</c>). All layers are 100% deterministic via <c>animTime</c>
    /// and extinguish smoothly to zero as the finale moonlight eclipse (<c>eclipse01 → 1</c>) engulfs the hall.
    /// </summary>
    internal sealed class TohnoMansionMovieFireRig
    {
        const int SmokePoolCount = 96;
        const int CorePoolCount = 96;
        const int BloomPoolCount = 24;
        const int FirePoolCount = 216;
        const int EmberPoolCount = 160;
        const int AshPoolCount = 60;

        readonly struct FirePocket
        {
            public readonly Vector3 LocalPos;
            public readonly float SpreadXZ;
            public readonly float BaseSize;
            public readonly float RiseHeight;
            public readonly float Intensity;
            public readonly int FlameCount;
            public readonly int CoreCount;
            public readonly bool HeavySmoke;

            public FirePocket(float lx, float ly, float lz, float spreadXZ, float baseSize, float riseHeight,
                float intensity, int flameCount, int coreCount, bool heavySmoke = true)
            {
                LocalPos = new Vector3(lx, ly, lz);
                SpreadXZ = spreadXZ;
                BaseSize = baseSize;
                RiseHeight = riseHeight;
                Intensity = intensity;
                FlameCount = flameCount;
                CoreCount = coreCount;
                HeavySmoke = heavySmoke;
            }
        }

        // Asymmetric, architectural raging inferno pockets verified against real `m_mansion_parquet_c` 1F/2F slabs:
        //   - West wing & archway are violently breached; East lounge & upper mezzanine burn unevenly;
        //   - All 2F balcony flames sit strictly behind the mahogany balusters (North Z >= 15.2, Side |X| = 14.4);
        //   - Central combat carpet X in [-4.5..+5.0], Z in [-3.5..+4.2] & Full Moon lunette stay 100% unobstructed!
        static readonly FirePocket[] Pockets =
        {
            // WEST WING (heavier breached inferno pouring into Grand Foyer!)
            new FirePocket(-12.4f, 0.00f,  1.6f, 1.55f, 2.25f, 2.95f, 1.18f, 16, 7, heavySmoke: true), // 1F West French doors breached
            new FirePocket( -8.6f, 0.00f,  5.6f, 1.45f, 2.15f, 2.75f, 1.15f, 15, 7, heavySmoke: true), // 1F West curtains engulfed
            new FirePocket(-11.4f, 0.00f, 10.6f, 1.60f, 2.35f, 3.05f, 1.12f, 15, 7, heavySmoke: true), // 1F Far NW nook blaze
            new FirePocket( -5.0f, 0.00f,  5.5f, 0.72f, 1.45f, 2.00f, 0.98f, 11, 5, heavySmoke: true), // Left stair base catching fire
            new FirePocket( -3.15f, 0.72f, 6.3f, 0.45f, 1.12f, 1.45f, 0.88f,  8, 3, heavySmoke: false), // Asymmetric lower-left stair tread
            new FirePocket(-14.4f, 3.18f,  4.8f, 1.35f, 2.10f, 2.80f, 1.14f, 14, 6, heavySmoke: true), // 2F West side balcony
            new FirePocket(-14.4f, 3.18f, 11.2f, 1.45f, 2.20f, 2.85f, 1.12f, 14, 6, heavySmoke: true), // 2F NW corner balcony
            new FirePocket( -9.6f, 3.18f, 15.8f, 1.65f, 2.40f, 3.10f, 1.16f, 16, 7, heavySmoke: true), // 2F North-West mezzanine curtains
            new FirePocket( -5.8f, 3.18f, 15.3f, 1.15f, 1.90f, 2.50f, 1.05f, 12, 5, heavySmoke: true), // 2F Left of moon arch

            // EAST WING (engulfed lounge, sofa, far doorway & asymmetric mezzanine)
            new FirePocket( 12.6f, 0.00f,  2.2f, 1.45f, 2.15f, 2.75f, 1.10f, 14, 6, heavySmoke: true), // 1F East doorway
            new FirePocket(  9.2f, 0.00f,  6.2f, 1.55f, 2.25f, 2.85f, 1.15f, 15, 7, heavySmoke: true), // 1F East lounge behind sofa & lamp
            new FirePocket( 11.6f, 0.00f, 12.0f, 1.55f, 2.30f, 2.95f, 1.10f, 14, 6, heavySmoke: true), // 1F NE nook
            new FirePocket(  3.15f, 1.80f, 9.3f, 0.48f, 1.15f, 1.50f, 0.90f,  8, 3, heavySmoke: false), // Asymmetric mid-right stair railing
            new FirePocket( 14.4f, 3.18f,  8.6f, 1.45f, 2.15f, 2.80f, 1.10f, 13, 6, heavySmoke: true), // 2F East side balcony
            new FirePocket( 10.2f, 3.18f, 15.8f, 1.65f, 2.35f, 3.00f, 1.15f, 15, 7, heavySmoke: true), // 2F North-East curtains
            new FirePocket(  6.0f, 3.18f, 15.3f, 1.15f, 1.90f, 2.45f, 1.02f, 12, 5, heavySmoke: true), // 2F Right of moon arch
        };

        struct FlameParticleSpec
        {
            public Vector3 OriginLocal;
            public float BaseW;
            public float BaseH;
            public float RiseH;
            public float DriftX;
            public float DriftZ;
            public float Period;
            public float Phase;
            public float Intensity;
            public int SeqIndex;
            public bool FlipX;
            public float TiltRad;
        }

        struct CoreBallSpec
        {
            public Vector3 OriginLocal;
            public float StartSize;
            public float EndSize;
            public float RiseH;
            public float DriftX;
            public float DriftZ;
            public float Period;
            public float Phase;
            public float Intensity;
            public float BaseRot;
            public float RotSpeed;
            public bool FlipX;
        }

        struct SmokeParticleSpec
        {
            public Vector3 OriginLocal;
            public float StartSize;
            public float EndSize;
            public float RiseH;
            public float DriftX;
            public float DriftZ;
            public float Period;
            public float Phase;
            public float BaseAlpha;
            public float UnderGlow;
            public float RotSpeed;
            public float BaseRot;
            public bool IsCeilingBlanket;
        }

        struct BloomHaloSpec
        {
            public Vector3 LocalPos;
            public float Size;
            public float Alpha;
            public float Phase;
            public Color Tint;
        }

        struct EmberSpec
        {
            public Vector3 BaseOffset;
            public float Size;
            public float RiseSpeed;
            public float SwayAmp;
            public float Phase;
            public float Hotness;
            public int TileIndex;
        }

        GameObject fireRoot;
        SpriteLayerMesh smokeLayer;
        SpriteLayerMesh coreLayer;
        SpriteLayerMesh bloomLayer;
        SpriteLayerMesh fireLayer;
        SpriteLayerMesh ashLayer;
        SpriteLayerMesh sparkLayer;

        SmokeParticleSpec[] smokeSpecs;
        CoreBallSpec[] coreSpecs;
        BloomHaloSpec[] bloomSpecs;
        FlameParticleSpec[] flameSpecs;
        EmberSpec[] ashSpecs;
        EmberSpec[] sparkSpecs;

        Light fireLightWest;
        Light fireLightEast;
        Light fireLightBalconyL;
        Light fireLightBalconyR;

        public void EnsureBuilt(Transform parent)
        {
            if (fireRoot != null) return;
            var mats = EnsureMaterials(respectFow: false);

            fireRoot = new GameObject("MansionMovieInfernoRoot") { hideFlags = HideFlags.DontSave };
            fireRoot.transform.SetParent(parent, false);

            BuildSpecs();

            Vector3 origin = TohnoMansionMovieStage.StageOrigin;
            Bounds bounds = new Bounds(origin + new Vector3(0f, 3.8f, 7.0f), new Vector3(36f, 14f, 30f));

            smokeLayer = CreateLayer(fireRoot.transform, "InfernoFluidSmoke", mats.SmokeMat, smokeSpecs.Length, bounds, dualUv: true);
            coreLayer = CreateLayer(fireRoot.transform, "InfernoCombustionCores", mats.CoreMat, coreSpecs.Length, bounds, dualUv: true);
            bloomLayer = CreateLayer(fireRoot.transform, "InfernoHeatBloom", mats.BloomMat, bloomSpecs.Length, bounds, dualUv: true);
            fireLayer = CreateLayer(fireRoot.transform, "InfernoFluidFlames", mats.FireMat, flameSpecs.Length, bounds, dualUv: true);
            ashLayer = CreateLayer(fireRoot.transform, "InfernoCharredAsh", mats.AshMat, ashSpecs.Length, bounds, dualUv: true);
            sparkLayer = CreateLayer(fireRoot.transform, "InfernoEmberSparks", mats.SparkMat, sparkSpecs.Length, bounds, dualUv: false);

            fireLightWest = BuildFireLight(fireRoot.transform, "MovieFireLightWest",
                origin + new Vector3(-7.6f, 2.55f, 4.8f), new Color(1.00f, 0.36f, 0.06f), range: 18.5f);
            fireLightEast = BuildFireLight(fireRoot.transform, "MovieFireLightEast",
                origin + new Vector3(7.6f, 2.55f, 5.2f), new Color(1.00f, 0.38f, 0.07f), range: 18.5f);
            fireLightBalconyL = BuildFireLight(fireRoot.transform, "MovieFireLightBalconyL",
                origin + new Vector3(-8.2f, 5.45f, 14.0f), new Color(1.00f, 0.28f, 0.04f), range: 21.0f);
            fireLightBalconyR = BuildFireLight(fireRoot.transform, "MovieFireLightBalconyR",
                origin + new Vector3(8.2f, 5.45f, 14.0f), new Color(1.00f, 0.28f, 0.04f), range: 21.0f);
        }

        public void SetVisible(bool visible)
        {
            if (fireRoot != null && fireRoot.activeSelf != visible)
                fireRoot.SetActive(visible);
            if (!visible)
                DisableLights();
        }

        public void Step(float animTime, Vector3 camRight, Vector3 camUp, float dim01, float eclipse01)
        {
            if (fireRoot == null) return;

            float roomKeep = 1f - Mathf.Clamp01(eclipse01);
            float fireKeep = roomKeep * roomKeep * Mathf.Sqrt(roomKeep);
            bool show = fireKeep > 0.01f;
            if (fireRoot.activeSelf != show)
                fireRoot.SetActive(show);

            if (!show)
            {
                DisableLights();
                return;
            }

            float intensity = Mathf.Lerp(1.0f, 0.62f, Mathf.Clamp01(dim01)) * fireKeep;
            Vector3 origin = TohnoMansionMovieStage.StageOrigin;

            UpdateSmoke(origin, animTime, camRight, camUp, intensity);
            UpdateCores(origin, animTime, camRight, camUp, intensity);
            UpdateBlooms(origin, animTime, camRight, camUp, intensity);
            UpdateFlames(origin, animTime, camRight, camUp, intensity);
            UpdateAsh(origin, animTime, camRight, camUp, intensity);
            UpdateSparks(origin, animTime, camRight, camUp, intensity);

            float flW = 0.80f + 0.13f * Mathf.Sin(animTime * 13.7f) + 0.07f * Mathf.Cos(animTime * 27.3f);
            float flE = 0.80f + 0.13f * Mathf.Cos(animTime * 12.1f + 1.2f) + 0.07f * Mathf.Sin(animTime * 24.5f);
            float flBL = 0.82f + 0.12f * Mathf.Sin(animTime * 10.3f + 2.4f) + 0.06f * Mathf.Cos(animTime * 19.7f);
            float flBR = 0.82f + 0.12f * Mathf.Cos(animTime * 11.5f + 0.6f) + 0.06f * Mathf.Sin(animTime * 22.1f);

            SetLight(fireLightWest, 16.5f * intensity * flW);
            SetLight(fireLightEast, 15.5f * intensity * flE);
            SetLight(fireLightBalconyL, 14.5f * intensity * flBL);
            SetLight(fireLightBalconyR, 13.5f * intensity * flBR);
        }

        public void Dispose(bool immediate)
        {
            SetVisible(false);
            DisposeLayer(ref smokeLayer, immediate);
            DisposeLayer(ref coreLayer, immediate);
            DisposeLayer(ref bloomLayer, immediate);
            DisposeLayer(ref fireLayer, immediate);
            DisposeLayer(ref ashLayer, immediate);
            DisposeLayer(ref sparkLayer, immediate);
            if (fireRoot != null)
            {
                TohnoQteChoreographyShared.DestroyQteObj(fireRoot, immediate);
                fireRoot = null;
            }
            fireLightWest = null;
            fireLightEast = null;
            fireLightBalconyL = null;
            fireLightBalconyR = null;
        }

        internal static void DisposeSharedAssets() => MansionCinemaFireBatch.DisposeSharedAssets();

        void BuildSpecs()
        {
            var cores = new List<CoreBallSpec>(CorePoolCount);
            int cSeed = 1;
            for (int p = 0; p < Pockets.Length; p++)
            {
                var pk = Pockets[p];
                for (int k = 0; k < pk.CoreCount; k++)
                {
                    float h1 = Hash01(cSeed * 1.93f + p * 4.7f);
                    float h2 = Hash01(cSeed * 3.11f + k * 6.3f);
                    float h3 = Hash01(cSeed * 5.41f + 19.1f);
                    cSeed++;

                    float ang = h1 * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt(h2) * pk.SpreadXZ * 0.85f;
                    cores.Add(new CoreBallSpec
                    {
                        OriginLocal = pk.LocalPos + new Vector3(Mathf.Cos(ang) * rad, 0.25f + h3 * 0.35f, Mathf.Sin(ang) * rad * 0.60f),
                        StartSize = pk.BaseSize * Mathf.Lerp(0.85f, 1.35f, h1),
                        EndSize = pk.BaseSize * Mathf.Lerp(1.65f, 2.35f, h2),
                        RiseH = pk.RiseHeight * Mathf.Lerp(0.55f, 0.95f, h3),
                        DriftX = (h1 - 0.5f) * 0.85f + (pk.LocalPos.x < 0f ? 0.28f : -0.28f),
                        DriftZ = (h2 - 0.5f) * 0.45f,
                        Period = Mathf.Lerp(1.15f, 2.05f, h3),
                        Phase = (k / (float)Mathf.Max(1, pk.CoreCount)) + h2 * 0.24f,
                        Intensity = pk.Intensity,
                        BaseRot = h1 * Mathf.PI * 2f,
                        RotSpeed = (h2 - 0.5f) * 0.65f,
                        FlipX = h3 > 0.5f,
                    });
                }
            }
            coreSpecs = cores.ToArray();

            var flames = new List<FlameParticleSpec>(FirePoolCount);
            int seedIdx = 1;
            for (int p = 0; p < Pockets.Length; p++)
            {
                var pk = Pockets[p];
                for (int k = 0; k < pk.FlameCount; k++)
                {
                    float h1 = Hash01(seedIdx * 1.37f + p * 7.1f);
                    float h2 = Hash01(seedIdx * 2.91f + k * 3.7f);
                    float h3 = Hash01(seedIdx * 4.13f + 11.3f);
                    float h4 = Hash01(seedIdx * 5.67f + 23.9f);
                    seedIdx++;

                    float ang = h1 * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt(h2) * pk.SpreadXZ;
                    Vector3 off = new Vector3(Mathf.Cos(ang) * rad, h3 * 0.30f, Mathf.Sin(ang) * rad * 0.65f);

                    int seq = (k % 3 == 0) ? (4 + (k % 3)) : (k % 4);
                    bool isWideBase = seq >= 4;
                    float sz = pk.BaseSize * Mathf.Lerp(0.75f, 1.35f, h4);
                    float w = isWideBase ? sz * 1.30f : sz * Mathf.Lerp(0.75f, 1.12f, h3);
                    float h = isWideBase ? sz * 1.25f : sz * Mathf.Lerp(1.45f, 2.05f, h2);

                    flames.Add(new FlameParticleSpec
                    {
                        OriginLocal = pk.LocalPos + off,
                        BaseW = w,
                        BaseH = h,
                        RiseH = pk.RiseHeight * Mathf.Lerp(0.55f, 1.15f, h3) * (isWideBase ? 0.55f : 1.0f),
                        DriftX = (h1 - 0.5f) * 0.95f + (pk.LocalPos.x < 0f ? 0.35f : -0.35f),
                        DriftZ = (h2 - 0.5f) * 0.45f,
                        Period = Mathf.Lerp(0.70f, 1.35f, h4),
                        Phase = (k / (float)Mathf.Max(1, pk.FlameCount)) + h3 * 0.28f,
                        Intensity = pk.Intensity * Mathf.Lerp(0.85f, 1.18f, h1),
                        SeqIndex = seq,
                        FlipX = h2 > 0.5f,
                        TiltRad = (h4 - 0.5f) * 0.24f,
                    });
                }
            }
            flameSpecs = flames.ToArray();

            var smokes = new List<SmokeParticleSpec>(SmokePoolCount);
            int sIdx = 1;
            for (int p = 0; p < Pockets.Length; p++)
            {
                var pk = Pockets[p];
                if (!pk.HeavySmoke) continue;
                const int count = 4;
                for (int k = 0; k < count; k++)
                {
                    float h1 = Hash01(sIdx * 1.73f + p * 5.3f);
                    float h2 = Hash01(sIdx * 3.17f + k * 9.1f);
                    float h3 = Hash01(sIdx * 5.29f + 17.7f);
                    sIdx++;

                    smokes.Add(new SmokeParticleSpec
                    {
                        OriginLocal = pk.LocalPos + new Vector3((h1 - 0.5f) * pk.SpreadXZ * 1.4f, 1.15f + h2 * 0.70f, (h3 - 0.5f) * 0.9f + 0.35f),
                        StartSize = pk.BaseSize * Mathf.Lerp(1.30f, 1.85f, h1),
                        EndSize = pk.BaseSize * Mathf.Lerp(2.65f, 3.85f, h2),
                        RiseH = Mathf.Lerp(3.0f, 4.8f, h3),
                        DriftX = (pk.LocalPos.x < 0f ? 0.90f : -0.90f) + (h1 - 0.5f) * 1.2f,
                        DriftZ = (h2 - 0.5f) * 0.8f,
                        Period = Mathf.Lerp(2.8f, 4.6f, h3),
                        Phase = (k / (float)count) + h1 * 0.35f,
                        BaseAlpha = Mathf.Lerp(0.24f, 0.40f, h2),
                        UnderGlow = Mathf.Lerp(0.45f, 0.85f, h1),
                        RotSpeed = (h3 - 0.5f) * 0.42f,
                        BaseRot = h1 * Mathf.PI * 2f,
                        IsCeilingBlanket = false,
                    });
                }
            }
            int ceilCount = Mathf.Max(24, SmokePoolCount - smokes.Count);
            for (int c = 0; c < ceilCount; c++)
            {
                float h1 = Hash01(c * 2.13f + 41.3f);
                float h2 = Hash01(c * 3.89f + 19.7f);
                float h3 = Hash01(c * 5.47f + 7.1f);
                smokes.Add(new SmokeParticleSpec
                {
                    OriginLocal = new Vector3(Mathf.Lerp(-14.5f, 14.5f, h1), Mathf.Lerp(5.4f, 7.6f, h2), Mathf.Lerp(2.5f, 17.5f, h3)),
                    StartSize = Mathf.Lerp(3.8f, 6.2f, h2),
                    EndSize = Mathf.Lerp(5.2f, 7.6f, h3),
                    RiseH = Mathf.Lerp(0.45f, 1.15f, h1),
                    DriftX = Mathf.Lerp(1.2f, 2.8f, h3) * (h1 > 0.5f ? -1f : 1f),
                    DriftZ = (h2 - 0.5f) * 0.9f,
                    Period = Mathf.Lerp(5.5f, 8.5f, h2),
                    Phase = h1 + h3 * 0.5f,
                    BaseAlpha = Mathf.Lerp(0.18f, 0.32f, h3),
                    UnderGlow = Mathf.Lerp(0.28f, 0.55f, h2),
                    RotSpeed = (h1 - 0.5f) * 0.18f,
                    BaseRot = h2 * Mathf.PI * 2f,
                    IsCeilingBlanket = true,
                });
            }
            smokeSpecs = smokes.ToArray();

            var blooms = new List<BloomHaloSpec>(BloomPoolCount);
            for (int p = 0; p < Pockets.Length; p++)
            {
                var pk = Pockets[p];
                if (pk.BaseSize < 1.3f) continue;
                blooms.Add(new BloomHaloSpec
                {
                    LocalPos = pk.LocalPos + new Vector3(0f, pk.BaseSize * 0.65f, 0.25f),
                    Size = pk.BaseSize * 3.4f,
                    Alpha = 0.28f * pk.Intensity,
                    Phase = p * 1.47f,
                    Tint = new Color(1.00f, 0.32f, 0.04f, 1f),
                });
            }
            blooms.Add(new BloomHaloSpec { LocalPos = new Vector3(-11.0f, 2.4f, 6.5f), Size = 9.0f, Alpha = 0.24f, Phase = 0.4f, Tint = new Color(1.00f, 0.22f, 0.03f, 1f) });
            blooms.Add(new BloomHaloSpec { LocalPos = new Vector3( 11.0f, 2.4f, 6.5f), Size = 8.6f, Alpha = 0.22f, Phase = 1.9f, Tint = new Color(1.00f, 0.24f, 0.03f, 1f) });
            blooms.Add(new BloomHaloSpec { LocalPos = new Vector3( -9.5f, 5.2f, 15.8f), Size = 9.6f, Alpha = 0.26f, Phase = 3.2f, Tint = new Color(1.00f, 0.20f, 0.03f, 1f) });
            blooms.Add(new BloomHaloSpec { LocalPos = new Vector3(  9.5f, 5.2f, 15.8f), Size = 9.2f, Alpha = 0.25f, Phase = 4.6f, Tint = new Color(1.00f, 0.20f, 0.03f, 1f) });
            bloomSpecs = blooms.ToArray();

            sparkSpecs = new EmberSpec[EmberPoolCount];
            for (int i = 0; i < EmberPoolCount; i++)
            {
                float h1 = Hash01(i * 1.43f + 3.1f);
                float h2 = Hash01(i * 2.71f + 9.7f);
                float h3 = Hash01(i * 4.19f + 17.3f);
                float h4 = Hash01(i * 5.83f + 29.1f);
                bool nearFg = i < 42;
                sparkSpecs[i] = new EmberSpec
                {
                    BaseOffset = new Vector3(
                        nearFg ? Mathf.Lerp(-5.5f, 5.5f, h1) : Mathf.Lerp(-12.5f, 12.5f, h1),
                        Mathf.Lerp(0.10f, 6.50f, h2),
                        nearFg ? Mathf.Lerp(-3.8f, 1.5f, h3) : Mathf.Lerp(1.5f, 14.5f, h3)),
                    Size = nearFg ? Mathf.Lerp(0.018f, 0.044f, h4 * h4) : Mathf.Lerp(0.032f, 0.082f, h4 * h4),
                    RiseSpeed = Mathf.Lerp(0.80f, 2.35f, h2),
                    SwayAmp = Mathf.Lerp(0.32f, 1.18f, h3),
                    Phase = h1 * Mathf.PI * 2f + h4 * 4.0f,
                    Hotness = h4,
                    TileIndex = i & 63,
                };
            }

            ashSpecs = new EmberSpec[AshPoolCount];
            for (int i = 0; i < AshPoolCount; i++)
            {
                float h1 = Hash01(i * 2.31f + 51.7f);
                float h2 = Hash01(i * 3.97f + 13.3f);
                float h3 = Hash01(i * 5.11f + 31.9f);
                float h4 = Hash01(i * 7.23f + 5.7f);
                ashSpecs[i] = new EmberSpec
                {
                    BaseOffset = new Vector3(Mathf.Lerp(-8.5f, 8.5f, h1), Mathf.Lerp(0.20f, 5.80f, h2), Mathf.Lerp(-3.2f, 9.5f, h3)),
                    Size = Mathf.Lerp(0.055f, 0.135f, h4),
                    RiseSpeed = Mathf.Lerp(0.35f, 1.05f, h2),
                    SwayAmp = Mathf.Lerp(0.45f, 1.35f, h3),
                    Phase = h1 * Mathf.PI * 2f,
                    Hotness = h4,
                    TileIndex = (i * 7) & 63,
                };
            }
        }

        void UpdateCores(Vector3 origin, float animTime, Vector3 camRight, Vector3 camUp, float intensity)
        {
            var sheet = CoreSheet;
            if (coreLayer == null || coreSpecs == null || sheet == null || sheet.Sequences.Count == 0) return;

            var seq = sheet.Sequences[0];
            for (int i = 0; i < coreSpecs.Length; i++)
            {
                var sp = coreSpecs[i];
                float age = Mathf.Repeat(animTime / sp.Period + sp.Phase, 1f);
                float easeUp = 1f - (1f - age) * (1f - age);

                Vector3 pos = origin + sp.OriginLocal + new Vector3(
                    sp.DriftX * easeUp + Mathf.Sin(animTime * 2.8f + sp.Phase * 9f) * 0.24f * age,
                    sp.RiseH * age,
                    sp.DriftZ * easeUp);

                float halfSz = Mathf.Lerp(sp.StartSize, sp.EndSize, age) * 0.5f;
                float rot = sp.BaseRot + animTime * sp.RotSpeed;
                float cR = Mathf.Cos(rot);
                float sR = Mathf.Sin(rot);
                Vector3 rAxis = (camRight * cR + camUp * sR) * halfSz;
                Vector3 uAxis = (-camRight * sR + camUp * cR) * halfSz;

                int v = i * 4;
                WriteBillboardQuad(coreLayer.Verts, v, pos + camUp * (halfSz * 0.45f), rAxis, uAxis);
                SampleSheetFrames(seq, age * 0.94f, sp.FlipX, out Vector4 rectA, out Vector4 rectB, out float blend);
                WriteQuadUvs(coreLayer.Uv0, v, rectA);
                WriteQuadUvs(coreLayer.Uv1, v, rectB);

                float heat = Mathf.Clamp01((1f - age * 0.78f) * sp.Intensity);
                float alpha = ViewRuntimeUtils.SmoothRange01(0f, 0.16f, age) * (1f - ViewRuntimeUtils.SmoothRange01(0.65f, 1.0f, age))
                            * Mathf.Clamp01(intensity * 0.78f);

                WriteQuadMeta(coreLayer.Uv2, v, blend, heat);
                WriteQuadColor(coreLayer.Colors, v, new Color(1f, 1f, 1f, alpha));
            }
            coreLayer.Commit(coreSpecs.Length, uploadUv01: true, uploadUv2: true);
        }

        void UpdateFlames(Vector3 origin, float animTime, Vector3 camRight, Vector3 camUp, float intensity)
        {
            var sheet = FireSheet;
            if (fireLayer == null || flameSpecs == null || sheet == null || sheet.Sequences.Count == 0) return;

            int seqCount = sheet.Sequences.Count;
            for (int i = 0; i < flameSpecs.Length; i++)
            {
                var sp = flameSpecs[i];
                float age = Mathf.Repeat(animTime / sp.Period + sp.Phase, 1f);
                float easeUp = 1f - (1f - age) * (1f - age);

                float swirl = Mathf.Sin(animTime * 4.2f + sp.Phase * 12f + i * 0.7f) * 0.24f * age;
                Vector3 pos = origin + sp.OriginLocal + new Vector3(
                    sp.DriftX * easeUp + swirl,
                    sp.RiseH * age,
                    sp.DriftZ * easeUp);

                float grow = Mathf.Lerp(0.72f, 1.24f, Mathf.Sin(age * Mathf.PI * 0.85f));
                float taperW = Mathf.Lerp(1.08f, 0.56f, age * age);
                float hw = sp.BaseW * 0.5f * grow * taperW;
                float hh = sp.BaseH * 0.5f * grow * Mathf.Lerp(0.84f, 1.26f, age);

                float cR = Mathf.Cos(sp.TiltRad);
                float sR = Mathf.Sin(sp.TiltRad);
                Vector3 rAxis = (camRight * cR + camUp * sR) * hw;
                Vector3 uAxis = (-camRight * sR + camUp * cR) * hh;

                int v = i * 4;
                WriteBillboardQuad(fireLayer.Verts, v, pos + camUp * (hh * 0.70f), rAxis, uAxis);
                SampleSheetFrames(sheet.Sequences[sp.SeqIndex % seqCount], age, sp.FlipX, out Vector4 rectA, out Vector4 rectB, out float blend);
                WriteQuadUvs(fireLayer.Uv0, v, rectA);
                WriteQuadUvs(fireLayer.Uv1, v, rectB);

                float heat = Mathf.Clamp01((1f - age * 0.84f) * sp.Intensity);
                float alpha = ViewRuntimeUtils.SmoothRange01(0f, 0.14f, age) * (1f - ViewRuntimeUtils.SmoothRange01(0.58f, 1.0f, age))
                            * Mathf.Clamp01(intensity * sp.Intensity * 0.34f);

                WriteQuadMeta(fireLayer.Uv2, v, blend, heat);
                WriteQuadColor(fireLayer.Colors, v, new Color(1f, 1f, 1f, alpha));
            }
            fireLayer.Commit(flameSpecs.Length, uploadUv01: true, uploadUv2: true);
        }

        void UpdateSmoke(Vector3 origin, float animTime, Vector3 camRight, Vector3 camUp, float intensity)
        {
            var sheet = SmokeSheet;
            if (smokeLayer == null || smokeSpecs == null || sheet == null || sheet.Sequences.Count == 0) return;

            var seq = sheet.Sequences[0];
            for (int i = 0; i < smokeSpecs.Length; i++)
            {
                var sp = smokeSpecs[i];
                float age = Mathf.Repeat(animTime / sp.Period + sp.Phase, 1f);
                Vector3 pos = origin + sp.OriginLocal + new Vector3(
                    sp.DriftX * age + Mathf.Sin(animTime * 0.9f + sp.Phase * 6f) * 0.35f,
                    sp.RiseH * age,
                    sp.DriftZ * age);

                float halfSz = Mathf.Lerp(sp.StartSize, sp.EndSize, age) * 0.5f;
                float rot = sp.BaseRot + animTime * sp.RotSpeed;
                float cR = Mathf.Cos(rot);
                float sR = Mathf.Sin(rot);
                Vector3 rAxis = (camRight * cR + camUp * sR) * halfSz;
                Vector3 uAxis = (-camRight * sR + camUp * cR) * halfSz;

                int v = i * 4;
                WriteBillboardQuad(smokeLayer.Verts, v, pos, rAxis, uAxis);
                SampleSheetFrames(seq, Mathf.Repeat(age + sp.Phase, 1f), (i & 1) == 0, out Vector4 rectA, out Vector4 rectB, out float blend);
                WriteQuadUvs(smokeLayer.Uv0, v, rectA);
                WriteQuadUvs(smokeLayer.Uv1, v, rectB);

                float env = sp.IsCeilingBlanket
                    ? (ViewRuntimeUtils.SmoothRange01(0f, 0.22f, age) * (1f - ViewRuntimeUtils.SmoothRange01(0.74f, 1.0f, age)))
                    : (ViewRuntimeUtils.SmoothRange01(0f, 0.18f, age) * (1f - ViewRuntimeUtils.SmoothRange01(0.65f, 1.0f, age)));
                float alpha = Mathf.Clamp01(env * sp.BaseAlpha * intensity);
                float underGlow = sp.UnderGlow * (1f - age * 0.72f) * intensity;

                WriteQuadMeta(smokeLayer.Uv2, v, blend, underGlow);
                WriteQuadColor(smokeLayer.Colors, v, new Color(1f, 1f, 1f, alpha));
            }
            smokeLayer.Commit(smokeSpecs.Length, uploadUv01: true, uploadUv2: true);
        }

        void UpdateBlooms(Vector3 origin, float animTime, Vector3 camRight, Vector3 camUp, float intensity)
        {
            if (bloomLayer == null || bloomSpecs == null) return;

            for (int i = 0; i < bloomSpecs.Length; i++)
            {
                var sp = bloomSpecs[i];
                float pulse = 0.82f + 0.13f * Mathf.Sin(animTime * 8.4f + sp.Phase * 2.1f)
                            + 0.05f * Mathf.Cos(animTime * 17.3f + sp.Phase);
                float halfSz = sp.Size * 0.5f * (0.94f + 0.08f * pulse);
                int v = i * 4;
                WriteBillboardQuad(bloomLayer.Verts, v, origin + sp.LocalPos, camRight * halfSz, camUp * halfSz);
                float a = Mathf.Clamp01(sp.Alpha * pulse * intensity);
                WriteQuadColor(bloomLayer.Colors, v, new Color(sp.Tint.r, sp.Tint.g, sp.Tint.b, a));
            }
            bloomLayer.Commit(bloomSpecs.Length, uploadUv01: false, uploadUv2: false);
        }

        void UpdateAsh(Vector3 origin, float animTime, Vector3 camRight, Vector3 camUp, float intensity)
        {
            if (ashLayer == null || ashSpecs == null) return;

            for (int i = 0; i < ashSpecs.Length; i++)
            {
                var sp = ashSpecs[i];
                float cycleY = Mathf.Repeat(sp.BaseOffset.y + animTime * sp.RiseSpeed, 6.2f);
                float lifeU = cycleY / 6.2f;
                float env = ViewRuntimeUtils.SmoothRange01(0f, 0.10f, lifeU) * (1f - ViewRuntimeUtils.SmoothRange01(0.80f, 1.0f, lifeU));

                float swirl = animTime * (1.1f + sp.Hotness * 0.65f) + sp.Phase;
                Vector3 pos = origin + new Vector3(
                    sp.BaseOffset.x + Mathf.Sin(swirl) * sp.SwayAmp,
                    cycleY,
                    sp.BaseOffset.z + Mathf.Cos(swirl * 0.72f) * sp.SwayAmp * 0.6f);

                float rot = animTime * (1.8f + sp.Hotness * 2.4f) + sp.Phase * 3f;
                float cR = Mathf.Cos(rot);
                float sR = Mathf.Sin(rot);
                float halfSz = sp.Size * 0.5f;
                int v = i * 4;
                WriteBillboardQuad(ashLayer.Verts, v, pos, (camRight * cR + camUp * sR) * halfSz, (-camRight * sR + camUp * cR) * halfSz);

                int col = sp.TileIndex & 7;
                int row = (sp.TileIndex >> 3) & 7;
                Vector4 rect = new Vector4(
                    col * 0.125f + 0.004f,
                    1f - (row + 1) * 0.125f + 0.004f,
                    (col + 1) * 0.125f - 0.004f,
                    1f - row * 0.125f - 0.004f);
                WriteQuadUvs(ashLayer.Uv0, v, rect);
                WriteQuadUvs(ashLayer.Uv1, v, rect);

                float emberPulse = (0.45f + 0.55f * Mathf.Sin(animTime * 5.0f + sp.Phase * 4f)) * sp.Hotness;
                WriteQuadMeta(ashLayer.Uv2, v, 0f, emberPulse * intensity);
                WriteQuadColor(ashLayer.Colors, v, new Color(0.85f, 0.72f, 0.65f, Mathf.Clamp01(env * intensity * 0.94f)));
            }
            ashLayer.Commit(ashSpecs.Length, uploadUv01: true, uploadUv2: true);
        }

        void UpdateSparks(Vector3 origin, float animTime, Vector3 camRight, Vector3 camUp, float intensity)
        {
            if (sparkLayer == null || sparkSpecs == null) return;

            for (int i = 0; i < sparkSpecs.Length; i++)
            {
                var sp = sparkSpecs[i];
                float cycleY = Mathf.Repeat(sp.BaseOffset.y + animTime * sp.RiseSpeed, 6.6f);
                float lifeU = cycleY / 6.6f;
                float env = ViewRuntimeUtils.SmoothRange01(0f, 0.08f, lifeU) * (1f - ViewRuntimeUtils.SmoothRange01(0.75f, 1.0f, lifeU));

                float swirl = animTime * (1.55f + sp.Hotness * 0.95f) + sp.Phase;
                float dx = Mathf.Cos(swirl) * sp.SwayAmp * 0.25f;
                Vector3 pos = origin + new Vector3(
                    sp.BaseOffset.x + Mathf.Sin(swirl) * sp.SwayAmp,
                    cycleY,
                    sp.BaseOffset.z + Mathf.Cos(swirl * 0.80f) * sp.SwayAmp * 0.65f);

                float twinkle = 0.52f + 0.48f * Mathf.Sin(animTime * (6.2f + sp.Hotness * 5.0f) + sp.Phase * 2.3f);
                float alpha = Mathf.Clamp01(env * twinkle * intensity * 0.98f);
                Color c = Color.Lerp(
                    new Color(1.00f, 0.22f, 0.02f, alpha),
                    new Color(1.00f, 0.68f, 0.12f, alpha),
                    sp.Hotness * (1f - lifeU * 0.40f));

                float hw = sp.Size * 0.88f;
                float hh = sp.Size * (1.45f + sp.Hotness * 0.62f);
                Vector3 upTilt = (camUp + camRight * Mathf.Clamp(dx, -0.45f, 0.45f)).normalized;
                int v = i * 4;
                WriteBillboardQuad(sparkLayer.Verts, v, pos, camRight * hw, upTilt * hh);
                WriteQuadColor(sparkLayer.Colors, v, c);
            }
            sparkLayer.Commit(sparkSpecs.Length, uploadUv01: false, uploadUv2: false);
        }

        void DisableLights()
        {
            if (fireLightWest != null) fireLightWest.enabled = false;
            if (fireLightEast != null) fireLightEast.enabled = false;
            if (fireLightBalconyL != null) fireLightBalconyL.enabled = false;
            if (fireLightBalconyR != null) fireLightBalconyR.enabled = false;
        }

        static void SetLight(Light l, float intensity)
        {
            if (l == null) return;
            l.enabled = intensity > 0.02f;
            l.intensity = intensity;
        }

        static Light BuildFireLight(Transform parent, string name, Vector3 worldPos, Color color, float range)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = 14.0f;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
