using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal static bool NeedsHeroSnapTurn(Unit unit) =>
            CreateLoadoutViewForUnit(unit)?.SnapsTurn(unit) == true;

        const int MaxLightningVoices = 12;
        const float ComboLightningVisualDuration = 0.9f;
        readonly List<AudioSource> lightningPool = new List<AudioSource>();
        readonly List<AudioLowPassFilter> lightningLowPassPool = new List<AudioLowPassFilter>();
        readonly List<int> lightningOwners = new List<int>();
        int nextLightningVoice;

        /// <summary>
        /// Rollback-safe deduplicator for legacy monotonic <c>Last*Tick</c> markers on abilities:
        /// suppresses re-triggered visuals when client prediction shifts an already-shown event within <paramref name="shiftWindowTicks"/>.
        /// Prefer emitting <see cref="Fbt.Core.SimEvent"/> via <see cref="PredictedEventFilter"/> for new skills.
        /// </summary>
        internal static bool ConsumePredictedTick(long tick, bool usePredicted, ref long seen, int shiftWindowTicks = 6)
        {
            if (tick < seen) seen = tick;
            if (tick <= seen) return false;
            bool shifted = usePredicted && seen >= 0 && tick - seen < shiftWindowTicks;
            seen = tick;
            return !shifted;
        }

        AudioSource CreateLightningVoice()
        {
            var voiceGo = new GameObject("Positional ability sound");
            voiceGo.transform.SetParent(transform);
            var source = AddAudioSource(voiceGo, spatial: true);
            var lowPass = voiceGo.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f;
            lowPass.lowpassResonanceQ = 1.15f;
            lowPass.enabled = false;
            lightningPool.Add(source);
            lightningLowPassPool.Add(lowPass);
            lightningOwners.Add(-1);
            return source;
        }

        internal void PlayPositionalSound(string clipPath, Vector3 position, float unitTimeScale = 1f, int unitId = -1)
        {
            if (string.IsNullOrEmpty(clipPath)) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: true);
            if (clip == null) return;
            int idx = -1;
            for (int i = 0; i < lightningPool.Count; i++)
                if (lightningPool[i] != null && !lightningPool[i].isPlaying) { idx = i; break; }
            if (idx < 0)
            {
                if (lightningPool.Count < MaxLightningVoices) { CreateLightningVoice(); idx = lightningPool.Count - 1; }
                else idx = nextLightningVoice++ % lightningPool.Count;
            }
            var source = lightningPool[idx];
            lightningOwners[idx] = unitId;
            source.transform.position = position;
            source.volume = GameSettings.Current.SfxVolume;
            ViewClock.ApplyBulletTimeAudio(source, null, lightningLowPassPool[idx], unitTimeScale);
            source.clip = clip;
            source.Play();
            if (wasWorldPaused) source.Pause();
        }

        internal void SpawnAfterimage(
            GameObject prefab, Vector3 position, Quaternion rotation, string clipName, float clipTime,
            int entryIndex = -1, float unitTimeScale = 1f, float animRate = -1f, float freezeDuration = 0.10f,
            float startAlpha = 0.72f, float fadeDelay = 0f, float fadeDuration = 0.95f,
            Color? tint = null, bool hideHarpoon = false, Color? glow = null) =>
            SpawnIkkiAfterimage(prefab, position, rotation, clipName, clipTime, entryIndex, unitTimeScale,
                animRate, freezeDuration, startAlpha, fadeDelay, fadeDuration, tint, hideHarpoon, glow);
    }
}
