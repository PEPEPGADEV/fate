using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.Tools
{
    /// <summary>
    /// Stores original mesh/material bindings before FuyukiMapOptimizer merges palette submeshes,
    /// so optimization is 100% lossless, reversible, and idempotent across repeated runs.
    /// </summary>
    public sealed class FuyukiOrigBindings : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string PrefabPath;
            public string TransformPath;
            public Mesh OrigMesh;
            public Material[] OrigMaterials;
            public ShadowCastingMode OrigShadow;
        }

        [Serializable]
        public struct ChunkOverride
        {
            public string LayerName;
            public string ChunkName;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public Vector3 LocalScale;
            public bool Active;
            public bool Removed;
        }

        public List<Entry> Entries = new List<Entry>();
        public List<ChunkOverride> ChunkOverrides = new List<ChunkOverride>();
    }
}
