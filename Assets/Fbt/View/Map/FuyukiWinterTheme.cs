using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Runtime seasonal controller for the Winter Fuyuki map variant:
    /// pushes global winter shader uniforms (<c>_FbtWinterAmount</c>), transparently swaps
    /// active Arena URP/Lit renderers to cached <c>Fbt/Map/FuyukiBuilding</c> runtime clones with
    /// surface-aware <c>_WinterSnowScale</c> (full snow on turf/lawns/flowers, patchy drifted snow
    /// on walkways/stairs/bridges, sculpted rooftop snow on buildings/props), toggles <see cref="MapSky"/>
    /// winter lighting presets, and drives gentle camera-anchored 3D snowfall that respects Fog of War,
    /// pause state, and non-Arena zones (Mansion, Duel, UBW, AOTK, Len Snowstorm).
    /// </summary>
    public static class FuyukiWinterTheme
    {
        static readonly int IdWinterAmount = Shader.PropertyToID("_FbtWinterAmount");
        static readonly int IdWinterParams = Shader.PropertyToID("_FbtWinterParams");
        static readonly int IdWinterSnowScale = Shader.PropertyToID("_WinterSnowScale");

        static readonly int IdBaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdSmoothness = Shader.PropertyToID("_Smoothness");
        static readonly int IdMetallic = Shader.PropertyToID("_Metallic");
        static readonly int IdCutoff = Shader.PropertyToID("_Cutoff");
        static readonly int IdCull = Shader.PropertyToID("_Cull");
        static readonly int IdBumpMap = Shader.PropertyToID("_BumpMap");
        static readonly int IdBumpScale = Shader.PropertyToID("_BumpScale");
        static readonly int IdEmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int IdEmissionMap = Shader.PropertyToID("_EmissionMap");

        static readonly int IdGroundY = Shader.PropertyToID("_GroundY");
        static readonly int IdGroundFadeStart = Shader.PropertyToID("_GroundFadeStart");
        static readonly int IdGroundFadeHeight = Shader.PropertyToID("_GroundFadeHeight");
        static readonly int IdCameraNearFade = Shader.PropertyToID("_CameraNearFade");
        static readonly int IdFowDimColor = Shader.PropertyToID("_FowDimColor");
        static readonly int IdFowMinAlpha = Shader.PropertyToID("_FowMinAlpha");

        static readonly Vector2 SnowWindDirXZ = new Vector2(-0.55f, -0.835f).normalized;

        readonly struct MaterialSwapKey : IEquatable<MaterialSwapKey>
        {
            public readonly Material Source;
            public readonly int SnowBucket;

            public MaterialSwapKey(Material source, int snowBucket)
            {
                Source = source;
                SnowBucket = snowBucket;
            }

            public bool Equals(MaterialSwapKey other) => ReferenceEquals(Source, other.Source) && SnowBucket == other.SnowBucket;
            public override bool Equals(object obj) => obj is MaterialSwapKey other && Equals(other);
            public override int GetHashCode() => ((Source != null ? Source.GetInstanceID() : 0) * 397) ^ SnowBucket;
        }

        // SnowScale buckets: 0 = emissive/none (0.0), 1 = walkable stone/stairs (0.50), 2 = buildings/roofs (1.05), 3 = turf/foliage/sand (1.65)
        static readonly float[] BucketSnowScales = { 0f, 0.50f, 1.05f, 1.65f };

        static readonly Dictionary<MaterialSwapKey, Material> winterMaterialCache = new Dictionary<MaterialSwapKey, Material>(256);
        static readonly List<(Renderer Renderer, Material[] Originals)> swappedArenaRenderers = new List<(Renderer, Material[])>(512);
        static readonly HashSet<Renderer> swappedRendererSet = new HashSet<Renderer>();
        static readonly List<(Renderer Renderer, Material[] Originals, Material[] Swapped)> cachedStaticArenaSwaps = new List<(Renderer, Material[], Material[])>(512);
        static MapWorld cachedStaticArenaMap;

        static MapWorld boundMap;
        static Transform dynamicPropsRoot;
        static bool winterApplied;
        static bool snowVisualsAllowed = true;
        static Shader fuyukiBuildingShader;

        // Gentle atmospheric snowfall rig (camera-anchored, FoW-aware, zero floor clipping).
        static GameObject snowRoot;
        static Texture2D flakeAtlasTex;
        static Material snowFlakeMat;
        static ParticleSystem wideSnowPs;
        static ParticleSystem nearSnowPs;
        static Vector3 lastSnowFocus;
        static bool hasSnowFocus;
        static bool lastCloseCameraMode;
        static float winterTime;
        static bool devourSwapRequired;
        static bool delusionSwapRequired;
        static bool arenaMaterialsSwapped;

#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        public static bool IsActive => winterApplied;

        internal static void SetDynamicPropsRoot(Transform root)
        {
            if (dynamicPropsRoot == root) return;
            dynamicPropsRoot = root;
            if (arenaMaterialsSwapped && root != null)
                ApplyMaterialSwapsUnder(root);
        }

        internal static void RefreshDynamicRenderer(Renderer r)
        {
            if (!arenaMaterialsSwapped || r == null) return;
            TrySwapRenderer(r);
        }

        public static void Sync(MapWorld map, MapSky sky, bool winterEnabled, float dt, bool allowSnowParticles = true)
        {
            EnsureEditorReloadHook();
            bool inArenaZone = map == null
                || string.IsNullOrEmpty(map.ShownZone)
                || string.Equals(map.ShownZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            bool shouldBeWinter = winterEnabled && map != null && inArenaZone && !map.IsBackdropHidden;

            if (map != boundMap)
            {
                if (arenaMaterialsSwapped) RestoreAllMaterialSwaps();
                arenaMaterialsSwapped = false;
                boundMap = map;
            }

            winterApplied = shouldBeWinter;
            SyncArenaMaterialSwaps(map, inArenaZone);

            if (sky != null)
                sky.SetWinterMode(shouldBeWinter, Application.isPlaying ? 0.55f : 0f);

            bool paused = Application.isPlaying && VfxPlayer.Paused;
            if (shouldBeWinter && !paused && dt > 0f)
                winterTime += dt;

            Shader.SetGlobalFloat(IdWinterAmount, shouldBeWinter ? 1f : 0f);
            Shader.SetGlobalVector(IdWinterParams, shouldBeWinter ? new Vector4(winterTime, 1f, 1f, 0f) : Vector4.zero);
            FuyukiWinterFestiveProps.Sync(map, sky, shouldBeWinter);

            snowVisualsAllowed = allowSnowParticles;
            if (Application.isPlaying)
                UpdateSnowfall(map, shouldBeWinter && snowVisualsAllowed, paused);
            else if (snowRoot != null && snowRoot.activeSelf)
                snowRoot.SetActive(false);
        }

        internal static void SetDevourMaterialSwapRequired(MapWorld map, bool required)
        {
            EnsureEditorReloadHook();
            if (map != null && boundMap == null) boundMap = map;
            var targetMap = map != null ? map : boundMap;
            devourSwapRequired = required && targetMap != null;
            bool inArenaZone = targetMap == null
                || string.IsNullOrEmpty(targetMap.ShownZone)
                || string.Equals(targetMap.ShownZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            SyncArenaMaterialSwaps(targetMap, inArenaZone);
        }

        internal static void SetDelusionMaterialSwapRequired(MapWorld map, bool required)
        {
            EnsureEditorReloadHook();
            if (map != null && boundMap == null) boundMap = map;
            var targetMap = map != null ? map : boundMap;
            delusionSwapRequired = required && targetMap != null;
            bool inArenaZone = targetMap == null
                || string.IsNullOrEmpty(targetMap.ShownZone)
                || string.Equals(targetMap.ShownZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            SyncArenaMaterialSwaps(targetMap, inArenaZone);
        }

        static void SyncArenaMaterialSwaps(MapWorld map, bool inArenaZone)
        {
            bool needSwap = (winterApplied || devourSwapRequired || delusionSwapRequired) && map != null && inArenaZone && !map.IsBackdropHidden;
            if (needSwap == arenaMaterialsSwapped) return;
            arenaMaterialsSwapped = needSwap;
            if (needSwap)
                ApplyArenaWinterMaterials(map);
            else
                RestoreAllMaterialSwaps();
        }

        public static void ApplyEditModePreview(MapWorld map, MapSky sky, bool winterEnabled)
        {
            Sync(map, sky, winterEnabled, 0f, allowSnowParticles: false);
        }

        public static void PreviewSnowfallAtCamera(Camera cam, MapWorld map)
        {
            if (!winterApplied || cam == null) return;
            EnsureSnowfallBuilt();
            if (snowRoot == null) return;
            snowRoot.SetActive(true);
            AlignSnowfallToCamera(cam, map, out float groundY, out bool closeMode);
            if (snowFlakeMat != null)
            {
                snowFlakeMat.SetFloat(IdGroundY, groundY);
                snowFlakeMat.SetVector(IdCameraNearFade, closeMode ? new Vector4(1.4f, 3.0f, 0f, 0f) : new Vector4(2.8f, 5.6f, 0f, 0f));
            }
            ConfigureSnowRates(closeMode);
            PrewarmAndPlay(wideSnowPs);
            PrewarmAndPlay(nearSnowPs);
        }

        public static void ConfigureMinimapBakeCamera(Camera cam)
        {
            if (cam == null) return;
            cam.depthTextureMode |= DepthTextureMode.Depth;
            var urpData = cam.GetUniversalAdditionalCameraData();
            if (urpData != null)
            {
                urpData.requiresDepthOption = CameraOverrideOption.On;
                urpData.renderPostProcessing = false;
            }
        }

        public static void Dispose()
        {
            FuyukiWinterFestiveProps.Dispose();
            devourSwapRequired = false;
            delusionSwapRequired = false;
            arenaMaterialsSwapped = false;
            RestoreAllMaterialSwaps();
            Shader.SetGlobalFloat(IdWinterAmount, 0f);
            Shader.SetGlobalVector(IdWinterParams, Vector4.zero);
            if (MapSky.Current != null)
                MapSky.Current.SetWinterMode(false, 0f);

            foreach (var mat in winterMaterialCache.Values)
            {
                if (mat == null) continue;
                if (Application.isPlaying) Object.Destroy(mat);
                else Object.DestroyImmediate(mat);
            }
            winterMaterialCache.Clear();

            if (snowRoot != null)
            {
                if (Application.isPlaying) Object.Destroy(snowRoot);
                else Object.DestroyImmediate(snowRoot);
                snowRoot = null;
            }
            ViewRuntimeUtils.DestroySafe(ref flakeAtlasTex);
            ViewRuntimeUtils.DestroySafe(ref snowFlakeMat);
            wideSnowPs = null;
            nearSnowPs = null;
            boundMap = null;
            cachedStaticArenaMap = null;
            cachedStaticArenaSwaps.Clear();
            dynamicPropsRoot = null;
            winterApplied = false;
            hasSnowFocus = false;
            winterTime = 0f;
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

        internal static void PrewarmArenaMaterialSwapCache(MapWorld map)
        {
            EnsureEditorReloadHook();
            var targetMap = map != null ? map : boundMap;
            if (targetMap == null || cachedStaticArenaMap == targetMap) return;
            if (fuyukiBuildingShader == null)
                fuyukiBuildingShader = Shader.Find("Fbt/Map/FuyukiBuilding");
            if (fuyukiBuildingShader == null) return;

            cachedStaticArenaSwaps.Clear();
            cachedStaticArenaMap = targetMap;
            CacheStaticSwapsUnder(targetMap.ArenaBase);
            CacheStaticSwapsUnder(targetMap.Relief);
            CacheStaticSwapsUnder(targetMap.River);
            CacheStaticSwapsUnder(targetMap.CityDress);
            CacheStaticSwapsUnder(targetMap.Trees);
            CacheStaticSwapsUnder(targetMap.OutskirtsPort);
        }

        static void CacheStaticSwapsUnder(Transform root)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                bool needsSwap = false;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (IsConvertibleUrpLit(shared[m]))
                    {
                        needsSwap = true;
                        break;
                    }
                }
                if (!needsSwap) continue;

                string objName = r.gameObject.name;
                var replaced = new Material[shared.Length];
                for (int m = 0; m < shared.Length; m++)
                {
                    var orig = shared[m];
                    replaced[m] = IsConvertibleUrpLit(orig) ? GetOrCreateWinterCopy(orig, objName) : orig;
                }
                cachedStaticArenaSwaps.Add((r, shared, replaced));
            }
        }

        static void ApplyArenaWinterMaterials(MapWorld map)
        {
            if (map == null) return;
            map.ResetOccluderMaterialCache();
            PrewarmArenaMaterialSwapCache(map);
            if (fuyukiBuildingShader == null) return;

            for (int i = 0; i < cachedStaticArenaSwaps.Count; i++)
            {
                var (r, originals, swapped) = cachedStaticArenaSwaps[i];
                if (r == null || !r.enabled || swappedRendererSet.Contains(r)) continue;
                swappedArenaRenderers.Add((r, originals));
                swappedRendererSet.Add(r);
                r.sharedMaterials = swapped;
            }
            if (dynamicPropsRoot != null)
                ApplyMaterialSwapsUnder(dynamicPropsRoot);
        }

        static void ApplyMaterialSwapsUnder(Transform root)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(includeInactive: false);
            for (int i = 0; i < renderers.Length; i++)
                TrySwapRenderer(renderers[i]);
        }

        static void TrySwapRenderer(Renderer r)
        {
            if (r == null || !r.enabled || swappedRendererSet.Contains(r)) return;
            var shared = r.sharedMaterials;
            if (shared == null || shared.Length == 0) return;

            bool needsSwap = false;
            for (int m = 0; m < shared.Length; m++)
            {
                if (IsConvertibleUrpLit(shared[m]))
                {
                    needsSwap = true;
                    break;
                }
            }
            if (!needsSwap) return;

            string objName = r.gameObject.name;
            var replaced = new Material[shared.Length];
            for (int m = 0; m < shared.Length; m++)
            {
                var orig = shared[m];
                replaced[m] = IsConvertibleUrpLit(orig) ? GetOrCreateWinterCopy(orig, objName) : orig;
            }
            swappedArenaRenderers.Add((r, shared));
            swappedRendererSet.Add(r);
            r.sharedMaterials = replaced;
        }

        static void RestoreAllMaterialSwaps()
        {
            if (boundMap != null)
                boundMap.ResetOccluderMaterialCache();

            for (int i = swappedArenaRenderers.Count - 1; i >= 0; i--)
            {
                var (r, originals) = swappedArenaRenderers[i];
                if (r != null && originals != null)
                    r.sharedMaterials = originals;
            }
            swappedArenaRenderers.Clear();
            swappedRendererSet.Clear();
        }

        static bool IsConvertibleUrpLit(Material m)
        {
            if (m == null || m.shader == null) return false;
            if (m.renderQueue >= (int)RenderQueue.Transparent) return false;
            return string.Equals(m.shader.name, "Universal Render Pipeline/Lit", StringComparison.Ordinal);
        }

        static Material GetOrCreateWinterCopy(Material orig, string objName)
        {
            int bucket = ClassifySnowBucket(orig.name, objName);
            var key = new MaterialSwapKey(orig, bucket);
            if (winterMaterialCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            if (fuyukiBuildingShader == null)
                fuyukiBuildingShader = Shader.Find("Fbt/Map/FuyukiBuilding");
            if (fuyukiBuildingShader == null)
                return orig;

            var copy = new Material(fuyukiBuildingShader)
            {
                name = $"{orig.name} (Winter)",
                hideFlags = HideFlags.HideAndDontSave,
            };

            if (orig.HasProperty(IdBaseMap))
            {
                var tex = orig.GetTexture(IdBaseMap);
                if (tex != null) copy.SetTexture(IdBaseMap, tex);
                copy.SetTextureScale(IdBaseMap, orig.GetTextureScale(IdBaseMap));
                copy.SetTextureOffset(IdBaseMap, orig.GetTextureOffset(IdBaseMap));
            }
            if (orig.HasProperty(IdBaseColor)) copy.SetColor(IdBaseColor, orig.GetColor(IdBaseColor));
            if (orig.HasProperty(IdSmoothness)) copy.SetFloat(IdSmoothness, orig.GetFloat(IdSmoothness));
            if (orig.HasProperty(IdMetallic)) copy.SetFloat(IdMetallic, orig.GetFloat(IdMetallic));
            if (orig.HasProperty(IdCull)) copy.SetFloat(IdCull, orig.GetFloat(IdCull));
            if (orig.IsKeywordEnabled("_ALPHATEST_ON"))
            {
                copy.EnableKeyword("_ALPHATEST_ON");
                if (orig.HasProperty(IdCutoff)) copy.SetFloat(IdCutoff, orig.GetFloat(IdCutoff));
                copy.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (orig.IsKeywordEnabled("_NORMALMAP") && orig.HasProperty(IdBumpMap))
            {
                var bump = orig.GetTexture(IdBumpMap);
                if (bump != null)
                {
                    copy.SetTexture(IdBumpMap, bump);
                    if (orig.HasProperty(IdBumpScale)) copy.SetFloat(IdBumpScale, orig.GetFloat(IdBumpScale));
                    copy.EnableKeyword("_NORMALMAP");
                }
            }
            if (orig.IsKeywordEnabled("_EMISSION") && orig.HasProperty(IdEmissionColor))
            {
                copy.SetColor(IdEmissionColor, orig.GetColor(IdEmissionColor));
                if (orig.HasProperty(IdEmissionMap))
                {
                    var emTex = orig.GetTexture(IdEmissionMap);
                    if (emTex != null) copy.SetTexture(IdEmissionMap, emTex);
                }
                copy.EnableKeyword("_EMISSION");
            }

            copy.SetFloat(IdWinterSnowScale, BucketSnowScales[bucket]);
            winterMaterialCache[key] = copy;
            return copy;
        }

        static int ClassifySnowBucket(string matName, string objName)
        {
            string m = matName ?? "";
            string o = objName ?? "";

            // Bucket 0: Pure emissive fixtures & neon drink fronts (zero snow coating).
            if (ContainsOrdinalIgnoreCase(m, "lantern_glow")
                || ContainsOrdinalIgnoreCase(m, "amber_glow")
                || ContainsOrdinalIgnoreCase(m, "violet_glow")
                || ContainsOrdinalIgnoreCase(m, "vending_drinks")
                || ContainsOrdinalIgnoreCase(m, "ember_glow")
                || string.Equals(m, "light_073", StringComparison.OrdinalIgnoreCase))
                return 0;

            // Bucket 3: Turf, lawns, sand, flowers, ferns, lilypads, ivy, green outskirts fields -> deep snowpack.
            if (ContainsOrdinalIgnoreCase(m, "_turf")
                || ContainsOrdinalIgnoreCase(m, "_lawn")
                || ContainsOrdinalIgnoreCase(m, "_sand")
                || ContainsOrdinalIgnoreCase(m, "_ivy")
                || ContainsOrdinalIgnoreCase(m, "fern")
                || ContainsOrdinalIgnoreCase(m, "flower")
                || ContainsOrdinalIgnoreCase(m, "lilypad")
                || ContainsOrdinalIgnoreCase(m, "planter_blossom")
                || ContainsOrdinalIgnoreCase(m, "plants_journey")
                || ContainsOrdinalIgnoreCase(o, "outskirts_fields"))
                return 3;

            // Bucket 1: Walkable sidewalks, curbs, stairs, bridge decks, canal stonework -> patchy wind-swept snow keeping clear footing.
            if (ContainsOrdinalIgnoreCase(m, "road_walk")
                || ContainsOrdinalIgnoreCase(m, "road_curb")
                || ContainsOrdinalIgnoreCase(m, "road_008")
                || ContainsOrdinalIgnoreCase(m, "bridgepavement")
                || ContainsOrdinalIgnoreCase(m, "bridge_asphalt")
                || ContainsOrdinalIgnoreCase(m, "bridge_yellow")
                || ContainsOrdinalIgnoreCase(m, "school_court")
                || ContainsOrdinalIgnoreCase(m, "flagstone")
                || ContainsOrdinalIgnoreCase(m, "stonefloor")
                || ContainsOrdinalIgnoreCase(o, "jp_stone_bridge")
                || ContainsOrdinalIgnoreCase(o, "jp_river_banks")
                || ContainsOrdinalIgnoreCase(o, "extra_stairs")
                || ContainsOrdinalIgnoreCase(o, "sr_canal_coping")
                || string.Equals(m, "lit_077", StringComparison.OrdinalIgnoreCase)
                || string.Equals(m, "lit_078", StringComparison.OrdinalIgnoreCase)
                || string.Equals(m, "lit_079", StringComparison.OrdinalIgnoreCase)
                || string.Equals(m, "lit_103", StringComparison.OrdinalIgnoreCase)
                || string.Equals(m, "lit_109", StringComparison.OrdinalIgnoreCase))
                return 1;

            // Bucket 2: Buildings, rooftops, walls, cars, benches, monuments, bridges, containers -> sculpted rooftop/ledge snowpack.
            return 2;
        }

        static bool ContainsOrdinalIgnoreCase(string haystack, string needle) =>
            !string.IsNullOrEmpty(haystack) && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;

        static void UpdateSnowfall(MapWorld map, bool showSnow, bool paused)
        {
            if (!showSnow)
            {
                if (snowRoot != null && snowRoot.activeSelf)
                    snowRoot.SetActive(false);
                hasSnowFocus = false;
                return;
            }

            EnsureSnowfallBuilt();
            if (snowRoot == null) return;

            bool justEnabled = !snowRoot.activeSelf;
            if (justEnabled) snowRoot.SetActive(true);

            var cam = HudChrome.MainCamera ?? Camera.main;
            bool jumped = AlignSnowfallToCamera(cam, map, out float groundY, out bool closeMode);

            if (snowFlakeMat != null)
            {
                snowFlakeMat.SetFloat(IdGroundY, groundY);
                snowFlakeMat.SetVector(IdCameraNearFade, closeMode ? new Vector4(1.4f, 3.0f, 0f, 0f) : new Vector4(2.8f, 5.6f, 0f, 0f));
            }

            if (closeMode != lastCloseCameraMode)
            {
                lastCloseCameraMode = closeMode;
                ConfigureSnowRates(closeMode);
            }

            float simSpeed = paused ? 0f : 1f;
            SetPsSpeed(wideSnowPs, simSpeed);
            SetPsSpeed(nearSnowPs, simSpeed);

            if (justEnabled || jumped
                || (wideSnowPs != null && !wideSnowPs.isPlaying)
                || (nearSnowPs != null && !nearSnowPs.isPlaying))
            {
                PrewarmAndPlay(wideSnowPs);
                PrewarmAndPlay(nearSnowPs);
            }
        }

        static void EnsureSnowfallBuilt()
        {
            if (snowRoot != null) return;
            EnsureEditorReloadHook();

            var snowShader = Resources.Load<Shader>("LenBlizzardSnow")
                ?? Shader.Find("Fbt/LenBlizzardSnow")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (snowShader == null) return;

            flakeAtlasTex = BuildGentleSnowflakeAtlas(128);
            snowFlakeMat = new Material(snowShader) { name = "FuyukiWinterSnowflakeMat", hideFlags = HideFlags.HideAndDontSave };
            if (snowFlakeMat.HasProperty(IdBaseMap)) snowFlakeMat.SetTexture(IdBaseMap, flakeAtlasTex);
            if (snowFlakeMat.HasProperty("_MainTex")) snowFlakeMat.SetTexture("_MainTex", flakeAtlasTex);
            if (snowFlakeMat.HasProperty(IdBaseColor)) snowFlakeMat.SetColor(IdBaseColor, new Color(0.95f, 0.98f, 1.00f, 0.86f));
            if (snowFlakeMat.HasProperty(IdGroundY)) snowFlakeMat.SetFloat(IdGroundY, 0f);
            if (snowFlakeMat.HasProperty(IdGroundFadeStart)) snowFlakeMat.SetFloat(IdGroundFadeStart, 0.18f);
            if (snowFlakeMat.HasProperty(IdGroundFadeHeight)) snowFlakeMat.SetFloat(IdGroundFadeHeight, 0.95f);
            if (snowFlakeMat.HasProperty(IdCameraNearFade)) snowFlakeMat.SetVector(IdCameraNearFade, new Vector4(2.8f, 5.6f, 0f, 0f));
            if (snowFlakeMat.HasProperty(IdFowDimColor)) snowFlakeMat.SetColor(IdFowDimColor, new Color(0.76f, 0.84f, 0.94f, 1f));
            if (snowFlakeMat.HasProperty(IdFowMinAlpha)) snowFlakeMat.SetFloat(IdFowMinAlpha, 0.52f);

            snowRoot = new GameObject("FuyukiWinterSnowfall") { hideFlags = HideFlags.HideAndDontSave };
            wideSnowPs = BuildSnowSystem(snowRoot.transform, "WinterSnowWide", snowFlakeMat,
                maxParticles: 520, rate: 95f, minLife: 4.0f, maxLife: 6.2f,
                minSize: 0.065f, maxSize: 0.135f,
                boxSize: new Vector3(36f, 6f, 32f),
                fallSpeedMin: -2.9f, fallSpeedMax: -1.8f,
                windSpeedMin: 1.0f, windSpeedMax: 1.85f,
                alphaMin: 0.56f, alphaMax: 0.82f);
            nearSnowPs = BuildSnowSystem(snowRoot.transform, "WinterSnowNear", snowFlakeMat,
                maxParticles: 140, rate: 24f, minLife: 2.8f, maxLife: 4.5f,
                minSize: 0.045f, maxSize: 0.095f,
                boxSize: new Vector3(14f, 4.5f, 12f),
                fallSpeedMin: -2.4f, fallSpeedMax: -1.5f,
                windSpeedMin: 0.8f, windSpeedMax: 1.5f,
                alphaMin: 0.45f, alphaMax: 0.72f);

            snowRoot.SetActive(false);
        }

        static ParticleSystem BuildSnowSystem(
            Transform parent, string name, Material mat,
            int maxParticles, float rate, float minLife, float maxLife,
            float minSize, float maxSize, Vector3 boxSize,
            float fallSpeedMin, float fallSpeedMax,
            float windSpeedMin, float windSpeedMax,
            float alphaMin, float alphaMax)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.88f, 0.94f, 1.00f, alphaMin),
                new Color(1.00f, 1.00f, 1.00f, alphaMax));

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(SnowWindDirXZ.x * windSpeedMax, SnowWindDirXZ.x * windSpeedMin);
            vel.y = new ParticleSystem.MinMaxCurve(fallSpeedMin, fallSpeedMax);
            vel.z = new ParticleSystem.MinMaxCurve(SnowWindDirXZ.y * windSpeedMax, SnowWindDirXZ.y * windSpeedMin);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.42f;
            noise.frequency = 0.28f;
            noise.scrollSpeed = 0.22f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.14f), new GradientAlphaKey(1f, 0.78f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 2;
            tsa.numTilesY = 2;
            tsa.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            tsa.cycleCount = 1;
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static void ConfigureSnowRates(bool closeMode)
        {
            if (wideSnowPs != null)
            {
                var main = wideSnowPs.main;
                main.startSize = closeMode
                    ? new ParticleSystem.MinMaxCurve(0.030f, 0.064f)
                    : new ParticleSystem.MinMaxCurve(0.062f, 0.125f);
                var em = wideSnowPs.emission;
                em.rateOverTime = closeMode ? 44f : 92f;
                var sh = wideSnowPs.shape;
                sh.scale = closeMode ? new Vector3(16f, 4.5f, 14f) : new Vector3(36f, 6f, 32f);
            }
            if (nearSnowPs != null)
            {
                var main = nearSnowPs.main;
                main.startSize = closeMode
                    ? new ParticleSystem.MinMaxCurve(0.022f, 0.046f)
                    : new ParticleSystem.MinMaxCurve(0.044f, 0.088f);
                var em = nearSnowPs.emission;
                em.rateOverTime = closeMode ? 16f : 22f;
                var sh = nearSnowPs.shape;
                sh.scale = closeMode ? new Vector3(7.0f, 3.0f, 7.0f) : new Vector3(14f, 4.5f, 12f);
            }
        }

        static bool AlignSnowfallToCamera(Camera cam, MapWorld map, out float groundY, out bool closeMode)
        {
            Vector3 camPos = cam != null ? cam.transform.position : new Vector3(0f, 18f, -12f);
            Vector3 camFwd = cam != null ? cam.transform.forward : new Vector3(0f, -0.78f, 0.62f).normalized;
            float baseGround = map != null ? map.GroundHeightWorld(camPos.x, camPos.z) : 0f;
            float camAlt = camPos.y - baseGround;
            closeMode = camAlt < 5.5f;

            Vector3 focus;
            if (closeMode)
            {
                focus = camPos + camFwd * 5.2f;
                groundY = map != null ? map.GroundHeightWorld(focus.x, focus.z) : baseGround;
                focus.y = groundY;
            }
            else if (camFwd.y < -0.10f)
            {
                float t = Mathf.Clamp((baseGround - camPos.y) / camFwd.y, 4f, 55f);
                focus = camPos + camFwd * t;
                groundY = map != null ? map.GroundHeightWorld(focus.x, focus.z) : baseGround;
                focus.y = groundY;
            }
            else
            {
                focus = new Vector3(camPos.x, baseGround, camPos.z);
                groundY = baseGround;
            }

            Vector3 upwind = new Vector3(-SnowWindDirXZ.x, 0f, -SnowWindDirXZ.y);
            if (wideSnowPs != null)
            {
                wideSnowPs.transform.position = closeMode
                    ? focus + upwind * 2.5f + Vector3.up * 5.2f
                    : focus + upwind * 4.5f + Vector3.up * 10.5f;
            }
            if (nearSnowPs != null)
            {
                Vector3 nearPos = closeMode
                    ? camPos + camFwd * 4.2f + upwind * 1.4f + Vector3.up * 2.4f
                    : camPos + camFwd * 9.0f + upwind * 2.5f + Vector3.up * 2.6f;
                nearPos.y = Mathf.Max(groundY + (closeMode ? 2.4f : 5.5f), nearPos.y);
                nearSnowPs.transform.position = nearPos;
            }

            bool jumped = !hasSnowFocus || (focus - lastSnowFocus).sqrMagnitude > 24f * 24f;
            lastSnowFocus = focus;
            hasSnowFocus = true;
            return jumped;
        }

        static void PrewarmAndPlay(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Simulate(3.2f, withChildren: true, restart: true, fixedTimeStep: false);
            ps.Play(true);
        }

        static void SetPsSpeed(ParticleSystem ps, float speed)
        {
            if (ps == null) return;
            var main = ps.main;
            if (!Mathf.Approximately(main.simulationSpeed, speed))
                main.simulationSpeed = speed;
        }

        static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static Texture2D BuildGentleSnowflakeAtlas(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "FuyukiWinterSnowflakeAtlas",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[size * size];
            int half = size / 2;

            for (int ty = 0; ty < 2; ty++)
            {
                for (int tx = 0; tx < 2; tx++)
                {
                    int variant = ty * 2 + tx;
                    float rotOff = variant * 0.41f;
                    float lobes = variant == 0 ? 6f : (variant == 1 ? 5f : (variant == 2 ? 6f : 0f));
                    float lobeDepth = variant == 0 ? 0.22f : (variant == 1 ? 0.14f : (variant == 2 ? 0.16f : 0f));

                    for (int y = 0; y < half; y++)
                    {
                        float ny = ((y + 0.5f) / half) * 2f - 1f;
                        int row = (ty * half + y) * size + tx * half;
                        for (int x = 0; x < half; x++)
                        {
                            float nx = ((x + 0.5f) / half) * 2f - 1f;
                            float r = Mathf.Sqrt(nx * nx + ny * ny);
                            float ang = Mathf.Atan2(ny, nx) + rotOff;
                            float radius = 0.72f - lobeDepth * 0.5f + (lobes > 0f ? lobeDepth * 0.5f * Mathf.Cos(ang * lobes) : 0f);
                            float soft = 1f - SmoothStep01(radius * 0.28f, radius, r);
                            float core = 1f - SmoothStep01(0f, 0.38f, r);
                            // Hard zero outside circular safe margin so bilinear/mip filtering never bleeds into adjacent tiles or shows quad edges.
                            float edgeZero = 1f - SmoothStep01(0.76f, 0.90f, r);
                            float a = Mathf.Clamp01((soft * 0.74f + core * 0.42f) * edgeZero);
                            float tint = 0.90f + 0.10f * core;
                            byte rgb = (byte)Mathf.RoundToInt(Mathf.Clamp01(tint) * 255f);
                            byte ab = (byte)Mathf.RoundToInt(a * 255f);
                            px[row + x] = new Color32(rgb, rgb, 255, ab);
                        }
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }
    }
}
