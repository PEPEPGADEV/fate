using UnityEngine;

namespace Fbt.View
{
    /// <summary>Marks a map Point Light whose intensity scales with the current time-of-day night share.</summary>
    public sealed class MapNightLight : MonoBehaviour
    {
        [SerializeField] Light targetLight;
        [SerializeField] float maxIntensity = 5f;

        public float MaxIntensity
        {
            get => maxIntensity;
            set => maxIntensity = value;
        }

        public void ApplyNightShare(float share)
        {
            if (targetLight == null) targetLight = GetComponent<Light>();
            if (targetLight == null) return;
            targetLight.intensity = maxIntensity * share;
            targetLight.enabled = share > 0.01f;
        }
    }
}
