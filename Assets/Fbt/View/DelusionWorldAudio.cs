using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only 2D audio controller for the victim's dying illusion world (final ~1.5 s before shatter)
    /// and the glass-break reality snap on exit: rising abyssal groan, viscous liquid sinking/sloshing beats,
    /// structural stress, accelerating heartbeat, and crisp reality-shatter crack.
    /// </summary>
    internal sealed class DelusionWorldAudio
    {
        const string SfxAbyssDrone = "Events/AngraMainyu/angra_abyss_drone";
        const string SfxCollapseLaugh = "Hassan/Voice/vo_zabaniya_ready";
        const string SfxLiquidSlosh = "Hassan/Sfx/sfx_poison_slosh";
        const string SfxMiasmaOoze = "Hassan/Sfx/sfx_zabaniya_miasma";
        const string SfxWorldCreak = "Hassan/Sfx/sfx_zabaniya_seal_break";
        const string SfxCollapseVortex = "Hassan/Sfx/sfx_alamut_vortex";
        const string SfxCollapsePulse = "Hassan/Sfx/sfx_zabaniya_heartbeat";
        const string SfxRealityShatterA = "Bruno/Sfx/arrivederci_shatter";
        const string SfxRealityShatterB = "RyougiShiki/Sfx/sfx_mystic_shatter";

        GameObject host;
        AudioSource droneSource;
        int collapseStage;

        public void Sync(UnitViews owner, bool illusionActive, float decay01, bool paused)
        {
            if (owner == null || !illusionActive)
            {
                StopDrone();
                collapseStage = 0;
                return;
            }
            if (decay01 <= 0.001f)
            {
                StopDrone();
                return;
            }

            float sfxVol = GameSettings.Current.SfxVolume;
            EnsureDrone(owner);
            if (droneSource != null && droneSource.isActiveAndEnabled)
            {
                var clip = UnitViews.LoadClip(SfxAbyssDrone);
                if (clip != null)
                {
                    if (droneSource.clip != clip)
                        droneSource.clip = clip;
                    if (!droneSource.isPlaying && !paused)
                        droneSource.Play();
                    float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(decay01 / 0.80f));
                    droneSource.volume = Mathf.Clamp01(sfxVol * (0.28f + 0.62f * env));
                    droneSource.pitch = Mathf.Lerp(1.06f, 0.72f, decay01);
                }
            }

            if (paused) return;

            if (collapseStage < 1 && decay01 >= 0.03f)
            {
                collapseStage = 1;
                // Sinister echoing laugh ("Fufufu, found you...") right as the illusion begins dissolving!
                Play2D(owner, SfxCollapseLaugh, 0.98f, pitch: 0.94f);
                Play2D(owner, SfxMiasmaOoze, 0.72f, pitch: 0.84f);
                Play2D(owner, SfxLiquidSlosh, 0.74f, pitch: 0.76f);
            }
            if (collapseStage < 2 && decay01 >= 0.36f)
            {
                collapseStage = 2;
                Play2D(owner, SfxLiquidSlosh, 0.88f, pitch: 0.66f);
                Play2D(owner, SfxWorldCreak, 0.66f, pitch: 0.80f);
                Play2D(owner, SfxCollapsePulse, 0.78f, pitch: 0.88f);
            }
            if (collapseStage < 3 && decay01 >= 0.72f)
            {
                collapseStage = 3;
                Play2D(owner, SfxCollapseVortex, 0.84f, pitch: 0.82f);
                Play2D(owner, SfxCollapsePulse, 0.92f, pitch: 0.98f);
                Play2D(owner, SfxLiquidSlosh, 0.78f, pitch: 0.58f);
            }
        }

        public void PlayRealityShatter(UnitViews owner)
        {
            StopDrone();
            collapseStage = 0;
            if (owner == null) return;
            Play2D(owner, SfxRealityShatterA, 0.88f, pitch: 0.92f);
            Play2D(owner, SfxRealityShatterB, 0.78f, pitch: 0.86f);
        }

        public void OnPauseChanged(bool paused)
        {
            UnitViews.PauseSource(droneSource, paused);
        }

        public void Clear()
        {
            StopDrone();
            collapseStage = 0;
        }

        public void Dispose()
        {
            StopDrone();
            collapseStage = 0;
            ViewRuntimeUtils.DestroySafe(ref host);
            droneSource = null;
        }

        void EnsureDrone(UnitViews owner)
        {
            if (droneSource != null) return;
            host = new GameObject("DelusionWorldDrone2D") { hideFlags = HideFlags.HideAndDontSave };
            host.transform.SetParent(owner.transform, false);
            droneSource = UnitViews.AddAudioSource(host, spatial: false, priority: 28);
            if (droneSource != null)
                droneSource.loop = true;
        }

        void StopDrone()
        {
            if (droneSource != null && droneSource.isPlaying)
                droneSource.Stop();
        }

        static void Play2D(UnitViews owner, string clipPath, float volumeScale, float pitch)
        {
            owner.PlayPositionalSound(
                clipPath, Vector3.zero,
                unitTimeScale: 1f, unitId: -1,
                volumeScale: volumeScale,
                spatial: false,
                bypassEnvironmentMuffle: true,
                pitchScale: pitch);
        }
    }
}
