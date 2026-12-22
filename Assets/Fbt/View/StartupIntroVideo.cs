using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace Fbt.View
{
    /// <summary>
    /// Plays the fullscreen startup intro video once per application launch over the main menu.
    /// Waits for the Unity splash screen and initial resolution setup to settle, suppresses heavy
    /// background precaching/3D rendering while playing for smooth 60 FPS pacing, and falls back
    /// across URL forms, WebM (built-in libvpx), and Direct audio output so playback succeeds on
    /// every Windows configuration (including Cyrillic paths and Windows N / WMF driver quirks).
    /// Click or press Escape / Space / Enter to skip.
    /// </summary>
    public sealed class StartupIntroVideo : MonoBehaviour
    {
        const string PrimaryRelativeVideoPath = "Videos/startup_intro.mp4";
        const string FallbackRelativeVideoPath = "Videos/startup_intro.webm";
        const int OverlaySortingOrder = 10000;
        const int SettleFramesAfterSplash = 2;
        const float MaxSplashWaitSeconds = 12.0f;
        const float PrepareTimeoutSeconds = 8.0f;
        const float FirstFrameStallTimeoutSeconds = 3.5f;
        const float MinSkipGraceSeconds = 0.35f;
        const float PrepareEscapeGraceSeconds = 1.5f;
        const float EndFadeDuration = 0.35f;
        const float SkipFadeDuration = 0.14f;
        const float MaxDeltaStep = 0.05f;

        readonly struct PlaybackAttempt
        {
            public readonly string Label;
            public readonly string Url;
            public readonly VideoAudioOutputMode AudioMode;

            public PlaybackAttempt(string label, string url, VideoAudioOutputMode audioMode)
            {
                Label = label;
                Url = url;
                AudioMode = audioMode;
            }
        }

        static bool s_played;
        static bool s_videoAvailabilityChecked;
        static bool s_hasVideo;

        public static bool IsPlaying { get; private set; }

        public static bool HasVideoAvailable
        {
            get
            {
                if (!s_videoAvailabilityChecked)
                {
                    s_videoAvailabilityChecked = true;
                    s_hasVideo = TryResolveVideoPaths(out _, out _);
                }
                return s_hasVideo;
            }
        }

        /// <summary>
        /// True while the opaque startup intro covers the screen (before fade-out begins), so heavy
        /// lobby 3D stage rendering, CPU precaching, and DX12 PSO warmups pause for stutter-free video.
        /// </summary>
        internal static bool SuppressBackgroundWork { get; private set; }

        readonly List<PlaybackAttempt> attempts = new List<PlaybackAttempt>(6);
        int activeAttemptIndex = -1;

        VideoPlayer videoPlayer;
        AudioSource audioSource;
        RenderTexture renderTexture;
        PanelSettings runtimePanelSettings;
        UIDocument uiDocument;
        VisualElement overlayRoot;
        Image videoImage;
        Label skipHint;

        Camera suppressedCamera;
        int savedCameraCullingMask;
        CameraClearFlags savedCameraClearFlags;
        Color savedCameraBgColor;
        bool cameraSuppressed;

        bool skipSplashWait;
        bool settleDone;
        int framesAfterSplash;
        float splashWaitStartRealtime;
        bool prepared;
        bool firstFrameShown;
        bool fadingOut;
        bool previousSuppressMusic;
        float totalElapsed;
        float attemptElapsed;
        float playElapsed;
        float fadeElapsed;
        float fadeDuration = EndFadeDuration;
        float baseAudioVolume = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_played = false;
            s_videoAvailabilityChecked = false;
            s_hasVideo = false;
            IsPlaying = false;
            SuppressBackgroundWork = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void TryStartOnLaunch()
        {
            if (s_played || Application.isBatchMode) return;
            s_played = true;

            if (!TryResolveVideoPaths(out string mp4Path, out string webmPath)) return;
            Launch(mp4Path, webmPath, skipSplashWait: false);
        }

        public static bool Replay()
        {
            if (IsPlaying || Application.isBatchMode) return false;
            if (!TryResolveVideoPaths(out string mp4Path, out string webmPath)) return false;
            return Launch(mp4Path, webmPath, skipSplashWait: true);
        }

        static bool TryResolveVideoPaths(out string mp4Path, out string webmPath)
        {
            string primary = Path.Combine(Application.streamingAssetsPath, PrimaryRelativeVideoPath);
            string fallback = Path.Combine(Application.streamingAssetsPath, FallbackRelativeVideoPath);
            mp4Path = File.Exists(primary) ? primary : null;
            webmPath = File.Exists(fallback) ? fallback : null;
            s_videoAvailabilityChecked = true;
            s_hasVideo = mp4Path != null || webmPath != null;
            return s_hasVideo;
        }

        static bool Launch(string mp4Path, string webmPath, bool skipSplashWait)
        {
            if (IsPlaying || Application.isBatchMode) return false;
            if (mp4Path == null && webmPath == null) return false;

            var go = new GameObject(nameof(StartupIntroVideo));
            DontDestroyOnLoad(go);
            var player = go.AddComponent<StartupIntroVideo>();
            return player.Begin(mp4Path, webmPath, skipSplashWait);
        }

        bool Begin(string mp4Path, string webmPath, bool skipSplashWait)
        {
            var basePanel = Resources.Load<PanelSettings>("Hud/Panel");
            if (basePanel == null)
            {
                Destroy(gameObject);
                return false;
            }

            BuildAttempts(mp4Path, webmPath);
            if (attempts.Count == 0)
            {
                Destroy(gameObject);
                return false;
            }

            // Keep decoding alive even if focus momentarily transfers from FbtLauncher on startup.
            Application.runInBackground = true;

            this.skipSplashWait = skipSplashWait;
            if (skipSplashWait)
                framesAfterSplash = SettleFramesAfterSplash - 1;

            IsPlaying = true;
            SuppressBackgroundWork = true;
            GameAudioManager.Instance?.PreviewStop();
            previousSuppressMusic = GameAudioManager.SuppressMatchMusic;
            GameAudioManager.SuppressMatchMusic = true;
            splashWaitStartRealtime = Time.realtimeSinceStartup;

            SuppressMainCamera();

            runtimePanelSettings = Instantiate(basePanel);
            runtimePanelSettings.name = "StartupIntroPanel";
            runtimePanelSettings.sortingOrder = OverlaySortingOrder;

            uiDocument = gameObject.AddComponent<UIDocument>();
            uiDocument.panelSettings = runtimePanelSettings;
            uiDocument.sortingOrder = OverlaySortingOrder;

            var root = uiDocument.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.right = 0;
            root.style.bottom = 0;
            root.style.backgroundColor = Color.black;
            root.pickingMode = PickingMode.Position;
            root.RegisterCallback<PointerDownEvent>(OnPointerSkip);
            overlayRoot = root;

            renderTexture = CreateClearedRenderTexture(1280, 720);

            videoImage = new Image
            {
                image = renderTexture,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore,
            };
            videoImage.style.position = Position.Absolute;
            videoImage.style.left = 0;
            videoImage.style.top = 0;
            videoImage.style.right = 0;
            videoImage.style.bottom = 0;
            videoImage.style.opacity = 0f;
            root.Add(videoImage);

            skipHint = new Label("ЛКМ / SPACE / ESC — пропустить")
            {
                pickingMode = PickingMode.Ignore,
            };
            skipHint.style.position = Position.Absolute;
            skipHint.style.right = 24;
            skipHint.style.bottom = 18;
            skipHint.style.fontSize = 14;
            skipHint.style.color = new Color(0.86f, 0.90f, 0.95f, 0.52f);
            skipHint.style.unityTextAlign = TextAnchor.MiddleRight;
            skipHint.style.display = DisplayStyle.None;
            root.Add(skipHint);

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            audioSource.ignoreListenerPause = true;
            baseAudioVolume = ComputeAudioVolume();
            audioSource.volume = baseAudioVolume;
            return true;
        }

        void BuildAttempts(string mp4Path, string webmPath)
        {
            attempts.Clear();
            // Prefer raw filesystem path first: Windows Media Foundation / Unity VideoPlayer
            // handles Cyrillic/Unicode paths reliably as local paths, whereas percent-encoded
            // file:// URIs can fail on non-ASCII Windows directories.
            if (!string.IsNullOrEmpty(mp4Path))
            {
                string raw = mp4Path.Replace('\\', '/');
                string uri = SafeFileUri(mp4Path);
                attempts.Add(new PlaybackAttempt("mp4-raw-audiosource", raw, VideoAudioOutputMode.AudioSource));
                if (!string.IsNullOrEmpty(uri) && !string.Equals(uri, raw, StringComparison.Ordinal))
                    attempts.Add(new PlaybackAttempt("mp4-uri-audiosource", uri, VideoAudioOutputMode.AudioSource));
            }

            // Built-in libvpx/libvorbis WebM fallback: zero Windows Media Foundation / GPU DXVA dependency.
            if (!string.IsNullOrEmpty(webmPath))
            {
                string raw = webmPath.Replace('\\', '/');
                attempts.Add(new PlaybackAttempt("webm-raw-audiosource", raw, VideoAudioOutputMode.AudioSource));
                attempts.Add(new PlaybackAttempt("webm-raw-direct", raw, VideoAudioOutputMode.Direct));
            }

            if (!string.IsNullOrEmpty(mp4Path))
            {
                string raw = mp4Path.Replace('\\', '/');
                attempts.Add(new PlaybackAttempt("mp4-raw-direct", raw, VideoAudioOutputMode.Direct));
            }
        }

        static string SafeFileUri(string fullPath)
        {
            try { return new Uri(fullPath).AbsoluteUri; }
            catch { return null; }
        }

        void StartNextAttempt(string previousFailureReason = null)
        {
            if (fadingOut) return;

            if (!string.IsNullOrEmpty(previousFailureReason) && activeAttemptIndex >= 0 && activeAttemptIndex < attempts.Count)
            {
                Debug.LogWarning($"[StartupIntroVideo] Attempt {activeAttemptIndex + 1}/{attempts.Count} "
                    + $"({attempts[activeAttemptIndex].Label}) failed: {previousFailureReason}");
            }

            activeAttemptIndex++;
            if (activeAttemptIndex >= attempts.Count)
            {
                Debug.LogWarning("[StartupIntroVideo] All playback attempts exhausted; skipping intro.");
                Destroy(gameObject);
                return;
            }

            TeardownVideoPlayer();
            ClearRenderTexture(renderTexture);

            prepared = false;
            firstFrameShown = false;
            attemptElapsed = 0f;
            playElapsed = 0f;
            if (videoImage != null) videoImage.style.opacity = 0f;
            if (skipHint != null) skipHint.style.display = DisplayStyle.None;

            var attempt = attempts[activeAttemptIndex];
            baseAudioVolume = ComputeAudioVolume();
            if (audioSource != null)
            {
                audioSource.Stop();
                audioSource.volume = baseAudioVolume;
            }

            videoPlayer = gameObject.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = false;
            videoPlayer.skipOnDrop = true;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.timeUpdateMode = VideoTimeUpdateMode.DSPTime;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = renderTexture;
            videoPlayer.aspectRatio = VideoAspectRatio.FitInside;
            videoPlayer.audioOutputMode = attempt.AudioMode;
            videoPlayer.controlledAudioTrackCount = 1;
            videoPlayer.EnableAudioTrack(0, true);
            if (attempt.AudioMode == VideoAudioOutputMode.AudioSource && audioSource != null)
            {
                videoPlayer.SetTargetAudioSource(0, audioSource);
            }
            else if (attempt.AudioMode == VideoAudioOutputMode.Direct)
            {
                videoPlayer.SetDirectAudioMute(0, false);
                videoPlayer.SetDirectAudioVolume(0, baseAudioVolume);
            }

            videoPlayer.source = VideoSource.Url;
            videoPlayer.url = attempt.Url;

            videoPlayer.prepareCompleted += OnPrepareCompleted;
            videoPlayer.loopPointReached += OnVideoFinished;
            videoPlayer.errorReceived += OnVideoError;
            videoPlayer.frameReady += OnFirstFrameReady;
            videoPlayer.Prepare();
        }

        static float ComputeAudioVolume()
        {
            var settings = GameSettings.Current;
            if (settings == null) return 1f;
            return Mathf.Clamp01(settings.MusicVolumePercent / 100f);
        }

        void OnPrepareCompleted(VideoPlayer vp)
        {
            if (fadingOut || vp == null || vp != videoPlayer) return;

            if (vp.width > 0 && vp.height > 0
                && (renderTexture == null || renderTexture.width != (int)vp.width || renderTexture.height != (int)vp.height))
            {
                ReleaseRenderTexture();
                renderTexture = CreateClearedRenderTexture((int)vp.width, (int)vp.height);
                vp.targetTexture = renderTexture;
                if (videoImage != null) videoImage.image = renderTexture;
            }

            baseAudioVolume = ComputeAudioVolume();
            ApplyAudioVolume(1f);

            prepared = true;
            playElapsed = 0f;
            vp.sendFrameReadyEvents = true;
            vp.Play();
        }

        void OnFirstFrameReady(VideoPlayer vp, long frameIdx)
        {
            if (fadingOut || vp == null || vp != videoPlayer || firstFrameShown) return;
            RevealVideoFrame(vp);
        }

        void RevealVideoFrame(VideoPlayer vp)
        {
            firstFrameShown = true;
            if (vp != null)
            {
                vp.sendFrameReadyEvents = false;
                vp.frameReady -= OnFirstFrameReady;
            }
            if (videoImage != null) videoImage.style.opacity = 1f;
            if (skipHint != null && !fadingOut) skipHint.style.display = DisplayStyle.Flex;
        }

        void OnVideoFinished(VideoPlayer vp)
        {
            if (vp != videoPlayer) return;
            StartFadeOut(EndFadeDuration);
        }

        void OnVideoError(VideoPlayer vp, string message)
        {
            if (vp != videoPlayer || fadingOut) return;
            StartNextAttempt(string.IsNullOrEmpty(message) ? "errorReceived" : message);
        }

        void OnPointerSkip(PointerDownEvent evt)
        {
            if (!CanSkipByPointer()) return;
            evt.StopPropagation();
            StartFadeOut(SkipFadeDuration);
        }

        bool CanSkipByPointer() => firstFrameShown && playElapsed >= MinSkipGraceSeconds;

        bool CanSkipByKey()
        {
            if (firstFrameShown && playElapsed >= MinSkipGraceSeconds) return true;
            return totalElapsed >= PrepareEscapeGraceSeconds;
        }

        void Update()
        {
            float dt = Mathf.Min(Mathf.Max(Time.unscaledDeltaTime, 0f), MaxDeltaStep);
            totalElapsed += dt;

            if (fadingOut)
            {
                fadeElapsed += dt;
                float t = fadeDuration > 1e-4f ? Mathf.Clamp01(fadeElapsed / fadeDuration) : 1f;
                float alpha = 1f - t;
                if (overlayRoot != null) overlayRoot.style.opacity = alpha;
                ApplyAudioVolume(alpha);
                if (t >= 1f) Destroy(gameObject);
                return;
            }

            if (!settleDone)
            {
                // Keep trying to suppress Camera.main once scene cameras finish initializing.
                if (!cameraSuppressed) SuppressMainCamera();

                bool splashDone = skipSplashWait
                    || SplashScreen.isFinished
                    || (Time.realtimeSinceStartup - splashWaitStartRealtime) >= MaxSplashWaitSeconds;
                if (!splashDone) return;

                framesAfterSplash++;
                if (framesAfterSplash < SettleFramesAfterSplash) return;

                settleDone = true;
                StartNextAttempt();
                return;
            }

            if (CanSkipByKey() && IsSkipKeyPressed())
            {
                StartFadeOut(SkipFadeDuration);
                return;
            }

            if (!prepared)
            {
                attemptElapsed += dt;
                if (attemptElapsed >= PrepareTimeoutSeconds)
                    StartNextAttempt($"prepare timeout ({PrepareTimeoutSeconds:F1}s)");
                return;
            }

            playElapsed += dt;
            if (!firstFrameShown)
            {
                if (videoPlayer != null && videoPlayer.frame >= 0)
                {
                    RevealVideoFrame(videoPlayer);
                }
                else if (playElapsed >= FirstFrameStallTimeoutSeconds)
                {
                    // Catches DX12 + WMF black-screen stalls where Prepare() succeeded but frame 0 never decodes.
                    StartNextAttempt($"first-frame decode stall ({FirstFrameStallTimeoutSeconds:F1}s)");
                }
            }
        }

        void ApplyAudioVolume(float scale)
        {
            float vol = baseAudioVolume * Mathf.Clamp01(scale);
            if (audioSource != null) audioSource.volume = vol;
            if (videoPlayer != null && videoPlayer.audioOutputMode == VideoAudioOutputMode.Direct)
                videoPlayer.SetDirectAudioVolume(0, vol);
        }

        static bool IsSkipKeyPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            return kb.escapeKey.wasPressedThisFrame
                || kb.spaceKey.wasPressedThisFrame
                || kb.enterKey.wasPressedThisFrame
                || kb.numpadEnterKey.wasPressedThisFrame;
        }

        void StartFadeOut(float duration)
        {
            if (fadingOut) return;
            fadingOut = true;
            fadeElapsed = 0f;
            fadeDuration = Mathf.Max(0.01f, duration);
            SuppressBackgroundWork = false;
            RestoreMainCamera();
            if (skipHint != null) skipHint.style.display = DisplayStyle.None;
        }

        void SuppressMainCamera()
        {
            if (cameraSuppressed) return;
            var cam = HudChrome.MainCamera;
            if (cam == null) return;
            suppressedCamera = cam;
            savedCameraCullingMask = cam.cullingMask;
            savedCameraClearFlags = cam.clearFlags;
            savedCameraBgColor = cam.backgroundColor;
            cam.cullingMask = 0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cameraSuppressed = true;
        }

        void RestoreMainCamera()
        {
            if (!cameraSuppressed) return;
            cameraSuppressed = false;
            if (suppressedCamera != null)
            {
                suppressedCamera.cullingMask = savedCameraCullingMask;
                suppressedCamera.clearFlags = savedCameraClearFlags;
                suppressedCamera.backgroundColor = savedCameraBgColor;
                suppressedCamera = null;
            }
        }

        void TeardownVideoPlayer()
        {
            if (videoPlayer == null) return;
            videoPlayer.prepareCompleted -= OnPrepareCompleted;
            videoPlayer.loopPointReached -= OnVideoFinished;
            videoPlayer.errorReceived -= OnVideoError;
            videoPlayer.frameReady -= OnFirstFrameReady;
            videoPlayer.sendFrameReadyEvents = false;
            if (videoPlayer.isPlaying) videoPlayer.Stop();
            videoPlayer.targetTexture = null;
            Destroy(videoPlayer);
            videoPlayer = null;
        }

        static RenderTexture CreateClearedRenderTexture(int width, int height)
        {
            var rt = new RenderTexture(Mathf.Max(2, width), Mathf.Max(2, height), 0, RenderTextureFormat.ARGB32)
            {
                name = "StartupIntroRT",
                filterMode = FilterMode.Bilinear,
            };
            rt.Create();
            ClearRenderTexture(rt);
            return rt;
        }

        static void ClearRenderTexture(RenderTexture rt)
        {
            if (rt == null) return;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = prev;
        }

        void ReleaseRenderTexture()
        {
            if (renderTexture == null) return;
            if (videoPlayer != null && videoPlayer.targetTexture == renderTexture)
                videoPlayer.targetTexture = null;
            if (videoImage != null && videoImage.image == renderTexture)
                videoImage.image = null;
            renderTexture.Release();
            ViewRuntimeUtils.DestroySafe(renderTexture);
            renderTexture = null;
        }

        void OnDestroy()
        {
            IsPlaying = false;
            SuppressBackgroundWork = false;
            GameAudioManager.SuppressMatchMusic = previousSuppressMusic;
            RestoreMainCamera();
            TeardownVideoPlayer();
            ReleaseRenderTexture();
            if (runtimePanelSettings != null)
            {
                ViewRuntimeUtils.DestroySafe(runtimePanelSettings);
                runtimePanelSettings = null;
            }
        }
    }
}
