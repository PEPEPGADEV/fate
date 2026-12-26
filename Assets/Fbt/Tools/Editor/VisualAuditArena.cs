using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Tools
{
    public enum VisualArenaSurface
    {
        /// <summary>Left half dark Fuyuki asphalt, right half warm sunlit sidewalk tile (1 m grid).</summary>
        SplitAsphaltAndTile = 0,
        /// <summary>Uniform dark Fuyuki asphalt road with subtle 1 m scale grid.</summary>
        DarkAsphalt = 1,
        /// <summary>Uniform sunlit Fuyuki sidewalk concrete tile (1 m grid).</summary>
        LightConcrete = 2,
    }

    /// <summary>
    /// Isolated, zero-clutter Editor visual test arena for auditing hero animations, poses, shaders,
    /// and VFX under real Fuyuki URP directional lighting — with ZERO buildings, ZERO river water,
    /// and ZERO scene mutations (all temporary objects use <see cref="HideFlags.HideAndDontSave"/> and
    /// are destroyed cleanly on <see cref="Dispose"/>).
    /// <para>
    /// Placed at <see cref="WorldOrigin"/> (<c>500, floorY, 500</c>; <see cref="SimOrigin"/> = <c>50000, 50000</c>),
    /// far outside Fuyuki's city geometry while staying natively aligned with <see cref="WorldScale.ToWorld(Vec2)"/>.
    /// </para>
    /// </summary>
    public sealed class VisualAuditArena : IDisposable
    {
        public const float DefaultArenaSizeMeters = 48f;
        public const float DefaultGamePitchDeg = 56f;
        public const float DefaultGameFovDeg = 38f;
        /// <summary>Exact live Fuyuki.unity / FollowCamera framing (offset (0, 14, -9), pitch 55°, FOV 60°).</summary>
        public const float FuyukiGamePitchDeg = 55f;
        public const float FuyukiGameFovDeg = 60f;
        public static readonly Vector3 FuyukiBaseOffset = new Vector3(0f, 14f, -9f);
        public const int DefaultHdWidth = 768;
        public const int DefaultHdHeight = 512;
        public const int DefaultRealHdWidth = 960;
        public const int DefaultRealHdHeight = 540;

        static readonly int NightShareId = Shader.PropertyToID("_MapNightShare");
        static readonly int FowEnabledId = Shader.PropertyToID("_FbtFowEnabled");

        public readonly Vector3 WorldOrigin;
        public readonly Vec2 SimOrigin;
        public readonly Camera Camera;

        readonly GameObject rootGo;
        readonly GameObject camGo;
        readonly GameObject floorGo;
        readonly GameObject fallbackLightGo;
        readonly Material floorMat;
        readonly Texture2D floorTex;
        readonly List<GameObject> extraProps = new List<GameObject>();
        readonly List<Material> extraMats = new List<Material>();

        readonly Camera previousMainCam;
        readonly string previousMainCamTag;
        readonly float savedNightShare;
        readonly float savedFowEnabled;
        readonly bool modifiedNightLighting;
        readonly List<(Light light, float intensity, Color color)> savedDirLights = new List<(Light, float, Color)>(2);
        readonly AmbientMode savedAmbientMode;
        readonly Color savedAmbientLight;
        readonly Color savedAmbientSky;
        readonly Color savedAmbientEquator;
        readonly Color savedAmbientGround;

        GameObject vfxGo;
        VfxPlayer vfxPlayer;
        MethodInfo vfxUpdateMethod;
        MethodInfo vfxLateUpdateMethod;
        MethodInfo vfxClearAllMethod;

        bool disposed;

        VisualAuditArena(VisualArenaSurface surface, float nightShare, bool allowFallbackLight, bool enablePostProcessing)
        {
            savedNightShare = Shader.GetGlobalFloat(NightShareId);
            savedFowEnabled = Shader.GetGlobalFloat(FowEnabledId);
            float clampedNight = Mathf.Clamp01(nightShare);
            Shader.SetGlobalFloat(FowEnabledId, 0f);
            Shader.SetGlobalFloat(NightShareId, clampedNight);

            SimOrigin = new Vec2(50000f, 50000f);
            float floorY = WorldScale.GroundY(SimOrigin.X * WorldScale.MetersPerUnit, SimOrigin.Y * WorldScale.MetersPerUnit);
            WorldOrigin = new Vector3(SimOrigin.X * WorldScale.MetersPerUnit, floorY, SimOrigin.Y * WorldScale.MetersPerUnit);

            rootGo = new GameObject("_VisualAuditArena") { hideFlags = HideFlags.HideAndDontSave };
            rootGo.transform.position = WorldOrigin;

            // Temporarily tag our dedicated camera as MainCamera so hero billboard/beam VFX orient cleanly
            // without ever moving or dirtying the scene's real MainCamera.
            previousMainCam = Camera.main;
            if (previousMainCam != null)
            {
                previousMainCamTag = previousMainCam.tag;
                previousMainCam.tag = "Untagged";
            }

            camGo = new GameObject("_VisualAuditArenaCam") { hideFlags = HideFlags.HideAndDontSave };
            camGo.transform.SetParent(rootGo.transform, false);
            camGo.tag = "MainCamera";
            Camera = camGo.AddComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = nightShare > 0.5f
                ? new Color(0.05f, 0.06f, 0.09f, 1f)
                : new Color(0.16f, 0.18f, 0.22f, 1f);
            Camera.fieldOfView = FuyukiGameFovDeg;
            Camera.nearClipPlane = 0.1f;
            Camera.farClipPlane = 250f;
            ConfigureRealPostProcessing(Camera, enablePostProcessing);

            // Reuse the scene's real directional light if present (Fuyuki lighting); create fallback only if none exists.
            var activeDirLights = new List<Light>(2);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l != null && l.enabled && l.gameObject.activeInHierarchy && l.type == LightType.Directional)
                    activeDirLights.Add(l);
            }
            if (activeDirLights.Count == 0 && allowFallbackLight)
            {
                fallbackLightGo = new GameObject("_VisualAuditArenaLight") { hideFlags = HideFlags.HideAndDontSave };
                fallbackLightGo.transform.SetParent(rootGo.transform, false);
                var light = fallbackLightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.35f;
                light.color = new Color(1.00f, 0.94f, 0.86f, 1f);
                fallbackLightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
                activeDirLights.Add(light);
            }

            if (clampedNight > 0.001f)
            {
                modifiedNightLighting = true;
                savedAmbientMode = RenderSettings.ambientMode;
                savedAmbientLight = RenderSettings.ambientLight;
                savedAmbientSky = RenderSettings.ambientSkyColor;
                savedAmbientEquator = RenderSettings.ambientEquatorColor;
                savedAmbientGround = RenderSettings.ambientGroundColor;

                // Match real Fuyuki night preset (FuyukiImporter / MapSky): cool moonlight + dark blue trilight ambient.
                var nightSunColor = new Color(0.55f, 0.66f, 1.00f, 1f);
                const float nightSunIntensity = 0.38f;
                for (int i = 0; i < activeDirLights.Count; i++)
                {
                    var l = activeDirLights[i];
                    savedDirLights.Add((l, l.intensity, l.color));
                    l.intensity = Mathf.Lerp(l.intensity, nightSunIntensity, clampedNight);
                    l.color = Color.Lerp(l.color, nightSunColor, clampedNight);
                }

                Color baseSky = savedAmbientMode == AmbientMode.Trilight ? savedAmbientSky : savedAmbientLight;
                Color baseEq = savedAmbientMode == AmbientMode.Trilight ? savedAmbientEquator : savedAmbientLight;
                Color baseGnd = savedAmbientMode == AmbientMode.Trilight ? savedAmbientGround : savedAmbientLight;
                Color nightAmb = new Color(0.26f, 0.32f, 0.56f, 1f) * 0.38f;

                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = Color.Lerp(baseSky, new Color(nightAmb.r * 1.06f, nightAmb.g * 1.10f, nightAmb.b * 1.20f, 1f), clampedNight);
                RenderSettings.ambientEquatorColor = Color.Lerp(baseEq, new Color(nightAmb.r * 0.98f, nightAmb.g * 0.96f, nightAmb.b * 0.95f, 1f), clampedNight);
                RenderSettings.ambientGroundColor = Color.Lerp(baseGnd, new Color(nightAmb.r * 0.72f, nightAmb.g * 0.65f, nightAmb.b * 0.60f, 1f), clampedNight);
            }

            // Build clean 48m x 48m dual-surface flat floor aligned exactly at WorldOrigin.y.
            floorTex = BuildSurfaceTexture(surface);
            var litShader = Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            floorMat = new Material(litShader) { name = "VisualAuditArenaFloorMat", hideFlags = HideFlags.HideAndDontSave };
            floorMat.mainTexture = floorTex;
            if (floorMat.HasProperty("_BaseMap")) floorMat.SetTexture("_BaseMap", floorTex);
            if (floorMat.HasProperty("_BaseColor")) floorMat.SetColor("_BaseColor", Color.white);
            if (floorMat.HasProperty("_Smoothness")) floorMat.SetFloat("_Smoothness", 0.08f);

            floorGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floorGo.name = "_VisualAuditArenaFloor";
            floorGo.hideFlags = HideFlags.HideAndDontSave;
            floorGo.transform.SetParent(rootGo.transform, false);
            floorGo.transform.localPosition = Vector3.zero;
            floorGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            floorGo.transform.localScale = new Vector3(DefaultArenaSizeMeters, DefaultArenaSizeMeters, 1f);
            var fmr = floorGo.GetComponent<MeshRenderer>();
            fmr.sharedMaterial = floorMat;
            fmr.receiveShadows = true;
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            FrameFuyukiCam(Vector3.zero);
        }

        public static VisualAuditArena Create(
            VisualArenaSurface surface = VisualArenaSurface.SplitAsphaltAndTile,
            float nightShare = 0f,
            bool allowFallbackLight = true,
            bool enablePostProcessing = true) =>
            new VisualAuditArena(surface, nightShare, allowFallbackLight, enablePostProcessing);

        /// <summary>Enables real URP HDR + PostProcessing (Bloom &amp; Tonemapping) on any audit camera.</summary>
        public static void ConfigureRealPostProcessing(Camera cam, bool enabled = true)
        {
            if (cam == null) return;
            cam.allowHDR = enabled;
            var urpType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpType == null) return;
            var data = cam.GetComponent(urpType) ?? cam.gameObject.AddComponent(urpType);
            if (data == null) return;
            urpType.GetProperty("renderPostProcessing", BindingFlags.Instance | BindingFlags.Public)?.SetValue(data, enabled);
        }

        public static void EnsureHeroDataLoaded()
        {
            foreach (var ta in Resources.LoadAll<TextAsset>("npc"))
                HeroData.Load(ta.text);
        }

        /// <summary>Converts a local meter offset on the arena into Unity world coordinates.</summary>
        public Vector3 LocalToWorld(Vector3 localMeters) => WorldOrigin + localMeters;

        /// <summary>Converts a simulation offset from <see cref="SimOrigin"/> into a simulation position on this arena.</summary>
        public Vec2 SimAt(float offsetX, float offsetY) => new Vec2(SimOrigin.X + offsetX, SimOrigin.Y + offsetY);

        /// <summary>Maps any simulation position (around <see cref="SimOrigin"/>) onto the exact arena floor + sim height.</summary>
        public Vector3 ToArenaWorld(Vec2 simPos, float simHeight = 0f) =>
            new Vector3(simPos.X * WorldScale.MetersPerUnit,
                WorldOrigin.y + simHeight * WorldScale.MetersPerUnit,
                simPos.Y * WorldScale.MetersPerUnit);

        /// <summary>Adds an optional clean matte test wall or rooftop block for parkour/wall-kick checks.</summary>
        public GameObject AddTestBlock(Vector3 localCenterMeters, Vector3 sizeMeters, Color? tint = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "_VisualAuditArenaBlock";
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(rootGo.transform, false);
            go.transform.localPosition = localCenterMeters;
            go.transform.localScale = sizeMeters;

            var shader = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            Color c = tint ?? new Color(0.36f, 0.38f, 0.42f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            else mat.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            extraProps.Add(go);
            extraMats.Add(mat);
            return go;
        }

        /// <summary>
        /// Positions the arena camera at the exact live <c>Fuyuki.unity</c> / <see cref="FollowCamera"/> view
        /// (offset <c>(0, 14, -9) * zoom</c> ≈ 16.64 m at 100%, pitch 55°, FOV 60°).
        /// Use <c>zoom = 0.45f..0.52f</c> for close combat VFX iteration strips and <c>zoom = 0.85f..1.0f</c>
        /// for gameplay-distance readability sign-off.
        /// </summary>
        public void FrameFuyukiCam(
            Vector3 localFocus,
            float zoom = 1f,
            float yawDeg = 0f,
            float focusHeight = 0f)
        {
            Camera.fieldOfView = FuyukiGameFovDeg;
            Vector3 focus = WorldOrigin + localFocus + new Vector3(0f, focusHeight, 0f);
            Vector3 offset = Quaternion.Euler(0f, yawDeg, 0f) * (FuyukiBaseOffset * Mathf.Max(0.15f, zoom));
            Camera.transform.position = focus + offset;
            Camera.transform.rotation = Quaternion.Euler(FuyukiGamePitchDeg, yawDeg, 0f);
        }

        /// <summary>Positions the arena camera at a zoomed 56-deg angle (for close character/pose checks).</summary>
        public void FrameGameCam(
            Vector3 localFocus,
            float distance = 9.5f,
            float pitchDeg = DefaultGamePitchDeg,
            float yawDeg = 0f,
            float focusHeight = 0.80f,
            float fov = DefaultGameFovDeg)
        {
            Camera.fieldOfView = fov;
            Vector3 target = WorldOrigin + localFocus + new Vector3(0f, focusHeight, 0f);
            float pitchRad = pitchDeg * Mathf.Deg2Rad;
            float horiz = Mathf.Cos(pitchRad) * distance;
            float vert = Mathf.Sin(pitchRad) * distance;
            Vector3 offset = Quaternion.Euler(0f, yawDeg, 0f) * new Vector3(0f, vert, -horiz);
            Camera.transform.position = target + offset;
            Camera.transform.LookAt(target, Vector3.up);
        }

        /// <summary>Positions the arena camera at a pure horizontal side view for foot grounding and posture checks.</summary>
        public void FrameSideView(
            Vector3 localFocus,
            float distance = 3.8f,
            float height = 0.85f,
            float yawDeg = 0f,
            float fov = 32f)
        {
            Camera.fieldOfView = fov;
            Vector3 target = WorldOrigin + localFocus + new Vector3(0f, height, 0f);
            Vector3 offset = Quaternion.Euler(0f, yawDeg, 0f) * new Vector3(0f, 0.04f, -distance);
            Camera.transform.position = target + offset;
            Camera.transform.LookAt(target, Vector3.up);
        }

        /// <summary>Renders a single full-resolution PNG frame (default 768x512) straight to disk.</summary>
        public void CapturePng(string outputPath, int width = DefaultHdWidth, int height = DefaultHdHeight)
        {
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var prevTarget = Camera.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                Camera.targetTexture = rt;
                Camera.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply(false);
                File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prevActive;
                Camera.targetTexture = prevTarget;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }

        /// <summary>
        /// Renders a multi-beat motion strip (e.g. startup / peak / follow-through / tail) into a single compact PNG.
        /// <paramref name="setupFrame"/> receives the 0-based beat index and updates actors/VFX before each capture.
        /// </summary>
        public void CaptureStripPng(
            string outputPath,
            int frameCount,
            Action<int> setupFrame,
            int cellWidth = 480,
            int cellHeight = 320,
            int columns = 0)
        {
            if (frameCount <= 0) return;
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            int cols = columns > 0 ? Math.Min(columns, frameCount) : Math.Min(frameCount, 4);
            int rows = (frameCount + cols - 1) / cols;
            const int gap = 2;
            int totalW = cols * cellWidth + (cols - 1) * gap;
            int totalH = rows * cellHeight + (rows - 1) * gap;

            var rt = new RenderTexture(cellWidth, cellHeight, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            var cellTex = new Texture2D(cellWidth, cellHeight, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var sheet = new Texture2D(totalW, totalH, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var prevTarget = Camera.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                var bg = new Color32[totalW * totalH];
                var div = new Color32(18, 20, 24, 255);
                for (int i = 0; i < bg.Length; i++) bg[i] = div;
                sheet.SetPixels32(bg);

                Camera.targetTexture = rt;
                for (int i = 0; i < frameCount; i++)
                {
                    setupFrame?.Invoke(i);
                    Camera.Render();
                    RenderTexture.active = rt;
                    cellTex.ReadPixels(new Rect(0, 0, cellWidth, cellHeight), 0, 0);
                    cellTex.Apply(false);
                    RenderTexture.active = null;

                    int col = i % cols;
                    int row = i / cols;
                    int dstX = col * (cellWidth + gap);
                    int dstY = (rows - 1 - row) * (cellHeight + gap);
                    sheet.SetPixels(dstX, dstY, cellWidth, cellHeight, cellTex.GetPixels());
                }
                sheet.Apply(false);
                File.WriteAllBytes(outputPath, sheet.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prevActive;
                Camera.targetTexture = prevTarget;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(cellTex);
                Object.DestroyImmediate(sheet);
            }
        }

        /// <summary>
        /// Renders a side-by-side A/B benchmark PNG ([Candidate | Reference]) at identical framing, lighting, and Bloom.
        /// </summary>
        public void CaptureComparisonPng(
            string outputPath,
            Action setupCandidate,
            Action setupReference,
            int cellWidth = 512,
            int cellHeight = 340)
        {
            CaptureStripPng(
                outputPath,
                frameCount: 2,
                setupFrame: i => { if (i == 0) setupCandidate?.Invoke(); else setupReference?.Invoke(); },
                cellWidth: cellWidth,
                cellHeight: cellHeight,
                columns: 2);
        }

        /// <summary>Ensures an isolated temporary <see cref="VfxPlayer"/> exists and steps it for MDX/VPCF rendering.</summary>
        public VfxPlayer EnsureVfxPlayer()
        {
            if (vfxPlayer != null) return vfxPlayer;
            vfxGo = new GameObject("_VisualAuditVfxPlayer") { hideFlags = HideFlags.HideAndDontSave };
            vfxGo.transform.SetParent(rootGo.transform, false);
            vfxPlayer = vfxGo.AddComponent<VfxPlayer>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            typeof(VfxPlayer).GetMethod("EnsureInitialized", flags)?.Invoke(vfxPlayer, null);
            vfxUpdateMethod = typeof(VfxPlayer).GetMethod("Update", flags);
            vfxLateUpdateMethod = typeof(VfxPlayer).GetMethod("LateUpdate", flags);
            vfxClearAllMethod = typeof(VfxPlayer).GetMethod("ClearAll", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return vfxPlayer;
        }

        public bool HasActiveVfx => VfxPlayer.HasActiveEffects;

        public void StepVfxPlayer()
        {
            if (vfxPlayer == null) return;
            vfxUpdateMethod?.Invoke(vfxPlayer, null);
            vfxLateUpdateMethod?.Invoke(vfxPlayer, null);
        }

        public void ClearVfxPlayer() => vfxClearAllMethod?.Invoke(null, null);

        /// <summary>
        /// Renders a 0%→100% index sheet (6 frames per clip, fresh model instance per frame so unkeyed bones never leak)
        /// for all clips on an FBX (≥ <paramref name="minClipLength"/>), optionally saving both 56-deg and side-view sheets.
        /// Returns a printable row-to-clip-and-timestamp index.
        /// </summary>
        public string CaptureAllClipsIndex(
            string fbxAssetPath,
            string outDir,
            string filePrefix,
            Action<GameObject> configureInstance = null,
            bool includeSideView = false,
            float minClipLength = 0.05f,
            float modelYawDeg = 90f,
            int rowsPerSheet = 8)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
            if (prefab == null) return $"ERR: Prefab not found at {fbxAssetPath}";

            var clips = new List<AnimationClip>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(fbxAssetPath))
            {
                if (asset is AnimationClip c && !c.name.StartsWith("__preview__") && c.length >= minClipLength)
                    clips.Add(c);
            }
            clips.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));

            Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();
            sb.AppendLine($"Indexed {clips.Count} clips (>={minClipLength:0.00}s) from {fbxAssetPath}:");

            float[] fracs = { 0.00f, 0.20f, 0.40f, 0.60f, 0.80f, 0.96f };
            int cols = fracs.Length;
            int cellW = 160, cellH = 128;
            int sheetCount = (clips.Count + rowsPerSheet - 1) / rowsPerSheet;
            int passCount = includeSideView ? 2 : 1;

            var rt = new RenderTexture(cellW, cellH, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            var cellTex = new Texture2D(cellW, cellH, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var prevTarget = Camera.targetTexture;
            var prevActive = RenderTexture.active;

            try
            {
                Camera.targetTexture = rt;
                for (int pass = 0; pass < passCount; pass++)
                {
                    bool side = pass == 1;
                    if (side) FrameSideView(Vector3.zero, distance: 3.6f, height: 0.82f, fov: 32f);
                    else FrameGameCam(Vector3.zero, distance: 4.9f, pitchDeg: DefaultGamePitchDeg, focusHeight: 0.85f, fov: 34f);

                    for (int s = 0; s < sheetCount; s++)
                    {
                        int start = s * rowsPerSheet;
                        int rows = Math.Min(rowsPerSheet, clips.Count - start);
                        var sheet = new Texture2D(cols * cellW, rows * cellH, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
                        try
                        {
                            if (!side) sb.AppendLine($"--- Sheet {s} ({rows} rows) ---");
                            for (int r = 0; r < rows; r++)
                            {
                                var clip = clips[start + r];
                                if (!side) sb.Append($"  Row {r}: {clip.name} (len={clip.length:0.000}s) [");
                                for (int c = 0; c < cols; c++)
                                {
                                    float t = Mathf.Clamp(clip.length * fracs[c], 0f, Mathf.Max(0f, clip.length - 0.002f));
                                    if (!side) { if (c > 0) sb.Append(", "); sb.Append(t.ToString("0.00")); }

                                    var inst = Object.Instantiate(prefab, WorldOrigin, Quaternion.Euler(0f, modelYawDeg, 0f));
                                    inst.hideFlags = HideFlags.HideAndDontSave;
                                    try
                                    {
                                        configureInstance?.Invoke(inst);
                                        var anim = inst.GetComponent<Animation>() ?? inst.AddComponent<Animation>();
                                        if (anim[clip.name] == null) anim.AddClip(clip, clip.name);
                                        var st = anim[clip.name];
                                        st.wrapMode = WrapMode.ClampForever;
                                        st.speed = 0f;
                                        st.time = t;
                                        anim.Play(clip.name, PlayMode.StopAll);
                                        anim.Sample();
                                        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                                            smr.updateWhenOffscreen = true;

                                        Camera.Render();
                                        RenderTexture.active = rt;
                                        cellTex.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                                        cellTex.Apply(false);
                                        RenderTexture.active = null;
                                        sheet.SetPixels(c * cellW, (rows - 1 - r) * cellH, cellW, cellH, cellTex.GetPixels());
                                    }
                                    finally { Object.DestroyImmediate(inst); }
                                }
                                if (!side) sb.AppendLine("]");
                            }
                            sheet.Apply(false);
                            string suffix = side ? $"_side_{s}.png" : $"_56deg_{s}.png";
                            File.WriteAllBytes(Path.Combine(outDir, filePrefix + suffix), sheet.EncodeToPNG());
                        }
                        finally { Object.DestroyImmediate(sheet); }
                    }
                }
            }
            finally
            {
                RenderTexture.active = prevActive;
                Camera.targetTexture = prevTarget;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(cellTex);
            }

            return sb.ToString();
        }

        static Texture2D BuildSurfaceTexture(VisualArenaSurface surface)
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, mipChain: true)
            {
                name = "VisualAuditArenaSurfaceTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave,
            };

            var pixels = new Color32[size * size];
            // 48 m quad => ~10.67 px per meter; draw subtle 1 m paving/grid lines so scale & distance read at a glance.
            const float meters = DefaultArenaSizeMeters;
            Color darkAsphalt = new Color(0.16f, 0.17f, 0.20f);
            Color darkGrid = new Color(0.22f, 0.24f, 0.28f);
            Color lightTile = new Color(0.60f, 0.58f, 0.54f);
            Color lightJoint = new Color(0.50f, 0.48f, 0.44f);
            Color curbLine = new Color(0.76f, 0.74f, 0.70f);

            for (int y = 0; y < size; y++)
            {
                float wy = ((y + 0.5f) / size - 0.5f) * meters;
                float fy = Mathf.Abs(wy - Mathf.Round(wy));
                for (int x = 0; x < size; x++)
                {
                    float wx = ((x + 0.5f) / size - 0.5f) * meters;
                    float fx = Mathf.Abs(wx - Mathf.Round(wx));

                    bool isLight = surface == VisualArenaSurface.LightConcrete
                        || (surface == VisualArenaSurface.SplitAsphaltAndTile && wx >= 0f);

                    // Deterministic subtle grain
                    int h = (x * 73856093) ^ (y * 19349663);
                    float grain = (((h & 255) / 255f) - 0.5f) * 0.024f;

                    Color baseCol = isLight ? lightTile : darkAsphalt;
                    Color lineCol = isLight ? lightJoint : darkGrid;
                    bool onGrid = fx < 0.032f || fy < 0.032f;
                    Color col = onGrid ? Color.Lerp(baseCol, lineCol, 0.55f) : baseCol;

                    // Crisp subtle curb divider down x = 0 on split mode
                    if (surface == VisualArenaSurface.SplitAsphaltAndTile && Mathf.Abs(wx) < 0.09f)
                        col = curbLine;

                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain);
                    pixels[y * size + x] = (Color32)col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            ClearVfxPlayer();
            if (previousMainCam != null)
                previousMainCam.tag = string.IsNullOrEmpty(previousMainCamTag) ? "MainCamera" : previousMainCamTag;

            Shader.SetGlobalFloat(NightShareId, savedNightShare);
            Shader.SetGlobalFloat(FowEnabledId, savedFowEnabled);

            if (modifiedNightLighting)
            {
                for (int i = 0; i < savedDirLights.Count; i++)
                {
                    var (l, intensity, color) = savedDirLights[i];
                    if (l != null)
                    {
                        l.intensity = intensity;
                        l.color = color;
                    }
                }
                savedDirLights.Clear();
                RenderSettings.ambientMode = savedAmbientMode;
                RenderSettings.ambientLight = savedAmbientLight;
                RenderSettings.ambientSkyColor = savedAmbientSky;
                RenderSettings.ambientEquatorColor = savedAmbientEquator;
                RenderSettings.ambientGroundColor = savedAmbientGround;
            }

            for (int i = 0; i < extraProps.Count; i++)
                if (extraProps[i] != null) Object.DestroyImmediate(extraProps[i]);
            for (int i = 0; i < extraMats.Count; i++)
                if (extraMats[i] != null) Object.DestroyImmediate(extraMats[i]);
            extraProps.Clear();
            extraMats.Clear();

            if (floorMat != null) Object.DestroyImmediate(floorMat);
            if (floorTex != null) Object.DestroyImmediate(floorTex);
            if (rootGo != null) Object.DestroyImmediate(rootGo);
        }
    }
}
