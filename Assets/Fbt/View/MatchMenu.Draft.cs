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
        sealed class DraftRosterRowView
        {
            public VisualElement Root;
            public VisualElement Portrait;
            public VisualElement MasterPip;
            public Label Question;
            public Label Name;
            public Label Pick;
            public Texture2D ShownPortrait;
            public bool HasPortraitStyle;
            public Texture2D ShownMasterPip;
        }

        sealed class DraftCardView
        {
            public string Loadout;
            public Button Button;
            public VisualElement Art;
            public Label Badge;
        }

        VisualElement draftView;
        VisualElement[] draftTeamLists;
        VisualElement[] draftTeamEmptyHints;
        Label draftPhaseEyebrow, draftTimerLabel, draftRuleLabel;
        Label draftStageKicker, draftStageHeroTitle, draftStageHeroRole, draftStageMasterLine;
        VisualElement draftHeroGroup, draftMasterGroup, draftHeroesGrid, draftMastersGrid;
        Label draftHeroGroupCaption, draftMasterGroupCaption;
        VisualElement draftQuickHeroIcons, draftQuickMasterIcons;
        VisualElement draftPairHeroArt, draftPairMasterArt;
        Label draftSummary, draftInspectorHeading;
        Button draftInspectHeroesBtn, draftInspectMastersBtn;
        Button draftSkipBtn, draftConfirmBtn;
        KitInspectorView draftInspector;

        readonly List<DraftRosterRowView>[] draftRosterRows = { new(), new() };
        readonly List<DraftCardView> draftHeroCards = new List<DraftCardView>();
        readonly List<DraftCardView> draftMasterCards = new List<DraftCardView>();
        readonly int[] draftTeamCounts = new int[2];

        string selectedDraftHero = "";
        string selectedDraftMaster = "";
        string inspectedDraftHero = "";
        string inspectedDraftMaster = "";
        bool draftInspectingMasterTab;
        string shownDraftInspectLoadout = "";
        bool shownDraftInspectIsMaster;
        string shownDraftQuickHero = "";
        string shownDraftQuickMaster = "";
        string lastSyncedOwnHero = "";
        string lastSyncedOwnMaster = "";
        bool draftStateDirty = true;
        ulong lastDraftStateSig;
        int lastDraftSlotCount = -1;
        int shownDraftTimerSec = -1;
        LobbyPhase shownDraftStagePhase = (LobbyPhase)255;
        string shownDraftStageHero;
        string shownDraftStageMaster;
        Texture2D shownDraftPairHeroTex;
        bool hasDraftPairHeroTex;
        Texture2D shownDraftPairMasterTex;
        bool hasDraftPairMasterTex;

        void ResetDraftCacheState()
        {
            draftStateDirty = true;
            lastDraftSlotCount = -1;
            shownDraftTimerSec = -1;
            shownDraftStagePhase = (LobbyPhase)255;
            shownDraftStageHero = null;
            shownDraftStageMaster = null;
        }

        void BuildDraftSubView(IReadOnlyList<string> playable, IReadOnlyList<string> masters)
        {
            draftView = new VisualElement
            {
                name = "draft-stage-view",
                pickingMode = PickingMode.Ignore,
                style = { flexGrow = 1, minHeight = 0, justifyContent = Justify.SpaceBetween, display = DisplayStyle.None },
            };

            // 1. Top Utility Strip + Full-Width Symmetric Versus Draft Header (Sapphire Wing | Central Shield | Crimson Wing)
            var headerStack = new VisualElement { name = "draft-header-stack", pickingMode = PickingMode.Ignore };
            headerStack.AddToClassList("draft-header-stack");

            var utilRow = new VisualElement { pickingMode = PickingMode.Ignore };
            utilRow.AddToClassList("draft-utility-row");
            utilRow.Add(BuildRoomUtilityActions());

            var topHeader = new VisualElement { name = "draft-versus-header", pickingMode = PickingMode.Ignore };
            topHeader.AddToClassList("draft-versus-header");

            draftTeamLists = new VisualElement[2];
            draftTeamEmptyHints = new VisualElement[2];
            var blueWing = BuildDraftVersusWing(0, "СИНИЕ", HudTheme.Mana);
            var redWing = BuildDraftVersusWing(1, "КРАСНЫЕ", HudTheme.Crimson);

            var centerShield = new VisualElement { pickingMode = PickingMode.Ignore };
            centerShield.AddToClassList("draft-center-shield");
            centerShield.AddToClassList("chamfer-host");
            ChamferFrame.Attach(centerShield, cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 9f, sheen: 0.07f);

            draftPhaseEyebrow = new Label("ЭТАП 1 ИЗ 2 · СЛУГИ") { pickingMode = PickingMode.Ignore };
            draftPhaseEyebrow.AddToClassList("draft-phase-eyebrow");
            draftTimerLabel = new Label("30") { pickingMode = PickingMode.Ignore };
            draftTimerLabel.AddToClassList("draft-timer-value");
            draftRuleLabel = new Label("Уникальный выбор") { pickingMode = PickingMode.Ignore };
            draftRuleLabel.AddToClassList("draft-rule-label");
            centerShield.Add(draftPhaseEyebrow);
            centerShield.Add(draftTimerLabel);
            centerShield.Add(draftRuleLabel);

            topHeader.Add(blueWing);
            topHeader.Add(centerShield);
            topHeader.Add(redWing);

            headerStack.Add(utilRow);
            headerStack.Add(topHeader);

            // 2. Middle Zone: Left-Center Open 3D Fuyuki Stage + Right Floating Contract & Kit Dossier
            var midZone = new VisualElement { name = "draft-mid-zone", pickingMode = PickingMode.Ignore };
            midZone.AddToClassList("draft-mid-zone");

            var stageZone = new VisualElement { name = "draft-stage-hit" };
            stageZone.AddToClassList("draft-stage-hit");
            BindStageDragHit(stageZone);

            var nameplate = new VisualElement { pickingMode = PickingMode.Ignore };
            nameplate.AddToClassList("draft-stage-nameplate");
            draftStageKicker = new Label("НА СЦЕНЕ · ВЫБОР СЛУГИ") { pickingMode = PickingMode.Ignore };
            draftStageKicker.AddToClassList("lobby-showcase-kicker");
            draftStageHeroTitle = new Label("КУРОГАНЭ ИККИ") { pickingMode = PickingMode.Ignore };
            draftStageHeroTitle.AddToClassList("draft-stage-hero-title");
            draftStageHeroRole = new Label("") { pickingMode = PickingMode.Ignore };
            draftStageHeroRole.AddToClassList("draft-stage-hero-role");
            draftStageMasterLine = new Label("") { pickingMode = PickingMode.Ignore };
            draftStageMasterLine.AddToClassList("draft-stage-master-line");
            nameplate.Add(draftStageKicker);
            nameplate.Add(draftStageHeroTitle);
            nameplate.Add(draftStageHeroRole);
            nameplate.Add(draftStageMasterLine);

            var dragHint = new Label("ЛКМ — вращать модель") { pickingMode = PickingMode.Ignore };
            dragHint.AddToClassList("lobby-stage-drag-hint");

            stageZone.Add(nameplate);
            stageZone.Add(dragHint);

            // Floating Right Contract & Kit Dossier
            var dossier = new VisualElement { name = "draft-inspector-col" };
            dossier.AddToClassList("draft-dossier-card");
            dossier.AddToClassList("chamfer-host");
            ChamferFrame.Attach(dossier, cut: 12f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.06f);

            var dossierHead = new VisualElement();
            dossierHead.AddToClassList("draft-inspector-bar");
            draftInspectorHeading = new Label("ДОСЬЕ СЛУГИ");
            draftInspectorHeading.AddToClassList("lobby-caption");
            draftInspectorHeading.style.marginBottom = 0;

            var tabsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            draftInspectHeroesBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                draftInspectingMasterTab = false;
                SyncDraftInspectorCurrent();
            }) { text = "СЛУГА" };
            draftInspectHeroesBtn.AddToClassList("draft-inspect-tab-btn");

            draftInspectMastersBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                draftInspectingMasterTab = true;
                SyncDraftInspectorCurrent();
            }) { text = "МАСТЕР" };
            draftInspectMastersBtn.AddToClassList("draft-inspect-tab-btn");

            tabsRow.Add(draftInspectHeroesBtn);
            tabsRow.Add(draftInspectMastersBtn);
            dossierHead.Add(draftInspectorHeading);
            dossierHead.Add(tabsRow);

            // Compact Dual Skill Strip (hover any Servant or Master skill/seal right inside Draft!)
            var dualQuickBar = new VisualElement();
            dualQuickBar.AddToClassList("draft-dual-quick-bar");

            var quickHeroBlock = new VisualElement();
            quickHeroBlock.AddToClassList("draft-quick-skill-block");
            var qHeroCap = new Label("СЛУГА · СКИЛЛЫ") { pickingMode = PickingMode.Ignore };
            qHeroCap.AddToClassList("draft-quick-skill-cap");
            draftQuickHeroIcons = new VisualElement();
            draftQuickHeroIcons.AddToClassList("draft-quick-icons-row");
            quickHeroBlock.Add(qHeroCap);
            quickHeroBlock.Add(draftQuickHeroIcons);

            var quickSep = new VisualElement { pickingMode = PickingMode.Ignore };
            quickSep.AddToClassList("draft-quick-sep");

            var quickMasterBlock = new VisualElement();
            quickMasterBlock.AddToClassList("draft-quick-skill-block");
            var qMasterCap = new Label("МАСТЕР · ПЕЧАТИ И ДАР") { pickingMode = PickingMode.Ignore };
            qMasterCap.AddToClassList("draft-quick-skill-cap");
            draftQuickMasterIcons = new VisualElement();
            draftQuickMasterIcons.AddToClassList("draft-quick-icons-row");
            quickMasterBlock.Add(qMasterCap);
            quickMasterBlock.Add(draftQuickMasterIcons);

            dualQuickBar.Add(quickHeroBlock);
            dualQuickBar.Add(quickSep);
            dualQuickBar.Add(quickMasterBlock);

            draftInspector = new KitInspectorView(compact: true, onOpenTalents: loadout =>
            {
                HideShowcaseTooltip();
                openTalentPreview?.Invoke(loadout);
            });

            dossier.Add(dossierHead);
            dossier.Add(dualQuickBar);
            dossier.Add(draftInspector.Root);

            midZone.Add(stageZone);
            midZone.Add(dossier);

            // 3. Bottom Sculpted Draft Dock: Dual Roster Pick Bar (Servants + Masters side-by-side) + Lock-In Pod
            var bottomDock = new VisualElement { name = "draft-bottom-dock", pickingMode = PickingMode.Ignore };
            bottomDock.AddToClassList("lobby-bottom-shelf");

            var rosterPod = new VisualElement { name = "draft-picker-col" };
            rosterPod.AddToClassList("draft-roster-pod");
            rosterPod.AddToClassList("chamfer-host");
            ChamferFrame.Attach(rosterPod, cut: 11f, border: HudTheme.FrameEdge, accent: HudTheme.Gold, shadow: 8f, sheen: 0.05f);

            var rosterRow = new VisualElement();
            rosterRow.AddToClassList("lobby-roster-group");

            draftHeroGroup = new VisualElement();
            draftHeroGroup.AddToClassList("lobby-roster-block");
            draftHeroGroup.AddToClassList("draft-roster-block-heroes");
            draftHeroGroupCaption = new Label("ВЫБОР СЛУГИ · ЭТАП 1");
            draftHeroGroupCaption.AddToClassList("lobby-caption");
            draftHeroesGrid = new VisualElement();
            draftHeroesGrid.AddToClassList("lobby-cards-grid");
            draftHeroesGrid.AddToClassList("draft-cards-grid");
            for (int i = 0; i < playable.Count; i++)
            {
                string loadout = playable[i];
                var cv = CreateDraftCard(loadout, isMaster: false, () => OnDraftHeroCardClicked(loadout));
                draftHeroCards.Add(cv);
                draftHeroesGrid.Add(cv.Button);
            }
            draftHeroGroup.Add(draftHeroGroupCaption);
            draftHeroGroup.Add(draftHeroesGrid);

            var rosterSep = new VisualElement { pickingMode = PickingMode.Ignore };
            rosterSep.AddToClassList("lobby-roster-sep");

            draftMasterGroup = new VisualElement();
            draftMasterGroup.AddToClassList("lobby-roster-block");
            draftMasterGroup.AddToClassList("draft-roster-block-masters");
            draftMasterGroupCaption = new Label("МАСТЕРА · ОСМОТР");
            draftMasterGroupCaption.AddToClassList("lobby-caption");
            draftMastersGrid = new VisualElement();
            draftMastersGrid.AddToClassList("lobby-cards-grid");
            draftMastersGrid.AddToClassList("draft-cards-grid");
            for (int i = 0; i < masters.Count; i++)
            {
                string loadout = masters[i];
                var cv = CreateDraftCard(loadout, isMaster: true, () => OnDraftMasterCardClicked(loadout));
                draftMasterCards.Add(cv);
                draftMastersGrid.Add(cv.Button);
            }
            draftMasterGroup.Add(draftMasterGroupCaption);
            draftMasterGroup.Add(draftMastersGrid);

            rosterRow.Add(draftHeroGroup);
            rosterRow.Add(rosterSep);
            rosterRow.Add(draftMasterGroup);
            rosterPod.Add(rosterRow);

            // Bottom-Right Contract Lock-In Pod
            var lockPod = new VisualElement();
            lockPod.AddToClassList("draft-lock-pod");
            lockPod.AddToClassList("chamfer-host");
            ChamferFrame.Attach(lockPod, cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 8f, sheen: 0.06f);

            var pairRow = new VisualElement { pickingMode = PickingMode.Ignore };
            pairRow.AddToClassList("draft-contract-pair-row");
            draftPairHeroArt = new VisualElement { pickingMode = PickingMode.Ignore };
            draftPairHeroArt.AddToClassList("draft-contract-mini-art");
            var plusLbl = new Label("+") { pickingMode = PickingMode.Ignore };
            plusLbl.AddToClassList("draft-contract-plus");
            draftPairMasterArt = new VisualElement { pickingMode = PickingMode.Ignore };
            draftPairMasterArt.AddToClassList("draft-contract-mini-art");

            var pairTexts = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            var pairCap = new Label("ВАШ КОНТРАКТ") { pickingMode = PickingMode.Ignore };
            pairCap.AddToClassList("lobby-showcase-kicker");
            draftSummary = new Label("") { pickingMode = PickingMode.Ignore };
            draftSummary.AddToClassList("draft-contract-summary");
            pairTexts.Add(pairCap);
            pairTexts.Add(draftSummary);

            pairRow.Add(draftPairHeroArt);
            pairRow.Add(plusLbl);
            pairRow.Add(draftPairMasterArt);
            pairRow.Add(pairTexts);

            var footerActions = new VisualElement();
            footerActions.AddToClassList("lobby-footer");
            draftSkipBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                HideShowcaseTooltip();
                net.RequestStartImmediate();
            }) { text = "СТАРТ" };
            draftSkipBtn.AddToClassList("lobby-sandbox-btn");
            draftSkipBtn.style.marginRight = 8;

            draftConfirmBtn = new Button(OnConfirmDraftPickClicked) { text = "ПОДТВЕРДИТЬ ВЫБОР" };
            draftConfirmBtn.AddToClassList("lobby-start-btn");

            footerActions.Add(draftSkipBtn);
            footerActions.Add(draftConfirmBtn);

            lockPod.Add(pairRow);
            lockPod.Add(footerActions);

            bottomDock.Add(rosterPod);
            bottomDock.Add(lockPod);

            draftView.Add(headerStack);
            draftView.Add(midZone);
            draftView.Add(bottomDock);
            lobbyRoomPanel.Add(draftView);
        }

        VisualElement BuildDraftVersusWing(int team, string title, Color accent)
        {
            var wing = new VisualElement { pickingMode = PickingMode.Ignore };
            wing.AddToClassList("draft-versus-wing");
            wing.AddToClassList(team == 0 ? "draft-team-blue" : "draft-team-red");
            wing.AddToClassList("chamfer-host");
            ChamferFrame.Attach(wing, cut: 10f, border: accent, accent: HudTheme.Lighten(accent, 0.3f), shadow: 6f, sheen: 0.05f);

            var tag = new Label(title) { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("draft-wing-tag");

            var slotsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            slotsRow.AddToClassList("draft-wing-slots");
            draftTeamLists[team] = slotsRow;

            var emptyHint = new Label("Ожидание соперников") { pickingMode = PickingMode.Ignore };
            emptyHint.AddToClassList("draft-wing-empty");
            draftTeamEmptyHints[team] = emptyHint;
            slotsRow.Add(emptyHint);

            if (team == 0)
            {
                wing.Add(tag);
                wing.Add(slotsRow);
            }
            else
            {
                wing.Add(slotsRow);
                wing.Add(tag);
            }
            return wing;
        }

        static DraftCardView CreateDraftCard(string loadout, bool isMaster, Action onSelect)
        {
            var card = CreatePickCard(loadout, isMaster, onSelect);
            card.AddToClassList("draft-pick-card");
            var badge = new Label("") { pickingMode = PickingMode.Ignore, style = { display = DisplayStyle.None } };
            badge.AddToClassList("draft-card-badge");
            card.Add(badge);
            return new DraftCardView { Loadout = loadout, Button = card, Art = card.Q(className: "lobby-pick-art"), Badge = badge };
        }

        void OnConfirmDraftPickClicked()
        {
            GameAudioManager.PlayUiClick();
            HideShowcaseTooltip();
            if (net.CurrentLobbyPhase == LobbyPhase.DraftHero && !string.IsNullOrEmpty(selectedDraftHero))
                net.RequestPickHero(selectedDraftHero, lockIn: true);
            else if (net.CurrentLobbyPhase == LobbyPhase.DraftMaster && !string.IsNullOrEmpty(selectedDraftMaster))
                net.RequestPickMaster(selectedDraftMaster, lockIn: true);
        }

        void OnDraftHeroCardClicked(string loadout)
        {
            inspectedDraftHero = loadout;
            draftInspectingMasterTab = false;
            stagePreview.ResetYaw();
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
            draftInspectingMasterTab = true;
            if (net != null && TryGetOwnLobbySlot(out var ownSlot) && ownSlot.Team != 2)
            {
                if (net.CurrentLobbyPhase == LobbyPhase.DraftMaster && !ownSlot.MasterLocked)
                {
                    selectedDraftMaster = loadout;
                    net.RequestPickMaster(loadout, false);
                }
                else if (net.CurrentLobbyPhase == LobbyPhase.DraftHero && !ownSlot.MasterLocked)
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

            draftInspectHeroesBtn?.EnableInClassList("active", !draftInspectingMasterTab);
            draftInspectMastersBtn?.EnableInClassList("active", draftInspectingMasterTab);

            string heroLoadout = !string.IsNullOrEmpty(inspectedDraftHero) ? inspectedDraftHero
                : (hasOwn && !string.IsNullOrEmpty(ownSlot.HeroLoadout)) ? ownSlot.HeroLoadout
                : !string.IsNullOrEmpty(selectedDraftHero) ? selectedDraftHero
                : (draftHeroCards.Count > 0 ? draftHeroCards[0].Loadout : "");

            string masterLoadout = !string.IsNullOrEmpty(inspectedDraftMaster) ? inspectedDraftMaster
                : !string.IsNullOrEmpty(selectedDraftMaster) ? selectedDraftMaster
                : (hasOwn && !string.IsNullOrEmpty(ownSlot.MasterLoadout)) ? ownSlot.MasterLoadout
                : (draftMasterCards.Count > 0 ? draftMasterCards[0].Loadout : "");

            // Update 3D stage nameplate only when phase or inspected pair changes
            if (phase != shownDraftStagePhase || heroLoadout != shownDraftStageHero || masterLoadout != shownDraftStageMaster)
            {
                shownDraftStagePhase = phase;
                shownDraftStageHero = heroLoadout;
                shownDraftStageMaster = masterLoadout;
                var hVis = !string.IsNullOrEmpty(heroLoadout) ? HeroVisual.For(heroLoadout) : null;
                var mVis = !string.IsNullOrEmpty(masterLoadout) ? HeroVisual.For(masterLoadout) : null;
                if (draftStageKicker != null)
                {
                    draftStageKicker.text = phase == LobbyPhase.DraftHero
                        ? "НА СЦЕНЕ · ЭТАП 1 · СЛУГА"
                        : "НА СЦЕНЕ · ЭТАП 2 · КОНТРАКТ";
                }
                if (draftStageHeroTitle != null)
                    draftStageHeroTitle.text = (hVis?.Name ?? "СЛУГА").ToUpperInvariant();
                if (draftStageHeroRole != null)
                    draftStageHeroRole.text = hVis?.RoleSubtitle ?? "";
                if (draftStageMasterLine != null)
                {
                    int seals = !string.IsNullOrEmpty(masterLoadout) ? MasterCore.DefaultMaxMana(masterLoadout) : 0;
                    draftStageMasterLine.text = mVis != null
                        ? $"◆  МАСТЕР: {mVis.Name.ToUpperInvariant()}  ·  {seals} КОМАНДНЫХ ПЕЧАТЕЙ"
                        : "";
                }
            }

            // Refresh compact dual quick-hover skill strip when loadouts change
            if (heroLoadout != shownDraftQuickHero && draftQuickHeroIcons != null)
            {
                var hKit = !string.IsNullOrEmpty(heroLoadout) ? CodexCatalog.BuildHeroKit(heroLoadout, withRelic: false) : null;
                if (hKit != null)
                {
                    shownDraftQuickHero = heroLoadout;
                    draftQuickHeroIcons.Clear();
                    AppendShowcaseNodes(draftQuickHeroIcons, hKit.PrimaryAbilities);
                    AppendShowcaseNodes(draftQuickHeroIcons, hKit.SecondaryAbilities);
                }
            }
            if (masterLoadout != shownDraftQuickMaster && draftQuickMasterIcons != null)
            {
                var mKit = !string.IsNullOrEmpty(masterLoadout) ? CodexCatalog.BuildMasterKit(masterLoadout, withUpgrade: false, withEmpowered: false) : null;
                if (mKit != null)
                {
                    shownDraftQuickMaster = masterLoadout;
                    draftQuickMasterIcons.Clear();
                    AppendShowcaseNodes(draftQuickMasterIcons, mKit.PrimaryAbilities);
                    if (mKit.SpecialMasterItem != ItemId.None)
                        AppendShowcaseItemTile(draftQuickMasterIcons, mKit.SpecialMasterItem, mKit.SpecialMasterItemDescription);
                    AppendShowcaseNodes(draftQuickMasterIcons, mKit.SecondaryAbilities);
                }
            }

            string targetLoadout = draftInspectingMasterTab ? masterLoadout : heroLoadout;
            if (draftInspectorHeading != null)
                draftInspectorHeading.text = draftInspectingMasterTab ? "ДОСЬЕ МАСТЕРА И ПЕЧАТЕЙ" : "ДОСЬЕ СЛУГИ";

            if (targetLoadout != shownDraftInspectLoadout || draftInspectingMasterTab != shownDraftInspectIsMaster)
            {
                shownDraftInspectLoadout = targetLoadout;
                shownDraftInspectIsMaster = draftInspectingMasterTab;
                if (draftInspectingMasterTab) draftInspector.ShowMaster(targetLoadout);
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

        ulong ComputeDraftStateSignature(LobbyPhase phase, bool isHost, bool hasOwn, LobbySlotInfo ownSlot, IReadOnlyList<LobbySlotInfo> slots)
        {
            ulong h = 14695981039346656037UL;
            h = MixHashInt(h, (int)phase);
            h = MixHashInt(h, isHost ? 1 : 0);
            h = MixHashInt(h, hasOwn ? 1 : 0);
            h = MixHashInt(h, draftInspectingMasterTab ? 1 : 0);
            h = MixHashStr(h, activeMapLabel);
            h = MixHashStr(h, selectedDraftHero);
            h = MixHashStr(h, selectedDraftMaster);
            h = MixHashStr(h, inspectedDraftHero);
            h = MixHashStr(h, inspectedDraftMaster);
            if (hasOwn)
            {
                h = MixHashInt(h, ownSlot.SlotIndex);
                h = MixHashInt(h, ownSlot.Team);
                h = MixHashInt(h, (ownSlot.HeroLocked ? 1 : 0) | (ownSlot.MasterLocked ? 2 : 0));
                h = MixHashStr(h, ownSlot.HeroLoadout);
                h = MixHashStr(h, ownSlot.MasterLoadout);
            }
            h = MixHashInt(h, slots.Count);
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                h = MixHashInt(h, s.SlotIndex);
                h = MixHashInt(h, s.Team);
                h = MixHashInt(h, (s.Connected ? 1 : 0) | (s.HeroLocked ? 2 : 0) | (s.MasterLocked ? 4 : 0));
                h = MixHashStr(h, s.PlayerName);
                h = MixHashStr(h, s.HeroLoadout);
                h = MixHashStr(h, s.MasterLoadout);
            }
            return h;
        }

        void UpdateDraftRoom(LobbyPhase phase, bool isHost, bool hasOwn, LobbySlotInfo ownSlot)
        {
            var slots = net.LobbySlots;
            bool isHeroPhase = phase == LobbyPhase.DraftHero;
            int sec = Mathf.Max(0, Mathf.CeilToInt(net.DraftRemaining));

            if (draftTimerLabel != null && sec != shownDraftTimerSec)
            {
                shownDraftTimerSec = sec;
                draftTimerLabel.text = sec.ToString();
                draftTimerLabel.EnableInClassList("urgent", sec <= 10);
            }

            ulong sig = ComputeDraftStateSignature(phase, isHost, hasOwn, ownSlot, slots);
            if (!draftStateDirty && sig == lastDraftStateSig && slots.Count == lastDraftSlotCount)
                return;

            if (draftPhaseEyebrow != null)
                draftPhaseEyebrow.text = isHeroPhase ? "ЭТАП 1 ИЗ 2 · ДРАФТ СЛУГ" : "ЭТАП 2 ИЗ 2 · ДРАФТ МАСТЕРОВ";
            if (draftRuleLabel != null)
                draftRuleLabel.text = isHeroPhase ? $"{activeMapLabel} · Уникальный выбор" : $"{activeMapLabel} · Печати и контракт";

            draftTeamCounts[0] = 0;
            draftTeamCounts[1] = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.Team > 1) continue;
                var row = EnsureDraftRosterRow(s.Team, draftTeamCounts[s.Team]++);
                row.Root.style.display = DisplayStyle.Flex;
                row.Root.EnableInClassList("own-slot", hasOwn && s.SlotIndex == ownSlot.SlotIndex);
                row.Name.text = (hasOwn && s.SlotIndex == ownSlot.SlotIndex ? $"{s.PlayerName} (Вы)" : s.PlayerName) + (s.Connected ? "" : " [ОТКЛ.]");

                bool hasHero = !string.IsNullOrEmpty(s.HeroLoadout);
                var heroVis = hasHero ? HeroVisual.For(s.HeroLoadout) : null;
                var portraitTex = hasHero ? heroVis?.PortraitTexture : null;
                if (!row.HasPortraitStyle || row.ShownPortrait != portraitTex)
                {
                    row.HasPortraitStyle = true;
                    row.ShownPortrait = portraitTex;
                    row.Portrait.style.backgroundImage = portraitTex != null
                        ? new StyleBackground(portraitTex) : new StyleBackground(StyleKeyword.None);
                }
                row.Question.style.display = portraitTex != null ? DisplayStyle.None : DisplayStyle.Flex;
                row.Question.text = hasHero ? (!string.IsNullOrEmpty(heroVis?.ShortName) ? heroVis.ShortName.Substring(0, 1) : "★") : "?";

                bool hasMaster = !isHeroPhase && !string.IsNullOrEmpty(s.MasterLoadout);
                var mVis = hasMaster ? HeroVisual.For(s.MasterLoadout) : null;
                var masterTex = hasMaster ? mVis?.PortraitTexture : null;
                row.MasterPip.style.display = masterTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (masterTex != null && row.ShownMasterPip != masterTex)
                {
                    row.ShownMasterPip = masterTex;
                    row.MasterPip.style.backgroundImage = new StyleBackground(masterTex);
                }

                if (isHeroPhase)
                {
                    row.Pick.text = s.HeroLocked && hasHero ? $"{heroVis.ShortName} ✓" : hasHero ? $"{heroVis.ShortName}…" : "Выбирает…";
                    row.Pick.EnableInClassList("locked", s.HeroLocked);
                }
                else
                {
                    string mText = !string.IsNullOrEmpty(s.MasterLoadout) ? HeroVisual.For(s.MasterLoadout).ShortName : "?";
                    string hText = hasHero ? heroVis.ShortName : "?";
                    row.Pick.text = s.MasterLocked ? $"{hText} + {mText} ✓" : $"{hText} + {mText}…";
                    row.Pick.EnableInClassList("locked", s.MasterLocked);
                }
            }

            for (int t = 0; t < 2; t++)
            {
                for (int r = draftTeamCounts[t]; r < draftRosterRows[t].Count; r++)
                    draftRosterRows[t][r].Root.style.display = DisplayStyle.None;
                if (draftTeamEmptyHints[t] != null)
                    draftTeamEmptyHints[t].style.display = draftTeamCounts[t] == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            // Bottom Dual Roster Pick Bar: enlarge active phase group, keep opposite group compact & clickable!
            draftHeroGroup?.EnableInClassList("primary-phase-group", isHeroPhase);
            draftHeroGroup?.EnableInClassList("secondary-phase-group", !isHeroPhase);
            draftMasterGroup?.EnableInClassList("primary-phase-group", !isHeroPhase);
            draftMasterGroup?.EnableInClassList("secondary-phase-group", isHeroPhase);

            if (draftHeroGroupCaption != null)
                draftHeroGroupCaption.text = isHeroPhase ? "ВЫБОР СЛУГИ · ЭТАП 1" : "СЛУГИ · ОСМОТР";
            if (draftMasterGroupCaption != null)
                draftMasterGroupCaption.text = isHeroPhase ? "МАСТЕРА · ОСМОТР" : "ВЫБОР МАСТЕРА · ЭТАП 2";

            bool isSpec = !hasOwn || ownSlot.Team == 2;
            bool allHeroesTaken = AreAllHeroesTaken(slots);

            if (hasOwn)
            {
                if (!string.IsNullOrEmpty(ownSlot.HeroLoadout) && ownSlot.HeroLoadout != lastSyncedOwnHero)
                {
                    lastSyncedOwnHero = ownSlot.HeroLoadout;
                    selectedDraftHero = ownSlot.HeroLoadout;
                    inspectedDraftHero = ownSlot.HeroLoadout;
                }
                if (!string.IsNullOrEmpty(ownSlot.MasterLoadout) && ownSlot.MasterLoadout != lastSyncedOwnMaster)
                {
                    lastSyncedOwnMaster = ownSlot.MasterLoadout;
                    selectedDraftMaster = ownSlot.MasterLoadout;
                    inspectedDraftMaster = ownSlot.MasterLoadout;
                }
            }
            else
            {
                lastSyncedOwnHero = "";
                lastSyncedOwnMaster = "";
            }

            if (isHeroPhase)
            {
                if (hasOwn && ownSlot.HeroLocked && !string.IsNullOrEmpty(ownSlot.HeroLoadout))
                {
                    selectedDraftHero = ownSlot.HeroLoadout;
                }
                else if (IsHeroLockedByAnyone(slots, selectedDraftHero, hasOwn ? ownSlot.SlotIndex : -1) && !allHeroesTaken)
                    for (int c = 0; c < draftHeroCards.Count; c++)
                        if (!IsHeroLockedByAnyone(slots, draftHeroCards[c].Loadout, hasOwn ? ownSlot.SlotIndex : -1))
                        {
                            selectedDraftHero = draftHeroCards[c].Loadout;
                            inspectedDraftHero = selectedDraftHero;
                            break;
                        }
            }
            else if (hasOwn && ownSlot.MasterLocked && !string.IsNullOrEmpty(ownSlot.MasterLoadout))
            {
                selectedDraftMaster = ownSlot.MasterLoadout;
            }

            string activeHeroInspect = string.IsNullOrEmpty(inspectedDraftHero) ? selectedDraftHero : inspectedDraftHero;
            for (int c = 0; c < draftHeroCards.Count; c++)
            {
                var card = draftHeroCards[c];
                bool taken = isHeroPhase && IsHeroLockedByAnyone(slots, card.Loadout, hasOwn ? ownSlot.SlotIndex : -1) && !allHeroesTaken;
                bool ownHeroPick = hasOwn && !string.IsNullOrEmpty(ownSlot.HeroLoadout) && ownSlot.HeroLoadout == card.Loadout && (ownSlot.HeroLocked || !isHeroPhase);
                card.Button.EnableInClassList("active", card.Loadout == selectedDraftHero || ownHeroPick);
                card.Button.EnableInClassList("inspecting", !draftInspectingMasterTab && card.Loadout == activeHeroInspect);
                card.Button.EnableInClassList("draft-taken", taken);
                if (card.Art != null) card.Art.style.opacity = taken ? 0.35f : 1f;
                card.Badge.style.display = (taken || ownHeroPick) ? DisplayStyle.Flex : DisplayStyle.None;
                card.Badge.text = ownHeroPick ? "✓" : "ЗАНЯТ";
            }

            string activeMasterInspect = string.IsNullOrEmpty(inspectedDraftMaster) ? selectedDraftMaster : inspectedDraftMaster;
            for (int c = 0; c < draftMasterCards.Count; c++)
            {
                var card = draftMasterCards[c];
                bool ownMasterLocked = hasOwn && ownSlot.MasterLocked && ownSlot.MasterLoadout == card.Loadout;
                card.Button.EnableInClassList("active", card.Loadout == selectedDraftMaster || ownMasterLocked);
                card.Button.EnableInClassList("inspecting", draftInspectingMasterTab && card.Loadout == activeMasterInspect);
                card.Button.EnableInClassList("draft-taken", false);
                if (card.Art != null) card.Art.style.opacity = 1f;
                int seals = MasterCore.DefaultMaxMana(card.Loadout);
                card.Badge.style.display = DisplayStyle.Flex;
                card.Badge.text = ownMasterLocked ? "✓" : $"{seals} печ.";
            }

            // Contract Pair Preview & Lock-In CTA
            string contractHero = hasOwn && !string.IsNullOrEmpty(ownSlot.HeroLoadout) && (ownSlot.HeroLocked || !isHeroPhase)
                ? ownSlot.HeroLoadout
                : selectedDraftHero;
            string contractMaster = hasOwn && ownSlot.MasterLocked && !string.IsNullOrEmpty(ownSlot.MasterLoadout)
                ? ownSlot.MasterLoadout
                : selectedDraftMaster;

            var cHeroVis = !string.IsNullOrEmpty(contractHero) ? HeroVisual.For(contractHero) : null;
            var cMasterVis = !string.IsNullOrEmpty(contractMaster) ? HeroVisual.For(contractMaster) : null;
            if (draftPairHeroArt != null)
            {
                var heroTex = cHeroVis?.PortraitTexture;
                if (!hasDraftPairHeroTex || shownDraftPairHeroTex != heroTex)
                {
                    hasDraftPairHeroTex = true;
                    shownDraftPairHeroTex = heroTex;
                    draftPairHeroArt.style.backgroundImage = heroTex != null
                        ? new StyleBackground(heroTex) : new StyleBackground(StyleKeyword.None);
                }
            }
            if (draftPairMasterArt != null)
            {
                var masterTex = cMasterVis?.PortraitTexture;
                if (!hasDraftPairMasterTex || shownDraftPairMasterTex != masterTex)
                {
                    hasDraftPairMasterTex = true;
                    shownDraftPairMasterTex = masterTex;
                    draftPairMasterArt.style.backgroundImage = masterTex != null
                        ? new StyleBackground(masterTex) : new StyleBackground(StyleKeyword.None);
                }
            }

            if (isHeroPhase)
            {
                bool canConfirm = !isSpec && !ownSlot.HeroLocked && !string.IsNullOrEmpty(selectedDraftHero)
                    && (!IsHeroLockedByAnyone(slots, selectedDraftHero, ownSlot.SlotIndex) || allHeroesTaken);
                draftConfirmBtn.SetEnabled(canConfirm);
                draftConfirmBtn.text = isSpec ? "РЕЖИМ ЗРИТЕЛЯ" : ownSlot.HeroLocked ? "ОЖИДАНИЕ ИГРОКОВ…" : "ПОДТВЕРДИТЬ СЛУГУ";
                draftSummary.text = isSpec
                    ? "Наблюдатель — ожидание драфта"
                    : $"{cHeroVis?.ShortName ?? "—"}  +  {cMasterVis?.ShortName ?? "Мастер"}";
            }
            else
            {
                draftConfirmBtn.SetEnabled(!isSpec && !ownSlot.MasterLocked && !string.IsNullOrEmpty(selectedDraftMaster));
                draftConfirmBtn.text = isSpec ? "РЕЖИМ ЗРИТЕЛЯ" : ownSlot.MasterLocked ? "ОЖИДАНИЕ ИГРОКОВ…" : "СКРЕПИТЬ КОНТРАКТ";
                draftSummary.text = isSpec
                    ? "Наблюдатель — ожидание драфта"
                    : $"{cHeroVis?.ShortName ?? "—"} ✓  +  {cMasterVis?.ShortName ?? "—"}";
            }

            draftSkipBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            SyncDraftInspector(phase, hasOwn, ownSlot);
            lastDraftStateSig = ComputeDraftStateSignature(phase, isHost, hasOwn, ownSlot, slots);
            lastDraftSlotCount = slots.Count;
            draftStateDirty = false;
        }

        static bool IsHeroLockedByAnyone(IReadOnlyList<LobbySlotInfo> slots, string loadout, int excludeSlotIndex)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Team <= 1 && slots[i].HeroLocked && slots[i].SlotIndex != excludeSlotIndex && slots[i].HeroLoadout == loadout)
                    return true;
            return false;
        }

        DraftRosterRowView EnsureDraftRosterRow(int team, int index)
        {
            var list = draftRosterRows[team];
            while (list.Count <= index)
            {
                var root = new VisualElement { pickingMode = PickingMode.Ignore };
                root.AddToClassList("draft-roster-card");
                var portrait = new VisualElement { pickingMode = PickingMode.Ignore };
                portrait.AddToClassList("draft-roster-portrait");
                var question = new Label("?") { pickingMode = PickingMode.Ignore };
                question.AddToClassList("draft-roster-question");
                portrait.Add(question);

                var masterPip = new VisualElement { pickingMode = PickingMode.Ignore, style = { display = DisplayStyle.None } };
                masterPip.AddToClassList("draft-roster-master-pip");
                portrait.Add(masterPip);

                var texts = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
                var name = new Label("") { pickingMode = PickingMode.Ignore };
                name.AddToClassList("draft-roster-name");
                var pick = new Label("") { pickingMode = PickingMode.Ignore };
                pick.AddToClassList("draft-roster-pick");
                texts.Add(name);
                texts.Add(pick);

                root.Add(portrait);
                root.Add(texts);
                draftTeamLists[team].Add(root);
                list.Add(new DraftRosterRowView { Root = root, Portrait = portrait, MasterPip = masterPip, Question = question, Name = name, Pick = pick });
            }
            return list[index];
        }
    }
}
