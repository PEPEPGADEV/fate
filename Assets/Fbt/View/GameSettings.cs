using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    public enum CastMode
    {
        Inherit = 0,
        Normal = 1,
        Quick = 2,
        QuickRelease = 3,
    }

    public enum BindMouseButton : byte
    {
        None = 0,
        Middle = 3,
        Back = 4,
        Forward = 5,
        WheelUp = 6,
        WheelDown = 7,
    }

    public enum ActionBinding
    {
        AttackMove,
        CameraCenter,
        CameraToggle,
        MatchMenu,
    }

    /// <summary>
    /// Key, extra mouse button, or scroll wheel binding with optional Ctrl/Alt/Shift modifiers.
    /// </summary>
    public readonly struct InputBind : IEquatable<InputBind>
    {
        public static readonly InputBind Empty = default;

        public readonly Key Key;
        public readonly BindMouseButton Mouse;
        public readonly bool Ctrl;
        public readonly bool Alt;
        public readonly bool Shift;

        InputBind(Key key, BindMouseButton mouse, bool ctrl, bool alt, bool shift)
        {
            Key = key;
            Mouse = mouse;
            Ctrl = ctrl;
            Alt = alt;
            Shift = shift;
        }

        public bool IsEmpty => Key == Key.None && Mouse == BindMouseButton.None;
        public bool UsesWheel => Mouse == BindMouseButton.WheelUp || Mouse == BindMouseButton.WheelDown;

        public static InputBind FromKey(Key key, bool ctrl = false, bool alt = false, bool shift = false) =>
            GameSettings.IsBindableKey(key) ? new InputBind(key, BindMouseButton.None, ctrl, alt, shift) : Empty;

        public static InputBind FromMouse(BindMouseButton mouse, bool ctrl = false, bool alt = false, bool shift = false) =>
            mouse != BindMouseButton.None ? new InputBind(Key.None, mouse, ctrl, alt, shift) : Empty;

        public bool Equals(InputBind other) =>
            Key == other.Key && Mouse == other.Mouse && Ctrl == other.Ctrl && Alt == other.Alt && Shift == other.Shift;

        public override bool Equals(object obj) => obj is InputBind other && Equals(other);

        public override int GetHashCode() => HashCode.Combine((int)Key, (int)Mouse, Ctrl, Alt, Shift);

        public static bool operator ==(InputBind left, InputBind right) => left.Equals(right);
        public static bool operator !=(InputBind left, InputBind right) => !left.Equals(right);

        public override string ToString()
        {
            if (IsEmpty) return "";
            string prefix = BuildModifierPrefix(shortForm: false);
            if (Mouse != BindMouseButton.None) return prefix + FormatMouse(Mouse, shortForm: false);
            return prefix + Key.ToString();
        }

        public string FormatDisplay()
        {
            if (IsEmpty) return "—";
            string prefix = BuildModifierPrefix(shortForm: false);
            if (Mouse != BindMouseButton.None) return prefix + FormatMouse(Mouse, shortForm: false);
            return prefix + GameSettings.FormatKey(Key);
        }

        public string FormatShort()
        {
            if (IsEmpty) return "";
            string prefix = BuildModifierPrefix(shortForm: true);
            if (Mouse != BindMouseButton.None) return prefix + FormatMouse(Mouse, shortForm: true);
            return prefix + GameSettings.FormatKey(Key);
        }

        string BuildModifierPrefix(bool shortForm)
        {
            if (!Ctrl && !Alt && !Shift) return "";
            string s = "";
            if (Ctrl) s += shortForm ? "C-" : "Ctrl+";
            if (Alt) s += shortForm ? "A-" : "Alt+";
            if (Shift) s += shortForm ? "S-" : "Shift+";
            return s;
        }

        static string FormatMouse(BindMouseButton mouse, bool shortForm) => mouse switch
        {
            BindMouseButton.Middle => shortForm ? "M3" : "Mouse3",
            BindMouseButton.Back => shortForm ? "M4" : "Mouse4",
            BindMouseButton.Forward => shortForm ? "M5" : "Mouse5",
            BindMouseButton.WheelUp => shortForm ? "WU" : "WheelUp",
            BindMouseButton.WheelDown => shortForm ? "WD" : "WheelDown",
            _ => "",
        };

        public static bool TryParse(string text, out InputBind bind)
        {
            bind = Empty;
            if (string.IsNullOrWhiteSpace(text)) return true;
            var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;

            bool ctrl = false, alt = false, shift = false;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string mod = parts[i].Trim();
                if (string.Equals(mod, "Ctrl", StringComparison.OrdinalIgnoreCase)) ctrl = true;
                else if (string.Equals(mod, "Alt", StringComparison.OrdinalIgnoreCase)) alt = true;
                else if (string.Equals(mod, "Shift", StringComparison.OrdinalIgnoreCase)) shift = true;
                else return false;
            }

            string token = parts[parts.Length - 1].Trim();
            if (TryParseMouse(token, out var mouse))
            {
                bind = FromMouse(mouse, ctrl, alt, shift);
                return true;
            }
            if (TryParseKeyToken(token, out var key) && GameSettings.IsBindableKey(key))
            {
                bind = FromKey(key, ctrl, alt, shift);
                return true;
            }
            return false;
        }

        static bool TryParseMouse(string token, out BindMouseButton mouse)
        {
            if (string.Equals(token, "Mouse3", StringComparison.OrdinalIgnoreCase) || string.Equals(token, "M3", StringComparison.OrdinalIgnoreCase))
            { mouse = BindMouseButton.Middle; return true; }
            if (string.Equals(token, "Mouse4", StringComparison.OrdinalIgnoreCase) || string.Equals(token, "M4", StringComparison.OrdinalIgnoreCase))
            { mouse = BindMouseButton.Back; return true; }
            if (string.Equals(token, "Mouse5", StringComparison.OrdinalIgnoreCase) || string.Equals(token, "M5", StringComparison.OrdinalIgnoreCase))
            { mouse = BindMouseButton.Forward; return true; }
            if (string.Equals(token, "WheelUp", StringComparison.OrdinalIgnoreCase) || string.Equals(token, "WU", StringComparison.OrdinalIgnoreCase))
            { mouse = BindMouseButton.WheelUp; return true; }
            if (string.Equals(token, "WheelDown", StringComparison.OrdinalIgnoreCase) || string.Equals(token, "WD", StringComparison.OrdinalIgnoreCase))
            { mouse = BindMouseButton.WheelDown; return true; }
            mouse = BindMouseButton.None;
            return false;
        }

        static bool TryParseKeyToken(string token, out Key key)
        {
            if (token.Length == 1 && token[0] >= '0' && token[0] <= '9')
                token = "Digit" + token;
            else if (string.Equals(token, "QuoteLeft", StringComparison.OrdinalIgnoreCase))
                token = nameof(Key.Backquote);
            return Enum.TryParse(token, ignoreCase: true, out key);
        }

        public static void ReadModifiers(Keyboard kb, out bool ctrl, out bool alt, out bool shift)
        {
            if (kb == null) { ctrl = alt = shift = false; return; }
            ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
            shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        }

        public bool WasPressedThisFrame(Keyboard kb, Mouse mouse)
        {
            if (IsEmpty) return false;
            ReadModifiers(kb, out bool ctrlNow, out bool altNow, out bool shiftNow);
            if (ctrlNow != Ctrl || altNow != Alt || shiftNow != Shift) return false;

            if (Mouse != BindMouseButton.None)
            {
                if (mouse == null) return false;
                return Mouse switch
                {
                    BindMouseButton.Middle => mouse.middleButton.wasPressedThisFrame,
                    BindMouseButton.Back => mouse.backButton.wasPressedThisFrame,
                    BindMouseButton.Forward => mouse.forwardButton.wasPressedThisFrame,
                    BindMouseButton.WheelUp => mouse.scroll.ReadValue().y > 0f,
                    BindMouseButton.WheelDown => mouse.scroll.ReadValue().y < 0f,
                    _ => false,
                };
            }

            if (kb == null || Key == Key.None) return false;
            var control = kb[Key];
            return control != null && control.wasPressedThisFrame;
        }

        public bool IsHeld(Keyboard kb, Mouse mouse)
        {
            if (IsEmpty || UsesWheel) return false;
            ReadModifiers(kb, out bool ctrlNow, out bool altNow, out bool shiftNow);
            if (ctrlNow != Ctrl || altNow != Alt || shiftNow != Shift) return false;

            if (Mouse != BindMouseButton.None)
            {
                if (mouse == null) return false;
                return Mouse switch
                {
                    BindMouseButton.Middle => mouse.middleButton.isPressed,
                    BindMouseButton.Back => mouse.backButton.isPressed,
                    BindMouseButton.Forward => mouse.forwardButton.isPressed,
                    _ => false,
                };
            }

            if (kb == null || Key == Key.None) return false;
            var control = kb[Key];
            return control != null && control.isPressed;
        }

        public bool BaseWasReleasedThisFrame(Keyboard kb, Mouse mouse)
        {
            if (IsEmpty || UsesWheel) return false;
            if (Mouse != BindMouseButton.None)
            {
                if (mouse == null) return false;
                return Mouse switch
                {
                    BindMouseButton.Middle => mouse.middleButton.wasReleasedThisFrame,
                    BindMouseButton.Back => mouse.backButton.wasReleasedThisFrame,
                    BindMouseButton.Forward => mouse.forwardButton.wasReleasedThisFrame,
                    _ => false,
                };
            }

            if (kb == null || Key == Key.None) return false;
            var control = kb[Key];
            return control != null && control.wasReleasedThisFrame;
        }
    }

    /// <summary>
    /// Local player settings (controls, rich keybinds, camera, selection, graphics, audio, music, interface),
    /// persisted via PlayerPrefs. Single source of truth shared across input, camera, audio, HUD and SettingsMenu.
    /// </summary>
    public sealed class GameSettings
    {
        public const int SlotCount = 8;
        public const int MinCameraDistance = 15;
        public const int MaxCameraDistance = 200;
        public const int MinEdgeWidth = 2;
        public const int MaxEdgeWidth = 40;
        public const int MinFreeCameraSpeed = 1000;
        public const int MaxFreeCameraSpeed = 6000;
        public const int MinPickRadius = 20;
        public const int MaxPickRadius = 120;
        public const int MinRenderScale = 50;
        public const int MaxRenderScale = 100;
        public const int MinUiScale = 70;
        public const int MaxUiScale = 150;

        public static readonly Key[] DefaultSlotKeys =
        {
            Key.Q, Key.W, Key.E, Key.R, Key.D, Key.F, Key.T, Key.G
        };

        public static readonly InputBind[] DefaultSlotBinds =
        {
            InputBind.FromKey(Key.Q),
            InputBind.FromKey(Key.W),
            InputBind.FromKey(Key.E),
            InputBind.FromKey(Key.R),
            InputBind.FromKey(Key.D),
            InputBind.FromKey(Key.F),
            InputBind.FromKey(Key.T),
            InputBind.FromKey(Key.G),
        };

        public static readonly InputBind DefaultAttackMoveBind = InputBind.FromKey(Key.A);
        public static readonly InputBind DefaultCameraCenterBind = InputBind.FromKey(Key.Space);
        public static readonly InputBind DefaultCameraToggleBind = InputBind.FromKey(Key.Y);
        public static readonly InputBind DefaultMatchMenuBind = InputBind.FromKey(Key.F10);

        public static readonly int[] FpsLimitChoices = { 0, 60, 120, 144, 240 };

        // Preserve existing preference keys so previously saved user settings carry over.
        const string KeyMasterVolume = "Fbt.MasterVolumePercent";
        const string KeyCameraDistance = "Fbt.CameraDistancePercent";

        const string KeySlotPrefix = "Fbt.Bind.Slot";
        const string KeyAttackMove = "Fbt.Bind.AttackMove";
        const string KeyMatchMenu = "Fbt.Bind.MatchMenu";

        const string KeySlotBindStrPrefix = "Fbt.BindStr.Slot";
        const string KeySlotCastPrefix = "Fbt.CastMode.Slot";
        const string KeyAttackMoveStr = "Fbt.BindStr.AttackMove";
        const string KeyCameraCenterStr = "Fbt.BindStr.CameraCenter";
        const string KeyCameraToggleStr = "Fbt.BindStr.CameraToggle";
        const string KeyMatchMenuStr = "Fbt.BindStr.MatchMenu";

        const string KeyDefaultCastMode = "Fbt.Input.DefaultCastMode";
        const string KeyRightClickCancelsAim = "Fbt.Input.RightClickCancelsAim";
        const string KeyAutoRepeatRmb = "Fbt.Input.AutoRepeatRmb";
        const string KeyWheelZoom = "Fbt.Camera.WheelZoom";

        const string KeyCameraLock = "Fbt.Camera.Lock";
        const string KeyEdgePan = "Fbt.Camera.EdgePan";
        const string KeyEdgePanWidth = "Fbt.Camera.EdgeWidth";
        const string KeyFreeCameraSpeed = "Fbt.Camera.FreeSpeed";
        const string KeyCameraSmooth = "Fbt.Camera.SmoothPercent";
        const string KeyCameraShake = "Fbt.Camera.Shake";

        const string KeyHoverHighlight = "Fbt.Sel.HoverHighlight";
        const string KeyRangeOnHover = "Fbt.Sel.RangeOnHover";
        const string KeyRangeOnAim = "Fbt.Sel.RangeOnAim";
        const string KeyAoeOnAim = "Fbt.Sel.AoeOnAim";
        const string KeySelectionRings = "Fbt.Sel.Rings";
        const string KeyPickRadius = "Fbt.Sel.PickRadius";
        const string KeyBarNumbers = "Fbt.Sel.BarNumbers";

        const string KeyHealthBars = "Fbt.Hud.HealthBars";
        const string KeyControlsHint = "Fbt.Hud.ControlsHint";
        const string KeyPerfStats = "Fbt.Hud.PerfStats";
        const string KeyUiScale = "Fbt.Hud.UiScalePercent";

        const string KeySfxVolume = "Fbt.Audio.SfxVolumePercent";
        const string KeyMusicVolume = "Fbt.Audio.MusicVolumePercent";
        const string KeyInterfaceVolume = "Fbt.Audio.InterfaceVolumePercent";
        const string KeyUiClicks = "Fbt.Audio.UiClicks";
        const string KeyAudioBg = "Fbt.Audio.InBackground";

        const string KeyMusicEnabled = "Fbt.Music.Enabled";
        const string KeyMusicShuffle = "Fbt.Music.Shuffle";
        const string KeyMusicRepeat = "Fbt.Music.Repeat";

        const string KeyDisplayMode = "Fbt.Video.DisplayMode";
        const string KeyResWidth = "Fbt.Video.ResWidth";
        const string KeyResHeight = "Fbt.Video.ResHeight";
        const string KeyVSync = "Fbt.Video.VSync";
        const string KeyFpsLimit = "Fbt.Video.FpsLimit";
        const string KeyRenderScale = "Fbt.Video.RenderScalePercent";
        const string KeyTextureQuality = "Fbt.Video.TextureQuality";
        const string KeyAntiAliasing = "Fbt.Video.AntiAliasing";
        const string KeyShadows = "Fbt.Video.Shadows";
        const string KeyShadowQuality = "Fbt.Video.ShadowQuality";
        const string KeySsao = "Fbt.Video.Ssao";
        const string KeyPostProcessing = "Fbt.Video.PostProcessing";

        static GameSettings current;
        public static GameSettings Current => current ??= new GameSettings(
            PlayerPrefs.GetInt,
            PlayerPrefs.SetInt,
            PlayerPrefs.GetString,
            PlayerPrefs.SetString,
            PlayerPrefs.Save);

        readonly Func<string, int, int> getInt;
        readonly Action<string, int> setInt;
        readonly Func<string, string, string> getString;
        readonly Action<string, string> setString;
        readonly Action saveStore;

        readonly InputBind[] slotBinds = new InputBind[SlotCount];
        readonly CastMode[] slotCastModes = new CastMode[SlotCount];
        readonly Key[] slotKeys = new Key[SlotCount];

        public event Action Changed;

        public Key[] SlotKeys => slotKeys;
        public Key AttackMoveKey { get; private set; }
        public Key MatchMenuKey { get; private set; }

        CastMode defaultCastMode;
        public CastMode DefaultCastMode
        {
            get => defaultCastMode;
            set
            {
                var clamped = ClampGlobalCastMode(value);
                if (defaultCastMode == clamped) return;
                defaultCastMode = clamped;
                setInt(KeyDefaultCastMode, (int)clamped);
                Changed?.Invoke();
            }
        }

        bool rightClickCancelsAim;
        public bool RightClickCancelsAim
        {
            get => rightClickCancelsAim;
            set => SetBool(ref rightClickCancelsAim, value, KeyRightClickCancelsAim);
        }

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

        bool cameraLock;
        public bool CameraLock
        {
            get => cameraLock;
            set => SetBool(ref cameraLock, value, KeyCameraLock);
        }

        bool edgePan;
        public bool EdgePan
        {
            get => edgePan;
            set => SetBool(ref edgePan, value, KeyEdgePan);
        }

        int edgePanWidth;
        public int EdgePanWidth
        {
            get => edgePanWidth;
            set => SetInt(ref edgePanWidth, SnapStep(Mathf.Clamp(value, MinEdgeWidth, MaxEdgeWidth), 2), KeyEdgePanWidth);
        }

        int freeCameraSpeed;
        public int FreeCameraSpeed
        {
            get => freeCameraSpeed;
            set => SetInt(ref freeCameraSpeed, SnapStep(Mathf.Clamp(value, MinFreeCameraSpeed, MaxFreeCameraSpeed), 250), KeyFreeCameraSpeed);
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

        bool hoverHighlight;
        public bool HoverHighlight
        {
            get => hoverHighlight;
            set => SetBool(ref hoverHighlight, value, KeyHoverHighlight);
        }

        bool rangeOnHover;
        public bool RangeOnHover
        {
            get => rangeOnHover;
            set => SetBool(ref rangeOnHover, value, KeyRangeOnHover);
        }

        bool rangeOnAim;
        public bool RangeOnAim
        {
            get => rangeOnAim;
            set => SetBool(ref rangeOnAim, value, KeyRangeOnAim);
        }

        bool aoeOnAim;
        public bool AoeOnAim
        {
            get => aoeOnAim;
            set => SetBool(ref aoeOnAim, value, KeyAoeOnAim);
        }

        bool selectionRings;
        public bool SelectionRings
        {
            get => selectionRings;
            set => SetBool(ref selectionRings, value, KeySelectionRings);
        }

        int pickRadius;
        public int PickRadius
        {
            get => pickRadius;
            set => SetInt(ref pickRadius, SnapStep(Mathf.Clamp(value, MinPickRadius, MaxPickRadius), 5), KeyPickRadius);
        }

        bool showBarNumbers;
        public bool ShowBarNumbers
        {
            get => showBarNumbers;
            set => SetBool(ref showBarNumbers, value, KeyBarNumbers);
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

        int uiScalePercent;
        public int UiScalePercent
        {
            get => uiScalePercent;
            set => SetInt(ref uiScalePercent, SnapStep(Mathf.Clamp(value, MinUiScale, MaxUiScale), 5), KeyUiScale);
        }

        public float UiScale => uiScalePercent / 100f;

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

        int interfaceVolumePercent;
        public int InterfaceVolumePercent
        {
            get => interfaceVolumePercent;
            set => SetInt(ref interfaceVolumePercent, Mathf.Clamp(value, 0, 100), KeyInterfaceVolume);
        }

        bool uiClicksEnabled;
        public bool UiClicksEnabled
        {
            get => uiClicksEnabled;
            set => SetBool(ref uiClicksEnabled, value, KeyUiClicks);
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

        bool musicEnabled;
        public bool MusicEnabled
        {
            get => musicEnabled;
            set => SetBool(ref musicEnabled, value, KeyMusicEnabled);
        }

        bool musicShuffle;
        public bool MusicShuffle
        {
            get => musicShuffle;
            set => SetBool(ref musicShuffle, value, KeyMusicShuffle);
        }

        bool musicRepeat;
        public bool MusicRepeat
        {
            get => musicRepeat;
            set => SetBool(ref musicRepeat, value, KeyMusicRepeat);
        }

        public float MasterVolume => masterVolumePercent / 100f;
        public float SfxVolume => sfxVolumePercent / 100f;
        public float MusicVolume => musicVolumePercent / 100f;
        public float InterfaceVolume => interfaceVolumePercent / 100f;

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

        int renderScalePercent;
        public int RenderScalePercent
        {
            get => renderScalePercent;
            set => SetInt(ref renderScalePercent, SnapStep(Mathf.Clamp(value, MinRenderScale, MaxRenderScale), 5), KeyRenderScale);
        }

        public float RenderScale => renderScalePercent / 100f;

        int textureQuality;
        public int TextureQuality
        {
            get => textureQuality;
            set => SetInt(ref textureQuality, Mathf.Clamp(value, 0, 2), KeyTextureQuality);
        }

        // 0 = Off, 1 = FXAA, 2 = SMAA, 3 = MSAA 2x, 4 = MSAA 4x, 5 = MSAA 8x
        int antiAliasing;
        public int AntiAliasing
        {
            get => antiAliasing;
            set => SetInt(ref antiAliasing, Mathf.Clamp(value, 0, 5), KeyAntiAliasing);
        }

        // 0 = Off, 1 = Low, 2 = High
        int shadowQuality;
        public int ShadowQuality
        {
            get => shadowQuality;
            set
            {
                int clamped = Mathf.Clamp(value, 0, 2);
                if (shadowQuality == clamped) return;
                shadowQuality = clamped;
                setInt(KeyShadowQuality, clamped);
                setInt(KeyShadows, clamped > 0 ? 1 : 0);
                Changed?.Invoke();
            }
        }

        public bool Shadows
        {
            get => shadowQuality > 0;
            set => ShadowQuality = value ? (shadowQuality > 0 ? shadowQuality : 2) : 0;
        }

        bool ssao;
        public bool Ssao
        {
            get => ssao;
            set => SetBool(ref ssao, value, KeySsao);
        }

        bool postProcessing;
        public bool PostProcessing
        {
            get => postProcessing;
            set => SetBool(ref postProcessing, value, KeyPostProcessing);
        }

        InputBind attackMoveBind, cameraCenterBind, cameraToggleBind, matchMenuBind;
        bool lastFocused = true;

        // URP runtime asset snapshot (restored automatically when Play Mode exits).
        static bool urpSnapshotted;
        static UniversalRenderPipelineAsset snapshottedUrpAsset;
        static float origRenderScale = 1f;
        static int origMsaaSampleCount = 1;
        static float origShadowDistance = 50f;
        static ScriptableRendererFeature ssaoFeature;
        static bool origSsaoActive = true;
        static Light sunLight;
        static LightShadowResolution origSunShadowRes = LightShadowResolution.FromQualitySettings;
        static bool hookRegistered;

        internal GameSettings(Func<string, int, int> getInt, Action<string, int> setInt, Action saveStore)
            : this(getInt, setInt, CreateMemoryStringGetter(), null, saveStore)
        {
        }

        static Func<string, string, string> CreateMemoryStringGetter() => null;

        internal GameSettings(
            Func<string, int, int> getInt,
            Action<string, int> setInt,
            Func<string, string, string> getString,
            Action<string, string> setString,
            Action saveStore)
        {
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            if (getString != null && setString != null)
            {
                this.getString = getString;
                this.setString = setString;
            }
            else
            {
                var mem = new Dictionary<string, string>(StringComparer.Ordinal);
                this.getString = (k, d) => mem.TryGetValue(k, out var v) ? v : d;
                this.setString = (k, v) => mem[k] = v ?? "";
            }
            this.saveStore = saveStore ?? throw new ArgumentNullException(nameof(saveStore));
            Load();
        }

        public void Load()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                string raw = getString(KeySlotBindStrPrefix + i, null);
                if (raw != null && InputBind.TryParse(raw, out var parsed))
                {
                    slotBinds[i] = parsed;
                }
                else
                {
                    var loaded = (Key)getInt(KeySlotPrefix + i, (int)DefaultSlotKeys[i]);
                    slotBinds[i] = IsBindableKey(loaded) ? InputBind.FromKey(loaded) : DefaultSlotBinds[i];
                }
                slotCastModes[i] = ClampRawCastMode((CastMode)getInt(KeySlotCastPrefix + i, (int)CastMode.Inherit));
            }

            attackMoveBind = LoadActionBind(KeyAttackMoveStr, KeyAttackMove, Key.A, DefaultAttackMoveBind);
            cameraCenterBind = LoadActionBind(KeyCameraCenterStr, null, Key.None, DefaultCameraCenterBind);
            cameraToggleBind = LoadActionBind(KeyCameraToggleStr, null, Key.None, DefaultCameraToggleBind);
            matchMenuBind = LoadActionBind(KeyMatchMenuStr, KeyMatchMenu, Key.F10, DefaultMatchMenuBind);
            SyncLegacyKeyFields();

            defaultCastMode = ClampGlobalCastMode((CastMode)getInt(KeyDefaultCastMode, (int)CastMode.Quick));
            rightClickCancelsAim = getInt(KeyRightClickCancelsAim, 0) != 0;
            autoRepeatRightMouse = getInt(KeyAutoRepeatRmb, 1) != 0;
            wheelCameraZoom = getInt(KeyWheelZoom, 1) != 0;

            cameraLock = getInt(KeyCameraLock, 1) != 0;
            edgePan = getInt(KeyEdgePan, 1) != 0;
            edgePanWidth = SnapStep(Mathf.Clamp(getInt(KeyEdgePanWidth, 8), MinEdgeWidth, MaxEdgeWidth), 2);
            freeCameraSpeed = SnapStep(Mathf.Clamp(getInt(KeyFreeCameraSpeed, 3000), MinFreeCameraSpeed, MaxFreeCameraSpeed), 250);
            cameraDistancePercent = Mathf.Clamp(getInt(KeyCameraDistance, 100), MinCameraDistance, MaxCameraDistance);
            cameraSmoothPercent = Mathf.Clamp(getInt(KeyCameraSmooth, 40), 0, 100);
            cameraShake = getInt(KeyCameraShake, 1) != 0;

            hoverHighlight = getInt(KeyHoverHighlight, 1) != 0;
            rangeOnHover = getInt(KeyRangeOnHover, 1) != 0;
            rangeOnAim = getInt(KeyRangeOnAim, 1) != 0;
            aoeOnAim = getInt(KeyAoeOnAim, 1) != 0;
            selectionRings = getInt(KeySelectionRings, 1) != 0;
            pickRadius = SnapStep(Mathf.Clamp(getInt(KeyPickRadius, 60), MinPickRadius, MaxPickRadius), 5);
            showBarNumbers = getInt(KeyBarNumbers, 1) != 0;

            showHealthBars = getInt(KeyHealthBars, 1) != 0;
            showControlsHint = getInt(KeyControlsHint, 1) != 0;
            showPerformanceStats = getInt(KeyPerfStats, 0) != 0;
            uiScalePercent = SnapStep(Mathf.Clamp(getInt(KeyUiScale, 100), MinUiScale, MaxUiScale), 5);

            masterVolumePercent = Mathf.Clamp(getInt(KeyMasterVolume, 100), 0, 100);
            sfxVolumePercent = Mathf.Clamp(getInt(KeySfxVolume, 100), 0, 100);
            musicVolumePercent = Mathf.Clamp(getInt(KeyMusicVolume, 100), 0, 100);
            interfaceVolumePercent = Mathf.Clamp(getInt(KeyInterfaceVolume, 80), 0, 100);
            uiClicksEnabled = getInt(KeyUiClicks, 1) != 0;
            audioInBackground = getInt(KeyAudioBg, 1) != 0;

            musicEnabled = getInt(KeyMusicEnabled, 1) != 0;
            musicShuffle = getInt(KeyMusicShuffle, 1) != 0;
            musicRepeat = getInt(KeyMusicRepeat, 0) != 0;

            displayMode = ClampDisplayMode((FullScreenMode)getInt(KeyDisplayMode, (int)FullScreenMode.FullScreenWindow));
            resolutionWidth = Mathf.Max(0, getInt(KeyResWidth, 0));
            resolutionHeight = Mathf.Max(0, getInt(KeyResHeight, 0));
            vSync = getInt(KeyVSync, 0) != 0;
            fpsLimit = SnapFpsLimit(getInt(KeyFpsLimit, 0));
            renderScalePercent = SnapStep(Mathf.Clamp(getInt(KeyRenderScale, 100), MinRenderScale, MaxRenderScale), 5);
            textureQuality = Mathf.Clamp(getInt(KeyTextureQuality, 0), 0, 2);
            antiAliasing = Mathf.Clamp(getInt(KeyAntiAliasing, 0), 0, 5);
            int legacyShadowBool = getInt(KeyShadows, 1);
            shadowQuality = Mathf.Clamp(getInt(KeyShadowQuality, legacyShadowBool != 0 ? 2 : 0), 0, 2);
            ssao = getInt(KeySsao, 1) != 0;
            postProcessing = getInt(KeyPostProcessing, 1) != 0;
        }

        InputBind LoadActionBind(string strKey, string legacyIntKey, Key legacyDefault, InputBind defaultBind)
        {
            string raw = getString(strKey, null);
            if (raw != null && InputBind.TryParse(raw, out var parsed))
                return parsed;
            if (!string.IsNullOrEmpty(legacyIntKey))
            {
                var loaded = (Key)getInt(legacyIntKey, (int)legacyDefault);
                if (IsBindableKey(loaded)) return InputBind.FromKey(loaded);
            }
            return defaultBind;
        }

        void SyncLegacyKeyFields()
        {
            for (int i = 0; i < SlotCount; i++)
                slotKeys[i] = ToLegacyKey(slotBinds[i]);
            AttackMoveKey = ToLegacyKey(attackMoveBind);
            MatchMenuKey = ToLegacyKey(matchMenuBind);
        }

        static Key ToLegacyKey(InputBind bind) =>
            bind.Mouse == BindMouseButton.None && !bind.Ctrl && !bind.Alt && !bind.Shift ? bind.Key : Key.None;

        public Key GetSlotKey(int slot) =>
            slot >= 0 && slot < SlotCount ? slotKeys[slot] : Key.None;

        public InputBind GetSlotBind(int slot) =>
            slot >= 0 && slot < SlotCount ? slotBinds[slot] : InputBind.Empty;

        public InputBind GetActionBind(ActionBinding action) => action switch
        {
            ActionBinding.AttackMove => attackMoveBind,
            ActionBinding.CameraCenter => cameraCenterBind,
            ActionBinding.CameraToggle => cameraToggleBind,
            ActionBinding.MatchMenu => matchMenuBind,
            _ => InputBind.Empty,
        };

        public CastMode GetRawSlotCastMode(int slot) =>
            slot >= 0 && slot < SlotCount ? slotCastModes[slot] : CastMode.Inherit;

        public CastMode GetEffectiveSlotCastMode(int slot)
        {
            var raw = GetRawSlotCastMode(slot);
            return raw == CastMode.Inherit ? defaultCastMode : raw;
        }

        public void SetCastMode(int slot, CastMode mode)
        {
            if (slot < 0 || slot >= SlotCount) return;
            var clamped = ClampRawCastMode(mode);
            if (slotCastModes[slot] == clamped) return;
            slotCastModes[slot] = clamped;
            setInt(KeySlotCastPrefix + slot, (int)clamped);
            Changed?.Invoke();
        }

        public void SetSlotCastMode(int slot, CastMode mode) => SetCastMode(slot, mode);

        public static string GetSlotLabel(int slot) => slot switch
        {
            0 => "Способность 1 (Q)",
            1 => "Способность 2 (W)",
            2 => "Способность 3 (E)",
            3 => "Способность 4 (R)",
            4 => "Способность 5 (D)",
            5 => "Способность 6 (F)",
            6 => "Способность 7 (T)",
            7 => "Комбо (G)",
            _ => $"Слот {slot + 1}",
        };

        public static string GetActionLabel(ActionBinding action) => action switch
        {
            ActionBinding.AttackMove => "Атака-движение / Блинк",
            ActionBinding.CameraCenter => "Камера на героя",
            ActionBinding.CameraToggle => "Привязка камеры",
            ActionBinding.MatchMenu => "Меню матча",
            _ => action.ToString(),
        };

        /// <summary>
        /// Assigns a rich bind to a slot, clearing any conflicting holder and returning its Russian label (or empty string).
        /// </summary>
        public string SetSlotBind(int slot, InputBind bind)
        {
            if (slot < 0 || slot >= SlotCount) return "";
            if (slotBinds[slot] == bind) return "";

            string displaced = bind.IsEmpty ? "" : ClearConflicts(bind, excludeSlot: slot);
            slotBinds[slot] = bind;
            PersistSlotBind(slot, bind);
            SyncLegacyKeyFields();
            Changed?.Invoke();
            return displaced;
        }

        /// <summary>
        /// Assigns a rich bind to an action, clearing any conflicting holder and returning its Russian label (or empty string).
        /// </summary>
        public string SetActionBind(ActionBinding action, InputBind bind)
        {
            if (GetActionBind(action) == bind) return "";

            string displaced = bind.IsEmpty ? "" : ClearConflicts(bind, excludeAction: action);
            WriteActionBind(action, bind);
            SyncLegacyKeyFields();
            Changed?.Invoke();
            return displaced;
        }

        public bool RebindSlot(int slot, Key key)
        {
            if (slot < 0 || slot >= SlotCount || !IsBindableKey(key)) return false;
            var incoming = InputBind.FromKey(key);
            var previous = slotBinds[slot];
            if (previous == incoming) return true;

            SwapConflict(incoming, previous, excludeSlot: slot);
            slotBinds[slot] = incoming;
            PersistSlotBind(slot, incoming);
            SyncLegacyKeyFields();
            Changed?.Invoke();
            return true;
        }

        public bool RebindAction(ActionBinding action, Key key)
        {
            if (!IsBindableKey(key)) return false;
            var incoming = InputBind.FromKey(key);
            var previous = GetActionBind(action);
            if (previous == incoming) return true;

            SwapConflict(incoming, previous, excludeAction: action);
            WriteActionBind(action, incoming);
            SyncLegacyKeyFields();
            Changed?.Invoke();
            return true;
        }

        void PersistSlotBind(int slot, InputBind bind)
        {
            setString(KeySlotBindStrPrefix + slot, bind.ToString());
            setInt(KeySlotPrefix + slot, (int)ToLegacyKey(bind));
        }

        void WriteActionBind(ActionBinding action, InputBind bind)
        {
            switch (action)
            {
                case ActionBinding.AttackMove:
                    attackMoveBind = bind;
                    setString(KeyAttackMoveStr, bind.ToString());
                    setInt(KeyAttackMove, (int)ToLegacyKey(bind));
                    break;
                case ActionBinding.CameraCenter:
                    cameraCenterBind = bind;
                    setString(KeyCameraCenterStr, bind.ToString());
                    break;
                case ActionBinding.CameraToggle:
                    cameraToggleBind = bind;
                    setString(KeyCameraToggleStr, bind.ToString());
                    break;
                case ActionBinding.MatchMenu:
                    matchMenuBind = bind;
                    setString(KeyMatchMenuStr, bind.ToString());
                    setInt(KeyMatchMenu, (int)ToLegacyKey(bind));
                    break;
            }
        }

        string ClearConflicts(InputBind incoming, int excludeSlot = -1, ActionBinding? excludeAction = null)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (i == excludeSlot || slotBinds[i] != incoming) continue;
                slotBinds[i] = InputBind.Empty;
                PersistSlotBind(i, InputBind.Empty);
                return GetSlotLabel(i);
            }
            foreach (ActionBinding a in Enum.GetValues(typeof(ActionBinding)))
            {
                if (excludeAction == a || GetActionBind(a) != incoming) continue;
                WriteActionBind(a, InputBind.Empty);
                return GetActionLabel(a);
            }
            return "";
        }

        void SwapConflict(InputBind incoming, InputBind displaced, int excludeSlot = -1, ActionBinding? excludeAction = null)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (i == excludeSlot || slotBinds[i] != incoming) continue;
                slotBinds[i] = displaced;
                PersistSlotBind(i, displaced);
                return;
            }
            foreach (ActionBinding a in Enum.GetValues(typeof(ActionBinding)))
            {
                if (excludeAction == a || GetActionBind(a) != incoming) continue;
                WriteActionBind(a, displaced);
                return;
            }
        }

        public void ResetTab(string tabId)
        {
            switch (tabId)
            {
                case "control":
                    defaultCastMode = CastMode.Quick; setInt(KeyDefaultCastMode, (int)defaultCastMode);
                    rightClickCancelsAim = false; setInt(KeyRightClickCancelsAim, 0);
                    autoRepeatRightMouse = true; setInt(KeyAutoRepeatRmb, 1);
                    break;
                case "keys":
                    for (int i = 0; i < SlotCount; i++)
                    {
                        slotBinds[i] = DefaultSlotBinds[i];
                        PersistSlotBind(i, slotBinds[i]);
                        slotCastModes[i] = CastMode.Inherit;
                        setInt(KeySlotCastPrefix + i, (int)CastMode.Inherit);
                    }
                    WriteActionBind(ActionBinding.AttackMove, DefaultAttackMoveBind);
                    WriteActionBind(ActionBinding.CameraCenter, DefaultCameraCenterBind);
                    WriteActionBind(ActionBinding.CameraToggle, DefaultCameraToggleBind);
                    WriteActionBind(ActionBinding.MatchMenu, DefaultMatchMenuBind);
                    SyncLegacyKeyFields();
                    break;
                case "camera":
                    cameraDistancePercent = 100; setInt(KeyCameraDistance, 100);
                    cameraLock = true; setInt(KeyCameraLock, 1);
                    wheelCameraZoom = true; setInt(KeyWheelZoom, 1);
                    edgePan = true; setInt(KeyEdgePan, 1);
                    edgePanWidth = 8; setInt(KeyEdgePanWidth, 8);
                    freeCameraSpeed = 3000; setInt(KeyFreeCameraSpeed, 3000);
                    cameraSmoothPercent = 40; setInt(KeyCameraSmooth, 40);
                    cameraShake = true; setInt(KeyCameraShake, 1);
                    break;
                case "selection":
                    hoverHighlight = true; setInt(KeyHoverHighlight, 1);
                    rangeOnHover = true; setInt(KeyRangeOnHover, 1);
                    rangeOnAim = true; setInt(KeyRangeOnAim, 1);
                    aoeOnAim = true; setInt(KeyAoeOnAim, 1);
                    selectionRings = true; setInt(KeySelectionRings, 1);
                    pickRadius = 60; setInt(KeyPickRadius, 60);
                    showHealthBars = true; setInt(KeyHealthBars, 1);
                    showBarNumbers = true; setInt(KeyBarNumbers, 1);
                    break;
                case "graphics":
                    displayMode = FullScreenMode.FullScreenWindow; setInt(KeyDisplayMode, (int)displayMode);
                    resolutionWidth = 0; setInt(KeyResWidth, 0);
                    resolutionHeight = 0; setInt(KeyResHeight, 0);
                    vSync = false; setInt(KeyVSync, 0);
                    fpsLimit = 0; setInt(KeyFpsLimit, 0);
                    renderScalePercent = 100; setInt(KeyRenderScale, 100);
                    textureQuality = 0; setInt(KeyTextureQuality, 0);
                    antiAliasing = 0; setInt(KeyAntiAliasing, 0);
                    shadowQuality = 2; setInt(KeyShadowQuality, 2); setInt(KeyShadows, 1);
                    ssao = true; setInt(KeySsao, 1);
                    postProcessing = true; setInt(KeyPostProcessing, 1);
                    break;
                case "sound":
                    masterVolumePercent = 100; setInt(KeyMasterVolume, 100);
                    sfxVolumePercent = 100; setInt(KeySfxVolume, 100);
                    interfaceVolumePercent = 80; setInt(KeyInterfaceVolume, 80);
                    uiClicksEnabled = true; setInt(KeyUiClicks, 1);
                    audioInBackground = true; setInt(KeyAudioBg, 1);
                    ApplyAudio(lastFocused);
                    break;
                case "music":
                    musicVolumePercent = 100; setInt(KeyMusicVolume, 100);
                    musicEnabled = true; setInt(KeyMusicEnabled, 1);
                    musicShuffle = true; setInt(KeyMusicShuffle, 1);
                    musicRepeat = false; setInt(KeyMusicRepeat, 0);
                    break;
                case "interface":
                    uiScalePercent = 100; setInt(KeyUiScale, 100);
                    showControlsHint = true; setInt(KeyControlsHint, 1);
                    showPerformanceStats = false; setInt(KeyPerfStats, 0);
                    break;
                default:
                    return;
            }
            saveStore();
            Changed?.Invoke();
        }

        public void ResetToDefaults()
        {
            foreach (var tab in new[] { "control", "keys", "camera", "selection", "graphics", "sound", "music", "interface" })
                ResetTabSilent(tab);
            ApplyAudio(lastFocused);
            saveStore();
            Changed?.Invoke();
        }

        void ResetTabSilent(string tabId)
        {
            switch (tabId)
            {
                case "control":
                    defaultCastMode = CastMode.Quick; setInt(KeyDefaultCastMode, (int)defaultCastMode);
                    rightClickCancelsAim = false; setInt(KeyRightClickCancelsAim, 0);
                    autoRepeatRightMouse = true; setInt(KeyAutoRepeatRmb, 1);
                    break;
                case "keys":
                    for (int i = 0; i < SlotCount; i++)
                    {
                        slotBinds[i] = DefaultSlotBinds[i];
                        PersistSlotBind(i, slotBinds[i]);
                        slotCastModes[i] = CastMode.Inherit;
                        setInt(KeySlotCastPrefix + i, (int)CastMode.Inherit);
                    }
                    WriteActionBind(ActionBinding.AttackMove, DefaultAttackMoveBind);
                    WriteActionBind(ActionBinding.CameraCenter, DefaultCameraCenterBind);
                    WriteActionBind(ActionBinding.CameraToggle, DefaultCameraToggleBind);
                    WriteActionBind(ActionBinding.MatchMenu, DefaultMatchMenuBind);
                    SyncLegacyKeyFields();
                    break;
                case "camera":
                    cameraDistancePercent = 100; setInt(KeyCameraDistance, 100);
                    cameraLock = true; setInt(KeyCameraLock, 1);
                    wheelCameraZoom = true; setInt(KeyWheelZoom, 1);
                    edgePan = true; setInt(KeyEdgePan, 1);
                    edgePanWidth = 8; setInt(KeyEdgePanWidth, 8);
                    freeCameraSpeed = 3000; setInt(KeyFreeCameraSpeed, 3000);
                    cameraSmoothPercent = 40; setInt(KeyCameraSmooth, 40);
                    cameraShake = true; setInt(KeyCameraShake, 1);
                    break;
                case "selection":
                    hoverHighlight = true; setInt(KeyHoverHighlight, 1);
                    rangeOnHover = true; setInt(KeyRangeOnHover, 1);
                    rangeOnAim = true; setInt(KeyRangeOnAim, 1);
                    aoeOnAim = true; setInt(KeyAoeOnAim, 1);
                    selectionRings = true; setInt(KeySelectionRings, 1);
                    pickRadius = 60; setInt(KeyPickRadius, 60);
                    showHealthBars = true; setInt(KeyHealthBars, 1);
                    showBarNumbers = true; setInt(KeyBarNumbers, 1);
                    break;
                case "graphics":
                    displayMode = FullScreenMode.FullScreenWindow; setInt(KeyDisplayMode, (int)displayMode);
                    resolutionWidth = 0; setInt(KeyResWidth, 0);
                    resolutionHeight = 0; setInt(KeyResHeight, 0);
                    vSync = false; setInt(KeyVSync, 0);
                    fpsLimit = 0; setInt(KeyFpsLimit, 0);
                    renderScalePercent = 100; setInt(KeyRenderScale, 100);
                    textureQuality = 0; setInt(KeyTextureQuality, 0);
                    antiAliasing = 0; setInt(KeyAntiAliasing, 0);
                    shadowQuality = 2; setInt(KeyShadowQuality, 2); setInt(KeyShadows, 1);
                    ssao = true; setInt(KeySsao, 1);
                    postProcessing = true; setInt(KeyPostProcessing, 1);
                    break;
                case "sound":
                    masterVolumePercent = 100; setInt(KeyMasterVolume, 100);
                    sfxVolumePercent = 100; setInt(KeySfxVolume, 100);
                    interfaceVolumePercent = 80; setInt(KeyInterfaceVolume, 80);
                    uiClicksEnabled = true; setInt(KeyUiClicks, 1);
                    audioInBackground = true; setInt(KeyAudioBg, 1);
                    break;
                case "music":
                    musicVolumePercent = 100; setInt(KeyMusicVolume, 100);
                    musicEnabled = true; setInt(KeyMusicEnabled, 1);
                    musicShuffle = true; setInt(KeyMusicShuffle, 1);
                    musicRepeat = false; setInt(KeyMusicRepeat, 0);
                    break;
                case "interface":
                    uiScalePercent = 100; setInt(KeyUiScale, 100);
                    showControlsHint = true; setInt(KeyControlsHint, 1);
                    showPerformanceStats = false; setInt(KeyPerfStats, 0);
                    break;
            }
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
                    data.renderShadows = shadowQuality > 0;
                    data.renderPostProcessing = postProcessing;
                }
            }

            if (Application.isPlaying)
                ApplyUrpRuntimeOptions();

            if (applyResolution)
            {
                int w = resolutionWidth > 0 ? resolutionWidth : Screen.width;
                int h = resolutionHeight > 0 ? resolutionHeight : Screen.height;
                if (w > 0 && h > 0 && (Screen.width != w || Screen.height != h || Screen.fullScreenMode != displayMode))
                    Screen.SetResolution(w, h, displayMode);
            }
        }

        void ApplyUrpRuntimeOptions()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;

            EnsureUrpSnapshot(urp);
            urp.renderScale = RenderScale;
            urp.msaaSampleCount = antiAliasing switch
            {
                3 => 2,
                4 => 4,
                5 => 8,
                _ => 1,
            };
            urp.shadowDistance = shadowQuality == 1 ? origShadowDistance * 0.55f : origShadowDistance;

            if (sunLight != null)
            {
                sunLight.shadowResolution = shadowQuality == 1
                    ? LightShadowResolution.Medium
                    : shadowQuality >= 2 ? LightShadowResolution.High : origSunShadowRes;
            }
            if (ssaoFeature != null)
                ssaoFeature.SetActive(ssao);
        }

        static void EnsureUrpSnapshot(UniversalRenderPipelineAsset urp)
        {
            if (urpSnapshotted && snapshottedUrpAsset == urp) return;

            if (urpSnapshotted) RestoreUrpDefaults();

            snapshottedUrpAsset = urp;
            origRenderScale = urp.renderScale;
            origMsaaSampleCount = urp.msaaSampleCount;
            origShadowDistance = urp.shadowDistance;

            ssaoFeature = FindSsaoFeature(urp.scriptableRenderer);
            if (ssaoFeature != null) origSsaoActive = ssaoFeature.isActive;

            sunLight = FindDirectionalSun();
            if (sunLight != null) origSunShadowRes = sunLight.shadowResolution;

            urpSnapshotted = true;
            if (!hookRegistered)
            {
                hookRegistered = true;
                Application.quitting += RestoreUrpDefaults;
#if UNITY_EDITOR
                EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
#endif
            }
        }

        static ScriptableRendererFeature FindSsaoFeature(ScriptableRenderer renderer)
        {
            if (renderer == null) return null;
            var prop = typeof(ScriptableRenderer).GetProperty("rendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (prop?.GetValue(renderer) is List<ScriptableRendererFeature> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i];
                    if (f != null && f.GetType().Name.Contains("AmbientOcclusion", StringComparison.Ordinal))
                        return f;
                }
            }
            return null;
        }

        static Light FindDirectionalSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
                if (lights[i].type == LightType.Directional) return lights[i];
            return null;
        }

