using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fbt.View
{
    public enum ActionBinding
    {
        AttackMove,
        MatchMenu,
    }

    /// <summary>
    /// Local player settings (hotkeys, camera, HUD, audio, video), persisted via PlayerPrefs.
    /// Single source of truth shared across input, camera, audio, HUD and the settings modal.
    /// </summary>
    public sealed class GameSettings
    {
        public const int SlotCount = 8;
        public const int MinCameraDistance = 15;
        public const int MaxCameraDistance = 200;

        public static readonly Key[] DefaultSlotKeys =
        {
            Key.Q, Key.W, Key.E, Key.R, Key.D, Key.F, Key.T, Key.G
        };

        public static readonly int[] FpsLimitChoices = { 0, 60, 120, 144, 240 };

        // Preserve existing preference keys so previously saved user settings carry over.
        const string KeyMasterVolume = "Fbt.MasterVolumePercent";
        const string KeyCameraDistance = "Fbt.CameraDistancePercent";

        const string KeySlotPrefix = "Fbt.Bind.Slot";
        const string KeyAttackMove = "Fbt.Bind.AttackMove";
        const string KeyMatchMenu = "Fbt.Bind.MatchMenu";
        const string KeyAutoRepeatRmb = "Fbt.Input.AutoRepeatRmb";
        const string KeyWheelZoom = "Fbt.Camera.WheelZoom";

        const string KeyCameraSmooth = "Fbt.Camera.SmoothPercent";
        const string KeyCameraShake = "Fbt.Camera.Shake";
        const string KeyHealthBars = "Fbt.Hud.HealthBars";
        const string KeyControlsHint = "Fbt.Hud.ControlsHint";
        const string KeyPerfStats = "Fbt.Hud.PerfStats";

        const string KeySfxVolume = "Fbt.Audio.SfxVolumePercent";
        const string KeyMusicVolume = "Fbt.Audio.MusicVolumePercent";
        const string KeyAudioBg = "Fbt.Audio.InBackground";

        const string KeyDisplayMode = "Fbt.Video.DisplayMode";
        const string KeyResWidth = "Fbt.Video.ResWidth";
        const string KeyResHeight = "Fbt.Video.ResHeight";
        const string KeyVSync = "Fbt.Video.VSync";
        const string KeyFpsLimit = "Fbt.Video.FpsLimit";
        const string KeyTextureQuality = "Fbt.Video.TextureQuality";
        const string KeyAntiAliasing = "Fbt.Video.AntiAliasing";
        const string KeyShadows = "Fbt.Video.Shadows";
        const string KeyPostProcessing = "Fbt.Video.PostProcessing";

        static GameSettings current;
        public static GameSettings Current => current ??= new GameSettings(PlayerPrefs.GetInt, PlayerPrefs.SetInt, PlayerPrefs.Save);

        readonly Func<string, int, int> getInt;
        readonly Action<string, int> setInt;
        readonly Action saveStore;
        readonly Key[] slotKeys = new Key[SlotCount];

        public event Action Changed;

        public Key[] SlotKeys => slotKeys;
        public Key AttackMoveKey { get; private set; }
        public Key MatchMenuKey { get; private set; }

        bool autoRepeatRightMouse;
        public bool AutoRepeatRightMouse
        {
            get => autoRepeatRightMouse;
            set => SetBool(ref autoRepeatRightMouse, value, KeyAutoRepeatRmb);
        }

        bool wheelCameraZoom;
        public bool WheelCameraZoom
        {
            get => wheelCameraZoom;
            set => SetBool(ref wheelCameraZoom, value, KeyWheelZoom);
        }

        int cameraDistancePercent;
        public int CameraDistancePercent
        {
            get => cameraDistancePercent;
            set => SetInt(ref cameraDistancePercent, Mathf.Clamp(value, MinCameraDistance, MaxCameraDistance), KeyCameraDistance);
        }

        int cameraSmoothPercent;
        public int CameraSmoothPercent
        {
            get => cameraSmoothPercent;
            set => SetInt(ref cameraSmoothPercent, Mathf.Clamp(value, 0, 100), KeyCameraSmooth);
        }

        // 40% maps to the original 0.08 s FollowCamera smoothTime.
        public float CameraSmoothTime => cameraSmoothPercent * 0.002f;

        bool cameraShake;
        public bool CameraShake
        {
            get => cameraShake;
            set => SetBool(ref cameraShake, value, KeyCameraShake);
        }

        bool showHealthBars;
        public bool ShowHealthBars
        {
            get => showHealthBars;
            set => SetBool(ref showHealthBars, value, KeyHealthBars);
        }

        bool showControlsHint;
        public bool ShowControlsHint
        {
            get => showControlsHint;
            set => SetBool(ref showControlsHint, value, KeyControlsHint);
        }

        bool showPerformanceStats;
        public bool ShowPerformanceStats
        {
            get => showPerformanceStats;
            set => SetBool(ref showPerformanceStats, value, KeyPerfStats);
        }

        int masterVolumePercent;
        public int MasterVolumePercent
        {
            get => masterVolumePercent;
            set
            {
                if (SetInt(ref masterVolumePercent, Mathf.Clamp(value, 0, 100), KeyMasterVolume))
                    ApplyAudio(lastFocused);
            }
        }

        int sfxVolumePercent;
        public int SfxVolumePercent
        {
            get => sfxVolumePercent;
            set => SetInt(ref sfxVolumePercent, Mathf.Clamp(value, 0, 100), KeySfxVolume);
        }

        int musicVolumePercent;
        public int MusicVolumePercent
        {
            get => musicVolumePercent;
            set => SetInt(ref musicVolumePercent, Mathf.Clamp(value, 0, 100), KeyMusicVolume);
        }

        bool audioInBackground;
        public bool AudioInBackground
        {
            get => audioInBackground;
            set
            {
                if (SetBool(ref audioInBackground, value, KeyAudioBg))
                    ApplyAudio(lastFocused);
            }
        }

        public float MasterVolume => masterVolumePercent / 100f;
        public float SfxVolume => sfxVolumePercent / 100f;
        public float MusicVolume => musicVolumePercent / 100f;

        FullScreenMode displayMode;
        public FullScreenMode DisplayMode
        {
            get => displayMode;
            set
            {
                var clamped = ClampDisplayMode(value);
                if (displayMode == clamped) return;
                displayMode = clamped;
                setInt(KeyDisplayMode, (int)clamped);
                Changed?.Invoke();
            }
        }

        int resolutionWidth;
        public int ResolutionWidth
        {
            get => resolutionWidth;
            set => SetInt(ref resolutionWidth, Mathf.Max(0, value), KeyResWidth);
        }

        int resolutionHeight;
        public int ResolutionHeight
        {
            get => resolutionHeight;
            set => SetInt(ref resolutionHeight, Mathf.Max(0, value), KeyResHeight);
        }

        bool vSync;
        public bool VSync
        {
            get => vSync;
            set => SetBool(ref vSync, value, KeyVSync);
        }

        int fpsLimit;
        public int FpsLimit
        {
            get => fpsLimit;
            set => SetInt(ref fpsLimit, SnapFpsLimit(value), KeyFpsLimit);
        }

        int textureQuality;
        public int TextureQuality
        {
            get => textureQuality;
            set => SetInt(ref textureQuality, Mathf.Clamp(value, 0, 2), KeyTextureQuality);
        }

        int antiAliasing;
        public int AntiAliasing
        {
            get => antiAliasing;
            set => SetInt(ref antiAliasing, Mathf.Clamp(value, 0, 2), KeyAntiAliasing);
        }

        bool shadows;
        public bool Shadows
        {
            get => shadows;
            set => SetBool(ref shadows, value, KeyShadows);
        }

        bool postProcessing;
        public bool PostProcessing
        {
            get => postProcessing;
            set => SetBool(ref postProcessing, value, KeyPostProcessing);
        }

        bool lastFocused = true;

        internal GameSettings(Func<string, int, int> getInt, Action<string, int> setInt, Action saveStore)
        {
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            this.saveStore = saveStore ?? throw new ArgumentNullException(nameof(saveStore));
            Load();
        }

        public void Load()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                var loaded = (Key)getInt(KeySlotPrefix + i, (int)DefaultSlotKeys[i]);
                slotKeys[i] = IsBindableKey(loaded) ? loaded : DefaultSlotKeys[i];
            }
            var loadedAttack = (Key)getInt(KeyAttackMove, (int)Key.A);
            AttackMoveKey = IsBindableKey(loadedAttack) ? loadedAttack : Key.A;
            var loadedMenu = (Key)getInt(KeyMatchMenu, (int)Key.F10);
            MatchMenuKey = IsBindableKey(loadedMenu) ? loadedMenu : Key.F10;

            autoRepeatRightMouse = getInt(KeyAutoRepeatRmb, 1) != 0;
            wheelCameraZoom = getInt(KeyWheelZoom, 1) != 0;

            cameraDistancePercent = Mathf.Clamp(getInt(KeyCameraDistance, 100), MinCameraDistance, MaxCameraDistance);
            cameraSmoothPercent = Mathf.Clamp(getInt(KeyCameraSmooth, 40), 0, 100);
            cameraShake = getInt(KeyCameraShake, 1) != 0;
            showHealthBars = getInt(KeyHealthBars, 1) != 0;
            showControlsHint = getInt(KeyControlsHint, 1) != 0;
            showPerformanceStats = getInt(KeyPerfStats, 0) != 0;

            masterVolumePercent = Mathf.Clamp(getInt(KeyMasterVolume, 100), 0, 100);
            sfxVolumePercent = Mathf.Clamp(getInt(KeySfxVolume, 100), 0, 100);
            musicVolumePercent = Mathf.Clamp(getInt(KeyMusicVolume, 100), 0, 100);
            audioInBackground = getInt(KeyAudioBg, 1) != 0;

            displayMode = ClampDisplayMode((FullScreenMode)getInt(KeyDisplayMode, (int)FullScreenMode.FullScreenWindow));
            resolutionWidth = Mathf.Max(0, getInt(KeyResWidth, 0));
            resolutionHeight = Mathf.Max(0, getInt(KeyResHeight, 0));
            vSync = getInt(KeyVSync, 0) != 0;
            fpsLimit = SnapFpsLimit(getInt(KeyFpsLimit, 0));
            textureQuality = Mathf.Clamp(getInt(KeyTextureQuality, 0), 0, 2);
            antiAliasing = Mathf.Clamp(getInt(KeyAntiAliasing, 0), 0, 2);
            shadows = getInt(KeyShadows, 1) != 0;
            postProcessing = getInt(KeyPostProcessing, 1) != 0;
        }

        public Key GetSlotKey(int slot) =>
            slot >= 0 && slot < SlotCount ? slotKeys[slot] : Key.None;

        public bool RebindSlot(int slot, Key key)
        {
            if (slot < 0 || slot >= SlotCount || !IsBindableKey(key)) return false;
            Key previous = slotKeys[slot];
            if (previous == key) return true;

            SwapConflict(key, previous, excludeSlot: slot);
            slotKeys[slot] = key;
            setInt(KeySlotPrefix + slot, (int)key);
            Changed?.Invoke();
            return true;
        }

        public bool RebindAction(ActionBinding action, Key key)
        {
            if (!IsBindableKey(key)) return false;
            Key previous = action == ActionBinding.AttackMove ? AttackMoveKey : MatchMenuKey;
            if (previous == key) return true;

            SwapConflict(key, previous, excludeAction: action);
            if (action == ActionBinding.AttackMove)
            {
                AttackMoveKey = key;
                setInt(KeyAttackMove, (int)key);
            }
            else
            {
                MatchMenuKey = key;
                setInt(KeyMatchMenu, (int)key);
            }
            Changed?.Invoke();
            return true;
        }

        void SwapConflict(Key incoming, Key displaced, int excludeSlot = -1, ActionBinding? excludeAction = null)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (i == excludeSlot || slotKeys[i] != incoming) continue;
                slotKeys[i] = displaced;
                setInt(KeySlotPrefix + i, (int)displaced);
                return;
            }
            if (excludeAction != ActionBinding.AttackMove && AttackMoveKey == incoming)
            {
                AttackMoveKey = displaced;
                setInt(KeyAttackMove, (int)displaced);
                return;
            }
            if (excludeAction != ActionBinding.MatchMenu && MatchMenuKey == incoming)
            {
                MatchMenuKey = displaced;
                setInt(KeyMatchMenu, (int)displaced);
            }
        }

        public void ResetToDefaults()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                slotKeys[i] = DefaultSlotKeys[i];
                setInt(KeySlotPrefix + i, (int)slotKeys[i]);
            }
            AttackMoveKey = Key.A;
            setInt(KeyAttackMove, (int)AttackMoveKey);
            MatchMenuKey = Key.F10;
            setInt(KeyMatchMenu, (int)MatchMenuKey);

            autoRepeatRightMouse = true; setInt(KeyAutoRepeatRmb, 1);
            wheelCameraZoom = true; setInt(KeyWheelZoom, 1);

            cameraDistancePercent = 100; setInt(KeyCameraDistance, 100);
            cameraSmoothPercent = 40; setInt(KeyCameraSmooth, 40);
            cameraShake = true; setInt(KeyCameraShake, 1);
            showHealthBars = true; setInt(KeyHealthBars, 1);
            showControlsHint = true; setInt(KeyControlsHint, 1);
            showPerformanceStats = false; setInt(KeyPerfStats, 0);

            masterVolumePercent = 100; setInt(KeyMasterVolume, 100);
            sfxVolumePercent = 100; setInt(KeySfxVolume, 100);
            musicVolumePercent = 100; setInt(KeyMusicVolume, 100);
            audioInBackground = true; setInt(KeyAudioBg, 1);

            displayMode = FullScreenMode.FullScreenWindow; setInt(KeyDisplayMode, (int)displayMode);
            resolutionWidth = 0; setInt(KeyResWidth, 0);
            resolutionHeight = 0; setInt(KeyResHeight, 0);
            vSync = false; setInt(KeyVSync, 0);
            fpsLimit = 0; setInt(KeyFpsLimit, 0);
            textureQuality = 0; setInt(KeyTextureQuality, 0);
            antiAliasing = 0; setInt(KeyAntiAliasing, 0);
            shadows = true; setInt(KeyShadows, 1);
            postProcessing = true; setInt(KeyPostProcessing, 1);

            ApplyAudio(lastFocused);
            saveStore();
            Changed?.Invoke();
        }

        public void Save() => saveStore();

        public void ApplyAudio(bool appFocused = true)
        {
            lastFocused = appFocused;
            AudioListener.volume = (!appFocused && !audioInBackground) ? 0f : MasterVolume;
        }

        public void ApplyVideo(Camera cam, bool applyResolution = false)
        {
            QualitySettings.vSyncCount = vSync ? 1 : 0;
            Application.targetFrameRate = fpsLimit > 0 ? fpsLimit : -1;
            QualitySettings.globalTextureMipmapLimit = textureQuality;

            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.antialiasing = antiAliasing switch
                    {
                        1 => AntialiasingMode.FastApproximateAntialiasing,
                        2 => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                        _ => AntialiasingMode.None,
                    };
                    data.renderShadows = shadows;
                    data.renderPostProcessing = postProcessing;
                }
            }

            if (applyResolution)
            {
                int w = resolutionWidth > 0 ? resolutionWidth : Screen.width;
                int h = resolutionHeight > 0 ? resolutionHeight : Screen.height;
                if (w > 0 && h > 0 && (Screen.width != w || Screen.height != h || Screen.fullScreenMode != displayMode))
                    Screen.SetResolution(w, h, displayMode);
            }
        }

        public static bool IsBindableKey(Key key)
        {
            if (key == Key.None || key == Key.Escape) return false;
            return Enum.IsDefined(typeof(Key), key);
        }

        public static string FormatKey(Key key) => key switch
        {
            Key.None => "—",
            Key.Digit0 => "0",
            Key.Digit1 => "1",
            Key.Digit2 => "2",
            Key.Digit3 => "3",
            Key.Digit4 => "4",
            Key.Digit5 => "5",
            Key.Digit6 => "6",
            Key.Digit7 => "7",
            Key.Digit8 => "8",
            Key.Digit9 => "9",
            Key.Numpad0 => "N0",
            Key.Numpad1 => "N1",
            Key.Numpad2 => "N2",
            Key.Numpad3 => "N3",
            Key.Numpad4 => "N4",
            Key.Numpad5 => "N5",
            Key.Numpad6 => "N6",
            Key.Numpad7 => "N7",
            Key.Numpad8 => "N8",
            Key.Numpad9 => "N9",
            Key.LeftShift => "LSHF",
            Key.RightShift => "RSHF",
            Key.LeftCtrl => "LCTL",
            Key.RightCtrl => "RCTL",
            Key.LeftAlt => "LALT",
            Key.RightAlt => "RALT",
            Key.Space => "SPC",
            Key.Tab => "TAB",
            Key.Backquote => "`",
            Key.Minus => "-",
            Key.Equals => "=",
            Key.LeftBracket => "[",
            Key.RightBracket => "]",
            Key.Semicolon => ";",
            Key.Quote => "'",
            Key.Comma => ",",
            Key.Period => ".",
            Key.Slash => "/",
            Key.Backslash => "\\",
            Key.CapsLock => "CAPS",
            Key.Enter => "ENT",
            Key.Backspace => "BSP",
            _ => key.ToString().ToUpperInvariant(),
        };

        static FullScreenMode ClampDisplayMode(FullScreenMode mode) => mode switch
        {
            FullScreenMode.ExclusiveFullScreen => FullScreenMode.ExclusiveFullScreen,
            FullScreenMode.FullScreenWindow => FullScreenMode.FullScreenWindow,
            FullScreenMode.Windowed => FullScreenMode.Windowed,
            _ => FullScreenMode.FullScreenWindow,
        };

        static int SnapFpsLimit(int value)
        {
            for (int i = 0; i < FpsLimitChoices.Length; i++)
                if (FpsLimitChoices[i] == value) return value;
            return 0;
        }

        bool SetInt(ref int field, int value, string key)
        {
            if (field == value) return false;
            field = value;
            setInt(key, value);
            Changed?.Invoke();
            return true;
        }

        bool SetBool(ref bool field, bool value, string key)
        {
            if (field == value) return false;
            field = value;
            setInt(key, value ? 1 : 0);
            Changed?.Invoke();
            return true;
        }
    }
}
