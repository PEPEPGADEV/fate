using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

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
        Left = 1,
        Right = 2,
        Middle = 3,
        Back = 4,
        Forward = 5,
        WheelUp = 6,
        WheelDown = 7,
    }

    public enum ActionBinding
    {
        AttackMove,
        Stop,
        CameraCenter,
        CameraToggle,
        MatchMenu,
        SwitchControl,
        SelectHero,
        SelectMaster,
        Scoreboard,
        PauseMatch,
        Ping,
        DrawStory,
        RemovePortal,
        SeveredHand,
        SelfCast,
        Shop,
        QuickBuy,
        StickyBuy,
        StickyBuy2,
        StickyBuy3,
    }

    public enum FirstPersonBinding
    {
        MoveForward,
        MoveBack,
        MoveLeft,
        MoveRight,
        Fire,
        AltFire,
        Dash,
        Reload,
        Highnoon,
        Thunderer,
        Combo,
        FreeCursor,
        Jump,
        SwitchWeapon,
        InspectWeapon,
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

        public static InputBind FromFirstPersonKey(Key key) =>
            GameSettings.IsFirstPersonBindableKey(key) ? new InputBind(key, BindMouseButton.None, false, false, false) : Empty;

        public static InputBind FromSelfCastKey(Key key) =>
            GameSettings.IsSelfCastBindableKey(key) ? new InputBind(key, BindMouseButton.None, false, false, false) : Empty;

        public static InputBind FromMouse(BindMouseButton mouse, bool ctrl = false, bool alt = false, bool shift = false) =>
            mouse != BindMouseButton.None ? new InputBind(Key.None, mouse, ctrl, alt, shift) : Empty;

        public InputBind WithAlt() => IsEmpty
            ? Empty
            : new InputBind(Key, Mouse, Ctrl, alt: true, Shift);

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
            if (Mouse != BindMouseButton.None) return prefix + FormatMouseToken(Mouse);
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

        static string FormatMouseToken(BindMouseButton mouse) => mouse switch
        {
            BindMouseButton.Left => "Mouse1",
            BindMouseButton.Right => "Mouse2",
            BindMouseButton.Middle => "Mouse3",
            BindMouseButton.Back => "Mouse4",
            BindMouseButton.Forward => "Mouse5",
            BindMouseButton.WheelUp => "WheelUp",
            BindMouseButton.WheelDown => "WheelDown",
            _ => "",
        };

        static string FormatMouse(BindMouseButton mouse, bool shortForm) => mouse switch
        {
            BindMouseButton.Left => "ЛКМ",
            BindMouseButton.Right => "ПКМ",
            BindMouseButton.Middle => shortForm ? "M3" : "Mouse3",
            BindMouseButton.Back => shortForm ? "M4" : "Mouse4",
            BindMouseButton.Forward => shortForm ? "M5" : "Mouse5",
            BindMouseButton.WheelUp => shortForm ? "WU" : "WheelUp",
            BindMouseButton.WheelDown => shortForm ? "WD" : "WheelDown",
            _ => "",
        };

        public static bool TryParse(string text, out InputBind bind) =>
            TryParseInternal(text, allowFirstPerson: false, out bind);

        public static bool TryParseFirstPerson(string text, out InputBind bind) =>
            TryParseInternal(text, allowFirstPerson: true, out bind);

        public static bool TryParseSelfCast(string text, out InputBind bind)
        {
            bind = Empty;
            if (string.IsNullOrWhiteSpace(text)) return true;
            string token = text.Trim();
            if (token.IndexOf('+') >= 0) return false;
            if (TryParseMouse(token, allowPrimary: false, out var mouse)
                && mouse != BindMouseButton.WheelUp && mouse != BindMouseButton.WheelDown)
            {
                bind = FromMouse(mouse);
                return true;
            }
            if (TryParseKeyToken(token, out var key) && GameSettings.IsSelfCastBindableKey(key))
            {
                bind = FromSelfCastKey(key);
                return true;
            }
            return false;
        }

        static bool TryParseInternal(string text, bool allowFirstPerson, out InputBind bind)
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
            if (TryParseMouse(token, allowFirstPerson, out var mouse))
            {
                bind = FromMouse(mouse, ctrl, alt, shift);
                return true;
            }
            if (TryParseKeyToken(token, out var key))
            {
                if (allowFirstPerson && !ctrl && !alt && !shift && GameSettings.IsFirstPersonBindableKey(key))
                {
                    bind = FromFirstPersonKey(key);
                    return true;
                }
                if (GameSettings.IsBindableKey(key))
                {
                    bind = FromKey(key, ctrl, alt, shift);
                    return true;
                }
            }
            return false;
        }

        static bool TryParseMouse(string token, bool allowPrimary, out BindMouseButton mouse)
        {
            if (allowPrimary && (string.Equals(token, "Mouse1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "M1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "LMB", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "ЛКМ", StringComparison.OrdinalIgnoreCase)))
            { mouse = BindMouseButton.Left; return true; }
            if (allowPrimary && (string.Equals(token, "Mouse2", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "M2", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "RMB", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "ПКМ", StringComparison.OrdinalIgnoreCase)))
            { mouse = BindMouseButton.Right; return true; }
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
                    BindMouseButton.Left => mouse.leftButton.wasPressedThisFrame,
                    BindMouseButton.Right => mouse.rightButton.wasPressedThisFrame,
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

        /// <summary>First-person trigger check: ignores unrelated held modifiers (e.g. Shift+W+LMB or standalone Shift/Alt).</summary>
        public bool WasPressedRaw(Keyboard kb, Mouse mouse)
        {
            if (IsEmpty) return false;
            if (Ctrl || Alt || Shift)
            {
                ReadModifiers(kb, out bool ctrlNow, out bool altNow, out bool shiftNow);
                if ((Ctrl && !ctrlNow) || (Alt && !altNow) || (Shift && !shiftNow)) return false;
            }
            if (Mouse != BindMouseButton.None)
            {
                if (mouse == null) return false;
                return Mouse switch
                {
                    BindMouseButton.Left => mouse.leftButton.wasPressedThisFrame,
                    BindMouseButton.Right => mouse.rightButton.wasPressedThisFrame,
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
                    BindMouseButton.Left => mouse.leftButton.isPressed,
                    BindMouseButton.Right => mouse.rightButton.isPressed,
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

        /// <summary>First-person hold check: ignores unrelated held modifiers (e.g. Shift+W+LMB or standalone Alt).</summary>
        public bool IsHeldRaw(Keyboard kb, Mouse mouse)
        {
            if (IsEmpty || UsesWheel) return false;
            if (Ctrl || Alt || Shift)
            {
                ReadModifiers(kb, out bool ctrlNow, out bool altNow, out bool shiftNow);
                if ((Ctrl && !ctrlNow) || (Alt && !altNow) || (Shift && !shiftNow)) return false;
            }
            if (Mouse != BindMouseButton.None)
            {
                if (mouse == null) return false;
                return Mouse switch
                {
                    BindMouseButton.Left => mouse.leftButton.isPressed,
                    BindMouseButton.Right => mouse.rightButton.isPressed,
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
                    BindMouseButton.Left => mouse.leftButton.wasReleasedThisFrame,
                    BindMouseButton.Right => mouse.rightButton.wasReleasedThisFrame,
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
}
