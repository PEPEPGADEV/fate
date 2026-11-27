using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Standalone-style 8-tab MOBA settings modal: Control, Keys (rich binds + per-slot cast modes),
    /// Camera, Selection &amp; Cursor, Graphics, Sound, Music (playlists &amp; custom tracks), and Interface.
    /// </summary>
    public sealed class SettingsMenu
    {
        sealed class TabSpec
        {
            public string Id;
            public string ButtonName;
            public string Title;
            public string Description;
        }

        enum CaptureKind { None, Slot, Action }

        static readonly TabSpec[] Tabs =
        {
            new TabSpec { Id = "control", ButtonName = "tab-control", Title = "Управление", Description = "каст, приказы, ПКМ" },
            new TabSpec { Id = "keys", ButtonName = "tab-keys", Title = "Клавиши", Description = "способности, камера, меню" },
            new TabSpec { Id = "camera", ButtonName = "tab-camera", Title = "Камера", Description = "высота, свободная камера, тряска" },
            new TabSpec { Id = "selection", ButtonName = "tab-selection", Title = "Выделение и курсор", Description = "подсветка, круги, полоски" },
            new TabSpec { Id = "graphics", ButtonName = "tab-graphics", Title = "Графика", Description = "окно, масштаб, сглаживание, тени" },
            new TabSpec { Id = "sound", ButtonName = "tab-sound", Title = "Звук", Description = "громкость, клики, фон" },
            new TabSpec { Id = "music", ButtonName = "tab-music", Title = "Музыка", Description = "плейлисты, свои треки, громкость" },
            new TabSpec { Id = "interface", ButtonName = "tab-interface", Title = "Интерфейс", Description = "масштаб, подсказки, FPS и пинг" },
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
        static readonly List<string> TextureQualityLabels = new List<string> { "Высокое", "Среднее", "Низкое" };
        static readonly List<string> AntiAliasingLabels = new List<string> { "Выкл", "FXAA", "SMAA", "MSAA 2×", "MSAA 4×", "MSAA 8×" };
        static readonly List<string> ShadowQualityLabels = new List<string> { "Выключены", "Низкие", "Высокие" };

        static readonly ActionBinding[] ActionOrder =
        {
            ActionBinding.AttackMove,
            ActionBinding.SwitchControl,
            ActionBinding.CameraCenter,
            ActionBinding.CameraToggle,
            ActionBinding.MatchMenu,
        };

        readonly GameSettings settings;
        readonly Camera cam;
        readonly VisualElement overlay, content;
        readonly ScrollView body;
        readonly Label tabTitle, note;
        readonly Dictionary<string, Button> tabButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        readonly List<(int width, int height)> resolutions = new List<(int, int)>();
        readonly Dictionary<int, Button> slotBindButtons = new Dictionary<int, Button>();
        readonly Dictionary<ActionBinding, Button> actionBindButtons = new Dictionary<ActionBinding, Button>();

        MusicPanelView musicPanel;
        string currentTab = "control";
        CaptureKind captureKind;
        int captureSlot;
        ActionBinding captureAction;
        Button captureButton;
        int captureStartFrame = -1;

        public bool IsOpen { get; private set; }
        public bool IsCapturingKey => captureKind != CaptureKind.None;
        public bool EditingText => IsOpen && currentTab == "music" && musicPanel != null && musicPanel.EditingText;

        public SettingsMenu(VisualElement root, GameSettings settings, Camera cam)
        {
            this.settings = settings;
            this.cam = cam;

            overlay = root.Q("settings-overlay");
            body = root.Q<ScrollView>("settings-body");
            content = root.Q("settings-content");
            tabTitle = root.Q<Label>("settings-tab-title");
            note = root.Q<Label>("settings-note");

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
                if (e.target == overlay && !IsCapturingKey)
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
            overlay.style.display = DisplayStyle.Flex;
        }

        public void Update()
        {
            if (!IsOpen) return;

            if (currentTab == "music")
                musicPanel?.Update();

            if (!IsCapturingKey || Time.frameCount == captureStartFrame) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                {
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
            content.Clear();
            slotBindButtons.Clear();
            actionBindButtons.Clear();

            switch (currentTab)
            {
                case "control": BuildControlTab(); break;
                case "keys": BuildKeysTab(); break;
                case "camera": BuildCameraTab(); break;
                case "selection": BuildSelectionTab(); break;
                case "graphics": BuildGraphicsTab(); break;
                case "sound": BuildSoundTab(); break;
                case "music": BuildMusicTab(); break;
                case "interface": BuildInterfaceTab(); break;
            }
        }

        void BuildControlTab()
        {
            int castIdx = Mathf.Max(0, Array.IndexOf(GlobalCastModes, settings.DefaultCastMode));
            AddChoiceRow(
                "Каст способностей",
                "Быстрый каст срабатывает сразу по курсору, без клика. По отпусканию — пока клавиша зажата, виден прицел.",
                GlobalCastLabels,
                castIdx,
                idx => settings.DefaultCastMode = GlobalCastModes[idx]);

            AddToggleRow(
                "Правый клик отменяет прицел без приказа идти",
                null,
                settings.RightClickCancelsAim,
                v => settings.RightClickCancelsAim = v);

            AddToggleRow(
                "Зажатая правая кнопка ведёт героя за курсором",
                null,
                settings.AutoRepeatRightMouse,
                v => settings.AutoRepeatRightMouse = v);
        }

        void BuildKeysTab()
        {
            var hint = new Label("ЛКМ по ячейке — назначить: любая клавиша, кнопка мыши или колесо, можно с Ctrl, Alt, Shift. ПКМ — снять. Esc — отмена.");
            hint.AddToClassList("keys-hint");
            content.Add(hint);

            var capSkills = new Label("СПОСОБНОСТИ");
            capSkills.AddToClassList("keys-caption");
            content.Add(capSkills);

            for (int i = 0; i < GameSettings.SlotCount; i++)
                content.Add(CreateSlotBindRow(i));

            var capActions = new Label("ПРИКАЗЫ И КАМЕРА");
            capActions.AddToClassList("keys-caption");
            content.Add(capActions);

            var grid = new VisualElement();
            grid.AddToClassList("keys-grid");
            for (int i = 0; i < ActionOrder.Length; i++)
            {
                var cell = new VisualElement();
                cell.AddToClassList("keys-cell");
                cell.Add(CreateActionBindRow(ActionOrder[i]));
                grid.Add(cell);
            }
            content.Add(grid);
        }

        VisualElement CreateSlotBindRow(int slot)
        {
            var card = new VisualElement();
            card.AddToClassList("settings-card");

            var texts = new VisualElement();
            texts.AddToClassList("settings-card-texts");
            var label = new Label(GameSettings.GetSlotLabel(slot));
            label.AddToClassList("settings-card-title");
            texts.Add(label);
            card.Add(texts);

            var controls = new VisualElement();
            controls.AddToClassList("keys-row-controls");

            var btn = CreateBindButton(
                settings.GetSlotBind(slot).FormatDisplay(),
                onLeft: () => StartSlotCapture(slot),
                onRight: () => ClearSlotBind(slot));
            slotBindButtons[slot] = btn;
            controls.Add(btn);

            int castIdx = Mathf.Max(0, Array.IndexOf(SlotCastModes, settings.GetRawSlotCastMode(slot)));
            var mode = new DropdownField(SlotCastLabels, castIdx);
            mode.AddToClassList("settings-dropdown");
            mode.AddToClassList("cast-dropdown");
            mode.RegisterValueChangedCallback(_ =>
            {
                if (mode.index >= 0 && mode.index < SlotCastModes.Length)
                {
                    GameAudioManager.PlayUiClick();
                    settings.SetCastMode(slot, SlotCastModes[mode.index]);
                }
            });
            controls.Add(mode);

            card.Add(controls);
            return card;
        }

        VisualElement CreateActionBindRow(ActionBinding action)
        {
            var card = new VisualElement();
            card.AddToClassList("settings-card");

            var texts = new VisualElement();
            texts.AddToClassList("settings-card-texts");
            var label = new Label(GameSettings.GetActionLabel(action));
            label.AddToClassList("settings-card-title");
            texts.Add(label);
            card.Add(texts);

            var btn = CreateBindButton(
                settings.GetActionBind(action).FormatDisplay(),
                onLeft: () => StartActionCapture(action),
                onRight: () => ClearActionBind(action));
            actionBindButtons[action] = btn;
            card.Add(btn);

            return card;
        }

        Button CreateBindButton(string text, Action onLeft, Action onRight)
        {
            var btn = new Button { text = text };
            btn.AddToClassList("bind-btn");
            btn.clicked += () =>
            {
                if (IsCapturingKey && captureButton != btn)
                {
                    StopCapture();
                    return;
                }
                GameAudioManager.PlayUiClick();
                onLeft();
            };
            btn.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 1 && !IsCapturingKey)
                {
                    e.StopPropagation();
                    GameAudioManager.PlayUiClick();
                    onRight();
                }
            });
            return btn;
        }

        void BuildCameraTab()
        {
            AddSliderRow("Высота / отдаление камеры, %", null,
                GameSettings.MinCameraDistance, GameSettings.MaxCameraDistance, 5,
                settings.CameraDistancePercent,
                v => $"{v}%",
                v => settings.CameraDistancePercent = v);

            AddToggleRow("Камера следует за героем",
                "Выключено — камера свободная: край экрана, стрелки, зажатое колесо. Клавиша «Камера на героя» возвращает её, пока зажата.",
                settings.CameraLock,
                v => settings.CameraLock = v);

            AddToggleRow("Колесо мыши меняет высоту камеры", null,
                settings.WheelCameraZoom,
                v => settings.WheelCameraZoom = v);

            AddToggleRow("Двигать камеру у края экрана", null,
                settings.EdgePan,
                v => settings.EdgePan = v);

            AddSliderRow("Ширина края экрана для сдвига, пикс.", null,
                GameSettings.MinEdgeWidth, GameSettings.MaxEdgeWidth, 2,
                settings.EdgePanWidth,
                v => $"{v}",
                v => settings.EdgePanWidth = v);

            AddSliderRow("Скорость свободной камеры", null,
                GameSettings.MinFreeCameraSpeed, GameSettings.MaxFreeCameraSpeed, 250,
                settings.FreeCameraSpeed,
                v => $"{v}",
                v => settings.FreeCameraSpeed = v);

            AddSliderRow("Плавность камеры, %", null,
                0, 100, 5,
                settings.CameraSmoothPercent,
                v => $"{v}%",
                v => settings.CameraSmoothPercent = v);

            AddToggleRow("Тряска экрана от эффектов", null,
                settings.CameraShake,
                v => settings.CameraShake = v);
        }

        void BuildSelectionTab()
        {
            AddToggleRow("Подсвечивать юнита под курсором", null,
                settings.HoverHighlight,
                v => settings.HoverHighlight = v);

            AddToggleRow("Круг дальности при наведении на способность", null,
                settings.RangeOnHover,
                v => settings.RangeOnHover = v);

            AddToggleRow("Круг дальности при прицеливании", null,
                settings.RangeOnAim,
                v => settings.RangeOnAim = v);

            AddToggleRow("Область действия под курсором при прицеливании", null,
                settings.AoeOnAim,
                v => settings.AoeOnAim = v);

            AddToggleRow("Кольцо под юнитами", null,
                settings.SelectionRings,
                v => settings.SelectionRings = v);

            AddSliderRow("Радиус захвата цели курсором, пикс.", null,
                GameSettings.MinPickRadius, GameSettings.MaxPickRadius, 5,
                settings.PickRadius,
                v => $"{v}",
                v => settings.PickRadius = v);

            AddToggleRow("Полоски здоровья над героями", null,
                settings.ShowHealthBars,
                v => settings.ShowHealthBars = v);

            AddToggleRow("Числа здоровья над полосками", null,
                settings.ShowBarNumbers,
                v => settings.ShowBarNumbers = v);

            AddToggleRow("Всплывающий урон и статусы боя", null,
                settings.ShowCombatText,
                v => settings.ShowCombatText = v);
        }

        void BuildGraphicsTab()
        {
            RefreshResolutions();

            int modeIdx = settings.DisplayMode switch
            {
                FullScreenMode.ExclusiveFullScreen => 0,
                FullScreenMode.Windowed => 2,
                _ => 1,
            };
            AddChoiceRow("Окно", null, DisplayModeLabels, modeIdx, idx =>
            {
                settings.DisplayMode = DisplayModes[idx];
                settings.ApplyVideo(cam, applyResolution: true);
            });

            var resLabels = new List<string>(resolutions.Count);
            foreach (var (w, h) in resolutions) resLabels.Add($"{w} × {h}");
            int targetW = settings.ResolutionWidth > 0 ? settings.ResolutionWidth : Screen.width;
            int targetH = settings.ResolutionHeight > 0 ? settings.ResolutionHeight : Screen.height;
            int resIdx = resolutions.FindIndex(r => r.width == targetW && r.height == targetH);
            if (resIdx < 0) resIdx = 0;
            AddChoiceRow("Разрешение", null, resLabels, resIdx, idx =>
            {
                if (idx < 0 || idx >= resolutions.Count) return;
                settings.ResolutionWidth = resolutions[idx].width;
                settings.ResolutionHeight = resolutions[idx].height;
                settings.ApplyVideo(cam, applyResolution: true);
            });

            AddToggleRow("Вертикальная синхронизация (VSync)", null, settings.VSync, v =>
            {
                settings.VSync = v;
                settings.ApplyVideo(cam, applyResolution: false);
            });

            var fpsChoices = new List<int> { 0 };
            for (int f = 30; f <= 360; f += 10)
            {
                if (f == 150) fpsChoices.Add(144);
                fpsChoices.Add(f);
            }
            var fpsLabels = new List<string>(fpsChoices.Count);
            foreach (int f in fpsChoices) fpsLabels.Add(f == 0 ? "Без ограничений" : f.ToString());
            int fpsIdx = Mathf.Max(0, fpsChoices.IndexOf(settings.FpsLimit));
            AddChoiceRow("Ограничение FPS", null, fpsLabels, fpsIdx, idx =>
            {
                settings.FpsLimit = fpsChoices[idx];
                settings.ApplyVideo(cam, applyResolution: false);
            });

            AddSliderRow("Масштаб рендера",
                "Мир рисуется в меньшем разрешении и растягивается. Интерфейс остаётся чётким.",
                GameSettings.MinRenderScale, GameSettings.MaxRenderScale, 5,
                settings.RenderScalePercent,
                v => $"{v / 100f:0.00}",
                v => { settings.RenderScalePercent = v; settings.ApplyVideo(cam, applyResolution: false); });

            AddChoiceRow("Качество текстур", null, TextureQualityLabels,
                Mathf.Clamp(settings.TextureQuality, 0, TextureQualityLabels.Count - 1),
                idx => { settings.TextureQuality = idx; settings.ApplyVideo(cam, applyResolution: false); });

            AddChoiceRow("Сглаживание", null, AntiAliasingLabels,
                Mathf.Clamp(settings.AntiAliasing, 0, AntiAliasingLabels.Count - 1),
                idx => { settings.AntiAliasing = idx; settings.ApplyVideo(cam, applyResolution: false); });

            AddChoiceRow("Тени", null, ShadowQualityLabels,
                Mathf.Clamp(settings.ShadowQuality, 0, ShadowQualityLabels.Count - 1),
                idx => { settings.ShadowQuality = idx; settings.ApplyVideo(cam, applyResolution: false); });

            AddToggleRow("Затенение углов (SSAO)",
                "Мягкие тени в стыках зданий и бордюров. Отключение заметно ускоряет слабые видеокарты.",
                settings.Ssao,
                v => { settings.Ssao = v; settings.ApplyVideo(cam, applyResolution: false); });

            AddToggleRow("Постобработка", null, settings.PostProcessing, v =>
            {
                settings.PostProcessing = v;
                settings.ApplyVideo(cam, applyResolution: false);
            });
        }

        void BuildSoundTab()
        {
            AddSliderRow("Общая громкость", null, 0, 100, 5, settings.MasterVolumePercent,
                v => $"{v}%",
                v => settings.MasterVolumePercent = v);

            AddSliderRow("Способности и эффекты", null, 0, 100, 5, settings.SfxVolumePercent,
                v => $"{v}%",
                v => settings.SfxVolumePercent = v);

            AddSliderRow("Музыка", null, 0, 100, 5, settings.MusicVolumePercent,
                v => $"{v}%",
                v => settings.MusicVolumePercent = v);

            AddSliderRow("Интерфейс", null, 0, 100, 5, settings.InterfaceVolumePercent,
                v => $"{v}%",
                v => settings.InterfaceVolumePercent = v);

            AddToggleRow("Щелчки кнопок", null, settings.UiClicksEnabled,
                v => settings.UiClicksEnabled = v);

            AddToggleRow("Воспроизводить звук в фоновом окне", null, settings.AudioInBackground,
                v => settings.AudioInBackground = v);
        }

        void BuildMusicTab()
        {
            AddToggleRow("Музыка в матче", null, settings.MusicEnabled,
                v => settings.MusicEnabled = v);

            AddToggleRow("Случайный порядок",
                "Выключено — дорожки плейлиста идут по порядку списка.",
                settings.MusicShuffle,
                v => settings.MusicShuffle = v);

            AddToggleRow("Повторять одну дорожку", null, settings.MusicRepeat,
                v => settings.MusicRepeat = v);

            AddSliderRow("Громкость музыки", null, 0, 100, 5, settings.MusicVolumePercent,
                v => $"{v}%",
                v => settings.MusicVolumePercent = v);

            musicPanel ??= new MusicPanelView();
            musicPanel.Attach();
            content.Add(musicPanel.Root);
        }

        void BuildInterfaceTab()
        {
            AddSliderRow("Масштаб интерфейса", null,
                GameSettings.MinUiScale, GameSettings.MaxUiScale, 5,
                settings.UiScalePercent,
                v => $"{v / 100f:0.00}",
                v => settings.UiScalePercent = v);

            AddToggleRow("Подсказки управления в углу экрана", null,
                settings.ShowControlsHint,
                v => settings.ShowControlsHint = v);

            AddToggleRow("Показывать FPS и сетевую задержку", null,
                settings.ShowPerformanceStats,
                v => settings.ShowPerformanceStats = v);
        }

        void AddToggleRow(string label, string hint, bool initial, Action<bool> setter)
        {
            var card = CreateCardWithTexts(label, hint);
            var toggle = new Toggle { value = initial };
            toggle.AddToClassList("settings-toggle");
            toggle.RegisterValueChangedCallback(e =>
            {
                GameAudioManager.PlayUiClick();
                setter(e.newValue);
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

        void AddChoiceRow(string label, string hint, List<string> choices, int selectedIndex, Action<int> onSelect)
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

        void StartActionCapture(ActionBinding action)
        {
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

        void StopCapture()
        {
            if (captureKind != CaptureKind.None && captureButton != null)
            {
                captureButton.text = captureKind == CaptureKind.Slot
                    ? settings.GetSlotBind(captureSlot).FormatDisplay()
                    : settings.GetActionBind(captureAction).FormatDisplay();
                captureButton.EnableInClassList("capturing", false);
            }
            captureKind = CaptureKind.None;
            captureButton = null;
        }

        void ApplyCapturedBind(InputBind bind)
        {
            string displaced = captureKind == CaptureKind.Slot
                ? settings.SetSlotBind(captureSlot, bind)
                : settings.SetActionBind(captureAction, bind);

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

        void ClearActionBind(ActionBinding action)
        {
            settings.SetActionBind(action, InputBind.Empty);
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
            foreach (var kv in actionBindButtons)
            {
                kv.Value.text = settings.GetActionBind(kv.Key).FormatDisplay();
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
            StopCapture();
            settings.ResetTab(currentTab);
            if (currentTab == "graphics") settings.ApplyVideo(cam, applyResolution: false);
            if (currentTab == "sound") settings.ApplyAudio();
            RebuildActiveTab();
            SetNote("");
        }

        void ResetAll()
        {
            StopCapture();
            settings.ResetToDefaults();
            settings.ApplyAudio();
            settings.ApplyVideo(cam, applyResolution: false);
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
