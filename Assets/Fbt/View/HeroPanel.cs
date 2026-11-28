using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// MOBA bottom deck for the local hero: square portrait + 6-stat grid, regular ability row, dedicated
    /// combo banner, full-width HP bar with delayed damage trail + 250-HP ticks, universal resource/charge
    /// bar with threshold ticks, circular buff/debuff row, and structured anchored tooltips.
    /// </summary>
    public sealed class HeroPanel
    {
        sealed class Slot
        {
            public VisualElement Root, Image, AltPip;
            public AbilityProgress Progress;
            public Label Cooldown, Keycap, Counter, QueueBadge;
            public int SlotIndex;
            public int AbilityIndex;
            public string Key;
            public Texture2D ShownIcon;
            public string ShownCooldown, ShownCounter, ShownQueue;
            public float RejectUntil;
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
            public byte ShownCharges;
            public string ShownCd;
        }

        static readonly string[] LvlClasses = { "lvl-1", "lvl-2", "lvl-3", "lvl-4", "lvl-5", "lvl-6" };

        readonly PlayerInput playerInput;
        readonly GameNet net;
        readonly VisualElement hudRoot, deck, abilities, buffBar, portrait;
        readonly VisualElement statusBar, statusFill;
        readonly VisualElement healthDamageFill, healthFill;
        readonly BarTicks healthTicks, resourceTicks;
        readonly VisualElement resourceTrack, resourceReserveFill, resourceFill;
        readonly VisualElement comboBanner, comboArt, comboCurtain;
        readonly VisualElement masterCard, masterCardArt, masterCardHp;
        readonly VisualElement economyCard, stashPanel, holyGrailBoard, relicShopPanel, relicOffer, relicOfferIcon;
        readonly VisualElement[] grailBoonCards = new VisualElement[RoundState.GrailBoonCount];
        readonly Label[] grailBoonStates = new Label[RoundState.GrailBoonCount];
        readonly ItemSlotView[] itemSlotViews = new ItemSlotView[ItemCatalog.TotalSlotCount];
        readonly Button stashTransferBtn, shopToggleBtn, grailToggleBtn, buyRelicBtn;
        readonly Label goldLabel, shopZoneLabel, grailShardsLabel, relicOfferTitle, relicOfferCost, relicOfferStatus;
        readonly VisualElement tooltip, tooltipMeta;
        readonly Label heroName, stateLabel, statusLabel, healthLabel, resourceLabel, castToast;
        readonly Label masterCardKey, masterCardState, masterCardName, masterCardSeals;
        readonly Label statAgi, statStr, statInt, statSpd, statMr, statTurn;
        readonly Label comboKeycap, comboTitle, comboStatus;
        readonly Label tooltipTitle, tooltipLvl, tooltipKey, tooltipType, tooltipCast, tooltipCd, tooltipBody;

        readonly List<Slot> slots = new List<Slot>();
        readonly List<BuffView> buffViews = new List<BuffView>();
        readonly List<HudBuffInfo> buffBuffer = new List<HudBuffInfo>(12);

        Slot comboSlot;
        Slot hoveredSlot;
        BuffView hoveredBuff;
        int hoveredItemSlot = -1;
        int hoveredGrailBoon;
        bool hoveredRelicOffer;
        int selectedSwapSlot = -1;
        bool shopOpen, grailOpen;
        int shownGold = -1, shownGrailShards = -1;
        string shownShopZone, shownRelicLoadout;

        string loadout;
        Simulation world;
        Unit ownHero;
        Unit unit;

        int shownHp = -1, shownMaxHp = -1;
        float damageTrailFraction = 1f;
        float peakLockDuration;
        int shownAgi = -1, shownAgiBonus = -999, shownStr = -1, shownStrBonus = -999, shownInt = -1, shownIntBonus = -999, shownSpd = -1, shownMr = -1, shownTurn = -1;
        int shownResTenths = -1, shownResMaxTenths = -1;
        ResourceBarStyle shownResStyle;
        string shownState;
        Texture2D shownCardPortrait;
        string shownCardName, shownCardState, shownCardSeals;
        float toastUntil;
        float nextTooltipRefresh;

        public HeroPanel(VisualElement root, PlayerInput playerInput = null, GameNet net = null)
        {
            this.playerInput = playerInput;
            this.net = net;
            hudRoot = root.Q("hud-root") ?? root;
            deck = root.Q("deck");
            abilities = root.Q(className: "abilities");
            buffBar = root.Q("buff-bar");
            portrait = root.Q("portrait-frame") ?? root.Q(className: "portrait");

            heroName = root.Q<Label>("hero-name");
            stateLabel = root.Q<Label>("hero-state");
            castToast = root.Q<Label>("cast-toast");

            statAgi = root.Q<Label>("stat-agi");
            statStr = root.Q<Label>("stat-str");
            statInt = root.Q<Label>("stat-int");
            statSpd = root.Q<Label>("stat-spd");
            statMr = root.Q<Label>("stat-mr");
            statTurn = root.Q<Label>("stat-turn");

            statusBar = root.Q("status-bar");
            statusFill = root.Q("status-fill");
            statusLabel = root.Q<Label>("status-label");

            healthDamageFill = root.Q("health-damage-fill");
            healthFill = root.Q("health-fill");
            healthLabel = root.Q<Label>("health");
            healthTicks = new BarTicks();
            root.Q("health-ticks")?.Add(healthTicks);

            resourceTrack = root.Q("resource-bar");
            resourceReserveFill = root.Q("resource-reserve-fill");
            resourceFill = root.Q("resource-fill");
            resourceLabel = root.Q<Label>("resource-label");
            resourceTicks = new BarTicks();
            root.Q("resource-ticks")?.Add(resourceTicks);

            comboBanner = root.Q("combo-banner");
            comboArt = root.Q("combo-art");
            comboCurtain = root.Q("combo-curtain");
            comboKeycap = root.Q<Label>("combo-keycap");
            comboTitle = root.Q<Label>("combo-title");
            comboStatus = root.Q<Label>("combo-status");
            if (comboBanner != null)
            {
                comboBanner.focusable = true;
                comboBanner.tabIndex = 0;
                comboBanner.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0 || comboSlot == null) return;
                    e.StopPropagation();
                    this.playerInput?.ClickHudSlot(comboSlot.SlotIndex);
                });
                comboBanner.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (comboSlot == null) return;
                    if (this.playerInput != null) this.playerInput.HoveredSlot = comboSlot.SlotIndex;
                    OpenSlotTooltip(comboSlot, comboBanner);
                });
                comboBanner.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (comboSlot != null && this.playerInput != null && this.playerInput.HoveredSlot == comboSlot.SlotIndex)
                        this.playerInput.HoveredSlot = -1;
                    if (hoveredSlot == comboSlot) HideTooltip();
                });
                comboBanner.RegisterCallback<FocusInEvent>(_ => { if (comboSlot != null) OpenSlotTooltip(comboSlot, comboBanner); });
                comboBanner.RegisterCallback<FocusOutEvent>(_ => { if (hoveredSlot == comboSlot) HideTooltip(); });
            }

            tooltip = root.Q("ability-tooltip");
            tooltipTitle = root.Q<Label>("tooltip-title");
            tooltipLvl = root.Q<Label>("tooltip-lvl");
            tooltipKey = root.Q<Label>("tooltip-key");
            tooltipMeta = root.Q("tooltip-meta");
            tooltipType = root.Q<Label>("tooltip-type");
            tooltipCast = root.Q<Label>("tooltip-cast");
            tooltipCd = root.Q<Label>("tooltip-cd");
            tooltipBody = root.Q<Label>("tooltip-body");

            masterCard = root.Q("master-card");
            masterCardArt = root.Q("master-card-art");
            masterCardHp = root.Q("master-card-hp");
            masterCardKey = root.Q<Label>("master-card-key");
            masterCardState = root.Q<Label>("master-card-state");
            masterCardName = root.Q<Label>("master-card-name");
            masterCardSeals = root.Q<Label>("master-card-seals");
            if (masterCard != null)
            {
                masterCard.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    e.StopPropagation();
                    this.playerInput?.ToggleMasterControl();
                });
            }

            economyCard = root.Q("economy-card");
            goldLabel = root.Q<Label>("gold-label");
            shopZoneLabel = root.Q<Label>("shop-zone-label");
            stashPanel = root.Q("stash-panel");
            stashTransferBtn = root.Q<Button>("stash-transfer-btn");
            if (stashTransferBtn != null)
            {
                stashTransferBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    this.net?.RequestTransferStash();
                };
            }
            shopToggleBtn = root.Q<Button>("shop-toggle-btn");
            if (shopToggleBtn != null)
            {
                shopToggleBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    shopOpen = !shopOpen;
                    if (shopOpen) grailOpen = false;
                    HideTooltip();
                };
            }
            grailToggleBtn = root.Q<Button>("grail-toggle-btn");
            if (grailToggleBtn != null)
            {
                grailToggleBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    grailOpen = !grailOpen;
                    if (grailOpen) shopOpen = false;
                    HideTooltip();
                };
            }

            var invGrid = root.Q("inventory-grid");
            var stashGrid = root.Q("stash-grid");
            for (int i = 0; i < ItemCatalog.TotalSlotCount; i++)
            {
                var view = CreateItemSlotView(i);
                itemSlotViews[i] = view;
                if (i < ItemCatalog.MainSlotCount) invGrid?.Add(view.Root);
                else stashGrid?.Add(view.Root);
            }

            holyGrailBoard = root.Q("holy-grail-board");
            grailShardsLabel = root.Q<Label>("grail-shards-label");
            var grailClose = root.Q<Button>("grail-close-btn");
            if (grailClose != null) grailClose.clicked += () => { GameAudioManager.PlayUiClick(); grailOpen = false; HideTooltip(); };
            for (int b = 1; b <= RoundState.GrailBoonCount; b++)
            {
                int boon = b;
                var card = root.Q($"grail-boon-{b}");
                var iconEl = root.Q($"grail-boon-{b}-icon");
                var stateLbl = root.Q<Label>($"grail-boon-{b}-state");
                grailBoonCards[b - 1] = card;
                grailBoonStates[b - 1] = stateLbl;
                if (iconEl != null)
                {
                    var tex = ItemVisual.GrailBoonIcon(b);
                    if (tex != null) iconEl.style.backgroundImage = new StyleBackground(tex);
                }
                if (card != null)
                {
                    card.RegisterCallback<PointerDownEvent>(e =>
                    {
                        if (e.button != 0) return;
                        e.StopPropagation();
                        GameAudioManager.PlayUiClick();
                        this.net?.RequestSpendGrailBoon(boon);
                    });
                    card.RegisterCallback<PointerEnterEvent>(_ => OpenGrailTooltip(boon, card));
                    card.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredGrailBoon == boon) HideTooltip(); });
                }
            }

            relicShopPanel = root.Q("relic-shop-panel");
            relicOffer = root.Q("relic-offer");
            relicOfferIcon = root.Q("relic-offer-icon");
            relicOfferTitle = root.Q<Label>("relic-offer-title");
            relicOfferCost = root.Q<Label>("relic-offer-cost");
            relicOfferStatus = root.Q<Label>("relic-offer-status");
            var shopClose = root.Q<Button>("shop-close-btn");
            if (shopClose != null) shopClose.clicked += () => { GameAudioManager.PlayUiClick(); shopOpen = false; HideTooltip(); };
            buyRelicBtn = root.Q<Button>("buy-relic-btn");
            if (buyRelicBtn != null)
            {
                buyRelicBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    this.net?.RequestBuyRelic();
                };
            }
            if (relicOffer != null)
            {
                relicOffer.RegisterCallback<PointerEnterEvent>(_ => OpenRelicOfferTooltip(relicOffer));
                relicOffer.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredRelicOffer) HideTooltip(); });
            }

            RefreshKeyLabels();
        }

        public bool ClosePopovers()
        {
            if (!shopOpen && !grailOpen) return false;
            shopOpen = false;
            grailOpen = false;
            selectedSwapSlot = -1;
            HideTooltip();
            return true;
        }

        public void HideTooltip()
        {
            hoveredSlot = null;
            hoveredBuff = null;
            hoveredItemSlot = -1;
            hoveredGrailBoon = 0;
            hoveredRelicOffer = false;
            if (tooltip != null) tooltip.style.display = DisplayStyle.None;
        }

        public void NotifySlotRejected(int slotIndex, string reason)
        {
            float now = Time.unscaledTime;
            if (comboSlot != null && comboSlot.SlotIndex == slotIndex)
                comboSlot.RejectUntil = now + 0.25f;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].SlotIndex == slotIndex)
                    slots[i].RejectUntil = now + 0.25f;

            if (castToast != null && !string.IsNullOrEmpty(reason))
            {
                castToast.text = reason;
                castToast.style.display = DisplayStyle.Flex;
                toastUntil = now + 0.9f;
            }
        }

        public void Update(Simulation world, Unit ownHero, Unit unit, bool suppressTooltip = false)
        {
            this.world = world;
            this.ownHero = ownHero;
            this.unit = unit;
            if (unit?.Loadout != loadout) Build(unit?.Loadout);

            float now = Time.unscaledTime;
            if (castToast != null && castToast.style.display == DisplayStyle.Flex && now >= toastUntil)
                castToast.style.display = DisplayStyle.None;

            bool isMaster = unit != null && unit.Kind == UnitKind.Master;
            bool dead = unit != null && (!unit.IsAlive || (isMaster && unit.MasterState == MasterState.Downed));
            bool unavailable = unit == null || dead || unit.IsStunned || (isMaster && (ownHero == null || !ownHero.IsAlive));
            deck.EnableInClassList("master-mode", isMaster);
            deck.EnableInClassList("unavailable", unavailable);
            deck.EnableInClassList("dead", dead);

            UpdateHealthAndStatus(unit);
            UpdateStats(unit, ownHero);
            UpdateResourceBar(world, unit);
            UpdateBuffBar(world, unit);
            UpdateMasterCard(world, ownHero, unit);
            UpdateEconomy(world, ownHero);

            for (int i = 0; i < slots.Count; i++) UpdateSlot(slots[i], now);
            if (comboSlot != null) UpdateComboBanner(comboSlot, now);

            if (suppressTooltip || unit == null || world == null)
            {
                if (tooltip.style.display == DisplayStyle.Flex) HideTooltip();
            }
            else if (tooltip.style.display == DisplayStyle.Flex && now >= nextTooltipRefresh)
            {
                nextTooltipRefresh = now + 0.1f;
                if (hoveredSlot != null)
                {
                    var anchor = hoveredSlot == comboSlot ? comboBanner : hoveredSlot.Root;
                    RefreshSlotTooltipContent(hoveredSlot);
                    PositionTooltipAbove(anchor);
                }
                else if (hoveredBuff != null)
                {
                    RefreshBuffTooltipContent(hoveredBuff.Info);
                    PositionTooltipAbove(hoveredBuff.Root);
                }
                else if (hoveredItemSlot >= 0)
                {
                    RefreshItemTooltipContent(hoveredItemSlot);
                    PositionTooltipAbove(itemSlotViews[hoveredItemSlot].Root);
                }
                else if (hoveredGrailBoon > 0)
                {
                    RefreshGrailTooltipContent(hoveredGrailBoon);
                    PositionTooltipAbove(grailBoonCards[hoveredGrailBoon - 1]);
                }
                else if (hoveredRelicOffer)
                {
                    RefreshRelicOfferTooltipContent();
                    PositionTooltipAbove(relicOffer);
                }
            }
        }

        void UpdateHealthAndStatus(Unit unit)
        {
            int hp = unit != null ? Mathf.CeilToInt(unit.Health) : 0;
            int max = unit != null ? Mathf.CeilToInt(unit.MaxHealth) : 0;
            float hpFraction = max > 0 ? Mathf.Clamp01((float)hp / max) : 0f;

            if (hp != shownHp || max != shownMaxHp)
            {
                if (shownMaxHp != max) healthTicks.SetHealthMax(max);
                shownHp = hp;
                shownMaxHp = max;
                healthLabel.text = unit == null ? "ОЖИДАНИЕ ГЕРОЯ" : deadText(unit, hp, max);
                healthFill.style.width = Length.Percent(hpFraction * 100f);
                healthFill.EnableInClassList("low-health", max > 0 && hpFraction <= 0.3f);
            }

            if (unit == null || hpFraction >= damageTrailFraction)
            {
                damageTrailFraction = hpFraction;
            }
            else
            {
                damageTrailFraction = Mathf.MoveTowards(damageTrailFraction, hpFraction, Time.unscaledDeltaTime * 0.65f);
            }
            if (healthDamageFill != null)
                healthDamageFill.style.width = Length.Percent(damageTrailFraction * 100f);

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
                statusBar.style.display = DisplayStyle.Flex;
                statusBar.EnableInClassList("lock-kind", false);
                statusFill.style.width = Length.Percent(Mathf.Clamp01(stunRem / peakLockDuration) * 100f);
                statusLabel.text = $"ОГЛУШЕНИЕ  {FormatTenths(stunRem)} с";
            }
            else if (lockRem > 0.16f)
            {
                if (lockRem > peakLockDuration || peakLockDuration <= 0f) peakLockDuration = lockRem;
                statusBar.style.display = DisplayStyle.Flex;
                statusBar.EnableInClassList("lock-kind", true);
                statusFill.style.width = Length.Percent(Mathf.Clamp01(lockRem / peakLockDuration) * 100f);
                statusLabel.text = $"ВОССТАНОВЛЕНИЕ  {FormatTenths(lockRem)} с";
            }
            else
            {
                peakLockDuration = 0f;
                statusBar.style.display = DisplayStyle.None;
            }

            static string deadText(Unit u, int h, int m) =>
                u.Kind == UnitKind.Master && u.MasterState == MasterState.Downed ? $"ПОВЕРЖЕН  (1 / {m})"
                : u.IsAlive ? $"{h} / {m}" : $"ПОГИБ  (0 / {m})";
        }

        static string StateBadge(Unit u, out bool danger, out bool buffed)
        {
            danger = false;
            buffed = false;
            if (u == null) return "ОЖИДАНИЕ";
            if (!u.IsAlive) { danger = true; return "ПОГИБ"; }
            if (u.Kind == UnitKind.Master)
            {
                if (u.MasterState == MasterState.Downed) { danger = true; return "ПОВЕРЖЕН"; }
                if (u.MasterState == MasterState.LenLastStand) { buffed = true; return "СОН"; }
                if (u.IsStunned) { danger = true; return "СТАН"; }
                if (u.IsSilenced) { danger = true; return "НЕМОТА"; }
                if (u.IsInvisible) { buffed = true; return "ИНВИЗ"; }
                return u.MasterState == MasterState.Active ? "В БОЮ" : "В ЗАПАСЕ";
            }
            if (u.IsComboProtected || u.IsProtected) { buffed = true; return "НЕУЯЗВИМ"; }
            if (u.IsStunned) { danger = true; return "СТАН"; }
            if (u.IsSilenced) { danger = true; return "НЕМОТА"; }
            if (u.IsInvisible) { buffed = true; return "ИНВИЗ"; }
            return null;
        }

        void UpdateStats(Unit unit, Unit heroRef)
        {
            if (unit == null)
            {
                if (shownAgi != -2)
                {
                    shownAgi = -2;
                    statAgi.text = statStr.text = statInt.text = statSpd.text = statMr.text = statTurn.text = "—";
                }
                return;
            }

            var attrUnit = unit.Kind == UnitKind.Master && heroRef != null ? heroRef : unit;
            int baseAgi = Mathf.RoundToInt(attrUnit.BaseAgility);
            int totalAgi = Mathf.RoundToInt(attrUnit.Agility);
            int bonusAgi = totalAgi - baseAgi;
            if (totalAgi != shownAgi || bonusAgi != shownAgiBonus)
            {
                shownAgi = totalAgi;
                shownAgiBonus = bonusAgi;
                statAgi.text = bonusAgi > 0 ? $"{totalAgi} (+{bonusAgi})" : totalAgi.ToString();
                statAgi.EnableInClassList("buffed", bonusAgi > 0);
            }

            int baseStr = Mathf.RoundToInt(attrUnit.BaseStrength);
            int totalStr = Mathf.RoundToInt(attrUnit.Strength);
            int bonusStr = totalStr - baseStr;
            if (totalStr != shownStr || bonusStr != shownStrBonus)
            {
                shownStr = totalStr;
                shownStrBonus = bonusStr;
                statStr.text = bonusStr > 0 ? $"{totalStr} (+{bonusStr})" : totalStr.ToString();
                statStr.EnableInClassList("buffed", bonusStr > 0);
            }

            int baseIntel = Mathf.RoundToInt(attrUnit.BaseIntelligence);
            int totalIntel = Mathf.RoundToInt(attrUnit.Intelligence);
            int bonusIntel = totalIntel - baseIntel;
            if (totalIntel != shownInt || bonusIntel != shownIntBonus)
            {
                shownInt = totalIntel;
                shownIntBonus = bonusIntel;
                statInt.text = bonusIntel > 0 ? $"{totalIntel} (+{bonusIntel})" : totalIntel.ToString();
                statInt.EnableInClassList("buffed", bonusIntel > 0);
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

        void UpdateResourceBar(Simulation world, Unit unit)
        {
            if (world == null || unit == null || !world.TryGetResourceBar(unit, out var res) || res.Max <= 0f)
            {
                resourceTrack.style.display = DisplayStyle.None;
                shownResTenths = -1;
                return;
            }

            resourceTrack.style.display = DisplayStyle.Flex;
            if (res.Style != shownResStyle)
            {
                shownResStyle = res.Style;
                resourceTrack.EnableInClassList("style-overcharge", res.Style == ResourceBarStyle.Overcharge);
                resourceTrack.EnableInClassList("style-combo", res.Style == ResourceBarStyle.ComboFlight);
                resourceTrack.EnableInClassList("style-seals", res.Style == ResourceBarStyle.Seals);
            }

            float fillPct = Mathf.Clamp01(res.Value / res.Max) * 100f;
            float reservePct = Mathf.Clamp01(res.Reserve / res.Max) * 100f;
            resourceFill.style.width = Length.Percent(fillPct);
            resourceReserveFill.style.width = Length.Percent(reservePct);
            resourceTicks.SetResourceThresholds(res.Max, res.StepTick, res.Threshold1, res.Threshold2, res.Threshold3);

            int valTenths = Mathf.RoundToInt(res.Value * 10f);
            int maxTenths = Mathf.RoundToInt(res.Max * 10f);
            if (valTenths != shownResTenths || maxTenths != shownResMaxTenths)
            {
                shownResTenths = valTenths;
                shownResMaxTenths = maxTenths;
                if (res.Style == ResourceBarStyle.Seals)
                {
                    resourceLabel.text = $"КОМАНДНЫЕ ПЕЧАТИ   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else
                {
                    string prefix = res.Style == ResourceBarStyle.ComboFlight ? "ПОЛЁТ"
                        : res.Style == ResourceBarStyle.Overcharge ? "КОМБО-ЗАРЯД" : "ЗАРЯД";
                    resourceLabel.text = $"{prefix}   {valTenths / 10f:0.0} / {maxTenths / 10f:0.#}";
                }
            }
        }

        void UpdateMasterCard(Simulation world, Unit ownHero, Unit controlled)
        {
            if (masterCard == null) return;
            var master = world != null && ownHero != null ? world.GetMaster(ownHero) : null;
            if (master == null || ownHero == null)
            {
                masterCard.style.display = DisplayStyle.None;
                return;
            }
            masterCard.style.display = DisplayStyle.Flex;
            bool inMaster = controlled != null && controlled.Kind == UnitKind.Master;
            masterCard.EnableInClassList("master-active", inMaster);
            bool downed = master.MasterState == MasterState.Downed || (inMaster && !ownHero.IsAlive);
            masterCard.EnableInClassList("downed", downed);

            var cardUnit = inMaster ? ownHero : master;
            var look = HeroVisual.For(cardUnit.Loadout);
            var tex = look.PortraitTexture;
            if (tex != shownCardPortrait && masterCardArt != null)
            {
                shownCardPortrait = tex;
                masterCardArt.style.backgroundImage = tex != null
                    ? new StyleBackground(tex)
                    : new StyleBackground(StyleKeyword.None);
            }

            string name = look.ShortName ?? look.Name;
            if (name != shownCardName && masterCardName != null)
                masterCardName.text = shownCardName = name;

            float hpFrac = cardUnit.MaxHealth > 0f ? Mathf.Clamp01(cardUnit.Health / cardUnit.MaxHealth) : 0f;
            if (!cardUnit.IsAlive) hpFrac = 0f;
            if (masterCardHp != null) masterCardHp.style.width = Length.Percent(hpFrac * 100f);

            string st = inMaster
                ? (!ownHero.IsAlive ? "ПОГИБ" : ownHero.IsStunned ? "СТАН" : "СЛУГА")
                : (master.MasterState == MasterState.Downed ? "ПОВЕРЖЕН"
                    : master.MasterState == MasterState.LenLastStand ? "СОН"
                    : master.MasterState == MasterState.Active ? "В БОЮ" : "ЗАПАС");
            if (masterCardState != null)
            {
                if (st != shownCardState) masterCardState.text = shownCardState = st;
                masterCardState.EnableInClassList("danger", st == "ПОВЕРЖЕН" || st == "ПОГИБ" || st == "СТАН");
                masterCardState.EnableInClassList("live", st == "В БОЮ" || st == "СЛУГА");
            }

            var restore = ManaRestoreAbility.Of(master);
            int regenSec = restore != null && restore.CooldownRemaining > 0f ? Mathf.CeilToInt(restore.CooldownRemaining) : 0;
            string seals = master.MasterMana < master.MasterMaxMana && regenSec > 0
                ? $"ПЕЧАТИ {master.MasterMana}/{master.MasterMaxMana} · {regenSec}с"
                : $"ПЕЧАТИ {master.MasterMana}/{master.MasterMaxMana}";
            if (seals != shownCardSeals && masterCardSeals != null)
                masterCardSeals.text = shownCardSeals = seals;
        }

        ItemSlotView CreateItemSlotView(int slotIndex)
        {
            bool isStash = slotIndex >= ItemCatalog.MainSlotCount;
            var root = new VisualElement();
            root.AddToClassList("item-slot");
            if (isStash) root.AddToClassList("stash-slot");

            var progress = new AbilityProgress();
            var cd = new Label { pickingMode = PickingMode.Ignore };
            cd.AddToClassList("cooldown");
            var charges = new Label { pickingMode = PickingMode.Ignore };
            charges.AddToClassList("item-charges");

            Label keycap = null;
            if (!isStash)
            {
                keycap = new Label((slotIndex + 1).ToString()) { pickingMode = PickingMode.Ignore };
                keycap.AddToClassList("keycap");
            }

            root.Add(progress);
            root.Add(cd);
            if (keycap != null) root.Add(keycap);
            root.Add(charges);

            var view = new ItemSlotView
            {
                Root = root,
                Progress = progress,
                Keycap = keycap,
                Cooldown = cd,
                Charges = charges,
                SlotIndex = slotIndex,
            };

            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0)
                {
                    e.StopPropagation();
                    if (selectedSwapSlot >= 0)
                    {
                        int from = selectedSwapSlot;
                        selectedSwapSlot = -1;
                        if (from != slotIndex) net?.RequestSwapItemSlots(from, slotIndex);
                        return;
                    }
                    if (!isStash) playerInput?.ClickItemSlot(slotIndex);
                }
                else if (e.button == 1)
                {
                    e.StopPropagation();
                    if (selectedSwapSlot < 0)
                    {
                        if (ownHero != null && !ownHero.Inventory[slotIndex].IsEmpty)
                            selectedSwapSlot = slotIndex;
                    }
                    else
                    {
                        int from = selectedSwapSlot;
                        selectedSwapSlot = -1;
                        if (from != slotIndex) net?.RequestSwapItemSlots(from, slotIndex);
                    }
                }
            });
            root.RegisterCallback<PointerEnterEvent>(_ => OpenItemTooltip(slotIndex, root));
            root.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredItemSlot == slotIndex) HideTooltip(); });
            return view;
        }

        void UpdateEconomy(Simulation world, Unit hero)
        {
            if (economyCard == null) return;
            if (world == null || hero == null)
            {
                economyCard.style.display = DisplayStyle.None;
                if (holyGrailBoard != null) holyGrailBoard.style.display = DisplayStyle.None;
                if (relicShopPanel != null) relicShopPanel.style.display = DisplayStyle.None;
                shopOpen = false;
                grailOpen = false;
                selectedSwapSlot = -1;
                return;
            }

            economyCard.style.display = DisplayStyle.Flex;

            if (hero.Gold != shownGold)
            {
                shownGold = hero.Gold;
                if (goldLabel != null) goldLabel.text = $"{hero.Gold:N0} з.";
            }

            bool inSecret = world.IsInSecretShop(hero);
            bool inBase = world.IsInBaseShop(hero);
            string zoneTag = world.Rounds.UniversalShop ? "ВСЕ ЛАВКИ"
                : inSecret ? "ПОТ. ЛАВКА"
                : inBase ? "БАЗА" : "";
            if (zoneTag != shownShopZone && shopZoneLabel != null)
            {
                shownShopZone = zoneTag;
                shopZoneLabel.text = zoneTag;
                shopZoneLabel.EnableInClassList("secret", inSecret && !world.Rounds.UniversalShop);
            }

            bool anyStash = false;
            for (int i = 0; i < ItemCatalog.TotalSlotCount; i++)
            {
                var view = itemSlotViews[i];
                if (view == null) continue;
                var item = hero.Inventory[i];
                if (i >= ItemCatalog.MainSlotCount && !item.IsEmpty) anyStash = true;

                if (item.Id != view.ShownId)
                {
                    view.ShownId = item.Id;
                    var tex = ItemVisual.IconOf(item.Id);
                    view.Root.style.backgroundImage = tex != null
                        ? new StyleBackground(tex)
                        : new StyleBackground(StyleKeyword.None);
                    if (hoveredItemSlot == i && item.IsEmpty) HideTooltip();
                }

                if (item.Charges != view.ShownCharges)
                {
                    view.ShownCharges = item.Charges;
                    view.Charges.text = item.Charges > 0 ? item.Charges.ToString() : "";
                    view.Charges.style.display = item.Charges > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                }

                float cdRem = item.IsEmpty ? 0f : item.CooldownRemaining;
                float cdTotal = item.IsEmpty ? 0f : ItemCatalog.BaseCooldown(item.Id);
                float cdFrac = cdRem > 0f ? (cdTotal > 0f ? Mathf.Clamp01(cdRem / cdTotal) : 1f) : 0f;
                view.Progress.SetProgress(cdFrac, -1f, -1f);

                string cdText = cdRem >= 1f ? Mathf.CeilToInt(cdRem).ToString()
                    : cdRem > 0f ? FormatTenths(cdRem) : "";
                if (cdText != view.ShownCd)
                {
                    view.ShownCd = cdText;
                    view.Cooldown.text = cdText;
                }

                view.Root.EnableInClassList("filled", !item.IsEmpty);
                view.Root.EnableInClassList("active-item", !item.IsEmpty && ItemCatalog.IsActive(item.Id) && i < ItemCatalog.MainSlotCount);
                view.Root.EnableInClassList("cooling", cdRem > 0f);
                view.Root.EnableInClassList("swap-selected", selectedSwapSlot == i);
            }

            if (stashPanel != null) stashPanel.style.display = anyStash ? DisplayStyle.Flex : DisplayStyle.None;
            stashTransferBtn?.SetEnabled(anyStash && inBase);

            var relicId = ItemCatalog.RelicForHero(hero.Loadout);
            bool hasRelic = relicId != ItemId.None && hero.HasItem(relicId);
            int relicCost = ItemCatalog.RelicCost;
            bool canBuyRelic = relicId != ItemId.None && !hasRelic && inSecret && hero.Gold >= relicCost
                && hero.FindOpenSlot(includeStash: true) >= 0;

            if (shopToggleBtn != null)
            {
                shopToggleBtn.EnableInClassList("highlight", canBuyRelic);
                shopToggleBtn.EnableInClassList("open", shopOpen);
            }

            if (hero.GrailShards != shownGrailShards)
            {
                shownGrailShards = hero.GrailShards;
                if (grailToggleBtn != null)
                    grailToggleBtn.text = hero.GrailShards > 0 ? $"ГРААЛЬ ({hero.GrailShards})" : "ГРААЛЬ";
                if (grailShardsLabel != null)
                    grailShardsLabel.text = $"Осколки: {hero.GrailShards}";
            }
            if (grailToggleBtn != null)
            {
                grailToggleBtn.EnableInClassList("highlight", hero.GrailShards > 0);
                grailToggleBtn.EnableInClassList("open", grailOpen);
            }

            if (holyGrailBoard != null)
            {
                holyGrailBoard.style.display = grailOpen ? DisplayStyle.Flex : DisplayStyle.None;
                if (grailOpen)
                {
                    for (int b = 1; b <= RoundState.GrailBoonCount; b++)
                    {
                        var card = grailBoonCards[b - 1];
                        var stateLbl = grailBoonStates[b - 1];
                        if (card == null) continue;
                        bool used = hero.HasGrailBoon(b);
                        bool avail = !used && hero.GrailShards > 0;
                        card.EnableInClassList("used", used);
                        card.EnableInClassList("available", avail);
                        card.EnableInClassList("locked", !used && !avail);
                        if (stateLbl != null)
                            stateLbl.text = used ? "ВЗЯТО" : avail ? "ВЫБРАТЬ" : "1 ОСК.";
                    }
                }
            }

            if (relicShopPanel != null)
            {
                relicShopPanel.style.display = shopOpen ? DisplayStyle.Flex : DisplayStyle.None;
                if (shopOpen)
                {
                    if (hero.Loadout != shownRelicLoadout)
                    {
                        shownRelicLoadout = hero.Loadout;
                        var tex = relicId != ItemId.None ? ItemVisual.IconOf(relicId) : ItemVisual.RelicTokenIcon;
                        if (relicOfferIcon != null)
                            relicOfferIcon.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
                        if (relicOfferTitle != null)
                            relicOfferTitle.text = relicId != ItemId.None ? ItemVisual.TitleOf(relicId) : "Реликвия героя";
                        if (relicOfferCost != null)
                            relicOfferCost.text = $"{relicCost:N0} зол.";
                    }
                    if (relicOfferStatus != null)
                    {
                        string status = relicId == ItemId.None ? "Нет реликвии для этого героя"
                            : hasRelic ? "Уже куплена"
                            : !inSecret ? "Подойдите к Потайной лавке"
                            : hero.Gold < relicCost ? $"Недостаточно золота ({hero.Gold:N0} / {relicCost:N0})"
                            : hero.FindOpenSlot(includeStash: true) < 0 ? "Инвентарь и тайник заполнены"
                            : "Готово к покупке";
                        relicOfferStatus.text = status;
                        relicOfferStatus.EnableInClassList("ready", canBuyRelic);
                    }
                    if (buyRelicBtn != null)
                    {
                        buyRelicBtn.text = hasRelic ? "КУПЛЕНО" : "КУПИТЬ";
                        buyRelicBtn.SetEnabled(canBuyRelic);
                    }
                }
            }
        }

        void UpdateBuffBar(Simulation world, Unit unit)
        {
            HudModifiers.Collect(world, unit, buffBuffer);
            while (buffViews.Count < buffBuffer.Count)
                buffViews.Add(CreateBuffView());

            for (int i = 0; i < buffViews.Count; i++)
            {
                var view = buffViews[i];
                if (i >= buffBuffer.Count)
                {
                    if (hoveredBuff == view) HideTooltip();
                    view.Root.style.display = DisplayStyle.None;
                    view.Key = null;
                    view.PeakRemaining = 0f;
                    continue;
                }

                var info = buffBuffer[i];
                view.Info = info;
                view.Root.style.display = DisplayStyle.Flex;
                if (view.Key != info.Key)
                {
                    view.Key = info.Key;
                    view.PeakRemaining = info.Remaining;
                }
                else if (info.Remaining > view.PeakRemaining)
                {
                    view.PeakRemaining = info.Remaining;
                }

                view.Root.EnableInClassList("kind-shield", info.Kind == HudBuffKind.Shield);
                view.Root.EnableInClassList("kind-parry", info.Kind == HudBuffKind.Parry);
                view.Root.EnableInClassList("kind-ready", info.Kind == HudBuffKind.Ready);
                view.Root.EnableInClassList("kind-cooldown", info.Kind == HudBuffKind.Cooldown);
                view.Root.EnableInClassList("kind-debuff", info.Kind == HudBuffKind.Debuff);

                if (view.ShownIcon != info.Icon)
                {
                    view.ShownIcon = info.Icon;
                    view.Icon.style.backgroundImage = info.Icon != null
                        ? new StyleBackground(info.Icon)
                        : new StyleBackground(StyleKeyword.None);
                }

                string glyph = info.Icon == null ? (info.Glyph ?? "") : "";
                if (view.ShownGlyph != glyph)
                {
                    view.ShownGlyph = glyph;
                    view.Glyph.text = glyph;
                }

                float sweep = info.Fraction >= 0f ? info.Fraction
                    : info.Remaining > 0f && view.PeakRemaining > 0f ? Mathf.Clamp01(info.Remaining / view.PeakRemaining)
                    : 0f;
                view.Sweep.SetFraction(sweep, info.Kind == HudBuffKind.Debuff || info.Kind == HudBuffKind.Cooldown);

                string timer = info.Remaining >= 10f ? Mathf.CeilToInt(info.Remaining).ToString()
                    : info.Remaining > 0.05f ? FormatTenths(info.Remaining) : "";
                if (view.ShownTimer != timer)
                {
                    view.ShownTimer = timer;
                    view.Timer.text = timer;
                }

                string badge = info.Badge ?? "";
                if (view.ShownBadge != badge)
                {
                    view.ShownBadge = badge;
                    view.Badge.text = badge;
                    view.Badge.style.display = string.IsNullOrEmpty(badge) ? DisplayStyle.None : DisplayStyle.Flex;
                }
            }
        }

        BuffView CreateBuffView()
        {
            var view = new BuffView
            {
                Root = new VisualElement { pickingMode = PickingMode.Position },
                Icon = new VisualElement { pickingMode = PickingMode.Ignore },
                Sweep = new RadialSweep(),
                Glyph = new Label { pickingMode = PickingMode.Ignore },
                Timer = new Label { pickingMode = PickingMode.Ignore },
                Badge = new Label { pickingMode = PickingMode.Ignore },
            };
            view.Root.AddToClassList("buff-item");
            view.Icon.AddToClassList("buff-icon");
            view.Glyph.AddToClassList("buff-glyph");
            view.Timer.AddToClassList("buff-timer");
            view.Badge.AddToClassList("buff-badge");
            view.Root.Add(view.Icon);
            view.Root.Add(view.Sweep);
            view.Root.Add(view.Glyph);
            view.Root.Add(view.Timer);
            view.Root.Add(view.Badge);
            view.Root.RegisterCallback<PointerEnterEvent>(_ => OpenBuffTooltip(view));
            view.Root.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredBuff == view) HideTooltip(); });
            buffBar.Add(view.Root);
            return view;
        }

        void Build(string newLoadout)
        {
            HideTooltip();
            if (playerInput != null) playerInput.HoveredSlot = -1;
            loadout = newLoadout;
            abilities.Clear();
            slots.Clear();
            comboSlot = null;

            var look = HeroVisual.For(loadout);
            heroName.text = look.ShortName ?? look.Name;
            var portraitTex = look.PortraitTexture;
            portrait.style.backgroundImage = portraitTex != null
                ? new StyleBackground(portraitTex)
                : new StyleBackground(StyleKeyword.None);

            var topTex = look.TopBannerTexture ?? portraitTex;
            if (comboArt != null)
            {
                comboArt.style.backgroundImage = topTex != null
                    ? new StyleBackground(topTex)
                    : new StyleBackground(StyleKeyword.None);
            }

            var indexes = Loadouts.Slots(loadout);
            for (int i = 0; i < indexes.Count && i < PlayerInput.SlotKeys.Length; i++)
            {
                int abilityIndex = indexes[i];
                if (abilityIndex < 0) continue;

                bool isCombo = unit != null && abilityIndex < unit.Abilities.Count && unit.Abilities[abilityIndex].IsCombo;
                var slot = new Slot
                {
                    SlotIndex = i,
                    AbilityIndex = abilityIndex,
                    Key = FormatSlotKey(i),
                };

                if (isCombo && comboBanner != null)
                {
                    comboSlot = slot;
                    comboKeycap.text = slot.Key;
                    continue;
                }

                slot.Root = new VisualElement { focusable = true, tabIndex = 0 };
                slot.Root.AddToClassList("ability");
                slot.Image = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.Image.AddToClassList("ability-image");
                slot.Progress = new AbilityProgress();
                slot.Cooldown = new Label { pickingMode = PickingMode.Ignore };
                slot.Cooldown.AddToClassList("cooldown");
                slot.Keycap = new Label(slot.Key) { pickingMode = PickingMode.Ignore };
                slot.Keycap.AddToClassList("keycap");
                slot.Counter = new Label { pickingMode = PickingMode.Ignore };
                slot.Counter.AddToClassList("slot-counter");
                slot.QueueBadge = new Label { pickingMode = PickingMode.Ignore };
                slot.QueueBadge.AddToClassList("slot-queue");
                slot.AltPip = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.AltPip.AddToClassList("alt-pip");

                slot.Image.Add(slot.Progress);
                slot.Image.Add(slot.Cooldown);
                slot.Image.Add(slot.Keycap);
                slot.Image.Add(slot.Counter);
                slot.Image.Add(slot.QueueBadge);
                slot.Root.Add(slot.Image);
                slot.Root.Add(slot.AltPip);

                slot.Root.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    e.StopPropagation();
                    playerInput?.ClickHudSlot(slot.SlotIndex);
                });
                slot.Root.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (playerInput != null) playerInput.HoveredSlot = slot.SlotIndex;
                    OpenSlotTooltip(slot, slot.Root);
                });
                slot.Root.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (playerInput != null && playerInput.HoveredSlot == slot.SlotIndex)
                        playerInput.HoveredSlot = -1;
                    if (hoveredSlot == slot) HideTooltip();
                });
                slot.Root.RegisterCallback<FocusInEvent>(_ => OpenSlotTooltip(slot, slot.Root));
                slot.Root.RegisterCallback<FocusOutEvent>(_ => { if (hoveredSlot == slot) HideTooltip(); });

                abilities.Add(slot.Root);
                slots.Add(slot);
            }

            if (comboBanner != null)
                comboBanner.style.display = comboSlot != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void RefreshKeyLabels()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var label = FormatSlotKey(slot.SlotIndex);
                if (label != slot.Key) slot.Keycap.text = slot.Key = label;
            }
            if (comboSlot != null)
            {
                var label = FormatSlotKey(comboSlot.SlotIndex);
                if (label != comboSlot.Key) comboKeycap.text = comboSlot.Key = label;
            }
            if (masterCardKey != null)
            {
                string sw = GameSettings.Current.GetActionBind(ActionBinding.SwitchControl).FormatShort();
                masterCardKey.text = string.IsNullOrEmpty(sw) ? "—" : sw;
            }
        }

        static string FormatSlotKey(int slot)
        {
            string s = GameSettings.Current.GetSlotBind(slot).FormatShort();
            return string.IsNullOrEmpty(s) ? "—" : s;
        }

        void UpdateSlot(Slot slot, float now)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count) return;

            bool visible = world.IsSlotVisible(unit, slot.AbilityIndex);
            slot.Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                if (hoveredSlot == slot) HideTooltip();
                if (playerInput != null && playerInput.HoveredSlot == slot.SlotIndex) playerInput.HoveredSlot = -1;
                return;
            }

            var baseAbility = unit.Abilities[slot.AbilityIndex];
            var look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out var ability);
            bool recast = ability != baseAbility;
            bool passive = ability.IsPassive;
            bool toggled = ability.IsToggleOn(unit);
            bool casting = unit.Casting == ability;
            bool lockedByRelic = ability.IsLocked(world, unit);
            bool spent = !lockedByRelic && ability.IsExhausted(world, unit);
            int queued = world.QueuedCountForSlot(unit, slot.AbilityIndex);
            bool usable = passive || casting || queued > 0 || (!lockedByRelic && ability.CanUseInCurrentState(world, unit));

            var icon = look?.IconTexture;
            if (icon != slot.ShownIcon)
            {
                slot.ShownIcon = icon;
                slot.Image.style.backgroundImage = icon != null
                    ? new StyleBackground(icon)
                    : new StyleBackground(StyleKeyword.None);
            }

            float remaining = ability.CooldownRemaining;
            float cdTotal = ability is MasterAbilityBase mbCd ? mbCd.EffectiveCooldown(unit) : ability.Cooldown;
            float cdFraction = cdTotal > 0f ? remaining / cdTotal : 0f;
            float castFraction = casting ? ability.CastFraction(unit) : -1f;
            float activeWindow = ability.ActiveWindowFraction(world, unit, out _);
            slot.Progress.SetProgress(cdFraction, castFraction, activeWindow);

            string text = lockedByRelic ? "РЕЛ."
                : spent ? "ИСП."
                : casting ? FormatTenths(ability.CastDisplayValue(unit))
                : remaining >= 1f ? Mathf.CeilToInt(remaining).ToString()
                : remaining > 0f ? FormatTenths(remaining) : "";
            if (text != slot.ShownCooldown) slot.Cooldown.text = slot.ShownCooldown = text;

            var (curCount, maxCount) = ability.SlotCounter(unit);
            string counterText = maxCount > 0 ? $"{curCount}/{maxCount}" : "";
            if (counterText != slot.ShownCounter)
            {
                slot.ShownCounter = counterText;
                slot.Counter.text = counterText;
                slot.Counter.style.display = maxCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            string queueText = queued > 1 ? $"ОЧ×{queued}" : queued == 1 ? "ОЧЕР" : "";
            if (queueText != slot.ShownQueue)
            {
                slot.ShownQueue = queueText;
                slot.QueueBadge.text = queueText;
                slot.QueueBadge.style.display = queued > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            var alt = ability.AltSlotAbility(world, unit) ?? baseAbility.AltSlotAbility(world, unit);
            slot.AltPip.EnableInClassList("alt-ready", alt != null && alt.IsReady);
            slot.AltPip.EnableInClassList("alt-cooling", alt != null && !alt.IsReady);

            slot.Root.EnableInClassList("passive", passive);
            slot.Root.EnableInClassList("recast", recast && !toggled);
            slot.Root.EnableInClassList("toggled", toggled);
            slot.Root.EnableInClassList("casting", casting);
            slot.Root.EnableInClassList("cooling", remaining > 0f);
            slot.Root.EnableInClassList("spent", spent);
            slot.Root.EnableInClassList("locked", !usable && remaining <= 0f && !spent);
            slot.Root.EnableInClassList("armed", playerInput != null && playerInput.ArmedSlot == slot.SlotIndex);
            slot.Root.EnableInClassList("rejected", now < slot.RejectUntil);
        }

        void UpdateComboBanner(Slot slot, float now)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count)
            {
                comboBanner.style.display = DisplayStyle.None;
                return;
            }
            bool visible = world.IsSlotVisible(unit, slot.AbilityIndex);
            comboBanner.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                if (hoveredSlot == slot) HideTooltip();
                return;
            }

            var look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out var ability);
            comboTitle.text = (look?.Title ?? "КОМБО").ToUpperInvariant();

            float rem = ability.CooldownRemaining;
            bool casting = unit.Casting == ability;
            bool lockedByRelic = ability.IsLocked(world, unit);
            float activeWin = ability.ActiveWindowFraction(world, unit, out float activeRem);
            bool active = unit.IsComboProtected || activeWin >= 0f;
            bool canCastNow = !lockedByRelic && ability.CanUseInCurrentState(world, unit);
            float curtainPct = ability.Cooldown > 0f && rem > 0f ? Mathf.Clamp01(rem / ability.Cooldown) * 100f : 0f;
            comboCurtain.style.width = Length.Percent(curtainPct);

            comboBanner.EnableInClassList("ready", rem <= 0f && !active && unit.IsAlive && canCastNow);
            comboBanner.EnableInClassList("cooling", rem > 0f || lockedByRelic || (!active && !casting && !canCastNow));
            comboBanner.EnableInClassList("active", active || casting);
            comboBanner.EnableInClassList("rejected", now < slot.RejectUntil);

            comboStatus.text = lockedByRelic ? "РЕЛИКВИЯ"
                : active ? (activeRem > 0f ? FormatTenths(activeRem) + " с" : "АКТИВНО")
                : casting ? FormatTenths(ability.CastDisplayValue(unit)) + " с"
                : rem >= 1f ? Mathf.CeilToInt(rem) + " с"
                : rem > 0f ? FormatTenths(rem) + " с"
                : canCastNow ? "ГОТОВО"
                : "НУЖНА F";
        }

        void OpenSlotTooltip(Slot slot, VisualElement anchor)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count) return;
            hoveredSlot = slot;
            hoveredBuff = null;
            hoveredItemSlot = -1;
            hoveredGrailBoon = 0;
            hoveredRelicOffer = false;
            RefreshSlotTooltipContent(slot);
            tooltip.style.display = DisplayStyle.Flex;
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshSlotTooltipContent(Slot slot)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count) return;
            var look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out var ability);

            tooltipTitle.text = look?.Title ?? "Способность";
            tooltipKey.text = ability.IsPassive ? "ПАССИВ" : slot.Key;
            ApplyLvlBadge(ability.EffectiveCombatLevel(unit));

            var dmg = ability.DamageKind;
            tooltipType.text = ability.IsPassive ? "Пассивная"
                : dmg == DamageKind.Pure ? "Чистый урон"
                : dmg == DamageKind.Magical ? "Магический урон"
                : dmg == DamageKind.Adaptive ? "Маг. → Чистый"
                : "Тактическая";
            tooltipType.EnableInClassList("dmg-magical", dmg == DamageKind.Magical);
            tooltipType.EnableInClassList("dmg-pure", dmg == DamageKind.Pure);
            tooltipType.EnableInClassList("dmg-adaptive", dmg == DamageKind.Adaptive);

            float castTime = ability.CastTimeFor(unit);
            int manaCost = ability is MasterAbilityBase mbCost ? mbCost.ManaCost(unit) : 0;
            string castMeta = manaCost > 0
                ? (castTime > 0f ? $"Печати: {manaCost} · Каст: {castTime:0.##} с" : $"Печати: {manaCost}")
                : castTime > 0f
                    ? (ability.CastCountsUp ? $"Заряд: до {castTime:0.##} с" : $"Каст: {castTime:0.##} с")
                    : "";
            tooltipCast.text = castMeta;
            tooltipCast.style.display = !string.IsNullOrEmpty(castMeta) ? DisplayStyle.Flex : DisplayStyle.None;

            float cd = ability is MasterAbilityBase mbEff ? mbEff.EffectiveCooldown(unit) : ability.Cooldown;
            bool lockedByRelic = ability.IsLocked(world, unit);
            bool exhausted = !lockedByRelic && ability.IsExhausted(world, unit);
            string cdText = lockedByRelic ? "Нужна реликвия"
                : exhausted ? "Раз за раунд (использовано)"
                : cd > 0f ? (ability.CooldownRemaining > 0f
                    ? $"КД: {cd:0.#} с ({FormatTenths(ability.CooldownRemaining)} с)"
                    : $"КД: {cd:0.#} с")
                : "";
            tooltipCd.text = cdText;
            tooltipCd.style.display = string.IsNullOrEmpty(cdText) ? DisplayStyle.None : DisplayStyle.Flex;
            tooltipMeta.style.display = DisplayStyle.Flex;

            tooltipBody.text = look?.GetDescription(ability, unit) ?? "";
        }

        void OpenBuffTooltip(BuffView view)
        {
            hoveredBuff = view;
            hoveredSlot = null;
            hoveredItemSlot = -1;
            hoveredGrailBoon = 0;
            hoveredRelicOffer = false;
            RefreshBuffTooltipContent(view.Info);
            tooltip.style.display = DisplayStyle.Flex;
            PositionTooltipAbove(view.Root);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void OpenItemTooltip(int slotIndex, VisualElement anchor)
        {
            if (ownHero == null || world == null || slotIndex < 0 || slotIndex >= ItemCatalog.TotalSlotCount) return;
            if (ownHero.Inventory[slotIndex].IsEmpty) return;
            hoveredItemSlot = slotIndex;
            hoveredSlot = null;
            hoveredBuff = null;
            hoveredGrailBoon = 0;
            hoveredRelicOffer = false;
            RefreshItemTooltipContent(slotIndex);
            tooltip.style.display = DisplayStyle.Flex;
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshItemTooltipContent(int slotIndex)
        {
            if (ownHero == null || world == null || slotIndex < 0 || slotIndex >= ItemCatalog.TotalSlotCount) return;
            var item = ownHero.Inventory[slotIndex];
            if (item.IsEmpty) { HideTooltip(); return; }

            bool isStash = slotIndex >= ItemCatalog.MainSlotCount;
            tooltipTitle.text = ItemVisual.TitleOf(item.Id);
            tooltipKey.text = isStash ? "ТАЙНИК" : ItemCatalog.IsActive(item.Id) ? (slotIndex + 1).ToString() : "ПАССИВ";
            ApplyLvlBadge(0);

            tooltipMeta.style.display = DisplayStyle.Flex;
            tooltipType.text = ItemCatalog.IsActive(item.Id) ? "Активный предмет" : "Реликвия";
            tooltipType.EnableInClassList("dmg-magical", false);
            tooltipType.EnableInClassList("dmg-pure", ItemCatalog.IsRelic(item.Id));
            tooltipType.EnableInClassList("dmg-adaptive", false);

            tooltipCast.text = item.Charges > 0 ? $"Заряды: {item.Charges}" : "";
            tooltipCast.style.display = item.Charges > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            float baseCd = ItemCatalog.BaseCooldown(item.Id);
            string cdText = item.CooldownRemaining > 0f
                ? $"КД: {FormatTenths(item.CooldownRemaining)} с"
                : baseCd > 0f ? $"КД: {baseCd:0.#} с" : "";
            tooltipCd.text = cdText;
            tooltipCd.style.display = string.IsNullOrEmpty(cdText) ? DisplayStyle.None : DisplayStyle.Flex;

            tooltipBody.text = ItemVisual.DescribeItem(item.Id, world, ownHero);
        }

        void OpenGrailTooltip(int boon, VisualElement anchor)
        {
            if (ownHero == null || world == null) return;
            hoveredGrailBoon = boon;
            hoveredSlot = null;
            hoveredBuff = null;
            hoveredItemSlot = -1;
            hoveredRelicOffer = false;
            RefreshGrailTooltipContent(boon);
            tooltip.style.display = DisplayStyle.Flex;
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshGrailTooltipContent(int boon)
        {
            if (ownHero == null) return;
            tooltipTitle.text = ItemVisual.GrailBoonTitle(boon);
            tooltipKey.text = ownHero.HasGrailBoon(boon) ? "ВЗЯТО" : "1 ОСКОЛОК";
            ApplyLvlBadge(0);
            tooltipMeta.style.display = DisplayStyle.None;
            tooltipBody.text = ItemVisual.GrailBoonDescription(boon);
        }

        void OpenRelicOfferTooltip(VisualElement anchor)
        {
            if (ownHero == null || world == null) return;
            hoveredRelicOffer = true;
            hoveredSlot = null;
            hoveredBuff = null;
            hoveredItemSlot = -1;
            hoveredGrailBoon = 0;
            RefreshRelicOfferTooltipContent();
            tooltip.style.display = DisplayStyle.Flex;
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshRelicOfferTooltipContent()
        {
            if (ownHero == null || world == null) return;
            var relicId = ItemCatalog.RelicForHero(ownHero.Loadout);
            tooltipTitle.text = relicId != ItemId.None ? ItemVisual.TitleOf(relicId) : "Реликвия героя";
            tooltipKey.text = $"{ItemCatalog.RelicCost:N0} з.";
            ApplyLvlBadge(0);
            tooltipMeta.style.display = DisplayStyle.None;
            tooltipBody.text = relicId != ItemId.None
                ? ItemVisual.DescribeItem(relicId, world, ownHero)
                : "Персональная реликвия героя (10 000 золота в Потайной лавке).";
        }

        void RefreshBuffTooltipContent(HudBuffInfo info)
        {
            tooltipTitle.text = info.Title ?? "Эффект";
            tooltipKey.text = info.Kind == HudBuffKind.Debuff ? "ДЕБАФФ" : "ЭФФЕКТ";
            ApplyLvlBadge(info.CombatLevel);

            if (info.Remaining > 0.05f)
            {
                tooltipMeta.style.display = DisplayStyle.Flex;
                tooltipType.text = info.Kind == HudBuffKind.Debuff ? "Отрицательный" : "Положительный";
                tooltipType.EnableInClassList("dmg-magical", false);
                tooltipType.EnableInClassList("dmg-pure", info.Kind == HudBuffKind.Parry);
                tooltipType.EnableInClassList("dmg-adaptive", false);
                tooltipCast.style.display = DisplayStyle.None;
                tooltipCd.style.display = DisplayStyle.Flex;
                tooltipCd.text = $"Осталось: {FormatTenths(info.Remaining)} с";
            }
            else
            {
                tooltipMeta.style.display = DisplayStyle.None;
            }
            tooltipBody.text = info.Description ?? "";
        }

        void ApplyLvlBadge(int level)
        {
            for (int i = 0; i < LvlClasses.Length; i++)
                tooltipLvl.EnableInClassList(LvlClasses[i], false);

            if (level <= 0)
            {
                tooltipLvl.style.display = DisplayStyle.None;
                return;
            }
            int idx = Mathf.Clamp(level, 1, 6) - 1;
            tooltipLvl.EnableInClassList(LvlClasses[idx], true);
            tooltipLvl.text = level >= 6 ? "LVL ∞" : $"LVL {level}";
            tooltipLvl.style.display = DisplayStyle.Flex;
        }

        void PositionTooltipAbove(VisualElement anchor)
        {
            if (anchor == null || hudRoot == null || tooltip == null) return;
            var rootBounds = hudRoot.worldBound;
            var anchorBounds = anchor.worldBound;
            if (rootBounds.width <= 0f || anchorBounds.width <= 0f) return;

            float tooltipWidth = tooltip.resolvedStyle.width > 10f ? tooltip.resolvedStyle.width : 368f;
            float centerX = anchorBounds.center.x - rootBounds.xMin;
            float left = Mathf.Clamp(centerX - tooltipWidth * 0.5f, 12f, Mathf.Max(12f, rootBounds.width - tooltipWidth - 12f));
            float bottomFromRoot = rootBounds.yMax - anchorBounds.yMin + 10f;

            tooltip.style.left = left;
            tooltip.style.bottom = Mathf.Max(136f, bottomFromRoot);
        }

        static string FormatTenths(float value)
        {
            int tenths = Mathf.Max(0, Mathf.CeilToInt(value * 10f));
            return $"{tenths / 10}.{tenths % 10}";
        }

        /// <summary>Radial cooldown mask, cast/charge reveal, and golden active-window perimeter sweep.</summary>
        sealed class AbilityProgress : VisualElement
        {
            float cooldown, cast = -1f, window = -1f;

            public AbilityProgress()
            {
                AddToClassList("ability-progress");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetProgress(float cooldownFraction, float castFraction, float windowFraction)
            {
                cooldownFraction = Mathf.Clamp01(cooldownFraction);
                castFraction = castFraction < 0f ? -1f : Mathf.Clamp01(castFraction);
                windowFraction = windowFraction < 0f ? -1f : Mathf.Clamp01(windowFraction);
                if (Mathf.Abs(cooldown - cooldownFraction) < 0.002f
                    && Mathf.Abs(cast - castFraction) < 0.002f
                    && Mathf.Abs(window - windowFraction) < 0.002f) return;
                cooldown = cooldownFraction;
                cast = castFraction;
                window = windowFraction;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                var rect = contentRect;
                if (rect.width <= 0f || rect.height <= 0f) return;
                var p = context.painter2D;
                float radius = rect.size.magnitude * 0.52f;
                if (cooldown > 0f)
                    FillSector(p, rect.center, radius, -90f + (1f - cooldown) * 360f, 270f, new Color(0.02f, 0.04f, 0.06f, 0.84f));
                if (cast >= 0f && cast < 1f)
                    FillSector(p, rect.center, radius, -90f, -90f + cast * 360f, new Color(0.18f, 0.88f, 0.42f, 0.42f));
                if (window > 0f)
                {
                    p.strokeColor = new Color(1f, 0.84f, 0.28f, 0.95f);
                    p.lineWidth = 3f;
                    p.BeginPath();
                    p.Arc(rect.center, Mathf.Min(rect.width, rect.height) * 0.5f - 2f, Angle.Degrees(-90f), Angle.Degrees(-90f + window * 360f));
                    p.Stroke();
                }
            }

            internal static void FillSector(Painter2D p, Vector2 center, float radius, float start, float end, Color color)
            {
                if (Mathf.Abs(end - start) < 0.5f) return;
                float angle = start * Mathf.Deg2Rad;
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(center);
                p.LineTo(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                p.Arc(center, radius, Angle.Degrees(start), Angle.Degrees(end));
                p.ClosePath();
                p.Fill();
            }
        }

        /// <summary>Circular duration ring + dim sector on round buff/debuff icons.</summary>
        sealed class RadialSweep : VisualElement
        {
            float fraction;
            bool negative;

            public RadialSweep()
            {
                AddToClassList("buff-sweep");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetFraction(float value, bool isNegative)
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Abs(fraction - value) < 0.005f && negative == isNegative) return;
                fraction = value;
                negative = isNegative;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                if (fraction <= 0f) return;
                var rect = contentRect;
                if (rect.width <= 0f || rect.height <= 0f) return;
                var p = context.painter2D;
                float r = Mathf.Min(rect.width, rect.height) * 0.5f - 2f;
                if (fraction < 0.999f)
                    AbilityProgress.FillSector(p, rect.center, r, -90f + fraction * 360f, 270f, new Color(0.02f, 0.03f, 0.05f, 0.68f));
                p.strokeColor = negative ? new Color(1f, 0.42f, 0.38f, 0.9f) : new Color(1f, 0.9f, 0.55f, 0.9f);
                p.lineWidth = 2f;
                p.BeginPath();
                p.Arc(rect.center, r, Angle.Degrees(-90f), Angle.Degrees(-90f + fraction * 360f));
                p.Stroke();
            }
        }

        /// <summary>Draws crisp MOBA health (250/1000) or resource threshold tick lines over a bar.</summary>
        sealed class BarTicks : VisualElement
        {
            float maxValue, step, t1, t2, t3;
            bool healthMode;

            public BarTicks()
            {
                AddToClassList("bar-ticks");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetHealthMax(float maxHp)
            {
                if (healthMode && Mathf.Approximately(maxValue, maxHp)) return;
                healthMode = true;
                maxValue = maxHp;
                step = 250f;
                MarkDirtyRepaint();
            }

            public void SetResourceThresholds(float max, float stepTick, float th1, float th2, float th3)
            {
                if (!healthMode && Mathf.Approximately(maxValue, max) && Mathf.Approximately(step, stepTick)
                    && Mathf.Approximately(t1, th1) && Mathf.Approximately(t2, th2) && Mathf.Approximately(t3, th3))
                    return;
                healthMode = false;
                maxValue = max;
                step = stepTick;
                t1 = th1;
                t2 = th2;
                t3 = th3;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                var rect = contentRect;
                if (rect.width <= 4f || rect.height <= 2f || maxValue <= 0f) return;
                var p = context.painter2D;

                if (healthMode)
                {
                    int count = Mathf.FloorToInt((maxValue - 1f) / 250f);
                    if (count <= 0 || count > 40) return;
                    for (int i = 1; i <= count; i++)
                    {
                        float hp = i * 250f;
                        float x = (hp / maxValue) * rect.width;
                        bool major = i % 4 == 0;
                        p.strokeColor = major ? new Color(0f, 0f, 0f, 0.65f) : new Color(0f, 0f, 0f, 0.38f);
                        p.lineWidth = major ? 1.5f : 1f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(x, 0f));
                        p.LineTo(new Vector2(x, major ? rect.height : rect.height * 0.55f));
                        p.Stroke();
                    }
                    return;
                }

                if (step > 0f && maxValue / step <= 24f)
                {
                    p.strokeColor = new Color(0f, 0.04f, 0.08f, 0.45f);
                    p.lineWidth = 1f;
                    for (float v = step; v < maxValue - 0.01f; v += step)
                    {
                        float x = (v / maxValue) * rect.width;
                        p.BeginPath();
                        p.MoveTo(new Vector2(x, rect.height * 0.35f));
                        p.LineTo(new Vector2(x, rect.height));
                        p.Stroke();
                    }
                }

                DrawThreshold(p, rect, t1);
                DrawThreshold(p, rect, t2);
                DrawThreshold(p, rect, t3);
            }

            void DrawThreshold(Painter2D p, Rect rect, float threshold)
            {
                if (threshold <= 0f || threshold >= maxValue - 0.01f) return;
                float x = (threshold / maxValue) * rect.width;
                p.strokeColor = new Color(1f, 0.9f, 0.45f, 0.92f);
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.MoveTo(new Vector2(x, 0f));
                p.LineTo(new Vector2(x, rect.height));
                p.Stroke();
            }
        }
    }
}
