using System;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic HUD picker for <see cref="IMasterRouteAbility"/> (Master Shirou Stage 4+ route choice:
    /// Fate / Unlimited Blade Works / Heaven's Feel). Provides a top-right trigger button and a 3-card modal.
    /// </summary>
    public sealed class MasterRoutePanel : IHudModal
    {
        readonly struct RouteCardSpec
        {
            public readonly int RouteId;
            public readonly string Title, Subtitle, WeaponTitle, WeaponBody, Buffs, Debuffs;
            public readonly Color Accent, BgIdle, BgSelected;

            public RouteCardSpec(int routeId, string title, string subtitle, string weaponTitle, string weaponBody,
                string buffs, string debuffs, Color accent, Color bgIdle, Color bgSelected)
            {
                RouteId = routeId;
                Title = title;
                Subtitle = subtitle;
                WeaponTitle = weaponTitle;
                WeaponBody = weaponBody;
                Buffs = buffs;
                Debuffs = debuffs;
                Accent = accent;
                BgIdle = bgIdle;
                BgSelected = bgSelected;
            }
        }

        static readonly RouteCardSpec[] Routes =
        {
            new RouteCardSpec(
                1,
                "FATE",
                "Путь Судьбы · Авалон",
                "F · Калибурн / Авалон (ПКМ · LVL 2–4)",
                "ПКМ по F переключает два приёма (общий КД):\n• Калибурн — золотое рассечение по прямой (LVL 2→3, оглушение + отбрасывание; 5+Апгрейд: хил 12%).\n• Авалон — сильное развеивание ослаблений + круговой щит LVL 3→4, −60→80% урона и хил (5+Апгрейд: контр-волна при блоке).",
                "+10% снижение урона (+15% на 7-м)\n+10% маг. сопротивление\n+18 HP/с регенерация Авалона (+28 на 7-м)",
                "−12% исходящего урона\n+10% к перезарядке способностей",
                HudTheme.Hex(0xF5C85B),
                new Color(0.13f, 0.10f, 0.05f, 0.88f),
                new Color(0.25f, 0.19f, 0.07f, 0.96f)),
            new RouteCardSpec(
                2,
                "UNLIMITED BLADE WORKS",
                "Бесконечный Край Клинков",
                "F · Шквал клинков (LVL 1)",
                "Классическая ветка мечей (1–4 меча с протаскиванием). На 5-м этапе + Улучшении — орбита мечей (12 с); на 7-м — 4 самонаводящихся меча по врагу и замедление клэша −30%/меч.",
                "−10% к перезарядке способностей\n−10% доп. скидка на Проекцию (R)\n+5% ко всем характеристикам",
                "+10% входящего урона",
                HudTheme.Hex(0x52C7FF),
                new Color(0.05f, 0.10f, 0.16f, 0.88f),
                new Color(0.09f, 0.19f, 0.30f, 0.96f)),
            new RouteCardSpec(
                3,
                "HEAVEN'S FEEL",
                "Прикосновение Небес · Рука Арчера",
                "F · Девять Жизней / Кинжал Azoth (ПКМ · LVL 2 → 3)",
                "ПКМ по F переключает два приёма (общий КД):\n• Девять Жизней — рывок к врагу, 8 быстрых ударов и мощный 9-й удар.\n• Azoth — точечный удар с сильным развеиванием (5+Улучшение: −35% КД при снятии баффа).",
                "+20% ко всем характеристикам (+30% на 7-м)\n+15% исходящего урона\n+8% скорости передвижения",
                "−20% маг. сопротивление\n+18% входящего урона\n−25% входящего лечения",
                HudTheme.Hex(0xFF4F79),
                new Color(0.15f, 0.05f, 0.09f, 0.88f),
                new Color(0.30f, 0.08f, 0.15f, 0.96f)),
        };

        static readonly Color GoldBorder = HudTheme.Hex(0xE8BC58);
        static readonly Color TextBright = HudTheme.Hex(0xF5F2EB);
        static readonly Color TextMuted = HudTheme.Hex(0xA6AFC0);
        static readonly Color BuffGreen = HudTheme.Hex(0x7CE6A4);
        static readonly Color DebuffRed = HudTheme.Hex(0xFF7B8E);

        readonly GameNet net;
        readonly VisualElement hudRoot;
        VisualElement triggerWrap, modalOverlay;
        Button triggerBtn, confirmBtn;
        Label subtitleLabel;
        readonly VisualElement[] cards = new VisualElement[Routes.Length];
        readonly Label[] activeBadges = new Label[Routes.Length];

        int selectedRoute = 1;
        int lastAutoOpenOwnerId = -1, lastAutoOpenMatchSeq = -1;
        bool triggerVisible;
        string shownTriggerText;

        public bool IsOpen { get; private set; }

        public MasterRoutePanel(VisualElement root, GameNet net)
        {
            this.net = net;
            hudRoot = root?.Q("hud-root") ?? root;

            BuildTriggerButton();
            BuildModal();

            if (hudRoot != null)
            {
                var lobbyEl = hudRoot.Q("lobby");
                var menuEl = hudRoot.Q("menu");
                int btnIdx = lobbyEl != null ? hudRoot.IndexOf(lobbyEl) : (menuEl != null ? hudRoot.IndexOf(menuEl) : -1);
                if (btnIdx >= 0) hudRoot.Insert(btnIdx, triggerWrap);
                else hudRoot.Add(triggerWrap);

                int modalIdx = menuEl != null ? hudRoot.IndexOf(menuEl) : -1;
                if (modalIdx >= 0) hudRoot.Insert(modalIdx, modalOverlay);
                else hudRoot.Add(modalOverlay);
            }
        }

        void BuildTriggerButton()
        {
            triggerWrap = new VisualElement();
            triggerWrap.pickingMode = PickingMode.Ignore;
            triggerWrap.style.position = Position.Absolute;
            triggerWrap.style.top = 92f;
            triggerWrap.style.right = 16f;
            HudChrome.SetDisplay(triggerWrap, false);

            triggerBtn = new Button(Toggle);
            triggerBtn.text = "ВЫБОР РУТА";
            HudChrome.StyleBox(triggerBtn, 8f, 16f, new Color(0.14f, 0.10f, 0.05f, 0.94f), GoldBorder, 8f);
            triggerBtn.style.color = HudTheme.Hex(0xFFE6A6);
            triggerBtn.style.fontSize = 13f;
            triggerBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            HudChrome.AllowModifierClicks(triggerBtn);
            triggerWrap.Add(triggerBtn);
        }

        void BuildModal()
        {
            modalOverlay = new VisualElement();
            modalOverlay.style.position = Position.Absolute;
            modalOverlay.style.left = 0f;
            modalOverlay.style.right = 0f;
            modalOverlay.style.top = 0f;
            modalOverlay.style.bottom = 0f;
            modalOverlay.style.backgroundColor = new Color(0.02f, 0.025f, 0.045f, 0.78f);
            modalOverlay.style.alignItems = Align.Center;
            modalOverlay.style.justifyContent = Justify.Center;
            HudChrome.SetDisplay(modalOverlay, false);

            var box = new VisualElement();
            box.style.width = 920f;
            box.style.maxWidth = Length.Percent(94f);
            HudChrome.StyleBox(box, 20f, 22f, new Color(0.065f, 0.075f, 0.115f, 0.97f), GoldBorder, 12f);
            HudChrome.Border(box, 1.5f, GoldBorder, 12f);
            modalOverlay.Add(box);

            var header = HudChrome.Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 6f;
            box.Add(header);

            var titleCol = new VisualElement();
            header.Add(titleCol);
            HudChrome.AddLabel(titleCol, "ВЫБОР РУТА ЭМИИ ШИРО", 20f, HudTheme.Hex(0xFFE59D), bold: true);
            subtitleLabel = HudChrome.AddLabel(titleCol, "Этап 4 открыт — выберите путь развития, который определит F и постоянные баффы/дебаффы героя", 12f, TextMuted);
            subtitleLabel.style.marginTop = 2f;

            var closeBtn = new Button(Close) { text = "✕" };
            HudChrome.StyleBox(closeBtn, 4f, 10f, new Color(0.14f, 0.16f, 0.22f, 0.9f), new Color(0.45f, 0.50f, 0.62f, 0.45f), 6f);
            closeBtn.style.color = TextBright;
            closeBtn.style.fontSize = 14f;
            header.Add(closeBtn);

            var row = HudChrome.Row();
            row.style.marginTop = 12f;
            row.style.marginBottom = 16f;
            row.style.alignItems = Align.Stretch;
            box.Add(row);

            for (int i = 0; i < Routes.Length; i++)
            {
                int idx = i;
                var spec = Routes[i];
                var card = new VisualElement();
                card.style.flexGrow = 1f;
                card.style.flexBasis = 0f;
                if (i > 0) card.style.marginLeft = 12f;
                HudChrome.StyleBox(card, 14f, 14f, spec.BgIdle, new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, 0.45f), 10f);
                HudChrome.Border(card, 1.5f, new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, 0.45f), 10f);

                var topLine = HudChrome.Row();
                topLine.style.justifyContent = Justify.SpaceBetween;
                topLine.style.alignItems = Align.Center;
                card.Add(topLine);

                HudChrome.AddLabel(topLine, spec.Title, 15f, spec.Accent, bold: true);
                var badge = HudChrome.AddLabel(topLine, "АКТИВЕН", 10f, spec.Accent, bold: true);
                HudChrome.SetDisplay(badge, false);
                activeBadges[i] = badge;

                var sub = HudChrome.AddLabel(card, spec.Subtitle, 11f, TextMuted);
                sub.style.marginBottom = 10f;

                var wTitle = HudChrome.AddLabel(card, spec.WeaponTitle, 12f, TextBright, bold: true);
                wTitle.style.whiteSpace = WhiteSpace.Normal;
                wTitle.style.marginBottom = 4f;

                var wBody = HudChrome.AddLabel(card, spec.WeaponBody, 11.5f, new Color(0.86f, 0.89f, 0.94f, 0.95f));
                wBody.style.whiteSpace = WhiteSpace.Normal;
                wBody.style.marginBottom = 10f;

                HudChrome.AddLabel(card, "УСИЛЕНИЯ", 10.5f, BuffGreen, bold: true);
                var bLbl = HudChrome.AddLabel(card, spec.Buffs, 11.5f, BuffGreen);
                bLbl.style.whiteSpace = WhiteSpace.Normal;
                bLbl.style.marginBottom = 8f;

                HudChrome.AddLabel(card, "ЦЕНА РУТА", 10.5f, DebuffRed, bold: true);
                var dLbl = HudChrome.AddLabel(card, spec.Debuffs, 11.5f, DebuffRed);
                dLbl.style.whiteSpace = WhiteSpace.Normal;

                card.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    e.StopPropagation();
                    GameAudioManager.PlayUiClick();
                    selectedRoute = spec.RouteId;
                    RefreshCardStyles(currentActiveRouteId);
                    if (e.clickCount >= 2) ConfirmSelection();
                });

                cards[i] = card;
                row.Add(card);
            }

            var footer = HudChrome.Row();
            footer.style.justifyContent = Justify.FlexEnd;
            footer.style.alignItems = Align.Center;
            box.Add(footer);

            confirmBtn = new Button(ConfirmSelection) { text = "ПОДТВЕРДИТЬ ВЫБОР РУТА" };
            HudChrome.StyleBox(confirmBtn, 10f, 22f, new Color(0.28f, 0.21f, 0.08f, 0.96f), GoldBorder, 8f);
            confirmBtn.style.color = HudTheme.Hex(0xFFF0C2);
            confirmBtn.style.fontSize = 13.5f;
            confirmBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            HudChrome.AllowModifierClicks(confirmBtn);
            footer.Add(confirmBtn);
        }

        int currentActiveRouteId;

        void RefreshCardStyles(int activeRouteId)
        {
            currentActiveRouteId = activeRouteId;
            for (int i = 0; i < Routes.Length; i++)
            {
                var spec = Routes[i];
                bool sel = selectedRoute == spec.RouteId;
                cards[i].style.backgroundColor = sel ? spec.BgSelected : spec.BgIdle;
                Color border = sel ? spec.Accent : new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, 0.35f);
                HudChrome.Border(cards[i], sel ? 2.5f : 1.5f, border, 10f);
                HudChrome.SetDisplay(activeBadges[i], activeRouteId == spec.RouteId);
            }
        }

        void ConfirmSelection()
        {
            if (selectedRoute < 1 || selectedRoute > Routes.Length) return;
            GameAudioManager.PlayUiClick();
            net?.RequestSelectMasterRoute(selectedRoute);
            Close();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            HudChrome.SetDisplay(modalOverlay, true);
            RefreshCardStyles(currentActiveRouteId);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            HudChrome.SetDisplay(modalOverlay, false);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Update(Simulation world, Unit commandHero, bool suppressHud)
        {
            IMasterRouteAbility routeAb = null;
            Unit master = null;
            if (world != null && commandHero != null)
            {
                master = commandHero.Kind == UnitKind.Master ? commandHero : world.GetMaster(commandHero);
                if (master != null)
                {
                    for (int i = 0; i < master.Abilities.Count; i++)
                    {
                        if (master.Abilities[i] is IMasterRouteAbility r)
                        {
                            routeAb = r;
                            break;
                        }
                    }
                }
            }

            bool canSelect = !suppressHud && routeAb != null && master != null && routeAb.CanSelectRoute(world, master);
            if (!canSelect)
            {
                if (triggerVisible) { triggerVisible = false; HudChrome.SetDisplay(triggerWrap, false); }
                if (IsOpen) Close();
                return;
            }

            int activeId = routeAb.SelectedRouteId;
            if (activeId >= 1 && activeId <= Routes.Length && currentActiveRouteId != activeId)
            {
                selectedRoute = activeId;
                RefreshCardStyles(activeId);
            }

            if (!triggerVisible) { triggerVisible = true; HudChrome.SetDisplay(triggerWrap, true); }
            string btnText = activeId == 0 ? "ВЫБОР РУТА (ЭТАП 4)" : "СМЕНИТЬ РУТ";
            if (!string.Equals(shownTriggerText, btnText, StringComparison.Ordinal))
            {
                shownTriggerText = btnText;
                triggerBtn.text = btnText;
            }

            // Auto-open once when Stage 4 unlocks during Buy Phase (or first unlock in training), never interrupting live duels.
            bool safeToAutoOpen = activeId == 0 && (world.Rounds.InBuyPhase || !world.Rounds.Enabled);
            int matchSeq = world.Rounds != null ? world.Rounds.FreshMatchSeq : 0;
            if (safeToAutoOpen && (lastAutoOpenOwnerId != master.Id || lastAutoOpenMatchSeq != matchSeq))
            {
                lastAutoOpenOwnerId = master.Id;
                lastAutoOpenMatchSeq = matchSeq;
                selectedRoute = 1;
                RefreshCardStyles(activeId);
                Open();
            }
        }
    }
}
