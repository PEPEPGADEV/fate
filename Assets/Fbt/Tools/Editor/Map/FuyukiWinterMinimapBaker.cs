using System.IO;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Deterministic top-down orthographic minimap baker for the Winter Fuyuki variant:
    /// matches <c>minimap_arena.png</c> framing 1:1 via <see cref="HudMinimap.ComputeZoneRect"/>,
    /// activates <see cref="FuyukiWinterTheme"/> cleanly in EditMode, renders without fog,
    /// writes <c>Assets/Fbt/View/Resources/Hud/minimap_arena_winter.png</c>, and restores Classic Fuyuki
    /// with zero scene mutations.
    /// </summary>
    public static class FuyukiWinterMinimapBaker
    {
        public const string OutputPath = "Assets/Fbt/View/Resources/Hud/minimap_arena_winter.png";
        const string FuyukiScenePath = "Assets/Scenes/Fuyuki.unity";
        const string ReferenceMinimapPath = "Assets/Fbt/View/Resources/Hud/minimap_arena.png";
        const int DefaultWidth = 1024;
        const int DefaultHeight = 560;

        [MenuItem("Fbt/Map/Bake Winter Fuyuki Minimap")]
        public static void BakeFromActiveScene()
        {
            var map = Object.FindFirstObjectByType<MapWorld>();
            if (map == null && File.Exists(FuyukiScenePath))
            {
                EditorSceneManager.OpenScene(FuyukiScenePath, OpenSceneMode.Single);
                map = Object.FindFirstObjectByType<MapWorld>();
            }
            if (map == null || map.Metadata == null)
            {
                Debug.LogError("FuyukiWinterMinimapBaker: active scene must contain MapWorld with MapMetadata (open Assets/Scenes/Fuyuki.unity).");
                return;
            }
            var sky = Object.FindFirstObjectByType<MapSky>();

            int width = DefaultWidth;
            int height = DefaultHeight;
            var refTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ReferenceMinimapPath);
            if (refTex != null && refTex.width >= 256 && refTex.height >= 128)
            {
                width = refTex.width;
                height = refTex.height;
            }

            Rect simRect = HudMinimap.ComputeZoneRect(map.Metadata.WalkBounds);
            float scale = WorldScale.MetersPerUnit;
            float centerX = simRect.center.x * scale;
            float centerZ = simRect.center.y * scale;
            float orthoHalfH = simRect.height * 0.5f * scale;

            bool prevFog = RenderSettings.fog;
            float prevFogDensity = RenderSettings.fogDensity;
            string prevZone = map.ShownZone;
            GameObject camGo = null;
            RenderTexture rt = null;
            Texture2D readTex = null;
            var disabledPointLights = new System.Collections.Generic.List<Light>(128);

            try
            {
                map.ShowZone(MapWorld.ArenaZone);
                if (sky != null) sky.Apply("day", 0f);
                FuyukiWinterTheme.ApplyEditModePreview(map, sky, true);
                // Keep fog keyword active with zero density so we reuse compiled FOG_EXP map shader variants,
                // and temporarily mute scene point lights during orthographic full-map capture (URP Forward+ cluster
                // culling stalls/drops lit geometry when 100+ point lights sit inside a full-arena ortho frustum).
                RenderSettings.fog = true;
                RenderSettings.fogDensity = 0f;
                Shader.SetGlobalFloat("_MapFowActive", 0f);
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (light != null && light.enabled && light.type == LightType.Point)
                    {
                        light.enabled = false;
                        disabledPointLights.Add(light);
                    }
                }
                var festiveRoot = GameObject.Find("_FuyukiWinterFestiveProps");
                var haloTr = festiveRoot != null ? festiveRoot.transform.Find("FestiveHaloBatch") : null;
                if (haloTr != null) haloTr.gameObject.SetActive(false);

                camGo = new GameObject("TempWinterMinimapCam") { hideFlags = HideFlags.HideAndDontSave };
                var cam = camGo.AddComponent<Camera>();
                FuyukiWinterTheme.ConfigureMinimapBakeCamera(cam);
                cam.orthographic = true;
                cam.orthographicSize = orthoHalfH;
                cam.aspect = (float)width / height;
                cam.nearClipPlane = 0.5f;
                cam.farClipPlane = 160f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.72f, 0.78f, 0.86f, 1f);
                cam.transform.position = new Vector3(centerX, 85f, centerZ);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();

                RenderTexture.active = rt;
                readTex = new Texture2D(width, height, TextureFormat.RGB24, mipChain: false);
                readTex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

                string fullOut = Path.GetFullPath(OutputPath);
                Directory.CreateDirectory(Path.GetDirectoryName(fullOut));
                File.WriteAllBytes(fullOut, readTex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = null;
                if (camGo != null) Object.DestroyImmediate(camGo);
                if (rt != null) Object.DestroyImmediate(rt);
                if (readTex != null) Object.DestroyImmediate(readTex);
                for (int i = 0; i < disabledPointLights.Count; i++)
                {
                    if (disabledPointLights[i] != null) disabledPointLights[i].enabled = true;
                }

                FuyukiWinterTheme.Dispose();
                if (sky != null) sky.Apply("day", 0f);
                RenderSettings.fog = prevFog;
                RenderSettings.fogDensity = prevFogDensity;
                if (!string.IsNullOrEmpty(prevZone) && map != null) map.ShowZone(prevZone);
            }

            AssetDatabase.ImportAsset(OutputPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(OutputPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = Mathf.Max(width, height);
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }

            Debug.Log($"FuyukiWinterMinimapBaker: baked {width}x{height} winter minimap -> {OutputPath}");
        }
    }
}
