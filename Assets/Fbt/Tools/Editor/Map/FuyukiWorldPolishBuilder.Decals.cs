using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.Tools
{
    public static partial class FuyukiWorldPolishBuilder
    {
        const string MaterialsDir = "Assets/Art/Maps/Fuyuki/Materials";
        const string Lit118MatPath = MaterialsDir + "/lit_118.mat";

        static readonly string[] TransparentGroundDecalMaterials =
        {
            "overlay_petals_plumblossom_00_015.mat",
            "overlay_petals_plumblossom_00_016.mat",
            "overlay_petals_plumblossom_00_018.mat",
            "overlay_petals_plumblossom_00_019.mat",
            "overlay_petals_plumblossom_00_021.mat",
            "overlay_puddle002_020.mat",
            "overlay_leaves_fallen_00_017.mat",
            "overlay_leaves_white_ti10_022.mat",
            "overlay_path_border_tint_000_789.mat",
            "overlay_wood001_023.mat",
            "vapor_white_001_026.mat",
        };

        static int FixTransparentGroundDecals()
        {
            Shader decalShader = Shader.Find("Fbt/Map/FuyukiDecal");
            if (decalShader == null)
            {
                Debug.LogWarning("FuyukiWorldPolishBuilder: missing shader 'Fbt/Map/FuyukiDecal'.");
                return 0;
            }

            int fixedCount = 0;
            for (int i = 0; i < TransparentGroundDecalMaterials.Length; i++)
            {
                string path = $"{MaterialsDir}/{TransparentGroundDecalMaterials[i]}";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    Debug.LogWarning($"FuyukiWorldPolishBuilder: missing decal material '{path}'.");
                    continue;
                }

                Texture baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                Vector2 baseScale = mat.HasProperty("_BaseMap") ? mat.GetTextureScale("_BaseMap") : Vector2.one;
                Vector2 baseOffset = mat.HasProperty("_BaseMap") ? mat.GetTextureOffset("_BaseMap") : Vector2.zero;
                Color baseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                float cull = mat.HasProperty("_Cull") ? mat.GetFloat("_Cull") : (float)CullMode.Back;

                if (mat.shader != decalShader)
                    mat.shader = decalShader;

                mat.SetTexture("_BaseMap", baseMap);
                mat.SetTextureScale("_BaseMap", baseScale);
                mat.SetTextureOffset("_BaseMap", baseOffset);
                mat.SetColor("_BaseColor", baseColor);
                mat.SetFloat("_Cull", cull);
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(mat);
                fixedCount++;
            }

            var lit118 = AssetDatabase.LoadAssetAtPath<Material>(Lit118MatPath);
            if (lit118 != null)
            {
                lit118.SetFloat("_BlendModePreserveSpecular", 0f);
                lit118.SetFloat("_EnvironmentReflections", 0f);
                lit118.SetFloat("_SpecularHighlights", 0f);
                lit118.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                lit118.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                lit118.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                lit118.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lit118.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                EditorUtility.SetDirty(lit118);
                fixedCount++;
            }

            return fixedCount;
        }
    }
}
