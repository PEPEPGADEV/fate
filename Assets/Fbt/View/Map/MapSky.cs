using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Controls directional sun/moon, ambient light, exponential fog, camera clear color,
    /// night street lamps, and night-aware material glow across round presets.
    /// </summary>
    [ExecuteAlways]
    public sealed class MapSky : MonoBehaviour
    {
        [Serializable]
        public struct GlowEntry
        {
            public Material Material;
            public bool UseShaderGlow;
            [ColorUsage(false, true)] public Color DayEmission;
            [ColorUsage(false, true)] public Color NightEmission;
            public float DayGlow;
            public float NightGlow;
        }

        public const float ArenaLightMarginUnits = 650f;
        const float FowNightLightInterval = 0.05f;
        const float LightFrustumMarginMeters = 2.5f;
        const float CameraCullMoveThreshSq = 0.35f * 0.35f;
        const float CameraCullSnapMoveSq = 3.0f * 3.0f;
        const float CameraCullAngleThreshDeg = 1.0f;
        const float CameraCullSnapAngleDeg = 15.0f;
        const float CameraCullFovThreshDeg = 0.5f;
        public static readonly string[] RoundOrder = { "sunset", "night", "dawn", "day" };

        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int MapNightShareId = Shader.PropertyToID("_MapNightShare");
        static readonly int MadnessParamsId = Shader.PropertyToID("_FbtMadnessParams");
        static readonly int MadnessHeroPosId = Shader.PropertyToID("_FbtMadnessHeroPos");
        static readonly int MadnessLampPosId = Shader.PropertyToID("_FbtMadnessLampPos");

        [SerializeField] Light sun;
        [SerializeField] MapSkyPreset[] presets = Array.Empty<MapSkyPreset>();
        [SerializeField] string initialPreset = "day";
        [SerializeField] GlowEntry[] glowEntries = Array.Empty<GlowEntry>();

        readonly List<MapNightLight> allNightLights = new List<MapNightLight>();
        readonly List<MapNightLight> nightLights = new List<MapNightLight>();
        readonly List<System.Numerics.Vector2> nightLightSimPos = new List<System.Numerics.Vector2>();
        readonly List<float> nightLightCullRadius = new List<float>();
        readonly Plane[] frustumPlanes = new Plane[6];
        readonly Dictionary<Material, (bool hasGlow, float glow, bool hasEmission, Color emission, bool wasDirty)> savedMaterialGlow =
            new Dictionary<Material, (bool, float, bool, Color, bool)>();
        readonly Dictionary<Material, Material> runtimeGlowMaterials = new Dictionary<Material, Material>();
        readonly List<(Renderer renderer, Material[] originals)> swappedRenderers = new List<(Renderer, Material[])>();
#if UNITY_EDITOR
        bool reloadHooked;
#endif

        MapSkyPreset currentPreset;
        MapSkyPreset toPreset;
        MapSkyPreset runtimeCavernPreset;
        MapSkyPreset runtimeMansionPreset;
        MapSkyPreset runtimeVoidMansionPreset;
        MapSkyPreset runtimeAbandonedMansionPreset;
        MapSkyPreset runtimeWinterDayPreset;
        MapSkyPreset runtimeWinterSunsetPreset;
        MapSkyPreset runtimeWinterNightPreset;
        MapSkyPreset runtimeWinterDawnPreset;
        bool winterMode;
        string lastBasePresetName = "day";
        float transitionElapsed;
        float transitionDuration;
        float currentNightShare;
        float curLampScale = 1f;
        float startLampScale = 1f;
        float targetLampScale = 1f;
        float lampScaleElapsed;
        float lampScaleDuration;
        int lastAppliedFowVersion = -1;
        bool lastAppliedFowActive;
        double lastFowLightTime = -100.0;
        float localMadnessDereal;
        float targetMadnessDereal;
        float localMadnessGlassesOff;
        float localMadnessEclipse;
        float localMadnessLinesPulse;
        float localMadnessBlackout;
        float localDelusionDecay;
        Vector3 localMadnessHeroPos;
        Vector3 localMadnessLampPos;
        float localMadnessLampRadius;
        double lastMadnessTick;
        Camera lastCullCam;
        Vector3 lastCullCamPos;
        Quaternion lastCullCamRot;
        float lastCullCamFov;
        bool lastCullValid;

        Vector2 curAngles, startAngles;
        Color curSunColor, startSunColor;
        float curSunIntensity, startSunIntensity;
        Color curAmbient, startAmbient;
        float curAmbientIntensity, startAmbientIntensity;
        Color curBackground, startBackground;
        Color curFogColor, startFogColor;
        float curFogDensity, startFogDensity;
        float startNightShare;

        public static MapSky Current { get; private set; }
        internal static bool SuppressMapSkyLighting;

        internal void ReapplyLighting()
        {
            if (!SuppressMapSkyLighting)
                PushValues();
        }

        public MapSkyPreset[] Presets => presets;
        public bool WinterMode => winterMode;
        internal float EffectiveNightShare => ComputeEffectiveLampShare();

        public void SetWinterMode(bool winter, float transitionSeconds = 0.65f)
        {
            if (winterMode == winter) return;
            winterMode = winter;
            string presetToApply = !string.IsNullOrEmpty(lastBasePresetName) ? lastBasePresetName : initialPreset;
            if (!string.IsNullOrEmpty(presetToApply))
                Apply(presetToApply, Application.isPlaying ? transitionSeconds : 0f);
            else
                PushValues();
        }

        public static string PresetForRound(int roundNumber) =>
            RoundOrder[Mathf.Max(roundNumber - 1, 0) % RoundOrder.Length];

        void OnEnable()
        {
            Current = this;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += CleanupAllGlowOverrides;
            }
#endif
            lastAppliedFowVersion = -1;
            lastFowLightTime = -100.0;
            lastCullValid = false;
            lastCullCam = null;
            CollectReferences();
            var p = FindPreset(initialPreset);
            if (p != null) ApplyImmediate(p);
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            CleanupAllGlowOverrides();
            Shader.SetGlobalFloat(MapNightShareId, 0f);
            Shader.SetGlobalVector(MadnessParamsId, Vector4.zero);
            Shader.SetGlobalVector(MadnessHeroPosId, Vector4.zero);
            Shader.SetGlobalVector(MadnessLampPosId, Vector4.zero);
            localDelusionDecay = 0f;
            HoverOutlineRenderFeature.ClearDelusionDecay();
        }

        void OnDestroy()
        {
#if UNITY_EDITOR
            if (reloadHooked)
            {
                reloadHooked = false;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= CleanupAllGlowOverrides;
            }
#endif
            CleanupAllGlowOverrides();
            if (runtimeCavernPreset != null)
            {
                DestroyImmediate(runtimeCavernPreset);
                runtimeCavernPreset = null;
            }
            if (runtimeMansionPreset != null)
            {
                DestroyImmediate(runtimeMansionPreset);
                runtimeMansionPreset = null;
            }
            if (runtimeVoidMansionPreset != null)
            {
                DestroyImmediate(runtimeVoidMansionPreset);
                runtimeVoidMansionPreset = null;
            }
            if (runtimeAbandonedMansionPreset != null)
            {
                DestroyImmediate(runtimeAbandonedMansionPreset);
                runtimeAbandonedMansionPreset = null;
            }
            DestroyRuntimePreset(ref runtimeWinterDayPreset);
            DestroyRuntimePreset(ref runtimeWinterSunsetPreset);
            DestroyRuntimePreset(ref runtimeWinterNightPreset);
            DestroyRuntimePreset(ref runtimeWinterDawnPreset);
        }

        static void DestroyRuntimePreset(ref MapSkyPreset preset)
        {
            if (preset == null) return;
            DestroyImmediate(preset);
            preset = null;
        }

        void Update()
        {
            int perfTok = Fbt.Core.PerfSpikeTracker.BeginScope(Fbt.Core.PerfScope.Map);
            try { UpdateCore(); }
            finally { Fbt.Core.PerfSpikeTracker.EndScope(Fbt.Core.PerfScope.Map, perfTok); }
        }

        void UpdateCore()
        {
            bool dirty = false;
            float dt = Application.isPlaying ? (VfxPlayer.Paused ? 0f : Time.deltaTime * ViewClock.GlobalTimeScale) : 0.016f;
            if (toPreset != null && transitionDuration > 0f)
            {
                transitionElapsed += dt;
                float t = Mathf.Clamp01(transitionElapsed / transitionDuration);
                float s = Mathf.SmoothStep(0f, 1f, t);

                curAngles = new Vector2(
                    Mathf.LerpAngle(startAngles.x, toPreset.SunAngles.x, s),
                    Mathf.LerpAngle(startAngles.y, toPreset.SunAngles.y, s));
                curSunColor = Color.Lerp(startSunColor, toPreset.SunColor, s);
                curSunIntensity = Mathf.Lerp(startSunIntensity, toPreset.SunIntensity, s);
                curAmbient = Color.Lerp(startAmbient, toPreset.AmbientColor, s);
                curAmbientIntensity = Mathf.Lerp(startAmbientIntensity, toPreset.AmbientIntensity, s);
                curBackground = Color.Lerp(startBackground, toPreset.BackgroundColor, s);
                curFogColor = Color.Lerp(startFogColor, toPreset.FogColor, s);
                curFogDensity = Mathf.Lerp(startFogDensity, toPreset.FogDensity, s);
                currentNightShare = Mathf.Lerp(startNightShare, toPreset.LampShare, s);
                dirty = true;
                if (t >= 1f)
                {
                    currentPreset = toPreset;
                    toPreset = null;
                }
            }
            if (lampScaleDuration > 0f)
            {
                lampScaleElapsed += dt;
                float lt = Mathf.Clamp01(lampScaleElapsed / lampScaleDuration);
                curLampScale = Mathf.Lerp(startLampScale, targetLampScale, Mathf.SmoothStep(0f, 1f, lt));
                dirty = true;
                if (lt >= 1f) lampScaleDuration = 0f;
            }
            if (Application.isPlaying && Mathf.Abs(localMadnessDereal - targetMadnessDereal) > 0.001f)
            {
                float udt = VfxPlayer.Paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (udt > 0f)
                {
                    float rate = targetMadnessDereal > localMadnessDereal ? 0.55f : 1.85f;
                    localMadnessDereal = Mathf.MoveTowards(localMadnessDereal, targetMadnessDereal, udt * rate);
                    dirty = true;
                }
            }
            float effLamp = ComputeEffectiveLampShare();
            if (dirty)
            {
                PushValues();
            }
            else if (Application.isPlaying && effLamp > 0.005f)
            {
                bool fowActive = FogOfWarView.IsActive;
                int fowVer = fowActive ? FogOfWarView.TextureVersion : -1;
                var cam = HudChrome.MainCamera;
                bool camSnapped = false;
                bool camChanged = false;
                if (cam != lastCullCam || (cam != null && !lastCullValid))
                {
                    camSnapped = true;
                }
                else if (cam != null)
                {
                    var ct = cam.transform;
                    float moveSq = (ct.position - lastCullCamPos).sqrMagnitude;
                    float angleDeg = Quaternion.Angle(ct.rotation, lastCullCamRot);
                    if (moveSq >= CameraCullSnapMoveSq || angleDeg >= CameraCullSnapAngleDeg)
                        camSnapped = true;
                    else if (moveSq >= CameraCullMoveThreshSq
                        || angleDeg >= CameraCullAngleThreshDeg
                        || Mathf.Abs(cam.fieldOfView - lastCullCamFov) >= CameraCullFovThreshDeg)
                        camChanged = true;
                }

                if (fowActive != lastAppliedFowActive
                    || camSnapped
                    || ((fowVer != lastAppliedFowVersion || camChanged)
                        && Math.Abs(Time.unscaledTimeAsDouble - lastFowLightTime) >= FowNightLightInterval))
                {
                    ApplyNightLightsWithFog(effLamp);
                }
            }
        }

        static float ComputeMadnessNightShare(float dereal) =>
            dereal <= 0.001f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dereal - 0.06f) / 0.72f));

        float ComputeEffectiveLampShare()
        {
            float nightWithMadness = Mathf.Max(currentNightShare, ComputeMadnessNightShare(localMadnessDereal));
            return nightWithMadness * curLampScale * (1f - localMadnessEclipse * 0.90f);
        }

        /// <summary>
        /// Applies a strictly local-only atmospheric and world-shader shift on Fuyuki (derealized cold lead/ash light,
        /// reverse river &amp; suspended petals, 3D world-space Death Lines, flickering nearby streetlights, eerie cold/crimson
        /// windows, Blood Eclipse nightfall, and cascading StreetBlackout with one safe lamp pool) without mutating base sky
        /// presets or affecting other players.
        /// </summary>
        internal void SetLocalDelusionDecay(float decay01)
        {
            float clamped = Mathf.Clamp01(decay01);
            if (Mathf.Abs(localDelusionDecay - clamped) <= 0.001f)
                return;
            localDelusionDecay = clamped;
            PushValues();
        }

        internal void SetLocalMadnessAtmosphere(
            float derealization01,
            float eclipse01,
            Vector3 heroWorldPos,
            float glassesOff01 = 0f,
            float worldLinesPulse01 = 0f,
            float blackout01 = 0f,
            Vector3 blackoutLampWorldPos = default,
            float blackoutLampRadiusMeters = 0f,
            bool snapDereal = false)
        {
            float d = Mathf.Clamp01(derealization01);
            float g = Mathf.Clamp01(glassesOff01);
            float e = Mathf.Clamp01(eclipse01);
            float lp = Mathf.Clamp01(worldLinesPulse01);
            float bo = Mathf.Clamp01(blackout01);
            bool anyWorld = d > 0.004f || localMadnessDereal > 0.004f || g > 0.004f || e > 0.004f || lp > 0.004f || bo > 0.004f;
            bool changed = Mathf.Abs(d - targetMadnessDereal) > 0.004f
                || Mathf.Abs(g - localMadnessGlassesOff) > 0.004f
                || Mathf.Abs(e - localMadnessEclipse) > 0.004f
                || Mathf.Abs(lp - localMadnessLinesPulse) > 0.004f
                || Mathf.Abs(bo - localMadnessBlackout) > 0.004f
                || (anyWorld && (heroWorldPos - localMadnessHeroPos).sqrMagnitude > 0.09f)
                || (bo > 0.004f && ((blackoutLampWorldPos - localMadnessLampPos).sqrMagnitude > 0.04f || Mathf.Abs(blackoutLampRadiusMeters - localMadnessLampRadius) > 0.05f));
            bool activeFlicker = localMadnessDereal >= 0.16f || d >= 0.16f || e > 0.01f || bo > 0.01f;
            double now = Application.isPlaying ? Time.unscaledTimeAsDouble : 0.0;
            bool flickerTick = activeFlicker && Math.Abs(now - lastMadnessTick) >= 0.065;
            if (!changed && !flickerTick)
                return;
            targetMadnessDereal = d;
            // Snap immediately in EditMode, when leaving the arena/schizo state cleanly, or during crisp awakening beats.
            if (!Application.isPlaying || d <= 0.001f || snapDereal)
                localMadnessDereal = d;
            localMadnessGlassesOff = g;
            localMadnessEclipse = e;
            localMadnessLinesPulse = lp;
            localMadnessBlackout = bo;
            localMadnessHeroPos = heroWorldPos;
            localMadnessLampPos = blackoutLampWorldPos;
            localMadnessLampRadius = Mathf.Max(0f, blackoutLampRadiusMeters);
            lastMadnessTick = now;
            PushValues();
        }

        /// <summary>Scales night streetlights, glowing bulbs, and lit window emissions (e.g. dimmed power-grid brownout during blackout rounds).</summary>
        public void SetNightLampScale(float scale, float seconds = 1.5f)
        {
            float clamped = Mathf.Clamp01(scale);
            if (seconds <= 0f || !Application.isPlaying)
            {
                curLampScale = startLampScale = targetLampScale = clamped;
                lampScaleDuration = 0f;
                PushValues();
                return;
            }
            if (Mathf.Abs(targetLampScale - clamped) < 1e-4f && lampScaleDuration > 0f) return;
            startLampScale = curLampScale;
            targetLampScale = clamped;
            lampScaleElapsed = 0f;
            lampScaleDuration = seconds;
        }

        public void Configure(Light sunLight, MapSkyPreset[] skyPresets, GlowEntry[] nightGlowEntries, string startPreset = "day")
        {
            CleanupAllGlowOverrides();
            sun = sunLight;
            presets = skyPresets ?? Array.Empty<MapSkyPreset>();
            glowEntries = nightGlowEntries ?? Array.Empty<GlowEntry>();
            initialPreset = startPreset;
            CollectReferences();
        }

        public void CollectReferences()
        {
            if (sun == null)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional) { sun = l; break; }
                }
            }

            allNightLights.Clear();
            nightLights.Clear();
            nightLightSimPos.Clear();
            nightLightCullRadius.Clear();
            lastCullValid = false;
            GetComponentsInChildren(true, allNightLights);

            var mw = GetComponent<MapWorld>();
            if (mw == null) mw = MapWorld.Current;
            if (mw != null && !mw.Nav.IsLoaded && mw.NavAsset != null)
                mw.ReloadNav();

            bool hasArenaNav = mw != null && mw.Nav.IsLoaded;
            Rect walk = mw != null && mw.Metadata != null ? mw.Metadata.WalkBounds : default;
            bool filterBounds = walk.width > 0f && walk.height > 0f;
            Rect allowed = filterBounds
                ? new Rect(walk.xMin - ArenaLightMarginUnits, walk.yMin - ArenaLightMarginUnits,
                    walk.width + ArenaLightMarginUnits * 2f, walk.height + ArenaLightMarginUnits * 2f)
                : default;

            for (int i = 0; i < allNightLights.Count; i++)
            {
                var nl = allNightLights[i];
                if (nl == null) continue;
                var sim = WorldScale.ToSim(nl.transform.position);
                var lightComp = nl.GetComponent<Light>();
                float rangeMeters = lightComp != null ? lightComp.range : 6f;
                if (hasArenaNav)
                {
                    float reachUnits = (rangeMeters + 3.5f) / WorldScale.MetersPerUnit;
                    var nearest = mw.Nav.NearestFree(sim, Fbt.Core.MapNavGrid.ZoneArena);
                    if (System.Numerics.Vector2.DistanceSquared(sim, nearest) > reachUnits * reachUnits)
                    {
                        nl.ApplyNightShare(0f);
                        continue;
                    }
                }
                else if (filterBounds && !allowed.Contains(new Vector2(sim.X, sim.Y)))
                {
                    nl.ApplyNightShare(0f);
                    continue;
                }
                nightLights.Add(nl);
                nightLightSimPos.Add(sim);
                nightLightCullRadius.Add(rangeMeters + LightFrustumMarginMeters);
            }
        }

        public void Apply(string presetName, float seconds = 2f)
        {
            if (!string.IsNullOrEmpty(presetName))
                lastBasePresetName = presetName;
            var target = FindPreset(presetName);
            if (target == null)
            {
                Debug.LogWarning($"MapSky: unknown preset '{presetName}'");
                return;
            }
            if (seconds <= 0f || !Application.isPlaying)
            {
                ApplyImmediate(target);
                return;
            }

            startAngles = curAngles;
            startSunColor = curSunColor;
            startSunIntensity = curSunIntensity;
            startAmbient = curAmbient;
            startAmbientIntensity = curAmbientIntensity;
            startBackground = curBackground;
            startFogColor = curFogColor;
            startFogDensity = curFogDensity;
            startNightShare = currentNightShare;

            toPreset = target;
            transitionElapsed = 0f;
            transitionDuration = seconds;
        }

        public void ApplyImmediate(MapSkyPreset preset)
        {
            if (preset == null) return;
            CollectReferences();
            toPreset = null;
            currentPreset = preset;
            if (!string.IsNullOrEmpty(preset.PresetName) && !preset.PresetName.StartsWith("winter_", StringComparison.OrdinalIgnoreCase))
                lastBasePresetName = preset.PresetName;
            if (!Application.isPlaying && !preset.PresetName.StartsWith("winter_", StringComparison.OrdinalIgnoreCase) && initialPreset != preset.PresetName)
                initialPreset = preset.PresetName;

            curAngles = preset.SunAngles;
            curSunColor = preset.SunColor;
            curSunIntensity = preset.SunIntensity;
            curAmbient = preset.AmbientColor;
            curAmbientIntensity = preset.AmbientIntensity;
            curBackground = preset.BackgroundColor;
            curFogColor = preset.FogColor;
            curFogDensity = preset.FogDensity;
            currentNightShare = preset.LampShare;

            PushValues();
        }

        MapSkyPreset FindPreset(string presetName)
        {
            if (winterMode)
            {
                if (string.Equals(presetName, "day", StringComparison.OrdinalIgnoreCase))
                    return EnsureWinterDayPreset();
                if (string.Equals(presetName, "sunset", StringComparison.OrdinalIgnoreCase))
                    return EnsureWinterSunsetPreset();
                if (string.Equals(presetName, "night", StringComparison.OrdinalIgnoreCase))
                    return EnsureWinterNightPreset();
                if (string.Equals(presetName, "dawn", StringComparison.OrdinalIgnoreCase))
                    return EnsureWinterDawnPreset();
            }
            if (presets != null)
            {
                foreach (var p in presets)
                {
                    if (p != null && string.Equals(p.PresetName, presetName, StringComparison.OrdinalIgnoreCase))
                        return p;
                }
            }
            if (string.Equals(presetName, "cavern", StringComparison.OrdinalIgnoreCase))
                return EnsureCavernPreset();
            if (string.Equals(presetName, "mansion", StringComparison.OrdinalIgnoreCase))
                return EnsureMansionPreset();
            if (string.Equals(presetName, "void_mansion", StringComparison.OrdinalIgnoreCase))
                return EnsureVoidMansionPreset();
            if (string.Equals(presetName, "abandoned_mansion", StringComparison.OrdinalIgnoreCase))
                return EnsureAbandonedMansionPreset();
            return presets != null && presets.Length > 0 ? presets[0] : null;
        }

        MapSkyPreset EnsureWinterDayPreset()
        {
            if (runtimeWinterDayPreset != null) return runtimeWinterDayPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "winter_day";
            // Low crisp December golden afternoon sun + powder-blue snow shadows + warm lamps gently starting to glow!
            p.SunAngles = new Vector2(35f, -48f);
            p.SunColor = new Color(1.00f, 0.95f, 0.89f, 1f);
            p.SunIntensity = 0.96f;
            p.AmbientColor = new Color(0.56f, 0.70f, 0.90f, 1f);
            p.AmbientIntensity = 0.76f;
            p.BackgroundColor = new Color(0.42f, 0.55f, 0.74f, 1f);
            p.FogColor = new Color(0.75f, 0.82f, 0.93f, 1f);
            p.FogDensity = 0.00145f;
            p.LampShare = 0.28f;
            runtimeWinterDayPreset = p;
            return p;
        }

        MapSkyPreset EnsureWinterSunsetPreset()
        {
            if (runtimeWinterSunsetPreset != null) return runtimeWinterSunsetPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "winter_sunset";
            // Christmas Eve rose-gold twilight over violet-cobalt snow with festive illumination blazing warmly.
            p.SunAngles = new Vector2(21f, -76f);
            p.SunColor = new Color(1.00f, 0.64f, 0.44f, 1f);
            p.SunIntensity = 1.46f;
            p.AmbientColor = new Color(0.34f, 0.42f, 0.74f, 1f);
            p.AmbientIntensity = 0.74f;
            p.BackgroundColor = new Color(0.15f, 0.11f, 0.22f, 1f);
            p.FogColor = new Color(0.82f, 0.62f, 0.66f, 1f);
            p.FogDensity = 0.00180f;
            p.LampShare = 0.72f;
            runtimeWinterSunsetPreset = p;
            return p;
        }

        MapSkyPreset EnsureWinterNightPreset()
        {
            if (runtimeWinterNightPreset != null) return runtimeWinterNightPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "winter_night";
            // Silent Night: starry sapphire moonlight, soft blue snow bounce, radiant golden streetlamps & holiday lights.
            p.SunAngles = new Vector2(46f, -198f);
            p.SunColor = new Color(0.56f, 0.75f, 1.00f, 1f);
            p.SunIntensity = 0.44f;
            p.AmbientColor = new Color(0.26f, 0.36f, 0.62f, 1f);
            p.AmbientIntensity = 0.46f;
            p.BackgroundColor = new Color(0.025f, 0.045f, 0.105f, 1f);
            p.FogColor = new Color(0.085f, 0.135f, 0.26f, 1f);
            p.FogDensity = 0.0041f;
            p.LampShare = 1.0f;
            runtimeWinterNightPreset = p;
            return p;
        }

        MapSkyPreset EnsureWinterDawnPreset()
        {
            if (runtimeWinterDawnPreset != null) return runtimeWinterDawnPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "winter_dawn";
            // New Year's Morning (Hatsuhinode): rose-champagne frosty sunrise across blue snow.
            p.SunAngles = new Vector2(19f, 108f);
            p.SunColor = new Color(0.98f, 0.80f, 0.80f, 1f);
            p.SunIntensity = 1.18f;
            p.AmbientColor = new Color(0.44f, 0.58f, 0.86f, 1f);
            p.AmbientIntensity = 0.74f;
            p.BackgroundColor = new Color(0.18f, 0.17f, 0.28f, 1f);
            p.FogColor = new Color(0.78f, 0.81f, 0.94f, 1f);
            p.FogDensity = 0.00235f;
            p.LampShare = 0.42f;
            runtimeWinterDawnPreset = p;
            return p;
        }

        MapSkyPreset EnsureMansionPreset()
        {
            if (runtimeMansionPreset != null) return runtimeMansionPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "mansion";
            p.SunAngles = new Vector2(52f, 152f);
            p.SunColor = new Color(1.00f, 0.96f, 0.89f, 1f);
            p.SunIntensity = 0.94f;
            p.AmbientColor = new Color(0.47f, 0.49f, 0.54f, 1f);
            p.AmbientIntensity = 1.0f;
            // Soft sunlit Ref 1 estate pale sky blue (replaces pitch-black void behind the North Baroque pediment!).
            p.BackgroundColor = new Color(0.50f, 0.64f, 0.80f, 1f);
            p.FogColor = new Color(0.60f, 0.70f, 0.82f, 1f);
            p.FogDensity = 0.00055f;
            p.LampShare = 0f;
            runtimeMansionPreset = p;
            return p;
        }

        MapSkyPreset EnsureVoidMansionPreset()
        {
            if (runtimeVoidMansionPreset != null) return runtimeVoidMansionPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "void_mansion";
            p.SunAngles = new Vector2(38f, 148f);
            p.SunColor = new Color(0.62f, 0.74f, 0.98f, 1f);
            p.SunIntensity = 0.42f;
            p.AmbientColor = new Color(0.16f, 0.20f, 0.29f, 1f);
            p.AmbientIntensity = 1.0f;
            p.BackgroundColor = Color.black;
            p.FogColor = Color.black;
            p.FogDensity = 0f;
            p.LampShare = 0f;
            runtimeVoidMansionPreset = p;
            return p;
        }

        MapSkyPreset EnsureAbandonedMansionPreset()
        {
            if (runtimeAbandonedMansionPreset != null) return runtimeAbandonedMansionPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "abandoned_mansion";
            // Balanced cool full-moon elevation: crisp readability for Tohno's Mystic Eyes without harsh daytime "spotlight" inside 600 u vision.
            p.SunAngles = new Vector2(56f, 206f);
            p.SunColor = new Color(0.64f, 0.78f, 1.00f, 1f);
            p.SunIntensity = 0.72f;
            p.AmbientColor = new Color(0.24f, 0.29f, 0.42f, 1f);
            p.AmbientIntensity = 1.0f;
            p.BackgroundColor = new Color(0.006f, 0.009f, 0.018f, 1f);
            p.FogColor = new Color(0.012f, 0.018f, 0.034f, 1f);
            p.FogDensity = 0.0065f;
            p.LampShare = 0f;
            runtimeAbandonedMansionPreset = p;
            return p;
        }

        MapSkyPreset EnsureCavernPreset()
        {
            if (runtimeCavernPreset != null) return runtimeCavernPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "cavern";
            p.SunAngles = new Vector2(74f, 198f);
            p.SunColor = new Color(0.58f, 0.68f, 0.90f, 1f);
            p.SunIntensity = 0.72f;
            p.AmbientColor = new Color(0.28f, 0.32f, 0.42f, 1f);
            p.AmbientIntensity = 1.0f;
            p.BackgroundColor = new Color(0.03f, 0.038f, 0.062f, 1f);
            p.FogColor = new Color(0.045f, 0.055f, 0.088f, 1f);
            p.FogDensity = 0.0020f;
            p.LampShare = 0f;
            runtimeCavernPreset = p;
            return p;
        }

        void PushValues()
        {
            float madDereal = localMadnessDereal;
            float madNight = ComputeMadnessNightShare(madDereal);
            float madEclipse = localMadnessEclipse;
            float madBlackout = localMadnessBlackout;
            float effectiveLampShare = ComputeEffectiveLampShare();
            Shader.SetGlobalFloat(MapNightShareId, effectiveLampShare);
            Shader.SetGlobalVector(MadnessParamsId, new Vector4(madDereal, localMadnessGlassesOff, madEclipse, localMadnessLinesPulse));
            Shader.SetGlobalVector(MadnessHeroPosId, new Vector4(localMadnessHeroPos.x, localMadnessHeroPos.y, localMadnessHeroPos.z, madBlackout));
            Shader.SetGlobalVector(MadnessLampPosId, new Vector4(localMadnessLampPos.x, localMadnessLampPos.y, localMadnessLampPos.z, localMadnessLampRadius));

            Vector2 effAngles = curAngles;
            Color effSunCol = curSunColor;
            float effSunInt = curSunIntensity;
            Color effAmbCol = curAmbient * curAmbientIntensity;
            if (madDereal > 0.001f)
            {
                // Gradually drag Day/Dawn/Sunset into a true distorted midnight Fuyuki — and drag Night even deeper
                // into low-moon crimson-indigo chiaroscuro with elongated shadows and atmospheric corrupted streetlamps.
                float peakNight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((madDereal - 0.42f) / 0.56f));
                float angleBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((madDereal - 0.10f) / 0.85f));
                float targetPitch = Mathf.Lerp(44f, 30f, peakNight);
                float targetYaw = Mathf.Lerp(-186f, -212f, peakNight);
                effAngles = new Vector2(
                    Mathf.LerpAngle(curAngles.x, targetPitch, angleBlend * 0.90f),
                    Mathf.LerpAngle(curAngles.y, targetYaw, angleBlend * 0.85f));

                var moonCol = Color.Lerp(new Color(0.54f, 0.68f, 0.98f, 1f), new Color(0.68f, 0.52f, 0.78f, 1f), peakNight);
                float moonInt = Mathf.Lerp(0.48f, 0.40f, peakNight);
                effSunCol = Color.Lerp(effSunCol, moonCol, Mathf.Clamp01(madNight * 0.94f));
                effSunInt = Mathf.Lerp(effSunInt, moonInt, Mathf.Clamp01(madNight * 0.92f));

                var nightAmb = Color.Lerp(new Color(0.135f, 0.165f, 0.265f, 1f), new Color(0.115f, 0.102f, 0.180f, 1f), peakNight);
                effAmbCol = Color.Lerp(effAmbCol, nightAmb, Mathf.Clamp01(madNight * 0.94f));
            }
            if (madEclipse > 0.001f)
            {
                effSunCol = Color.Lerp(effSunCol, new Color(0.66f, 0.18f, 0.24f, 1f), madEclipse);
                effSunInt = Mathf.Lerp(effSunInt, 0.22f, madEclipse * 0.82f);
                effAmbCol = Color.Lerp(effAmbCol, new Color(0.11f, 0.038f, 0.062f, 1f), madEclipse * 0.88f);
            }
            if (madBlackout > 0.001f)
            {
                effSunCol = Color.Lerp(effSunCol, new Color(0.18f, 0.22f, 0.34f, 1f), madBlackout * 0.88f);
                effSunInt *= 1f - madBlackout * 0.72f;
                effAmbCol = Color.Lerp(effAmbCol, new Color(0.042f, 0.048f, 0.080f, 1f), madBlackout * 0.86f);
            }
            if (localDelusionDecay > 0.001f)
            {
                float d = localDelusionDecay;
                float dRamp = d * d * (3f - 2f * d);
                effSunCol = Color.Lerp(effSunCol, new Color(0.74f, 0.48f, 0.52f, 1f), dRamp * 0.62f);
                effSunInt *= Mathf.Lerp(1f, 0.62f, dRamp);
                effAmbCol = Color.Lerp(effAmbCol, new Color(0.19f, 0.10f, 0.13f, 1f), dRamp * 0.65f);
            }

            bool suppressLighting = Application.isPlaying && SuppressMapSkyLighting;
            if (!suppressLighting)
            {
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.Euler(effAngles.x, effAngles.y, 0f);
                    sun.color = effSunCol;
                    sun.intensity = effSunInt;
                }

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                bool snowBounce = winterMode && madDereal < 0.45f;
                RenderSettings.ambientSkyColor = new Color(
                    effAmbCol.r * 1.06f,
                    effAmbCol.g * 1.10f,
                    effAmbCol.b * (snowBounce ? 1.24f : 1.20f),
                    1f);
                RenderSettings.ambientEquatorColor = new Color(
                    effAmbCol.r * (snowBounce ? 0.96f : 0.98f),
                    effAmbCol.g * (snowBounce ? 0.99f : 0.96f),
                    effAmbCol.b * (snowBounce ? 1.06f : 0.95f),
                    1f);
                RenderSettings.ambientGroundColor = new Color(
                    effAmbCol.r * (snowBounce ? 0.78f : 0.72f),
                    effAmbCol.g * (snowBounce ? 0.82f : 0.65f),
                    effAmbCol.b * (snowBounce ? 0.92f : 0.60f),
                    1f);
                RenderSettings.ambientLight = effAmbCol;
            }
            bool backdropLocked = Application.isPlaying && FollowCamera.BlackBackdropActive;
            if (!backdropLocked)
                ApplyBackdropSettings();

            ApplyNightLightsWithFog(effectiveLampShare);

            if (glowEntries != null && glowEntries.Length > 0)
            {
                bool useRuntimeClones = Application.isPlaying;
                if (useRuntimeClones) EnsureRuntimeGlowMaterials();
                float nowT = Application.isPlaying ? Time.unscaledTime : 0f;

                for (int i = 0; i < glowEntries.Length; i++)
                {
                    var e = glowEntries[i];
                    if (e.Material == null) continue;
                    Material targetMat = e.Material;
                    if (useRuntimeClones && !runtimeGlowMaterials.TryGetValue(e.Material, out targetMat))
                        continue;

                    if (e.UseShaderGlow && targetMat.HasProperty(GlowId))
                    {
                        float targetGlow = Mathf.Lerp(e.DayGlow, e.NightGlow, effectiveLampShare);
                        if (madDereal >= 0.22f)
                        {
                            float wFlick = 0.64f + 0.36f * Mathf.Sin(nowT * (2.8f + (i % 5) * 1.0f) + i * 1.7f);
                            targetGlow *= Mathf.Lerp(1f, wFlick, Mathf.Clamp01((madDereal - 0.22f) / 0.70f));
                        }
                        if (Mathf.Abs(targetMat.GetFloat(GlowId) - targetGlow) > 1e-5f)
                        {
                            if (!useRuntimeClones) SnapshotMaterialGlow(targetMat);
                            targetMat.SetFloat(GlowId, targetGlow);
                            if (!useRuntimeClones) ClearDirtyIfSavedClean(targetMat);
                        }
                    }
                    else if (targetMat.HasProperty(EmissionColorId))
                    {
                        Color targetEmission = Color.Lerp(e.DayEmission, e.NightEmission, effectiveLampShare);
                        if (madDereal >= 0.20f || madEclipse > 0.02f)
                        {
                            float madWin = Mathf.Clamp01((madDereal - 0.20f) / 0.72f);
                            float lum = targetEmission.r * 0.299f + targetEmission.g * 0.587f + targetEmission.b * 0.114f;
                            var coldWin = new Color(lum * 0.44f, lum * 0.72f, lum * 1.18f, targetEmission.a);
                            targetEmission = Color.Lerp(targetEmission, coldWin, madWin * 0.78f);
                            // Corrupted midnight windows: select groups burn an unsettling watching crimson glow.
                            bool crimsonGroup = (i & 3) == 1 || (madDereal >= 0.72f && (i % 5) == 2);
                            if (crimsonGroup && (madDereal >= 0.42f || madEclipse > 0.05f))
                            {
                                float watchPulse = 0.58f + 0.42f * Mathf.Sin(nowT * (1.9f + (i % 3) * 0.7f) + i * 2.1f);
                                float crimsonAmt = Mathf.Max(Mathf.Clamp01((madDereal - 0.42f) / 0.48f) * watchPulse, madEclipse * 0.85f);
                                float baseBoost = Mathf.Max(lum, 0.36f);
                                var eerieCrimson = new Color(baseBoost * 1.70f, baseBoost * 0.06f, baseBoost * 0.15f, targetEmission.a);
                                targetEmission = Color.Lerp(targetEmission, eerieCrimson, crimsonAmt * 0.84f);
                            }
                        }
                        if (targetMat.GetColor(EmissionColorId) != targetEmission)
                        {
                            if (!useRuntimeClones) SnapshotMaterialGlow(targetMat);
                            targetMat.SetColor(EmissionColorId, targetEmission);
                            if (!useRuntimeClones) ClearDirtyIfSavedClean(targetMat);
                        }
                    }
                }
            }
        }

        internal void ReapplyBackdropToCamera()
        {
            if (Application.isPlaying && FollowCamera.BlackBackdropActive) return;
            ApplyBackdropSettings();
        }

        void ApplyBackdropSettings()
        {
            Color effFogCol = curFogColor;
            float effFogDen = curFogDensity;
            Color effBg = curBackground;
            if (localMadnessDereal > 0.001f)
            {
                float madNight = ComputeMadnessNightShare(localMadnessDereal);
                float highMad = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((localMadnessDereal - 0.42f) / 0.56f));
                var nightFog = Color.Lerp(new Color(0.056f, 0.072f, 0.140f, 1f), new Color(0.046f, 0.020f, 0.054f, 1f), highMad);
                effFogCol = Color.Lerp(effFogCol, nightFog, Mathf.Clamp01(madNight * 0.94f));
                float targetNightFog = Mathf.Lerp(0.0022f, 0.0056f, madNight) + highMad * 0.0012f;
                effFogDen = Mathf.Max(effFogDen, targetNightFog);
                var nightBg = Color.Lerp(new Color(0.018f, 0.024f, 0.048f, 1f), new Color(0.014f, 0.006f, 0.020f, 1f), highMad);
                effBg = Color.Lerp(effBg, nightBg, Mathf.Clamp01(madNight * 0.94f));
            }
            if (localMadnessEclipse > 0.001f)
            {
                effFogCol = Color.Lerp(effFogCol, new Color(0.08f, 0.015f, 0.030f, 1f), localMadnessEclipse);
                effFogDen += localMadnessEclipse * 0.0022f;
                effBg = Color.Lerp(effBg, new Color(0.045f, 0.008f, 0.018f, 1f), localMadnessEclipse);
            }
            if (localMadnessBlackout > 0.001f)
            {
                effFogCol = Color.Lerp(effFogCol, new Color(0.035f, 0.042f, 0.068f, 1f), localMadnessBlackout * 0.92f);
                effFogDen += localMadnessBlackout * 0.0026f;
                effBg = Color.Lerp(effBg, new Color(0.018f, 0.022f, 0.036f, 1f), localMadnessBlackout * 0.92f);
            }
            if (localDelusionDecay > 0.001f)
            {
                float d = localDelusionDecay * localDelusionDecay * (3f - 2f * localDelusionDecay);
                effFogCol = Color.Lerp(effFogCol, new Color(0.065f, 0.015f, 0.025f, 1f), d * 0.80f);
                effFogDen = Mathf.Max(effFogDen, Mathf.Lerp(0.0012f, 0.0028f, d));
                effBg = Color.Lerp(effBg, new Color(0.028f, 0.006f, 0.012f, 1f), d * 0.86f);
            }

            RenderSettings.fog = effFogDen > 0.00001f;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = effFogCol;
            RenderSettings.fogDensity = effFogDen;

            var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = effBg;
            }
        }

        void ApplyNightLightsWithFog(float effectiveLampShare)
        {
            bool useFog = Application.isPlaying && FogOfWarView.IsActive;
            lastAppliedFowActive = useFog;
            lastAppliedFowVersion = useFog ? FogOfWarView.TextureVersion : -1;
            if (Application.isPlaying)
                lastFowLightTime = Time.unscaledTimeAsDouble;

            bool useFrustum = false;
            if (Application.isPlaying && effectiveLampShare > 0.005f)
            {
                var cam = HudChrome.MainCamera;
                if (cam != null && cam.isActiveAndEnabled)
                {
                    GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
                    var ct = cam.transform;
                    lastCullCam = cam;
                    lastCullCamPos = ct.position;
                    lastCullCamRot = ct.rotation;
                    lastCullCamFov = cam.fieldOfView;
                    lastCullValid = true;
                    useFrustum = true;
                }
                else
                {
                    lastCullValid = false;
                    lastCullCam = null;
                }
            }
            else
            {
                lastCullValid = false;
                lastCullCam = null;
            }

            bool sampleFog = useFog && effectiveLampShare > 0.005f;
            bool corruptLamps = localMadnessDereal >= 0.16f && effectiveLampShare > 0.01f;
            float flickerT = Application.isPlaying ? Time.unscaledTime : 0f;
            float lampCorrupt01 = corruptLamps ? Mathf.Clamp01((localMadnessDereal - 0.16f) / 0.72f) : 0f;
            for (int i = 0; i < nightLights.Count; i++)
            {
                var nl = nightLights[i];
                if (nl == null) continue;
                if (useFrustum && !IsSphereInFrustum(frustumPlanes, nl.transform.position, nightLightCullRadius[i]))
                {
                    nl.ApplyNightShare(0f);
                    continue;
                }
                float vis = sampleFog
                    ? FogOfWarView.SampleSmoothVisibility(nightLightSimPos[i])
                    : 1f;
                float mult = 1f;
                bool useTint = false;
                Color tint = Color.white;
                if (localMadnessBlackout > 0.01f && vis > 0.05f)
                {
                    // Cascade streetlights off from the outer perimeter inward, preserving only lamps right at the safe sanctuary pool.
                    var lp = nl.transform.position;
                    float safeDx = lp.x - localMadnessLampPos.x;
                    float safeDz = lp.z - localMadnessLampPos.z;
                    float safeR = Mathf.Max(localMadnessLampRadius + 3.2f, 4.5f);
                    if (safeDx * safeDx + safeDz * safeDz <= safeR * safeR)
                    {
                        mult = 1.25f;
                    }
                    else
                    {
                        float hdx = lp.x - localMadnessHeroPos.x;
                        float hdz = lp.z - localMadnessHeroPos.z;
                        float distFromHero = Mathf.Sqrt(hdx * hdx + hdz * hdz);
                        float cutoffDist = Mathf.Lerp(26f, 0f, localMadnessBlackout);
                        mult = distFromHero >= cutoffDist ? 0f : Mathf.Lerp(1f, 0.15f, localMadnessBlackout);
                    }
                }
                else if (corruptLamps && vis > 0.05f)
                {
                    // City streetlights fracture as Fuyuki slips into distorted night: ~32% die out into dark gaps,
                    // ~38% turn eerie cold moonlit cyan-blue, and ~30% burn luminous pulsing crimson pools across wet asphalt.
                    int bucket = (i * 7 + 3) % 8;
                    bool deadLamp = (bucket == 0 || (bucket == 3 && lampCorrupt01 > 0.32f) || (bucket == 6 && lampCorrupt01 > 0.68f));
                    bool crimsonLamp = (bucket == 2 || (bucket == 5 && lampCorrupt01 > 0.25f) || (bucket == 7 && lampCorrupt01 > 0.74f));
                    if (deadLamp)
                    {
                        mult = Mathf.Lerp(1f, 0.0f, Mathf.Clamp01(lampCorrupt01 * 1.45f));
                    }
                    else
                    {
                        useTint = true;
                        if (crimsonLamp)
                        {
                            float pulse = 0.78f + 0.22f * Mathf.Sin(flickerT * (2.6f + (i % 4) * 0.9f) + i * 1.3f);
                            tint = Color.Lerp(new Color(0.96f, 0.58f, 0.46f, 1f), new Color(0.92f, 0.20f, 0.26f, 1f), Mathf.Clamp01(lampCorrupt01 * 1.15f));
                            mult = Mathf.Lerp(0.88f, 0.78f * pulse, lampCorrupt01);
                        }
                        else
                        {
                            tint = Color.Lerp(new Color(0.84f, 0.86f, 0.94f, 1f), new Color(0.46f, 0.72f, 1.00f, 1f), lampCorrupt01 * 0.92f);
                            mult = Mathf.Lerp(0.90f, 0.84f, lampCorrupt01);
                        }

                        var lp = nl.transform.position;
                        float dx = lp.x - localMadnessHeroPos.x;
                        float dz = lp.z - localMadnessHeroPos.z;
                        float distSq = dx * dx + dz * dz;
                        if (distSq < 324f) // within 18 m of Tohno
                        {
                            float prox = 1f - Mathf.Sqrt(distSq) / 18f;
                            float wave = Mathf.Sin(flickerT * (7.5f + (i % 5) * 2.1f) + i * 1.9f)
                                * Mathf.Sin(flickerT * (16.3f + (i % 3) * 3.7f) + i * 0.7f);
                            float dip = wave > 0.34f ? 0.10f : (0.72f + 0.28f * wave);
                            mult *= Mathf.Lerp(1f, dip, prox * (0.42f + 0.58f * lampCorrupt01));
                        }
                    }
                }
                nl.ApplyNightShareTinted(effectiveLampShare * vis * mult, tint, useTint);
            }
        }

        static bool IsSphereInFrustum(Plane[] planes, Vector3 center, float radius)
        {
            for (int i = 0; i < 6; i++)
            {
                if (planes[i].GetDistanceToPoint(center) < -radius)
                    return false;
            }
            return true;
        }

        void EnsureRuntimeGlowMaterials()
        {
            if (runtimeGlowMaterials.Count > 0 || glowEntries == null || glowEntries.Length == 0) return;
            var fowAwareShader = Shader.Find("Fbt/Map/FuyukiBuilding");
            for (int i = 0; i < glowEntries.Length; i++)
            {
                var src = glowEntries[i].Material;
                if (src == null || runtimeGlowMaterials.ContainsKey(src)) continue;
                var clone = new Material(src)
                {
                    name = src.name + " (MapSky Runtime)",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                // Route URP/Lit streetlamp & lantern glow clones through FbtLitPBR so Fog of War extinguishes lamp bulbs cleanly.
                if (fowAwareShader != null && clone.shader != null && clone.shader.name == "Universal Render Pipeline/Lit")
                {
                    clone.shader = fowAwareShader;
                    clone.EnableKeyword("_EMISSION");
                }
                runtimeGlowMaterials[src] = clone;
            }
            if (runtimeGlowMaterials.Count == 0) return;

            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var shared = ren.sharedMaterials;
                bool anyReplaced = false;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (shared[m] != null && runtimeGlowMaterials.ContainsKey(shared[m]))
                    {
                        anyReplaced = true;
                        break;
                    }
                }
                if (!anyReplaced) continue;
                var replaced = (Material[])shared.Clone();
                for (int m = 0; m < replaced.Length; m++)
                {
                    if (replaced[m] != null && runtimeGlowMaterials.TryGetValue(replaced[m], out var clone))
                        replaced[m] = clone;
                }
                swappedRenderers.Add((ren, shared));
                ren.sharedMaterials = replaced;
            }
        }

        void CleanupAllGlowOverrides()
        {
            for (int i = 0; i < swappedRenderers.Count; i++)
            {
                var (ren, originals) = swappedRenderers[i];
                if (ren != null) ren.sharedMaterials = originals;
            }
            swappedRenderers.Clear();
            foreach (var clone in runtimeGlowMaterials.Values)
            {
                if (clone == null) continue;
                if (Application.isPlaying) Destroy(clone);
                else DestroyImmediate(clone);
            }
            runtimeGlowMaterials.Clear();
            RestoreMaterialGlow();
        }

        void ClearDirtyIfSavedClean(Material mat)
        {
#if UNITY_EDITOR
            if (mat != null && savedMaterialGlow.TryGetValue(mat, out var saved) && !saved.wasDirty && UnityEditor.AssetDatabase.Contains(mat))
                UnityEditor.EditorUtility.ClearDirty(mat);
#endif
        }

        void SnapshotMaterialGlow(Material mat)
        {
            if (mat == null || savedMaterialGlow.ContainsKey(mat)) return;
            bool hasGlow = mat.HasProperty(GlowId);
            float glow = hasGlow ? mat.GetFloat(GlowId) : 0f;
            bool hasEmission = mat.HasProperty(EmissionColorId);
            Color emission = hasEmission ? mat.GetColor(EmissionColorId) : Color.black;
            bool wasDirty = false;
#if UNITY_EDITOR
            wasDirty = UnityEditor.EditorUtility.IsDirty(mat);
#endif
            savedMaterialGlow[mat] = (hasGlow, glow, hasEmission, emission, wasDirty);
        }

        void RestoreMaterialGlow()
        {
            foreach (var kv in savedMaterialGlow)
            {
                var mat = kv.Key;
                if (mat == null) continue;
                var (hasGlow, glow, hasEmission, emission, wasDirty) = kv.Value;
                if (hasGlow && mat.HasProperty(GlowId)) mat.SetFloat(GlowId, glow);
                if (hasEmission && mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, emission);
#if UNITY_EDITOR
                if (!wasDirty && UnityEditor.AssetDatabase.Contains(mat))
                    UnityEditor.EditorUtility.ClearDirty(mat);
#endif
            }
            savedMaterialGlow.Clear();
        }
    }
}
