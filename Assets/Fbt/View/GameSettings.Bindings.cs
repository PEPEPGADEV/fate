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
    public sealed partial class GameSettings
    {
        void SyncLegacyKeyFields()
        {
            for (int i = 0; i < SlotCount; i++)
                slotKeys[i] = ToLegacyKey(slotBinds[i]);
            AttackMoveKey = ToLegacyKey(attackMoveBind);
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
            ActionBinding.Stop => stopBind,
            ActionBinding.CameraCenter => cameraCenterBind,
            ActionBinding.CameraToggle => cameraToggleBind,
            ActionBinding.MatchMenu => matchMenuBind,
            ActionBinding.SwitchControl => switchControlBind,
            ActionBinding.SelectHero => selectHeroBind,
            ActionBinding.SelectMaster => selectMasterBind,
            ActionBinding.Scoreboard => scoreboardBind,
            ActionBinding.PauseMatch => pauseMatchBind,
            ActionBinding.Ping => pingBind,
            ActionBinding.DrawStory => drawStoryBind,
            ActionBinding.RemovePortal => removePortalBind,
            ActionBinding.SeveredHand => severedHandBind,
            ActionBinding.SelfCast => selfCastBind,
            ActionBinding.Shop => shopBind,
            ActionBinding.QuickBuy => quickBuyBind,
            ActionBinding.StickyBuy => stickyBuyBind,
            ActionBinding.StickyBuy2 => stickyBuy2Bind,
            ActionBinding.StickyBuy3 => stickyBuy3Bind,
            _ => InputBind.Empty,
        };

        public InputBind GetItemBind(int slot) =>
            slot >= 0 && slot < ItemSlotCount ? itemBinds[slot] : InputBind.Empty;

        public InputBind GetFirstPersonBind(FirstPersonBinding binding)
        {
            int idx = (int)binding;
            return (uint)idx < (uint)firstPersonBinds.Length ? firstPersonBinds[idx] : InputBind.Empty;
        }

        public InputBind GetFirstPersonBindForAbilitySlot(int slot) => slot switch
        {
            0 => GetFirstPersonBind(FirstPersonBinding.Fire),
            1 => GetFirstPersonBind(FirstPersonBinding.AltFire),
            2 => GetFirstPersonBind(FirstPersonBinding.Dash),
            4 => GetFirstPersonBind(FirstPersonBinding.Reload),
            5 => GetFirstPersonBind(FirstPersonBinding.Highnoon),
            6 => GetFirstPersonBind(FirstPersonBinding.Thunderer),
            7 => GetFirstPersonBind(FirstPersonBinding.Combo),
            _ => InputBind.Empty,
        };

        public static string GetFirstPersonLabel(FirstPersonBinding binding) => binding switch
        {
            FirstPersonBinding.MoveForward => "Вперёд",
            FirstPersonBinding.MoveBack => "Назад",
            FirstPersonBinding.MoveLeft => "Влево",
            FirstPersonBinding.MoveRight => "Вправо",
            FirstPersonBinding.Fire => "Выстрел (слот Q)",
            FirstPersonBinding.AltFire => "Осколочный выстрел (слот W)",
            FirstPersonBinding.Dash => "Отскок (слот E)",
            FirstPersonBinding.Reload => "Перезарядка (слот F)",
            FirstPersonBinding.Highnoon => "Способность слота R",
            FirstPersonBinding.Thunderer => "Способность слота T",
            FirstPersonBinding.Combo => "Комбо (слот G)",
            FirstPersonBinding.FreeCursor => "Свободный курсор (удержание)",
            FirstPersonBinding.Jump => "Прыжок",
            FirstPersonBinding.SwitchWeapon => "Пистолет / Нож",
            FirstPersonBinding.InspectWeapon => "Осмотр / кручение ножа",
            _ => binding.ToString(),
        };

        public string SetFirstPersonBind(FirstPersonBinding binding, InputBind bind)
        {
            int idx = (int)binding;
            if ((uint)idx >= (uint)firstPersonBinds.Length) return "";
            if (firstPersonBinds[idx] == bind) return "";

            string displaced = "";
            if (!bind.IsEmpty)
            {
                for (int i = 0; i < firstPersonBinds.Length; i++)
                {
                    if (i == idx || firstPersonBinds[i] != bind) continue;
                    firstPersonBinds[i] = InputBind.Empty;
                    setString(KeyFirstPersonBindStrPrefix + (FirstPersonBinding)i, "");
                    displaced = GetFirstPersonLabel((FirstPersonBinding)i);
                    break;
                }
            }
            firstPersonBinds[idx] = bind;
            setString(KeyFirstPersonBindStrPrefix + binding, bind.ToString());
            Changed?.Invoke();
            return displaced;
        }

        public CastMode GetRawItemCastMode(int slot) =>
            slot >= 0 && slot < ItemSlotCount ? itemCastModes[slot] : CastMode.Inherit;

        public CastMode GetEffectiveItemCastMode(int slot)
        {
            var raw = GetRawItemCastMode(slot);
            return raw == CastMode.Inherit ? defaultCastMode : raw;
        }

        public void SetItemCastMode(int slot, CastMode mode)
        {
            if (slot < 0 || slot >= ItemSlotCount) return;
            var clamped = ClampRawCastMode(mode);
            if (itemCastModes[slot] == clamped) return;
            itemCastModes[slot] = clamped;
            setInt(KeyItemCastPrefix + slot, (int)clamped);
            Changed?.Invoke();
        }

        public CastMode AttackMoveCastMode
        {
            get => attackMoveCastMode;
            set
            {
                var clamped = ClampRawCastMode(value);
                if (attackMoveCastMode == clamped) return;
                attackMoveCastMode = clamped;
                setInt(KeyAttackMoveCastMode, (int)clamped);
                Changed?.Invoke();
            }
        }

        public CastMode GetEffectiveAttackMoveCastMode() =>
            attackMoveCastMode == CastMode.Inherit ? defaultCastMode : attackMoveCastMode;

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

        public static string GetSlotLabel(int slot) => slot switch
        {
            0 => "Способность 1 (Q)",
            1 => "Способность 2 (W)",
            2 => "Способность 3 (E)",
            3 => "Способность 4 (D)",
            4 => "Способность 5 (F)",
            5 => "Способность 6 (R)",
            6 => "Способность 7 (T)",
            7 => "Комбо (G)",
            _ => $"Слот {slot + 1}",
        };

        public static string GetItemSlotLabel(int slot) => $"Предмет {slot + 1}";

        public static string GetActionLabel(ActionBinding action) => action switch
        {
            ActionBinding.AttackMove => "Атака-движение / Блинк",
            ActionBinding.Stop => "Остановка (Stop)",
            ActionBinding.CameraCenter => "Камера на героя",
            ActionBinding.CameraToggle => "Привязка камеры",
            ActionBinding.MatchMenu => "Меню матча",
            ActionBinding.SwitchControl => "Переключение Герой / Мастер",
            ActionBinding.SelectHero => "Выбрать героя",
            ActionBinding.SelectMaster => "Выбрать мастера",
            ActionBinding.Scoreboard => "Таблица счёта",
            ActionBinding.PauseMatch => "Пауза матча",
            ActionBinding.Ping => "Пинг на карте",
            ActionBinding.DrawStory => "Режим рисования (Рохан)",
            ActionBinding.RemovePortal => "Удалить портал (Бруно)",
            ActionBinding.SeveredHand => "Отрезать руку (Кира)",
            ActionBinding.SelfCast => "Применение на себя",
            ActionBinding.Shop => "Лавка (магазин)",
            ActionBinding.QuickBuy => "Быстрая покупка (очередь)",
            ActionBinding.StickyBuy => "Купить закреплённый слот 1",
            ActionBinding.StickyBuy2 => "Купить закреплённый слот 2",
            ActionBinding.StickyBuy3 => "Купить закреплённый слот 3",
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
        /// Assigns a rich bind to an item slot, clearing any conflicting holder and returning its Russian label (or empty string).
        /// </summary>
        public string SetItemBind(int slot, InputBind bind)
        {
            if (slot < 0 || slot >= ItemSlotCount) return "";
            if (itemBinds[slot] == bind) return "";

            string displaced = bind.IsEmpty ? "" : ClearConflicts(bind, excludeItemSlot: slot);
            itemBinds[slot] = bind;
            setString(KeyItemBindStrPrefix + slot, bind.ToString());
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
            bool valid = action == ActionBinding.SelfCast ? IsSelfCastBindableKey(key) : IsBindableKey(key);
            if (!valid) return false;
            var incoming = action == ActionBinding.SelfCast ? InputBind.FromSelfCastKey(key) : InputBind.FromKey(key);
            var previous = GetActionBind(action);
            if (previous == incoming) return true;

            if (action == ActionBinding.SelfCast && !IsBindableKey(previous.Key))
                ClearConflicts(incoming, excludeAction: action);
            else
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
                case ActionBinding.Stop:
                    stopBind = bind;
                    setString(KeyStopStr, bind.ToString());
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
                case ActionBinding.SwitchControl:
                    switchControlBind = bind;
                    setString(KeySwitchControlStr, bind.ToString());
                    setInt(KeySwitchControl, (int)ToLegacyKey(bind));
                    break;
                case ActionBinding.SelectHero:
                    selectHeroBind = bind;
                    setString(KeySelectHeroStr, bind.ToString());
                    break;
                case ActionBinding.SelectMaster:
                    selectMasterBind = bind;
                    setString(KeySelectMasterStr, bind.ToString());
                    break;
                case ActionBinding.Scoreboard:
                    scoreboardBind = bind;
                    setString(KeyScoreboardStr, bind.ToString());
                    break;
                case ActionBinding.PauseMatch:
                    pauseMatchBind = bind;
                    setString(KeyPauseMatchStr, bind.ToString());
                    break;
                case ActionBinding.Ping:
                    pingBind = bind;
                    setString(KeyPingStr, bind.ToString());
                    break;
                case ActionBinding.DrawStory:
                    drawStoryBind = bind;
                    setString(KeyDrawStoryStr, bind.ToString());
                    break;
                case ActionBinding.RemovePortal:
                    removePortalBind = bind;
                    setString(KeyRemovePortalStr, bind.ToString());
                    break;
                case ActionBinding.SeveredHand:
                    severedHandBind = bind;
                    setString(KeySeveredHandStr, bind.ToString());
                    break;
                case ActionBinding.SelfCast:
                    selfCastBind = bind;
                    setString(KeySelfCastStr, bind.ToString());
                    break;
                case ActionBinding.Shop:
                    shopBind = bind;
                    setString(KeyShopStr, bind.ToString());
                    break;
                case ActionBinding.QuickBuy:
                    quickBuyBind = bind;
                    setString(KeyQuickBuyStr, bind.ToString());
                    break;
                case ActionBinding.StickyBuy:
                    stickyBuyBind = bind;
                    setString(KeyStickyBuyStr, bind.ToString());
                    break;
                case ActionBinding.StickyBuy2:
                    stickyBuy2Bind = bind;
                    setString(KeyStickyBuy2Str, bind.ToString());
                    break;
                case ActionBinding.StickyBuy3:
                    stickyBuy3Bind = bind;
                    setString(KeyStickyBuy3Str, bind.ToString());
                    break;
            }
        }

        static readonly ActionBinding[] AllActionBindings = (ActionBinding[])Enum.GetValues(typeof(ActionBinding));

        string ClearConflicts(InputBind incoming, int excludeSlot = -1, ActionBinding? excludeAction = null, int excludeItemSlot = -1)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (i == excludeSlot || slotBinds[i] != incoming) continue;
                slotBinds[i] = InputBind.Empty;
                PersistSlotBind(i, InputBind.Empty);
                return GetSlotLabel(i);
            }
            for (int i = 0; i < ItemSlotCount; i++)
            {
                if (i == excludeItemSlot || itemBinds[i] != incoming) continue;
                itemBinds[i] = InputBind.Empty;
                setString(KeyItemBindStrPrefix + i, "");
                return GetItemSlotLabel(i);
            }
            for (int i = 0; i < AllActionBindings.Length; i++)
            {
                var a = AllActionBindings[i];
                if (excludeAction == a || GetActionBind(a) != incoming) continue;
                WriteActionBind(a, InputBind.Empty);
                return GetActionLabel(a);
            }
            return "";
        }

        void SwapConflict(InputBind incoming, InputBind displaced, int excludeSlot = -1, ActionBinding? excludeAction = null, int excludeItemSlot = -1)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (i == excludeSlot || slotBinds[i] != incoming) continue;
                slotBinds[i] = displaced;
                PersistSlotBind(i, displaced);
                return;
            }
            for (int i = 0; i < ItemSlotCount; i++)
            {
                if (i == excludeItemSlot || itemBinds[i] != incoming) continue;
                itemBinds[i] = displaced;
                setString(KeyItemBindStrPrefix + i, displaced.ToString());
                return;
            }
            for (int i = 0; i < AllActionBindings.Length; i++)
            {
                var a = AllActionBindings[i];
                if (excludeAction == a || GetActionBind(a) != incoming) continue;
                WriteActionBind(a, displaced);
                return;
            }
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

        public static bool IsFirstPersonBindableKey(Key key)
        {
            if (key == Key.None || key == Key.Escape || key == Key.LeftMeta || key == Key.RightMeta)
                return false;
            return Enum.IsDefined(typeof(Key), key);
        }

        public static bool IsSelfCastBindableKey(Key key) => IsFirstPersonBindableKey(key);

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
            Key.LeftShift => "SHIFT",
            Key.RightShift => "RSHF",
            Key.LeftCtrl => "CTRL",
            Key.RightCtrl => "RCTL",
            Key.LeftAlt => "ALT",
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

    }
}
