using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Shared presentation clock state derived from the active simulation: exposes the drawn global time scale,
    /// computes time-scaled crossfades and bullet-time 3D audio (subtle pitch + low-pass muffle), and drives <c>_FbtMapTime</c>.
    /// </summary>
    internal static class ViewClock
    {
        static readonly int FbtMapTimeId = Shader.PropertyToID("_FbtMapTime");
        static readonly int FbtMapTimeActiveId = Shader.PropertyToID("_FbtMapTimeActive");
        static float mapShaderTime;

        public static float GlobalTimeScale { get; set; } = 1f;
        public static float OwnTimeScale { get; set; } = 1f;

        public static float EffectiveAudioPitch(float unitTimeScale)
        {
            float s = unitTimeScale * Mathf.Max(0.05f, Time.timeScale);
            return s < 1f
                ? 0.82f + 0.18f * Mathf.Clamp01(s)
                : Mathf.Clamp(1f + (s - 1f) * 0.15f, 1f, 1.15f);
        }

        public static float EffectiveLowPassCutoff(float unitTimeScale, out bool active)
        {
            float s = unitTimeScale * Mathf.Max(0.05f, Time.timeScale);
            if (s >= 0.99f)
            {
                active = false;
                return 22000f;
            }
            active = true;
            return 1500f * Mathf.Pow(22000f / 1500f, Mathf.Clamp01(s));
        }

        public static void ApplyBulletTimeAudio(AudioSource primary, AudioSource secondary, AudioLowPassFilter lowPass, float unitTimeScale)
        {
            float pitch = EffectiveAudioPitch(unitTimeScale);
            if (primary != null && Mathf.Abs(primary.pitch - pitch) > 1e-3f) primary.pitch = pitch;
            if (secondary != null && Mathf.Abs(secondary.pitch - pitch) > 1e-3f) secondary.pitch = pitch;
            if (lowPass != null)
            {
                float cutoff = EffectiveLowPassCutoff(unitTimeScale, out bool active);
                if (lowPass.enabled != active) lowPass.enabled = active;
                if (active && Mathf.Abs(lowPass.cutoffFrequency - cutoff) > 1e-3f) lowPass.cutoffFrequency = cutoff;
            }
        }

        public static float ScaledCrossFade(float baseFade, float unitTimeScale)
        {
            if (baseFade <= 0f) return 0f;
            return Mathf.Clamp(baseFade / Mathf.Max(0.05f, unitTimeScale), 0f, 1.5f);
        }

        public static void StepMapShaderClock(float deltaTime, float globalTimeScale, bool paused)
        {
            if (!paused && deltaTime > 0f)
                mapShaderTime += Mathf.Min(deltaTime, 0.1f) * Mathf.Max(0f, globalTimeScale);
            Shader.SetGlobalFloat(FbtMapTimeId, mapShaderTime);
            Shader.SetGlobalFloat(FbtMapTimeActiveId, 1f);
        }

        public static void ResetMapShaderClock()
        {
            mapShaderTime = 0f;
            Shader.SetGlobalFloat(FbtMapTimeActiveId, 0f);
        }
    }
}
