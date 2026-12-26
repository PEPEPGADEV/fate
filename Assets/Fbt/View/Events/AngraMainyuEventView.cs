using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Oppressive Heaven's Feel presentation, Blood Eclipse lighting/sky/drone audio, 7.5 s dramatic
    /// intro cutscene (Dark Sakura breaking down as the Black Grail gradually manifests behind her),
    /// Sky Eclipse Rift, drifting crimson ash/fog, upgraded black-core Curse Orbs, Black Mud pools,
    /// Phase 2 Shockwave, and curated shadow-only SFX / stage-only Sakura voice cues.
    /// </summary>
    internal static class AngraMainyuEventView
    {
        const float GeomEps = 1.5f;
        const float GrailLakeRadiusSim = 430f;
        const float ShockwaveBlastDuration = 1.05f;
        const float ShockwaveCrownDuration = 0.68f;
        const int ShockwaveCrownSegs = 72;
        const int AshCount = 36;

        const string BgmPhase1Path = "Audio/Events/AngraMainyu/angra_stage08_p1";
        const string BgmPhase2Path = "Audio/Events/AngraMainyu/angra_boss_p2";
        const string AbyssDronePath = "Audio/Events/AngraMainyu/angra_abyss_drone";
        const float BgmVolume = 0.66f;
        const float DroneVolume = 0.42f;
        const float BgmFadeInSeconds = 1.10f;
        const float BgmFadeOutSeconds = 0.70f;

        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdMode = Shader.PropertyToID("_Mode");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdSeed = Shader.PropertyToID("_Seed");

        static readonly Color EclipseFogP1 = new Color(0.036f, 0.006f, 0.012f, 1f);
        static readonly Color EclipseFogP2 = new Color(0.064f, 0.008f, 0.014f, 1f);
        static readonly Color EclipseAmbP1 = new Color(0.20f, 0.09f, 0.12f, 1f);
        static readonly Color EclipseAmbP2 = new Color(0.28f, 0.08f, 0.11f, 1f);
        static readonly Color EclipseDirP1 = new Color(0.76f, 0.34f, 0.38f, 1f);
        static readonly Color EclipseDirP2 = new Color(0.88f, 0.22f, 0.28f, 1f);
        static readonly Color OrbHaloCrimson = new Color(2.35f, 0.07f, 0.09f, 1f);
        static readonly Color AshCrimson = new Color(1.85f, 0.09f, 0.12f, 1f);

        sealed class MudSlot
        {
            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;
            public bool HasCachedGeom;
            public MapNavGrid LastNav;
            public float LastX, LastY, LastRadius;
        }

        sealed class OrbSlot
        {
            public GameObject CoreBillboardGo;
            public MeshRenderer CoreRenderer;
            public Mesh CoreMesh;
            public MaterialPropertyBlock CoreProps;
            public Vector3[] CoreVerts;
            public Color[] CoreColors;

            public GameObject TailGo;
            public MeshRenderer TailRenderer;
            public Mesh TailMesh;
            public MaterialPropertyBlock TailProps;
            public Vector3[] TailVerts;
            public Color[] TailColors;
        }

        sealed class ShockwaveBurstSlot
        {
            public MapNavGrid Nav;
            public Num.Vector2 CenterSim;
            public Vector3 CenterWorld;
            public float RadiusSim;
            public float Elapsed;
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
        }

        // Abyssal Grail Lake + Sky Eclipse Rift + Ash + Shockwave Telegraph
        static GameObject lakeGo;
        static MeshRenderer lakeRenderer;
        static Mesh lakeMesh;
        static MaterialPropertyBlock lakeProps;
        static bool lakeHasGeom;
        static MapNavGrid lakeLastNav;
        static float lakeLastX, lakeLastY;

        static GameObject skyRiftGo;
        static MeshRenderer skyRiftRenderer;
        static Mesh skyRiftMesh;
        static MaterialPropertyBlock skyRiftProps;

        static GameObject ashGo;
        static MeshRenderer ashRenderer;
        static Mesh ashMesh;
        static MaterialPropertyBlock ashProps;
        static Vector3[] ashVerts;
        static Color[] ashColors;

        static GameObject shockTeleGo;
        static MeshRenderer shockTeleRenderer;
        static Mesh shockTeleMesh;
        static MaterialPropertyBlock shockTeleProps;
        static bool shockTeleHasGeom;
        static MapNavGrid shockTeleLastNav;
        static float shockTeleLastX, shockTeleLastY;

        static readonly MudSlot[] mudSlots = new MudSlot[AngraMainyuEventState.MaxMudPools];
        static readonly OrbSlot[] orbSlots = new OrbSlot[AngraMainyuEventState.MaxCurseOrbs];
        static readonly List<ShockwaveBurstSlot> activeBlasts = new List<ShockwaveBurstSlot>(2);
        static readonly Stack<ShockwaveBurstSlot> blastPool = new Stack<ShockwaveBurstSlot>(2);

        // Audio (BGM + low oppressive abyss drone + 2D cue one-shot)
        static GameObject audioHost;
        static AudioSource bgmSource;
        static AudioSource droneSource;
        static AudioSource cue2dSource;
        static AudioClip bgmClipP1;
        static AudioClip bgmClipP2;
        static AudioClip droneClip;
        static bool bgmClipsLoaded;
        static bool bgmEventActive;
        static bool bgmIsPhase2;
        static bool bgmPaused;
        static float bgmFade;
        static float droneFade;

        // Crimson Eclipse Atmosphere (also read by UnitViews -> MapSky.SetLocalMadnessAtmosphere!)
        static bool atmosphereApplied;
        static float eclipseBlend01;
        static float eclipsePhase201;
        static float eclipseIntroRamp01;
        static bool savedFogEnabled;
        static FogMode savedFogMode;
        static Color savedFogColor;
        static float savedFogDensity;
        static AmbientMode savedAmbMode;
        static Color savedAmbLight;
        static Light trackedDirLight;
        static Color savedDirLightColor;
        static float savedDirLightIntensity;

        static Simulation trackedWorld;
        static int trackedRound = -1;
        static uint lastSeenEventId;
        static float animClock;
        static bool reloadHooked;

        internal static bool IsEventMusicActive =>
            GameSettings.Current.MusicEnabled
            && (bgmEventActive || (bgmSource != null && (bgmSource.isPlaying || bgmPaused)));

        /// <summary>Live Blood Eclipse derealization strength fed into <see cref="MapSky.SetLocalMadnessAtmosphere"/>.</summary>
        internal static float EclipseDereal01 =>
            eclipseBlend01 <= 0.002f ? 0f : ViewRuntimeUtils.SmoothStep01(eclipseBlend01) * Mathf.Lerp(0.76f, 0.94f, eclipsePhase201) * eclipseIntroRamp01;

        /// <summary>Live Blood Eclipse sky darkness strength fed into <see cref="MapSky.SetLocalMadnessAtmosphere"/>.</summary>
        internal static float EclipseSky01 =>
            eclipseBlend01 <= 0.002f ? 0f : ViewRuntimeUtils.SmoothStep01(eclipseBlend01) * Mathf.Lerp(0.88f, 1.00f, eclipsePhase201) * eclipseIntroRamp01;

        /// <summary>
        /// Queues the 8.0 s cinematic camera choreography BEFORE <c>UnitViews.CommitSideCamera()</c>:
        /// Shots 1–5 run inside the isolated Heaven's Feel Theater (<see cref="AngraIntroTheaterView"/>),
        /// then Shot 6 cuts cleanly onto eclipsed Fuyuki from an obstacle-free high 46° angle.
        /// </summary>
        internal static void QueueIntroCameraIfActive(Simulation world, UnitViews views, bool inMatchWorld)
        {
            if (!inMatchWorld || world == null || views == null) return;
            if (!world.IsAngraIntroActive) return;
            AngraIntroTheaterView.QueueIntroCamera(world, views);
        }

        internal static void Update(
            Simulation world, Unit ownUnit, UnitViews views, GameObject darkSakuraPrefab, GameObject angraGrailPrefab,
            bool inMatchWorld, float frameDt, bool comboMusicPlaying)
        {
            float dt = Mathf.Clamp(frameDt, 0f, 0.1f);
            bool paused = VfxPlayer.Paused;

            if (!inMatchWorld || world == null || views == null)
            {
                HideAll();
                FadeOutAudio(dt, paused);
                StepEclipseAtmosphere(active: false, phase2: false, introRamp: 0f, inTheater: false, dt);
                ResetTracking();
                return;
            }

            int roundNum = world.Rounds.Enabled ? world.Rounds.RoundNumber : 0;
            bool worldChanged = !ReferenceEquals(trackedWorld, world);
            if (worldChanged || trackedRound != roundNum)
            {
                trackedWorld = world;
                trackedRound = roundNum;
                if (worldChanged)
                {
                    var evs = world.Events;
                    lastSeenEventId = (world.Tick > 5 && evs.Count > 0) ? evs[evs.Count - 1].Id : 0u;
                }
                AngraIntroTheaterView.ResetBeats();
                HideAllVisualsOnly();
            }

            ProcessAngraCueEvents(world, ownUnit, views);

            var ev = world.Rounds.AngraMainyu;
            bool bossActive = ev.Active && ev.BossAlive;
            bool inBuyPhase = world.Rounds.Enabled && world.Rounds.InBuyPhase;
            bool briefingPaused = world.IsEventBriefingPaused;
            bool introActive = world.IsAngraIntroActive;

            float introElapsed = introActive
                ? Mathf.Clamp(AngraMainyuEventState.IntroDuration - ev.IntroRemaining, 0f, AngraMainyuEventState.IntroDuration)
                : AngraMainyuEventState.IntroDuration;
            bool inTheater = bossActive && introActive && introElapsed < AngraIntroTheaterView.TheaterEndTime;

            // Keep Fuyuki Blood Eclipse already at full strength by Shot 6 (7.05 s) so the wipe reveals eclipsed Fuyuki immediately!
            float introRamp = !bossActive ? 0f
                : introActive ? Mathf.Clamp01(introElapsed / 4.2f)
                : 1f;

            // 1) Oppressive Crimson Eclipse atmosphere (dimmed cleanly during isolated Theater shots), abyssal drone, and BGM
            bool eclipseOn = bossActive && !inBuyPhase;
            StepEclipseAtmosphere(eclipseOn, ev.Phase2, introRamp, inTheater, dt);

            bool droneOn = bossActive && !inBuyPhase && !briefingPaused;
            bool playMusic = bossActive && !inBuyPhase && !briefingPaused && (!introActive || introElapsed >= 4.25f);
            StepEventAudio(playMusic, droneOn, ev.Phase2, dt, paused, comboMusicPlaying);

            if (!paused) animClock += dt;

            // 2) Active Shockwave Blasts (finish cleanly even after boss death)
            for (int i = activeBlasts.Count - 1; i >= 0; i--)
            {
                var b = activeBlasts[i];
                if (!paused) b.Elapsed += dt;
                if (b.Elapsed >= ShockwaveBlastDuration)
                {
                    SetBlastActive(b, false);
                    blastPool.Push(b);
                    activeBlasts.RemoveAt(i);
                    continue;
                }
                if (!introActive && !views.IsPointVisible(b.CenterSim))
                {
                    SetBlastActive(b, false);
                    continue;
                }
                UpdateShockwaveBurst(b);
            }

            if (!bossActive)
            {
                AngraIntroTheaterView.ResetBeats();
                AngraIntroTheaterView.Hide();
                HideActiveEventMeshes();
                return;
            }

            var auraMat = DarkSakuraCorruptionView.GetAuraGroundMaterial();
            var burstMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var crownMat = DarkSakuraCorruptionView.GetCrownMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (auraMat == null || burstMat == null || crownMat == null || aerialMat == null)
            {
                AngraIntroTheaterView.Hide();
                HideActiveEventMeshes();
                return;
            }
            EnsureReloadHook();

            var cam = Camera.main;
            var camPos = cam != null ? cam.transform.position : new Vector3(0f, 16f, -12f);
            var camRight = cam != null ? cam.transform.right : Vector3.right;
            var camUp = cam != null ? cam.transform.up : Vector3.up;

            // 3) 8.0 s Intro Cutscene Theater (Shots 1–5 at StageOrigin; hides automatically on Shot 6 Fuyuki handoff!)
            if (inTheater)
            {
                AngraIntroTheaterView.Update(world, darkSakuraPrefab, angraGrailPrefab, introElapsed, paused, Play2dCue);
                HideActiveEventMeshes();
                return;
            }
            AngraIntroTheaterView.Hide();

            // 4) Abyssal Grail Lake under ArenaCenter (live Fuyuki Shot 6 & combat)
            bool centerVis = introActive || views.IsPointVisible(ev.ArenaCenter);
            if (centerVis)
            {
                EnsureLakeObjects(auraMat);
                if (!lakeHasGeom || lakeLastNav != world.Nav
                    || Mathf.Abs(ev.ArenaCenter.X - lakeLastX) > GeomEps
                    || Mathf.Abs(ev.ArenaCenter.Y - lakeLastY) > GeomEps)
                {
                    DarkSakuraCorruptionView.RebuildTerrainDiscMesh(lakeMesh, world.Nav, ev.ArenaCenter, GrailLakeRadiusSim, 64, 14, 0.056f);
                    lakeHasGeom = true;
                    lakeLastNav = world.Nav;
                    lakeLastX = ev.ArenaCenter.X;
                    lakeLastY = ev.ArenaCenter.Y;
                }
                float lakeProg = introActive ? Mathf.Clamp01(introElapsed / 4.2f) : 1f;
                float lakeAlpha = introActive ? Mathf.Lerp(0.35f, 0.96f, lakeProg) : (ev.Phase2 ? 0.99f : 0.93f);
                lakeProps.Clear();
                lakeProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                lakeProps.SetColor(IdAccentColor, ev.Phase2 ? OrbHaloCrimson : DarkSakuraCorruptionView.EnemyCrimson);
                lakeProps.SetFloat(IdMode, introActive && lakeProg < 0.85f ? 7f : 0f);
                lakeProps.SetFloat(IdProgress, introActive ? lakeProg : (ev.Phase2 ? 0.85f : 0.35f));
                lakeProps.SetFloat(IdAlpha, lakeAlpha);
                lakeProps.SetFloat(IdSeed, 7.77f);
                lakeRenderer.SetPropertyBlock(lakeProps);
                if (!lakeGo.activeSelf) lakeGo.SetActive(true);

                // 5) Compact swirling Black Grail chalice crown vortex (never blocks top-down gameplay camera!)
                float riftAlpha = ev.Phase2 ? 0.94f : 0.80f;
                UpdateSkyRift(world.Nav, ev.ArenaCenter, riftAlpha, ev.Phase2, introWideSky: false, aerialMat);
            }
            else
            {
                if (lakeGo != null && lakeGo.activeSelf) lakeGo.SetActive(false);
                if (skyRiftGo != null && skyRiftGo.activeSelf) skyRiftGo.SetActive(false);
            }

            // 6) Drifting oppressive crimson ash & shadow embers around the battlefield
            float ashAlpha = introActive ? ViewRuntimeUtils.SmoothRange01(1.4f, 4.8f, introElapsed) * 0.90f : (ev.Phase2 ? 0.95f : 0.72f);
            if (!inBuyPhase && ashAlpha > 0.02f)
            {
                Vector3 ashCenter = ownUnit != null && !introActive
                    ? WorldScale.ToWorld(ownUnit.Position)
                    : WorldScale.ToWorld(ev.ArenaCenter);
                UpdateAshField(ashCenter, ashAlpha, ev.Phase2, camRight, camUp, aerialMat);
            }
            else if (ashGo != null && ashGo.activeSelf)
            {
                ashGo.SetActive(false);
            }

            // 7) Phase 2 Grail Shockwave Telegraph Ring
            if (ev.ShockwaveActive && centerVis)
            {
                EnsureShockTeleObjects(burstMat);
                if (!shockTeleHasGeom || shockTeleLastNav != world.Nav
                    || Mathf.Abs(ev.ArenaCenter.X - shockTeleLastX) > GeomEps
                    || Mathf.Abs(ev.ArenaCenter.Y - shockTeleLastY) > GeomEps)
                {
                    DarkSakuraCorruptionView.RebuildTerrainDiscMesh(
                        shockTeleMesh, world.Nav, ev.ArenaCenter, AngraMainyuEventState.ShockwaveRadius, 72, 16, 0.082f);
                    shockTeleHasGeom = true;
                    shockTeleLastNav = world.Nav;
                    shockTeleLastX = ev.ArenaCenter.X;
                    shockTeleLastY = ev.ArenaCenter.Y;
                }
                float prog = Mathf.Clamp01(ev.ShockwaveElapsed / AngraMainyuEventState.ShockwaveTelegraphDuration);
                shockTeleProps.Clear();
                shockTeleProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                shockTeleProps.SetColor(IdAccentColor, OrbHaloCrimson);
                shockTeleProps.SetFloat(IdMode, 6f);
                shockTeleProps.SetFloat(IdProgress, Mathf.Max(0.01f, prog));
                shockTeleProps.SetFloat(IdAlpha, 0.80f + 0.20f * prog);
                shockTeleProps.SetFloat(IdSeed, 11.4f);
                shockTeleRenderer.SetPropertyBlock(shockTeleProps);
                if (!shockTeleGo.activeSelf) shockTeleGo.SetActive(true);
            }
            else if (shockTeleGo != null && shockTeleGo.activeSelf)
            {
                shockTeleGo.SetActive(false);
            }

            // 8) Boiling Black Mud Pools
            for (int i = 0; i < AngraMainyuEventState.MaxMudPools; i++)
            {
                ref var pool = ref ev.MudPools[i];
                if (!pool.Active || !views.IsPointVisible(pool.Center))
                {
                    if (mudSlots[i]?.GroundGo != null && mudSlots[i].GroundGo.activeSelf)
                        mudSlots[i].GroundGo.SetActive(false);
                    continue;
                }

                var ms = EnsureMudSlot(i, burstMat);
                if (!ms.HasCachedGeom || ms.LastNav != world.Nav
                    || Mathf.Abs(pool.Center.X - ms.LastX) > GeomEps
                    || Mathf.Abs(pool.Center.Y - ms.LastY) > GeomEps
                    || Mathf.Abs(pool.Radius - ms.LastRadius) > GeomEps)
                {
                    DarkSakuraCorruptionView.RebuildTerrainDiscMesh(ms.GroundMesh, world.Nav, pool.Center, pool.Radius, 52, 12, 0.068f);
                    ms.HasCachedGeom = true;
                    ms.LastNav = world.Nav;
                    ms.LastX = pool.Center.X;
                    ms.LastY = pool.Center.Y;
                    ms.LastRadius = pool.Radius;
                }

                bool telegraphing = pool.Elapsed < AngraMainyuEventState.MudTelegraphDuration;
                float mode;
                float prog;
                float alpha;
                if (telegraphing)
                {
                    prog = Mathf.Clamp01(pool.Elapsed / AngraMainyuEventState.MudTelegraphDuration);
                    mode = 7f;
                    alpha = 0.58f + 0.38f * prog;
                }
                else
                {
                    float activeElapsed = pool.Elapsed - AngraMainyuEventState.MudTelegraphDuration;
                    float activeTotal = Mathf.Max(0.5f, pool.Duration - AngraMainyuEventState.MudTelegraphDuration);
                    float rem = Mathf.Max(0f, activeTotal - activeElapsed);
                    float fadeOut = Mathf.Clamp01(rem / 0.85f);
                    mode = 0f;
                    prog = Mathf.Clamp01(activeElapsed / activeTotal);
                    alpha = 0.96f * fadeOut;
                }

                ms.GroundProps.Clear();
                ms.GroundProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                ms.GroundProps.SetColor(IdAccentColor, DarkSakuraCorruptionView.EnemyCrimson);
                ms.GroundProps.SetFloat(IdMode, mode);
                ms.GroundProps.SetFloat(IdProgress, prog);
                ms.GroundProps.SetFloat(IdAlpha, alpha);
                ms.GroundProps.SetFloat(IdSeed, i * 2.73f + 3.1f);
                ms.GroundRenderer.SetPropertyBlock(ms.GroundProps);
                if (!ms.GroundGo.activeSelf) ms.GroundGo.SetActive(true);
            }

            // 9) Upgraded Black-Hole Curse Orbs (_Mode = 8 core + _Mode = 1 razor obsidian tail!)
            for (int i = 0; i < AngraMainyuEventState.MaxCurseOrbs; i++)
            {
                ref var orb = ref ev.CurseOrbs[i];
                if (!orb.Active || !views.IsPointVisible(orb.Position))
                {
                    HideOrbSlot(orbSlots[i]);
                    continue;
                }

                var os = EnsureOrbSlot(i, aerialMat);
                float wx = orb.Position.X * WorldScale.MetersPerUnit;
                float wz = orb.Position.Y * WorldScale.MetersPerUnit;
                float wy = DarkSakuraCorruptionView.SampleGroundY(world.Nav, wx, wz) + 1.05f + 0.14f * Mathf.Sin(animClock * 7f + i);
                var wPos = new Vector3(wx, wy, wz);
                float orbScale = Mathf.Max(0.52f, orb.Radius * WorldScale.MetersPerUnit * 1.15f);
                UpdateOrbVisual(os, wPos, orb.Direction, orbScale, i, camPos, camRight, camUp);
            }
        }

        /// <summary>
        /// Drives the live Greater Grail (<see cref="Loadouts.AngraGrail"/>) boss animations on Fuyuki:
        /// already stood tall by Shot 6 (7.05 s) when the Theater hands off cleanly into eclipsed Fuyuki!
        /// </summary>
        internal static bool StepBossAnimation(UnitViews.Entry e, Simulation world, Unit unit)
        {
            if (e?.Animation == null || world == null || unit == null || !unit.IsAlive) return false;
            var ev = world.Rounds.AngraMainyu;
            if (e.Transform.localScale != Vector3.one)
                e.Transform.localScale = Vector3.one;

            string desired = ev.Phase2 ? "phase2" : "idle";
            if (e.Animation[desired] == null)
                desired = e.Animation["idle"] != null ? "idle" : null;
            if (desired == null) return false;

            var loopSt = e.Animation[desired];
            loopSt.wrapMode = WrapMode.Loop;
            if (e.Clip != desired || !e.Animation.IsPlaying(desired))
            {
                e.Clip = desired;
                e.Animation.CrossFade(desired, 0.25f);
            }
            loopSt.speed = (ev.Phase2 ? 1.25f : 1.0f) * unit.TimeScale;
            return true;
        }

        static void ProcessAngraCueEvents(Simulation world, Unit ownUnit, UnitViews views)
        {
            var events = world.Events;
            if (events.Count == 0) return;
            if (events[events.Count - 1].Id < lastSeenEventId)
                lastSeenEventId = 0u;

            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.Id <= lastSeenEventId) continue;
                if (ev.Kind != SimEventKind.AngraCue) continue;
                lastSeenEventId = ev.Id;
                var unit = ev.UnitId >= 0 ? world.GetUnit(ev.UnitId) : null;
                OnAngraCue(views, unit, in ev, ownUnit);
            }
        }

        /// <summary>
        /// Handles authoritative <see cref="SimEventKind.AngraCue"/> events:
        /// shadow-only SFX on stages 1–2 and all boss attacks; Sakura voice lines ONLY on stages 3–5!
        /// </summary>
        internal static void OnAngraCue(UnitViews owner, Unit unit, in SimEvent ev, Unit ownUnit)
        {
            if (owner == null) return;
            var world = owner.boundClient?.World;
            bool hasPos = ev.Position != default;
            bool posVisible = !hasPos || owner.IsPointVisible(ev.Position);
            var worldPos = hasPos ? WorldScale.ToWorld(ev.Position) : Vector3.zero;
            int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            bool ownHasSakura = ownUnit != null && world?.GetMaster(ownUnit)?.Loadout == Loadouts.DarkSakura;
            bool friendlyUnit = unit != null && (ownUnit != null ? ownUnit.IsAlly(unit) : unit.Team == ownTeam);

            switch (ev.SecondaryId)
            {
                case AngraCueKind.StageUp:
                {
                    int stage = ev.AbilityIndex;
                    if (hasPos && (friendlyUnit || posVisible))
                        DarkSakuraDevourView.SpawnStagePulse(world, ev.Position, friendlyUnit);
                    // Stages 1–2: Black Shadow form -> pure shadow abyssal roar ONLY (no Sakura speech!)
                    // Stage 4: Sakura voice cue + shadow rumble
                    if (stage < AngraMainyuEventState.SakuraModelUnlockStage)
                    {
                        if (ownHasSakura)
                            Play2dCue("Audio/Masters/sakura_stage_shadow", 0.78f);
                        else if (hasPos && posVisible)
                            owner.PlayPositionalSound("Masters/sakura_stage_shadow", worldPos, 1f, unit?.Id ?? -1, 0.72f, 22f, 100f);
                    }
                    else if (stage == 4)
                    {
                        if (ownHasSakura)
                        {
                            Play2dCue("Audio/Masters/sakura_stage_shadow", 0.65f);
                            Play2dCue("Audio/Masters/sakura_stage4_voice", 0.85f);
                        }
                        else if (hasPos && posVisible)
                        {
                            owner.PlayPositionalSound("Masters/sakura_stage_shadow", worldPos, 1f, unit?.Id ?? -1, 0.72f, 22f, 100f);
                        }
                    }
                    break;
                }
                case AngraCueKind.Stage3Awaken:
                {
                    if (hasPos && (friendlyUnit || posVisible))
                        DarkSakuraDevourView.SpawnStage3Awaken(world, ev.Position, friendlyUnit);
                    if (ownHasSakura || friendlyUnit)
                    {
                        Play2dCue("Audio/Masters/sakura_stage_shadow", 0.78f);
                        Play2dCue("Audio/Masters/sakura_stage3_awaken", 0.92f);
                        FollowCamera.Shake(9f, 0.32f);
                    }
                    else if (hasPos && posVisible)
                    {
                        owner.PlayPositionalSound("Masters/sakura_stage_shadow", worldPos, 1f, unit?.Id ?? -1, 0.85f, 24f, 115f);
                    }
                    break;
                }
                case AngraCueKind.Stage5RitualReady:
                {
                    if (hasPos && (friendlyUnit || posVisible))
                        DarkSakuraDevourView.SpawnStage3Awaken(world, ev.Position, friendlyUnit);
                    Play2dCue("Audio/Events/AngraMainyu/angra_roar_sfx", 0.85f);
                    Play2dCue("Audio/Masters/sakura_stage5_voice", 0.90f);
                    FollowCamera.Shake(11f, 0.38f);
                    break;
                }
                case AngraCueKind.EventIntro:
                {
                    AngraIntroTheaterView.ResetBeats();
                    break;
                }
                case AngraCueKind.Phase2Awaken:
                {
                    // Pure oppressive abyssal roar & blast (no Sakura voice banter during boss fight!)
                    Play2dCue("Audio/Events/AngraMainyu/angra_roar_sfx", 0.95f);
                    Play2dCue("Audio/Events/AngraMainyu/angra_blast_sfx", 0.82f);
                    if (hasPos)
                        SpawnShockwaveBlast(world, ev.Position, AngraMainyuEventState.ShockwaveRadius * 0.75f);
                    FollowCamera.Shake(15f, 0.50f);
                    break;
                }
                case AngraCueKind.GiantSummon:
                {
                    if (hasPos && posVisible)
                        owner.PlayPositionalSound("Masters/sakura_f_summon", worldPos, 1f, -1, 0.95f, 26f, 125f);
                    break;
                }
                case AngraCueKind.GiantSlam:
                {
                    if (hasPos && posVisible)
                    {
                        owner.PlayPositionalSound("Masters/sakura_f_slam", worldPos, 1f, -1, 1.12f, 30f, 135f);
                        DarkSakuraShadowGiantView.SpawnSlamImpact(world, ev.Position, AngraMainyuEventState.GiantRadius, isFriendly: false);
                        if (ownUnit != null && Num.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 1300f * 1300f)
                            FollowCamera.Shake(15f, 0.40f);
                    }
                    break;
                }
                case AngraCueKind.MudErupt:
                {
                    if (hasPos && posVisible)
                        owner.PlayPositionalSound("Masters/sakura_devour_gulp", worldPos, 1f, -1, 0.75f, 22f, 105f);
                    break;
                }
                case AngraCueKind.OrbVolley:
                {
                    if (hasPos && posVisible)
                        owner.PlayPositionalSound("Events/AngraMainyu/angra_orb_sfx", worldPos, 1f, -1, 0.90f, 28f, 145f);
                    break;
                }
                case AngraCueKind.OrbHit:
                {
                    if (hasPos && posVisible)
                        owner.PlayPositionalSound("Events/AngraMainyu/angra_orb_hit", worldPos, 1f, -1, 0.82f, 20f, 95f);
                    break;
                }
                case AngraCueKind.ShockwaveCharge:
                {
                    if (hasPos && posVisible)
                        owner.PlayPositionalSound("Events/AngraMainyu/angra_roar_sfx", worldPos, 1f, -1, 0.95f, 32f, 165f);
                    break;
                }
                case AngraCueKind.ShockwaveBlast:
                {
                    if (hasPos && posVisible)
                    {
                        SpawnShockwaveBlast(world, ev.Position, AngraMainyuEventState.ShockwaveRadius);
                        owner.PlayPositionalSound("Events/AngraMainyu/angra_blast_sfx", worldPos, 1f, -1, 1.15f, 36f, 185f);
                    }
                    if (ownUnit == null || !hasPos || Num.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 1800f * 1800f)
                        FollowCamera.Shake(18f, 0.52f);
                    break;
                }
                case AngraCueKind.BossDefeated:
                {
                    if (hasPos)
                    {
                        SpawnShockwaveBlast(world, ev.Position, AngraMainyuEventState.ShockwaveRadius * 0.92f);
                        owner.PlayPositionalSound("Events/AngraMainyu/angra_blast_sfx", worldPos, 1f, -1, 1.15f, 40f, 200f);
                    }
                    FollowCamera.Shake(14f, 0.55f);
                    break;
                }
            }
        }

        internal static void ApplyAtmosphereIfActive()
        {
            if (eclipseBlend01 <= 0.002f) return;
            ApplyCurrentEclipseSettings(inTheater: AngraIntroTheaterView.IsTheaterStageActive);
        }

        /// <summary>Deterministic visual audit helper for inspecting the 3 cutscene beats and upgraded arena VFX.</summary>
        internal static void RenderAuditArena(
            MapNavGrid nav, Num.Vector2 centerSim, bool phase2, Vector3 camPos, Vector3 camRight, Vector3 camUp)
        {
            var auraMat = DarkSakuraCorruptionView.GetAuraGroundMaterial();
            var burstMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (auraMat == null || burstMat == null || aerialMat == null) return;
            EnsureReloadHook();

            EnsureLakeObjects(auraMat);
            DarkSakuraCorruptionView.RebuildTerrainDiscMesh(lakeMesh, nav, centerSim, GrailLakeRadiusSim, 64, 14, 0.056f);
            lakeProps.Clear();
            lakeProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
            lakeProps.SetColor(IdAccentColor, phase2 ? OrbHaloCrimson : DarkSakuraCorruptionView.EnemyCrimson);
            lakeProps.SetFloat(IdMode, 0f);
            lakeProps.SetFloat(IdProgress, phase2 ? 0.85f : 0.35f);
            lakeProps.SetFloat(IdAlpha, 0.96f);
            lakeProps.SetFloat(IdSeed, 7.77f);
            lakeRenderer.SetPropertyBlock(lakeProps);
            lakeGo.SetActive(true);

            UpdateSkyRift(nav, centerSim, phase2 ? 0.94f : 0.80f, phase2, introWideSky: false, aerialMat);
            UpdateAshField(WorldScale.ToWorld(centerSim), phase2 ? 0.95f : 0.78f, phase2, camRight, camUp, aerialMat);

            var mudCenter = centerSim + new Num.Vector2(360f, -160f);
            var ms = EnsureMudSlot(0, burstMat);
            DarkSakuraCorruptionView.RebuildTerrainDiscMesh(ms.GroundMesh, nav, mudCenter, AngraMainyuEventState.MudRadius, 52, 12, 0.068f);
            ms.GroundProps.Clear();
            ms.GroundProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
            ms.GroundProps.SetColor(IdAccentColor, DarkSakuraCorruptionView.EnemyCrimson);
            ms.GroundProps.SetFloat(IdMode, 0f);
            ms.GroundProps.SetFloat(IdProgress, 0.35f);
            ms.GroundProps.SetFloat(IdAlpha, 0.96f);
            ms.GroundProps.SetFloat(IdSeed, 3.1f);
            ms.GroundRenderer.SetPropertyBlock(ms.GroundProps);
            ms.GroundGo.SetActive(true);

            for (int i = 0; i < 6; i++)
            {
                float ang = i * (Mathf.PI * 2f / 6f) + 0.35f;
                var dir = new Num.Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var pos = centerSim + dir * 320f;
                var os = EnsureOrbSlot(i, aerialMat);
                float wx = pos.X * WorldScale.MetersPerUnit;
                float wz = pos.Y * WorldScale.MetersPerUnit;
                float wy = DarkSakuraCorruptionView.SampleGroundY(nav, wx, wz) + 1.15f;
                float orbScale = AngraMainyuEventState.OrbRadius * WorldScale.MetersPerUnit * 1.15f;
                UpdateOrbVisual(os, new Vector3(wx, wy, wz), dir, orbScale, i, camPos, camRight, camUp);
            }
        }

        static void UpdateSkyRift(MapNavGrid nav, Num.Vector2 centerSim, float alpha, bool phase2, bool introWideSky, Material aerialMat)
        {
            if (alpha <= 0.01f)
            {
                if (skyRiftGo != null && skyRiftGo.activeSelf) skyRiftGo.SetActive(false);
                return;
            }
            if (skyRiftGo == null)
            {
                skyRiftGo = DarkSakuraCorruptionView.CreateVfxMeshObject("AngraSkyEclipseRift", aerialMat, out skyRiftMesh, out skyRiftRenderer);
                skyRiftMesh.vertices = new[]
                {
                    new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f),
                    new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f),
                };
                skyRiftMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                skyRiftMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                skyRiftMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                skyRiftMesh.RecalculateBounds();
                skyRiftProps = new MaterialPropertyBlock();
            }

            float cx = centerSim.X * WorldScale.MetersPerUnit;
            float cz = centerSim.Y * WorldScale.MetersPerUnit;
            float gy = DarkSakuraCorruptionView.SampleGroundY(nav, cx, cz);
            // Wide ominous eclipse wound high in the sky during low-angle intro; compact dark void vortex nestled inside
            // the Grail's upper chalice crown during top-down gameplay so it NEVER blocks the overhead camera!
            float radiusM = introWideSky ? (phase2 ? 8.2f : 6.8f) : (phase2 ? 2.65f : 2.15f);
            float heightM = introWideSky ? 12.6f : 8.35f;
            skyRiftGo.transform.position = new Vector3(cx, gy + heightM, cz);
            skyRiftGo.transform.rotation = Quaternion.Euler(0f, animClock * (phase2 ? 14f : 7f), 0f);
            skyRiftGo.transform.localScale = new Vector3(radiusM, 1f, radiusM);

            skyRiftProps.Clear();
            skyRiftProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
            skyRiftProps.SetColor(IdAccentColor, phase2 ? OrbHaloCrimson : DarkSakuraCorruptionView.EnemyCrimson);
            skyRiftProps.SetFloat(IdMode, 9f);
            skyRiftProps.SetFloat(IdProgress, phase2 ? 1f : 0.45f);
            skyRiftProps.SetFloat(IdAlpha, alpha);
            skyRiftProps.SetFloat(IdSeed, 13.7f);
            skyRiftRenderer.SetPropertyBlock(skyRiftProps);
            if (!skyRiftGo.activeSelf) skyRiftGo.SetActive(true);
        }

        static void UpdateAshField(Vector3 centerWorld, float alpha, bool phase2, Vector3 camRight, Vector3 camUp, Material aerialMat)
        {
            if (ashGo == null)
            {
                ashVerts = new Vector3[AshCount * 4];
                ashColors = new Color[AshCount * 4];
                var uvs = new Vector2[AshCount * 4];
                var tris = new int[AshCount * 6];
                for (int i = 0; i < AshCount; i++)
                {
                    int vi = i * 4, ti = i * 6;
                    uvs[vi + 0] = new Vector2(0, 0); uvs[vi + 1] = new Vector2(1, 0);
                    uvs[vi + 2] = new Vector2(1, 1); uvs[vi + 3] = new Vector2(0, 1);
                    tris[ti + 0] = vi + 0; tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 1;
                    tris[ti + 3] = vi + 0; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 2;
                }
                ashGo = DarkSakuraCorruptionView.CreateVfxMeshObject("AngraAshField", aerialMat, out ashMesh, out ashRenderer);
                ashMesh.MarkDynamic();
                ashMesh.vertices = ashVerts;
                ashMesh.uv = uvs;
                ashMesh.colors = ashColors;
                ashMesh.triangles = tris;
                ashProps = new MaterialPropertyBlock();
            }

            float speed = phase2 ? 0.24f : 0.14f;
            for (int i = 0; i < AshCount; i++)
            {
                float h1 = ((i * 73 % 97) / 97f);
                float h2 = ((i * 41 % 89) / 89f);
                float frac = (animClock * speed * (0.7f + 0.6f * h1) + h2) % 1f;
                float ang = h1 * Mathf.PI * 2f + animClock * (0.12f + 0.08f * h2);
                float rad = Mathf.Lerp(1.8f, 13.5f, h2);
                float y = 0.25f + frac * 7.8f;
                Vector3 pos = centerWorld + new Vector3(
                    Mathf.Cos(ang) * rad + Mathf.Sin(animClock * 1.1f + i) * 0.45f,
                    y,
                    Mathf.Sin(ang) * rad + Mathf.Cos(animClock * 0.9f + i) * 0.45f);

                float env = Mathf.Sin(frac * Mathf.PI);
                // Mix small glowing crimson embers with drifting dark shadow flakes
                float sz = (i % 4 == 0 ? 0.46f : 0.22f) * (0.75f + 0.45f * env);
                Vector3 rx = camRight * (sz * 0.65f);
                Vector3 ry = camUp * sz;

                int vi = i * 4;
                ashVerts[vi + 0] = pos - rx - ry;
                ashVerts[vi + 1] = pos + rx - ry;
                ashVerts[vi + 2] = pos + rx + ry;
                ashVerts[vi + 3] = pos - rx + ry;
                var col = new Color(1f, 1f, 1f, alpha * env * 0.85f);
                ashColors[vi + 0] = col; ashColors[vi + 1] = col;
                ashColors[vi + 2] = col; ashColors[vi + 3] = col;
            }

            ashMesh.vertices = ashVerts;
            ashMesh.colors = ashColors;
            ashMesh.RecalculateBounds();

            ashProps.Clear();
            ashProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            ashProps.SetColor(IdAccentColor, AshCrimson);
            ashProps.SetFloat(IdMode, 2f);
            ashProps.SetFloat(IdProgress, 0.4f);
            ashProps.SetFloat(IdAlpha, alpha);
            ashProps.SetFloat(IdSeed, 5.13f);
            ashRenderer.SetPropertyBlock(ashProps);
            if (!ashGo.activeSelf) ashGo.SetActive(true);
        }

        static void UpdateOrbVisual(
            OrbSlot os, Vector3 worldPos, Num.Vector2 dirSim, float orbScale, int idx,
            Vector3 camPos, Vector3 camRight, Vector3 camUp)
        {
            var dir3 = dirSim.LengthSquared() > 1e-6f
                ? new Vector3(dirSim.X, 0f, dirSim.Y).normalized
                : Vector3.forward;
            Vector3 toCam = (camPos - worldPos).normalized;
            Vector3 sideTail = Vector3.Cross(dir3, toCam);
            if (sideTail.sqrMagnitude < 1e-4f) sideTail = camRight;
            else sideTail.Normalize();

            // 1) Black-Hole Singularity Core + Fiery Crimson Rim (_Mode = 8)
            float coreSz = orbScale * 1.05f;
            Vector3 rx = camRight * coreSz;
            Vector3 ry = camUp * coreSz;
            os.CoreVerts[0] = worldPos - rx - ry;
            os.CoreVerts[1] = worldPos + rx - ry;
            os.CoreVerts[2] = worldPos + rx + ry;
            os.CoreVerts[3] = worldPos - rx + ry;
            os.CoreColors[0] = os.CoreColors[1] = os.CoreColors[2] = os.CoreColors[3] = Color.white;
            os.CoreMesh.vertices = os.CoreVerts;
            os.CoreMesh.colors = os.CoreColors;
            os.CoreMesh.RecalculateBounds();

            os.CoreProps.Clear();
            os.CoreProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
            os.CoreProps.SetColor(IdAccentColor, OrbHaloCrimson);
            os.CoreProps.SetFloat(IdMode, 8f);
            os.CoreProps.SetFloat(IdProgress, 0.5f);
            os.CoreProps.SetFloat(IdAlpha, 0.99f);
            os.CoreProps.SetFloat(IdSeed, idx * 3.17f + 1.1f);
            os.CoreRenderer.SetPropertyBlock(os.CoreProps);
            if (!os.CoreBillboardGo.activeSelf) os.CoreBillboardGo.SetActive(true);

            // 2) Twin curved obsidian-crimson ribbon tails (_Mode = 1)
            for (int q = 0; q < 2; q++)
            {
                float len = orbScale * (q == 0 ? 2.45f : 3.45f);
                float w = orbScale * (q == 0 ? 0.56f : 0.34f);
                float sway = Mathf.Sin(animClock * 11f + idx * 2.1f + q * 2.4f) * (orbScale * 0.24f);
                Vector3 head = worldPos - dir3 * (orbScale * 0.15f);
                Vector3 tail = worldPos - dir3 * len + sideTail * sway;
                int vi = q * 4;
                os.TailVerts[vi + 0] = head - sideTail * w;
                os.TailVerts[vi + 1] = head + sideTail * w;
                os.TailVerts[vi + 2] = tail + sideTail * (w * 0.12f);
                os.TailVerts[vi + 3] = tail - sideTail * (w * 0.12f);
                var col = new Color(1f, 1f, 1f, q == 0 ? 0.95f : 0.68f);
                os.TailColors[vi + 0] = col; os.TailColors[vi + 1] = col;
                os.TailColors[vi + 2] = col; os.TailColors[vi + 3] = col;
            }
            os.TailMesh.vertices = os.TailVerts;
            os.TailMesh.colors = os.TailColors;
            os.TailMesh.RecalculateBounds();

            os.TailProps.Clear();
            os.TailProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            os.TailProps.SetColor(IdAccentColor, OrbHaloCrimson);
            os.TailProps.SetFloat(IdMode, 1f);
            os.TailProps.SetFloat(IdProgress, 0.4f);
            os.TailProps.SetFloat(IdAlpha, 0.96f);
            os.TailProps.SetFloat(IdSeed, idx * 4.1f + 2.3f);
            os.TailRenderer.SetPropertyBlock(os.TailProps);
            if (!os.TailGo.activeSelf) os.TailGo.SetActive(true);
        }

        static void SpawnShockwaveBlast(Simulation world, Num.Vector2 centerSim, float radiusSim)
        {
            var burstMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var crownMat = DarkSakuraCorruptionView.GetCrownMaterial();
            if (burstMat == null || crownMat == null) return;
            EnsureReloadHook();

            var nav = world?.Nav;
            var slot = blastPool.Count > 0 ? blastPool.Pop() : CreateShockwaveBurstSlot(burstMat, crownMat);
            slot.Nav = nav;
            slot.CenterSim = centerSim;
            float cx = centerSim.X * WorldScale.MetersPerUnit;
            float cz = centerSim.Y * WorldScale.MetersPerUnit;
            slot.CenterWorld = new Vector3(cx, DarkSakuraCorruptionView.SampleGroundY(nav, cx, cz), cz);
            slot.RadiusSim = Mathf.Max(220f, radiusSim);
            slot.Elapsed = 0f;
            slot.Seed = (centerSim.X * 0.013f + centerSim.Y * 0.019f + animClock) % 19.3f;
            DarkSakuraCorruptionView.RebuildTerrainDiscMesh(slot.GroundMesh, nav, centerSim, slot.RadiusSim * 1.05f, 72, 16, 0.084f);
            UpdateShockwaveBurst(slot);
            activeBlasts.Add(slot);
        }

        static void UpdateShockwaveBurst(ShockwaveBurstSlot b)
        {
            float p = Mathf.Clamp01(b.Elapsed / ShockwaveBlastDuration);
            float gAlpha = 1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((p - 0.50f) / 0.50f));
            b.GroundGo.SetActive(gAlpha > 0.01f);
            if (b.GroundGo.activeSelf)
            {
                b.GroundProps.Clear();
                b.GroundProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                b.GroundProps.SetColor(IdAccentColor, OrbHaloCrimson);
                b.GroundProps.SetFloat(IdMode, 3f);
                b.GroundProps.SetFloat(IdProgress, p);
                b.GroundProps.SetFloat(IdAlpha, gAlpha);
                b.GroundProps.SetFloat(IdSeed, b.Seed);
                b.GroundRenderer.SetPropertyBlock(b.GroundProps);
            }

            if (b.Elapsed < ShockwaveCrownDuration)
            {
                float cp = Mathf.Clamp01(b.Elapsed / ShockwaveCrownDuration);
                float easeOut = 1f - Mathf.Pow(1f - cp, 2.7f);
                float radiusM = b.RadiusSim * WorldScale.MetersPerUnit;
                float baseR = Mathf.Lerp(radiusM * 0.28f, radiusM * 1.04f, easeOut);
                float flareM = Mathf.Lerp(0.65f, 2.05f, easeOut);
                float heightEnv = cp < 0.20f
                    ? Mathf.Lerp(0.55f, 1f, cp / 0.20f)
                    : Mathf.Cos(((cp - 0.20f) / 0.80f) * Mathf.PI * 0.5f);
                float heightM = 3.45f * Mathf.Clamp01(heightEnv);
                float alpha = Mathf.Clamp01(cp / 0.06f) * (1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((cp - 0.42f) / 0.58f)));
                if (alpha > 0.01f && heightM > 0.05f)
                {
                    DarkSakuraCorruptionView.UpdateCrownMesh(
                        b.CrownMesh, b.CrownVerts, b.CrownColors, ShockwaveCrownSegs,
                        b.Nav, b.CenterWorld, baseR, flareM, heightM, b.Seed + 3.7f);
                    b.CrownGo.SetActive(true);
                    b.CrownProps.Clear();
                    b.CrownProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
                    b.CrownProps.SetColor(IdAccentColor, OrbHaloCrimson);
                    b.CrownProps.SetFloat(IdProgress, cp);
                    b.CrownProps.SetFloat(IdAlpha, alpha * 0.98f);
                    b.CrownProps.SetFloat(IdSeed, b.Seed + 5.3f);
                    b.CrownRenderer.SetPropertyBlock(b.CrownProps);
                }
                else b.CrownGo.SetActive(false);
            }
            else b.CrownGo.SetActive(false);
        }

        static void StepEclipseAtmosphere(bool active, bool phase2, float introRamp, bool inTheater, float dt)
        {
            if (TohnoMansionEventView.IsEventMusicActive) return;

            float target = active ? 1f : 0f;
            float speed = active ? 0.95f : 0.65f;
            eclipseBlend01 = dt > 0f ? Mathf.MoveTowards(eclipseBlend01, target, dt * speed) : target;
            eclipsePhase201 = dt > 0f ? Mathf.MoveTowards(eclipsePhase201, phase2 ? 1f : 0f, dt * 0.85f) : (phase2 ? 1f : 0f);
            eclipseIntroRamp01 = active ? Mathf.Clamp01(introRamp) : 0f;

            if (eclipseBlend01 <= 0.002f && !inTheater)
            {
                RestoreAtmosphere();
                return;
            }

            if (!atmosphereApplied)
            {
                atmosphereApplied = true;
                savedFogEnabled = RenderSettings.fog;
                savedFogMode = RenderSettings.fogMode;
                savedFogColor = RenderSettings.fogColor;
                savedFogDensity = RenderSettings.fogDensity;
                savedAmbMode = RenderSettings.ambientMode;
                savedAmbLight = RenderSettings.ambientLight;
                trackedDirLight = RenderSettings.sun;
                if (trackedDirLight == null)
                {
                    var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                    for (int i = 0; i < lights.Length; i++)
                    {
                        if (lights[i].type == LightType.Directional && lights[i].enabled)
                        {
                            trackedDirLight = lights[i];
                            break;
                        }
                    }
                }
                if (trackedDirLight != null)
                {
                    savedDirLightColor = trackedDirLight.color;
                    savedDirLightIntensity = trackedDirLight.intensity;
                }
            }

            ApplyCurrentEclipseSettings(inTheater);
        }

        static void ApplyCurrentEclipseSettings(bool inTheater)
        {
            if (!atmosphereApplied) return;

            if (inTheater)
            {
                // Keep Fuyuki sun & fog out of the underground Heaven's Feel Theater so the 4 dramatic point lights shine!
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.075f, 0.050f, 0.065f, 1f);
                if (trackedDirLight != null)
                {
                    trackedDirLight.color = new Color(0.55f, 0.30f, 0.36f, 1f);
                    trackedDirLight.intensity = 0.14f;
                }
                return;
            }

            if (eclipseBlend01 <= 0.002f) return;
            float t = ViewRuntimeUtils.SmoothStep01(eclipseBlend01) * Mathf.Clamp01(eclipseIntroRamp01);
            if (t <= 0.002f) return;
            float p2 = ViewRuntimeUtils.SmoothStep01(eclipsePhase201);

            Color targetFog = Color.Lerp(EclipseFogP1, EclipseFogP2, p2);
            float targetDensity = Mathf.Lerp(0.0085f, 0.0125f, p2);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(savedFogColor, targetFog, t);
            RenderSettings.fogDensity = Mathf.Lerp(savedFogEnabled ? savedFogDensity : 0f, targetDensity, t);

            Color targetAmb = Color.Lerp(EclipseAmbP1, EclipseAmbP2, p2);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(savedAmbLight, targetAmb, t);

            if (trackedDirLight != null)
            {
                Color targetDir = Color.Lerp(EclipseDirP1, EclipseDirP2, p2);
                trackedDirLight.color = Color.Lerp(savedDirLightColor, targetDir, t);
                trackedDirLight.intensity = Mathf.Lerp(savedDirLightIntensity, savedDirLightIntensity * Mathf.Lerp(0.52f, 0.42f, p2), t);
            }
        }

        static void RestoreAtmosphere()
        {
            if (!atmosphereApplied) return;
            atmosphereApplied = false;
            eclipseBlend01 = 0f;
            eclipsePhase201 = 0f;
            eclipseIntroRamp01 = 0f;
            RenderSettings.fog = savedFogEnabled;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
            RenderSettings.ambientMode = savedAmbMode;
            RenderSettings.ambientLight = savedAmbLight;
            if (trackedDirLight != null)
            {
                trackedDirLight.color = savedDirLightColor;
                trackedDirLight.intensity = savedDirLightIntensity;
            }
            trackedDirLight = null;
        }

        static void EnsureAudioHost()
        {
            if (audioHost != null) return;
            EnsureReloadHook();
            audioHost = new GameObject("AngraMainyuEventAudio") { hideFlags = HideFlags.HideAndDontSave };

            bgmSource = audioHost.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;
            bgmSource.priority = 32;
            bgmSource.ignoreListenerPause = true;

            var droneGo = new GameObject("AngraAbyssDrone") { hideFlags = HideFlags.HideAndDontSave };
            droneGo.transform.SetParent(audioHost.transform, false);
            droneSource = droneGo.AddComponent<AudioSource>();
            droneSource.playOnAwake = false;
            droneSource.loop = true;
            droneSource.spatialBlend = 0f;
            droneSource.priority = 68;

            var cueGo = new GameObject("AngraCue2D") { hideFlags = HideFlags.HideAndDontSave };
            cueGo.transform.SetParent(audioHost.transform, false);
            cue2dSource = cueGo.AddComponent<AudioSource>();
            cue2dSource.playOnAwake = false;
            cue2dSource.spatialBlend = 0f;
            cue2dSource.priority = 44;

            if (!bgmClipsLoaded)
            {
                bgmClipsLoaded = true;
                bgmClipP1 = Resources.Load<AudioClip>(BgmPhase1Path);
                bgmClipP2 = Resources.Load<AudioClip>(BgmPhase2Path);
                droneClip = Resources.Load<AudioClip>(AbyssDronePath);
            }
            if (droneClip != null) droneSource.clip = droneClip;
        }

        static void Play2dCue(string resourcePath, float volumeScale)
        {
            if (!Application.isPlaying) return;
            EnsureAudioHost();
            if (cue2dSource == null) return;
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null) return;
            cue2dSource.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        static void StepEventAudio(bool playMusic, bool playDrone, bool phase2, float dt, bool paused, bool comboMusicPlaying)
        {
            if (!Application.isPlaying) return;
            float stepDt = dt > 0f ? dt : Time.unscaledDeltaTime;

            // Oppressive low-frequency abyssal drone
            if (playDrone)
            {
                EnsureAudioHost();
                if (droneSource != null && droneClip != null)
                {
                    if (paused) UnitViews.PauseSource(droneSource, true);
                    else
                    {
                        UnitViews.PauseSource(droneSource, false);
                        if (!droneSource.isPlaying) droneSource.Play();
                        droneFade = Mathf.Min(1f, droneFade + stepDt * 0.75f);
                        droneSource.volume = GameSettings.Current.SfxVolume * DroneVolume * (phase2 ? 1.18f : 0.90f) * droneFade;
                    }
                }
            }
            else if (droneSource != null && droneSource.isPlaying)
            {
                droneFade = Mathf.Max(0f, droneFade - stepDt * 1.4f);
                droneSource.volume = GameSettings.Current.SfxVolume * DroneVolume * droneFade;
                if (droneFade <= 0.002f) droneSource.Stop();
            }

            // Dynamic FUC Stage 8 / Boss Battle OST
            bgmEventActive = playMusic;
            if (!playMusic)
            {
                FadeOutBgmOnly(stepDt, paused);
                return;
            }
            if (!GameSettings.Current.MusicEnabled)
            {
                StopBgmOnlyImmediate();
                return;
            }

            EnsureAudioHost();
            var desiredClip = phase2 && bgmClipP2 != null ? bgmClipP2 : bgmClipP1;
            if (desiredClip == null || bgmSource == null) return;

            if (bgmSource.clip != desiredClip || bgmIsPhase2 != phase2)
            {
                bgmIsPhase2 = phase2;
                bgmSource.Stop();
                bgmSource.clip = desiredClip;
                bgmSource.time = 0f;
                bgmFade = 0f;
                bgmPaused = false;
            }

            if (paused)
            {
                if (bgmSource.isPlaying) { bgmSource.Pause(); bgmPaused = true; }
                return;
            }

            if (bgmPaused) { bgmPaused = false; bgmSource.UnPause(); }
            else if (!bgmSource.isPlaying) bgmSource.Play();

            float duckMult = comboMusicPlaying ? 0.15f : 1f;
            bgmFade = Mathf.Min(1f, bgmFade + stepDt / BgmFadeInSeconds);
            bgmSource.volume = GameSettings.Current.MusicVolume * BgmVolume * ViewClock.EnvironmentMusicScale * bgmFade * duckMult;
        }

        static void FadeOutAudio(float dt, bool paused)
        {
            float stepDt = dt > 0f ? dt : Time.unscaledDeltaTime;
            FadeOutBgmOnly(stepDt, paused);
            if (droneSource != null && droneSource.isPlaying)
            {
                droneFade = Mathf.Max(0f, droneFade - stepDt * 1.6f);
                droneSource.volume = GameSettings.Current.SfxVolume * DroneVolume * droneFade;
                if (droneFade <= 0.002f) droneSource.Stop();
            }
        }

        static void FadeOutBgmOnly(float stepDt, bool paused)
        {
            bgmEventActive = false;
            if (bgmSource == null) return;
            if (!GameSettings.Current.MusicEnabled) { StopBgmOnlyImmediate(); return; }
            if (paused) { if (bgmSource.isPlaying) { bgmSource.Pause(); bgmPaused = true; } return; }
            if (bgmPaused)
            {
                bgmPaused = false;
                if (bgmFade > 0.001f) bgmSource.UnPause();
                else bgmSource.Stop();
            }
            if (bgmSource.isPlaying && bgmFade > 0f)
            {
                bgmFade = Mathf.Max(0f, bgmFade - stepDt / BgmFadeOutSeconds);
                bgmSource.volume = GameSettings.Current.MusicVolume * BgmVolume * ViewClock.EnvironmentMusicScale * bgmFade;
                if (bgmFade <= 0.001f) { bgmSource.Stop(); bgmFade = 0f; }
            }
        }

        static void StopBgmOnlyImmediate()
        {
            bgmEventActive = false;
            bgmFade = 0f;
            bgmPaused = false;
            if (bgmSource != null && bgmSource.isPlaying) bgmSource.Stop();
        }

        static void StopAllAudioImmediate()
        {
            StopBgmOnlyImmediate();
            droneFade = 0f;
            if (droneSource != null && droneSource.isPlaying) droneSource.Stop();
        }

        static void EnsureLakeObjects(Material auraMat)
        {
            if (lakeGo != null) return;
            lakeGo = DarkSakuraCorruptionView.CreateVfxMeshObject("AngraGrailLake", auraMat, out lakeMesh, out lakeRenderer);
            lakeProps = new MaterialPropertyBlock();
        }

        static void EnsureShockTeleObjects(Material burstMat)
        {
            if (shockTeleGo != null) return;
            shockTeleGo = DarkSakuraCorruptionView.CreateVfxMeshObject("AngraShockwaveTelegraph", burstMat, out shockTeleMesh, out shockTeleRenderer);
            shockTeleProps = new MaterialPropertyBlock();
        }

        static MudSlot EnsureMudSlot(int i, Material burstMat)
        {
            if (mudSlots[i] != null && mudSlots[i].GroundGo != null) return mudSlots[i];
            var go = DarkSakuraCorruptionView.CreateVfxMeshObject($"AngraMudPool_{i}", burstMat, out var mesh, out var mr);
            mudSlots[i] = new MudSlot
            {
                GroundGo = go,
                GroundRenderer = mr,
                GroundMesh = mesh,
                GroundProps = new MaterialPropertyBlock(),
            };
            return mudSlots[i];
        }

        static OrbSlot EnsureOrbSlot(int i, Material aerialMat)
        {
            if (orbSlots[i] != null && orbSlots[i].CoreBillboardGo != null && orbSlots[i].TailGo != null)
                return orbSlots[i];

            var cVerts = new Vector3[4];
            var cCols = new Color[4];
            var cGo = DarkSakuraCorruptionView.CreateVfxMeshObject($"AngraCurseOrbCore_{i}", aerialMat, out var cMesh, out var cMr);
            cMesh.MarkDynamic();
            cMesh.vertices = cVerts;
            cMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            cMesh.colors = cCols;
            cMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };

            var tVerts = new Vector3[2 * 4];
            var tCols = new Color[2 * 4];
            var tUvs = new Vector2[2 * 4];
            var tTris = new int[2 * 6];
            for (int q = 0; q < 2; q++)
            {
                int vi = q * 4, ti = q * 6;
                tUvs[vi + 0] = new Vector2(0, 0); tUvs[vi + 1] = new Vector2(1, 0);
                tUvs[vi + 2] = new Vector2(1, 1); tUvs[vi + 3] = new Vector2(0, 1);
                tTris[ti + 0] = vi + 0; tTris[ti + 1] = vi + 2; tTris[ti + 2] = vi + 1;
                tTris[ti + 3] = vi + 0; tTris[ti + 4] = vi + 3; tTris[ti + 5] = vi + 2;
            }
            var tGo = DarkSakuraCorruptionView.CreateVfxMeshObject($"AngraCurseOrbTail_{i}", aerialMat, out var tMesh, out var tMr);
            tMesh.MarkDynamic();
            tMesh.vertices = tVerts;
            tMesh.uv = tUvs;
            tMesh.colors = tCols;
            tMesh.triangles = tTris;

            orbSlots[i] = new OrbSlot
            {
                CoreBillboardGo = cGo,
                CoreRenderer = cMr,
                CoreMesh = cMesh,
                CoreProps = new MaterialPropertyBlock(),
                CoreVerts = cVerts,
                CoreColors = cCols,
                TailGo = tGo,
                TailRenderer = tMr,
                TailMesh = tMesh,
                TailProps = new MaterialPropertyBlock(),
                TailVerts = tVerts,
                TailColors = tCols,
            };
            return orbSlots[i];
        }

        static ShockwaveBurstSlot CreateShockwaveBurstSlot(Material burstMat, Material crownMat)
        {
            var gGo = DarkSakuraCorruptionView.CreateVfxMeshObject("AngraShockwaveGround", burstMat, out var gMesh, out var gMr);
            var cGo = DarkSakuraCorruptionView.CreateCrownObject("AngraShockwaveCrown", crownMat, ShockwaveCrownSegs,
                out var cMesh, out var cMr, out var cVerts, out var cCols);
            return new ShockwaveBurstSlot
            {
                GroundGo = gGo, GroundRenderer = gMr, GroundMesh = gMesh, GroundProps = new MaterialPropertyBlock(),
                CrownGo = cGo, CrownRenderer = cMr, CrownMesh = cMesh, CrownProps = new MaterialPropertyBlock(),
                CrownVerts = cVerts, CrownColors = cCols,
            };
        }

        static void HideOrbSlot(OrbSlot os)
        {
            if (os == null) return;
            if (os.CoreBillboardGo != null && os.CoreBillboardGo.activeSelf) os.CoreBillboardGo.SetActive(false);
            if (os.TailGo != null && os.TailGo.activeSelf) os.TailGo.SetActive(false);
        }

        static void SetBlastActive(ShockwaveBurstSlot b, bool active)
        {
            if (b == null) return;
            if (b.GroundGo != null && b.GroundGo.activeSelf != active) b.GroundGo.SetActive(active);
            if (b.CrownGo != null && b.CrownGo.activeSelf != active) b.CrownGo.SetActive(active);
        }

        static void HideActiveEventMeshes()
        {
            if (lakeGo != null && lakeGo.activeSelf) lakeGo.SetActive(false);
            if (skyRiftGo != null && skyRiftGo.activeSelf) skyRiftGo.SetActive(false);
            if (ashGo != null && ashGo.activeSelf) ashGo.SetActive(false);
            if (shockTeleGo != null && shockTeleGo.activeSelf) shockTeleGo.SetActive(false);
            for (int i = 0; i < mudSlots.Length; i++)
                if (mudSlots[i]?.GroundGo != null && mudSlots[i].GroundGo.activeSelf)
                    mudSlots[i].GroundGo.SetActive(false);
            for (int i = 0; i < orbSlots.Length; i++)
                HideOrbSlot(orbSlots[i]);
        }

        static void HideAllVisualsOnly()
        {
            AngraIntroTheaterView.Hide();
            HideActiveEventMeshes();
            for (int i = activeBlasts.Count - 1; i >= 0; i--)
            {
                SetBlastActive(activeBlasts[i], false);
                blastPool.Push(activeBlasts[i]);
            }
            activeBlasts.Clear();
        }

        internal static void HideAll()
        {
            HideAllVisualsOnly();
            StopAllAudioImmediate();
            RestoreAtmosphere();
        }

        static void ResetTracking()
        {
            trackedWorld = null;
            trackedRound = -1;
            lastSeenEventId = 0u;
            AngraIntroTheaterView.ResetBeats();
        }

        internal static void Dispose()
        {
            AngraIntroTheaterView.Dispose();
            AngraCinematicOverlay.DisposeSharedAssets();
            RestoreAtmosphere();
            StopAllAudioImmediate();
            ViewRuntimeUtils.DestroySafe(audioHost);
            audioHost = null; bgmSource = null; droneSource = null; cue2dSource = null;

            ViewRuntimeUtils.DestroySafe(lakeGo); ViewRuntimeUtils.DestroySafe(lakeMesh);
            lakeGo = null; lakeMesh = null; lakeRenderer = null; lakeHasGeom = false;
            ViewRuntimeUtils.DestroySafe(skyRiftGo); ViewRuntimeUtils.DestroySafe(skyRiftMesh);
            skyRiftGo = null; skyRiftMesh = null; skyRiftRenderer = null;
            ViewRuntimeUtils.DestroySafe(ashGo); ViewRuntimeUtils.DestroySafe(ashMesh);
            ashGo = null; ashMesh = null; ashRenderer = null;
            ViewRuntimeUtils.DestroySafe(shockTeleGo); ViewRuntimeUtils.DestroySafe(shockTeleMesh);
            shockTeleGo = null; shockTeleMesh = null; shockTeleRenderer = null; shockTeleHasGeom = false;

            for (int i = 0; i < mudSlots.Length; i++)
            {
                if (mudSlots[i] == null) continue;
                ViewRuntimeUtils.DestroySafe(mudSlots[i].GroundGo);
                ViewRuntimeUtils.DestroySafe(mudSlots[i].GroundMesh);
                mudSlots[i] = null;
            }
            for (int i = 0; i < orbSlots.Length; i++)
            {
                if (orbSlots[i] == null) continue;
                ViewRuntimeUtils.DestroySafe(orbSlots[i].CoreBillboardGo);
                ViewRuntimeUtils.DestroySafe(orbSlots[i].CoreMesh);
                ViewRuntimeUtils.DestroySafe(orbSlots[i].TailGo);
                ViewRuntimeUtils.DestroySafe(orbSlots[i].TailMesh);
                orbSlots[i] = null;
            }
            for (int i = 0; i < activeBlasts.Count; i++) DestroyBlastSlot(activeBlasts[i]);
            activeBlasts.Clear();
            while (blastPool.Count > 0) DestroyBlastSlot(blastPool.Pop());

            ResetTracking();
        }

        static void DestroyBlastSlot(ShockwaveBurstSlot b)
        {
            if (b == null) return;
            ViewRuntimeUtils.DestroySafe(b.GroundGo); ViewRuntimeUtils.DestroySafe(b.GroundMesh);
            ViewRuntimeUtils.DestroySafe(b.CrownGo); ViewRuntimeUtils.DestroySafe(b.CrownMesh);
        }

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
    }
}
