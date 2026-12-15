using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Top-left HUD button and illustrated modal window ("ЭНЦИКЛОПЕДИЯ ИВЕНТОВ") browsing all
    /// special match round events from <see cref="EventEncyclopediaCatalog"/>.
    /// </summary>
    public sealed class EventEncyclopediaPanel
    {
        readonly Action onBeforeOpen;
        readonly Button topLeftBtn;
        readonly VisualElement backdrop;
        readonly ScrollView detailScroll;
        readonly VisualElement detailHost;
        readonly List<(RoundEventId Id, Button Btn, VisualElement AccentBar)> sidebarButtons =
            new List<(RoundEventId, Button, VisualElement)>();

        bool isOpen;
        RoundEventId selectedId = RoundEventId.None;
        int lastBtnSig = int.MinValue;

        public bool IsOpen => isOpen;

        public EventEncyclopediaPanel(VisualElement root, Action onBeforeOpen = null)
        {
            this.onBeforeOpen = onBeforeOpen;

            // Top-left compact HUD pill button ("ИВЕНТЫ") matching the obsidian-gold top HUD bar.
            topLeftBtn = new Button(Toggle)
            {
                name = "events-encyclopedia-btn",
                tooltip = "Энциклопедия ивентов матча",
            };
            topLeftBtn.style.position = Position.Absolute;
            topLeftBtn.style.left = 18;
            topLeftBtn.style.top = 12;
            topLeftBtn.style.height = 26;
            topLeftBtn.style.flexDirection = FlexDirection.Row;
            topLeftBtn.style.alignItems = Align.Center;
            HudChrome.StyleBox(
                topLeftBtn,
                padV: 0,
                padH: 10,
                bg: new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.92f),
                border: new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.85f),
                radius: 5);

            var btnIconTex = EventEncyclopediaCatalog.LoadTexture("Hud/len_passive");
            if (btnIconTex != null)
            {
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.style.width = 17;
                icon.style.height = 17;
                icon.style.marginRight = 6;
                icon.style.flexShrink = 0;
                HudChrome.Radius(icon, 3);
                icon.style.backgroundImage = new StyleBackground(btnIconTex);
                icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                topLeftBtn.Add(icon);
            }

            var btnLbl = HudChrome.AddLabel(
                topLeftBtn,
                "ИВЕНТЫ",
                10.5f,
                HudTheme.GoldBright,
                bold: true,
                spacing: 0.9f);
            btnLbl.pickingMode = PickingMode.Ignore;

            topLeftBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!isOpen)
                {
                    topLeftBtn.style.backgroundColor = HudTheme.PanelSoft;
                    HudChrome.BorderColor(topLeftBtn, HudTheme.Gold);
                }
            });
            topLeftBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (!isOpen)
                {
                    topLeftBtn.style.backgroundColor = new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.92f);
                    HudChrome.BorderColor(topLeftBtn, new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.85f));
                }
            });

            MountTopLeftButton(root, topLeftBtn);

            // Illustrated Encyclopedia Modal framed with the game's signature ChamferFrame.
            backdrop = new VisualElement { name = "events-encyclopedia-overlay" };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.78f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.display = DisplayStyle.None;
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    Close();
                    evt.StopPropagation();
                }
            });

            var modal = new VisualElement { pickingMode = PickingMode.Position };
            modal.AddToClassList("chamfer-host");
            modal.style.width = 1040;
            modal.style.maxWidth = Length.Percent(94);
            modal.style.height = 700;
            modal.style.maxHeight = Length.Percent(88);
            modal.style.flexDirection = FlexDirection.Column;
            modal.style.paddingLeft = 22;
            modal.style.paddingRight = 22;
            modal.style.paddingTop = 18;
            modal.style.paddingBottom = 18;
            ChamferFrame.Attach(modal, cut: 14f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 12f, sheen: 0.06f);

            // Header row.
            var header = HudChrome.Row();
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 14;
            header.style.paddingBottom = 11;
            header.style.borderBottomWidth = 1;
            header.style.borderBottomColor = new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.42f);
            header.style.flexShrink = 0;

            var titleBlock = new VisualElement();
            HudChrome.AddLabel(
                titleBlock,
                "СПРАВОЧНИК МАТЧА",
                10,
                HudTheme.Gold,
                bold: true,
                spacing: 1.4f);
            HudChrome.AddLabel(
                titleBlock,
                "ЭНЦИКЛОПЕДИЯ ИВЕНТОВ",
                20,
                HudTheme.Text,
                bold: true,
                spacing: 0.7f);
            header.Add(titleBlock);

            var closeBtn = BuildCloseButton(Close);
            header.Add(closeBtn);
            modal.Add(header);

            // Split layout: left sidebar (event list) + right illustrated scrollable story.
            var bodyRow = new VisualElement { pickingMode = PickingMode.Ignore };
            bodyRow.style.flexDirection = FlexDirection.Row;
            bodyRow.style.alignItems = Align.Stretch;
            bodyRow.style.flexGrow = 1;
            bodyRow.style.flexShrink = 1;
            bodyRow.style.flexBasis = 0;
            bodyRow.style.minHeight = 0;
            bodyRow.style.overflow = Overflow.Hidden;

            var sidebar = new VisualElement();
            sidebar.style.width = 224;
            sidebar.style.flexShrink = 0;
            sidebar.style.marginRight = 16;
            sidebar.style.paddingRight = 12;
            sidebar.style.borderRightWidth = 1;
            sidebar.style.borderRightColor = HudTheme.Line;

            var listCaption = HudChrome.AddLabel(
                sidebar,
                "ОСОБЫЕ РАУНДЫ",
                10,
                HudTheme.Muted,
                bold: true,
                spacing: 1.1f);
            listCaption.style.marginBottom = 8;

            var entries = EventEncyclopediaCatalog.Entries;
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                var id = entry.Id;
                var itemBtn = new Button(() => { GameAudioManager.PlayUiClick(); SelectEvent(id); });
                itemBtn.style.flexDirection = FlexDirection.Row;
                itemBtn.style.alignItems = Align.Center;
                itemBtn.style.marginBottom = 7;
                itemBtn.style.overflow = Overflow.Hidden;
                HudChrome.StyleBox(
                    itemBtn,
                    padV: 9,
                    padH: 9,
                    bg: HudTheme.PanelColor,
                    border: HudTheme.Line,
                    radius: 7);

                var accentBar = new VisualElement { pickingMode = PickingMode.Ignore };
                accentBar.style.position = Position.Absolute;
                accentBar.style.left = 0;
                accentBar.style.top = 0;
                accentBar.style.bottom = 0;
                accentBar.style.width = 3;
                accentBar.style.backgroundColor = Color.clear;
                itemBtn.Add(accentBar);

                var tex = EventEncyclopediaCatalog.LoadTexture(entry.HeroIconPath);
                if (tex != null)
                {
                    var img = new VisualElement { pickingMode = PickingMode.Ignore };
                    img.style.width = 36;
                    img.style.height = 36;
                    img.style.marginLeft = 3;
                    img.style.marginRight = 9;
                    img.style.flexShrink = 0;
                    img.style.backgroundColor = HudTheme.Ink;
                    HudChrome.Border(img, 1, new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.55f), 5);
                    img.style.backgroundImage = new StyleBackground(tex);
                    img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                    itemBtn.Add(img);
                }

                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.style.flexGrow = 1;
                col.style.flexShrink = 1;
                col.style.minWidth = 0;
                var roundLbl = HudChrome.AddLabel(
                    col,
                    !string.IsNullOrEmpty(entry.TriggerRoundLabel) ? entry.TriggerRoundLabel : $"РАУНД {entry.TriggerRound}",
                    9.5f,
                    HudTheme.Gold,
                    bold: true,
                    spacing: 0.6f);
                roundLbl.pickingMode = PickingMode.Ignore;
                var nameLbl = HudChrome.AddLabel(
                    col,
                    entry.ShortTitle,
                    13f,
                    HudTheme.Text,
                    bold: true);
                nameLbl.pickingMode = PickingMode.Ignore;
                nameLbl.style.whiteSpace = WhiteSpace.Normal;
                itemBtn.Add(col);

                itemBtn.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (selectedId != id)
                    {
                        itemBtn.style.backgroundColor = HudTheme.PanelSoft;
                        HudChrome.BorderColor(itemBtn, HudTheme.LineStrong);
                    }
                });
                itemBtn.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (selectedId != id)
                    {
                        itemBtn.style.backgroundColor = HudTheme.PanelColor;
                        HudChrome.BorderColor(itemBtn, HudTheme.Line);
                    }
                });

                sidebar.Add(itemBtn);
                sidebarButtons.Add((id, itemBtn, accentBar));
            }

            var noteBox = new VisualElement();
            noteBox.style.marginTop = 10;
            noteBox.style.paddingLeft = 9;
            noteBox.style.paddingRight = 9;
            noteBox.style.paddingTop = 8;
            noteBox.style.paddingBottom = 8;
            noteBox.style.backgroundColor = new Color(HudTheme.Ground.r, HudTheme.Ground.g, HudTheme.Ground.b, 0.72f);
            HudChrome.Border(noteBox, 1, HudTheme.Line, 6);

            var futureNote = HudChrome.AddLabel(
                noteBox,
                "Новые ивентовые раунды автоматически добавляются в этот справочник и в меню F10 → «ИВЕНТЫ».",
                10.5f,
                HudTheme.Muted);
            futureNote.style.whiteSpace = WhiteSpace.Normal;
            sidebar.Add(noteBox);

            bodyRow.Add(sidebar);

            detailScroll = new ScrollView(ScrollViewMode.Vertical);
            detailScroll.AddToClassList("event-story-scroll");
            detailScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            detailScroll.style.flexGrow = 1;
            detailScroll.style.flexShrink = 1;
            detailScroll.style.flexBasis = 0;
            detailScroll.style.minWidth = 0;
            detailScroll.style.minHeight = 0;
            detailScroll.style.overflow = Overflow.Hidden;
            detailScroll.contentViewport.style.overflow = Overflow.Hidden;
            detailScroll.contentContainer.style.flexShrink = 0;

            detailHost = new VisualElement();
            detailHost.style.width = Length.Percent(100);
            detailHost.style.flexShrink = 0;
            detailHost.style.paddingRight = 8;
            detailScroll.Add(detailHost);
            bodyRow.Add(detailScroll);

            modal.Add(bodyRow);
            backdrop.Add(modal);
            MountOverlay(root, backdrop);

            if (entries.Length > 0)
                SelectEvent(entries[0].Id);
        }

        static Button BuildCloseButton(Action onClick)
        {
            var closeBtn = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { text = "✕" };
            closeBtn.style.width = 32;
            closeBtn.style.height = 30;
            closeBtn.style.fontSize = 14;
            closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtn.style.color = HudTheme.Text;
            closeBtn.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Border(closeBtn, 1, HudTheme.LineStrong, 6);
            closeBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                closeBtn.style.backgroundColor = HudTheme.CrimsonDark;
                HudChrome.BorderColor(closeBtn, HudTheme.Crimson);
            });
            closeBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                closeBtn.style.backgroundColor = HudTheme.PanelSoft;
                HudChrome.BorderColor(closeBtn, HudTheme.LineStrong);
            });
            return closeBtn;
        }

        static void MountTopLeftButton(VisualElement root, VisualElement button)
        {
            var hudRoot = root.Q("hud-root");
            var lobby = hudRoot?.Q("lobby");
            if (hudRoot != null && lobby != null)
            {
                int idx = hudRoot.IndexOf(lobby);
                if (idx >= 0) { hudRoot.Insert(idx, button); return; }
            }
            root.Add(button);
        }

        static void MountOverlay(VisualElement root, VisualElement overlay)
        {
            var hudRoot = root.Q("hud-root");
            var settingsOverlay = hudRoot?.Q("settings-overlay");
            if (hudRoot != null && settingsOverlay != null)
            {
                int idx = hudRoot.IndexOf(settingsOverlay);
                if (idx >= 0) { hudRoot.Insert(idx, overlay); return; }
            }
            root.Add(overlay);
        }

        public void Open(RoundEventId eventId = RoundEventId.None)
        {
            if (eventId != RoundEventId.None)
                SelectEvent(eventId);
            if (isOpen) return;
            onBeforeOpen?.Invoke();
            isOpen = true;
            HudChrome.SetDisplay(backdrop, true);
        }

        public void Toggle()
        {
            GameAudioManager.PlayUiClick();
            if (isOpen) Close();
            else Open();
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            HudChrome.SetDisplay(backdrop, false);
        }

        public void Update(bool hideTopLeftButton, bool drawerOpen, bool fpModeHud, bool fpBottomMinimap, bool perfStatsVisible, float perfStatsWidth = 0f)
        {
            int perfWidthBucket = perfStatsVisible ? Mathf.RoundToInt(perfStatsWidth) : 0;
            int sig = (hideTopLeftButton ? 1 : 0)
                | (drawerOpen ? 2 : 0)
                | (fpModeHud ? 4 : 0)
                | (fpBottomMinimap ? 8 : 0)
                | (perfStatsVisible ? 16 : 0)
                | (isOpen ? 32 : 0)
                | (perfWidthBucket << 6);
            if (sig == lastBtnSig) return;
            lastBtnSig = sig;

            HudChrome.SetDisplay(topLeftBtn, !hideTopLeftButton);
            if (!hideTopLeftButton)
            {
                float perfSpan = perfStatsVisible ? Mathf.Max(124f, perfStatsWidth) + 10f : 0f;
                float left = drawerOpen ? 342f
                    : fpModeHud ? ((fpBottomMinimap ? 42f : 196f) + perfSpan)
                    : (18f + perfSpan);
                float top = fpModeHud ? 11f : 13f;
                topLeftBtn.style.left = left;
                topLeftBtn.style.top = top;

                var border = isOpen
                    ? HudTheme.GoldBright
                    : new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.85f);
                var bg = isOpen
                    ? new Color(0.24f, 0.18f, 0.08f, 0.96f)
                    : new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.92f);
                topLeftBtn.style.backgroundColor = bg;
                HudChrome.BorderColor(topLeftBtn, border);
            }
        }

        void SelectEvent(RoundEventId id)
        {
            var entry = EventEncyclopediaCatalog.Find(id);
            if (entry == null) return;
            if (selectedId != entry.Id)
            {
                selectedId = entry.Id;
                detailHost.Clear();
                detailHost.Add(EventEncyclopediaCatalog.BuildEventStoryView(entry));
                detailScroll.scrollOffset = Vector2.zero;
            }

            for (int i = 0; i < sidebarButtons.Count; i++)
            {
                var (btnId, btn, accentBar) = sidebarButtons[i];
                bool active = btnId == selectedId;
                btn.style.backgroundColor = active
                    ? new Color(0.18f, 0.21f, 0.30f, 0.98f)
                    : HudTheme.PanelColor;
                HudChrome.BorderColor(btn, active ? HudTheme.Gold : HudTheme.Line);
                accentBar.style.backgroundColor = active ? HudTheme.Gold : Color.clear;
            }
        }
    }
}
