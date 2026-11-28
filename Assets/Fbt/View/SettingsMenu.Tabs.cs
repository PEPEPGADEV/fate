using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class SettingsMenu
    {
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

            var capItems = new Label("ПРЕДМЕТЫ");
            capItems.AddToClassList("keys-caption");
            content.Add(capItems);

            for (int i = 0; i < GameSettings.ItemSlotCount; i++)
                content.Add(CreateItemBindRow(i));

            var capActions = new Label("ПРИКАЗЫ И КАМЕРА");
            capActions.AddToClassList("keys-caption");
            content.Add(capActions);

            content.Add(CreateAttackMoveRow());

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

        VisualElement CreateItemBindRow(int slot)
        {
            var card = new VisualElement();
            card.AddToClassList("settings-card");

            var texts = new VisualElement();
            texts.AddToClassList("settings-card-texts");
            var label = new Label(GameSettings.GetItemSlotLabel(slot));
            label.AddToClassList("settings-card-title");
            texts.Add(label);
            card.Add(texts);

            var controls = new VisualElement();
            controls.AddToClassList("keys-row-controls");

            var btn = CreateBindButton(
                settings.GetItemBind(slot).FormatDisplay(),
                onLeft: () => StartItemCapture(slot),
                onRight: () => ClearItemBind(slot));
            itemBindButtons[slot] = btn;
            controls.Add(btn);

            int castIdx = Mathf.Max(0, Array.IndexOf(SlotCastModes, settings.GetRawItemCastMode(slot)));
            var mode = new DropdownField(SlotCastLabels, castIdx);
            mode.AddToClassList("settings-dropdown");
            mode.AddToClassList("cast-dropdown");
            mode.RegisterValueChangedCallback(_ =>
            {
                if (mode.index >= 0 && mode.index < SlotCastModes.Length)
                {
                    GameAudioManager.PlayUiClick();
                    settings.SetItemCastMode(slot, SlotCastModes[mode.index]);
                }
            });
            controls.Add(mode);

            card.Add(controls);
            return card;
        }

        VisualElement CreateAttackMoveRow()
        {
            var card = new VisualElement();
            card.AddToClassList("settings-card");

            var texts = new VisualElement();
            texts.AddToClassList("settings-card-texts");
            var label = new Label(GameSettings.GetActionLabel(ActionBinding.AttackMove));
            label.AddToClassList("settings-card-title");
            texts.Add(label);
            card.Add(texts);

            var controls = new VisualElement();
            controls.AddToClassList("keys-row-controls");

            var btn = CreateBindButton(
                settings.GetActionBind(ActionBinding.AttackMove).FormatDisplay(),
                onLeft: () => StartActionCapture(ActionBinding.AttackMove),
                onRight: () => ClearActionBind(ActionBinding.AttackMove));
            actionBindButtons[ActionBinding.AttackMove] = btn;
            controls.Add(btn);

            int castIdx = Mathf.Max(0, Array.IndexOf(SlotCastModes, settings.AttackMoveCastMode));
            var mode = new DropdownField(SlotCastLabels, castIdx);
            mode.AddToClassList("settings-dropdown");
            mode.AddToClassList("cast-dropdown");
            mode.RegisterValueChangedCallback(_ =>
            {
                if (mode.index >= 0 && mode.index < SlotCastModes.Length)
                {
                    GameAudioManager.PlayUiClick();
                    settings.AttackMoveCastMode = SlotCastModes[mode.index];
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
                if (suppressNextClickButton == btn)
                {
                    suppressNextClickButton = null;
                    return;
                }
                suppressNextClickButton = null;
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
            AddChoiceRow("Ограничение FPS",
                "Не активно при включённой вертикальной синхронизации (VSync).",
                fpsLabels, fpsIdx, idx =>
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

            AddChoiceRow("Сглаживание",
                "FXAA и SMAA требуют включённой постобработки; MSAA работает независимо.",
                AntiAliasingLabels,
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

    }
}
