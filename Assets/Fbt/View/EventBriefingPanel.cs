using System;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Full-screen illustrated briefing modal that opens automatically at the start of a match event
    /// (e.g. Round 8 &amp; Round 16 Cave Duel) while <see cref="Simulation.IsEventBriefingPaused"/> pauses the match.
    /// Displays live per-player readiness and lifts the pause once every connected human player
    /// clicks "Прочитал · Готов". Also supports non-pausing preview from the F10 Events tab.
    /// </summary>
    public sealed class EventBriefingPanel
    {
        readonly GameNet net;
        readonly VisualElement backdrop;
        readonly Label modeRibbonLabel;
        readonly Button previewCloseBtn;
        readonly ScrollView storyScroll;
        readonly VisualElement storyHost;

        readonly VisualElement readyFooter;
        readonly Label readyStatusLabel;
        readonly VisualElement chipsRow;
        readonly Button ackButton;
        readonly Button skipButton;
        readonly Label skipHintLabel;

        readonly VisualElement previewFooter;

        bool authoritativeOpen;
        bool previewOpen;
        RoundEventId previewEventId;
        RoundEventId displayedEventId = RoundEventId.None;
        RoundEventId lastFooterEventId = RoundEventId.None;
        ulong lastReqMask = ulong.MaxValue;
        ulong lastAckMask = ulong.MaxValue;
        ulong lastSkipMask = ulong.MaxValue;
        int lastOpenSeq = -1;
        int lastUnitCount = -1;
        int lastOwnUnitId = int.MinValue;
        bool lastModeAuthoritative;

        public bool IsOpen => authoritativeOpen || previewOpen;
        public bool IsAuthoritativePause => authoritativeOpen;

        public EventBriefingPanel(VisualElement root, GameNet net)
        {
            this.net = net;

            backdrop = new VisualElement { name = "event-briefing-overlay" };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.82f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.display = DisplayStyle.None;
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop && previewOpen && !authoritativeOpen)
                {
                    ClosePreview();
                    evt.StopPropagation();
                }
            });

            var modal = new VisualElement { pickingMode = PickingMode.Position };
            modal.AddToClassList("chamfer-host");
            modal.style.width = 940;
            modal.style.maxWidth = Length.Percent(93);
            modal.style.height = Length.Percent(88);
            modal.style.maxHeight = 790;
            modal.style.minHeight = 460;
            modal.style.flexDirection = FlexDirection.Column;
            modal.style.paddingLeft = 22;
            modal.style.paddingRight = 22;
            modal.style.paddingTop = 18;
            modal.style.paddingBottom = 16;
            ChamferFrame.Attach(modal, cut: 14f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 12f, sheen: 0.06f);

            // Top bar: pause status ribbon + preview close button (only shown in preview mode).
            var topBar = HudChrome.Row();
            topBar.style.alignItems = Align.Center;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.marginBottom = 12;
            topBar.style.paddingBottom = 10;
            topBar.style.borderBottomWidth = 1;
            topBar.style.borderBottomColor = new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.36f);
            topBar.style.flexShrink = 0;

            modeRibbonLabel = HudChrome.AddLabel(
                topBar,
                "ПАУЗА ИВЕНТА · ОЗНАКОМЬТЕСЬ С ПРАВИЛАМИ",
                10.5f,
                HudTheme.GoldBright,
                bold: true,
                spacing: 1.0f);
            HudChrome.Pad(modeRibbonLabel, 5, 11);
            modeRibbonLabel.style.backgroundColor = new Color(0.24f, 0.16f, 0.06f, 0.94f);
            HudChrome.Border(modeRibbonLabel, 1, new Color(HudTheme.Gold.r, HudTheme.Gold.g, HudTheme.Gold.b, 0.72f), 5);

            previewCloseBtn = new Button(() => { GameAudioManager.PlayUiClick(); ClosePreview(); }) { text = "✕" };
            previewCloseBtn.style.width = 32;
            previewCloseBtn.style.height = 28;
            previewCloseBtn.style.fontSize = 14;
            previewCloseBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            previewCloseBtn.style.color = HudTheme.Text;
            previewCloseBtn.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Border(previewCloseBtn, 1, HudTheme.LineStrong, 6);
            previewCloseBtn.style.display = DisplayStyle.None;
            previewCloseBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                previewCloseBtn.style.backgroundColor = HudTheme.CrimsonDark;
                HudChrome.BorderColor(previewCloseBtn, HudTheme.Crimson);
            });
            previewCloseBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                previewCloseBtn.style.backgroundColor = HudTheme.PanelSoft;
                HudChrome.BorderColor(previewCloseBtn, HudTheme.LineStrong);
            });
            topBar.Add(previewCloseBtn);
            modal.Add(topBar);

            // Scrollable illustrated story body.
            storyScroll = new ScrollView(ScrollViewMode.Vertical);
            storyScroll.AddToClassList("event-story-scroll");
            storyScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            storyScroll.style.flexGrow = 1;
            storyScroll.style.flexShrink = 1;
            storyScroll.style.flexBasis = 0;
            storyScroll.style.minHeight = 0;
            storyScroll.style.overflow = Overflow.Hidden;
            storyScroll.contentViewport.style.overflow = Overflow.Hidden;
            storyScroll.contentContainer.style.flexShrink = 0;

            storyHost = new VisualElement();
            storyHost.style.width = Length.Percent(100);
            storyHost.style.flexShrink = 0;
            storyHost.style.paddingRight = 8;
            storyScroll.Add(storyHost);
            modal.Add(storyScroll);

            // Authoritative readiness footer (live per-player ready chips + Confirm button).
            readyFooter = new VisualElement();
            readyFooter.style.marginTop = 12;
            readyFooter.style.paddingTop = 11;
            readyFooter.style.borderTopWidth = 1;
            readyFooter.style.borderTopColor = new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.40f);
            readyFooter.style.flexShrink = 0;

            readyStatusLabel = HudChrome.AddLabel(
                readyFooter,
                "ОЖИДАНИЕ ИГРОКОВ...",
                11f,
                HudTheme.Steel,
                bold: true,
                center: true,
                spacing: 0.7f);
            readyStatusLabel.style.marginBottom = 8;

            chipsRow = HudChrome.Row();
            chipsRow.style.flexWrap = Wrap.Wrap;
            chipsRow.style.justifyContent = Justify.Center;
            chipsRow.style.marginBottom = 10;
            readyFooter.Add(chipsRow);

            var btnRow = HudChrome.Row();
            btnRow.style.justifyContent = Justify.Center;
            btnRow.style.alignItems = Align.Center;
            btnRow.style.flexWrap = Wrap.Wrap;

            ackButton = new Button(OnAcknowledgeClicked) { text = "ПРОЧИТАЛ · ГОТОВ К ИВЕНТУ" };
            ackButton.style.minWidth = 290;
            ackButton.style.height = 40;
            ackButton.style.marginRight = 10;
            ackButton.style.marginBottom = 4;
            HudChrome.Pad(ackButton, 0, 22);
            ackButton.style.fontSize = 13f;
            ackButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            ackButton.style.letterSpacing = 0.8f;
            ackButton.style.color = new Color(0.09f, 0.06f, 0.02f, 1f);
            ackButton.style.backgroundColor = HudTheme.Gold;
            HudChrome.Border(ackButton, 1, HudTheme.GoldBright, 7);
            btnRow.Add(ackButton);

            skipButton = new Button(OnVoteSkipClicked) { text = "ПРОПУСТИТЬ ИВЕНТ" };
            skipButton.style.minWidth = 240;
            skipButton.style.height = 40;
            skipButton.style.marginBottom = 4;
            HudChrome.Pad(skipButton, 0, 18);
            skipButton.style.fontSize = 12.5f;
            skipButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            skipButton.style.letterSpacing = 0.7f;
            skipButton.style.color = new Color(1f, 0.88f, 0.88f, 1f);
            skipButton.style.backgroundColor = new Color(0.22f, 0.08f, 0.09f, 0.96f);
            HudChrome.Border(skipButton, 1, new Color(HudTheme.Crimson.r, HudTheme.Crimson.g, HudTheme.Crimson.b, 0.75f), 7);
            btnRow.Add(skipButton);
            readyFooter.Add(btnRow);

            skipHintLabel = HudChrome.AddLabel(
                readyFooter,
                "При пропуске большинством (>50%) ивент отменится и начнётся обычный раунд в Фуюки.",
                10.5f,
                HudTheme.Muted,
                center: true);
            skipHintLabel.style.marginTop = 4;
            skipHintLabel.style.whiteSpace = WhiteSpace.Normal;
            modal.Add(readyFooter);

            // Preview footer (simple close button when opened from F10 without pausing).
            previewFooter = HudChrome.Row();
            previewFooter.style.marginTop = 12;
            previewFooter.style.paddingTop = 10;
            previewFooter.style.borderTopWidth = 1;
            previewFooter.style.borderTopColor = HudTheme.Line;
            previewFooter.style.justifyContent = Justify.Center;
            previewFooter.style.flexShrink = 0;
            previewFooter.style.display = DisplayStyle.None;

            var closePreviewBottomBtn = new Button(() => { GameAudioManager.PlayUiClick(); ClosePreview(); })
            {
                text = "ЗАКРЫТЬ ПРЕДПРОСМОТР",
            };
            closePreviewBottomBtn.style.minWidth = 240;
            closePreviewBottomBtn.style.height = 34;
            closePreviewBottomBtn.style.fontSize = 12;
            closePreviewBottomBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closePreviewBottomBtn.style.color = HudTheme.Text;
            closePreviewBottomBtn.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Border(closePreviewBottomBtn, 1, HudTheme.GoldLine, 6);
            previewFooter.Add(closePreviewBottomBtn);
            modal.Add(previewFooter);

            backdrop.Add(modal);
            HudChrome.MountInHudRoot(root, backdrop);
        }

        public void OpenPreview(RoundEventId eventId)
        {
            if (authoritativeOpen) return;
            previewEventId = eventId == RoundEventId.None ? RoundEventId.Round8Duel : eventId;
            previewOpen = true;
            EnsureStoryContent(previewEventId);
            ApplyModeChrome(authoritative: false);
            HudChrome.SetDisplay(backdrop, true);
        }

        public void ClosePreview()
        {
            if (!previewOpen) return;
            previewOpen = false;
            if (!authoritativeOpen)
                HudChrome.SetDisplay(backdrop, false);
        }

        public void Update(Simulation world, Unit own, bool suppressPreview = false)
        {
            bool activeAuthoritative = world != null && world.Rounds.Enabled && world.Rounds.EventBriefing.IsActive;
            if (activeAuthoritative)
            {
                var briefing = world.Rounds.EventBriefing;
                if (!authoritativeOpen || !lastModeAuthoritative)
                {
                    authoritativeOpen = true;
                    previewOpen = false;
                    ApplyModeChrome(authoritative: true);
                    HudChrome.SetDisplay(backdrop, true);
                }

                EnsureStoryContent(briefing.EventId);
                UpdateReadinessUi(world, own, briefing);
                return;
            }

            if (authoritativeOpen)
            {
                authoritativeOpen = false;
                lastOpenSeq = -1;
                lastSkipMask = ulong.MaxValue;
                lastFooterEventId = RoundEventId.None;
                if (!previewOpen)
                    HudChrome.SetDisplay(backdrop, false);
            }

            if (previewOpen && suppressPreview)
                ClosePreview();
        }

        void ApplyModeChrome(bool authoritative)
        {
            lastModeAuthoritative = authoritative;
            modeRibbonLabel.text = authoritative
                ? "ПАУЗА ИВЕНТА · ОЗНАКОМЬТЕСЬ С ПРАВИЛАМИ"
                : "ПРЕДПРОСМОТР БРИФИНГА ИВЕНТА";
            HudChrome.SetDisplay(previewCloseBtn, !authoritative);
            HudChrome.SetDisplay(readyFooter, authoritative);
            HudChrome.SetDisplay(previewFooter, !authoritative);
        }

        void EnsureStoryContent(RoundEventId eventId)
        {
            var entry = EventEncyclopediaCatalog.Find(eventId);
            if (entry == null || displayedEventId == entry.Id) return;
            displayedEventId = entry.Id;
            storyHost.Clear();
            storyHost.Add(EventEncyclopediaCatalog.BuildEventStoryView(entry));
            storyScroll.scrollOffset = Vector2.zero;
        }

        void UpdateReadinessUi(Simulation world, Unit own, EventBriefingState briefing)
        {
            int ownId = ResolveLocalHumanUnitId(own, briefing);
            int unitCount = world.Units.Count;
            if (briefing.RequiredMask == lastReqMask
                && briefing.AcknowledgedMask == lastAckMask
                && briefing.SkipVoteMask == lastSkipMask
                && briefing.EventId == lastFooterEventId
                && briefing.OpenSeq == lastOpenSeq
                && unitCount == lastUnitCount
                && ownId == lastOwnUnitId)
                return;

            lastReqMask = briefing.RequiredMask;
            lastAckMask = briefing.AcknowledgedMask;
            lastSkipMask = briefing.SkipVoteMask;
            lastFooterEventId = briefing.EventId;
            lastOpenSeq = briefing.OpenSeq;
            lastUnitCount = unitCount;
            lastOwnUnitId = ownId;

            int req = briefing.RequiredCount;
            int decided = briefing.DecidedCount;
            int skip = briefing.SkipVoteCount;
            int need = briefing.SkipVoteThreshold;
            if (req <= 0 || decided >= req)
                readyStatusLabel.text = "ВСЕ ИГРОКИ ОТВЕТИЛИ · ЗАПУСК РАУНДА...";
            else if (skip > 0)
                readyStatusLabel.text = $"ОТВЕТИЛИ: {decided} / {req}  ·  ЗА ПРОПУСК: {skip} / {need} (НУЖНО БОЛЬШИНСТВО >50%)";
            else
                readyStatusLabel.text = $"ПАУЗА СНИМЕТСЯ ПОСЛЕ ОТВЕТА ВСЕХ ИГРОКОВ ({decided} / {req})  ·  ДЛЯ ПРОПУСКА НУЖНО {need} ИЗ {req}";

            skipHintLabel.text = briefing.EventId == RoundEventId.Round10TohnoMansion
                ? "При пропуске большинством (>50%) раунд станет обычным боем в Фуюки, а Тоно сразу бросит накопленный шанс на Сацудзинки."
                : "При пропуске большинством (>50%) ивент отменится и начнётся обычный раунд в Фуюки.";

            // Rebuild readiness / vote hero chips.
            chipsRow.Clear();
            for (int i = 0; i < world.Units.Count; i++)
            {
                var u = world.Units[i];
                if (u == null || u.Kind != UnitKind.Hero || u.Id < 0 || u.Id >= 64) continue;
                if (!briefing.IsRequired(u.Id)) continue;

                bool isReady = briefing.HasAcknowledged(u.Id);
                bool isSkip = briefing.HasVotedSkip(u.Id);
                bool isSelf = u.Id == ownId;
                var hv = HeroVisual.For(u.Loadout);

                var chip = HudChrome.Row();
                chip.style.alignItems = Align.Center;
                chip.style.marginLeft = 4;
                chip.style.marginRight = 4;
                chip.style.marginBottom = 4;
                var borderCol = isSkip
                    ? new Color(HudTheme.Crimson.r, HudTheme.Crimson.g, HudTheme.Crimson.b, 0.90f)
                    : isReady
                        ? new Color(HudTheme.Health.r, HudTheme.Health.g, HudTheme.Health.b, 0.85f)
                        : (isSelf ? HudTheme.Gold : HudTheme.LineStrong);
                var bgCol = isSkip
                    ? new Color(0.24f, 0.08f, 0.09f, 0.96f)
                    : isReady
                        ? new Color(0.08f, 0.20f, 0.13f, 0.96f)
                        : HudTheme.PanelSoft;
                HudChrome.StyleBox(chip, 4, 9, bgCol, borderCol, 6);

                var portraitTex = hv.PortraitTexture;
                if (portraitTex != null)
                {
                    var img = new VisualElement();
                    img.style.width = 22;
                    img.style.height = 22;
                    img.style.marginRight = 6;
                    img.style.flexShrink = 0;
                    HudChrome.Radius(img, 4);
                    img.style.backgroundImage = new StyleBackground(portraitTex);
                    img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                    chip.Add(img);
                }

                var teamDot = new VisualElement();
                teamDot.style.width = 6;
                teamDot.style.height = 6;
                teamDot.style.marginRight = 5;
                HudChrome.Radius(teamDot, 3);
                teamDot.style.backgroundColor = u.Team == 0 ? HudTheme.Mana : HudTheme.Crimson;
                chip.Add(teamDot);

                string shortName = !string.IsNullOrEmpty(hv.ShortName) ? hv.ShortName : u.Loadout;
                HudChrome.AddLabel(
                    chip,
                    isSelf ? $"{shortName} (Вы)" : shortName,
                    11,
                    HudTheme.Text,
                    bold: isSelf);

                var stateLbl = HudChrome.AddLabel(
                    chip,
                    isSkip ? "  ✕ ПРОПУСТИТЬ" : isReady ? "  ✓ ГОТОВ" : "  · ЧИТАЕТ",
                    10.5f,
                    isSkip ? HudTheme.Crimson : isReady ? HudTheme.Health : HudTheme.Gold,
                    bold: true);
                stateLbl.style.marginLeft = 2;

                chipsRow.Add(chip);
            }

            bool localRequired = ownId >= 0 && briefing.IsRequired(ownId);
            bool localReady = ownId >= 0 && briefing.HasAcknowledged(ownId);
            bool localSkipped = ownId >= 0 && briefing.HasVotedSkip(ownId);

            if (!localRequired)
            {
                ackButton.SetEnabled(false);
                ackButton.text = $"ОЖИДАНИЕ ИГРОКОВ ({decided}/{req})";
                ackButton.style.backgroundColor = HudTheme.PanelSoft;
                HudChrome.BorderColor(ackButton, HudTheme.LineStrong);
                ackButton.style.color = HudTheme.Muted;

                skipButton.SetEnabled(false);
                skipButton.text = $"ЗА ПРОПУСК ({skip}/{need})";
                skipButton.style.backgroundColor = HudTheme.PanelSoft;
                HudChrome.BorderColor(skipButton, HudTheme.LineStrong);
                skipButton.style.color = HudTheme.Muted;
            }
            else if (localReady)
            {
                ackButton.SetEnabled(false);
                ackButton.text = $"✓ ВЫ ГОТОВЫ · ЖДЁМ ({decided}/{req})";
                ackButton.style.backgroundColor = new Color(0.10f, 0.28f, 0.16f, 0.96f);
                HudChrome.BorderColor(ackButton, HudTheme.Health);
                ackButton.style.color = new Color(0.84f, 1f, 0.88f, 1f);

                skipButton.SetEnabled(true);
                skipButton.text = $"ПРОПУСТИТЬ ИВЕНТ ({skip}/{need})";
                skipButton.style.backgroundColor = new Color(0.22f, 0.08f, 0.09f, 0.96f);
                HudChrome.BorderColor(skipButton, new Color(HudTheme.Crimson.r, HudTheme.Crimson.g, HudTheme.Crimson.b, 0.78f));
                skipButton.style.color = new Color(1f, 0.88f, 0.88f, 1f);
            }
            else if (localSkipped)
            {
                ackButton.SetEnabled(true);
                ackButton.text = "ИГРАТЬ ИВЕНТ";
                ackButton.style.backgroundColor = HudTheme.Gold;
                HudChrome.BorderColor(ackButton, HudTheme.GoldBright);
                ackButton.style.color = new Color(0.09f, 0.06f, 0.02f, 1f);

                skipButton.SetEnabled(false);
                skipButton.text = $"✓ ГОЛОС ЗА ПРОПУСК ({skip}/{need})";
                skipButton.style.backgroundColor = HudTheme.CrimsonDark;
                HudChrome.BorderColor(skipButton, HudTheme.Crimson);
                skipButton.style.color = new Color(1f, 0.90f, 0.90f, 1f);
            }
            else
            {
                ackButton.SetEnabled(true);
                ackButton.text = "ПРОЧИТАЛ · ГОТОВ К ИВЕНТУ";
                ackButton.style.backgroundColor = HudTheme.Gold;
                HudChrome.BorderColor(ackButton, HudTheme.GoldBright);
                ackButton.style.color = new Color(0.09f, 0.06f, 0.02f, 1f);

                skipButton.SetEnabled(true);
                skipButton.text = $"ПРОПУСТИТЬ ИВЕНТ ({skip}/{need})";
                skipButton.style.backgroundColor = new Color(0.22f, 0.08f, 0.09f, 0.96f);
                HudChrome.BorderColor(skipButton, new Color(HudTheme.Crimson.r, HudTheme.Crimson.g, HudTheme.Crimson.b, 0.78f));
                skipButton.style.color = new Color(1f, 0.88f, 0.88f, 1f);
            }
        }

        int ResolveLocalHumanUnitId(Unit own, EventBriefingState briefing)
        {
            int ownId = own != null ? own.Id : -1;
            if (ownId >= 0 && briefing.IsRequired(ownId)) return ownId;
            if (net != null)
            {
                int ownSlot = net.OwnSlotIndex;
                var slots = net.LobbySlots;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i].SlotIndex == ownSlot && slots[i].UnitId >= 0)
                        return slots[i].UnitId;
                }
            }
            return ownId;
        }

        void OnAcknowledgeClicked()
        {
            if (!authoritativeOpen) return;
            GameAudioManager.PlayUiClick();
            net?.RequestAcknowledgeEventBriefing();
        }

        void OnVoteSkipClicked()
        {
            if (!authoritativeOpen) return;
            GameAudioManager.PlayUiClick();
            net?.RequestVoteSkipEventBriefing();
        }
    }
}
