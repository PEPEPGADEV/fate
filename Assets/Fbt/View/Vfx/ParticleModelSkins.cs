// Created by ChatGPT/Codex.
using UnityEngine;

namespace Fbt.View
{
    public sealed class ParticleModelSkins : MonoBehaviour
    {
        public string SourcePath;
        // shortcut: one material per skin; add per-submesh remaps when a particle model needs them.
        public string[] Materials;
    }
}
