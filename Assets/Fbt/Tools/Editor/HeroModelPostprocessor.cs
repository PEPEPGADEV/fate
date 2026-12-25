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
    /// 3. Repairs mixed triangle winding and smooth normals on Tohno Shiki / Qiye hands where WC3 MDX
    ///    duplicate opposite-winding faces collapsed to ~50% inverted polygons during FBX conversion.
    /// 4. Bakes natural gravity + chest-contour drape into Kira / Kosaku static-tie animation clips
    ///    (where ASBR expects runtime cloth physics and leaves necktie bones at their 48° bind angle)
    ///    while preserving hand-animated tie clips untouched.
    /// 5. Enforces forearm-capsule collision on Okada Izo's kimono sleeve chains (<c>sodea..sodeh</c>)
    ///    so exported OSG gravity drape does not pull the sleeve through the black inner forearm.
    /// </summary>
    sealed class HeroModelPostprocessor : AssetPostprocessor
    {
        const string HeroesFolder = "Assets/Art/Heroes/";
        const string MastersFolder = "Assets/Art/Masters/";
        const string StrashilkaFolder = "Assets/Art/Items/Strashilka/";
        const string LiShuwenPath = "Assets/Art/Heroes/li_shuwen/li_shuwen.fbx";
        const string TohnoShikiPath = "Assets/Art/Heroes/tohno_shiki/toono_shiki2.fbx";
        const string TohnoQiyePath = "Assets/Art/Heroes/tohno_shiki/qiye1.fbx";
        const string KiraPath = "Assets/Art/Heroes/kira/kira.fbx";
        const string KiraKosakuPath = "Assets/Art/Heroes/kira/kira_kosaku.fbx";
        const string OkadaPath = "Assets/Art/Heroes/okada/okada.fbx";

        static readonly HashSet<string> LiShuwenGlassesNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Geoset_1",
            "Geoset_5",
            "Geoset_40",
            "Geoset_48",
            "Geoset_89",
        };

        public override int GetPostprocessOrder() => 110;
        public override uint GetVersion() => 7;

        string NormalizedPath => string.IsNullOrEmpty(assetPath) ? string.Empty : assetPath.Replace('\\', '/');

        bool IsKiraNecktieFbx =>
            string.Equals(NormalizedPath, KiraPath, StringComparison.OrdinalIgnoreCase)
            || string.Equals(NormalizedPath, KiraKosakuPath, StringComparison.OrdinalIgnoreCase);

        bool IsOkadaFbx =>
            string.Equals(NormalizedPath, OkadaPath, StringComparison.OrdinalIgnoreCase);

        bool IsHeroFbx =>
            NormalizedPath.StartsWith(HeroesFolder, StringComparison.OrdinalIgnoreCase)
            && NormalizedPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
            && !NormalizedPath.Contains("/Resources/BillyFps/");

        bool IsCharacterAoFbx =>
            NormalizedPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
            && !NormalizedPath.Contains("/Resources/BillyFps/")
            && !NormalizedPath.Contains("/vfx/")
            && (NormalizedPath.StartsWith(HeroesFolder, StringComparison.OrdinalIgnoreCase)
                || NormalizedPath.StartsWith(MastersFolder, StringComparison.OrdinalIgnoreCase)
                || NormalizedPath.StartsWith(StrashilkaFolder, StringComparison.OrdinalIgnoreCase)
                || NormalizedPath.EndsWith("/pepsiman.fbx", StringComparison.OrdinalIgnoreCase));

        void OnPreprocessModel()
        {
            if (!IsHeroFbx) return;
            var importer = assetImporter as ModelImporter;
            if (importer == null) return;
            importer.meshCompression = ModelImporterMeshCompression.Low;
        }

        void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (IsKiraNecktieFbx)
                KiraNecktieDrape.DrapeStaticNecktieClip(root, clip);
            else if (IsOkadaFbx)
                OkadaSleeveCollider.ConstrainClip(root, clip);
        }

        void OnPostprocessModel(GameObject root)
        {
            if (IsKiraNecktieFbx)
            {
                KiraNecktieDrape.ApplyDefaultRestDrape(root);
            }
            else if (IsOkadaFbx)
            {
                OkadaSleeveCollider.ApplyDefaultRestPose(root);
            }
            else if (string.Equals(NormalizedPath, LiShuwenPath, StringComparison.OrdinalIgnoreCase))
            {
                int remaining = HeroMeshSimplifier.MergeSkinnedMeshRenderers(
                    root, LiShuwenGlassesNames, out int merged, out int submeshes);
                if (merged > 1)
                    Debug.Log($"HeroModelPostprocessor: Li Shuwen merged {merged} body SMRs into 1 ({submeshes} submeshes), total SMRs={remaining}.");
            }
            else if (string.Equals(NormalizedPath, TohnoShikiPath, StringComparison.OrdinalIgnoreCase))
            {
                int flipped = HeroMeshSimplifier.RepairMixedWinding(root, "Geoset_1");
                if (flipped > 0)
                    Debug.Log($"HeroModelPostprocessor: Tohno Shiki repaired {flipped} inverted triangles on Geoset_1.");
            }
            else if (string.Equals(NormalizedPath, TohnoQiyePath, StringComparison.OrdinalIgnoreCase))
            {
                int flipped = HeroMeshSimplifier.RepairMixedWinding(root, "Geoset_2");
                if (flipped > 0)
                    Debug.Log($"HeroModelPostprocessor: Qiye repaired {flipped} inverted triangles on Geoset_2.");
            }

            if (IsCharacterAoFbx)
                HeroMeshAoBaker.BakeRestPoseAoAndHeight(root);
        }
    }
}
