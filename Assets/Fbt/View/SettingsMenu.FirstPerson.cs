using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class SettingsMenu
    {
        static readonly FirstPersonBinding[] FirstPersonMoveOrder =
        {
            FirstPersonBinding.MoveForward,
            FirstPersonBinding.MoveBack,
            FirstPersonBinding.MoveLeft,
            FirstPersonBinding.MoveRight,
            FirstPersonBinding.Jump,
        };

        static readonly FirstPersonBinding[] FirstPersonCombatOrder =
        {
            FirstPersonBinding.Fire,
            FirstPersonBinding.AltFire,
            FirstPersonBinding.Dash,
            FirstPersonBinding.Reload,
            FirstPersonBinding.Highnoon,
            FirstPersonBinding.Thunderer,
            FirstPersonBinding.Combo,
            FirstPersonBinding.SwitchWeapon,
            FirstPersonBinding.InspectWeapon,
            FirstPersonBinding.FreeCursor,
        };

        static readonly FirstPersonReticleStyle[] ReticleStyles =
        {
            FirstPersonReticleStyle.Dot,
            FirstPersonReticleStyle.Cross,
            FirstPersonReticleStyle.CrossDot,
            FirstPersonReticleStyle.CircleDot,
            FirstPersonReticleStyle.TShape,
            FirstPersonReticleStyle.None,
        };

        static readonly List<string> ReticleStyleLabels = new List<string>
        {
            "Точка",
            "Классический крестик",
            "Крестик с точкой",
            "Кольцо с точкой",
            "Т-образный",
            "Без прицела",
        };

        static readonly FirstPersonKnifeStyle[] KnifeStyles =
        {
            FirstPersonKnifeStyle.Butterfly,
            FirstPersonKnifeStyle.Karambit,
            FirstPersonKnifeStyle.M9Bayonet,
            FirstPersonKnifeStyle.Talon,
            FirstPersonKnifeStyle.Skeleton,
            FirstPersonKnifeStyle.Bowie,
            FirstPersonKnifeStyle.ShadowDaggers,
        };

        static readonly List<string> KnifeStyleLabels = new List<string>
        {
            "Нож-бабочка",
            "Керамбит",
            "Штык-нож M9",
            "Коготь",
            "Скелетный (Skeleton)",
            "Нож Боуи (Bowie)",
            "Тычковые ножи (Shadow Daggers)",
        };

        static readonly FirstPersonKnifeSkin[] KnifeSkins =
        {
            FirstPersonKnifeSkin.Vanilla,
            FirstPersonKnifeSkin.DopplerRuby,
            FirstPersonKnifeSkin.DopplerSapphire,
            FirstPersonKnifeSkin.GammaDoppler,
            FirstPersonKnifeSkin.CrimsonWeb,
            FirstPersonKnifeSkin.Lore,
            FirstPersonKnifeSkin.Fade,
            FirstPersonKnifeSkin.MarbleFade,
            FirstPersonKnifeSkin.TigerTooth,
        };

        static readonly List<string> KnifeSkinLabels = new List<string>
        {
            "Стандартный (Vanilla)",
            "Допплер Рубин (Doppler Ruby)",
            "Допплер Сапфир (Doppler Sapphire)",
            "Гамма-допплер (Gamma Doppler)",
            "Кровавая паутина (Crimson Web)",
            "История о драконе (Lore)",
            "Градиент (Fade)",
            "Мраморный градиент (Marble Fade)",
            "Зуб тигра (Tiger Tooth)",
        };

        static readonly FirstPersonGloveSkin[] GloveSkins =
        {
            FirstPersonGloveSkin.CrimsonWeave,
            FirstPersonGloveSkin.BlackTie,
            FirstPersonGloveSkin.KingSnake,
            FirstPersonGloveSkin.ImperialPlaid,
            FirstPersonGloveSkin.Vice,
            FirstPersonGloveSkin.EmeraldWeb,
            FirstPersonGloveSkin.Fade,
            FirstPersonGloveSkin.MotoSpearmint,
            FirstPersonGloveSkin.HandWrapsSlaughter,
        };

        static readonly List<string> GloveSkinLabels = new List<string>
        {
            "Driver Gloves | Crimson Weave",
            "Driver Gloves | Black Tie",
            "Driver Gloves | King Snake",
            "Driver Gloves | Imperial Plaid",
            "Sport Gloves | Vice",
            "Specialist Gloves | Emerald Web",
            "Specialist Gloves | Fade",
            "Moto Gloves | Spearmint",
            "Hand Wraps | Slaughter",
        };

        void BuildFirstPersonTab()
        {
            var hint = new Label("Отдельное управление для режима от первого лица (красный талант Билли Кида). Можно назначать ЛКМ, ПКМ, Shift, Alt и Ctrl — клавиши не конфликтуют с обычным управлением. ПКМ — снять, Esc — отмена.");
            hint.AddToClassList("keys-hint");
            content.Add(hint);

            var capMove = new Label("ДВИЖЕНИЕ");
            capMove.AddToClassList("keys-caption");
            content.Add(capMove);
            AddFirstPersonBindGrid(FirstPersonMoveOrder);

            var capCombat = new Label("СТРЕЛЬБА, СПОСОБНОСТИ И КУРСОР");
            capCombat.AddToClassList("keys-caption");
            content.Add(capCombat);
            AddFirstPersonBindGrid(FirstPersonCombatOrder);

            var itemsNote = new Label("Предметы (1–6), остановка, меню и переключение на Мастера используют клавиши из вкладки «Клавиши».");
            itemsNote.AddToClassList("keys-hint");
            content.Add(itemsNote);

            var capAim = new Label("КАМЕРА, ПРИЦЕЛ И СНАРЯЖЕНИЕ ОТ 1-ГО ЛИЦА");
            capAim.AddToClassList("keys-caption");
            content.Add(capAim);

            AddSliderRow(
                "Чувствительность мыши, %",
                "Скорость поворота камеры мышью в режиме от первого лица (красный талант и комбо G Билли Кида).",
                GameSettings.MinFirstPersonSensitivity, GameSettings.MaxFirstPersonSensitivity, 5,
                settings.FirstPersonSensitivityPercent,
                v => $"{v}%",
                v => settings.FirstPersonSensitivityPercent = v);

            AddToggleRow(
                "Звук прыжка от первого лица",
                "Выключите, чтобы убрать звуковой эффект прыжка в режиме от первого лица.",
                settings.FirstPersonJumpSound,
                v => settings.FirstPersonJumpSound = v);

            AddToggleRow(
                "Патроны и скорость у прицела",
                "Показывать запас патронов и текущую скорость прямо под прицелом вместо отдельной карточки справа.",
                settings.FirstPersonReticleTelemetry,
                v => settings.FirstPersonReticleTelemetry = v);

            AddToggleRow(
                "Управление Мастером от 1-го лица",
                "Оставляет камеру от первого лица при переключении на Мастера: Q/W, выстрел Кирицугу и Геракл Иллии бьют по прицелу, Alt + клавиша применяет на себя, а кошка Лен управляется через WASD и ЛКМ.",
                settings.FirstPersonMaster,
                v => settings.FirstPersonMaster = v);

            AddToggleRow(
                "Миникарта в левом нижнем углу",
                "Переносит миникарту в привычный левый нижний угол и сдвигает вертикальную панель героя и Мастера вверх.",
                settings.FirstPersonMinimapBottom,
                v => settings.FirstPersonMinimapBottom = v);

            AddFirstPersonReticleRow();
            var knifePreview = AddFirstPersonKnifeRow();
            AddFirstPersonKnifeSkinRow(knifePreview);
            AddFirstPersonGloveSkinRow();
        }

        void AddFirstPersonBindGrid(FirstPersonBinding[] order)
        {
            var grid = new VisualElement();
            grid.AddToClassList("keys-grid");
            for (int i = 0; i < order.Length; i++)
            {
                var binding = order[i];
                var cell = new VisualElement();
                cell.AddToClassList("keys-cell");
                var card = CreateBindCard(GameSettings.GetFirstPersonLabel(binding));
                var btn = CreateBindButton(
                    settings.GetFirstPersonBind(binding).FormatDisplay(),
                    onLeft: () => StartFirstPersonCapture(binding),
                    onRight: () => ClearFirstPersonBind(binding));
                firstPersonBindButtons[binding] = btn;
                card.Add(btn);
                cell.Add(card);
                grid.Add(cell);
            }
            content.Add(grid);
        }

        static VisualElement CreateFirstPersonPreviewBox()
        {
            var preview = new VisualElement { pickingMode = PickingMode.Ignore };
            preview.style.width = 46f;
            preview.style.height = 46f;
            preview.style.marginRight = 10f;
            preview.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 0.96f);
            preview.style.borderLeftWidth = preview.style.borderRightWidth =
                preview.style.borderTopWidth = preview.style.borderBottomWidth = 1.5f;
            preview.style.borderLeftColor = preview.style.borderRightColor =
                preview.style.borderTopColor = preview.style.borderBottomColor = new Color(0.24f, 0.56f, 1.00f, 0.72f);
            preview.style.borderTopLeftRadius = preview.style.borderTopRightRadius =
                preview.style.borderBottomLeftRadius = preview.style.borderBottomRightRadius = 4f;
            return preview;
        }

        void AddFirstPersonReticleRow()
        {
            var card = CreateCardWithTexts(
                "Вид прицела от первого лица",
                "Форма центрального перекрестия в режиме прицеливания (подсветка корпуса и золотой ромб головы сохраняются).");

            var rightWrap = new VisualElement();
            rightWrap.style.flexDirection = FlexDirection.Row;
            rightWrap.style.alignItems = Align.Center;

            var preview = CreateFirstPersonPreviewBox();
            preview.generateVisualContent += ctx =>
            {
                var r = preview.contentRect;
                if (r.width <= 1f || r.height <= 1f) return;
                var center = new Vector2(r.width * 0.5f, r.height * 0.5f);
                if (settings.FirstPersonReticle == FirstPersonReticleStyle.None)
                {
                    var p = ctx.painter2D;
                    p.lineWidth = 1.6f;
                    p.strokeColor = new Color(0.55f, 0.62f, 0.74f, 0.50f);
                    p.BeginPath();
                    p.Arc(center, 9f, 0f, 360f);
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(center + new Vector2(-7f, 7f));
                    p.LineTo(center + new Vector2(7f, -7f));
                    p.Stroke();
                    return;
                }
                FirstPersonAimOverlay.DrawReticleShape(
                    ctx.painter2D,
                    center,
                    settings.FirstPersonReticle,
                    new Color(0.98f, 0.99f, 1.00f, 1f),
                    scale: 1.05f);
            };
            rightWrap.Add(preview);

            int curIdx = Mathf.Max(0, Array.IndexOf(ReticleStyles, settings.FirstPersonReticle));
            var dd = new DropdownField(ReticleStyleLabels, curIdx);
            dd.AddToClassList("settings-dropdown");
            dd.RegisterValueChangedCallback(_ =>
            {
                if (dd.index >= 0 && dd.index < ReticleStyles.Length)
                {
                    GameAudioManager.PlayUiClick();
                    settings.FirstPersonReticle = ReticleStyles[dd.index];
                    preview.MarkDirtyRepaint();
                }
            });
            rightWrap.Add(dd);
            card.Add(rightWrap);
            content.Add(card);
        }

        VisualElement AddFirstPersonKnifeRow()
        {
            var card = CreateCardWithTexts(
                "Нож от первого лица",
                "Модель и анимация ножа при переключении оружия в режиме от первого лица (кручение и осмотр — клавишей осмотра).");

            var rightWrap = new VisualElement();
            rightWrap.style.flexDirection = FlexDirection.Row;
            rightWrap.style.alignItems = Align.Center;

            var preview = CreateFirstPersonPreviewBox();
            preview.generateVisualContent += ctx =>
            {
                var r = preview.contentRect;
                if (r.width <= 1f || r.height <= 1f) return;
                DrawKnifePreview(ctx.painter2D, r, settings.FirstPersonKnife, settings.FirstPersonKnifeSkin);
            };
            rightWrap.Add(preview);

            int curIdx = Mathf.Max(0, Array.IndexOf(KnifeStyles, settings.FirstPersonKnife));
            var dd = new DropdownField(KnifeStyleLabels, curIdx);
            dd.AddToClassList("settings-dropdown");
            dd.RegisterValueChangedCallback(_ =>
            {
                if (dd.index >= 0 && dd.index < KnifeStyles.Length)
                {
                    GameAudioManager.PlayUiClick();
                    settings.FirstPersonKnife = KnifeStyles[dd.index];
                    preview.MarkDirtyRepaint();
                }
            });
            rightWrap.Add(dd);
            card.Add(rightWrap);
            content.Add(card);
            return preview;
        }

        void AddFirstPersonKnifeSkinRow(VisualElement knifePreview)
        {
            var card = CreateCardWithTexts(
                "Раскраска ножа",
                "Текстура клинка для всех семи ножей от первого лица. Применяется мгновенно.");

            var rightWrap = new VisualElement();
            rightWrap.style.flexDirection = FlexDirection.Row;
            rightWrap.style.alignItems = Align.Center;

            var preview = CreateFirstPersonPreviewBox();
            preview.generateVisualContent += ctx =>
            {
                var r = preview.contentRect;
                if (r.width <= 1f || r.height <= 1f) return;
                DrawKnifeSkinPreview(ctx.painter2D, r, settings.FirstPersonKnifeSkin);
            };
            rightWrap.Add(preview);

            int curIdx = Mathf.Max(0, Array.IndexOf(KnifeSkins, settings.FirstPersonKnifeSkin));
            var dd = new DropdownField(KnifeSkinLabels, curIdx);
            dd.AddToClassList("settings-dropdown");
            dd.RegisterValueChangedCallback(_ =>
            {
                if (dd.index >= 0 && dd.index < KnifeSkins.Length)
                {
                    GameAudioManager.PlayUiClick();
                    settings.FirstPersonKnifeSkin = KnifeSkins[dd.index];
                    preview.MarkDirtyRepaint();
                    knifePreview?.MarkDirtyRepaint();
                }
            });
            rightWrap.Add(dd);
            card.Add(rightWrap);
            content.Add(card);
        }

        void AddFirstPersonGloveSkinRow()
        {
            var card = CreateCardWithTexts(
                "Перчатки от первого лица",
                "3D-модель и раскраска перчаток от первого лица для револьвера и всех ножей. Применяется мгновенно.");

            var rightWrap = new VisualElement();
            rightWrap.style.flexDirection = FlexDirection.Row;
            rightWrap.style.alignItems = Align.Center;

            var preview = CreateFirstPersonPreviewBox();
            preview.generateVisualContent += ctx =>
            {
                var r = preview.contentRect;
                if (r.width <= 1f || r.height <= 1f) return;
                DrawGloveSkinPreview(ctx.painter2D, r, settings.FirstPersonGloveSkin);
            };
            rightWrap.Add(preview);

            int curIdx = Mathf.Max(0, Array.IndexOf(GloveSkins, settings.FirstPersonGloveSkin));
            var dd = new DropdownField(GloveSkinLabels, curIdx);
            dd.AddToClassList("settings-dropdown");
            dd.RegisterValueChangedCallback(_ =>
            {
                if (dd.index >= 0 && dd.index < GloveSkins.Length)
                {
                    GameAudioManager.PlayUiClick();
                    settings.FirstPersonGloveSkin = GloveSkins[dd.index];
                    preview.MarkDirtyRepaint();
                }
            });
            rightWrap.Add(dd);
            card.Add(rightWrap);
            content.Add(card);
        }

        static void ResolveKnifeSkinPalette(FirstPersonKnifeSkin skin, out Color primary, out Color edge, out Color secondary)
        {
            switch (skin)
            {
                case FirstPersonKnifeSkin.DopplerRuby:
                    primary = new Color(0.86f, 0.10f, 0.24f, 1f);
                    edge = new Color(1.00f, 0.56f, 0.66f, 1f);
                    secondary = new Color(0.42f, 0.02f, 0.10f, 1f);
                    return;
                case FirstPersonKnifeSkin.DopplerSapphire:
                    primary = new Color(0.14f, 0.36f, 0.96f, 1f);
                    edge = new Color(0.60f, 0.82f, 1.00f, 1f);
                    secondary = new Color(0.05f, 0.14f, 0.52f, 1f);
                    return;
                case FirstPersonKnifeSkin.GammaDoppler:
                    primary = new Color(0.08f, 0.84f, 0.50f, 1f);
                    edge = new Color(0.62f, 1.00f, 0.82f, 1f);
                    secondary = new Color(0.02f, 0.36f, 0.24f, 1f);
                    return;
                case FirstPersonKnifeSkin.CrimsonWeb:
                    primary = new Color(0.76f, 0.08f, 0.10f, 1f);
                    edge = new Color(0.96f, 0.34f, 0.34f, 1f);
                    secondary = new Color(0.14f, 0.02f, 0.03f, 1f);
                    return;
                case FirstPersonKnifeSkin.Lore:
                    primary = new Color(0.90f, 0.72f, 0.22f, 1f);
                    edge = new Color(1.00f, 0.92f, 0.58f, 1f);
                    secondary = new Color(0.46f, 0.34f, 0.08f, 1f);
                    return;
                case FirstPersonKnifeSkin.Fade:
                    primary = new Color(0.96f, 0.36f, 0.64f, 1f);
                    edge = new Color(1.00f, 0.84f, 0.36f, 1f);
                    secondary = new Color(0.46f, 0.24f, 0.86f, 1f);
                    return;
                case FirstPersonKnifeSkin.MarbleFade:
                    primary = new Color(0.94f, 0.24f, 0.26f, 1f);
                    edge = new Color(0.98f, 0.84f, 0.20f, 1f);
                    secondary = new Color(0.16f, 0.42f, 0.94f, 1f);
                    return;
                case FirstPersonKnifeSkin.TigerTooth:
                    primary = new Color(0.96f, 0.72f, 0.12f, 1f);
                    edge = new Color(1.00f, 0.92f, 0.50f, 1f);
                    secondary = new Color(0.28f, 0.14f, 0.03f, 1f);
                    return;
                default:
                    primary = new Color(0.84f, 0.90f, 0.98f, 0.98f);
                    edge = new Color(1.00f, 1.00f, 1.00f, 0.95f);
                    secondary = new Color(0.46f, 0.56f, 0.70f, 0.85f);
                    return;
            }
        }

        static void DrawKnifeSkinPreview(Painter2D p, Rect r, FirstPersonKnifeSkin skin)
        {
            Vector2 Pt(float x, float y) => new Vector2(r.x + x * r.width, r.y + y * r.height);
            ResolveKnifeSkinPalette(skin, out var primary, out var edge, out var secondary);

            // Base metallic sheen card.
            p.fillColor = secondary;
            p.BeginPath();
            p.MoveTo(Pt(0.08f, 0.08f));
            p.LineTo(Pt(0.92f, 0.08f));
            p.LineTo(Pt(0.92f, 0.92f));
            p.LineTo(Pt(0.08f, 0.92f));
            p.ClosePath();
            p.Fill();

            // Diagonal mid finish band.
            p.fillColor = primary;
            p.BeginPath();
            p.MoveTo(Pt(0.08f, 0.62f));
            p.LineTo(Pt(0.62f, 0.08f));
            p.LineTo(Pt(0.92f, 0.08f));
            p.LineTo(Pt(0.92f, 0.46f));
            p.LineTo(Pt(0.46f, 0.92f));
            p.LineTo(Pt(0.08f, 0.92f));
            p.ClosePath();
            p.Fill();

            // Top specular / third gradient band.
            p.fillColor = edge;
            p.BeginPath();
            p.MoveTo(Pt(0.54f, 0.92f));
            p.LineTo(Pt(0.92f, 0.54f));
            p.LineTo(Pt(0.92f, 0.92f));
            p.ClosePath();
            p.Fill();

            // Signature pattern overlay per CS2 skin family.
            if (skin == FirstPersonKnifeSkin.CrimsonWeb)
            {
                p.strokeColor = new Color(0.06f, 0.01f, 0.02f, 0.92f);
                p.lineWidth = 1.25f;
                var hub = Pt(0.46f, 0.48f);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * (Mathf.PI / 3f) + 0.25f;
                    p.BeginPath();
                    p.MoveTo(hub);
                    p.LineTo(Pt(0.46f + Mathf.Cos(a) * 0.42f, 0.48f + Mathf.Sin(a) * 0.42f));
                    p.Stroke();
                }
                p.BeginPath();
                p.Arc(hub, Mathf.Min(r.width, r.height) * 0.20f, 0f, 360f);
                p.Stroke();
            }
            else if (skin == FirstPersonKnifeSkin.TigerTooth)
            {
                p.strokeColor = new Color(0.24f, 0.11f, 0.02f, 0.90f);
                p.lineWidth = 2.1f;
                for (int i = 0; i < 4; i++)
                {
                    float o = 0.16f + i * 0.20f;
                    p.BeginPath();
                    p.MoveTo(Pt(o, 0.12f));
                    p.QuadraticCurveTo(Pt(o + 0.06f, 0.50f), Pt(o - 0.04f, 0.88f));
                    p.Stroke();
                }
            }
            else if (skin == FirstPersonKnifeSkin.Lore)
            {
                p.strokeColor = new Color(0.36f, 0.24f, 0.04f, 0.90f);
                p.lineWidth = 1.35f;
                p.BeginPath();
                p.MoveTo(Pt(0.50f, 0.18f));
                p.LineTo(Pt(0.80f, 0.50f));
                p.LineTo(Pt(0.50f, 0.82f));
                p.LineTo(Pt(0.20f, 0.50f));
                p.ClosePath();
                p.Stroke();
            }
            else
            {
                p.strokeColor = new Color(1f, 1f, 1f, 0.42f);
                p.lineWidth = 1.4f;
                p.BeginPath();
                p.MoveTo(Pt(0.18f, 0.80f));
                p.QuadraticCurveTo(Pt(0.48f, 0.44f), Pt(0.82f, 0.20f));
                p.Stroke();
            }
        }

        static void DrawGloveSkinPreview(Painter2D p, Rect r, FirstPersonGloveSkin skin)
        {
            Vector2 Pt(float x, float y) => new Vector2(r.x + x * r.width, r.y + y * r.height);
            Color body, accent, trim;
            switch (skin)
            {
                case FirstPersonGloveSkin.BlackTie:
                    body = new Color(0.12f, 0.13f, 0.16f, 1f);
                    accent = new Color(0.94f, 0.95f, 0.97f, 1f);
                    trim = new Color(0.62f, 0.66f, 0.72f, 1f);
                    break;
                case FirstPersonGloveSkin.KingSnake:
                    body = new Color(0.92f, 0.91f, 0.88f, 1f);
                    accent = new Color(0.76f, 0.74f, 0.70f, 1f);
                    trim = new Color(0.34f, 0.34f, 0.36f, 1f);
                    break;
                case FirstPersonGloveSkin.ImperialPlaid:
                    body = new Color(0.34f, 0.16f, 0.54f, 1f);
                    accent = new Color(0.60f, 0.36f, 0.86f, 1f);
                    trim = new Color(0.16f, 0.08f, 0.26f, 1f);
                    break;
                case FirstPersonGloveSkin.Vice:
                    body = new Color(0.96f, 0.28f, 0.68f, 1f);
                    accent = new Color(0.16f, 0.88f, 0.96f, 1f);
                    trim = new Color(1.00f, 0.86f, 0.94f, 1f);
                    break;
                case FirstPersonGloveSkin.EmeraldWeb:
                    body = new Color(0.10f, 0.15f, 0.13f, 1f);
                    accent = new Color(0.10f, 0.82f, 0.44f, 1f);
                    trim = new Color(0.56f, 1.00f, 0.76f, 1f);
                    break;
                case FirstPersonGloveSkin.Fade:
                    body = new Color(0.92f, 0.34f, 0.62f, 1f);
                    accent = new Color(0.98f, 0.80f, 0.30f, 1f);
                    trim = new Color(0.46f, 0.26f, 0.86f, 1f);
                    break;
                case FirstPersonGloveSkin.MotoSpearmint:
                    body = new Color(0.93f, 0.95f, 0.94f, 1f);
                    accent = new Color(0.28f, 0.90f, 0.74f, 1f);
                    trim = new Color(0.18f, 0.24f, 0.24f, 1f);
                    break;
                case FirstPersonGloveSkin.HandWrapsSlaughter:
                    body = new Color(0.76f, 0.12f, 0.16f, 1f);
                    accent = new Color(0.20f, 0.04f, 0.06f, 1f);
                    trim = new Color(0.92f, 0.42f, 0.40f, 1f);
                    break;
                default: // CrimsonWeave
                    body = new Color(0.14f, 0.13f, 0.15f, 1f);
                    accent = new Color(0.84f, 0.14f, 0.18f, 1f);
                    trim = new Color(0.96f, 0.42f, 0.42f, 1f);
                    break;
            }

            if (skin == FirstPersonGloveSkin.HandWrapsSlaughter)
            {
                // Hand Wraps: bare skin fingertips + thumb tip emerging from crimson/black cloth wrap bands.
                p.fillColor = new Color(0.86f, 0.66f, 0.54f, 1f);
                p.strokeColor = new Color(0.54f, 0.36f, 0.28f, 0.95f);
                p.lineWidth = 0.9f;
                TraceGloveHandPath(p, r);
                p.Fill();
                p.Stroke();

                // Wrapped cloth palm & wrist covering knuckles down to cuff (leaving upper fingers bare).
                p.fillColor = body;
                p.strokeColor = trim;
                p.lineWidth = 1.0f;
                p.BeginPath();
                p.MoveTo(Pt(0.29f, 0.88f)); p.LineTo(Pt(0.28f, 0.56f)); p.LineTo(Pt(0.23f, 0.49f));
                p.LineTo(Pt(0.31f, 0.42f)); p.LineTo(Pt(0.78f, 0.42f)); p.LineTo(Pt(0.76f, 0.64f)); p.LineTo(Pt(0.72f, 0.88f));
                p.ClosePath();
                p.Fill();
                p.Stroke();

                p.strokeColor = accent;
                p.lineWidth = 2.0f;
                p.BeginPath();
                p.MoveTo(Pt(0.30f, 0.47f)); p.LineTo(Pt(0.76f, 0.56f));
                p.MoveTo(Pt(0.76f, 0.48f)); p.LineTo(Pt(0.29f, 0.63f));
                p.MoveTo(Pt(0.30f, 0.68f)); p.LineTo(Pt(0.74f, 0.74f));
                p.MoveTo(Pt(0.30f, 0.79f)); p.LineTo(Pt(0.72f, 0.84f));
                p.Stroke();
                return;
            }

            // Stylized tactical glove silhouette (cuff + palm + thumb + 4 fingers).
            p.fillColor = body;
            p.strokeColor = trim;
            p.lineWidth = 1.1f;
            TraceGloveHandPath(p, r);
            p.Fill();
            p.Stroke();

            if (skin == FirstPersonGloveSkin.MotoSpearmint)
            {
                // Armored Moto carbon knuckle blocks + spearmint racing stripe & cuff.
                p.fillColor = trim;
                for (int k = 0; k < 4; k++)
                {
                    float x0 = 0.32f + k * 0.115f;
                    DrawPreviewQuad(p, Pt(x0, 0.41f), Pt(x0 + 0.095f, 0.41f), Pt(x0 + 0.088f, 0.54f), Pt(x0 + 0.006f, 0.54f));
                }
                p.fillColor = accent;
                DrawPreviewQuad(p, Pt(0.31f, 0.58f), Pt(0.75f, 0.58f), Pt(0.74f, 0.66f), Pt(0.30f, 0.66f));
                DrawPreviewQuad(p, Pt(0.31f, 0.74f), Pt(0.72f, 0.74f), Pt(0.71f, 0.84f), Pt(0.31f, 0.84f));
                return;
            }

            p.fillColor = accent;
            DrawPreviewQuad(p, Pt(0.32f, 0.44f), Pt(0.76f, 0.44f), Pt(0.74f, 0.56f), Pt(0.30f, 0.56f));
            DrawPreviewQuad(p, Pt(0.31f, 0.74f), Pt(0.72f, 0.74f), Pt(0.71f, 0.84f), Pt(0.31f, 0.84f));
        }

        static void TraceGloveHandPath(Painter2D p, Rect r)
        {
            Vector2 Pt(float x, float y) => new Vector2(r.x + x * r.width, r.y + y * r.height);
            p.BeginPath();
            p.MoveTo(Pt(0.30f, 0.88f)); p.LineTo(Pt(0.28f, 0.62f)); p.LineTo(Pt(0.16f, 0.49f));
            p.LineTo(Pt(0.22f, 0.40f)); p.LineTo(Pt(0.32f, 0.46f)); p.LineTo(Pt(0.32f, 0.18f));
            p.LineTo(Pt(0.42f, 0.16f)); p.LineTo(Pt(0.44f, 0.36f)); p.LineTo(Pt(0.47f, 0.13f));
            p.LineTo(Pt(0.57f, 0.13f)); p.LineTo(Pt(0.58f, 0.35f)); p.LineTo(Pt(0.62f, 0.16f));
            p.LineTo(Pt(0.71f, 0.18f)); p.LineTo(Pt(0.71f, 0.39f)); p.LineTo(Pt(0.76f, 0.25f));
            p.LineTo(Pt(0.84f, 0.29f)); p.LineTo(Pt(0.76f, 0.64f)); p.LineTo(Pt(0.72f, 0.88f));
            p.ClosePath();
        }

        static void DrawPreviewQuad(Painter2D p, Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool stroke = false)
        {
            p.BeginPath();
            p.MoveTo(a); p.LineTo(b); p.LineTo(c); p.LineTo(d);
            p.ClosePath();
            p.Fill();
            if (stroke) p.Stroke();
        }

        static void DrawKnifePreview(Painter2D p, Rect r, FirstPersonKnifeStyle style, FirstPersonKnifeSkin skin)
        {
            Vector2 Pt(float x, float y) => new Vector2(r.x + x * r.width, r.y + y * r.height);
            float s = Mathf.Min(r.width, r.height);

            var bgCut = new Color(0.06f, 0.08f, 0.12f, 1f);
            ResolveKnifeSkinPalette(skin, out var bladeFill, out var bladeEdge, out var bladeShade);
            var handleFill = new Color(0.30f, 0.37f, 0.48f, 0.98f);
            var handleRim = new Color(0.64f, 0.75f, 0.90f, 0.82f);
            var ivoryFill = new Color(0.92f, 0.86f, 0.73f, 0.98f);
            var rivetCol = new Color(0.24f, 0.28f, 0.36f, 0.95f);

            switch (style)
            {
                case FirstPersonKnifeStyle.Butterfly:
                {
                    p.fillColor = bladeFill;
                    p.BeginPath();
                    p.MoveTo(Pt(0.44f, 0.48f));
                    p.LineTo(Pt(0.73f, 0.18f));
                    p.LineTo(Pt(0.88f, 0.12f));
                    p.LineTo(Pt(0.79f, 0.30f));
                    p.LineTo(Pt(0.52f, 0.55f));
                    p.ClosePath();
                    p.Fill();

                    p.lineWidth = 1.0f;
                    p.strokeColor = bladeShade;
                    p.BeginPath();
                    p.MoveTo(Pt(0.51f, 0.49f));
                    p.LineTo(Pt(0.79f, 0.21f));
                    p.Stroke();

                    p.strokeColor = bladeEdge;
                    p.BeginPath();
                    p.MoveTo(Pt(0.53f, 0.54f));
                    p.LineTo(Pt(0.79f, 0.30f));
                    p.LineTo(Pt(0.87f, 0.13f));
                    p.Stroke();

                    p.fillColor = handleFill;
                    p.strokeColor = handleRim;
                    p.lineWidth = 0.9f;
                    p.BeginPath();
                    p.MoveTo(Pt(0.45f, 0.44f));
                    p.LineTo(Pt(0.12f, 0.56f));
                    p.LineTo(Pt(0.15f, 0.65f));
                    p.LineTo(Pt(0.47f, 0.52f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    p.BeginPath();
                    p.MoveTo(Pt(0.48f, 0.52f));
                    p.LineTo(Pt(0.24f, 0.80f));
                    p.LineTo(Pt(0.32f, 0.87f));
                    p.LineTo(Pt(0.55f, 0.56f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    p.fillColor = bgCut;
                    DrawPreviewDot(p, Pt(0.22f, 0.58f), 0.024f * s);
                    DrawPreviewDot(p, Pt(0.33f, 0.53f), 0.024f * s);
                    DrawPreviewDot(p, Pt(0.34f, 0.76f), 0.024f * s);
                    DrawPreviewDot(p, Pt(0.42f, 0.65f), 0.024f * s);

                    p.fillColor = bladeEdge;
                    DrawPreviewDot(p, Pt(0.45f, 0.48f), 0.024f * s);
                    DrawPreviewDot(p, Pt(0.50f, 0.54f), 0.024f * s);
                    break;
                }

                case FirstPersonKnifeStyle.Karambit:
                {
                    p.fillColor = bladeFill;
                    p.BeginPath();
                    p.MoveTo(Pt(0.44f, 0.27f));
                    p.QuadraticCurveTo(Pt(0.79f, 0.14f), Pt(0.86f, 0.64f));
                    p.QuadraticCurveTo(Pt(0.67f, 0.35f), Pt(0.48f, 0.37f));
                    p.ClosePath();
                    p.Fill();

                    p.lineWidth = 1.1f;
                    p.strokeColor = bladeEdge;
                    p.BeginPath();
                    p.MoveTo(Pt(0.49f, 0.37f));
                    p.QuadraticCurveTo(Pt(0.67f, 0.35f), Pt(0.85f, 0.63f));
                    p.Stroke();

                    p.fillColor = handleFill;
                    p.strokeColor = handleRim;
                    p.lineWidth = 0.9f;
                    p.BeginPath();
                    p.MoveTo(Pt(0.21f, 0.65f));
                    p.QuadraticCurveTo(Pt(0.24f, 0.41f), Pt(0.44f, 0.27f));
                    p.LineTo(Pt(0.49f, 0.37f));
                    p.LineTo(Pt(0.41f, 0.44f));
                    p.LineTo(Pt(0.39f, 0.50f));
                    p.LineTo(Pt(0.33f, 0.57f));
                    p.LineTo(Pt(0.29f, 0.69f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    var ringC = Pt(0.21f, 0.74f);
                    p.fillColor = handleFill;
                    p.strokeColor = handleRim;
                    p.lineWidth = 1.0f;
                    p.BeginPath();
                    p.Arc(ringC, 0.115f * s, 0f, 360f);
                    p.Fill();
                    p.Stroke();

                    p.fillColor = bgCut;
                    DrawPreviewDot(p, ringC, 0.062f * s);

                    p.fillColor = bladeEdge;
                    DrawPreviewDot(p, Pt(0.44f, 0.33f), 0.022f * s);
                    break;
                }

                case FirstPersonKnifeStyle.M9Bayonet:
                {
                    Vector2 M9(float along, float across) => Pt(
                        0.45f + along * 0.7071f - across * 0.7071f,
                        0.55f - along * 0.7071f - across * 0.7071f);

                    p.fillColor = bladeFill;
                    p.BeginPath();
                    p.MoveTo(M9(0.02f, -0.07f));
                    p.LineTo(M9(0.39f, -0.07f));
                    p.QuadraticCurveTo(M9(0.50f, -0.06f), M9(0.58f, 0.01f));
                    p.LineTo(M9(0.38f, 0.08f));
                    p.LineTo(M9(0.35f, 0.125f));
                    p.LineTo(M9(0.31f, 0.075f));
                    p.LineTo(M9(0.28f, 0.125f));
                    p.LineTo(M9(0.24f, 0.075f));
                    p.LineTo(M9(0.21f, 0.125f));
                    p.LineTo(M9(0.17f, 0.075f));
                    p.LineTo(M9(0.14f, 0.125f));
                    p.LineTo(M9(0.10f, 0.075f));
                    p.LineTo(M9(0.02f, 0.075f));
                    p.ClosePath();
                    p.Fill();

                    p.lineWidth = 1.2f;
                    p.strokeColor = bladeShade;
                    p.BeginPath();
                    p.MoveTo(M9(0.08f, 0.01f));
                    p.LineTo(M9(0.33f, 0.01f));
                    p.Stroke();

                    p.lineWidth = 1.0f;
                    p.strokeColor = bladeEdge;
                    p.BeginPath();
                    p.MoveTo(M9(0.04f, -0.065f));
                    p.LineTo(M9(0.39f, -0.065f));
                    p.LineTo(M9(0.56f, 0.01f));
                    p.Stroke();

                    p.fillColor = bgCut;
                    DrawPreviewDot(p, M9(0.38f, -0.01f), 0.024f * s);

                    p.fillColor = handleFill;
                    p.strokeColor = handleRim;
                    p.lineWidth = 0.9f;
                    p.BeginPath();
                    p.MoveTo(M9(-0.33f, -0.055f));
                    p.LineTo(M9(-0.04f, -0.055f));
                    p.LineTo(M9(-0.04f, 0.055f));
                    p.LineTo(M9(-0.33f, 0.055f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    p.BeginPath();
                    p.MoveTo(M9(-0.39f, -0.07f));
                    p.LineTo(M9(-0.33f, -0.07f));
                    p.LineTo(M9(-0.33f, 0.07f));
                    p.LineTo(M9(-0.39f, 0.07f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    p.strokeColor = bgCut;
                    p.lineWidth = 1.1f;
                    for (int g = 0; g < 3; g++)
                    {
                        float t = -0.11f - g * 0.075f;
                        p.BeginPath();
                        p.MoveTo(M9(t, -0.05f));
                        p.LineTo(M9(t, 0.05f));
                        p.Stroke();
                    }

                    p.fillColor = handleFill;
                    p.strokeColor = handleRim;
                    p.lineWidth = 0.9f;
                    p.BeginPath();
                    p.MoveTo(M9(-0.04f, -0.135f));
                    p.LineTo(M9(0.02f, -0.135f));
                    p.LineTo(M9(0.02f, 0.135f));
                    p.LineTo(M9(-0.04f, 0.135f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    var muzzleC = M9(-0.01f, 0.14f);
                    p.BeginPath();
                    p.Arc(muzzleC, 0.044f * s, 0f, 360f);
                    p.Fill();
                    p.Stroke();
                    p.fillColor = bgCut;
                    DrawPreviewDot(p, muzzleC, 0.022f * s);
                    break;
                }

                case FirstPersonKnifeStyle.Talon:
                {
                    p.fillColor = bladeFill;
                    p.BeginPath();
                    p.MoveTo(Pt(0.41f, 0.28f));
                    p.LineTo(Pt(0.51f, 0.17f));
                    p.LineTo(Pt(0.53f, 0.24f));
                    p.LineTo(Pt(0.61f, 0.17f));
                    p.LineTo(Pt(0.62f, 0.24f));
                    p.LineTo(Pt(0.71f, 0.22f));
                    p.LineTo(Pt(0.70f, 0.29f));
                    p.QuadraticCurveTo(Pt(0.84f, 0.38f), Pt(0.88f, 0.64f));
                    p.QuadraticCurveTo(Pt(0.68f, 0.38f), Pt(0.48f, 0.39f));
                    p.ClosePath();
                    p.Fill();

                    p.lineWidth = 1.1f;
                    p.strokeColor = bladeEdge;
                    p.BeginPath();
                    p.MoveTo(Pt(0.48f, 0.39f));
                    p.QuadraticCurveTo(Pt(0.68f, 0.38f), Pt(0.87f, 0.63f));
                    p.Stroke();

                    p.fillColor = bgCut;
                    DrawPreviewDot(p, Pt(0.55f, 0.31f), 0.025f * s);

                    p.fillColor = ivoryFill;
                    p.strokeColor = rivetCol;
                    p.lineWidth = 0.9f;
                    p.BeginPath();
                    p.MoveTo(Pt(0.21f, 0.64f));
                    p.LineTo(Pt(0.25f, 0.47f));
                    p.LineTo(Pt(0.41f, 0.28f));
                    p.LineTo(Pt(0.48f, 0.39f));
                    p.LineTo(Pt(0.36f, 0.54f));
                    p.LineTo(Pt(0.30f, 0.69f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    p.fillColor = rivetCol;
                    DrawPreviewDot(p, Pt(0.32f, 0.49f), 0.022f * s);
                    DrawPreviewDot(p, Pt(0.40f, 0.38f), 0.022f * s);

                    var ringC = Pt(0.21f, 0.74f);
                    p.fillColor = ivoryFill;
                    p.strokeColor = rivetCol;
                    p.lineWidth = 1.0f;
                    p.BeginPath();
                    p.Arc(ringC, 0.135f * s, 0f, 360f);
                    p.Fill();
                    p.Stroke();

                    p.fillColor = bgCut;
                    DrawPreviewDot(p, ringC, 0.078f * s);
                    break;
                }

                case FirstPersonKnifeStyle.Skeleton:
                {
                    Vector2 Sk(float along, float across) => Pt(
                        0.48f + along * 0.7071f - across * 0.7071f,
                        0.52f - along * 0.7071f - across * 0.7071f);

                    p.fillColor = bladeFill;
                    p.BeginPath();
                    p.MoveTo(Sk(-0.37f, -0.055f));
                    p.LineTo(Sk(-0.22f, -0.088f));
                    p.QuadraticCurveTo(Sk(-0.10f, -0.118f), Sk(0.03f, -0.098f));
                    p.LineTo(Sk(0.08f, -0.068f));
                    p.QuadraticCurveTo(Sk(0.32f, -0.105f), Sk(0.54f, 0.000f));
                    p.QuadraticCurveTo(Sk(0.33f, 0.095f), Sk(0.08f, 0.068f));
                    p.LineTo(Sk(0.03f, 0.098f));
                    p.QuadraticCurveTo(Sk(-0.10f, 0.118f), Sk(-0.22f, 0.088f));
                    p.LineTo(Sk(-0.37f, 0.055f));
                    p.QuadraticCurveTo(Sk(-0.44f, 0.000f), Sk(-0.37f, -0.055f));
                    p.ClosePath();
                    p.Fill();

                    p.lineWidth = 1.1f;
                    p.strokeColor = bladeShade;
                    p.BeginPath();
                    p.MoveTo(Sk(0.08f, 0.000f));
                    p.LineTo(Sk(0.47f, 0.000f));
                    p.Stroke();

                    p.lineWidth = 1.0f;
                    p.strokeColor = bladeEdge;
                    p.BeginPath();
                    p.MoveTo(Sk(0.09f, -0.066f));
                    p.QuadraticCurveTo(Sk(0.32f, -0.100f), Sk(0.53f, 0.000f));
                    p.Stroke();

                    p.fillColor = handleFill;
                    p.strokeColor = handleRim;
                    p.lineWidth = 0.85f;
                    p.BeginPath();
                    p.MoveTo(Sk(-0.26f, -0.075f));
                    p.LineTo(Sk(-0.02f, -0.095f));
                    p.LineTo(Sk(-0.02f, -0.058f));
                    p.LineTo(Sk(-0.26f, -0.042f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    p.BeginPath();
                    p.MoveTo(Sk(-0.26f, 0.075f));
                    p.LineTo(Sk(-0.02f, 0.095f));
                    p.LineTo(Sk(-0.02f, 0.058f));
                    p.LineTo(Sk(-0.26f, 0.042f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();

                    var centerHole = Sk(-0.11f, 0.000f);
                    p.fillColor = bgCut;
                    DrawPreviewDot(p, centerHole, 0.064f * s);
                    p.strokeColor = bladeEdge;
                    p.lineWidth = 0.9f;
                    p.BeginPath();
                    p.Arc(centerHole, 0.065f * s, 0f, 360f);
                    p.Stroke();

                    var pommelHole = Sk(-0.34f, 0.000f);
                    p.fillColor = bgCut;
                    DrawPreviewDot(p, pommelHole, 0.036f * s);
                    p.strokeColor = handleRim;
                    p.lineWidth = 0.85f;
                    p.BeginPath();
                    p.Arc(pommelHole, 0.037f * s, 0f, 360f);
                    p.Stroke();
                    break;
                }

                case FirstPersonKnifeStyle.Bowie:
                {
                    Vector2 Bw(float along, float across) => Pt(
                        0.44f + along * 0.7071f - across * 0.7071f,
                        0.56f - along * 0.7071f - across * 0.7071f);
                    p.fillColor = bladeFill;
                    p.BeginPath();
                    p.MoveTo(Bw(0.02f, -0.095f)); p.LineTo(Bw(0.36f, -0.115f));
                    p.QuadraticCurveTo(Bw(0.51f, -0.090f), Bw(0.60f, 0.035f));
                    p.QuadraticCurveTo(Bw(0.45f, 0.030f), Bw(0.34f, 0.105f));
                    p.LineTo(Bw(0.02f, 0.095f));
                    p.ClosePath();
                    p.Fill();

                    p.lineWidth = 1.2f; p.strokeColor = bladeShade;
                    p.BeginPath(); p.MoveTo(Bw(0.08f, 0.045f)); p.LineTo(Bw(0.34f, 0.045f)); p.Stroke();

                    p.lineWidth = 1.1f; p.strokeColor = bladeEdge;
                    p.BeginPath();
                    p.MoveTo(Bw(0.04f, -0.090f)); p.LineTo(Bw(0.36f, -0.110f));
                    p.QuadraticCurveTo(Bw(0.50f, -0.085f), Bw(0.58f, 0.032f));
                    p.Stroke();

                    p.fillColor = handleFill; p.strokeColor = handleRim; p.lineWidth = 0.9f;
                    DrawPreviewQuad(p, Bw(-0.32f, -0.062f), Bw(-0.04f, -0.062f), Bw(-0.04f, 0.062f), Bw(-0.32f, 0.062f), stroke: true);

                    p.strokeColor = bgCut; p.lineWidth = 1.1f;
                    for (int g = 0; g < 3; g++)
                    {
                        float t = -0.11f - g * 0.072f;
                        p.BeginPath(); p.MoveTo(Bw(t, -0.056f)); p.LineTo(Bw(t, 0.056f)); p.Stroke();
                    }

                    // Prominent brass S-crossguard & pommel cap.
                    p.fillColor = new Color(0.84f, 0.66f, 0.28f, 1f);
                    p.strokeColor = new Color(0.98f, 0.88f, 0.56f, 0.95f);
                    p.lineWidth = 0.9f;
                    DrawPreviewQuad(p, Bw(-0.04f, -0.165f), Bw(0.025f, -0.155f), Bw(0.025f, 0.165f), Bw(-0.04f, 0.155f), stroke: true);
                    DrawPreviewQuad(p, Bw(-0.38f, -0.075f), Bw(-0.32f, -0.075f), Bw(-0.32f, 0.075f), Bw(-0.38f, 0.075f), stroke: true);
                    break;
                }

                case FirstPersonKnifeStyle.ShadowDaggers:
                {
                    void DrawPushDagger(float cx, float cy, float angleDeg, float scale)
                    {
                        float rad = angleDeg * Mathf.Deg2Rad;
                        float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
                        Vector2 Dg(float along, float across) => Pt(
                            cx + (along * cs - across * sn) * scale,
                            cy + (along * sn + across * cs) * scale);

                        p.fillColor = bladeFill; p.strokeColor = bladeEdge; p.lineWidth = 1.0f;
                        p.BeginPath();
                        p.MoveTo(Dg(0.04f, -0.075f)); p.LineTo(Dg(0.18f, -0.110f));
                        p.LineTo(Dg(0.42f, 0.000f)); p.LineTo(Dg(0.18f, 0.110f)); p.LineTo(Dg(0.04f, 0.075f));
                        p.ClosePath();
                        p.Fill();
                        p.Stroke();

                        p.strokeColor = bladeShade; p.lineWidth = 0.9f;
                        p.BeginPath(); p.MoveTo(Dg(0.16f, 0.000f)); p.LineTo(Dg(0.37f, 0.000f)); p.Stroke();

                        p.fillColor = bgCut;
                        DrawPreviewDot(p, Dg(0.13f, 0.000f), 0.032f * scale * s);

                        p.fillColor = handleFill; p.strokeColor = handleRim; p.lineWidth = 0.85f;
                        DrawPreviewQuad(p, Dg(-0.04f, -0.040f), Dg(0.05f, -0.040f), Dg(0.05f, 0.040f), Dg(-0.04f, 0.040f));
                        DrawPreviewQuad(p, Dg(-0.11f, -0.185f), Dg(-0.03f, -0.175f), Dg(-0.03f, 0.175f), Dg(-0.11f, 0.185f), stroke: true);
                    }

                    DrawPushDagger(0.32f, 0.44f, -45f, 0.88f);
                    DrawPushDagger(0.56f, 0.68f, -45f, 0.88f);
                    break;
                }
            }
        }

        static void DrawPreviewDot(Painter2D p, Vector2 center, float radius)
        {
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.Fill();
        }
    }
}
