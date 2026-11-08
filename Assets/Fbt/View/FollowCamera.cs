using UnityEngine;

namespace Fbt.View
{
    /// <summary>Keeps the camera's scene offset from the world origin, centred on the own unit.</summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        // Seconds for the camera to close most of the gap; small enough to feel attached.
        [SerializeField] float smoothTime = 0.08f;
        [SerializeField] UnitViews units;

        Vector3 offset;
        Vector3 velocity;

        void Awake()
        {
            if (units == null) units = FindFirstObjectByType<UnitViews>();
            offset = transform.position;
        }

        void LateUpdate()
        {
            var own = units.Own;
            if (own == null) return;
            transform.position = Vector3.SmoothDamp(transform.position, own.position + offset, ref velocity, smoothTime);
        }
    }
}
