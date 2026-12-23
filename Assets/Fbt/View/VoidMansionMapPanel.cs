using System;
using System.Collections.Generic;
using System.Text;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic F10 tactical map docked beside the sandbox drawer whenever an inspected/own unit
    /// is inside a Void Mansion trial (<see cref="IVoidTrialAbility"/>).
    /// Renders the 2-story mansion blueprint with room labels, live player marker &amp; facing chevron,
    /// clean single-focus transition arrows (zero spaghetti by default), explicit lock-chain chips,
    /// barricades, Key, Exit, remaining Memory Shards, and an interactive ordered door list.
    /// </summary>
    internal sealed class VoidMansionMapPanel
    {
        const int BlueprintTexWidth = 360;
        const int BlueprintTexHeight = 248;
        const float CanvasWidth = 456f;
        const float CanvasHeight = 314f;
        const float LiveRepaintInterval = 0.05f;
        const int MaxSequenceDoorsBuf = 24;
        const int MaxShardsBuf = 16;

        enum FloorFilter : byte
        {
            All = 0,
            Floor1 = 1,
            Floor2 = 2,
        }

        enum ArrowFilter : byte
        {
            Focused = 0, // Default: clean 1-2 arrows for focused / nearest door (zero spaghetti!)
            Locks = 1,   // Only prerequisite lock->unlock links + focused transition
            All = 2,     // Full transition graph (optional)
        }

        readonly struct RoomLabelDef
        {
            public readonly string Name;
            public readonly float LocalX;
            public readonly float LocalY;
            public readonly bool IsUpper;

            public RoomLabelDef(string name, float lx, float ly, bool isUpper = false)
            {
                Name = name;
                LocalX = lx;
                LocalY = ly;
                IsUpper = isUpper;
            }
        }

        static readonly RoomLabelDef[] BlueprintRoomLabels =
        {
            new RoomLabelDef("ФОЙЕ", 0f, -860f),
            new RoomLabelDef("ЮЖ. ДВОР", 0f, -3100f),
            new RoomLabelDef("БАЛЬНЫЙ ЗАЛ", -3600f, -2800f),
            new RoomLabelDef("КУХНЯ", 2650f, -2800f),
            new RoomLabelDef("ТАТАМИ", 4680f, -2780f),
            new RoomLabelDef("ГОСТИНАЯ", -2780f, -400f),
            new RoomLabelDef("ОРАНЖЕРЕЯ", -4820f, -400f),
            new RoomLabelDef("СТОЛОВАЯ", 2780f, -400f),
            new RoomLabelDef("БИБЛИОТЕКА", 4820f, -400f),
            new RoomLabelDef("ГАЛЕРЕЯ 2Э", 0f, 1280f, isUpper: true),
            new RoomLabelDef("АКИХА 2Э", -3180f, 2860f, isUpper: true),
            new RoomLabelDef("КАБИНЕТ 2Э", -4820f, 2860f, isUpper: true),
            new RoomLabelDef("ГОСТЕВАЯ 2Э", 3180f, 2860f, isUpper: true),
            new RoomLabelDef("СИКИ 2Э", 4820f, 2860f, isUpper: true),
            new RoomLabelDef("РОЗОВЫЙ САД", 0f, 2750f),
        };

        sealed class DoorBadgeSlot
        {
            public Button Button;
            public int StepIndex;
        }

        sealed class SequenceRowSlot
        {
            public VisualElement Root;
            public Label NumLabel;
            public Label RouteLabel;
            public Label MetaLabel;
            public int StepIndex;
        }

        sealed class LockChipSlot
        {
            public Button Button;
            public int LockedStepIndex;
        }

        static Texture2D sharedBlueprintTex;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        readonly VisualElement panel;
        readonly bool mirrorMode;
        readonly Label titleLabel;
        readonly Label statusPill;
        readonly Label detailTitleLabel;
        readonly Label detailSubLabel;
        readonly VisualElement blueprintCanvas;
        readonly VisualElement vectorOverlay;
        readonly VisualElement roomLabelsLayer;
        readonly VisualElement badgesLayer;
        readonly VisualElement lockChainsRow;
        readonly VisualElement lockChainsBox;
        readonly VisualElement sequenceList;
        readonly Label keyMarkerLabel;
        readonly Label exitMarkerLabel;
        readonly Button[] floorButtons = new Button[3];
        readonly Button[] arrowButtons = new Button[3];
        readonly List<DoorBadgeSlot> doorBadges = new List<DoorBadgeSlot>(20);
        readonly List<SequenceRowSlot> sequenceRows = new List<SequenceRowSlot>(20);
        readonly List<LockChipSlot> lockChips = new List<LockChipSlot>(8);
        readonly Label[] roomLabelEls = new Label[BlueprintRoomLabels.Length];
        readonly Action onClosedByUser;

        // Compact control card inside the F10 Events tab.
        VisualElement drawerCard;
        Label drawerStatusPill;
        Label drawerSummaryLabel;
        Button drawerToggleBtn;
        int shownDrawerActive = -1;
        string shownDrawerPill;
        string shownDrawerSummary;
        int shownDrawerMapEnabled = -1;

        // Cached live snapshot for Painter2D & incremental UI diffs.
        readonly VoidSequenceDoorViewState[] seqBuf = new VoidSequenceDoorViewState[MaxSequenceDoorsBuf];
        readonly VoidShardViewState[] shardBuf = new VoidShardViewState[MaxShardsBuf];
        readonly int[] unlocksChildStep = new int[MaxSequenceDoorsBuf];
        readonly int[] unlocksChildCount = new int[MaxSequenceDoorsBuf];
        readonly StringBuilder detailSb = new StringBuilder(128);

        int seqCount;
        int shardCount;
        bool hasPlayer;
        Vector2 playerPos;
        Vector2 playerFacing = Vector2.up;
        bool playerOnUpperFloor;
        int nearestStepToPlayer = -1;
        bool keyCollected;
        Vector2 keyPos;
        Vector2 exitPos;
        bool sanctuaryActive;
        Vector2 sanctuaryPos;
        int lastTraversedStep = -1;
        int hoveredStep = -1;
        int pinnedStep = -1;

        FloorFilter floorFilter = FloorFilter.All;
        ArrowFilter arrowFilter = ArrowFilter.Focused;
        bool userEnabled = true;
        bool isPanelVisible;
        float nextLiveRepaintTime = -1f;
        int lastSeqSig = int.MinValue;
        int lastDetailSig = int.MinValue;
        string shownTitle;
        string shownStatusPill;
        string shownDetailTitle;
        string shownDetailSub;

        public bool IsEnabledByUser => userEnabled;
        public bool IsPanelVisible => isPanelVisible;

        public void SetUserEnabled(bool enabled)
        {
            userEnabled = enabled;
            SyncDrawerToggleVisual();
        }

        internal static Texture2D GetSharedBlueprintTexture() => EnsureBlueprintTexture();

        public VoidMansionMapPanel(VisualElement hudRoot, VisualElement eventsPane, Action onClosed = null, bool mirrorMode = false)
        {
            onClosedByUser = onClosed;
            this.mirrorMode = mirrorMode;

            panel = new VisualElement { name = mirrorMode ? "void-mirror-map-panel" : "void-map-panel" };
            panel.AddToClassList("void-map-panel");
            if (mirrorMode) panel.AddToClassList("is-mirror-mode");
            panel.style.display = DisplayStyle.None;

            // Header row: Title + live progress pill + close button.
            var header = new VisualElement();
            header.AddToClassList("void-map-header");
            titleLabel = new Label(mirrorMode
                ? "ЗЕРКАЛО ПУСТОТЫ · КАРТА СОЮЗНИКА"
                : "КАРТА ПУСТОТЫ · ПОСЛЕДОВАТЕЛЬНОСТЬ ДВЕРЕЙ");
            titleLabel.AddToClassList("void-map-title");
            header.Add(titleLabel);

            statusPill = new Label("—");
            statusPill.AddToClassList("drawer-meta-pill");
            statusPill.AddToClassList("void-map-pill");
            header.Add(statusPill);

            var closeBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                userEnabled = false;
                SetPanelVisible(false);
                onClosedByUser?.Invoke();
            })
            {
                text = "✕",
                tooltip = mirrorMode
                    ? "Скрыть карту (нажмите на зеркало или кнопку справа, чтобы открыть снова)"
                    : "Скрыть карту (вернуть можно во вкладке ИВЕНТЫ)",
                focusable = false,
            };
            closeBtn.AddToClassList("void-map-close-btn");
            header.Add(closeBtn);
            panel.Add(header);

            // Clean non-overlapping toolbar: Floor pills on left, Arrow mode pills on right.
            var toolbar = new VisualElement();
            toolbar.AddToClassList("void-map-toolbar");

            var floorBlock = new VisualElement();
            floorBlock.AddToClassList("void-map-filter-group");
            var floorLbl = new Label("ЭТАЖ:");
            floorLbl.AddToClassList("void-map-filter-lbl");
            floorBlock.Add(floorLbl);
            string[] floorNames = { "ВСЕ", "1 ЭТАЖ", "2 ЭТАЖ" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var btn = new Button(() =>
                {
                    GameAudioManager.PlayUiClick();
                    floorFilter = (FloorFilter)idx;
                    SyncFilterButtons();
                    RefreshBadgesAndRows();
                    vectorOverlay.MarkDirtyRepaint();
                })
                {
                    text = floorNames[i],
                    focusable = false,
                };
                btn.AddToClassList("void-map-pill-btn");
                floorButtons[i] = btn;
                floorBlock.Add(btn);
            }
            toolbar.Add(floorBlock);

            var arrowBlock = new VisualElement();
            arrowBlock.AddToClassList("void-map-filter-group");
            arrowBlock.style.marginLeft = 14f;
            var arrowLbl = new Label("СТРЕЛКИ:");
            arrowLbl.AddToClassList("void-map-filter-lbl");
            arrowBlock.Add(arrowLbl);
            string[] arrowNames = { "ВЫБРАННАЯ", "ЗАМКИ", "ВСЕ" };
            string[] arrowTips =
            {
                "Показать только переход и замки выбранной (или ближайшей к игроку) двери",
                "Показать только связи замков (какая дверь открывает какую)",
                "Показать всю сеть переходов сразу",
            };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var btn = new Button(() =>
                {
                    GameAudioManager.PlayUiClick();
                    arrowFilter = (ArrowFilter)idx;
                    SyncFilterButtons();
                    vectorOverlay.MarkDirtyRepaint();
                })
                {
                    text = arrowNames[i],
                    tooltip = arrowTips[i],
                    focusable = false,
                };
                btn.AddToClassList("void-map-pill-btn");
                arrowButtons[i] = btn;
                arrowBlock.Add(btn);
            }
            toolbar.Add(arrowBlock);
            panel.Add(toolbar);

            // Body: left blueprint canvas + right lock-chains & sequence list.
            var body = new VisualElement();
            body.AddToClassList("void-map-body");

            var leftCol = new VisualElement();
            leftCol.AddToClassList("void-map-left");

            blueprintCanvas = new VisualElement();
            blueprintCanvas.AddToClassList("void-map-canvas");
            blueprintCanvas.style.width = CanvasWidth;
            blueprintCanvas.style.height = CanvasHeight;
            blueprintCanvas.style.backgroundImage = new StyleBackground(EnsureBlueprintTexture());

            roomLabelsLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            roomLabelsLayer.AddToClassList("void-map-overlay");
            for (int i = 0; i < BlueprintRoomLabels.Length; i++)
            {
                var def = BlueprintRoomLabels[i];
                var lbl = new Label(def.Name) { pickingMode = PickingMode.Ignore };
                lbl.AddToClassList("void-map-room-lbl");
                if (def.IsUpper) lbl.AddToClassList("is-upper");
                Vector2 pt = MansionLocalToCanvas(def.LocalX, def.LocalY);
                lbl.style.left = pt.x - 36f;
                lbl.style.top = pt.y - 6f;
                roomLabelEls[i] = lbl;
                roomLabelsLayer.Add(lbl);
            }
            blueprintCanvas.Add(roomLabelsLayer);

            vectorOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            vectorOverlay.AddToClassList("void-map-overlay");
            vectorOverlay.generateVisualContent += DrawVectorOverlay;
            blueprintCanvas.Add(vectorOverlay);

            badgesLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            badgesLayer.AddToClassList("void-map-overlay");

            // Crisp text tags next to Key & Exit diamonds so objectives read without guessing the legend.
            keyMarkerLabel = new Label("КЛЮЧ") { pickingMode = PickingMode.Ignore };
            keyMarkerLabel.AddToClassList("void-map-goal-tag");
            keyMarkerLabel.AddToClassList("tag-key");
            badgesLayer.Add(keyMarkerLabel);

            exitMarkerLabel = new Label("ВЫХОД") { pickingMode = PickingMode.Ignore };
            exitMarkerLabel.AddToClassList("void-map-goal-tag");
            exitMarkerLabel.AddToClassList("tag-exit");
            badgesLayer.Add(exitMarkerLabel);

            blueprintCanvas.Add(badgesLayer);
            leftCol.Add(blueprintCanvas);

            // Compact high-contrast legend bar directly below canvas.
            var legend = new VisualElement();
            legend.AddToClassList("void-map-legend");
            AddLegendChip(legend, mirrorMode ? "▲ Союзник" : "▲ Игрок", "void-leg-player");
            AddLegendChip(legend, "● Пройдена", "void-leg-passed");
            AddLegendChip(legend, "● Открыта", "void-leg-open");
            AddLegendChip(legend, "● Заколочена", "void-leg-locked");
            AddLegendChip(legend, "──→ Переход", "void-leg-warp");
            AddLegendChip(legend, "- -→ Открывает", "void-leg-unlock");
            leftCol.Add(legend);

            // Clear 2-line inspector card describing the focused / nearest door in plain Russian.
            var detailBox = new VisualElement();
            detailBox.AddToClassList("void-map-detail-box");
            detailTitleLabel = new Label("Выберите дверь на карте или в списке справа");
            detailTitleLabel.AddToClassList("void-map-detail-title");
            detailSubLabel = new Label("Стрелка показывает, в какую дверь и комнату ведёт переход; пунктир — какой замок он открывает.");
            detailSubLabel.AddToClassList("void-map-detail-sub");
            detailBox.Add(detailTitleLabel);
            detailBox.Add(detailSubLabel);
            leftCol.Add(detailBox);

            body.Add(leftCol);

            // Right column: top Lock Chains quick-scan + ordered step list (1 -> N).
            var rightCol = new VisualElement();
            rightCol.AddToClassList("void-map-right");

            lockChainsBox = new VisualElement();
            lockChainsBox.AddToClassList("void-map-locks-box");
            var locksHead = new Label("ЗАКОЛОЧЕННЫЕ ДВЕРИ (КЛИК — ПОКАЗАТЬ)");
            locksHead.AddToClassList("void-map-list-title");
            lockChainsBox.Add(locksHead);
            lockChainsRow = new VisualElement();
            lockChainsRow.AddToClassList("void-map-locks-row");
            lockChainsBox.Add(lockChainsRow);
            rightCol.Add(lockChainsBox);

            var listHead = new Label("ПОСЛЕДОВАТЕЛЬНОСТЬ ДВЕРЕЙ");
            listHead.AddToClassList("void-map-list-title");
            listHead.style.marginTop = 4f;
            rightCol.Add(listHead);

            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            scroll.AddToClassList("void-map-list-scroll");
            sequenceList = new VisualElement();
            sequenceList.AddToClassList("void-map-list");
            scroll.Add(sequenceList);
            rightCol.Add(scroll);
            body.Add(rightCol);

            panel.Add(body);

            // CRITICAL: mount inside #hud-root (menuEl.parent) so all GameHud.uss theme CSS variables & FiraSans SDF inherit!
            if (hudRoot != null)
            {
                var menuEl = hudRoot.Q("menu");
                var host = menuEl?.parent ?? hudRoot.Q("hud-root") ?? hudRoot;
                int insertIdx = menuEl != null && menuEl.parent == host ? host.IndexOf(menuEl) + 1 : host.childCount;
                host.Insert(insertIdx, panel);
            }

            InitDrawerCard(eventsPane);
            SyncFilterButtons();
        }

        void InitDrawerCard(VisualElement eventsPane)
        {
            if (eventsPane == null) return;
            drawerCard = new VisualElement();
            drawerCard.AddToClassList("drawer-card");
            drawerCard.style.display = DisplayStyle.None;

            var head = new VisualElement();
            head.AddToClassList("drawer-card-head");
            var title = new Label("КАРТА ПУСТОТЫ · ДВЕРИ");
            title.AddToClassList("drawer-title");
            drawerStatusPill = new Label("0/0");
            drawerStatusPill.AddToClassList("drawer-meta-pill");
            head.Add(title);
            head.Add(drawerStatusPill);
            drawerCard.Add(head);

            drawerSummaryLabel = new Label("Последовательность дверей не активна.");
            drawerSummaryLabel.AddToClassList("drawer-hint");
            drawerSummaryLabel.style.marginTop = 0f;
            drawerSummaryLabel.style.marginBottom = 5f;
            drawerCard.Add(drawerSummaryLabel);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("drawer-btn-row");
            btnRow.AddToClassList("drawer-btn-row-last");
            drawerToggleBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                userEnabled = !userEnabled;
                SyncDrawerToggleVisual();
                SetPanelVisible(userEnabled && seqCount > 0);
                if (isPanelVisible) vectorOverlay.MarkDirtyRepaint();
            })
            {
                text = "СКРЫТЬ КАРТУ ДВЕРЕЙ",
                tooltip = "Показать или скрыть интерактивную карту последовательности дверей рядом с F10",
                focusable = false,
            };
            drawerToggleBtn.AddToClassList("drawer-accent");
            btnRow.Add(drawerToggleBtn);
            drawerCard.Add(btnRow);

            drawerCard.style.marginTop = 0f;
            drawerCard.style.marginBottom = 6f;
            eventsPane.Insert(0, drawerCard);
        }

        public void Hide()
        {
            SetPanelVisible(false);
        }

        public void InvalidateCaches()
        {
            shownDrawerActive = -1;
            shownDrawerPill = null;
            shownDrawerSummary = null;
            shownDrawerMapEnabled = -1;
            lastSeqSig = int.MinValue;
            lastDetailSig = int.MinValue;
            shownTitle = null;
            shownStatusPill = null;
            shownDetailTitle = null;
            shownDetailSub = null;
            nextLiveRepaintTime = -1f;
        }

        public void Update(Simulation world, Unit targetHero, bool menuOpen)
        {
            IVoidTrialAbility provider = null;
            VoidTrialViewState state = default;
            if (targetHero != null)
            {
                var abs = targetHero.Abilities;
                for (int i = 0; i < abs.Count; i++)
                {
                    if (abs[i] is IVoidTrialAbility vt && vt.TryGetVoidTrialState(targetHero, out state) && state.Active)
                    {
                        provider = vt;
                        break;
                    }
                }
            }

            bool mansionVoidActive = provider != null && state.Active
                && MapNavGrid.IsInsideMansionBounds(state.ArenaCenter.X, state.ArenaCenter.Y, 64f);

            if (!mansionVoidActive)
            {
                seqCount = 0;
                shardCount = 0;
                hasPlayer = false;
                nearestStepToPlayer = -1;
                hoveredStep = -1;
                pinnedStep = -1;
                UpdateDrawerCard(active: false, in state, floorUpper: false);
                SetPanelVisible(false);
                return;
            }

            seqCount = provider.CopyVoidSequenceDoors(targetHero, seqBuf);
            shardCount = provider.CopyVoidShards(targetHero, shardBuf);

            hasPlayer = true;
            playerPos = new Vector2(targetHero.Position.X, targetHero.Position.Y);
            playerFacing = targetHero.Facing.LengthSquared() > 1e-4f
                ? new Vector2(targetHero.Facing.X, targetHero.Facing.Y).normalized
                : Vector2.up;
            float playerH = world?.Nav != null && world.Nav.IsLoaded
                ? world.Nav.GroundHeight(targetHero.Position.X, targetHero.Position.Y)
                : MapNavGrid.SampleMansionHeight(targetHero.Position.X, targetHero.Position.Y);
            playerOnUpperFloor = playerH >= (MapNavGrid.MansionGroundHeight + MapNavGrid.MansionUpperHeight) * 0.5f;

            // Find the nearest sequence door on the player's current floor (fallback any floor) for smart default focus.
            nearestStepToPlayer = FindNearestSequenceStep(playerPos, playerOnUpperFloor);

            keyCollected = state.KeyCollected;
            keyPos = new Vector2(state.KeyPosition.X, state.KeyPosition.Y);
            exitPos = new Vector2(state.ExitPosition.X, state.ExitPosition.Y);
            sanctuaryActive = state.SanctuaryActive;
            sanctuaryPos = new Vector2(state.SanctuaryPosition.X, state.SanctuaryPosition.Y);
            lastTraversedStep = state.LastTraversedSequenceStep;

            if (pinnedStep >= seqCount) pinnedStep = -1;
            if (hoveredStep >= seqCount) hoveredStep = -1;

            for (int i = 0; i < seqCount; i++)
            {
                unlocksChildStep[i] = -1;
                unlocksChildCount[i] = 0;
            }
            for (int i = 0; i < seqCount; i++)
            {
                sbyte req = seqBuf[i].RequiredStep;
                if (req >= 0 && req < seqCount)
                {
                    if (unlocksChildStep[req] < 0) unlocksChildStep[req] = i;
                    unlocksChildCount[req]++;
                }
            }

            UpdateDrawerCard(active: true, in state, playerOnUpperFloor);

            bool shouldShow = menuOpen && userEnabled && seqCount > 0;
            SetPanelVisible(shouldShow);
            if (!shouldShow) return;

            int sig = ComputeSequenceSignature();
            bool seqChanged = sig != lastSeqSig;
            if (seqChanged)
            {
                lastSeqSig = sig;
                RefreshBadgesAndRows();
            }

            // Position Key & Exit labels cleanly near their diamonds.
            keyMarkerLabel.style.display = !keyCollected ? DisplayStyle.Flex : DisplayStyle.None;
            if (!keyCollected)
            {
                Vector2 kp = SimToCanvas(keyPos.x, keyPos.y);
                keyMarkerLabel.style.left = Mathf.Clamp(kp.x - 16f, 2f, CanvasWidth - 36f);
                keyMarkerLabel.style.top = Mathf.Clamp(kp.y + 8f, 2f, CanvasHeight - 14f);
            }
            Vector2 ep = SimToCanvas(exitPos.x, exitPos.y);
            exitMarkerLabel.style.left = Mathf.Clamp(ep.x - 19f, 2f, CanvasWidth - 42f);
            exitMarkerLabel.style.top = Mathf.Clamp(ep.y + 9f, 2f, CanvasHeight - 14f);

            if (mirrorMode)
            {
                string allyName = HeroVisual.For(targetHero.Loadout).Name ?? targetHero.Loadout;
                string titleTxt = !string.IsNullOrEmpty(allyName)
                    ? $"ЗЕРКАЛО ПУСТОТЫ · {allyName.ToUpperInvariant()}"
                    : "ЗЕРКАЛО ПУСТОТЫ · КАРТА СОЮЗНИКА";
                if (titleTxt != shownTitle)
                {
                    shownTitle = titleTxt;
                    titleLabel.text = titleTxt;
                }
            }

            string whoLabel = mirrorMode ? "СОЮЗНИК" : "ИГРОК";
            string pill = $"{whoLabel}: {(playerOnUpperFloor ? "2 ЭТАЖ" : "1 ЭТАЖ")} · ПРОЙДЕНО {state.SequenceTraversedCount}/{seqCount} · ЗАКОЛОЧЕНО {state.SequenceLockedCount}";
            if (pill != shownStatusPill)
            {
                shownStatusPill = pill;
                statusPill.text = pill;
            }

            UpdateDetailFooter();

            float now = Time.unscaledTime;
            if (seqChanged || nextLiveRepaintTime < 0f || now >= nextLiveRepaintTime)
            {
                nextLiveRepaintTime = now + LiveRepaintInterval;
                vectorOverlay.MarkDirtyRepaint();
            }
        }

        int FindNearestSequenceStep(Vector2 pos, bool upperFloor)
        {
            int bestSame = -1;
            float bestSameDistSq = float.MaxValue;
            int bestAny = -1;
            float bestAnyDistSq = float.MaxValue;
            for (int i = 0; i < seqCount; i++)
            {
                var d = MapNavGrid.MansionDoors[seqBuf[i].DoorIndex];
                float dx = (MapNavGrid.MansionCenter.X + d.LocalX) - pos.x;
                float dy = (MapNavGrid.MansionCenter.Y + d.LocalY) - pos.y;
                float dSq = dx * dx + dy * dy;
                if (dSq < bestAnyDistSq) { bestAnyDistSq = dSq; bestAny = i; }
                bool doorUpper = d.ElevationY >= 400f;
                if (doorUpper == upperFloor && dSq < bestSameDistSq)
                {
                    bestSameDistSq = dSq;
                    bestSame = i;
                }
            }
            return bestSame >= 0 ? bestSame : bestAny;
        }

        void UpdateDrawerCard(bool active, in VoidTrialViewState state, bool floorUpper)
        {
            if (drawerCard == null) return;
            int activeFlag = active ? 1 : 0;
            if (activeFlag != shownDrawerActive)
            {
                shownDrawerActive = activeFlag;
                drawerCard.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!active) return;

            string pill = $"{state.SequenceTraversedCount}/{seqCount} · заколоч. {state.SequenceLockedCount}";
            if (pill != shownDrawerPill)
            {
                shownDrawerPill = pill;
                drawerStatusPill.text = pill;
            }

            string keyTxt = state.KeyCollected ? "Ключ собран" : "Ключ в особняке";
            string summary = $"Этаж: {(floorUpper ? "2Э" : "1Э")} · {keyTxt} · Осколки: {state.ShardsCollectedThisTrial}/{state.ShardCount}";
            if (summary != shownDrawerSummary)
            {
                shownDrawerSummary = summary;
                drawerSummaryLabel.text = summary;
            }

            SyncDrawerToggleVisual();
        }

        void SyncDrawerToggleVisual()
        {
            if (drawerToggleBtn == null) return;
            int flag = userEnabled ? 1 : 0;
            if (flag == shownDrawerMapEnabled) return;
            shownDrawerMapEnabled = flag;
            drawerToggleBtn.text = userEnabled ? "СКРЫТЬ КАРТУ ДВЕРЕЙ" : "ПОКАЗАТЬ КАРТУ ДВЕРЕЙ";
            drawerToggleBtn.EnableInClassList("drawer-accent", userEnabled);
        }

        void SetPanelVisible(bool visible)
        {
            if (isPanelVisible == visible) return;
            isPanelVisible = visible;
            panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible)
            {
                lastSeqSig = int.MinValue;
                nextLiveRepaintTime = -1f;
            }
        }

        void SyncFilterButtons()
        {
            for (int i = 0; i < floorButtons.Length; i++)
                floorButtons[i]?.EnableInClassList("is-active", i == (int)floorFilter);
            for (int i = 0; i < arrowButtons.Length; i++)
                arrowButtons[i]?.EnableInClassList("is-active", i == (int)arrowFilter);
        }

        int ComputeSequenceSignature()
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + seqCount;
                h = h * 31 + lastTraversedStep;
                h = h * 31 + nearestStepToPlayer;
                h = h * 31 + hoveredStep;
                h = h * 31 + pinnedStep;
                h = h * 31 + (int)floorFilter;
                h = h * 31 + (keyCollected ? 1 : 0);
                for (int i = 0; i < seqCount; i++)
                {
                    ref readonly var s = ref seqBuf[i];
                    h = h * 31 + s.DoorIndex;
                    h = h * 31 + (s.DestDoorIndex << 8);
                    h = h * 31 + (s.RequiredStep + 2);
                    h = h * 31 + (s.Traversed ? 1 : 0) + (s.IsUnlocked ? 2 : 0);
                }
                return h;
            }
        }

        int ResolveEffectiveFocus(out bool isExplicit)
        {
            if (hoveredStep >= 0 && hoveredStep < seqCount) { isExplicit = true; return hoveredStep; }
            if (pinnedStep >= 0 && pinnedStep < seqCount) { isExplicit = true; return pinnedStep; }
            isExplicit = false;
            return nearestStepToPlayer >= 0 && nearestStepToPlayer < seqCount ? nearestStepToPlayer : 0;
        }

        void RefreshBadgesAndRows()
        {
            int focus = ResolveEffectiveFocus(out bool explicitFocus);
            int focusNext = focus >= 0 && seqCount > 0 ? (focus + 1) % seqCount : -1;
            int focusReq = focus >= 0 && focus < seqCount ? seqBuf[focus].RequiredStep : -1;

            // Dim room labels that don't match the floor filter.
            for (int i = 0; i < BlueprintRoomLabels.Length; i++)
                roomLabelEls[i].style.opacity = MatchesFloorFilter(BlueprintRoomLabels[i].IsUpper) ? 0.52f : 0.12f;

            // Ensure badge buttons.
            while (doorBadges.Count < seqCount)
            {
                int slotIdx = doorBadges.Count;
                var slot = new DoorBadgeSlot { StepIndex = slotIdx };
                var btn = new Button(() =>
                {
                    GameAudioManager.PlayUiClick();
                    pinnedStep = pinnedStep == slot.StepIndex ? -1 : slot.StepIndex;
                    RefreshBadgesAndRows();
                    UpdateDetailFooter();
                    vectorOverlay.MarkDirtyRepaint();
                }) { focusable = false };
                btn.AddToClassList("void-map-door-badge");
                btn.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (hoveredStep != slot.StepIndex)
                    {
                        hoveredStep = slot.StepIndex;
                        RefreshBadgesAndRows();
                        UpdateDetailFooter();
                        vectorOverlay.MarkDirtyRepaint();
                    }
                });
                btn.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (hoveredStep == slot.StepIndex)
                    {
                        hoveredStep = -1;
                        RefreshBadgesAndRows();
                        UpdateDetailFooter();
                        vectorOverlay.MarkDirtyRepaint();
                    }
                });
                slot.Button = btn;
                doorBadges.Add(slot);
                badgesLayer.Add(btn);
            }

            // Ensure ordered sequence list rows.
            while (sequenceRows.Count < seqCount)
            {
                int slotIdx = sequenceRows.Count;
                var rowSlot = new SequenceRowSlot { StepIndex = slotIdx };
                var row = new VisualElement();
                row.AddToClassList("void-map-seq-row");

                var num = new Label();
                num.AddToClassList("void-map-seq-num");
                var route = new Label();
                route.AddToClassList("void-map-seq-route");
                var meta = new Label();
                meta.AddToClassList("void-map-seq-meta");
                row.Add(num);
                row.Add(route);
                row.Add(meta);

                row.RegisterCallback<ClickEvent>(_ =>
                {
                    GameAudioManager.PlayUiClick();
                    pinnedStep = pinnedStep == rowSlot.StepIndex ? -1 : rowSlot.StepIndex;
                    RefreshBadgesAndRows();
                    UpdateDetailFooter();
                    vectorOverlay.MarkDirtyRepaint();
                });
                row.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (hoveredStep != rowSlot.StepIndex)
                    {
                        hoveredStep = rowSlot.StepIndex;
                        RefreshBadgesAndRows();
                        UpdateDetailFooter();
                        vectorOverlay.MarkDirtyRepaint();
                    }
                });
                row.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (hoveredStep == rowSlot.StepIndex)
                    {
                        hoveredStep = -1;
                        RefreshBadgesAndRows();
                        UpdateDetailFooter();
                        vectorOverlay.MarkDirtyRepaint();
                    }
                });

                rowSlot.Root = row;
                rowSlot.NumLabel = num;
                rowSlot.RouteLabel = route;
                rowSlot.MetaLabel = meta;
                sequenceRows.Add(rowSlot);
                sequenceList.Add(row);
            }

            // Populate quick-scan Lock Chips (all doors with RequiredStep >= 0).
            int lockCount = 0;
            for (int i = 0; i < seqCount; i++)
            {
                if (seqBuf[i].RequiredStep < 0) continue;
                if (lockCount >= lockChips.Count)
                {
                    var chipSlot = new LockChipSlot { LockedStepIndex = i };
                    var cBtn = new Button(() =>
                    {
                        GameAudioManager.PlayUiClick();
                        pinnedStep = pinnedStep == chipSlot.LockedStepIndex ? -1 : chipSlot.LockedStepIndex;
                        RefreshBadgesAndRows();
                        UpdateDetailFooter();
                        vectorOverlay.MarkDirtyRepaint();
                    }) { focusable = false };
                    cBtn.AddToClassList("void-map-lock-chip");
                    cBtn.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        if (hoveredStep != chipSlot.LockedStepIndex)
                        {
                            hoveredStep = chipSlot.LockedStepIndex;
                            RefreshBadgesAndRows();
                            UpdateDetailFooter();
                            vectorOverlay.MarkDirtyRepaint();
                        }
                    });
                    cBtn.RegisterCallback<PointerLeaveEvent>(_ =>
                    {
                        if (hoveredStep == chipSlot.LockedStepIndex)
                        {
                            hoveredStep = -1;
                            RefreshBadgesAndRows();
                            UpdateDetailFooter();
                            vectorOverlay.MarkDirtyRepaint();
                        }
                    });
                    chipSlot.Button = cBtn;
                    lockChips.Add(chipSlot);
                    lockChainsRow.Add(cBtn);
                }

                var chip = lockChips[lockCount];
                chip.LockedStepIndex = i;
                ref readonly var ls = ref seqBuf[i];
                chip.Button.style.display = DisplayStyle.Flex;
                chip.Button.text = ls.IsUnlocked
                    ? $"#{ls.RequiredStep + 1} ✓ #{i + 1}"
                    : $"#{ls.RequiredStep + 1} → #{i + 1}";
                chip.Button.tooltip = ls.IsUnlocked
                    ? $"Дверь #{i + 1} уже открыта (пройдена #{ls.RequiredStep + 1})"
                    : $"Пройдите дверь #{ls.RequiredStep + 1}, чтобы открыть запертую дверь #{i + 1}";
                chip.Button.EnableInClassList("is-unlocked", ls.IsUnlocked);
                chip.Button.EnableInClassList("is-focused", i == focus || ls.RequiredStep == focus);
                lockCount++;
            }
            for (int i = lockCount; i < lockChips.Count; i++)
                lockChips[i].Button.style.display = DisplayStyle.None;
            lockChainsBox.style.display = lockCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            // Update map door badges.
            for (int i = 0; i < doorBadges.Count; i++)
            {
                var b = doorBadges[i].Button;
                bool vis = i < seqCount;
                b.style.display = vis ? DisplayStyle.Flex : DisplayStyle.None;
                if (!vis) continue;

                ref readonly var s = ref seqBuf[i];
                var d = MapNavGrid.MansionDoors[s.DoorIndex];
                Vector2 pt = MansionLocalToCanvas(d.LocalX, d.LocalY);
                b.style.left = pt.x - 10f;
                b.style.top = pt.y - 10f;
                b.text = (i + 1).ToString();

                bool isUpper = d.ElevationY >= 400f;
                bool isFocus = i == focus;
                bool isDestOfFocus = i == focusNext;
                bool isLockRelated = (i == focusReq) || (focus >= 0 && s.RequiredStep == focus);
                bool matchesFloor = MatchesFloorFilter(isUpper);

                float op = !matchesFloor
                    ? (isFocus || isDestOfFocus || isLockRelated ? 0.85f : 0.20f)
                    : (explicitFocus && !isFocus && !isDestOfFocus && !isLockRelated ? 0.56f : 1f);
                b.style.opacity = op;

                b.EnableInClassList("state-passed", s.Traversed);
                b.EnableInClassList("state-open", s.IsUnlocked && !s.Traversed);
                b.EnableInClassList("state-locked", !s.IsUnlocked);
                b.EnableInClassList("is-upper", isUpper);
                b.EnableInClassList("is-focused", isFocus);
                b.EnableInClassList("is-dest", isDestOfFocus && !isFocus);
                b.EnableInClassList("is-lock-rel", isLockRelated && !isFocus && !isDestOfFocus);
                b.EnableInClassList("is-last", i == lastTraversedStep);

                int nextStepNum = ((i + 1) % seqCount) + 1;
                string lockInfo = s.RequiredStep >= 0
                    ? (s.IsUnlocked ? $" · открыта (пройдена #{s.RequiredStep + 1})" : $" · ЗАКОЛОЧЕНА (сначала пройдите #{s.RequiredStep + 1})")
                    : "";
                b.tooltip = $"Дверь #{i + 1} [{(isUpper ? "2Э" : "1Э")}] → к #{nextStepNum} ({MapNavGrid.GetMansionRoomName(s.DestRoomId)}){lockInfo}";
            }

            // Update ordered sequence rows.
            for (int i = 0; i < sequenceRows.Count; i++)
            {
                var r = sequenceRows[i];
                bool vis = i < seqCount;
                r.Root.style.display = vis ? DisplayStyle.Flex : DisplayStyle.None;
                if (!vis) continue;

                ref readonly var s = ref seqBuf[i];
                bool isUpper = MapNavGrid.MansionDoors[s.DoorIndex].ElevationY >= 400f;
                int nextNum = ((i + 1) % seqCount) + 1;

                r.NumLabel.text = (i + 1).ToString();
                r.NumLabel.EnableInClassList("state-passed", s.Traversed);
                r.NumLabel.EnableInClassList("state-open", s.IsUnlocked && !s.Traversed);
                r.NumLabel.EnableInClassList("state-locked", !s.IsUnlocked);

                r.RouteLabel.text = $"→ #{nextNum} · {MapNavGrid.GetMansionRoomName(s.DestRoomId)}";

                string meta;
                if (!s.IsUnlocked)
                    meta = $"нужн. #{s.RequiredStep + 1}";
                else if (unlocksChildStep[i] >= 0)
                {
                    string extra = unlocksChildCount[i] > 1 ? "+" : "";
                    meta = s.Traversed ? $"✓ #{unlocksChildStep[i] + 1}{extra}" : $"откр. #{unlocksChildStep[i] + 1}{extra}";
                }
                else
                    meta = s.Traversed ? "✓" : (isUpper ? "2Э" : "1Э");

                r.MetaLabel.text = meta;
                r.MetaLabel.EnableInClassList("meta-locked", !s.IsUnlocked);
                r.MetaLabel.EnableInClassList("meta-passed", s.Traversed);
                r.MetaLabel.EnableInClassList("meta-key", s.IsUnlocked && !s.Traversed && unlocksChildStep[i] >= 0);

                r.Root.EnableInClassList("is-focused", i == focus);
                r.Root.EnableInClassList("is-last", i == lastTraversedStep);
                r.Root.style.opacity = MatchesFloorFilter(isUpper) ? 1f : 0.42f;
            }
        }

        void UpdateDetailFooter()
        {
            int focus = ResolveEffectiveFocus(out bool explicitFocus);
            int sig = focus * 1009 + (explicitFocus ? 50000 : 0) + seqCount * 37
                + (focus >= 0 && focus < seqCount ? (seqBuf[focus].Traversed ? 1 : 0) + (seqBuf[focus].IsUnlocked ? 2 : 0) : 0);
            if (sig == lastDetailSig && shownDetailTitle != null) return;
            lastDetailSig = sig;

            if (focus >= 0 && focus < seqCount)
            {
                ref readonly var s = ref seqBuf[focus];
                int nextNum = ((focus + 1) % seqCount) + 1;
                string floorTag = MapNavGrid.MansionDoors[s.DoorIndex].ElevationY >= 400f ? "2Э" : "1Э";
                string prefix = explicitFocus ? (pinnedStep == focus ? "ЗАКРЕПЛЕНА: " : "") : "БЛИЖАЙШАЯ: ";
                string titleTxt = $"{prefix}Дверь #{focus + 1} [{floorTag}] → ведёт к #{nextNum} ({MapNavGrid.GetMansionRoomName(s.DestRoomId)})";

                detailSb.Clear();
                if (!s.IsUnlocked)
                    detailSb.Append("ЗАКОЛОЧЕНА — сначала пройдите дверь #").Append(s.RequiredStep + 1);
                else if (s.Traversed)
                    detailSb.Append("ПРОЙДЕНА ✓");
                else
                    detailSb.Append("ОТКРЫТА");

                if (unlocksChildCount[focus] > 0)
                {
                    detailSb.Append("  ·  открывает ");
                    bool first = true;
                    for (int j = 0; j < seqCount; j++)
                    {
                        if (seqBuf[j].RequiredStep != focus) continue;
                        if (!first) detailSb.Append(", ");
                        detailSb.Append('#').Append(j + 1);
                        first = false;
                    }
                }
                else if (s.RequiredStep >= 0 && s.IsUnlocked)
                {
                    detailSb.Append("  ·  открыта дверью #").Append(s.RequiredStep + 1);
                }
                string subTxt = detailSb.ToString();

                if (titleTxt != shownDetailTitle) { shownDetailTitle = titleTxt; detailTitleLabel.text = titleTxt; }
                if (subTxt != shownDetailSub) { shownDetailSub = subTxt; detailSubLabel.text = subTxt; }
            }
        }

        bool MatchesFloorFilter(bool isUpper) =>
            floorFilter == FloorFilter.All
            || (floorFilter == FloorFilter.Floor1 && !isUpper)
            || (floorFilter == FloorFilter.Floor2 && isUpper);

        void DrawVectorOverlay(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            if (p == null || seqCount <= 0) return;

            int focus = ResolveEffectiveFocus(out _);

            // 1. Sequence transition arcs (clean: default Focused mode draws ONLY the focused door's transition!).
            for (int i = 0; i < seqCount; i++)
            {
                bool isFocused = i == focus;
                if (arrowFilter == ArrowFilter.Focused && !isFocused) continue;
                if (arrowFilter == ArrowFilter.Locks && !isFocused) continue;

                ref readonly var s = ref seqBuf[i];
                var dSrc = MapNavGrid.MansionDoors[s.DoorIndex];
                var dDst = MapNavGrid.MansionDoors[s.DestDoorIndex];
                bool srcUpper = dSrc.ElevationY >= 400f;
                bool dstUpper = dDst.ElevationY >= 400f;
                bool floorDim = !MatchesFloorFilter(srcUpper) && !MatchesFloorFilter(dstUpper);

                Vector2 a = MansionLocalToCanvas(dSrc.LocalX, dSrc.LocalY);
                Vector2 b = MansionLocalToCanvas(dDst.LocalX, dDst.LocalY);

                Color col;
                float width;
                if (isFocused)
                {
                    col = !s.IsUnlocked
                        ? new Color(1.00f, 0.36f, 0.48f, 0.98f)
                        : new Color(0.38f, 0.94f, 1.00f, 0.98f);
                    width = 2.8f;
                }
                else
                {
                    float baseAlpha = floorDim ? 0.08f : 0.24f;
                    col = !s.IsUnlocked
                        ? new Color(0.92f, 0.28f, 0.38f, baseAlpha)
                        : s.Traversed
                            ? new Color(0.34f, 0.86f, 0.70f, baseAlpha * 1.1f)
                            : new Color(0.64f, 0.50f, 0.98f, baseAlpha);
                    width = 1.2f;
                }

                DrawCurvedArrow(p, a, b, col, width, curveSign: (i & 1) == 0 ? 1f : -1f, arrowSize: isFocused ? 8.0f : 4.6f);

                // Show exact deterministic room landing dot beside DestDoorIndex for the focused transition.
                if (isFocused)
                {
                    Vector2 axis = dDst.AxisIsX ? Vector2.right : Vector2.up;
                    float sign = s.DestExitSign >= 0 ? 1f : -1f;
                    Vector2 landLocal = new Vector2(dDst.LocalX, dDst.LocalY) + axis * (sign * 220f);
                    Vector2 landPt = MansionLocalToCanvas(landLocal.x, landLocal.y);
                    p.strokeColor = new Color(1.00f, 0.94f, 0.62f, 0.96f);
                    p.lineWidth = 1.8f;
                    p.BeginPath();
                    p.MoveTo(b);
                    p.LineTo(landPt);
                    p.Stroke();

                    p.fillColor = new Color(1.00f, 0.92f, 0.52f, 1.00f);
                    p.BeginPath();
                    p.Arc(landPt, 4.0f, 0f, 360f);
                    p.Fill();
                }
            }

            // 2. Unlock dependency dashed gold arrows (RequiredStep -> LockedStep).
            for (int i = 0; i < seqCount; i++)
            {
                ref readonly var s = ref seqBuf[i];
                if (s.RequiredStep < 0 || s.RequiredStep >= seqCount) continue;

                bool involvesFocus = focus >= 0 && (i == focus || s.RequiredStep == focus);
                if (arrowFilter == ArrowFilter.Focused && !involvesFocus) continue;

                var dReq = MapNavGrid.MansionDoors[seqBuf[s.RequiredStep].DoorIndex];
                var dLock = MapNavGrid.MansionDoors[s.DoorIndex];
                Vector2 a = MansionLocalToCanvas(dReq.LocalX, dReq.LocalY);
                Vector2 b = MansionLocalToCanvas(dLock.LocalX, dLock.LocalY);

                float alpha = involvesFocus ? 0.98f : (arrowFilter == ArrowFilter.Locks ? 0.84f : 0.40f);
                Color col = s.IsUnlocked
                    ? new Color(0.50f, 0.94f, 0.66f, alpha)
                    : new Color(1.00f, 0.82f, 0.30f, alpha);
                float width = involvesFocus ? 2.5f : 1.7f;
                DrawDashedCurveArrow(p, a, b, col, width, arrowSize: involvesFocus ? 7.4f : 5.6f);
            }

            // 3. Uncollected Memory Shards (small cyan dots).
            for (int i = 0; i < shardCount; i++)
            {
                ref readonly var sh = ref shardBuf[i];
                if (sh.Collected) continue;
                Vector2 pt = SimToCanvas(sh.Position.X, sh.Position.Y);
                float alpha = MatchesFloorFilter(sh.ElevationY >= 400f) ? 0.82f : 0.20f;
                DrawDiamond(p, pt, 2.8f, new Color(0.46f, 0.86f, 1.00f, alpha), new Color(0.10f, 0.24f, 0.36f, alpha));
            }

            // 5. Aoko's Sanctuary (white cross).
            if (sanctuaryActive)
            {
                Vector2 pt = SimToCanvas(sanctuaryPos.x, sanctuaryPos.y);
                p.strokeColor = new Color(0.92f, 0.97f, 1.00f, 0.92f);
                p.lineWidth = 1.8f;
                p.BeginPath();
                p.MoveTo(new Vector2(pt.x - 4.5f, pt.y));
                p.LineTo(new Vector2(pt.x + 4.5f, pt.y));
                p.MoveTo(new Vector2(pt.x, pt.y - 4.5f));
                p.LineTo(new Vector2(pt.x, pt.y + 4.5f));
                p.Stroke();
            }

            // 6. Mansion Key (gold diamond) & Exit Rift (emerald ring + diamond).
            if (!keyCollected)
            {
                Vector2 kp = SimToCanvas(keyPos.x, keyPos.y);
                DrawDiamond(p, kp, 6.0f, new Color(1.00f, 0.84f, 0.28f, 1.00f), new Color(0.28f, 0.14f, 0.04f, 1.00f));
            }

            Vector2 ep = SimToCanvas(exitPos.x, exitPos.y);
            p.strokeColor = new Color(0.38f, 1.00f, 0.72f, 0.95f);
            p.lineWidth = 2.0f;
            p.BeginPath();
            p.Arc(ep, 7.6f, 0f, 360f);
            p.Stroke();
            DrawDiamond(p, ep, 4.6f, new Color(0.42f, 1.00f, 0.76f, 1.00f), new Color(0.06f, 0.24f, 0.16f, 1.00f));

            // 7. Live Player Position + Facing Chevron.
            if (hasPlayer)
            {
                Vector2 pp = SimToCanvas(playerPos.x, playerPos.y);
                Vector2 fwd = new Vector2(playerFacing.x, -playerFacing.y);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector2.down;
                else fwd.Normalize();
                Vector2 right = new Vector2(-fwd.y, fwd.x);

                p.fillColor = new Color(0.24f, 0.88f, 1.00f, 0.16f);
                p.strokeColor = new Color(0.42f, 0.96f, 1.00f, 0.78f);
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.Arc(pp, 11.5f, 0f, 360f);
                p.Fill();
                p.Stroke();

                Vector2 tip = pp + fwd * 9.0f;
                Vector2 leftWing = pp - fwd * 5.2f - right * 5.8f;
                Vector2 backNotch = pp - fwd * 2.0f;
                Vector2 rightWing = pp - fwd * 5.2f + right * 5.8f;

                p.fillColor = new Color(0.98f, 1.00f, 1.00f, 1.00f);
                p.strokeColor = new Color(0.04f, 0.14f, 0.22f, 1.00f);
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.MoveTo(tip);
                p.LineTo(leftWing);
                p.LineTo(backNotch);
                p.LineTo(rightWing);
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }
        }

        static void DrawCurvedArrow(Painter2D p, Vector2 a, Vector2 b, Color col, float width, float curveSign, float arrowSize)
        {
            Vector2 delta = b - a;
            float dist = delta.magnitude;
            if (dist < 14f) return;
            Vector2 dir = delta / dist;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float bend = Mathf.Clamp(dist * 0.15f, 10f, 34f) * curveSign;

            Vector2 ctrl = (a + b) * 0.5f + perp * bend;
            Vector2 startDir = (ctrl - a).normalized;
            Vector2 endDir = (b - ctrl).normalized;
            Vector2 p0 = a + startDir * 11f;
            Vector2 p2 = b - endDir * 11.5f;

            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(p0);
            p.QuadraticCurveTo(ctrl, p2);
            p.Stroke();

            DrawArrowHead(p, p2, endDir, col, arrowSize);
        }

        static void DrawDashedCurveArrow(Painter2D p, Vector2 a, Vector2 b, Color col, float width, float arrowSize)
        {
            Vector2 delta = b - a;
            float dist = delta.magnitude;
            if (dist < 14f) return;
            Vector2 dir = delta / dist;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float bend = Mathf.Clamp(dist * 0.20f, 12f, 44f);
            Vector2 ctrl = (a + b) * 0.5f + perp * bend;

            Vector2 startDir = (ctrl - a).normalized;
            Vector2 endDir = (b - ctrl).normalized;
            Vector2 p0 = a + startDir * 11f;
            Vector2 p2 = b - endDir * 11.5f;

            const int segments = 14;
            p.strokeColor = col;
            p.lineWidth = width;
            for (int s = 0; s < segments; s += 2)
            {
                float t0 = s / (float)segments;
                float t1 = Mathf.Min(1f, (s + 1.15f) / segments);
                Vector2 q0 = EvalQuad(p0, ctrl, p2, t0);
                Vector2 q1 = EvalQuad(p0, ctrl, p2, t1);
                p.BeginPath();
                p.MoveTo(q0);
                p.LineTo(q1);
                p.Stroke();
            }

            DrawArrowHead(p, p2, endDir, col, arrowSize);
        }

        static Vector2 EvalQuad(Vector2 p0, Vector2 c, Vector2 p2, float t)
        {
            float u = 1f - t;
            return u * u * p0 + 2f * u * t * c + t * t * p2;
        }

        static void DrawArrowHead(Painter2D p, Vector2 tip, Vector2 dir, Color col, float size)
        {
            Vector2 side = new Vector2(-dir.y, dir.x);
            Vector2 wingL = tip - dir * size + side * (size * 0.58f);
            Vector2 wingR = tip - dir * size - side * (size * 0.58f);
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(tip);
            p.LineTo(wingL);
            p.LineTo(wingR);
            p.ClosePath();
            p.Fill();
        }

        static void DrawDiamond(Painter2D p, Vector2 c, float r, Color fill, Color stroke)
        {
            p.fillColor = fill;
            p.strokeColor = stroke;
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - r));
            p.LineTo(new Vector2(c.x + r, c.y));
            p.LineTo(new Vector2(c.x, c.y + r));
            p.LineTo(new Vector2(c.x - r, c.y));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        static Vector2 SimToCanvas(float simX, float simY) =>
            MansionLocalToCanvas(simX - MapNavGrid.MansionCenter.X, simY - MapNavGrid.MansionCenter.Y);

        static Vector2 MansionLocalToCanvas(float localX, float localY)
        {
            float u = (localX + MapNavGrid.MansionHalfWidth) / (MapNavGrid.MansionHalfWidth * 2f);
            float v = (localY + MapNavGrid.MansionHalfDepth) / (MapNavGrid.MansionHalfDepth * 2f);
            return new Vector2(Mathf.Clamp01(u) * CanvasWidth, (1f - Mathf.Clamp01(v)) * CanvasHeight);
        }

        static void AddLegendChip(VisualElement parent, string text, string cls)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("void-map-legend-item");
            lbl.AddToClassList(cls);
            parent.Add(lbl);
        }

        static Texture2D EnsureBlueprintTexture()
        {
            if (sharedBlueprintTex != null) return sharedBlueprintTex;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            const int w = BlueprintTexWidth;
            const int h = BlueprintTexHeight;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, mipChain: false)
            {
                name = "VoidMansionBlueprintTex",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[w * h];
            var cWall = new Color32(12, 13, 19, 255);
            var cWallTrim = new Color32(58, 64, 86, 255);
            var cFloor1 = new Color32(34, 38, 52, 255);
            var cFloor2 = new Color32(58, 38, 62, 255);
            var cStairs = new Color32(94, 72, 48, 255);
            var cCourt = new Color32(25, 38, 36, 255);
            var cDoor = new Color32(108, 96, 70, 255);

            float minX = MapNavGrid.MansionCenter.X - MapNavGrid.MansionHalfWidth;
            float minY = MapNavGrid.MansionCenter.Y - MapNavGrid.MansionHalfDepth;
            float spanX = MapNavGrid.MansionHalfWidth * 2f;
            float spanY = MapNavGrid.MansionHalfDepth * 2f;

            var walkMask = new bool[w * h];
            for (int py = 0; py < h; py++)
            {
                float simY = minY + ((py + 0.5f) / h) * spanY;
                float ly = simY - MapNavGrid.MansionCenter.Y;
                int row = py * w;
                for (int px = 0; px < w; px++)
                {
                    float simX = minX + ((px + 0.5f) / w) * spanX;
                    float lx = simX - MapNavGrid.MansionCenter.X;
                    float ax = Mathf.Abs(lx);

                    bool hasCell = MapNavGrid.TrySampleMansionNavCell(simX, simY, out byte cf);
                    bool walkable = hasCell && (cf & MapNavGrid.NavWalkable) != 0;
                    walkMask[row + px] = walkable;

                    if (MapNavGrid.IsInsideAnyMansionDoorPublic(lx, ly))
                    {
                        pixels[row + px] = cDoor;
                    }
                    else if (!walkable)
                    {
                        pixels[row + px] = cWall;
                    }
                    else
                    {
                        float gh = MapNavGrid.SampleMansionHeight(simX, simY);
                        if (gh >= 520f)
                            pixels[row + px] = cFloor2;
                        else if (gh >= 320f)
                            pixels[row + px] = cStairs;
                        else if ((ax < MapNavGrid.MansionBalconyOuterX && ly < MapNavGrid.MansionFoyerSouthY)
                            || (ax < MapNavGrid.MansionGardenHalfW && ly > MapNavGrid.MansionNorthLandingTopY + 64f))
                            pixels[row + px] = cCourt;
                        else
                            pixels[row + px] = cFloor1;
                    }
                }
            }

            for (int py = 1; py < h - 1; py++)
            {
                int row = py * w;
                for (int px = 1; px < w - 1; px++)
                {
                    if (walkMask[row + px]) continue;
                    if (walkMask[row + px - 1] || walkMask[row + px + 1]
                        || walkMask[row - w + px] || walkMask[row + w + px])
                    {
                        pixels[row + px] = cWallTrim;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            sharedBlueprintTex = tex;
            return sharedBlueprintTex;
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedBlueprintTex);
        }
    }
}
