using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Procedural Sumi-E Hitokiri VFX engine for Okada Izo:
    /// two-pass (Sumi-E ink silhouette backing + blazing HDR razor core) 3D curved slash crescents,
    /// sculpted flying WindBlade waves, sonic dash cones, Sekiro-style blade-clash parry stars,
    /// guard-stance calligraphy rings, floating Blood-Scar sigils, erupting blood-ink spires,
    /// directional sparks, and pooled dynamic URP point-light flashes.
    /// All GPU resources use <see cref="HideFlags.HideAndDontSave"/> and dispose cleanly on
    /// domain reload and <see cref="UnitViews"/> teardown.
    /// </summary>
    internal static class OkadaVfxEngine
    {
        enum ElemKind : byte
        {
            Slash160,
            Slash220,
            WindWave,
            DashCone,
            DashFins,
            ParryStar,
            ShockRing,
            BloodSpire,
            InkSmoke,
            GroundXCrack,
            SpaceTear,
            Spark,
        }

        struct FxElem
        {
            public ElemKind Kind;
            public int OwnerUnitId;
            public float Age, Duration, Phase, PhaseSpeed;
            public Vector3 Pos, Vel, StartScale, EndScale;
            public Quaternion Rot;
            public float Drag, Gravity, Intensity, Alpha, SpinZDeg;
            public Color Core, Mid, Edge, Ink;
            public bool Crimson;
            public bool Billboard;
            public bool TwoPass;
        }

        struct FlashLightSlot
        {
            public Light Light;
            public float Age, Duration, PeakIntensity;
        }

        const int MaxElems = 420;
        const int MaxLights = 6;

        struct DrapedDiscSlot
        {
            public Mesh Mesh;
            public Vector3 Center;
            public float Radius;
            public float Lift;
            public int LastUsedFrame;
            public Vector3[] Verts;
        }

        const int DrapedDiscSlots = 6;
        const int DrapedSegs = 36;
        static readonly float[] DrapedRings = { 0.36f, 0.72f, 1.0f };
        static readonly DrapedDiscSlot[] drapedDiscs = new DrapedDiscSlot[DrapedDiscSlots];
        static int[] drapedTris;
        static Vector2[] drapedUvs;
        static Color[] drapedCols;

        static readonly List<FxElem> activeElems = new List<FxElem>(256);
        static readonly FlashLightSlot[] flashLights = new FlashLightSlot[MaxLights];
        static GameObject lightPoolRoot;

        static bool initialized;
        static bool reloadHooked;
        static Texture2D brushTex;
        static Mesh meshSlash160, meshSlash220, meshWindWave, meshDashCone, meshDashFins, meshBloodSpire, meshSpaceTear;
        static Material matSlashAdd, matSlashInk, matDashAdd, matDashInk;
        static MaterialPropertyBlock mpb;

        static readonly int IdBrushTex = Shader.PropertyToID("_BrushTex");
        static readonly int IdCoreColor = Shader.PropertyToID("_CoreColor");
        static readonly int IdMidColor = Shader.PropertyToID("_MidColor");
        static readonly int IdEdgeColor = Shader.PropertyToID("_EdgeColor");
        static readonly int IdInkColor = Shader.PropertyToID("_InkColor");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdIntensity = Shader.PropertyToID("_Intensity");
        static readonly int IdPassMode = Shader.PropertyToID("_PassMode");
        static readonly int IdWaveMode = Shader.PropertyToID("_WaveMode");
        static readonly int IdMode = Shader.PropertyToID("_Mode");

        // Calibrated Okada Signature Palettes (slightly translucent ink backing so heroes stay readable):
        // Base (no Manslayer): noble white-silver-slate-blue katana steel + dark graphite-indigo Sumi-E ink!
        // Manslayer (D active): ferocious arterial crimson-scarlet + obsidian blood-ink + incandescent gold-crimson edge!
        static readonly Color SteelCore = new Color(3.2f, 3.4f, 3.9f, 1f);
        static readonly Color SteelMid = new Color(0.88f, 1.18f, 1.80f, 1f);
        static readonly Color SteelEdge = new Color(0.28f, 0.38f, 0.78f, 1f);
        static readonly Color SteelInk = new Color(0.028f, 0.036f, 0.068f, 0.80f);

        static readonly Color BloodCore = new Color(3.1f, 2.15f, 1.45f, 1f);
        static readonly Color BloodMid = new Color(1.95f, 0.14f, 0.08f, 1f);
        static readonly Color BloodEdge = new Color(0.80f, 0.02f, 0.06f, 1f);
        static readonly Color BloodInk = new Color(0.020f, 0.004f, 0.010f, 0.82f);

        static readonly Color GoldParryCore = new Color(3.8f, 3.2f, 1.9f, 1f);
        static readonly Color GoldParryMid = new Color(2.4f, 0.92f, 0.16f, 1f);
        static readonly Color GoldParryEdge = new Color(1.15f, 0.09f, 0.07f, 1f);

        static readonly Color CleanseCore = new Color(3.2f, 2.9f, 2.1f, 1f);
        static readonly Color CleanseMid = new Color(1.95f, 1.25f, 0.35f, 1f);
        static readonly Color CleanseEdge = new Color(0.85f, 0.18f, 0.08f, 1f);

        static void EnsureAssets()
        {
            if (initialized && matSlashAdd != null && matDashAdd != null && brushTex != null && meshSlash160 != null)
                return;

            initialized = true;
            HookReload();

            if (brushTex == null) brushTex = GenerateSumiBrushTexture(256);

            var shSlash = ViewRuntimeUtils.ResolveShader("Vfx/Okada/OkadaSlash", "Fbt/OkadaSlash");
            var shDash = ViewRuntimeUtils.ResolveShader("Vfx/Okada/OkadaDashVfx", "Fbt/OkadaDashVfx");

            if (shSlash != null)
            {
                if (matSlashInk == null) matSlashInk = CreateMat(shSlash, "OkadaSlashInk", 3060, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, passMode: 1f);
                if (matSlashAdd == null) matSlashAdd = CreateMat(shSlash, "OkadaSlashAdd", 3061, BlendMode.SrcAlpha, BlendMode.One, passMode: 0f);
            }
            if (shDash != null)
            {
                if (matDashInk == null) matDashInk = CreateMat(shDash, "OkadaDashInk", 3062, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, passMode: 1f);
                if (matDashAdd == null) matDashAdd = CreateMat(shDash, "OkadaDashAdd", 3063, BlendMode.SrcAlpha, BlendMode.One, passMode: 0f);
            }

            if (meshSlash160 == null) meshSlash160 = BuildCurvedSlashArcMesh("OkadaSlash160", 165f, 0.42f, 1.0f, 0.18f, 40);
            if (meshSlash220 == null) meshSlash220 = BuildCurvedSlashArcMesh("OkadaSlash220", 225f, 0.36f, 1.0f, 0.26f, 48);
            if (meshWindWave == null) meshWindWave = BuildWindWaveMesh("OkadaWindWave", 145f, 32);
            if (meshDashCone == null) meshDashCone = BuildConeMesh("OkadaDashCone", 0.03f, 0.68f, 1.0f, 28, 10, openTip: true);
            if (meshDashFins == null) meshDashFins = BuildDashFinMesh("OkadaDashFins", 4, 12);
            if (meshBloodSpire == null) meshBloodSpire = BuildBloodSpireMesh("OkadaBloodSpire", 16, 12);
            if (meshSpaceTear == null) meshSpaceTear = BuildCrossedBeamMesh("OkadaSpaceTear");
        }

        static Material CreateMat(Shader sh, string name, int queue, BlendMode src, BlendMode dst, float passMode)
        {
            var m = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
            m.SetTexture(IdBrushTex, brushTex);
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat(IdPassMode, passMode);
            return m;
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        internal static Texture2D BrushTex { get { EnsureAssets(); return brushTex; } }
        internal static Material DashAddMat { get { EnsureAssets(); return matDashAdd; } }
        internal static Material DashInkMat { get { EnsureAssets(); return matDashInk; } }
        internal static Material SlashAddMat { get { EnsureAssets(); return matSlashAdd; } }
        internal static Material SlashInkMat { get { EnsureAssets(); return matSlashInk; } }
        internal static Mesh DashConeMesh { get { EnsureAssets(); return meshDashCone; } }
        internal static Mesh SpaceTearMesh { get { EnsureAssets(); return meshSpaceTear; } }
        internal static Mesh Slash220Mesh { get { EnsureAssets(); return meshSlash220; } }
        internal static Mesh BloodSpireMesh { get { EnsureAssets(); return meshBloodSpire; } }
        internal static Mesh GetDrapedDisc(Vector3 center, float radiusMeters, float liftMeters) { EnsureAssets(); return GetTerrainDrapedDisc(center, radiusMeters, liftMeters); }
        internal static void TriggerFlashLight(Vector3 pos, Color color, float intensity, float range, float duration) => SpawnFlashLight(pos, color, intensity, range, duration);

        public static void PrewarmAssets()
        {
            EnsureAssets();
            OkadaImpaleVfx.PrewarmAssets();
            if (matSlashInk != null) VfxPlayer.EnqueueMaterialWarmup(matSlashInk);
            if (matSlashAdd != null) VfxPlayer.EnqueueMaterialWarmup(matSlashAdd);
            if (matDashInk != null) VfxPlayer.EnqueueMaterialWarmup(matDashInk);
            if (matDashAdd != null) VfxPlayer.EnqueueMaterialWarmup(matDashAdd);
        }

        public static void DisposeSharedAssets()
        {
            activeElems.Clear();
            OkadaTalentVfx.Clear();
            OkadaImpaleVfx.DisposeSharedAssets();
            ViewRuntimeUtils.DestroySafe(ref brushTex);
            ViewRuntimeUtils.DestroySafe(ref meshSlash160);
            ViewRuntimeUtils.DestroySafe(ref meshSlash220);
            ViewRuntimeUtils.DestroySafe(ref meshWindWave);
            ViewRuntimeUtils.DestroySafe(ref meshDashCone);
            ViewRuntimeUtils.DestroySafe(ref meshDashFins);
            ViewRuntimeUtils.DestroySafe(ref meshBloodSpire);
            ViewRuntimeUtils.DestroySafe(ref meshSpaceTear);
            ViewRuntimeUtils.DestroySafe(ref matSlashAdd);
            ViewRuntimeUtils.DestroySafe(ref matSlashInk);
            ViewRuntimeUtils.DestroySafe(ref matDashAdd);
            ViewRuntimeUtils.DestroySafe(ref matDashInk);
            if (lightPoolRoot != null)
            {
                ViewRuntimeUtils.DestroySafe(lightPoolRoot);
                lightPoolRoot = null;
            }
            for (int i = 0; i < flashLights.Length; i++) flashLights[i] = default;
            for (int i = 0; i < drapedDiscs.Length; i++)
            {
                ViewRuntimeUtils.DestroySafe(ref drapedDiscs[i].Mesh);
                drapedDiscs[i] = default;
            }
            initialized = false;
        }

        public static void ClearForUnit(int unitId)
        {
            for (int i = activeElems.Count - 1; i >= 0; i--)
                if (activeElems[i].OwnerUnitId == unitId) activeElems.RemoveAt(i);
        }

        static void GetPalette(bool crimson, out Color core, out Color mid, out Color edge, out Color ink)
        {
            if (crimson) { core = BloodCore; mid = BloodMid; edge = BloodEdge; ink = BloodInk; }
            else { core = SteelCore; mid = SteelMid; edge = SteelEdge; ink = SteelInk; }
        }

        static void PushElem(in FxElem elem)
        {
            if (activeElems.Count >= MaxElems) activeElems.RemoveAt(0);
            activeElems.Add(elem);
        }

        static void SpawnFlashLight(Vector3 pos, Color color, float intensity, float range, float duration)
        {
            if (!Application.isPlaying) return;
            if (lightPoolRoot == null)
            {
                lightPoolRoot = new GameObject("OkadaVfxLights") { hideFlags = HideFlags.HideAndDontSave };
            }
            int slot = 0;
            float oldest = -1f;
            for (int i = 0; i < flashLights.Length; i++)
            {
                if (flashLights[i].Light == null || !flashLights[i].Light.enabled) { slot = i; break; }
                float frac = flashLights[i].Duration > 0f ? flashLights[i].Age / flashLights[i].Duration : 1f;
                if (frac > oldest) { oldest = frac; slot = i; }
            }
            if (flashLights[slot].Light == null)
            {
                var go = new GameObject($"OkadaFlash_{slot}") { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(lightPoolRoot.transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                flashLights[slot].Light = l;
            }
            var light = flashLights[slot].Light;
            float scaledIntensity = intensity * 0.80f;
            light.transform.position = pos;
            light.color = color;
            light.range = range;
            light.intensity = scaledIntensity;
            light.enabled = true;
            flashLights[slot].Age = 0f;
            flashLights[slot].Duration = Mathf.Max(0.04f, duration);
            flashLights[slot].PeakIntensity = scaledIntensity;
        }

        // ── High-Craft Preset Spawners ──────────────────────────────────────

        /// <summary>Sekiro/Fate razor 4-point blade-clash star + dual tilted shockwave rings + hot flying steel sparks.</summary>
        public static void SpawnParryClash(int unitId, Vector3 pos, Quaternion facingRot, bool crimson)
        {
            EnsureAssets();
            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 sparkPos = pos + fwd * 0.65f + Vector3.up * 1.25f;

            // 1. Blazing anisotropic 4-point blade-clash star (billboarded)
            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.28f, PhaseSpeed = 1.6f,
                Pos = sparkPos, Rot = Quaternion.identity,
                StartScale = new Vector3(1.1f, 1.1f, 1f), EndScale = new Vector3(3.4f, 3.4f, 1f),
                Intensity = 2.4f, Alpha = 1f, Billboard = true, TwoPass = true,
                Core = GoldParryCore, Mid = GoldParryMid, Edge = GoldParryEdge, Ink = BloodInk, Crimson = true,
            });
            // Counter-rotated secondary crisp star
            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.22f, Phase = 0.78f, PhaseSpeed = -2.2f,
                Pos = sparkPos, Rot = Quaternion.identity,
                StartScale = new Vector3(0.8f, 0.8f, 1f), EndScale = new Vector3(2.3f, 2.3f, 1f),
                Intensity = 2.0f, Alpha = 0.95f, Billboard = true, TwoPass = false,
                Core = SteelCore, Mid = GoldParryMid, Edge = BloodEdge, Ink = BloodInk, Crimson = true,
            });

            // 2. Dual tilted shockwave rings
            Quaternion ringRotA = facingRot * Quaternion.Euler(78f, 0f, 18f);
            Quaternion ringRotB = facingRot * Quaternion.Euler(-15f, 20f, -24f);
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.34f, PhaseSpeed = 2.0f,
                Pos = sparkPos, Rot = ringRotA,
                StartScale = new Vector3(0.6f, 0.6f, 1f), EndScale = new Vector3(3.6f, 3.6f, 1f),
                Intensity = 1.85f, Alpha = 1f, TwoPass = true,
                Core = GoldParryCore, Mid = crimson ? BloodMid : GoldParryMid, Edge = BloodEdge, Ink = BloodInk,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.28f, PhaseSpeed = -2.4f,
                Pos = sparkPos, Rot = ringRotB,
                StartScale = new Vector3(0.5f, 0.5f, 1f), EndScale = new Vector3(2.6f, 2.6f, 1f),
                Intensity = 1.6f, Alpha = 0.9f, TwoPass = true,
                Core = SteelCore, Mid = GoldParryMid, Edge = BloodEdge, Ink = BloodInk,
            });

            // 3. 14 hot metallic blade-clash sparks spraying radially
            SpawnSparks(unitId, sparkPos, fwd, 14, speedMin: 5.5f, speedMax: 12.5f, lifeMin: 0.22f, lifeMax: 0.44f,
                GoldParryCore, GoldParryMid, BloodEdge, gravity: 11f, spread: 1.0f);
            SpawnFlashLight(sparkPos, new Color(1f, 0.72f, 0.35f), 8.5f, 7.5f, 0.16f);
        }

        /// <summary>Radiant golden Sekiro Perfect Parry burst when Okada deflects within the 0.10 s impact window.</summary>
        public static void SpawnPerfectParryBurst(int unitId, Vector3 pos, Quaternion facingRot)
        {
            EnsureAssets();
            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 sparkPos = pos + fwd * 0.65f + Vector3.up * 1.32f;
            var warmGoldEdge = new Color(1.45f, 0.68f, 0.08f, 1f);

            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.36f, PhaseSpeed = 1.9f,
                Pos = sparkPos, Rot = Quaternion.identity,
                StartScale = new Vector3(1.4f, 1.4f, 1f), EndScale = new Vector3(4.6f, 4.6f, 1f),
                Intensity = 2.8f, Alpha = 1f, Billboard = true, TwoPass = true,
                Core = GoldParryCore, Mid = GoldParryMid, Edge = warmGoldEdge, Ink = BloodInk, Crimson = false,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.40f, PhaseSpeed = 2.4f,
                Pos = sparkPos, Rot = facingRot * Quaternion.Euler(82f, 0f, 0f),
                StartScale = new Vector3(0.7f, 0.7f, 1f), EndScale = new Vector3(4.8f, 4.8f, 1f),
                Intensity = 2.2f, Alpha = 1f, TwoPass = true,
                Core = GoldParryCore, Mid = GoldParryMid, Edge = warmGoldEdge, Ink = BloodInk,
            });
            SpawnSparks(unitId, sparkPos, fwd, 18, speedMin: 7.0f, speedMax: 15.5f, lifeMin: 0.26f, lifeMax: 0.50f,
                GoldParryCore, GoldParryMid, warmGoldEdge, gravity: 9.5f, spread: 1.15f);
            SpawnFlashLight(sparkPos, new Color(1f, 0.84f, 0.38f), 11.5f, 9.0f, 0.22f);
        }

        /// <summary>Crimson technique-absorption burst when a skill is stolen into Shimatsuken R.</summary>
        public static void SpawnStealAbsorption(int unitId, Vector3 pos)
        {
            EnsureAssets();
            Vector3 chest = pos + Vector3.up * 1.15f;
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.36f, PhaseSpeed = 3.2f,
                Pos = chest, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(3.6f, 3.6f, 1f), EndScale = new Vector3(0.35f, 0.35f, 1f),
                Intensity = 2.0f, Alpha = 0.95f, TwoPass = true,
                Core = BloodCore, Mid = BloodMid, Edge = BloodEdge, Ink = BloodInk,
            });
            SpawnSparks(unitId, chest, Vector3.up, 10, 3.5f, 7.5f, 0.25f, 0.48f, BloodCore, BloodMid, BloodEdge, gravity: -2f, spread: 1.1f);
            SpawnFlashLight(chest, new Color(1f, 0.18f, 0.22f), 7f, 6.5f, 0.22f);
        }

        /// <summary>Powerful Getsuga-style iaido wind-wave release: wide 220° crescent arc + recoil shockwave + ink cloud + forward sparks!</summary>
        public static void SpawnWindCastArc(int unitId, Vector3 pos, Quaternion facingRot, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 center = pos + Vector3.up * 1.15f + fwd * 0.65f;
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.42f, PhaseSpeed = 2.4f,
                Pos = center, Rot = facingRot * Quaternion.Euler(0f, 0f, -14f),
                StartScale = new Vector3(3.1f, 1.35f, 3.1f), EndScale = new Vector3(4.5f, 1.55f, 4.5f),
                Intensity = 1.55f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash160, OwnerUnitId = unitId, Duration = 0.30f, Phase = 0.18f, PhaseSpeed = 3.2f,
                Pos = center + Vector3.up * 0.2f, Rot = facingRot * Quaternion.Euler(6f, 0f, 18f),
                StartScale = new Vector3(2.4f, 1.0f, 2.4f), EndScale = new Vector3(3.6f, 1.2f, 3.6f),
                Intensity = 1.50f, Alpha = 0.92f, TwoPass = false,
                Core = crimson ? GoldParryCore : core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            // Ground recoil wave under Okada's stance
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.38f, PhaseSpeed = 2.2f,
                Pos = pos + Vector3.up * 0.12f, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(0.8f, 0.8f, 1f), EndScale = new Vector3(4.2f, 4.2f, 1f),
                Intensity = 1.65f, Alpha = 0.95f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnInkSmokeBurst(unitId, center, fwd, 6, 2.2f, 5.4f, 1.4f, 3.1f, 0.50f, core, mid, edge, ink);
            SpawnSparks(unitId, center + fwd * 0.9f, fwd, 18, 7.5f, 16f, 0.22f, 0.45f, core, mid, edge, gravity: 5f, spread: 0.65f);
            SpawnFlashLight(center + fwd * 0.7f, crimson ? new Color(1f, 0.20f, 0.18f) : new Color(0.45f, 0.82f, 1f), 9.0f, 8.5f, 0.20f);
        }

        /// <summary>Razor impact slash when WindBlade or DashSlash hits an enemy.</summary>
        public static void SpawnImpactSlash(int unitId, Vector3 pos, Quaternion facingRot, bool crimson, float scale = 1.0f)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 hitPos = pos + Vector3.up * 1.10f;
            float roll = ((unitId * 47 + activeElems.Count * 73) % 90) - 45f;
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.34f, PhaseSpeed = 2.6f,
                Pos = hitPos, Rot = facingRot * Quaternion.Euler(0f, 0f, roll),
                StartScale = new Vector3(1.75f, 0.92f, 1.75f) * scale, EndScale = new Vector3(2.80f, 1.12f, 2.80f) * scale,
                Intensity = 1.45f, Alpha = 0.92f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.24f, PhaseSpeed = 2.0f,
                Pos = hitPos, Rot = Quaternion.identity,
                StartScale = new Vector3(0.75f, 0.75f, 1f) * scale, EndScale = new Vector3(2.25f, 2.25f, 1f) * scale,
                Intensity = 1.95f, Alpha = 0.92f, Billboard = true, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            if (scale >= 1.0f)
                SpawnInkSmokeBurst(unitId, hitPos, facingRot * Vector3.forward, 4, 1.6f, 4.2f, 1.1f * scale, 2.4f * scale, 0.42f, core, mid, edge, ink);
            SpawnSparks(unitId, hitPos, facingRot * Vector3.forward, 14, 5.5f, 13f, 0.20f, 0.42f, core, mid, edge, gravity: 9f, spread: 0.95f);
        }

        /// <summary>DashSlash / ShadowAmbush burst cone + trailing shockwave ring at launch or finish.</summary>
        public static void SpawnDashBurst(int unitId, Vector3 pos, Quaternion facingRot, bool crimson, bool isFinish = false)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 center = pos + Vector3.up * 0.95f;

            if (!isFinish)
            {
                // Crisp Sumi-E takeoff burst (zero static floating cones!): air-rending slash + tight Mach rings + directional sparks & ink!
                PushElem(new FxElem
                {
                    Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.26f, PhaseSpeed = 3.4f,
                    Pos = center + fwd * 0.45f, Rot = facingRot * Quaternion.Euler(0f, 0f, -24f),
                    StartScale = new Vector3(1.9f, 0.9f, 1.9f), EndScale = new Vector3(3.1f, 1.1f, 3.1f),
                    Intensity = 1.45f, Alpha = 0.98f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
                // Tight coaxial Mach launch ring perpendicular to dash vector
                PushElem(new FxElem
                {
                    Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.26f, PhaseSpeed = 2.6f,
                    Pos = center, Rot = facingRot,
                    StartScale = new Vector3(0.55f, 0.55f, 1f), EndScale = new Vector3(2.8f, 2.8f, 1f),
                    Intensity = 1.65f, Alpha = 0.94f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink,
                });
                SpawnSparks(unitId, center, -fwd, 18, 6.0f, 14.5f, 0.18f, 0.40f, core, mid, edge, gravity: 5f, spread: 0.85f);
                SpawnInkSmokeBurst(unitId, center, -fwd, 5, 1.8f, 4.2f, 1.0f, 2.3f, 0.38f, core, mid, edge, ink);
                SpawnFlashLight(center, crimson ? new Color(1f, 0.20f, 0.18f) : new Color(0.75f, 0.88f, 1f), 7.5f, 7.5f, 0.16f);
            }
            else
            {
                // Sharp iaido skid-brake: ground brake ring + twin crossed finisher arcs + dust burst!
                PushElem(new FxElem
                {
                    Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.38f, PhaseSpeed = 2.0f,
                    Pos = pos + Vector3.up * 0.10f, Rot = Quaternion.Euler(90f, 0f, 0f),
                    StartScale = new Vector3(0.8f, 0.8f, 1f), EndScale = new Vector3(4.2f, 4.2f, 1f),
                    Intensity = 1.60f, Alpha = 0.95f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink,
                });
                PushElem(new FxElem
                {
                    Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.38f, PhaseSpeed = 2.5f,
                    Pos = center + fwd * 0.55f, Rot = facingRot * Quaternion.Euler(0f, 0f, 20f),
                    StartScale = new Vector3(2.6f, 1.2f, 2.6f), EndScale = new Vector3(4.1f, 1.4f, 4.1f),
                    Intensity = 1.50f, Alpha = 0.98f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
                PushElem(new FxElem
                {
                    Kind = ElemKind.Slash160, OwnerUnitId = unitId, Duration = 0.32f, Phase = 0.15f, PhaseSpeed = -3.0f,
                    Pos = center + fwd * 0.55f + Vector3.up * 0.15f, Rot = facingRot * Quaternion.Euler(0f, 0f, -28f),
                    StartScale = new Vector3(-2.3f, 1.0f, 2.3f), EndScale = new Vector3(-3.6f, 1.2f, 3.6f),
                    Intensity = 1.45f, Alpha = 0.95f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
                SpawnInkSmokeBurst(unitId, pos + Vector3.up * 0.4f, fwd, 6, 1.4f, 3.5f, 1.2f, 2.6f, 0.48f, core, mid, edge, ink);
                SpawnSparks(unitId, center + fwd * 0.5f, fwd, 14, 5f, 12f, 0.20f, 0.42f, core, mid, edge, gravity: 8f, spread: 0.85f);
            }
        }

        /// <summary>ShadowAmbush targeted blink-assassinate: ink-vanish burst at origin, 3D Space-Tear beam across distance, and brutal X-assassination behind victim!</summary>
        public static void SpawnBlinkAmbush(int unitId, Vector3 startPos, Vector3 victimPos, Quaternion facingRot, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 pA = startPos + Vector3.up * 1.10f;
            Vector3 pB = victimPos + Vector3.up * 1.10f;
            Vector3 delta = pB - pA;
            float dist = delta.magnitude;

            // 1. Vanish burst at blink origin (imploding ink ring + billowing black-crimson smoke + sparks)
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.32f, PhaseSpeed = 3.2f,
                Pos = startPos + Vector3.up * 0.14f, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(3.2f, 3.2f, 1f), EndScale = new Vector3(0.4f, 0.4f, 1f),
                Intensity = 1.75f, Alpha = 0.95f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnInkSmokeBurst(unitId, pA, Vector3.up, 7, 1.6f, 4.2f, 1.4f, 3.1f, 0.56f, core, mid, edge, ink);
            SpawnSparks(unitId, pA, delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.forward, 14, 5f, 11f, 0.22f, 0.45f, core, mid, edge, gravity: 6f, spread: 0.9f);

            // 2. 3D Space-Tear Slash Line connecting blink start to the victim!
            if (dist > 0.4f)
            {
                Quaternion beamRot = Quaternion.LookRotation(delta / dist, Vector3.up);
                PushElem(new FxElem
                {
                    Kind = ElemKind.SpaceTear, OwnerUnitId = unitId, Duration = 0.46f, PhaseSpeed = 2.8f,
                    Pos = pA, Rot = beamRot,
                    StartScale = new Vector3(1.15f, 1.15f, dist),
                    EndScale = new Vector3(0.42f, 0.42f, dist),
                    Intensity = 1.85f, Alpha = 1f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
            }

            // 3. Brutal backstab critical slashes + Sekiro flare + ink cloud at victim!
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.46f, PhaseSpeed = 2.4f,
                Pos = pB, Rot = facingRot * Quaternion.Euler(10f, 0f, 58f),
                StartScale = new Vector3(2.8f, 1.3f, 2.8f), EndScale = new Vector3(4.2f, 1.5f, 4.2f),
                Intensity = 1.50f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            Color accentCore = crimson ? GoldParryCore : core;
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.42f, Phase = 0.16f, PhaseSpeed = -2.8f,
                Pos = pB, Rot = facingRot * Quaternion.Euler(-8f, 0f, -38f),
                StartScale = new Vector3(-2.4f, 1.15f, 2.4f), EndScale = new Vector3(-3.7f, 1.35f, 3.7f),
                Intensity = 1.45f, Alpha = 0.98f, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.30f, PhaseSpeed = 1.8f,
                Pos = pB, Rot = Quaternion.identity,
                StartScale = new Vector3(1.2f, 1.2f, 1f), EndScale = new Vector3(3.8f, 3.8f, 1f),
                Intensity = 2.3f, Alpha = 1f, Billboard = true, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnInkSmokeBurst(unitId, pB, Vector3.up, 6, 1.8f, 4.8f, 1.3f, 2.9f, 0.55f, core, mid, edge, ink);
            SpawnSparks(unitId, pB, facingRot * Vector3.forward, 24, 6.5f, 16f, 0.24f, 0.54f, accentCore, mid, edge, gravity: 10f, spread: 1.05f);
            SpawnFlashLight(pB, crimson ? new Color(1f, 0.18f, 0.18f) : new Color(0.75f, 0.88f, 1f), 10.5f, 9f, 0.24f);
        }

        /// <summary>CrossCleaver AoE leap takeoff burst: shockwave launch ring + ink dust cloud + upward slash flash.</summary>
        public static void SpawnCrossLeapTakeoff(int unitId, Vector3 pos, Quaternion facingRot, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.38f, PhaseSpeed = 2.2f,
                Pos = pos + Vector3.up * 0.12f, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(0.7f, 0.7f, 1f), EndScale = new Vector3(3.8f, 3.8f, 1f),
                Intensity = 1.75f, Alpha = 0.95f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnInkSmokeBurst(unitId, pos + Vector3.up * 0.4f, Vector3.up, 7, 1.6f, 4.4f, 1.3f, 2.9f, 0.52f, core, mid, edge, ink);
            SpawnSparks(unitId, pos + Vector3.up * 0.6f, Vector3.up, 16, 5f, 12f, 0.22f, 0.46f, core, mid, edge, gravity: 12f, spread: 1.0f);
        }

        /// <summary>CrossCleaver AoE leap slam: smoldering Ground X-Crack crater + 4-layer giant 3D X-slashes + dual shockwaves + billowing ink smoke + 28 sparks!</summary>
        public static void SpawnCrossCleaverX(int unitId, Vector3 pos, Quaternion facingRot, bool crimson, float scale = 1.0f)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 ground = pos + Vector3.up * 0.08f;
            Vector3 center = pos + Vector3.up * 1.15f;

            // 1. Persistent smoldering Ground X-Crack crater seared into the terrain!
            PushElem(new FxElem
            {
                Kind = ElemKind.GroundXCrack, OwnerUnitId = unitId, Duration = 1.65f, PhaseSpeed = 1.4f,
                Pos = ground, Rot = Quaternion.Euler(90f, facingRot.eulerAngles.y, 0f),
                StartScale = new Vector3(5.6f, 5.6f, 1f) * scale,
                EndScale = new Vector3(6.6f, 6.6f, 1f) * scale,
                Intensity = 1.55f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });

            // 2. Massive 4-layer 3D intersecting X-cleave arcs (outer wide crimson-ink + inner blazing golden-hot echo)
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.52f, PhaseSpeed = 2.0f,
                Pos = center, Rot = facingRot * Quaternion.Euler(0f, 0f, 38f),
                StartScale = new Vector3(3.4f, 1.5f, 3.4f) * scale, EndScale = new Vector3(4.9f, 1.75f, 4.9f) * scale,
                Intensity = 1.45f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.52f, Phase = 0.14f, PhaseSpeed = -2.0f,
                Pos = center, Rot = facingRot * Quaternion.Euler(0f, 0f, -38f),
                StartScale = new Vector3(-3.4f, 1.5f, 3.4f) * scale, EndScale = new Vector3(-4.9f, 1.75f, 4.9f) * scale,
                Intensity = 1.45f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            Color accentCore = crimson ? GoldParryCore : core;
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash160, OwnerUnitId = unitId, Duration = 0.36f, Phase = 0.25f, PhaseSpeed = 3.0f,
                Pos = center + Vector3.up * 0.20f, Rot = facingRot * Quaternion.Euler(14f, 0f, 38f),
                StartScale = new Vector3(2.6f, 1.0f, 2.6f) * scale, EndScale = new Vector3(3.9f, 1.2f, 3.9f) * scale,
                Intensity = 1.65f, Alpha = 0.95f, TwoPass = false,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash160, OwnerUnitId = unitId, Duration = 0.36f, Phase = 0.25f, PhaseSpeed = -3.0f,
                Pos = center + Vector3.up * 0.20f, Rot = facingRot * Quaternion.Euler(14f, 0f, -38f),
                StartScale = new Vector3(-2.6f, 1.0f, 2.6f) * scale, EndScale = new Vector3(-3.9f, 1.2f, 3.9f) * scale,
                Intensity = 1.65f, Alpha = 0.95f, TwoPass = false,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });

            // 3. Center impact star + dual shockwave rings (ground + tilted air blast)
            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.32f, PhaseSpeed = 1.4f,
                Pos = center + Vector3.up * 0.2f, Rot = Quaternion.identity,
                StartScale = new Vector3(1.5f, 1.5f, 1f) * scale, EndScale = new Vector3(4.4f, 4.4f, 1f) * scale,
                Intensity = 2.3f, Alpha = 1f, Billboard = true, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.46f, PhaseSpeed = 2.0f,
                Pos = ground + Vector3.up * 0.05f, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(0.9f, 0.9f, 1f) * scale, EndScale = new Vector3(6.2f, 6.2f, 1f) * scale,
                Intensity = 1.80f, Alpha = 0.98f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.38f, PhaseSpeed = -2.4f,
                Pos = center, Rot = facingRot * Quaternion.Euler(55f, 0f, 22f),
                StartScale = new Vector3(0.7f, 0.7f, 1f) * scale, EndScale = new Vector3(4.4f, 4.4f, 1f) * scale,
                Intensity = 1.55f, Alpha = 0.90f, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink,
            });

            // 4. Heavy radial billowing ink-dust burst + 28 hot sparks + bright light flash
            SpawnInkSmokeBurst(unitId, ground + Vector3.up * 0.45f, Vector3.up, 10, 2.8f, 6.8f, 1.6f * scale, 3.8f * scale, 0.68f, core, mid, edge, ink);
            SpawnSparks(unitId, center, Vector3.up, 28, 6.5f, 16.5f, 0.26f, 0.58f, accentCore, mid, edge, gravity: 11f, spread: 1.25f);
            SpawnFlashLight(center, crimson ? new Color(1f, 0.20f, 0.18f) : new Color(0.75f, 0.88f, 1f), 11.5f * scale, 10f, 0.26f);
        }

        /// <summary>FlurryCounter 360° moving Blade Tempest: layered tilted 220° spinning cyclone arcs + ink vortex clouds + finisher (Steel by default, Crimson under Manslayer D!).</summary>
        public static void SpawnTempestPulse(int unitId, Vector3 pos, int pulseIndex, bool isFinal, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Color accentCore = crimson ? GoldParryCore : core;
            Vector3 center = pos + Vector3.up * 1.10f;
            float baseYaw = pulseIndex * 78f;

            if (!isFinal)
            {
                // Dual counter-tilted 220° slashes wrapping full 360° around moving Okada (tightened strike radius)
                PushElem(new FxElem
                {
                    Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.34f, PhaseSpeed = 2.8f,
                    Pos = center + Vector3.up * 0.15f, Rot = Quaternion.Euler(0f, baseYaw, 22f),
                    StartScale = new Vector3(2.55f, 1.15f, 2.55f), EndScale = new Vector3(3.50f, 1.32f, 3.50f),
                    Intensity = 1.45f, Alpha = 0.88f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
                PushElem(new FxElem
                {
                    Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.34f, Phase = 0.2f, PhaseSpeed = -2.8f,
                    Pos = center - Vector3.up * 0.15f, Rot = Quaternion.Euler(0f, baseYaw + 180f, -24f),
                    StartScale = new Vector3(-2.45f, 1.10f, 2.45f), EndScale = new Vector3(-3.40f, 1.28f, 3.40f),
                    Intensity = 1.45f, Alpha = 0.88f, TwoPass = true,
                    Core = accentCore, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
                PushElem(new FxElem
                {
                    Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.28f, PhaseSpeed = 2.4f,
                    Pos = GroundAt(pos, 0.12f), Rot = Quaternion.Euler(90f, 0f, 0f),
                    StartScale = new Vector3(1.0f, 1.0f, 1f), EndScale = new Vector3(3.6f, 3.6f, 1f),
                    Intensity = 1.40f, Alpha = 0.78f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink,
                });
                SpawnInkSmokeBurst(unitId, center, Vector3.up, 5, 2.0f, 4.8f, 1.15f, 2.35f, 0.44f, core, mid, edge, ink);
                SpawnSparks(unitId, center, Vector3.up, 14, 5.5f, 13f, 0.20f, 0.42f, accentCore, mid, edge, gravity: 7f, spread: 1.3f);
                SpawnFlashLight(center, crimson ? new Color(1f, 0.22f, 0.18f) : new Color(0.75f, 0.88f, 1f), 7.5f, 7.5f, 0.14f);
            }
            else
            {
                // Final 360° tempest crown + Strong Dispel shockwave + ink burst (tightened strike radius)
                for (int i = 0; i < 3; i++)
                {
                    float y = baseYaw + i * 120f;
                    float tilt = i == 0 ? 14f : (i == 1 ? -34f : 38f);
                    PushElem(new FxElem
                    {
                        Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.48f, Phase = i * 0.12f, PhaseSpeed = (i % 2 == 0 ? 2.4f : -2.4f),
                        Pos = center + Vector3.up * (i * 0.15f - 0.1f), Rot = Quaternion.Euler(0f, y, tilt),
                        StartScale = new Vector3(2.90f, 1.25f, 2.90f), EndScale = new Vector3(4.25f, 1.45f, 4.25f),
                        Intensity = 1.55f, Alpha = 0.90f, TwoPass = true,
                        Core = i == 0 ? accentCore : core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                    });
                }
                PushElem(new FxElem
                {
                    Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.46f, PhaseSpeed = 2.4f,
                    Pos = GroundAt(pos, 0.12f), Rot = Quaternion.Euler(90f, 0f, 0f),
                    StartScale = new Vector3(0.8f, 0.8f, 1f), EndScale = new Vector3(4.9f, 4.9f, 1f),
                    Intensity = 1.90f, Alpha = 0.88f, TwoPass = true,
                    Core = crimson ? CleanseCore : SteelCore, Mid = crimson ? CleanseMid : SteelMid, Edge = crimson ? CleanseEdge : SteelEdge, Ink = ink,
                });
                SpawnInkSmokeBurst(unitId, center, Vector3.up, 9, 2.6f, 6.4f, 1.4f, 3.0f, 0.60f, core, mid, edge, ink);
                SpawnSparks(unitId, center, Vector3.up, 26, 6.5f, 16f, 0.24f, 0.56f, accentCore, mid, edge, gravity: 8f, spread: 1.35f);
                SpawnFlashLight(center, crimson ? new Color(1f, 0.58f, 0.24f) : new Color(0.75f, 0.90f, 1f), 11.5f, 10f, 0.26f);
            }
        }

        /// <summary>DelayedCut initial low sweeping slash (Steel normally, Crimson under Manslayer D).</summary>
        public static void SpawnDelayedMarkSlash(int unitId, Vector3 pos, Quaternion facingRot, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 center = pos + fwd * 0.9f + Vector3.up * 0.90f;
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.40f, PhaseSpeed = 2.4f,
                Pos = center, Rot = facingRot * Quaternion.Euler(0f, 0f, -12f),
                StartScale = new Vector3(2.8f, 1.15f, 2.8f), EndScale = new Vector3(3.9f, 1.3f, 3.9f),
                Intensity = 1.40f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            SpawnSparks(unitId, center + fwd * 0.8f, fwd, 12, 5f, 11f, 0.22f, 0.44f, core, mid, edge, gravity: 8f, spread: 0.8f);
        }

        /// <summary>DelayedCut scar detonation: 5 erupting 3D obsidian blade spires + crossed X slashes + GroundXCrack (Steel normally, Crimson under D).</summary>
        public static void SpawnBloodDetonation(int unitId, Vector3 victimPos, Quaternion facingRot, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 ground = victimPos + Vector3.up * 0.08f;
            Vector3 chest = victimPos + Vector3.up * 1.15f;

            // 1. Five dramatic erupting 3D Obsidian Blade Spires!
            for (int i = 0; i < 5; i++)
            {
                float yaw = i == 0 ? 15f : (i - 1) * 90f + 32f;
                float tilt = i == 0 ? 5f : 28f;
                float h = i == 0 ? 4.8f : 3.7f;
                float w = i == 0 ? 1.35f : 1.05f;
                PushElem(new FxElem
                {
                    Kind = ElemKind.BloodSpire, OwnerUnitId = unitId, Duration = 0.56f, Phase = i * 0.28f, PhaseSpeed = 2.6f,
                    Pos = ground, Rot = Quaternion.Euler(tilt, yaw, 0f),
                    StartScale = new Vector3(w * 0.7f, h * 0.45f, w * 0.7f),
                    EndScale = new Vector3(w * 1.15f, h * 1.15f, w * 1.15f),
                    Intensity = 1.10f, Alpha = 1f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
            }

            // 2. Twin crossed slashes bursting right through the victim
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.44f, PhaseSpeed = 2.6f,
                Pos = chest, Rot = facingRot * Quaternion.Euler(0f, 0f, 42f),
                StartScale = new Vector3(2.2f, 1.1f, 2.2f), EndScale = new Vector3(3.6f, 1.3f, 3.6f),
                Intensity = 1.45f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.44f, Phase = 0.2f, PhaseSpeed = -2.6f,
                Pos = chest, Rot = facingRot * Quaternion.Euler(0f, 0f, -42f),
                StartScale = new Vector3(-2.2f, 1.1f, 2.2f), EndScale = new Vector3(-3.6f, 1.3f, 3.6f),
                Intensity = 1.45f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });

            // 3. On-enemy vertical blood-ink sever column + shockwave + billowing mist + 28 sparks (no repetitive ground X-crack)
            PushElem(new FxElem
            {
                Kind = ElemKind.SpaceTear, OwnerUnitId = unitId, Duration = 0.42f, PhaseSpeed = 4.2f,
                Pos = ground + Vector3.up * 0.15f, Rot = Quaternion.LookRotation(Vector3.up, Vector3.forward),
                StartScale = new Vector3(0.55f, 0.55f, 4.6f), EndScale = new Vector3(0.08f, 0.08f, 6.2f),
                Intensity = 2.1f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.48f, PhaseSpeed = 2.2f,
                Pos = ground + Vector3.up * 0.06f, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(0.6f, 0.6f, 1f), EndScale = new Vector3(5.6f, 5.6f, 1f),
                Intensity = 2.0f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnInkSmokeBurst(unitId, chest, Vector3.up, 9, 2.2f, 5.8f, 1.5f, 3.6f, 0.68f, core, mid, edge, ink);
            SpawnSparks(unitId, chest, Vector3.up, 28, 5.5f, 16f, 0.28f, 0.62f, core, mid, edge, gravity: 12f, spread: 1.2f);
            SpawnFlashLight(chest, crimson ? new Color(1f, 0.14f, 0.16f) : new Color(0.75f, 0.88f, 1f), 12f, 10f, 0.30f);
        }

        static void SpawnInkSmokeBurst(
            int unitId, Vector3 origin, Vector3 mainDir, int count,
            float speedMin, float speedMax, float startSize, float endSize, float duration,
            Color core, Color mid, Color edge, Color ink)
        {
            Vector3 dir = mainDir.sqrMagnitude > 1e-4f ? mainDir.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                uint seed = (uint)(unitId * 71317 + activeElems.Count * 11939 + i * 2654435761u);
                float r1 = Hash01(seed);
                float r2 = Hash01(seed ^ 0x9E3779B9u);
                float r3 = Hash01(seed ^ 0x85EBCA6Bu);
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + r1 * 0.6f;
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0.18f + r2 * 0.55f, Mathf.Sin(ang));
                Vector3 vDir = (radial * 0.85f + dir * 0.35f).normalized;
                float speed = Mathf.Lerp(speedMin, speedMax, r3);
                float s0 = startSize * Mathf.Lerp(0.75f, 1.15f, r2);
                float s1 = endSize * Mathf.Lerp(0.80f, 1.20f, r1);
                PushElem(new FxElem
                {
                    Kind = ElemKind.InkSmoke, OwnerUnitId = unitId,
                    Duration = duration * Mathf.Lerp(0.80f, 1.22f, r2),
                    Phase = r1 * 6.28f, PhaseSpeed = (i % 2 == 0 ? 0.9f : -0.9f),
                    Pos = origin + new Vector3(radial.x, 0.12f, radial.z) * 1.15f, Vel = vDir * speed,
                    StartScale = new Vector3(s0, s0, 1f), EndScale = new Vector3(s1, s1, 1f),
                    Drag = 2.8f, Gravity = -0.5f, Intensity = 1.0f, Alpha = 0.85f,
                    Billboard = true, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink,
                });
            }
        }

        static void SpawnSparks(
            int unitId, Vector3 origin, Vector3 mainDir, int count,
            float speedMin, float speedMax, float lifeMin, float lifeMax,
            Color core, Color mid, Color edge, float gravity, float spread)
        {
            Vector3 dir = mainDir.sqrMagnitude > 1e-4f ? mainDir.normalized : Vector3.forward;
            for (int i = 0; i < count; i++)
            {
                uint seed = (uint)(unitId * 92821 + activeElems.Count * 1597334677 + i * 2654435761u);
                float r1 = Hash01(seed);
                float r2 = Hash01(seed ^ 0x9E3779B9u);
                float r3 = Hash01(seed ^ 0x85EBCA6Bu);
                float r4 = Hash01(seed ^ 0xC2B2AE35u);

                float theta = r1 * Mathf.PI * 2f;
                float phi = (r2 - 0.5f) * Mathf.PI;
                Vector3 randUnit = new Vector3(Mathf.Cos(theta) * Mathf.Cos(phi), Mathf.Sin(phi), Mathf.Sin(theta) * Mathf.Cos(phi));
                Vector3 vDir = (dir + randUnit * spread).normalized;
                float speed = Mathf.Lerp(speedMin, speedMax, r3);
                float life = Mathf.Lerp(lifeMin, lifeMax, r4);
                float len = Mathf.Lerp(0.32f, 0.85f, r3);

                PushElem(new FxElem
                {
                    Kind = ElemKind.Spark, OwnerUnitId = unitId, Duration = life, Phase = r1 * 4f, PhaseSpeed = 3f,
                    Pos = origin + randUnit * 0.12f, Vel = vDir * speed,
                    StartScale = new Vector3(0.075f, len, 1f), EndScale = new Vector3(0.02f, len * 0.24f, 1f),
                    Drag = 2.6f, Gravity = gravity, Intensity = 2.15f, Alpha = 0.92f,
                    Core = core, Mid = mid, Edge = edge, Ink = BloodInk,
                });
            }
        }

        static float Hash01(uint x)
        {
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return (x & 0x00FFFFFFu) / 16777215f;
        }

        // ── Continuous Live Drawers (Projectile, Dash Cone, Parry Ring, Blood Scar) ──

        static float lastWindTrailTime = -10f;
        static float lastLeapTrailTime = -10f;
        static float lastDashTrailTime = -10f;
        static int dashTrailToggle;

        static float SampleVisualGroundY(float worldX, float worldZ, float fallbackY)
        {
            var mw = MapWorld.Current;
            if (mw == null) return fallbackY;
            float navY = mw.GroundHeightWorld(worldX, worldZ);
            if (mw.TrySampleVisualGroundY(worldX, worldZ, navY, out float visY))
                return Mathf.Max(navY, visY);
            return Mathf.Max(navY, fallbackY);
        }

        static Vector3 GroundAt(Vector3 p, float lift = 0.08f) =>
            new Vector3(p.x, SampleVisualGroundY(p.x, p.z, p.y) + lift, p.z);

        static void EnsureDrapedDiscTopology()
        {
            if (drapedTris != null) return;
            int ringCount = DrapedRings.Length;
            int vertCount = 1 + ringCount * DrapedSegs;
            drapedUvs = new Vector2[vertCount];
            drapedCols = new Color[vertCount];
            drapedUvs[0] = new Vector2(0.5f, 0.5f);
            drapedCols[0] = Color.white;
            for (int r = 0; r < ringCount; r++)
            {
                float rf = DrapedRings[r];
                int baseIdx = 1 + r * DrapedSegs;
                for (int s = 0; s < DrapedSegs; s++)
                {
                    float a = (s / (float)DrapedSegs) * Mathf.PI * 2f;
                    float nx = Mathf.Cos(a) * rf;
                    float nz = Mathf.Sin(a) * rf;
                    drapedUvs[baseIdx + s] = new Vector2(nx * 0.5f + 0.5f, nz * 0.5f + 0.5f);
                    drapedCols[baseIdx + s] = Color.white;
                }
            }
            int triInts = DrapedSegs * 3 + (ringCount - 1) * DrapedSegs * 6;
            drapedTris = new int[triInts];
            int t = 0;
            for (int s = 0; s < DrapedSegs; s++)
            {
                int next = (s + 1) % DrapedSegs;
                drapedTris[t++] = 0;
                drapedTris[t++] = 1 + next;
                drapedTris[t++] = 1 + s;
            }
            for (int r = 0; r < ringCount - 1; r++)
            {
                int innerBase = 1 + r * DrapedSegs;
                int outerBase = 1 + (r + 1) * DrapedSegs;
                for (int s = 0; s < DrapedSegs; s++)
                {
                    int next = (s + 1) % DrapedSegs;
                    int i0 = innerBase + s, i1 = innerBase + next;
                    int o0 = outerBase + s, o1 = outerBase + next;
                    drapedTris[t++] = i0; drapedTris[t++] = i1; drapedTris[t++] = o1;
                    drapedTris[t++] = i0; drapedTris[t++] = o1; drapedTris[t++] = o0;
                }
            }
        }

        /// <summary>
        /// Returns a cached terrain-draped circular disc mesh whose vertices conform per-vertex to Fuyuki's
        /// visual ground heightmap (roads, sidewalks, curbs, bridges, stairs) so wide ground rings never sink
        /// underground while keeping normal <c>ZTest LEqual</c> so heroes stay cleanly in front of the ring.
        /// </summary>
        static Mesh GetTerrainDrapedDisc(Vector3 center, float radiusMeters, float liftMeters)
        {
            EnsureDrapedDiscTopology();
            int frame = Time.frameCount;
            int bestSlot = -1;
            int oldestSlot = 0;
            int oldestFrame = int.MaxValue;
            for (int i = 0; i < drapedDiscs.Length; i++)
            {
                var sl = drapedDiscs[i];
                if (sl.Mesh != null
                    && Mathf.Abs(sl.Center.x - center.x) <= 0.03f
                    && Mathf.Abs(sl.Center.z - center.z) <= 0.03f
                    && Mathf.Abs(sl.Radius - radiusMeters) <= 0.02f
                    && Mathf.Abs(sl.Lift - liftMeters) <= 0.01f)
                {
                    drapedDiscs[i].LastUsedFrame = frame;
                    return sl.Mesh;
                }
                if (sl.Mesh == null && bestSlot < 0) bestSlot = i;
                if (sl.LastUsedFrame < oldestFrame) { oldestFrame = sl.LastUsedFrame; oldestSlot = i; }
            }

            int idx = bestSlot >= 0 ? bestSlot : oldestSlot;
            int vertCount = drapedUvs.Length;
            var slot = drapedDiscs[idx];
            bool created = false;
            if (slot.Mesh == null)
            {
                slot.Mesh = new Mesh { name = $"OkadaDrapedDisc_{idx}", hideFlags = HideFlags.HideAndDontSave };
                slot.Mesh.MarkDynamic();
                slot.Verts = new Vector3[vertCount];
                created = true;
            }

            float baseY = SampleVisualGroundY(center.x, center.z, center.y);
            slot.Verts[0] = new Vector3(center.x, baseY + liftMeters, center.z);
            int ringCount = DrapedRings.Length;
            for (int r = 0; r < ringCount; r++)
            {
                float rad = DrapedRings[r] * radiusMeters;
                int baseIdx = 1 + r * DrapedSegs;
                for (int s = 0; s < DrapedSegs; s++)
                {
                    float a = (s / (float)DrapedSegs) * Mathf.PI * 2f;
                    float wx = center.x + Mathf.Cos(a) * rad;
                    float wz = center.z + Mathf.Sin(a) * rad;
                    float wy = SampleVisualGroundY(wx, wz, baseY);
                    slot.Verts[baseIdx + s] = new Vector3(wx, wy + liftMeters, wz);
                }
            }

            slot.Mesh.vertices = slot.Verts;
            if (created)
            {
                slot.Mesh.uv = drapedUvs;
                slot.Mesh.colors = drapedCols;
                slot.Mesh.triangles = drapedTris;
            }
            slot.Mesh.RecalculateBounds();
            slot.Center = center;
            slot.Radius = radiusMeters;
            slot.Lift = liftMeters;
            slot.LastUsedFrame = frame;
            drapedDiscs[idx] = slot;
            return slot.Mesh;
        }

        /// <summary>Draws a 1:1 hitbox-matched multi-layered flying katana wave (2.0 m half-width = 200 u projectile radius!).</summary>
        public static void DrawWindWaveProjectile(Vector3 pos, Quaternion rot, float elapsed, bool crimson, Camera cam = null)
        {
            EnsureAssets();
            if (matSlashAdd == null || meshWindWave == null) return;
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 fwd = rot * Vector3.forward;

            // 1. Primary sculpted katana crescent wave — calibrated 1:1 to 200 u (2.0 m radius) projectile hitbox!
            Quaternion waveRotA = rot * Quaternion.Euler(0f, 0f, -15f);
            float pulse = 1.0f + 0.05f * Mathf.Sin(elapsed * 28f);
            var mtxA = Matrix4x4.TRS(pos, waveRotA, new Vector3(2.35f * pulse, 1.85f, 2.35f * pulse));

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdCoreColor, core);
            mpb.SetColor(IdMidColor, mid);
            mpb.SetColor(IdEdgeColor, edge);
            mpb.SetColor(IdInkColor, ink);
            mpb.SetFloat(IdProgress, 0.24f);
            mpb.SetFloat(IdPhase, elapsed * 1.9f);
            mpb.SetFloat(IdIntensity, 1.55f);
            mpb.SetFloat(IdWaveMode, 1f);

            Graphics.DrawMesh(meshWindWave, mtxA, matSlashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(meshWindWave, mtxA, matSlashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

            // 2. Counter-tilted upper trailing blade echo inside the same 2.0 m hitbox width
            Quaternion waveRotB = rot * Quaternion.Euler(-4f, 0f, 13f);
            var mtxB = Matrix4x4.TRS(pos - fwd * 0.35f + Vector3.up * 0.22f, waveRotB, new Vector3(2.05f * pulse, 1.45f, 2.05f * pulse));
            mpb.SetFloat(IdPhase, elapsed * 2.4f + 0.35f);
            mpb.SetFloat(IdIntensity, 1.35f);
            Graphics.DrawMesh(meshWindWave, mtxB, matSlashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(meshWindWave, mtxB, matSlashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

            // 3. Ground-carving wind-slash wake skimming right over the floor underneath the wave (matched width)
            if (meshSlash160 != null)
            {
                Vector3 groundPos = GroundAt(pos - fwd * 0.20f, 0.14f);
                var mtxG = Matrix4x4.TRS(groundPos, rot, new Vector3(2.15f, 0.45f, 2.15f));
                mpb.SetFloat(IdIntensity, 1.25f);
                Graphics.DrawMesh(meshSlash160, mtxG, matSlashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(meshSlash160, mtxG, matSlashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }

            // 4. Swept speed-fins tearing off the trailing wake of the wave
            if (matDashAdd != null && meshDashFins != null)
            {
                var finMtx = Matrix4x4.TRS(pos - fwd * 0.15f, rot, new Vector3(1.85f, 1.25f, 2.9f));
                mpb.Clear();
                mpb.SetColor(IdCoreColor, core);
                mpb.SetColor(IdMidColor, mid);
                mpb.SetColor(IdEdgeColor, edge);
                mpb.SetColor(IdInkColor, ink);
                mpb.SetFloat(IdProgress, 0.24f);
                mpb.SetFloat(IdPhase, elapsed * 2.6f);
                mpb.SetFloat(IdIntensity, 1.25f);
                mpb.SetFloat(IdMode, 6f);
                Graphics.DrawMesh(meshDashFins, finMtx, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(meshDashFins, finMtx, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }

            // 5. Continuous live trailing sparks & ink mist shed along the flight path!
            float now = Time.time;
            if (cam == null && (now - lastWindTrailTime >= 0.038f || now < lastWindTrailTime))
            {
                lastWindTrailTime = now;
                SpawnSparks(0, pos - fwd * 0.35f, -fwd + Vector3.up * 0.25f, 4, 3.5f, 8.5f, 0.16f, 0.34f, core, mid, edge, gravity: 5f, spread: 0.75f);
                SpawnInkSmokeBurst(0, new Vector3(pos.x, Mathf.Max(0.25f, pos.y - 0.55f), pos.z) - fwd * 0.4f, -fwd, 1, 1.2f, 2.8f, 1.1f, 2.3f, 0.38f, core, mid, edge, ink);
            }
        }

        /// <summary>Draws the airborne CrossCleaver diving-X aura (twin orbiting charged blades + parabolic trail + contracting landing X-target ring!).</summary>
        public static void DrawLiveLeapAura(Vector3 airbornePos, Quaternion rot, Vector3 landingPos, float leapFrac, float timePhase, bool crimson, Camera cam = null)
        {
            EnsureAssets();
            if (matSlashAdd == null || meshSlash160 == null) return;
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Color accentCore = crimson ? GoldParryCore : core;
            float f = Mathf.Clamp01(leapFrac);

            // 1. Twin crossed spinning charged blade arcs orbiting Okada's katana in mid-air (NO horizontal dash cone!)
            Vector3 body = airbornePos + Vector3.up * 1.15f;
            float spin = timePhase * 420f;
            float chargeScale = Mathf.Lerp(1.55f, 2.35f, f);

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdCoreColor, accentCore);
            mpb.SetColor(IdMidColor, mid);
            mpb.SetColor(IdEdgeColor, edge);
            mpb.SetColor(IdInkColor, ink);
            mpb.SetFloat(IdProgress, 0.22f);
            mpb.SetFloat(IdPhase, timePhase * 2.2f);
            mpb.SetFloat(IdIntensity, 1.45f);
            mpb.SetFloat(IdWaveMode, 1f);

            var mtx1 = Matrix4x4.TRS(body, Quaternion.Euler(42f, spin, 38f), new Vector3(chargeScale, 1.0f, chargeScale));
            Graphics.DrawMesh(meshSlash160, mtx1, matSlashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(meshSlash160, mtx1, matSlashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

            var mtx2 = Matrix4x4.TRS(body, Quaternion.Euler(-42f, -spin + 90f, -38f), new Vector3(-chargeScale * 0.92f, 1.0f, chargeScale * 0.92f));
            Graphics.DrawMesh(meshSlash160, mtx2, matSlashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(meshSlash160, mtx2, matSlashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

            // 2. Menacing contracting landing-zone calligraphy ring + inner X-crosshair draped onto the ground at LeapTargetPos!
            if (matDashAdd != null)
            {
                float outerR = 3.3f; // Matches 340 u AoE slam radius (3.4m radius)
                var outerDisc = GetTerrainDrapedDisc(landingPos, outerR, 0.12f);
                mpb.Clear();
                mpb.SetColor(IdCoreColor, accentCore);
                mpb.SetColor(IdMidColor, mid);
                mpb.SetColor(IdEdgeColor, edge);
                mpb.SetColor(IdInkColor, ink);
                mpb.SetFloat(IdProgress, 0.25f);
                mpb.SetFloat(IdPhase, timePhase * 1.4f);
                mpb.SetFloat(IdIntensity, 1.50f);
                mpb.SetFloat(IdMode, 4f);
                Graphics.DrawMesh(outerDisc, Matrix4x4.identity, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(outerDisc, Matrix4x4.identity, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

                // Contracting inner timing ring converging onto center right as Okada slams down
                float innerR = Mathf.Lerp(outerR * 0.92f, 0.55f, f);
                var innerDisc = GetTerrainDrapedDisc(landingPos, innerR, 0.14f);
                mpb.SetFloat(IdMode, 3f);
                mpb.SetFloat(IdIntensity, 1.75f);
                Graphics.DrawMesh(innerDisc, Matrix4x4.identity, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(innerDisc, Matrix4x4.identity, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }

            // 3. Parabolic airborne spark & ink trail shedding behind the leaping blade!
            float now = Time.time;
            if (cam == null && (now - lastLeapTrailTime >= 0.032f || now < lastLeapTrailTime))
            {
                lastLeapTrailTime = now;
                SpawnSparks(0, body, Vector3.down, 4, 2.5f, 7.0f, 0.18f, 0.36f, accentCore, mid, edge, gravity: 4f, spread: 0.95f);
                SpawnInkSmokeBurst(0, body, Vector3.down, 1, 0.8f, 2.2f, 0.9f, 2.1f, 0.34f, core, mid, edge, ink);
            }
        }

        /// <summary>Draws sleek swept speed-blade ribbons + rapid-slash afterimage trail along Okada's dashes (zero bulky cone).</summary>
        public static void DrawLiveDashCone(Vector3 pos, Quaternion rot, float timePhase, bool crimson, float scaleMult = 1.0f, bool emitRapidSlashes = false, Camera cam = null)
        {
            EnsureAssets();
            if (matDashAdd == null) return;
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);

            Vector3 fwd = rot * Vector3.forward;
            Vector3 center = pos + Vector3.up * 0.95f + fwd * 0.35f;

            if (meshDashFins != null)
            {
                mpb ??= new MaterialPropertyBlock();
                mpb.Clear();
                mpb.SetColor(IdCoreColor, core);
                mpb.SetColor(IdMidColor, mid);
                mpb.SetColor(IdEdgeColor, edge);
                mpb.SetColor(IdInkColor, ink);
                mpb.SetFloat(IdProgress, 0.22f);
                mpb.SetFloat(IdPhase, timePhase * 1.4f);
                mpb.SetFloat(IdMode, 6f);
                mpb.SetFloat(IdIntensity, 1.10f);
                var finMtx = Matrix4x4.TRS(center, rot, new Vector3(0.82f, 0.82f, 2.35f) * scaleMult);
                Graphics.DrawMesh(meshDashFins, finMtx, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(meshDashFins, finMtx, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }

            // Crisp rapid-slash afterimage trail (trimmed density & width so dashes stay razor-clean)
            float now = Time.time;
            if (emitRapidSlashes && cam == null && (now - lastDashTrailTime >= 0.082f || now < lastDashTrailTime))
            {
                lastDashTrailTime = now;
                dashTrailToggle++;
                float roll = (dashTrailToggle % 2 == 0 ? 34f : -34f);
                float mirror = (dashTrailToggle % 2 == 0 ? 1f : -1f);
                PushElem(new FxElem
                {
                    Kind = ElemKind.Slash160, OwnerUnitId = 0, Duration = 0.20f, PhaseSpeed = 3.6f,
                    Pos = pos + Vector3.up * 1.00f - fwd * 0.25f, Rot = rot * Quaternion.Euler(0f, 0f, roll),
                    StartScale = new Vector3(1.55f * mirror, 0.80f, 1.55f), EndScale = new Vector3(2.25f * mirror, 0.95f, 2.25f),
                    Intensity = 1.15f, Alpha = 0.92f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
                SpawnSparks(0, pos + Vector3.up * 0.95f, -fwd, 4, 4.5f, 9.5f, 0.14f, 0.26f, core, mid, edge, gravity: 5f, spread: 0.65f);
            }
        }

        // ── New Reworked Basic Skills VFX (Q Reverse Blink, W Feint, E Pincers, T Silence Domain) ──

        /// <summary>Q Reduced Earth non-target blink: ink-vanish cloud + razor-thin SpaceTear from cast origin to blink behind point!</summary>
        public static void SpawnQReverseBlink(int unitId, Vector3 startPos, Vector3 behindPos, Quaternion strikeRot, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 pA = startPos + Vector3.up * 1.05f;
            Vector3 pB = behindPos + Vector3.up * 1.05f;
            Vector3 delta = pB - pA;
            float dist = delta.magnitude;

            SpawnInkSmokeBurst(unitId, pA, Vector3.up, 4, 1.2f, 3.2f, 1.0f, 2.2f, 0.36f, core, mid, edge, ink);
            if (dist > 0.4f)
            {
                PushElem(new FxElem
                {
                    Kind = ElemKind.SpaceTear, OwnerUnitId = unitId, Duration = 0.26f, PhaseSpeed = 3.8f,
                    Pos = pA, Rot = Quaternion.LookRotation(delta / dist, Vector3.up),
                    StartScale = new Vector3(0.42f, 0.42f, dist),
                    EndScale = new Vector3(0.06f, 0.06f, dist),
                    Intensity = 1.80f, Alpha = 0.96f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
            }
            // Takeoff ring + sparks at blink arrival (no phantom slash until an enemy is actually hit!)
            Vector3 fwd = strikeRot * Vector3.forward;
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.24f, PhaseSpeed = 2.6f,
                Pos = pB, Rot = strikeRot,
                StartScale = new Vector3(0.50f, 0.50f, 1f), EndScale = new Vector3(2.5f, 2.5f, 1f),
                Intensity = 1.55f, Alpha = 0.92f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnSparks(unitId, pB, -fwd, 12, 5.5f, 12.5f, 0.16f, 0.34f, core, mid, edge, gravity: 5f, spread: 0.75f);
        }

        /// <summary>W Moon Feint wide crescent backstep slash or decoy trap/swap counter burst.</summary>
        public static void SpawnFeintSlash(int unitId, Vector3 pos, Quaternion facingRot, bool crimson, bool isCounter)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 center = pos + Vector3.up * 1.05f + fwd * 0.55f;

            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.34f, PhaseSpeed = 2.8f,
                Pos = center, Rot = facingRot * Quaternion.Euler(0f, 0f, isCounter ? 22f : -14f),
                StartScale = new Vector3(2.2f, 1.0f, 2.2f), EndScale = new Vector3(3.25f, 1.15f, 3.25f),
                Intensity = 1.35f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            if (isCounter)
            {
                PushElem(new FxElem
                {
                    Kind = ElemKind.Slash160, OwnerUnitId = unitId, Duration = 0.28f, Phase = 0.15f, PhaseSpeed = -3.0f,
                    Pos = center + Vector3.up * 0.18f, Rot = facingRot * Quaternion.Euler(0f, 0f, -34f),
                    StartScale = new Vector3(-1.9f, 0.9f, 1.9f), EndScale = new Vector3(-2.85f, 1.05f, 2.85f),
                    Intensity = 1.25f, Alpha = 0.95f, TwoPass = true,
                    Core = crimson ? GoldParryCore : core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
                PushElem(new FxElem
                {
                    Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.22f, PhaseSpeed = 1.8f,
                    Pos = center + fwd * 0.5f, Rot = Quaternion.identity,
                    StartScale = new Vector3(0.8f, 0.8f, 1f), EndScale = new Vector3(2.3f, 2.3f, 1f),
                    Intensity = 1.70f, Alpha = 1f, Billboard = true, TwoPass = true,
                    Core = crimson ? GoldParryCore : core, Mid = mid, Edge = edge, Ink = ink,
                });
            }
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.32f, PhaseSpeed = 2.2f,
                Pos = pos + Vector3.up * 0.10f, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(0.6f, 0.6f, 1f), EndScale = new Vector3(3.1f, 3.1f, 1f),
                Intensity = 1.30f, Alpha = 0.88f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnInkSmokeBurst(unitId, pos + Vector3.up * 0.5f, fwd, 5, 1.5f, 4.0f, 1.2f, 2.6f, 0.46f, core, mid, edge, ink);
            SpawnSparks(unitId, center + fwd * 0.5f, fwd, 16, 5.5f, 13f, 0.20f, 0.44f, core, mid, edge, gravity: 8f, spread: 0.9f);
        }

        /// <summary>W Swap SpaceTear connecting previous Okada position to decoy + counter slash!</summary>
        public static void SpawnFeintSwap(int unitId, Vector3 oldPos, Vector3 decoyPos, Quaternion strikeRot, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 pA = oldPos + Vector3.up * 1.05f;
            Vector3 pB = decoyPos + Vector3.up * 1.05f;
            Vector3 delta = pB - pA;
            float dist = delta.magnitude;
            if (dist > 0.4f)
            {
                PushElem(new FxElem
                {
                    Kind = ElemKind.SpaceTear, OwnerUnitId = unitId, Duration = 0.38f, PhaseSpeed = 3.2f,
                    Pos = pA, Rot = Quaternion.LookRotation(delta / dist, Vector3.up),
                    StartScale = new Vector3(0.95f, 0.95f, dist),
                    EndScale = new Vector3(0.28f, 0.28f, dist),
                    Intensity = 1.75f, Alpha = 0.98f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
            }
            SpawnInkSmokeBurst(unitId, pA, Vector3.up, 5, 1.4f, 3.6f, 1.2f, 2.5f, 0.42f, core, mid, edge, ink);
            SpawnFeintSlash(unitId, decoyPos, strikeRot, crimson, isCounter: true);
        }

        /// <summary>E Iaido Draw lunge burst: razor SpaceTear flash at unsheathe origin + wide iaido crescent + steel sparks (scales with chargeFrac).</summary>
        public static void SpawnIaidoDash(int unitId, Vector3 pos, Quaternion facingRot, bool crimson, bool isCounter, float chargeFrac = 0f)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 chest = pos + Vector3.up * 1.10f;
            float c = Mathf.Clamp01(chargeFrac);
            float scaleBoost = 1f + 0.38f * c;
            bool strongFlash = isCounter || c >= 0.55f;

            // Sharp iaido draw slash tearing forward from the scabbard (tight & crisp)
            PushElem(new FxElem
            {
                Kind = ElemKind.SpaceTear, OwnerUnitId = unitId, Duration = 0.36f + 0.06f * c, PhaseSpeed = 3.8f,
                Pos = chest - fwd * 0.3f, Rot = facingRot,
                StartScale = new Vector3((isCounter ? 0.95f : 0.75f) * scaleBoost, (isCounter ? 0.95f : 0.75f) * scaleBoost, 4.5f + 1.1f * c),
                EndScale = new Vector3(0.16f, 0.16f, 4.5f + 1.1f * c),
                Intensity = (isCounter ? 1.65f : 1.40f) + 0.25f * c, Alpha = 1f, TwoPass = true,
                Core = strongFlash && crimson ? GoldParryCore : core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.32f + 0.05f * c, PhaseSpeed = 3.4f,
                Pos = chest, Rot = facingRot * Quaternion.Euler(0f, 0f, -14f),
                StartScale = new Vector3(2.15f * scaleBoost, 0.92f * scaleBoost, 2.15f * scaleBoost),
                EndScale = new Vector3(3.20f * scaleBoost, 1.08f * scaleBoost, 3.20f * scaleBoost),
                Intensity = 1.40f + 0.25f * c, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            if (strongFlash)
            {
                PushElem(new FxElem
                {
                    Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.26f + 0.04f * c, PhaseSpeed = 2.0f,
                    Pos = chest + fwd * 0.45f, Rot = Quaternion.identity,
                    StartScale = new Vector3(0.85f * scaleBoost, 0.85f * scaleBoost, 1f),
                    EndScale = new Vector3(2.45f * scaleBoost, 2.45f * scaleBoost, 1f),
                    Intensity = 1.75f + 0.25f * c, Alpha = 1f, Billboard = true, TwoPass = true,
                    Core = crimson ? GoldParryCore : core, Mid = mid, Edge = edge, Ink = ink,
                });
            }
            SpawnSparks(unitId, chest + fwd * 0.45f, fwd, 14 + Mathf.RoundToInt(8f * c), 6f, 14f + 3f * c, 0.18f, 0.40f, core, mid, edge, gravity: 7f, spread: 0.70f);
            SpawnFlashLight(chest, crimson ? new Color(1f, 0.20f, 0.20f) : new Color(0.75f, 0.90f, 1f), 9.5f + 3.5f * c, 8.5f + 2f * c, 0.20f + 0.06f * c);
        }

        /// <summary>Draws the clean terrain-draped ground trap ring around an active W iaido decoy OR real E iaido stance (1:1 visual mindgame).</summary>
        public static void DrawDecoyTrapRing(Vector3 decoyPos, float triggerRadiusMeters, float timePhase, bool crimson, Camera cam = null)
        {
            EnsureAssets();
            if (matDashAdd == null) return;
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            var disc = GetTerrainDrapedDisc(decoyPos, triggerRadiusMeters, 0.12f);
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdCoreColor, core);
            mpb.SetColor(IdMidColor, mid);
            mpb.SetColor(IdEdgeColor, edge);
            mpb.SetColor(IdInkColor, ink);
            mpb.SetFloat(IdProgress, 0.25f);
            mpb.SetFloat(IdPhase, timePhase * 1.2f);
            mpb.SetFloat(IdIntensity, 1.05f);
            mpb.SetFloat(IdMode, 4f);
            Graphics.DrawMesh(disc, Matrix4x4.identity, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(disc, Matrix4x4.identity, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
        }

        /// <summary>Draws E Hitokiri Pincers charging zone + glowing SpaceTear tension threads between opposing/triangle phantoms!</summary>
        public static void DrawPincerTelegraph(Vector3 center, Vector3 p0, Vector3 p1, Vector3 p2, int count, float radiusMeters, float chargeFrac, float timePhase, bool crimson, Camera cam = null)
        {
            EnsureAssets();
            if (matDashAdd == null) return;
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            var disc = GetTerrainDrapedDisc(center, radiusMeters, 0.12f);

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdCoreColor, core);
            mpb.SetColor(IdMidColor, mid);
            mpb.SetColor(IdEdgeColor, edge);
            mpb.SetColor(IdInkColor, ink);
            mpb.SetFloat(IdProgress, 0.25f);
            mpb.SetFloat(IdPhase, timePhase * 1.8f);
            mpb.SetFloat(IdIntensity, 1.40f + chargeFrac * 0.45f);
            mpb.SetFloat(IdMode, 4f);
            Graphics.DrawMesh(disc, Matrix4x4.identity, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(disc, Matrix4x4.identity, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

            // Tension slash threads connecting each phantom straight through the center!
            if (meshSpaceTear != null)
            {
                float beamW = Mathf.Lerp(0.32f, 0.72f, chargeFrac);
                mpb.SetFloat(IdMode, 9f);
                mpb.SetFloat(IdProgress, 0.18f);
                mpb.SetFloat(IdIntensity, 1.35f + chargeFrac * 0.55f);
                for (int i = 0; i < count; i++)
                {
                    Vector3 s = (i == 0 ? p0 : i == 1 ? p1 : p2) + Vector3.up * 1.05f;
                    Vector3 e = center + (center - (i == 0 ? p0 : i == 1 ? p1 : p2)) + Vector3.up * 1.05f;
                    Vector3 d = e - s;
                    float len = d.magnitude;
                    if (len < 0.2f) continue;
                    var bm = Matrix4x4.TRS(s, Quaternion.LookRotation(d / len, Vector3.up), new Vector3(beamW, beamW, len));
                    Graphics.DrawMesh(meshSpaceTear, bm, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                    Graphics.DrawMesh(meshSpaceTear, bm, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                }
            }
        }

        /// <summary>E Hitokiri Pincers snap detonation: intersecting SpaceTear rays + converging pull shockwave + central X-cleave!</summary>
        public static void SpawnPincerSnap(int unitId, Vector3 center, Vector3 p0, Vector3 p1, Vector3 p2, int count, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Color accentCore = crimson ? GoldParryCore : core;
            Vector3 chest = center + Vector3.up * 1.10f;

            // 1. Blazing SpaceTear rays along every phantom trajectory!
            for (int i = 0; i < count; i++)
            {
                Vector3 baseP = i == 0 ? p0 : i == 1 ? p1 : p2;
                Vector3 s = baseP + Vector3.up * 1.05f;
                Vector3 e = center + (center - baseP) + Vector3.up * 1.05f;
                Vector3 d = e - s;
                float len = d.magnitude;
                if (len < 0.2f) continue;
                PushElem(new FxElem
                {
                    Kind = ElemKind.SpaceTear, OwnerUnitId = unitId, Duration = 0.44f, PhaseSpeed = 3.0f,
                    Pos = s, Rot = Quaternion.LookRotation(d / len, Vector3.up),
                    StartScale = new Vector3(0.78f, 0.78f, len),
                    EndScale = new Vector3(0.20f, 0.20f, len),
                    Intensity = 1.45f, Alpha = 0.96f, TwoPass = true,
                    Core = accentCore, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
            }

            // 2. Central intersecting slashes + imploding pull ring + star (matched tightly to 3.2 m pincer radius!)
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.38f, PhaseSpeed = 2.6f,
                Pos = chest, Rot = Quaternion.Euler(0f, 35f, 30f),
                StartScale = new Vector3(2.25f, 1.05f, 2.25f), EndScale = new Vector3(3.30f, 1.20f, 3.30f),
                Intensity = 1.35f, Alpha = 1f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.38f, Phase = 0.15f, PhaseSpeed = -2.6f,
                Pos = chest, Rot = Quaternion.Euler(0f, 155f, -30f),
                StartScale = new Vector3(-2.25f, 1.05f, 2.25f), EndScale = new Vector3(-3.30f, 1.20f, 3.30f),
                Intensity = 1.35f, Alpha = 1f, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.26f, PhaseSpeed = 1.6f,
                Pos = chest, Rot = Quaternion.identity,
                StartScale = new Vector3(0.95f, 0.95f, 1f), EndScale = new Vector3(2.65f, 2.65f, 1f),
                Intensity = 1.75f, Alpha = 1f, Billboard = true, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink,
            });
            // Imploding pull ring
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.38f, PhaseSpeed = 2.6f,
                Pos = center + Vector3.up * 0.12f, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(6.2f, 6.2f, 1f), EndScale = new Vector3(0.7f, 0.7f, 1f),
                Intensity = 1.75f, Alpha = 0.96f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnInkSmokeBurst(unitId, chest, Vector3.up, 8, 2.0f, 5.2f, 1.4f, 3.2f, 0.58f, core, mid, edge, ink);
            SpawnSparks(unitId, chest, Vector3.up, 24, 6f, 15f, 0.24f, 0.52f, accentCore, mid, edge, gravity: 10f, spread: 1.15f);
            SpawnFlashLight(chest, crimson ? new Color(1f, 0.20f, 0.18f) : new Color(0.75f, 0.88f, 1f), 10.5f, 9.5f, 0.24f);
        }

        /// <summary>Draws T Domain of Silence: terrain-draped sumi-e arena shadow, single crisp boundary ring, and twin counter-sweeping 3D katana arcs orbiting the perimeter!</summary>
        public static void DrawSilenceDomain(Vector3 center, float radiusMeters, float remainingFrac, float timePhase, bool crimson, Camera cam = null)
        {
            EnsureAssets();
            if (matDashAdd == null) return;
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            float prog = 1f - Mathf.Clamp01(remainingFrac);
            Vector3 gp = GroundAt(center, 0.08f);

            mpb ??= new MaterialPropertyBlock();

            // 1. Subtle terrain-draped sumi-e dark ink shadow darkening the ground inside the domain without sinking on curbs/slopes
            var veilDisc = GetTerrainDrapedDisc(center, radiusMeters * 1.05f, 0.10f);
            mpb.Clear();
            mpb.SetColor(IdCoreColor, core);
            mpb.SetColor(IdMidColor, mid);
            mpb.SetColor(IdEdgeColor, edge);
            mpb.SetColor(IdInkColor, new Color(ink.r, ink.g, ink.b, 0.36f));
            mpb.SetFloat(IdProgress, 0.20f);
            mpb.SetFloat(IdPhase, timePhase * 0.30f);
            mpb.SetFloat(IdIntensity, 0.38f);
            mpb.SetFloat(IdMode, 7f);
            Graphics.DrawMesh(veilDisc, Matrix4x4.identity, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

            // 2. Crisp terrain-draped calligraphic boundary ring matched 1:1 to exact domain radius (conforms to sidewalks, curbs, bridges, stairs!)
            var ringDisc = GetTerrainDrapedDisc(center, radiusMeters, 0.15f);
            mpb.Clear();
            mpb.SetColor(IdCoreColor, core);
            mpb.SetColor(IdMidColor, mid);
            mpb.SetColor(IdEdgeColor, edge);
            mpb.SetColor(IdInkColor, ink);
            mpb.SetFloat(IdProgress, prog);
            mpb.SetFloat(IdPhase, timePhase * 1.5f);
            mpb.SetFloat(IdIntensity, 1.35f);
            mpb.SetFloat(IdMode, 4f);
            Graphics.DrawMesh(ringDisc, Matrix4x4.identity, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(ringDisc, Matrix4x4.identity, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

            // 3. Twin sweeping sumi-e katana vortex arcs gliding along the domain rim at contrasting heights & tilts!
            if (matSlashAdd != null && meshSlash220 != null)
            {
                float arcScale = radiusMeters * 0.90f;
                mpb.Clear();
                mpb.SetColor(IdCoreColor, core);
                mpb.SetColor(IdMidColor, mid);
                mpb.SetColor(IdEdgeColor, edge);
                mpb.SetColor(IdInkColor, ink);
                mpb.SetFloat(IdProgress, 0.26f);
                mpb.SetFloat(IdWaveMode, 1f);

                // Lower fast grazing blade rim
                Quaternion rotA = Quaternion.Euler(7f, timePhase * 240f, 12f);
                var mtxA = Matrix4x4.TRS(gp + Vector3.up * 0.42f, rotA, new Vector3(arcScale, 0.85f, arcScale));
                mpb.SetFloat(IdPhase, timePhase * 2.2f);
                mpb.SetFloat(IdIntensity, 1.05f);
                Graphics.DrawMesh(meshSlash220, mtxA, matSlashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(meshSlash220, mtxA, matSlashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

                // Upper counter-spinning tilted katana wake
                Quaternion rotB = Quaternion.Euler(-11f, -timePhase * 195f + 140f, -18f);
                var mtxB = Matrix4x4.TRS(gp + Vector3.up * 1.42f, rotB, new Vector3(arcScale * 0.84f, 0.92f, arcScale * 0.84f));
                mpb.SetFloat(IdPhase, -timePhase * 2.6f + 0.5f);
                mpb.SetFloat(IdIntensity, 1.00f);
                Graphics.DrawMesh(meshSlash220, mtxB, matSlashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(meshSlash220, mtxB, matSlashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        /// <summary>Spawns razor-sharp 3D katana arcs sweeping through the T Domain of Silence (tightened to fit strictly inside dome).</summary>
        public static void SpawnDomainAmbientCut(int unitId, Vector3 domainCenter, float radiusMeters, int cutIdx, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            uint seed = (uint)(unitId * 31337 + cutIdx * 2654435761u);
            float r1 = Hash01(seed);
            float r2 = Hash01(seed ^ 0x9E3779B9u);
            float r3 = Hash01(seed ^ 0x85EBCA6Bu);
            float r4 = Hash01(seed ^ 0xC2B2AE35u);

            float ang = r1 * Mathf.PI * 2f;
            float offsetRad = radiusMeters * Mathf.Lerp(0.06f, 0.36f, r2);
            float y = Mathf.Lerp(0.65f, 1.75f, r3);
            Vector3 cutPos = domainCenter + new Vector3(Mathf.Cos(ang) * offsetRad, y, Mathf.Sin(ang) * offsetRad);

            float yaw = r4 * 360f;
            float pitch = Mathf.Lerp(-24f, 24f, r2);
            float roll = (cutIdx % 2 == 0 ? 1f : -1f) * Mathf.Lerp(20f, 52f, r3);
            float dirSign = (cutIdx % 2 == 0) ? 1f : -1f;
            float s0 = Mathf.Lerp(1.75f, 2.35f, r1);
            float s1 = s0 * 1.32f;

            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.28f, Phase = r2 * 0.2f, PhaseSpeed = 3.8f * dirSign,
                Pos = cutPos, Rot = Quaternion.Euler(pitch, yaw, roll),
                StartScale = new Vector3(s0 * dirSign, 1.0f, s0),
                EndScale = new Vector3(s1 * dirSign, 1.18f, s1),
                Intensity = 1.50f, Alpha = 0.90f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });

            if ((cutIdx % 3) == 0)
            {
                Quaternion waveRot = Quaternion.Euler(pitch * 0.6f, yaw + 35f, -roll * 0.7f);
                PushElem(new FxElem
                {
                    Kind = ElemKind.WindWave, OwnerUnitId = unitId, Duration = 0.24f, PhaseSpeed = 3.2f,
                    Pos = cutPos, Rot = waveRot,
                    StartScale = new Vector3(1.75f, 1.0f, 1.75f),
                    EndScale = new Vector3(2.55f, 1.15f, 2.55f),
                    Intensity = 1.45f, Alpha = 0.88f, TwoPass = true,
                    Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
                SpawnSparks(unitId, cutPos, waveRot * Vector3.forward, 8, 5.5f, 13f, 0.16f, 0.34f, core, mid, edge, gravity: 7f, spread: 0.95f);
            }
        }

        /// <summary>Spawns a double-arc samurai strike + glint flash on damage tick inside T Domain of Silence.</summary>
        public static void SpawnDomainSlash(int unitId, Vector3 pos, int strikeIdx, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            float yaw = (strikeIdx * 137.5f) % 360f;
            float roll = ((strikeIdx % 2 == 0) ? 1f : -1f) * (24f + (strikeIdx * 19) % 32);
            Vector3 center = pos + Vector3.up * 1.15f;

            PushElem(new FxElem
            {
                Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.32f, PhaseSpeed = 3.5f,
                Pos = center, Rot = Quaternion.Euler(-12f, yaw, roll),
                StartScale = new Vector3(2.15f, 1.05f, 2.15f), EndScale = new Vector3(3.25f, 1.22f, 3.25f),
                Intensity = 1.70f, Alpha = 0.92f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.WindWave, OwnerUnitId = unitId, Duration = 0.28f, Phase = 0.12f, PhaseSpeed = -3.2f,
                Pos = center + Vector3.up * 0.15f, Rot = Quaternion.Euler(14f, yaw + 55f, -roll * 0.85f),
                StartScale = new Vector3(1.85f, 1.0f, 1.85f), EndScale = new Vector3(2.85f, 1.18f, 2.85f),
                Intensity = 1.55f, Alpha = 0.90f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.22f, PhaseSpeed = 1.8f,
                Pos = center, Rot = Quaternion.identity,
                StartScale = new Vector3(0.60f, 0.60f, 1f), EndScale = new Vector3(1.75f, 1.75f, 1f),
                Intensity = 1.95f, Alpha = 0.92f, Billboard = true, TwoPass = true,
                Core = crimson ? GoldParryCore : core, Mid = mid, Edge = edge, Ink = ink,
            });
            SpawnSparks(unitId, center, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, 12, 6f, 14f, 0.18f, 0.40f, core, mid, edge, gravity: 8f, spread: 1.0f);
        }

        /// <summary>T Domain of Silence emerge finisher: 4-layer samurai sword-tempest eruption + twin opposing crescent waves fitted to the 3.8 m dome!</summary>
        public static void SpawnDomainEmergeFinisher(int unitId, Vector3 domainCenter, Vector3 emergePos, bool crimson)
        {
            EnsureAssets();
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            Color accentCore = crimson ? GoldParryCore : core;
            Vector3 ground = GroundAt(domainCenter, 0.10f);
            Vector3 center = ground + Vector3.up * 1.15f;
            Vector3 emergeChest = GroundAt(emergePos, 0.10f) + Vector3.up * 1.20f;

            // 1. 4-layer asymmetric samurai katana tempest fitted cleanly inside the 3.8 m dome
            float[] yaws = { 18f, 132f, 245f, 310f };
            float[] rolls = { 22f, -38f, 14f, -26f };
            float[] heights = { 0.85f, 1.35f, 1.75f, 1.10f };
            for (int i = 0; i < 4; i++)
            {
                float dir = (i % 2 == 0) ? 1f : -1f;
                PushElem(new FxElem
                {
                    Kind = ElemKind.Slash220, OwnerUnitId = unitId, Duration = 0.46f + i * 0.04f,
                    Phase = i * 0.07f, PhaseSpeed = (2.8f + i * 0.35f) * dir,
                    Pos = ground + Vector3.up * heights[i],
                    Rot = Quaternion.Euler((i - 1.5f) * 9f, yaws[i], rolls[i]),
                    StartScale = new Vector3(2.65f * dir, 1.15f, 2.65f),
                    EndScale = new Vector3(4.25f * dir, 1.45f, 4.25f),
                    Intensity = 1.75f, Alpha = 0.90f, TwoPass = true,
                    Core = i == 0 ? accentCore : core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
                });
            }

            // 2. Twin opposing sculpted WindWave crescents cleaving outward across the domain
            Quaternion waveA = Quaternion.Euler(-8f, 32f, 24f);
            Quaternion waveB = Quaternion.Euler(10f, 212f, -28f);
            PushElem(new FxElem
            {
                Kind = ElemKind.WindWave, OwnerUnitId = unitId, Duration = 0.44f, PhaseSpeed = 2.6f,
                Pos = center, Rot = waveA,
                StartScale = new Vector3(2.35f, 1.35f, 2.35f), EndScale = new Vector3(3.95f, 1.60f, 3.95f),
                Intensity = 1.75f, Alpha = 0.90f, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.WindWave, OwnerUnitId = unitId, Duration = 0.44f, Phase = 0.14f, PhaseSpeed = -2.6f,
                Pos = center + Vector3.up * 0.25f, Rot = waveB,
                StartScale = new Vector3(2.20f, 1.28f, 2.20f), EndScale = new Vector3(3.75f, 1.50f, 3.75f),
                Intensity = 1.65f, Alpha = 0.88f, TwoPass = true,
                Core = core, Mid = mid, Edge = edge, Ink = ink, Crimson = crimson,
            });

            // 3. Emerge flash star right behind the victim + single clean ground shockwave fitted to dome
            PushElem(new FxElem
            {
                Kind = ElemKind.ParryStar, OwnerUnitId = unitId, Duration = 0.36f, PhaseSpeed = 1.6f,
                Pos = emergeChest, Rot = Quaternion.identity,
                StartScale = new Vector3(1.35f, 1.35f, 1f), EndScale = new Vector3(3.80f, 3.80f, 1f),
                Intensity = 2.3f, Alpha = 0.92f, Billboard = true, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink,
            });
            PushElem(new FxElem
            {
                Kind = ElemKind.ShockRing, OwnerUnitId = unitId, Duration = 0.42f, PhaseSpeed = 2.2f,
                Pos = ground + Vector3.up * 0.04f, Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(2.2f, 2.2f, 1f), EndScale = new Vector3(7.0f, 7.0f, 1f),
                Intensity = 1.75f, Alpha = 0.88f, TwoPass = true,
                Core = accentCore, Mid = mid, Edge = edge, Ink = ink,
            });

            // 4. Sweeping ink mist + 28 razor sparks bursting radially + dynamic flash light
            SpawnInkSmokeBurst(unitId, ground + Vector3.up * 0.7f, Vector3.up, 8, 2.8f, 6.4f, 1.3f, 2.9f, 0.58f, core, mid, edge, ink);
            SpawnSparks(unitId, emergeChest, Vector3.up, 28, 6.5f, 17f, 0.22f, 0.52f, accentCore, mid, edge, gravity: 10f, spread: 1.20f);
            SpawnFlashLight(center, crimson ? new Color(1f, 0.16f, 0.18f) : new Color(0.75f, 0.90f, 1f), 13f, 10f, 0.30f);
        }

        /// <summary>Draws a clean, sharp samurai parry stance: sleek cold-steel ground ring, razor blade-edge gleam star at the katana guard, and crisp vertical parry edge.</summary>
        public static void DrawParryGuardRing(Vector3 pos, Quaternion facingRot, float timePhase, float remainingFrac, Camera cam = null)
        {
            EnsureAssets();
            if (matDashAdd == null) return;
            var quadXY = ViewRuntimeUtils.GetUnitQuadXY();
            var activeCam = cam != null ? cam : Camera.main;
            Vector3 fwd = facingRot * Vector3.forward;

            // 1. Sleek steel & dark-ink samurai stance ring draped onto terrain under Okada's feet
            float r = 0.95f + 0.03f * Mathf.Sin(timePhase * 14f);
            var ringDisc = GetTerrainDrapedDisc(pos, r, 0.12f);
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdCoreColor, SteelCore);
            mpb.SetColor(IdMidColor, SteelMid);
            mpb.SetColor(IdEdgeColor, SteelEdge);
            mpb.SetColor(IdInkColor, SteelInk);
            mpb.SetFloat(IdProgress, 1f - Mathf.Clamp01(remainingFrac));
            mpb.SetFloat(IdPhase, timePhase * 1.8f);
            mpb.SetFloat(IdIntensity, 0.95f);
            mpb.SetFloat(IdMode, 4f);
            Graphics.DrawMesh(ringDisc, Matrix4x4.identity, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(ringDisc, Matrix4x4.identity, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

            // 2. Razor upright blade-deflect sheen line aligned with the raised katana
            Vector3 guardCenter = pos + fwd * 0.45f + Vector3.up * 1.24f;
            if (meshSpaceTear != null)
            {
                Vector3 bladeDir = (facingRot * new Vector3(0.28f, 0.96f, 0.08f)).normalized;
                Vector3 bladeBase = guardCenter - bladeDir * 0.62f;
                var bladeMtx = Matrix4x4.TRS(bladeBase, Quaternion.LookRotation(bladeDir, Vector3.up), new Vector3(0.20f, 0.20f, 1.25f));
                mpb.Clear();
                mpb.SetColor(IdCoreColor, SteelCore);
                mpb.SetColor(IdMidColor, SteelMid);
                mpb.SetColor(IdEdgeColor, SteelEdge);
                mpb.SetColor(IdInkColor, SteelInk);
                mpb.SetFloat(IdProgress, 0.22f);
                mpb.SetFloat(IdPhase, timePhase * 3.5f);
                mpb.SetFloat(IdIntensity, 1.15f);
                mpb.SetFloat(IdMode, 9f);
                Graphics.DrawMesh(meshSpaceTear, bladeMtx, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(meshSpaceTear, bladeMtx, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }

            // 3. Sharp Sekiro-style 4-point steel blade-gleam star (Mode 1 = ParryStar) glinting right at the katana guard
            Quaternion billRot = activeCam != null ? activeCam.transform.rotation : Quaternion.identity;
            float gleam = 0.90f + 0.22f * Mathf.Sin(timePhase * 22f);
            var starMtx = Matrix4x4.TRS(guardCenter, billRot, new Vector3(1.18f * gleam, 1.18f * gleam, 1f));
            mpb.Clear();
            mpb.SetColor(IdCoreColor, SteelCore);
            mpb.SetColor(IdMidColor, SteelMid);
            mpb.SetColor(IdEdgeColor, SteelEdge);
            mpb.SetColor(IdInkColor, SteelInk);
            mpb.SetFloat(IdProgress, 0.24f);
            mpb.SetFloat(IdPhase, timePhase * 1.4f);
            mpb.SetFloat(IdIntensity, 1.38f);
            mpb.SetFloat(IdMode, 1f);
            Graphics.DrawMesh(quadXY, starMtx, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(quadXY, starMtx, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
        }

        /// <summary>Draws the floating calligraphic Scar X sigil hovering over a DelayedCut victim (Steel normally, Crimson under D).</summary>
        public static void DrawBloodScarSigil(Vector3 victimPos, float timePhase, bool crimson = false, Camera cam = null)
        {
            EnsureAssets();
            if (matDashAdd == null) return;
            GetPalette(crimson, out var core, out var mid, out var edge, out var ink);
            var quad = ViewRuntimeUtils.GetUnitQuadXY();
            var activeCam = cam != null ? cam : Camera.main;
            Quaternion rot = activeCam != null ? activeCam.transform.rotation : Quaternion.identity;
            float s = 1.45f + 0.12f * Mathf.Sin(timePhase * 10f);
            var mtx = Matrix4x4.TRS(victimPos + Vector3.up * 1.15f, rot, new Vector3(s, s, 1f));

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdCoreColor, core);
            mpb.SetColor(IdMidColor, mid);
            mpb.SetColor(IdEdgeColor, edge);
            mpb.SetColor(IdInkColor, ink);
            mpb.SetFloat(IdProgress, 0.2f);
            mpb.SetFloat(IdPhase, timePhase);
            mpb.SetFloat(IdIntensity, 2.0f);
            mpb.SetFloat(IdMode, 3f);

            Graphics.DrawMesh(quad, mtx, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(quad, mtx, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
        }

        // ── Per-Frame Step & Draw ───────────────────────────────────────────

        public static void StepAndDraw(float dt, Camera cam = null)
        {
            // Step lights
            for (int i = 0; i < flashLights.Length; i++)
            {
                var l = flashLights[i].Light;
                if (l == null || !l.enabled) continue;
                flashLights[i].Age += dt;
                float frac = flashLights[i].Age / Mathf.Max(0.01f, flashLights[i].Duration);
                if (frac >= 1f) { l.enabled = false; }
                else { l.intensity = flashLights[i].PeakIntensity * (1f - frac) * (1f - frac); }
            }

            if (activeElems.Count == 0) return;
            EnsureAssets();
            if (matSlashAdd == null || matDashAdd == null) return;

            var activeCam = cam != null ? cam : Camera.main;
            Quaternion camRot = activeCam != null ? activeCam.transform.rotation : Quaternion.identity;
            Vector3 camFwd = activeCam != null ? activeCam.transform.forward : Vector3.forward;
            var quadXY = ViewRuntimeUtils.GetUnitQuadXY();
            mpb ??= new MaterialPropertyBlock();

            for (int i = activeElems.Count - 1; i >= 0; i--)
            {
                var el = activeElems[i];
                el.Age += dt;
                if (el.Age >= el.Duration)
                {
                    activeElems.RemoveAt(i);
                    continue;
                }

                float p = Mathf.Clamp01(el.Age / Mathf.Max(0.001f, el.Duration));
                el.Phase += dt * el.PhaseSpeed;

                if (el.Vel.sqrMagnitude > 1e-6f || el.Gravity != 0f)
                {
                    el.Vel.y -= el.Gravity * dt;
                    if (el.Drag > 0f) el.Vel *= Mathf.Exp(-el.Drag * dt);
                    el.Pos += el.Vel * dt;
                }

                activeElems[i] = el;

                float ease = 1f - (1f - p) * (1f - p);
                Vector3 scale = Vector3.LerpUnclamped(el.StartScale, el.EndScale, ease);
                Quaternion rot = el.Billboard ? camRot : el.Rot;

                if (el.Kind == ElemKind.Spark && el.Vel.sqrMagnitude > 1e-4f)
                {
                    Vector3 up = el.Vel.normalized;
                    Vector3 side = Vector3.Cross(camFwd, up);
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                    Vector3 fwd = Vector3.Cross(side.normalized, up);
                    rot = Quaternion.LookRotation(fwd, up);
                }

                var mtx = Matrix4x4.TRS(el.Pos, rot, scale);

                mpb.Clear();
                mpb.SetColor(IdCoreColor, el.Core);
                mpb.SetColor(IdMidColor, el.Mid);
                mpb.SetColor(IdEdgeColor, el.Edge);
                mpb.SetColor(IdInkColor, el.Ink);
                mpb.SetFloat(IdProgress, p);
                mpb.SetFloat(IdPhase, el.Phase);
                mpb.SetFloat(IdIntensity, el.Intensity);

                Mesh mesh;
                Material matAdd, matInk;
                if (el.Kind == ElemKind.Slash160 || el.Kind == ElemKind.Slash220 || el.Kind == ElemKind.WindWave)
                {
                    mesh = el.Kind == ElemKind.Slash220 ? meshSlash220
                        : el.Kind == ElemKind.WindWave ? meshWindWave
                        : meshSlash160;
                    matAdd = matSlashAdd;
                    matInk = matSlashInk;
                    mpb.SetFloat(IdWaveMode, 0f);
                }
                else
                {
                    matAdd = matDashAdd;
                    matInk = matDashInk;
                    switch (el.Kind)
                    {
                        case ElemKind.DashCone:
                            mesh = meshDashCone;
                            mpb.SetFloat(IdMode, 0f);
                            break;
                        case ElemKind.DashFins:
                            mesh = meshDashFins;
                            mpb.SetFloat(IdMode, 6f);
                            break;
                        case ElemKind.ParryStar:
                            mesh = quadXY;
                            mpb.SetFloat(IdMode, 1f);
                            break;
                        case ElemKind.ShockRing:
                            mesh = quadXY;
                            mpb.SetFloat(IdMode, 2f);
                            break;
                        case ElemKind.BloodSpire:
                            mesh = meshBloodSpire;
                            mpb.SetFloat(IdMode, 5f);
                            break;
                        case ElemKind.InkSmoke:
                            mesh = quadXY;
                            mpb.SetFloat(IdMode, 7f);
                            break;
                        case ElemKind.GroundXCrack:
                            mesh = quadXY;
                            mpb.SetFloat(IdMode, 8f);
                            break;
                        case ElemKind.SpaceTear:
                            mesh = meshSpaceTear;
                            mpb.SetFloat(IdMode, 9f);
                            break;
                        default: // Spark
                            mesh = quadXY;
                            mpb.SetFloat(IdMode, 1f);
                            break;
                    }
                }

                if (mesh == null) continue;
                if (el.TwoPass && matInk != null)
                    Graphics.DrawMesh(mesh, mtx, matInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(mesh, mtx, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        // ── Procedural High-Resolution Geometry & Sumi-E Brush Texture ──────

        /// <summary>Builds a 3D curved katana crescent arc mesh centered on +Z with smooth radial & sori taper.</summary>
        static Mesh BuildCurvedSlashArcMesh(string name, float arcDeg, float innerRatio, float outerRadius, float domeLift, int segs)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            int ringVerts = segs + 1;
            var verts = new Vector3[ringVerts * 2];
            var uvs = new Vector2[ringVerts * 2];
            var cols = new Color[ringVerts * 2];
            var tris = new int[segs * 6];

            float halfRad = arcDeg * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                // Sweep from right (-halfRad) across front (+Z) to left (+halfRad)
                float a = Mathf.Lerp(-halfRad, halfRad, u);
                float sx = Mathf.Sin(a);
                float cz = Mathf.Cos(a);

                float bell = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI));
                // Asymmetric katana-whip profile: sweeping wide through the strike apex, snapping to a needle tip at u=1
                float whip = Mathf.Pow(bell, 0.76f) * (0.70f + 0.30f * Mathf.Clamp01(u * 1.45f));
                float rOut = outerRadius * (0.76f + 0.24f * whip);
                float rIn = rOut * Mathf.Lerp(0.92f, innerRatio, whip);
                float yOut = domeLift * (bell - 0.30f) + (u - 0.5f) * domeLift * 0.45f;
                float yIn = -domeLift * 0.22f * bell;

                verts[i * 2] = new Vector3(sx * rIn, yIn, cz * rIn);
                verts[i * 2 + 1] = new Vector3(sx * rOut, yOut, cz * rOut);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                cols[i * 2] = Color.white;
                cols[i * 2 + 1] = Color.white;

                if (i < segs)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 3;
                    tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Builds a sculpted 3D double-ribbed flying crescent blade wave (horizontal arc + subtle vertical keel) for WindBlade.</summary>
        static Mesh BuildWindWaveMesh(string name, float arcDeg, int segs)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            int ringVerts = segs + 1;
            // 3 radial rings: inner wake (v=0), raised mid-ridge (v=0.6), sharp leading cutting edge (v=1)
            var verts = new Vector3[ringVerts * 3];
            var uvs = new Vector2[ringVerts * 3];
            var cols = new Color[ringVerts * 3];
            var tris = new int[segs * 12];

            float halfRad = arcDeg * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = Mathf.Lerp(-halfRad, halfRad, u);
                float sx = Mathf.Sin(a);
                float cz = Mathf.Cos(a);
                float bell = Mathf.Sin(u * Mathf.PI);

                float rEdge = 0.85f + 0.35f * bell;
                float rMid = rEdge - 0.38f * bell;
                float rTail = rEdge - 0.88f * bell;

                // Center the crescent cleanly inside the 200 u (2.0 m) projectile hitbox circle!
                float zOff = -0.58f;
                verts[i * 3] = new Vector3(sx * rTail, 0f, cz * rTail + zOff);
                verts[i * 3 + 1] = new Vector3(sx * rMid, 0.14f * bell, cz * rMid + zOff);
                verts[i * 3 + 2] = new Vector3(sx * rEdge, 0.02f * bell, cz * rEdge + zOff);

                uvs[i * 3] = new Vector2(u, 0f);
                uvs[i * 3 + 1] = new Vector2(u, 0.62f);
                uvs[i * 3 + 2] = new Vector2(u, 1f);
                cols[i * 3] = Color.white;
                cols[i * 3 + 1] = Color.white;
                cols[i * 3 + 2] = Color.white;

                if (i < segs)
                {
                    int b = i * 3;
                    int t = i * 12;
                    tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 4;
                    tris[t + 3] = b; tris[t + 4] = b + 4; tris[t + 5] = b + 3;
                    tris[t + 6] = b + 1; tris[t + 7] = b + 2; tris[t + 8] = b + 5;
                    tris[t + 9] = b + 1; tris[t + 10] = b + 5; tris[t + 11] = b + 4;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Builds an aerodynamic funnel/spear cone oriented along +Z (nose at Z=+length if openTip, or Z=0..+length).</summary>
        static Mesh BuildConeMesh(string name, float tipR, float backR, float length, int radialSegs, int lenSegs, bool openTip)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            int colsCount = radialSegs + 1;
            int rowsCount = lenSegs + 1;
            var verts = new Vector3[colsCount * rowsCount];
            var uvs = new Vector2[colsCount * rowsCount];
            var colors = new Color[colsCount * rowsCount];
            var tris = new int[radialSegs * lenSegs * 6];

            for (int r = 0; r < rowsCount; r++)
            {
                float v = r / (float)lenSegs; // 0 = nose tip, 1 = wide trailing base
                // Smooth bullet/shock-cone curve
                float rad = Mathf.Lerp(tipR, backR, Mathf.Pow(v, 0.72f));
                float z = openTip ? Mathf.Lerp(0.15f * length, -0.85f * length, v) : Mathf.Lerp(length, 0f, v);
                for (int c = 0; c < colsCount; c++)
                {
                    float u = c / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * colsCount + c;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad, z);
                    uvs[idx] = new Vector2(u, v);
                    colors[idx] = Color.white;
                }
            }

            int ti = 0;
            for (int r = 0; r < lenSegs; r++)
            {
                for (int c = 0; c < radialSegs; c++)
                {
                    int i0 = r * colsCount + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + colsCount;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i3;
                    tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i1;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Builds 4 swept 3D speed-blade fins flaring back along -Z from nose (z=0.15) to tail (z=-1.0) for violent anime dashes.</summary>
        static Mesh BuildDashFinMesh(string name, int finCount, int lenSegs)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            int vertsPerFin = (lenSegs + 1) * 2;
            var verts = new Vector3[finCount * vertsPerFin];
            var uvs = new Vector2[finCount * vertsPerFin];
            var colors = new Color[finCount * vertsPerFin];
            var tris = new int[finCount * lenSegs * 6];

            int ti = 0;
            for (int f = 0; f < finCount; f++)
            {
                float baseAng = (f * Mathf.PI * 2f / finCount) + 0.38f;
                int vBase = f * vertsPerFin;
                for (int i = 0; i <= lenSegs; i++)
                {
                    float u = i / (float)lenSegs; // 0 = front tip, 1 = trailing wake
                    float z = Mathf.Lerp(0.18f, -1.0f, u);
                    float ang = baseAng + u * 0.42f;
                    float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    float flare = Mathf.Pow(u, 0.65f);
                    float rIn = Mathf.Lerp(0.06f, 0.32f, flare);
                    float rOut = Mathf.Lerp(0.10f, 0.92f, flare) * (0.65f + 0.35f * Mathf.Sin(u * Mathf.PI));

                    int idx = vBase + i * 2;
                    verts[idx] = new Vector3(ca * rIn, sa * rIn, z);
                    verts[idx + 1] = new Vector3(ca * rOut, sa * rOut, z);
                    uvs[idx] = new Vector2(u, 0f);
                    uvs[idx + 1] = new Vector2(u, 1f);
                    colors[idx] = Color.white;
                    colors[idx + 1] = Color.white;

                    if (i < lenSegs)
                    {
                        tris[ti++] = idx; tris[ti++] = idx + 1; tris[ti++] = idx + 3;
                        tris[ti++] = idx; tris[ti++] = idx + 3; tris[ti++] = idx + 2;
                    }
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Builds a jagged twisted vertical blade-spire mesh (Y = 0..1) for DelayedCut blood eruptions.</summary>
        static Mesh BuildBloodSpireMesh(string name, int radialSegs, int heightSegs)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            int colsCount = radialSegs + 1;
            int rowsCount = heightSegs + 1;
            var verts = new Vector3[colsCount * rowsCount];
            var uvs = new Vector2[colsCount * rowsCount];
            var colors = new Color[colsCount * rowsCount];
            var tris = new int[radialSegs * heightSegs * 6];

            for (int r = 0; r < rowsCount; r++)
            {
                float v = r / (float)heightSegs;
                float taper = Mathf.Pow(1f - v, 1.35f) * (0.45f + 0.55f * Mathf.Sin(Mathf.Clamp01(v * 3.5f) * Mathf.PI * 0.5f));
                float twist = v * 1.4f;
                for (int c = 0; c < colsCount; c++)
                {
                    float u = c / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f + twist;
                    // Star-blade fluted cross-section (3 sharp ridges)
                    float flute = 0.65f + 0.45f * Mathf.Abs(Mathf.Cos(u * Mathf.PI * 3f));
                    float rad = taper * flute * 0.48f;
                    int idx = r * colsCount + c;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * rad, v, Mathf.Sin(ang) * rad);
                    uvs[idx] = new Vector2(u, v);
                    colors[idx] = Color.white;
                }
            }

            int ti = 0;
            for (int r = 0; r < heightSegs; r++)
            {
                for (int c = 0; c < radialSegs; c++)
                {
                    int i0 = r * colsCount + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + colsCount;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i3;
                    tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i1;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Builds two crossed longitudinal planes along +Z (0..1) so SpaceTear blink slashes read boldly from any camera angle.</summary>
        static Mesh BuildCrossedBeamMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                // Horizontal ribbon (XZ)
                new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f),
                new Vector3(-0.5f, 0f, 1f), new Vector3(0.5f, 0f, 1f),
                // Vertical ribbon (YZ)
                new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0.5f, 0f),
                new Vector3(0f, -0.5f, 1f), new Vector3(0f, 0.5f, 1f),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f),
            };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white, Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 1, 4, 6, 7, 4, 7, 5 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Generates a seamless 256×256 tileable Sumi-E brush-stroke, FBM turbulence, and ink-splatter texture.</summary>
        static Texture2D GenerateSumiBrushTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = "OkadaSumiBrushNoise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float fy = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float fx = x / (float)size;
                    // R: Anisotropic horizontal dry-brush bristle streaks (high freq in Y, stretched in X)
                    float streak = 0.55f * TileNoise(fx * 4f, fy * 28f, 4, 28, 17u)
                                 + 0.30f * TileNoise(fx * 8f, fy * 56f, 8, 56, 43u)
                                 + 0.15f * TileNoise(fx * 16f, fy * 16f, 16, 16, 91u);
                    streak = Mathf.Clamp01((streak - 0.16f) * 1.45f);

                    // G: Multi-octave seamless FBM turbulence
                    float fbm = 0.50f * TileNoise(fx * 4f, fy * 4f, 4, 4, 101u)
                              + 0.28f * TileNoise(fx * 8f, fy * 8f, 8, 8, 211u)
                              + 0.14f * TileNoise(fx * 16f, fy * 16f, 16, 16, 307u)
                              + 0.08f * TileNoise(fx * 32f, fy * 32f, 32, 32, 409u);

                    // B: Sharp ink-droplet splatter mask
                    float d1 = TileNoise(fx * 12f, fy * 24f, 12, 24, 521u);
                    float d2 = TileNoise(fx * 24f, fy * 24f, 24, 24, 631u);
                    float splat = Mathf.Clamp01(Mathf.Pow(d1 * d2 * 2.4f, 2.2f));

                    px[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(streak * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(fbm * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(splat * 255f), 0, 255),
                        255);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        static float TileNoise(float x, float y, int periodX, int periodY, uint seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float tx = x - ix;
            float ty = y - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            int x0 = ((ix % periodX) + periodX) % periodX;
            int y0 = ((iy % periodY) + periodY) % periodY;
            int x1 = (x0 + 1) % periodX;
            int y1 = (y0 + 1) % periodY;

            float v00 = CellHash(x0, y0, seed);
            float v10 = CellHash(x1, y0, seed);
            float v01 = CellHash(x0, y1, seed);
            float v11 = CellHash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(v00, v10, tx), Mathf.Lerp(v01, v11, tx), ty);
        }

        static float CellHash(int x, int y, uint seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263) ^ seed;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777215f;
        }
    }
}
