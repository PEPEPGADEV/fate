using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>MOBA settings modal: keybinds, camera/HUD options, audio, and video.</summary>
    public sealed class SettingsMenu
    {
        enum CaptureKind { None, Slot, Action }

        static readonly FullScreenMode[] DisplayModes =
        {
            FullScreenMode.ExclusiveFullScreen,
            FullScreenMode.FullScreenWindow,
            FullScreenMode.Windowed,
        };
        static readonly List<string> DisplayModeLabels = new List<string> { "Полноэкранный", "Без рамки", "Оконный" };
        static readonly List<string> TextureQualityLabels = new List<string> { "Высокое", "Среднее", "Низкое" };
        static readonly List<string> AntiAliasingLabels = new List<string> { "Выкл", "FXAA", "SMAA" };

        const string DefaultBindHint = "Нажмите на кнопку, затем выберите новую клавишу. Совпадающие клавиши меняются местами.";
        const string CapturingBindHint = "Нажмите новую клавишу для назначения   ·   Esc — отмена";

        readonly GameSettings settings;
        readonly Camera cam;
        readonly VisualElement overlay;
        readonly ScrollView body;
        readonly Button[] tabs;
        readonly VisualElement[] pages;

        readonly Button[] slotButtons = new Button[GameSettings.SlotCount];
        readonly Button attackMoveButton, matchMenuButton;
        readonly Label bindHint;
        readonly Toggle autoRepeatRmb, wheelZoom;

        readonly SliderInt cameraDistance, cameraSmooth;
        readonly Toggle cameraShake, healthBars, controlsHint, perfStats;

        readonly SliderInt masterVolume, sfxVolume, musicVolume;
        readonly Toggle audioInBackground;

        readonly DropdownField displayMode, resolution, fpsLimit, textureQuality, antiAliasing;
        readonly Toggle vsync, shadows, postProcessing;
        readonly List<(int width, int height)> resolutions = new List<(int, int)>();

        CaptureKind captureKind;
        int captureSlot;
        ActionBinding captureAction;
        int captureStartFrame = -1;

        public bool IsOpen { get; private set; }
        public bool IsCapturingKey => captureKind != CaptureKind.None;

        public SettingsMenu(VisualElement root, GameSettings settings, Camera cam)
        {
            this.settings = settings;
            this.cam = cam;

            overlay = root.Q("settings-overlay");
            body = root.Q<ScrollView>("settings-body");
            tabs = new[]
            {
                root.Q<Button>("tab-controls"),
                root.Q<Button>("tab-game"),
                root.Q<Button>("tab-audio"),
                root.Q<Button>("tab-video"),
            };
            pages = new[]
            {
                root.Q("page-controls"),
                root.Q("page-game"),
                root.Q("page-audio"),
                root.Q("page-video"),
            };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i].clicked += () => SelectTab(index);
            }

            for (int i = 0; i < GameSettings.SlotCount; i++)
            {
                int slot = i;
                var button = root.Q<Button>($"bind-slot-{i}");
                slotButtons[i] = button;
                button.clicked += () => BeginSlotCapture(slot, button);
            }
            attackMoveButton = root.Q<Button>("bind-attack-move");
            attackMoveButton.clicked += () => BeginActionCapture(ActionBinding.AttackMove, attackMoveButton);
            matchMenuButton = root.Q<Button>("bind-match-menu");
            matchMenuButton.clicked += () => BeginActionCapture(ActionBinding.MatchMenu, matchMenuButton);
            bindHint = root.Q<Label>("bind-hint");

            autoRepeatRmb = BindToggle(root, "opt-auto-repeat-rmb", v => settings.AutoRepeatRightMouse = v);
            wheelZoom = BindToggle(root, "opt-wheel-zoom", v => settings.WheelCameraZoom = v);

            cameraDistance = root.Q<SliderInt>("opt-camera-distance");
            cameraDistance.lowValue = GameSettings.MinCameraDistance;
            cameraDistance.highValue = GameSettings.MaxCameraDistance;
            cameraDistance.RegisterValueChangedCallback(e => settings.CameraDistancePercent = e.newValue);
            cameraSmooth = BindSlider(root, "opt-camera-smooth", v => settings.CameraSmoothPercent = v);
            cameraShake = BindToggle(root, "opt-camera-shake", v => settings.CameraShake = v);
            healthBars = BindToggle(root, "opt-health-bars", v => settings.ShowHealthBars = v);
            controlsHint = BindToggle(root, "opt-controls-hint", v => settings.ShowControlsHint = v);
            perfStats = BindToggle(root, "opt-perf-stats", v => settings.ShowPerformanceStats = v);

            masterVolume = BindSlider(root, "opt-master-volume", v => { settings.MasterVolumePercent = v; settings.ApplyAudio(); });
            sfxVolume = BindSlider(root, "opt-sfx-volume", v => { settings.SfxVolumePercent = v; settings.ApplyAudio(); });
            musicVolume = BindSlider(root, "opt-music-volume", v => { settings.MusicVolumePercent = v; settings.ApplyAudio(); });
            audioInBackground = BindToggle(root, "opt-audio-bg", v => { settings.AudioInBackground = v; settings.ApplyAudio(); });

            displayMode = root.Q<DropdownField>("opt-display-mode");
            displayMode.choices = DisplayModeLabels;
            displayMode.RegisterValueChangedCallback(_ =>
            {
                if (displayMode.index < 0 || displayMode.index >= DisplayModes.Length) return;
                settings.DisplayMode = DisplayModes[displayMode.index];
                settings.ApplyVideo(cam, applyResolution: true);
            });

            resolution = root.Q<DropdownField>("opt-resolution");
            resolution.RegisterValueChangedCallback(_ =>
            {
                if (resolution.index < 0 || resolution.index >= resolutions.Count) return;
                var (w, h) = resolutions[resolution.index];
                settings.ResolutionWidth = w;
                settings.ResolutionHeight = h;
                settings.ApplyVideo(cam, applyResolution: true);
            });

            vsync = BindToggle(root, "opt-vsync", v => { settings.VSync = v; settings.ApplyVideo(cam, applyResolution: false); });

            fpsLimit = root.Q<DropdownField>("opt-fps-limit");
            var fpsLabels = new List<string>(GameSettings.FpsLimitChoices.Length);
            foreach (int limit in GameSettings.FpsLimitChoices)
                fpsLabels.Add(limit <= 0 ? "Без ограничений" : limit.ToString());
            fpsLimit.choices = fpsLabels;
            fpsLimit.RegisterValueChangedCallback(_ =>
            {
                if (fpsLimit.index < 0 || fpsLimit.index >= GameSettings.FpsLimitChoices.Length) return;
                settings.FpsLimit = GameSettings.FpsLimitChoices[fpsLimit.index];
                settings.ApplyVideo(cam, applyResolution: false);
            });

            textureQuality = root.Q<DropdownField>("opt-texture-quality");
            textureQuality.choices = TextureQualityLabels;
            textureQuality.RegisterValueChangedCallback(_ =>
            {
                if (textureQuality.index < 0) return;
                settings.TextureQuality = textureQuality.index;
                settings.ApplyVideo(cam, applyResolution: false);
            });

            antiAliasing = root.Q<DropdownField>("opt-aa");
            antiAliasing.choices = AntiAliasingLabels;
            antiAliasing.RegisterValueChangedCallback(_ =>
            {
                if (antiAliasing.index < 0) return;
                settings.AntiAliasing = antiAliasing.index;
                settings.ApplyVideo(cam, applyResolution: false);
            });

            shadows = BindToggle(root, "opt-shadows", v => { settings.Shadows = v; settings.ApplyVideo(cam, applyResolution: false); });
            postProcessing = BindToggle(root, "opt-post-processing", v => { settings.PostProcessing = v; settings.ApplyVideo(cam, applyResolution: false); });

            root.Q<Button>("settings-reset").clicked += ResetDefaults;
            root.Q<Button>("settings-close").clicked += () => Show(false);
            root.Q<Button>("settings-close-x").clicked += () => Show(false);
            overlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == overlay && !IsCapturingKey)
                {
                    e.StopPropagation();
                    Show(false);
                }
            });

            SelectTab(0);
            overlay.style.display = DisplayStyle.None;
        }

        public void Show(bool show)
        {
            bool closing = IsOpen && !show;
            if (!show)
            {
                captureKind = CaptureKind.None;
                if (overlay.panel?.focusController.focusedElement is VisualElement focused && overlay.Contains(focused))
                    focused.Blur();
                IsOpen = false;
                overlay.style.display = DisplayStyle.None;
                if (closing) settings.Save();
                return;
            }

            IsOpen = true;
            RefreshResolutions();
            SyncFromSettings();
            overlay.style.display = DisplayStyle.Flex;
        }

        public void Update()
        {
            if (!IsOpen || !IsCapturingKey || Time.frameCount == captureStartFrame) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            var keys = keyboard.allKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                var control = keys[i];
                if (control == null || !control.wasPressedThisFrame) continue;
                var key = control.keyCode;
                if (key == Key.Escape || !GameSettings.IsBindableKey(key)) continue;

                if (captureKind == CaptureKind.Slot) settings.RebindSlot(captureSlot, key);
                else settings.RebindAction(captureAction, key);
                captureKind = CaptureKind.None;
                RefreshBinds();
                return;
            }
        }

        public bool HandleEscape()
        {
            if (!IsOpen) return false;
            if (IsCapturingKey)
            {
                captureKind = CaptureKind.None;
                RefreshBinds();
                return true;
            }
            Show(false);
            return true;
        }

        void SelectTab(int index)
        {
            if (IsCapturingKey)
            {
                captureKind = CaptureKind.None;
                RefreshBinds();
            }
            for (int i = 0; i < tabs.Length; i++)
            {
                bool active = i == index;
                tabs[i].EnableInClassList("active", active);
                pages[i].style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            }
            body.scrollOffset = Vector2.zero;
        }

        void BeginSlotCapture(int slot, Button button)
        {
            button.Blur();
            if (captureKind == CaptureKind.Slot && captureSlot == slot)
            {
                captureKind = CaptureKind.None;
                RefreshBinds();
                return;
            }
            captureKind = CaptureKind.Slot;
            captureSlot = slot;
            captureStartFrame = Time.frameCount;
            RefreshBinds();
        }

        void BeginActionCapture(ActionBinding action, Button button)
        {
            button.Blur();
            if (captureKind == CaptureKind.Action && captureAction == action)
            {
                captureKind = CaptureKind.None;
                RefreshBinds();
                return;
            }
            captureKind = CaptureKind.Action;
            captureAction = action;
            captureStartFrame = Time.frameCount;
            RefreshBinds();
        }

        void ResetDefaults()
        {
            captureKind = CaptureKind.None;
            settings.ResetToDefaults();
            settings.ApplyAudio();
            settings.ApplyVideo(cam, applyResolution: false);
            RefreshResolutions();
            SyncFromSettings();
        }

        void RefreshResolutions()
        {
            resolutions.Clear();
            var seen = new HashSet<(int, int)>();
            foreach (var r in Screen.resolutions)
                if (r.width > 0 && r.height > 0 && seen.Add((r.width, r.height)))
                    resolutions.Add((r.width, r.height));
            if (Screen.width > 0 && Screen.height > 0 && seen.Add((Screen.width, Screen.height)))
                resolutions.Add((Screen.width, Screen.height));
            if (settings.ResolutionWidth > 0 && settings.ResolutionHeight > 0 &&
                seen.Add((settings.ResolutionWidth, settings.ResolutionHeight)))
                resolutions.Add((settings.ResolutionWidth, settings.ResolutionHeight));

            resolutions.Sort((a, b) =>
            {
                int cmp = b.width.CompareTo(a.width);
                return cmp != 0 ? cmp : b.height.CompareTo(a.height);
            });

            var labels = new List<string>(resolutions.Count);
            foreach (var (w, h) in resolutions) labels.Add($"{w} × {h}");
            resolution.choices = labels;
        }

        void SyncFromSettings()
        {
            RefreshBinds();
            autoRepeatRmb.SetValueWithoutNotify(settings.AutoRepeatRightMouse);
            wheelZoom.SetValueWithoutNotify(settings.WheelCameraZoom);

            cameraDistance.SetValueWithoutNotify(Mathf.Clamp(settings.CameraDistancePercent, cameraDistance.lowValue, cameraDistance.highValue));
            cameraSmooth.SetValueWithoutNotify(Mathf.Clamp(settings.CameraSmoothPercent, cameraSmooth.lowValue, cameraSmooth.highValue));
            cameraShake.SetValueWithoutNotify(settings.CameraShake);
            healthBars.SetValueWithoutNotify(settings.ShowHealthBars);
            controlsHint.SetValueWithoutNotify(settings.ShowControlsHint);
            perfStats.SetValueWithoutNotify(settings.ShowPerformanceStats);

            masterVolume.SetValueWithoutNotify(Mathf.Clamp(settings.MasterVolumePercent, 0, 100));
            sfxVolume.SetValueWithoutNotify(Mathf.Clamp(settings.SfxVolumePercent, 0, 100));
            musicVolume.SetValueWithoutNotify(Mathf.Clamp(settings.MusicVolumePercent, 0, 100));
            audioInBackground.SetValueWithoutNotify(settings.AudioInBackground);

            int modeIndex = settings.DisplayMode switch
            {
                FullScreenMode.ExclusiveFullScreen => 0,
                FullScreenMode.Windowed => 2,
                _ => 1,
            };
            displayMode.SetValueWithoutNotify(DisplayModeLabels[modeIndex]);

            int targetW = settings.ResolutionWidth > 0 ? settings.ResolutionWidth : Screen.width;
            int targetH = settings.ResolutionHeight > 0 ? settings.ResolutionHeight : Screen.height;
            int resIndex = resolutions.FindIndex(r => r.width == targetW && r.height == targetH);
            if (resIndex < 0 && resolutions.Count > 0) resIndex = 0;
            if (resIndex >= 0) resolution.SetValueWithoutNotify(resolution.choices[resIndex]);

            vsync.SetValueWithoutNotify(settings.VSync);
            int fpsIndex = Array.IndexOf(GameSettings.FpsLimitChoices, settings.FpsLimit);
            fpsLimit.SetValueWithoutNotify(fpsLimit.choices[fpsIndex >= 0 ? fpsIndex : 0]);

            textureQuality.SetValueWithoutNotify(TextureQualityLabels[Mathf.Clamp(settings.TextureQuality, 0, TextureQualityLabels.Count - 1)]);
            antiAliasing.SetValueWithoutNotify(AntiAliasingLabels[Mathf.Clamp(settings.AntiAliasing, 0, AntiAliasingLabels.Count - 1)]);
            shadows.SetValueWithoutNotify(settings.Shadows);
            postProcessing.SetValueWithoutNotify(settings.PostProcessing);
        }

        void RefreshBinds()
        {
            for (int i = 0; i < GameSettings.SlotCount; i++)
            {
                bool capturing = captureKind == CaptureKind.Slot && captureSlot == i;
                slotButtons[i].text = capturing ? "…" : GameSettings.FormatKey(settings.GetSlotKey(i));
                slotButtons[i].EnableInClassList("capturing", capturing);
            }

            bool capAttack = captureKind == CaptureKind.Action && captureAction == ActionBinding.AttackMove;
            attackMoveButton.text = capAttack ? "…" : GameSettings.FormatKey(settings.AttackMoveKey);
            attackMoveButton.EnableInClassList("capturing", capAttack);

            bool capMenu = captureKind == CaptureKind.Action && captureAction == ActionBinding.MatchMenu;
            matchMenuButton.text = capMenu ? "…" : GameSettings.FormatKey(settings.MatchMenuKey);
            matchMenuButton.EnableInClassList("capturing", capMenu);

            bindHint.text = IsCapturingKey ? CapturingBindHint : DefaultBindHint;
            bindHint.EnableInClassList("capturing", IsCapturingKey);
        }

        static Toggle BindToggle(VisualElement root, string name, Action<bool> setter)
        {
            var toggle = root.Q<Toggle>(name);
            toggle.RegisterValueChangedCallback(e => setter(e.newValue));
            return toggle;
        }

        static SliderInt BindSlider(VisualElement root, string name, Action<int> setter)
        {
            var slider = root.Q<SliderInt>(name);
            slider.RegisterValueChangedCallback(e => setter(e.newValue));
            return slider;
        }
    }
}
