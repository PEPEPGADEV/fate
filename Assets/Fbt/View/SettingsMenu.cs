using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Standalone-style 10-tab settings modal: Control, Keys (general rich binds + per-slot cast modes),
    /// Heroes (hero-specific mechanics &amp; binds), First-Person (dedicated FPS controls, sensitivity, reticle),
    /// Camera, Selection &amp; Cursor, Graphics, Sound, Music (playlists &amp; custom tracks), and Interface.
    /// </summary>
    public sealed partial class SettingsMenu
    {
        sealed class TabSpec
        {
            public string Id;
            public string ButtonName;
            public string Title;
            public string Description;
        }

        enum CaptureKind { None, Slot, Item, Action, FirstPerson }

        static readonly TabSpec[] Tabs =
        {
            new TabSpec { Id = "control", ButtonName = "tab-control", Title = "Управление", Description = "каст, приказы, ПКМ" },
            new TabSpec { Id = "keys", ButtonName = "tab-keys", Title = "Клавиши", Description = "способности, камера, меню" },
            new TabSpec { Id = "heroes", ButtonName = "tab-heroes", Title = "Герои", Description = "особые клавиши и механики" },
            new TabSpec { Id = "firstperson", ButtonName = "tab-firstperson", Title = "От 1-го лица", Description = "ходьба, стрельба, прицел" },
            new TabSpec { Id = "camera", ButtonName = "tab-camera", Title = "Камера", Description = "высота, свободная камера, тряска" },
            new TabSpec { Id = "selection", ButtonName = "tab-selection", Title = "Выделение и курсор", Description = "подсветка, круги, полоски" },
            new TabSpec { Id = "graphics", ButtonName = "tab-graphics", Title = "Графика", Description = "пресеты, окно, тени, свет" },
            new TabSpec { Id = "sound", ButtonName = "tab-sound", Title = "Звук", Description = "громкость, клики, фон" },
            new TabSpec { Id = "music", ButtonName = "tab-music", Title = "Музыка", Description = "плейлисты, свои треки, громкость" },
            new TabSpec { Id = "interface", ButtonName = "tab-interface", Title = "Интерфейс", Description = "стиль, масштаб, подсказки, FPS" },
        };

        static readonly CastMode[] GlobalCastModes = { CastMode.Normal, CastMode.Quick, CastMode.QuickRelease };
        static readonly List<string> GlobalCastLabels = new List<string> { "Обычный", "Быстрый", "Быстрый по отпусканию" };

        static readonly CastMode[] SlotCastModes = { CastMode.Inherit, CastMode.Normal, CastMode.Quick, CastMode.QuickRelease };
        static readonly List<string> SlotCastLabels = new List<string> { "Как у всех", "Обычный", "Быстрый", "Быстрый по отпусканию" };

        static readonly FullScreenMode[] DisplayModes =
        {
            FullScreenMode.ExclusiveFullScreen,
            FullScreenMode.FullScreenWindow,
            FullScreenMode.Windowed,
        };
        static readonly List<string> DisplayModeLabels = new List<string> { "Полноэкранный", "Без рамки", "Оконный" };
        static readonly List<string> GraphicsPresetLabels = new List<string> { "Низкий", "Средний", "Высокий", "Свой" };
        static readonly List<string> TextureQualityLabels = new List<string> { "Высокое", "Среднее", "Низкое" };
        static readonly List<string> AntiAliasingLabels = new List<string> { "Выкл", "FXAA", "SMAA", "MSAA 2×", "MSAA 4×", "MSAA 8×" };
        static readonly List<string> ShadowQualityLabels = new List<string> { "Выключены", "Низкие", "Высокие" };
        static readonly List<string> VfxLightingLabels = new List<string> { "Выкл", "Низкое (6)", "Среднее (12)", "Высокое (24)" };

        static readonly ActionBinding[] ActionOrder =
        {
            ActionBinding.Stop,
            ActionBinding.SwitchControl,
            ActionBinding.SelectHero,
            ActionBinding.SelectMaster,
            ActionBinding.CameraCenter,
            ActionBinding.CameraToggle,
            ActionBinding.Shop,
            ActionBinding.QuickBuy,
            ActionBinding.StickyBuy,
            ActionBinding.StickyBuy2,
            ActionBinding.StickyBuy3,
            ActionBinding.MatchMenu,
            ActionBinding.Scoreboard,
            ActionBinding.PauseMatch,
            ActionBinding.Ping,
        };

        readonly GameSettings settings;
        readonly Camera cam;
        readonly Func<bool> isInMatch;
        readonly Action leaveMatch;
        readonly VisualElement overlay, content;
        readonly Button leaveMatchButton;
        readonly ScrollView body;
        readonly Label tabTitle, note;
        readonly Dictionary<string, Button> tabButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        readonly List<(int width, int height)> resolutions = new List<(int, int)>();
        readonly Dictionary<int, Button> slotBindButtons = new Dictionary<int, Button>();
        readonly Dictionary<int, Button> itemBindButtons = new Dictionary<int, Button>();
        readonly Dictionary<ActionBinding, Button> actionBindButtons = new Dictionary<ActionBinding, Button>();
        readonly Dictionary<FirstPersonBinding, Button> firstPersonBindButtons = new Dictionary<FirstPersonBinding, Button>();

        MusicPanelView musicPanel;
        string currentTab = "control";
        CaptureKind captureKind;
        int captureSlot;
        int captureItemSlot;
        ActionBinding captureAction;
        FirstPersonBinding captureFirstPerson;
        Button captureButton;
        Button suppressNextClickButton;
        int captureStartFrame = -1;
        int lastCaptureApplyFrame = -1;

        public bool IsOpen { get; private set; }
        public bool IsCapturingKey => captureKind != CaptureKind.None;
        public bool EditingText => IsOpen && (
            (currentTab == "music" && musicPanel != null && musicPanel.EditingText)
            || (currentTab == "selection" && IsEditingHealthBarHex()));

        public SettingsMenu(VisualElement root, GameSettings settings, Camera cam, Func<bool> isInMatch = null, Action leaveMatch = null)
        {
            this.settings = settings;
            this.cam = cam;
            this.isInMatch = isInMatch;
            this.leaveMatch = leaveMatch;

            overlay = root.Q("settings-overlay");
            body = root.Q<ScrollView>("settings-body");
            content = root.Q("settings-content");
            tabTitle = root.Q<Label>("settings-tab-title");
            note = root.Q<Label>("settings-note");
            leaveMatchButton = root.Q<Button>("settings-leave-match");
            if (leaveMatchButton != null)
            {
                leaveMatchButton.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    this.leaveMatch?.Invoke();
                };
                leaveMatchButton.style.display = DisplayStyle.None;
            }

            for (int i = 0; i < Tabs.Length; i++)
            {
                var spec = Tabs[i];
                var btn = root.Q<Button>(spec.ButtonName);
                btn.text = "";
                var titleLbl = new Label(spec.Title);
                titleLbl.AddToClassList("settings-tab-title-lbl");
                titleLbl.pickingMode = PickingMode.Ignore;
                var descLbl = new Label(spec.Description);
                descLbl.AddToClassList("settings-tab-desc-lbl");
                descLbl.pickingMode = PickingMode.Ignore;
                btn.Add(titleLbl);
                btn.Add(descLbl);

                string id = spec.Id;
                btn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    SelectTab(id);
                };
                tabButtons[id] = btn;
            }

            root.Q<Button>("settings-reset-tab").clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                ResetCurrentTab();
            };
            root.Q<Button>("settings-reset").clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                ResetAll();
            };
            root.Q<Button>("settings-close").clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                Show(false);
            };
            root.Q<Button>("settings-close-x").clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                Show(false);
            };
            overlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == overlay && !IsCapturingKey && Time.frameCount != lastCaptureApplyFrame)
                {
                    e.StopPropagation();
                    Show(false);
                }
            });

            overlay.style.display = DisplayStyle.None;
        }

        public void Show(bool show)
        {
            bool closing = IsOpen && !show;
            if (!show)
            {
                suppressNextClickButton = null;
                StopCapture();
                musicPanel?.OnHidden();
                musicPanel?.Detach();
                if (overlay.panel?.focusController.focusedElement is VisualElement focused && overlay.Contains(focused))
                    focused.Blur();
                IsOpen = false;
                overlay.style.display = DisplayStyle.None;
                if (closing) settings.Save();
                return;
            }

            IsOpen = true;
            RefreshResolutions();
            SelectTab(currentTab);
            SyncLeaveMatchButton();
            overlay.style.display = DisplayStyle.Flex;
        }

        void SyncLeaveMatchButton()
        {
            if (leaveMatchButton == null) return;
            bool showLeave = leaveMatch != null && isInMatch != null && isInMatch();
            leaveMatchButton.style.display = showLeave ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Update()
        {
            if (!IsOpen) return;
            SyncLeaveMatchButton();

            if (currentTab == "music")
                musicPanel?.Update();

            if (!IsCapturingKey || Time.frameCount == captureStartFrame) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (captureKind == CaptureKind.FirstPerson)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    StopCapture();
                    return;
                }
                if (mouse != null)
                {
                    BindMouseButton mb = BindMouseButton.None;
                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        mb = BindMouseButton.Left;
                        suppressNextClickButton = captureButton;
                    }
                    else if (mouse.rightButton.wasPressedThisFrame) mb = BindMouseButton.Right;
                    else if (mouse.middleButton.wasPressedThisFrame) mb = BindMouseButton.Middle;
                    else if (mouse.backButton.wasPressedThisFrame) mb = BindMouseButton.Back;
                    else if (mouse.forwardButton.wasPressedThisFrame) mb = BindMouseButton.Forward;
                    else
                    {
                        float scroll = mouse.scroll.ReadValue().y;
                        if (scroll > 0f) mb = BindMouseButton.WheelUp;
                        else if (scroll < 0f) mb = BindMouseButton.WheelDown;
                    }
                    if (mb != BindMouseButton.None)
                    {
                        ApplyCapturedBind(InputBind.FromMouse(mb));
                        return;
                    }
                }
                if (kb != null)
                {
                    var keys = kb.allKeys;
                    for (int i = 0; i < keys.Count; i++)
                    {
                        var control = keys[i];
                        if (control == null || !control.wasPressedThisFrame) continue;
                        var key = control.keyCode;
                        if (!GameSettings.IsFirstPersonBindableKey(key)) continue;
                        ApplyCapturedBind(InputBind.FromFirstPersonKey(key));
                        return;
                    }
                }
                return;
            }

            if (captureKind == CaptureKind.Action && captureAction == ActionBinding.SelfCast)
            {
                if (mouse != null)
                {
                    if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                    {
                        if (mouse.leftButton.wasPressedThisFrame)
                            suppressNextClickButton = captureButton;
                        StopCapture();
                        return;
                    }
                    BindMouseButton mb = BindMouseButton.None;
                    if (mouse.middleButton.wasPressedThisFrame) mb = BindMouseButton.Middle;
                    else if (mouse.backButton.wasPressedThisFrame) mb = BindMouseButton.Back;
                    else if (mouse.forwardButton.wasPressedThisFrame) mb = BindMouseButton.Forward;
                    if (mb != BindMouseButton.None)
                    {
                        ApplyCapturedBind(InputBind.FromMouse(mb));
                        return;
                    }
                }
                if (kb != null)
                {
                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        StopCapture();
                        return;
                    }
                    var keys = kb.allKeys;
                    for (int i = 0; i < keys.Count; i++)
                    {
                        var control = keys[i];
                        if (control == null || !control.wasPressedThisFrame) continue;
                        var key = control.keyCode;
                        if (!GameSettings.IsSelfCastBindableKey(key)) continue;
                        ApplyCapturedBind(InputBind.FromSelfCastKey(key));
                        return;
                    }
                }
                return;
            }

            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                {
                    if (mouse.leftButton.wasPressedThisFrame)
                        suppressNextClickButton = captureButton;
                    StopCapture();
                    return;
                }
            }

            InputBind.ReadModifiers(kb, out bool ctrl, out bool alt, out bool shift);

            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    StopCapture();
                    return;
                }
                var keys = kb.allKeys;
                for (int i = 0; i < keys.Count; i++)
                {
                    var control = keys[i];
                    if (control == null || !control.wasPressedThisFrame) continue;
                    var key = control.keyCode;
                    if (!GameSettings.IsBindableKey(key)) continue;

                    ApplyCapturedBind(InputBind.FromKey(key, ctrl, alt, shift));
                    return;
                }
            }

            if (mouse != null)
            {
                BindMouseButton mb = BindMouseButton.None;
                if (mouse.middleButton.wasPressedThisFrame) mb = BindMouseButton.Middle;
                else if (mouse.backButton.wasPressedThisFrame) mb = BindMouseButton.Back;
                else if (mouse.forwardButton.wasPressedThisFrame) mb = BindMouseButton.Forward;
                else
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (scroll > 0f) mb = BindMouseButton.WheelUp;
                    else if (scroll < 0f) mb = BindMouseButton.WheelDown;
                }

                if (mb != BindMouseButton.None)
                {
                    ApplyCapturedBind(InputBind.FromMouse(mb, ctrl, alt, shift));
                    return;
                }
            }
        }

        public bool HandleEscape()
        {
            if (!IsOpen) return false;
            if (IsCapturingKey)
            {
                StopCapture();
                return true;
            }
            if (EditingText)
            {
                if (currentTab == "music") musicPanel?.CancelEditing();
                else CancelHealthBarHexEdit();
                return true;
            }
            Show(false);
            return true;
        }

        void SelectTab(string tabId)
        {
            if (!tabButtons.ContainsKey(tabId)) tabId = "control";
            if (currentTab == "music" && tabId != "music")
                musicPanel?.OnHidden();

            StopCapture();
            currentTab = tabId;
            SetNote("");

            foreach (var kv in tabButtons)
                kv.Value.EnableInClassList("active", kv.Key == tabId);

            for (int i = 0; i < Tabs.Length; i++)
            {
                if (Tabs[i].Id == tabId)
                {
                    tabTitle.text = Tabs[i].Title.ToUpperInvariant();
                    break;
                }
            }

            RebuildActiveTab();
            if (body != null) body.scrollOffset = Vector2.zero;
        }

        void RebuildActiveTab()
        {
            musicPanel?.Detach();
            ClearHealthBarColorUi();
            content.Clear();
            slotBindButtons.Clear();
            itemBindButtons.Clear();
            actionBindButtons.Clear();
            firstPersonBindButtons.Clear();

            switch (currentTab)
            {
                case "control": BuildControlTab(); break;
                case "keys": BuildKeysTab(); break;
                case "heroes": BuildHeroesTab(); break;
                case "firstperson": BuildFirstPersonTab(); break;
                case "camera": BuildCameraTab(); break;
                case "selection": BuildSelectionTab(); break;
                case "graphics": BuildGraphicsTab(); break;
                case "sound": BuildSoundTab(); break;
                case "music": BuildMusicTab(); break;
                case "interface": BuildInterfaceTab(); break;
            }
        }


        void AddToggleRow(string label, string hint, bool initial, Action<bool> setter)
        {
            var card = CreateCardWithTexts(label, hint);
            var toggle = new Toggle { value = initial };
            toggle.AddToClassList("settings-toggle");
            toggle.RegisterValueChangedCallback(e =>
            {
                setter(e.newValue);
                GameAudioManager.PlayUiClick();
            });
            card.Add(toggle);
            content.Add(card);
        }

        void AddSliderRow(string label, string hint, int min, int max, int step, int initial, Func<int, string> format, Action<int> setter)
        {
            var card = CreateCardWithTexts(label, hint);
            var wrap = new VisualElement();
            wrap.AddToClassList("settings-slider-wrap");

            int clamped = Mathf.Clamp(initial, min, max);
            var valLbl = new Label(format(clamped));
            valLbl.AddToClassList("settings-slider-val");

            var slider = new SliderInt(min, max) { value = clamped, pageSize = step };
            slider.AddToClassList("settings-slider");
            slider.RegisterValueChangedCallback(e =>
            {
                int snapped = step > 1 ? Mathf.Clamp(Mathf.RoundToInt(e.newValue / (float)step) * step, min, max) : e.newValue;
                if (snapped != e.newValue) slider.SetValueWithoutNotify(snapped);
                valLbl.text = format(snapped);
                setter(snapped);
            });

            wrap.Add(slider);
            wrap.Add(valLbl);
            card.Add(wrap);
            content.Add(card);
        }

        DropdownField AddChoiceRow(string label, string hint, List<string> choices, int selectedIndex, Action<int> onSelect)
        {
            var card = CreateCardWithTexts(label, hint);
            var dd = new DropdownField(choices, Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, choices.Count - 1)));
            dd.AddToClassList("settings-dropdown");
            dd.RegisterValueChangedCallback(_ =>
            {
                if (dd.index >= 0 && dd.index < choices.Count)
                {
                    GameAudioManager.PlayUiClick();
                    onSelect(dd.index);
                }
            });
            card.Add(dd);
            content.Add(card);
            return dd;
        }

        static VisualElement CreateCardWithTexts(string titleText, string hintText)
        {
            var card = new VisualElement();
            card.AddToClassList("settings-card");
            var texts = new VisualElement();
            texts.AddToClassList("settings-card-texts");
            var titleLbl = new Label(titleText);
            titleLbl.AddToClassList("settings-card-title");
            texts.Add(titleLbl);
            if (!string.IsNullOrEmpty(hintText))
            {
                var hintLbl = new Label(hintText);
                hintLbl.AddToClassList("settings-card-hint");
                texts.Add(hintLbl);
            }
            card.Add(texts);
            return card;
        }

        void StartSlotCapture(int slot)
        {
            suppressNextClickButton = null;
            if (captureKind == CaptureKind.Slot && captureSlot == slot)
            {
                StopCapture();
                return;
            }
            StopCapture();
            captureKind = CaptureKind.Slot;
            captureSlot = slot;
            captureButton = slotBindButtons[slot];
            captureButton.Blur();
            captureButton.text = "нажмите…";
            captureButton.EnableInClassList("capturing", true);
            captureStartFrame = Time.frameCount;
            SetNote("");
        }

        void StartItemCapture(int slot)
        {
            suppressNextClickButton = null;
            if (captureKind == CaptureKind.Item && captureItemSlot == slot)
            {
                StopCapture();
                return;
            }
            StopCapture();
            captureKind = CaptureKind.Item;
            captureItemSlot = slot;
            captureButton = itemBindButtons[slot];
            captureButton.Blur();
            captureButton.text = "нажмите…";
            captureButton.EnableInClassList("capturing", true);
            captureStartFrame = Time.frameCount;
            SetNote("");
        }

        void StartActionCapture(ActionBinding action)
        {
            suppressNextClickButton = null;
            if (captureKind == CaptureKind.Action && captureAction == action)
            {
                StopCapture();
                return;
            }
            StopCapture();
            captureKind = CaptureKind.Action;
            captureAction = action;
            captureButton = actionBindButtons[action];
            captureButton.Blur();
            captureButton.text = "нажмите…";
            captureButton.EnableInClassList("capturing", true);
            captureStartFrame = Time.frameCount;
            SetNote("");
        }

        void StartFirstPersonCapture(FirstPersonBinding binding)
        {
            suppressNextClickButton = null;
            if (captureKind == CaptureKind.FirstPerson && captureFirstPerson == binding)
            {
                StopCapture();
                return;
            }
            StopCapture();
            captureKind = CaptureKind.FirstPerson;
            captureFirstPerson = binding;
            captureButton = firstPersonBindButtons[binding];
            captureButton.Blur();
            captureButton.text = "нажмите…";
            captureButton.EnableInClassList("capturing", true);
            captureStartFrame = Time.frameCount;
            SetNote("");
        }

        void StopCapture()
        {
            if (captureKind != CaptureKind.None && captureButton != null)
            {
                captureButton.text = captureKind switch
                {
                    CaptureKind.Slot => settings.GetSlotBind(captureSlot).FormatDisplay(),
                    CaptureKind.Item => settings.GetItemBind(captureItemSlot).FormatDisplay(),
                    CaptureKind.FirstPerson => settings.GetFirstPersonBind(captureFirstPerson).FormatDisplay(),
                    _ => settings.GetActionBind(captureAction).FormatDisplay(),
                };
                captureButton.EnableInClassList("capturing", false);
            }
            captureKind = CaptureKind.None;
            captureButton = null;
        }

        void ApplyCapturedBind(InputBind bind)
        {
            string displaced = captureKind switch
            {
                CaptureKind.Slot => settings.SetSlotBind(captureSlot, bind),
                CaptureKind.Item => settings.SetItemBind(captureItemSlot, bind),
                CaptureKind.FirstPerson => settings.SetFirstPersonBind(captureFirstPerson, bind),
                _ => settings.SetActionBind(captureAction, bind),
            };

            lastCaptureApplyFrame = Time.frameCount;
            captureKind = CaptureKind.None;
            captureButton = null;
            RefreshBindButtons();

            if (!string.IsNullOrEmpty(displaced))
                SetNote($"Клавиша {bind.FormatDisplay()} снята с действия «{displaced}».");
            else
                SetNote("");
        }

        void ClearSlotBind(int slot)
        {
            settings.SetSlotBind(slot, InputBind.Empty);
            RefreshBindButtons();
            SetNote("");
        }

        void ClearItemBind(int slot)
        {
            settings.SetItemBind(slot, InputBind.Empty);
            RefreshBindButtons();
            SetNote("");
        }

        void ClearActionBind(ActionBinding action)
        {
            settings.SetActionBind(action, InputBind.Empty);
            RefreshBindButtons();
            SetNote("");
        }

        void ClearFirstPersonBind(FirstPersonBinding binding)
        {
            settings.SetFirstPersonBind(binding, InputBind.Empty);
            RefreshBindButtons();
            SetNote("");
        }

        void RefreshBindButtons()
        {
            foreach (var kv in slotBindButtons)
            {
                kv.Value.text = settings.GetSlotBind(kv.Key).FormatDisplay();
                kv.Value.EnableInClassList("capturing", false);
            }
            foreach (var kv in itemBindButtons)
            {
                kv.Value.text = settings.GetItemBind(kv.Key).FormatDisplay();
                kv.Value.EnableInClassList("capturing", false);
            }
            foreach (var kv in actionBindButtons)
            {
                kv.Value.text = settings.GetActionBind(kv.Key).FormatDisplay();
                kv.Value.EnableInClassList("capturing", false);
            }
            foreach (var kv in firstPersonBindButtons)
            {
                kv.Value.text = settings.GetFirstPersonBind(kv.Key).FormatDisplay();
                kv.Value.EnableInClassList("capturing", false);
            }
        }

        void SetNote(string text)
        {
            if (note == null) return;
            note.text = text ?? "";
            note.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void ResetCurrentTab()
        {
            suppressNextClickButton = null;
            StopCapture();
            settings.ResetTab(currentTab);
            if (currentTab == "graphics") settings.ApplyVideo(cam, applyResolution: !Application.isEditor);
            if (currentTab == "sound") settings.ApplyAudio();
            RebuildActiveTab();
            SetNote("");
        }

        void ResetAll()
        {
            suppressNextClickButton = null;
            StopCapture();
            settings.ResetToDefaults();
            settings.ApplyAudio();
            settings.ApplyVideo(cam, applyResolution: !Application.isEditor);
            RefreshResolutions();
            RebuildActiveTab();
            SetNote("");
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
        }
    }
}
