using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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

        AudioSource uiSource;
        AudioSource musicSource;
        AudioSource previewSource;
        AudioClip uiClickClip;
        bool ownsClickClip;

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

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            uiSource = Create2DSource();
            musicSource = Create2DSource();
            previewSource = Create2DSource();
            uiClickClip = Resources.Load<AudioClip>("Audio/Ui/buttonclick");
            if (uiClickClip == null)
            {
                uiClickClip = CreateClickFallback();
                ownsClickClip = true;
            }

            MusicLibrary.Current.Ensure();
        }

        AudioSource Create2DSource()
        {
            var src = gameObject.AddComponent<AudioSource>();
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
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
            musicSource.volume = ComputeTrackVolume(trackId);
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

        void RefreshVolumes()
        {
            if (musicSource != null && !string.IsNullOrEmpty(MusicTrack))
                musicSource.volume = ComputeTrackVolume(MusicTrack);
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
    }
}
