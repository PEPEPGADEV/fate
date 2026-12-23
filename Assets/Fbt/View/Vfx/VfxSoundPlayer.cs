using System;
using System.Collections.Generic;
using Fbt.Vfx;
using UnityEngine;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    /// <summary>
    /// Plays <see cref="RenderSound"/> (<c>C_OP_RenderSound</c>) particle sound slots on a pool of 3D
    /// <see cref="AudioSource"/> voices, following each particle's position, volume, pitch and bullet-time clock.
    /// </summary>
    sealed class VfxSoundPlayer
    {
        const int MaxVoices = 24;

        readonly struct SoundKey : IEquatable<SoundKey>
        {
            public readonly VfxPlayer.Effect Effect;
            public readonly ParticleSystem System;
            public readonly RenderSound Renderer;
            public readonly int ParticleId;

            public SoundKey(VfxPlayer.Effect effect, ParticleSystem system, RenderSound renderer, int particleId)
            {
                Effect = effect;
                System = system;
                Renderer = renderer;
                ParticleId = particleId;
            }

            public bool Equals(SoundKey other) =>
                ReferenceEquals(Effect, other.Effect)
                && ReferenceEquals(System, other.System)
                && ReferenceEquals(Renderer, other.Renderer)
                && ParticleId == other.ParticleId;

            public override bool Equals(object obj) => obj is SoundKey other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(Effect, System, Renderer, ParticleId);
        }

        sealed class Voice
        {
            public GameObject Host;
            public Transform Transform;
            public AudioSource Source;
            public AudioLowPassFilter LowPass;
            public SoundKey Key;
            public bool Bound;
            public bool Seen;
            public bool SuppressStop;
            public bool Paused;
            public float BaseVolume;
            public float LastParticleVolume = 1f;
            public float BasePitch;
            public float TimeScale;
            public Vector3 LastPos;
            public bool HasPos;
            public float LastVolume = float.NaN;
            public float LastPitch = float.NaN;
            public float LastCutoff = 22000f;
            public bool LastLowPassEnabled;
        }

        readonly struct SoundEntry
        {
            public readonly string[] ClipPaths;
            public readonly float Volume;

            public SoundEntry(float volume, params string[] clipPaths)
            {
                Volume = volume;
                ClipPaths = clipPaths;
            }
        }

        // Source 2 soundevent name -> Resources/Audio clip path(s) and base soundevent volume.
        static readonly Dictionary<string, SoundEntry> SoundEventMap = new Dictionary<string, SoundEntry>(StringComparer.OrdinalIgnoreCase)
        {
            ["Waitingforplayers_Boost_Hit"] = new SoundEntry(0.5f, "Vfx/waitingforplayers_boost_hit"),
            ["DanteClock.Tok"] = new SoundEntry(1f, "Items/D_Tok"),
            ["DanteClock.Tick"] = new SoundEntry(1f, "Items/D_Tick"),
            ["n_creep_HarpyStorm.ChainLighting"] = new SoundEntry(0.35f,
                "Zenitsu/harpystorm_transfer_01", "Zenitsu/harpystorm_transfer_02",
                "Zenitsu/harpystorm_transfer_03", "Zenitsu/harpystorm_transfer_04"),
        };

        static readonly Dictionary<string, AudioClip> ClipCache = new Dictionary<string, AudioClip>(StringComparer.Ordinal);

        readonly Transform parent;
        readonly List<Voice> voices = new List<Voice>(MaxVoices);
        readonly Dictionary<SoundKey, Voice> active = new Dictionary<SoundKey, Voice>(MaxVoices);
        readonly List<SoundInstance> scratch = new List<SoundInstance>(RenderSound.MaxSounds);
        readonly List<SoundKey> staleKeys = new List<SoundKey>(MaxVoices);

        public VfxSoundPlayer(Transform parent) => this.parent = parent;

        public void PrewarmVoices(int count)
        {
            int target = Mathf.Clamp(count, 0, MaxVoices);
            while (voices.Count < target) voices.Add(CreateVoice());
        }

        public void Prewarm(RenderSound renderer)
        {
            if (renderer == null || string.IsNullOrEmpty(renderer.SoundName)) return;
            if (SoundEventMap.TryGetValue(renderer.SoundName, out var entry))
            {
                for (int i = 0; i < entry.ClipPaths.Length; i++) LoadClip(entry.ClipPaths[i]);
            }
            else LoadClip(renderer.SoundName);
        }

        public void BeginFrame()
        {
            for (int i = 0; i < voices.Count; i++) voices[i].Seen = false;
        }

        public void Update(VfxPlayer.Effect effect, bool paused)
        {
            if (effect == null || effect.Muted || effect.System == null) return;
            UpdateTree(effect, effect.System, paused);
        }

        void UpdateTree(VfxPlayer.Effect effect, ParticleSystem s, bool paused)
        {
            var renderers = s.Definition.Renderers;
            for (int r = 0; r < renderers.Count; r++)
            {
                if (!(renderers[r] is RenderSound sound)) continue;
                sound.Fill(s, scratch);
                for (int i = 0; i < scratch.Count; i++)
                {
                    var inst = scratch[i];
                    ApplySlot(effect, s, sound, in inst, paused);
                }
            }
            var children = s.Children;
            for (int c = 0; c < children.Count; c++)
                if (!children[c].Disabled)
                    UpdateTree(effect, children[c], paused);
        }

        void ApplySlot(VfxPlayer.Effect effect, ParticleSystem s, RenderSound sound, in SoundInstance inst, bool paused)
        {
            var key = new SoundKey(effect, s, sound, inst.ParticleId);
            var worldPos = VfxPlayer.ToUnity(inst.Position);
            if (!active.TryGetValue(key, out var voice))
            {
                var clip = ResolveClip(inst.SoundName, out float eventVol);
                if (clip == null) return;
                voice = AcquireVoice();
                if (voice == null) return;
                voice.Key = key;
                voice.Bound = true;
                voice.SuppressStop = inst.SuppressStop;
                voice.BaseVolume = eventVol;
                voice.Source.clip = clip;
                SetVoicePosition(voice, worldPos);
                ApplyAudioParams(voice, inst.Volume, inst.Pitch, effect.TimeScale);
                voice.Source.Play();
                voice.Paused = false;
                if (paused) { voice.Source.Pause(); voice.Paused = true; }
                active.Add(key, voice);
            }
            else
            {
                voice.SuppressStop = inst.SuppressStop;
                SetVoicePosition(voice, worldPos);
                ApplyAudioParams(voice, inst.Volume, inst.Pitch, effect.TimeScale);
                if (paused && !voice.Paused) { voice.Source.Pause(); voice.Paused = true; }
                else if (!paused && voice.Paused) { voice.Source.UnPause(); voice.Paused = false; }
            }
            voice.Seen = true;
        }

        static void SetVoicePosition(Voice voice, Vector3 worldPos)
        {
            if (voice.HasPos && (voice.LastPos - worldPos).sqrMagnitude <= 1e-6f) return;
            voice.HasPos = true;
            voice.LastPos = worldPos;
            voice.Transform.position = worldPos;
        }

        static void ApplyAudioParams(Voice voice, float particleVolume, float particlePitch, float effectTimeScale)
        {
            voice.LastParticleVolume = particleVolume;
            voice.BasePitch = particlePitch;
            voice.TimeScale = effectTimeScale;
            bool mansionMuffled = ViewClock.EvaluateMansionSourceMuffle(voice.Transform.position, out float mansionSfx, out float mansionCutoff);
            float envSfxScale = ViewClock.EnvironmentSfxScale * (mansionMuffled ? mansionSfx : 1f);
            float vol = Mathf.Clamp01(particleVolume * voice.BaseVolume)
                * GameSettings.Current.SfxVolume * envSfxScale;
            if (float.IsNaN(voice.LastVolume) || Mathf.Abs(voice.LastVolume - vol) > 1e-3f)
            {
                voice.LastVolume = vol;
                voice.Source.volume = vol;
            }

            float pitch = ViewClock.EffectiveAudioPitch(effectTimeScale) * Mathf.Clamp(particlePitch, 0.25f, 3f);
            if (float.IsNaN(voice.LastPitch) || Mathf.Abs(voice.LastPitch - pitch) > 1e-3f)
            {
                voice.LastPitch = pitch;
                voice.Source.pitch = pitch;
            }

            if (voice.LowPass != null)
            {
                float cutoff = ViewClock.EffectiveLowPassCutoff(effectTimeScale, out bool lpActive);
                if (mansionMuffled)
                {
                    lpActive = true;
                    cutoff = Mathf.Min(cutoff, mansionCutoff);
                }
                if (voice.LastLowPassEnabled != lpActive)
                {
                    voice.LastLowPassEnabled = lpActive;
                    voice.LowPass.enabled = lpActive;
                }
                if (lpActive && Mathf.Abs(voice.LastCutoff - cutoff) > 1e-3f)
                {
                    voice.LastCutoff = cutoff;
                    voice.LowPass.cutoffFrequency = cutoff;
                }
            }
        }

        public void EndFrame(bool paused)
        {
            staleKeys.Clear();
            foreach (var kv in active)
                if (!kv.Value.Seen) staleKeys.Add(kv.Key);

            for (int i = 0; i < staleKeys.Count; i++)
            {
                var key = staleKeys[i];
                var voice = active[key];
                active.Remove(key);
                voice.Bound = false;
                if (!voice.SuppressStop && voice.Source != null)
                {
                    voice.Source.Stop();
                    voice.Paused = false;
                }
            }

            // Pause/unpause detached suppress-stop one-shots and keep environment muffle synced on them.
            for (int i = 0; i < voices.Count; i++)
            {
                var v = voices[i];
                if (v.Bound || v.Source == null) continue;
                if (v.Source.isPlaying)
                    ApplyAudioParams(v, v.LastParticleVolume, v.BasePitch > 0f ? v.BasePitch : 1f, v.TimeScale > 0f ? v.TimeScale : 1f);
                if (paused && !v.Paused && v.Source.isPlaying) { v.Source.Pause(); v.Paused = true; }
                else if (!paused && v.Paused) { v.Source.UnPause(); v.Paused = false; }
            }
        }

        Voice AcquireVoice()
        {
            for (int i = 0; i < voices.Count; i++)
            {
                var v = voices[i];
                if (!v.Bound && v.Source != null && !v.Source.isPlaying && !v.Paused) return v;
            }
            if (voices.Count < MaxVoices)
            {
                var voice = CreateVoice();
                voices.Add(voice);
                return voice;
            }
            for (int i = 0; i < voices.Count; i++)
            {
                var v = voices[i];
                if (!v.Bound && v.Source != null) { v.Source.Stop(); v.Paused = false; return v; }
            }
            return null;
        }

        Voice CreateVoice()
        {
            var host = new GameObject("VFX Sound");
            host.transform.SetParent(parent, false);
            var src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.priority = 160;
            src.spatialBlend = 1f;
            src.dopplerLevel = 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 8f;
            src.maxDistance = 42f;
            var lp = host.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 22000f;
            lp.enabled = false;
            return new Voice { Host = host, Transform = host.transform, Source = src, LowPass = lp };
        }

        internal static AudioClip ResolveClip(string soundName, out float eventVolume)
        {
            eventVolume = 1f;
            if (string.IsNullOrEmpty(soundName)) return null;
            if (SoundEventMap.TryGetValue(soundName, out var entry) && entry.ClipPaths.Length > 0)
            {
                eventVolume = entry.Volume;
                string path = entry.ClipPaths.Length == 1
                    ? entry.ClipPaths[0]
                    : entry.ClipPaths[UnityEngine.Random.Range(0, entry.ClipPaths.Length)];
                return LoadClip(path);
            }
            return LoadClip(soundName);
        }

        static AudioClip LoadClip(string clipPath)
        {
            if (string.IsNullOrEmpty(clipPath)) return null;
            if (!ClipCache.TryGetValue(clipPath, out var clip))
            {
                clip = Resources.Load<AudioClip>("Audio/" + clipPath);
                ClipCache[clipPath] = clip;
            }
            if (clip != null && clip.loadType != AudioClipLoadType.Streaming && clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            return clip;
        }

        public void StopAll()
        {
            active.Clear();
            staleKeys.Clear();
            for (int i = 0; i < voices.Count; i++)
            {
                var v = voices[i];
                v.Bound = false;
                v.Seen = false;
                v.Paused = false;
                v.SuppressStop = false;
                if (v.Source != null) v.Source.Stop();
            }
        }

        public void Dispose()
        {
            active.Clear();
            for (int i = 0; i < voices.Count; i++)
            {
                if (voices[i].Source != null) voices[i].Source.Stop();
                VfxPlayer.DestroySafe(voices[i].Host);
            }
            voices.Clear();
        }
    }
}
