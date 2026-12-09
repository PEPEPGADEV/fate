using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Configures CS2-derived first-person rigged knife/hand FBX assets under Resources/BillyFps
    /// for Legacy Animation playback, readable meshes (for viewmodel BakeMesh), and clean clip names.
    /// </summary>
    sealed class BillyFpsImporter : AssetPostprocessor
    {
        const string FolderMarker = "/Resources/BillyFps/";

        bool IsBillyFpsAsset =>
            !string.IsNullOrEmpty(assetPath)
            && assetPath.Replace('\\', '/').Contains(FolderMarker);

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!IsBillyFpsAsset) return;
            var importer = assetImporter as ModelImporter;
            if (importer == null) return;

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.isReadable = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            importer.animationRotationError = 0.15f;
            importer.animationPositionError = 0.05f;
            importer.animationScaleError = 0.5f;
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }

        void OnPreprocessAnimation()
        {
            if (!IsBillyFpsAsset) return;
            var importer = assetImporter as ModelImporter;
            if (importer == null) return;

            var defaults = importer.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) return;

            var clips = new ModelImporterClipAnimation[defaults.Length];
            for (int i = 0; i < defaults.Length; i++)
            {
                var c = defaults[i];
                string raw = c.name ?? string.Empty;
                int pipe = raw.LastIndexOf('|');
                if (pipe >= 0 && pipe + 1 < raw.Length)
                    c.name = raw.Substring(pipe + 1);
                bool isLoop = string.Equals(c.name, "idle", System.StringComparison.OrdinalIgnoreCase);
                c.loopTime = isLoop;
                c.wrapMode = isLoop ? WrapMode.Loop : WrapMode.ClampForever;
                clips[i] = c;
            }
            importer.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!IsBillyFpsAsset) return;
            var importer = assetImporter as TextureImporter;
            if (importer == null) return;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
