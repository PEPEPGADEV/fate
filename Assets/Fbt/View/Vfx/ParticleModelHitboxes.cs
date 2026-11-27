// Created by ChatGPT/Codex.
using System;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>Original ModelDoc hitboxes, baked into the imported prefab for runtime VFX queries.</summary>
    public sealed class ParticleModelHitboxes : MonoBehaviour
    {
        [Serializable]
        public struct Box
        {
            public string Set, Bone;
            public Vector3 Min, Max;
        }
        public float BoneUnitScale = WorldScale.MetersPerUnit;
        public Box[] Boxes = Array.Empty<Box>();
    }
}
