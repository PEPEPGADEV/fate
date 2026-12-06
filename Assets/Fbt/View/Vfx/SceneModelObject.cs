using Fbt.Vfx;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// A live instance of a model prefab as the object a control point is bound to (VRF
    /// ParticleModelNodeObject): its scale relative to the prefab and the legacy clip it plays.
    /// </summary>
    public sealed class SceneModelObject : IParticleModelObject
    {
        readonly UnityParticleModel model;
        readonly Transform instance;
        readonly Animation animation;
        readonly AnimationState[] states;
        readonly Transform[] bones;
        readonly int fixedSequence = -2;
        readonly float prefabScale;
        // Per-frame snapshot captured on the main thread so parallel particle stepping reads pure C# data.
        int snapshotFrame = -1;
        bool useSnapshot, cachedBonesValid;
        System.Numerics.Matrix4x4 cachedTransform;
        System.Numerics.Matrix4x4[] cachedBonePose;
        float cachedScale, cachedSequenceRate;
        int cachedSequenceIndex;
        internal float UnitTimeScale = 1f;

        public IParticleModel Model => model;
        public System.Numerics.Matrix4x4 Transform => useSnapshot ? cachedTransform
            : instance != null ? UnityParticleModel.SourceTransform(instance) : System.Numerics.Matrix4x4.Identity;
        public void GetBonePose(System.Numerics.Matrix4x4[] pose)
        {
            if (useSnapshot)
            {
                if (cachedBonesValid && cachedBonePose != null && cachedBonePose.Length == pose.Length)
                    System.Array.Copy(cachedBonePose, pose, pose.Length);
                else
                    for (int i = 0; i < pose.Length; i++) pose[i] = System.Numerics.Matrix4x4.Identity;
                return;
            }
            if (instance != null) model.GetPose(instance, bones, pose);
            else for (int i = 0; i < pose.Length; i++) pose[i] = System.Numerics.Matrix4x4.Identity;
        }

        public SceneModelObject(UnityParticleModel model, GameObject instance)
        {
            this.model = model;
            this.instance = instance.transform;
            animation = instance.GetComponent<Animation>();
            var names = model.Sequences;
            if (animation != null && names.Count > 0)
            {
                states = new AnimationState[names.Count];
                for (int i = 0; i < names.Count; i++) states[i] = animation[names[i]];
            }
            bones = model.FindBones(this.instance);
            var p = model.Prefab.transform.localScale;
            prefabScale = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
        }

        internal SceneModelObject(UnityParticleModel model, Transform instance, int fixedSequence)
        {
            this.model = model;
            this.instance = instance;
            this.fixedSequence = fixedSequence;
            bones = model.FindBones(instance);
            var p = model.Prefab != null ? model.Prefab.transform.localScale : Vector3.one;
            prefabScale = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
        }

        /// <summary>Captures transform, pose and animation state once per frame on the main thread for worker-thread reads.</summary>
        internal bool BeginFrame(int frame, bool needBones = true)
        {
            if (snapshotFrame == frame)
            {
                if (needBones && !cachedBonesValid)
                {
                    int boneCount = model.Geometry.BindPose.Length;
                    if (cachedBonePose == null || cachedBonePose.Length != boneCount) cachedBonePose = new System.Numerics.Matrix4x4[boneCount];
                    if (instance != null) model.GetPose(instance, bones, cachedBonePose);
                    else System.Array.Copy(model.Geometry.BindPose, cachedBonePose, boneCount);
                    cachedBonesValid = true;
                }
                return false;
            }
            snapshotFrame = frame;
            useSnapshot = true;
            cachedBonesValid = false;
            if (instance == null)
            {
                cachedTransform = System.Numerics.Matrix4x4.Identity;
                cachedScale = 1f;
                cachedSequenceIndex = fixedSequence >= -1 ? fixedSequence : -1;
                cachedSequenceRate = 1f;
                if (needBones)
                {
                    int bc = model.Geometry.BindPose.Length;
                    if (cachedBonePose == null || cachedBonePose.Length != bc) cachedBonePose = new System.Numerics.Matrix4x4[bc];
                    System.Array.Copy(model.Geometry.BindPose, cachedBonePose, bc);
                    cachedBonesValid = true;
                }
                return true;
            }
            cachedTransform = UnityParticleModel.SourceTransform(instance);
            cachedScale = ReadScale();
            if (fixedSequence >= -1)
            {
                cachedSequenceIndex = fixedSequence;
                cachedSequenceRate = 1f;
            }
            else if (Active(out var state, out int seqIdx))
            {
                cachedSequenceIndex = seqIdx;
                cachedSequenceRate = animation.enabled ? state.speed / Mathf.Max(0.0001f, UnitTimeScale) : 0f;
            }
            else
            {
                cachedSequenceIndex = -1;
                cachedSequenceRate = 1f;
            }
            if (needBones)
            {
                int boneCount = model.Geometry.BindPose.Length;
                if (cachedBonePose == null || cachedBonePose.Length != boneCount) cachedBonePose = new System.Numerics.Matrix4x4[boneCount];
                model.GetPose(instance, bones, cachedBonePose);
                cachedBonesValid = true;
            }
            return true;
        }

        internal void EndFrame()
        {
            useSnapshot = false;
            cachedBonesValid = false;
        }

        public float Scale => useSnapshot ? cachedScale : ReadScale();

        float ReadScale()
        {
            if (instance == null) return 1f;
            var s = instance.lossyScale;
            return Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)) / (prefabScale > 0f ? prefabScale : 1f);
        }

        public int SequenceIndex => useSnapshot ? cachedSequenceIndex
            : fixedSequence >= -1 ? fixedSequence
            : (Active(out _, out int seqIdx) ? seqIdx : -1);

        public float SequenceRate => useSnapshot ? cachedSequenceRate
            : fixedSequence >= -1 ? 1f
            : (!Active(out var state, out _) ? 1f : animation.enabled ? state.speed / Mathf.Max(0.0001f, UnitTimeScale) : 0f);

        int lastActiveIndex = -1;

        // The playing state with the most weight, as VRF reads the controller's active animation.
        bool Active(out AnimationState active, out int sequenceIndex)
        {
            active = null;
            sequenceIndex = -1;
            if (animation == null || states == null) return false;
            int last = lastActiveIndex;
            if ((uint)last < (uint)states.Length)
            {
                var prev = states[last];
                if (prev != null && prev.enabled && prev.weight >= 0.999f)
                {
                    active = prev;
                    sequenceIndex = last;
                    return true;
                }
            }
            for (int i = 0; i < states.Length; i++)
            {
                var state = states[i];
                if (state != null && state.enabled && state.weight > 0f && (active == null || state.weight > active.weight))
                {
                    active = state;
                    sequenceIndex = i;
                }
            }
            lastActiveIndex = sequenceIndex;
            return active != null;
        }
    }
}
