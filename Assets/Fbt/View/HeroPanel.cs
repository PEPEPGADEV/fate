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
    public sealed partial class HeroPanel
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
        readonly Action toggleBlackMarket;
        readonly VisualElement hudRoot, deck, abilities, buffBar, portrait;
        readonly VisualElement statusBar, statusFill;
        readonly VisualElement healthDamageFill, healthFill;
        readonly BarTicks healthTicks, resourceTicks;
        readonly VisualElement resourceTrack, resourceReserveFill, resourceFill;
        readonly VisualElement comboBanner, comboArt, comboCurtain;
        readonly VisualElement masterCard, masterCardArt, masterCardHp;
        VisualElement economyCard, stashPanel, holyGrailBoard, relicShopPanel, relicOffer, relicOfferIcon, baseShopGrid;
        readonly VisualElement[] grailBoonCards = new VisualElement[RoundState.GrailBoonCount];
        readonly Label[] grailBoonStates = new Label[RoundState.GrailBoonCount];
        readonly ItemSlotView[] itemSlotViews = new ItemSlotView[ItemCatalog.TotalSlotCount];
        readonly VisualElement[] baseShopCards = new VisualElement[ItemCatalog.BaseShopItems.Length];
        Button stashTransferBtn, shopToggleBtn, grailToggleBtn, blackMarketBtn, buyRelicBtn;
        Label goldLabel, shopZoneLabel, grailShardsLabel, relicOfferTitle, relicOfferCost, relicOfferStatus, baseShopHeader;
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
        ItemId hoveredShopItem;
        VisualElement hoveredShopAnchor;
        int selectedSwapSlot = -1;
        bool shopOpen, grailOpen;
        int shownGold = -1, shownGrailShards = -1, shownBmSec = -1;
        bool shownBmOpen;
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
        bool lastCardInMaster;
        float toastUntil;
        float nextTooltipRefresh;

        public HeroPanel(VisualElement root, PlayerInput playerInput = null, GameNet net = null, Action toggleBlackMarket = null)
        {
            this.playerInput = playerInput;
            this.net = net;
            this.toggleBlackMarket = toggleBlackMarket;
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

            InitEconomyAndPopovers(root);

            RefreshKeyLabels();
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
                else if (hoveredShopItem != ItemId.None)
                {
                    RefreshShopItemTooltipContent(hoveredShopItem);
                    PositionTooltipAbove(hoveredShopAnchor);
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
                    if (unit != null && slot.AbilityIndex < unit.Abilities.Count
                        && unit.Abilities[slot.AbilityIndex] is MasterProvisionPassive prov
                        && prov.MasterType == Loadouts.Kiritsugu && unit.MasterUpgraded)
                    {
                        GameAudioManager.PlayUiClick();
                        toggleBlackMarket?.Invoke();
                        return;
                    }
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

    }
}
