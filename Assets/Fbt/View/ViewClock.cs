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

        public const float MansionFoggedSfxScale = 0.28f;
        public const float MansionFoggedLowPassCutoff = 480f;

        public static float GlobalTimeScale { get; set; } = 1f;
        public static float OwnTimeScale { get; set; } = 1f;
        public static bool MansionFoWAcousticActive { get; set; }
        public static int MansionFoWOwnTeam { get; set; } = -1;

        static float snowMuffle;
        static float mentalMuffle;

        /// <summary>
        /// Evaluates per-source acoustic muffling through walls and Fog of War during the Round 10 Tohno Mansion Event:
        /// visible sources play crystal-clear (returns <c>false</c>); fogged sources play attenuated (<c>0.28x</c>) and
        /// muffled at <c>480 Hz</c> (returns <c>true</c>).
        /// </summary>
        public static bool EvaluateMansionSourceMuffle(Vector3 worldPos, out float sfxScale, out float lpCutoff)
        {
            sfxScale = 1f;
            lpCutoff = 22000f;
            if (!MansionFoWAcousticActive) return false;
            var simPos = new System.Numerics.Vector2(
                worldPos.x / WorldScale.MetersPerUnit,
                worldPos.z / WorldScale.MetersPerUnit);
            if (!FogOfWarView.TrySampleSimPointVisible(simPos, out bool visible, MansionFoWOwnTeam) || visible)
                return false;
            sfxScale = MansionFoggedSfxScale;
            lpCutoff = MansionFoggedLowPassCutoff;
            return true;
        }

        /// <summary>
        /// Environmental audio muffle factor in [0..1] (e.g. inside an isolated roaring snowstorm or sensory hallucination):
        /// heavily ducks and low-pass filters all gameplay, unit, VFX, music, and UI audio so the foreground cue dominates.
        /// </summary>
        public static float EnvironmentMuffle => Mathf.Max(snowMuffle, mentalMuffle);
        public static float EnvironmentSfxScale => Mathf.Lerp(1f, 0.075f, EnvironmentMuffle);
        public static float EnvironmentMusicScale => Mathf.Lerp(1f, 0.04f, EnvironmentMuffle);

        public static void StepEnvironmentMuffle(bool muffled, float dt)
        {
            float target = muffled ? 1f : 0f;
            if (dt <= 0f)
            {
                snowMuffle = target;
                return;
            }
            float rate = muffled ? 5.0f : 8.5f;
            snowMuffle = Mathf.MoveTowards(snowMuffle, target, dt * rate);
        }

        public static void SetMentalMuffle(float target01, float dt = -1f)
        {
            float target = Mathf.Clamp01(target01);
            if (dt <= 0f)
            {
                mentalMuffle = target;
                return;
            }
            float rate = target > mentalMuffle ? 2.4f : 4.2f;
            mentalMuffle = Mathf.MoveTowards(mentalMuffle, target, dt * rate);
        }

        public static void ResetEnvironmentMuffle()
        {
            snowMuffle = 0f;
            mentalMuffle = 0f;
            MansionFoWAcousticActive = false;
            MansionFoWOwnTeam = -1;
        }

        public static float EffectiveEnvironmentLowPassCutoff() =>
            EnvironmentMuffle <= 0.001f
                ? 22000f
                : 380f * Mathf.Pow(22000f / 380f, 1f - Mathf.Clamp01(EnvironmentMuffle));

        public static float EffectiveAudioPitch(float unitTimeScale)
        {
            float s = unitTimeScale * Mathf.Max(0.05f, Time.timeScale);
            return s < 1f
                ? 0.82f + 0.18f * Mathf.Clamp01(s)
                : Mathf.Clamp(1f + (s - 1f) * 0.15f, 1f, 1.15f);
        }

        public static float EffectiveLowPassCutoff(float unitTimeScale, out bool active, bool allowEnvironmentMuffle = true)
        {
            float s = unitTimeScale * Mathf.Max(0.05f, Time.timeScale);
            float cutoff = 22000f;
            active = false;
            if (s < 0.99f)
            {
                active = true;
                cutoff = 1500f * Mathf.Pow(22000f / 1500f, Mathf.Clamp01(s));
            }
            if (allowEnvironmentMuffle && EnvironmentMuffle > 0.001f)
            {
                active = true;
                cutoff = Mathf.Min(cutoff, EffectiveEnvironmentLowPassCutoff());
            }
            return cutoff;
        }

        public static void ApplyBulletTimeAudio(AudioSource primary, AudioSource secondary, AudioLowPassFilter lowPass, float unitTimeScale, bool allowEnvironmentMuffle = true)
        {
            float pitch = EffectiveAudioPitch(unitTimeScale);
            if (primary != null && Mathf.Abs(primary.pitch - pitch) > 1e-3f) primary.pitch = pitch;
            if (secondary != null && Mathf.Abs(secondary.pitch - pitch) > 1e-3f) secondary.pitch = pitch;
            if (lowPass != null)
            {
                float cutoff = EffectiveLowPassCutoff(unitTimeScale, out bool active, allowEnvironmentMuffle);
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