#if UNITY_EDITOR
        static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                RestoreUrpDefaults();
        }
#endif

        static void RestoreUrpDefaults()
        {
            if (!urpSnapshotted) return;
            if (snapshottedUrpAsset != null)
            {
                snapshottedUrpAsset.renderScale = origRenderScale;
                snapshottedUrpAsset.msaaSampleCount = origMsaaSampleCount;
                snapshottedUrpAsset.shadowDistance = origShadowDistance;
            }
            if (ssaoFeature != null)
                ssaoFeature.SetActive(origSsaoActive);
            if (sunLight != null)
                sunLight.shadowResolution = origSunShadowRes;

            urpSnapshotted = false;
            snapshottedUrpAsset = null;
            ssaoFeature = null;
            sunLight = null;
        }

        public static bool IsBindableKey(Key key)
        {
            if (key == Key.None || key == Key.Escape) return false;
            if (key == Key.LeftCtrl || key == Key.RightCtrl
                || key == Key.LeftAlt || key == Key.RightAlt
                || key == Key.LeftShift || key == Key.RightShift
                || key == Key.LeftMeta || key == Key.RightMeta)
                return false;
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

        static CastMode ClampGlobalCastMode(CastMode mode) => mode switch
        {
            CastMode.Normal => CastMode.Normal,
            CastMode.Quick => CastMode.Quick,
            CastMode.QuickRelease => CastMode.QuickRelease,
            _ => CastMode.Quick,
        };

        static CastMode ClampRawCastMode(CastMode mode) => mode switch
        {
            CastMode.Inherit => CastMode.Inherit,
            CastMode.Normal => CastMode.Normal,
            CastMode.Quick => CastMode.Quick,
            CastMode.QuickRelease => CastMode.QuickRelease,
            _ => CastMode.Inherit,
        };

        static int SnapFpsLimit(int value)
        {
            if (value <= 0) return 0;
            for (int i = 0; i < FpsLimitChoices.Length; i++)
                if (FpsLimitChoices[i] == value) return value;
            if (value >= 30 && value <= 360 && value % 10 == 0) return value;
            return 0;
        }

        static int SnapStep(int value, int step) => step <= 1 ? value : Mathf.RoundToInt(value / (float)step) * step;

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
