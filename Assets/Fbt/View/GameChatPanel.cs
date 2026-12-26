using System;
using System.Collections.Generic;
using System.Text;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    internal enum ChatPlacementMode : byte
    {
        Match = 0,
        LobbyPreMatch = 1,
        LobbyDraft = 2,
        Podium = 3,
    }

    /// <summary>
    /// In-game &amp; lobby MOBA text chat overlay: click-through feathered combat feed above the minimap,
    /// context-aware placement across Match / First-Person / Pre-Match / Draft / Podium layouts,
    /// style-polymorphic <see cref="ChamferFrame"/> open window (Grimoire / Nocturne / Chaldea),
    /// interactive channel tabs, Alt+LMB tactical status formatting, and live slash-prefix feedback.
    /// </summary>
    internal sealed class GameChatPanel
    {
        const int MaxHistory = 60;
        const int MaxIdleVisibleRows = 5;
        const int MaxCompactIdleVisibleRows = 4;
        const float MessageVisibleSeconds = 8.5f;
        const float MessageFadeSeconds = 1.8f;
        const int CharCounterThreshold = 120;
        const float ScrolledUpTolerance = 22f;

        sealed class ChatRowView
        {
            public VisualElement Root;
            public ChatRowScrim Scrim;
            public Label TimeLabel;
            public float ReceivedAt;
            public bool IsStatusPing;
            public bool ShownVisible = true;
            public float ShownOpacity = 1f;
        }

        /// <summary>
        /// Procedural Painter2D/mesh row backdrop that renders a feathered left-to-right dark gradient scrim
        /// in idle combat mode (high legibility on both night asphalt and Winter snow without boxy frames)
        /// and a crisp theme-aware tinted plate when the chat window is open.
        /// </summary>
        sealed class ChatRowScrim : VisualElement
        {
            readonly Color accentColor;
            readonly ChatChannel channel;
            readonly bool isPing;
            bool isOpen;

            public ChatRowScrim(Color accentColor, ChatChannel channel, bool isPing)
            {
                this.accentColor = accentColor;
                this.channel = channel;
                this.isPing = isPing;
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0f;
                style.right = 0f;
                style.top = 0f;
                style.bottom = 0f;
                HudStyleEngine.RegisterPainted(this);
                generateVisualContent += Draw;
            }

            public void SetOpen(bool open)
            {
                if (isOpen == open) return;
                isOpen = open;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect;
                if (r.width <= 4f || r.height <= 2f) return;

                ref readonly var spec = ref HudStyleEngine.Current;
                Color baseDark = ResolveBaseTint(spec.Style);
                Color wash = ResolveAccentWash(spec.Style);

                if (isOpen)
                {
                    Color fillLeft = Color.Lerp(baseDark, wash, wash.a);
                    fillLeft.a = isPing || channel == ChatChannel.System ? 0.62f : 0.44f;
                    Color fillRight = new Color(fillLeft.r, fillLeft.g, fillLeft.b, fillLeft.a * 0.58f);
                    ChamferFrame.DrawQuadGradient(ctx,
                        new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin),
                        new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax),
                        fillLeft, fillRight, fillRight, fillLeft);

                    if (isPing || channel == ChatChannel.System)
                    {
                        Color topRule = new Color(accentColor.r, accentColor.g, accentColor.b, 0.24f);
                        GradientBar.FillSolidRect(ctx, new Rect(r.xMin, r.yMin, r.width * 0.85f, 1f), topRule);
                    }
                }
                else
                {
                    // Smooth 3-stop horizontal fade scrim: strong contrast across full text span (even over bright Winter snow),
                    // feathering cleanly to transparent on the right tail instead of a hard rectangular box.
                    Color c0 = Color.Lerp(baseDark, wash, wash.a * 0.85f);
                    c0.a = isPing || channel == ChatChannel.System ? 0.84f : 0.78f;
                    Color c1 = new Color(c0.r, c0.g, c0.b, c0.a * 0.86f);
                    Color c2 = new Color(c0.r, c0.g, c0.b, 0f);

                    float xMid = r.xMin + r.width * 0.84f;
                    ChamferFrame.DrawQuadGradient(ctx,
                        new Vector2(r.xMin, r.yMin), new Vector2(xMid, r.yMin),
                        new Vector2(xMid, r.yMax), new Vector2(r.xMin, r.yMax),
                        c0, c1, c1, c0);
                    ChamferFrame.DrawQuadGradient(ctx,
                        new Vector2(xMid, r.yMin), new Vector2(r.xMax, r.yMin),
                        new Vector2(r.xMax, r.yMax), new Vector2(xMid, r.yMax),
                        c1, c2, c2, c1);
                }

                // Crisp left accent bar + subtle glow bleed for pings & system notices.
                float barW = isPing || channel == ChatChannel.System ? 3f : 2.5f;
                Color barCol = new Color(accentColor.r, accentColor.g, accentColor.b, isOpen ? 0.94f : 0.90f);
                GradientBar.FillSolidRect(ctx, new Rect(r.xMin, r.yMin + 1f, barW, Mathf.Max(1f, r.height - 2f)), barCol);

                if (isPing || channel == ChatChannel.System)
                {
                    Color bleedL = new Color(accentColor.r, accentColor.g, accentColor.b, 0.20f);
                    Color bleedR = new Color(accentColor.r, accentColor.g, accentColor.b, 0f);
                    float bleedW = Mathf.Min(56f, r.width * 0.22f);
                    ChamferFrame.DrawQuadGradient(ctx,
                        new Vector2(r.xMin + barW, r.yMin), new Vector2(r.xMin + barW + bleedW, r.yMin),
                        new Vector2(r.xMin + barW + bleedW, r.yMax), new Vector2(r.xMin + barW, r.yMax),
                        bleedL, bleedR, bleedR, bleedL);
                }
            }

            static Color ResolveBaseTint(HudVisualStyle style) => style switch
            {
                HudVisualStyle.Nocturne => new Color(0.025f, 0.045f, 0.088f, 1f),
                HudVisualStyle.NocturneCrimson => new Color(0.075f, 0.022f, 0.036f, 1f),
                HudVisualStyle.NocturneSakura => new Color(0.058f, 0.030f, 0.100f, 1f),
                HudVisualStyle.Chaldea => new Color(0.050f, 0.068f, 0.102f, 1f),
                _ => new Color(0.032f, 0.044f, 0.082f, 1f),
            };

            Color ResolveAccentWash(HudVisualStyle style)
            {
                if (channel == ChatChannel.System)
                    return new Color(0.32f, 0.24f, 0.08f, 0.42f);
                if (isPing)
                {
                    return style switch
                    {
                        HudVisualStyle.Nocturne => new Color(0.06f, 0.24f, 0.34f, 0.38f),
                        HudVisualStyle.NocturneCrimson => new Color(0.34f, 0.09f, 0.14f, 0.40f),
                        HudVisualStyle.NocturneSakura => new Color(0.24f, 0.10f, 0.34f, 0.40f),
                        _ => new Color(0.26f, 0.20f, 0.07f, 0.38f),
                    };
                }
                if (channel == ChatChannel.All)
                    return new Color(0.22f, 0.17f, 0.07f, 0.22f);
                return Color.clear;
            }
        }

        readonly GameNet net;
        readonly VisualElement hudRoot;
        readonly VisualElement panelRoot;
        readonly VisualElement openFrameHost;
        readonly VisualElement headerRow;
        readonly Label headerTitle;
        readonly Button teamTabBtn;
        readonly Button allTabBtn;
        readonly Button closeBtn;
        readonly ScrollView logScroll;
        readonly Label emptyLabel;
        readonly Button jumpBottomBtn;
        readonly VisualElement dockBar;
        readonly Label dockChannelPill;
        readonly Label dockPromptLabel;
        readonly VisualElement inputRow;
        readonly Button channelBtn;
        readonly TextField inputField;
        readonly Label charCountLabel;
        readonly Button sendBtn;
        readonly VisualElement hintRow;

        readonly List<ChatRowView> rows = new List<ChatRowView>(MaxHistory + 1);

        ChatChannel currentChannel = ChatChannel.Team;
        ChatChannel effectiveChannel = ChatChannel.Team;
        ChatPlacementMode placementMode = ChatPlacementMode.Match;
        bool isInputOpen;
        bool isSuppressed;
        bool isFfaMode;
        bool isSpectatorMode;
        bool scrollToBottomPending;
        bool isScrolledUp;
        int unreadWhileScrolledUp;
        int pendingFocusFrames;
        int lastToggleFrame = -1;
        int lastEscapeFrame = -1;
        int lastTabFrame = -1;
        int lastMatchSeq = -1;
        bool wasSessionActive;
        Unit cachedOwnUnit;
        Simulation cachedWorld;

        public bool IsInputOpen => isInputOpen;
        public bool HandledEscapeThisFrame => lastEscapeFrame == Time.frameCount;

        bool IsSocialMode => placementMode != ChatPlacementMode.Match;

        public GameChatPanel(VisualElement root, GameNet net)
        {
            this.net = net;
            hudRoot = root?.Q("hud-root") ?? root;

            panelRoot = new VisualElement { name = "chat-panel", pickingMode = PickingMode.Ignore };
            panelRoot.AddToClassList("chat-panel");

            // Architectural style-polymorphic backdrop shown only while open.
            openFrameHost = new VisualElement { name = "chat-frame-host", pickingMode = PickingMode.Ignore };
            openFrameHost.AddToClassList("chat-frame-host");
            openFrameHost.style.display = DisplayStyle.None;
            ChamferFrame.Attach(openFrameHost, cut: 10f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.06f);
            panelRoot.Add(openFrameHost);

            // Header bar (visible when open): style emblem + display title + channel switcher tabs + close button.
            headerRow = new VisualElement { name = "chat-header", pickingMode = PickingMode.Position };
            headerRow.AddToClassList("chat-header");
            headerRow.style.display = DisplayStyle.None;

            var headerLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            headerLeft.AddToClassList("chat-header-left");
            var headerEmblem = new VisualElement { pickingMode = PickingMode.Ignore };
            headerEmblem.AddToClassList("chat-header-emblem");
            headerTitle = new Label("ЧАТ") { name = "chat-header-title", pickingMode = PickingMode.Ignore };
            headerTitle.AddToClassList("chat-header-title");
            headerLeft.Add(headerEmblem);
            headerLeft.Add(headerTitle);

            var headerRight = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRight.AddToClassList("chat-header-right");

            var tabsHost = new VisualElement { name = "chat-channel-tabs", pickingMode = PickingMode.Position };
            tabsHost.AddToClassList("chat-channel-tabs");

            teamTabBtn = new Button(() => SelectChannelFromUi(ChatChannel.Team)) { name = "chat-tab-team", text = "КОМАНДА" };
            teamTabBtn.AddToClassList("chat-tab-btn");
            teamTabBtn.AddToClassList("tab-team");
            teamTabBtn.focusable = false;

            allTabBtn = new Button(() => SelectChannelFromUi(ChatChannel.All)) { name = "chat-tab-all", text = "ВСЕМ" };
            allTabBtn.AddToClassList("chat-tab-btn");
            allTabBtn.AddToClassList("tab-all");
            allTabBtn.focusable = false;

            tabsHost.Add(teamTabBtn);
            tabsHost.Add(allTabBtn);

            closeBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                lastToggleFrame = Time.frameCount;
                CloseInput(clearText: true);
            })
            {
                name = "chat-close-btn",
                text = "✕",
                tooltip = "Закрыть чат (Esc)",
            };
            closeBtn.AddToClassList("chat-close-btn");
            closeBtn.focusable = false;

            headerRight.Add(tabsHost);
            headerRight.Add(closeBtn);
            headerRow.Add(headerLeft);
            headerRow.Add(headerRight);

            // Scrollable message feed.
            logScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "chat-log",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
                pickingMode = PickingMode.Ignore,
            };
            logScroll.AddToClassList("chat-log");
            if (logScroll.verticalScroller != null)
                logScroll.verticalScroller.valueChanged += OnScrollValueChanged;
            logScroll.contentContainer?.RegisterCallback<GeometryChangedEvent>(OnLogGeometryChanged);
            logScroll.contentViewport?.RegisterCallback<GeometryChangedEvent>(OnLogGeometryChanged);
            SetScrollPicking(false);

            emptyLabel = new Label("Сообщений пока нет · Alt+ЛКМ по умениям, предметам или часам — в чат")
            {
                name = "chat-empty",
                pickingMode = PickingMode.Ignore,
            };
            emptyLabel.AddToClassList("chat-empty");
            emptyLabel.style.display = DisplayStyle.None;
            logScroll.Add(emptyLabel);

            // Floating jump-to-bottom indicator when scrolled up in history.
            jumpBottomBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                ScrollLogToBottom();
            })
            {
                name = "chat-jump-btn",
                text = "↓ К последним",
            };
            jumpBottomBtn.AddToClassList("chat-jump-btn");
            jumpBottomBtn.focusable = false;
            jumpBottomBtn.style.display = DisplayStyle.None;

            // Docked discoverable launcher bar shown only in Lobby PreMatch / Draft / Podium when closed.
            dockBar = new VisualElement { name = "chat-dock-bar", pickingMode = PickingMode.Position };
            dockBar.AddToClassList("chat-dock-bar");
            dockBar.style.display = DisplayStyle.None;

            dockChannelPill = new Label("ВСЕМ") { pickingMode = PickingMode.Ignore };
            dockChannelPill.AddToClassList("chat-dock-channel");
            dockPromptLabel = new Label("Написать в чат...") { pickingMode = PickingMode.Ignore };
            dockPromptLabel.AddToClassList("chat-dock-prompt");
            var dockKeycap = new Label("Enter") { pickingMode = PickingMode.Ignore };
            dockKeycap.AddToClassList("chat-dock-key");
            dockBar.Add(dockChannelPill);
            dockBar.Add(dockPromptLabel);
            dockBar.Add(dockKeycap);
            dockBar.RegisterCallback<PointerDownEvent>(OnDockBarClicked);

            // Interactive input row (visible when open).
            inputRow = new VisualElement { name = "chat-input-row", pickingMode = PickingMode.Position };
            inputRow.AddToClassList("chat-input-row");
            inputRow.style.display = DisplayStyle.None;

            channelBtn = new Button(OnChannelButtonClicked) { name = "chat-channel-btn", text = "КОМАНДА" };
            channelBtn.AddToClassList("chat-channel-btn");
            channelBtn.focusable = false;

            var inputWrap = new VisualElement { pickingMode = PickingMode.Position };
            inputWrap.AddToClassList("chat-input-wrap");

            inputField = new TextField
            {
                name = "chat-input-field",
                maxLength = GameNet.MaxChatMessageLength,
                isDelayed = false,
            };
            inputField.AddToClassList("chat-input-field");
            inputField.textEdition.hidePlaceholderOnFocus = false;
            inputField.RegisterCallback<KeyDownEvent>(OnInputKeyDown, TrickleDown.TrickleDown);
            inputField.RegisterValueChangedCallback(OnInputValueChanged);

            charCountLabel = new Label("") { name = "chat-char-count", pickingMode = PickingMode.Ignore };
            charCountLabel.AddToClassList("chat-char-count");
            charCountLabel.style.display = DisplayStyle.None;

            inputWrap.Add(inputField);
            inputWrap.Add(charCountLabel);

            sendBtn = new Button(SubmitAndClose) { name = "chat-send-btn", text = "↵", tooltip = "Отправить (Enter)" };
            sendBtn.AddToClassList("chat-send-btn");
            sendBtn.focusable = false;

            inputRow.Add(channelBtn);
            inputRow.Add(inputWrap);
            inputRow.Add(sendBtn);

            // Compact single-line hotkey legend.
            hintRow = BuildHintRow();
            hintRow.style.display = DisplayStyle.None;

            panelRoot.Add(headerRow);
            panelRoot.Add(logScroll);
            panelRoot.Add(jumpBottomBtn);
            panelRoot.Add(dockBar);
            panelRoot.Add(inputRow);
            panelRoot.Add(hintRow);

            panelRoot.RegisterCallback<PointerDownEvent>(e =>
            {
                if (isInputOpen) e.StopPropagation();
            });

            HudChrome.AllowModifierClicks(panelRoot);

            if (root != null)
                HudChrome.MountInHudRoot(root, panelRoot, anchorBefore: "menu", fallbackAnchorBefore: "settings-overlay");

            RefreshChannelVisual();
            if (this.net != null)
                this.net.ChatMessageReceived += OnChatReceived;
        }

        static VisualElement BuildHintRow()
        {
            var row = new VisualElement { name = "chat-hint", pickingMode = PickingMode.Ignore };
            row.AddToClassList("chat-hint-row");

            var left = new VisualElement { pickingMode = PickingMode.Ignore };
            left.AddToClassList("chat-hint-group");
            AddHintItem(left, "Tab", "канал");
            AddHintItem(left, "Shift+Enter", "всем");
            AddHintItem(left, "Alt+ЛКМ", "статус");

            var right = new VisualElement { pickingMode = PickingMode.Ignore };
            right.AddToClassList("chat-hint-group");
            AddHintItem(right, "Esc", "закрыть", isLast: true);

            row.Add(left);
            row.Add(right);
            return row;
        }

        static void AddHintItem(VisualElement parent, string key, string desc, bool isLast = false)
        {
            var item = new VisualElement { pickingMode = PickingMode.Ignore };
            item.AddToClassList("chat-hint-item");
            if (isLast) item.AddToClassList("last");

            var k = new Label(key) { pickingMode = PickingMode.Ignore };
            k.AddToClassList("chat-hint-key");
            var d = new Label(desc) { pickingMode = PickingMode.Ignore };
            d.AddToClassList("chat-hint-text");

            item.Add(k);
            item.Add(d);
            parent.Add(item);
        }

        public void Dispose()
        {
            if (net != null)
                net.ChatMessageReceived -= OnChatReceived;
            if (logScroll?.verticalScroller != null)
                logScroll.verticalScroller.valueChanged -= OnScrollValueChanged;
            logScroll?.contentContainer?.UnregisterCallback<GeometryChangedEvent>(OnLogGeometryChanged);
            logScroll?.contentViewport?.UnregisterCallback<GeometryChangedEvent>(OnLogGeometryChanged);
            CloseInput(clearText: true);
            panelRoot?.RemoveFromHierarchy();
        }

        public void ClearHistory()
        {
            for (int i = 0; i < rows.Count; i++)
                rows[i].Root?.RemoveFromHierarchy();
            rows.Clear();
            scrollToBottomPending = false;
            isScrolledUp = false;
            unreadWhileScrolledUp = 0;
            UpdateEmptyAndJumpState();
        }

        public bool TryCloseInput()
        {
            if (!isInputOpen) return false;
            lastEscapeFrame = Time.frameCount;
            lastToggleFrame = Time.frameCount;
            CloseInput(clearText: true);
            return true;
        }

        public bool ContainsPanelPoint(Vector2 panelPoint)
        {
            if (panelRoot == null || panelRoot.style.display == DisplayStyle.None) return false;
            if (isInputOpen) return panelRoot.worldBound.Contains(panelPoint);
            return IsSocialMode && dockBar != null && dockBar.style.display != DisplayStyle.None
                && dockBar.worldBound.Contains(panelPoint);
        }

        public void Update(
            Simulation world,
            Unit own,
            Keyboard kb,
            Mouse mouse,
            bool visible,
            bool canOpenInput,
            bool drawerOpen,
            ChatPlacementMode mode,
            out bool consumedWheel)
        {
            consumedWheel = false;
            cachedWorld = world;
            cachedOwnUnit = own;
            placementMode = mode;

            bool inLobby = mode == ChatPlacementMode.LobbyPreMatch || mode == ChatPlacementMode.LobbyDraft;
            bool nextFfa = world != null && world.IsFreeForAll && mode == ChatPlacementMode.Match;
            bool nextSpec = !inLobby && net != null && net.Client != null && net.Client.OwnUnitId < 0;
            bool modeChanged = nextFfa != isFfaMode || nextSpec != isSpectatorMode;
            isFfaMode = nextFfa;
            isSpectatorMode = nextSpec;

            bool sessionActive = net != null && (net.Client != null || inLobby || net.IsSoloSandbox);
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
            HudChrome.SetClass(panelRoot, "drawer-shifted", drawerOpen && mode == ChatPlacementMode.Match);
            HudChrome.SetClass(panelRoot, "lobby-prematch-chat", mode == ChatPlacementMode.LobbyPreMatch);
            HudChrome.SetClass(panelRoot, "lobby-draft-chat", mode == ChatPlacementMode.LobbyDraft);
            HudChrome.SetClass(panelRoot, "podium-chat", mode == ChatPlacementMode.Podium);
            HudChrome.SetClass(panelRoot, "social-docked", IsSocialMode);

            bool showDock = !isInputOpen && IsSocialMode && canOpenInput;
            HudChrome.SetDisplay(dockBar, showDock ? DisplayStyle.Flex : DisplayStyle.None);
            if (showDock || modeChanged)
                RefreshDockPrompt();
            if (modeChanged && isInputOpen)
                RefreshChannelVisual();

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
                    OpenInput(ResolveDefaultChannel(shiftHeld));
                }
            }

            if (scrollToBottomPending)
            {
                scrollToBottomPending = false;
                ScrollLogToBottom();
            }

            UpdateRowVisibility(Time.unscaledTime);
        }

        ChatChannel ResolveDefaultChannel(bool shiftHeld)
        {
            if (shiftHeld || isFfaMode || isSpectatorMode
                || placementMode == ChatPlacementMode.LobbyPreMatch
                || placementMode == ChatPlacementMode.Podium)
                return ChatChannel.All;
            return ChatChannel.Team;
        }

        void OnDockBarClicked(PointerDownEvent e)
        {
            if (e.button != 0 || isInputOpen) return;
            e.StopPropagation();
            GameAudioManager.PlayUiClick();
            OpenInput(ResolveDefaultChannel(e.shiftKey));
        }

        void RefreshDockPrompt()
        {
            if (dockChannelPill == null || dockPromptLabel == null) return;
            var def = ResolveDefaultChannel(shiftHeld: false);
            bool isAll = def == ChatChannel.All;
            dockChannelPill.text = isAll ? "ВСЕМ" : isSpectatorMode ? "НАБЛ." : "КОМ.";
            HudChrome.SetClass(dockChannelPill, "channel-all", isAll);
            HudChrome.SetClass(dockChannelPill, "channel-team", !isAll && !isSpectatorMode);
            HudChrome.SetClass(dockChannelPill, "channel-spec", !isAll && isSpectatorMode);
            dockPromptLabel.text = placementMode == ChatPlacementMode.LobbyDraft
                ? (isAll ? "Написать в общий чат..." : "Обсудить пик с командой...")
                : "Написать в чат...";
        }

        internal void SetOpenStateForPreview(bool open, ChatChannel channel = ChatChannel.Team)
        {
            if (open) OpenInput(channel);
            else CloseInput(clearText: true);
        }

        void OpenInput(ChatChannel channel)
        {
            currentChannel = isFfaMode ? ChatChannel.All : channel;
            isInputOpen = true;
            lastToggleFrame = Time.frameCount;
            pendingFocusFrames = 2;

            panelRoot.pickingMode = PickingMode.Position;
            HudChrome.SetClass(panelRoot, "open", true);
            HudChrome.SetDisplay(openFrameHost, DisplayStyle.Flex);
            HudChrome.SetDisplay(headerRow, DisplayStyle.Flex);
            HudChrome.SetDisplay(dockBar, DisplayStyle.None);
            HudChrome.SetDisplay(inputRow, DisplayStyle.Flex);
            HudChrome.SetDisplay(hintRow, DisplayStyle.Flex);

            SetScrollPicking(true);
            logScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            SetRowsOpenState(true);
            RefreshChannelVisual();
            RefreshCharCounter(inputField != null ? inputField.value : "");
            UpdateEmptyAndJumpState();
            inputField.Focus();
            scrollToBottomPending = true;
            UpdateRowVisibility(Time.unscaledTime);
        }

        void CloseInput(bool clearText)
        {
            if (!isInputOpen) return;
            isInputOpen = false;
            pendingFocusFrames = 0;
            isScrolledUp = false;
            unreadWhileScrolledUp = 0;

            if (clearText && inputField != null)
                inputField.SetValueWithoutNotify("");
            inputField?.Blur();

            panelRoot.pickingMode = PickingMode.Ignore;
            HudChrome.SetClass(panelRoot, "open", false);
            HudChrome.SetDisplay(openFrameHost, DisplayStyle.None);
            HudChrome.SetDisplay(headerRow, DisplayStyle.None);
            HudChrome.SetDisplay(inputRow, DisplayStyle.None);
            HudChrome.SetDisplay(hintRow, DisplayStyle.None);
            HudChrome.SetDisplay(jumpBottomBtn, DisplayStyle.None);

            SetScrollPicking(false);
            logScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            SetRowsOpenState(false);
            UpdateEmptyAndJumpState();
            UpdateRowVisibility(Time.unscaledTime);
            logScroll.scrollOffset = Vector2.zero;
            logScroll.schedule.Execute(SnapScrollToBottomNow);
        }

        void SetRowsOpenState(bool open)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].Scrim?.SetOpen(open);
                if (rows[i].TimeLabel != null)
                    HudChrome.SetDisplay(rows[i].TimeLabel, open ? DisplayStyle.Flex : DisplayStyle.None);
            }
        }

        void SetScrollPicking(bool interactive)
        {
            if (logScroll == null) return;
            var mode = interactive ? PickingMode.Position : PickingMode.Ignore;
            logScroll.pickingMode = mode;
            if (logScroll.contentViewport != null) logScroll.contentViewport.pickingMode = mode;
            if (logScroll.contentContainer != null) logScroll.contentContainer.pickingMode = mode;
        }

        void SelectChannelFromUi(ChatChannel target)
        {
            if (isFfaMode) target = ChatChannel.All;
            GameAudioManager.PlayUiClick();
            currentChannel = target;
            RefreshChannelVisual();
            pendingFocusFrames = 1;
            inputField?.Focus();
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
            if (isFfaMode)
            {
                currentChannel = ChatChannel.All;
            }
            else
            {
                currentChannel = currentChannel == ChatChannel.All ? ChatChannel.Team : ChatChannel.All;
            }
            RefreshChannelVisual();
        }

        void OnInputValueChanged(ChangeEvent<string> e)
        {
            string val = e.newValue ?? "";
            RefreshCharCounter(val);
            RefreshChannelVisual();
        }

        void RefreshCharCounter(string val)
        {
            if (charCountLabel == null) return;
            int len = val?.Length ?? 0;
            bool show = isInputOpen && len >= CharCounterThreshold;
            HudChrome.SetDisplay(charCountLabel, show ? DisplayStyle.Flex : DisplayStyle.None);
            if (!show) return;
            charCountLabel.text = $"{len}/{GameNet.MaxChatMessageLength}";
            HudChrome.SetClass(charCountLabel, "warn", len >= GameNet.MaxChatMessageLength - 20 && len < GameNet.MaxChatMessageLength);
            HudChrome.SetClass(charCountLabel, "limit", len >= GameNet.MaxChatMessageLength);
        }

        ChatChannel ResolveEffectiveChannelFromInput()
        {
            var ch = isFfaMode ? ChatChannel.All : currentChannel;
            string raw = inputField != null ? inputField.value : "";
            if (!string.IsNullOrWhiteSpace(raw))
                ParseChannelPrefix(raw, ref ch);
            if (isFfaMode) ch = ChatChannel.All;
            return ch;
        }

        void RefreshChannelVisual()
        {
            effectiveChannel = ResolveEffectiveChannelFromInput();
            bool isAll = effectiveChannel == ChatChannel.All;
            bool isSpec = !isAll && isSpectatorMode;

            if (teamTabBtn != null)
            {
                HudChrome.SetDisplay(teamTabBtn, isFfaMode ? DisplayStyle.None : DisplayStyle.Flex);
                teamTabBtn.text = isSpectatorMode ? "НАБЛ." : "КОМАНДА";
                HudChrome.SetClass(teamTabBtn, "active", !isAll);
                HudChrome.SetClass(teamTabBtn, "tab-spec", isSpectatorMode);
            }
            if (allTabBtn != null)
                HudChrome.SetClass(allTabBtn, "active", isAll);

            if (channelBtn != null)
            {
                channelBtn.text = isAll ? "ВСЕМ" : isSpec ? "НАБЛ." : "КОМАНДА";
                HudChrome.SetClass(channelBtn, "channel-all", isAll);
                HudChrome.SetClass(channelBtn, "channel-team", !isAll && !isSpec);
                HudChrome.SetClass(channelBtn, "channel-spec", isSpec);
            }

            if (inputField != null)
            {
                HudChrome.SetClass(inputField, "channel-all", isAll);
                HudChrome.SetClass(inputField, "channel-team", !isAll && !isSpec);
                HudChrome.SetClass(inputField, "channel-spec", isSpec);
                inputField.textEdition.placeholder = isAll
                    ? "Написать всем..."
                    : isSpec
                        ? "Написать наблюдателям..."
                        : "Написать команде...";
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
            if (isFfaMode) channel = ChatChannel.All;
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

        /// <summary>
        /// Escapes every '&lt;' character with <c>&lt;noparse&gt;</c> so player-authored text can never inject
        /// UI Toolkit rich-text tags (even if the user types <c>&lt;/noparse&gt;</c> or <c>&lt;size=99&gt;</c>).
        /// </summary>
        internal static string EscapeRichText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            if (raw.IndexOf('<') < 0) return raw;
            var sb = new StringBuilder(raw.Length + 24);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '<') sb.Append("<noparse><</noparse>");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        void OnChatReceived(ChatBroadcast msg) => AppendMessage(msg);

        internal void AppendMessage(in ChatBroadcast msg, string timestampOverride = null)
        {
            if (logScroll == null) return;
            bool isPing = msg.Kind == (byte)ChatMessageKind.StatusPing;
            var ch = (ChatChannel)msg.Channel;
            var accentColor = ResolveSenderColor(msg, ch);

            var rowEl = new VisualElement { pickingMode = PickingMode.Ignore };
            rowEl.AddToClassList("chat-row");
            if (isPing) rowEl.AddToClassList("chat-row-ping");
            if (ch == ChatChannel.All) rowEl.AddToClassList("chat-row-all");
            if (ch == ChatChannel.System) rowEl.AddToClassList("chat-row-system");

            var scrim = new ChatRowScrim(accentColor, ch, isPing);
            scrim.SetOpen(isInputOpen);
            rowEl.Add(scrim);

            // Compact left visual emblem: hero portrait, system diamond, or tactical ping glyph.
            AddRowLeadingIcon(rowEl, msg, ch, isPing, accentColor);

            // Unified inline rich-text flow so wrapped messages use the full row width cleanly.
            var textLbl = new Label(BuildRowRichText(msg, ch, isPing, accentColor))
            {
                pickingMode = PickingMode.Ignore,
                enableRichText = true,
            };
            textLbl.AddToClassList("chat-text");
            if (isPing) textLbl.AddToClassList("chat-text-ping");
            if (ch == ChatChannel.System) textLbl.AddToClassList("chat-text-system");
            rowEl.Add(textLbl);

            // Subtle timestamp shown only when the chat window is open.
            string stamp = timestampOverride ?? FormatTimestamp();
            var timeLbl = new Label(stamp) { pickingMode = PickingMode.Ignore, enableRichText = false };
            timeLbl.AddToClassList("chat-time");
            timeLbl.style.display = isInputOpen ? DisplayStyle.Flex : DisplayStyle.None;
            rowEl.Add(timeLbl);

            logScroll.Add(rowEl);
            rows.Add(new ChatRowView
            {
                Root = rowEl,
                Scrim = scrim,
                TimeLabel = timeLbl,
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

            if (isInputOpen && isScrolledUp)
                unreadWhileScrolledUp++;
            else
                scrollToBottomPending = true;

            UpdateEmptyAndJumpState();
            if (!isSuppressed)
                GameAudioManager.PlayChatMessage(isPing);
            UpdateRowVisibility(Time.unscaledTime);
        }

        static void AddRowLeadingIcon(VisualElement rowEl, in ChatBroadcast msg, ChatChannel ch, bool isPing, Color accentColor)
        {
            if (ch == ChatChannel.System)
            {
                var badge = new Label("◆") { pickingMode = PickingMode.Ignore, enableRichText = false };
                badge.AddToClassList("chat-lead-badge");
                badge.AddToClassList("badge-system");
                rowEl.Add(badge);
                return;
            }

            if (!string.IsNullOrEmpty(msg.HeroLoadout))
            {
                var heroVis = HeroVisual.For(msg.HeroLoadout);
                if (heroVis?.PortraitTexture != null)
                {
                    var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
                    iconEl.AddToClassList("chat-hero-icon");
                    iconEl.style.backgroundImage = new StyleBackground(heroVis.PortraitTexture);
                    HudChrome.BorderColor(iconEl, accentColor);
                    rowEl.Add(iconEl);
                    return;
                }
            }

            if (isPing)
            {
                var badge = new Label("▸") { pickingMode = PickingMode.Ignore, enableRichText = false };
                badge.AddToClassList("chat-lead-badge");
                badge.AddToClassList("badge-ping");
                rowEl.Add(badge);
            }
        }

        static string BuildRowRichText(in ChatBroadcast msg, ChatChannel ch, bool isPing, Color accentColor)
        {
            var sb = new StringBuilder(160);
            string bodyEscaped = EscapeRichText(msg.Text);

            if (ch == ChatChannel.System)
            {
                sb.Append("<color=#FFE49C><b>СИСТЕМА</b></color> <color=#8A96B0>·</color> <color=#F8F2E2>");
                sb.Append(bodyEscaped);
                sb.Append("</color>");
                return sb.ToString();
            }

            if (ch == ChatChannel.All)
                sb.Append("<color=#FFD97D><b>[ВСЕМ]</b></color> ");
            else if (ch == ChatChannel.Team && msg.Team >= 2)
                sb.Append("<color=#DFC7FF><b>[НАБЛ.]</b></color> ");
            else if (ch == ChatChannel.Team && !isPing)
                sb.Append("<color=#89C6FF><b>[КОМ]</b></color> ");

            string senderHex = ColorUtility.ToHtmlStringRGB(accentColor);
            string name = EscapeRichText(string.IsNullOrWhiteSpace(msg.SenderName) ? "Игрок" : msg.SenderName);
            string heroShort = ResolveHeroShortName(msg.HeroLoadout);

            sb.Append("<color=#").Append(senderHex).Append("><b>").Append(name).Append("</b></color>");
            if (!string.IsNullOrEmpty(heroShort))
                sb.Append("<size=86%><color=#94A6C4> (").Append(EscapeRichText(heroShort)).Append(")</color></size>");

            if (isPing)
            {
                sb.Append(" <color=#FFD97D><b>▸</b></color> ");
                AppendFormattedPingBody(sb, bodyEscaped);
            }
            else
            {
                sb.Append("<color=#").Append(senderHex).Append("><b>:</b></color> ");
                sb.Append(bodyEscaped);
            }
            return sb.ToString();
        }

        static void AppendFormattedPingBody(StringBuilder sb, string escaped)
        {
            if (string.IsNullOrEmpty(escaped)) return;
            bool isWarning = escaped.StartsWith("Осторожно:", StringComparison.Ordinal)
                || escaped.IndexOf("пропал с карты", StringComparison.Ordinal) >= 0;

            string baseHex = isWarning ? "FFB0AE" : "FFEBB6";
            sb.Append("<color=#").Append(baseHex).Append('>');

            // Emphasize quoted ability/item/talent titles «...» in bright ivory and key readiness phrases.
            int pos = 0;
            while (pos < escaped.Length)
            {
                int openQ = escaped.IndexOf('«', pos);
                if (openQ < 0)
                {
                    AppendStatusKeywords(sb, escaped, pos, escaped.Length - pos, isWarning);
                    break;
                }
                int closeQ = escaped.IndexOf('»', openQ + 1);
                if (closeQ < 0)
                {
                    AppendStatusKeywords(sb, escaped, pos, escaped.Length - pos, isWarning);
                    break;
                }
                if (openQ > pos)
                    AppendStatusKeywords(sb, escaped, pos, openQ - pos, isWarning);
                sb.Append("<color=#FFFDF6><b>");
                sb.Append(escaped, openQ, closeQ - openQ + 1);
                sb.Append("</b></color>");
                pos = closeQ + 1;
            }
            sb.Append("</color>");
        }

        static void AppendStatusKeywords(StringBuilder sb, string text, int start, int length, bool isWarning)
        {
            if (length <= 0) return;
            if (!isWarning)
            {
                int readyIdx = text.IndexOf("— готово", start, length, StringComparison.Ordinal);
                if (readyIdx < 0) readyIdx = text.IndexOf("— готов", start, length, StringComparison.Ordinal);
                if (readyIdx >= 0)
                {
                    int kwStart = readyIdx + 2;
                    int kwLen = text.IndexOf("— готово", readyIdx, Math.Min(8, start + length - readyIdx), StringComparison.Ordinal) >= 0 ? 6 : 5;
                    if (kwStart > start) sb.Append(text, start, kwStart - start);
                    sb.Append("<color=#86F2A6><b>").Append(text, kwStart, kwLen).Append("</b></color>");
                    int after = kwStart + kwLen;
                    if (after < start + length) sb.Append(text, after, start + length - after);
                    return;
                }
            }
            sb.Append(text, start, length);
        }

        static string ResolveHeroShortName(string heroLoadout)
        {
            if (string.IsNullOrEmpty(heroLoadout)) return null;
            var hv = HeroVisual.For(heroLoadout);
            return !string.IsNullOrEmpty(hv?.ShortName) && hv.ShortName != "ГЕРОЙ" ? hv.ShortName : null;
        }

        string FormatTimestamp()
        {
            if (placementMode == ChatPlacementMode.Match && cachedWorld != null)
            {
                long elapsed = Math.Max(0L, (long)(cachedWorld.Tick * (double)Simulation.TickDt));
                return $"{elapsed / 60}:{elapsed % 60:00}";
            }
            var now = DateTime.Now;
            return $"{now.Hour:00}:{now.Minute:00}";
        }

        Color ResolveSenderColor(in ChatBroadcast msg, ChatChannel ch)
        {
            if (ch == ChatChannel.System) return HudTheme.GoldBright;
            if (msg.Team >= 2) return new Color(0.84f, 0.76f, 0.98f, 1f);

            bool isOwn = (net != null && net.OwnSlotIndex >= 0 && msg.SenderSlotIndex == net.OwnSlotIndex)
                || (cachedOwnUnit != null && msg.SenderUnitId >= 0 && msg.SenderUnitId == cachedOwnUnit.Id);
            if (isOwn) return new Color(0.46f, 0.95f, 0.64f, 1f);

            int viewerTeam = cachedOwnUnit != null ? cachedOwnUnit.Team : ResolveOwnLobbyTeam();
            if (viewerTeam >= 0 && viewerTeam <= 1 && !isFfaMode)
            {
                bool isAlly = msg.Team == viewerTeam;
                return isAlly
                    ? new Color(0.46f, 0.82f, 1.00f, 1f)
                    : new Color(1.00f, 0.48f, 0.50f, 1f);
            }

            return msg.Team == 0
                ? new Color(0.46f, 0.82f, 1.00f, 1f)
                : new Color(1.00f, 0.48f, 0.50f, 1f);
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

        void OnScrollValueChanged(float value)
        {
            if (!isInputOpen || logScroll?.verticalScroller == null) return;
            float high = logScroll.verticalScroller.highValue;
            bool nowScrolledUp = high > 4f && value < high - ScrolledUpTolerance;
            if (!nowScrolledUp) unreadWhileScrolledUp = 0;
            if (nowScrolledUp != isScrolledUp || unreadWhileScrolledUp == 0)
            {
                isScrolledUp = nowScrolledUp;
                UpdateEmptyAndJumpState();
            }
        }

        void UpdateEmptyAndJumpState()
        {
            if (emptyLabel != null)
                HudChrome.SetDisplay(emptyLabel, isInputOpen && rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None);

            if (jumpBottomBtn != null)
            {
                bool showJump = isInputOpen && isScrolledUp && rows.Count > 0;
                HudChrome.SetDisplay(jumpBottomBtn, showJump ? DisplayStyle.Flex : DisplayStyle.None);
                if (showJump)
                {
                    jumpBottomBtn.text = unreadWhileScrolledUp > 0
                        ? $"↓ Новые сообщения ({unreadWhileScrolledUp})"
                        : "↓ К последним";
                    HudChrome.SetClass(jumpBottomBtn, "has-unread", unreadWhileScrolledUp > 0);
                }
            }
        }

        void OnLogGeometryChanged(GeometryChangedEvent _)
        {
            if (!isInputOpen || !isScrolledUp)
                SnapScrollToBottomNow();
        }

        void SnapScrollToBottomNow()
        {
            if (logScroll == null) return;
            float contentH = logScroll.contentContainer != null ? logScroll.contentContainer.layout.height : 0f;
            float viewportH = logScroll.contentViewport != null ? logScroll.contentViewport.layout.height : 0f;
            float targetY = 0f;
            if (!float.IsNaN(contentH) && !float.IsNaN(viewportH) && contentH > viewportH)
                targetY = contentH - viewportH;
            if (logScroll.verticalScroller != null && logScroll.verticalScroller.highValue > targetY)
                targetY = logScroll.verticalScroller.highValue;
            if (targetY > 0.5f || logScroll.scrollOffset.y > 0.5f)
                logScroll.scrollOffset = new Vector2(0f, targetY);
        }

        void ScrollLogToBottom()
        {
            if (logScroll == null) return;
            isScrolledUp = false;
            unreadWhileScrolledUp = 0;
            UpdateEmptyAndJumpState();
            SnapScrollToBottomNow();
            logScroll.schedule.Execute(SnapScrollToBottomNow);
        }

        void UpdateRowVisibility(float now)
        {
            int count = rows.Count;
            bool compactIdle = placementMode == ChatPlacementMode.LobbyPreMatch;
            int idleLimit = compactIdle ? MaxCompactIdleVisibleRows : MaxIdleVisibleRows;
            int minIdleIndex = Math.Max(0, count - idleLimit);
            bool persistentIdle = IsSocialMode;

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
                else if (persistentIdle)
                {
                    show = true;
                    opacity = 0.94f;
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
                        float t = Mathf.Clamp01((age - MessageVisibleSeconds) / MessageFadeSeconds);
                        opacity = (1f - t) * (1f - t);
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
