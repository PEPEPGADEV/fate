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
        public static readonly string[] RoundOrder = { "sunset", "night", "dawn", "day" };

        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int MapNightShareId = Shader.PropertyToID("_MapNightShare");

        [SerializeField] Light sun;
        [SerializeField] MapSkyPreset[] presets = Array.Empty<MapSkyPreset>();
        [SerializeField] string initialPreset = "day";
        [SerializeField] GlowEntry[] glowEntries = Array.Empty<GlowEntry>();

        readonly List<MapNightLight> allNightLights = new List<MapNightLight>();
        readonly List<MapNightLight> nightLights = new List<MapNightLight>();

        MapSkyPreset currentPreset;
        MapSkyPreset toPreset;
        float transitionElapsed;
        float transitionDuration;
        float currentNightShare;

        Vector2 curAngles, startAngles;
        Color curSunColor, startSunColor;
        float curSunIntensity, startSunIntensity;
        Color curAmbient, startAmbient;
        float curAmbientIntensity, startAmbientIntensity;
        Color curBackground, startBackground;
        Color curFogColor, startFogColor;
        float curFogDensity, startFogDensity;
        float startNightShare;

        public string CurrentPresetName => currentPreset != null ? currentPreset.PresetName : initialPreset;
        public float NightShare => currentNightShare;
        public MapSkyPreset[] Presets => presets;

        public static string PresetForRound(int roundNumber) =>
            RoundOrder[Mathf.Max(roundNumber - 1, 0) % RoundOrder.Length];

        void OnEnable()
        {
            CollectReferences();
            var p = FindPreset(initialPreset);
            if (p != null) ApplyImmediate(p);
        }

        void Update()
        {
            if (toPreset == null || transitionDuration <= 0f) return;
            transitionElapsed += Application.isPlaying ? (VfxPlayer.Paused ? 0f : Time.deltaTime * ViewClock.GlobalTimeScale) : 0.016f;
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

            PushValues();
            if (t >= 1f)
            {
                currentPreset = toPreset;
                toPreset = null;
            }
        }

        public void Configure(Light sunLight, MapSkyPreset[] skyPresets, GlowEntry[] nightGlowEntries, string startPreset = "day")
        {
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
                if (hasArenaNav)
                {
                    var lightComp = nl.GetComponent<Light>();
                    float reachUnits = ((lightComp != null ? lightComp.range : 6f) + 3.5f) / WorldScale.MetersPerUnit;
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
            }
        }

        public void Apply(string presetName, float seconds = 2f)
        {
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
            if (presets == null) return null;
            foreach (var p in presets)
            {
                if (p != null && string.Equals(p.PresetName, presetName, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return presets.Length > 0 ? presets[0] : null;
        }

        void PushValues()
        {
            Shader.SetGlobalFloat(MapNightShareId, currentNightShare);

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(curAngles.x, curAngles.y, 0f);
                sun.color = curSunColor;
                sun.intensity = curSunIntensity;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = curAmbient * curAmbientIntensity;
            RenderSettings.fog = curFogDensity > 0.00001f;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = curFogColor;
            RenderSettings.fogDensity = curFogDensity;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = curBackground;
            }

            for (int i = 0; i < nightLights.Count; i++)
            {
                if (nightLights[i] != null)
                    nightLights[i].ApplyNightShare(currentNightShare);
            }

            if (glowEntries != null)
            {
                for (int i = 0; i < glowEntries.Length; i++)
                {
                    var e = glowEntries[i];
                    if (e.Material == null) continue;
                    if (e.UseShaderGlow && e.Material.HasProperty(GlowId))
                    {
                        e.Material.SetFloat(GlowId, Mathf.Lerp(e.DayGlow, e.NightGlow, currentNightShare));
                    }
                    else if (e.Material.HasProperty(EmissionColorId))
                    {
                        e.Material.SetColor(EmissionColorId, Color.Lerp(e.DayEmission, e.NightEmission, currentNightShare));
                    }
                }
            }
        }
    }
}
