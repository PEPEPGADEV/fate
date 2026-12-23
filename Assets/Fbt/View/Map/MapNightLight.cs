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
        Color baseColor = Color.white;
        Color lastColor = Color.white;
        bool hasBaseColor;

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

        public void ApplyNightShare(float share) => ApplyNightShareTinted(share, Color.white, useTint: false);

        public void ApplyNightShareTinted(float share, Color tintColor, bool useTint = true)
        {
            if (targetLight == null)
            {
                targetLight = GetComponent<Light>();
                if (targetLight == null) return;
                lastShare = -1f;
            }
            if (!hasBaseColor)
            {
                baseColor = targetLight.color;
                lastColor = baseColor;
                hasBaseColor = true;
            }
            Color desiredColor = useTint ? tintColor : baseColor;
            bool shouldEnable = share > 0.01f;
            bool colorChanged = Mathf.Abs(desiredColor.r - lastColor.r) > 0.008f
                || Mathf.Abs(desiredColor.g - lastColor.g) > 0.008f
                || Mathf.Abs(desiredColor.b - lastColor.b) > 0.008f;
            if (lastShare >= 0f && shouldEnable == lastEnabled && Mathf.Abs(share - lastShare) < 0.005f && !colorChanged)
                return;
            lastShare = share;
            lastEnabled = shouldEnable;
            lastColor = desiredColor;
            targetLight.intensity = maxIntensity * share;
            targetLight.color = desiredColor;
            if (targetLight.enabled != shouldEnable)
                targetLight.enabled = shouldEnable;
        }
    }
}
