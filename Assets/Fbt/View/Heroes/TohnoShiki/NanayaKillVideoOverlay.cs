using System;
using System.IO;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace Fbt.View
{
    /// <summary>
    /// Fullscreen death video overlay played once exclusively for an enemy hero slain by Nanaya's G
    /// (<see cref="NanayaCombo"/> / <see cref="PureNanayaCombo"/>), stopping automatically when it
    /// finishes or earlier upon respawn or match end.
    /// </summary>
    internal sealed class NanayaKillVideoOverlay
    {
        const string RelativeVideoPath = "Videos/nanaya_kill.mp4";
        const int OverlaySortingOrder = 25;
        const float PrepareTimeoutSeconds = 5.0f;

        static readonly System.Collections.Generic.List<NanayaKillVideoHost> ActiveHosts =
            new System.Collections.Generic.List<NanayaKillVideoHost>(2);
        static PanelSettings cachedBasePanel;

        NanayaKillVideoHost host;
        int trackedVictimUnitId = -1;
        int activeDeathId;
        int lastHandledDeathId;

        public bool IsPlaying => host != null && host.IsActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            cachedBasePanel = null;
            DisposeAllHosts();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void RegisterEditorCleanup()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= DisposeAllHosts;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeAllHosts;
        }
#endif

        static void DisposeAllHosts()
        {
            for (int i = ActiveHosts.Count - 1; i >= 0; i--)
            {
                var h = ActiveHosts[i];
                if (h != null) ViewRuntimeUtils.DestroySafe(h.gameObject);
            }
            ActiveHosts.Clear();
        }

        internal static bool IsTriggerAbility(Ability ability) =>
            ability is NanayaCombo || ability is PureNanayaCombo;

        internal static bool WasKilledByNanayaG(Unit killerUnit, Unit victimUnit)
        {
            if (killerUnit == null || victimUnit == null) return false;
            if (victimUnit.Kind != UnitKind.Hero || victimUnit.IsAlive) return false;
            if (victimUnit.Id == killerUnit.Id || victimUnit.Team == killerUnit.Team) return false;

            var recap = victimUnit.DeathRecap;
            if (recap == null || !recap.HasData || recap.DeathId <= 0) return false;

            var entries = recap.Entries;
            var abilities = killerUnit.Abilities;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!entry.KillingBlow) continue;
                if (entry.AttackerHeroId != killerUnit.Id) return false;
                if (entry.SourceKind != DeathRecapSourceKind.HeroAbility) return false;
                if ((uint)entry.SourceIndex >= (uint)abilities.Count) return false;
                return IsTriggerAbility(abilities[entry.SourceIndex]);
            }
            return false;
        }

        public void Step(Simulation world, Unit killerUnit, Unit ownUnit, UnitViews.Entry killerEntry)
        {
            if (Application.isBatchMode) return;

            if (world == null || killerUnit == null || ownUnit == null || ownUnit.Kind != UnitKind.Hero
                || (world.Rounds.Enabled && world.Rounds.MatchEnded))
            {
                StopPlayback();
                if (world == null || ownUnit == null)
                {
                    trackedVictimUnitId = -1;
                    lastHandledDeathId = 0;
                }
                return;
            }

            if (ownUnit.Id != trackedVictimUnitId)
            {
                StopPlayback();
                trackedVictimUnitId = ownUnit.Id;
                lastHandledDeathId = 0;
            }

            var recap = ownUnit.DeathRecap;
            int deathId = recap != null ? recap.DeathId : 0;
            if (deathId <= 0 || deathId < lastHandledDeathId)
                lastHandledDeathId = 0;

            if (ownUnit.IsAlive)
            {
                StopPlayback();
                return;
            }

            if (activeDeathId != 0 && deathId != activeDeathId)
                StopPlayback();

            if (activeDeathId == 0 && deathId > 0 && deathId != lastHandledDeathId)
            {
                lastHandledDeathId = deathId;
                if (WasKilledByNanayaG(killerUnit, ownUnit) && StartPlayback())
                    activeDeathId = deathId;
            }

            if (host != null && host.IsActive)
            {
                bool blocked = GameHud.IsOverlayBlocked;
                bool simPaused = world.IsSimulationPaused;
                host.SyncState(blocked, simPaused);
                if (killerEntry?.ComboMusic != null && killerEntry.ComboMusic.isPlaying)
                    killerEntry.ComboMusic.Stop();
            }
            else if (activeDeathId != 0)
            {
                StopPlayback();
            }
        }

        public void Reset()
        {
            StopPlayback();
            trackedVictimUnitId = -1;
            lastHandledDeathId = 0;
        }

        bool StartPlayback()
        {
            StopPlayback();

            string fullPath = Path.Combine(Application.streamingAssetsPath, RelativeVideoPath);
            if (!File.Exists(fullPath)) return false;

            if (cachedBasePanel == null)
                cachedBasePanel = Resources.Load<PanelSettings>("Hud/Panel");
            if (cachedBasePanel == null) return false;

            var go = new GameObject(nameof(NanayaKillVideoHost));
            host = go.AddComponent<NanayaKillVideoHost>();
            if (!host.Begin(fullPath, cachedBasePanel))
            {
                ViewRuntimeUtils.DestroySafe(go);
                host = null;
                return false;
            }
            return true;
        }

        void StopPlayback()
        {
            activeDeathId = 0;
            if (host != null)
            {
                var old = host;
                host = null;
                ViewRuntimeUtils.DestroySafe(old.gameObject);
            }
        }

        sealed class NanayaKillVideoHost : MonoBehaviour
        {
            VideoPlayer videoPlayer;
            AudioSource audioSource;
            RenderTexture renderTexture;
            PanelSettings runtimePanelSettings;
            UIDocument uiDocument;
            VisualElement overlayRoot;
            Image videoImage;

            bool prepared;
            bool blocked;
            bool simPaused;
            float prepareElapsed;
            int lastKeepAliveFrame;

            public bool IsActive => this != null && gameObject != null && videoPlayer != null;

            public bool Begin(string fullPath, PanelSettings basePanel)
            {
                if (string.IsNullOrEmpty(fullPath) || basePanel == null) return false;

                ActiveHosts.Add(this);
                lastKeepAliveFrame = Time.frameCount;

                runtimePanelSettings = Instantiate(basePanel);
                runtimePanelSettings.name = "NanayaKillVideoPanel";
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
                root.pickingMode = PickingMode.Ignore;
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

                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f;
                audioSource.ignoreListenerPause = true;
                audioSource.volume = ComputeAudioVolume();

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
                return true;
            }

            public void SyncState(bool isBlocked, bool isSimPaused)
            {
                lastKeepAliveFrame = Time.frameCount;
                blocked = isBlocked;
                simPaused = isSimPaused;
                ApplyVisualAndAudioState();
            }

            void OnPrepareCompleted(VideoPlayer vp)
            {
                if (this == null || vp == null) return;

                if (vp.width > 0 && vp.height > 0
                    && (renderTexture == null || renderTexture.width != (int)vp.width || renderTexture.height != (int)vp.height))
                {
                    ReleaseRenderTexture();
                    renderTexture = CreateClearedRenderTexture((int)vp.width, (int)vp.height);
                    vp.targetTexture = renderTexture;
                    if (videoImage != null) videoImage.image = renderTexture;
                }

                prepared = true;
                if (videoImage != null) videoImage.style.opacity = 1f;
                ApplyVisualAndAudioState();
            }

            void OnVideoFinished(VideoPlayer vp)
            {
                ViewRuntimeUtils.DestroySafe(gameObject);
            }

            void OnVideoError(VideoPlayer vp, string message)
            {
                Debug.LogWarning($"[NanayaKillVideoOverlay] Playback error: {message}");
                ViewRuntimeUtils.DestroySafe(gameObject);
            }

            void LateUpdate()
            {
                if (Time.frameCount - lastKeepAliveFrame > 2)
                {
                    ViewRuntimeUtils.DestroySafe(gameObject);
                    return;
                }

                if (!prepared)
                {
                    prepareElapsed += Time.unscaledDeltaTime;
                    if (prepareElapsed >= PrepareTimeoutSeconds)
                    {
                        Debug.LogWarning("[NanayaKillVideoOverlay] Timed out preparing video.");
                        ViewRuntimeUtils.DestroySafe(gameObject);
                        return;
                    }
                }

                ApplyVisualAndAudioState();
            }

            void ApplyVisualAndAudioState()
            {
                if (overlayRoot != null)
                {
                    var desiredDisplay = blocked ? DisplayStyle.None : DisplayStyle.Flex;
                    if (overlayRoot.style.display != desiredDisplay)
                        overlayRoot.style.display = desiredDisplay;
                }

                bool shouldPause = blocked || simPaused;
                if (audioSource != null)
                    audioSource.volume = shouldPause ? 0f : ComputeAudioVolume();

                if (!prepared || videoPlayer == null) return;

                if (shouldPause)
                {
                    if (videoPlayer.isPlaying) videoPlayer.Pause();
                }
                else
                {
                    if (!videoPlayer.isPlaying) videoPlayer.Play();
                }
            }

            static float ComputeAudioVolume()
            {
                var settings = GameSettings.Current;
                if (settings == null) return 1f;
                return Mathf.Clamp01(Mathf.Max(settings.SfxVolume, settings.MusicVolume));
            }

            static RenderTexture CreateClearedRenderTexture(int width, int height)
            {
                var rt = new RenderTexture(Mathf.Max(2, width), Mathf.Max(2, height), 0, RenderTextureFormat.ARGB32)
                {
                    name = "NanayaKillVideoRT",
                    filterMode = FilterMode.Bilinear,
                };
                rt.Create();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.black);
                RenderTexture.active = prev;
                return rt;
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
                ActiveHosts.Remove(this);
                if (videoPlayer != null)
                {
                    videoPlayer.prepareCompleted -= OnPrepareCompleted;
                    videoPlayer.loopPointReached -= OnVideoFinished;
                    videoPlayer.errorReceived -= OnVideoError;
                    if (videoPlayer.isPlaying) videoPlayer.Stop();
                    videoPlayer.targetTexture = null;
                    videoPlayer = null;
                }
                ReleaseRenderTexture();
                if (runtimePanelSettings != null)
                {
                    ViewRuntimeUtils.DestroySafe(runtimePanelSettings);
                    runtimePanelSettings = null;
                }
            }
        }
    }
}
