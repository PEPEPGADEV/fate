using UnityEngine;

namespace Fbt.View
{
    public sealed class ParticleModelSkins : MonoBehaviour
    {
        public string SourcePath;
        // shortcut: one material per skin; add per-submesh remaps when a particle model needs them.
        public string[] Materials;
        // Per-renderer default .vmat paths (in GetComponentsInChildren<Renderer>(true) order) for stock models.
        public string[] RendererMaterials;
        // True when child renderers are mutually-exclusive choices of bodygroup 0 (m_nBodyGroupField / m_nSubModelField).
        public bool RenderersAsBodyGroup;
    }
}
