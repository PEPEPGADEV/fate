using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class SettingsMenu
    {
        static readonly (int Rgb, string Name)[] HealthBarColorPresets =
        {
            (0x2ECC5A, "Зелёный"),
            (0x8CE638, "Салатовый"),
            (0xF2CC38, "Жёлтый"),
            (0xFF8C2A, "Оранжевый"),
            (0xE63E48, "Красный"),
            (0xFF4D94, "Розовый"),
            (0xA45CFF, "Фиолетовый"),
            (0x3388F0, "Синий"),
            (0x28D4E6, "Бирюзовый"),
            (0xE6EEF8, "Белый"),
        };

        sealed class ColorSvPad : VisualElement
        {
            readonly Action<float, float> onChanged;
            float hue;
            float sat = 0.75f;
            float val = 0.85f;
            bool dragging;

            public ColorSvPad(Action<float, float> onChanged)
            {
                this.onChanged = onChanged;
                AddToClassList("hb-sv-pad");
                generateVisualContent += Draw;
                RegisterCallback<PointerDownEvent>(OnPointerDown);
                RegisterCallback<PointerMoveEvent>(OnPointerMove);
                RegisterCallback<PointerUpEvent>(OnPointerUp);
                RegisterCallback<PointerCaptureOutEvent>(_ => dragging = false);
            }

            public void SetHsv(float h, float s, float v)
            {
                hue = Mathf.Clamp01(h);
                sat = Mathf.Clamp01(s);
                val = Mathf.Clamp01(v);
                MarkDirtyRepaint();
            }

            void OnPointerDown(PointerDownEvent e)
            {
                if (e.button != 0) return;
                dragging = true;
                this.CapturePointer(e.pointerId);
                e.StopPropagation();
                UpdateFromLocal(e.localPosition);
            }

            void OnPointerMove(PointerMoveEvent e)
            {
                if (!dragging || !this.HasPointerCapture(e.pointerId)) return;
                e.StopPropagation();
                UpdateFromLocal(e.localPosition);
            }

            void OnPointerUp(PointerUpEvent e)
            {
                if (!dragging) return;
                dragging = false;
                if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
                e.StopPropagation();
            }

            void UpdateFromLocal(Vector2 localPos)
            {
                var rect = contentRect;
                if (rect.width <= 1f || rect.height <= 1f) return;
                sat = Mathf.Clamp01((localPos.x - rect.xMin) / rect.width);
                val = 1f - Mathf.Clamp01((localPos.y - rect.yMin) / rect.height);
                MarkDirtyRepaint();
                onChanged?.Invoke(sat, val);
            }

            void Draw(MeshGenerationContext ctx)
            {
                var rect = contentRect;
                if (rect.width <= 2f || rect.height <= 2f) return;

                var tl = new Vector2(rect.xMin, rect.yMin);
                var tr = new Vector2(rect.xMax, rect.yMin);
                var br = new Vector2(rect.xMax, rect.yMax);
                var bl = new Vector2(rect.xMin, rect.yMax);

                Color pureHue = Color.HSVToRGB(hue, 1f, 1f);
                ChamferFrame.DrawQuadGradient(ctx, tl, tr, br, bl, Color.white, pureHue, pureHue, Color.white);
                ChamferFrame.DrawQuadGradient(
                    ctx, tl, tr, br, bl,
                    new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f),
                    Color.black, Color.black);

                var center = new Vector2(rect.xMin + sat * rect.width, rect.yMin + (1f - val) * rect.height);
                var p = ctx.painter2D;
                p.strokeColor = new Color(0f, 0f, 0f, 0.90f);
                p.lineWidth = 2.6f;
                p.BeginPath();
                p.Arc(center, 6f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                p.Stroke();

                p.strokeColor = Color.white;
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.Arc(center, 5.2f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                p.Stroke();
            }
        }

        sealed class ColorHueStrip : VisualElement
        {
            static readonly Color[] Stops =
            {
                new Color(1f, 0f, 0f, 1f),
                new Color(1f, 1f, 0f, 1f),
                new Color(0f, 1f, 0f, 1f),
                new Color(0f, 1f, 1f, 1f),
                new Color(0f, 0f, 1f, 1f),
                new Color(1f, 0f, 1f, 1f),
                new Color(1f, 0f, 0f, 1f),
            };

            readonly Action<float> onChanged;
            float hue;
            bool dragging;

            public ColorHueStrip(Action<float> onChanged)
            {
                this.onChanged = onChanged;
                AddToClassList("hb-hue-strip");
                generateVisualContent += Draw;
                RegisterCallback<PointerDownEvent>(OnPointerDown);
                RegisterCallback<PointerMoveEvent>(OnPointerMove);
                RegisterCallback<PointerUpEvent>(OnPointerUp);
                RegisterCallback<PointerCaptureOutEvent>(_ => dragging = false);
            }

            public void SetHue(float h)
            {
                hue = Mathf.Clamp01(h);
                MarkDirtyRepaint();
            }

            void OnPointerDown(PointerDownEvent e)
            {
                if (e.button != 0) return;
                dragging = true;
                this.CapturePointer(e.pointerId);
                e.StopPropagation();
                UpdateFromLocal(e.localPosition);
            }

            void OnPointerMove(PointerMoveEvent e)
            {
                if (!dragging || !this.HasPointerCapture(e.pointerId)) return;
                e.StopPropagation();
                UpdateFromLocal(e.localPosition);
            }

            void OnPointerUp(PointerUpEvent e)
            {
                if (!dragging) return;
                dragging = false;
                if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
                e.StopPropagation();
            }

            void UpdateFromLocal(Vector2 localPos)
            {
                var rect = contentRect;
                if (rect.height <= 1f) return;
                hue = Mathf.Clamp((localPos.y - rect.yMin) / rect.height, 0f, 0.9999f);
                MarkDirtyRepaint();
                onChanged?.Invoke(hue);
            }

            void Draw(MeshGenerationContext ctx)
            {
                var rect = contentRect;
                if (rect.width <= 2f || rect.height <= 2f) return;

                float bandH = rect.height / 6f;
                for (int i = 0; i < 6; i++)
                {
                    float y0 = rect.yMin + i * bandH;
                    float y1 = i == 5 ? rect.yMax : y0 + bandH;
                    Color top = Stops[i];
                    Color bot = Stops[i + 1];
                    ChamferFrame.DrawQuadGradient(
                        ctx,
                        new Vector2(rect.xMin, y0),
                        new Vector2(rect.xMax, y0),
                        new Vector2(rect.xMax, y1),
                        new Vector2(rect.xMin, y1),
                        top, top, bot, bot);
                }

                float y = Mathf.Clamp(rect.yMin + hue * rect.height, rect.yMin + 2f, rect.yMax - 2f);
                GradientBar.FillSolidRect(ctx, new Rect(rect.xMin, y - 2.5f, rect.width, 5f), new Color(0f, 0f, 0f, 0.85f));
                GradientBar.FillSolidRect(ctx, new Rect(rect.xMin + 1f, y - 1.3f, rect.width - 2f, 2.6f), Color.white);
            }
        }

        sealed class HealthBarPreviewSlot
        {
            public HealthBarTeam Team;
            public VisualElement Track;
            public Label NameLabel;
            public GradientBar Bar;
        }

        sealed class HealthBarColorControl
        {
            public HealthBarTeam Team;
            public VisualElement Card;
            public VisualElement ControlsRow;
            public Label Subtitle;
            public Button ThemeButton;
            public readonly List<(int Rgb, Button Btn)> PresetButtons = new List<(int, Button)>();
            public Button CustomButton;
            public VisualElement CustomDot;
            public VisualElement Drawer;
            public ColorSvPad SvPad;
            public ColorHueStrip HueStrip;
            public VisualElement LargeSwatch;
            public TextField HexField;
            public bool Expanded;
            public float Hue;
            public float Sat = 0.75f;
            public float Val = 0.85f;
        }

        readonly List<HealthBarPreviewSlot> hbPreviewSlots = new List<HealthBarPreviewSlot>(3);
        readonly List<HealthBarColorControl> hbColorControls = new List<HealthBarColorControl>(3);

        void ClearHealthBarColorUi()
        {
            hbPreviewSlots.Clear();
            hbColorControls.Clear();
        }

        bool IsEditingHealthBarHex()
        {
            for (int i = 0; i < hbColorControls.Count; i++)
            {
                var field = hbColorControls[i].HexField;
                if (field != null && field.panel != null)
                {
                    var focused = field.panel.focusController.focusedElement as VisualElement;
                    if (focused != null && (focused == field || field.Contains(focused)))
                        return true;
                }
            }
            return false;
        }

        void CancelHealthBarHexEdit()
        {
            for (int i = 0; i < hbColorControls.Count; i++)
            {
                var ctrl = hbColorControls[i];
                var field = ctrl.HexField;
                if (field == null) continue;
                var focused = field.panel?.focusController.focusedElement as VisualElement;
                if (focused != null && (focused == field || field.Contains(focused)))
                {
                    SyncHexFieldToSettings(ctrl);
                    focused.Blur();
                }
            }
        }

        void BuildHealthBarColorSection()
        {
            var caption = new Label("ЦВЕТА ПОЛОСОК ЗДОРОВЬЯ");
            caption.AddToClassList("keys-caption");
            caption.AddToClassList("hb-section-caption");
            content.Add(caption);

            content.Add(CreateHealthBarPreviewCard());

            AddToggleRow(
                "Цвет полоски союзников как у себя",
                "Полоски здоровья союзных героев, мастеров и вардов окрашиваются в тот же цвет, что и у вашего героя.",
                settings.AllyHealthBarMatchesOwn,
                v =>
                {
                    settings.AllyHealthBarMatchesOwn = v;
                    RefreshAllHealthBarColorControls();
                });

            content.Add(CreateHealthBarColorCard(HealthBarTeam.Own, "Свой герой"));
            content.Add(CreateHealthBarColorCard(HealthBarTeam.Ally, "Союзники"));
            content.Add(CreateHealthBarColorCard(HealthBarTeam.Enemy, "Враги"));

            RefreshAllHealthBarColorControls();
        }

        VisualElement CreateHealthBarPreviewCard()
        {
            var card = new VisualElement();
            card.AddToClassList("settings-card");
            card.AddToClassList("hb-preview-card");

            card.Add(CreatePreviewItem(HealthBarTeam.Own, "Свой герой", "1850", 0.925f, 0.925f));
            card.Add(CreatePreviewItem(HealthBarTeam.Ally, "Союзник", "1420", 0.71f, 0.80f));
            card.Add(CreatePreviewItem(HealthBarTeam.Enemy, "Враг", "1180", 0.59f, 0.72f));
            return card;
        }

        VisualElement CreatePreviewItem(HealthBarTeam team, string nameText, string hpText, float frac, float trail)
        {
            var item = new VisualElement { pickingMode = PickingMode.Ignore };
            item.AddToClassList("hb-preview-item");

            var barRoot = new VisualElement { pickingMode = PickingMode.Ignore };
            barRoot.AddToClassList("hb-preview-bar");

            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.AddToClassList("world-bar-header");

            var nameLbl = new Label(nameText) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("unit-bar-name");
            var hpLbl = new Label(hpText) { pickingMode = PickingMode.Ignore };
            hpLbl.AddToClassList("unit-bar-hp");
            header.Add(nameLbl);
            header.Add(hpLbl);

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("world-hp-track");
            track.AddToClassList("hb-preview-track");
            var grad = new GradientBar();
            grad.SetHealthTicks(2000f);
            grad.SetFill(frac, trail);
            track.Add(grad);

            barRoot.Add(header);
            barRoot.Add(track);
            item.Add(barRoot);

            hbPreviewSlots.Add(new HealthBarPreviewSlot
            {
                Team = team,
                Track = track,
                NameLabel = nameLbl,
                Bar = grad,
            });
            return item;
        }

        VisualElement CreateHealthBarColorCard(HealthBarTeam team, string title)
        {
            var ctrl = new HealthBarColorControl { Team = team };

            var card = new VisualElement();
            card.AddToClassList("settings-card");
            card.AddToClassList("hb-color-card");
            ctrl.Card = card;

            var top = new VisualElement();
            top.AddToClassList("hb-color-top");

            var info = new VisualElement();
            info.AddToClassList("hb-color-info");
            var titleLbl = new Label(title);
            titleLbl.AddToClassList("settings-card-title");
            var subLbl = new Label();
            subLbl.AddToClassList("settings-card-hint");
            info.Add(titleLbl);
            info.Add(subLbl);
            ctrl.Subtitle = subLbl;

            var controls = new VisualElement();
            controls.AddToClassList("hb-color-controls");
            ctrl.ControlsRow = controls;

            var themeBtn = new Button { text = "Тема", tooltip = "Использовать цвет из текущей темы интерфейса", focusable = false };
            themeBtn.AddToClassList("hb-theme-btn");
            themeBtn.clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                settings.SetHealthBarColorRgb(team, GameSettings.ThemeDefaultColorRgb);
                SyncHsvFromColor(ctrl, ResolveDisplayedColorForControl(ctrl));
                RefreshAllHealthBarColorControls();
            };
            ctrl.ThemeButton = themeBtn;
            controls.Add(themeBtn);

            for (int i = 0; i < HealthBarColorPresets.Length; i++)
            {
                var preset = HealthBarColorPresets[i];
                var swBtn = new Button { text = "", tooltip = preset.Name, focusable = false };
                swBtn.AddToClassList("hb-swatch");
                swBtn.style.backgroundColor = HudTheme.Hex(preset.Rgb);
                int rgb = preset.Rgb;
                swBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    settings.SetHealthBarColorRgb(team, rgb);
                    SyncHsvFromColor(ctrl, HudTheme.Hex(rgb));
                    RefreshAllHealthBarColorControls();
                };
                ctrl.PresetButtons.Add((rgb, swBtn));
                controls.Add(swBtn);
            }

            var customBtn = new Button { text = "", tooltip = "Выбрать произвольный цвет (HSV / HEX)", focusable = false };
            customBtn.AddToClassList("hb-custom-btn");
            var customDot = new VisualElement { pickingMode = PickingMode.Ignore };
            customDot.AddToClassList("hb-custom-dot");
            var customLbl = new Label("Свой") { pickingMode = PickingMode.Ignore };
            customLbl.AddToClassList("hb-custom-lbl");
            customBtn.Add(customDot);
            customBtn.Add(customLbl);
            customBtn.clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                ToggleHealthBarColorDrawer(ctrl);
            };
            ctrl.CustomButton = customBtn;
            ctrl.CustomDot = customDot;
            controls.Add(customBtn);

            top.Add(info);
            top.Add(controls);
            card.Add(top);

            var drawer = new VisualElement();
            drawer.AddToClassList("hb-picker-drawer");
            drawer.style.display = DisplayStyle.None;
            ctrl.Drawer = drawer;

            ctrl.SvPad = new ColorSvPad((s, v) =>
            {
                ctrl.Sat = s;
                ctrl.Val = v;
                ApplyHsvFromPicker(ctrl);
            });
            ctrl.HueStrip = new ColorHueStrip(h =>
            {
                ctrl.Hue = h;
                ctrl.SvPad.SetHsv(ctrl.Hue, ctrl.Sat, ctrl.Val);
                ApplyHsvFromPicker(ctrl);
            });

            var side = new VisualElement();
            side.AddToClassList("hb-picker-side");

            var largeSwatch = new VisualElement { pickingMode = PickingMode.Ignore };
            largeSwatch.AddToClassList("hb-picker-swatch");
            ctrl.LargeSwatch = largeSwatch;
            side.Add(largeSwatch);

            var hexRow = new VisualElement();
            hexRow.AddToClassList("hb-hex-row");
            var hexLbl = new Label("HEX");
            hexLbl.AddToClassList("hb-hex-lbl");
            var hexField = new TextField { maxLength = 7 };
            hexField.AddToClassList("hb-hex-input");
            hexField.RegisterValueChangedCallback(e =>
            {
                if (GameSettings.TryParseHexRgb(e.newValue, out int parsed))
                {
                    if (settings.GetHealthBarColorRgb(team) != parsed)
                    {
                        settings.SetHealthBarColorRgb(team, parsed);
                        SyncHsvFromColor(ctrl, HudTheme.Hex(parsed));
                        RefreshAllHealthBarColorControls(skipHexFieldFor: ctrl);
                    }
                }
            });
            hexField.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    CommitOrRevertHexField(ctrl);
                    hexField.Blur();
                    e.StopPropagation();
                }
            });
            hexField.RegisterCallback<FocusOutEvent>(_ => CommitOrRevertHexField(ctrl));
            ctrl.HexField = hexField;
            hexRow.Add(hexLbl);
            hexRow.Add(hexField);
            side.Add(hexRow);

            var resetBtn = new Button { text = "Сбросить к теме" };
            resetBtn.AddToClassList("hb-reset-btn");
            resetBtn.clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                settings.SetHealthBarColorRgb(team, GameSettings.ThemeDefaultColorRgb);
                SyncHsvFromColor(ctrl, ResolveDisplayedColorForControl(ctrl));
                RefreshAllHealthBarColorControls();
            };
            side.Add(resetBtn);

            drawer.Add(ctrl.SvPad);
            drawer.Add(ctrl.HueStrip);
            drawer.Add(side);
            card.Add(drawer);

            SyncHsvFromColor(ctrl, ResolveDisplayedColorForControl(ctrl));
            hbColorControls.Add(ctrl);
            return card;
        }

        void ToggleHealthBarColorDrawer(HealthBarColorControl target)
        {
            bool nextOpen = !target.Expanded;
            for (int i = 0; i < hbColorControls.Count; i++)
            {
                var c = hbColorControls[i];
                bool open = c == target && nextOpen;
                c.Expanded = open;
                c.Drawer.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                c.CustomButton.EnableInClassList("open", open);
                if (open)
                {
                    SyncHsvFromColor(c, ResolveDisplayedColorForControl(c));
                    c.SvPad.SetHsv(c.Hue, c.Sat, c.Val);
                    c.HueStrip.SetHue(c.Hue);
                    SyncHexFieldToSettings(c);
                }
            }
        }

        void ApplyHsvFromPicker(HealthBarColorControl ctrl)
        {
            ctrl.HexField?.Blur();
            Color c = Color.HSVToRGB(ctrl.Hue, ctrl.Sat, ctrl.Val);
            int rgb = GameSettings.ColorToRgb(c);
            settings.SetHealthBarColorRgb(ctrl.Team, rgb);
            RefreshAllHealthBarColorControls();
        }

        void CommitOrRevertHexField(HealthBarColorControl ctrl)
        {
            if (ctrl.HexField == null) return;
            if (GameSettings.TryParseHexRgb(ctrl.HexField.value, out int parsed))
            {
                settings.SetHealthBarColorRgb(ctrl.Team, parsed);
                SyncHsvFromColor(ctrl, HudTheme.Hex(parsed));
                RefreshAllHealthBarColorControls();
            }
            else
            {
                SyncHexFieldToSettings(ctrl);
            }
        }

        Color ResolveDisplayedColorForControl(HealthBarColorControl ctrl)
        {
            ref readonly var spec = ref HudStyleEngine.Current;
            return settings.ResolveHealthBarColor(ctrl.Team, in spec, out _);
        }

        static void SyncHsvFromColor(HealthBarColorControl ctrl, Color color)
        {
            Color.RGBToHSV(color, out float nh, out float ns, out float nv);
            if (ns > 0.001f && nv > 0.001f) ctrl.Hue = nh;
            if (nv > 0.001f) ctrl.Sat = ns;
            ctrl.Val = nv;
        }

        void SyncHexFieldToSettings(HealthBarColorControl ctrl)
        {
            if (ctrl.HexField == null) return;
            Color display = ResolveDisplayedColorForControl(ctrl);
            string hex = GameSettings.FormatHexRgb(GameSettings.ColorToRgb(display));
            if (ctrl.HexField.value != hex)
                ctrl.HexField.SetValueWithoutNotify(hex);
        }

        void RefreshAllHealthBarColorControls(HealthBarColorControl skipHexFieldFor = null)
        {
            ref readonly var spec = ref HudStyleEngine.Current;

            for (int i = 0; i < hbPreviewSlots.Count; i++)
            {
                var slot = hbPreviewSlots[i];
                Color resolved = settings.ResolveHealthBarColor(slot.Team, in spec, out _);
                slot.Bar.SetColor(resolved, literal: true);

                Color nameColor = HudTheme.Lighten(resolved, 0.62f);
                nameColor.a = 1f;
                slot.NameLabel.style.color = nameColor;

                if (slot.Team == HealthBarTeam.Own)
                {
                    Color border = HudTheme.Lighten(resolved, 0.42f);
                    border.a = 0.78f;
                    HudChrome.BorderColor(slot.Track, border);
                }
                else
                {
                    HudChrome.BorderColor(slot.Track, new Color(0f, 0f, 0f, 0.92f));
                }
            }

            for (int i = 0; i < hbColorControls.Count; i++)
            {
                var ctrl = hbColorControls[i];
                bool lockedToOwn = ctrl.Team == HealthBarTeam.Ally && settings.AllyHealthBarMatchesOwn;
                if (lockedToOwn && ctrl.Expanded)
                {
                    ctrl.Expanded = false;
                    ctrl.Drawer.style.display = DisplayStyle.None;
                    ctrl.CustomButton.EnableInClassList("open", false);
                }

                ctrl.Card.EnableInClassList("hb-color-card-disabled", lockedToOwn);
                ctrl.ControlsRow.SetEnabled(!lockedToOwn);

                int rawRgb = settings.GetHealthBarColorRgb(ctrl.Team);
                Color resolved = settings.ResolveHealthBarColor(ctrl.Team, in spec, out _);
                int effectiveRgb = GameSettings.ColorToRgb(resolved);

                if (lockedToOwn)
                {
                    ctrl.Subtitle.text = $"Как у своего героя · {GameSettings.FormatHexRgb(effectiveRgb)}";
                }
                else if (rawRgb < 0)
                {
                    ctrl.Subtitle.text = $"По теме ({GameSettings.FormatHexRgb(effectiveRgb)})";
                }
                else
                {
                    ctrl.Subtitle.text = $"Свой цвет · {GameSettings.FormatHexRgb(rawRgb)}";
                }

                ctrl.ThemeButton.EnableInClassList("selected", !lockedToOwn && rawRgb < 0);

                bool matchesPreset = false;
                for (int p = 0; p < ctrl.PresetButtons.Count; p++)
                {
                    var (presetRgb, btn) = ctrl.PresetButtons[p];
                    bool sel = !lockedToOwn && rawRgb == presetRgb;
                    if (sel) matchesPreset = true;
                    btn.EnableInClassList("selected", sel);
                }

                ctrl.CustomDot.style.backgroundColor = resolved;
                ctrl.CustomButton.EnableInClassList("custom-active", !lockedToOwn && rawRgb >= 0 && !matchesPreset);
                ctrl.LargeSwatch.style.backgroundColor = resolved;

                ctrl.SvPad.SetHsv(ctrl.Hue, ctrl.Sat, ctrl.Val);
                ctrl.HueStrip.SetHue(ctrl.Hue);
                if (ctrl != skipHexFieldFor)
                    SyncHexFieldToSettings(ctrl);
            }
        }
    }
}
