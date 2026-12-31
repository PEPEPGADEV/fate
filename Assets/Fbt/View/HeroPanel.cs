using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Bottom hero &amp; master deck styled after fate-standalone (HudHero + HudSide + HudBuffs):
    /// chamfered frames, gradient vitals bars with notches, crimson seal pips, Master quick-ability
    /// strip, square buff row with timers below, circular combo medallion, drag-and-drop inventory,
    /// shop/grail flyouts, and structured anchored tooltips.
    /// </summary>
    public sealed partial class HeroPanel
    {
        sealed class Slot
        {
            public VisualElement Root, Image, AltPip, AltCard, AltCardImage, Fallback, SealedOverlay, SealedFlash, SealedFlyer, SealedFlyerFrame;
            public VisualElement[] SealedScraps;
            public AbilityProgress Progress, AltCardProgress;
            public Label Cooldown, Keycap, Counter, ChargeTimer, AltCardCooldown, QueueBadge, SealedTimer;
            public int SlotIndex;
            public int AbilityIndex;
            public string Key;
            public Texture2D ShownIcon, ShownAltIcon;
            public string ShownCooldown, ShownCounter, ShownChargeTimer, ShownAltCooldown, ShownQueue, ShownSealedTimer;
            public int ShownCountCur = int.MinValue, ShownCountMax = int.MinValue, ShownSealCost = int.MinValue;
            public int ShownQueued = -1;
            public bool ShownSealed;
            public bool SealedStateInit;
            public float SealedAnimStart = -10f;
            public float RejectUntil;
        }

        sealed class MasterSlotView
        {
            public VisualElement Root;
            public AbilityProgress Progress;
            public Label Keycap, Cooldown;
            public int SlotIndex;
            public int AbilityIndex;
            public Texture2D ShownIcon;
            public string ShownCooldown;
        }

        sealed class BuffView
        {
            public VisualElement Root, Icon;
            public RadialSweep Sweep;
            public Label Glyph, Timer, Badge;
            public string Key;
            public float PeakRemaining;
            public Texture2D ShownIcon;
            public string ShownTimer, ShownBadge, ShownGlyph;
            public HudBuffInfo Info;
        }

        sealed class ItemSlotView
        {
            public VisualElement Root;
            public AbilityProgress Progress;
            public Label Keycap, Cooldown, Charges;
            public int SlotIndex;
            public ItemId ShownId;
            public Texture2D ShownIcon;
            public ushort ShownCharges;
            public int ShownCdKey = -1;
            public string ShownCd;
        }

        static readonly string[] LvlClasses = { "lvl-0", "lvl-1", "lvl-2", "lvl-3", "lvl-4", "lvl-5", "lvl-6" };

        readonly PlayerInput playerInput;
        readonly GameNet net;
        readonly Action toggleBlackMarket, toggleTalentTree;
        readonly Func<bool> isTalentTreeOpen;
        readonly VisualElement hudRoot, bottomDock, deck, abilities, buffBar, portrait, portraitCol, statsCol, centerColumn, healthTrack, bottomRight;
        readonly ChamferFrame deckFrame, masterFrame;
        readonly VisualElement statusBar, statusFill;
        readonly GradientBar healthBar, resourceBar, secondaryResourceBar, masterHpBar;
        readonly SealPipsView masterSealPips;
        readonly VisualElement resourceTrack, secondaryResourceTrack;
        readonly EyeResourceBar eyeBar = new EyeResourceBar(large: true);
        readonly MadnessTickResourceBar madnessBar = new MadnessTickResourceBar();
        readonly BloodlustResourceBar bloodlustBar = new BloodlustResourceBar();
        readonly RhythmBar rhythmBar;
        System.Func<Ability, string> keyOfOwnSlot;
        readonly VisualElement comboCol, comboDivider, comboBanner, comboArt, comboCurtain;
        readonly AbilityProgress comboProgress;
        readonly VisualElement masterCard, masterCardArt, masterAbilitiesRow;
        VisualElement economyCard, rightTopActions, stashDock, stashPanel, holyGrailBoard, relicShopPanel, relicShopSection, relicOffer, relicOfferIcon, relicProgressTrack, relicProgressFill, shopZoneDot, baseShopGrid, itemDragGhost;
        readonly VisualElement[] grailBoonCards = new VisualElement[RoundState.GrailBoonCount];
        readonly Label[] grailBoonStates = new Label[RoundState.GrailBoonCount];
        readonly ItemSlotView[] itemSlotViews = new ItemSlotView[ItemCatalog.TotalSlotCount];
        readonly VisualElement[] baseShopCards = new VisualElement[ItemCatalog.BaseShopItems.Length];
        readonly Label[] baseShopCostLabels = new Label[ItemCatalog.BaseShopItems.Length];
        readonly Label[] baseShopStockLabels = new Label[ItemCatalog.BaseShopItems.Length];
        readonly Label[] baseShopRestockLabels = new Label[ItemCatalog.BaseShopItems.Length];
        readonly Button[] baseShopPinBtns = new Button[ItemCatalog.BaseShopItems.Length];
        Button stashToggleBtn, stashTransferBtn, shopToggleBtn, grailToggleBtn, talentToggleBtn, blackMarketBtn, buyRelicBtn, relicPinBtn, masterSealPinBtn, masterRefreshPinBtn, shopQuickBuyToggleBtn;
        ShopQuickBuyView shopQuickBuy;
        int shownShopPinsVersion = -1;
        int shownQuickBuyToggleState = -1;
        Label stashToggleArrow, stashToggleCount, goldLabel, shopGoldLabel, shopZoneLabel, shopBarKeyLabel, shopHeaderKeyLabel, shopFooterHintLabel, shopConsumablesBadge, shopArtifactsBadge, shopReactionsBadge, grailShardsLabel, relicOfferTitle, relicOfferCost, relicOfferStatus, baseShopHeader;
        StashTabChrome stashTabChrome;
        readonly VisualElement tooltip, tooltipMeta;
        readonly Label heroName, stateLabel, portraitBadge, statusLabel, healthLabel, resourceLabel, secondaryResourceLabel, castToast;
        readonly Label masterCardKey, masterCardState, masterCardName, masterCardSeals, masterHpLabel;
        readonly Label statAgi, statStr, statInt, statSpd, statMr, statTurn;
        readonly Label comboKeycap, comboStatus;
        readonly Label tooltipTitle, tooltipLvl, tooltipKey, tooltipType, tooltipCast, tooltipCd, tooltipBody;
        readonly VisualElement tooltipStructuredBody;

        readonly List<Slot> slots = new List<Slot>();
        readonly List<MasterSlotView> masterSlots = new List<MasterSlotView>(6);
        readonly List<BuffView> buffViews = new List<BuffView>();
        readonly List<HudBuffInfo> buffBuffer = new List<HudBuffInfo>(12);

        FollowCamera followCam;
        UnitViews unitViews;
        DuelTopBar topBar;
        Slot comboSlot;
        Slot hoveredSlot;
        MasterSlotView hoveredMasterSlot;
        BuffView hoveredBuff;
        int hoveredItemSlot = -1;
        int hoveredGrailBoon;
        bool hoveredRelicOffer;
        VisualElement hoveredRelicOfferAnchor;
        int hoveredQuickBuyMode;
        bool hoveredBloodlustBar;
        bool hoveredMadnessBar;
        ItemId hoveredShopItem;
        VisualElement hoveredShopAnchor;
        bool hoveredMasterService;
        bool hoveredMasterServiceIsRefresh;
        VisualElement hoveredMasterServiceAnchor;
        float lastTooltipLeft = float.NaN;
        float lastTooltipBottom = float.NaN;
        float lastTooltipMeasuredW = -1f;
        float lastTooltipMeasuredH = -1f;
        VisualElement positionedTooltipAnchor;
        int appliedTooltipLvlIdx = int.MinValue;
        int dragItemSlot = -1;
        bool triadArenaActive;
        TriadRole triadHudRole;
        bool shownTriadRepairBookArt;
        bool hoveredTriadRepairBanner;

        bool IsTriadRepairBookBannerActive =>
            triadArenaActive && triadHudRole == TriadRole.Head && !isInspecting
            && world != null && unit != null && unit.Kind != UnitKind.Master;
        int dropTargetSlot = -1;
        int dropAllyUnitId = -1;
        bool dropAllyValid;
        bool dropAllyFromTopBar;
        bool draggingItem;
        Vector2 dragStartPanel;
        Vector2 lastDragPanelPos;
        Label itemDragHint;
        bool shopOpen, grailOpen, stashOpen, stashToggleHovered;
        internal bool IsShopOpen => shopOpen;
        internal bool HasOpenPopover => shopOpen || grailOpen || stashOpen || contextMenuSlot >= 0;
        int shownStashCount = -1, shownStashUiSig = int.MinValue, shownStashTransferState = -1;
        float appliedStashShiftX;
        int shownGold = -1, shownGrailShards = -1, shownBmSec = -1, shownTalentCurrency = -1;
        int shownStatusKind = -1, shownStatusTenths = -1;
        float shownStatusFrac = -1f;
        string shownCardLoadout, shownComboStatus;
        int shownComboKind = -1, shownComboVal = -1;
        int shownBaseShopHeaderState = -1;
        int shownMasterSealCost = -1, shownMasterRefreshCost = -1, shownMasterSealSig = int.MinValue, shownMasterRefreshSig = int.MinValue;
        int shownRelicCost = -1, shownRelicStatusKind = -1, shownRelicStatusGold = -1, shownRelicStatusCost = -1, shownRelicProgressPct = -1;
        Texture2D illusionDisguiseIcon;
        bool illusionSkillGrace;
        bool illusionSkillForbid;
        Texture2D ownHeroIllusionDisguiseIcon;
        bool ownHeroIllusionSkillGrace;
        bool ownHeroIllusionSkillForbid;
        uint itemShakeActiveMask;
        bool illusionSchizoAmbient;
        float illusionMadness01;
        bool portraitGlitchApplied;
        int shownBuyRelicBtnState = -1;
        readonly int[] shownGrailBoonStates = { -1, -1, -1 };
        int shownSealsCur = -1, shownSealsMax = -1, shownMasterHpVal = int.MinValue, shownMasterRegenVal = -1;
        bool shownBmOpen, shownTalentUnlockable;
        string shownShopZone, shownRelicLoadout, masterSlotsLoadout;
        int masterSlotsSig = int.MinValue;
        Unit masterCardUnit;

        string loadout;
        bool shownCorruptedLayout;
        Simulation world;
        Unit ownHero;
        Unit economyHero;
        Unit unit;
        bool isInspecting;
        bool isCommandingInspected;
        bool IsReadOnlyInspect => isInspecting && !isCommandingInspected;
        bool inspectedFogged;
        bool inspectedHeroFogged;
        bool inspectedSkillsFogged;
        bool masterCardSkillsFogged;
        bool hideEnemyDetails;
        bool restrictEnemyItems;
        bool hideAbilityCooldowns => inspectedSkillsFogged || restrictEnemyItems;
        bool hasSeenInspectData;
        bool hasSeenInspectHeroData;
        bool seenInspectHasRelic;
        bool wasInspectRound1Buy;
        int prevInspectMatchSeq = -1;
        readonly ItemSlot[] seenInspectInventory = new ItemSlot[ItemCatalog.MainSlotCount];
        int displayedUnitId = -1;
        int shownDisorientKeySig = int.MinValue;

        int shownHp = -1, shownMaxHp = -1, shownBarrier = -1;
        int lastSeenLivingHp = -1;
        bool shownInfiniteHp;
        bool shownHealthFake;
        float damageTrailFraction = 1f;
        float peakLockDuration;
        int shownAgi = -1, shownAgiBonus = -999, shownStr = -1, shownStrBonus = -999, shownInt = -1, shownIntBonus = -999, shownSpd = -1, shownMr = -1, shownTurn = -1;
        int shownResTenths = -1, shownResMaxTenths = -1, shownResAuxTenths = -1, shownResCompact = -1;
        ResourceBarStyle shownResStyle;
        int shownSecResTenths = -1, shownSecResMaxTenths = -1, shownSecResAuxTenths = -1, shownSecResCompact = -1;
        ResourceBarStyle shownSecResStyle;
        string shownState, shownBadgeText;
        Texture2D shownHeroPortrait;
        bool hasShownHeroPortrait;
        Texture2D shownCardPortrait;
        string shownCardName;
        string shownCardState;
        bool lastCardInMaster;
        bool shownMinimalHud;
        bool shownFpModeHud;
        float toastUntil;
        float nextTooltipRefresh;

        public HeroPanel(VisualElement root, PlayerInput playerInput = null, GameNet net = null, Action toggleBlackMarket = null, Action toggleTalentTree = null, Func<bool> isTalentTreeOpen = null)
        {
            this.playerInput = playerInput;
            this.net = net;
            this.toggleBlackMarket = toggleBlackMarket;
            this.toggleTalentTree = toggleTalentTree;
            this.isTalentTreeOpen = isTalentTreeOpen;
            hudRoot = root.Q("hud-root") ?? root;
            bottomDock = root.Q("bottom-dock");
            deck = root.Q("deck");
            abilities = root.Q(className: "abilities");
            buffBar = root.Q("buff-bar");
            portrait = root.Q("portrait-frame") ?? root.Q(className: "portrait");
            portraitCol = root.Q(className: "portrait-col");
            statsCol = root.Q(className: "stats-col");
            centerColumn = root.Q(className: "center-column");
            healthTrack = root.Q("health-track");
            bottomRight = root.Q(className: "bottom-right");
            portraitBadge = root.Q<Label>("portrait-badge");

            deckFrame = ChamferFrame.Attach(deck, cut: 11f, border: HudTheme.FrameEdge, accent: HudTheme.Gold, shadow: 6f, sheen: 0.07f);
            ChamferFrame.Attach(portrait, cut: 8f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 0f, sheen: 0f, fillInterior: false);

            heroName = root.Q<Label>("hero-name");
            stateLabel = root.Q<Label>("hero-state");
            castToast = root.Q<Label>("cast-toast");
            rhythmBar = new RhythmBar(root.Q(className: "bottom-center"));

            if (portrait != null)
            {
                portrait.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (HudChatAnnouncer.IsAltClick(e))
                    {
                        e.StopPropagation();
                        bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                        HudChatAnnouncer.AnnounceHealth(net, world, ownHero, unit, isEnemy, inspectedFogged, net != null && net.CanPreview);
                        return;
                    }
                    if (e.button != 0) return;
                    e.StopPropagation();
                    CenterCameraOnControlled();
                });
            }

            statAgi = root.Q<Label>("stat-agi");
            statStr = root.Q<Label>("stat-str");
            statInt = root.Q<Label>("stat-int");
            statSpd = root.Q<Label>("stat-spd");
            statMr = root.Q<Label>("stat-mr");
            statTurn = root.Q<Label>("stat-turn");

            statusBar = root.Q("status-bar");
            statusFill = root.Q("status-fill");
            if (statusFill != null)
            {
                statusFill.usageHints |= UsageHints.DynamicTransform;
                statusFill.style.width = Length.Percent(100f);
                statusFill.style.transformOrigin = new TransformOrigin(0f, Length.Percent(50f));
            }
            statusLabel = root.Q<Label>("status-label");

            healthLabel = root.Q<Label>("health");
            healthBar = new GradientBar();
            healthBar.SetColor(HudTheme.HealthFill);
            if (healthTrack != null)
            {
                healthTrack.pickingMode = PickingMode.Position;
                healthTrack.Insert(0, healthBar);
                healthTrack.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (!HudChatAnnouncer.IsAltClick(e)) return;
                    e.StopPropagation();
                    bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                    HudChatAnnouncer.AnnounceHealth(net, world, ownHero, unit, isEnemy, inspectedFogged, net != null && net.CanPreview);
                });
            }

            resourceTrack = root.Q("resource-bar");
            resourceLabel = root.Q<Label>("resource-label");
            resourceBar = new GradientBar();
            resourceBar.SetColor(HudTheme.ManaFill);
            if (resourceTrack != null)
            {
                resourceTrack.pickingMode = PickingMode.Position;
                resourceTrack.Insert(0, resourceBar);
                resourceTrack.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (!HudChatAnnouncer.IsAltClick(e)) return;
                    e.StopPropagation();
                    bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                    HudChatAnnouncer.AnnounceResource(net, world, ownHero, unit, secondary: false, isEnemy, inspectedFogged, net != null && net.CanPreview);
                });
            }
            CreateSecondaryResourceTrack(out secondaryResourceTrack, out secondaryResourceBar, out secondaryResourceLabel);
            if (secondaryResourceTrack != null)
            {
                secondaryResourceTrack.pickingMode = PickingMode.Position;
                secondaryResourceTrack.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (!HudChatAnnouncer.IsAltClick(e)) return;
                    e.StopPropagation();
                    bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                    HudChatAnnouncer.AnnounceResource(net, world, ownHero, unit, secondary: true, isEnemy, inspectedFogged, net != null && net.CanPreview);
                });
            }
            bloodlustBar.StretchToParentSize();
            secondaryResourceTrack?.Add(bloodlustBar);
            bloodlustBar.RegisterCallback<PointerEnterEvent>(_ => OpenBloodlustTooltip());
            bloodlustBar.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredBloodlustBar) HideTooltip(); });
            bloodlustBar.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!HudChatAnnouncer.IsAltClick(e)) return;
                e.StopPropagation();
                bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                HudChatAnnouncer.AnnounceResource(net, world, ownHero, unit, secondary: true, isEnemy, inspectedFogged, net != null && net.CanPreview);
            });
            eyeBar.StretchToParentSize();
            resourceTrack?.Add(eyeBar);
            madnessBar.StretchToParentSize();
            resourceTrack?.Add(madnessBar);
            madnessBar.RegisterCallback<PointerEnterEvent>(_ => OpenMadnessTooltip());
            madnessBar.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredMadnessBar) HideTooltip(); });
            madnessBar.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!HudChatAnnouncer.IsAltClick(e)) return;
                e.StopPropagation();
                bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                HudChatAnnouncer.AnnounceResource(net, world, ownHero, unit, secondary: false, isEnemy, inspectedFogged, net != null && net.CanPreview);
            });

            comboCol = root.Q("combo-col");
            comboDivider = root.Q("combo-divider");
            comboBanner = root.Q("combo-banner");
            comboArt = root.Q("combo-art");
            comboCurtain = root.Q("combo-curtain");
            comboKeycap = root.Q<Label>("combo-keycap");
            comboStatus = root.Q<Label>("combo-status");
            if (comboBanner != null)
            {
                comboProgress = new AbilityProgress();
                comboBanner.Insert(comboArt != null ? 1 : 0, comboProgress);
                if (comboCurtain != null) comboCurtain.style.display = DisplayStyle.None;
                comboBanner.focusable = true;
                comboBanner.tabIndex = 0;
                comboBanner.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (IsTriadRepairBookBannerActive)
                    {
                        if (e.button != 0) return;
                        e.StopPropagation();
                        this.playerInput?.ClickHudSlot(7);
                        return;
                    }
                    if (HudChatAnnouncer.IsAltClick(e) && comboSlot != null)
                    {
                        e.StopPropagation();
                        bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                        HudChatAnnouncer.AnnounceAbility(
                            net, world, ownHero, unit, comboSlot.AbilityIndex, comboSlot.Key,
                            isEnemy, inspectedSkillsFogged, hideAbilityCooldowns, hideEnemyDetails, net != null && net.CanPreview);
                        return;
                    }
                    if (e.button != 0 || comboSlot == null || IsReadOnlyInspect) return;
                    e.StopPropagation();
                    if (this.playerInput != null) this.playerInput.ClickHudSlot(comboSlot.SlotIndex);
                });
                comboBanner.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (IsTriadRepairBookBannerActive)
                    {
                        OpenTriadRepairBookTooltip(comboBanner);
                        return;
                    }
                    if (comboSlot == null) return;
                    if (!IsReadOnlyInspect && this.playerInput != null) this.playerInput.HoveredSlot = comboSlot.SlotIndex;
                    OpenSlotTooltip(comboSlot, comboBanner);
                });
                comboBanner.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (comboSlot != null && this.playerInput != null && this.playerInput.HoveredSlot == comboSlot.SlotIndex)
                        this.playerInput.HoveredSlot = -1;
                    if (hoveredSlot == comboSlot || hoveredTriadRepairBanner) HideTooltip();
                });
                comboBanner.RegisterCallback<FocusInEvent>(_ =>
                {
                    if (IsTriadRepairBookBannerActive) OpenTriadRepairBookTooltip(comboBanner);
                    else if (comboSlot != null) OpenSlotTooltip(comboSlot, comboBanner);
                });
                comboBanner.RegisterCallback<FocusOutEvent>(_ => { if (hoveredSlot == comboSlot || hoveredTriadRepairBanner) HideTooltip(); });
            }

            tooltip = root.Q("ability-tooltip");
            ChamferFrame.Attach(tooltip, cut: 8f, border: HudTheme.Gold, accent: Color.clear, shadow: 8f, sheen: 0.06f);
            tooltip?.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (positionedTooltipAnchor != null && tooltip.style.display == DisplayStyle.Flex)
                    PositionTooltipAbove(positionedTooltipAnchor, isRefresh: true);
            });
            tooltipTitle = root.Q<Label>("tooltip-title");
            tooltipLvl = root.Q<Label>("tooltip-lvl");
            tooltipKey = root.Q<Label>("tooltip-key");
            tooltipMeta = root.Q("tooltip-meta");
            tooltipType = root.Q<Label>("tooltip-type");
            tooltipCast = root.Q<Label>("tooltip-cast");
            tooltipCd = root.Q<Label>("tooltip-cd");
            tooltipBody = root.Q<Label>("tooltip-body");
            tooltipStructuredBody = DescriptionBlocks.EnsureStructuredHost(tooltip);

            masterCard = root.Q("master-card");
            masterFrame = ChamferFrame.Attach(masterCard, cut: 9f, border: HudTheme.FrameEdge, accent: Color.clear, shadow: 5f, sheen: 0.07f);
            masterCardArt = root.Q("master-card-art");
            masterAbilitiesRow = root.Q("master-abilities-row");
            masterCardKey = root.Q<Label>("master-card-key");
            masterCardState = root.Q<Label>("master-card-state");
            masterCardName = root.Q<Label>("master-card-name");
            masterCardSeals = root.Q<Label>("master-card-seals");
            masterHpLabel = root.Q<Label>("master-hp-label");
            masterHpBar = new GradientBar();
            masterHpBar.SetColor(HudTheme.HealthFill);
            root.Q("master-hp-track")?.Insert(0, masterHpBar);
            masterSealPips = new SealPipsView();
            masterSealPips.StretchToParentSize();
            root.Q("master-seal-pips")?.Add(masterSealPips);

            if (masterCard != null)
            {
                masterCard.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (HudChatAnnouncer.IsAltClick(e))
                    {
                        e.StopPropagation();
                        bool isEnemy = isInspecting && ownHero != null && masterCardUnit != null && masterCardUnit.IsHostile(ownHero);
                        HudChatAnnouncer.AnnounceMaster(net, world, ownHero, masterCardUnit, isEnemy, masterCardSkillsFogged, net != null && net.CanPreview);
                        return;
                    }
                    if (e.button != 0) return;
                    e.StopPropagation();
                    if (triadArenaActive && !isInspecting && triadHudRole != TriadRole.Hands)
                    {
                        NotifySlotRejected(-1, "МАСТЕР У РУК");
                        return;
                    }
                    if (this.playerInput != null) this.playerInput.ToggleMasterControl();
                });
            }

            InitEconomyAndPopovers(root);
            DecorateHeroChrome(root);
            RefreshKeyLabels();
        }

        internal void SetTopBar(DuelTopBar bar) => topBar = bar;

        internal void CenterCameraOnControlled()
        {
            if (unit == null || (isInspecting && inspectedFogged)) return;
            if (followCam == null) followCam = UnityEngine.Object.FindFirstObjectByType<FollowCamera>();
            if (unitViews == null) unitViews = UnityEngine.Object.FindFirstObjectByType<UnitViews>();
            if (unitViews != null)
            {
                var tr = unitViews.Drawn(unit.Id, out bool hidden);
                if (isInspecting && hidden && world != null)
                {
                    for (int i = 0; i < world.Units.Count; i++)
                    {
                        var dec = world.Units[i];
                        if (dec == null || !dec.IsAlive || dec.Kind != UnitKind.Decoy || dec.Loadout != Loadouts.HeroDecoy)
                            continue;
                        if (world.GetMasterTargetHero(dec)?.Id != unit.Id) continue;
                        var decTr = unitViews.Drawn(dec.Id, out bool decHidden);
                        if (decTr != null && !decHidden) { if (followCam != null) followCam.CenterOn(decTr.position); return; }
                    }
                    return;
                }
                if (isInspecting && hidden) return;
                if (tr != null) { if (followCam != null) followCam.CenterOn(tr.position); return; }
            }
            if (followCam != null) followCam.CenterOn(WorldScale.ToWorld(unit.Position));
        }

        public void Update(Simulation world, Unit ownHero, Unit unit, bool suppressTooltip = false, bool inspecting = false, bool inspectedVisible = true, bool canCommandInspected = false, bool triadArenaActive = false, TriadRole triadRole = TriadRole.None)
        {
            this.world = world;
            this.ownHero = ownHero;
            this.unit = unit;
            this.triadArenaActive = triadArenaActive;
            this.triadHudRole = triadArenaActive ? triadRole : TriadRole.None;
            isInspecting = inspecting && unit != null;
            isCommandingInspected = isInspecting && canCommandInspected;
            bool isEnemyInspect = isInspecting && ownHero != null && unit.IsHostile(ownHero);
            bool canPreview = net != null && net.CanPreview;
            bool inspectEnemies = isEnemyInspect && ownHero.CanInspectEnemies;
            // Sandbox control normally bypasses fog. Keep the passive's skill timers tied to real sight.
            bool skillsOutOfSight = isInspecting && !inspectedVisible && (!canPreview || inspectEnemies);
            bool restrictItems = isEnemyInspect && !canPreview && !inspectEnemies;
            if (inspectedSkillsFogged != skillsOutOfSight || restrictEnemyItems != restrictItems)
                nextTooltipRefresh = 0f;
            inspectedSkillsFogged = skillsOutOfSight;
            restrictEnemyItems = restrictItems;
            hideEnemyDetails = (isEnemyInspect && !canPreview) || inspectedSkillsFogged;
            inspectedVisible |= canPreview;
            inspectedFogged = isInspecting && !inspectedVisible;

            var srcHero = isInspecting
                ? (unit.Kind == UnitKind.Hero ? unit : unit.Kind == UnitKind.Master ? world?.GetHero(unit) : null)
                : null;
            bool srcHeroVisible = srcHero != null && (srcHero == unit
                ? inspectedVisible
                : (!isEnemyInspect || canPreview || (world != null && world.IsVisibleTo(srcHero, ownHero))));
            inspectedHeroFogged = isInspecting && srcHero != null && !srcHeroVisible;

            bool roundsEnabled = world != null && world.Rounds.Enabled;
            int curMatchSeq = roundsEnabled ? world.Rounds.FreshMatchSeq : -1;
            bool isRound1Buy = roundsEnabled && world.Rounds.RoundNumber == 1 && world.Rounds.InBuyPhase;
            bool rematchReset = (isRound1Buy && !wasInspectRound1Buy) || (prevInspectMatchSeq >= 0 && curMatchSeq != prevInspectMatchSeq);
            wasInspectRound1Buy = isRound1Buy;
            prevInspectMatchSeq = curMatchSeq;
            if (rematchReset) shopQuickBuy?.ResetForMatch();

            int nextUnitId = unit?.Id ?? -1;
            if (nextUnitId != displayedUnitId || rematchReset)
            {
                displayedUnitId = nextUnitId;
                hasSeenInspectData = false;
                hasSeenInspectHeroData = false;
                seenInspectHasRelic = false;
                Array.Clear(seenInspectInventory, 0, seenInspectInventory.Length);
                HideTooltip();
                CloseItemContextMenu();
                ClearItemDragVisuals();
                damageTrailFraction = -1f;
                peakLockDuration = 0f;
                shownHp = shownMaxHp = shownBarrier = -1;
                lastSeenLivingHp = -1;
                shownInfiniteHp = false;
                shownStatusKind = -1;
                shownStatusFrac = -1f;
                shownComboKind = -1;
                shownComboVal = -1;
                shownGold = shownGrailShards = shownTalentCurrency = -1;
                shownShopZone = null;
                for (int s = 0; s < shownShopStockKey.Length; s++) shownShopStockKey[s] = int.MinValue;
                stashOpen = false;
                shownStashCount = -1;
                shownStashUiSig = int.MinValue;
                shownStashTransferState = -1;
                ResetStashDockShift();
                shownBaseShopHeaderState = -1;
                shownMasterSealCost = shownMasterRefreshCost = -1;
                shownRelicLoadout = null;
                shownRelicCost = shownRelicStatusKind = shownRelicStatusGold = shownRelicStatusCost = -1;
                shownBuyRelicBtnState = -1;
                for (int b = 0; b < shownGrailBoonStates.Length; b++) shownGrailBoonStates[b] = -1;
                shownTalentUnlockable = false;
                shownResTenths = shownResMaxTenths = -1;
                shownSecResTenths = shownSecResMaxTenths = -1;
                shownAgi = shownStr = shownInt = shownSpd = shownMr = shownTurn = -1;
                shownAgiBonus = shownStrBonus = shownIntBonus = -999;
                shownBadgeText = null;
                shownHeroPortrait = null;
                hasShownHeroPortrait = false;
                shownState = "\0";
            }

            if (isInspecting && inspectedVisible)
                hasSeenInspectData = true;
            if (isInspecting && srcHero != null && srcHeroVisible)
            {
                hasSeenInspectHeroData = true;
                for (int i = 0; i < ItemCatalog.MainSlotCount; i++)
                    seenInspectInventory[i] = srcHero.Inventory[i];
                var rId = ItemCatalog.RelicForHero(srcHero.Loadout);
                seenInspectHasRelic = rId != ItemId.None && srcHero.HasItem(rId);
            }

            Unit displayHeroUnit = unit?.Kind == UnitKind.Decoy && unit.Loadout == Loadouts.HeroDecoy
                ? (world?.GetMasterTargetHero(unit) ?? unit)
                : unit;
            string displayLoadout = displayHeroUnit?.Loadout;
            bool displayCorrupted = unit != null && unit.IsCorruptedHero;
            if (displayLoadout != loadout || displayCorrupted != shownCorruptedLayout)
            {
                shownCorruptedLayout = displayCorrupted;
                Build(displayLoadout);
            }

            float now = Time.unscaledTime;
            ResolveLocalIllusionSkillState();

            if (!(isInspecting && inspectedFogged && hasSeenInspectData))
            {
                var portraitUnit = (isInspecting && inspectedFogged) ? null : displayHeroUnit;
                var portraitTex = ResolveDisplayedPortrait(displayLoadout, portraitUnit);
                if (portraitUnit != null && portraitUnit.Kind == UnitKind.Master && heroName != null)
                {
                    var masterLook = HeroVisual.For(portraitUnit, world);
                    string desiredName = masterLook.ShortName ?? masterLook.Name;
                    if (heroName.text != desiredName) heroName.text = desiredName;
                }
                bool portraitDisguised = illusionDisguiseIcon != null && portraitUnit != null && portraitUnit == ownHero;
                bool portraitDisguiseGrace = portraitDisguised && illusionSkillGrace;
                bool portraitDisguiseForbid = portraitDisguised && illusionSkillForbid;
                bool glitchNow = false;
                bool portraitOffsetNow = false;
                if (portraitDisguised)
                {
                    portraitTex = illusionDisguiseIcon;
                    if (portraitDisguiseForbid)
                    {
                        float jx = Mathf.Sin(now * 46f + 0.7f) * 1.45f;
                        float jy = Mathf.Cos(now * 39f + 0.5f) * 1.05f;
                        portrait.style.translate = new Translate(jx, jy);
                        portraitOffsetNow = true;
                    }
                }
                else if (illusionSchizoAmbient && illusionMadness01 >= 0.50f && portraitUnit != null && portraitUnit == ownHero)
                {
                    var glitchTex = HeroVisual.For(portraitUnit)?.GlitchPortraitTexture;
                    if (glitchTex != null)
                    {
                        float tHi = Mathf.Clamp01((illusionMadness01 - 0.50f) / 0.50f);
                        float period = Mathf.Lerp(6.2f, 2.5f, tHi);
                        float phase = now % period;
                        glitchNow = phase < 0.11f || (illusionMadness01 >= 0.80f && phase >= 0.17f && phase < 0.23f);
                        if (glitchNow)
                        {
                            portraitTex = glitchTex;
                            float jx = ((int)(now * 60f) & 1) == 0 ? -2f : 2f;
                            portrait.style.translate = new Translate(jx, 0f);
                            portraitOffsetNow = true;
                        }
                    }
                }
                if (!portraitOffsetNow && portraitGlitchApplied)
                    portrait.style.translate = StyleKeyword.Null;
                portraitGlitchApplied = portraitOffsetNow;
                portrait.EnableInClassList("madness-glitch", glitchNow);
                portrait.EnableInClassList("madness-high", illusionSchizoAmbient && illusionMadness01 >= 0.60f && portraitUnit == ownHero);
                portrait.EnableInClassList("illusion-skill-grace", portraitDisguiseGrace);
                portrait.EnableInClassList("illusion-skill-forbid", portraitDisguiseForbid);
                portrait.style.unityBackgroundImageTintColor = unit != null && unit.IsCorruptedHero
                    ? new StyleColor(new Color(0.55f, 0.14f, 0.22f, 1f))
                    : new StyleColor(StyleKeyword.Null);
                ApplyHeroPortrait(portraitTex);
            }

            if (castToast != null && castToast.style.display == DisplayStyle.Flex && now >= toastUntil)
                castToast.style.display = DisplayStyle.None;

            bool minimalHud = !isInspecting && world != null && unit != null && world.HidesHud(unit);
            ApplyMinimalHud(minimalHud);
            bool isPossessingOther = !isInspecting && ownHero != null && unit != null && unit.PossessedByHeroId == ownHero.Id;
            var rhythmHero = isCommandingInspected
                ? (unit.Kind == UnitKind.Hero ? unit : unit.Kind == UnitKind.Master ? world?.GetHero(unit) : null)
                : (unit != null && (unit.IsCorruptedHero || isPossessingOther) ? unit : ownHero);
            bool simPaused = world != null && world.IsSimulationPaused;
            float rhythmSubTicks = !simPaused && net != null && net.Client != null && !net.Client.UsesLocalTimeline
                ? net.Client.Remote.TicksPastWorld
                : 0f;
            rhythmBar.Sync(rhythmHero, minimalHud, keyOfOwnSlot ??= KeyOfOwnSlot, paused: simPaused, subTicks: rhythmSubTicks);

            bool isMaster = unit != null && unit.Kind == UnitKind.Master;
            bool isCorrupted = unit != null && unit.IsCorruptedHero;
            var heroForStats = isInspecting
                ? (unit.Kind == UnitKind.Master || (unit.Kind == UnitKind.Decoy && unit.Loadout == Loadouts.HeroDecoy) ? world?.GetHero(unit) : unit)
                : (isCorrupted || isPossessingOther ? unit : ownHero);
            bool heroStatsVisible = heroForStats != null
                && (!isEnemyInspect || canPreview
                    || (heroForStats == unit ? inspectedVisible
                        : heroForStats == srcHero ? srcHeroVisible
                        : (world != null && world.IsVisibleTo(heroForStats, ownHero))));
            bool dead = unit != null && (!unit.IsAlive || (isMaster && !inspectedFogged && unit.MasterState == MasterState.Downed));
            var masterTargetHero = isMaster ? (world?.GetMasterTargetHero(unit) ?? heroForStats) : null;
            bool unavailable = unit == null || dead || unit.IsStunned || unit.HasModifierActionBlocker
                || (isMaster && (masterTargetHero == null || !masterTargetHero.IsAlive));
            deck.EnableInClassList("master-mode", isMaster && !isInspecting);
            deck.EnableInClassList("unavailable", !IsReadOnlyInspect && !minimalHud && unavailable);
            deck.EnableInClassList("dead", dead);
            if (!minimalHud)
            {
                if (isInspecting)
                {
                    var accent = isEnemyInspect ? new Color(0.86f, 0.27f, 0.27f, 1f) : new Color(0.28f, 0.72f, 0.92f, 1f);
                    deckFrame?.SetColors(accent, new Color(accent.r, accent.g, accent.b, 0.75f));
                }
                else
                {
                    if (!isMaster && illusionSchizoAmbient && illusionMadness01 >= 0.55f)
                    {
                        float tMad = Mathf.Clamp01((illusionMadness01 - 0.55f) / 0.45f);
                        float pulse = 0.78f + 0.22f * Mathf.Sin(now * Mathf.Lerp(2.4f, 6.2f, tMad));
                        var edge = Color.Lerp(HudTheme.FrameEdge, HudTheme.Crimson, tMad * 0.72f * pulse);
                        var acc = Color.Lerp(HudTheme.Gold, HudTheme.Crimson, tMad * 0.85f * pulse);
                        deckFrame?.SetColors(edge, acc);
                    }
                    else if (isPossessingOther)
                    {
                        deckFrame?.SetColors(
                            new Color(0.68f, 0.14f, 0.88f, 1f),
                            new Color(0.95f, 0.22f, 0.42f, 0.88f));
                    }
                    else if (isCorrupted)
                    {
                        deckFrame?.SetColors(
                            new Color(0.84f, 0.08f, 0.24f, 1f),
                            new Color(1.00f, 0.20f, 0.36f, 0.85f));
                    }
                    else
                    {
                        deckFrame?.SetColors(
                            isMaster ? HudTheme.Crimson : HudTheme.FrameEdge,
                            isMaster ? new Color(HudTheme.Crimson.r, HudTheme.Crimson.g, HudTheme.Crimson.b, 0.7f) : HudTheme.Gold);
                    }
                }

                if (portraitBadge != null)
                {
                    var relicUnit = heroForStats;
                    var relicId = relicUnit != null ? ItemCatalog.RelicForHero(relicUnit.Loadout) : ItemId.None;
                    bool hasRelic = !isCorrupted && relicId != ItemId.None && relicUnit != null
                        && (restrictEnemyItems && !heroStatsVisible ? seenInspectHasRelic : relicUnit.HasItem(relicId));
                    string badge = isPossessingOther ? "ИЛЛ"
                        : isCorrupted ? "ИСК"
                        : isMaster ? "М"
                        : unit != null && unit.Kind == UnitKind.Ward ? "В"
                        : hasRelic ? "★"
                        : isInspecting ? (isEnemyInspect ? "ВР" : "С") : "1";
                    if (badge != shownBadgeText)
                    {
                        shownBadgeText = badge;
                        portraitBadge.text = badge;
                    }
                }

                UpdateHealthAndStatus(unit);
                if (!inspectedFogged) UpdateStats(unit, heroStatsVisible ? heroForStats : null);
                else if (!hasSeenInspectData) UpdateStats(null, null);
                if (inspectedFogged)
                {
                    resourceTrack.style.display = DisplayStyle.None;
                    SetDisplay(madnessBar, DisplayStyle.None);
                    if (hoveredMadnessBar) HideTooltip();
                    shownResTenths = -1;
                    shownResAuxTenths = -1;
                    if (secondaryResourceTrack != null) secondaryResourceTrack.style.display = DisplayStyle.None;
                    SetDisplay(bloodlustBar, DisplayStyle.None);
                    if (hoveredBloodlustBar) HideTooltip();
                    shownSecResTenths = -1;
                    shownSecResAuxTenths = -1;
                    ClearBuffBar();
                }
                else
                {
                    UpdateResourceBar(world, unit);
                    UpdateBuffBar(world, unit, hideWardTimer: isEnemyInspect);
                }
                var econHero = isInspecting
                    ? (unit.Kind == UnitKind.Hero ? unit : unit.Kind == UnitKind.Master ? world?.GetHero(unit) : null)
                    : (isPossessingOther ? unit : ownHero);
                UpdateMasterCard(
                    world,
                    isCommandingInspected ? econHero : ownHero,
                    isCommandingInspected
                        ? unit
                        : isInspecting ? (playerInput != null && playerInput.ControllingMaster ? world?.GetMaster(ownHero) : ownHero) : unit);
                UpdateEconomy(world, econHero, readOnly: IsReadOnlyInspect || isPossessingOther || (triadArenaActive && triadHudRole != TriadRole.Head), showItemKeycaps: isPossessingOther);
                bool fpModeHud = hudRoot != null && hudRoot.ClassListContains("fp-mode-hud");
                if (fpModeHud != shownFpModeHud)
                {
                    healthBar?.SetVertical(false);
                    resourceBar?.SetVertical(false);
                    secondaryResourceBar?.SetVertical(false);
                    masterHpBar?.SetVertical(false);
                    masterSealPips?.SetVertical(false);
                    shownResCompact = -1;
                    shownSecResCompact = -1;
                    ResetTooltipPosition();
                }
                if (fpModeHud)
                {
                    ResetStashDockShift();
                    if (stashToggleArrow != null)
                    {
                        bool stashShown = stashPanel != null && stashPanel.style.display == DisplayStyle.Flex;
                        SetLabelText(stashToggleArrow, stashShown ? "›" : "‹");
                    }
                }
                else if (shownFpModeHud && stashToggleArrow != null)
                {
                    bool stashShown = stashPanel != null && stashPanel.style.display == DisplayStyle.Flex;
                    SetLabelText(stashToggleArrow, stashShown ? "‹" : "›");
                }
                shownFpModeHud = fpModeHud;
            }

            SyncDisorientKeyLabels();

            for (int i = 0; i < slots.Count; i++) UpdateSlot(slots[i], now);
            if (comboSlot != null || IsTriadRepairBookBannerActive) UpdateComboBanner(comboSlot, now);

            if (suppressTooltip || unit == null || world == null)
            {
                if (HasHoveredTooltip) HideTooltip();
                if (suppressTooltip) CloseItemContextMenu();
            }
            else if (HasHoveredTooltip && tooltip.style.display == DisplayStyle.Flex && now >= nextTooltipRefresh)
            {
                nextTooltipRefresh = now + 0.1f;
                if (hoveredTriadRepairBanner)
                {
                    if (!IsTriadRepairBookBannerActive) HideTooltip();
                    else
                    {
                        RefreshTriadRepairBookTooltipContent();
                        PositionTooltipAbove(comboBanner, isRefresh: true);
                    }
                }
                else if (hoveredSlot != null)
                {
                    var anchor = hoveredSlot == comboSlot ? comboBanner : hoveredSlot.Root;
                    RefreshSlotTooltipContent(hoveredSlot);
                    PositionTooltipAbove(anchor, isRefresh: true);
                }
                else if (hoveredMasterSlot != null)
                {
                    RefreshMasterSlotTooltipContent(hoveredMasterSlot);
                    PositionTooltipAbove(hoveredMasterSlot.Root, isRefresh: true);
                }
                else if (hoveredBuff != null)
                {
                    RefreshBuffTooltipContent(hoveredBuff.Info);
                    PositionTooltipAbove(hoveredBuff.Root, isRefresh: true);
                }
                else if (hoveredItemSlot >= 0)
                {
                    RefreshItemTooltipContent(hoveredItemSlot);
                    if (hoveredItemSlot >= 0) PositionTooltipAbove(itemSlotViews[hoveredItemSlot].Root, isRefresh: true);
                }
                else if (hoveredGrailBoon > 0)
                {
                    RefreshGrailTooltipContent(hoveredGrailBoon);
                    PositionTooltipAbove(grailBoonCards[hoveredGrailBoon - 1], isRefresh: true);
                }
                else if (hoveredRelicOffer)
                {
                    RefreshRelicOfferTooltipContent();
                    PositionTooltipAbove(hoveredRelicOfferAnchor ?? relicOffer, isRefresh: true);
                }
                else if (hoveredShopItem != ItemId.None)
                {
                    RefreshShopItemTooltipContent(hoveredShopItem);
                    PositionTooltipAbove(hoveredShopAnchor, isRefresh: true);
                }
                else if (hoveredMasterService)
                {
                    RefreshMasterServiceTooltipContent(hoveredMasterServiceIsRefresh);
                    PositionTooltipAbove(hoveredMasterServiceAnchor, isRefresh: true);
                }
                else if (hoveredBloodlustBar)
                {
                    RefreshBloodlustTooltipContent();
                    if (hoveredBloodlustBar) PositionTooltipAbove(bloodlustBar, isRefresh: true);
                }
                else if (hoveredMadnessBar)
                {
                    RefreshMadnessTooltipContent();
                    if (hoveredMadnessBar) PositionTooltipAbove(madnessBar, isRefresh: true);
                }
            }
        }

        void ApplyMinimalHud(bool minimal)
        {
            if (minimal == shownMinimalHud) return;
            shownMinimalHud = minimal;
            if (minimal)
            {
                ClosePopovers();
                ResetStashDockShift();
                HideTooltip();
                ClearItemDragVisuals();
                if (statusBar != null) statusBar.style.display = DisplayStyle.None;
                if (resourceTrack != null) resourceTrack.style.display = DisplayStyle.None;
                SetDisplay(madnessBar, DisplayStyle.None);
                madnessBar.ResetVisualState();
                shownResTenths = -1;
                shownResAuxTenths = -1;
                if (secondaryResourceTrack != null) secondaryResourceTrack.style.display = DisplayStyle.None;
                SetDisplay(bloodlustBar, DisplayStyle.None);
                bloodlustBar.ResetVisualState();
                shownSecResTenths = -1;
                shownSecResAuxTenths = -1;
                if (masterCard != null) masterCard.style.display = DisplayStyle.None;
            }
            deck?.EnableInClassList("minimal-hud", minimal);
            var pick = minimal ? PickingMode.Ignore : PickingMode.Position;
            if (deck != null) deck.pickingMode = pick;
            if (centerColumn != null) centerColumn.pickingMode = pick;
            if (abilities != null) abilities.pickingMode = pick;
            if (healthTrack != null) healthTrack.pickingMode = pick;
            if (resourceTrack != null) resourceTrack.pickingMode = pick;
            if (secondaryResourceTrack != null) secondaryResourceTrack.pickingMode = pick;
            var chrome = minimal ? DisplayStyle.None : DisplayStyle.Flex;
            if (deckFrame != null) deckFrame.style.display = chrome;
            if (portraitCol != null) portraitCol.style.display = chrome;
            if (statsCol != null) statsCol.style.display = chrome;
            if (healthTrack != null) healthTrack.style.display = chrome;
            if (buffBar != null) buffBar.style.display = chrome;
            if (bottomRight != null) bottomRight.style.display = chrome;
        }

        void UpdateHealthAndStatus(Unit unit)
        {
            if (inspectedFogged)
            {
                if (!hasSeenInspectData)
                {
                    shownHp = shownMaxHp = shownBarrier = -1;
                    shownInfiniteHp = false;
                    healthLabel.text = "В ТУМАНЕ";
                    healthBar.SetFill(0f, 0f);
                }
                else if (lastSeenLivingHp >= 0 && shownMaxHp > 0)
                {
                    // Allow an illusion to start or expire while inspecting a hero who left sight.
                    bool healthFake = Perception.Find(ownHero, PerceptionEffect.Health) != null;
                    int hp = Mathf.CeilToInt(HudPerception.Health(world, ownHero, unit, shownMaxHp, lastSeenLivingHp));
                    int barrier = healthFake ? 0 : shownBarrier;
                    if (hp != shownHp || barrier != shownBarrier)
                    {
                        shownHp = hp;
                        shownBarrier = barrier;
                        healthLabel.text = LivingHpText(hp, shownMaxHp, barrier, shownInfiniteHp);
                        damageTrailFraction = Mathf.Clamp01((float)hp / shownMaxHp);
                        healthBar.SetColor(damageTrailFraction <= 0.3f ? HudTheme.LowHealthFill : HudTheme.HealthFill);
                        healthBar.SetFill(damageTrailFraction, damageTrailFraction, 0f, Mathf.Clamp01((float)barrier / shownMaxHp));
                    }
                }
                if (shownState != "В ТУМАНЕ")
                {
                    shownState = "В ТУМАНЕ";
                    stateLabel.text = "В ТУМАНЕ";
                    stateLabel.style.display = DisplayStyle.Flex;
                }
                stateLabel.EnableInClassList("state-danger", false);
                stateLabel.EnableInClassList("state-buff", false);
                peakLockDuration = 0f;
                shownStatusKind = 0;
                shownStatusTenths = -1;
                shownStatusFrac = -1f;
                SetDisplay(statusBar, DisplayStyle.None);
                return;
            }

            bool hideEnemyHp = IsReadOnlyInspect && ownHero != null && unit != null
                && unit.IsHostile(ownHero) && unit.HidesHealthFromEnemies;
            if (hideEnemyHp)
            {
                lastSeenLivingHp = -1;
                shownHp = shownMaxHp = shownBarrier = -1;
                shownInfiniteHp = false;
                healthLabel.text = "?";
                healthBar.SetHealthTicks(0f);
                healthBar.SetColor(HudTheme.MysteryHealthFill, literal: true);
                healthBar.SetFill(1f, 0f);
            }
            else
            {
                bool healthFake = Perception.Find(ownHero, PerceptionEffect.Health) != null;
                var hpPool = world != null && unit != null ? world.HealthPoolUnit(unit) : unit;
                float maxF = hpPool != null ? hpPool.MaxHealth : 0f;
                int hp = Mathf.CeilToInt(HudPerception.Health(world, ownHero, unit, maxF));
                lastSeenLivingHp = unit != null && unit.IsAlive && !(unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Downed)
                    ? Mathf.CeilToInt(unit.Health) : -1;
                int max = Mathf.CeilToInt(maxF);
                bool infiniteHp = world != null && hpPool != null && world.Dummy.IsInfiniteHpTarget(world, hpPool);
                float barrierVal = healthFake || hpPool == null ? 0f : hpPool.Barrier;
                float deferredVal = healthFake || hpPool == null ? 0f : hpPool.DeferredDamage;
                float poisonedVal = healthFake || hpPool == null ? 0f : hpPool.PoisonedHealth;
                int barrier = Mathf.CeilToInt(barrierVal);
                float hpFraction = maxF > 0f ? Mathf.Clamp01((float)hp / maxF) : 0f;
                float barrierFraction = maxF > 0f ? Mathf.Clamp01(barrierVal / maxF) : 0f;
                float deferredFraction = maxF > 0f ? Mathf.Clamp01(deferredVal / maxF) : 0f;
                float poisonedFraction = maxF > 0f ? Mathf.Clamp01(poisonedVal / maxF) : 0f;

                if (hp != shownHp || max != shownMaxHp || barrier != shownBarrier || infiniteHp != shownInfiniteHp)
                {
                    if (shownMaxHp != max) healthBar.SetHealthTicks(max);
                    shownHp = hp;
                    shownMaxHp = max;
                    shownBarrier = barrier;
                    shownInfiniteHp = infiniteHp;
                    healthLabel.text = unit == null ? "ОЖИДАНИЕ ГЕРОЯ" : deadText(unit, hp, max, barrier, infiniteHp);
                    healthBar.SetColor(max > 0 && hpFraction <= 0.3f ? HudTheme.LowHealthFill : HudTheme.HealthFill);
                }

                bool fakeToggled = healthFake != shownHealthFake;
                shownHealthFake = healthFake;
                if (unit == null || fakeToggled || damageTrailFraction < 0f || hpFraction >= damageTrailFraction)
                    damageTrailFraction = hpFraction;
                else if (world == null || !world.IsSimulationPaused)
                    damageTrailFraction = Mathf.MoveTowards(damageTrailFraction, hpFraction, Time.unscaledDeltaTime * 0.65f);

                healthBar.SetFill(hpFraction, damageTrailFraction, 0f, barrierFraction, deferredFraction, poisonedFraction);
            }

            var s = StateBadge(unit, out bool danger, out bool buffed);
            if (s != shownState)
            {
                shownState = s;
                stateLabel.text = s ?? "";
                stateLabel.style.display = string.IsNullOrEmpty(s) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            stateLabel.EnableInClassList("state-danger", danger);
            stateLabel.EnableInClassList("state-buff", buffed);

            float stunRem = unit != null ? unit.MaxStunRemaining : 0f;
            float lockRem = unit != null ? unit.LockRemaining : 0f;
            if (stunRem > 0.02f)
            {
                if (stunRem > peakLockDuration || peakLockDuration <= 0f) peakLockDuration = stunRem;
                SetDisplay(statusBar, DisplayStyle.Flex);
                statusBar.EnableInClassList("lock-kind", false);
                float frac = Mathf.Clamp01(stunRem / peakLockDuration);
                if (Mathf.Abs(frac - shownStatusFrac) > 0.002f)
                {
                    shownStatusFrac = frac;
                    statusFill.style.scale = new Scale(new Vector3(frac, 1f, 1f));
                }
                int t10 = Mathf.Max(0, Mathf.CeilToInt(stunRem * 10f));
                if (shownStatusKind != 1 || shownStatusTenths != t10)
                {
                    shownStatusKind = 1;
                    shownStatusTenths = t10;
                    statusLabel.text = $"ОГЛУШЕНИЕ  {FormatTenths(stunRem)} с";
                }
            }
            else if (lockRem > 0.16f)
            {
                if (lockRem > peakLockDuration || peakLockDuration <= 0f) peakLockDuration = lockRem;
                SetDisplay(statusBar, DisplayStyle.Flex);
                statusBar.EnableInClassList("lock-kind", true);
                float frac = Mathf.Clamp01(lockRem / peakLockDuration);
                if (Mathf.Abs(frac - shownStatusFrac) > 0.002f)
                {
                    shownStatusFrac = frac;
                    statusFill.style.scale = new Scale(new Vector3(frac, 1f, 1f));
                }
                int t10 = Mathf.Max(0, Mathf.CeilToInt(lockRem * 10f));
                if (shownStatusKind != 2 || shownStatusTenths != t10)
                {
                    shownStatusKind = 2;
                    shownStatusTenths = t10;
                    statusLabel.text = $"ВОССТАНОВЛЕНИЕ  {FormatTenths(lockRem)} с";
                }
            }
            else
            {
                peakLockDuration = 0f;
                shownStatusKind = 0;
                shownStatusTenths = -1;
                shownStatusFrac = -1f;
                SetDisplay(statusBar, DisplayStyle.None);
            }

            static string deadText(Unit u, int h, int m, int b, bool inf) =>
                u.Kind == UnitKind.Master && u.MasterState == MasterState.Downed
                    ? (MasterCore.IsPermanentlyDead(u) ? $"УБИТ  (0 / {m})" : $"ПОВЕРЖЕН  (1 / {m})")
                : u.IsAlive ? LivingHpText(h, m, b, inf) : $"ПОГИБ  (0 / {m})";

            static string LivingHpText(int h, int m, int b, bool inf) =>
                b > 0 ? (inf ? $"{h} (+{b}) / {m}  ∞" : $"{h} (+{b}) / {m}")
                    : (inf ? $"{h} / {m}  ∞" : $"{h} / {m}");
        }

        void UpdateStats(Unit unit, Unit heroRef)
        {
            if (unit == null)
            {
                if (shownAgi != -2)
                {
                    shownAgi = shownStr = shownInt = shownSpd = shownMr = shownTurn = -2;
                    shownAgiBonus = shownStrBonus = shownIntBonus = -999;
                    statAgi.text = statStr.text = statInt.text = statSpd.text = statMr.text = statTurn.text = "—";
                    statAgi.EnableInClassList("buffed", false);
                    statStr.EnableInClassList("buffed", false);
                    statInt.EnableInClassList("buffed", false);
                    statSpd.EnableInClassList("buffed", false);
                    statSpd.EnableInClassList("debuffed", false);
                    statTurn.EnableInClassList("debuffed", false);
                }
                return;
            }

            var attrUnit = unit.Kind == UnitKind.Master ? heroRef : unit;
            if (attrUnit == null)
            {
                if (shownAgi != -3)
                {
                    shownAgi = shownStr = shownInt = -3;
                    shownAgiBonus = shownStrBonus = shownIntBonus = -999;
                    statAgi.text = statStr.text = statInt.text = "—";
                    statAgi.EnableInClassList("buffed", false);
                    statStr.EnableInClassList("buffed", false);
                    statInt.EnableInClassList("buffed", false);
                }
            }
            else
            {
                int baseAgi = Mathf.RoundToInt(attrUnit.BaseAgility);
                int totalAgi = Mathf.RoundToInt(attrUnit.Agility);
                int bonusAgi = totalAgi - baseAgi;
                if (totalAgi != shownAgi || bonusAgi != shownAgiBonus)
                {
                    shownAgi = totalAgi;
                    shownAgiBonus = bonusAgi;
                    statAgi.text = totalAgi.ToString();
                    statAgi.EnableInClassList("buffed", bonusAgi > 0);
                    statAgi.EnableInClassList("debuffed", bonusAgi < 0);
                }

                int baseStr = Mathf.RoundToInt(attrUnit.BaseStrength);
                int totalStr = Mathf.RoundToInt(attrUnit.Strength);
                int bonusStr = totalStr - baseStr;
                if (totalStr != shownStr || bonusStr != shownStrBonus)
                {
                    shownStr = totalStr;
                    shownStrBonus = bonusStr;
                    statStr.text = totalStr.ToString();
                    statStr.EnableInClassList("buffed", bonusStr > 0);
                    statStr.EnableInClassList("debuffed", bonusStr < 0);
                }

                int baseIntel = Mathf.RoundToInt(attrUnit.BaseIntelligence);
                int totalIntel = Mathf.RoundToInt(attrUnit.Intelligence);
                int bonusIntel = totalIntel - baseIntel;
                if (totalIntel != shownInt || bonusIntel != shownIntBonus)
                {
                    shownInt = totalIntel;
                    shownIntBonus = bonusIntel;
                    statInt.text = totalIntel.ToString();
                    statInt.EnableInClassList("buffed", bonusIntel > 0);
                    statInt.EnableInClassList("debuffed", bonusIntel < 0);
                }
            }

            int spd = Mathf.RoundToInt(unit.CurrentMoveSpeed);
            int baseSpd = Mathf.RoundToInt(unit.MoveSpeed);
            if (spd != shownSpd)
            {
                shownSpd = spd;
                statSpd.text = spd.ToString();
                statSpd.EnableInClassList("buffed", spd > baseSpd + 1);
                statSpd.EnableInClassList("debuffed", spd < baseSpd - 1);
            }

            int mr = Mathf.RoundToInt(unit.MagicResistance * 100f);
            if (mr != shownMr) { shownMr = mr; statMr.text = $"{mr}%"; }

            int turn = Mathf.RoundToInt(unit.CurrentTurnRate * 100f);
            int baseTurn = Mathf.RoundToInt(unit.TurnRate * 100f);
            if (turn != shownTurn)
            {
                shownTurn = turn;
                statTurn.text = $"{unit.CurrentTurnRate:0.##}";
                statTurn.EnableInClassList("debuffed", turn < baseTurn - 1);
            }
        }

        internal void NotifyLocalRhythmPress(int unitId, in RhythmScaleState state, Ability matchedSlot, bool inZone, float holdSeconds) =>
            rhythmBar?.NotifyLocalPress(unitId, in state, matchedSlot, inZone, holdSeconds);
    }
}
