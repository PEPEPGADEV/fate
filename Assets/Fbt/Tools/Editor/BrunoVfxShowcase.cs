using System.IO;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>Ensures Bruno VFX shader ref materials &amp; texture import settings in Resources/Vfx.</summary>
    public static class BrunoVfxShowcase
    {
        const string AtlasPath = "Assets/Fbt/View/Resources/Vfx/BrunoJojoKatakana.png";
        const string VoidRefPath = "Assets/Fbt/View/Resources/Vfx/BrunoZipperVoidRef.mat";
        const string MetalRefPath = "Assets/Fbt/View/Resources/Vfx/BrunoZipperMetalRef.mat";
        const string CutCapRefPath = "Assets/Fbt/View/Resources/Vfx/BrunoZipperCutCapRef.mat";
        const string KataRefPath = "Assets/Fbt/View/Resources/Vfx/BrunoKatakanaRef.mat";
        const string BrunoFbxPath = "Assets/Art/Heroes/bruno/bruno.fbx";
        const string StandFbxPath = "Assets/Art/Heroes/bruno/bruno_stand.fbx";

        [MenuItem("Fbt/VFX/Ensure Bruno VFX Assets")]
        public static void EnsureAssets()
        {
            if (AssetImporter.GetAtPath(AtlasPath) is TextureImporter ti)
            {
                bool dirty = ti.sRGBTexture
                    || ti.alphaIsTransparency
                    || ti.alphaSource != TextureImporterAlphaSource.FromInput
                    || ti.wrapMode != TextureWrapMode.Clamp
                    || ti.textureCompression != TextureImporterCompression.Uncompressed
                    || !ti.mipmapEnabled
                    || ti.filterMode != FilterMode.Trilinear
                    || ti.anisoLevel != 8;
                if (dirty)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = false;
                    ti.alphaSource = TextureImporterAlphaSource.FromInput;
                    ti.alphaIsTransparency = false;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.mipmapEnabled = true;
                    ti.filterMode = FilterMode.Trilinear;
                    ti.anisoLevel = 8;
                    ti.npotScale = TextureImporterNPOTScale.None;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.SaveAndReimport();
                }
            }

            EnsureRefMat(VoidRefPath, "Fbt/BrunoZipperVoid", null);
            EnsureRefMat(MetalRefPath, "Fbt/BrunoZipperMetal", null);
            EnsureRefMat(CutCapRefPath, "Fbt/BrunoZipperCutCap", null);
            EnsureRefMat(KataRefPath, "Fbt/BrunoKatakana", AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            LogModelAudit("Bruno", BrunoFbxPath);
            LogModelAudit("StickyFingers", StandFbxPath);
        }

        static void EnsureRefMat(string assetPath, string shaderName, Texture2D mainTex)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogError($"BrunoVfxShowcase: shader '{shaderName}' not found!");
                return;
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
                mat = new Material(sh) { name = Path.GetFileNameWithoutExtension(assetPath) };
                if (mainTex != null) mat.SetTexture("_MainTex", mainTex);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = sh;
                if (mainTex != null) mat.SetTexture("_MainTex", mainTex);
                EditorUtility.SetDirty(mat);
            }
        }

        static void LogModelAudit(string label, string fbxPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (go == null) { Debug.LogError($"BrunoVfxShowcase: missing {fbxPath}"); return; }
            var anim = go.GetComponent<Animation>();
            int clips = anim != null ? AnimationUtility.GetAnimationClips(go).Length : 0;
            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            string matName = smrs.Length > 0 && smrs[0].sharedMaterial != null
                ? $"{smrs[0].sharedMaterial.name} ({smrs[0].sharedMaterial.shader.name})" : "(none)";
            Debug.Log($"BrunoVfxShowcase audit [{label}]: clips={clips}, smrs={smrs.Length}, mat={matName}");
        }
    }
}
