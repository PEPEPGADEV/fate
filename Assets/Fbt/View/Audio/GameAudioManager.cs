using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Fbt.Net;
using UnityEngine;
using UnityEngine.Networking;

namespace Fbt.View
{
    /// <summary>
    /// Plays UI click feedback, match music playlists, and MusicPanel preview tracks.
    /// </summary>
    public sealed class GameAudioManager : MonoBehaviour
    {
        const float MusicGapSeconds = 2f;

        public static GameAudioManager Instance { get; private set; }
        public static bool SuppressMatchMusic { get; set; }

        readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        readonly HashSet<string> loadingIds = new HashSet<string>(StringComparer.Ordinal);

        GameObject matchAudioGo;
        AudioLowPassFilter matchLowPass;
        AudioSource uiSource;
        AudioSource musicSource;
        AudioSource previewSource;
        float lastAppliedMuffle = -1f;
        readonly MentalAudioDistortionController mentalDistortion = new MentalAudioDistortionController();
        AudioClip uiClickClip;

        internal GameObject MatchAudioHost => matchAudioGo != null ? matchAudioGo : gameObject;

        // Adds a 2D AudioSource to MatchAudio while temporarily inactive (when idle) so Unity 6
        // does not log "Only custom filters can be played" from default playOnAwake + AudioLowPassFilter.
        internal AudioSource CreateMatch2DSource()
        {
            var host = MatchAudioHost;
            bool deactivate = host.activeSelf
                && (uiSource == null || !uiSource.isPlaying)
                && (musicSource == null || !musicSource.isPlaying);
            if (deactivate) host.SetActive(false);
            var src = Create2DSource(host);
            if (deactivate) host.SetActive(true);
            return src;
        }
        bool ownsClickClip;
        readonly AudioClip[] pingClips = new AudioClip[5];
        AudioClip goldTransferClip;
        AudioClip itemTransferClip;
        AudioClip chatMsgClip;
        AudioClip chatPingClip;

        bool matchActive;
        bool wasSuppressed;
        float waitNextTimer = -1f;

        public string MusicTrack { get; private set; } = "";
        public string PreviewTrack { get; private set; } = "";
        public bool PreviewLoading { get; private set; }
        public bool PreviewActive => previewSource != null && previewSource.clip != null && previewSource.isPlaying;
        public bool MusicPlaying => musicSource != null && musicSource.clip != null && musicSource.isPlaying;
        public float PreviewPosition => previewSource != null && previewSource.clip != null ? previewSource.time : 0f;
        public float PreviewLength => previewSource != null && previewSource.clip != null
            ? previewSource.clip.length
            : (MusicLibrary.Current.Track(PreviewTrack)?.Length ?? 0f);

        public static GameAudioManager Ensure(GameObject host)
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<GameAudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var target = host != null ? host : new GameObject("GameAudioManager");
            var created = target.AddComponent<GameAudioManager>();
            Instance = created;
            return created;
        }

        public static void PlayUiClick()
        {
            if (Instance != null) Instance.PlayUiClickInternal();
        }

