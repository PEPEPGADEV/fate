using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Heaven's Feel visual presentation for Dark Sakura R (<see cref="DarkSakuraDevourCorpse"/>) and
    /// shared Dark Sakura stage evolution cues:
    /// <list type="bullet">
    /// <item>Shadow puddle + wisps highlighting devourable ally/enemy hero corpses when R is ready.</item>
    /// <item>6 writhing 3D crimson-obsidian shadow tendrils physically reeling the fallen corpse across the
    /// battlefield into Sakura's boiling abyssal vortex (driving <see cref="TryGetPulledCorpseTransform"/>).</item>
    /// <item>Abyssal gulp crown + arcing crimson soul ribbons feeding into Sakura's hero on completion,
    /// plus a rising crimson healing wisp aura during <see cref="DarkSakuraDevourHealModifier"/>.</item>
    /// <item>Stage-up pulses and Stage 3 Black Shadow -> Dark Sakura metamorphosis bursts.</item>
    /// </list>
    /// Standalone helper (never a <see cref="UnitViews"/> partial).
    /// </summary>
    internal static class DarkSakuraDevourView
    {
        const float GeomEps = 1.5f;
        const float SakuraVortexRadiusSim = 160f;
        const float BeaconRadiusSim = 114f;
        const float GulpBurstRadiusSim = 195f;
        const float AwakenBurstRadiusSim = 255f;

        const float GulpTotalDuration = 0.98f;
        const float GulpCrownDuration = 0.56f;
        const float StreamDuration = 0.85f;
        const float StagePulseDuration = 1.05f;
        const float AwakenDuration = 1.35f;

        const int TendrilCount = 6;
        const int CorpseBindRings = 2;
        const int TotalTendrilRibbons = TendrilCount + CorpseBindRings;
        const int TendrilSegs = 14;
        const int TrailWispCount = 8;
        const int StreamRibbonCount = 5;
        const int StreamRibbonSegs = 10;
        const int BeaconWispCount = 4;
        const int HealWispCount = 6;
        const int GulpCrownSegs = 56;

        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdMode = Shader.PropertyToID("_Mode");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdSeed = Shader.PropertyToID("_Seed");

        static readonly Color HealRoseCrimson = new Color(1.95f, 0.16f, 0.24f, 1f);
        static readonly Color AwakenCrimsonGold = new Color(2.10f, 0.10f, 0.18f, 1f);

        enum BurstKind : byte
        {
            DevourGulp,
            StagePulse,
            Stage3Awaken,
        }

        sealed class PullSlot
        {
            public int MasterUnitId;
            public int CorpseUnitId;
            public float SmoothElapsed;
            public float CastDuration;
            public float Seed;
            public bool IsFriendly;
            public bool SeenThisFrame;

            public Num.Vector2 OriginSim;
            public Num.Vector2 CorpseStartSim;
            public Vector3 OriginWorld;
            public Vector3 CorpseStartWorld;
            public Vector3 CurrentCorpseWorld;
            public float CurrentCorpseScale = 1f;
            public float CurrentSpinYaw;

            public GameObject OriginGroundGo;
            public MeshRenderer OriginGroundRenderer;
            public Mesh OriginGroundMesh;
            public MaterialPropertyBlock OriginGroundProps;
            public bool HasOriginGeom;
            public MapNavGrid LastOriginNav;
            public float LastOriginX, LastOriginY;

            public GameObject TendrilGo;
            public MeshRenderer TendrilRenderer;
            public Mesh TendrilMesh;
            public MaterialPropertyBlock TendrilProps;
            public Vector3[] TendrilVerts;
            public Color[] TendrilColors;

            public GameObject TrailGo;
            public MeshRenderer TrailRenderer;
            public Mesh TrailMesh;
            public MaterialPropertyBlock TrailProps;
            public Vector3[] TrailVerts;
            public Color[] TrailColors;
        }

        sealed class CompleteBurstSlot
        {
            public BurstKind Kind;
            public int OwnerMasterId = -1;
            public bool SuppressGround;
            public MapNavGrid Nav;
            public Num.Vector2 CenterSim;
            public Vector3 CenterWorld;
            public int TargetHeroUnitId = -1;
            public Vector3 LastHeroWorld;
            public float RadiusSim;
            public float Elapsed;
            public float Duration;
            public bool IsFriendly;
            public float Seed;

            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;

            public GameObject CrownGo;
            public MeshRenderer CrownRenderer;
            public Mesh CrownMesh;
            public MaterialPropertyBlock CrownProps;
            public Vector3[] CrownVerts;
            public Color[] CrownColors;

            public GameObject StreamGo;
            public MeshRenderer StreamRenderer;
            public Mesh StreamMesh;
            public MaterialPropertyBlock StreamProps;
            public Vector3[] StreamVerts;
            public Color[] StreamColors;
        }

        sealed class BeaconSlot
        {
            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;
            public bool HasCachedGeom;
            public MapNavGrid LastNav;
            public float LastX, LastY;

            public GameObject WispGo;
            public MeshRenderer WispRenderer;
            public Mesh WispMesh;
            public MaterialPropertyBlock WispProps;
            public Vector3[] WispVerts;
            public Color[] WispColors;

            public float Phase;
            public bool SeenThisFrame;
        }

        sealed class HealAuraSlot
        {
            public GameObject WispGo;
            public MeshRenderer WispRenderer;
            public Mesh WispMesh;
            public MaterialPropertyBlock WispProps;
            public Vector3[] WispVerts;
            public Color[] WispColors;
            public float Phase;
            public bool SeenThisFrame;
        }

        static readonly Dictionary<int, PullSlot> activePulls = new Dictionary<int, PullSlot>(4);
        static readonly List<int> stalePullIds = new List<int>(4);
        static readonly List<CompleteBurstSlot> activeBursts = new List<CompleteBurstSlot>(8);
        static readonly Stack<CompleteBurstSlot> burstPool = new Stack<CompleteBurstSlot>(8);
        static readonly Dictionary<int, BeaconSlot> corpseBeacons = new Dictionary<int, BeaconSlot>(10);
        static readonly List<int> staleBeaconIds = new List<int>(10);
        static readonly Dictionary<int, HealAuraSlot> healAuras = new Dictionary<int, HealAuraSlot>(6);
        static readonly List<int> staleHealIds = new List<int>(6);

        static Simulation trackedWorld;
        static int trackedRound = -1;
        static float globalClock;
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

        /// <summary>
        /// Queries whether a fallen hero corpse is currently being reeled in by Dark Sakura's R
        /// and outputs its live dragged world position, shrinking scale, and spin yaw.
        /// </summary>
        internal static bool TryGetPulledCorpseTransform(
            Simulation world, int corpseUnitId, out Vector3 worldPos, out float scaleMult, out float spinYawDeg)
        {
            worldPos = default;
            scaleMult = 1f;
            spinYawDeg = 0f;
            if (world == null || corpseUnitId < 0) return false;

            // Fast path from already-smoothed active pull slot
            foreach (var kv in activePulls)
            {
                var p = kv.Value;
                if (p.CorpseUnitId == corpseUnitId && p.SeenThisFrame)
                {
                    worldPos = p.CurrentCorpseWorld;
                    scaleMult = p.CurrentCorpseScale;
                    spinYawDeg = p.CurrentSpinYaw;
                    return true;
                }
            }

            // Fallback before first DevourView.Update tick on the very frame cast begins
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var m = units[i];
                if (m.Kind != UnitKind.Master || m.MasterState != MasterState.Active) continue;
                if (m.Casting is DarkSakuraDevourCorpse dev && dev.TargetCorpseUnitId == corpseUnitId)
                {
                    float progress = DarkSakuraDevourCorpse.PullProgressOf(m, dev);
                    EvaluatePullKinematics(world.Nav, dev.CorpseStartPos, dev.PullOriginPos, progress,
                        out worldPos, out scaleMult, out spinYawDeg);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// True while <see cref="DarkSakuraDevourView"/> owns the ground abyssal vortex/gulp puddle under
        /// <paramref name="masterUnitId"/> so <see cref="DarkSakuraCorruptionView"/> does not stack a second puddle on top.
        /// </summary>
        internal static bool HasActiveOriginPoolFor(int masterUnitId)
        {
            if (masterUnitId < 0) return false;
            if (activePulls.TryGetValue(masterUnitId, out var pull) && pull.SeenThisFrame && pull.CorpseUnitId >= 0)
                return true;
            for (int i = 0; i < activeBursts.Count; i++)
            {
                var b = activeBursts[i];
                if (b.Kind == BurstKind.DevourGulp && b.OwnerMasterId == masterUnitId && b.Elapsed < b.Duration)
                    return true;
            }
            return false;
        }

        static bool IsCorpseBeingPulled(int corpseUnitId)
        {
            if (corpseUnitId < 0) return false;
            foreach (var kv in activePulls)
                if (kv.Value.SeenThisFrame && kv.Value.CorpseUnitId == corpseUnitId)
                    return true;
            return false;
        }

        static bool HasNearbyActiveDevour(Num.Vector2 centerSim)
        {
            const float maxDistSq = 360f * 360f;
            foreach (var kv in activePulls)
            {
                var p = kv.Value;
                if (p.SeenThisFrame && p.CorpseUnitId >= 0
                    && Num.Vector2.DistanceSquared(p.OriginSim, centerSim) <= maxDistSq)
                    return true;
            }
            for (int i = 0; i < activeBursts.Count; i++)
            {
                var b = activeBursts[i];
                if (b.Kind == BurstKind.DevourGulp && b.Elapsed < b.Duration
                    && Num.Vector2.DistanceSquared(b.CenterSim, centerSim) <= maxDistSq)
                    return true;
            }
            return false;
        }

        internal static void SpawnDevourComplete(
            Simulation world, int ownerMasterId, Num.Vector2 sakuraPosSim, int targetHeroUnitId, bool isFriendly)
        {
            const float maxDistSq = 360f * 360f;
            for (int i = 0; i < activeBursts.Count; i++)
            {
                var b = activeBursts[i];
                if (b.Kind != BurstKind.DevourGulp && b.Elapsed < 0.08f
                    && Num.Vector2.DistanceSquared(b.CenterSim, sakuraPosSim) <= maxDistSq)
                {
                    b.SuppressGround = true;
                    if (b.GroundGo != null && b.GroundGo.activeSelf) b.GroundGo.SetActive(false);
                }
            }
            SpawnCompleteBurst(world, BurstKind.DevourGulp, ownerMasterId, sakuraPosSim, targetHeroUnitId,
                GulpBurstRadiusSim, GulpTotalDuration, isFriendly);
        }

        internal static void SpawnStagePulse(Simulation world, Num.Vector2 posSim, bool isFriendly)
        {
            SpawnCompleteBurst(world, BurstKind.StagePulse, -1, posSim, -1,
                GulpBurstRadiusSim * 1.05f, StagePulseDuration, isFriendly);
        }

        internal static void SpawnStage3Awaken(Simulation world, Num.Vector2 posSim, bool isFriendly)
        {
            SpawnCompleteBurst(world, BurstKind.Stage3Awaken, -1, posSim, -1,
                AwakenBurstRadiusSim, AwakenDuration, isFriendly);
        }

        static void SpawnCompleteBurst(
            Simulation world, BurstKind kind, int ownerMasterId, Num.Vector2 centerSim, int targetHeroUnitId,
            float radiusSim, float duration, bool isFriendly)
        {
            var burstMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var crownMat = DarkSakuraCorruptionView.GetCrownMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (burstMat == null || crownMat == null || aerialMat == null) return;
            EnsureReloadHook();

            var nav = world?.Nav;
            var slot = burstPool.Count > 0 ? burstPool.Pop() : CreateCompleteBurstSlot(burstMat, crownMat, aerialMat);
            slot.Kind = kind;
            slot.OwnerMasterId = ownerMasterId;
            slot.SuppressGround = kind != BurstKind.DevourGulp && HasNearbyActiveDevour(centerSim);
            slot.Nav = nav;
            slot.CenterSim = centerSim;
            float cx = centerSim.X * WorldScale.MetersPerUnit;
            float cz = centerSim.Y * WorldScale.MetersPerUnit;
            slot.CenterWorld = new Vector3(cx, DarkSakuraCorruptionView.SampleGroundY(nav, cx, cz), cz);
            slot.TargetHeroUnitId = targetHeroUnitId;
            slot.LastHeroWorld = slot.CenterWorld + Vector3.up * 1.2f;
            if (world != null && targetHeroUnitId >= 0 && world.GetUnit(targetHeroUnitId) is Unit h)
            {
                float hx = h.Position.X * WorldScale.MetersPerUnit;
                float hz = h.Position.Y * WorldScale.MetersPerUnit;
                slot.LastHeroWorld = new Vector3(hx, DarkSakuraCorruptionView.SampleGroundY(nav, hx, hz) + 1.15f, hz);
            }
            slot.RadiusSim = radiusSim;
            slot.Elapsed = 0f;
            slot.Duration = duration;
            slot.IsFriendly = isFriendly;
            slot.Seed = (centerSim.X * 0.029f + centerSim.Y * 0.041f + (int)kind * 3.1f) % 23.7f;

            DarkSakuraCorruptionView.RebuildTerrainDiscMesh(slot.GroundMesh, nav, centerSim, radiusSim, 52, 12, 0.074f);
            var cam = Camera.main;
            var camPos = cam != null ? cam.transform.position : slot.CenterWorld + new Vector3(0f, 15f, -10f);
            UpdateCompleteBurst(slot, world, null, camPos);
            activeBursts.Add(slot);
        }

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool inMatchWorld, float frameDt)
        {
            if (!inMatchWorld || world == null || views == null)
            {
                HideAll();
                ResetTracking();
                return;
            }

            var auraMat = DarkSakuraCorruptionView.GetAuraGroundMaterial();
            var burstMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (auraMat == null || burstMat == null || aerialMat == null)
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
            globalClock += dt;
            int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            var cam = Camera.main;
            var camPos = cam != null ? cam.transform.position : new Vector3(0f, 16f, -12f);
            var camRight = cam != null ? cam.transform.right : Vector3.right;
            var camUp = cam != null ? cam.transform.up : Vector3.up;

            // 1) Active Corpse Devour Pulls (Stages 0–2 manual R)
            foreach (var kv in activePulls) kv.Value.SeenThisFrame = false;

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var m = units[i];
                if (m.Kind != UnitKind.Master || m.Loadout != Loadouts.DarkSakura || m.MasterState != MasterState.Active)
                    continue;
                if (!(m.Casting is DarkSakuraDevourCorpse dev) || dev.TargetCorpseUnitId < 0)
                    continue;

                bool isFriendly = ownUnit != null ? ownUnit.IsAlly(m) : m.Team == ownTeam;
                bool visible = isFriendly || views.IsPointVisible(dev.PullOriginPos) || views.IsPointVisible(dev.CorpseStartPos);
                var slot = EnsurePullSlot(m.Id, burstMat, aerialMat);
                slot.SeenThisFrame = true;

                float castDur = Mathf.Max(0.15f, dev.CastTimeFor(m));
                float simElapsed = Mathf.Clamp(castDur - m.CastRemaining, 0f, castDur);
                if (slot.CorpseUnitId != dev.TargetCorpseUnitId || slot.SmoothElapsed > simElapsed + 0.25f)
                {
                    slot.CorpseUnitId = dev.TargetCorpseUnitId;
                    slot.SmoothElapsed = simElapsed;
                }
                else
                {
                    slot.SmoothElapsed += dt * Mathf.Max(0.05f, m.TimeScale);
                    if (Mathf.Abs(slot.SmoothElapsed - simElapsed) > 0.08f)
                        slot.SmoothElapsed = Mathf.Lerp(slot.SmoothElapsed, simElapsed, 0.35f);
                }

                slot.CastDuration = castDur;
                slot.IsFriendly = isFriendly;
                slot.OriginSim = dev.PullOriginPos;
                slot.CorpseStartSim = dev.CorpseStartPos;
                slot.Seed = m.Id * 3.19f + dev.TargetCorpseUnitId * 1.13f;

                float progress = Mathf.Clamp01(slot.SmoothElapsed / castDur);
                EvaluatePullKinematics(world.Nav, dev.CorpseStartPos, dev.PullOriginPos, progress,
                    out slot.CurrentCorpseWorld, out slot.CurrentCorpseScale, out slot.CurrentSpinYaw);

                if (!visible)
                {
                    HidePullSlot(slot);
                    continue;
                }

                UpdatePullSlotVisuals(slot, world.Nav, progress, camPos, camRight, camUp);
            }

            stalePullIds.Clear();
            foreach (var kv in activePulls)
                if (!kv.Value.SeenThisFrame) stalePullIds.Add(kv.Key);
            for (int i = 0; i < stalePullIds.Count; i++)
            {
                var st = activePulls[stalePullIds[i]];
                st.CorpseUnitId = -1;
                HidePullSlot(st);
            }

            // 2) Active Gulp / Stage-Up / Awakening Bursts
            for (int i = activeBursts.Count - 1; i >= 0; i--)
            {
                var b = activeBursts[i];
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration)
                {
                    SetCompleteBurstActive(b, false);
                    burstPool.Push(b);
                    activeBursts.RemoveAt(i);
                    continue;
                }

                bool vis = b.IsFriendly || views.IsPointVisible(b.CenterSim);
                if (!vis)
                {
                    SetCompleteBurstActive(b, false);
                    continue;
                }
                UpdateCompleteBurst(b, world, views, camPos);
            }

            // 3) Devourable Corpse Beacons (Stages 0–2 manual R only; at Stage 3+ R is Grail Corruption)
            foreach (var kv in corpseBeacons) kv.Value.SeenThisFrame = false;

            var ownMaster = ownUnit != null ? world.GetMaster(ownUnit) : null;
            var ownDevour = ownMaster != null && ownMaster.Loadout == Loadouts.DarkSakura
                && !world.Rounds.Duel.IsTriadArena
                && !world.Rounds.AngraMainyu.IsGrailCorruptionUnlocked
                ? DarkSakuraDevourCorpse.Of(ownMaster)
                : null;
            bool showBeacons = ownDevour != null && ownUnit != null && ownUnit.IsAlive
                && ownMaster.MasterState != MasterState.Downed
                && ownMaster.Casting != ownDevour
                && ownDevour.IsReadyFor(world, ownMaster);

            if (showBeacons)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (IsCorpseBeingPulled(u.Id) || !ownDevour.IsDevourableCorpse(world, ownMaster, u)) continue;
                    bool isFriendlyCorpse = ownUnit.IsAlly(u);
                    var drawnTr = views.Drawn(u.Id, out _);
                    if (drawnTr == null || !drawnTr.gameObject.activeInHierarchy
                        || (!isFriendlyCorpse && !views.IsPointVisible(u.Position)))
                        continue;

                    var beacon = EnsureBeaconSlot(u.Id, auraMat, aerialMat);
                    beacon.SeenThisFrame = true;
                    beacon.Phase += dt;

                    var simPos = u.Position;
                    var worldPos = drawnTr.position;
                    if (!beacon.HasCachedGeom || beacon.LastNav != world.Nav
                        || Mathf.Abs(simPos.X - beacon.LastX) > GeomEps
                        || Mathf.Abs(simPos.Y - beacon.LastY) > GeomEps)
                    {
                        DarkSakuraCorruptionView.RebuildTerrainDiscMesh(beacon.GroundMesh, world.Nav, simPos, BeaconRadiusSim, 44, 9, 0.062f);
                        beacon.HasCachedGeom = true;
                        beacon.LastNav = world.Nav;
                        beacon.LastX = simPos.X;
                        beacon.LastY = simPos.Y;
                    }

                    bool inRange = Num.Vector2.DistanceSquared(ownUnit.Position, simPos) <= ownDevour.CastRange * ownDevour.CastRange;
                    float pulse = 0.72f + 0.20f * Mathf.Sin(beacon.Phase * 3.1f + u.Id * 0.7f);
                    float alpha = (inRange ? 0.88f : 0.56f) * pulse;
                    var accent = inRange ? DarkSakuraCorruptionView.AllyCrimson : new Color(1.15f, 0.05f, 0.08f, 1f);
                    float seed = u.Id * 2.71f + 0.9f;

                    beacon.GroundGo.SetActive(true);
                    beacon.GroundProps.Clear();
                    beacon.GroundProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                    beacon.GroundProps.SetColor(IdAccentColor, accent);
                    beacon.GroundProps.SetFloat(IdMode, 0f);
                    beacon.GroundProps.SetFloat(IdProgress, 0f);
                    beacon.GroundProps.SetFloat(IdAlpha, alpha);
                    beacon.GroundProps.SetFloat(IdSeed, seed);
                    beacon.GroundRenderer.SetPropertyBlock(beacon.GroundProps);

                    beacon.WispGo.SetActive(true);
                    beacon.WispGo.transform.position = worldPos;
                    UpdateOrbitalWisps(beacon.WispMesh, beacon.WispVerts, beacon.WispColors,
                        beacon.WispProps, beacon.WispRenderer, BeaconWispCount,
                        beacon.Phase, camRight, camUp, accent, alpha * 0.9f, seed, radiusM: 0.92f, maxHeightM: 1.55f);
                }
            }

            staleBeaconIds.Clear();
            foreach (var kv in corpseBeacons)
                if (!kv.Value.SeenThisFrame) staleBeaconIds.Add(kv.Key);
            for (int i = 0; i < staleBeaconIds.Count; i++)
                HideBeaconSlot(corpseBeacons[staleBeaconIds[i]]);

            // 4) Active Gradual Heal Aura on Sakura's Hero (DarkSakuraDevourHealModifier)
            foreach (var kv in healAuras) kv.Value.SeenThisFrame = false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Kind != UnitKind.Hero) continue;
                var healMod = DarkSakuraDevourHealModifier.Of(u);
                if (healMod == null) continue;

                var drawnTr = views.Drawn(u.Id, out _);
                bool isFriendly = ownUnit != null ? ownUnit.IsAlly(u) : u.Team == ownTeam;
                bool visible = drawnTr != null && drawnTr.gameObject.activeInHierarchy
                    && (isFriendly || views.IsPointVisible(u.Position));
                if (!visible)
                {
                    if (healAuras.TryGetValue(u.Id, out var hidden)) hidden.WispGo.SetActive(false);
                    continue;
                }

                var hSlot = EnsureHealAuraSlot(u.Id, aerialMat);
                hSlot.SeenThisFrame = true;
                hSlot.Phase += dt * u.TimeScale;

                float remFrac = healMod.TotalDuration > 0.05f ? Mathf.Clamp01(healMod.Remaining / healMod.TotalDuration) : 1f;
                float alpha = 0.85f * Mathf.Clamp01(remFrac / 0.15f);
                hSlot.WispGo.SetActive(true);
                hSlot.WispGo.transform.position = drawnTr.position;
                UpdateOrbitalWisps(hSlot.WispMesh, hSlot.WispVerts, hSlot.WispColors,
                    hSlot.WispProps, hSlot.WispRenderer, HealWispCount,
                    hSlot.Phase * 1.45f, camRight, camUp, HealRoseCrimson, alpha, u.Id * 4.3f + 2.1f,
                    radiusM: 0.78f, maxHeightM: 2.05f);
            }

            staleHealIds.Clear();
            foreach (var kv in healAuras)
                if (!kv.Value.SeenThisFrame) staleHealIds.Add(kv.Key);
            for (int i = 0; i < staleHealIds.Count; i++)
                healAuras[staleHealIds[i]].WispGo.SetActive(false);
        }

        /// <summary>
        /// Deterministic visual audit helper for rendering Dark Sakura's Corpse Devour mid-pull in <c>VisualAuditArena</c>.
        /// </summary>
        internal static void RenderAuditDevourPull(
            MapNavGrid nav, Num.Vector2 sakuraSim, Num.Vector2 corpseSim,
            float pullProgress, bool isFriendly, Vector3 camPos, Vector3 camRight, Vector3 camUp,
            out Vector3 corpseWorldPos, out float corpseScale, out float corpseSpinYaw)
        {
            EvaluatePullKinematics(nav, corpseSim, sakuraSim, pullProgress, out corpseWorldPos, out corpseScale, out corpseSpinYaw);
            var burstMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (burstMat == null || aerialMat == null) return;
            EnsureReloadHook();

            var slot = EnsurePullSlot(-888, burstMat, aerialMat);
            slot.SeenThisFrame = true;
            slot.CorpseUnitId = -888;
            slot.OriginSim = sakuraSim;
            slot.CorpseStartSim = corpseSim;
            slot.IsFriendly = isFriendly;
            slot.Seed = 4.17f;
            slot.CurrentCorpseWorld = corpseWorldPos;
            slot.CurrentCorpseScale = corpseScale;
            slot.CurrentSpinYaw = corpseSpinYaw;
            globalClock = pullProgress * 1.15f;
            UpdatePullSlotVisuals(slot, nav, pullProgress, camPos, camRight, camUp);
        }

        static void EvaluatePullKinematics(
            MapNavGrid nav, Num.Vector2 corpseStartSim, Num.Vector2 pullOriginSim, float progress,
            out Vector3 worldPos, out float scaleMult, out float spinYawDeg)
        {
            float p = Mathf.Clamp01(progress);
            float sx = corpseStartSim.X * WorldScale.MetersPerUnit;
            float sz = corpseStartSim.Y * WorldScale.MetersPerUnit;
            float ox = pullOriginSim.X * WorldScale.MetersPerUnit;
            float oz = pullOriginSim.Y * WorldScale.MetersPerUnit;

            // Smooth telekinetic reel-in: 0..0.18 tendrils latch, 0.18..0.90 accelerating pull, 0.90..1.00 abyssal swallow
            float rawDrag = ViewRuntimeUtils.SmoothRange01(0.18f, 0.90f, p);
            float dragT = Mathf.Pow(rawDrag, 1.35f);

            float wx = Mathf.Lerp(sx, ox, dragT);
            float wz = Mathf.Lerp(sz, oz, dragT);
            float gy = DarkSakuraCorruptionView.SampleGroundY(nav, wx, wz);

            float arcLift = Mathf.Sin(dragT * Mathf.PI) * 0.85f;
            float sinkT = ViewRuntimeUtils.SmoothRange01(0.84f, 1.00f, p);
            float liftY = arcLift * (1f - sinkT) - sinkT * 0.52f;

            worldPos = new Vector3(wx, gy + liftY, wz);
            float shrinkT = ViewRuntimeUtils.SmoothRange01(0.78f, 1.00f, p);
            scaleMult = Mathf.Lerp(1f, 0.14f, shrinkT * shrinkT);
            spinYawDeg = dragT * 115f;
        }

        static void UpdatePullSlotVisuals(
            PullSlot slot, MapNavGrid nav, float progress, Vector3 camPos, Vector3 camRight, Vector3 camUp)
        {
            float p = Mathf.Clamp01(progress);
            var accent = slot.IsFriendly ? DarkSakuraCorruptionView.AllyCrimson : DarkSakuraCorruptionView.EnemyCrimson;

            float ox = slot.OriginSim.X * WorldScale.MetersPerUnit;
            float oz = slot.OriginSim.Y * WorldScale.MetersPerUnit;
            slot.OriginWorld = new Vector3(ox, DarkSakuraCorruptionView.SampleGroundY(nav, ox, oz), oz);

            float cx = slot.CorpseStartSim.X * WorldScale.MetersPerUnit;
            float cz = slot.CorpseStartSim.Y * WorldScale.MetersPerUnit;
            slot.CorpseStartWorld = new Vector3(cx, DarkSakuraCorruptionView.SampleGroundY(nav, cx, cz), cz);

            if (!slot.HasOriginGeom || slot.LastOriginNav != nav
                || Mathf.Abs(slot.OriginSim.X - slot.LastOriginX) > GeomEps
                || Mathf.Abs(slot.OriginSim.Y - slot.LastOriginY) > GeomEps)
            {
                DarkSakuraCorruptionView.RebuildTerrainDiscMesh(slot.OriginGroundMesh, nav, slot.OriginSim, SakuraVortexRadiusSim, 52, 11, 0.072f);
                slot.HasOriginGeom = true;
                slot.LastOriginNav = nav;
                slot.LastOriginX = slot.OriginSim.X;
                slot.LastOriginY = slot.OriginSim.Y;
            }

            // 1) Single boiling abyssal swallowing vortex under Black Shadow / Dark Sakura (_Mode = 7 ritual pool;
            // no second black puddle under the dragged corpse)
            float originAlpha = Mathf.Clamp01(p / 0.14f) * (0.90f + 0.10f * Mathf.Sin(p * Mathf.PI));
            slot.OriginGroundGo.SetActive(originAlpha > 0.01f);
            if (slot.OriginGroundGo.activeSelf)
            {
                slot.OriginGroundProps.Clear();
                slot.OriginGroundProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                slot.OriginGroundProps.SetColor(IdAccentColor, accent);
                slot.OriginGroundProps.SetFloat(IdMode, 7f);
                slot.OriginGroundProps.SetFloat(IdProgress, p);
                slot.OriginGroundProps.SetFloat(IdAlpha, originAlpha);
                slot.OriginGroundProps.SetFloat(IdSeed, slot.Seed);
                slot.OriginGroundRenderer.SetPropertyBlock(slot.OriginGroundProps);
            }

            // 2) 6 Writhing 3D Heaven's Feel Shadow Tendrils + 2 coiling bindings connecting Sakura -> dragged corpse
            UpdatePullTendrils(slot, p, accent, camPos);

            // 3) Swirling dark-crimson soul wisps peeling off the dragged corpse toward Sakura
            UpdatePullTrailWisps(slot, p, accent, camRight, camUp);
        }

        static void UpdatePullTendrils(PullSlot slot, float p, Color accent, Vector3 camPos)
        {
            float reach = ViewRuntimeUtils.SmoothRange01(0.00f, 0.18f, p);
            float cinchFade = 1f - ViewRuntimeUtils.SmoothRange01(0.92f, 1.00f, p);
            float tendrilAlpha = Mathf.Clamp01(p / 0.08f) * cinchFade;
            if (tendrilAlpha <= 0.01f)
            {
                slot.TendrilGo.SetActive(false);
                return;
            }

            Vector3 startCenter = slot.OriginWorld + Vector3.up * 0.55f;
            Vector3 corpseAnchor = slot.CurrentCorpseWorld + Vector3.up * (0.48f * Mathf.Clamp(slot.CurrentCorpseScale, 0.25f, 1f));
            Vector3 toCorpse = corpseAnchor - startCenter;
            float dist = Mathf.Max(0.25f, toCorpse.magnitude);
            Vector3 dir = toCorpse / dist;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            else side.Normalize();

            int vertsPerTendril = (TendrilSegs + 1) * 2;
            float timePhase = globalClock * 6.5f + slot.Seed;

            for (int t = 0; t < TendrilCount; t++)
            {
                float tf = t / (float)TendrilCount;
                float ringAng = tf * Mathf.PI * 2f + slot.Seed * 0.7f;
                float lateralSign = (t % 2 == 0) ? 1f : -1f;
                float baseSpread = 0.42f + 0.18f * (t % 3);

                Vector3 p0 = startCenter
                    + side * (Mathf.Cos(ringAng) * baseSpread)
                    + Vector3.up * (Mathf.Sin(ringAng) * 0.26f - 0.12f);

                // Coiled anchor points distributed around the dragged corpse's body
                float coilAng = ringAng + p * 4.2f;
                float coilRad = (0.44f + 0.12f * (t % 2)) * Mathf.Lerp(1f, 0.35f, ViewRuntimeUtils.SmoothRange01(0.75f, 1f, p));
                Vector3 p1 = corpseAnchor
                    + side * (Mathf.Cos(coilAng) * coilRad)
                    + Vector3.up * (Mathf.Sin(coilAng) * coilRad * 0.65f);

                float archHeight = (0.38f + 0.34f * Mathf.Sin(tf * Mathf.PI * 3f + 0.8f)) * Mathf.Clamp(dist * 0.24f, 0.32f, 1.55f);
                float sideBow = lateralSign * (0.44f + 0.30f * (t % 3)) * Mathf.Clamp(dist * 0.22f, 0.30f, 1.45f);
                float baseWidth = Mathf.Lerp(0.24f, 0.34f, ViewRuntimeUtils.SmoothRange01(0.14f, 0.72f, p));

                Vector3 prevPos = p0;
                for (int s = 0; s <= TendrilSegs; s++)
                {
                    float v = s / (float)TendrilSegs;
                    float u = v * reach;
                    float arc = Mathf.Sin(u * Mathf.PI);

                    // Serpentine Heaven's Feel shadow writhe (stronger mid-span, tighter as pull accelerates)
                    float tension = Mathf.Lerp(1.0f, 0.48f, ViewRuntimeUtils.SmoothRange01(0.20f, 0.85f, p));
                    float wave = Mathf.Sin(u * 9.5f - timePhase + t * 1.45f) * 0.30f * arc * tension;
                    float vWave = Mathf.Cos(u * 7.5f - timePhase * 1.15f + t * 2.1f) * 0.18f * arc * tension;

                    Vector3 center = Vector3.Lerp(p0, p1, u)
                        + Vector3.up * (archHeight * arc + vWave)
                        + side * (sideBow * arc + wave);

                    Vector3 tangent = s == 0
                        ? (p1 - p0).normalized
                        : (center - prevPos).normalized;
                    if (tangent.sqrMagnitude < 1e-5f) tangent = dir;
                    prevPos = center;

                    Vector3 toCam = (camPos - center).normalized;
                    Vector3 perp = Vector3.Cross(tangent, toCam);
                    if (perp.sqrMagnitude < 1e-4f) perp = Vector3.up;
                    else perp.Normalize();

                    // Thick root at Sakura, sinuous whip body, barbed hooked tip gripping the corpse
                    float taper = Mathf.Lerp(1.25f, 0.42f, Mathf.Pow(v, 0.70f)) * (0.88f + 0.20f * Mathf.Sin(v * Mathf.PI));
                    float halfW = baseWidth * taper;

                    int vi = t * vertsPerTendril + s * 2;
                    slot.TendrilVerts[vi] = center - perp * halfW;
                    slot.TendrilVerts[vi + 1] = center + perp * halfW;
                    var col = new Color(1f, 1f, 1f, tendrilAlpha * (1f - 0.12f * v));
                    slot.TendrilColors[vi] = col;
                    slot.TendrilColors[vi + 1] = col;
                }
            }

            // 2) Wrapping shadow bindings tightly coiling around the dragged corpse itself!
            for (int r = 0; r < CorpseBindRings; r++)
            {
                int ribbonIdx = TendrilCount + r;
                float ringAlpha = tendrilAlpha * ViewRuntimeUtils.SmoothRange01(0.08f, 0.24f, p);
                float coilRad = (0.48f + 0.14f * r) * Mathf.Clamp(slot.CurrentCorpseScale, 0.22f, 1.0f);
                float ringTilt = (r == 0 ? 0.35f : -0.42f);
                float spinOffset = timePhase * (r == 0 ? 0.55f : -0.48f) + r * 2.1f;

                Vector3 prevPos = corpseAnchor;
                for (int s = 0; s <= TendrilSegs; s++)
                {
                    float v = s / (float)TendrilSegs;
                    float ang = v * Mathf.PI * 2.35f + spinOffset;
                    float localY = Mathf.Sin(ang) * coilRad * ringTilt + (r == 0 ? 0.12f : -0.10f);
                    Vector3 center = corpseAnchor
                        + new Vector3(Mathf.Cos(ang) * coilRad, localY, Mathf.Sin(ang) * coilRad);

                    Vector3 tangent = s == 0
                        ? new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang))
                        : (center - prevPos).normalized;
                    if (tangent.sqrMagnitude < 1e-5f) tangent = Vector3.right;
                    prevPos = center;

                    Vector3 toCam = (camPos - center).normalized;
                    Vector3 perp = Vector3.Cross(tangent, toCam);
                    if (perp.sqrMagnitude < 1e-4f) perp = Vector3.up;
                    else perp.Normalize();

                    float halfW = 0.16f * Mathf.Sin(v * Mathf.PI) * Mathf.Clamp(slot.CurrentCorpseScale, 0.30f, 1f);
                    int vi = ribbonIdx * vertsPerTendril + s * 2;
                    slot.TendrilVerts[vi] = center - perp * halfW;
                    slot.TendrilVerts[vi + 1] = center + perp * halfW;
                    var col = new Color(1f, 1f, 1f, ringAlpha);
                    slot.TendrilColors[vi] = col;
                    slot.TendrilColors[vi + 1] = col;
                }
            }

            slot.TendrilMesh.vertices = slot.TendrilVerts;
            slot.TendrilMesh.colors = slot.TendrilColors;
            slot.TendrilMesh.RecalculateBounds();

            slot.TendrilProps.Clear();
            slot.TendrilProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            slot.TendrilProps.SetColor(IdAccentColor, accent);
            // Mode 1: true Heaven's Feel curved obsidian shadow ribbons with razor-thin crimson backlit edges!
            slot.TendrilProps.SetFloat(IdMode, 1f);
            slot.TendrilProps.SetFloat(IdProgress, p);
            slot.TendrilProps.SetFloat(IdAlpha, tendrilAlpha * 0.99f);
            slot.TendrilProps.SetFloat(IdSeed, slot.Seed + 1.1f);
            slot.TendrilRenderer.SetPropertyBlock(slot.TendrilProps);
            slot.TendrilGo.SetActive(true);
        }

        static void UpdatePullTrailWisps(PullSlot slot, float p, Color accent, Vector3 camRight, Vector3 camUp)
        {
            float alpha = ViewRuntimeUtils.SmoothRange01(0.12f, 0.26f, p) * (1f - ViewRuntimeUtils.SmoothRange01(0.88f, 1.00f, p));
            if (alpha <= 0.01f)
            {
                slot.TrailGo.SetActive(false);
                return;
            }

            Vector3 from = slot.CurrentCorpseWorld + Vector3.up * 0.55f;
            Vector3 to = slot.OriginWorld + Vector3.up * 0.55f;
            Vector3 span = to - from;
            float spanLen = span.magnitude;
            if (spanLen < 0.25f)
            {
                slot.TrailGo.SetActive(false);
                return;
            }
            Vector3 flowDir = span / spanLen;
            Vector3 side = Vector3.Cross(Vector3.up, flowDir);
            if (side.sqrMagnitude < 1e-4f) side = camRight;
            else side.Normalize();
            Vector3 crossUp = Vector3.Cross(side, flowDir).normalized;
            float clock = globalClock * 2.2f + slot.Seed;

            for (int w = 0; w < TrailWispCount; w++)
            {
                float frac = (clock * (0.65f + 0.08f * w) + w * 0.37f) % 1f;
                float swirlAng = frac * 6.5f + w * 1.65f;
                float rad = Mathf.Lerp(0.42f, 0.14f, frac) * (0.7f + 0.3f * Mathf.Sin(w * 2.1f));
                Vector3 basePos = Vector3.Lerp(from, to, frac);
                Vector3 pos = basePos
                    + side * (Mathf.Cos(swirlAng) * rad)
                    + Vector3.up * (Mathf.Sin(frac * Mathf.PI) * 0.45f + Mathf.Sin(swirlAng) * 0.16f);

                float env = Mathf.Sin(frac * Mathf.PI);
                float streakLen = Mathf.Lerp(0.45f, 0.85f, env);
                float streakW = Mathf.Lerp(0.12f, 0.22f, env);
                // Orient UV.y along flowDir so ribbons stream horizontally from corpse -> Sakura instead of vertical spikes!
                Vector3 rx = crossUp * streakW;
                Vector3 ry = flowDir * (streakLen * 0.5f);

                int vi = w * 4;
                slot.TrailVerts[vi + 0] = pos - rx - ry;
                slot.TrailVerts[vi + 1] = pos + rx - ry;
                slot.TrailVerts[vi + 2] = pos + rx + ry;
                slot.TrailVerts[vi + 3] = pos - rx + ry;
                var col = new Color(1f, 1f, 1f, alpha * env * 0.92f);
                slot.TrailColors[vi + 0] = col;
                slot.TrailColors[vi + 1] = col;
                slot.TrailColors[vi + 2] = col;
                slot.TrailColors[vi + 3] = col;
            }

            slot.TrailMesh.vertices = slot.TrailVerts;
            slot.TrailMesh.colors = slot.TrailColors;
            slot.TrailMesh.RecalculateBounds();

            slot.TrailProps.Clear();
            slot.TrailProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            slot.TrailProps.SetColor(IdAccentColor, accent);
            slot.TrailProps.SetFloat(IdMode, 1f);
            slot.TrailProps.SetFloat(IdProgress, p);
            slot.TrailProps.SetFloat(IdAlpha, alpha * 0.95f);
            slot.TrailProps.SetFloat(IdSeed, slot.Seed + 6.3f);
            slot.TrailRenderer.SetPropertyBlock(slot.TrailProps);
            slot.TrailGo.SetActive(true);
        }

        static void UpdateCompleteBurst(CompleteBurstSlot b, Simulation world, UnitViews views, Vector3 camPos)
        {
            float p = Mathf.Clamp01(b.Elapsed / Mathf.Max(0.05f, b.Duration));
            bool isAwaken = b.Kind == BurstKind.Stage3Awaken;
            var accent = isAwaken
                ? AwakenCrimsonGold
                : (b.IsFriendly ? DarkSakuraCorruptionView.AllyCrimson : DarkSakuraCorruptionView.EnemyCrimson);

            // 1) Ground Abyssal Splash Disc (seamless handoff from OriginGroundGo on DevourGulp;
            // suppressed on StagePulse/Awaken if a DevourGulp pool is already active right beside it)
            float gIn = b.Kind == BurstKind.DevourGulp ? 1f : Mathf.Clamp01(p / 0.08f);
            float gOut = 1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((p - 0.52f) / 0.48f));
            float gAlpha = b.SuppressGround ? 0f : gIn * gOut * (isAwaken ? 0.98f : 0.94f);
            b.GroundGo.SetActive(gAlpha > 0.01f);
            if (b.GroundGo.activeSelf)
            {
                b.GroundProps.Clear();
                b.GroundProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                b.GroundProps.SetColor(IdAccentColor, accent);
                b.GroundProps.SetFloat(IdMode, isAwaken ? 3f : 0f);
                b.GroundProps.SetFloat(IdProgress, p);
                b.GroundProps.SetFloat(IdAlpha, gAlpha);
                b.GroundProps.SetFloat(IdSeed, b.Seed);
                b.GroundRenderer.SetPropertyBlock(b.GroundProps);
            }

            // 2) 2-Pass 3D Liquid-Shadow Gulp / Metamorphosis Crown
            float crownDur = isAwaken ? 0.78f : GulpCrownDuration;
            if (b.Elapsed < crownDur)
            {
                float cp = Mathf.Clamp01(b.Elapsed / crownDur);
                float easeOut = 1f - Mathf.Pow(1f - cp, 2.5f);
                float radiusM = b.RadiusSim * WorldScale.MetersPerUnit;
                float baseR = isAwaken
                    ? Mathf.Lerp(radiusM * 0.25f, radiusM * 0.96f, easeOut)
                    : Mathf.Lerp(radiusM * 0.62f, radiusM * 0.30f, easeOut); // Gulps INWARD on corpse swallow!
                float flareM = isAwaken ? Mathf.Lerp(0.45f, 1.30f, easeOut) : Mathf.Lerp(0.85f, 0.12f, easeOut);
                float heightEnv = cp < 0.22f
                    ? Mathf.Lerp(0.35f, 1f, cp / 0.22f)
                    : Mathf.Cos(((cp - 0.22f) / 0.78f) * Mathf.PI * 0.5f);
                float heightM = (isAwaken ? 2.75f : 2.05f) * Mathf.Clamp01(heightEnv);
                float cAlpha = Mathf.Clamp01(cp / 0.10f) * (1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((cp - 0.45f) / 0.55f)));

                if (cAlpha > 0.01f && heightM > 0.05f)
                {
                    DarkSakuraCorruptionView.UpdateCrownMesh(
                        b.CrownMesh, b.CrownVerts, b.CrownColors, GulpCrownSegs,
                        b.Nav, b.CenterWorld, baseR, flareM, heightM, b.Seed + 2.3f);
                    b.CrownGo.SetActive(true);
                    b.CrownProps.Clear();
                    b.CrownProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
                    b.CrownProps.SetColor(IdAccentColor, accent);
                    b.CrownProps.SetFloat(IdProgress, cp);
                    b.CrownProps.SetFloat(IdAlpha, cAlpha * 0.96f);
                    b.CrownProps.SetFloat(IdSeed, b.Seed + 4.1f);
                    b.CrownRenderer.SetPropertyBlock(b.CrownProps);
                }
                else
                {
                    b.CrownGo.SetActive(false);
                }
            }
            else
            {
                b.CrownGo.SetActive(false);
            }

            // 3) Arcing Crimson Soul-Heal Ribbons from Sakura -> Owner Hero (or upward bloom on Stage-Up/Awaken)
            float streamDur = isAwaken ? 1.05f : StreamDuration;
            if (b.Elapsed < streamDur)
            {
                float sp = Mathf.Clamp01(b.Elapsed / streamDur);
                Vector3 endPos = b.CenterWorld + Vector3.up * (isAwaken ? 3.8f : 2.8f);
                bool hasHeroTarget = false;
                if (b.Kind == BurstKind.DevourGulp && b.TargetHeroUnitId >= 0)
                {
                    Transform hTr = views != null ? views.Drawn(b.TargetHeroUnitId, out _) : null;
                    if (hTr != null)
                        b.LastHeroWorld = hTr.position + Vector3.up * 1.15f;
                    else if (world != null && world.GetUnit(b.TargetHeroUnitId) is Unit hu && hu.IsAlive)
                    {
                        float hx = hu.Position.X * WorldScale.MetersPerUnit;
                        float hz = hu.Position.Y * WorldScale.MetersPerUnit;
                        b.LastHeroWorld = new Vector3(hx, DarkSakuraCorruptionView.SampleGroundY(b.Nav, hx, hz) + 1.15f, hz);
                    }
                    endPos = b.LastHeroWorld;
                    hasHeroTarget = true;
                }

                UpdateSoulStreamRibbons(b, sp, b.CenterWorld + Vector3.up * 0.45f, endPos, hasHeroTarget,
                    b.Kind == BurstKind.DevourGulp ? HealRoseCrimson : accent, camPos);
            }
            else
            {
                b.StreamGo.SetActive(false);
            }
        }

        static void UpdateSoulStreamRibbons(
            CompleteBurstSlot b, float sp, Vector3 startPos, Vector3 endPos, bool toHero, Color accent, Vector3 camPos)
        {
            float alpha = Mathf.Clamp01(sp / 0.12f) * (1f - ViewRuntimeUtils.SmoothRange01(0.68f, 1.0f, sp));
            if (alpha <= 0.01f)
            {
                b.StreamGo.SetActive(false);
                return;
            }

            Vector3 span = endPos - startPos;
            Vector3 fwd = span.sqrMagnitude > 1e-4f ? span.normalized : Vector3.up;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            else side.Normalize();

            int vertsPerRibbon = (StreamRibbonSegs + 1) * 2;
            for (int r = 0; r < StreamRibbonCount; r++)
            {
                float rf = r / (float)StreamRibbonCount;
                float ang = rf * Mathf.PI * 2f + b.Seed;
                float headT = Mathf.Clamp01(sp * 1.45f - rf * 0.12f);
                float tailT = Mathf.Clamp01(headT - 0.52f);
                float rAlpha = alpha * Mathf.Clamp01((headT - tailT) / 0.15f);

                Vector3 prev = startPos;
                for (int s = 0; s <= StreamRibbonSegs; s++)
                {
                    float vf = s / (float)StreamRibbonSegs;
                    float u = Mathf.Lerp(tailT, headT, vf);
                    float arc = Mathf.Sin(u * Mathf.PI);

                    Vector3 center;
                    if (toHero)
                    {
                        float archH = (1.35f + 0.55f * (r % 3)) * arc;
                        float spread = Mathf.Cos(ang + u * 2.6f) * (0.95f * arc);
                        center = Vector3.Lerp(startPos, endPos, u) + Vector3.up * archH + side * spread;
                    }
                    else
                    {
                        float spiralR = Mathf.Lerp(0.45f, 1.85f, u) * (1f - 0.35f * u);
                        float spiralA = ang + u * 4.5f;
                        center = startPos + new Vector3(Mathf.Cos(spiralA) * spiralR, u * (endPos.y - startPos.y), Mathf.Sin(spiralA) * spiralR);
                    }

                    Vector3 tang = s == 0 ? fwd : (center - prev).normalized;
                    if (tang.sqrMagnitude < 1e-5f) tang = fwd;
                    prev = center;

                    Vector3 perp = Vector3.Cross(tang, (camPos - center).normalized);
                    if (perp.sqrMagnitude < 1e-4f) perp = Vector3.up;
                    else perp.Normalize();

                    float halfW = 0.19f * Mathf.Sin(vf * Mathf.PI);
                    int vi = r * vertsPerRibbon + s * 2;
                    b.StreamVerts[vi] = center - perp * halfW;
                    b.StreamVerts[vi + 1] = center + perp * halfW;
                    var col = new Color(1f, 1f, 1f, rAlpha * Mathf.Sin(vf * Mathf.PI));
                    b.StreamColors[vi] = col;
                    b.StreamColors[vi + 1] = col;
                }
            }

            b.StreamMesh.vertices = b.StreamVerts;
            b.StreamMesh.colors = b.StreamColors;
            b.StreamMesh.RecalculateBounds();

            b.StreamProps.Clear();
            b.StreamProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            b.StreamProps.SetColor(IdAccentColor, accent);
            b.StreamProps.SetFloat(IdMode, 2f);
            b.StreamProps.SetFloat(IdProgress, sp);
            b.StreamProps.SetFloat(IdAlpha, alpha * 0.95f);
            b.StreamProps.SetFloat(IdSeed, b.Seed + 8.7f);
            b.StreamRenderer.SetPropertyBlock(b.StreamProps);
            b.StreamGo.SetActive(true);
        }

        static void UpdateOrbitalWisps(
            Mesh mesh, Vector3[] verts, Color[] colors, MaterialPropertyBlock props, MeshRenderer mr,
            int count, float phase, Vector3 camRight, Vector3 camUp, Color accent,
            float alpha, float seed, float radiusM, float maxHeightM)
        {
            for (int w = 0; w < count; w++)
            {
                float frac = (phase * (0.42f + 0.06f * (w % 3)) + w / (float)count) % 1f;
                float ang = frac * 4.8f + w * (Mathf.PI * 2f / count) + seed;
                float rad = radiusM * (1f - 0.30f * frac);
                float y = 0.14f + frac * maxHeightM;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);

                float env = Mathf.Sin(frac * Mathf.PI);
                float size = Mathf.Lerp(0.24f, 0.44f, env);
                Vector3 rx = camRight * (size * 0.50f);
                Vector3 ry = camUp * (size * 0.95f);

                int vi = w * 4;
                verts[vi + 0] = pos - rx - ry;
                verts[vi + 1] = pos + rx - ry;
                verts[vi + 2] = pos + rx + ry;
                verts[vi + 3] = pos - rx + ry;
                var col = new Color(1f, 1f, 1f, alpha * env);
                colors[vi + 0] = col;
                colors[vi + 1] = col;
                colors[vi + 2] = col;
                colors[vi + 3] = col;
            }

            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.RecalculateBounds();

            props.Clear();
            props.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            props.SetColor(IdAccentColor, accent);
            props.SetFloat(IdMode, 2f);
            props.SetFloat(IdProgress, 0.35f);
            props.SetFloat(IdAlpha, alpha);
            props.SetFloat(IdSeed, seed);
            mr.SetPropertyBlock(props);
        }

        static PullSlot EnsurePullSlot(int masterId, Material burstMat, Material aerialMat)
        {
            if (activePulls.TryGetValue(masterId, out var slot) && slot.OriginGroundGo != null && slot.TendrilGo != null)
                return slot;

            var originGo = DarkSakuraCorruptionView.CreateVfxMeshObject($"SakuraDevourOrigin_{masterId}", burstMat, out var originMesh, out var originMr);

            int vertsPerTendril = (TendrilSegs + 1) * 2;
            var tVerts = new Vector3[TotalTendrilRibbons * vertsPerTendril];
            var tUvs = new Vector2[tVerts.Length];
            var tCols = new Color[tVerts.Length];
            var tTris = new int[TotalTendrilRibbons * TendrilSegs * 6];
            int ti = 0;
            for (int t = 0; t < TotalTendrilRibbons; t++)
            {
                for (int s = 0; s <= TendrilSegs; s++)
                {
                    int vi = t * vertsPerTendril + s * 2;
                    float v = s / (float)TendrilSegs;
                    tUvs[vi] = new Vector2(0f, v);
                    tUvs[vi + 1] = new Vector2(1f, v);
                    if (s < TendrilSegs)
                    {
                        tTris[ti++] = vi; tTris[ti++] = vi + 1; tTris[ti++] = vi + 2;
                        tTris[ti++] = vi + 1; tTris[ti++] = vi + 3; tTris[ti++] = vi + 2;
                    }
                }
            }
            var tendrilGo = DarkSakuraCorruptionView.CreateVfxMeshObject($"SakuraDevourTendrils_{masterId}", aerialMat, out var tendrilMesh, out var tendrilMr);
            tendrilMesh.MarkDynamic();
            tendrilMesh.vertices = tVerts;
            tendrilMesh.uv = tUvs;
            tendrilMesh.colors = tCols;
            tendrilMesh.triangles = tTris;

            CreateQuadMesh($"SakuraDevourTrail_{masterId}", aerialMat, TrailWispCount,
                out var trailGo, out var trailMesh, out var trailMr, out var trailVerts, out var trailCols);

            slot = new PullSlot
            {
                MasterUnitId = masterId,
                CorpseUnitId = -1,
                OriginGroundGo = originGo,
                OriginGroundRenderer = originMr,
                OriginGroundMesh = originMesh,
                OriginGroundProps = new MaterialPropertyBlock(),
                TendrilGo = tendrilGo,
                TendrilRenderer = tendrilMr,
                TendrilMesh = tendrilMesh,
                TendrilProps = new MaterialPropertyBlock(),
                TendrilVerts = tVerts,
                TendrilColors = tCols,
                TrailGo = trailGo,
                TrailRenderer = trailMr,
                TrailMesh = trailMesh,
                TrailProps = new MaterialPropertyBlock(),
                TrailVerts = trailVerts,
                TrailColors = trailCols,
            };
            activePulls[masterId] = slot;
            return slot;
        }

        static CompleteBurstSlot CreateCompleteBurstSlot(Material burstMat, Material crownMat, Material aerialMat)
        {
            var groundGo = DarkSakuraCorruptionView.CreateVfxMeshObject("SakuraDevourGulpGround", burstMat, out var groundMesh, out var gMr);
            var crownGo = DarkSakuraCorruptionView.CreateCrownObject("SakuraDevourGulpCrown", crownMat, GulpCrownSegs,
                out var crownMesh, out var cMr, out var crownVerts, out var crownCols);

            int vertsPerRibbon = (StreamRibbonSegs + 1) * 2;
            var sVerts = new Vector3[StreamRibbonCount * vertsPerRibbon];
            var sUvs = new Vector2[sVerts.Length];
            var sCols = new Color[sVerts.Length];
            var sTris = new int[StreamRibbonCount * StreamRibbonSegs * 6];
            int ti = 0;
            for (int r = 0; r < StreamRibbonCount; r++)
            {
                for (int s = 0; s <= StreamRibbonSegs; s++)
                {
                    int vi = r * vertsPerRibbon + s * 2;
                    float v = s / (float)StreamRibbonSegs;
                    sUvs[vi] = new Vector2(0f, v);
                    sUvs[vi + 1] = new Vector2(1f, v);
                    if (s < StreamRibbonSegs)
                    {
                        sTris[ti++] = vi; sTris[ti++] = vi + 1; sTris[ti++] = vi + 2;
                        sTris[ti++] = vi + 1; sTris[ti++] = vi + 3; sTris[ti++] = vi + 2;
                    }
                }
            }
            var streamGo = DarkSakuraCorruptionView.CreateVfxMeshObject("SakuraDevourSoulStream", aerialMat, out var streamMesh, out var sMr);
            streamMesh.MarkDynamic();
            streamMesh.vertices = sVerts;
            streamMesh.uv = sUvs;
            streamMesh.colors = sCols;
            streamMesh.triangles = sTris;

            return new CompleteBurstSlot
            {
                GroundGo = groundGo,
                GroundRenderer = gMr,
                GroundMesh = groundMesh,
                GroundProps = new MaterialPropertyBlock(),
                CrownGo = crownGo,
                CrownRenderer = cMr,
                CrownMesh = crownMesh,
                CrownProps = new MaterialPropertyBlock(),
                CrownVerts = crownVerts,
                CrownColors = crownCols,
                StreamGo = streamGo,
                StreamRenderer = sMr,
                StreamMesh = streamMesh,
                StreamProps = new MaterialPropertyBlock(),
                StreamVerts = sVerts,
                StreamColors = sCols,
            };
        }

        static BeaconSlot EnsureBeaconSlot(int unitId, Material auraMat, Material aerialMat)
        {
            if (corpseBeacons.TryGetValue(unitId, out var slot) && slot.GroundGo != null && slot.WispGo != null)
                return slot;

            var groundGo = DarkSakuraCorruptionView.CreateVfxMeshObject($"SakuraCorpseBeacon_{unitId}", auraMat, out var groundMesh, out var gMr);
            CreateQuadMesh($"SakuraCorpseBeaconWisps_{unitId}", aerialMat, BeaconWispCount,
                out var wispGo, out var wispMesh, out var wMr, out var wVerts, out var wCols);

            slot = new BeaconSlot
            {
                GroundGo = groundGo,
                GroundRenderer = gMr,
                GroundMesh = groundMesh,
                GroundProps = new MaterialPropertyBlock(),
                WispGo = wispGo,
                WispRenderer = wMr,
                WispMesh = wispMesh,
                WispProps = new MaterialPropertyBlock(),
                WispVerts = wVerts,
                WispColors = wCols,
            };
            corpseBeacons[unitId] = slot;
            return slot;
        }

        static HealAuraSlot EnsureHealAuraSlot(int unitId, Material aerialMat)
        {
            if (healAuras.TryGetValue(unitId, out var slot) && slot.WispGo != null)
                return slot;

            CreateQuadMesh($"SakuraDevourHealWisps_{unitId}", aerialMat, HealWispCount,
                out var wispGo, out var wispMesh, out var wMr, out var wVerts, out var wCols);

            slot = new HealAuraSlot
            {
                WispGo = wispGo,
                WispRenderer = wMr,
                WispMesh = wispMesh,
                WispProps = new MaterialPropertyBlock(),
                WispVerts = wVerts,
                WispColors = wCols,
            };
            healAuras[unitId] = slot;
            return slot;
        }

        static void CreateQuadMesh(
            string name, Material mat, int quadCount,
            out GameObject go, out Mesh mesh, out MeshRenderer mr, out Vector3[] verts, out Color[] cols)
        {
            verts = new Vector3[quadCount * 4];
            cols = new Color[quadCount * 4];
            var uvs = new Vector2[quadCount * 4];
            var tris = new int[quadCount * 6];
            for (int w = 0; w < quadCount; w++)
            {
                int vi = w * 4;
                int ti = w * 6;
                uvs[vi + 0] = new Vector2(0f, 0f);
                uvs[vi + 1] = new Vector2(1f, 0f);
                uvs[vi + 2] = new Vector2(1f, 1f);
                uvs[vi + 3] = new Vector2(0f, 1f);
                tris[ti + 0] = vi + 0; tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 0; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 2;
            }
            go = DarkSakuraCorruptionView.CreateVfxMeshObject(name, mat, out mesh, out mr);
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
        }

        static void HidePullSlot(PullSlot s)
        {
            if (s == null) return;
            if (s.OriginGroundGo != null && s.OriginGroundGo.activeSelf) s.OriginGroundGo.SetActive(false);
            if (s.TendrilGo != null && s.TendrilGo.activeSelf) s.TendrilGo.SetActive(false);
            if (s.TrailGo != null && s.TrailGo.activeSelf) s.TrailGo.SetActive(false);
        }

        static void SetCompleteBurstActive(CompleteBurstSlot b, bool active)
        {
            if (b == null) return;
            if (b.GroundGo != null && b.GroundGo.activeSelf != active) b.GroundGo.SetActive(active);
            if (b.CrownGo != null && b.CrownGo.activeSelf != active) b.CrownGo.SetActive(active);
            if (b.StreamGo != null && b.StreamGo.activeSelf != active) b.StreamGo.SetActive(active);
        }

        static void HideBeaconSlot(BeaconSlot s)
        {
            if (s == null) return;
            if (s.GroundGo != null && s.GroundGo.activeSelf) s.GroundGo.SetActive(false);
            if (s.WispGo != null && s.WispGo.activeSelf) s.WispGo.SetActive(false);
        }

        internal static void HideAll()
        {
            foreach (var kv in activePulls)
            {
                kv.Value.CorpseUnitId = -1;
                kv.Value.SeenThisFrame = false;
                HidePullSlot(kv.Value);
            }
            for (int i = activeBursts.Count - 1; i >= 0; i--)
            {
                SetCompleteBurstActive(activeBursts[i], false);
                burstPool.Push(activeBursts[i]);
            }
            activeBursts.Clear();
            foreach (var kv in corpseBeacons) HideBeaconSlot(kv.Value);
            foreach (var kv in healAuras)
                if (kv.Value.WispGo != null && kv.Value.WispGo.activeSelf) kv.Value.WispGo.SetActive(false);
        }

        static void ResetTracking()
        {
            trackedWorld = null;
            trackedRound = -1;
        }

        internal static void Dispose()
        {
            foreach (var kv in activePulls)
            {
                var s = kv.Value;
                ViewRuntimeUtils.DestroySafe(s.OriginGroundGo);
                ViewRuntimeUtils.DestroySafe(s.OriginGroundMesh);
                ViewRuntimeUtils.DestroySafe(s.TendrilGo);
                ViewRuntimeUtils.DestroySafe(s.TendrilMesh);
                ViewRuntimeUtils.DestroySafe(s.TrailGo);
                ViewRuntimeUtils.DestroySafe(s.TrailMesh);
            }
            activePulls.Clear();

            for (int i = 0; i < activeBursts.Count; i++) DestroyBurstSlot(activeBursts[i]);
            activeBursts.Clear();
            while (burstPool.Count > 0) DestroyBurstSlot(burstPool.Pop());

            foreach (var kv in corpseBeacons)
            {
                ViewRuntimeUtils.DestroySafe(kv.Value.GroundGo);
                ViewRuntimeUtils.DestroySafe(kv.Value.GroundMesh);
                ViewRuntimeUtils.DestroySafe(kv.Value.WispGo);
                ViewRuntimeUtils.DestroySafe(kv.Value.WispMesh);
            }
            corpseBeacons.Clear();

            foreach (var kv in healAuras)
            {
                ViewRuntimeUtils.DestroySafe(kv.Value.WispGo);
                ViewRuntimeUtils.DestroySafe(kv.Value.WispMesh);
            }
            healAuras.Clear();

            ResetTracking();
        }

        static void DestroyBurstSlot(CompleteBurstSlot b)
        {
            if (b == null) return;
            ViewRuntimeUtils.DestroySafe(b.GroundGo);
            ViewRuntimeUtils.DestroySafe(b.GroundMesh);
            ViewRuntimeUtils.DestroySafe(b.CrownGo);
            ViewRuntimeUtils.DestroySafe(b.CrownMesh);
            ViewRuntimeUtils.DestroySafe(b.StreamGo);
            ViewRuntimeUtils.DestroySafe(b.StreamMesh);
        }
    }
}
