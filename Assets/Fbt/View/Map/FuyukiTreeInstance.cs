using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Editable per-tree tint applied via MaterialPropertyBlock when rendered standalone; skipped with zero cost
    /// when pre-baked into spatial foliage chunks (renderer disabled). Alpha = 0 marks sakura blossoms.
    /// </summary>
    [ExecuteAlways]
    public sealed class FuyukiTreeInstance : MonoBehaviour
    {
        static readonly int InstanceColorId = Shader.PropertyToID("_InstanceColor");

        [SerializeField] Renderer foliageRenderer;
        [SerializeField] Color tint = Color.white;

        MaterialPropertyBlock block;

        public Color Tint
        {
            get => tint;
            set
            {
                tint = value;
                ApplyTint();
            }
        }

        public void Setup(Renderer foliage, Color treeTint)
        {
            foliageRenderer = foliage;
            tint = treeTint;
            ApplyTint();
        }

        void OnEnable() => ApplyTint();
        void OnValidate() => ApplyTint();

        public void ApplyTint()
        {
            if (foliageRenderer == null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    var renderers = GetComponentsInChildren<Renderer>(true);
                    foreach (var r in renderers)
                    {
                        var mat = r.sharedMaterial;
                        if (mat != null && mat.shader != null && mat.shader.name == "Fbt/Map/FuyukiLeaf")
                        {
                            foliageRenderer = r;
                            break;
                        }
                    }
                }
#endif
                if (foliageRenderer == null) return;
            }
            if (!foliageRenderer.enabled) return;

            block ??= new MaterialPropertyBlock();
            foliageRenderer.GetPropertyBlock(block);
            block.SetColor(InstanceColorId, tint);
            foliageRenderer.SetPropertyBlock(block);
        }
    }
}
