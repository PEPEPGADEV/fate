using UnityEngine;

namespace Fbt.View
{
    /// <summary>Marks a map Point Light whose intensity scales with the current time-of-day night share.</summary>
    public sealed class MapNightLight : MonoBehaviour
    {
        [SerializeField] Light targetLight;
        [SerializeField] float maxIntensity = 5f;

        float lastShare = -1f;
        bool lastEnabled;

        public float MaxIntensity
        {
            get => maxIntensity;
            set
            {
                maxIntensity = value;
                lastShare = -1f;
            }
        }

        void OnEnable()
        {
            lastShare = -1f;
        }

        public void ApplyNightShare(float share)
        {
            if (targetLight == null)
            {
                targetLight = GetComponent<Light>();
                if (targetLight == null) return;
                lastShare = -1f;
            }
            bool shouldEnable = share > 0.01f;
            if (lastShare >= 0f && shouldEnable == lastEnabled && Mathf.Abs(share - lastShare) < 0.005f)
                return;
            lastShare = share;
            lastEnabled = shouldEnable;
            targetLight.intensity = maxIntensity * share;
            if (targetLight.enabled != shouldEnable)
                targetLight.enabled = shouldEnable;
        }
    }
}
