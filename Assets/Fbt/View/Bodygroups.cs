using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>Receives bodygroup events baked into clips by the vmdl importer: shows or hides a mesh node.</summary>
    public sealed class Bodygroups : MonoBehaviour
    {
        readonly HashSet<Renderer> hiddenNodes = new HashSet<Renderer>();
        bool meshHidden;

        internal void Init(Renderer[] renderers)
        {
            hiddenNodes.Clear();
            foreach (var r in renderers)
                if (r != null && !r.enabled) hiddenNodes.Add(r);
        }

        internal void SetMeshHidden(bool hidden, Renderer[] renderers)
        {
            meshHidden = hidden;
            foreach (var r in renderers)
                if (r != null) r.enabled = !hidden && !hiddenNodes.Contains(r);
        }

        void Bodygroup(AnimationEvent e)
        {
            var node = transform.Find(e.stringParameter);
            if (node == null || !node.TryGetComponent<Renderer>(out var r)) return;
            bool show = e.intParameter != 0;
            if (show) hiddenNodes.Remove(r);
            else hiddenNodes.Add(r);
            r.enabled = show && !meshHidden;
        }
    }
}
