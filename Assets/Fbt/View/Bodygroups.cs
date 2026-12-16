using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>Receives bodygroup events baked into clips by the vmdl importer: shows or hides a mesh node.</summary>
    public sealed class Bodygroups : MonoBehaviour
    {
        static readonly Dictionary<AnimationClip, AnimationEvent[]> cachedEvents = new Dictionary<AnimationClip, AnimationEvent[]>();

        readonly HashSet<Renderer> defaultHiddenNodes = new HashSet<Renderer>();
        readonly HashSet<Renderer> hiddenNodes = new HashSet<Renderer>();
        // FBX bodygroups may name either the GameObject or its sharedMesh (with or without ModelDoc's _meshXXXX suffix).
        readonly Dictionary<string, Renderer> byName = new Dictionary<string, Renderer>();
        bool meshHidden;

        internal void Init(Renderer[] renderers)
        {
            defaultHiddenNodes.Clear();
            hiddenNodes.Clear();
            byName.Clear();
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (!r.enabled)
                {
                    defaultHiddenNodes.Add(r);
                    hiddenNodes.Add(r);
                }
                byName[r.name] = r;
                string strippedObj = VmdlModel.StripMeshSuffix(r.name);
                if (!string.IsNullOrEmpty(strippedObj)) byName[strippedObj] = r;
                string meshName = r is SkinnedMeshRenderer smr && smr.sharedMesh != null ? smr.sharedMesh.name
                    : r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null ? mf.sharedMesh.name : null;
                if (!string.IsNullOrEmpty(meshName))
                {
                    byName[meshName] = r;
                    string strippedMesh = VmdlModel.StripMeshSuffix(meshName);
                    if (!string.IsNullOrEmpty(strippedMesh)) byName[strippedMesh] = r;
                }
            }
        }

        internal void ResetToDefaults(Renderer[] renderers)
        {
            hiddenNodes.Clear();
            foreach (var r in defaultHiddenNodes)
                hiddenNodes.Add(r);
            if (renderers == null) return;
            foreach (var r in renderers)
                if (r != null) r.enabled = !meshHidden && !hiddenNodes.Contains(r);
        }

        internal void SetMeshHidden(bool hidden, Renderer[] renderers)
        {
            meshHidden = hidden;
            foreach (var r in renderers)
                if (r != null) r.enabled = !hidden && !hiddenNodes.Contains(r);
        }

        internal bool IsNodeHidden(Renderer renderer) => renderer != null && hiddenNodes.Contains(renderer);

        /// <summary>
        /// Evaluates bodygroup events up to <paramref name="time"/> immediately so frame-0 bodygroups apply even
        /// when a clip starts paused (speed = 0), jumps past frame 0, or is sampled manually by VFX models.
        /// </summary>
        internal void ApplyAt(AnimationClip clip, float time = 0f)
        {
            if (clip == null) return;
            if (!cachedEvents.TryGetValue(clip, out var events))
                cachedEvents[clip] = events = clip.events;
            if (events.Length == 0) return;
            float limit = time + 0.001f;
            for (int i = 0; i < events.Length; i++)
            {
                var ev = events[i];
                if (ev.time <= limit && ev.functionName == "Bodygroup")
                    SetNodeVisible(ev.stringParameter, ev.intParameter != 0);
            }
        }

        void Bodygroup(AnimationEvent e) => SetNodeVisible(e.stringParameter, e.intParameter != 0);

        void SetNodeVisible(string nodeName, bool show)
        {
            if (string.IsNullOrEmpty(nodeName)) return;
            if (!byName.TryGetValue(nodeName, out var r) || r == null)
            {
                string stripped = VmdlModel.StripMeshSuffix(nodeName);
                if (!byName.TryGetValue(stripped, out r) || r == null)
                {
                    var node = transform.Find(nodeName);
                    if (node == null && stripped != nodeName) node = transform.Find(stripped);
                    if (node == null || !node.TryGetComponent(out r)) return;
                }
                byName[nodeName] = r;
            }
            if (show) hiddenNodes.Remove(r);
            else hiddenNodes.Add(r);
            r.enabled = show && !meshHidden;
        }
    }
}
