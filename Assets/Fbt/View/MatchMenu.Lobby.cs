using System;
using System.Collections.Generic;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class MatchMenu
    {
        sealed class PreMatchRowView
        {
            public VisualElement Root;
            public Label Name;
            public Label Badge;
        }

        sealed class DraftRosterRowView
        {
            public VisualElement Root;
            public VisualElement Portrait;
            public Label Question;
            public Label Name;
            public Label Pick;
        }

        sealed class DraftCardView
        {
            public string Loadout;
            public Button Button;
            public VisualElement Art;
            public Label Badge;
        }

        TextField playerNameField;
        Button lobbyCreateRoomBtn;

        VisualElement lobbyRoomPanel, preMatchView, draftView;
        Label roomPhaseTitle, roomSubtitle, preMatchSummary, draftSummary, draftSectionCaption, draftSectionHint;
        Button roomLeaveBtn, preMatchReadyBtn, preMatchImmediateBtn, preMatchStartDraftBtn;
        Button joinBlueBtn, joinRedBtn, joinSpecBtn;
        Button draftSkipBtn, draftConfirmBtn;
        VisualElement[] teamColumnLists;
        Label[] teamColumnHeaders;
        VisualElement[] draftTeamLists;
        VisualElement draftHeroesGrid, draftMastersGrid;
        KitInspectorView draftInspector;
        Label draftInspectorHeading;
        VisualElement draftInspectorToggleRow;
        Button draftInspectMasterBtn, draftInspectOwnHeroBtn;
        readonly List<PreMatchRowView>[] preMatchRows = { new(), new(), new() };
        readonly List<DraftRosterRowView>[] draftRosterRows = { new(), new() };
        readonly List<DraftCardView> draftHeroCards = new List<DraftCardView>();
        readonly List<DraftCardView> draftMasterCards = new List<DraftCardView>();

        string selectedDraftHero = "";
        string selectedDraftMaster = "";
        string inspectedDraftHero = "";
        string inspectedDraftMaster = "";
        bool draftInspectingOwnHero;
        string shownDraftInspectLoadout = "";
        bool shownDraftInspectIsMaster;
        LobbyPhase lastShownRoomPhase = (LobbyPhase)255;

        bool IsLobbyTextFieldFocused()
        {
            var focused = lobby?.panel?.focusController.focusedElement as VisualElement;
            if (focused == null) return false;
            return (address != null && address.Contains(focused)) || (playerNameField != null && playerNameField.Contains(focused));
        }

        void SyncPlayerNameToNet()
        {
            if (net == null || playerNameField == null) return;
            string clean = string.IsNullOrWhiteSpace(playerNameField.value) ? "Игрок" : playerNameField.value.Trim();
            if (clean.Length > 20) clean = clean.Substring(0, 20);
            net.PlayerName = clean;
            PlayerPrefs.SetString(GameNet.PlayerNamePrefKey, clean);
        }

        void InitLobbyAndDraftUi(IReadOnlyList<string> playable, IReadOnlyList<string> masters)
        {
            if (address != null && address.parent != null)
            {
                var row = address.parent;
                var nameLabel = new Label("Имя игрока");
                nameLabel.AddToClassList("lobby-field-label");
                playerNameField = new TextField { name = "player-name", value = net != null ? net.PlayerName : "Игрок", maxLength = 20 };
                playerNameField.AddToClassList("lobby-address-input");
                playerNameField.style.width = 164;
                playerNameField.style.marginRight = 14;
                address.style.width = 184;
                playerNameField.RegisterValueChangedCallback(_ => SyncPlayerNameToNet());
                row.Insert(0, playerNameField);
                row.Insert(0, nameLabel);
            }

            if (lobbyStart != null && lobbyStart.parent != null)
            {
                var footer = lobbyStart.parent;
                if (lobbySummary != null) lobbySummary.style.flexGrow = 1;
                lobbyCreateRoomBtn = new Button(OnCreateLobbyRoomClicked) { name = "lobby-create-room", text = "Создать лобби (драфт)" };
                StyleSecondaryActionButton(lobbyCreateRoomBtn, height: 50, marginRight: 10, fontSize: 14);
                footer.Insert(Mathf.Max(0, footer.IndexOf(lobbyStart)), lobbyCreateRoomBtn);
            }

            BuildConnectedRoomPanel(playable, masters);
            SetStartMode(hostMode);
        }

        void OnCreateLobbyRoomClicked()
        {
            GameAudioManager.PlayUiClick();
            if (lobbyStatus != null) lobbyStatus.text = "";
            if (net == null) return;
            SyncPlayerNameToNet();
            net.SelectedHero = selectedLobbyHero;
            net.SelectedMaster = selectedLobbyMaster;
            selectedDraftHero = selectedLobbyHero;
            selectedDraftMaster = selectedLobbyMaster;
            if (!net.StartLobbyRoom() && lobbyStatus != null) lobbyStatus.text = "Не удалось создать лобби.";
        }

        void BuildConnectedRoomPanel(IReadOnlyList<string> playable, IReadOnlyList<string> masters)
        {
            var lobbyMain = lobbyPlayPanel?.parent;
            if (lobbyMain == null) return;

            lobbyRoomPanel = new VisualElement { name = "lobby-room-panel", style = { display = DisplayStyle.None, flexGrow = 1, minHeight = 0 } };
            lobbyRoomPanel.AddToClassList("lobby-play-panel");

            var header = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row, flexShrink = 0, justifyContent = Justify.SpaceBetween, alignItems = Align.Center,
                    paddingBottom = 10, borderBottomWidth = 1, borderBottomColor = C32(43, 48, 60, 255),
                },
            };
            var titleCol = new VisualElement();
            roomPhaseTitle = new Label("ЛОББИ МАТЧА") { style = { marginBottom = 2 } };
            roomPhaseTitle.AddToClassList("lobby-heading");
            roomSubtitle = new Label("") { style = { fontSize = 12, color = C32(167, 174, 189, 255) } };
            titleCol.Add(roomPhaseTitle);
            titleCol.Add(roomSubtitle);

            roomLeaveBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.Disconnect(); }) { text = "Покинуть лобби" };
            roomLeaveBtn.style.height = 36;
            HudChrome.Pad(roomLeaveBtn, 0, 14);
            roomLeaveBtn.style.backgroundColor = C32(58, 20, 24, 255);
            HudChrome.BorderColor(roomLeaveBtn, C32(184, 67, 74, 255));
            roomLeaveBtn.style.color = C32(255, 180, 176, 255);

            header.Add(titleCol);
            header.Add(roomLeaveBtn);
            lobbyRoomPanel.Add(header);

            BuildPreMatchSubView();
            BuildDraftSubView(playable, masters);
            lobbyMain.Add(lobbyRoomPanel);
        }

        void BuildPreMatchSubView()
        {
            preMatchView = new VisualElement { style = { flexGrow = 1, justifyContent = Justify.SpaceBetween } };
            var columnsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1, marginTop = 14, marginBottom = 12 } };

            teamColumnLists = new VisualElement[3];
            teamColumnHeaders = new Label[3];
            string[] titles = { "СИНИЕ", "КРАСНЫЕ", "НАБЛЮДАТЕЛИ" };
            string[] joinTexts = { "В команду Синих", "В команду Красных", "В наблюдатели" };
            Color[] accents = { C32(79, 163, 255, 255), C32(232, 64, 75, 255), C32(167, 174, 189, 255) };
            var joinBtns = new Button[3];

            for (int t = 0; t < 3; t++)
            {
                byte teamByte = (byte)t;
                var col = StyleBox(new VisualElement { style = { flexBasis = 0, flexGrow = 1, marginRight = t < 2 ? 12 : 0 } },
                    10, 12, C32(14, 16, 22, 255), C32(43, 48, 60, 255), 8);
                col.style.borderTopWidth = 3;
                col.style.borderTopColor = accents[t];

                var colHead = new VisualElement
                {
                    style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 },
                };
                var titleLbl = new Label(titles[t]) { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, color = accents[t] } };
                teamColumnHeaders[t] = titleLbl;

                var joinBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestSetTeam(teamByte); })
                {
                    text = joinTexts[t], style = { height = 26, fontSize = 11 },
                };
                HudChrome.Pad(joinBtn, 0, 10);
                joinBtns[t] = joinBtn;

                colHead.Add(titleLbl);
                colHead.Add(joinBtn);
                col.Add(colHead);

                var list = new VisualElement { style = { flexGrow = 1 } };
                teamColumnLists[t] = list;
                col.Add(list);
                columnsRow.Add(col);
            }
            joinBlueBtn = joinBtns[0];
            joinRedBtn = joinBtns[1];
            joinSpecBtn = joinBtns[2];

            var footer = new VisualElement();
            footer.AddToClassList("lobby-footer");
            preMatchSummary = new Label("") { style = { flexGrow = 1 } };
            preMatchSummary.AddToClassList("lobby-summary");

            var actions = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            preMatchReadyBtn = new Button(OnToggleReadyClicked) { text = "ГОТОВ", style = { minWidth = 136 } };
            StyleSecondaryActionButton(preMatchReadyBtn, height: 46, marginRight: 10, fontSize: 13);

            preMatchImmediateBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestStartImmediate(); }) { text = "СТАРТ БЕЗ ДРАФТА" };
            StyleSecondaryActionButton(preMatchImmediateBtn, height: 46, marginRight: 10, fontSize: 13);

            preMatchStartDraftBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestStartDraft(); })
            {
                text = "НАЧАТЬ ДРАФТ", style = { width = 190, height = 46, fontSize = 15 },
            };
            preMatchStartDraftBtn.AddToClassList("lobby-start-btn");

            actions.Add(preMatchReadyBtn);
            actions.Add(preMatchImmediateBtn);
            actions.Add(preMatchStartDraftBtn);
            footer.Add(preMatchSummary);
            footer.Add(actions);

            preMatchView.Add(columnsRow);
            preMatchView.Add(footer);
            lobbyRoomPanel.Add(preMatchView);
        }

        void BuildDraftSubView(IReadOnlyList<string> playable, IReadOnlyList<string> masters)
        {
            draftView = new VisualElement { style = { flexGrow = 1, minHeight = 0, justifyContent = Justify.SpaceBetween, display = DisplayStyle.None } };
            var rosterStrip = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0, marginTop = 10, marginBottom = 10 } };
            draftTeamLists = new VisualElement[2];
            string[] tNames = { "СИНИЕ", "КРАСНЫЕ" };
            Color[] tColors = { C32(79, 163, 255, 255), C32(232, 64, 75, 255) };

            for (int t = 0; t < 2; t++)
            {
                var box = StyleBox(new VisualElement { style = { flexBasis = 0, flexGrow = 1, marginRight = t == 0 ? 12 : 0 } },
                    8, 10, C32(14, 16, 22, 255), C32(43, 48, 60, 255), 6);
                box.style.borderLeftWidth = 3;
                box.style.borderLeftColor = tColors[t];
                box.Add(new Label(tNames[t]) { style = { fontSize = 11, unityFontStyleAndWeight = FontStyle.Bold, color = tColors[t], marginBottom = 4 } });
                draftTeamLists[t] = new VisualElement();
                box.Add(draftTeamLists[t]);
                rosterStrip.Add(box);
            }

            var draftBodyRow = new VisualElement { name = "draft-body-row" };
            draftBodyRow.AddToClassList("draft-body-row");

            var pickerWrap = new VisualElement { name = "draft-picker-col" };
            pickerWrap.AddToClassList("draft-picker-col");
            var secHead = new VisualElement();
            secHead.AddToClassList("lobby-section-head");
            secHead.style.flexDirection = FlexDirection.Column;
            secHead.style.alignItems = Align.FlexStart;
            draftSectionCaption = new Label("СЛУГА");
            draftSectionCaption.AddToClassList("lobby-caption");
            draftSectionHint = new Label("") { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 6 } };
            draftSectionHint.AddToClassList("lobby-section-hint");
            secHead.Add(draftSectionCaption);
            secHead.Add(draftSectionHint);
            pickerWrap.Add(secHead);

            var gridScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            gridScroll.AddToClassList("kit-scroll");

            draftHeroesGrid = new VisualElement();
            draftHeroesGrid.AddToClassList("lobby-cards-grid");
            for (int i = 0; i < playable.Count; i++)
            {
                string loadout = playable[i];
                var cv = CreateDraftCard(loadout, false, () => OnDraftHeroCardClicked(loadout));
                draftHeroCards.Add(cv);
                draftHeroesGrid.Add(cv.Button);
            }

            draftMastersGrid = new VisualElement();
            draftMastersGrid.AddToClassList("lobby-cards-grid");
            for (int i = 0; i < masters.Count; i++)
            {
                string loadout = masters[i];
                var cv = CreateDraftCard(loadout, true, () => OnDraftMasterCardClicked(loadout));
                draftMasterCards.Add(cv);
                draftMastersGrid.Add(cv.Button);
            }
            gridScroll.Add(draftHeroesGrid);
            gridScroll.Add(draftMastersGrid);
            pickerWrap.Add(gridScroll);

            var inspectorCol = new VisualElement { name = "draft-inspector-col" };
            inspectorCol.AddToClassList("draft-inspector-col");

            var inspectorBar = new VisualElement();
            inspectorBar.AddToClassList("draft-inspector-bar");
            draftInspectorHeading = new Label("ОПИСАНИЕ СЛУГИ");
            draftInspectorHeading.AddToClassList("lobby-caption");
            draftInspectorHeading.style.marginBottom = 0;

            draftInspectorToggleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, display = DisplayStyle.None } };
            draftInspectMasterBtn = new Button(() => { GameAudioManager.PlayUiClick(); draftInspectingOwnHero = false; SyncDraftInspectorCurrent(); }) { text = "Мастер" };
            draftInspectMasterBtn.AddToClassList("draft-inspect-tab-btn");
            draftInspectOwnHeroBtn = new Button(() => { GameAudioManager.PlayUiClick(); draftInspectingOwnHero = true; SyncDraftInspectorCurrent(); }) { text = "Мой Слуга" };
            draftInspectOwnHeroBtn.AddToClassList("draft-inspect-tab-btn");
            draftInspectorToggleRow.Add(draftInspectMasterBtn);
            draftInspectorToggleRow.Add(draftInspectOwnHeroBtn);

            inspectorBar.Add(draftInspectorHeading);
            inspectorBar.Add(draftInspectorToggleRow);
            draftInspector = new KitInspectorView(compact: true, onOpenTalents: openTalentPreview);
            inspectorCol.Add(inspectorBar);
            inspectorCol.Add(draftInspector.Root);

            draftBodyRow.Add(pickerWrap);
            draftBodyRow.Add(inspectorCol);

            var footer = new VisualElement { style = { flexShrink = 0 } };
            footer.AddToClassList("lobby-footer");
            draftSummary = new Label("") { style = { flexGrow = 1 } };
            draftSummary.AddToClassList("lobby-summary");

            var actions = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            draftSkipBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestStartImmediate(); }) { text = "СТАРТ СЕЙЧАС" };
            StyleSecondaryActionButton(draftSkipBtn, height: 46, marginRight: 10, fontSize: 13);

            draftConfirmBtn = new Button(OnConfirmDraftPickClicked)
            {
                text = "ПОДТВЕРДИТЬ ВЫБОР", style = { width = 236, height = 46, fontSize = 15 },
            };
            draftConfirmBtn.AddToClassList("lobby-start-btn");

            actions.Add(draftSkipBtn);
            actions.Add(draftConfirmBtn);
            footer.Add(draftSummary);
            footer.Add(actions);

            draftView.Add(rosterStrip);
            draftView.Add(draftBodyRow);
            draftView.Add(footer);
            lobbyRoomPanel.Add(draftView);
        }

        static DraftCardView CreateDraftCard(string loadout, bool isMaster, Action onSelect)
        {
            var card = CreatePickCard(loadout, isMaster, onSelect);
            var badge = StyleBox(new Label("")
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    position = Position.Absolute, top = 5, right = 5, fontSize = 9,
                    unityFontStyleAndWeight = FontStyle.Bold, color = C32(255, 226, 143, 255), display = DisplayStyle.None,
                },
            }, 1, 5, C32(11, 13, 18, 232), C32(245, 201, 92, 255), 3);
            card.Add(badge);
            return new DraftCardView { Loadout = loadout, Button = card, Art = card.Q(className: "lobby-pick-art"), Badge = (Label)badge };
        }

        void OnToggleReadyClicked()
        {
            GameAudioManager.PlayUiClick();
            if (TryGetOwnLobbySlot(out var own)) net.RequestSetReady(!own.Ready);
        }

        void OnConfirmDraftPickClicked()
        {
            GameAudioManager.PlayUiClick();
            if (net.CurrentLobbyPhase == LobbyPhase.DraftHero && !string.IsNullOrEmpty(selectedDraftHero))
                net.RequestPickHero(selectedDraftHero, lockIn: true);
            else if (net.CurrentLobbyPhase == LobbyPhase.DraftMaster && !string.IsNullOrEmpty(selectedDraftMaster))
                net.RequestPickMaster(selectedDraftMaster, lockIn: true);
        }

        bool TryGetOwnLobbySlot(out LobbySlotInfo own)
        {
            var slots = net.LobbySlots;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].SlotIndex == net.OwnSlotIndex) { own = slots[i]; return true; }
            own = default;
            return false;
        }

        void UpdateLobbyOverlay(bool connectedOrStarting)
        {
            bool showRoom = connectedOrStarting && net.CurrentLobbyPhase != LobbyPhase.InMatch;
            if (showRoom && !wasShowingRoom) SetCodexOpen(false);
            wasShowingRoom = showRoom;

            if (lobbyPlayPanel != null) lobbyPlayPanel.style.display = (!showRoom && !codexOpen) ? DisplayStyle.Flex : DisplayStyle.None;
            codexPanel?.Show(codexOpen);
            if (lobbyRoomPanel != null) lobbyRoomPanel.style.display = (showRoom && !codexOpen) ? DisplayStyle.Flex : DisplayStyle.None;
            if (!showRoom || codexOpen || lobbyRoomPanel == null) return;

            bool isHost = net.Network.IsHostStarted;
            var phase = net.CurrentLobbyPhase;
            int sec = Mathf.Max(0, Mathf.CeilToInt(net.DraftRemaining));

            roomPhaseTitle.text = phase switch
            {
                LobbyPhase.DraftHero => $"ДРАФТ СЛУГ · {sec} с",
                LobbyPhase.DraftMaster => $"ДРАФТ МАСТЕРОВ · {sec} с",
                _ => "ЛОББИ МАТЧА",
            };
            roomSubtitle.text = $"{activeMapLabel}  ·  {(isHost ? "Хост комнаты" : "Клиент")}  ·  Игроков: {net.LobbySlots.Count}";

            bool hasOwn = TryGetOwnLobbySlot(out var ownSlot);
            if (phase != lastShownRoomPhase)
            {
                lastShownRoomPhase = phase;
                if (hasOwn)
                {
                    if (!string.IsNullOrEmpty(ownSlot.HeroLoadout)) selectedDraftHero = ownSlot.HeroLoadout;
                    if (!string.IsNullOrEmpty(ownSlot.MasterLoadout)) selectedDraftMaster = ownSlot.MasterLoadout;
                }
                inspectedDraftHero = selectedDraftHero;
                inspectedDraftMaster = selectedDraftMaster;
                draftInspectingOwnHero = false;
                shownDraftInspectLoadout = "";
            }

            bool inPreMatch = phase == LobbyPhase.PreMatch;
            preMatchView.style.display = inPreMatch ? DisplayStyle.Flex : DisplayStyle.None;
            draftView.style.display = inPreMatch ? DisplayStyle.None : DisplayStyle.Flex;
            if (inPreMatch) UpdatePreMatchRoom(isHost, hasOwn, ownSlot);
            else UpdateDraftRoom(phase, isHost, hasOwn, ownSlot);
        }

        void OnDraftHeroCardClicked(string loadout)
        {
            inspectedDraftHero = loadout;
            if (net != null && net.CurrentLobbyPhase == LobbyPhase.DraftHero && TryGetOwnLobbySlot(out var ownSlot))
            {
                var slots = net.LobbySlots;
                bool allTaken = AreAllHeroesTaken(slots);
                bool taken = !allTaken && IsHeroLockedByAnyone(slots, loadout, ownSlot.SlotIndex);
                if (ownSlot.Team != 2 && !ownSlot.HeroLocked && !taken)
                {
                    selectedDraftHero = loadout;
                    net.RequestPickHero(loadout, false);
                }
            }
            SyncDraftInspectorCurrent();
        }

        void OnDraftMasterCardClicked(string loadout)
        {
            inspectedDraftMaster = loadout;
            draftInspectingOwnHero = false;
            if (net != null && net.CurrentLobbyPhase == LobbyPhase.DraftMaster && TryGetOwnLobbySlot(out var ownSlot))
            {
                if (ownSlot.Team != 2 && !ownSlot.MasterLocked)
                {
                    selectedDraftMaster = loadout;
                    net.RequestPickMaster(loadout, false);
                }
            }
            SyncDraftInspectorCurrent();
        }

        void SyncDraftInspectorCurrent()
        {
            if (net == null) return;
            bool hasOwn = TryGetOwnLobbySlot(out var ownSlot);
            SyncDraftInspector(net.CurrentLobbyPhase, hasOwn, ownSlot);
        }

        void SyncDraftInspector(LobbyPhase phase, bool hasOwn, LobbySlotInfo ownSlot)
        {
            if (draftInspector == null) return;
            bool isHeroPhase = phase == LobbyPhase.DraftHero;
            bool canToggleOwnHero = !isHeroPhase && hasOwn && !string.IsNullOrEmpty(ownSlot.HeroLoadout);
            if (draftInspectorToggleRow != null)
                draftInspectorToggleRow.style.display = canToggleOwnHero ? DisplayStyle.Flex : DisplayStyle.None;
            if (!canToggleOwnHero) draftInspectingOwnHero = false;

            draftInspectMasterBtn?.EnableInClassList("active", !draftInspectingOwnHero);
            draftInspectOwnHeroBtn?.EnableInClassList("active", draftInspectingOwnHero);

            string targetLoadout;
            bool targetIsMaster;
            if (isHeroPhase)
            {
                targetIsMaster = false;
                targetLoadout = !string.IsNullOrEmpty(inspectedDraftHero) ? inspectedDraftHero
                    : !string.IsNullOrEmpty(selectedDraftHero) ? selectedDraftHero
                    : (draftHeroCards.Count > 0 ? draftHeroCards[0].Loadout : "");
                if (draftInspectorHeading != null)
                    draftInspectorHeading.text = "ОПИСАНИЕ СЛУГИ";
            }
            else if (draftInspectingOwnHero && canToggleOwnHero)
            {
                targetIsMaster = false;
                targetLoadout = ownSlot.HeroLoadout;
                if (draftInspectorHeading != null)
                    draftInspectorHeading.text = "ВАШ ВЫБРАННЫЙ СЛУГА";
            }
            else
            {
                targetIsMaster = true;
                targetLoadout = !string.IsNullOrEmpty(inspectedDraftMaster) ? inspectedDraftMaster
                    : !string.IsNullOrEmpty(selectedDraftMaster) ? selectedDraftMaster
                    : (draftMasterCards.Count > 0 ? draftMasterCards[0].Loadout : "");
                if (draftInspectorHeading != null)
                    draftInspectorHeading.text = "ОПИСАНИЕ МАСТЕРА";
            }

            if (targetLoadout != shownDraftInspectLoadout || targetIsMaster != shownDraftInspectIsMaster)
            {
                shownDraftInspectLoadout = targetLoadout;
                shownDraftInspectIsMaster = targetIsMaster;
                if (targetIsMaster) draftInspector.ShowMaster(targetLoadout);
                else draftInspector.ShowHero(targetLoadout);
            }
        }

        bool AreAllHeroesTaken(IReadOnlyList<LobbySlotInfo> slots)
        {
            for (int c = 0; c < draftHeroCards.Count; c++)
                if (!IsHeroLockedByAnyone(slots, draftHeroCards[c].Loadout, -1))
                    return false;
            return true;
        }

        void UpdatePreMatchRoom(bool isHost, bool hasOwn, LobbySlotInfo ownSlot)
        {
            var slots = net.LobbySlots;
            int[] counts = { 0, 0, 0 };
            int readyCombatants = 0, totalCombatants = 0;

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                int t = s.Team <= 2 ? s.Team : 0;
                var row = EnsurePreMatchRow(t, counts[t]++);
                row.Root.style.display = DisplayStyle.Flex;
                row.Name.text = hasOwn && s.SlotIndex == ownSlot.SlotIndex ? $"{s.PlayerName} (Вы)" : s.PlayerName;
                if (t == 2)
                {
                    row.Badge.text = "ЗРИТЕЛЬ";
                    row.Badge.style.color = C32(167, 174, 189, 255);
                }
                else
                {
                    totalCombatants++;
                    if (s.Ready) readyCombatants++;
                    row.Badge.text = s.Ready ? "✓ ГОТОВ" : "НЕ ГОТОВ";
                    row.Badge.style.color = s.Ready ? C32(95, 220, 112, 255) : C32(255, 180, 176, 255);
                }
            }

            string[] baseTitles = { "СИНИЕ", "КРАСНЫЕ", "НАБЛЮДАТЕЛИ" };
            for (int t = 0; t < 3; t++)
            {
                teamColumnHeaders[t].text = $"{baseTitles[t]} ({counts[t]})";
                for (int r = counts[t]; r < preMatchRows[t].Count; r++) preMatchRows[t][r].Root.style.display = DisplayStyle.None;
            }

            joinBlueBtn.SetEnabled(hasOwn && ownSlot.Team != 0);
            joinRedBtn.SetEnabled(hasOwn && ownSlot.Team != 1);
            joinSpecBtn.SetEnabled(hasOwn && ownSlot.Team != 2);

            bool isSpec = hasOwn && ownSlot.Team == 2;
            preMatchReadyBtn.style.display = isSpec ? DisplayStyle.None : DisplayStyle.Flex;
            preMatchReadyBtn.SetEnabled(hasOwn && !isSpec);
            preMatchReadyBtn.text = hasOwn && ownSlot.Ready ? "НЕ ГОТОВ" : "ГОТОВ";

            preMatchImmediateBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            preMatchStartDraftBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            preMatchImmediateBtn.SetEnabled(totalCombatants > 0);
            preMatchStartDraftBtn.SetEnabled(totalCombatants > 0);

            preMatchSummary.text = slots.Count == 0
                ? "Подключение к комнате…"
                : $"Бойцов готово: {readyCombatants} / {totalCombatants}" + (isHost ? "  ·  Хост может запустить драфт в любой момент" : "  ·  Ожидание запуска хостом");
        }

        void UpdateDraftRoom(LobbyPhase phase, bool isHost, bool hasOwn, LobbySlotInfo ownSlot)
        {
            var slots = net.LobbySlots;
            bool isHeroPhase = phase == LobbyPhase.DraftHero;
            int[] counts = { 0, 0 };

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.Team > 1) continue;
                var row = EnsureDraftRosterRow(s.Team, counts[s.Team]++);
                row.Root.style.display = DisplayStyle.Flex;
                row.Name.text = (hasOwn && s.SlotIndex == ownSlot.SlotIndex ? $"{s.PlayerName} (Вы)" : s.PlayerName) + (s.Connected ? "" : " [ОТКЛ.]");

                bool hasHero = !string.IsNullOrEmpty(s.HeroLoadout);
                var heroVis = hasHero ? HeroVisual.For(s.HeroLoadout) : null;
                row.Portrait.style.backgroundImage = hasHero && heroVis.PortraitTexture != null
                    ? new StyleBackground(heroVis.PortraitTexture) : new StyleBackground();
                row.Question.style.display = hasHero ? DisplayStyle.None : DisplayStyle.Flex;

                if (isHeroPhase)
                {
                    row.Pick.text = s.HeroLocked && hasHero ? $"{heroVis.ShortName} · ✓" : hasHero ? $"{heroVis.ShortName}…" : "? · выбирает";
                    row.Pick.style.color = s.HeroLocked ? C32(95, 220, 112, 255) : C32(167, 174, 189, 255);
                }
                else
                {
                    string mText = !string.IsNullOrEmpty(s.MasterLoadout) ? HeroVisual.For(s.MasterLoadout).ShortName : "?";
                    string hText = hasHero ? heroVis.ShortName : "?";
                    row.Pick.text = s.MasterLocked ? $"{hText} + {mText} · ✓" : $"{hText} + {mText}…";
                    row.Pick.style.color = s.MasterLocked ? C32(95, 220, 112, 255) : C32(245, 201, 92, 255);
                }
            }

            for (int t = 0; t < 2; t++)
                for (int r = counts[t]; r < draftRosterRows[t].Count; r++) draftRosterRows[t][r].Root.style.display = DisplayStyle.None;

            draftSectionCaption.text = isHeroPhase ? "СЛУГА" : "МАСТЕР";
            draftSectionHint.text = isHeroPhase
                ? "Уникальный выбор — занятые Слуги блокируются для остальных игроков"
                : "Мастера могут повторяться · командные печати и навык";
            draftHeroesGrid.style.display = isHeroPhase ? DisplayStyle.Flex : DisplayStyle.None;
            draftMastersGrid.style.display = isHeroPhase ? DisplayStyle.None : DisplayStyle.Flex;

            bool isSpec = !hasOwn || ownSlot.Team == 2;
            bool allHeroesTaken = AreAllHeroesTaken(slots);

            if (isHeroPhase)
            {
                if (hasOwn && ownSlot.HeroLocked && !string.IsNullOrEmpty(ownSlot.HeroLoadout))
                    selectedDraftHero = ownSlot.HeroLoadout;
                else if (IsHeroLockedByAnyone(slots, selectedDraftHero, ownSlot.SlotIndex) && !allHeroesTaken)
                    for (int c = 0; c < draftHeroCards.Count; c++)
                        if (!IsHeroLockedByAnyone(slots, draftHeroCards[c].Loadout, ownSlot.SlotIndex)) { selectedDraftHero = draftHeroCards[c].Loadout; break; }

                string activeInspect = string.IsNullOrEmpty(inspectedDraftHero) ? selectedDraftHero : inspectedDraftHero;
                for (int c = 0; c < draftHeroCards.Count; c++)
                {
                    var card = draftHeroCards[c];
                    bool taken = IsHeroLockedByAnyone(slots, card.Loadout, hasOwn ? ownSlot.SlotIndex : -1) && !allHeroesTaken;
                    bool ownLocked = hasOwn && ownSlot.HeroLocked && ownSlot.HeroLoadout == card.Loadout;
                    card.Button.EnableInClassList("active", card.Loadout == selectedDraftHero || ownLocked);
                    card.Button.EnableInClassList("inspecting", card.Loadout == activeInspect);
                    card.Button.EnableInClassList("draft-taken", taken);
                    if (card.Art != null) card.Art.style.opacity = taken ? 0.35f : 1f;
                    card.Badge.style.display = (taken || ownLocked) ? DisplayStyle.Flex : DisplayStyle.None;
                    card.Badge.text = ownLocked ? "ВЫБРАН" : "ЗАНЯТ";
                }

                bool canConfirm = !isSpec && !ownSlot.HeroLocked && !string.IsNullOrEmpty(selectedDraftHero)
                    && (!IsHeroLockedByAnyone(slots, selectedDraftHero, ownSlot.SlotIndex) || allHeroesTaken);
                draftConfirmBtn.SetEnabled(canConfirm);
                draftConfirmBtn.text = isSpec ? "РЕЖИМ ЗРИТЕЛЯ" : ownSlot.HeroLocked ? "ОЖИДАНИЕ ИГРОКОВ…" : "ПОДТВЕРДИТЬ ВЫБОР";
                string hName = !string.IsNullOrEmpty(selectedDraftHero) ? HeroVisual.For(selectedDraftHero).Name : "—";
                draftSummary.text = isSpec ? "Наблюдатель — ожидание завершения драфта" : $"Выбран Слуга: {hName}";
            }
            else
            {
                if (hasOwn && ownSlot.MasterLocked && !string.IsNullOrEmpty(ownSlot.MasterLoadout))
                    selectedDraftMaster = ownSlot.MasterLoadout;

                string activeInspect = string.IsNullOrEmpty(inspectedDraftMaster) ? selectedDraftMaster : inspectedDraftMaster;
                for (int c = 0; c < draftMasterCards.Count; c++)
                {
                    var card = draftMasterCards[c];
                    bool ownLocked = hasOwn && ownSlot.MasterLocked && ownSlot.MasterLoadout == card.Loadout;
                    card.Button.EnableInClassList("active", card.Loadout == selectedDraftMaster || ownLocked);
                    card.Button.EnableInClassList("inspecting", !draftInspectingOwnHero && card.Loadout == activeInspect);
                    card.Button.EnableInClassList("draft-taken", false);
                    if (card.Art != null) card.Art.style.opacity = 1f;
                    card.Badge.style.display = ownLocked ? DisplayStyle.Flex : DisplayStyle.None;
                    card.Badge.text = "ВЫБРАН";
                }

                draftConfirmBtn.SetEnabled(!isSpec && !ownSlot.MasterLocked && !string.IsNullOrEmpty(selectedDraftMaster));
                draftConfirmBtn.text = isSpec ? "РЕЖИМ ЗРИТЕЛЯ" : ownSlot.MasterLocked ? "ОЖИДАНИЕ ИГРОКОВ…" : "ПОДТВЕРДИТЬ ВЫБОР";
                string hName = hasOwn && !string.IsNullOrEmpty(ownSlot.HeroLoadout) ? HeroVisual.For(ownSlot.HeroLoadout).ShortName : "—";
                string mName = !string.IsNullOrEmpty(selectedDraftMaster) ? HeroVisual.For(selectedDraftMaster).Name : "—";
                draftSummary.text = isSpec ? "Наблюдатель — ожидание завершения драфта" : $"Слуга: {hName}  ·  Мастер: {mName}";
            }
            draftSkipBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            SyncDraftInspector(phase, hasOwn, ownSlot);
        }

        static bool IsHeroLockedByAnyone(IReadOnlyList<LobbySlotInfo> slots, string loadout, int excludeSlotIndex)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Team <= 1 && slots[i].HeroLocked && slots[i].SlotIndex != excludeSlotIndex && slots[i].HeroLoadout == loadout)
                    return true;
            return false;
        }

        PreMatchRowView EnsurePreMatchRow(int team, int index)
        {
            var list = preMatchRows[team];
            while (list.Count <= index)
            {
                var root = StyleBox(new VisualElement
                {
                    style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 4 },
                }, 6, 8, C32(23, 26, 34, 255), C32(43, 48, 60, 255), 5);
                var name = new Label("")
                {
                    style =
                    {
                        fontSize = 12, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1, flexShrink = 1, minWidth = 0,
                        marginRight = 6, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap,
                        color = C32(244, 241, 234, 255),
                    },
                };
                var badge = new Label("") { style = { fontSize = 10, unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, whiteSpace = WhiteSpace.NoWrap } };
                root.Add(name);
                root.Add(badge);
                teamColumnLists[team].Add(root);
                list.Add(new PreMatchRowView { Root = root, Name = name, Badge = badge });
            }
            return list[index];
        }

        DraftRosterRowView EnsureDraftRosterRow(int team, int index)
        {
            var list = draftRosterRows[team];
            while (list.Count <= index)
            {
                var root = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4, backgroundColor = C32(22, 25, 33, 255) } };
                HudChrome.Pad(root, 3, 6);
                HudChrome.Radius(root, 4);
                var portrait = StyleBox(new VisualElement
                {
                    style = { width = 32, height = 28, marginRight = 8, flexShrink = 0, alignItems = Align.Center, justifyContent = Justify.Center },
                }, 0, 0, C32(35, 40, 56, 255), C32(74, 80, 96, 255), 3);
                var question = new Label("?") { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, color = C32(167, 174, 189, 255) } };
                portrait.Add(question);
                var name = new Label("")
                {
                    style =
                    {
                        fontSize = 11, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1, flexShrink = 1, minWidth = 0,
                        marginRight = 6, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap,
                        color = C32(244, 241, 234, 255),
                    },
                };
                var pick = new Label("")
                {
                    style =
                    {
                        fontSize = 10, unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, whiteSpace = WhiteSpace.NoWrap,
                        unityTextAlign = TextAnchor.MiddleRight,
                    },
                };
                root.Add(portrait);
                root.Add(name);
                root.Add(pick);
                draftTeamLists[team].Add(root);
                list.Add(new DraftRosterRowView { Root = root, Portrait = portrait, Question = question, Name = name, Pick = pick });
            }
            return list[index];
        }

        static T StyleBox<T>(T el, float padV, float padH, Color bg, Color border, float radius) where T : VisualElement =>
            HudChrome.StyleBox(el, padV, padH, bg, border, radius);

        static void StyleSecondaryActionButton(Button btn, int height, int marginRight, int fontSize)
        {
            btn.style.height = height;
            HudChrome.Pad(btn, 0, 16);
            btn.style.marginRight = marginRight;
            btn.style.fontSize = fontSize;
            btn.style.backgroundColor = C32(51, 41, 15, 255);
            HudChrome.BorderColor(btn, C32(245, 201, 92, 255));
            btn.style.color = C32(255, 226, 143, 255);
            HudChrome.Radius(btn, 6);
        }

        static Color C32(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);
    }
}
