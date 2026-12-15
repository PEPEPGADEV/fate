using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace Fbt.View
{
    /// <summary>
    /// Plays the fullscreen startup intro video once per application launch over the main menu.
    /// Click or press Escape / Space / Enter to skip.
    /// </summary>
    public sealed class StartupIntroVideo : MonoBehaviour
    {
        const string RelativeVideoPath = "Videos/startup_intro.mp4";
        const int OverlaySortingOrder = 10000;
        const float MinSkipGraceSeconds = 0.25f;
        const float PrepareTimeoutSeconds = 4.0f;
        const float EndFadeDuration = 0.35f;
        const float SkipFadeDuration = 0.14f;

        static bool s_played;

        public static bool IsPlaying { get; private set; }

        VideoPlayer videoPlayer;
        AudioSource audioSource;
        RenderTexture renderTexture;
        PanelSettings runtimePanelSettings;
        UIDocument uiDocument;
        VisualElement overlayRoot;
        Image videoImage;
        Label skipHint;

        bool started;
        bool fadingOut;
        bool previousSuppressMusic;
        float elapsed;
        float fadeElapsed;
        float fadeDuration = EndFadeDuration;
        float baseAudioVolume = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_played = false;
            IsPlaying = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void TryStartOnLaunch()
        {
            if (s_played || Application.isBatchMode) return;
            s_played = true;

            string fullPath = Path.Combine(Application.streamingAssetsPath, RelativeVideoPath);
            if (!File.Exists(fullPath)) return;

            var go = new GameObject(nameof(StartupIntroVideo));
            DontDestroyOnLoad(go);
            var player = go.AddComponent<StartupIntroVideo>();
            player.Begin(fullPath);
        }

        void Begin(string fullPath)
        {
            var basePanel = Resources.Load<PanelSettings>("Hud/Panel");
            if (basePanel == null)
            {
                Destroy(gameObject);
                return;
            }

            IsPlaying = true;
            previousSuppressMusic = GameAudioManager.SuppressMatchMusic;
            GameAudioManager.SuppressMatchMusic = true;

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

            renderTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32)
            {
                name = "StartupIntroRT",
                filterMode = FilterMode.Bilinear,
            };
            renderTexture.Create();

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
            root.Add(skipHint);

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            audioSource.ignoreListenerPause = true;
            baseAudioVolume = ComputeAudioVolume();
            audioSource.volume = baseAudioVolume;

            videoPlayer = gameObject.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = false;
            videoPlayer.skipOnDrop = true;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = renderTexture;
            videoPlayer.aspectRatio = VideoAspectRatio.FitInside;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            videoPlayer.EnableAudioTrack(0, true);
            videoPlayer.SetTargetAudioSource(0, audioSource);
            videoPlayer.source = VideoSource.Url;
            videoPlayer.url = new Uri(fullPath).AbsoluteUri;

            videoPlayer.prepareCompleted += OnPrepareCompleted;
            videoPlayer.loopPointReached += OnVideoFinished;
            videoPlayer.errorReceived += OnVideoError;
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
            if (fadingOut || vp == null) return;
            started = true;
            if (videoImage != null) videoImage.style.opacity = 1f;
            vp.Play();
        }

        void OnVideoFinished(VideoPlayer vp)
        {
            StartFadeOut(EndFadeDuration);
        }

        void OnVideoError(VideoPlayer vp, string message)
        {
            Debug.LogWarning($"[StartupIntroVideo] Playback error: {message}");
            Destroy(gameObject);
        }

        void OnPointerSkip(PointerDownEvent evt)
        {
            if (elapsed < MinSkipGraceSeconds) return;
            evt.StopPropagation();
            StartFadeOut(SkipFadeDuration);
        }

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;

            if (!started && !fadingOut && elapsed >= PrepareTimeoutSeconds)
            {
                Destroy(gameObject);
                return;
            }

            if (!fadingOut && elapsed >= MinSkipGraceSeconds && IsSkipKeyPressed())
                StartFadeOut(SkipFadeDuration);

            if (fadingOut)
            {
                fadeElapsed += Time.unscaledDeltaTime;
                float t = fadeDuration > 1e-4f ? Mathf.Clamp01(fadeElapsed / fadeDuration) : 1f;
                float alpha = 1f - t;
                if (overlayRoot != null) overlayRoot.style.opacity = alpha;
                if (audioSource != null) audioSource.volume = baseAudioVolume * alpha;
                if (t >= 1f) Destroy(gameObject);
            }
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
            if (skipHint != null) skipHint.style.display = DisplayStyle.None;
        }

        void OnDestroy()
        {
            IsPlaying = false;
            GameAudioManager.SuppressMatchMusic = previousSuppressMusic;

            if (videoPlayer != null)
            {
                videoPlayer.prepareCompleted -= OnPrepareCompleted;
                videoPlayer.loopPointReached -= OnVideoFinished;
                videoPlayer.errorReceived -= OnVideoError;
                if (videoPlayer.isPlaying) videoPlayer.Stop();
                videoPlayer.targetTexture = null;
            }
            if (renderTexture != null)
            {
                renderTexture.Release();
                Destroy(renderTexture);
                renderTexture = null;
            }
            if (runtimePanelSettings != null)
            {
                Destroy(runtimePanelSettings);
                runtimePanelSettings = null;
            }
        }
    }
}
