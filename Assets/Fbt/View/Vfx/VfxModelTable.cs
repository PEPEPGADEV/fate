using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Imported models by their Source path ("models/heroes/ikki/htyh2222.vmdl"), for C_OP_RenderModels
    /// lists. Written by Fbt/VFX/Import Particles to Resources/vfx/models.asset.
    /// </summary>
    public sealed class VfxModelTable : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string path;
            public GameObject model;
        }

        public List<Entry> entries = new List<Entry>();

        public GameObject Find(string path)
        {
            foreach (var e in entries) if (e.path == path) return e.model;
            return null;
        }
    }
}
