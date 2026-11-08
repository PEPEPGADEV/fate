using UnityEngine;

namespace Fbt.View
{
    /// <summary>Receives bodygroup events baked into clips by the vmdl importer: shows or hides a mesh node.</summary>
    public sealed class Bodygroups : MonoBehaviour
    {
        void Bodygroup(AnimationEvent e)
        {
            var node = transform.Find(e.stringParameter);
            if (node != null && node.TryGetComponent<Renderer>(out var r)) r.enabled = e.intParameter != 0;
        }
    }
}
