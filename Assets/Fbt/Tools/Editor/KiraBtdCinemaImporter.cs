using UnityEditor;

namespace Fbt.Tools
{
    /// <summary>
    /// Configures <c>Assets/Fbt/View/Resources/Vfx/Kira/kira_btd_cinema.fbx</c> with Legacy uncompressed
    /// animation so the exact ASBR <c>4kwk01ghh1</c> camera cuts, Blonde Kira transplanted motion,
    /// Killer Queen, Mini KQ, and 90m cosmic tunnel sample with zero spline drift in Play and Edit Mode.
    /// </summary>
    internal sealed class KiraBtdCinemaImporter : AssetPostprocessor
    {
        const string TargetPath = "Assets/Fbt/View/Resources/Vfx/Kira/kira_btd_cinema.fbx";

        void OnPreprocessModel()
        {
            if (assetPath != TargetPath) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
    }
}
