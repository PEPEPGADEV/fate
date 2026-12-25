using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// In-game MOBA text chat overlay: click-through fading message feed during combat,
    /// Enter (Team) / Shift+Enter (All) / Tab channel toggle, scrollable history when open,
    /// and styled display of Alt+LMB status announcements.
    /// </summary>
    internal sealed class GameChatPanel
    {
        const int MaxHistory = 60;
        const int MaxIdleVisibleRows = 6;
        const float MessageVisibleSeconds = 8.0f;
        const float MessageFadeSeconds = 1.5f;

        sealed class ChatRowView
        {
            public VisualElement Root;
            public float ReceivedAt;
            public bool IsStatusPing;
            public bool ShownVisible = true;
            public float ShownOpacity = 1f;
        }

        readonly GameNet net;
        readonly VisualElement hudRoot;
        readonly VisualElement bottomCenterEl;
        readonly VisualElement panelRoot;
        readonly ScrollView logScroll;
        readonly VisualElement inputRow;
        readonly Button channelBtn;
        readonly TextField inputField;
        readonly Button sendBtn;
        readonly Label hintLabel;

        readonly List<ChatRowView> rows = new List<ChatRowView>(MaxHistory + 1);

        ChatChannel currentChannel = ChatChannel.Team;
        bool isInputOpen;
        bool isSuppressed;
        bool isLobbyRoomMode;
        bool isFfaMode;
        bool isSpectatorMode;
        bool scrollToBottomPending;
        int pendingFocusFrames;
        int lastToggleFrame = -1;
        int lastEscapeFrame = -1;
        int lastTabFrame = -1;
        int lastMatchSeq = -1;
        bool wasSessionActive;
        Unit cachedOwnUnit;

        public bool IsInputOpen => isInputOpen;
        public bool HandledEscapeThisFrame => lastEscapeFrame == Time.frameCount;

        public GameChatPanel(VisualElement root, GameNet net)
        {
            this.net = net;
            hudRoot = root?.Q("hud-root") ?? root;
            bottomCenterEl = hudRoot?.Q(className: "bottom-center");

            panelRoot = new VisualElement { name = "chat-panel", pickingMode = PickingMode.Ignore };
            panelRoot.AddToClassList("chat-panel");

            logScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "chat-log",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
                pickingMode = PickingMode.Ignore,
            };
            logScroll.AddToClassList("chat-log");
            SetScrollPicking(false);

            inputRow = new VisualElement { name = "chat-input-row", pickingMode = PickingMode.Position };
            inputRow.AddToClassList("chat-input-row");
            inputRow.style.display = DisplayStyle.None;

            channelBtn = new Button(OnChannelButtonClicked) { name = "chat-channel-btn", text = "КОМАНДА" };
            channelBtn.AddToClassList("chat-channel-btn");
            channelBtn.focusable = false;

            inputField = new TextField
            {
                name = "chat-input-field",
                maxLength = GameNet.MaxChatMessageLength,
                isDelayed = false,
            };
            inputField.AddToClassList("chat-input-field");
            inputField.textEdition.hidePlaceholderOnFocus = false;
            inputField.RegisterCallback<KeyDownEvent>(OnInputKeyDown, TrickleDown.TrickleDown);

            sendBtn = new Button(SubmitAndClose) { name = "chat-send-btn", text = "↵", tooltip = "Отправить (Enter)" };
            sendBtn.AddToClassList("chat-send-btn");
            sendBtn.focusable = false;

            inputRow.Add(channelBtn);
            inputRow.Add(inputField);
            inputRow.Add(sendBtn);

            hintLabel = new Label("Enter — отправить · Tab — канал · Alt+ЛКМ по умениям и предметам — в чат · Esc — закрыть")
            {
                name = "chat-hint",
                pickingMode = PickingMode.Ignore,
            };
            hintLabel.AddToClassList("chat-hint");
            hintLabel.style.display = DisplayStyle.None;

            panelRoot.Add(logScroll);
            panelRoot.Add(inputRow);
            panelRoot.Add(hintLabel);

            panelRoot.RegisterCallback<PointerDownEvent>(e =>
            {
                if (isInputOpen) e.StopPropagation();
            });

            if (root != null)
                HudChrome.MountInHudRoot(root, panelRoot, anchorBefore: "menu", fallbackAnchorBefore: "settings-overlay");

            RefreshChannelVisual();
            if (this.net != null)
                this.net.ChatMessageReceived += OnChatReceived;
        }

        public void Dispose()
        {
            if (net != null)
                net.ChatMessageReceived -= OnChatReceived;
            CloseInput(clearText: true);
            panelRoot?.RemoveFromHierarchy();
        }

        public void ClearHistory()
        {
            rows.Clear();
            logScroll?.Clear();
            scrollToBottomPending = false;
        }

        public bool TryCloseInput()
        {
            if (!isInputOpen) return false;
            lastEscapeFrame = Time.frameCount;
            lastToggleFrame = Time.frameCount;
            CloseInput(clearText: true);
            return true;
        }

        public bool ContainsPanelPoint(Vector2 panelPoint) =>
            isInputOpen && panelRoot != null && panelRoot.style.display != DisplayStyle.None && panelRoot.worldBound.Contains(panelPoint);

        public void Update(
            Simulation world,
            Unit own,
            Keyboard kb,
            Mouse mouse,
            bool visible,
            bool canOpenInput,
            bool drawerOpen,
            bool lobbyRoom,
            out bool consumedWheel)
        {
            consumedWheel = false;
            cachedOwnUnit = own;
            isLobbyRoomMode = lobbyRoom;
            isFfaMode = world != null && world.IsFreeForAll;
            isSpectatorMode = !lobbyRoom && net != null && net.Client != null && net.Client.OwnUnitId < 0;

            bool sessionActive = net != null && (net.Client != null || lobbyRoom || net.IsSoloSandbox);
            if (!sessionActive && wasSessionActive)
                ClearHistory();
            wasSessionActive = sessionActive;

            int matchSeq = world != null && world.Rounds.Enabled ? world.Rounds.FreshMatchSeq : -1;
            if (lastMatchSeq >= 0 && matchSeq >= 0 && matchSeq != lastMatchSeq)
                ClearHistory();
            if (matchSeq >= 0) lastMatchSeq = matchSeq;
            else if (!sessionActive) lastMatchSeq = -1;

            isSuppressed = !visible;
            if (!visible)
            {
                if (isInputOpen) CloseInput(clearText: true);
                HudChrome.SetDisplay(panelRoot, DisplayStyle.None);
                return;
            }

            HudChrome.SetDisplay(panelRoot, DisplayStyle.Flex);
            HudChrome.SetClass(panelRoot, "drawer-shifted", drawerOpen && !lobbyRoom);
            HudChrome.SetClass(panelRoot, "lobby-room-chat", lobbyRoom);
            bool rhythmActive = !lobbyRoom && bottomCenterEl != null && bottomCenterEl.ClassListContains("has-rhythm");
            HudChrome.SetClass(panelRoot, "rhythm-shifted", rhythmActive);

            if (isInputOpen)
            {
                if (pendingFocusFrames > 0)
                {
                    pendingFocusFrames--;
                    inputField.Focus();
                }

                if (mouse != null && panelRoot.panel != null)
                {
                    var screenPos = mouse.position.ReadValue();
                    var panelPos = RuntimePanelUtils.ScreenToPanel(
                        panelRoot.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
                    bool overChat = panelRoot.worldBound.Contains(panelPos);
                    if (overChat && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f)
                        consumedWheel = true;
                    if (!overChat && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                    {
                        lastToggleFrame = Time.frameCount;
                        CloseInput(clearText: false);
                    }
                }

                if (isInputOpen && kb != null && Time.frameCount != lastToggleFrame)
                {
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        lastToggleFrame = Time.frameCount;
                        SubmitAndClose();
                    }
                    else if (kb.tabKey.wasPressedThisFrame && Time.frameCount != lastTabFrame)
                    {
                        lastTabFrame = Time.frameCount;
                        ToggleChannel();
                        pendingFocusFrames = 1;
                    }
                }
            }
            else if (canOpenInput && kb != null && Time.frameCount != lastToggleFrame)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    bool shiftHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                    var startChannel = shiftHeld || isFfaMode || isSpectatorMode || lobbyRoom
                        ? ChatChannel.All
                        : ChatChannel.Team;
                    OpenInput(startChannel);
                }
            }

            if (scrollToBottomPending)
            {
                scrollToBottomPending = false;
                ScrollLogToBottom();
            }

            UpdateRowVisibility(Time.unscaledTime);
        }

        void OpenInput(ChatChannel channel)
        {
            currentChannel = channel;
            isInputOpen = true;
            lastToggleFrame = Time.frameCount;
            pendingFocusFrames = 2;

            panelRoot.pickingMode = PickingMode.Position;
            HudChrome.SetClass(panelRoot, "open", true);
            SetScrollPicking(true);
            logScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            HudChrome.SetDisplay(inputRow, DisplayStyle.Flex);
            HudChrome.SetDisplay(hintLabel, DisplayStyle.Flex);
            RefreshChannelVisual();
            inputField.Focus();
            scrollToBottomPending = true;
            UpdateRowVisibility(Time.unscaledTime);
        }

        void CloseInput(bool clearText)
        {
            if (!isInputOpen) return;
            isInputOpen = false;
            pendingFocusFrames = 0;

            if (clearText && inputField != null)
                inputField.SetValueWithoutNotify("");
            inputField?.Blur();

            panelRoot.pickingMode = PickingMode.Ignore;
            HudChrome.SetClass(panelRoot, "open", false);
            SetScrollPicking(false);
            logScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            HudChrome.SetDisplay(inputRow, DisplayStyle.None);
            HudChrome.SetDisplay(hintLabel, DisplayStyle.None);
            UpdateRowVisibility(Time.unscaledTime);
        }

        void SetScrollPicking(bool interactive)
        {
            if (logScroll == null) return;
            var mode = interactive ? PickingMode.Position : PickingMode.Ignore;
            logScroll.pickingMode = mode;
            if (logScroll.contentViewport != null) logScroll.contentViewport.pickingMode = mode;
            if (logScroll.contentContainer != null) logScroll.contentContainer.pickingMode = mode;
        }

        void OnChannelButtonClicked()
        {
            GameAudioManager.PlayUiClick();
            ToggleChannel();
            pendingFocusFrames = 1;
            inputField?.Focus();
        }

        void ToggleChannel()
        {
            currentChannel = currentChannel == ChatChannel.All ? ChatChannel.Team : ChatChannel.All;
            RefreshChannelVisual();
        }

        void RefreshChannelVisual()
        {
            if (channelBtn == null) return;
            bool isAll = currentChannel == ChatChannel.All;
            string label = isAll ? "ВСЕМ" : isSpectatorMode ? "НАБЛ." : "КОМАНДА";
            channelBtn.text = label;
            HudChrome.SetClass(channelBtn, "channel-all", isAll);
            HudChrome.SetClass(channelBtn, "channel-team", !isAll);
            if (inputField != null)
            {
                inputField.textEdition.placeholder = isAll
                    ? "Сообщение всем..."
                    : isSpectatorMode
                        ? "Сообщение наблюдателям..."
                        : "Сообщение команде...";
            }
        }

        void OnInputKeyDown(KeyDownEvent e)
        {
            if (!isInputOpen) return;
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                e.StopPropagation();
                if (Time.frameCount != lastToggleFrame)
                {
                    lastToggleFrame = Time.frameCount;
                    SubmitAndClose();
                }
                return;
            }
            if (e.keyCode == KeyCode.Escape)
            {
                e.StopPropagation();
                lastEscapeFrame = Time.frameCount;
                lastToggleFrame = Time.frameCount;
                CloseInput(clearText: true);
                return;
            }
            if (e.keyCode == KeyCode.Tab)
            {
                e.StopPropagation();
                if (Time.frameCount != lastTabFrame)
                {
                    lastTabFrame = Time.frameCount;
                    ToggleChannel();
                }
                pendingFocusFrames = 1;
                inputField?.Focus();
            }
        }

        void SubmitAndClose()
        {
            string raw = inputField != null ? inputField.value : "";
            var channel = currentChannel;
            string body = ParseChannelPrefix(raw, ref channel);
            if (!string.IsNullOrWhiteSpace(body))
                net?.SendChatMessage(body, channel, ChatMessageKind.PlayerText);
            CloseInput(clearText: true);
        }

        internal static string ParseChannelPrefix(string raw, ref ChatChannel channel)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string trimmed = raw.Trim();
            if (trimmed.StartsWith("/all ", StringComparison.OrdinalIgnoreCase))
            {
                channel = ChatChannel.All;
                return trimmed.Substring(5).Trim();
            }
            if (trimmed.StartsWith("/a ", StringComparison.OrdinalIgnoreCase))
            {
                channel = ChatChannel.All;
                return trimmed.Substring(3).Trim();
            }
            if (trimmed.StartsWith("/team ", StringComparison.OrdinalIgnoreCase))
            {
                channel = ChatChannel.Team;
                return trimmed.Substring(6).Trim();
            }
            if (trimmed.StartsWith("/t ", StringComparison.OrdinalIgnoreCase))
            {
                channel = ChatChannel.Team;
                return trimmed.Substring(3).Trim();
            }
            return trimmed;
        }

        void OnChatReceived(ChatBroadcast msg)
        {
            if (logScroll == null) return;
            bool isPing = msg.Kind == (byte)ChatMessageKind.StatusPing;
            var ch = (ChatChannel)msg.Channel;

            var rowEl = new VisualElement { pickingMode = PickingMode.Ignore };
            rowEl.AddToClassList("chat-row");
            if (isPing) rowEl.AddToClassList("chat-row-ping");
            if (ch == ChatChannel.All) rowEl.AddToClassList("chat-row-all");
            if (ch == ChatChannel.System) rowEl.AddToClassList("chat-row-system");

            var accentColor = ResolveSenderColor(msg, ch);
            rowEl.style.borderLeftColor = accentColor;

            // Optional hero portrait thumbnail.
            if (!string.IsNullOrEmpty(msg.HeroLoadout) && ch != ChatChannel.System)
            {
                var heroVis = HeroVisual.For(msg.HeroLoadout);
                if (heroVis?.PortraitTexture != null)
                {
                    var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
                    iconEl.AddToClassList("chat-hero-icon");
                    iconEl.style.backgroundImage = new StyleBackground(heroVis.PortraitTexture);
                    iconEl.style.borderTopColor = accentColor;
                    iconEl.style.borderBottomColor = accentColor;
                    iconEl.style.borderLeftColor = accentColor;
                    iconEl.style.borderRightColor = accentColor;
                    rowEl.Add(iconEl);
                }
            }

            if (ch == ChatChannel.All)
            {
                var tag = new Label("[ВСЕМ]") { pickingMode = PickingMode.Ignore, enableRichText = false };
                tag.AddToClassList("chat-tag");
                tag.AddToClassList("chat-tag-all");
                rowEl.Add(tag);
            }
            else if (ch == ChatChannel.Team && msg.Team >= 2)
            {
                var tag = new Label("[НАБЛ.]") { pickingMode = PickingMode.Ignore, enableRichText = false };
                tag.AddToClassList("chat-tag");
                tag.AddToClassList("chat-tag-spec");
                rowEl.Add(tag);
            }
            else if (ch == ChatChannel.Team && !isPing)
            {
                var tag = new Label("[КОМ]") { pickingMode = PickingMode.Ignore, enableRichText = false };
                tag.AddToClassList("chat-tag");
                tag.AddToClassList("chat-tag-team");
                rowEl.Add(tag);
            }

            if (ch != ChatChannel.System)
            {
                string senderDisplay = FormatSenderLabel(msg);
                var senderLbl = new Label(senderDisplay) { pickingMode = PickingMode.Ignore, enableRichText = false };
                senderLbl.AddToClassList("chat-sender");
                senderLbl.style.color = accentColor;
                rowEl.Add(senderLbl);
            }

            string bodyText = isPing ? $"▸ {msg.Text}" : msg.Text;
            var bodyLbl = new Label(bodyText) { pickingMode = PickingMode.Ignore, enableRichText = false };
            bodyLbl.AddToClassList("chat-body");
            if (isPing) bodyLbl.AddToClassList("chat-body-ping");
            rowEl.Add(bodyLbl);

            logScroll.Add(rowEl);
            rows.Add(new ChatRowView
            {
                Root = rowEl,
                ReceivedAt = Time.unscaledTime,
                IsStatusPing = isPing,
                ShownVisible = true,
                ShownOpacity = 1f,
            });

            while (rows.Count > MaxHistory)
            {
                rows[0].Root.RemoveFromHierarchy();
                rows.RemoveAt(0);
            }

            scrollToBottomPending = true;
            if (!isSuppressed)
                GameAudioManager.PlayChatMessage(isPing);
            UpdateRowVisibility(Time.unscaledTime);
        }

        static string FormatSenderLabel(in ChatBroadcast msg)
        {
            string name = string.IsNullOrWhiteSpace(msg.SenderName) ? "Игрок" : msg.SenderName;
            if (!string.IsNullOrEmpty(msg.HeroLoadout))
            {
                var hv = HeroVisual.For(msg.HeroLoadout);
                if (!string.IsNullOrEmpty(hv?.ShortName) && hv.ShortName != "ГЕРОЙ")
                    return $"{name} ({hv.ShortName}):";
            }
            return $"{name}:";
        }

        Color ResolveSenderColor(in ChatBroadcast msg, ChatChannel ch)
        {
            if (ch == ChatChannel.System) return HudTheme.GoldBright;
            if (msg.Team >= 2) return new Color(0.84f, 0.76f, 0.98f, 1f);

            bool isOwn = (net != null && net.OwnSlotIndex >= 0 && msg.SenderSlotIndex == net.OwnSlotIndex)
                || (cachedOwnUnit != null && msg.SenderUnitId >= 0 && msg.SenderUnitId == cachedOwnUnit.Id);
            if (isOwn) return new Color(0.46f, 0.94f, 0.62f, 1f);

            int viewerTeam = cachedOwnUnit != null ? cachedOwnUnit.Team : ResolveOwnLobbyTeam();
            if (viewerTeam >= 0 && viewerTeam <= 1 && !isFfaMode)
            {
                bool isAlly = msg.Team == viewerTeam;
                return isAlly
                    ? new Color(0.44f, 0.80f, 1.00f, 1f)
                    : new Color(1.00f, 0.46f, 0.48f, 1f);
            }

            return msg.Team == 0
                ? new Color(0.44f, 0.80f, 1.00f, 1f)
                : new Color(1.00f, 0.46f, 0.48f, 1f);
        }

        int ResolveOwnLobbyTeam()
        {
            if (net == null || net.OwnSlotIndex < 0) return -1;
            var slots = net.LobbySlots;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].SlotIndex == net.OwnSlotIndex)
                    return slots[i].Team;
            return -1;
        }

        void ScrollLogToBottom()
        {
            if (logScroll == null) return;
            logScroll.schedule.Execute(() =>
            {
                if (logScroll?.verticalScroller != null)
                    logScroll.scrollOffset = new Vector2(0f, logScroll.verticalScroller.highValue + 1000f);
            });
        }

        void UpdateRowVisibility(float now)
        {
            int count = rows.Count;
            int minIdleIndex = Math.Max(0, count - MaxIdleVisibleRows);
            for (int i = 0; i < count; i++)
            {
                var row = rows[i];
                bool show;
                float opacity;
                if (isInputOpen)
                {
                    show = true;
                    opacity = 1f;
                }
                else if (i < minIdleIndex)
                {
                    show = false;
                    opacity = 0f;
                }
                else
                {
                    float age = now - row.ReceivedAt;
                    if (age < MessageVisibleSeconds)
                    {
                        show = true;
                        opacity = 1f;
                    }
                    else if (age < MessageVisibleSeconds + MessageFadeSeconds)
                    {
                        show = true;
                        opacity = Mathf.Clamp01(1f - (age - MessageVisibleSeconds) / MessageFadeSeconds);
                    }
                    else
                    {
                        show = false;
                        opacity = 0f;
                    }
                }

                if (show != row.ShownVisible)
                {
                    row.ShownVisible = show;
                    HudChrome.SetDisplay(row.Root, show ? DisplayStyle.Flex : DisplayStyle.None);
                }
                if (show && Mathf.Abs(opacity - row.ShownOpacity) > 0.015f)
                {
                    row.ShownOpacity = opacity;
                    row.Root.style.opacity = opacity;
                }
            }
        }
    }
}
