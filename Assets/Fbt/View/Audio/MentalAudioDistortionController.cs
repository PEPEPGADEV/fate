using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic progressive horror DSP chain attached lazily to the active scene <see cref="AudioListener"/>
    /// whenever <see cref="ViewClock.MentalDistortion01"/> rises above zero.
    /// <para>
    /// Escalates organically from cold empty-hall acoustics (0.05..0.40) -> dissociative chorus &amp; ghostly slap-back
    /// echo (0.30..0.75) -> gritty psychological saturation (0.50..1.00). Immediately disables every filter at zero
    /// so Void Trials, Mansion Events, menus, and other heroes pay zero DSP cost and hear 100% pristine audio.
    /// </para>
    /// </summary>
    internal sealed class MentalAudioDistortionController
    {
        AudioListener boundListener;
        AudioLowPassFilter lowPass;
        AudioChorusFilter chorus;
        AudioEchoFilter echo;
        AudioReverbFilter reverb;
        AudioDistortionFilter distortion;
        float lastApplied = -1f;

        public bool IsBound => boundListener != null;

        public void Sync(float intensity01)
        {
            float d = Mathf.Clamp01(intensity01);
            if (d <= 0.001f)
            {
                if (lastApplied > 0f || AnyFilterEnabled())
                    DisableAll();
                lastApplied = 0f;
                return;
            }

            if (boundListener == null || !boundListener.isActiveAndEnabled)
                BindListener();
            if (boundListener == null)
                return;

            if (Mathf.Abs(d - lastApplied) <= 0.002f && lowPass != null && lowPass.enabled)
                return;
            lastApplied = d;

            // 1. Cold claustrophobic low-pass darkening (18.5 kHz -> 2.9 kHz) with subtle eerie resonance.
            if (lowPass != null)
            {
                bool lpOn = d > 0.02f;
                if (lowPass.enabled != lpOn) lowPass.enabled = lpOn;
                if (lpOn)
                {
                    lowPass.cutoffFrequency = 18500f * Mathf.Pow(2900f / 18500f, d);
                    lowPass.lowpassResonanceQ = Mathf.Lerp(1.0f, 1.85f, d);
                }
            }

            // 2. Uncanny dissociative pitch-doubling / phase shimmer (kicks in smoothly past 0.16).
            if (chorus != null)
            {
                bool chOn = d > 0.16f;
                if (chorus.enabled != chOn) chorus.enabled = chOn;
                if (chOn)
                {
                    float c = Mathf.Clamp01((d - 0.16f) / 0.84f);
                    chorus.dryMix = Mathf.Lerp(1.0f, 0.74f, c);
                    chorus.wetMix1 = 0.34f * c;
                    chorus.wetMix2 = 0.24f * c;
                    chorus.wetMix3 = 0.16f * c;
                    chorus.delay = Mathf.Lerp(30f, 48f, c);
                    chorus.rate = Mathf.Lerp(0.32f, 0.88f, c);
                    chorus.depth = Mathf.Lerp(0.02f, 0.14f, c);
                }
            }

            // 3. Haunting quarter-second corridor slap-back echo (kicks in past 0.28).
            if (echo != null)
            {
                bool ecOn = d > 0.28f;
                if (echo.enabled != ecOn) echo.enabled = ecOn;
                if (ecOn)
                {
                    float e = Mathf.Clamp01((d - 0.28f) / 0.72f);
                    echo.delay = 275f;
                    echo.decayRatio = Mathf.Lerp(0.08f, 0.30f, e);
                    echo.dryMix = 1.0f;
                    echo.wetMix = 0.24f * e;
                }
            }

            // 4. Cold empty stone-hall nightmare reverb (gentle from start, cavernous near peak).
            if (reverb != null)
            {
                bool rvOn = d > 0.02f;
                if (reverb.enabled != rvOn) reverb.enabled = rvOn;
                if (rvOn)
                {
                    reverb.reverbPreset = AudioReverbPreset.User;
                    reverb.dryLevel = 0f;
                    reverb.room = Mathf.Lerp(-3200f, -750f, d);
                    reverb.roomHF = Mathf.Lerp(-900f, -2200f, d);
                    reverb.decayTime = Mathf.Lerp(1.4f, 4.2f, d);
                    reverb.decayHFRatio = 0.45f;
                    reverb.reflectionsLevel = Mathf.Lerp(-2400f, -700f, d);
                    reverb.reflectionsDelay = 0.022f;
                    reverb.reverbLevel = Mathf.Lerp(-2600f, -450f, d);
                    reverb.reverbDelay = 0.042f;
                    reverb.diffusion = 82f;
                    reverb.density = 78f;
                }
            }

            // 5. High-madness psychological radio-grit saturation (smooth quadratic ramp above 0.50, capped safely at 0.30).
            if (distortion != null)
            {
                bool dsOn = d > 0.50f;
                if (distortion.enabled != dsOn) distortion.enabled = dsOn;
                if (dsOn)
                {
                    float g = Mathf.Clamp01((d - 0.50f) / 0.50f);
                    distortion.distortionLevel = 0.30f * g * g;
                }
            }
        }

        public void DisableAll()
        {
            if (lowPass != null && lowPass.enabled) lowPass.enabled = false;
            if (chorus != null && chorus.enabled) chorus.enabled = false;
            if (echo != null && echo.enabled) echo.enabled = false;
            if (reverb != null && reverb.enabled) reverb.enabled = false;
            if (distortion != null && distortion.enabled) distortion.enabled = false;
            lastApplied = 0f;
        }

        public void Dispose()
        {
            DisableAll();
            ViewRuntimeUtils.DestroySafe(ref lowPass);
            ViewRuntimeUtils.DestroySafe(ref chorus);
            ViewRuntimeUtils.DestroySafe(ref echo);
            ViewRuntimeUtils.DestroySafe(ref reverb);
            ViewRuntimeUtils.DestroySafe(ref distortion);
            boundListener = null;
            lastApplied = -1f;
        }

        bool AnyFilterEnabled() =>
            (lowPass != null && lowPass.enabled)
            || (chorus != null && chorus.enabled)
            || (echo != null && echo.enabled)
            || (reverb != null && reverb.enabled)
            || (distortion != null && distortion.enabled);

        void BindListener()
        {
            Dispose();
            var cam = HudChrome.MainCamera;
            AudioListener listener = cam != null ? cam.GetComponent<AudioListener>() : null;
            if (listener == null || !listener.isActiveAndEnabled)
                listener = Object.FindFirstObjectByType<AudioListener>();
            if (listener == null) return;

            boundListener = listener;
            var go = listener.gameObject;
            lowPass = AddRuntimeFilter<AudioLowPassFilter>(go);
            chorus = AddRuntimeFilter<AudioChorusFilter>(go);
            echo = AddRuntimeFilter<AudioEchoFilter>(go);
            reverb = AddRuntimeFilter<AudioReverbFilter>(go);
            distortion = AddRuntimeFilter<AudioDistortionFilter>(go);
            DisableAll();
        }

        static T AddRuntimeFilter<T>(GameObject go) where T : Behaviour
        {
            var f = go.AddComponent<T>();
            f.hideFlags = HideFlags.DontSave;
            f.enabled = false;
            return f;
        }
    }
}
