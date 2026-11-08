using System.Collections.Generic;
using Fbt.Vfx;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// An imported model (FBX through VmdlModelImporter: legacy Animation clips in vmdl order) as
    /// C_OP_RenderModels sees it. Model space is converted to Source: Unity local (x right, y up,
    /// z forward, meters) = Source local (-y, z, x) * <see cref="WorldScale.MetersPerUnit"/>.
    /// </summary>
    public sealed class UnityParticleModel : IParticleModel
    {
        public readonly GameObject Prefab;
        readonly List<AnimationClip> clips = new List<AnimationClip>();
        readonly string[] names;
        static readonly string[] DefaultGroups = { "default" };
        static readonly int[][] NoBodyGroups = new int[0][];

        public UnityParticleModel(GameObject prefab)
        {
            Prefab = prefab;
            // Animation states exist only on an instance: read them from a copy under an inactive parent.
            var holder = new GameObject("VFX model probe");
            holder.SetActive(false);
            var anim = Object.Instantiate(prefab, holder.transform).GetComponent<Animation>();
            if (anim != null) foreach (AnimationState state in anim) clips.Add(state.clip);
            Object.DestroyImmediate(holder);
            names = new string[clips.Count];
            for (int i = 0; i < clips.Count; i++) names[i] = clips[i].name;
            CanAnimate = clips.Count > 0 && prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
            BoundsCenter = ToSourceLocal(LocalBoundsCenter(prefab));
        }

        public AnimationClip Clip(int sequence) => clips[sequence];

        public IReadOnlyList<string> Sequences => names;
        public bool IsLooping(int sequence) => clips[sequence].isLooping || clips[sequence].wrapMode == WrapMode.Loop;
        public float CycleFrames(int sequence) => clips[sequence].length * clips[sequence].frameRate;
        public float CycleDuration(int sequence) => clips[sequence].length;
        public bool CanAnimate { get; }
        // The importer makes every hero material opaque URP Lit.
        public bool IsTranslucent => false;
        public Num.Vector3 BoundsCenter { get; }
        // shortcut: one skin and one mesh group; bodygroups stay as the import set them. Map the vmdl's
        // material groups and mesh groups when an effect picks a skin or a body group on a model we have.
        public IReadOnlyList<string> MaterialGroups => DefaultGroups;
        public int MeshGroupCount => 1;
        public ulong DefaultMeshGroupMask => 1;
        public IReadOnlyList<int[]> BodyGroups => NoBodyGroups;

        public static Num.Vector3 ToSourceLocal(Vector3 u) => new Num.Vector3(u.z, -u.x, u.y) / WorldScale.MetersPerUnit;

        /// <summary>Centre of the meshes' bounds in the prefab's space (bind pose).</summary>
        static Vector3 LocalBoundsCenter(GameObject prefab)
        {
            var root = prefab.transform.worldToLocalMatrix;
            bool any = false;
            var b = new Bounds();
            void Add(Bounds mesh, Transform t)
            {
                var m = root * t.localToWorldMatrix;
                var c = m.MultiplyPoint3x4(mesh.center);
                if (!any) { b = new Bounds(c, Vector3.zero); any = true; }
                b.Encapsulate(m.MultiplyPoint3x4(mesh.min));
                b.Encapsulate(m.MultiplyPoint3x4(mesh.max));
            }
            foreach (var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.sharedMesh != null) Add(r.sharedMesh.bounds, r.transform);
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) Add(f.sharedMesh.bounds, f.transform);
            return any ? b.center : Vector3.zero;
        }
    }
}
