using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        readonly HashSet<int> cinematicHiddenBarUnits = new HashSet<int>();
        readonly HashSet<int> cinematicHiddenOutlineUnits = new HashSet<int>();

        void BeginCinematicChromeFrame()
        {
            cinematicHiddenBarUnits.Clear();
            cinematicHiddenOutlineUnits.Clear();
        }

        void HideCinematicChromeFor(int unitId, bool hideBar = true, bool hideOutline = true)
        {
            if (unitId < 0) return;
            if (hideBar) cinematicHiddenBarUnits.Add(unitId);
            if (hideOutline) cinematicHiddenOutlineUnits.Add(unitId);
        }

        internal bool IsOverheadBarHidden(int unitId) =>
            unitId >= 0 && cinematicHiddenBarUnits.Contains(unitId);

        void FilterCinematicStatusOutlines()
        {
            if (cinematicHiddenOutlineUnits.Count == 0 || statusDrawList.Count == 0) return;
            for (int i = statusDrawList.Count - 1; i >= 0; i--)
            {
                var r = statusDrawList[i].Renderers;
                for (int u = 0; u < entries.Count; u++)
                {
                    if (entries[u].Renderers == r && cinematicHiddenOutlineUnits.Contains(u))
                    {
                        statusDrawList.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        internal static bool NeedsHeroSnapTurn(Unit unit) =>
            CreateLoadoutViewForUnit(unit)?.SnapsTurn(unit) == true;

        static Vector3 HitPos(Entry e, float fallbackHeight = 0.9f) =>
            e.HitLocation != null ? e.HitLocation.position : e.Transform.position + Vector3.up * fallbackHeight;

        static bool SyncLoopEffect(
            ref VfxPlayer.Effect fx, bool active, string path, int clockUnitId,
            Vector3 pos, Quaternion rot, bool destroyOnEnd = false,
            System.Action<VfxPlayer.Effect> onSpawn = null)
        {
            bool spawned = false;
            if (active)
            {
                if (fx == null || !fx.IsAlive)
                {
                    fx = VfxPlayer.Play(path, pos, rot);
                    if (fx != null)
                    {
                        fx.BindClock(clockUnitId);
                        onSpawn?.Invoke(fx);
                        spawned = true;
                    }
                }
                fx?.SetControlPoint(0, pos, rot);
            }
            else if (fx != null)
            {
                if (destroyOnEnd) fx.Destroy();
                else if (fx.IsAlive) fx.Stop();
                fx = null;
            }
            return spawned;
        }

        static AudioClip LoadClip(string name, bool defaultIkkiFolder = false)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!soundClips.TryGetValue(name, out var clip))
            {
                string path = defaultIkkiFolder && !name.Contains("/") ? "Audio/Ikki/" + name : "Audio/" + name;
                clip = Resources.Load<AudioClip>(path);
                soundClips[name] = clip;
                if (clip == null && defaultIkkiFolder) Debug.LogWarning($"Missing ability audio: {name}");
            }
            return clip;
        }

        static AudioSource ConfigureAudioSource(AudioSource source, bool spatial, float minDist = 12f, float maxDist = 95f)
        {
            source.playOnAwake = false;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0f;
            if (spatial)
            {
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = minDist;
                source.maxDistance = maxDist;
            }
            return source;
        }

        static AudioSource AddAudioSource(GameObject host, bool spatial, float minDist = 12f, float maxDist = 95f) =>
            ConfigureAudioSource(host.AddComponent<AudioSource>(), spatial, minDist, maxDist);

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

        internal void PlayPositionalSound(string clipPath, Vector3 position, float unitTimeScale = 1f, int unitId = -1, float volumeScale = 1f)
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
            source.volume = GameSettings.Current.SfxVolume * volumeScale;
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
