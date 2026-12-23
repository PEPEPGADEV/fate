using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// World-space presentation &amp; audio layer for the secret Round 10 Tohno Mansion Event:
    /// abandoned nocturnal atmosphere (reusing <see cref="TohnoVoidAbandonedAtmosphere"/>,
    /// <see cref="TohnoVoidDressingsView"/>, and <see cref="HoverOutlineRenderFeature"/> Pass 2 weathering/scorching),
    /// Phase 2 burning safe-zone inferno (jagged flame tongues, billowing dark smoke wall, dynamic perimeter firelight),
    /// diegetic gothic safe-zone compass arrow, 3 arched-mirror 3-flame candelabra beacons, and FoW-muffled audio cues.
    /// </summary>
    internal static class TohnoMansionEventView
    {
        const float BeaconFlareHeightM = 11.5f;
        const float ArrowOrbitMeters = 2.05f;
        const float ArrowHideCenterDistSim = 300f;
        const float ArrowEdgeWarnDistSim = 350f;
        const float ArrowPathRecomputeDistSq = 32f * 32f;
        const float ArrowPathRecomputeInterval = 0.14f;
        const float ArrowYawSmoothRate = 14f;
        const int SpatialVoiceCount = 8;

        const string MansionBgmPath = "Audio/Events/TohnoMansion/tohno_mansion_bgm";
        const float MansionBgmVolume = 0.72f;
        const float MansionBgmFadeInSeconds = 0.80f;
        const float MansionBgmFadeOutSeconds = 0.60f;
        const float MansionBgmDuckFadeSeconds = 0.25f;
        const float MansionBgmResumeFadeSeconds = 0.35f;

        // Atmosphere palettes aligned seamlessly with opaque true Fog of War (no seam at mansion outer edges).
        static readonly Color NightFogColor = new Color(0.005f, 0.008f, 0.017f, 1f);
        static readonly Color NightBgColor = new Color(0.005f, 0.008f, 0.017f, 1f);
        static readonly Color FireFogColor = new Color(0.026f, 0.008f, 0.006f, 1f);
        static readonly Color FireHotFogColor = new Color(0.042f, 0.012f, 0.007f, 1f);
        static readonly Color FireBgColor = new Color(0.016f, 0.005f, 0.004f, 1f);
        static readonly Color FireAmbientColor = new Color(0.088f, 0.044f, 0.036f, 1f);
        static readonly Color FireMoonDirColor = new Color(0.54f, 0.72f, 1.00f, 1f);
        static readonly int IdEmissionColor = Shader.PropertyToID("_EmissionColor");

        static readonly Vector3[] CandleFlameLocalPos =
        {
            new Vector3(-0.34f, 1.785f, 0f),
            new Vector3(0.00f, 1.890f, 0f),
            new Vector3(0.34f, 1.785f, 0f),
        };

        sealed class BeaconRig
        {
            public GameObject Root;
            public GameObject CandleVisualRoot;
            public MeshRenderer MirrorRenderer;
            public MeshRenderer[] CandleFlames;
            public MeshRenderer FlameHaloRenderer;
            public MeshRenderer TriggerRingRenderer;
            public GameObject FlareRoot;
            public MeshRenderer FlareBeamCoreRenderer;
            public MeshRenderer FlareBeamVeilRenderer;
            public MeshRenderer FlareRingRenderer;
            public Light CandleLight;
        }

        sealed class SpatialVoice
        {
            public GameObject Host;
            public Transform Transform;
            public AudioSource Source;
            public AudioLowPassFilter LowPass;
            public float BaseVolume;
            public float BasePitch = 1f;
        }

        // Scene root & reusable abandoned-mansion presentation rigs.
        static GameObject root;
        static GameObject audioHost;
        static TohnoVoidAbandonedAtmosphere abandonedAtm;
        static TohnoVoidDressingsView abandonedDressings;
        static TohnoMansionFireView fireView;

        static GameObject safeArrowGo;
        static MeshRenderer safeArrowRenderer;
        static MeshRenderer safeArrowCoreRenderer;
        static MeshRenderer safeArrowGlowRenderer;
        static NavPathfinder safeArrowPathfinder;
        static readonly System.Collections.Generic.List<Num.Vector2> safeArrowPath = new System.Collections.Generic.List<Num.Vector2>(24);
        static MapNavGrid safeArrowLastNav;
        static Num.Vector2 safeArrowLastOrigin;
        static Num.Vector2 safeArrowLastRenderedOrigin;
        static Num.Vector2 safeArrowLastGoal;
        static float safeArrowLastPathTime = -10f;
        static bool safeArrowHasYaw;
        static float safeArrowYawDeg;

        static readonly System.Collections.Generic.List<Renderer> mansionWindowRends = new System.Collections.Generic.List<Renderer>(32);
        static readonly System.Collections.Generic.List<Renderer> mansionChandelierRends = new System.Collections.Generic.List<Renderer>(4);
        static readonly System.Collections.Generic.List<Renderer> mansionPlasterRends = new System.Collections.Generic.List<Renderer>(32);
        static Transform cachedMansionRoot;
        static bool mansionRenderersCached;
        static bool mansionFireOverridesApplied;

        static readonly BeaconRig[] beaconRigs = new BeaconRig[TohnoMansionEventState.BeaconCount];
        static GameObject allyRevealRoot;
        static MeshRenderer allyRevealBeamRenderer;
        static MeshRenderer allyRevealRingRenderer;
        static MeshRenderer allyRevealCoreRenderer;

        static AudioSource droneSource;
        static AudioSource windSource;
        static AudioSource fireSource;
        static AudioSource bgmSource;
        static AudioClip bgmClip;
        static bool bgmClipLoaded;
        static float bgmFade;
        static bool bgmPaused;
        static bool bgmDucked;
        static bool bgmEventActive;
        static AudioSource cue2dSource;

        internal static bool IsEventMusicActive =>
            GameSettings.Current.MusicEnabled
            && (bgmEventActive || (bgmSource != null && (bgmSource.isPlaying || bgmPaused)));
        static AudioLowPassFilter cue2dLowPass;
        static SpatialVoice[] spatialPool;
        static int nextSpatialVoice;

        static MaterialPropertyBlock propBlock;

        // Runtime state.
        static Simulation lastEventWorld;
        static uint lastSeenEventId;
        static float animClock;
        static float mistScroll;
        static float ambientAudioFade;
        static float fireAudioFade;
        static float fireSurgeTimer;
        static bool lastPaused;

        static bool atmosphereApplied;
        static bool savedFogEnabled;
        static FogMode savedFogMode;
        static Color savedFogColor;
        static float savedFogDensity;
        static AmbientMode savedAmbMode;
        static Color savedAmbLight;
        static Light trackedDirLight;
        static Color savedDirLightColor;
        static float savedDirLightIntensity;
        static Color savedCamBg;
        static bool hasSavedCamBg;
        static Color appliedFogColor;
        static float appliedFogDensity;
        static Color appliedCamBg;
        static float appliedFireAtm01;

#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        /// <summary>
        /// Immediately tears down Mansion event atmosphere, fire MaterialPropertyBlocks, and loop audio
        /// BEFORE Round 10 Finale movie staging saves RenderSettings and applies nocturnal materials.
        /// </summary>
        internal static void ExitImmediateForFinale()
        {
            if (root != null && root.activeSelf) root.SetActive(false);
            abandonedAtm?.Hide();
            abandonedDressings?.Hide();
            fireView?.Hide();
            TohnoMansionHeartbeatView.HideAll();
            ClearMansionFireMaterialOverrides();
            HoverOutlineRenderFeature.ClearMansionEventAtmosphere();
            StopAmbientAudioImmediate();
            RestoreAtmosphere();
            ResetSafeArrowPathState();
        }

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool active, float dt)
        {
            bool paused = VfxPlayer.Paused;
            bool inFinale = world != null && world.Rounds.TohnoMansionEvent.Active && world.Rounds.TohnoMansionEvent.FinaleActive;
            bool eventActive = active && world != null
                && world.Rounds.TohnoMansionEvent.Active && !inFinale
                && (MapWorld.Current == null
                    || string.IsNullOrEmpty(MapWorld.Current.ShownZone)
                    || string.Equals(MapWorld.Current.ShownZone, MapWorld.MansionZone, StringComparison.Ordinal));

            if (!eventActive)
            {
                bgmEventActive = false;
                if (world != null)
                    AdvanceSeenEventId(world);
                else
                {
                    lastEventWorld = null;
                    lastSeenEventId = 0u;
                }
                if (root != null && root.activeSelf) root.SetActive(false);
                abandonedAtm?.Hide();
                abandonedDressings?.Hide();
                fireView?.Hide();
                TohnoMansionHeartbeatView.HideAll();
                ClearMansionFireMaterialOverrides();
                HoverOutlineRenderFeature.ClearMansionEventAtmosphere();
                if (inFinale) StopAmbientAudioImmediate();
                else FadeOutAmbientAudio(paused ? 0f : dt, paused);
                UpdateSpatialVoices(paused);
                RestoreAtmosphere();
                lastPaused = paused;
                return;
            }

            EnsureBuilt();
            if (root == null) return;
            if (!root.activeSelf) root.SetActive(true);
            bgmEventActive = true;

            var ev = world.Rounds.TohnoMansionEvent;
            float stepDt = paused ? 0f : Mathf.Clamp(dt, 0f, 0.1f);
            animClock += stepDt;
            mistScroll += stepDt * (ev.FireActive ? 1.85f : 0.92f);
            if (fireSurgeTimer > 0f && stepDt > 0f)
                fireSurgeTimer = Mathf.Max(0f, fireSurgeTimer - stepDt);

            if (paused != lastPaused)
            {
                SyncPauseState(paused);
                lastPaused = paused;
            }

            // Compute player position and distance to Safe Zone for atmosphere/fire/arrow cues.
            Vector3 ownWorld = default;
            Num.Vector2 ownSim = default;
            bool hasAliveOwn = ownUnit != null && ownUnit.IsAlive;
            if (hasAliveOwn)
            {
                ownSim = views != null && views.TryGetDrawnSimPosition(ownUnit.Id, out var drawnSim)
                    ? drawnSim
                    : ownUnit.Position;
                var drawnTr = views != null ? views.Drawn(ownUnit.Id, out _) : null;
                ownWorld = drawnTr != null ? drawnTr.position : WorldScale.ToWorld(ownSim);
            }

            float distToSafeSim = hasAliveOwn ? Num.Vector2.Distance(ownSim, ev.SafeZoneCenter) : 0f;
            TohnoMansionFireView.EvaluateFireProgression(world, ev, out float preFire01, out float igniteRamp01, out float shaderFire01, out float effectiveFrontRadiusM);

            float fireStress01 = 0f;
            if (ev.FireActive)
            {
                float baseRamp = Mathf.Clamp01(0.28f + ev.FireElapsed / 14f);
                if (hasAliveOwn)
                {
                    float margin = ev.SafeZoneRadius - distToSafeSim;
                    float edgeProximity = 1f - Mathf.Clamp01(margin / 700f);
                    fireStress01 = Mathf.Clamp01(Mathf.Max(baseRamp * 0.65f, edgeProximity));
                }
                else
                {
                    fireStress01 = baseRamp;
                }
            }
            else if (preFire01 > 0.01f)
            {
                fireStress01 = preFire01 * 0.28f;
            }

            Vector3 focusWorld = ResolveViewFocusWorld(ownWorld, hasAliveOwn);
            float s = WorldScale.MetersPerUnit;
            float unitVisSim = ownUnit != null ? world.GetUnitVision(ownUnit).Radius : 0f;
            float visionMeters = unitVisSim > 1f ? Mathf.Clamp(unitVisSim * s, 9f, 24f) : 16f;
            Vector2 safeCenterXZ = new Vector2(ev.SafeZoneCenter.X * s, ev.SafeZoneCenter.Y * s);
            Vector2 ownXZ = new Vector2(focusWorld.x, focusWorld.z);

            // Drive URP Pass 2 world-space abandoned-manor weathering + gradual pre-fire & Phase 2 scorching.
            HoverOutlineRenderFeature.SetMansionEventAtmosphere(
                active: 1f,
                fire01: shaderFire01,
                safeRadiusMeters: effectiveFrontRadiusM,
                safeCenterXZ: safeCenterXZ,
                ownXZ: ownXZ,
                phase: animClock);

            // Drive reusable abandoned-manor props: cobwebs, moonlight shafts, floating dust/embers,
            // dust-sheeted furniture clutter, tattered archway drapes, antique mirrors, & Mystic Eyes inscriptions.
            abandonedAtm?.StepMansionEvent(root.transform, focusWorld, visionMeters, shaderFire01, animClock, active: true);
            abandonedDressings?.StepMansionEvent(
                root.transform, focusWorld, visionMeters, HoverOutlineRenderFeature.HasMysticEyesLines, animClock, active: true);

            UpdateAtmosphere(ev.FireActive || preFire01 > 0.01f, fireStress01, shaderFire01);
            UpdateMansionFireMaterialOverrides(shaderFire01);
            UpdateMistSheets(shaderFire01);
            fireView?.Update(ev, preFire01, igniteRamp01, effectiveFrontRadiusM, ownWorld, focusWorld, hasAliveOwn, distToSafeSim, animClock);
            UpdateSafeZoneArrow(world.Nav, ev, ownSim, ownWorld, hasAliveOwn, distToSafeSim, stepDt);
            UpdateBeacons(ev, ownUnit);
            TohnoMansionHeartbeatView.Update(world, ownUnit, views, active: true, dt: stepDt);
            ConsumeMansionEvents(world, ownUnit);
            UpdateAmbientAudio(ev.FireActive, preFire01, fireStress01, stepDt, paused);
            UpdateEventBgm(stepDt, paused);
            UpdateSpatialVoices(paused);
        }

        /// <summary>
        /// Re-applies the active nocturnal/fire fog overrides in <c>LateUpdate</c> so mid-round
        /// <see cref="MapSky"/> transitions never overwrite the Round 10 Mansion Event atmosphere.
        /// </summary>
        internal static void ApplyAtmosphereIfActive()
        {
            if (!atmosphereApplied) return;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = appliedFogColor;
            RenderSettings.fogDensity = appliedFogDensity;

            // Smoothly shift ambient & directional moon key into rich smoky burning-mansion chiaroscuro as fire builds
            // (identical contrast philosophy to Movie 1/2, while keeping Phase 1 abandoned_mansion untouched!).
            if (appliedFireAtm01 > 0.005f)
            {
                Color baseAmb = new Color(0.24f, 0.29f, 0.42f, 1f);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.Lerp(baseAmb, FireAmbientColor, appliedFireAtm01);
                if (trackedDirLight != null)
                {
                    trackedDirLight.color = Color.Lerp(new Color(0.64f, 0.78f, 1.00f, 1f), FireMoonDirColor, appliedFireAtm01);
                    trackedDirLight.intensity = Mathf.Lerp(0.72f, 0.36f, appliedFireAtm01);
                }
            }

            var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
            if (cam != null)
                cam.backgroundColor = appliedCamBg;
        }

        internal static void HideAll()
        {
            if (root != null && root.activeSelf) root.SetActive(false);
            abandonedAtm?.Hide();
            abandonedDressings?.Hide();
            fireView?.Hide();
            TohnoMansionHeartbeatView.HideAll();
            ClearMansionFireMaterialOverrides();
            HoverOutlineRenderFeature.ClearMansionEventAtmosphere();
            ambientAudioFade = 0f;
            fireAudioFade = 0f;
            fireSurgeTimer = 0f;
            bgmEventActive = false;
            bgmFade = 0f;
            bgmPaused = false;
            bgmDucked = false;
            if (droneSource != null && droneSource.isPlaying) droneSource.Stop();
            if (windSource != null && windSource.isPlaying) windSource.Stop();
            if (fireSource != null && fireSource.isPlaying) fireSource.Stop();
            if (bgmSource != null && (bgmSource.isPlaying || bgmPaused)) bgmSource.Stop();
            if (cue2dSource != null && cue2dSource.isPlaying) cue2dSource.Stop();
            if (spatialPool != null)
            {
                for (int i = 0; i < spatialPool.Length; i++)
                    if (spatialPool[i]?.Source != null && spatialPool[i].Source.isPlaying)
                        spatialPool[i].Source.Stop();
            }
            RestoreAtmosphere();
            ResetSafeArrowPathState();
            lastEventWorld = null;
            lastSeenEventId = 0u;
            lastPaused = false;
        }

        internal static void DisposeSharedAssets()
        {
            HideAll();
            abandonedAtm?.Reset(destroyImmediate: true);
            abandonedAtm = null;
            abandonedDressings?.Reset(destroyImmediate: true);
            abandonedDressings = null;
            fireView?.Dispose();
            fireView = null;
            TohnoMansionHeartbeatView.DisposeSharedAssets();

            ViewRuntimeUtils.DestroySafe(ref root);
            ViewRuntimeUtils.DestroySafe(ref audioHost);
            droneSource = null;
            windSource = null;
            fireSource = null;
            bgmSource = null;
            bgmClip = null;
            bgmClipLoaded = false;
            cue2dSource = null;
            cue2dLowPass = null;
            spatialPool = null;
            TohnoMansionVisualAssets.DisposeSharedAssets();
            MansionCinemaFireBatch.DisposeSharedAssets();

            mansionWindowRends.Clear();
            mansionChandelierRends.Clear();
            mansionPlasterRends.Clear();
            mansionRenderersCached = false;
            mansionFireOverridesApplied = false;

            safeArrowGo = null;
            safeArrowRenderer = null;
            safeArrowCoreRenderer = null;
            safeArrowGlowRenderer = null;
            safeArrowPathfinder = null;
            ResetSafeArrowPathState();
            Array.Clear(beaconRigs, 0, beaconRigs.Length);
            allyRevealRoot = null;
            allyRevealBeamRenderer = null;
            allyRevealRingRenderer = null;
            allyRevealCoreRenderer = null;
            droneSource = null;
            windSource = null;
            fireSource = null;
            cue2dSource = null;
            cue2dLowPass = null;
            spatialPool = null;
            propBlock = null;
            animClock = 0f;
            mistScroll = 0f;
        }

        static Vector3 ResolveViewFocusWorld(Vector3 ownWorld, bool hasAliveOwn)
        {
            if (hasAliveOwn) return ownWorld;
            Vector3 focus = WorldScale.ToWorld(MapNavGrid.MansionFoyerSpawn);
            var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
            if (cam != null)
            {
                Vector3 camPos = cam.transform.position;
                Vector3 camFwd = cam.transform.forward;
                float mansionY = MapNavGrid.MansionGroundHeight * WorldScale.MetersPerUnit;
                if (camFwd.y < -0.10f)
                {
                    float t = Mathf.Clamp((mansionY - camPos.y) / camFwd.y, 4f, 55f);
                    Vector3 hit = camPos + camFwd * t;
                    float s = WorldScale.MetersPerUnit;
                    float dx = hit.x - MapNavGrid.MansionCenter.X * s;
                    float dz = hit.z - MapNavGrid.MansionCenter.Y * s;
                    if (Mathf.Abs(dx) <= (MapNavGrid.MansionHalfWidth + 1200f) * s
                        && Mathf.Abs(dz) <= (MapNavGrid.MansionHalfDepth + 1200f) * s)
                    {
                        focus = new Vector3(hit.x, mansionY, hit.z);
                    }
                }
            }
            return focus;
        }

        static void AdvanceSeenEventId(Simulation world)
        {
            if (!ReferenceEquals(world, lastEventWorld))
            {
                lastEventWorld = world;
                lastSeenEventId = 0u;
            }
            var events = world.Events;
            for (int i = events.Count - 1; i >= 0; i--)
            {
                if (events[i].Id > lastSeenEventId)
                {
                    lastSeenEventId = events[i].Id;
                    break;
                }
            }
        }

        static void UpdateAtmosphere(bool fireActive, float fireStress01, float shaderFire01)
        {
            var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
            if (!atmosphereApplied)
            {
                savedFogEnabled = RenderSettings.fog;
                savedFogMode = RenderSettings.fogMode;
                savedFogColor = RenderSettings.fogColor;
                savedFogDensity = RenderSettings.fogDensity;
                savedAmbMode = RenderSettings.ambientMode;
                savedAmbLight = RenderSettings.ambientLight;
                trackedDirLight = FindActiveDirectionalLight();
                if (trackedDirLight != null)
                {
                    savedDirLightColor = trackedDirLight.color;
                    savedDirLightIntensity = trackedDirLight.intensity;
                }
                if (cam != null)
                {
                    savedCamBg = cam.backgroundColor;
                    hasSavedCamBg = true;
                }
                atmosphereApplied = true;
            }

            float breath = 0.5f + 0.5f * Mathf.Sin(animClock * 0.55f);
            float baseDensity = Mathf.Lerp(0.0065f, 0.0085f, breath);
            Color targetFog = NightFogColor;
            Color targetBg = NightBgColor;
            appliedFireAtm01 = Mathf.Clamp01(shaderFire01);
            if (fireActive)
            {
                Color emberCol = Color.Lerp(FireFogColor, FireHotFogColor, Mathf.Clamp01((fireStress01 - 0.35f) / 0.65f));
                targetFog = Color.Lerp(NightFogColor, emberCol, appliedFireAtm01);
                targetBg = Color.Lerp(NightBgColor, FireBgColor, appliedFireAtm01);
                // Keep air crisp during inferno (unlike muddy heavy fog) so rich carpets, stairs & fluid flames pop cleanly!
                baseDensity = Mathf.Lerp(baseDensity, 0.0036f, appliedFireAtm01);
            }

            appliedFogColor = targetFog;
            appliedFogDensity = baseDensity;
            appliedCamBg = targetBg;

            ApplyAtmosphereIfActive();
        }

        static Light FindActiveDirectionalLight()
        {
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l != null && l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                    return l;
            }
            return null;
        }

        static void RestoreAtmosphere()
        {
            if (!atmosphereApplied) return;
            atmosphereApplied = false;
            appliedFireAtm01 = 0f;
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
                trackedDirLight = null;
            }
            if (hasSavedCamBg)
            {
                var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
                if (cam != null) cam.backgroundColor = savedCamBg;
                hasSavedCamBg = false;
            }
            if (MapSky.Current != null)
            {
                MapSky.Current.ReapplyLighting();
                MapSky.Current.ReapplyBackdropToCamera();
            }
        }

        static void CacheMansionRenderersIfNeeded()
        {
            var mw = MapWorld.Current != null ? MapWorld.Current : UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            Transform mansionTr = mw != null && mw.ZonesExtra != null ? mw.ZonesExtra.Find(MapWorld.MansionZone) : null;
            if (mansionTr == null) return;
            if (mansionRenderersCached && cachedMansionRoot == mansionTr) return;
            mansionWindowRends.Clear();
            mansionChandelierRends.Clear();
            mansionPlasterRends.Clear();
            cachedMansionRoot = mansionTr;

            var rends = mansionTr.GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int i = 0; i < rends.Length; i++)
            {
                var r = rends[i];
                if (r == null) continue;
                string n = r.gameObject.name;
                if (n == "m_mansion_chandelier_bulbs")
                {
                    mansionChandelierRends.Add(r);
                }
                else if (n != "m_mansion_occ_north_c_glass"
                    && (n.EndsWith("_glass")
                        || (r.sharedMaterial != null
                            && (r.sharedMaterial.name.Contains("WindowGlass") || r.sharedMaterial.name.Contains("DoorGlass")))))
                {
                    mansionWindowRends.Add(r);
                }
                else if (n.Contains("_plaster") || n.Contains("_trim"))
                {
                    mansionPlasterRends.Add(r);
                }
            }
            mansionRenderersCached = true;
        }

        static void UpdateMansionFireMaterialOverrides(float shaderFire01)
        {
            float f = Mathf.Clamp01(shaderFire01);
            if (f <= 0.005f)
            {
                if (mansionFireOverridesApplied)
                    ClearMansionFireMaterialOverrides();
                return;
            }

            CacheMansionRenderersIfNeeded();
            if (!mansionRenderersCached) return;

            propBlock ??= new MaterialPropertyBlock();
            float flicker = 0.88f + 0.08f * Mathf.Sin(animClock * 9.3f) + 0.04f * Mathf.Cos(animClock * 17.7f);

            // 1. Flanking windows & glazed doors ignite into deep volcanic crimson-orange glow (identical to Movie 1/2!).
            Color winBase = Color.Lerp(new Color(0.14f, 0.18f, 0.26f, 1f), new Color(0.38f, 0.11f, 0.03f, 1f), f);
            Color winEm = Color.Lerp(new Color(0.04f, 0.06f, 0.12f, 1f), new Color(0.84f * flicker, 0.24f * flicker, 0.045f * flicker, 1f), f);
            for (int i = 0; i < mansionWindowRends.Count; i++)
            {
                var r = mansionWindowRends[i];
                if (r == null) continue;
                propBlock.Clear();
                propBlock.SetColor(TohnoMansionVisualAssets.IdBaseColor, winBase);
                propBlock.SetColor(IdEmissionColor, winEm);
                r.SetPropertyBlock(propBlock);
            }

            // 2. Chandelier bulbs catch warm antique candle-ember fire gleam instead of dull dead grey.
            Color bulbBase = Color.Lerp(new Color(0.24f, 0.26f, 0.30f, 1f), new Color(0.40f, 0.29f, 0.16f, 1f), f);
            Color bulbEm = Color.Lerp(new Color(0.06f, 0.07f, 0.10f, 1f), new Color(0.36f * flicker, 0.22f * flicker, 0.08f * flicker, 1f), f);
            for (int i = 0; i < mansionChandelierRends.Count; i++)
            {
                var r = mansionChandelierRends[i];
                if (r == null) continue;
                propBlock.Clear();
                propBlock.SetColor(TohnoMansionVisualAssets.IdBaseColor, bulbBase);
                propBlock.SetColor(IdEmissionColor, bulbEm);
                r.SetPropertyBlock(propBlock);
            }

            // 3. Smoke-warmed plaster walls catch flickering orange firelight richly instead of cold grey.
            Color plasterBase = Color.Lerp(new Color(0.76f, 0.74f, 0.70f, 1f), new Color(0.44f, 0.34f, 0.29f, 1f), f);
            for (int i = 0; i < mansionPlasterRends.Count; i++)
            {
                var r = mansionPlasterRends[i];
                if (r == null) continue;
                propBlock.Clear();
                propBlock.SetColor(TohnoMansionVisualAssets.IdBaseColor, plasterBase);
                r.SetPropertyBlock(propBlock);
            }

            mansionFireOverridesApplied = true;
        }

        static void ClearMansionFireMaterialOverrides()
        {
            if (!mansionFireOverridesApplied) return;
            for (int i = 0; i < mansionWindowRends.Count; i++)
                if (mansionWindowRends[i] != null) mansionWindowRends[i].SetPropertyBlock(null);
            for (int i = 0; i < mansionChandelierRends.Count; i++)
                if (mansionChandelierRends[i] != null) mansionChandelierRends[i].SetPropertyBlock(null);
            for (int i = 0; i < mansionPlasterRends.Count; i++)
                if (mansionPlasterRends[i] != null) mansionPlasterRends[i].SetPropertyBlock(null);
            mansionFireOverridesApplied = false;
        }

        static void UpdateMistSheets(float shaderFire01)
        {
            float gust = 0.92f + 0.14f * Mathf.Sin(animClock * 0.68f);
            float fireTintT = Mathf.Clamp01(shaderFire01);
            // Evaporate muddy floor mist inside lit rooms as the fire roars (preserving Phase 1 nocturnal mist cleanly,
            // while keeping Phase 2 air crystal-clear & high-contrast like Movie 1/2!).
            float floorFade = Mathf.Lerp(1.0f, 0.12f, fireTintT);
            float highFade = Mathf.Lerp(1.0f, 0.42f, fireTintT);

            UpdateMistSheetMat(TohnoMansionVisualAssets.MistSheetMat1F, fireTintT, gust, baseOpacity: 0.20f * floorFade, scrollScale: 1.0f);
            UpdateMistSheetMat(TohnoMansionVisualAssets.MistSheetMat2F, fireTintT, gust, baseOpacity: 0.18f * floorFade, scrollScale: 1.20f);
            UpdateMistSheetMat(TohnoMansionVisualAssets.MistSheetMatHighA, fireTintT, gust, baseOpacity: 0.10f * highFade, scrollScale: 0.85f);
            UpdateMistSheetMat(TohnoMansionVisualAssets.MistSheetMatHighB, fireTintT, gust, baseOpacity: 0.08f * highFade, scrollScale: 0.56f);
        }

        static void UpdateMistSheetMat(Material mat, float fireTintT, float gust, float baseOpacity, float scrollScale)
        {
            if (mat == null) return;
            if (TohnoMansionVisualAssets.MistUsesBlizzardVeil)
            {
                mat.SetColor(TohnoMansionVisualAssets.IdLitColor, Color.Lerp(TohnoMansionVisualAssets.MistNightLit, TohnoMansionVisualAssets.MistFireLit, fireTintT));
                mat.SetColor(TohnoMansionVisualAssets.IdLitRibbonColor, Color.Lerp(TohnoMansionVisualAssets.MistNightRibbon, TohnoMansionVisualAssets.MistFireRibbon, fireTintT));
                mat.SetColor(TohnoMansionVisualAssets.IdShroudColor, Color.Lerp(TohnoMansionVisualAssets.MistNightShroud, TohnoMansionVisualAssets.MistFireShroud, fireTintT));
                mat.SetColor(TohnoMansionVisualAssets.IdShroudRibbonColor, Color.Lerp(TohnoMansionVisualAssets.MistNightShroudRibbon, TohnoMansionVisualAssets.MistFireShroudRibbon, fireTintT));
                mat.SetFloat(TohnoMansionVisualAssets.IdOpacity, baseOpacity * Mathf.Lerp(1.0f, 1.18f, fireTintT));
                mat.SetFloat(TohnoMansionVisualAssets.IdWindScroll, mistScroll * scrollScale);
                mat.SetFloat(TohnoMansionVisualAssets.IdGustIntensity, gust);
            }
            else
            {
                Color c = Color.Lerp(TohnoMansionVisualAssets.MistNightLit, TohnoMansionVisualAssets.MistFireLit, fireTintT);
                c.a = baseOpacity * 0.65f;
                mat.SetColor(TohnoMansionVisualAssets.IdColor, c);
                if (mat.HasProperty(TohnoMansionVisualAssets.IdBaseColor)) mat.SetColor(TohnoMansionVisualAssets.IdBaseColor, c);
                mat.mainTextureOffset = new Vector2(mistScroll * 0.015f * scrollScale, mistScroll * 0.008f * scrollScale);
            }
        }

        internal static bool TryGetSafeArrowPath(out Num.Vector2 origin, out System.Collections.Generic.IReadOnlyList<Num.Vector2> path)
        {
            if (safeArrowGo != null && safeArrowGo.activeSelf && safeArrowPath.Count > 0)
            {
                origin = safeArrowLastRenderedOrigin;
                path = safeArrowPath;
                return true;
            }
            origin = default;
            path = null;
            return false;
        }

        static void ResetSafeArrowPathState()
        {
            safeArrowPath.Clear();
            safeArrowLastNav = null;
            safeArrowLastPathTime = -10f;
            safeArrowHasYaw = false;
        }

        static void UpdateSafeZoneArrow(
            MapNavGrid nav, TohnoMansionEventState ev, Num.Vector2 ownSim, Vector3 ownWorld, bool hasAliveOwn, float distToSafeSim, float stepDt)
        {
            if (safeArrowGo == null) return;
            bool show = ev.FireActive && hasAliveOwn && distToSafeSim > ArrowHideCenterDistSim;
            if (safeArrowGo.activeSelf != show) safeArrowGo.SetActive(show);
            if (!show)
            {
                ResetSafeArrowPathState();
                return;
            }

            // Route specifically along the walkable Mansion nav path (doors, corridors, staircases) instead of crow-flies.
            safeArrowLastRenderedOrigin = ownSim;
            var activeNav = nav != null && nav.IsLoaded ? nav : null;
            if (activeNav != null)
            {
                bool goalMoved = Num.Vector2.DistanceSquared(ev.SafeZoneCenter, safeArrowLastGoal) > 16f;
                float movedSq = Num.Vector2.DistanceSquared(ownSim, safeArrowLastOrigin);
                bool needRecompute = !ReferenceEquals(activeNav, safeArrowLastNav)
                    || safeArrowPath.Count == 0
                    || goalMoved
                    || movedSq >= ArrowPathRecomputeDistSq
                    || (animClock - safeArrowLastPathTime >= ArrowPathRecomputeInterval && movedSq > 4f);
                if (needRecompute)
                {
                    safeArrowPathfinder ??= new NavPathfinder();
                    if (!ReferenceEquals(activeNav, safeArrowLastNav))
                        safeArrowPathfinder.Warmup(activeNav.MansionSubGrid ?? activeNav);
                    safeArrowPathfinder.TryComputeGuidePath(activeNav, ownSim, ev.SafeZoneCenter, safeArrowPath);
                    safeArrowLastNav = activeNav;
                    safeArrowLastOrigin = ownSim;
                    safeArrowLastGoal = ev.SafeZoneCenter;
                    safeArrowLastPathTime = animClock;
                }
            }
            else if (safeArrowPath.Count > 0)
            {
                safeArrowPath.Clear();
                safeArrowLastNav = null;
            }

            Num.Vector2 guideDirSim = NavPathfinder.SampleGuideDirection(activeNav, ownSim, ev.SafeZoneCenter, safeArrowPath);
            float targetYawDeg = Mathf.Atan2(guideDirSim.X, guideDirSim.Y) * Mathf.Rad2Deg;
            if (!safeArrowHasYaw)
            {
                safeArrowYawDeg = targetYawDeg;
                safeArrowHasYaw = true;
            }
            else if (stepDt > 0f)
            {
                float blend = 1f - Mathf.Exp(-ArrowYawSmoothRate * stepDt);
                safeArrowYawDeg = Mathf.LerpAngle(safeArrowYawDeg, targetYawDeg, blend);
            }

            float yawRad = safeArrowYawDeg * Mathf.Deg2Rad;
            Vector3 dirWorld = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));

            bool urgent = distToSafeSim > ev.SafeZoneRadius || distToSafeSim > (ev.SafeZoneRadius - ArrowEdgeWarnDistSim);
            float pulse = 0.5f + 0.5f * Mathf.Sin(animClock * (urgent ? 8.2f : 3.0f));
            float bob = urgent ? pulse * 0.20f : pulse * 0.07f;
            float orbit = ArrowOrbitMeters + bob;

            Vector3 arrowPos = ownWorld + dirWorld * orbit;
            float arrowGroundY = WorldScale.GroundY(arrowPos.x, arrowPos.z);
            float stairRise = arrowGroundY - ownWorld.y;
            bool onStairSlope = Mathf.Abs(stairRise) <= 1.65f;
            arrowPos.y = (onStairSlope ? arrowGroundY : ownWorld.y) + 0.54f;

            Vector3 lookDir = dirWorld;
            if (onStairSlope && Mathf.Abs(stairRise) > 0.12f)
                lookDir = new Vector3(dirWorld.x * orbit, stairRise * 0.75f, dirWorld.z * orbit).normalized;

            safeArrowGo.transform.SetPositionAndRotation(arrowPos, Quaternion.LookRotation(lookDir, Vector3.up));
            float scale = urgent ? Mathf.Lerp(1.24f, 1.44f, pulse) : 1.04f;
            safeArrowGo.transform.localScale = new Vector3(scale, scale, scale);

            // Gothic dark-iron-bronze rim + glowing amber-gold crystal core (reads sharply against both dark fog & fire).
            Color rimColor = urgent
                ? Color.Lerp(new Color(0.46f, 0.16f, 0.07f, 0.96f), new Color(0.76f, 0.30f, 0.10f, 0.98f), pulse)
                : new Color(0.24f, 0.17f, 0.13f, 0.88f);
            Color coreColor = urgent
                ? Color.Lerp(new Color(1.00f, 0.72f, 0.22f, 0.96f), new Color(1.00f, 0.96f, 0.68f, 1.00f), pulse)
                : new Color(0.96f, 0.76f, 0.34f, 0.72f + 0.12f * pulse);
            Color glowColor = urgent
                ? new Color(1.00f, 0.52f, 0.12f, 0.34f + 0.22f * pulse)
                : new Color(0.95f, 0.72f, 0.30f, 0.16f + 0.06f * pulse);

            ApplyBlockColor(safeArrowRenderer, rimColor);
            ApplyBlockColor(safeArrowCoreRenderer, coreColor);
            ApplyBlockColor(safeArrowGlowRenderer, glowColor);
        }

        static void UpdateBeacons(TohnoMansionEventState ev, Unit ownUnit)
        {
            int ownTeam = ownUnit != null ? ownUnit.Team : -1;
            int ownId = ownUnit != null ? ownUnit.Id : -1;
            bool fowActive = FogOfWarView.IsActive && ownUnit != null;
            float alertDistSq = TohnoMansionEventState.BeaconEnemyAlertRadius * TohnoMansionEventState.BeaconEnemyAlertRadius;

            bool showAllyReveal = false;
            Vector3 allyRevealPos = default;
            float allyRevealAlpha = 0f;

            for (int i = 0; i < TohnoMansionEventState.BeaconCount; i++)
            {
                var rig = beaconRigs[i];
                var b = ev.Beacons[i];
                if (rig == null || rig.Root == null) continue;

                bool inSight = !fowActive || (FogOfWarView.TrySampleSimPointVisible(b.Position, out bool v, ownTeam) && v);
                bool flaring = b.Lit && b.LitElapsed < TohnoMansionEventState.BeaconEnemyFlareDuration;
                bool withinAlert = ownUnit == null || Num.Vector2.DistanceSquared(ownUnit.Position, b.Position) <= alertDistSq;
                bool showFlare = flaring && (inSight || withinAlert);
                bool showStand = b.Lit ? (inSight || showFlare) : inSight;

                if (rig.Root.activeSelf != showStand)
                    rig.Root.SetActive(showStand);

                if (showStand)
                {
                    Vector3 bWorld = WorldScale.ToWorld(b.Position);
                    rig.Root.transform.position = bWorld;
                    if (rig.CandleVisualRoot != null && rig.CandleVisualRoot.activeSelf != inSight)
                        rig.CandleVisualRoot.SetActive(inSight);

                    float flicker = 0.88f
                        + 0.08f * Mathf.Sin(animClock * 13.7f + i * 2.3f)
                        + 0.04f * Mathf.Sin(animClock * 27.1f + i * 1.1f);

                    bool burnedOut = b.Lit && b.LitElapsed >= TohnoMansionEventState.BeaconBuffDuration;
                    float buffFade = b.Lit
                        ? 1f - Mathf.Clamp01((b.LitElapsed - TohnoMansionEventState.BeaconEnemyFlareDuration)
                            / Mathf.Max(0.1f, TohnoMansionEventState.BeaconBuffDuration - TohnoMansionEventState.BeaconEnemyFlareDuration))
                        : 1f;

                    Color flameTint;
                    Color haloCol;
                    Color mirrorCol;
                    float flameBaseScale;
                    float lightIntensity;
                    float lightRange;
                    if (!b.Lit)
                    {
                        flameTint = new Color(1.00f, 0.88f, 0.56f, 0.96f);
                        haloCol = new Color(1.00f, 0.72f, 0.30f, 0.32f * flicker);
                        mirrorCol = new Color(0.76f, 0.84f, 0.94f, 1f);
                        flameBaseScale = 1.00f;
                        lightIntensity = 2.6f * flicker;
                        lightRange = 5.8f;
                    }
                    else if (flaring)
                    {
                        float flareU = Mathf.Clamp01(b.LitElapsed / TohnoMansionEventState.BeaconEnemyFlareDuration);
                        float peak = 1f - flareU * 0.35f;
                        flameTint = new Color(1.00f, 0.97f, 0.76f, 1.00f);
                        haloCol = new Color(1.00f, 0.84f, 0.38f, 0.68f * peak);
                        mirrorCol = new Color(1.00f, 0.94f, 0.72f, 1f);
                        flameBaseScale = 1.62f * peak;
                        lightIntensity = 6.8f * peak * flicker;
                        lightRange = 12.2f;
                    }
                    else if (!burnedOut)
                    {
                        flameTint = Color.Lerp(new Color(0.90f, 0.36f, 0.12f, 0.72f), new Color(1.00f, 0.84f, 0.42f, 0.96f), buffFade);
                        haloCol = new Color(1.00f, 0.62f, 0.22f, (0.14f + 0.32f * buffFade) * flicker);
                        mirrorCol = Color.Lerp(new Color(0.38f, 0.40f, 0.46f, 1f), new Color(0.88f, 0.82f, 0.64f, 1f), buffFade);
                        flameBaseScale = Mathf.Lerp(0.58f, 1.05f, buffFade);
                        lightIntensity = Mathf.Lerp(0.80f, 3.2f, buffFade) * flicker;
                        lightRange = Mathf.Lerp(3.4f, 6.8f, buffFade);
                    }
                    else
                    {
                        float emberPulse = 0.55f + 0.45f * Mathf.Sin(animClock * 4.1f + i * 1.9f);
                        flameTint = new Color(0.72f, 0.18f, 0.06f, 0.46f * emberPulse);
                        haloCol = new Color(0.68f, 0.18f, 0.06f, 0.10f * emberPulse);
                        mirrorCol = new Color(0.28f, 0.30f, 0.36f, 1f);
                        flameBaseScale = 0.34f * emberPulse;
                        lightIntensity = 0.32f * emberPulse;
                        lightRange = 2.4f;
                    }

                    // 3 individual dancing teardrop candle flames seated atop the 3 wax candles.
                    if (rig.CandleFlames != null)
                    {
                        for (int c = 0; c < rig.CandleFlames.Length; c++)
                        {
                            var fmr = rig.CandleFlames[c];
                            if (fmr == null) continue;
                            float ph = animClock * (11.5f + c * 2.4f) + i * 2.7f + c * 1.9f;
                            float hFlicker = 0.88f + 0.18f * Mathf.Sin(ph) + 0.08f * Mathf.Cos(ph * 2.1f);
                            float wScale = (c == 1 ? 1.14f : 0.94f) * flameBaseScale;
                            float hScale = (c == 1 ? 1.24f : 1.00f) * flameBaseScale * hFlicker;
                            float swayZ = Mathf.Sin(ph * 0.72f) * 6.5f;
                            float swayX = Mathf.Cos(ph * 0.58f) * 4.2f;
                            fmr.transform.localRotation = Quaternion.Euler(swayX, 0f, swayZ);
                            fmr.transform.localScale = new Vector3(wScale, hScale, wScale);
                            ApplyBlockColor(fmr, flameTint);
                        }
                    }

                    if (rig.FlameHaloRenderer != null)
                    {
                        float haloScale = flaring ? 3.2f : (burnedOut ? 0.75f : 1.75f * flicker);
                        rig.FlameHaloRenderer.transform.localScale = Vector3.one * haloScale;
                        var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
                        if (cam != null)
                            rig.FlameHaloRenderer.transform.rotation = cam.transform.rotation;
                        ApplyBlockColor(rig.FlameHaloRenderer, haloCol);
                    }
                    ApplyBlockColor(rig.MirrorRenderer, mirrorCol);

                    if (rig.TriggerRingRenderer != null)
                    {
                        bool showTrig = !b.Lit && inSight;
                        if (rig.TriggerRingRenderer.gameObject.activeSelf != showTrig)
                            rig.TriggerRingRenderer.gameObject.SetActive(showTrig);
                        if (showTrig)
                        {
                            float trigPulse = 0.5f + 0.5f * Mathf.Sin(animClock * 2.8f + i * 1.4f);
                            float diam = TohnoMansionEventState.BeaconTriggerRadius * WorldScale.MetersPerUnit * 2f;
                            rig.TriggerRingRenderer.transform.localScale = new Vector3(diam, 1f, diam);
                            rig.TriggerRingRenderer.transform.localRotation = Quaternion.Euler(0f, animClock * 8f + i * 45f, 0f);
                            ApplyBlockColor(rig.TriggerRingRenderer, new Color(0.96f, 0.78f, 0.42f, 0.22f + 0.14f * trigPulse));
                        }
                    }
                    if (rig.CandleLight != null)
                    {
                        rig.CandleLight.enabled = lightIntensity > 0.05f;
                        rig.CandleLight.intensity = lightIntensity;
                        rig.CandleLight.range = lightRange;
                        rig.CandleLight.color = burnedOut
                            ? new Color(0.95f, 0.32f, 0.10f)
                            : new Color(1.00f, 0.78f, 0.42f);
                    }

                    // Dual-layer soft volumetric golden mirror flare + thin expanding chime ring (visible through fog within 2200 u).
                    if (rig.FlareRoot != null)
                    {
                        if (rig.FlareRoot.activeSelf != showFlare)
                            rig.FlareRoot.SetActive(showFlare);
                        if (showFlare)
                        {
                            float u = Mathf.Clamp01(b.LitElapsed / TohnoMansionEventState.BeaconEnemyFlareDuration);
                            float env = ViewRuntimeUtils.SmoothRange01(0f, 0.08f, u) * (1f - ViewRuntimeUtils.SmoothRange01(0.45f, 1f, u));
                            if (rig.FlareBeamCoreRenderer != null)
                            {
                                float width = Mathf.Lerp(0.92f, 0.34f, u);
                                rig.FlareBeamCoreRenderer.transform.localScale = new Vector3(width, BeaconFlareHeightM, width);
                                rig.FlareBeamCoreRenderer.transform.localRotation = Quaternion.Euler(0f, animClock * 34f + i * 90f, 0f);
                                ApplyBlockColor(rig.FlareBeamCoreRenderer, new Color(1.00f, 0.92f, 0.56f, 0.58f * env));
                            }
                            if (rig.FlareBeamVeilRenderer != null)
                            {
                                float width = Mathf.Lerp(2.35f, 1.05f, u);
                                rig.FlareBeamVeilRenderer.transform.localScale = new Vector3(width, BeaconFlareHeightM * 0.90f, width);
                                rig.FlareBeamVeilRenderer.transform.localRotation = Quaternion.Euler(0f, -animClock * 18f + i * 60f, 0f);
                                ApplyBlockColor(rig.FlareBeamVeilRenderer, new Color(1.00f, 0.74f, 0.30f, 0.26f * env));
                            }
                            if (rig.FlareRingRenderer != null)
                            {
                                float ringDiam = Mathf.Lerp(2.2f, 14.5f, ViewRuntimeUtils.EaseOutQuad(u));
                                rig.FlareRingRenderer.transform.localScale = new Vector3(ringDiam, 1f, ringDiam);
                                ApplyBlockColor(rig.FlareRingRenderer, new Color(1.00f, 0.80f, 0.38f, 0.68f * (1f - u)));
                            }
                        }
                    }
                }

                // Activator's ethereal silver-cyan ghostly glimpse of nearest alive ally (visible through fog).
                if (ownId >= 0 && b.Lit && b.LitByUnitId == ownId
                    && b.LitElapsed < TohnoMansionEventState.BeaconAllyRevealDuration
                    && b.RevealedAllyId >= 0)
                {
                    float u = Mathf.Clamp01(b.LitElapsed / TohnoMansionEventState.BeaconAllyRevealDuration);
                    float a = ViewRuntimeUtils.SmoothRange01(0f, 0.12f, u) * (1f - ViewRuntimeUtils.SmoothRange01(0.55f, 1f, u));
                    if (a > allyRevealAlpha)
                    {
                        showAllyReveal = true;
                        allyRevealPos = WorldScale.ToWorld(b.RevealedAllyPos);
                        allyRevealAlpha = a;
                    }
                }
            }

            if (allyRevealRoot != null)
            {
                if (allyRevealRoot.activeSelf != showAllyReveal)
                    allyRevealRoot.SetActive(showAllyReveal);
                if (showAllyReveal)
                {
                    allyRevealRoot.transform.position = allyRevealPos;
                    float pulse = 0.88f + 0.12f * Mathf.Sin(animClock * 7.5f);
                    if (allyRevealBeamRenderer != null)
                    {
                        allyRevealBeamRenderer.transform.localRotation = Quaternion.Euler(0f, -animClock * 26f, 0f);
                        allyRevealBeamRenderer.transform.localScale = new Vector3(1.15f * pulse, 7.6f, 1.15f * pulse);
                        ApplyBlockColor(allyRevealBeamRenderer, new Color(0.56f, 0.86f, 1.00f, 0.34f * allyRevealAlpha));
                    }
                    if (allyRevealCoreRenderer != null)
                    {
                        allyRevealCoreRenderer.transform.localRotation = Quaternion.Euler(0f, animClock * 28f, 0f);
                        allyRevealCoreRenderer.transform.localScale = new Vector3(1.15f, 1.05f * pulse, 1.15f);
                        ApplyBlockColor(allyRevealCoreRenderer, new Color(0.68f, 0.92f, 1.00f, 0.56f * allyRevealAlpha * pulse));
                    }
                    if (allyRevealRingRenderer != null)
                    {
                        float ringDiam = 2.2f + 2.6f * (1f - allyRevealAlpha);
                        allyRevealRingRenderer.transform.localScale = new Vector3(ringDiam, 1f, ringDiam);
                        ApplyBlockColor(allyRevealRingRenderer, new Color(0.62f, 0.90f, 1.00f, 0.62f * allyRevealAlpha));
                    }
                }
            }
        }

        static void ApplyBlockColor(MeshRenderer renderer, Color color)
        {
            if (renderer == null) return;
            propBlock ??= new MaterialPropertyBlock();
            propBlock.Clear();
            propBlock.SetColor(TohnoMansionVisualAssets.IdColor, color);
            propBlock.SetColor(TohnoMansionVisualAssets.IdBaseColor, color);
            renderer.SetPropertyBlock(propBlock);
        }

        static void ConsumeMansionEvents(Simulation world, Unit ownUnit)
        {
            if (!ReferenceEquals(world, lastEventWorld))
            {
                lastEventWorld = world;
                lastSeenEventId = 0u;
            }

            var events = world.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.Id <= lastSeenEventId) continue;
                lastSeenEventId = ev.Id;
                if (ev.Kind != SimEventKind.MansionCue) continue;

                switch (ev.SecondaryId)
                {
                    case TohnoMansionEventState.CueDoorOpen:
                    {
                        var pos = WorldScale.ToWorld(ev.Position);
                        float pitch = 0.92f + ((ev.Id * 37u) % 17u) * 0.01f;
                        PlaySpatialOneShot(TohnoMansionVisualAssets.DoorCreakClip, pos, volume: 0.64f, pitch: pitch, minDist: 6f, maxDist: 28f);
                        break;
                    }
                    case TohnoMansionEventState.CuePhantomDoorSlam:
                    {
                        var pos = WorldScale.ToWorld(ev.Position);
                        float pitch = 0.86f + ((ev.Id * 53u) % 19u) * 0.01f;
                        PlaySpatialOneShot(TohnoMansionVisualAssets.DoorSlamClip, pos, volume: 0.82f, pitch: pitch, minDist: 8f, maxDist: 34f);
                        TohnoMansionDoorController.TriggerPhantomSlamVisual(ev.AbilityIndex);
                        break;
                    }
                    case TohnoMansionEventState.CueBeaconLit:
                    {
                        float alertSq = TohnoMansionEventState.BeaconEnemyAlertRadius * TohnoMansionEventState.BeaconEnemyAlertRadius;
                        bool inRange = ownUnit == null
                            || ev.UnitId == ownUnit.Id
                            || Num.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= alertSq;
                        if (inRange)
                        {
                            var pos = WorldScale.ToWorld(ev.Position);
                            PlaySpatialOneShot(TohnoMansionVisualAssets.BeaconChimeClip, pos, volume: 0.92f, pitch: 1.0f, minDist: 10f, maxDist: 26f);
                        }
                        break;
                    }
                    case TohnoMansionEventState.CueFireStarted:
                    {
                        fireSurgeTimer = 3.2f;
                        Play2DCue(TohnoMansionVisualAssets.ClockBellClip, volume: 0.80f, pitch: 0.88f, lowPassCutoff: 0f);
                        GameHud.TriggerScreenFlash(new Color(0.95f, 0.32f, 0.06f, 0.28f), new Color(0.24f, 0.04f, 0.01f, 0f), 0.58f);
                        FollowCamera.Shake(5.5f, 0.45f);
                        break;
                    }
                    case TohnoMansionEventState.CueAllyDistantDeath:
                    {
                        if (ownUnit != null && ev.AbilityIndex == ownUnit.Team && ev.UnitId != ownUnit.Id)
                        {
                            bool seen = FogOfWarView.TrySampleSimPointVisible(ev.Position, out bool v, ownUnit.Team) && v;
                            if (!seen)
                                Play2DCue(TohnoMansionVisualAssets.ClockBellClip, volume: 0.56f, pitch: 0.72f, lowPassCutoff: 520f);
                        }
                        break;
                    }
                }
            }
        }

        static void PlaySpatialOneShot(AudioClip clip, Vector3 worldPos, float volume, float pitch, float minDist, float maxDist)
        {
            if (clip == null || !Application.isPlaying || spatialPool == null || spatialPool.Length == 0) return;

            SpatialVoice chosen = null;
            for (int i = 0; i < spatialPool.Length; i++)
            {
                if (spatialPool[i]?.Source != null && !spatialPool[i].Source.isPlaying)
                {
                    chosen = spatialPool[i];
                    break;
                }
            }
            if (chosen == null)
            {
                chosen = spatialPool[nextSpatialVoice % spatialPool.Length];
                nextSpatialVoice++;
            }
            if (chosen?.Source == null) return;

            chosen.Transform.position = worldPos;
            chosen.BaseVolume = volume;
            chosen.BasePitch = pitch;
            chosen.Source.clip = clip;
            chosen.Source.minDistance = minDist;
            chosen.Source.maxDistance = maxDist;
            chosen.Source.pitch = pitch;

            bool muffled = ViewClock.EvaluateMansionSourceMuffle(worldPos, out float muffleGain, out float cutoffHz);
            if (chosen.LowPass != null)
            {
                chosen.LowPass.cutoffFrequency = cutoffHz;
                chosen.LowPass.enabled = muffled;
            }
            chosen.Source.volume = volume * GameSettings.Current.SfxVolume * (muffled ? muffleGain : 1f);
            chosen.Source.Play();
        }

        static void Play2DCue(AudioClip clip, float volume, float pitch, float lowPassCutoff)
        {
            if (clip == null || !Application.isPlaying || cue2dSource == null) return;
            if (cue2dLowPass != null)
            {
                bool useLp = lowPassCutoff > 20f;
                cue2dLowPass.enabled = useLp;
                if (useLp) cue2dLowPass.cutoffFrequency = lowPassCutoff;
            }
            cue2dSource.pitch = pitch;
            cue2dSource.PlayOneShot(clip, volume * GameSettings.Current.SfxVolume);
        }

        static void UpdateAmbientAudio(bool fireActive, float preFire01, float fireStress01, float dt, bool paused)
        {
            if (!Application.isPlaying || paused) return;

            float sfx = GameSettings.Current.SfxVolume;
            ambientAudioFade = Mathf.MoveTowards(ambientAudioFade, 1f, dt * 1.4f);
            float targetFire = fireActive
                ? Mathf.Lerp(0.45f, 1.0f, fireStress01) + (fireSurgeTimer > 0f ? 0.25f : 0f)
                : preFire01 * 0.34f;
            fireAudioFade = Mathf.MoveTowards(fireAudioFade, Mathf.Clamp01(targetFire), dt * (fireActive ? 1.8f : 1.4f));

            DriveLoopSource(droneSource, sfx * 0.16f * ambientAudioFade * Mathf.Lerp(1f, 0.72f, fireAudioFade), 0.94f);
            DriveLoopSource(windSource, sfx * 0.10f * ambientAudioFade * Mathf.Lerp(1f, 0.55f, fireAudioFade), 0.98f);
            DriveLoopSource(fireSource, sfx * 0.34f * fireAudioFade, Mathf.Lerp(0.88f, 1.08f, fireStress01));
        }

        static void DriveLoopSource(AudioSource src, float volume, float pitch)
        {
            if (src == null || src.clip == null) return;
            src.volume = volume;
            src.pitch = pitch;
            if (volume > 0.002f)
            {
                if (!src.isPlaying) src.Play();
            }
            else if (src.isPlaying)
            {
                src.Stop();
            }
        }

        static void UpdateSpatialVoices(bool paused)
        {
            if (spatialPool == null || !Application.isPlaying) return;
            float sfx = GameSettings.Current.SfxVolume;
            for (int i = 0; i < spatialPool.Length; i++)
            {
                var v = spatialPool[i];
                if (v?.Source == null || !v.Source.isPlaying) continue;
                if (paused) continue;
                bool muffled = ViewClock.EvaluateMansionSourceMuffle(v.Transform.position, out float gain, out float cutoffHz);
                v.Source.volume = v.BaseVolume * sfx * (muffled ? gain : 1f);
                if (v.LowPass != null)
                {
                    v.LowPass.cutoffFrequency = cutoffHz;
                    v.LowPass.enabled = muffled;
                }
            }
        }

        static void UpdateEventBgm(float dt, bool paused)
        {
            if (!Application.isPlaying) return;
            if (!GameSettings.Current.MusicEnabled)
            {
                StopEventBgmImmediate();
                return;
            }
            if (!bgmClipLoaded)
            {
                bgmClipLoaded = true;
                bgmClip = Resources.Load<AudioClip>(MansionBgmPath);
            }
            if (bgmSource == null || bgmClip == null) return;
            if (bgmSource.clip != bgmClip) bgmSource.clip = bgmClip;

            if (paused)
            {
                if (bgmSource.isPlaying)
                {
                    bgmSource.Pause();
                    bgmPaused = true;
                }
                return;
            }

            bool previewing = GameAudioManager.Instance != null
                && (GameAudioManager.Instance.PreviewActive || GameAudioManager.Instance.PreviewLoading);
            float stepDt = dt > 0f ? dt : Time.unscaledDeltaTime;

            if (previewing)
            {
                bgmDucked = true;
                if (bgmSource.isPlaying)
                {
                    bgmFade = Mathf.Max(0f, bgmFade - stepDt / MansionBgmDuckFadeSeconds);
                    bgmSource.volume = GameSettings.Current.MusicVolume * MansionBgmVolume * ViewClock.EnvironmentMusicScale * bgmFade;
                    if (bgmFade <= 0.001f)
                    {
                        bgmSource.Pause();
                        bgmPaused = true;
                    }
                }
                return;
            }

            bool resumingFromDuck = bgmDucked;
            bgmDucked = false;
            if (bgmPaused)
            {
                bgmPaused = false;
                bgmSource.UnPause();
            }
            else if (!bgmSource.isPlaying)
            {
                bgmSource.time = 0f;
                bgmFade = 0f;
                bgmSource.Play();
            }

            float fadeSeconds = resumingFromDuck ? MansionBgmResumeFadeSeconds : MansionBgmFadeInSeconds;
            bgmFade = Mathf.Min(1f, bgmFade + stepDt / fadeSeconds);
            bgmSource.volume = GameSettings.Current.MusicVolume * MansionBgmVolume * ViewClock.EnvironmentMusicScale * bgmFade;
        }

        static void StopEventBgmImmediate()
        {
            bgmEventActive = false;
            bgmFade = 0f;
            bgmDucked = false;
            if (bgmSource != null && (bgmSource.isPlaying || bgmPaused))
                bgmSource.Stop();
            bgmPaused = false;
        }

        static void StopAmbientAudioImmediate()
        {
            ambientAudioFade = 0f;
            fireAudioFade = 0f;
            FadeLoopSource(droneSource, 0f);
            FadeLoopSource(windSource, 0f);
            FadeLoopSource(fireSource, 0f);
            StopEventBgmImmediate();
        }

        static void FadeOutAmbientAudio(float dt, bool paused)
        {
            if (!Application.isPlaying) return;
            FadeOutEventBgm(dt, paused);
            if (paused) return;
            if (ambientAudioFade <= 0f && fireAudioFade <= 0f) return;

            ambientAudioFade = dt > 0f ? Mathf.MoveTowards(ambientAudioFade, 0f, dt * 3.0f) : 0f;
            fireAudioFade = dt > 0f ? Mathf.MoveTowards(fireAudioFade, 0f, dt * 3.0f) : 0f;
            float sfx = GameSettings.Current.SfxVolume;

            FadeLoopSource(droneSource, sfx * 0.16f * ambientAudioFade);
            FadeLoopSource(windSource, sfx * 0.10f * ambientAudioFade);
            FadeLoopSource(fireSource, sfx * 0.34f * fireAudioFade);
        }

        static void FadeOutEventBgm(float dt, bool paused)
        {
            if (bgmSource == null) return;
            bgmDucked = false;
            if (!GameSettings.Current.MusicEnabled)
            {
                StopEventBgmImmediate();
                return;
            }
            if (paused)
            {
                if (bgmSource.isPlaying)
                {
                    bgmSource.Pause();
                    bgmPaused = true;
                }
                return;
            }
            if (bgmPaused)
            {
                bgmPaused = false;
                if (bgmFade > 0.001f) bgmSource.UnPause();
                else bgmSource.Stop();
            }
            if (bgmSource.isPlaying && bgmFade > 0f)
            {
                float stepDt = dt > 0f ? dt : Time.unscaledDeltaTime;
                bgmFade = Mathf.Max(0f, bgmFade - stepDt / MansionBgmFadeOutSeconds);
                bgmSource.volume = GameSettings.Current.MusicVolume * MansionBgmVolume * ViewClock.EnvironmentMusicScale * bgmFade;
                if (bgmFade <= 0.001f)
                {
                    bgmSource.Stop();
                    bgmFade = 0f;
                }
            }
        }

        static void FadeLoopSource(AudioSource src, float vol)
        {
            if (src == null) return;
            src.volume = vol;
            if (vol <= 0.001f && src.isPlaying) src.Stop();
        }

        static void SyncPauseState(bool paused)
        {
            UnitViews.PauseSource(droneSource, paused);
            UnitViews.PauseSource(windSource, paused);
            UnitViews.PauseSource(fireSource, paused);
            UnitViews.PauseSource(cue2dSource, paused);
            if (spatialPool != null)
            {
                for (int i = 0; i < spatialPool.Length; i++)
                    UnitViews.PauseSource(spatialPool[i]?.Source, paused);
            }
        }

        static void EnsureBuilt()
        {
            if (root != null) return;

#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif

            TohnoMansionVisualAssets.EnsureLoaded();

            root = new GameObject("TohnoMansionEventRoot") { hideFlags = HideFlags.DontSave };
            abandonedAtm ??= new TohnoVoidAbandonedAtmosphere();
            abandonedDressings ??= new TohnoVoidDressingsView();
            fireView ??= new TohnoMansionFireView();

            float s = WorldScale.MetersPerUnit;
            Vector3 mansionCenter = new Vector3(
                MapNavGrid.MansionCenter.X * s,
                MapNavGrid.MansionGroundHeight * s,
                MapNavGrid.MansionCenter.Y * s);

            // 1. Floor-hugging mist inside visible rooms (1F/2F, zero shroud so walls never outline in true FoW)
            //    + twin elevated parallax mist sheets floating ABOVE all 9.18 m walls across the opaque true FoW void!
            SpawnMistSheet("MansionMistSheet1F", mansionCenter + Vector3.up * 0.16f, TohnoMansionVisualAssets.MistSheetMat1F);
            SpawnMistSheet("MansionMistSheet2F",
                new Vector3(mansionCenter.x, MapNavGrid.MansionUpperHeight * s + 0.26f, mansionCenter.z), TohnoMansionVisualAssets.MistSheetMat2F);
            SpawnMistSheet("MansionMistSheetHighA",
                new Vector3(mansionCenter.x, MapNavGrid.MansionUpperHeight * s + 3.70f, mansionCenter.z), TohnoMansionVisualAssets.MistSheetMatHighA);
            SpawnMistSheet("MansionMistSheetHighB",
                new Vector3(mansionCenter.x, MapNavGrid.MansionUpperHeight * s + 4.85f, mansionCenter.z), TohnoMansionVisualAssets.MistSheetMatHighB);

            // 2. Fluid-simulated burning mansion inferno (Valve FumeFX cores/flames/smoke/bloom/ash/sparks + 4 dynamic firelights).
            fireView.EnsureBuilt(root.transform);

            // 4. Diegetic 3D Gothic Safe-Zone Compass Pointer (dark iron-bronze rim + glowing amber core + warm underglow).
            safeArrowGo = new GameObject("MansionSafeZoneArrow") { hideFlags = HideFlags.DontSave };
            safeArrowGo.transform.SetParent(root.transform, false);
            safeArrowRenderer = SpawnChildMesh("ArrowRim", safeArrowGo.transform, TohnoMansionVisualAssets.SafeArrowMesh, TohnoMansionVisualAssets.SafeArrowMat, Vector3.zero);
            safeArrowCoreRenderer = SpawnChildMesh("ArrowCore", safeArrowGo.transform, TohnoMansionVisualAssets.SafeArrowCoreMesh, TohnoMansionVisualAssets.SafeArrowCoreMat, new Vector3(0f, 0.036f, 0.055f));
            safeArrowGlowRenderer = SpawnChildMesh("ArrowGlow", safeArrowGo.transform, ViewRuntimeUtils.GetUnitQuadXZ(), TohnoMansionVisualAssets.AdditiveGlowMat, new Vector3(0f, -0.04f, 0.12f));
            safeArrowGlowRenderer.transform.localScale = new Vector3(1.55f, 1f, 1.95f);
            safeArrowGo.SetActive(false);

            // 5. Three Gothic Arched-Mirror 3-Flame Candelabra Beacons + Activator's Ethereal Ally Reveal Wisp.
            for (int i = 0; i < TohnoMansionEventState.BeaconCount; i++)
                beaconRigs[i] = BuildBeaconRig(root.transform, i);
            BuildAllyRevealRig(root.transform);

            // 6. Audio host (ambient loops + 2D cue source + 8 pooled 3D FoW-muffled voices).
            BuildAudioHost();

            root.SetActive(false);
        }

        static void BuildAudioHost()
        {
            audioHost = new GameObject("TohnoMansionEventAudio") { hideFlags = HideFlags.DontSave };
            droneSource = CreateLoopSource(audioHost, TohnoMansionVisualAssets.DroneClip, priority: 90);
            windSource = CreateLoopSource(audioHost, TohnoMansionVisualAssets.WindClip, priority: 92);
            fireSource = CreateLoopSource(audioHost, TohnoMansionVisualAssets.FireRoarClip, priority: 72);
            if (!bgmClipLoaded)
            {
                bgmClipLoaded = true;
                bgmClip = Resources.Load<AudioClip>(MansionBgmPath);
            }
            bgmSource = CreateLoopSource(audioHost, bgmClip, priority: 32);
            bgmSource.ignoreListenerPause = true;

            var cueGo = new GameObject("MansionCue2D") { hideFlags = HideFlags.DontSave };
            cueGo.transform.SetParent(audioHost.transform, false);
            cue2dSource = cueGo.AddComponent<AudioSource>();
            cue2dSource.playOnAwake = false;
            cue2dSource.spatialBlend = 0f;
            cue2dSource.priority = 48;
            cue2dLowPass = cueGo.AddComponent<AudioLowPassFilter>();
            cue2dLowPass.cutoffFrequency = 22000f;
            cue2dLowPass.enabled = false;

            spatialPool = new SpatialVoice[SpatialVoiceCount];
            for (int i = 0; i < SpatialVoiceCount; i++)
            {
                var vg = new GameObject($"MansionSpatial_{i}") { hideFlags = HideFlags.DontSave };
                vg.transform.SetParent(audioHost.transform, false);
                var src = vg.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.dopplerLevel = 0f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.priority = 110;
                var lp = vg.AddComponent<AudioLowPassFilter>();
                lp.cutoffFrequency = 22000f;
                lp.lowpassResonanceQ = 1.15f;
                lp.enabled = false;
                spatialPool[i] = new SpatialVoice { Host = vg, Transform = vg.transform, Source = src, LowPass = lp };
            }
        }

        static AudioSource CreateLoopSource(GameObject host, AudioClip clip, int priority)
        {
            var src = host.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.priority = priority;
            return src;
        }

        static void SpawnMistSheet(string name, Vector3 pos, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(root.transform, false);
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = TohnoMansionVisualAssets.MistSheetMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        static MeshRenderer SpawnChildMesh(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        static BeaconRig BuildBeaconRig(Transform parent, int index)
        {
            var r = new GameObject($"MansionBeacon_{index}") { hideFlags = HideFlags.DontSave };
            r.transform.SetParent(parent, false);
            var stand = new GameObject("Candelabrum") { hideFlags = HideFlags.DontSave };
            stand.transform.SetParent(r.transform, false);

            SpawnChildMesh("IronStand", stand.transform, TohnoMansionVisualAssets.BeaconIronMesh, TohnoMansionVisualAssets.BeaconIronMat, Vector3.zero);
            SpawnChildMesh("WaxCandles", stand.transform, TohnoMansionVisualAssets.BeaconCandleMesh, TohnoMansionVisualAssets.BeaconCandleMat, Vector3.zero);
            // Arched antique silver mirror plate sits cleanly inside the lancet-arch bronze frame (sill at y = 1.09, z = +0.200)
            // facing -Z toward the player's top-down camera with the 3 candles glowing directly in front of the mirror!
            var mirrorMr = SpawnChildMesh("SilverMirror", stand.transform, TohnoMansionVisualAssets.BeaconMirrorMesh, TohnoMansionVisualAssets.BeaconMirrorMat, new Vector3(0f, 1.09f, 0.200f));

            var flames = new MeshRenderer[CandleFlameLocalPos.Length];
            for (int c = 0; c < CandleFlameLocalPos.Length; c++)
                flames[c] = SpawnChildMesh($"CandleFlame_{c}", stand.transform, TohnoMansionVisualAssets.CandleFlameMesh, TohnoMansionVisualAssets.CandleFlameMat, CandleFlameLocalPos[c]);

            var haloMr = SpawnChildMesh("FlameHalo", stand.transform, ViewRuntimeUtils.GetUnitQuadXY(), TohnoMansionVisualAssets.AdditiveGlowMat, new Vector3(0f, 1.94f, 0f));
            var trigMr = SpawnChildMesh("TriggerRing", r.transform, ViewRuntimeUtils.GetUnitQuadXZ(), TohnoMansionVisualAssets.RuneRingMat, new Vector3(0f, 0.06f, 0f));

            var flareGo = new GameObject("Flare") { hideFlags = HideFlags.DontSave };
            flareGo.transform.SetParent(r.transform, false);
            var flareCoreMr = SpawnChildMesh("FlareBeamCore", flareGo.transform, TohnoMansionVisualAssets.VerticalBeamMesh, TohnoMansionVisualAssets.VerticalBeamMat, new Vector3(0f, 0.18f, 0f));
            var flareVeilMr = SpawnChildMesh("FlareBeamVeil", flareGo.transform, TohnoMansionVisualAssets.VerticalBeamMesh, TohnoMansionVisualAssets.VerticalBeamMat, new Vector3(0f, 0.18f, 0f));
            var flareRingMr = SpawnChildMesh("FlareRing", flareGo.transform, ViewRuntimeUtils.GetUnitQuadXZ(), TohnoMansionVisualAssets.AlphaRingMat, new Vector3(0f, 0.14f, 0f));
            flareGo.SetActive(false);

            var lightGo = new GameObject("CandleLight") { hideFlags = HideFlags.DontSave };
            lightGo.transform.SetParent(r.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.08f, 0.08f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 6.0f;
            light.intensity = 2.6f;
            light.color = new Color(1.00f, 0.78f, 0.42f);
            light.shadows = LightShadows.None;

            r.SetActive(false);
            return new BeaconRig
            {
                Root = r,
                CandleVisualRoot = stand,
                MirrorRenderer = mirrorMr,
                CandleFlames = flames,
                FlameHaloRenderer = haloMr,
                TriggerRingRenderer = trigMr,
                FlareRoot = flareGo,
                FlareBeamCoreRenderer = flareCoreMr,
                FlareBeamVeilRenderer = flareVeilMr,
                FlareRingRenderer = flareRingMr,
                CandleLight = light,
            };
        }

        static void BuildAllyRevealRig(Transform parent)
        {
            allyRevealRoot = new GameObject("MansionBeaconAllyReveal") { hideFlags = HideFlags.DontSave };
            allyRevealRoot.transform.SetParent(parent, false);
            allyRevealBeamRenderer = SpawnChildMesh("AllyBeam", allyRevealRoot.transform, TohnoMansionVisualAssets.VerticalBeamMesh, TohnoMansionVisualAssets.VerticalBeamMat, new Vector3(0f, 0.12f, 0f));
            allyRevealCoreRenderer = SpawnChildMesh("AllySilhouetteWisp", allyRevealRoot.transform, TohnoMansionVisualAssets.SpectralWispMesh, TohnoMansionVisualAssets.VerticalBeamMat, Vector3.zero);
            allyRevealRingRenderer = SpawnChildMesh("AllyPulseRing", allyRevealRoot.transform, ViewRuntimeUtils.GetUnitQuadXZ(), TohnoMansionVisualAssets.AlphaRingMat, new Vector3(0f, 0.10f, 0f));
            allyRevealRoot.SetActive(false);
        }
    }
}
