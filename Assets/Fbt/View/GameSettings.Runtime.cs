using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    public sealed partial class GameSettings
    {
        public void ApplyAudio(bool appFocused = true)
        {
            lastFocused = appFocused;
            if (Application.isPlaying)
                Application.runInBackground = true;
            AudioListener.volume = (!appFocused && !audioInBackground) ? 0f : MasterVolume;
        }

        public void ApplyVideo(Camera cam, bool applyResolution = false)
        {
            QualitySettings.vSyncCount = vSync ? 1 : 0;
            Application.targetFrameRate = fpsLimit > 0 ? fpsLimit : -1;
            QualitySettings.globalTextureMipmapLimit = textureQuality;
            VfxPlayer.MaxDynamicLights = MaxVfxLights;

            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.antialiasing = antiAliasing switch
                    {
                        1 => AntialiasingMode.FastApproximateAntialiasing,
                        2 => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                        _ => AntialiasingMode.None,
                    };
                    data.renderShadows = shadowQuality > 0;
                    data.renderPostProcessing = postProcessing && (antiAliasing == 1 || antiAliasing == 2 || HasActiveVolumePostFx());
                }
            }

            if (Application.isPlaying)
                ApplyUrpRuntimeOptions();

            if (applyResolution)
            {
                int w = resolutionWidth > 0 ? resolutionWidth : Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
                int h = resolutionHeight > 0 ? resolutionHeight : Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;
                if (w <= 0) w = Screen.width;
                if (h <= 0) h = Screen.height;
                if (w > 0 && h > 0 && (Screen.width != w || Screen.height != h || Screen.fullScreenMode != displayMode))
                    Screen.SetResolution(w, h, displayMode);
            }
        }

        void ApplyUrpRuntimeOptions()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;

            EnsureUrpSnapshot(urp);
            urp.renderScale = RenderScale;
            urp.msaaSampleCount = antiAliasing switch
            {
                3 => 2,
                4 => 4,
                5 => 8,
                _ => 1,
            };
            urp.shadowDistance = shadowQuality == 1 ? origShadowDistance * 0.7f : origShadowDistance;
            urp.shadowCascadeCount = shadowQuality == 1 ? 1 : origShadowCascadeCount;
            urp.mainLightShadowmapResolution = shadowQuality == 1
                ? Mathf.Clamp(origMainLightShadowRes / 2, 512, 1024)
                : origMainLightShadowRes;

            if (ssaoFeature != null)
                ssaoFeature.SetActive(ssao);
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            Physics.simulationMode = SimulationMode.Script;
            Physics2D.simulationMode = SimulationMode2D.Script;
        }

        static bool HasActiveVolumePostFx()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var profile = urp != null ? urp.volumeProfile : null;
            if (profile == null || profile.components == null) return false;
            for (int i = 0; i < profile.components.Count; i++)
            {
                var c = profile.components[i];
                if (c != null && c.active && c is IPostProcessComponent ppc && ppc.IsActive())
                    return true;
            }
            return false;
        }

        static void EnsureUrpSnapshot(UniversalRenderPipelineAsset urp)
        {
            if (urpSnapshotted && snapshottedUrpAsset == urp) return;

            if (urpSnapshotted) RestoreUrpDefaults();

            snapshottedUrpAsset = urp;
            origRenderScale = urp.renderScale;
            origMsaaSampleCount = urp.msaaSampleCount;
            origShadowDistance = urp.shadowDistance;
            origShadowCascadeCount = urp.shadowCascadeCount;
            origMainLightShadowRes = urp.mainLightShadowmapResolution;
            origTextureMipmapLimit = QualitySettings.globalTextureMipmapLimit;
            origAnisotropicTextures = QualitySettings.anisotropicFiltering;
            origPhysicsSimulationMode = Physics.simulationMode;
            origPhysics2DSimulationMode = Physics2D.simulationMode;

            ssaoFeature = FindSsaoFeature(urp.scriptableRenderer);
            if (ssaoFeature != null) origSsaoActive = ssaoFeature.isActive;

            urpSnapshotted = true;
            if (!hookRegistered)
            {
                hookRegistered = true;
                Application.quitting += RestoreUrpDefaults;
#if UNITY_EDITOR
                EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
#endif
            }
        }

        static ScriptableRendererFeature FindSsaoFeature(ScriptableRenderer renderer)
        {
            if (renderer == null) return null;
            var prop = typeof(ScriptableRenderer).GetProperty("rendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (prop?.GetValue(renderer) is List<ScriptableRendererFeature> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i];
                    if (f != null && f.GetType().Name.Contains("AmbientOcclusion", StringComparison.Ordinal))
                        return f;
                }
            }
            return null;
        }

#if UNITY_EDITOR
        static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                RestoreUrpDefaults();
        }
#endif

        static void RestoreUrpDefaults()
        {
            if (!urpSnapshotted) return;
            if (snapshottedUrpAsset != null)
            {
                snapshottedUrpAsset.renderScale = origRenderScale;
                snapshottedUrpAsset.msaaSampleCount = origMsaaSampleCount;
                snapshottedUrpAsset.shadowDistance = origShadowDistance;
                snapshottedUrpAsset.shadowCascadeCount = origShadowCascadeCount;
                snapshottedUrpAsset.mainLightShadowmapResolution = origMainLightShadowRes;
            }
            QualitySettings.globalTextureMipmapLimit = origTextureMipmapLimit;
            QualitySettings.anisotropicFiltering = origAnisotropicTextures;
            Physics.simulationMode = origPhysicsSimulationMode;
            Physics2D.simulationMode = origPhysics2DSimulationMode;
            if (ssaoFeature != null)
                ssaoFeature.SetActive(origSsaoActive);

            urpSnapshotted = false;
            snapshottedUrpAsset = null;
            ssaoFeature = null;
        }

    }
}
