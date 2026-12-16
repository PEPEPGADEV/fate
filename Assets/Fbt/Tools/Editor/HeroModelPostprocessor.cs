using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Deterministic, lossless hero FBX import optimizer running after <see cref="VmdlModelImporter"/>:
    /// 1. Enables <see cref="ModelImporterMeshCompression.Low"/> on hero FBXs under Assets/Art/Heroes
    ///    (excluding BillyFps viewmodels, preserving isReadable=true).
    /// 2. Losslessly merges Li Shuwen's 84 body SkinnedMeshRenderers into 1 multi-submesh SMR
    ///    (keeping all 5 face/pocket glasses SMRs intact).
    /// </summary>
    sealed class HeroModelPostprocessor : AssetPostprocessor
    {
        const string HeroesFolder = "Assets/Art/Heroes/";
        const string LiShuwenPath = "Assets/Art/Heroes/li_shuwen/li_shuwen.fbx";

        static readonly HashSet<string> LiShuwenGlassesNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Geoset_1",
            "Geoset_5",
            "Geoset_40",
            "Geoset_48",
            "Geoset_89",
        };

        public override int GetPostprocessOrder() => 100;
        public override uint GetVersion() => 3;

        string NormalizedPath => string.IsNullOrEmpty(assetPath) ? string.Empty : assetPath.Replace('\\', '/');

        bool IsHeroFbx =>
            NormalizedPath.StartsWith(HeroesFolder, StringComparison.OrdinalIgnoreCase)
            && NormalizedPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
            && !NormalizedPath.Contains("/Resources/BillyFps/");

        void OnPreprocessModel()
        {
            if (!IsHeroFbx) return;
            var importer = assetImporter as ModelImporter;
            if (importer == null) return;
            importer.meshCompression = ModelImporterMeshCompression.Low;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!string.Equals(NormalizedPath, LiShuwenPath, StringComparison.OrdinalIgnoreCase))
                return;

            int remaining = HeroMeshSimplifier.MergeSkinnedMeshRenderers(
                root, LiShuwenGlassesNames, out int merged, out int submeshes);
            if (merged > 1)
                Debug.Log($"HeroModelPostprocessor: Li Shuwen merged {merged} body SMRs into 1 ({submeshes} submeshes), total SMRs={remaining}.");
        }
    }
}
