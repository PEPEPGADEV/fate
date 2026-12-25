using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Renders Master Len's isolated 1v1 snowstorm arena (<see cref="MapNavGrid.ZoneSnow"/>):
    /// an expansive snow-covered winter ground (flat walkable clearing transitioning smoothly into
    /// natural outer snowdrifts, framed by snow-dusted boulders and winter pines without artificial
    /// barrier walls), multi-layer FoW-aware scrolling blizzard veil + laminar snow particles (zero
    /// floor clipping, zero jumping streaks, zero glowing orbs), and immersive stereo blizzard audio
    /// that drowns out combat and UI sounds via <see cref="ViewClock.StepEnvironmentMuffle"/>.
    /// </summary>
    internal static class LenSnowArenaView
    {
        const float OuterDiskRadiusM = 78.0f;
        const int RimBoulderCount = 56;
        const int OuterBoulderCount = 24;
        const int InnerPineCount = 42;
        const int OuterPineCount = 32;

        static readonly Color SnowFogColor = new Color(0.55f, 0.65f, 0.77f, 1.0f);
        static readonly Color SnowBgColor = new Color(0.49f, 0.60f, 0.73f, 1.0f);
        static readonly Vector2 WindDirXZ = new Vector2(-0.88f, -0.47f).normalized;
        static readonly Vector2 WindPerpXZ = new Vector2(-WindDirXZ.y, WindDirXZ.x);

        static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
        static readonly int IdLitColor = Shader.PropertyToID("_LitColor");
        static readonly int IdLitRibbonColor = Shader.PropertyToID("_LitRibbonColor");
        static readonly int IdShroudColor = Shader.PropertyToID("_ShroudColor");
        static readonly int IdShroudRibbonColor = Shader.PropertyToID("_ShroudRibbonColor");
        static readonly int IdOpacity = Shader.PropertyToID("_Opacity");
        static readonly int IdShroudOpacityScale = Shader.PropertyToID("_ShroudOpacityScale");
        static readonly int IdWindDir = Shader.PropertyToID("_WindDir");
        static readonly int IdWindScroll = Shader.PropertyToID("_WindScroll");
        static readonly int IdGustIntensity = Shader.PropertyToID("_GustIntensity");
        static readonly int IdFlowParams = Shader.PropertyToID("_FlowParams");
        static readonly int IdEdgeFade = Shader.PropertyToID("_EdgeFade");
        static readonly int IdSharpness = Shader.PropertyToID("_Sharpness");
        static readonly int IdGrazingFade = Shader.PropertyToID("_GrazingFade");
        static readonly int IdGroundY = Shader.PropertyToID("_GroundY");
        static readonly int IdGroundFadeStart = Shader.PropertyToID("_GroundFadeStart");
        static readonly int IdGroundFadeHeight = Shader.PropertyToID("_GroundFadeHeight");
        static readonly int IdCameraNearFade = Shader.PropertyToID("_CameraNearFade");
        static readonly int IdFowDimColor = Shader.PropertyToID("_FowDimColor");
        static readonly int IdFowMinAlpha = Shader.PropertyToID("_FowMinAlpha");

        static GameObject root;
        static GameObject audioHost;
        static Mesh snowDiskMesh;
        static Mesh boulderMesh;
        static Mesh pineMesh;
        static Mesh spindriftMesh;
        static Mesh mistVeilMesh;
        static Texture2D snowAlbedoTex;
        static Texture2D snowNormalTex;
        static Texture2D boulderTex;
        static Texture2D pineTex;
        static Texture2D grainTex;
        static Texture2D flakeAtlasTex;
        static Texture2D blizzardNoiseTex;
        static Material snowGroundMat;
        static Material boulderMat;
        static Material pineMat;
        static Material grainMat;
        static Material flakeMat;
        static Material spindriftMat;
        static Material mistVeilMat;
        static ParticleSystem nearSnowPs;
        static ParticleSystem midSnowPs;
        static ParticleSystem fineSquallPs;
        static Transform floorKillPlane;
        static AudioClip blizzardWindClip;
        static AudioSource blizzardWindAudio;
        static float stormTime;
        static float windScroll;
        static float windAudioFade;
        static Vector3 lastEmitterFocus;
        static bool hasEmitterFocus;
        static int activeSlot = -1;

        static bool snowAtmosphereApplied;
        static bool savedFogEnabled;
        static FogMode savedFogMode;
        static Color savedFogColor;
        static float savedFogDensity;
        static Color savedCamBg;
        static bool hasSavedCamBg;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        internal const int PrewarmStageCount = 3;

        internal static void PrewarmAssetsStage(int stage)
        {
            switch (stage)
            {
                case 0:
                    EnsureSnowGroundTextures();
                    break;
                case 1:
                    EnsureSecondaryTexturesAndAudio();
                    break;
                case 2:
                {
                    bool wasBuilt = root != null;
                    EnsureBuilt();
                    if (!wasBuilt && root != null)
                    {
                        root.SetActive(false);
                        activeSlot = -1;
                    }
                    VfxPlayer.EnqueueMaterialWarmup(snowGroundMat);
                    VfxPlayer.EnqueueMaterialWarmup(boulderMat);
                    VfxPlayer.EnqueueMaterialWarmup(pineMat);
                    VfxPlayer.EnqueueMaterialWarmup(grainMat);
                    VfxPlayer.EnqueueMaterialWarmup(flakeMat);
                    VfxPlayer.EnqueueMaterialWarmup(spindriftMat);
                    VfxPlayer.EnqueueMaterialWarmup(mistVeilMat);
                    break;
                }
            }
        }

        internal static void PrewarmAssets()
        {
            for (int stage = 0; stage < PrewarmStageCount; stage++)
                PrewarmAssetsStage(stage);
        }

        internal static void Update(Simulation world, Unit ownUnit, bool active, float dt)
        {
            LenSnowTransitionFx.Step(dt);
            bool inSnow = false;
            int slot = 0;
            if (active)
            {
                if (MapWorld.Current != null)
                {
                    inSnow = MapWorld.Current.ShownZone == MapWorld.SnowZone;
                    if (inSnow) slot = MapWorld.Current.ShownSnowSlot;
                }
                else if (world != null && ownUnit != null && ownUnit.IsAlive)
                {
                    int unitSlot = MapNavGrid.SnowArenaSlotOf(ownUnit.Position.X, ownUnit.Position.Y);
                    if (world.Nav != null && world.Nav.IsLoaded)
                    {
                        inSnow = world.Nav.ZoneId(ownUnit.Position.X, ownUnit.Position.Y) == MapNavGrid.ZoneSnow;
                        if (inSnow && unitSlot >= 0) slot = unitSlot;
                    }
                    else if (unitSlot >= 0)
                    {
                        var slotCenter = MapNavGrid.SnowArenaCenterOf(unitSlot);
                        inSnow = Vector2.SqrMagnitude(new Vector2(
                            ownUnit.Position.X - slotCenter.X,
                            ownUnit.Position.Y - slotCenter.Y)) <= MapNavGrid.SnowArenaWalkRadius * MapNavGrid.SnowArenaWalkRadius;
                        if (inSnow) slot = unitSlot;
                    }
                }
            }

            bool paused = VfxPlayer.Paused;
            ViewClock.StepEnvironmentMuffle(inSnow, paused ? 0f : dt);

            if (!inSnow)
            {
                if (root != null && root.activeSelf) root.SetActive(false);
                hasEmitterFocus = false;
                activeSlot = -1;
                FadeOutBlizzardAudio(paused ? 0f : dt, paused);
                RestoreAtmosphere();
                return;
            }

            EnsureBuilt();
            if (root == null) return;
            Vector3 center = CenterWorld(slot);
            bool slotChanged = activeSlot != slot;
            if (slotChanged)
            {
                root.transform.position = center;
                activeSlot = slot;
            }
            bool justEntered = !root.activeSelf;
            if (justEntered) root.SetActive(true);

            bool emitterJumped = AlignSnowEmittersToCamera(Camera.main, center);
            if (justEntered || slotChanged || emitterJumped
                || (nearSnowPs != null && !nearSnowPs.isPlaying)
                || (midSnowPs != null && !midSnowPs.isPlaying)
                || (fineSquallPs != null && !fineSquallPs.isPlaying))
            {
                StartSnowSystem(nearSnowPs);
                StartSnowSystem(midSnowPs);
                StartSnowSystem(fineSquallPs);
            }

            // Smooth organic gust envelope (never jumps; drives monotonic UV scroll speed, fog density, and stereo wind).
            float gustWave = 0.5f
                + 0.32f * Mathf.Sin(stormTime * 0.72f)
                + 0.18f * Mathf.Sin(stormTime * 1.55f + 0.9f);
            float gust01 = Mathf.Clamp01(gustWave);
            if (!paused && dt > 0f)
            {
                stormTime += dt;
                // Monotonic scroll speed keeps scrolling snowdrift clouds silky smooth without jitter or reversal.
                windScroll += dt * Mathf.Lerp(8.0f, 11.2f, gust01);
            }

            UpdateBlizzardLayers(gust01, paused);
            ApplyAtmosphere(gust01);
            UpdateBlizzardAudio(gust01, paused ? 0f : dt, paused);
        }

        internal static void RelocateIfActive(int slot)
        {
            if (root == null || !root.activeSelf || activeSlot == slot) return;
            Vector3 center = CenterWorld(slot);
            root.transform.position = center;
            activeSlot = slot;
            AlignSnowEmittersToCamera(Camera.main, center);
            StartSnowSystem(nearSnowPs);
            StartSnowSystem(midSnowPs);
            StartSnowSystem(fineSquallPs);
        }

        internal static void OnZoneLeft()
        {
            if (root != null && root.activeSelf)
                root.SetActive(false);
            hasEmitterFocus = false;
            activeSlot = -1;
            RestoreAtmosphere();
        }

        internal static void HideAll()
        {
            LenSnowTransitionFx.ClearAll();
            ViewClock.ResetEnvironmentMuffle();
            if (root != null && root.activeSelf)
                root.SetActive(false);
            hasEmitterFocus = false;
            activeSlot = -1;
            windAudioFade = 0f;
            if (blizzardWindAudio != null && blizzardWindAudio.isPlaying) blizzardWindAudio.Stop();
            RestoreAtmosphere();
        }

        internal static void Dispose()
        {
            LenSnowTransitionFx.Dispose();
            ViewClock.ResetEnvironmentMuffle();
            RestoreAtmosphere();
            if (root != null)
            {
                if (Application.isPlaying) Object.Destroy(root);
                else Object.DestroyImmediate(root);
                root = null;
            }
            if (audioHost != null)
            {
                if (Application.isPlaying) Object.Destroy(audioHost);
                else Object.DestroyImmediate(audioHost);
                audioHost = null;
            }
            ViewRuntimeUtils.DestroySafe(ref snowDiskMesh);
            ViewRuntimeUtils.DestroySafe(ref boulderMesh);
            ViewRuntimeUtils.DestroySafe(ref pineMesh);
            ViewRuntimeUtils.DestroySafe(ref spindriftMesh);
            ViewRuntimeUtils.DestroySafe(ref mistVeilMesh);
            ViewRuntimeUtils.DestroySafe(ref snowAlbedoTex);
            ViewRuntimeUtils.DestroySafe(ref snowNormalTex);
            ViewRuntimeUtils.DestroySafe(ref boulderTex);
            ViewRuntimeUtils.DestroySafe(ref pineTex);
            ViewRuntimeUtils.DestroySafe(ref grainTex);
            ViewRuntimeUtils.DestroySafe(ref flakeAtlasTex);
            ViewRuntimeUtils.DestroySafe(ref blizzardNoiseTex);
            ViewRuntimeUtils.DestroySafe(ref snowGroundMat);
            ViewRuntimeUtils.DestroySafe(ref boulderMat);
            ViewRuntimeUtils.DestroySafe(ref pineMat);
            ViewRuntimeUtils.DestroySafe(ref grainMat);
            ViewRuntimeUtils.DestroySafe(ref flakeMat);
            ViewRuntimeUtils.DestroySafe(ref spindriftMat);
            ViewRuntimeUtils.DestroySafe(ref mistVeilMat);
            ViewRuntimeUtils.DestroySafe(ref blizzardWindClip);
            nearSnowPs = null;
            midSnowPs = null;
            fineSquallPs = null;
            floorKillPlane = null;
            blizzardWindAudio = null;
            stormTime = 0f;
            windScroll = 0f;
            windAudioFade = 0f;
            hasEmitterFocus = false;
            activeSlot = -1;
        }

        static Vector3 CenterWorld(int slot = 0)
        {
            float s = WorldScale.MetersPerUnit;
            var c = MapNavGrid.SnowArenaCenterOf(slot);
            return new Vector3(
                c.X * s,
                MapNavGrid.SnowArenaGroundHeight * s,
                c.Y * s);
        }

        static void StartSnowSystem(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Pre-simulate in world space at the already-aligned emitter position so the storm is full-density on frame 1.
            ps.Simulate(2.6f, withChildren: true, restart: true, fixedTimeStep: false);
            ps.Play(true);
        }

        static bool AlignSnowEmittersToCamera(Camera cam, Vector3 arenaCenter)
        {
            Vector3 focus = arenaCenter;
            Vector3 camPos = arenaCenter + new Vector3(0f, 19.5f, -13.5f);
            Vector3 camFwd = (arenaCenter - camPos).normalized;
            if (cam != null)
            {
                Vector3 candidatePos = cam.transform.position;
                float dx = candidatePos.x - arenaCenter.x;
                float dz = candidatePos.z - arenaCenter.z;
                // UnitViews (-50) runs before FollowCamera (-20), so on the first warp tick Camera.main may still be in Fuyuki.
                if (dx * dx + dz * dz <= 55f * 55f)
                {
                    camPos = candidatePos;
                    camFwd = cam.transform.forward;
                    if (camFwd.y < -0.10f)
                    {
                        float t = (arenaCenter.y - camPos.y) / camFwd.y;
                        t = Mathf.Clamp(t, 4f, 65f);
                        focus = camPos + camFwd * t;
                        focus.y = arenaCenter.y;
                    }
                }
            }
            // Shift spawn boxes slightly upwind so snow drifts smoothly across the full camera frustum.
            Vector3 upwind = new Vector3(-WindDirXZ.x, 0f, -WindDirXZ.y);
            if (nearSnowPs != null)
            {
                Vector3 nearPos = camPos + camFwd * 8.5f + upwind * 3.8f;
                nearPos.y = Mathf.Max(arenaCenter.y + 4.8f, nearPos.y);
                nearSnowPs.transform.position = nearPos;
            }
            if (midSnowPs != null)
                midSnowPs.transform.position = focus + upwind * 6.5f + Vector3.up * 7.8f;
            if (fineSquallPs != null)
                fineSquallPs.transform.position = focus + upwind * 7.5f + Vector3.up * 7.2f;

            bool jumped = !hasEmitterFocus || (focus - lastEmitterFocus).sqrMagnitude > 22f * 22f;
            lastEmitterFocus = focus;
            hasEmitterFocus = true;
            return jumped;
        }

        static void UpdateBlizzardLayers(float gust01, bool paused)
        {
            // Keep particle simulationSpeed strictly constant (1 or 0) so stretched particles never whip or stutter.
            float simSpeed = paused ? 0f : 1f;
            SetPsSpeed(nearSnowPs, simSpeed);
            SetPsSpeed(midSnowPs, simSpeed);
            SetPsSpeed(fineSquallPs, simSpeed);

            float gustIntensity = Mathf.Lerp(0.84f, 1.20f, gust01);
            UpdateVeilMaterial(spindriftMat, windScroll, gustIntensity);
            UpdateVeilMaterial(mistVeilMat, windScroll, gustIntensity);
        }

        static void UpdateVeilMaterial(Material mat, float scroll, float gustIntensity)
        {
            if (mat == null) return;
            mat.SetFloat(IdWindScroll, scroll);
            mat.SetFloat(IdGustIntensity, gustIntensity);
        }

        static void SetPsSpeed(ParticleSystem ps, float speed)
        {
            if (ps == null) return;
            var main = ps.main;
            if (!Mathf.Approximately(main.simulationSpeed, speed))
                main.simulationSpeed = speed;
        }

        static void UpdateBlizzardAudio(float gust01, float dt, bool paused)
        {
            if (blizzardWindAudio == null || blizzardWindClip == null) return;
            if (paused || !Application.isPlaying)
            {
                if (blizzardWindAudio.isPlaying) blizzardWindAudio.Pause();
                return;
            }
            // Swell in smoothly (~0.54 s S-curve) so Len's final R-R spoken syllable & mirror shatter lead cleanly into the gale.
            windAudioFade = dt > 0f ? Mathf.MoveTowards(windAudioFade, 1f, dt * 1.85f) : 1f;
            float fadeEase = windAudioFade * windAudioFade * (3f - 2f * windAudioFade);
            // Full-bodied stereo gale dominates the soundscape while ViewClock.EnvironmentMuffle ducks all other audio.
            float vol = GameSettings.Current.SfxVolume * Mathf.Lerp(0.50f, 0.68f, gust01) * fadeEase;
            blizzardWindAudio.volume = vol;
            blizzardWindAudio.pitch = Mathf.Lerp(0.95f, 1.07f, gust01);
            if (!blizzardWindAudio.isPlaying) blizzardWindAudio.Play();
        }

        static void FadeOutBlizzardAudio(float dt, bool paused)
        {
            if (blizzardWindAudio == null) return;
            if (paused || !Application.isPlaying)
            {
                if (blizzardWindAudio.isPlaying) blizzardWindAudio.Pause();
                return;
            }
            if (!blizzardWindAudio.isPlaying && windAudioFade <= 0f) return;
            windAudioFade = dt > 0f ? Mathf.MoveTowards(windAudioFade, 0f, dt * 4.2f) : 0f;
            if (windAudioFade <= 0.001f)
            {
                windAudioFade = 0f;
                blizzardWindAudio.volume = 0f;
                if (blizzardWindAudio.isPlaying) blizzardWindAudio.Stop();
            }
            else
            {
                float fadeEase = windAudioFade * windAudioFade * (3f - 2f * windAudioFade);
                blizzardWindAudio.volume = GameSettings.Current.SfxVolume * 0.56f * fadeEase;
            }
        }

        static void ApplyAtmosphere(float gust01)
        {
            if (FollowCamera.BlackBackdropActive) return;
            if (!snowAtmosphereApplied)
            {
                savedFogEnabled = RenderSettings.fog;
                savedFogMode = RenderSettings.fogMode;
                savedFogColor = RenderSettings.fogColor;
                savedFogDensity = RenderSettings.fogDensity;
                var cam = Camera.main;
                if (cam != null)
                {
                    savedCamBg = cam.backgroundColor;
                    hasSavedCamBg = true;
                }
                snowAtmosphereApplied = true;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = SnowFogColor;
            RenderSettings.fogDensity = Mathf.Lerp(0.023f, 0.029f, gust01);
            var mainCam = Camera.main;
            if (mainCam != null) mainCam.backgroundColor = SnowBgColor;
        }

        static void RestoreAtmosphere()
        {
            if (!snowAtmosphereApplied) return;
            snowAtmosphereApplied = false;
            if (MapSky.Current != null && !FollowCamera.BlackBackdropActive)
            {
                hasSavedCamBg = false;
                MapSky.Current.ReapplyBackdropToCamera();
                return;
            }
            RenderSettings.fog = savedFogEnabled;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
            if (hasSavedCamBg)
            {
                var cam = Camera.main;
                if (cam != null) cam.backgroundColor = savedCamBg;
                hasSavedCamBg = false;
            }
        }

        static void EnsureEditorReloadHook()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
#endif
        }

        static void EnsureSnowGroundTextures()
        {
            if (snowAlbedoTex != null && snowNormalTex != null) return;
            EnsureEditorReloadHook();
            ViewRuntimeUtils.DestroySafe(ref snowAlbedoTex);
            ViewRuntimeUtils.DestroySafe(ref snowNormalTex);
            BuildSnowGroundTextures(512, out snowAlbedoTex, out snowNormalTex);
        }

        static void EnsureSecondaryTexturesAndAudio()
        {
            EnsureEditorReloadHook();
            if (boulderTex == null) boulderTex = BuildSnowBoulderTexture(128);
            if (pineTex == null) pineTex = BuildSnowPineTexture(128);
            if (grainTex == null) grainTex = BuildSnowGrainTexture(64);
            if (flakeAtlasTex == null) flakeAtlasTex = BuildSnowflakeAtlasTexture(128);
            if (blizzardNoiseTex == null) blizzardNoiseTex = BuildBlizzardNoiseTexture(256);
            if (blizzardWindClip == null) blizzardWindClip = BuildBlizzardWindClip();
        }

        static void EnsureBuilt()
        {
            if (root != null) return;
            EnsureEditorReloadHook();
            Vector3 center = CenterWorld(0);
            float walkRM = MapNavGrid.SnowArenaWalkRadius * WorldScale.MetersPerUnit;

            root = new GameObject("LenSnowArenaRuntime") { hideFlags = HideFlags.DontSave };
            root.transform.position = center;
            activeSlot = 0;

            EnsureSnowGroundTextures();
            EnsureSecondaryTexturesAndAudio();

            var mapShader = Shader.Find("Fbt/Map/FuyukiBuilding") ?? Shader.Find("Universal Render Pipeline/Lit");
            if (mapShader != null)
            {
                snowGroundMat = new Material(mapShader) { name = "LenSnowGroundMat", hideFlags = HideFlags.DontSave };
                snowGroundMat.SetTexture("_BaseMap", snowAlbedoTex);
                snowGroundMat.SetTextureScale("_BaseMap", new Vector2(20f, 20f));
                snowGroundMat.SetColor("_BaseColor", new Color(0.84f, 0.90f, 0.96f, 1f));
                snowGroundMat.SetFloat("_Smoothness", 0.22f);
                snowGroundMat.SetFloat("_Metallic", 0.0f);
                if (snowGroundMat.HasProperty("_BumpMap"))
                {
                    snowGroundMat.SetTexture("_BumpMap", snowNormalTex);
                    snowGroundMat.SetFloat("_BumpScale", 0.85f);
                    snowGroundMat.EnableKeyword("_NORMALMAP");
                }
                if (snowGroundMat.HasProperty("_EmissionColor"))
                {
                    snowGroundMat.EnableKeyword("_EMISSION");
                    if (snowGroundMat.HasProperty("_EmissionMap"))
                        snowGroundMat.SetTexture("_EmissionMap", snowAlbedoTex);
                    // Overcast winter twilight bounce keeps the snowfield readable while letting bright airborne snow pop.
                    snowGroundMat.SetColor("_EmissionColor", new Color(0.22f, 0.29f, 0.38f, 1f));
                }

                boulderMat = new Material(mapShader) { name = "LenSnowBoulderMat", hideFlags = HideFlags.DontSave };
                boulderMat.SetTexture("_BaseMap", boulderTex);
                boulderMat.SetColor("_BaseColor", new Color(0.86f, 0.90f, 0.96f, 1f));
                boulderMat.SetFloat("_Smoothness", 0.16f);
                boulderMat.SetFloat("_Metallic", 0.0f);
                if (boulderMat.HasProperty("_EmissionColor"))
                {
                    boulderMat.EnableKeyword("_EMISSION");
                    if (boulderMat.HasProperty("_EmissionMap"))
                        boulderMat.SetTexture("_EmissionMap", boulderTex);
                    boulderMat.SetColor("_EmissionColor", new Color(0.11f, 0.14f, 0.19f, 1f));
                }

                pineMat = new Material(mapShader) { name = "LenSnowPineMat", hideFlags = HideFlags.DontSave };
                pineMat.SetTexture("_BaseMap", pineTex);
                pineMat.SetColor("_BaseColor", new Color(0.84f, 0.90f, 0.94f, 1f));
                pineMat.SetFloat("_Smoothness", 0.12f);
                pineMat.SetFloat("_Metallic", 0.0f);
                if (pineMat.HasProperty("_EmissionColor"))
                {
                    pineMat.EnableKeyword("_EMISSION");
                    if (pineMat.HasProperty("_EmissionMap"))
                        pineMat.SetTexture("_EmissionMap", pineTex);
                    pineMat.SetColor("_EmissionColor", new Color(0.09f, 0.13f, 0.17f, 1f));
                }
            }

            // 1. Expansive snow-covered ground: flat walkable clearing rising steeply into an impassable snowbank ridge.
            snowDiskMesh = BuildSnowDiskMesh(walkRM, OuterDiskRadiusM, rings: 36, segments: 96);
            var groundGo = new GameObject("SnowGround") { hideFlags = HideFlags.DontSave };
            groundGo.transform.SetParent(root.transform, false);
            groundGo.transform.localPosition = Vector3.zero;
            groundGo.AddComponent<MeshFilter>().sharedMesh = snowDiskMesh;
            var groundMr = groundGo.AddComponent<MeshRenderer>();
            groundMr.sharedMaterial = snowGroundMat;
            groundMr.shadowCastingMode = ShadowCastingMode.Off;
            groundMr.receiveShadows = true;

            // 2. Continuous interlocking ring of snow-capped cliff boulders along the exact walkable rim so players
            //    clearly see where the clearing ends without any artificial barrier wall, plus scattered outer outcrops.
            boulderMesh = BuildSnowBoulderMesh();
            if (boulderMat != null)
            {
                for (int i = 0; i < RimBoulderCount; i++)
                {
                    float h0 = Hash01((uint)(i * 73 + 11));
                    float h1 = Hash01((uint)(i * 151 + 29));
                    float h2 = Hash01((uint)(i * 211 + 47));
                    float h3 = Hash01((uint)(i * 97 + 5));
                    float step = (Mathf.PI * 2f) / RimBoulderCount;
                    float ang = i * step + (h0 - 0.5f) * step * 0.42f;
                    float stagger = (i & 1) == 0 ? 0.95f : 1.45f;
                    float dist = walkRM + stagger + h1 * 0.45f;
                    float groundY = SampleOuterDriftHeight(walkRM, OuterDiskRadiusM, dist, ang);
                    float sx = 1.15f + h2 * 0.95f;
                    float sy = 1.20f + h0 * 1.20f;
                    float sz = 1.05f + h3 * 0.85f;
                    SpawnBoulder($"SnowRimBoulder_{i}", center, ang, dist, groundY - 0.50f,
                        Quaternion.Euler((h1 - 0.5f) * 16f, h0 * 360f, (h2 - 0.5f) * 16f),
                        new Vector3(sx, sy, sz));
                }
                for (int i = 0; i < OuterBoulderCount; i++)
                {
                    float h0 = Hash01((uint)(i * 107 + 313));
                    float h1 = Hash01((uint)(i * 179 + 419));
                    float h2 = Hash01((uint)(i * 241 + 521));
                    float h3 = Hash01((uint)(i * 83 + 617));
                    float ang = (i / (float)OuterBoulderCount) * Mathf.PI * 2f + (h0 - 0.5f) * 0.28f;
                    float dist = walkRM + 2.4f + h1 * 8.5f;
                    float groundY = SampleOuterDriftHeight(walkRM, OuterDiskRadiusM, dist, ang);
                    SpawnBoulder($"SnowOuterBoulder_{i}", center, ang, dist, groundY - 0.35f,
                        Quaternion.Euler((h1 - 0.5f) * 18f, h0 * 360f, (h2 - 0.5f) * 18f),
                        new Vector3(1.15f + h2 * 1.65f, 0.95f + h0 * 1.45f, 1.10f + h3 * 1.55f));
                }
            }

            // 3. Dense 2-tier snow-laden winter pine forest ringing the rocky snowbank rim and fading into storm fog.
            pineMesh = BuildSnowPineMesh();
            if (pineMat != null)
            {
                for (int i = 0; i < InnerPineCount; i++)
                {
                    float h0 = Hash01((uint)(i * 131 + 17));
                    float h1 = Hash01((uint)(i * 193 + 61));
                    float h2 = Hash01((uint)(i * 263 + 89));
                    float step = (Mathf.PI * 2f) / InnerPineCount;
                    float ang = i * step + (h0 - 0.5f) * step * 0.55f;
                    float dist = walkRM + 2.35f + h1 * 2.95f;
                    float groundY = SampleOuterDriftHeight(walkRM, OuterDiskRadiusM, dist, ang);
                    float scale = 2.9f + h2 * 2.3f;
                    SpawnPine($"SnowRimPine_{i}", center, ang, dist, groundY - 0.40f, h0, h1, h2, scale);
                }
                for (int i = 0; i < OuterPineCount; i++)
                {
                    float h0 = Hash01((uint)(i * 157 + 701));
                    float h1 = Hash01((uint)(i * 227 + 809));
                    float h2 = Hash01((uint)(i * 293 + 911));
                    float ang = (i / (float)OuterPineCount) * Mathf.PI * 2f + (h0 - 0.5f) * 0.26f;
                    float dist = walkRM + 5.2f + h1 * 14.5f;
                    float groundY = SampleOuterDriftHeight(walkRM, OuterDiskRadiusM, dist, ang);
                    float scale = 3.5f + h2 * 2.9f;
                    SpawnPine($"SnowOuterPine_{i}", center, ang, dist, groundY - 0.40f, h0, h1, h2, scale);
                }
            }

            // 4. Two soft, billowing FoW-aware snow-mist layers (terrain-conforming ground spindrift + gentle airborne
            //    snow-powder clouds) that support the heavy 3D snowfall without turning into grey "fast air" stripes.
            var veilShader = Resources.Load<Shader>("LenBlizzardVeil") ?? Shader.Find("Fbt/LenBlizzardVeil");
            if (veilShader != null)
            {
                spindriftMat = CreateVeilMat(veilShader, "LenBlizzardSpindriftMat",
                    litColor: new Color(0.86f, 0.92f, 0.98f, 1f),
                    litRibbonColor: new Color(1.00f, 1.00f, 1.00f, 1f),
                    shroudColor: new Color(0.46f, 0.55f, 0.67f, 1f),
                    shroudRibbonColor: new Color(0.76f, 0.84f, 0.93f, 1f),
                    opacity: 0.26f, shroudOpacityScale: 0.92f,
                    flowParams: new Vector4(0.052f, 0.095f, 0.95f, 1.50f),
                    edgeFade: new Vector4(0.62f, 0.98f, 0.68f, 0.0f),
                    sharpness: new Vector4(0.32f, 0.82f, 0.95f, 0.10f),
                    grazingFade: 0f,
                    queueOffset: 8);
                spindriftMesh = BuildBlizzardVeilMesh(walkRM, walkRM + 14.0f, rings: 22, segments: 72, conformToTerrain: true, yOffset: 0.06f);
                SpawnVeilLayer("BlizzardSpindriftSheet", center, spindriftMesh, spindriftMat);

                mistVeilMat = CreateVeilMat(veilShader, "LenBlizzardMistVeilMat",
                    litColor: new Color(0.88f, 0.93f, 0.99f, 1f),
                    litRibbonColor: new Color(1.00f, 1.00f, 1.00f, 1f),
                    shroudColor: new Color(0.50f, 0.59f, 0.70f, 1f),
                    shroudRibbonColor: new Color(0.80f, 0.87f, 0.95f, 1f),
                    opacity: 0.17f, shroudOpacityScale: 1.00f,
                    flowParams: new Vector4(0.036f, 0.068f, 1.40f, 2.05f),
                    edgeFade: new Vector4(0.68f, 0.99f, 0.56f, 2.3f),
                    sharpness: new Vector4(0.38f, 0.86f, 1.15f, 0.08f),
                    grazingFade: 1f,
                    queueOffset: 9);
                mistVeilMesh = BuildBlizzardVeilMesh(walkRM, walkRM + 18.0f, rings: 12, segments: 64, conformToTerrain: false, yOffset: 3.40f);
                SpawnVeilLayer("BlizzardMistVeilSheet", center, mistVeilMesh, mistVeilMat);
            }

            // 5. Dense 3-depth camera-anchored 3D snowfall (foreground flakes near camera + dense mid-air tumbling
            //    snowflake storm + crisp laminar wind-driven snow squall). Alpha-blended matte flakes, FoW-balanced,
            //    camera-near fade, ground kill-plane + world-Y soft ground fade so nothing ever clips into the floor.
            var floorGo = new GameObject("BlizzardFloorKillPlane") { hideFlags = HideFlags.DontSave };
            floorGo.transform.SetParent(root.transform, false);
            floorGo.transform.localPosition = Vector3.up * 0.08f;
            floorGo.transform.localRotation = Quaternion.identity;
            floorKillPlane = floorGo.transform;

            var snowShader = Resources.Load<Shader>("LenBlizzardSnow")
                ?? Shader.Find("Fbt/LenBlizzardSnow")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (snowShader != null)
            {
                flakeMat = CreateSnowParticleMat(snowShader, flakeAtlasTex, "LenBlizzardFlakeMat", center.y,
                    baseColor: new Color(0.98f, 0.99f, 1.00f, 1.0f),
                    fowDimColor: new Color(0.84f, 0.90f, 0.97f, 1.0f),
                    fowMinAlpha: 0.84f, fadeStart: 0.25f, fadeHeight: 1.15f, camNearStart: 2.2f, camNearEnd: 5.0f);
                grainMat = CreateSnowParticleMat(snowShader, grainTex, "LenBlizzardGrainMat", center.y,
                    baseColor: new Color(0.97f, 0.99f, 1.00f, 1.0f),
                    fowDimColor: new Color(0.82f, 0.89f, 0.97f, 1.0f),
                    fowMinAlpha: 0.80f, fadeStart: 0.22f, fadeHeight: 1.05f, camNearStart: 2.0f, camNearEnd: 4.5f);
                nearSnowPs = BuildNearSnowSystem(root.transform, center, flakeMat);
                midSnowPs = BuildMidSnowSystem(root.transform, center, flakeMat, floorKillPlane);
                fineSquallPs = BuildFineSquallSystem(root.transform, center, grainMat, floorKillPlane);
                AlignSnowEmittersToCamera(Camera.main, center);
            }

            // 6. Seamless stereo procedural roaring winter gale audio (separate host so it can fade out cleanly
            //    after root hides, and remains unmuffled while ViewClock.EnvironmentMuffle ducks all other audio).
            if (blizzardWindClip == null) blizzardWindClip = BuildBlizzardWindClip();
            audioHost = new GameObject("LenBlizzardWindAudio") { hideFlags = HideFlags.DontSave };
            blizzardWindAudio = audioHost.AddComponent<AudioSource>();
            blizzardWindAudio.clip = blizzardWindClip;
            blizzardWindAudio.loop = true;
            blizzardWindAudio.playOnAwake = false;
            blizzardWindAudio.spatialBlend = 0f;
            blizzardWindAudio.volume = 0f;

            // Start inactive so the very first entry into ZoneSnow always triggers full emitter alignment + pre-simulated Play().
            root.SetActive(false);
        }

        static void SpawnVeilLayer(string name, Vector3 center, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        static void SpawnBoulder(string name, Vector3 center, float ang, float dist, float y, Quaternion rot, Vector3 scale)
        {
            var rock = new GameObject(name) { hideFlags = HideFlags.DontSave };
            rock.transform.SetParent(root.transform, false);
            rock.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, y, Mathf.Sin(ang) * dist);
            rock.transform.localRotation = rot;
            rock.transform.localScale = scale;
            rock.AddComponent<MeshFilter>().sharedMesh = boulderMesh;
            var mr = rock.AddComponent<MeshRenderer>();
            mr.sharedMaterial = boulderMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        static void SpawnPine(string name, Vector3 center, float ang, float dist, float y, float h0, float h1, float h2, float scale)
        {
            var tree = new GameObject(name) { hideFlags = HideFlags.DontSave };
            tree.transform.SetParent(root.transform, false);
            tree.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, y, Mathf.Sin(ang) * dist);
            tree.transform.localRotation = Quaternion.Euler((h1 - 0.5f) * 6f, h0 * 360f, (h2 - 0.5f) * 6f);
            tree.transform.localScale = new Vector3(scale * (0.88f + h0 * 0.28f), scale, scale * (0.88f + h1 * 0.28f));
            tree.AddComponent<MeshFilter>().sharedMesh = pineMesh;
            var mr = tree.AddComponent<MeshRenderer>();
            mr.sharedMaterial = pineMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        static float SampleOuterDriftHeight(float walkRM, float outerRM, float rad, float ang)
        {
            float start = walkRM + 0.05f;
            if (rad <= start) return 0f;
            // Steep natural snowbank embankment right at the walkable perimeter (0 -> ~2.6 m across 2.5 m).
            float rimT = Mathf.Clamp01((rad - start) / 2.6f);
            float rimSmooth = rimT * rimT * (3f - 2f * rimT);
            float rimWaves = 1.0f
                + 0.22f * Mathf.Sin(ang * 5f + 0.4f)
                + 0.15f * Mathf.Cos(ang * 9f - 0.9f)
                + 0.10f * Mathf.Sin(ang * 14f + rad * 0.35f);
            float outerT = Mathf.Clamp01((rad - (start + 2.2f)) / Mathf.Max(1f, outerRM - (start + 2.2f)));
            float outerSmooth = outerT * outerT * (3f - 2f * outerT);
            float outerHills = 2.4f + 1.25f * Mathf.Sin(ang * 3f + rad * 0.10f) + 0.75f * Mathf.Cos(ang * 6f - rad * 0.08f);
            return rimSmooth * (2.45f * rimWaves) + outerSmooth * outerHills;
        }

        static Material CreateVeilMat(
            Shader shader, string name, Color litColor, Color litRibbonColor, Color shroudColor, Color shroudRibbonColor,
            float opacity, float shroudOpacityScale, Vector4 flowParams, Vector4 edgeFade, Vector4 sharpness,
            float grazingFade, int queueOffset)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            m.SetTexture(IdNoiseTex, blizzardNoiseTex);
            m.SetColor(IdLitColor, litColor);
            m.SetColor(IdLitRibbonColor, litRibbonColor);
            m.SetColor(IdShroudColor, shroudColor);
            m.SetColor(IdShroudRibbonColor, shroudRibbonColor);
            m.SetFloat(IdOpacity, opacity);
            m.SetFloat(IdShroudOpacityScale, shroudOpacityScale);
            m.SetVector(IdWindDir, new Vector4(WindDirXZ.x, WindDirXZ.y, WindPerpXZ.x, WindPerpXZ.y));
            m.SetFloat(IdWindScroll, 0f);
            m.SetFloat(IdGustIntensity, 1f);
            m.SetVector(IdFlowParams, flowParams);
            m.SetVector(IdEdgeFade, edgeFade);
            m.SetVector(IdSharpness, sharpness);
            m.SetFloat(IdGrazingFade, grazingFade);
            m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            return m;
        }

        static Material CreateSnowParticleMat(
            Shader shader, Texture2D tex, string name, float groundY,
            Color baseColor, Color fowDimColor, float fowMinAlpha, float fadeStart, float fadeHeight,
            float camNearStart, float camNearEnd)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty(IdGroundY)) m.SetFloat(IdGroundY, groundY);
            if (m.HasProperty(IdGroundFadeStart)) m.SetFloat(IdGroundFadeStart, fadeStart);
            if (m.HasProperty(IdGroundFadeHeight)) m.SetFloat(IdGroundFadeHeight, fadeHeight);
            if (m.HasProperty(IdCameraNearFade)) m.SetVector(IdCameraNearFade, new Vector4(camNearStart, camNearEnd, 0f, 0f));
            if (m.HasProperty(IdFowDimColor)) m.SetColor(IdFowDimColor, fowDimColor);
            if (m.HasProperty(IdFowMinAlpha)) m.SetFloat(IdFowMinAlpha, fowMinAlpha);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)RenderQueue.Transparent + 12;
            return m;
        }

        static void ConfigureFlakeAtlasSheet(ParticleSystem ps)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            sheet.cycleCount = 1;
        }

        // Layer 1 (foreground): large natural tumbling snowflakes drifting across the camera lens (never touches ground).
        static ParticleSystem BuildNearSnowSystem(Transform parent, Vector3 center, Material mat)
        {
            var go = new GameObject("BlizzardNearSnow") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = center + new Vector3(0f, 11.5f, -5.5f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.30f, 2.00f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.072f, 0.165f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.96f, 1.00f, 0.62f),
                new Color(1.00f, 1.00f, 1.00f, 0.88f));
            main.maxParticles = 960;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 410f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(23f, 6.5f, 17f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(WindDirXZ.x * 14.5f, WindDirXZ.x * 10.2f);
            vel.y = new ParticleSystem.MinMaxCurve(-3.0f, -1.6f);
            vel.z = new ParticleSystem.MinMaxCurve(WindDirXZ.y * 14.5f, WindDirXZ.y * 10.2f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.65f;
            noise.frequency = 0.14f;
            noise.scrollSpeed = 0.24f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2.8f, 2.8f);

            ConfigureFlakeAtlasSheet(ps);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.90f, 0.95f, 1f), 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.92f, 0.16f),
                    new GradientAlphaKey(0.84f, 0.78f),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = grad;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = mat;
            ren.renderMode = ParticleSystemRenderMode.Billboard;
            ren.shadowCastingMode = ShadowCastingMode.Off;
            ren.receiveShadows = false;
            return ps;
        }

        // Layer 2 (main volume): heavy, dense tumbling snowstorm covering the entire gameplay camera frustum.
        static ParticleSystem BuildMidSnowSystem(Transform parent, Vector3 center, Material mat, Transform floorPlane)
        {
            var go = new GameObject("BlizzardMidSnow") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = center + new Vector3(-WindDirXZ.x * 6.5f, 7.8f, -WindDirXZ.y * 6.5f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.80f, 2.80f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.140f, 0.285f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.95f, 1.00f, 0.72f),
                new Color(1.00f, 1.00f, 1.00f, 0.96f));
            main.maxParticles = 4200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 1780f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(48f, 10.5f, 38f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(WindDirXZ.x * 16.5f, WindDirXZ.x * 11.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-3.8f, -2.2f);
            vel.z = new ParticleSystem.MinMaxCurve(WindDirXZ.y * 16.5f, WindDirXZ.y * 11.5f);

            // Gentle low-frequency billowing tumble (no sharp snapping) so flakes swirl organically like a real snowstorm.
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.88f;
            noise.frequency = 0.13f;
            noise.scrollSpeed = 0.25f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2.6f, 2.6f);

            ConfigureFlakeAtlasSheet(ps);

            if (floorPlane != null)
            {
                var coll = ps.collision;
                coll.enabled = true;
                coll.type = ParticleSystemCollisionType.Planes;
                coll.SetPlane(0, floorPlane);
                coll.bounce = 0f;
                coll.dampen = 1f;
                coll.lifetimeLoss = 1f;
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.88f, 0.94f, 1f), 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.14f),
                    new GradientAlphaKey(0.86f, 0.80f),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = grad;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = mat;
            ren.renderMode = ParticleSystemRenderMode.Billboard;
            ren.shadowCastingMode = ShadowCastingMode.Off;
            ren.receiveShadows = false;
            return ps;
        }

        // Layer 3 (driven sleet squall): crisp laminar diagonal snow grains (ZERO curl noise on Stretch -> silky smooth).
        static ParticleSystem BuildFineSquallSystem(Transform parent, Vector3 center, Material mat, Transform floorPlane)
        {
            var go = new GameObject("BlizzardFineSquall") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = center + new Vector3(-WindDirXZ.x * 7.5f, 7.2f, -WindDirXZ.y * 7.5f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.35f, 2.15f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.072f, 0.145f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.95f, 1.00f, 0.68f),
                new Color(1.00f, 1.00f, 1.00f, 0.92f));
            main.maxParticles = 3600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 1650f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(48f, 11.0f, 38f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(WindDirXZ.x * 20.5f, WindDirXZ.x * 15.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-4.6f, -3.0f);
            vel.z = new ParticleSystem.MinMaxCurve(WindDirXZ.y * 20.5f, WindDirXZ.y * 15.5f);

            var noise = ps.noise;
            noise.enabled = false;

            if (floorPlane != null)
            {
                var coll = ps.collision;
                coll.enabled = true;
                coll.type = ParticleSystemCollisionType.Planes;
                coll.SetPlane(0, floorPlane);
                coll.bounce = 0f;
                coll.dampen = 1f;
                coll.lifetimeLoss = 1f;
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.92f, 0.96f, 1f), 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.92f, 0.16f),
                    new GradientAlphaKey(0.84f, 0.78f),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = grad;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = mat;
            ren.renderMode = ParticleSystemRenderMode.Stretch;
            ren.velocityScale = 0.017f;
            ren.lengthScale = 1.85f;
            ren.shadowCastingMode = ShadowCastingMode.Off;
            ren.receiveShadows = false;
            return ps;
        }

        // Builds a horizontal or terrain-conforming disk mesh for scrolling blizzard veil / ground spindrift layers.
        // UV.x stores normalized radial distance [0..1] for smooth radial fading; UV.y stores angle [0..1].
        static Mesh BuildBlizzardVeilMesh(float walkRM, float outerRM, int rings, int segments, bool conformToTerrain, float yOffset)
        {
            int vertCount = 1 + rings * segments;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segments * 3 + (rings - 1) * segments * 6];

            verts[0] = new Vector3(0f, yOffset, 0f);
            uvs[0] = new Vector2(0f, 0f);

            for (int r = 1; r <= rings; r++)
            {
                float frac = r / (float)rings;
                float rad = frac * outerRM;
                for (int s = 0; s < segments; s++)
                {
                    float ang = (s / (float)segments) * Mathf.PI * 2f;
                    float y = conformToTerrain
                        ? SampleOuterDriftHeight(walkRM, OuterDiskRadiusM, rad, ang) + yOffset
                        : yOffset;
                    int idx = 1 + (r - 1) * segments + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                    uvs[idx] = new Vector2(frac, s / (float)segments);
                }
            }

            int ti = 0;
            for (int s = 0; s < segments; s++)
            {
                int next = (s + 1) % segments;
                tris[ti++] = 0;
                tris[ti++] = 1 + next;
                tris[ti++] = 1 + s;
            }
            for (int r = 1; r < rings; r++)
            {
                int inner = 1 + (r - 1) * segments;
                int outer = 1 + r * segments;
                for (int s = 0; s < segments; s++)
                {
                    int next = (s + 1) % segments;
                    tris[ti++] = inner + s;
                    tris[ti++] = inner + next;
                    tris[ti++] = outer + next;
                    tris[ti++] = inner + s;
                    tris[ti++] = outer + next;
                    tris[ti++] = outer + s;
                }
            }

            var mesh = new Mesh { name = conformToTerrain ? "LenBlizzardSpindriftMesh" : "LenBlizzardVeilMesh", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildSnowDiskMesh(float walkRM, float outerRM, int rings, int segments)
        {
            int vertCount = 1 + rings * segments;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segments * 3 + (rings - 1) * segments * 6];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);

            int innerRings = Math.Max(6, rings / 4);
            int rimRings = Math.Max(8, rings / 3);
            float rimStart = walkRM + 0.05f;
            float rimEnd = walkRM + 3.6f;
            for (int r = 1; r <= rings; r++)
            {
                float rad;
                if (r <= innerRings)
                {
                    rad = Mathf.Lerp(0f, rimStart, r / (float)innerRings);
                }
                else if (r <= innerRings + rimRings)
                {
                    float u = (r - innerRings) / (float)rimRings;
                    rad = Mathf.Lerp(rimStart, rimEnd, u);
                }
                else
                {
                    float u = (r - innerRings - rimRings) / (float)(rings - innerRings - rimRings);
                    rad = Mathf.Lerp(rimEnd, outerRM, Mathf.Pow(u, 1.45f));
                }

                for (int s = 0; s < segments; s++)
                {
                    float ang = (s / (float)segments) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    float driftY = SampleOuterDriftHeight(walkRM, outerRM, rad, ang);
                    int idx = 1 + (r - 1) * segments + s;
                    verts[idx] = new Vector3(ca * rad, driftY, sa * rad);
                    uvs[idx] = new Vector2(0.5f + (ca * rad) / (outerRM * 2f), 0.5f + (sa * rad) / (outerRM * 2f));
                }
            }

            int ti = 0;
            for (int s = 0; s < segments; s++)
            {
                int next = (s + 1) % segments;
                tris[ti++] = 0;
                tris[ti++] = 1 + next;
                tris[ti++] = 1 + s;
            }
            for (int r = 1; r < rings; r++)
            {
                int inner = 1 + (r - 1) * segments;
                int outer = 1 + r * segments;
                for (int s = 0; s < segments; s++)
                {
                    int next = (s + 1) % segments;
                    tris[ti++] = inner + s;
                    tris[ti++] = inner + next;
                    tris[ti++] = outer + next;
                    tris[ti++] = inner + s;
                    tris[ti++] = outer + next;
                    tris[ti++] = outer + s;
                }
            }

            var mesh = new Mesh { name = "LenSnowGroundDisk", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Low-poly snow-topped boulder (UV.y encodes height 0..1 so bottom is dark slate rock and top is snowcap).
        static Mesh BuildSnowBoulderMesh()
        {
            const int sides = 7;
            const int rings = 3;
            int vertCount = sides * rings + 1;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];

            float[] ringR = { 0.92f, 1.00f, 0.56f };
            float[] ringY = { 0.00f, 0.44f, 0.86f };
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f + r * 0.22f;
                    float jitter = 0.84f + Hash01((uint)(r * 37 + s * 19 + 7)) * 0.32f;
                    float rad = ringR[r] * jitter;
                    float y = ringY[r] + (r > 0 ? (Hash01((uint)(r * 53 + s * 13)) - 0.5f) * 0.14f : 0f);
                    int idx = r * sides + s;
                    verts[idx] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                    uvs[idx] = new Vector2(s / (float)sides, Mathf.Clamp01(y));
                }
            }
            int topIdx = sides * rings;
            verts[topIdx] = new Vector3(0.05f, 1.04f, -0.04f);
            uvs[topIdx] = new Vector2(0.5f, 1f);

            var tris = new int[(rings - 1) * sides * 6 + sides * 3];
            int ti = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                int a0 = r * sides;
                int b0 = (r + 1) * sides;
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    tris[ti++] = a0 + s;
                    tris[ti++] = b0 + n;
                    tris[ti++] = a0 + n;
                    tris[ti++] = a0 + s;
                    tris[ti++] = b0 + s;
                    tris[ti++] = b0 + n;
                }
            }
            int lastRing = (rings - 1) * sides;
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                tris[ti++] = lastRing + s;
                tris[ti++] = topIdx;
                tris[ti++] = lastRing + n;
            }

            var mesh = new Mesh { name = "LenSnowBoulder", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Stylized 3-tier snow-covered evergreen pine (UV.y: 0..0.22 trunk bark, 0.22..1.0 dark pine needles -> snowy tips).
        static Mesh BuildSnowPineMesh()
        {
            const int sides = 7;
            int vertCount = sides * 2 + 3 * (sides + 1);
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[sides * 6 + 3 * sides * 3];
            int vi = 0, ti = 0;

            int trunkBase = vi;
            for (int s = 0; s < sides; s++)
            {
                float a = (s / (float)sides) * Mathf.PI * 2f;
                verts[vi] = new Vector3(Mathf.Cos(a) * 0.11f, 0f, Mathf.Sin(a) * 0.11f);
                uvs[vi++] = new Vector2(s / (float)sides, 0.05f);
            }
            int trunkTop = vi;
            for (int s = 0; s < sides; s++)
            {
                float a = (s / (float)sides) * Mathf.PI * 2f;
                verts[vi] = new Vector3(Mathf.Cos(a) * 0.07f, 0.36f, Mathf.Sin(a) * 0.07f);
                uvs[vi++] = new Vector2(s / (float)sides, 0.18f);
            }
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                tris[ti++] = trunkBase + s;
                tris[ti++] = trunkTop + n;
                tris[ti++] = trunkBase + n;
                tris[ti++] = trunkBase + s;
                tris[ti++] = trunkTop + s;
                tris[ti++] = trunkTop + n;
            }

            float[] tierBaseY = { 0.24f, 0.50f, 0.74f };
            float[] tierTipY = { 0.66f, 0.90f, 1.12f };
            float[] tierR = { 0.56f, 0.44f, 0.30f };
            for (int k = 0; k < 3; k++)
            {
                int ringStart = vi;
                float twist = k * 0.32f;
                for (int s = 0; s < sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f + twist;
                    float droop = ((s & 1) == 0 ? 0.94f : 1.06f);
                    verts[vi] = new Vector3(Mathf.Cos(a) * tierR[k] * droop, tierBaseY[k], Mathf.Sin(a) * tierR[k] * droop);
                    uvs[vi++] = new Vector2(s / (float)sides, 0.32f + k * 0.07f);
                }
                int tip = vi;
                verts[vi] = new Vector3(0f, tierTipY[k], 0f);
                uvs[vi++] = new Vector2(0.5f, 0.92f + k * 0.03f);

                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    tris[ti++] = ringStart + s;
                    tris[ti++] = tip;
                    tris[ti++] = ringStart + n;
                }
            }

            var mesh = new Mesh { name = "LenSnowPine", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Generates a tileable 512x512 wind-swept snowfield albedo (snowdrifts + frosted earth peek-through patches +
        // crystalline sparkle) alongside a matching tangent-space normal map so the ground reads as real snowy earth.
        static void BuildSnowGroundTextures(int size, out Texture2D albedoTex, out Texture2D normalTex)
        {
            albedoTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "LenSnowGroundAlbedo",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };
            normalTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = "LenSnowGroundNormal",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };

            var heightMap = new float[size * size];
            var albedoPx = new Color32[size * size];
            float invSize = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float v = y * invSize;
                float fy = v * Mathf.PI * 2f;
                for (int x = 0; x < size; x++)
                {
                    float u = x * invSize;
                    float fx = u * Mathf.PI * 2f;

                    float nLow = TileNoise(u * 4f, v * 4f, 4, 4, 17u);
                    float nMid = TileNoise(u * 10f, v * 10f, 10, 10, 53u);
                    float nFine = TileNoise(u * 24f, v * 24f, 24, 24, 131u);

                    float warp = 0.75f * (nLow - 0.5f) + 0.35f * (nMid - 0.5f);
                    float windRipple = 0.5f
                        + 0.28f * Mathf.Sin(fx * 2f + fy * 1f + warp * 3.2f)
                        + 0.14f * Mathf.Cos(fx * 5f + fy * 2f - warp * 2.4f);

                    float snowDepth = Mathf.Clamp01(0.52f * windRipple + 0.30f * nLow + 0.18f * nMid);
                    float earthMask = Mathf.SmoothStep(0.36f, 0.15f, snowDepth - 0.10f * (nFine - 0.5f));

                    uint h = (uint)(x * 374761393 + y * 668265263);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    float grain = ((h >> 24) / 255f - 0.5f) * 0.055f;
                    float glint = ((h & 0x1FFu) > 505u && earthMask < 0.2f) ? 0.12f : 0f;

                    float heightVal = snowDepth * 0.75f + nFine * 0.25f - earthMask * 0.32f;
                    heightMap[y * size + x] = heightVal;

                    float snowShade = Mathf.Clamp01(0.76f + (snowDepth - 0.5f) * 0.26f + (nFine - 0.5f) * 0.08f + grain + glint);
                    float sr = Mathf.Lerp(0.70f, 0.96f, snowShade);
                    float sg = Mathf.Lerp(0.78f, 0.98f, snowShade);
                    float sb = Mathf.Lerp(0.88f, 1.00f, snowShade);

                    float er = 0.28f + nFine * 0.14f;
                    float eg = 0.32f + nFine * 0.15f;
                    float eb = 0.40f + nFine * 0.16f;

                    float cr = Mathf.Lerp(sr, er, earthMask * 0.74f);
                    float cg = Mathf.Lerp(sg, eg, earthMask * 0.74f);
                    float cb = Mathf.Lerp(sb, eb, earthMask * 0.74f);

                    albedoPx[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(cr * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(cg * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(cb * 255f), 0, 255),
                        255);
                }
            }

            albedoTex.SetPixels32(albedoPx);
            albedoTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);

            var normalPx = new Color32[size * size];
            const float strength = 4.2f;
            for (int y = 0; y < size; y++)
            {
                int ym = (y + size - 1) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x + size - 1) % size;
                    int xp = (x + 1) % size;
                    float dx = (heightMap[y * size + xp] - heightMap[y * size + xm]) * strength;
                    float dy = (heightMap[yp * size + x] - heightMap[ym * size + x]) * strength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    normalPx[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255),
                        255);
                }
            }
            normalTex.SetPixels32(normalPx);
            normalTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        }

        static Texture2D BuildSnowBoulderTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "LenSnowBoulderTex",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float n = TileNoise(u * 8f, v * 8f, 8, 8, 91u);
                    float snowCap = Mathf.SmoothStep(0.62f, 0.86f, v + (n - 0.5f) * 0.22f);
                    float rockR = 0.15f + n * 0.12f;
                    float rockG = 0.19f + n * 0.13f;
                    float rockB = 0.27f + n * 0.15f;
                    float r = Mathf.Lerp(rockR, 0.90f, snowCap);
                    float g = Mathf.Lerp(rockG, 0.95f, snowCap);
                    float b = Mathf.Lerp(rockB, 1.00f, snowCap);
                    px[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                        255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        static Texture2D BuildSnowPineTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "LenSnowPineTex",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float n = TileNoise(u * 10f, v * 10f, 10, 10, 173u);
                    float r, g, b;
                    if (v < 0.23f)
                    {
                        r = 0.24f + n * 0.08f;
                        g = 0.21f + n * 0.07f;
                        b = 0.22f + n * 0.07f;
                    }
                    else
                    {
                        float snow = Mathf.SmoothStep(0.74f, 0.94f, v + (n - 0.5f) * 0.18f);
                        float nr = 0.06f + n * 0.05f;
                        float ng = 0.16f + n * 0.08f;
                        float nb = 0.15f + n * 0.07f;
                        r = Mathf.Lerp(nr, 0.92f, snow);
                        g = Mathf.Lerp(ng, 0.96f, snow);
                        b = Mathf.Lerp(nb, 1.00f, snow);
                    }
                    px[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                        255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        // Seamless tileable anisotropic RGB blizzard noise:
        //   R = broad billowing mist/drift clouds
        //   G = silky elongated wind-stream snow fibers (stretched along U)
        //   B = fine turbulent snow powder detail
        static Texture2D BuildBlizzardNoiseTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = "LenBlizzardNoiseTex",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };
            var px = new Color32[size * size];
            float inv = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;
                    // Broad rolling snowdrift mist.
                    float r = 0.62f * TileNoise(u * 3f, v * 5f, 3, 5, 29u)
                        + 0.38f * TileNoise(u * 6f, v * 10f, 6, 10, 71u);
                    // Elongated wind-swept snow streaks (low U freq, higher V freq -> continuous silky ribbons along wind).
                    float warpV = (TileNoise(u * 4f, v * 4f, 4, 4, 113u) - 0.5f) * 0.14f;
                    float vw = v + warpV;
                    float g = 0.56f * TileNoise(u * 4f, vw * 14f, 4, 14, 197u)
                        + 0.44f * TileNoise(u * 8f, vw * 28f, 8, 28, 311u);
                    // Fine driven powder.
                    float b = 0.55f * TileNoise(u * 10f, v * 22f, 10, 22, 439u)
                        + 0.45f * TileNoise(u * 20f, v * 40f, 20, 40, 577u);
                    px[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                        255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        // Crisp wind-swept snow grain / ice sleet sliver (strictly 0 alpha at texture borders, non-glowing matte snow).
        static Texture2D BuildSnowGrainTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "LenSnowGrainTex",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)(size - 1)) * 2f - 1f;
                    // Tapered ice-grain sliver strictly inside [0..0.9] radius so quad borders are 100% transparent.
                    float ex = Mathf.Abs(u) * 1.08f;
                    float ey = Mathf.Abs(v) * 1.55f;
                    float dist = Mathf.Sqrt(ex * ex + ey * ey * (1f + 0.45f * ex));
                    float mask = Mathf.Clamp01(1f - dist);
                    float a = ViewRuntimeUtils.SmoothRange01(0.06f, 0.52f, mask);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        // 2x2 atlas of 4 organic wind-driven snow clump & ragged flake silhouettes (matte real snow, no cartoon stars or glow orbs).
        static Texture2D BuildSnowflakeAtlasTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "LenSnowflakeAtlasTex",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            int half = size / 2;
            float inv = 1f / (half - 1);

            for (int ty = 0; ty < 2; ty++)
            {
                for (int tx = 0; tx < 2; tx++)
                {
                    int variant = ty * 2 + tx;
                    for (int y = 0; y < half; y++)
                    {
                        float dy = y * inv * 2f - 1f;
                        for (int x = 0; x < half; x++)
                        {
                            float dx = x * inv * 2f - 1f;
                            float r = Mathf.Sqrt(dx * dx + dy * dy);
                            float ang = Mathf.Atan2(dy, dx);
                            float edge;
                            if (variant == 0)
                            {
                                // Soft ragged snow puff (irregular multi-harmonic clump).
                                edge = 0.62f + 0.13f * Mathf.Cos(ang * 3f + 0.2f)
                                    + 0.09f * Mathf.Sin(ang * 5f - 1.1f)
                                    + 0.06f * Mathf.Cos(ang * 7f + 0.7f);
                            }
                            else if (variant == 1)
                            {
                                // Wind-packed snow tuft (slightly asymmetric diagonal puff).
                                float rx = dx * 0.88f + dy * 0.14f;
                                float ry = dy * 1.18f - dx * 0.10f;
                                r = Mathf.Sqrt(rx * rx + ry * ry);
                                edge = 0.66f + 0.12f * Mathf.Cos(ang * 2f + 0.8f)
                                    + 0.09f * Mathf.Sin(ang * 4f - 0.5f)
                                    + 0.05f * Mathf.Cos(ang * 6f);
                            }
                            else if (variant == 2)
                            {
                                // Fine jagged sleet cluster.
                                float rx = dx * 0.82f;
                                float ry = dy * 1.24f;
                                r = Mathf.Sqrt(rx * rx + ry * ry);
                                edge = 0.64f + 0.14f * Mathf.Sin(ang * 3f - 0.4f)
                                    + 0.08f * Mathf.Cos(ang * 5f + 1.2f);
                            }
                            else
                            {
                                // Fluffy twin-lobe windblown snow clump.
                                edge = 0.58f + 0.15f * Mathf.Cos(ang * 2f - 0.5f)
                                    + 0.10f * Mathf.Sin(ang * 5f + 0.6f)
                                    + 0.06f * Mathf.Cos(ang * 8f - 0.3f);
                            }

                            // Crisp matte snow edge (0 strictly outside tile margin so atlas bleeding never occurs).
                            float a = ViewRuntimeUtils.SmoothRange01(0.0f, 0.20f, edge - r);
                            float rim = Mathf.Clamp01(r / Mathf.Max(0.25f, edge));
                            float cr = Mathf.Lerp(1.00f, 0.86f, rim * 0.70f);
                            float cg = Mathf.Lerp(1.00f, 0.92f, rim * 0.70f);
                            float cb = Mathf.Lerp(1.00f, 0.99f, rim * 0.70f);
                            int ox = tx * half + x;
                            int oy = ty * half + y;
                            px[oy * size + ox] = new Color32(
                                (byte)Mathf.RoundToInt(cr * 255f),
                                (byte)Mathf.RoundToInt(cg * 255f),
                                (byte)Mathf.RoundToInt(cb * 255f),
                                (byte)Mathf.RoundToInt(a * 255f));
                        }
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        static float TileNoise(float x, float y, int periodX, int periodY, uint seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x0 = ((ix % periodX) + periodX) % periodX;
            int y0 = ((iy % periodY) + periodY) % periodY;
            int x1 = (x0 + 1) % periodX;
            int y1 = (y0 + 1) % periodY;
            float a = Hash01((uint)(x0 * 73856093 ^ y0 * 19349663) ^ seed);
            float b = Hash01((uint)(x1 * 73856093 ^ y0 * 19349663) ^ seed);
            float c = Hash01((uint)(x0 * 73856093 ^ y1 * 19349663) ^ seed);
            float d = Hash01((uint)(x1 * 73856093 ^ y1 * 19349663) ^ seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash01(uint x)
        {
            x ^= x >> 16;
            x *= 0x7feb352du;
            x ^= x >> 15;
            x *= 0x846ca68bu;
            x ^= x >> 16;
            return (x & 0x00FFFFFFu) / 16777215f;
        }

        // Seamless 8 s stereo procedural roaring winter blizzard (deep wind pressure + rushing snow + smooth stereo howl).
        static AudioClip BuildBlizzardWindClip()
        {
            const int sampleRate = 22050;
            const int channels = 2;
            const int frames = sampleRate * 8;
            var data = new float[frames * channels];
            uint rngL = 0x51A7F321u;
            uint rngR = 0x9E3779B9u;
            float lpLowL = 0f, lpMidL = 0f, bp1L = 0f, bp2L = 0f;
            float lpLowR = 0f, lpMidR = 0f, bp1R = 0f, bp2R = 0f;
            const float invFrames = 1f / frames;

            for (int i = 0; i < frames; i++)
            {
                float wL = NextWhite(ref rngL);
                float wR = NextWhite(ref rngR);
                // Blend ~35% common storm rumble with ~65% stereo air turbulence for wide immersive enveloping wind.
                float shared = (wL + wR) * 0.5f;
                float inL = shared * 0.35f + wL * 0.65f;
                float inR = shared * 0.35f + wR * 0.65f;

                float phase = i * invFrames * Mathf.PI * 2f;
                float gustL = 0.68f + 0.22f * Mathf.Sin(phase * 2f) + 0.12f * Mathf.Sin(phase * 5f + 0.8f);
                float gustR = 0.68f + 0.22f * Mathf.Sin(phase * 2f + 0.55f) + 0.12f * Mathf.Sin(phase * 5f + 1.9f);

                // Deep roaring low-end wind pressure (~120 Hz) + sweeping rushing snow band (~720 Hz).
                lpLowL += (inL - lpLowL) * 0.036f;
                lpMidL += (inL - lpMidL) * 0.175f;
                float rushL = lpMidL - lpLowL;

                lpLowR += (inR - lpLowR) * 0.036f;
                lpMidR += (inR - lpMidR) * 0.175f;
                float rushR = lpMidR - lpLowR;

                // Soft warm resonant blizzard howl sweeping 270..450 Hz (atmospheric, never piercing).
                float fHowlL = 275f + 165f * (0.5f + 0.5f * Mathf.Sin(phase * 2f - 0.4f));
                float fL = 2f * Mathf.Sin(Mathf.PI * fHowlL / sampleRate);
                float hpL = inL - bp2L - 0.13f * bp1L;
                bp1L += fL * hpL;
                bp2L += fL * bp1L;

                float fHowlR = 285f + 165f * (0.5f + 0.5f * Mathf.Sin(phase * 2f + 0.7f));
                float fR = 2f * Mathf.Sin(Mathf.PI * fHowlR / sampleRate);
                float hpR = inR - bp2R - 0.13f * bp1R;
                bp1R += fR * hpR;
                bp2R += fR * bp1R;

                float sL = (lpLowL * 1.15f + rushL * 0.54f + bp1L * 0.13f) * gustL;
                float sR = (lpLowR * 1.15f + rushR * 0.54f + bp1R * 0.13f) * gustR;

                int o = i * channels;
                data[o] = Mathf.Clamp(sL * 1.22f, -0.95f, 0.95f);
                data[o + 1] = Mathf.Clamp(sR * 1.22f, -0.95f, 0.95f);
            }

            // Cross-fade last 2048 frames into start so loop seam is completely click-free.
            const int xf = 2048;
            for (int i = 0; i < xf; i++)
            {
                float t = i / (float)xf;
                int dst = i * channels;
                int src = (frames - xf + i) * channels;
                data[dst] = Mathf.Lerp(data[src], data[dst], t);
                data[dst + 1] = Mathf.Lerp(data[src + 1], data[dst + 1], t);
            }

            var clip = AudioClip.Create("LenBlizzardWindLoop", frames, channels, sampleRate, stream: false);
            clip.hideFlags = HideFlags.DontSave;
            clip.SetData(data, 0);
            return clip;
        }

        static float NextWhite(ref uint rng)
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return ((rng & 0xFFFFu) / 32767.5f) - 1f;
        }
    }
}
