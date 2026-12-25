using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class MatchMenu
    {
        const int DisplaySlotsPerTeam = 3;
        static readonly string[] PreMatchTeamTitles = { "КОМАНДА СИНИХ", "КОМАНДА КРАСНЫХ" };

        sealed class PreMatchRowView
        {
            public VisualElement Root;
            public Label Name;
            public Label Badge;
        }

        TextField playerNameField;
        Button lobbyCreateRoomBtn;

        VisualElement lobbyRoomPanel, preMatchView;
        Label roomPhaseTitle, roomSubtitle, preMatchSummary;
        Label preMatchSpecHeader;
        Button preMatchReadyBtn, preMatchWinterMapBtn, preMatchTestModeBtn, preMatchImmediateBtn, preMatchStartDraftBtn;
        Button joinBlueBtn, joinRedBtn, joinSpecBtn;
        VisualElement[] teamColumnLists;
        Label[] teamColumnHeaders;
        VisualElement preMatchSpecList;
        readonly List<PreMatchRowView>[] preMatchRows = { new(), new(), new() };
        readonly List<VisualElement>[] preMatchEmptyPlaceholders = { new(), new() };
        readonly int[] preMatchTeamCounts = new int[3];

        LobbyPhase lastShownRoomPhase = (LobbyPhase)255;
        bool hadOwnSlotInRoom;
        bool preMatchDirty = true;
        ulong lastPreMatchSig;
        int lastPreMatchSlotCount = -1;

        static ulong MixHashInt(ulong h, int v) => unchecked((h ^ (uint)v) * 1099511628211UL);

        static ulong MixHashStr(ulong h, string s)
        {
            if (string.IsNullOrEmpty(s)) return MixHashInt(h, -1);
            h = MixHashInt(h, s.Length);
            for (int i = 0; i < s.Length; i++)
                h = unchecked((h ^ s[i]) * 1099511628211UL);
            return h;
        }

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

        void ReleaseStageDragCapture()
        {
            stageDragging = false;
            var capturer = stageDragCapturer;
            int ptrId = capturedPointerId;
            stageDragCapturer = null;
            capturedPointerId = -1;
            if (capturer != null && ptrId >= 0 && capturer.HasPointerCapture(ptrId))
                capturer.ReleasePointer(ptrId);
        }

        void BindStageDragHit(VisualElement stageHit)
        {
            if (stageHit == null) return;
            stageHit.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                ReleaseStageDragCapture();
                stageDragging = true;
                lastStageDragX = e.position.x;
                stageDragCapturer = stageHit;
                capturedPointerId = e.pointerId;
                stageHit.CapturePointer(e.pointerId);
            });
            stageHit.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!stageDragging) return;
                float dx = e.position.x - lastStageDragX;
                lastStageDragX = e.position.x;
                stagePreview.AddYaw(-dx * 0.55f);
            });
            stageHit.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.button == 0 || !stageDragging)
                {
                    if (stageHit.HasPointerCapture(e.pointerId))
                        stageHit.ReleasePointer(e.pointerId);
                    if (stageDragCapturer == stageHit && capturedPointerId == e.pointerId)
                    {
                        stageDragCapturer = null;
                        capturedPointerId = -1;
                    }
                }
                if (e.button != 0 || !stageDragging) return;
                stageDragging = false;
            });
            stageHit.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (stageDragCapturer == stageHit)
                {
                    stageDragCapturer = null;
                    capturedPointerId = -1;
                }
                stageDragging = false;
            });
        }

        internal void UpdateStage(Camera cam)
        {
            bool canShowStage = LobbyShown && activeSection == LobbySection.Play && !StartupIntroVideo.SuppressBackgroundWork;
            if (!canShowStage)
            {
                stagePreview.UpdateStage(cam, views, false, null, null, GameSettings.Current.UiStyle);
                return;
            }

            string heroLoadout = selectedLobbyHero;
            string masterLoadout = selectedLobbyMaster;
            float lookShiftX = 0f;

            if (wasShowingRoom && net != null)
            {
                var phase = net.CurrentLobbyPhase;
                bool hasOwn = TryGetOwnLobbySlot(out var ownSlot);
                if (phase == LobbyPhase.PreMatch)
                {
                    heroLoadout = hasOwn && !string.IsNullOrEmpty(ownSlot.HeroLoadout) ? ownSlot.HeroLoadout : selectedLobbyHero;
                    masterLoadout = hasOwn && !string.IsNullOrEmpty(ownSlot.MasterLoadout) ? ownSlot.MasterLoadout : selectedLobbyMaster;
                    lookShiftX = 0.16f;
                }
                else
                {
                    heroLoadout = !string.IsNullOrEmpty(inspectedDraftHero) ? inspectedDraftHero
                        : !string.IsNullOrEmpty(selectedDraftHero) ? selectedDraftHero
                        : (hasOwn && !string.IsNullOrEmpty(ownSlot.HeroLoadout) ? ownSlot.HeroLoadout : selectedLobbyHero);
                    masterLoadout = !string.IsNullOrEmpty(inspectedDraftMaster) ? inspectedDraftMaster
                        : !string.IsNullOrEmpty(selectedDraftMaster) ? selectedDraftMaster
                        : (hasOwn && !string.IsNullOrEmpty(ownSlot.MasterLoadout) ? ownSlot.MasterLoadout : selectedLobbyMaster);
                    lookShiftX = 0.86f;
                }
            }

            stagePreview.UpdateStage(cam, views, true, heroLoadout, masterLoadout, GameSettings.Current.UiStyle, lookShiftX, roomHeaderClearance: wasShowingRoom);
        }

        void InitLobbyAndDraftUi(IReadOnlyList<string> playable, IReadOnlyList<string> masters)
        {
            if (address != null && address.parent != null)
            {
                var row = address.parent;
                var nameLabel = new Label("НИК");
                nameLabel.AddToClassList("lobby-field-label");
                playerNameField = new TextField { name = "player-name", value = net != null ? net.PlayerName : "Игрок", maxLength = 20 };
                playerNameField.AddToClassList("lobby-address-input");
                playerNameField.style.width = 104;
                playerNameField.style.marginRight = 8;
                address.style.width = 114;
                playerNameField.RegisterValueChangedCallback(_ => SyncPlayerNameToNet());
                row.Insert(0, playerNameField);
                row.Insert(0, nameLabel);
            }

            if (lobbyStart != null && lobbyStart.parent != null)
            {
                var footer = lobbyStart.parent;
                lobbyCreateRoomBtn = new Button(OnCreateLobbyRoomClicked)
                {
                    name = "lobby-create-room",
                    text = "СОЗДАТЬ ЛОББИ",
                    tooltip = "Создать комнату команд и запустить пошаговый драфт Слуг и Мастеров",
                };
                lobbyCreateRoomBtn.AddToClassList("lobby-start-btn");
                lobbyCreateRoomBtn.AddToClassList("lobby-primary-room-btn");
                footer.Insert(Mathf.Max(0, footer.IndexOf(lobbyStart)), lobbyCreateRoomBtn);
            }

            BuildConnectedRoomPanel(playable, masters);
            SetStartMode(hostMode);
        }

        void PrepareLobbySelectionFromMainMenu(bool allowSandbox = false)
        {
            SyncPlayerNameToNet();
            string effectiveHero = !allowSandbox && Loadouts.IsSandboxOnly(selectedLobbyHero)
                ? (Loadouts.PlayableHeroes.Count > 0 ? Loadouts.PlayableHeroes[0] : selectedLobbyHero)
                : selectedLobbyHero;
            if (net != null)
            {
                net.SelectedHero = effectiveHero;
                net.SelectedMaster = selectedLobbyMaster;
            }
            selectedDraftHero = effectiveHero;
            selectedDraftMaster = selectedLobbyMaster;
            inspectedDraftHero = effectiveHero;
            inspectedDraftMaster = selectedLobbyMaster;
            ResetRoomSessionState();
        }

        void ResetRoomSessionState()
        {
            lastShownRoomPhase = (LobbyPhase)255;
            hadOwnSlotInRoom = false;
            lastSyncedOwnHero = "";
            lastSyncedOwnMaster = "";
            preMatchDirty = true;
            lastPreMatchSlotCount = -1;
            ResetDraftCacheState();
        }

        void OnCreateLobbyRoomClicked()
        {
            GameAudioManager.PlayUiClick();
            HideShowcaseTooltip();
            if (lobbyStatus != null) lobbyStatus.text = "";
            if (net == null) return;
            PrepareLobbySelectionFromMainMenu();
            if (!net.StartLobbyRoom() && lobbyStatus != null) lobbyStatus.text = "Не удалось создать лобби.";
        }

        VisualElement BuildRoomUtilityActions()
        {
            var row = new VisualElement();
            row.AddToClassList("room-util-actions");

            var codexBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                HideShowcaseTooltip();
                SetLobbySection(LobbySection.Codex);
            }) { text = "СПРАВОЧНИК" };
            codexBtn.AddToClassList("room-util-btn");

            var settingsBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                HideShowcaseTooltip();
                openSettingsAction?.Invoke();
            }) { text = "НАСТРОЙКИ" };
            settingsBtn.AddToClassList("room-util-btn");

            var leaveBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                HideShowcaseTooltip();
                net?.Disconnect();
            }) { text = "ПОКИНУТЬ" };
            leaveBtn.AddToClassList("room-leave-btn");

            row.Add(codexBtn);
            row.Add(settingsBtn);
            row.Add(leaveBtn);
            return row;
        }

        void BuildConnectedRoomPanel(IReadOnlyList<string> playable, IReadOnlyList<string> masters)
        {
            var lobbyMain = lobbyPlayPanel?.parent;
            if (lobbyMain == null) return;

            lobbyRoomPanel = new VisualElement
            {
                name = "lobby-room-panel",
                pickingMode = PickingMode.Ignore,
                style = { display = DisplayStyle.None, flexGrow = 1, minHeight = 0 },
            };
            lobbyRoomPanel.AddToClassList("lobby-room-stage");

            BuildPreMatchSubView();
            BuildDraftSubView(playable, masters);
            lobbyMain.Add(lobbyRoomPanel);
        }

        void BuildPreMatchSubView()
        {
            preMatchView = new VisualElement
            {
                name = "prematch-stage-view",
                pickingMode = PickingMode.Ignore,
                style = { flexGrow = 1, minHeight = 0, justifyContent = Justify.SpaceBetween },
            };

            // 1. Top Split Header (Left Sculpted Title Plaque + Open Sky Center + Right Utility Actions)
            var topRow = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.FlexStart, flexShrink = 0 },
            };

            var titlePlaque = new VisualElement();
            titlePlaque.AddToClassList("prematch-title-plaque");
            titlePlaque.AddToClassList("chamfer-host");
            ChamferFrame.Attach(titlePlaque, cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 8f, sheen: 0.06f);

            var kicker = new Label("ПОДГОТОВКА К ВОЙНЕ СВЯТОГО ГРААЛЯ") { pickingMode = PickingMode.Ignore };
            kicker.AddToClassList("lobby-showcase-kicker");
            roomPhaseTitle = new Label("КОМНАТА КОМАНД") { pickingMode = PickingMode.Ignore };
            roomPhaseTitle.AddToClassList("lobby-heading");
            roomSubtitle = new Label("") { pickingMode = PickingMode.Ignore };
            roomSubtitle.AddToClassList("room-subtitle");
            titlePlaque.Add(kicker);
            titlePlaque.Add(roomPhaseTitle);
            titlePlaque.Add(roomSubtitle);

            topRow.Add(titlePlaque);
            topRow.Add(BuildRoomUtilityActions());

            // 2. Middle Open 3D Stage Framed by Compact Sapphire & Crimson Team Wings
            var midStage = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style = { flexDirection = FlexDirection.Row, flexGrow = 1, minHeight = 0, alignItems = Align.Center, marginTop = 10, marginBottom = 10 },
            };

            teamColumnLists = new VisualElement[3];
            teamColumnHeaders = new Label[2];
            var blueWing = BuildPreMatchTeamWing(0, "КОМАНДА СИНИХ", "ЗА СИНИХ", HudTheme.Mana, out joinBlueBtn);
            var redWing = BuildPreMatchTeamWing(1, "КОМАНДА КРАСНЫХ", "ЗА КРАСНЫХ", HudTheme.Crimson, out joinRedBtn);

            var centerHit = new VisualElement { name = "prematch-stage-hit" };
            centerHit.AddToClassList("room-open-stage-hit");
            var dragHint = new Label("ЛКМ — вращать модель") { pickingMode = PickingMode.Ignore };
            dragHint.AddToClassList("lobby-stage-drag-hint");
            centerHit.Add(dragHint);
            BindStageDragHit(centerHit);

            midStage.Add(blueWing);
            midStage.Add(centerHit);
            midStage.Add(redWing);

            // 3. Bottom Sculpted Command & Spectators Bar
            var bottomBar = new VisualElement();
            bottomBar.AddToClassList("prematch-bottom-bar");
            bottomBar.AddToClassList("chamfer-host");
            ChamferFrame.Attach(bottomBar, cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 8f, sheen: 0.06f);

            var specBlock = new VisualElement();
            specBlock.AddToClassList("prematch-spec-block");
            preMatchSpecHeader = new Label("НАБЛЮДАТЕЛИ (0)");
            preMatchSpecHeader.AddToClassList("lobby-caption");
            preMatchSpecHeader.style.marginBottom = 0;
            joinSpecBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestSetTeam(2); }) { text = "В ЗРИТЕЛИ" };
            joinSpecBtn.AddToClassList("room-join-btn");
            joinSpecBtn.style.marginLeft = 8;
            preMatchSpecList = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginLeft = 8 } };
            teamColumnLists[2] = preMatchSpecList;
            specBlock.Add(preMatchSpecHeader);
            specBlock.Add(joinSpecBtn);
            specBlock.Add(preMatchSpecList);

            preMatchSummary = new Label("") { style = { flexGrow = 1, marginLeft = 16, marginRight = 16 } };
            preMatchSummary.AddToClassList("lobby-summary");
            preMatchSummary.style.marginBottom = 0;

            var actions = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            preMatchReadyBtn = new Button(OnToggleReadyClicked) { text = "ГОТОВ" };
            preMatchReadyBtn.AddToClassList("room-secondary-btn");

            preMatchWinterMapBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                var next = net.ActiveMapTheme == FuyukiMapTheme.Winter ? FuyukiMapTheme.Classic : FuyukiMapTheme.Winter;
                net.RequestSetMapTheme(next);
            })
            {
                text = "ЗИМА",
                tooltip = "Выбрать вариант арены (только хост): классический весенний или зимний заснеженный Фуюки",
            };
            preMatchWinterMapBtn.AddToClassList("room-secondary-btn");

            preMatchTestModeBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestSetTestMode(!net.IsMultiplayerTestMode); })
            {
                text = "ТЕСТ-МОД",
                tooltip = "Включить режим Полигона в мультиплеере (только хост): без лимита времени, общий магазин и панель F10 для тестирования с друзьями",
            };
            preMatchTestModeBtn.AddToClassList("room-secondary-btn");

            preMatchImmediateBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestStartImmediate(); }) { text = "БЕЗ ДРАФТА" };
            preMatchImmediateBtn.AddToClassList("room-secondary-btn");

            preMatchStartDraftBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestStartDraft(); }) { text = "НАЧАТЬ ДРАФТ" };
            preMatchStartDraftBtn.AddToClassList("lobby-start-btn");
            preMatchStartDraftBtn.AddToClassList("room-primary-btn");

            actions.Add(preMatchReadyBtn);
            actions.Add(preMatchWinterMapBtn);
            actions.Add(preMatchTestModeBtn);
            actions.Add(preMatchImmediateBtn);
            actions.Add(preMatchStartDraftBtn);

            bottomBar.Add(specBlock);
            bottomBar.Add(preMatchSummary);
            bottomBar.Add(actions);

            preMatchView.Add(topRow);
            preMatchView.Add(midStage);
            preMatchView.Add(bottomBar);
            lobbyRoomPanel.Add(preMatchView);
        }

        VisualElement BuildPreMatchTeamWing(int team, string title, string joinLabel, Color accent, out Button joinBtn)
        {
            byte teamByte = (byte)team;
            var wing = new VisualElement();
            wing.AddToClassList("prematch-team-wing");
            wing.AddToClassList(team == 0 ? "team-col-blue" : "team-col-red");
            wing.AddToClassList("chamfer-host");
            ChamferFrame.Attach(wing, cut: 12f, border: accent, accent: HudTheme.Lighten(accent, 0.35f), shadow: 9f, sheen: 0.06f);

            var head = new VisualElement();
            head.AddToClassList("room-team-head");
            var titleLbl = new Label(title);
            titleLbl.AddToClassList("room-team-title");
            teamColumnHeaders[team] = titleLbl;

            joinBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RequestSetTeam(teamByte); }) { text = joinLabel };
            joinBtn.AddToClassList("room-join-btn");

            head.Add(titleLbl);
            head.Add(joinBtn);
            wing.Add(head);

            var list = new VisualElement();
            teamColumnLists[team] = list;
            wing.Add(list);

            var placeholdersWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            for (int s = 0; s < DisplaySlotsPerTeam; s++)
            {
                var ph = new VisualElement { pickingMode = PickingMode.Ignore };
                ph.AddToClassList("prematch-empty-slot");
                var phLbl = new Label($"Свободный слот {s + 1}") { pickingMode = PickingMode.Ignore };
                phLbl.AddToClassList("prematch-empty-slot-lbl");
                ph.Add(phLbl);
                preMatchEmptyPlaceholders[team].Add(ph);
                placeholdersWrap.Add(ph);
            }
            wing.Add(placeholdersWrap);
            return wing;
        }

        void OnToggleReadyClicked()
        {
            GameAudioManager.PlayUiClick();
            if (TryGetOwnLobbySlot(out var own)) net.RequestSetReady(!own.Ready);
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
            if (showRoom != wasShowingRoom) ReleaseStageDragCapture();
            if (showRoom && !wasShowingRoom) SetLobbySection(LobbySection.Play);
            if (!showRoom && wasShowingRoom) ResetRoomSessionState();
            wasShowingRoom = showRoom;

            bool overlayOpen = activeSection != LobbySection.Play;
            bool fullScreenRoom = showRoom && !overlayOpen;
            lobby?.EnableInClassList("room-fullscreen", fullScreenRoom);
            if (lobbySidebar != null)
                lobbySidebar.style.display = fullScreenRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (lobbyReplayIntroBtn != null)
                HudChrome.SetDisplay(lobbyReplayIntroBtn, !showRoom && StartupIntroVideo.HasVideoAvailable ? DisplayStyle.Flex : DisplayStyle.None);

            if (lobbyPlayPanel != null) lobbyPlayPanel.style.display = (!showRoom && !overlayOpen) ? DisplayStyle.Flex : DisplayStyle.None;
            codexPanel?.Show(activeSection == LobbySection.Codex);
            patchNotesPanel?.Show(activeSection == LobbySection.Patches);
            if (lobbyRoomPanel != null) lobbyRoomPanel.style.display = fullScreenRoom ? DisplayStyle.Flex : DisplayStyle.None;
            if (!fullScreenRoom || lobbyRoomPanel == null) return;

            bool isHost = net.Network != null && net.Network.IsHostStarted;
            var phase = net.CurrentLobbyPhase;

            bool hasOwn = TryGetOwnLobbySlot(out var ownSlot);
            bool phaseChanged = phase != lastShownRoomPhase;
            bool ownArrived = hasOwn && !hadOwnSlotInRoom;
            if (phaseChanged || ownArrived)
            {
                ReleaseStageDragCapture();
                lastShownRoomPhase = phase;
                hadOwnSlotInRoom = hasOwn;
                if (hasOwn)
                {
                    if (!string.IsNullOrEmpty(ownSlot.HeroLoadout))
                    {
                        selectedDraftHero = ownSlot.HeroLoadout;
                        lastSyncedOwnHero = ownSlot.HeroLoadout;
                    }
                    if (!string.IsNullOrEmpty(ownSlot.MasterLoadout))
                    {
                        selectedDraftMaster = ownSlot.MasterLoadout;
                        lastSyncedOwnMaster = ownSlot.MasterLoadout;
                    }
                }
                inspectedDraftHero = selectedDraftHero;
                inspectedDraftMaster = selectedDraftMaster;
                if (phaseChanged)
                {
                    draftInspectingMasterTab = phase == LobbyPhase.DraftMaster;
                    shownDraftInspectLoadout = "";
                    shownDraftQuickHero = "";
                    shownDraftQuickMaster = "";
                    preMatchDirty = true;
                    ResetDraftCacheState();
                }
            }
            else if (!hasOwn)
            {
                hadOwnSlotInRoom = false;
            }

            bool inPreMatch = phase == LobbyPhase.PreMatch;
            preMatchView.style.display = inPreMatch ? DisplayStyle.Flex : DisplayStyle.None;
            draftView.style.display = inPreMatch ? DisplayStyle.None : DisplayStyle.Flex;
            if (inPreMatch) UpdatePreMatchRoom(isHost, hasOwn, ownSlot);
            else UpdateDraftRoom(phase, isHost, hasOwn, ownSlot);
        }

        ulong ComputePreMatchSignature(bool isHost, bool hasOwn, LobbySlotInfo ownSlot, string ownHeroId, string ownMasterId, IReadOnlyList<LobbySlotInfo> slots)
        {
            ulong h = 14695981039346656037UL;
            h = MixHashInt(h, isHost ? 1 : 0);
            h = MixHashInt(h, net != null && net.IsMultiplayerTestMode ? 1 : 0);
            h = MixHashInt(h, net != null ? (int)net.ActiveMapTheme : 0);
            h = MixHashInt(h, hasOwn ? 1 : 0);
            h = MixHashInt(h, hasOwn ? ownSlot.SlotIndex : -1);
            h = MixHashInt(h, hasOwn ? ownSlot.Team : -1);
            h = MixHashInt(h, hasOwn && ownSlot.Ready ? 1 : 0);
            h = MixHashStr(h, ownHeroId);
            h = MixHashStr(h, ownMasterId);
            h = MixHashStr(h, activeMapLabel);
            h = MixHashInt(h, slots.Count);
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                h = MixHashInt(h, s.SlotIndex);
                h = MixHashInt(h, s.Team);
                h = MixHashInt(h, s.Ready ? 1 : 0);
                h = MixHashStr(h, s.PlayerName);
            }
            return h;
        }

        void UpdatePreMatchRoom(bool isHost, bool hasOwn, LobbySlotInfo ownSlot)
        {
            var slots = net.LobbySlots;
            bool hidePrePick = hasOwn && ownSlot.Team == 2;
            string ownHeroId = hasOwn && !string.IsNullOrEmpty(ownSlot.HeroLoadout) ? ownSlot.HeroLoadout : selectedLobbyHero;
            string ownMasterId = hasOwn && !string.IsNullOrEmpty(ownSlot.MasterLoadout) ? ownSlot.MasterLoadout : selectedLobbyMaster;

            ulong sig = ComputePreMatchSignature(isHost, hasOwn, ownSlot, hidePrePick ? "" : ownHeroId, hidePrePick ? "" : ownMasterId, slots);
            if (!preMatchDirty && sig == lastPreMatchSig && slots.Count == lastPreMatchSlotCount) return;
            preMatchDirty = false;
            lastPreMatchSig = sig;
            lastPreMatchSlotCount = slots.Count;

            bool testModeOn = net != null && net.IsMultiplayerTestMode;
            roomPhaseTitle.text = testModeOn ? "КОМНАТА КОМАНД · ТЕСТ-МОД" : "КОМНАТА КОМАНД";
            string prePick = !hidePrePick && !string.IsNullOrEmpty(ownHeroId) && !string.IsNullOrEmpty(ownMasterId)
                ? $"  ·  Предвыбор: {HeroVisual.For(ownHeroId).ShortName} + {HeroVisual.For(ownMasterId).ShortName}"
                : "";
            string testTag = testModeOn ? "  ·  Режим: ТЕСТ-МОД (Полигон)" : "";
            roomSubtitle.text = $"{activeMapLabel}  ·  {(isHost ? "Хост комнаты" : "Подключён к хосту")}  ·  Участников: {slots.Count}{prePick}{testTag}";

            preMatchTeamCounts[0] = 0;
            preMatchTeamCounts[1] = 0;
            preMatchTeamCounts[2] = 0;
            int readyCombatants = 0, totalCombatants = 0;

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                int t = s.Team <= 2 ? s.Team : 0;
                var row = EnsurePreMatchRow(t, preMatchTeamCounts[t]++);
                row.Root.style.display = DisplayStyle.Flex;
                row.Name.text = hasOwn && s.SlotIndex == ownSlot.SlotIndex ? $"{s.PlayerName} (Вы)" : s.PlayerName;
                if (t == 2)
                {
                    row.Badge.EnableInClassList("ready", false);
                    row.Badge.EnableInClassList("waiting", false);
                    row.Badge.text = "";
                    row.Badge.style.display = DisplayStyle.None;
                }
                else
                {
                    totalCombatants++;
                    if (s.Ready) readyCombatants++;
                    row.Badge.style.display = DisplayStyle.Flex;
                    row.Badge.text = s.Ready ? "✓ ГОТОВ" : "ОЖИДАЕТ";
                    row.Badge.EnableInClassList("ready", s.Ready);
                    row.Badge.EnableInClassList("waiting", !s.Ready);
                }
            }

            for (int t = 0; t < 2; t++)
            {
                teamColumnHeaders[t].text = $"{PreMatchTeamTitles[t]} · {preMatchTeamCounts[t]}";
                for (int r = preMatchTeamCounts[t]; r < preMatchRows[t].Count; r++) preMatchRows[t][r].Root.style.display = DisplayStyle.None;
                for (int p = 0; p < preMatchEmptyPlaceholders[t].Count; p++)
                    preMatchEmptyPlaceholders[t][p].style.display = p >= preMatchTeamCounts[t] ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (preMatchSpecHeader != null)
                preMatchSpecHeader.text = $"НАБЛЮДАТЕЛИ ({preMatchTeamCounts[2]})";
            for (int r = preMatchTeamCounts[2]; r < preMatchRows[2].Count; r++) preMatchRows[2][r].Root.style.display = DisplayStyle.None;

            joinBlueBtn.SetEnabled(hasOwn && ownSlot.Team != 0);
            joinRedBtn.SetEnabled(hasOwn && ownSlot.Team != 1);
            joinSpecBtn.SetEnabled(hasOwn && ownSlot.Team != 2);

            bool isSpec = hasOwn && ownSlot.Team == 2;
            bool isReady = hasOwn && ownSlot.Ready;
            preMatchReadyBtn.style.display = isSpec ? DisplayStyle.None : DisplayStyle.Flex;
            preMatchReadyBtn.SetEnabled(hasOwn && !isSpec);
            preMatchReadyBtn.text = isReady ? "✓ ВЫ ГОТОВЫ" : "ГОТОВ";
            preMatchReadyBtn.EnableInClassList("ready-active", isReady);

            bool winterOn = isFuyukiScene && net != null && net.ActiveMapTheme == FuyukiMapTheme.Winter;
            preMatchWinterMapBtn.style.display = (isHost && isFuyukiScene) ? DisplayStyle.Flex : DisplayStyle.None;
            preMatchWinterMapBtn.text = winterOn ? "✓ ЗИМА" : "ЗИМА";
            preMatchWinterMapBtn.EnableInClassList("ready-active", winterOn);

            preMatchTestModeBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            preMatchTestModeBtn.text = testModeOn ? "✓ ТЕСТ-МОД" : "ТЕСТ-МОД";
            preMatchTestModeBtn.EnableInClassList("ready-active", testModeOn);

            preMatchImmediateBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            preMatchStartDraftBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            preMatchImmediateBtn.SetEnabled(totalCombatants > 0);
            preMatchStartDraftBtn.SetEnabled(totalCombatants > 0);

            preMatchSummary.text = slots.Count == 0
                ? "Подключение к комнате…"
                : $"Бойцов готово: {readyCombatants} / {totalCombatants}" + (isHost ? "  ·  Нажмите «Начать драфт» для выбора Слуг и Мастеров" : "  ·  Ожидание запуска драфта хостом");
        }

        PreMatchRowView EnsurePreMatchRow(int team, int index)
        {
            var list = preMatchRows[team];
            while (list.Count <= index)
            {
                var root = new VisualElement();
                root.AddToClassList(team == 2 ? "prematch-spec-chip" : "room-player-row");
                var name = new Label("");
                name.AddToClassList("room-player-name");
                var badge = new Label("");
                badge.AddToClassList("room-player-badge");
                root.Add(name);
                root.Add(badge);
                teamColumnLists[team].Add(root);
                list.Add(new PreMatchRowView { Root = root, Name = name, Badge = badge });
            }
            return list[index];
        }
    }
}
