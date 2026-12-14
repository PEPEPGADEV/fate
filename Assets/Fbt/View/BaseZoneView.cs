using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Renders both teams' base shop perimeters (<see cref="RoundState.BaseShopRadius"/>) as terrain-draped
    /// arcane ground boundaries (<c>Fbt/BaseZoneGround</c>) and raises tall hexagonal Bounded Field cage walls
    /// (<c>Fbt/BaseZoneBarrier</c>) during pre-round <see cref="RoundState.InBuyPhase"/> with hero-proximity
    /// impact ripples and a hex-shatter dissolve transition on fight start.
    /// </summary>
    internal static class BaseZoneView
    {
        const int AngularSegments = 128;
        const int GroundRadialRings = 6; // 7 concentric rings (~0.25 m radial spacing hugs stairs cleanly)
        const int WallHeightRings = 2;   // 3 vertical rings (ground skirt, mid, level crown)

        const float GroundInnerOffsetM = 1.35f;
        const float GroundOuterOffsetM = 0.18f;
        const float GroundHoverM = 0.065f;
        const float GroundSlopeFadeStart = 1.15f;
        const float GroundSlopeFadeEnd = 2.25f;

        const float WallHeightM = 3.70f;
        const float WallSinkBelowGroundM = 0.18f;
        const float BarrierEnterDuration = 0.24f;
        const float BarrierDissolveDuration = 0.55f;
        const float GroundUnlockPulseDuration = 0.65f;
        const float UrgencyWindowSeconds = 1.6f;
        const float GeomEps = 1e-2f;

        // Ground ring radii normalized so exact BaseShopRadius lands at u = 0.88 (matches BaseZoneGround.shader).
        static readonly float[] GroundRadialFrac = { 0.0f, 0.20f, 0.40f, 0.60f, 0.76f, 0.88f, 1.0f };

        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdShopActive = Shader.PropertyToID("_ShopActive");
        static readonly int IdLockWeight = Shader.PropertyToID("_LockWeight");
        static readonly int IdUnlockPulse = Shader.PropertyToID("_UnlockPulse");
        static readonly int IdHeroPosWS = Shader.PropertyToID("_HeroPosWS");

        static readonly int IdBarrierColor = Shader.PropertyToID("_BarrierColor");
        static readonly int IdTrimColor = Shader.PropertyToID("_TrimColor");
        static readonly int IdImpactColor = Shader.PropertyToID("_ImpactColor");
        static readonly int IdVisibility = Shader.PropertyToID("_Visibility");
        static readonly int IdDissolve = Shader.PropertyToID("_Dissolve");
        static readonly int IdUrgency = Shader.PropertyToID("_Urgency");
        static readonly int IdRadiusMeters = Shader.PropertyToID("_RadiusMeters");

        // Own Base Shop ground palette: luminous Royal Fate Gold + Emerald-Teal inside shop, calmer outside.
        static readonly Color OwnGroundPrimaryIn = new Color(1.00f, 0.75f, 0.18f, 1.00f);
        static readonly Color OwnGroundAccentIn = new Color(0.18f, 0.86f, 0.64f, 1.00f);
        static readonly Color OwnGroundPrimaryOut = new Color(0.92f, 0.74f, 0.34f, 0.88f);
        static readonly Color OwnGroundAccentOut = new Color(0.20f, 0.64f, 0.86f, 0.80f);
        static readonly Color OwnGroundPrimaryLocked = new Color(0.42f, 0.88f, 1.00f, 1.00f);
        static readonly Color OwnGroundAccentLocked = new Color(0.18f, 0.60f, 1.00f, 1.00f);
        static readonly Color EnemyGroundPrimary = new Color(0.96f, 0.28f, 0.32f, 0.88f);
        static readonly Color EnemyGroundAccent = new Color(0.84f, 0.16f, 0.22f, 0.72f);

        // Buy-Phase Cage barrier palette: Fate Magecraft Cyan-Blue + Gold Runic Trim (Own) / Crimson + Amber (Enemy).
        static readonly Color OwnBarrierColor = new Color(0.20f, 0.72f, 1.00f, 1.00f);
        static readonly Color OwnBarrierTrim = new Color(1.00f, 0.84f, 0.40f, 1.00f);
        static readonly Color OwnBarrierImpact = new Color(1.00f, 0.62f, 0.12f, 1.00f);
        static readonly Color EnemyBarrierColor = new Color(0.98f, 0.24f, 0.28f, 1.00f);
        static readonly Color EnemyBarrierTrim = new Color(1.00f, 0.64f, 0.38f, 1.00f);
        static readonly Color EnemyBarrierImpact = new Color(1.00f, 0.82f, 0.46f, 1.00f);

        sealed class BaseSlot
        {
            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;

            public GameObject WallGo;
            public MeshRenderer WallRenderer;
            public Mesh WallMesh;
            public MaterialPropertyBlock WallProps;

            public bool HasCachedGeom;
            public MapNavGrid LastNav;
            public float LastCenterX;
            public float LastCenterY;
            public float LastRadiusSim;

            public bool HasGroundProps;
            public Color LastGroundPrimary;
            public Color LastGroundAccent;
            public float LastShopActive;
            public float LastLockWeight;
            public float LastUnlockPulse;
            public Vector4 LastGroundHeroPosWs;

            public bool HasWallProps;
            public Color LastBarrierColor;
            public Color LastTrimColor;
            public Color LastImpactColor;
            public float LastWallVis;
            public float LastWallDissolve;
            public float LastWallUrgency;
            public float LastRadiusMeters;
            public Vector4 LastWallHeroPosWs;
        }

        static readonly BaseSlot[] slots = new BaseSlot[2];
        static Material groundMat;
        static Material barrierMat;
        static int[] groundIndices;
        static int[] wallIndices;
        static Vector2[] groundUv0;
        static Vector2[] wallUv0;
        static bool reloadHooked;

        static Simulation trackedWorld;
        static int trackedRound = -1;
        static byte trackedFreshSeq;
        static bool trackedInBuyPhase;
        static float barrierEnterT = 1f;
        static float barrierDissolveT = -1f;
        static float unlockPulseT = -1f;
        static float smoothShopActive;
        static float smoothLockWeight;

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool active, float dt)
        {
            bool wrongZone = MapWorld.Current != null
                && !string.IsNullOrEmpty(MapWorld.Current.ShownZone)
                && !string.Equals(MapWorld.Current.ShownZone, MapWorld.ArenaZone, StringComparison.Ordinal);

            if (!active || wrongZone || world == null || !world.Rounds.Enabled)
            {
                HideAll();
                ResetTracking();
                return;
            }

            if (!EnsureMaterials())
            {
                HideAll();
                return;
            }

            float stepDt = Mathf.Clamp(dt, 0f, 0.1f);
            bool inBuyPhase = world.Rounds.InBuyPhase;
            bool contextReset = world != trackedWorld
                || world.Rounds.RoundNumber != trackedRound
                || world.Rounds.FreshMatchSeq != trackedFreshSeq;

            if (contextReset)
            {
                trackedWorld = world;
                trackedRound = world.Rounds.RoundNumber;
                trackedFreshSeq = world.Rounds.FreshMatchSeq;
                trackedInBuyPhase = inBuyPhase;
                barrierEnterT = inBuyPhase ? 0f : 1f;
                barrierDissolveT = -1f;
                unlockPulseT = -1f;
                smoothLockWeight = inBuyPhase ? 1f : 0f;
            }
            else if (trackedInBuyPhase != inBuyPhase)
            {
                if (trackedInBuyPhase && !inBuyPhase && world.Rounds.Active && !world.Rounds.MatchEnded)
                {
                    barrierDissolveT = 0f;
                    unlockPulseT = 0f;
                }
                else if (!trackedInBuyPhase && inBuyPhase)
                {
                    barrierEnterT = 0f;
                    barrierDissolveT = -1f;
                    unlockPulseT = -1f;
                }
                trackedInBuyPhase = inBuyPhase;
            }

            if (stepDt > 0f)
            {
                if (inBuyPhase && barrierEnterT < 1f)
                    barrierEnterT = Mathf.Min(1f, barrierEnterT + stepDt / BarrierEnterDuration);

                if (barrierDissolveT >= 0f)
                {
                    barrierDissolveT += stepDt / BarrierDissolveDuration;
                    if (barrierDissolveT >= 1f) barrierDissolveT = -1f;
                }

                if (unlockPulseT >= 0f)
                {
                    unlockPulseT += stepDt / GroundUnlockPulseDuration;
                    if (unlockPulseT >= 1f) unlockPulseT = -1f;
                }
            }

            int ownTeam = ownUnit != null && (ownUnit.Team == 0 || ownUnit.Team == 1) ? ownUnit.Team : -1;
            bool heroInsideOwnBase = false;
            Vector4 heroPosWs = Vector4.zero;
            if (ownUnit != null && ownUnit.IsAlive && ownTeam >= 0)
            {
                var ownSpawn = world.Rounds.SpawnOf(ownTeam);
                float shopR = RoundState.BaseShopRadius;
                float distSq = Num.Vector2.DistanceSquared(ownUnit.Position, ownSpawn);
                heroInsideOwnBase = distSq <= shopR * shopR;

                // Proximity ripple in BaseZoneGround/BaseZoneBarrier decays to <1e-6 past 7.8 m outside the perimeter.
                float proxR = shopR + 800f;
                if (distSq <= proxR * proxR)
                {
                    Vector3 livePos;
                    if (views != null && views.Own != null)
                    {
                        livePos = views.Own.position;
                    }
                    else
                    {
                        float hx = ownUnit.Position.X * WorldScale.MetersPerUnit;
                        float hz = ownUnit.Position.Y * WorldScale.MetersPerUnit;
                        livePos = new Vector3(hx, SampleGroundY(world.Nav, hx, hz), hz);
                    }
                    heroPosWs = new Vector4(livePos.x, livePos.y, livePos.z, 1f);
                }
            }

            float targetShop = heroInsideOwnBase ? 1f : 0f;
            float targetLock = inBuyPhase ? 1f : 0f;
            if (contextReset || stepDt <= 0f)
            {
                if (contextReset)
                {
                    smoothShopActive = targetShop;
                    smoothLockWeight = targetLock;
                }
            }
            else
            {
                float blend = 1f - Mathf.Exp(-10f * stepDt);
                smoothShopActive = Mathf.Abs(targetShop - smoothShopActive) <= 0.0005f ? targetShop : Mathf.Lerp(smoothShopActive, targetShop, blend);
                smoothLockWeight = Mathf.Abs(targetLock - smoothLockWeight) <= 0.0005f ? targetLock : Mathf.Lerp(smoothLockWeight, targetLock, blend);
            }

            bool showWall = inBuyPhase || barrierDissolveT >= 0f;
            float wallVis = inBuyPhase
                ? Mathf.SmoothStep(0f, 1f, barrierEnterT)
                : barrierDissolveT >= 0f ? 1f : 0f;
            float wallDissolve = inBuyPhase ? 0f : Mathf.Clamp01(barrierDissolveT);
            float wallUrgency = inBuyPhase && world.Rounds.BuyTimeRemaining > 0f && world.Rounds.BuyTimeRemaining <= UrgencyWindowSeconds
                ? 1f - Mathf.Clamp01(world.Rounds.BuyTimeRemaining / UrgencyWindowSeconds)
                : 0f;
            float pulseVal = unlockPulseT >= 0f ? Mathf.Clamp01(unlockPulseT) : 0f;
            float radiusSim = RoundState.BaseShopRadius;
            float radiusM = radiusSim * WorldScale.MetersPerUnit;

            for (int team = 0; team < 2; team++)
            {
                var spawn = world.Rounds.SpawnOf(team);
                if (!float.IsFinite(spawn.X) || !float.IsFinite(spawn.Y))
                {
                    HideSlot(team);
                    continue;
                }

                var slot = EnsureSlot(team);
                if (slot == null) continue;

                RebuildIfNeeded(slot, world.Nav, spawn, radiusSim);

                bool isFriendly = ownTeam < 0 ? (HudChrome.SpectatorTeam >= 0 ? team == HudChrome.SpectatorTeam : team == 0) : team == ownTeam;
                float slotShopActive = isFriendly ? smoothShopActive : 0f;
                Vector4 slotHeroWs = isFriendly ? heroPosWs : Vector4.zero;

                Color groundPrimary, groundAccent;
                if (isFriendly)
                {
                    var shopPri = Color.Lerp(OwnGroundPrimaryOut, OwnGroundPrimaryIn, slotShopActive);
                    var shopAcc = Color.Lerp(OwnGroundAccentOut, OwnGroundAccentIn, slotShopActive);
                    groundPrimary = Color.Lerp(shopPri, OwnGroundPrimaryLocked, smoothLockWeight);
                    groundAccent = Color.Lerp(shopAcc, OwnGroundAccentLocked, smoothLockWeight);
                }
                else
                {
                    groundPrimary = EnemyGroundPrimary;
                    groundAccent = EnemyGroundAccent;
                }

                if (!slot.HasGroundProps
                    || slot.LastGroundPrimary != groundPrimary
                    || slot.LastGroundAccent != groundAccent
                    || slot.LastShopActive != slotShopActive
                    || slot.LastLockWeight != smoothLockWeight
                    || slot.LastUnlockPulse != pulseVal
                    || slot.LastGroundHeroPosWs != slotHeroWs)
                {
                    slot.HasGroundProps = true;
                    slot.LastGroundPrimary = groundPrimary;
                    slot.LastGroundAccent = groundAccent;
                    slot.LastShopActive = slotShopActive;
                    slot.LastLockWeight = smoothLockWeight;
                    slot.LastUnlockPulse = pulseVal;
                    slot.LastGroundHeroPosWs = slotHeroWs;

                    slot.GroundProps.Clear();
                    slot.GroundProps.SetColor(IdPrimaryColor, groundPrimary);
                    slot.GroundProps.SetColor(IdAccentColor, groundAccent);
                    slot.GroundProps.SetFloat(IdShopActive, slotShopActive);
                    slot.GroundProps.SetFloat(IdLockWeight, smoothLockWeight);
                    slot.GroundProps.SetFloat(IdUnlockPulse, pulseVal);
                    slot.GroundProps.SetVector(IdHeroPosWS, slotHeroWs);
                    slot.GroundRenderer.SetPropertyBlock(slot.GroundProps);
                }
                if (!slot.GroundGo.activeSelf) slot.GroundGo.SetActive(true);

                if (showWall && wallVis > 0.002f)
                {
                    var barrierColor = isFriendly ? OwnBarrierColor : EnemyBarrierColor;
                    var trimColor = isFriendly ? OwnBarrierTrim : EnemyBarrierTrim;
                    var impactColor = isFriendly ? OwnBarrierImpact : EnemyBarrierImpact;
                    if (!slot.HasWallProps
                        || slot.LastBarrierColor != barrierColor
                        || slot.LastTrimColor != trimColor
                        || slot.LastImpactColor != impactColor
                        || slot.LastWallVis != wallVis
                        || slot.LastWallDissolve != wallDissolve
                        || slot.LastWallUrgency != wallUrgency
                        || slot.LastRadiusMeters != radiusM
                        || slot.LastWallHeroPosWs != slotHeroWs)
                    {
                        slot.HasWallProps = true;
                        slot.LastBarrierColor = barrierColor;
                        slot.LastTrimColor = trimColor;
                        slot.LastImpactColor = impactColor;
                        slot.LastWallVis = wallVis;
                        slot.LastWallDissolve = wallDissolve;
                        slot.LastWallUrgency = wallUrgency;
                        slot.LastRadiusMeters = radiusM;
                        slot.LastWallHeroPosWs = slotHeroWs;

                        slot.WallProps.Clear();
                        slot.WallProps.SetColor(IdBarrierColor, barrierColor);
                        slot.WallProps.SetColor(IdTrimColor, trimColor);
                        slot.WallProps.SetColor(IdImpactColor, impactColor);
                        slot.WallProps.SetFloat(IdVisibility, wallVis);
                        slot.WallProps.SetFloat(IdDissolve, wallDissolve);
                        slot.WallProps.SetFloat(IdUrgency, wallUrgency);
                        slot.WallProps.SetFloat(IdRadiusMeters, radiusM);
                        slot.WallProps.SetVector(IdHeroPosWS, slotHeroWs);
                        slot.WallRenderer.SetPropertyBlock(slot.WallProps);
                    }
                    if (!slot.WallGo.activeSelf) slot.WallGo.SetActive(true);
                }
                else if (slot.WallGo.activeSelf)
                {
                    slot.WallGo.SetActive(false);
                }
            }
        }

        internal static void HideAll()
        {
            for (int i = 0; i < slots.Length; i++) HideSlot(i);
        }

        static void HideSlot(int index)
        {
            var slot = slots[index];
            if (slot == null) return;
            if (slot.GroundGo != null && slot.GroundGo.activeSelf) slot.GroundGo.SetActive(false);
            if (slot.WallGo != null && slot.WallGo.activeSelf) slot.WallGo.SetActive(false);
        }

        static void ResetTracking()
        {
            trackedWorld = null;
            trackedRound = -1;
            trackedFreshSeq = 0;
            trackedInBuyPhase = false;
            barrierEnterT = 1f;
            barrierDissolveT = -1f;
            unlockPulseT = -1f;
            smoothShopActive = 0f;
            smoothLockWeight = 0f;
        }

        internal static void Dispose()
        {
            ResetTracking();
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (s == null) continue;
                DestroyRuntime(s.GroundMesh);
                DestroyRuntime(s.GroundGo);
                DestroyRuntime(s.WallMesh);
                DestroyRuntime(s.WallGo);
                slots[i] = null;
            }
            DestroyRuntime(groundMat);
            DestroyRuntime(barrierMat);
            groundMat = null;
            barrierMat = null;
        }

        static bool EnsureMaterials()
        {
            if (groundMat == null)
            {
                var shader = Resources.Load<Shader>("BaseZoneGround") ?? Shader.Find("Fbt/BaseZoneGround");
                if (shader == null) return false;
                groundMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (barrierMat == null)
            {
                var shader = Resources.Load<Shader>("BaseZoneBarrier") ?? Shader.Find("Fbt/BaseZoneBarrier");
                if (shader == null) return false;
                barrierMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
#endif
            return true;
        }

        static void EnsureSharedTopology()
        {
            int cols = AngularSegments + 1;
            if (groundIndices == null)
            {
                int rings = GroundRadialRings + 1;
                groundUv0 = new Vector2[cols * rings];
                for (int r = 0; r < rings; r++)
                {
                    float u = GroundRadialFrac[r];
                    for (int a = 0; a < cols; a++)
                        groundUv0[r * cols + a] = new Vector2(u, a / (float)AngularSegments);
                }

                groundIndices = new int[AngularSegments * GroundRadialRings * 6];
                int k = 0;
                for (int r = 0; r < GroundRadialRings; r++)
                {
                    int row0 = r * cols;
                    int row1 = (r + 1) * cols;
                    for (int a = 0; a < AngularSegments; a++)
                    {
                        int v00 = row0 + a;
                        int v01 = row0 + a + 1;
                        int v10 = row1 + a;
                        int v11 = row1 + a + 1;
                        groundIndices[k++] = v00;
                        groundIndices[k++] = v10;
                        groundIndices[k++] = v11;
                        groundIndices[k++] = v00;
                        groundIndices[k++] = v11;
                        groundIndices[k++] = v01;
                    }
                }
            }

            if (wallIndices == null)
            {
                int rows = WallHeightRings + 1;
                wallUv0 = new Vector2[cols * rows];
                for (int h = 0; h < rows; h++)
                {
                    float v = h / (float)WallHeightRings;
                    for (int a = 0; a < cols; a++)
                        wallUv0[h * cols + a] = new Vector2(a / (float)AngularSegments, v);
                }

                // Outward-facing CW winding in Unity left-handed coords:
                // Pass 0 (Cull Front) renders far interior wall first, Pass 1 (Cull Back) renders near exterior wall second.
                wallIndices = new int[AngularSegments * WallHeightRings * 6];
                int k = 0;
                for (int h = 0; h < WallHeightRings; h++)
                {
                    int row0 = h * cols;
                    int row1 = (h + 1) * cols;
                    for (int a = 0; a < AngularSegments; a++)
                    {
                        int v00 = row0 + a;
                        int v01 = row0 + a + 1;
                        int v10 = row1 + a;
                        int v11 = row1 + a + 1;
                        wallIndices[k++] = v00;
                        wallIndices[k++] = v10;
                        wallIndices[k++] = v11;
                        wallIndices[k++] = v00;
                        wallIndices[k++] = v11;
                        wallIndices[k++] = v01;
                    }
                }
            }
        }

        static BaseSlot EnsureSlot(int team)
        {
            var existing = slots[team];
            if (existing != null && existing.GroundGo != null && existing.WallGo != null)
                return existing;

            EnsureSharedTopology();

            var groundGo = new GameObject($"BaseZoneGround_{team}") { hideFlags = HideFlags.HideAndDontSave };
            var groundMf = groundGo.AddComponent<MeshFilter>();
            var groundMr = ConfigureRenderer(groundGo.AddComponent<MeshRenderer>(), groundMat);
            var groundMesh = new Mesh { name = $"BaseZoneGroundMesh_{team}", hideFlags = HideFlags.HideAndDontSave };
            groundMf.sharedMesh = groundMesh;

            var wallGo = new GameObject($"BaseZoneBarrier_{team}") { hideFlags = HideFlags.HideAndDontSave };
            var wallMf = wallGo.AddComponent<MeshFilter>();
            var wallMr = ConfigureRenderer(wallGo.AddComponent<MeshRenderer>(), barrierMat);
            var wallMesh = new Mesh { name = $"BaseZoneBarrierMesh_{team}", hideFlags = HideFlags.HideAndDontSave };
            wallMf.sharedMesh = wallMesh;

            var slot = new BaseSlot
            {
                GroundGo = groundGo,
                GroundRenderer = groundMr,
                GroundMesh = groundMesh,
                GroundProps = new MaterialPropertyBlock(),
                WallGo = wallGo,
                WallRenderer = wallMr,
                WallMesh = wallMesh,
                WallProps = new MaterialPropertyBlock(),
            };
            slots[team] = slot;
            return slot;
        }

        static MeshRenderer ConfigureRenderer(MeshRenderer mr, Material mat)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mr;
        }

        internal static bool TryGetSharedMaterials(out Material ground, out Material barrier)
        {
            if (!EnsureMaterials())
            {
                ground = null;
                barrier = null;
                return false;
            }
            EnsureSharedTopology();
            ground = groundMat;
            barrier = barrierMat;
            return true;
        }

        internal static MeshRenderer ConfigureSharedRenderer(MeshRenderer mr, Material mat) =>
            ConfigureRenderer(mr, mat);

        internal static void BuildBoundedFieldMeshes(
            MapNavGrid nav, Num.Vector2 centerSim, float radiusSim, float wallHeightM,
            Mesh groundMesh, Mesh wallMesh)
        {
            EnsureSharedTopology();
            BuildMeshesCore(nav, centerSim, radiusSim, wallHeightM, groundMesh, wallMesh);
        }

        static void RebuildIfNeeded(BaseSlot slot, MapNavGrid nav, Num.Vector2 centerSim, float radiusSim)
        {
            if (slot.HasCachedGeom
                && slot.LastNav == nav
                && Mathf.Abs(centerSim.X - slot.LastCenterX) <= GeomEps
                && Mathf.Abs(centerSim.Y - slot.LastCenterY) <= GeomEps
                && Mathf.Abs(radiusSim - slot.LastRadiusSim) <= GeomEps)
            {
                return;
            }

            BuildMeshesCore(nav, centerSim, radiusSim, WallHeightM, slot.GroundMesh, slot.WallMesh);

            slot.HasCachedGeom = true;
            slot.LastNav = nav;
            slot.LastCenterX = centerSim.X;
            slot.LastCenterY = centerSim.Y;
            slot.LastRadiusSim = radiusSim;
        }

        static void BuildMeshesCore(
            MapNavGrid nav, Num.Vector2 centerSim, float radiusSim, float wallHeightM,
            Mesh groundMesh, Mesh wallMesh)
        {

            float cx = centerSim.X * WorldScale.MetersPerUnit;
            float cz = centerSim.Y * WorldScale.MetersPerUnit;
            float centerY = SampleGroundY(nav, cx, cz);
            float radiusM = radiusSim * WorldScale.MetersPerUnit;
            float innerM = Mathf.Max(0.25f, radiusM - GroundInnerOffsetM);
            float outerM = radiusM + GroundOuterOffsetM;

            int cols = AngularSegments + 1;
            float stepRad = Mathf.PI * 2f / AngularSegments;

            // 1. Terrain-hugging ground boundary ribbon.
            int gRings = GroundRadialRings + 1;
            var gVerts = new Vector3[cols * gRings];
            var gUv1 = new Vector2[cols * gRings];
            var gHeights = new float[cols * gRings];
            float minY = centerY, maxY = centerY;

            for (int r = 0; r < gRings; r++)
            {
                float radM = Mathf.Lerp(innerM, outerM, GroundRadialFrac[r]);
                for (int a = 0; a < cols; a++)
                {
                    float ang = a == AngularSegments ? Mathf.PI * 2f : a * stepRad;
                    float wx = cx + Mathf.Cos(ang) * radM;
                    float wz = cz + Mathf.Sin(ang) * radM;
                    float wy = SampleGroundY(nav, wx, wz);
                    int idx = r * cols + a;
                    gHeights[idx] = wy;
                    gVerts[idx] = new Vector3(wx, wy + GroundHoverM, wz);
                    if (wy < minY) minY = wy;
                    if (wy > maxY) maxY = wy;
                }
            }

            // Compute terrain flatness mask so stairs/curbs stay 100% solid while sharp vertical retaining-wall cliffs fade cleanly.
            for (int r = 0; r < gRings; r++)
            {
                float radM = Mathf.Lerp(innerM, outerM, GroundRadialFrac[r]);
                float tanStep = Mathf.Max(0.05f, radM * stepRad);
                for (int a = 0; a < cols; a++)
                {
                    int idx = r * cols + a;
                    float h = gHeights[idx];
                    int aPrev = a == 0 ? AngularSegments - 1 : a - 1;
                    int aNext = a == AngularSegments ? 1 : a + 1;
                    float tanSlope = Mathf.Max(
                        Mathf.Abs(h - gHeights[r * cols + aPrev]),
                        Mathf.Abs(h - gHeights[r * cols + aNext])) / tanStep;

                    float radSlope = 0f;
                    if (r > 0)
                    {
                        float dr = Mathf.Max(0.05f, (GroundRadialFrac[r] - GroundRadialFrac[r - 1]) * (outerM - innerM));
                        radSlope = Mathf.Max(radSlope, Mathf.Abs(h - gHeights[(r - 1) * cols + a]) / dr);
                    }
                    if (r < gRings - 1)
                    {
                        float dr = Mathf.Max(0.05f, (GroundRadialFrac[r + 1] - GroundRadialFrac[r]) * (outerM - innerM));
                        radSlope = Mathf.Max(radSlope, Mathf.Abs(h - gHeights[(r + 1) * cols + a]) / dr);
                    }

                    float slope = Mathf.Max(tanSlope, radSlope);
                    float flatMask = 1f - SmoothRange(GroundSlopeFadeStart, GroundSlopeFadeEnd, slope);
                    float ang = a == AngularSegments ? Mathf.PI * 2f : a * stepRad;
                    bool walkable = false;
                    if (nav != null && nav.IsLoaded)
                    {
                        float sx = (cx + Mathf.Cos(ang) * radM) / WorldScale.MetersPerUnit;
                        float sy = (cz + Mathf.Sin(ang) * radM) / WorldScale.MetersPerUnit;
                        walkable = nav.IsWalkablePoint(sx, sy);
                        if (walkable) flatMask = Mathf.Max(flatMask, 0.96f);
                    }
                    // Lift vertices gently above discrete stair step noses on sloped walkable terrain.
                    if (slope > 0.10f && (walkable || flatMask > 0.1f))
                    {
                        float wx = gVerts[idx].x;
                        float wz = gVerts[idx].z;
                        const float probe = 0.24f;
                        float hi = Mathf.Max(h, Mathf.Max(
                            Mathf.Max(SampleGroundY(nav, wx + probe, wz), SampleGroundY(nav, wx - probe, wz)),
                            Mathf.Max(SampleGroundY(nav, wx, wz + probe), SampleGroundY(nav, wx, wz - probe))));
                        float lift = Mathf.Min(0.20f, Mathf.Max(hi - h, slope * 0.22f));
                        gVerts[idx].y = h + GroundHoverM + lift;
                    }
                    gUv1[idx] = new Vector2(ang, flatMask);
                }
            }

            groundMesh.Clear();
            groundMesh.SetVertices(gVerts);
            groundMesh.SetUVs(0, groundUv0);
            groundMesh.SetUVs(1, gUv1);
            groundMesh.SetIndices(groundIndices, MeshTopology.Triangles, 0, calculateBounds: false);
            float gExtent = outerM * 2f + 2f;
            groundMesh.bounds = new Bounds(
                new Vector3(cx, (minY + maxY) * 0.5f, cz),
                new Vector3(gExtent, Mathf.Max(4f, maxY - minY + 4f), gExtent));

            // 2. Vertical Bounded Field cylinder (bottom hugs ground/stairs, top forms a clean level crown).
            int wRows = WallHeightRings + 1;
            var wVerts = new Vector3[cols * wRows];
            var wNormals = new Vector3[cols * wRows];
            var wUv1 = new Vector2[cols * wRows];
            float rimMaxGroundY = centerY;
            var rimGroundY = new float[cols];
            for (int a = 0; a < cols; a++)
            {
                float ang = a == AngularSegments ? Mathf.PI * 2f : a * stepRad;
                float wx = cx + Mathf.Cos(ang) * radiusM;
                float wz = cz + Mathf.Sin(ang) * radiusM;
                float gy = SampleGroundY(nav, wx, wz);
                rimGroundY[a] = gy;
                if (gy > rimMaxGroundY) rimMaxGroundY = gy;
            }
            float crownY = rimMaxGroundY + wallHeightM;

            for (int a = 0; a < cols; a++)
            {
                float ang = a == AngularSegments ? Mathf.PI * 2f : a * stepRad;
                float cosA = Mathf.Cos(ang);
                float sinA = Mathf.Sin(ang);
                float wx = cx + cosA * radiusM;
                float wz = cz + sinA * radiusM;
                var nrm = new Vector3(cosA, 0f, sinA);

                float gy = rimGroundY[a];
                float bottomY = gy - WallSinkBelowGroundM;
                float topY = Mathf.Max(crownY, gy + wallHeightM);

                for (int h = 0; h < wRows; h++)
                {
                    float frac = h / (float)WallHeightRings;
                    float y = Mathf.Lerp(bottomY, topY, frac);
                    int idx = h * cols + a;
                    wVerts[idx] = new Vector3(wx, y, wz);
                    wNormals[idx] = nrm;
                    wUv1[idx] = new Vector2(ang, y - gy);
                }
            }

            wallMesh.Clear();
            wallMesh.SetVertices(wVerts);
            wallMesh.SetNormals(wNormals);
            wallMesh.SetUVs(0, wallUv0);
            wallMesh.SetUVs(1, wUv1);
            wallMesh.SetIndices(wallIndices, MeshTopology.Triangles, 0, calculateBounds: false);
            float wExtent = radiusM * 2f + 2f;
            float wMinY = minY - WallSinkBelowGroundM;
            float wMaxY = crownY + 0.5f;
            wallMesh.bounds = new Bounds(
                new Vector3(cx, (wMinY + wMaxY) * 0.5f, cz),
                new Vector3(wExtent, Mathf.Max(6f, wMaxY - wMinY + 2f), wExtent));
        }

        static float SampleGroundY(MapNavGrid nav, float worldX, float worldZ)
        {
            if (nav != null && nav.IsLoaded)
                return nav.GroundHeight(worldX / WorldScale.MetersPerUnit, worldZ / WorldScale.MetersPerUnit) * WorldScale.MetersPerUnit;
            return WorldScale.GroundY(worldX, worldZ);
        }

        static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static void DestroyRuntime(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
