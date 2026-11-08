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

        public SceneModelObject(UnityParticleModel model, GameObject instance)
        {
            this.model = model;
            this.instance = instance.transform;
            animation = instance.GetComponent<Animation>();
        }

        public float Scale
        {
            get
            {
                var s = instance.lossyScale;
                var p = model.Prefab.transform.localScale;
                float prefab = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
                return Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)) / (prefab > 0f ? prefab : 1f);
            }
        }

        public int SequenceIndex => Active(out var state) ? IndexOf(state.clip) : -1;

        public float SequenceRate => !Active(out var state) ? 1f : animation.enabled ? state.speed : 0f;

        // The playing state with the most weight, as VRF reads the controller's active animation.
        bool Active(out AnimationState active)
        {
            active = null;
            if (animation == null) return false;
            foreach (AnimationState state in animation)
                if (animation.IsPlaying(state.name) && (active == null || state.weight > active.weight)) active = state;
            return active != null;
        }

        int IndexOf(AnimationClip clip)
        {
            var names = model.Sequences;
            for (int i = 0; i < names.Count; i++) if (names[i] == clip.name) return i;
            return -1;
        }
    }
}
