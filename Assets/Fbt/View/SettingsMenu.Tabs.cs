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
                "Зарядка по удержанию клавиши",
                "Заряжаемые способности (Q Ли Шувеня, Q/W Лэй Хэна, T Икки с талантом) начинают зарядку при зажатии и срабатывают при отпускании клавиши (в режимах «Быстрый» и «Быстрый по отпусканию»).",
                settings.HoldChargeRelease,
                v => settings.HoldChargeRelease = v);

            AddToggleRow(
                "Правый клик отменяет прицел без приказа идти",
                null,
                settings.RightClickCancelsAim,
                v => settings.RightClickCancelsAim = v);

            AddToggleRow(
                "Отмена действий только клавишей остановки",
                "ПКМ и другие приказы не сбивают каст или прерываемый рывок — отменить их можно только кнопкой «Остановка (Stop)».",
                settings.CancelActionOnlyWithStop,
                v => settings.CancelActionOnlyWithStop = v);

            AddToggleRow(
                "Зажатая правая кнопка ведёт героя за курсором",
                null,
                settings.AutoRepeatRightMouse,
                v => settings.AutoRepeatRightMouse = v);
        }

        void BuildHeroesTab()
        {
            var hint = new Label("Особые клавиши и настройки управления для отдельных героев. Клавиши: ЛКМ — назначить (можно с Ctrl, Alt, Shift и кнопками мыши), ПКМ — снять, Esc — отмена. Режим от первого лица (Билли Кид) настраивается во вкладке «От 1-го лица».");
            hint.AddToClassList("keys-hint");
            content.Add(hint);

            AddHeroSectionHeader("БРУНО БУЧЧАРАТИ", "Hud/bruno_portrait");

            content.Add(CreateActionBindCard(
                ActionBinding.RemovePortal,
                "Удалить портал",
                "Мгновенно удаляет стоящий портал под курсором с любой дальности (нельзя применять, пока Бруно внутри портала)."));

            AddToggleRow(
                "Вход в порталы (F) через A-клик",
                "По умолчанию порталы на земле и стенах (F Бруно, включая союзные) активируются простым ПКМ. Включите, чтобы заходить в них только через приказ атаки (A-клик).",
                settings.GroundZoneInteractByAttackClick,
                v => settings.GroundZoneInteractByAttackClick = v);

            AddToggleRow(
                "Заезд на дорожку-молнию (W) через A-клик",
                "По умолчанию повторный заезд на дорожку-молнию W Бруно срабатывает по ПКМ. Включите, чтобы активировать её только через приказ атаки (A-клик) — настраивается отдельно от порталов.",
                settings.GroundTrackInteractByAttackClick,
                v => settings.GroundTrackInteractByAttackClick = v);

            AddHeroSectionHeader("РОХАН КИШИБЕ", "Hud/rohan_portrait");

            content.Add(CreateActionBindCard(
                ActionBinding.DrawStory,
                "Режим рисования («Написать историю»)",
                "Открывает режим рисования чернильными стенами и ластиком при изученном жёлтом таланте «Написать историю»."));

            AddToggleRow(
                "Не открывать книгу, если все 3 правила собраны",
                "Когда все 3 слота книги Heaven's Door (D) уже настроены, нажатие D мимо цели не будет открывать окно книги до раздачи новой тройки слов.",
                settings.LockCommandBookWhenFull,
                v => settings.LockCommandBookWhenFull = v);

            AddHeroSectionHeader("ЙОШИКАГЕ КИРА", "Hud/kira_portrait");

            content.Add(CreateActionBindCard(
                ActionBinding.SeveredHand,
                "Отрезать руку!",
                "Активирует побег по жёлтому таланту «Отрезать руку!» — 1 раз за раунд, срабатывает в том числе в обычном оглушении."));
        }

        void AddHeroSectionHeader(string title, string portraitPath)
        {
            var header = new VisualElement();
            header.AddToClassList("settings-hero-header");

            var portrait = new VisualElement { pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("settings-hero-portrait");
            var tex = HudAssets.LoadTexture(portraitPath);
            if (tex != null) portrait.style.backgroundImage = new StyleBackground(tex);
            header.Add(portrait);

            var label = new Label(title);
            label.AddToClassList("keys-caption");
            label.AddToClassList("settings-hero-caption");
            header.Add(label);

            content.Add(header);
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
            content.Add(CreateSelfCastRow());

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
            var row = CreateCastBindRow(
                GameSettings.GetSlotLabel(slot),
                settings.GetSlotBind(slot).FormatDisplay(),
                () => StartSlotCapture(slot),
                () => ClearSlotBind(slot),
                settings.GetRawSlotCastMode(slot),
                m => settings.SetCastMode(slot, m),
                out var btn);
            slotBindButtons[slot] = btn;
            return row;
        }

        VisualElement CreateItemBindRow(int slot)
        {
            var row = CreateCastBindRow(
                GameSettings.GetItemSlotLabel(slot),
                settings.GetItemBind(slot).FormatDisplay(),
                () => StartItemCapture(slot),
                () => ClearItemBind(slot),
                settings.GetRawItemCastMode(slot),
                m => settings.SetItemCastMode(slot, m),
                out var btn);
            itemBindButtons[slot] = btn;
            return row;
        }

        VisualElement CreateAttackMoveRow()
        {
            var row = CreateCastBindRow(
                GameSettings.GetActionLabel(ActionBinding.AttackMove),
                settings.GetActionBind(ActionBinding.AttackMove).FormatDisplay(),
                () => StartActionCapture(ActionBinding.AttackMove),
                () => ClearActionBind(ActionBinding.AttackMove),
                settings.AttackMoveCastMode,
                m => settings.AttackMoveCastMode = m,
                out var btn);
            actionBindButtons[ActionBinding.AttackMove] = btn;
            return row;
        }

        VisualElement CreateSelfCastRow() => CreateActionBindCard(
            ActionBinding.SelfCast,
            GameSettings.GetActionLabel(ActionBinding.SelfCast),
            "Удерживайте вместе с клавишей способности или предмета — мгновенно применяет на себя. Можно назначить Alt, Shift, Ctrl, любую клавишу или боковую кнопку мыши.");

        VisualElement CreateActionBindCard(ActionBinding action, string title, string hint)
        {
            var card = CreateCardWithTexts(title, hint);
            var btn = CreateBindButton(
                settings.GetActionBind(action).FormatDisplay(),
                onLeft: () => StartActionCapture(action),
                onRight: () => ClearActionBind(action));
            actionBindButtons[action] = btn;
            card.Add(btn);
            return card;
        }

        VisualElement CreateCastBindRow(
            string title, string bindText, Action onLeft, Action onRight,
            CastMode currentMode, Action<CastMode> onModeChanged, out Button bindBtn)
        {
            var card = CreateBindCard(title);
            var controls = new VisualElement();
            controls.AddToClassList("keys-row-controls");

            bindBtn = CreateBindButton(bindText, onLeft, onRight);
            controls.Add(bindBtn);

            int castIdx = Mathf.Max(0, Array.IndexOf(SlotCastModes, currentMode));
            var mode = new DropdownField(SlotCastLabels, castIdx);
            mode.AddToClassList("settings-dropdown");
            mode.AddToClassList("cast-dropdown");
            mode.RegisterValueChangedCallback(_ =>
            {
                if (mode.index >= 0 && mode.index < SlotCastModes.Length)
                {
                    GameAudioManager.PlayUiClick();
                    onModeChanged(SlotCastModes[mode.index]);
                }
            });
            controls.Add(mode);
            card.Add(controls);
            return card;
        }

        VisualElement CreateActionBindRow(ActionBinding action)
        {
            var card = CreateBindCard(GameSettings.GetActionLabel(action));
            var btn = CreateBindButton(
                settings.GetActionBind(action).FormatDisplay(),
                onLeft: () => StartActionCapture(action),
                onRight: () => ClearActionBind(action));
            actionBindButtons[action] = btn;
            card.Add(btn);
            return card;
        }

        static VisualElement CreateBindCard(string title)
        {
            var card = new VisualElement();
            card.AddToClassList("settings-card");
            var texts = new VisualElement();
            texts.AddToClassList("settings-card-texts");
            var label = new Label(title);
            label.AddToClassList("settings-card-title");
            texts.Add(label);
            card.Add(texts);
            return card;
        }

        Button CreateBindButton(string text, Action onLeft, Action onRight)
        {
            var btn = new Button { text = text };
            btn.AddToClassList("bind-btn");
            btn.clicked += () =>
            {
                if (suppressNextClickButton == btn || Time.frameCount == lastCaptureApplyFrame)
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
                if (e.button == 1 && !IsCapturingKey && Time.frameCount != lastCaptureApplyFrame)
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

            AddToggleRow("Полоски здоровья над героями", null,
                settings.ShowHealthBars,
                v => settings.ShowHealthBars = v);

            AddToggleRow("Числа здоровья над полосками", null,
                settings.ShowBarNumbers,
                v => settings.ShowBarNumbers = v);

            AddToggleRow("Всплывающий урон и статусы боя", null,
                settings.ShowCombatText,
                v => settings.ShowCombatText = v);

            BuildHealthBarColorSection();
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

            DropdownField presetDropdown = null;
            void SyncGraphicsPresetDropdown()
            {
                if (presetDropdown == null) return;
                int resolved = Mathf.Clamp(settings.ResolveGraphicsPreset(), 0, GraphicsPresetLabels.Count - 1);
                presetDropdown.SetValueWithoutNotify(GraphicsPresetLabels[resolved]);
            }

            presetDropdown = AddChoiceRow("Пресет графики",
                "Быстро настраивает тени, SSAO, сглаживание, постобработку и динамический свет эффектов.",
                GraphicsPresetLabels,
                Mathf.Clamp(settings.ResolveGraphicsPreset(), 0, GraphicsPresetLabels.Count - 1),
                idx =>
                {
                    if (idx >= 0 && idx <= 2)
                    {
                        settings.ApplyGraphicsPreset(idx);
                        settings.ApplyVideo(cam, applyResolution: false);
                        RebuildActiveTab();
                    }
                    else
                    {
                        SyncGraphicsPresetDropdown();
                    }
                });

            AddSliderRow("Масштаб рендера",
                "Мир рисуется в меньшем разрешении и растягивается. Интерфейс остаётся чётким.",
                GameSettings.MinRenderScale, GameSettings.MaxRenderScale, 5,
                settings.RenderScalePercent,
                v => $"{v / 100f:0.00}",
                v => { settings.RenderScalePercent = v; settings.ApplyVideo(cam, applyResolution: false); SyncGraphicsPresetDropdown(); });

            AddChoiceRow("Качество текстур", null, TextureQualityLabels,
                Mathf.Clamp(settings.TextureQuality, 0, TextureQualityLabels.Count - 1),
                idx => { settings.TextureQuality = idx; settings.ApplyVideo(cam, applyResolution: false); SyncGraphicsPresetDropdown(); });

            AddChoiceRow("Сглаживание",
                "FXAA и SMAA требуют включённой постобработки; MSAA работает независимо.",
                AntiAliasingLabels,
                Mathf.Clamp(settings.AntiAliasing, 0, AntiAliasingLabels.Count - 1),
                idx => { settings.AntiAliasing = idx; settings.ApplyVideo(cam, applyResolution: false); SyncGraphicsPresetDropdown(); });

            AddChoiceRow("Тени", null, ShadowQualityLabels,
                Mathf.Clamp(settings.ShadowQuality, 0, ShadowQualityLabels.Count - 1),
                idx => { settings.ShadowQuality = idx; settings.ApplyVideo(cam, applyResolution: false); SyncGraphicsPresetDropdown(); });

            AddToggleRow("Затенение углов (SSAO)",
                "Мягкие тени в стыках зданий и бордюров. Отключение заметно ускоряет слабые видеокарты.",
                settings.Ssao,
                v => { settings.Ssao = v; settings.ApplyVideo(cam, applyResolution: false); SyncGraphicsPresetDropdown(); });

            AddChoiceRow("Освещение эффектов",
                "Максимум динамических источников света от способностей (Forward+). Снижение убирает просадки FPS в массовых боях.",
                VfxLightingLabels,
                Mathf.Clamp(settings.VfxLightingQuality, 0, VfxLightingLabels.Count - 1),
                idx => { settings.VfxLightingQuality = idx; settings.ApplyVideo(cam, applyResolution: false); SyncGraphicsPresetDropdown(); });

            AddToggleRow("Постобработка", null, settings.PostProcessing, v =>
            {
                settings.PostProcessing = v;
                settings.ApplyVideo(cam, applyResolution: false);
                SyncGraphicsPresetDropdown();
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
            AddChoiceRow(
                "Стиль интерфейса",
                "Визуальное оформление рамок, шрифтов, шкал здоровья и меню: от фэнтези Святого Грааля до тактического стекла.",
                HudStyleEngine.ChoiceLabels,
                Mathf.Clamp((int)settings.UiStyle, 0, HudStyleEngine.ChoiceLabels.Count - 1),
                idx => settings.UiStyle = (HudVisualStyle)idx);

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

            AddToggleRow("Панель быстрой покупки (HUD)",
                "Полоса очереди быстрой покупки (Shift+ЛКМ / F5) над инвентарём. Автоматически скрыта в бою, пока очередь пуста.",
                settings.ShowShopQuickBuy,
                v =>
                {
                    settings.ShowShopQuickBuy = v;
                    if (v) settings.ShopQuickBuyCollapsed = false;
                });

            AddToggleRow("Закреплённые предметы (HUD)",
                "Постоянные слоты быстрого доступа (Ctrl+ЛКМ / F6–F8) над инвентарём.",
                settings.ShowShopPinned,
                v =>
                {
                    settings.ShowShopPinned = v;
                    if (v) settings.ShopQuickBuyCollapsed = false;
                });
        }

    }
}