        public static void PlayGlobalSfx(AudioClip clip, float volumeScale = 1f)
        {
            if (Instance == null || clip == null || Instance.uiSource == null) return;
            Instance.uiSource.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        public static void PlayMapPing(MapPingKind kind)
        {
            if (Instance != null) Instance.PlayMapPingInternal(kind);
        }

        public static void PlayGoldTransfer()
        {
            if (Instance != null) Instance.PlayGoldTransferInternal();
        }

        public static void PlayItemTransfer()
        {
            if (Instance != null) Instance.PlayItemTransferInternal();
        }

        public static void PlayChatMessage(bool isStatusPing)
        {
            if (Instance != null) Instance.PlayChatMessageInternal(isStatusPing);
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            matchAudioGo = new GameObject("MatchAudio");
            matchAudioGo.SetActive(false);
            matchAudioGo.transform.SetParent(transform, false);
            uiSource = Create2DSource(matchAudioGo);
            uiSource.bypassListenerEffects = true;
            musicSource = Create2DSource(matchAudioGo);
            musicSource.bypassListenerEffects = false;
            matchLowPass = matchAudioGo.AddComponent<AudioLowPassFilter>();
            matchLowPass.cutoffFrequency = 22000f;
            matchLowPass.lowpassResonanceQ = 1.15f;
            matchLowPass.enabled = false;
            matchAudioGo.SetActive(true);
            previewSource = Create2DSource(gameObject);
            previewSource.bypassListenerEffects = true;
            uiClickClip = Resources.Load<AudioClip>("Audio/Ui/buttonclick");
            if (uiClickClip == null)
            {
                uiClickClip = CreateClickFallback();
                ownsClickClip = true;
            }
            else if (uiClickClip.loadType != AudioClipLoadType.Streaming && uiClickClip.loadState == AudioDataLoadState.Unloaded)
            {
                uiClickClip.LoadAudioData();
            }
            for (int i = 0; i < pingClips.Length; i++)
                pingClips[i] = CreatePingClip((MapPingKind)i);

            MusicLibrary.Current.Ensure();
        }

        static AudioSource Create2DSource(GameObject host)
        {
            var src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            return src;
        }

        void OnEnable()
        {
            GameSettings.Current.Changed += OnSettingsChanged;
            MusicLibrary.Current.Changed += OnLibraryChanged;
            RefreshVolumes();
        }

        void OnDisable()
        {
            GameSettings.Current.Changed -= OnSettingsChanged;
            MusicLibrary.Current.Changed -= OnLibraryChanged;
            mentalDistortion.DisableAll();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            mentalDistortion.Dispose();
            if (musicSource != null) { musicSource.Stop(); musicSource.clip = null; }
            if (previewSource != null) { previewSource.Stop(); previewSource.clip = null; }
            foreach (var clip in clipCache.Values)
            {
                if (clip != null) Destroy(clip);
            }
            clipCache.Clear();
            if (ownsClickClip && uiClickClip != null)
            {
                Destroy(uiClickClip);
                uiClickClip = null;
            }
            for (int i = 0; i < pingClips.Length; i++)
            {
                if (pingClips[i] != null) { Destroy(pingClips[i]); pingClips[i] = null; }
            }
            if (goldTransferClip != null) { Destroy(goldTransferClip); goldTransferClip = null; }
            if (itemTransferClip != null) { Destroy(itemTransferClip); itemTransferClip = null; }
            if (chatMsgClip != null) { Destroy(chatMsgClip); chatMsgClip = null; }
            if (chatPingClip != null) { Destroy(chatPingClip); chatPingClip = null; }
        }

        void PlayMapPingInternal(MapPingKind kind)
        {
            if (uiSource == null) return;
            int idx = (int)kind;
            if ((uint)idx >= (uint)pingClips.Length) idx = 0;
            var clip = pingClips[idx] ??= CreatePingClip((MapPingKind)idx);
            if (clip == null) return;
            uiSource.PlayOneShot(clip, GameSettings.Current.InterfaceVolume * 0.85f);
        }

        void PlayGoldTransferInternal()
        {
            if (uiSource == null) return;
            var clip = goldTransferClip ??= CreateGoldTransferClip();
            if (clip != null) uiSource.PlayOneShot(clip, GameSettings.Current.InterfaceVolume * 0.80f);
        }

        void PlayItemTransferInternal()
        {
            if (uiSource == null) return;
            var clip = itemTransferClip ??= CreateItemTransferClip();
            if (clip != null) uiSource.PlayOneShot(clip, GameSettings.Current.InterfaceVolume * 0.78f);
        }

        void PlayChatMessageInternal(bool isStatusPing)
        {
            if (uiSource == null) return;
            float vol = GameSettings.Current.InterfaceVolume;
            if (vol <= 0.001f) return;
            var clip = isStatusPing
                ? (chatPingClip ??= CreateChatClip(isStatusPing: true))
                : (chatMsgClip ??= CreateChatClip(isStatusPing: false));
            if (clip != null) uiSource.PlayOneShot(clip, vol * (isStatusPing ? 0.56f : 0.45f));
        }

        void PlayUiClickInternal()
        {
            var settings = GameSettings.Current;
            if (!settings.UiClicksEnabled || uiSource == null || uiClickClip == null) return;
            uiSource.PlayOneShot(uiClickClip, settings.InterfaceVolume * 0.65f);
        }

        public void SetMatchActive(bool active)
        {
            if (matchActive == active) return;
            matchActive = active;
            if (!matchActive)
            {
                HaltMatchMusic();
                MusicTrack = "";
                return;
            }
            if (GameSettings.Current.MusicEnabled)
                MusicNext();
        }

        public void MusicNext(bool manual = false)
        {
            var lib = MusicLibrary.Current;
            var settings = GameSettings.Current;
            if (!settings.MusicEnabled)
            {
                HaltMatchMusic();
                return;
            }
            string track = MusicTrack;
            if (manual || !settings.MusicRepeat || !lib.Has(track) || !lib.Playable(track))
                track = lib.NextTrack(MusicTrack, settings.MusicShuffle);

            if (string.IsNullOrEmpty(track))
            {
                HaltMatchMusic();
                MusicTrack = "";
                return;
            }
            PlayMatchTrack(track);
        }

        public void PreviewPlay(string trackId)
        {
            PreviewStop();
            var lib = MusicLibrary.Current;
            var entry = lib.Track(trackId);
            if (entry == null || !lib.Playable(trackId)) return;

            PreviewTrack = trackId;
            if (musicSource != null && musicSource.isPlaying)
                musicSource.Pause();

            if (TryGetCachedClip(entry, out var clip))
            {
                StartPreviewClip(trackId, clip);
                return;
            }
            PreviewLoading = true;
            StartCoroutine(LoadClipRoutine(entry, loaded =>
            {
                if (PreviewTrack != trackId) return;
                PreviewLoading = false;
                if (loaded == null)
                {
                    PreviewStop();
                    return;
                }
                StartPreviewClip(trackId, loaded);
            }));
        }

        public void PreviewStop()
        {
            PreviewLoading = false;
            PreviewTrack = "";
            if (previewSource != null)
            {
                previewSource.Stop();
                previewSource.clip = null;
            }
            if (matchActive && !SuppressMatchMusic && GameSettings.Current.MusicEnabled
                && musicSource != null && musicSource.clip != null && !musicSource.isPlaying)
            {
                musicSource.UnPause();
            }
        }

        public void PreviewSeek(float seconds)
        {
            if (previewSource == null || previewSource.clip == null) return;
            previewSource.time = Mathf.Clamp(seconds, 0f, Mathf.Max(0f, previewSource.clip.length - 0.05f));
        }

        void PlayMatchTrack(string trackId)
        {
            HaltMatchMusic();
            var entry = MusicLibrary.Current.Track(trackId);
            if (entry == null)
            {
                waitNextTimer = 0f;
                return;
            }
            MusicTrack = trackId;
            if (TryGetCachedClip(entry, out var clip))
            {
                StartMatchClip(trackId, clip);
                return;
            }
            StartCoroutine(LoadClipRoutine(entry, loaded =>
            {
                if (!matchActive || MusicTrack != trackId || !GameSettings.Current.MusicEnabled) return;
                if (loaded == null)
                {
                    waitNextTimer = 0f;
                    return;
                }
                StartMatchClip(trackId, loaded);
            }));
        }

        void StartMatchClip(string trackId, AudioClip clip)
        {
            if (musicSource == null || !matchActive || !GameSettings.Current.MusicEnabled) return;
            musicSource.clip = clip;
            musicSource.time = 0f;
            musicSource.volume = ComputeTrackVolume(trackId) * ViewClock.EnvironmentMusicScale;
            musicSource.Play();
            if (PreviewActive || PreviewLoading || SuppressMatchMusic)
                musicSource.Pause();
            waitNextTimer = -1f;
        }

        void StartPreviewClip(string trackId, AudioClip clip)
        {
            if (previewSource == null) return;
            previewSource.clip = clip;
            previewSource.time = 0f;
            previewSource.volume = ComputeTrackVolume(trackId);
            previewSource.Play();
        }

        void HaltMatchMusic()
        {
            waitNextTimer = -1f;
            if (musicSource != null)
            {
                musicSource.Stop();
                musicSource.clip = null;
            }
        }

        void Update()
        {
            SyncEnvironmentMuffle();
            SyncMentalDistortion(Time.unscaledDeltaTime);
            if (SuppressMatchMusic != wasSuppressed)
            {
                wasSuppressed = SuppressMatchMusic;
                if (SuppressMatchMusic)
                {
                    if (musicSource != null && musicSource.isPlaying) musicSource.Pause();
                }
                else if (matchActive && !PreviewActive && !PreviewLoading && GameSettings.Current.MusicEnabled
                    && musicSource != null && musicSource.clip != null && !musicSource.isPlaying)
                {
                    musicSource.UnPause();
                }
            }

            if (previewSource != null && previewSource.clip != null && !previewSource.isPlaying && !PreviewLoading
                && !string.IsNullOrEmpty(PreviewTrack))
            {
                // Preview finished naturally.
                if (previewSource.time <= 0.01f || previewSource.time >= previewSource.clip.length - 0.1f)
                    PreviewStop();
            }

            if (!matchActive || !GameSettings.Current.MusicEnabled || PreviewActive || PreviewLoading || SuppressMatchMusic)
                return;

            if (musicSource != null && musicSource.clip != null && !musicSource.isPlaying
                && waitNextTimer < 0f && !loadingIds.Contains(MusicTrack))
            {
                waitNextTimer = MusicGapSeconds;
            }

            if (waitNextTimer >= 0f)
            {
                waitNextTimer -= Time.unscaledDeltaTime;
                if (waitNextTimer < 0f)
                    MusicNext();
            }
        }

        void OnSettingsChanged()
        {
            RefreshVolumes();
            if (!GameSettings.Current.MusicEnabled)
            {
                HaltMatchMusic();
            }
            else if (matchActive && (musicSource == null || (musicSource.clip == null && waitNextTimer < 0f && !loadingIds.Contains(MusicTrack))))
            {
                MusicNext();
            }
        }

        void OnLibraryChanged(string what, string id)
        {
            if (what == "volume")
            {
                RefreshVolumes();
            }
            else if (what == "catalog")
            {
                if (!string.IsNullOrEmpty(id) && id == PreviewTrack && !MusicLibrary.Current.Playable(id))
                    PreviewStop();
                if (!string.IsNullOrEmpty(id) && !MusicLibrary.Current.Has(id) && clipCache.TryGetValue(id, out var oldClip))
                {
                    clipCache.Remove(id);
                    if (oldClip != null) Destroy(oldClip);
                }
            }
            else if (what == "playlist" && matchActive && GameSettings.Current.MusicEnabled && waitNextTimer < 0f)
            {
                var lib = MusicLibrary.Current;
                if (string.IsNullOrEmpty(MusicTrack) || !lib.Has(MusicTrack) || !lib.Playable(MusicTrack))
                    MusicNext();
            }
        }

        void SyncEnvironmentMuffle()
        {
            float muffle = ViewClock.EnvironmentMuffle;
            if (Mathf.Abs(muffle - lastAppliedMuffle) <= 0.0005f) return;
            lastAppliedMuffle = muffle;
            if (uiSource != null) uiSource.volume = ViewClock.EnvironmentSfxScale;
            if (musicSource != null && !string.IsNullOrEmpty(MusicTrack))
                musicSource.volume = ComputeTrackVolume(MusicTrack) * ViewClock.EnvironmentMusicScale;
            if (matchLowPass != null)
            {
                bool active = muffle > 0.001f;
                if (matchLowPass.enabled != active) matchLowPass.enabled = active;
                if (active) matchLowPass.cutoffFrequency = ViewClock.EffectiveEnvironmentLowPassCutoff();
            }
        }

        void SyncMentalDistortion(float dt)
        {
            ViewClock.StepMentalDistortionClock(dt);
            float dist = ViewClock.MentalDistortion01;
            mentalDistortion.Sync(dist);
            if (musicSource != null)
            {
                float targetPitch = ViewClock.EffectiveMusicPitch();
                if (Mathf.Abs(musicSource.pitch - targetPitch) > 0.001f)
                    musicSource.pitch = targetPitch;
            }
        }

        void RefreshVolumes()
        {
            if (musicSource != null && !string.IsNullOrEmpty(MusicTrack))
                musicSource.volume = ComputeTrackVolume(MusicTrack) * ViewClock.EnvironmentMusicScale;
            if (previewSource != null && !string.IsNullOrEmpty(PreviewTrack))
                previewSource.volume = ComputeTrackVolume(PreviewTrack);
        }

        static float ComputeTrackVolume(string trackId) =>
            GameSettings.Current.MusicVolume * MusicLibrary.Current.GetLinearGain(trackId);

        bool TryGetCachedClip(MusicTrackEntry entry, out AudioClip clip)
        {
            if (entry.BuiltinClip != null)
            {
                clip = entry.BuiltinClip;
                return true;
            }
            return clipCache.TryGetValue(entry.Id, out clip) && clip != null;
        }

        IEnumerator LoadClipRoutine(MusicTrackEntry entry, Action<AudioClip> callback)
        {
            if (string.IsNullOrEmpty(entry.Path) || !File.Exists(entry.Path))
            {
                MusicLibrary.Current.MarkBroken(entry.Id);
                callback?.Invoke(null);
                yield break;
            }

            AudioType type = Path.GetExtension(entry.Path).ToLowerInvariant() switch
            {
                ".mp3" => AudioType.MPEG,
                ".ogg" => AudioType.OGGVORBIS,
                ".wav" => AudioType.WAV,
                _ => AudioType.UNKNOWN,
            };
            if (type == AudioType.UNKNOWN)
            {
                MusicLibrary.Current.MarkBroken(entry.Id);
                callback?.Invoke(null);
                yield break;
            }

            loadingIds.Add(entry.Id);
            string uri = new Uri(entry.Path).AbsoluteUri;
            using var req = UnityWebRequestMultimedia.GetAudioClip(uri, type);
            if (req.downloadHandler is DownloadHandlerAudioClip audioHandler)
                audioHandler.streamAudio = true;
            yield return req.SendWebRequest();
            loadingIds.Remove(entry.Id);

            if (req.result != UnityWebRequest.Result.Success)
            {
                MusicLibrary.Current.MarkBroken(entry.Id);
                callback?.Invoke(null);
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
            if (clip == null || clip.length <= 0.01f)
            {
                MusicLibrary.Current.MarkBroken(entry.Id);
                callback?.Invoke(null);
                yield break;
            }

            clip.name = entry.Title;
            clipCache[entry.Id] = clip;
            MusicLibrary.Current.SetLength(entry.Id, clip.length);
            callback?.Invoke(clip);
        }

        static AudioClip CreateClickFallback()
        {
            const int sampleRate = 22050;
            const int samples = 380;
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 220f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 1150f * t) * env * 0.35f;
            }
            var clip = AudioClip.Create("UiClickFallback", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float ToneSample(float t, float start, float freq, float decay, float attack = 0.004f)
        {
            float dt = t - start;
            if (dt < 0f) return 0f;
            float env = (dt < attack ? dt / attack : 1f) * Mathf.Exp(-dt * decay);
            return Mathf.Sin(2f * Mathf.PI * freq * dt) * env;
        }

        static AudioClip CreatePingClip(MapPingKind kind)
        {
            const int sr = 22050;
            float dur = kind == MapPingKind.Danger || kind == MapPingKind.Assist ? 0.34f : 0.28f;
            int n = Mathf.RoundToInt(sr * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float s = kind switch
                {
                    MapPingKind.Danger =>
                        (ToneSample(t, 0.00f, 987.8f, 24f) + 0.45f * ToneSample(t, 0.00f, 493.9f, 22f)
                        + ToneSample(t, 0.115f, 784.0f, 18f) + 0.45f * ToneSample(t, 0.115f, 392.0f, 16f)) * 0.28f,
                    MapPingKind.OnMyWay =>
                        (ToneSample(t, 0.00f, 880.0f, 24f) + 0.30f * ToneSample(t, 0.00f, 1760.0f, 30f)
                        + ToneSample(t, 0.075f, 1318.5f, 16f) + 0.28f * ToneSample(t, 0.075f, 2637.0f, 24f)) * 0.28f,
                    MapPingKind.Assist =>
                        (ToneSample(t, 0.00f, 1046.5f, 22f) + 0.35f * ToneSample(t, 0.00f, 1568.0f, 26f)
                        + ToneSample(t, 0.105f, 1046.5f, 17f) + 0.35f * ToneSample(t, 0.105f, 1568.0f, 20f)) * 0.27f,
                    MapPingKind.Missing =>
                        (ToneSample(t, 0.00f, 740.0f, 22f) + 0.30f * ToneSample(t, 0.00f, 1480.0f, 28f)
                        + ToneSample(t, 0.085f, 1174.7f, 18f) + 0.25f * ToneSample(t, 0.085f, 2349.3f, 24f)) * 0.27f,
                    _ =>
                        (ToneSample(t, 0.00f, 1318.5f, 15f) + 0.42f * ToneSample(t, 0.00f, 1975.5f, 20f)
                        + 0.20f * ToneSample(t, 0.00f, 2637.0f, 26f)) * 0.28f,
                };
                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create($"MapPing_{kind}", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateGoldTransferClip()
        {
            const int sr = 44100;
            int n = Mathf.RoundToInt(sr * 0.26f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float s = (ToneSample(t, 0.00f, 2093.0f, 28f, 0.002f) + 0.45f * ToneSample(t, 0.00f, 3136.0f, 34f, 0.002f)
                    + ToneSample(t, 0.055f, 2637.0f, 20f, 0.002f) + 0.45f * ToneSample(t, 0.055f, 3951.0f, 26f, 0.002f)) * 0.24f;
                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("GoldTransferCue", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateItemTransferClip()
        {
            const int sr = 44100;
            int n = Mathf.RoundToInt(sr * 0.18f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float s = (ToneSample(t, 0.00f, 440.0f, 38f, 0.003f)
                    + 0.70f * ToneSample(t, 0.035f, 1174.7f, 26f, 0.003f)
                    + 0.30f * ToneSample(t, 0.035f, 1760.0f, 32f, 0.003f)) * 0.28f;
                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("ItemTransferCue", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateChatClip(bool isStatusPing)
        {
            const int sr = 22050;
            float dur = isStatusPing ? 0.16f : 0.11f;
            int n = Mathf.RoundToInt(sr * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float s = isStatusPing
                    ? (ToneSample(t, 0.00f, 880.0f, 34f, 0.003f)
                        + 0.65f * ToneSample(t, 0.042f, 1318.5f, 26f, 0.003f)) * 0.24f
                    : (ToneSample(t, 0.00f, 659.3f, 46f, 0.003f)
                        + 0.35f * ToneSample(t, 0.00f, 987.8f, 52f, 0.003f)) * 0.22f;
                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(isStatusPing ? "ChatStatusPingCue" : "ChatMessageCue", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
