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
            if (dirty)
            {
                PushValues();
            }
            else if (Application.isPlaying && currentNightShare * curLampScale > 0.005f)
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
                    ApplyNightLightsWithFog(currentNightShare * curLampScale);
                }
            }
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
            if (!Application.isPlaying && initialPreset != preset.PresetName)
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
            return presets != null && presets.Length > 0 ? presets[0] : null;
        }

        MapSkyPreset EnsureMansionPreset()
        {
            if (runtimeMansionPreset != null) return runtimeMansionPreset;
            var p = ScriptableObject.CreateInstance<MapSkyPreset>();
            p.hideFlags = HideFlags.HideAndDontSave;
            p.PresetName = "mansion";
            p.SunAngles = new Vector2(52f, 152f);
            p.SunColor = new Color(1.00f, 0.96f, 0.89f, 1f);
            p.SunIntensity = 0.92f;
            p.AmbientColor = new Color(0.46f, 0.47f, 0.52f, 1f);
            p.AmbientIntensity = 1.0f;
            p.BackgroundColor = new Color(0.045f, 0.042f, 0.052f, 1f);
            p.FogColor = new Color(0.06f, 0.055f, 0.068f, 1f);
            p.FogDensity = 0.0007f;
            p.LampShare = 0f;
            runtimeMansionPreset = p;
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
            float effectiveLampShare = currentNightShare * curLampScale;
            Shader.SetGlobalFloat(MapNightShareId, effectiveLampShare);

            bool suppressLighting = Application.isPlaying && SuppressMapSkyLighting;
            if (!suppressLighting)
            {
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.Euler(curAngles.x, curAngles.y, 0f);
                    sun.color = curSunColor;
                    sun.intensity = curSunIntensity;
                }

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = curAmbient * curAmbientIntensity;
            }
            bool backdropLocked = Application.isPlaying && FollowCamera.BlackBackdropActive;
            if (!backdropLocked)
                ApplyBackdropSettings();

            ApplyNightLightsWithFog(effectiveLampShare);

            if (glowEntries != null && glowEntries.Length > 0)
            {
                bool useRuntimeClones = Application.isPlaying;
                if (useRuntimeClones) EnsureRuntimeGlowMaterials();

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
            RenderSettings.fog = curFogDensity > 0.00001f;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = curFogColor;
            RenderSettings.fogDensity = curFogDensity;

            var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = curBackground;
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
                nl.ApplyNightShare(effectiveLampShare * vis);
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
