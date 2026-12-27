using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Renders <see cref="DarkSakuraShadowGiant"/> Heaven's Feel / Fate/Unlimited Codes visuals:
    /// curb/wall-safe pitch-black Grail swamp telegraph with built-in shrinking countdown ring,
    /// towering animated 3D Shadow Giant emerging behind the zone to smash dead-center onto
    /// <see cref="DarkSakuraShadowGiant.GiantCenter"/>, and an explosive, snappy FUC slam impact
    /// (instant crimson shock flash + fractured obsidian crater, fast sweeping 3D shadow-wave crown
    /// <c>syougekiA</c>, outer ground-hugging splash skirt <c>numanami</c>, outward shadow whip jets,
    /// and high-velocity ink-splatter streaks — all dispersing cleanly by 0.50 s so zero center clutter lingers).
    /// </summary>
    internal static class DarkSakuraShadowGiantView
    {
        const float GeomEps = 1e-2f;
        const float SlamClipNameFallbackSeconds = 2.10f;
        const float ImpactSampleSeconds = 1.25f;

        const float SlamTotalDuration = 2.35f;
        const float MainCrownDuration = 0.50f;
        const float SplashSkirtDuration = 0.40f;
        const float WhipJetDuration = 0.44f;
        const float ShardDuration = 0.48f;

        const int SwampDiscSegs = 64;
        const int SwampDiscRings = 14;
        const int MainCrownSegs = 72;
        const int SplashSkirtSegs = 60;
        const int WhipJetCount = 8;
        const int WhipJetSegs = 8;
        const int ShardCount = 12;

        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdMode = Shader.PropertyToID("_Mode");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdSeed = Shader.PropertyToID("_Seed");

        static readonly Color TelegraphMud = new Color(0.007f, 0.002f, 0.006f, 0.99f);
        static readonly Color CraterMud = new Color(0.006f, 0.002f, 0.005f, 0.99f);
        static readonly Color CrownObsidian = new Color(0.008f, 0.002f, 0.006f, 0.99f);

        // Clear ally vs enemy highlight on F AoE telegraph circle, countdown ring, crater & slam edges
        // (matches Rin F / ally unit rings / spectator Blue vs Red while keeping Heaven's Feel pitch-black mud).
        static readonly Color AllyGiantAccent = new Color(0.14f, 1.52f, 2.20f, 1f);
        static readonly Color EnemyGiantAccent = new Color(2.10f, 0.055f, 0.035f, 1f);

        static Color AccentFor(bool isFriendly) => isFriendly ? AllyGiantAccent : EnemyGiantAccent;

        sealed class GiantSlot
        {
            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;

            public GameObject ModelGo;
            public Animation ModelAnim;
            public AnimationClip SlamClip;
            public GameObject SourcePrefab;
            public Vector3 ImpactLocalOffsetXZ;

            public bool HasCachedGeom;
            public MapNavGrid LastNav;
            public float LastCenterX;
            public float LastCenterY;
            public float LastRadiusSim;
            public bool SeenThisFrame;
        }

        sealed class SlamBurstSlot
        {
            public MapNavGrid Nav;
            public Num.Vector2 CenterSim;
            public Vector3 CenterWorld;
            public float RadiusSim;
            public float Elapsed;
            public bool IsFriendly;
            public float Seed;

            public GameObject CraterGo;
            public MeshRenderer CraterRenderer;
            public Mesh CraterMesh;
            public MaterialPropertyBlock CraterProps;

            public GameObject MainCrownGo;
            public MeshRenderer MainCrownRenderer;
            public Mesh MainCrownMesh;
            public MaterialPropertyBlock MainCrownProps;
            public Vector3[] MainCrownVerts;
            public Color[] MainCrownColors;

            public GameObject SplashSkirtGo;
            public MeshRenderer SplashSkirtRenderer;
            public Mesh SplashSkirtMesh;
            public MaterialPropertyBlock SplashSkirtProps;
            public Vector3[] SplashSkirtVerts;
            public Color[] SplashSkirtColors;

            public GameObject WhipGo;
            public MeshRenderer WhipRenderer;
            public Mesh WhipMesh;
            public MaterialPropertyBlock WhipProps;
            public Vector3[] WhipVerts;
            public Color[] WhipColors;

            public GameObject ShardGo;
            public MeshRenderer ShardRenderer;
            public Mesh ShardMesh;
            public MaterialPropertyBlock ShardProps;
            public Vector3[] ShardVerts;
            public Color[] ShardColors;
        }

        static readonly Dictionary<int, GiantSlot> slots = new Dictionary<int, GiantSlot>(4);
        static readonly List<int> staleIds = new List<int>(4);
        static readonly List<SlamBurstSlot> activeSlams = new List<SlamBurstSlot>(4);
        static readonly Stack<SlamBurstSlot> slamPool = new Stack<SlamBurstSlot>(4);
        static Simulation trackedWorld;
        static int trackedRound = -1;
        static bool reloadHooked;

        static void EnsureReloadHook()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
#endif
        }

        internal static void SpawnSlamImpact(Simulation world, Num.Vector2 centerSim, float radiusSim, bool isFriendly)
        {
            var groundMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var crownMat = DarkSakuraCorruptionView.GetCrownMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (groundMat == null || crownMat == null || aerialMat == null) return;
            EnsureReloadHook();

            var nav = world?.Nav;
            var burst = slamPool.Count > 0 ? slamPool.Pop() : CreateSlamBurst(groundMat, crownMat, aerialMat);
            burst.Nav = nav;
            burst.CenterSim = centerSim;
            burst.CenterWorld = new Vector3(
                centerSim.X * WorldScale.MetersPerUnit,
                DarkSakuraCorruptionView.SampleGroundY(nav, centerSim.X * WorldScale.MetersPerUnit, centerSim.Y * WorldScale.MetersPerUnit),
                centerSim.Y * WorldScale.MetersPerUnit);
            burst.RadiusSim = Mathf.Max(120f, radiusSim);
            burst.Elapsed = 0f;
            burst.IsFriendly = isFriendly;
            burst.Seed = (centerSim.X * 0.017f + centerSim.Y * 0.023f) % 23.7f;

            DarkSakuraCorruptionView.RebuildTerrainDiscMesh(
                burst.CraterMesh, nav, centerSim, burst.RadiusSim * 1.03f, SwampDiscSegs, SwampDiscRings, 0.072f);

            var cam = Camera.main;
            var camPos = cam != null ? cam.transform.position : burst.CenterWorld + new Vector3(0f, 16f, -11f);
            UpdateSlamBurst(burst, camPos);
            activeSlams.Add(burst);
        }

        internal static void Update(
            Simulation world, Unit ownUnit, UnitViews views, GameObject giantPrefab, bool inMatchWorld, float frameDt)
        {
            if (!inMatchWorld || world == null || views == null)
            {
                HideAll();
                ResetTracking();
                return;
            }

            var groundMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            if (groundMat == null)
            {
                HideAll();
                return;
            }
            EnsureReloadHook();

            int roundNum = world.Rounds.Enabled ? world.Rounds.RoundNumber : 0;
            if (!ReferenceEquals(trackedWorld, world) || trackedRound != roundNum)
            {
                trackedWorld = world;
                trackedRound = roundNum;
                HideAll();
            }

            float dt = Mathf.Clamp(frameDt, 0f, 0.1f);
            var cam = Camera.main;
            for (int i = activeSlams.Count - 1; i >= 0; i--)
            {
                var b = activeSlams[i];
                b.Elapsed += dt;
                if (b.Elapsed >= SlamTotalDuration)
                {
                    SetBurstActive(b, false);
                    slamPool.Push(b);
                    activeSlams.RemoveAt(i);
                    continue;
                }

                bool vis = b.IsFriendly || views.IsPointVisible(b.CenterSim);
                if (!vis)
                {
                    SetBurstActive(b, false);
                    continue;
                }

                var camPos = cam != null ? cam.transform.position : b.CenterWorld + new Vector3(0f, 16f, -11f);
                UpdateSlamBurst(b, camPos);
            }

            foreach (var kv in slots) kv.Value.SeenThisFrame = false;

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master || u.Loadout != Loadouts.DarkSakura) continue;
                var giant = DarkSakuraShadowGiant.Of(u);
                if (giant == null) continue;

                bool castingTelegraph = u.MasterState == MasterState.Active && u.Casting == giant && u.CastRemaining > 0f;
                bool active = giant.GiantActive;
                if (!active && !castingTelegraph)
                {
                    if (slots.TryGetValue(u.Id, out var existing)) HideSlot(existing);
                    continue;
                }

                var centerSim = active ? giant.GiantCenter : giant.AimCenter;
                HudChrome.ResolveTeamRelation(u, ownUnit, out bool isFriendly, out _);
                bool visible = isFriendly || views.IsPointVisible(centerSim);
                if (!visible)
                {
                    if (slots.TryGetValue(u.Id, out var hiddenSlot)) HideSlot(hiddenSlot);
                    continue;
                }

                var slot = EnsureSlot(u.Id, groundMat, giantPrefab);
                slot.SeenThisFrame = true;

                RebuildGroundIfNeeded(slot, world.Nav, centerSim, giant.AoeRadius);

                // Dense pitch-black Grail swamp telegraph with team-colored outer AoE ring & countdown ring (_Mode = 6).
                // On exact slam impact (SlamDone == true), immediately hand off to CraterGo (ZERO 2-disc overlap/blink!).
                float alphaScale = 0f;
                float ringProg = 0f;
                if (!active && castingTelegraph)
                {
                    float castTotal = Mathf.Max(0.05f, giant.CastTimeFor(u));
                    float castProg = Mathf.Clamp01(1f - u.CastRemaining / castTotal);
                    alphaScale = 0.60f + 0.32f * castProg;
                }
                else if (active && !giant.SlamDone)
                {
                    float windupT = giant.SlamDelay > 1e-4f ? Mathf.Clamp01(giant.GiantElapsed / giant.SlamDelay) : 1f;
                    alphaScale = 0.92f + 0.08f * windupT;
                    ringProg = Mathf.Max(0.005f, windupT);
                }

                var centerWorld = new Vector3(
                    centerSim.X * WorldScale.MetersPerUnit,
                    DarkSakuraCorruptionView.SampleGroundY(world.Nav, centerSim.X * WorldScale.MetersPerUnit, centerSim.Y * WorldScale.MetersPerUnit),
                    centerSim.Y * WorldScale.MetersPerUnit);

                if (alphaScale > 0.01f)
                {
                    var accent = AccentFor(isFriendly);
                    slot.GroundProps.Clear();
                    slot.GroundProps.SetColor(IdPrimaryColor, TelegraphMud);
                    slot.GroundProps.SetColor(IdAccentColor, accent);
                    slot.GroundProps.SetFloat(IdMode, 6f);
                    slot.GroundProps.SetFloat(IdProgress, ringProg);
                    slot.GroundProps.SetFloat(IdAlpha, alphaScale);
                    slot.GroundProps.SetFloat(IdSeed, u.Id * 2.13f + 0.7f);
                    slot.GroundRenderer.SetPropertyBlock(slot.GroundProps);
                    if (!slot.GroundGo.activeSelf) slot.GroundGo.SetActive(true);
                }
                else if (slot.GroundGo.activeSelf)
                {
                    slot.GroundGo.SetActive(false);
                }

                if (active && slot.ModelGo != null && slot.SlamClip != null)
                {
                    PositionAndSampleGiant(slot, centerWorld, giant.GiantFacing, giant.GiantElapsed, giant.TotalGiantDuration);
                }
                else if (slot.ModelGo != null && slot.ModelGo.activeSelf)
                {
                    slot.ModelGo.SetActive(false);
                }
            }

            // Stage 5 Angra Mainyu Special Event Shadow Giant slams (reuse the exact same FUC Giant rigs!)
            var angra = world.Rounds.AngraMainyu;
            if (angra.Active && angra.BossAlive)
            {
                for (int s = 0; s < AngraMainyuEventState.MaxGiantStrikes; s++)
                {
                    ref var st = ref angra.GiantStrikes[s];
                    if (!st.Active) continue;
                    if (!views.IsPointVisible(st.Center)) continue;

                    int slotKey = -1000 - s;
                    var slot = EnsureSlot(slotKey, groundMat, giantPrefab);
                    slot.SeenThisFrame = true;
                    RebuildGroundIfNeeded(slot, world.Nav, st.Center, st.Radius);

                    var centerWorld = new Vector3(
                        st.Center.X * WorldScale.MetersPerUnit,
                        DarkSakuraCorruptionView.SampleGroundY(world.Nav, st.Center.X * WorldScale.MetersPerUnit, st.Center.Y * WorldScale.MetersPerUnit),
                        st.Center.Y * WorldScale.MetersPerUnit);

                    if (!st.SlamDone)
                    {
                        float windupT = Mathf.Clamp01(st.Elapsed / AngraMainyuEventState.GiantTelegraphDuration);
                        slot.GroundProps.Clear();
                        slot.GroundProps.SetColor(IdPrimaryColor, TelegraphMud);
                        slot.GroundProps.SetColor(IdAccentColor, EnemyGiantAccent);
                        slot.GroundProps.SetFloat(IdMode, 6f);
                        slot.GroundProps.SetFloat(IdProgress, Mathf.Max(0.005f, windupT));
                        slot.GroundProps.SetFloat(IdAlpha, 0.92f + 0.08f * windupT);
                        slot.GroundProps.SetFloat(IdSeed, s * 3.7f + 5.1f);
                        slot.GroundRenderer.SetPropertyBlock(slot.GroundProps);
                        if (!slot.GroundGo.activeSelf) slot.GroundGo.SetActive(true);
                    }
                    else if (slot.GroundGo.activeSelf)
                    {
                        slot.GroundGo.SetActive(false);
                    }

                    if (slot.ModelGo != null && slot.SlamClip != null)
                        PositionAndSampleGiant(slot, centerWorld, st.Facing, st.Elapsed, AngraMainyuEventState.GiantTotalDuration);
                    else if (slot.ModelGo != null && slot.ModelGo.activeSelf)
                        slot.ModelGo.SetActive(false);
                }
            }

            staleIds.Clear();
            foreach (var kv in slots)
                if (!kv.Value.SeenThisFrame) staleIds.Add(kv.Key);
            for (int i = 0; i < staleIds.Count; i++)
                HideSlot(slots[staleIds[i]]);
        }

        internal static void RenderAuditSlam(
            MapNavGrid nav, Num.Vector2 centerSim, float radiusSim, GameObject giantPrefab,
            Num.Vector2 giantFacing, bool isFriendly, float giantElapsed, float totalGiantDuration,
            float slamElapsed, Vector3 camPos)
        {
            var groundMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var crownMat = DarkSakuraCorruptionView.GetCrownMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (groundMat == null || crownMat == null || aerialMat == null) return;
            EnsureReloadHook();

            var slot = EnsureSlot(-777, groundMat, giantPrefab);
            RebuildGroundIfNeeded(slot, nav, centerSim, radiusSim);
            var centerWorld = new Vector3(
                centerSim.X * WorldScale.MetersPerUnit,
                DarkSakuraCorruptionView.SampleGroundY(nav, centerSim.X * WorldScale.MetersPerUnit, centerSim.Y * WorldScale.MetersPerUnit),
                centerSim.Y * WorldScale.MetersPerUnit);

            bool showTelegraph = slamElapsed < 0f;
            if (showTelegraph)
            {
                float windupT = Mathf.Clamp01(giantElapsed / 1.25f);
                float alpha = Mathf.Lerp(0.92f, 1.0f, windupT);
                var accent = AccentFor(isFriendly);
                slot.GroundProps.Clear();
                slot.GroundProps.SetColor(IdPrimaryColor, TelegraphMud);
                slot.GroundProps.SetColor(IdAccentColor, accent);
                slot.GroundProps.SetFloat(IdMode, 6f);
                slot.GroundProps.SetFloat(IdProgress, Mathf.Max(0.005f, windupT));
                slot.GroundProps.SetFloat(IdAlpha, alpha);
                slot.GroundProps.SetFloat(IdSeed, 2.83f);
                slot.GroundRenderer.SetPropertyBlock(slot.GroundProps);
                slot.GroundGo.SetActive(true);
            }
            else
            {
                slot.GroundGo.SetActive(false);
            }

            if (giantElapsed >= 0f && giantElapsed <= totalGiantDuration && slot.ModelGo != null && slot.SlamClip != null)
            {
                PositionAndSampleGiant(slot, centerWorld, giantFacing, giantElapsed, totalGiantDuration);
            }
            else if (slot.ModelGo != null)
            {
                slot.ModelGo.SetActive(false);
            }

            if (slamElapsed >= 0f && slamElapsed < SlamTotalDuration)
            {
                var burst = slamPool.Count > 0 ? slamPool.Pop() : CreateSlamBurst(groundMat, crownMat, aerialMat);
                burst.Nav = nav;
                burst.CenterSim = centerSim;
                burst.CenterWorld = centerWorld;
                burst.RadiusSim = Mathf.Max(120f, radiusSim);
                burst.Elapsed = slamElapsed;
                burst.IsFriendly = isFriendly;
                burst.Seed = 3.17f;
                DarkSakuraCorruptionView.RebuildTerrainDiscMesh(
                    burst.CraterMesh, nav, centerSim, burst.RadiusSim * 1.03f, SwampDiscSegs, SwampDiscRings, 0.072f);
                UpdateSlamBurst(burst, camPos);
                activeSlams.Add(burst);
            }
        }

        static void PositionAndSampleGiant(
            GiantSlot slot, Vector3 centerWorld, Num.Vector2 giantFacing, float giantElapsed, float totalGiantDuration)
        {
            var facing = giantFacing.LengthSquared() > 1e-6f
                ? new Vector3(giantFacing.X, 0f, giantFacing.Y).normalized
                : Vector3.forward;
            var rot = Quaternion.LookRotation(facing, Vector3.up);
            var giantRootWorld = centerWorld - rot * slot.ImpactLocalOffsetXZ;
            giantRootWorld.y = centerWorld.y;

            slot.ModelGo.transform.SetPositionAndRotation(giantRootWorld, rot);
            if (!slot.ModelGo.activeSelf) slot.ModelGo.SetActive(true);

            float totalDur = Mathf.Max(0.1f, totalGiantDuration);
            float normT = Mathf.Clamp01(giantElapsed / totalDur);
            float sampleTime = normT * slot.SlamClip.length;
            SampleSlamPose(slot.ModelAnim, slot.SlamClip, sampleTime);
        }

        static void UpdateSlamBurst(SlamBurstSlot b, Vector3 camPos)
        {
            float p = Mathf.Clamp01(b.Elapsed / SlamTotalDuration);
            float radiusM = b.RadiusSim * WorldScale.MetersPerUnit;
            var accent = AccentFor(b.IsFriendly);

            // 1) Fractured Grail Mud Crater + Instant Shockwave Flash (_Mode = 3, FUC jimen + numa):
            // Instant full opacity from t=0 for a zero-dip seamless snap out of the telegraph swamp!
            float craterFadeOut = 1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((p - 0.62f) / 0.38f));
            float craterAlpha = craterFadeOut;
            if (craterAlpha > 0.01f)
            {
                b.CraterGo.SetActive(true);
                b.CraterProps.Clear();
                b.CraterProps.SetColor(IdPrimaryColor, CraterMud);
                b.CraterProps.SetColor(IdAccentColor, accent);
                b.CraterProps.SetFloat(IdMode, 3f);
                b.CraterProps.SetFloat(IdProgress, p);
                b.CraterProps.SetFloat(IdAlpha, craterAlpha);
                b.CraterProps.SetFloat(IdSeed, b.Seed);
                b.CraterRenderer.SetPropertyBlock(b.CraterProps);
            }
            else
            {
                b.CraterGo.SetActive(false);
            }

            // 2) Main Explosive Jagged 2-Pass 3D Shadow-Wave Crown (FUC 1008 syougekiA):
            // Instant punch — peaks at t = 0.09 s right on fist contact, sweeps out to 450 u and disperses cleanly by 0.50 s.
            if (b.Elapsed < MainCrownDuration)
            {
                float op = Mathf.Clamp01(b.Elapsed / MainCrownDuration);
                float easeOut = 1f - Mathf.Pow(1f - op, 2.8f);
                float baseR = Mathf.Lerp(radiusM * 0.34f, radiusM * 1.02f, easeOut);
                float flareM = Mathf.Lerp(0.36f, 1.12f, easeOut);
                float heightEnv = op < 0.18f
                    ? Mathf.Lerp(0.62f, 1.0f, op / 0.18f)
                    : Mathf.Cos(((op - 0.18f) / 0.82f) * Mathf.PI * 0.5f);
                float heightM = 2.55f * Mathf.Clamp01(heightEnv);
                float alpha = Mathf.Clamp01(op / 0.05f) * (1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((op - 0.44f) / 0.56f)));

                if (alpha > 0.01f && heightM > 0.05f)
                {
                    DarkSakuraCorruptionView.UpdateCrownMesh(
                        b.MainCrownMesh, b.MainCrownVerts, b.MainCrownColors, MainCrownSegs,
                        b.Nav, b.CenterWorld, baseR, flareM, heightM, b.Seed * 1.1f);
                    b.MainCrownGo.SetActive(true);
                    b.MainCrownProps.Clear();
                    b.MainCrownProps.SetColor(IdPrimaryColor, CrownObsidian);
                    b.MainCrownProps.SetColor(IdAccentColor, accent);
                    b.MainCrownProps.SetFloat(IdProgress, op);
                    b.MainCrownProps.SetFloat(IdAlpha, alpha * 0.98f);
                    b.MainCrownProps.SetFloat(IdSeed, b.Seed + 1.3f);
                    b.MainCrownRenderer.SetPropertyBlock(b.MainCrownProps);
                }
                else
                {
                    b.MainCrownGo.SetActive(false);
                }
            }
            else
            {
                b.MainCrownGo.SetActive(false);
            }

            // 3) Low Outer Ground-Hugging Shadow-Mud Splash Skirt (FUC 1014 numanami):
            // Kept genuinely low (0.88 m) and wide ahead of the main crown so the two tiers never tangle visually.
            if (b.Elapsed < SplashSkirtDuration)
            {
                float ip = Mathf.Clamp01(b.Elapsed / SplashSkirtDuration);
                float easeOut = 1f - Mathf.Pow(1f - ip, 2.4f);
                float baseR = Mathf.Lerp(radiusM * 0.56f, radiusM * 1.08f, easeOut);
                float flareM = Mathf.Lerp(0.48f, 1.22f, easeOut);
                float heightEnv = ip < 0.20f
                    ? Mathf.Lerp(0.55f, 1.0f, ip / 0.20f)
                    : Mathf.Cos(((ip - 0.20f) / 0.80f) * Mathf.PI * 0.5f);
                float heightM = 0.88f * Mathf.Clamp01(heightEnv);
                float alpha = Mathf.Clamp01(ip / 0.05f) * (1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((ip - 0.40f) / 0.60f)));

                if (alpha > 0.01f && heightM > 0.04f)
                {
                    DarkSakuraCorruptionView.UpdateCrownMesh(
                        b.SplashSkirtMesh, b.SplashSkirtVerts, b.SplashSkirtColors, SplashSkirtSegs,
                        b.Nav, b.CenterWorld, baseR, flareM, heightM, b.Seed * 2.3f + 5.7f);
                    b.SplashSkirtGo.SetActive(true);
                    b.SplashSkirtProps.Clear();
                    b.SplashSkirtProps.SetColor(IdPrimaryColor, CrownObsidian);
                    b.SplashSkirtProps.SetColor(IdAccentColor, accent);
                    b.SplashSkirtProps.SetFloat(IdProgress, ip);
                    b.SplashSkirtProps.SetFloat(IdAlpha, alpha * 0.90f);
                    b.SplashSkirtProps.SetFloat(IdSeed, b.Seed + 8.3f);
                    b.SplashSkirtRenderer.SetPropertyBlock(b.SplashSkirtProps);
                }
                else
                {
                    b.SplashSkirtGo.SetActive(false);
                }
            }
            else
            {
                b.SplashSkirtGo.SetActive(false);
            }

            // 4) 8 Fast Outward-Whipping Shadow Splash Jets (_Mode = 1, 0.00..0.44 s — zero center spider bush!).
            if (b.Elapsed < WhipJetDuration)
            {
                float pp = Mathf.Clamp01(b.Elapsed / WhipJetDuration);
                UpdateWhipJetsMesh(b, radiusM, pp, accent);
            }
            else
            {
                b.WhipGo.SetActive(false);
            }

            // 5) 12 High-Velocity Ink-Splatter Streaks (_Mode = 5, 0.00..0.48 s — fly far outward and vanish cleanly).
            if (b.Elapsed < ShardDuration)
            {
                float sp = Mathf.Clamp01(b.Elapsed / ShardDuration);
                UpdateShardMesh(b, radiusM, sp, camPos, accent);
            }
            else
            {
                b.ShardGo.SetActive(false);
            }
        }

        static void UpdateWhipJetsMesh(SlamBurstSlot b, float radiusM, float p, Color accent)
        {
            b.WhipGo.SetActive(true);
            b.WhipGo.transform.position = b.CenterWorld;

            float easeOut = 1f - Mathf.Pow(1f - p, 2.4f);
            float jetAlpha = Mathf.Clamp01(p / 0.08f) * (1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((p - 0.44f) / 0.56f)));
            int vertsPerRibbon = (WhipJetSegs + 1) * 2;

            for (int r = 0; r < WhipJetCount; r++)
            {
                float baseAng = (r / (float)WhipJetCount) * Mathf.PI * 2f + b.Seed * 0.5f;
                float hash = Mathf.Abs(Mathf.Sin(r * 12.9898f + b.Seed * 3.1f));

                float startR = Mathf.Lerp(radiusM * 0.24f, radiusM * 0.54f, easeOut);
                float jetLen = radiusM * Mathf.Lerp(0.45f, 0.72f, hash) * Mathf.Lerp(0.55f, 1.0f, easeOut);
                float peakHeight = Mathf.Lerp(2.1f, 3.3f, hash) * Mathf.Sin(Mathf.Lerp(0.32f, 0.92f, p) * Mathf.PI);
                float curveTwist = ((r & 1) == 0 ? 1f : -1f) * 0.42f;
                float halfWidth = Mathf.Lerp(0.22f, 0.34f, hash) * Mathf.Lerp(1.0f, 0.55f, p);

                for (int s = 0; s <= WhipJetSegs; s++)
                {
                    float v = s / (float)WhipJetSegs;
                    float ang = baseAng + v * curveTwist;
                    // Whip steeply OUTWARD at ~45 deg from the impact ring (never clustered straight up in the center!).
                    float rad = startR + jetLen * v;
                    float y = 0.08f + peakHeight * Mathf.Sin(v * Mathf.PI * 0.72f);
                    var pos = new Vector3(Mathf.Cos(ang) * rad, Mathf.Max(0.05f, y), Mathf.Sin(ang) * rad);

                    var tangent = new Vector3(Mathf.Cos(ang) * 0.78f, 0.62f * (1f - v * 0.85f), Mathf.Sin(ang) * 0.78f).normalized;
                    var side = Vector3.Cross(tangent, Vector3.up);
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                    side = side.normalized * (halfWidth * Mathf.Lerp(1.0f, 0.14f, v));

                    int vi = r * vertsPerRibbon + s * 2;
                    b.WhipVerts[vi] = pos - side;
                    b.WhipVerts[vi + 1] = pos + side;
                    var col = new Color(1f, 1f, 1f, jetAlpha);
                    b.WhipColors[vi] = col;
                    b.WhipColors[vi + 1] = col;
                }
            }

            b.WhipMesh.vertices = b.WhipVerts;
            b.WhipMesh.colors = b.WhipColors;
            b.WhipMesh.RecalculateBounds();

            b.WhipProps.Clear();
            b.WhipProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            b.WhipProps.SetColor(IdAccentColor, accent);
            b.WhipProps.SetFloat(IdMode, 1f);
            b.WhipProps.SetFloat(IdProgress, p);
            b.WhipProps.SetFloat(IdAlpha, 0.92f);
            b.WhipProps.SetFloat(IdSeed, b.Seed + 2.4f);
            b.WhipRenderer.SetPropertyBlock(b.WhipProps);
        }

        static void UpdateShardMesh(SlamBurstSlot b, float radiusM, float p, Vector3 camPos, Color accent)
        {
            b.ShardGo.SetActive(true);
            b.ShardGo.transform.position = b.CenterWorld;

            float easeOut = 1f - Mathf.Pow(1f - p, 2.2f);
            float alpha = Mathf.Clamp01(p / 0.08f) * (1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((p - 0.48f) / 0.52f)));

            for (int s = 0; s < ShardCount; s++)
            {
                float hash1 = Mathf.Abs(Mathf.Sin(s * 17.31f + b.Seed * 2.3f));
                float hash2 = Mathf.Abs(Mathf.Cos(s * 29.17f - b.Seed * 1.7f));
                float ang = (s / (float)ShardCount) * Mathf.PI * 2f + (hash1 - 0.5f) * 0.28f + b.Seed;

                float startR = radiusM * Mathf.Lerp(0.28f, 0.44f, hash1);
                float endR = radiusM * Mathf.Lerp(0.92f, 1.24f, hash2);
                float r = Mathf.Lerp(startR, endR, easeOut);
                float peakY = Mathf.Lerp(1.8f, 3.4f, hash2);
                float y = 0.22f + peakY * Mathf.Sin(Mathf.Lerp(0.20f, 0.90f, p) * Mathf.PI);

                var localPos = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                var vel = new Vector3(Mathf.Cos(ang) * (endR - startR), peakY * Mathf.Cos(Mathf.Lerp(0.20f, 0.90f, p) * Mathf.PI), Mathf.Sin(ang) * (endR - startR));
                var forward = vel.sqrMagnitude > 1e-4f ? vel.normalized : Vector3.up;
                var toCam = (camPos - (b.CenterWorld + localPos)).normalized;
                var right = Vector3.Cross(forward, toCam);
                if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
                right.Normalize();

                float scale = Mathf.Lerp(1.15f, 0.34f, p) * Mathf.Lerp(0.75f, 1.22f, hash2);
                float halfW = 0.085f * scale;
                float halfL = 1.02f * scale;

                var rx = right * halfW;
                var fy = forward * halfL;
                int vi = s * 4;
                b.ShardVerts[vi + 0] = localPos - rx - fy;
                b.ShardVerts[vi + 1] = localPos + rx - fy;
                b.ShardVerts[vi + 2] = localPos + rx + fy;
                b.ShardVerts[vi + 3] = localPos - rx + fy;
                var col = new Color(1f, 1f, 1f, alpha);
                b.ShardColors[vi + 0] = col;
                b.ShardColors[vi + 1] = col;
                b.ShardColors[vi + 2] = col;
                b.ShardColors[vi + 3] = col;
            }

            b.ShardMesh.vertices = b.ShardVerts;
            b.ShardMesh.colors = b.ShardColors;
            b.ShardMesh.RecalculateBounds();

            b.ShardProps.Clear();
            b.ShardProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            b.ShardProps.SetColor(IdAccentColor, accent);
            b.ShardProps.SetFloat(IdMode, 5f);
            b.ShardProps.SetFloat(IdProgress, p);
            b.ShardProps.SetFloat(IdAlpha, 0.92f);
            b.ShardProps.SetFloat(IdSeed, b.Seed + 5.1f);
            b.ShardRenderer.SetPropertyBlock(b.ShardProps);
        }

        static SlamBurstSlot CreateSlamBurst(Material groundMat, Material crownMat, Material aerialMat)
        {
            var craterGo = DarkSakuraCorruptionView.CreateVfxMeshObject("DarkSakuraGiantCrater", groundMat, out var craterMesh, out var craterMr);
            var mainCrownGo = DarkSakuraCorruptionView.CreateCrownObject("DarkSakuraGiantMainCrown", crownMat, MainCrownSegs, out var mainMesh, out var mainMr, out var mainVerts, out var mainCols);
            var skirtGo = DarkSakuraCorruptionView.CreateCrownObject("DarkSakuraGiantSplashSkirt", crownMat, SplashSkirtSegs, out var skirtMesh, out var skirtMr, out var skirtVerts, out var skirtCols);
            var whipGo = CreateWhipObject("DarkSakuraGiantWhips", aerialMat, out var whipMesh, out var whipMr, out var whipVerts, out var whipCols);
            var shardGo = CreateShardObject("DarkSakuraGiantShards", aerialMat, out var shardMesh, out var shardMr, out var shardVerts, out var shardCols);

            return new SlamBurstSlot
            {
                CraterGo = craterGo,
                CraterRenderer = craterMr,
                CraterMesh = craterMesh,
                CraterProps = new MaterialPropertyBlock(),
                MainCrownGo = mainCrownGo,
                MainCrownRenderer = mainMr,
                MainCrownMesh = mainMesh,
                MainCrownProps = new MaterialPropertyBlock(),
                MainCrownVerts = mainVerts,
                MainCrownColors = mainCols,
                SplashSkirtGo = skirtGo,
                SplashSkirtRenderer = skirtMr,
                SplashSkirtMesh = skirtMesh,
                SplashSkirtProps = new MaterialPropertyBlock(),
                SplashSkirtVerts = skirtVerts,
                SplashSkirtColors = skirtCols,
                WhipGo = whipGo,
                WhipRenderer = whipMr,
                WhipMesh = whipMesh,
                WhipProps = new MaterialPropertyBlock(),
                WhipVerts = whipVerts,
                WhipColors = whipCols,
                ShardGo = shardGo,
                ShardRenderer = shardMr,
                ShardMesh = shardMesh,
                ShardProps = new MaterialPropertyBlock(),
                ShardVerts = shardVerts,
                ShardColors = shardCols,
            };
        }

        static GameObject CreateWhipObject(
            string name, Material mat, out Mesh mesh, out MeshRenderer mr, out Vector3[] verts, out Color[] colors)
        {
            var go = DarkSakuraCorruptionView.CreateVfxMeshObject(name, mat, out mesh, out mr);
            mesh.MarkDynamic();

            int vertsPerRibbon = (WhipJetSegs + 1) * 2;
            int totalVerts = WhipJetCount * vertsPerRibbon;
            verts = new Vector3[totalVerts];
            colors = new Color[totalVerts];
            var uvs = new Vector2[totalVerts];
            var tris = new int[WhipJetCount * WhipJetSegs * 6];
            int ti = 0;
            for (int r = 0; r < WhipJetCount; r++)
            {
                for (int s = 0; s <= WhipJetSegs; s++)
                {
                    int vi = r * vertsPerRibbon + s * 2;
                    float v = s / (float)WhipJetSegs;
                    uvs[vi] = new Vector2(0f, v);
                    uvs[vi + 1] = new Vector2(1f, v);
                    if (s < WhipJetSegs)
                    {
                        tris[ti++] = vi;
                        tris[ti++] = vi + 1;
                        tris[ti++] = vi + 2;
                        tris[ti++] = vi + 1;
                        tris[ti++] = vi + 3;
                        tris[ti++] = vi + 2;
                    }
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            return go;
        }

        static GameObject CreateShardObject(
            string name, Material mat, out Mesh mesh, out MeshRenderer mr, out Vector3[] verts, out Color[] colors)
        {
            var go = DarkSakuraCorruptionView.CreateVfxMeshObject(name, mat, out mesh, out mr);
            mesh.MarkDynamic();

            int totalVerts = ShardCount * 4;
            verts = new Vector3[totalVerts];
            colors = new Color[totalVerts];
            var uvs = new Vector2[totalVerts];
            var tris = new int[ShardCount * 6];
            for (int s = 0; s < ShardCount; s++)
            {
                int vi = s * 4;
                int ti = s * 6;
                uvs[vi + 0] = new Vector2(0f, 0f);
                uvs[vi + 1] = new Vector2(1f, 0f);
                uvs[vi + 2] = new Vector2(1f, 1f);
                uvs[vi + 3] = new Vector2(0f, 1f);
                tris[ti + 0] = vi + 0;
                tris[ti + 1] = vi + 2;
                tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 0;
                tris[ti + 4] = vi + 3;
                tris[ti + 5] = vi + 2;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            return go;
        }

        static void SetBurstActive(SlamBurstSlot b, bool active)
        {
            if (b == null) return;
            if (b.CraterGo != null && b.CraterGo.activeSelf != active) b.CraterGo.SetActive(active);
            if (b.MainCrownGo != null && b.MainCrownGo.activeSelf != active) b.MainCrownGo.SetActive(active);
            if (b.SplashSkirtGo != null && b.SplashSkirtGo.activeSelf != active) b.SplashSkirtGo.SetActive(active);
            if (b.WhipGo != null && b.WhipGo.activeSelf != active) b.WhipGo.SetActive(active);
            if (b.ShardGo != null && b.ShardGo.activeSelf != active) b.ShardGo.SetActive(active);
        }

        static void DestroyBurst(SlamBurstSlot b)
        {
            if (b == null) return;
            ViewRuntimeUtils.DestroySafe(b.CraterMesh);
            ViewRuntimeUtils.DestroySafe(b.CraterGo);
            ViewRuntimeUtils.DestroySafe(b.MainCrownMesh);
            ViewRuntimeUtils.DestroySafe(b.MainCrownGo);
            ViewRuntimeUtils.DestroySafe(b.SplashSkirtMesh);
            ViewRuntimeUtils.DestroySafe(b.SplashSkirtGo);
            ViewRuntimeUtils.DestroySafe(b.WhipMesh);
            ViewRuntimeUtils.DestroySafe(b.WhipGo);
            ViewRuntimeUtils.DestroySafe(b.ShardMesh);
            ViewRuntimeUtils.DestroySafe(b.ShardGo);
        }

        internal static void HideAll()
        {
            for (int i = activeSlams.Count - 1; i >= 0; i--)
            {
                var b = activeSlams[i];
                SetBurstActive(b, false);
                slamPool.Push(b);
            }
            activeSlams.Clear();
            foreach (var kv in slots) HideSlot(kv.Value);
        }

        internal static void Dispose()
        {
            for (int i = 0; i < activeSlams.Count; i++) DestroyBurst(activeSlams[i]);
            activeSlams.Clear();
            while (slamPool.Count > 0) DestroyBurst(slamPool.Pop());

            foreach (var kv in slots)
            {
                var s = kv.Value;
                ViewRuntimeUtils.DestroySafe(s.GroundMesh);
                ViewRuntimeUtils.DestroySafe(s.GroundGo);
                ViewRuntimeUtils.DestroySafe(s.ModelGo);
            }
            slots.Clear();
            ResetTracking();
        }

        static void ResetTracking()
        {
            trackedWorld = null;
            trackedRound = -1;
        }

        static void HideSlot(GiantSlot slot)
        {
            if (slot == null) return;
            if (slot.GroundGo != null && slot.GroundGo.activeSelf) slot.GroundGo.SetActive(false);
            if (slot.ModelGo != null && slot.ModelGo.activeSelf) slot.ModelGo.SetActive(false);
        }

        static GiantSlot EnsureSlot(int masterUnitId, Material groundMat, GameObject giantPrefab)
        {
            if (slots.TryGetValue(masterUnitId, out var existing) && existing.GroundGo != null)
            {
                if (giantPrefab != null && existing.SourcePrefab != giantPrefab)
                    AttachGiantModel(existing, masterUnitId, giantPrefab);
                return existing;
            }

            var groundGo = DarkSakuraCorruptionView.CreateVfxMeshObject($"DarkSakuraGiantSwamp_{masterUnitId}", groundMat, out var groundMesh, out var groundMr);
            var slot = new GiantSlot
            {
                GroundGo = groundGo,
                GroundRenderer = groundMr,
                GroundMesh = groundMesh,
                GroundProps = new MaterialPropertyBlock(),
            };
            if (giantPrefab != null)
                AttachGiantModel(slot, masterUnitId, giantPrefab);
            slots[masterUnitId] = slot;
            return slot;
        }

        static void AttachGiantModel(GiantSlot slot, int masterUnitId, GameObject giantPrefab)
        {
            ViewRuntimeUtils.DestroySafe(slot.ModelGo);
            slot.ModelGo = null;
            slot.ModelAnim = null;
            slot.SlamClip = null;
            slot.SourcePrefab = giantPrefab;
            slot.ImpactLocalOffsetXZ = new Vector3(0f, 0f, 2.2f);
            if (giantPrefab == null) return;

            var go = Object.Instantiate(giantPrefab);
            go.name = $"DarkSakuraShadowGiant_{masterUnitId}";
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }

            var anim = go.GetComponent<Animation>();
            AnimationClip slamClip = null;
            if (anim != null)
            {
                anim.playAutomatically = false;
                if (anim["slam"] != null) slamClip = anim["slam"].clip;
                else if (anim.clip != null) slamClip = anim.clip;
            }

            if (anim != null && slamClip != null)
            {
                float sampleAt = Mathf.Clamp(ImpactSampleSeconds / SlamClipNameFallbackSeconds * slamClip.length, 0f, slamClip.length);
                SampleSlamPose(anim, slamClip, sampleAt);
                Transform fist = null;
                foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name == "R_fist") { fist = tr; break; }
                }
                if (fist != null)
                {
                    var p = go.transform.InverseTransformPoint(fist.position);
                    slot.ImpactLocalOffsetXZ = new Vector3(p.x, 0f, p.z);
                }
                SampleSlamPose(anim, slamClip, 0f);
            }

            go.SetActive(false);
            slot.ModelGo = go;
            slot.ModelAnim = anim;
            slot.SlamClip = slamClip;
        }

        static void SampleSlamPose(Animation anim, AnimationClip clip, float timeSec)
        {
            if (anim == null || clip == null) return;
            string clipName = anim["slam"] != null ? "slam" : clip.name;
            var st = anim[clipName];
            if (st == null) return;
            st.wrapMode = WrapMode.ClampForever;
            st.enabled = true;
            st.weight = 1f;
            st.speed = 0f;
            st.time = Mathf.Clamp(timeSec, 0f, Mathf.Max(0f, clip.length - 0.001f));
            anim.Play(clipName, PlayMode.StopAll);
            anim.Sample();
        }

        static void RebuildGroundIfNeeded(GiantSlot slot, MapNavGrid nav, Num.Vector2 centerSim, float radiusSim)
        {
            if (slot.HasCachedGeom
                && slot.LastNav == nav
                && Mathf.Abs(centerSim.X - slot.LastCenterX) <= GeomEps
                && Mathf.Abs(centerSim.Y - slot.LastCenterY) <= GeomEps
                && Mathf.Abs(radiusSim - slot.LastRadiusSim) <= GeomEps)
            {
                return;
            }

            DarkSakuraCorruptionView.RebuildTerrainDiscMesh(slot.GroundMesh, nav, centerSim, radiusSim, SwampDiscSegs, SwampDiscRings, 0.072f);
            slot.HasCachedGeom = true;
            slot.LastNav = nav;
            slot.LastCenterX = centerSim.X;
            slot.LastCenterY = centerSim.Y;
            slot.LastRadiusSim = radiusSim;
        }
    }
}
