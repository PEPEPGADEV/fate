using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class HeroPanel
    {
        public bool ClosePopovers()
        {
            bool closedCtx = CloseItemContextMenu();
            if (!shopOpen && !grailOpen && !stashOpen && !closedCtx) return false;
            shopOpen = false;
            grailOpen = false;
            stashOpen = false;
            ResetStashDockShift();
            HideTooltip();
            return true;
        }

        bool HasHoveredTooltip =>
            hoveredSlot != null || hoveredMasterSlot != null || hoveredBuff != null
            || hoveredItemSlot >= 0 || hoveredGrailBoon > 0 || hoveredRelicOffer
            || hoveredShopItem != ItemId.None || hoveredMasterService || hoveredBloodlustBar || hoveredMadnessBar
            || hoveredTriadRepairBanner;

        void ClearTooltipHoverState()
        {
            hoveredSlot = null;
            hoveredMasterSlot = null;
            hoveredBuff = null;
            hoveredItemSlot = -1;
            hoveredGrailBoon = 0;
            hoveredRelicOffer = false;
            hoveredRelicOfferAnchor = null;
            hoveredQuickBuyMode = 0;
            hoveredShopItem = ItemId.None;
            hoveredShopAnchor = null;
            hoveredMasterService = false;
            hoveredMasterServiceAnchor = null;
            hoveredBloodlustBar = false;
            hoveredMadnessBar = false;
            hoveredTriadRepairBanner = false;
        }

        void ResetTooltipPosition()
        {
            lastTooltipLeft = float.NaN;
            lastTooltipBottom = float.NaN;
            lastTooltipMeasuredW = -1f;
            lastTooltipMeasuredH = -1f;
            positionedTooltipAnchor = null;
        }

        static void SetLabelText(Label label, string next)
        {
            if (label != null && label.text != next)
                label.text = next;
        }

        void SetTooltipBody(string next) =>
            DescriptionBlocks.PopulateHost(tooltipStructuredBody, tooltipBody, next, compact: false);

        static void SetDisplay(VisualElement el, DisplayStyle next) => HudChrome.SetDisplay(el, next);

        static Rect GetUnscaledWorldBound(VisualElement el)
        {
            if (el == null) return default;
            if (el.parent != null && el.layout.width > 0f)
                return el.parent.LocalToWorld(el.layout);
            return el.worldBound;
        }

        public void HideTooltip()
        {
            bool owned = HasHoveredTooltip;
            ClearTooltipHoverState();
            ResetTooltipPosition();
            if (owned && tooltip != null) SetDisplay(tooltip, DisplayStyle.None);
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
                HudChrome.SetDisplay(castToast, DisplayStyle.Flex);
                toastUntil = now + 1.4f;
            }
        }

        void UpdateMasterCard(Simulation world, Unit ownHero, Unit controlled)
        {
            if (masterCard == null) return;
            var master = world != null && ownHero != null ? world.GetMaster(ownHero) : null;
            if (master == null || ownHero == null)
            {
                HudChrome.SetDisplay(masterCard, DisplayStyle.None);
                return;
            }
            HudChrome.SetDisplay(masterCard, DisplayStyle.Flex);
            bool inMaster = controlled != null && controlled.Kind == UnitKind.Master;
            if (inMaster != lastCardInMaster)
            {
                lastCardInMaster = inMaster;
                UpdateMasterCardKeyLabel(inMaster);
            }
            HudChrome.SetClass(masterCard, "master-active", inMaster);
            bool duelPreFight = world != null && world.Rounds.Duel.IsPreFight;
            bool mansionMasterLocked = world != null && world.Rounds.TohnoMansionEvent.Active;
            bool triadMasterLockedForRole = triadArenaActive && !isInspecting && triadHudRole != TriadRole.Hands;
            bool masterBlocked = duelPreFight || mansionMasterLocked || triadMasterLockedForRole;
            bool duelOwnMaster = world != null && world.IsDuelistOwnMasterInDuel(master);
            bool downed = master.MasterState == MasterState.Downed || masterBlocked || (inMaster && !ownHero.IsAlive);
            HudChrome.SetClass(masterCard, "downed", downed);
            masterFrame?.SetColors(
                inMaster ? HudTheme.Crimson : HudTheme.FrameEdge,
                inMaster ? new Color(HudTheme.Crimson.r, HudTheme.Crimson.g, HudTheme.Crimson.b, 0.55f) : Color.clear);

            var cardUnit = inMaster ? ownHero : master;
            masterCardUnit = cardUnit;
            bool fogged = isCommandingInspected && this.ownHero != null && world.AreHostile(cardUnit, this.ownHero)
                && this.ownHero.CanInspectEnemies && !world.IsVisibleTo(cardUnit, this.ownHero);
            if (masterCardSkillsFogged != fogged) nextTooltipRefresh = 0f;
            masterCardSkillsFogged = fogged;
            var look = fogged
                ? HeroVisual.For(cardUnit.Loadout, world)
                : HeroVisual.For(cardUnit, world, isOwnerViewer: this.ownHero != null && cardUnit.Id == this.ownHero.Id);
            bool cardDisguised = inMaster && cardUnit == this.ownHero && ownHeroIllusionDisguiseIcon != null;
            var tex = cardDisguised ? ownHeroIllusionDisguiseIcon : look.PortraitTexture;
            if (tex != shownCardPortrait && masterCardArt != null)
            {
                shownCardPortrait = tex;
                masterCardArt.style.backgroundImage = tex != null
                    ? new StyleBackground(tex)
                    : new StyleBackground(StyleKeyword.None);
            }

            string cardTitle = (look.ShortName ?? look.Name ?? "МАСТЕР").ToUpperInvariant();
            if ((cardUnit.Loadout != shownCardLoadout || cardTitle != shownCardName) && masterCardName != null)
            {
                shownCardLoadout = cardUnit.Loadout;
                shownCardName = cardTitle;
                masterCardName.text = cardTitle;
            }

            bool benchSupport = inMaster && world != null && !world.Rounds.Duel.IsTriad && world.IsBenchedInDuel(ownHero);
            string st = inMaster
                ? (triadArenaActive ? "ГОЛОВА" : benchSupport ? "ПОМОЩЬ" : !ownHero.IsAlive ? "ПОГИБ" : ownHero.IsStunned ? "СТАН" : "СЛУГА")
                : (triadMasterLockedForRole ? "РУКИ"
                    : masterBlocked ? "БЛОК"
                    : duelOwnMaster ? "F / R"
                    : master.MasterState == MasterState.Downed ? (MasterCore.IsPermanentlyDead(master) ? "МЁРТВ" : "ПАЛ")
                    : master.MasterState == MasterState.LenLastStand ? "СОН"
                    : master.MasterState == MasterState.Active ? "В БОЮ" : "ЗАПАС");
            if (masterCardState != null)
            {
                if (st != shownCardState) masterCardState.text = shownCardState = st;
                HudChrome.SetClass(masterCardState, "danger", st == "ПАЛ" || st == "МЁРТВ" || st == "ПОГИБ" || st == "СТАН" || st == "БЛОК");
                HudChrome.SetClass(masterCardState, "live", st == "В БОЮ" || st == "СЛУГА" || st == "ПОМОЩЬ");
            }

            HudChrome.SetDisplay(masterSealPips, !inMaster);
            HudChrome.SetDisplay(masterCardSeals, !inMaster);
            if (!inMaster)
            {
                masterSealPips?.SetSeals(master.MasterMana, master.MasterMaxMana);
                if ((master.MasterMana != shownSealsCur || master.MasterMaxMana != shownSealsMax) && masterCardSeals != null)
                {
                    shownSealsCur = master.MasterMana;
                    shownSealsMax = master.MasterMaxMana;
                    masterCardSeals.text = $"{shownSealsCur} / {shownSealsMax}";
                }
            }

            float cardHealth = HudPerception.Health(world, this.ownHero, cardUnit, cardUnit.MaxHealth);
            float hpFrac = cardUnit.MaxHealth > 0f ? Mathf.Clamp01(cardHealth / cardUnit.MaxHealth) : 0f;
            if (!cardUnit.IsAlive || MasterCore.IsPermanentlyDead(cardUnit)) hpFrac = 0f;
            masterHpBar?.SetColor(downed || hpFrac <= 0.3f ? HudTheme.LowHealthFill : HudTheme.HealthFill);
            masterHpBar?.SetFill(hpFrac);

            var restore = !inMaster && !masterCardSkillsFogged ? ManaRestoreAbility.Of(master) : null;
            int regenSec = master.MasterMana < master.MasterMaxMana && restore != null
                ? Mathf.CeilToInt(HudPerception.Cooldown(world, this.ownHero, master, restore, restore.EffectiveCooldown(master))) : 0;
            int cardHpInt = regenSec > 0 ? -1 : Mathf.CeilToInt(cardHealth);
            if ((regenSec != shownMasterRegenVal || cardHpInt != shownMasterHpVal) && masterHpLabel != null)
            {
                shownMasterRegenVal = regenSec;
                shownMasterHpVal = cardHpInt;
                masterHpLabel.text = regenSec > 0
                    ? $"+1 · {regenSec}с"
                    : $"{cardHpInt} HP";
            }

            UpdateMasterQuickSlots(world, cardUnit, inMaster);
        }

        string FormatQuickSlotKey(Unit cardUnit, int slotIndex, Ability ab)
        {
            var settings = GameSettings.Current;
            if (cardUnit != null && cardUnit.Kind == UnitKind.Hero && Simulation.HasFirstPersonMode(cardUnit))
            {
                var bind = ab != null && ab.IsCombo
                    ? settings.GetFirstPersonBind(FirstPersonBinding.Combo)
                    : settings.GetFirstPersonBindForAbilitySlot(slotIndex);
                return FormatKeyFromBind(bind);
            }
            return FormatKeyFromBind(settings.GetSlotBind(slotIndex));
        }

        void UpdateMasterQuickSlots(Simulation world, Unit cardUnit, bool showingHero)
        {
            if (masterAbilitiesRow == null || cardUnit == null) return;
            bool fpHero = showingHero && Simulation.HasFirstPersonMode(cardUnit);
            int sig = 17;
            sig = unchecked(sig * 31 + (showingHero ? 1 : 0));
            sig = unchecked(sig * 31 + (fpHero ? 1 : 0));
            sig = unchecked(sig * 31 + cardUnit.TalentMask);
            sig = unchecked(sig * 31 + (cardUnit.MasterUpgraded ? 1 : 0));
            sig = unchecked(sig * 31 + cardUnit.MasterMaxMana);
            var idxsCheck = Loadouts.Slots(cardUnit.Loadout);
            int visMask = 0;
            if (world != null)
            {
                for (int i = 0; i < idxsCheck.Count && i < 30; i++)
                {
                    int aIdx = idxsCheck[i];
                    if (aIdx >= 0 && aIdx < cardUnit.Abilities.Count && world.IsSlotVisible(cardUnit, aIdx))
                        visMask |= 1 << i;
                }
            }
            sig = unchecked(sig * 31 + visMask);
            if (cardUnit.Loadout != masterSlotsLoadout || sig != masterSlotsSig)
            {
                masterSlotsLoadout = cardUnit.Loadout;
                masterSlotsSig = sig;
                masterAbilitiesRow.Clear();
                masterSlots.Clear();
                var idxs = Loadouts.Slots(cardUnit.Loadout);
                for (int i = 0; i < idxs.Count && masterSlots.Count < 6; i++)
                {
                    int abIdx = idxs[i];
                    if (abIdx < 0 || abIdx >= cardUnit.Abilities.Count) continue;
                    var initAb = world != null ? world.ActiveForm(cardUnit, abIdx) : cardUnit.Abilities[abIdx];
                    if (initAb == null || (world != null && !world.IsSlotVisible(cardUnit, abIdx))) continue;
                    if (fpHero && initAb.IsPassiveFor(cardUnit)) continue;

                    var slotRoot = new VisualElement();
                    slotRoot.AddToClassList("master-mini-slot");
                    var progress = new AbilityProgress();
                    var cd = new Label { pickingMode = PickingMode.Ignore };
                    cd.AddToClassList("cooldown");
                    var key = new Label(FormatQuickSlotKey(cardUnit, i, initAb)) { pickingMode = PickingMode.Ignore };
                    key.AddToClassList("keycap");
                    slotRoot.Add(progress);
                    HudChrome.AttachSocketOverlay(slotRoot);
                    slotRoot.Add(cd);
                    slotRoot.Add(key);

                    var ms = new MasterSlotView
                    {
                        Root = slotRoot,
                        Progress = progress,
                        Keycap = key,
                        Cooldown = cd,
                        SlotIndex = i,
                        AbilityIndex = abIdx,
                    };

                    slotRoot.RegisterCallback<PointerDownEvent>(e =>
                    {
                        if (HudChatAnnouncer.IsAltClick(e))
                        {
                            e.StopPropagation();
                            var targetUnit = masterCardUnit;
                            if (targetUnit != null && this.world != null && ms.AbilityIndex < targetUnit.Abilities.Count)
                            {
                                bool isEnemy = isInspecting && this.ownHero != null && targetUnit.IsHostile(this.ownHero);
                                bool canPrev = net != null && net.CanPreview;
                                bool hideEnemy = (isEnemy && !canPrev) || masterCardSkillsFogged;
                                bool hideCd = masterCardSkillsFogged || (isEnemy && !canPrev && !(this.ownHero != null && this.ownHero.CanInspectEnemies));
                                HudChatAnnouncer.AnnounceAbility(
                                    net, this.world, this.ownHero, targetUnit, ms.AbilityIndex, ms.Keycap?.text ?? "",
                                    isEnemy, masterCardSkillsFogged, hideCd, hideEnemy, canPrev);
                            }
                            return;
                        }
                        if (e.button == 1)
                        {
                            var targetUnit = masterCardUnit;
                            if (targetUnit != null && this.world != null && ms.AbilityIndex < targetUnit.Abilities.Count)
                            {
                                if (triadArenaActive && !isInspecting
                                    && ((targetUnit.Kind == UnitKind.Master && triadHudRole != TriadRole.Hands)
                                        || (targetUnit.Kind != UnitKind.Master && triadHudRole != TriadRole.Head)))
                                {
                                    e.StopPropagation();
                                    NotifySlotRejected(-1, targetUnit.Kind == UnitKind.Master ? "МАСТЕР У РУК" : "СПОСОБНОСТИ У ГОЛОВЫ");
                                    return;
                                }
                                if (targetUnit.Kind == UnitKind.Master && this.world.Rounds.TohnoMansionEvent.Active)
                                {
                                    e.StopPropagation();
                                    NotifySlotRejected(-1, "МАСТЕРА ЗАБЛОКИРОВАНЫ");
                                    return;
                                }
                                var active = this.world.ActiveForm(targetUnit, ms.AbilityIndex);
                                var baseAb = targetUnit.Abilities[ms.AbilityIndex];
                                var tog = active is IRightClickToggleAbility tA && tA.CanRightClickToggle(targetUnit) ? tA
                                    : (baseAb is IRightClickToggleAbility tB && tB.CanRightClickToggle(targetUnit) ? tB : null);
                                if (tog != null)
                                {
                                    e.StopPropagation();
                                    GameAudioManager.PlayUiClick();
                                    net?.RequestToggleAbilityMode(ms.AbilityIndex, isMaster: targetUnit.Kind == UnitKind.Master);
                                    if (hoveredMasterSlot == ms) nextTooltipRefresh = 0f;
                                    return;
                                }
                            }
                            return;
                        }
                        if (e.button != 0) return;
                        e.StopPropagation();
                        if (triadArenaActive && !isInspecting && triadHudRole != TriadRole.Hands)
                        {
                            NotifySlotRejected(-1, "МАСТЕР У РУК");
                            return;
                        }
                        var cardHero = isCommandingInspected ? (economyHero ?? ownHero) : ownHero;
                        if (masterCardUnit != null && masterCardUnit.Kind == UnitKind.Hero)
                        {
                            GameAudioManager.PlayUiClick();
                            if (isCommandingInspected && cardHero != null)
                                playerInput?.InspectUnit(cardHero.Id);
                            else
                                playerInput?.SetControllingMaster(false);
                            return;
                        }
                        var curMaster = this.world != null && cardHero != null ? this.world.GetMaster(cardHero) : null;
                        if (curMaster != null && this.world != null && this.world.Rounds.TohnoMansionEvent.Active)
                        {
                            GameAudioManager.PlayUiClick();
                            NotifySlotRejected(-1, "МАСТЕРА ЗАБЛОКИРОВАНЫ");
                            return;
                        }
                        if (curMaster != null && ms.AbilityIndex < curMaster.Abilities.Count
                            && curMaster.Abilities[ms.AbilityIndex] is MasterProvisionPassive prov
                            && curMaster.MasterUpgraded)
                        {
                            if (prov.MasterType == Loadouts.Kiritsugu)
                            {
                                GameAudioManager.PlayUiClick();
                                toggleBlackMarket?.Invoke();
                                return;
                            }
                            if (prov.MasterType == Loadouts.Rin)
                            {
                                GameAudioManager.PlayUiClick();
                                net?.RequestToggleMasterPassive();
                                return;
                            }
                        }
                        if (curMaster != null && this.world != null && ms.AbilityIndex < curMaster.Abilities.Count
                            && this.world.ActiveForm(curMaster, ms.AbilityIndex) is IItemProjectionAbility
                            && playerInput != null)
                        {
                            GameAudioManager.PlayUiClick();
                            playerInput.OpenProjectionPicker(cardHero, curMaster, ms.AbilityIndex);
                            return;
                        }
                        if (playerInput == null || curMaster == null) return;
                        if (isCommandingInspected)
                        {
                            if (!playerInput.IsCommandingMaster)
                                playerInput.InspectUnit(curMaster.Id);
                        }
                        else if (!playerInput.ControllingMaster || playerInput.InspectedUnitId >= 0)
                        {
                            playerInput.SetControllingMaster(true);
                        }
                        playerInput.ClickHudSlot(ms.SlotIndex);
                    });
                    slotRoot.RegisterCallback<PointerEnterEvent>(_ => OpenMasterSlotTooltip(ms));
                    slotRoot.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredMasterSlot == ms) HideTooltip(); });

                    masterAbilitiesRow.Add(slotRoot);
                    masterSlots.Add(ms);
                }
            }

            Texture2D quickDisguiseIcon = showingHero && cardUnit == ownHero && cardUnit.IsAlive
                ? ownHeroIllusionDisguiseIcon
                : null;

            for (int i = 0; i < masterSlots.Count; i++)
            {
                var ms = masterSlots[i];
                if (ms.AbilityIndex >= cardUnit.Abilities.Count) continue;
                bool isOwnerViewer = ownHero != null && cardUnit != null && cardUnit.Id == ownHero.Id;
                var look = AbilityVisual.ForSlot(world, cardUnit, ms.AbilityIndex, out var ab, isOwnerViewer);
                var quickIcon = quickDisguiseIcon != null ? quickDisguiseIcon : look?.IconTexture;
                if (quickIcon != ms.ShownIcon)
                {
                    ms.ShownIcon = quickIcon;
                    ms.Root.style.backgroundImage = ms.ShownIcon != null
                        ? new StyleBackground(ms.ShownIcon)
                        : new StyleBackground(StyleKeyword.None);
                }
                bool passive = ab.IsPassiveFor(cardUnit);
                bool passiveDisabled = ab is MasterProvisionPassive rProv && rProv.MasterType == Loadouts.Rin
                    && cardUnit.MasterUpgraded && rProv.DisableZelretchComboRefresh;
                var baseAb = cardUnit.Abilities[ms.AbilityIndex];
                bool rmbSwitch = (ab is IRightClickToggleAbility tA && tA.CanRightClickToggle(cardUnit))
                    || (baseAb is IRightClickToggleAbility tB && tB.CanRightClickToggle(cardUnit));
                bool toggled = ab.IsToggleOn(cardUnit);
                HudChrome.SetClass(ms.Root, "passive", passive);
                HudChrome.SetClass(ms.Root, "passive-off", passiveDisabled);
                HudChrome.SetClass(ms.Root, "rmb-switchable", rmbSwitch);
                HudChrome.SetClass(ms.Root, "toggled", toggled);
                HudChrome.SetDisplay(ms.Keycap, !passive);

                bool spent = !masterCardSkillsFogged && world != null && ab.IsExhausted(world, cardUnit);
                bool lockedSlot = !masterCardSkillsFogged && !passive && cardUnit.Kind == UnitKind.Master && world != null && world.IsMasterAbilityLockedInDuel(cardUnit, ab);
                float rem = 0f, cdTotal = 0f;
                if (world != null) ab.GetDisplayedCooldown(world, cardUnit, out rem, out cdTotal);
                else { rem = ab.CooldownRemaining; cdTotal = ab.EffectiveCooldown(cardUnit); }
                if (masterCardSkillsFogged) rem = 0f;
                else if (Perception.Find(ownHero, PerceptionEffect.Cooldowns) != null)
                    rem = HudPerception.Cooldown(world, ownHero, cardUnit, ab, cdTotal > 0f ? cdTotal : ab.EffectiveCooldown(cardUnit));
                float cdFrac = cdTotal > 0f && rem > 0f ? rem / cdTotal : 0f;
                ms.Progress.SetProgress(cdFrac, -1f, -1f);
                HudChrome.SetClass(ms.Root, "cooling", rem > 0f || spent || lockedSlot);
                string txt = lockedSlot ? "БЛОК"
                    : spent ? "ИСП."
                    : rem >= 1f ? FormatWholeInt(Mathf.CeilToInt(rem))
                    : rem > 0f ? FormatTenths(rem)
                    : passiveDisabled ? "G✕" : "";
                if (txt != ms.ShownCooldown) ms.Cooldown.text = ms.ShownCooldown = txt;
            }
        }

        bool HasActiveFirstPersonSlots =>
            !IsReadOnlyInspect && unit != null && unit.Kind == UnitKind.Hero && Simulation.HasFirstPersonMode(unit);

        bool IsTriadHeadConcussedHud =>
            triadArenaActive && triadHudRole == TriadRole.Head && !isInspecting
            && world != null && unit != null && unit.Kind != UnitKind.Master
            && (unit.Team == 0 || unit.Team == 1)
            && world.Rounds.Duel.HasTriadMalfunction(unit.Team, TriadMalfunction.HeadConcussed);

        void SyncDisorientKeyLabels()
        {
            var skillDis = !IsReadOnlyInspect ? LiShuwenDisorientModifier.Of(unit) : null;
            var itemDis = !IsReadOnlyInspect ? LiShuwenDisorientModifier.Of(economyHero) : null;
            bool triadConcussed = IsTriadHeadConcussedHud;
            int triadScrambleSeq = triadConcussed ? world.Rounds.Duel.TriadHeadScrambleSeqOf(unit.Team) : 0;
            int sig = 17;
            sig = unchecked(sig * 31 + (unit?.Id ?? -1));
            sig = unchecked(sig * 31 + (skillDis != null ? skillDis.HitSeq + 1 : 0));
            sig = unchecked(sig * 31 + (economyHero?.Id ?? -1));
            sig = unchecked(sig * 31 + (itemDis != null ? itemDis.HitSeq + 1 : 0));
            sig = unchecked(sig * 31 + (HasActiveFirstPersonSlots ? 1 : 0));
            sig = unchecked(sig * 31 + (triadConcussed ? 1 : 0));
            sig = unchecked(sig * 31 + triadScrambleSeq);
            sig = unchecked(sig * 31 + (IsTriadRepairBookBannerActive ? 1 : 0));
            if (sig == shownDisorientKeySig) return;
            shownDisorientKeySig = sig;
            RefreshKeyLabels();
        }

        int ResolveSkillKeySlot(int actualSlot)
        {
            if (IsReadOnlyInspect) return actualSlot;
            if (actualSlot == 7 && IsTriadRepairBookBannerActive) return 7;
            var dis = LiShuwenDisorientModifier.Of(unit);
            int keySlot = dis != null ? dis.SkillKeyForSlot(actualSlot) : actualSlot;
            if (IsTriadHeadConcussedHud)
                keySlot = DuelState.TriadHeadSkillKeyForSlot(unit.Team, world.Rounds.Duel.TriadHeadScrambleSeqOf(unit.Team), keySlot);
            return keySlot;
        }

        int ResolveItemKeySlot(int actualSlot)
        {
            if (IsReadOnlyInspect) return actualSlot;
            var dis = LiShuwenDisorientModifier.Of(economyHero);
            return dis != null ? dis.ItemKeyForSlot(actualSlot) : actualSlot;
        }

        public void RefreshKeyLabels()
        {
            bool fpSlots = HasActiveFirstPersonSlots;
            var settings = GameSettings.Current;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                int keySlot = fpSlots ? slot.SlotIndex : ResolveSkillKeySlot(slot.SlotIndex);
                var bind = fpSlots
                    ? settings.GetFirstPersonBindForAbilitySlot(slot.SlotIndex)
                    : settings.GetSlotBind(keySlot);
                var label = FormatKeyFromBind(bind);
                if (label != slot.Key) slot.Keycap.text = slot.Key = label;
                HudChrome.SetClass(slot.Keycap, "scrambled", !fpSlots && keySlot != slot.SlotIndex);
            }
            for (int i = 0; i < masterSlots.Count; i++)
            {
                var ms = masterSlots[i];
                var ab = masterCardUnit != null && ms.AbilityIndex < masterCardUnit.Abilities.Count
                    ? (world != null ? world.ActiveForm(masterCardUnit, ms.AbilityIndex) : masterCardUnit.Abilities[ms.AbilityIndex])
                    : null;
                ms.Keycap.text = FormatQuickSlotKey(masterCardUnit, ms.SlotIndex, ab);
            }
            if (comboSlot != null)
            {
                int keySlot = fpSlots ? comboSlot.SlotIndex : ResolveSkillKeySlot(comboSlot.SlotIndex);
                var bind = fpSlots
                    ? settings.GetFirstPersonBind(FirstPersonBinding.Combo)
                    : settings.GetSlotBind(keySlot);
                var label = FormatKeyFromBind(bind);
                if (label != comboSlot.Key) comboKeycap.text = comboSlot.Key = label;
                HudChrome.SetClass(comboKeycap, "scrambled", !fpSlots && keySlot != comboSlot.SlotIndex);
            }
            else if (IsTriadRepairBookBannerActive && comboKeycap != null)
            {
                comboKeycap.text = FormatKeyFromBind(settings.GetSlotBind(7));
                HudChrome.SetClass(comboKeycap, "scrambled", false);
            }
            for (int i = 0; i < ItemCatalog.MainSlotCount; i++)
            {
                var iv = itemSlotViews[i];
                if (iv?.Keycap == null) continue;
                int keySlot = ResolveItemKeySlot(i);
                var itemKey = FormatKeyFromBind(settings.GetItemBind(keySlot));
                if (itemKey != iv.Keycap.text) iv.Keycap.text = itemKey;
                HudChrome.SetClass(iv.Keycap, "scrambled", keySlot != i);
            }
            UpdateMasterCardKeyLabel(lastCardInMaster);
            UpdateShopKeyLabels();
        }

        void UpdateShopKeyLabels()
        {
            string shopKey = GameSettings.Current.GetActionBind(ActionBinding.Shop).FormatShort();
            bool hasKey = !string.IsNullOrEmpty(shopKey);
            if (shopBarKeyLabel != null)
            {
                shopBarKeyLabel.text = hasKey ? shopKey : "";
                SetDisplay(shopBarKeyLabel, hasKey ? DisplayStyle.Flex : DisplayStyle.None);
            }
            if (shopHeaderKeyLabel != null)
            {
                shopHeaderKeyLabel.text = hasKey ? shopKey : "";
                SetDisplay(shopHeaderKeyLabel, hasKey ? DisplayStyle.Flex : DisplayStyle.None);
            }
            if (shopToggleBtn != null)
                shopToggleBtn.tooltip = hasKey ? $"Открыть лавку ({shopKey})" : "Открыть лавку";
            shopQuickBuy?.RefreshKeyLabels();
        }

        void UpdateMasterCardKeyLabel(bool inMaster)
        {
            if (masterCardKey == null) return;
            var settings = GameSettings.Current;
            string primary = settings.GetActionBind(inMaster ? ActionBinding.SelectHero : ActionBinding.SelectMaster).FormatShort();
            string fallback = settings.GetActionBind(ActionBinding.SwitchControl).FormatShort();
            string sw = !string.IsNullOrEmpty(primary) ? primary : fallback;
            masterCardKey.text = string.IsNullOrEmpty(sw) ? "—" : sw;
        }

        static string FormatKeyFromBind(InputBind bind)
        {
            string s = bind.FormatShort();
            return string.IsNullOrEmpty(s) ? "—" : s;
        }

        string FormatItemKey(int slot) =>
            FormatKeyFromBind(GameSettings.Current.GetItemBind(ResolveItemKeySlot(slot)));

        // The keycap of the commanded hero's ability; null while the panel shows somebody else.
        string KeyOfOwnSlot(Ability ability)
        {
            var target = isCommandingInspected ? unit : ownHero;
            if (target == null || unit != target) return null;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].AbilityIndex < target.Abilities.Count && target.Abilities[slots[i].AbilityIndex] == ability) return slots[i].Key;
            if (comboSlot != null && comboSlot.AbilityIndex < target.Abilities.Count && target.Abilities[comboSlot.AbilityIndex] == ability) return comboSlot.Key;
            return null;
        }

        string FormatSlotKey(int slot) =>
            FormatKeyFromBind(GameSettings.Current.GetSlotBind(ResolveSkillKeySlot(slot)));

        void OpenTriadRepairBookTooltip(VisualElement anchor)
        {
            if (unit == null || world == null || !IsTriadRepairBookBannerActive) return;
            bool sameAnchor = anchor == positionedTooltipAnchor && hoveredTriadRepairBanner;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredTriadRepairBanner = true;
            RefreshTriadRepairBookTooltipContent();
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshTriadRepairBookTooltipContent()
        {
            if (unit == null || world == null) return;
            var duel = world.Rounds.Duel;
            int team = unit.Team;
            var malf = (team == 0 || team == 1) ? duel.TriadMalfunctionsOf(team) : TriadMalfunction.None;
            int riskPct = Mathf.RoundToInt(DuelState.ComputeTriadMalfunctionChance(duel.TriadFightElapsed) * 100f);
            string keyLabel = FormatKeyFromBind(GameSettings.Current.GetSlotBind(7));

            SetLabelText(tooltipTitle, "Книга починки");
            SetLabelText(tooltipKey, keyLabel);
            ApplyLvlBadge(0, false);
            SetLabelText(tooltipType, "Инструмент Головы");
            HudChrome.SetClass(tooltipType, "dmg-magical", false);
            HudChrome.SetClass(tooltipType, "dmg-pure", false);
            HudChrome.SetClass(tooltipType, "dmg-adaptive", false);
            SetDisplay(tooltipCast, DisplayStyle.None);
            SetLabelText(tooltipCd, $"Риск поломки: {riskPct}%");
            SetDisplay(tooltipCd, DisplayStyle.Flex);
            SetDisplay(tooltipMeta, DisplayStyle.Flex);

            string statusLine;
            if (malf == TriadMalfunction.None)
            {
                statusLine = "Все узлы исправны.";
            }
            else
            {
                string broken = "";
                if ((malf & TriadMalfunction.HandsGunDamaged) != 0) broken = "Орудие (Руки)";
                if ((malf & TriadMalfunction.LegsControlsBroken) != 0)
                    broken = string.IsNullOrEmpty(broken) ? "Ходовая (Ноги)" : $"{broken}, Ходовая (Ноги)";
                if ((malf & TriadMalfunction.HeadConcussed) != 0)
                    broken = string.IsNullOrEmpty(broken) ? "Командир (Голова)" : $"{broken}, Командир (Голова)";
                statusLine = $"Требуют ремонта: {broken}.";
            }
            SetTooltipBody(
                DescriptionBlocks.Create()
                    .Summary(statusLine)
                    .Summary($"Нажмите [{keyLabel}], чтобы открыть полевой ремонт и устранить поломки команды в 3 нажатия по порядку (I → II → III).")
                    .Section("Боевые поломки при получении урона",
                        "Орудие (Руки): прицел Рук трясётся и начинает двигаться крайне медленно.",
                        "Ходовая (Ноги): управление Ног инвертируется, получает задержку и занос.",
                        "Командир (Голова): личный обзор Головы сильно обрезается, а клавиши способностей случайно перемешиваются.")
                    .Note($"Чем дольше длится схватка, тем выше шанс поломки при получении урона (не чаще раза в {DuelState.TriadMalfunctionIcd:0} с). Клавиша Книги починки всегда остаётся на месте.")
                    .ToString());
        }

        void OpenSlotTooltip(Slot slot, VisualElement anchor)
        {
            if (unit == null || world == null || slot == null || slot.ShownSealed || slot.AbilityIndex >= unit.Abilities.Count) return;
            bool sameAnchor = anchor == positionedTooltipAnchor && hoveredSlot == slot;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredSlot = slot;
            RefreshSlotTooltipContent(slot);
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void OpenMasterSlotTooltip(MasterSlotView ms)
        {
            var target = masterCardUnit;
            if (target == null || ms.AbilityIndex >= target.Abilities.Count) return;
            bool sameAnchor = ms.Root == positionedTooltipAnchor && hoveredMasterSlot == ms;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredMasterSlot = ms;
            RefreshMasterSlotTooltipContent(ms);
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(ms.Root);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshMasterSlotTooltipContent(MasterSlotView ms)
        {
            var target = masterCardUnit;
            if (target == null || ms.AbilityIndex >= target.Abilities.Count) return;
            var ab = world != null ? world.ActiveForm(target, ms.AbilityIndex) : target.Abilities[ms.AbilityIndex];
            FillAbilityTooltip(target, ms.AbilityIndex, FormatQuickSlotKey(target, ms.SlotIndex, ab));
        }

        void RefreshSlotTooltipContent(Slot slot)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count) return;
            FillAbilityTooltip(unit, slot.AbilityIndex, slot.Key);
        }

        void FillAbilityTooltip(Unit targetUnit, int abilityIndex, string keyText)
        {
            bool foreign = isInspecting && targetUnit == unit;
            bool isOwnerViewer = ownHero != null && targetUnit != null && targetUnit.Id == ownHero.Id;
            bool fogged = foreign ? inspectedSkillsFogged : targetUnit == masterCardUnit && masterCardSkillsFogged;
            Ability ability;
            AbilityVisual look;
            if (fogged)
            {
                ability = targetUnit.Abilities[abilityIndex];
                look = AbilityVisual.For(ability, boosted: false);
            }
            else
            {
                look = AbilityVisual.ForSlot(world, targetUnit, abilityIndex, out ability, isOwnerViewer);
            }
            bool hideEnemyCd = foreign && hideAbilityCooldowns;
            SetLabelText(tooltipTitle, look?.Title ?? "Способность");
            bool passive = ability.IsPassiveFor(fogged ? null : targetUnit);
            SetLabelText(tooltipKey, passive ? "ПАССИВ" : (foreign && !isCommandingInspected) ? "ОСМОТР" : keyText);
            ApplyLvlBadge(fogged ? ability.BaseCombatLevel : Simulation.ClampUnitLevelCap(targetUnit, ability.EffectiveCombatLevel(targetUnit)),
                fogged ? ability.HasCombatLevel : ability.HasCombatLevelFor(targetUnit));

            var dmg = fogged ? ability.DamageKind : ability.DamageKindFor(targetUnit);
            SetLabelText(tooltipType, passive ? "Пассивная"
                : dmg == DamageKind.Pure ? "Чистый урон"
                : dmg == DamageKind.Magical ? "Магический урон"
                : dmg == DamageKind.Adaptive ? "Маг. → Чистый"
                : "Тактическая");
            HudChrome.SetClass(tooltipType, "dmg-magical", dmg == DamageKind.Magical);
            HudChrome.SetClass(tooltipType, "dmg-pure", dmg == DamageKind.Pure);
            HudChrome.SetClass(tooltipType, "dmg-adaptive", dmg == DamageKind.Adaptive);

            float castTime = fogged ? ability.CastTime : ability.CastTimeFor(targetUnit);
            int manaCost = ability is MasterAbilityBase mbCost ? mbCost.ManaCost(fogged ? null : targetUnit) : 0;
            string castMeta = manaCost > 0
                ? (castTime > 0f ? $"Печати: {manaCost} · Каст: {castTime:0.##} с" : $"Печати: {manaCost}")
                : castTime > 0f
                    ? (ability.CastCountsUpFor(fogged ? null : targetUnit) ? $"Заряд: до {castTime:0.##} с" : $"Каст: {castTime:0.##} с")
                    : "";
            SetLabelText(tooltipCast, castMeta);
            SetDisplay(tooltipCast, !string.IsNullOrEmpty(castMeta) ? DisplayStyle.Flex : DisplayStyle.None);

            float cd = ability.EffectiveCooldown(fogged ? null : targetUnit);
            float remaining = hideEnemyCd || fogged ? 0f : HudPerception.Cooldown(world, ownHero, targetUnit, ability, cd);
            bool lockedByRelic = !fogged && ability.IsLocked(world, targetUnit);
            bool exhausted = !fogged && !lockedByRelic && !hideEnemyCd && ability.IsExhausted(world, targetUnit);
            string cdText = lockedByRelic ? "Нужна реликвия"
                : exhausted ? "Раз за раунд (использовано)"
                : cd > 0f ? (remaining > 0f
                    ? $"КД: {cd:0.#} с ({FormatTenths(remaining)} с)"
                    : $"КД: {cd:0.#} с")
                : "";
            SetLabelText(tooltipCd, cdText);
            SetDisplay(tooltipCd, string.IsNullOrEmpty(cdText) ? DisplayStyle.None : DisplayStyle.Flex);
            SetDisplay(tooltipMeta, DisplayStyle.Flex);

            SetTooltipBody(look?.GetDescription(ability, fogged ? null : world, fogged ? null : targetUnit, isOwnerViewer) ?? "");
        }

        void OpenBuffTooltip(BuffView view)
        {
            bool sameAnchor = view.Root == positionedTooltipAnchor && hoveredBuff == view;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredBuff = view;
            if (view.Info.Description == null && world != null && unit != null && !inspectedFogged)
            {
                HudModifiers.Collect(world, unit, buffBuffer, includeTooltipText: true, viewer: ownHero);
                for (int i = 0; i < buffBuffer.Count; i++)
                {
                    if (i < buffViews.Count && buffViews[i].Key == buffBuffer[i].Key)
                        buffViews[i].Info = buffBuffer[i];
                    if (buffBuffer[i].Key == view.Key)
                        view.Info = buffBuffer[i];
                }
            }
            RefreshBuffTooltipContent(view.Info);
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(view.Root);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        ItemSlot DisplayedItemSlot(Unit itemHero, int slotIndex) =>
            inspectedHeroFogged && restrictEnemyItems
                ? (hasSeenInspectHeroData && slotIndex < seenInspectInventory.Length ? seenInspectInventory[slotIndex] : default)
                : itemHero.Inventory[slotIndex];

        void OpenItemTooltip(int slotIndex, VisualElement anchor)
        {
            if (contextMenuSlot >= 0) return;
            var itemHero = economyHero ?? ownHero;
            if (itemHero == null || world == null || slotIndex < 0 || slotIndex >= ItemCatalog.TotalSlotCount) return;
            if (IsItemConcealed(itemHero, slotIndex) || DisplayedItemSlot(itemHero, slotIndex).IsEmpty) return;
            bool sameAnchor = anchor == positionedTooltipAnchor && hoveredItemSlot == slotIndex;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredItemSlot = slotIndex;
            RefreshItemTooltipContent(slotIndex);
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        internal void RefreshItemTooltipContent(int slotIndex)
        {
            var itemHero = economyHero ?? ownHero;
            if (itemHero == null || world == null || slotIndex < 0 || slotIndex >= ItemCatalog.TotalSlotCount) return;
            var item = DisplayedItemSlot(itemHero, slotIndex);
            if (item.IsEmpty || IsItemConcealed(itemHero, slotIndex)) { HideTooltip(); return; }

            bool isStash = slotIndex >= ItemCatalog.MainSlotCount;
            SetLabelText(tooltipTitle, ItemVisual.TitleOf(item.Id));
            SetLabelText(tooltipKey, IsReadOnlyInspect ? "ОСМОТР" : isStash ? "ТАЙНИК" : ItemCatalog.IsActive(item.Id) ? FormatItemKey(slotIndex) : "ПАССИВ");
            ApplyLvlBadge(ItemCatalog.CombatLevelOf(item.Id));

            SetDisplay(tooltipMeta, DisplayStyle.Flex);
            SetLabelText(tooltipType, ItemCatalog.IsRelic(item.Id) ? "Реликвия"
                : ItemCatalog.IsMegaItem(item.Id) ? "Мега-предмет"
                : ItemCatalog.IsActive(item.Id) ? "Активный предмет" : "Пассивный предмет");
            HudChrome.SetClass(tooltipType, "dmg-magical", false);
            HudChrome.SetClass(tooltipType, "dmg-pure", ItemCatalog.IsRelic(item.Id) || ItemCatalog.IsMegaItem(item.Id));
            HudChrome.SetClass(tooltipType, "dmg-adaptive", false);

            SetLabelText(tooltipCast, item.Charges > 0 ? $"Заряды: {item.Charges}" : "");
            SetDisplay(tooltipCast, item.Charges > 0 ? DisplayStyle.Flex : DisplayStyle.None);

            float baseCd = ItemCatalog.BaseCooldown(item.Id);
            float remaining = restrictEnemyItems ? 0f : ItemVisual.DisplayedCooldown(itemHero, item, out _);
            string cdText = remaining > 0f
                ? $"КД: {FormatTenths(remaining)} с"
                : baseCd > 0f ? $"КД: {baseCd:0.#} с" : "";
            SetLabelText(tooltipCd, cdText);
            SetDisplay(tooltipCd, string.IsNullOrEmpty(cdText) ? DisplayStyle.None : DisplayStyle.Flex);

            string body = item.Projected && item.Id == ItemId.ZelretchSword
                ? DescriptionBlocks.Create()
                    .Summary("Воссозданная копия (базовый эффект): сбрасывает перезарядку всех способностей и предметов героя, кроме комбо G.")
                    .Note("1 заряд · исчезает после использования · нельзя продать за золото.")
                    .ToString()
                : ItemVisual.DescribeItem(item.Id, inspectedHeroFogged ? null : world, inspectedHeroFogged ? null : itemHero) ?? "";
            if (item.Projected && item.Id != ItemId.ZelretchSword)
            {
                body = DescriptionBlocks.AppendHint(body,
                    ItemCatalog.BreaksAfterSingleUseWhenProjected(item.Id)
                        ? "Воссоздано Широ (Чёрный рынок) · 1 использование, затем ломается · нельзя продать за золото."
                        : "Воссоздано Широ · нельзя продать за золото.");
            }
            if (!IsReadOnlyInspect && economyHero != null && world != null)
            {
                string hint = null;
                int refund = world.GetSellRefund(economyHero, slotIndex, wholeStack: false);
                if (refund > 0)
                {
                    bool grace = IsSlotInSellGrace(item);
                    int graceSec = grace ? Mathf.Max(1, Mathf.CeilToInt(item.RefundRemaining)) : 0;
                    int pack = Mathf.Max(1, ItemCatalog.InitialCharges(item.Id));
                    if (ItemCatalog.IsStackable(item.Id) && item.Charges > pack)
                    {
                        int stackRefund = world.GetSellRefund(economyHero, slotIndex, wholeStack: true);
                        string unitSuffix = pack > 1 ? $"/{pack} зар." : "/шт.";
                        hint = grace
                            ? $"ПКМ: продать (+{refund:N0} зол., 100% · {graceSec} с · вся стопка +{stackRefund:N0} зол.)"
                            : $"ПКМ: продать (+{refund:N0} зол.{unitSuffix} · вся стопка +{stackRefund:N0} зол.)";
                    }
                    else
                    {
                        hint = grace
                            ? $"ПКМ: продать (+{refund:N0} зол., 100% · {graceSec} с)"
                            : $"ПКМ: продать (+{refund:N0} зол.)";
                    }
                }
                else if (!(isStash ? world.IsInOwnBase(economyHero) : world.IsInBaseShop(economyHero))
                    && !item.Projected && ItemCatalog.IsDroppable(item.Id) && ItemCatalog.IsSellable(item.Id))
                {
                    hint = isStash ? "ПКМ: меню (тайник доступен на своей базе)" : "ПКМ: меню (продажа только на базе)";
                }
                else if (ItemCatalog.IsDroppable(item.Id) && (!isStash || world.IsInOwnBase(economyHero)))
                {
                    hint = "ПКМ: выбросить предмет";
                }
                if (hint != null)
                    body = DescriptionBlocks.AppendHint(body, hint);
                if (world.CanUseItemSynthesis(economyHero) && ItemCatalog.HasSynthesisRecipeForIngredient(item.Id))
                {
                    var recipes = ItemCatalog.SynthesisRecipes;
                    int limit = world.IsInOwnBase(economyHero) ? ItemCatalog.TotalSlotCount : ItemCatalog.MainSlotCount;
                    for (int r = 0; r < recipes.Length; r++)
                    {
                        var partner = recipes[r].OtherOf(item.Id);
                        if (partner == ItemId.None) continue;
                        bool hasPartner = false;
                        for (int s = 0; s < limit; s++)
                            if (s != slotIndex && economyHero.Inventory[s].Id == partner) { hasPartner = true; break; }
                        body = DescriptionBlocks.AppendHint(body, hasPartner
                            ? $"Синтез Широ: перетащите на «{ItemVisual.TitleOf(partner)}» или ПКМ → «{ItemVisual.TitleOf(recipes[r].Result)}»."
                            : $"Синтез Широ: + «{ItemVisual.TitleOf(partner)}» → «{ItemVisual.TitleOf(recipes[r].Result)}».");
                    }
                }
                if (ItemCatalog.IsShareable(item.Id))
                {
                    bool hasAlly = false;
                    for (int i = 0; i < world.Units.Count; i++)
                    {
                        var u = world.Units[i];
                        if (u.Kind == UnitKind.Hero && world.AreAllies(u, economyHero) && u.Id != economyHero.Id)
                        {
                            hasAlly = true;
                            break;
                        }
                    }
                    if (hasAlly)
                        body = DescriptionBlocks.AppendHint(body, "Передача: перетащите на союзника (Shift — весь стак) или ПКМ.");
                }
            }
            SetTooltipBody(body);
        }

        void OpenGrailTooltip(int boon, VisualElement anchor)
        {
            var hero = economyHero ?? ownHero;
            if (hero == null || world == null) return;
            bool sameAnchor = anchor == positionedTooltipAnchor && hoveredGrailBoon == boon;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredGrailBoon = boon;
            RefreshGrailTooltipContent(boon);
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshGrailTooltipContent(int boon)
        {
            var hero = economyHero ?? ownHero;
            if (hero == null) return;
            var master = world?.GetMaster(hero);
            bool devours = master != null && MasterCore.DevoursOwnGrailShards(master.Loadout);
            bool defaultUpg = devours && boon == RoundState.BoonMasterUpgrade && master.MasterUpgraded;
            SetLabelText(tooltipTitle, ItemVisual.GrailBoonTitle(boon));
            SetLabelText(tooltipKey, defaultUpg ? "ПО УМОЛЧАНИЮ" : devours ? "ПОГЛОЩАЕТСЯ" : hero.HasGrailBoon(boon) ? "ВЗЯТО" : "1 ОСКОЛОК");
            ApplyLvlBadge(0);
            SetDisplay(tooltipMeta, DisplayStyle.None);
            string body = ItemVisual.GrailBoonDescription(boon);
            if (devours)
            {
                string extra = defaultUpg
                    ? "Тёмная Сакура улучшена по умолчанию — осколок Грааля для улучшения не требуется."
                    : "Тёмная Сакура автоматически пожирает все осколки Грааля своего игрока: дары Грааля недоступны, вместо этого каждый осколок навсегда даёт +1 к максимальным печатям и +1 печать сразу.";
                body = string.IsNullOrEmpty(body) ? extra : $"{body}\n{DescriptionBlocks.Create().Note(extra)}";
            }
            SetTooltipBody(body);
        }

        void OpenQuickBuyEntryTooltip(ShopPinEntry entry, VisualElement anchor, int stickySlot)
        {
            if (entry.IsEmpty || anchor == null) return;
            int mode = stickySlot >= 0 ? 2 + stickySlot : 1;
            switch (entry.Kind)
            {
                case ShopPinKind.BaseItem:
                    OpenShopItemTooltip(entry.Item, anchor, mode);
                    break;
                case ShopPinKind.HeroRelic:
                    OpenRelicOfferTooltip(anchor, mode);
                    break;
                case ShopPinKind.MasterSeal:
                    OpenMasterServiceTooltip(anchor, isRefresh: false, mode);
                    break;
                case ShopPinKind.MasterRefresh:
                    OpenMasterServiceTooltip(anchor, isRefresh: true, mode);
                    break;
            }
        }

        string AppendQuickBuyTooltipHint(string body)
        {
            if (hoveredQuickBuyMode == 1)
            {
                string key = GameSettings.Current.GetActionBind(ActionBinding.QuickBuy).FormatShort();
                string keyPart = !string.IsNullOrEmpty(key) ? $" · {key} — купить след." : "";
                return DescriptionBlocks.AppendHint(body, $"Быстрая покупка: ЛКМ — купить · ПКМ — убрать · Alt+ЛКМ — в чат{keyPart}");
            }
            if (hoveredQuickBuyMode >= 2)
            {
                int stickySlot = hoveredQuickBuyMode - 2;
                string key = GameSettings.Current.GetActionBind(GameSettings.GetStickyBuyAction(stickySlot)).FormatShort();
                string keyPart = !string.IsNullOrEmpty(key) ? $" · {key} — купить" : "";
                return DescriptionBlocks.AppendHint(body, $"Закреплённый слот {stickySlot + 1}: ЛКМ — купить · ПКМ — открепить · перетащить — поменять{keyPart}");
            }
            return body;
        }

        void OpenRelicOfferTooltip(VisualElement anchor, int quickBuyMode = 0)
        {
            var hero = economyHero ?? ownHero;
            if (hero == null || world == null) return;
            bool sameAnchor = anchor == positionedTooltipAnchor && hoveredRelicOffer && hoveredQuickBuyMode == quickBuyMode;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredRelicOffer = true;
            hoveredRelicOfferAnchor = anchor;
            hoveredQuickBuyMode = quickBuyMode;
            RefreshRelicOfferTooltipContent();
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void OpenShopItemTooltip(ItemId itemId, VisualElement anchor, int quickBuyMode = 0)
        {
            var hero = economyHero ?? ownHero;
            if (hero == null || world == null) return;
            bool sameAnchor = anchor == positionedTooltipAnchor && hoveredShopItem == itemId && hoveredQuickBuyMode == quickBuyMode;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredShopItem = itemId;
            hoveredShopAnchor = anchor;
            hoveredQuickBuyMode = quickBuyMode;
            RefreshShopItemTooltipContent(itemId);
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshShopItemTooltipContent(ItemId itemId)
        {
            var hero = economyHero ?? ownHero;
            if (hero == null || world == null) return;
            SetLabelText(tooltipTitle, ItemVisual.TitleOf(itemId));
            bool inBaseShop = world.IsInBaseShop(hero);
            bool inOwnBase = world.IsInOwnBase(hero);
            int shownCost = ItemCatalog.IsBaseShopItem(itemId) ? world.GetBaseShopItemCost(hero, itemId) : ItemCatalog.Cost(itemId);
            SetLabelText(tooltipKey, $"{shownCost:N0} з.");
            ApplyLvlBadge(ItemCatalog.CombatLevelOf(itemId));
            SetDisplay(tooltipMeta, DisplayStyle.Flex);
            string shopKind = ItemCatalog.IsBuyableAnywhere(itemId) ? "Расходник (вне базы ×1.5)"
                : ItemCatalog.IsBaseShopItem(itemId) ? "Лавка базы"
                : "Чёрный рынок";
            SetLabelText(tooltipType, shopKind);
            HudChrome.SetClass(tooltipType, "dmg-magical", false);
            HudChrome.SetClass(tooltipType, "dmg-pure", false);
            HudChrome.SetClass(tooltipType, "dmg-adaptive", false);
            byte initCharges = ItemCatalog.InitialCharges(itemId);
            SetLabelText(tooltipCast, initCharges > 0 ? $"Заряды: {initCharges}" : "");
            SetDisplay(tooltipCast, initCharges > 0 ? DisplayStyle.Flex : DisplayStyle.None);
            float baseCd = ItemCatalog.BaseCooldown(itemId);
            SetLabelText(tooltipCd, baseCd > 0f ? $"КД: {baseCd:0.#} с" : "");
            SetDisplay(tooltipCd, baseCd > 0f ? DisplayStyle.Flex : DisplayStyle.None);
            string body = ItemVisual.DescribeItem(itemId, world, hero) ?? "";
            if (ItemCatalog.HasShopStock(itemId))
            {
                int stock = world.GetShopItemStock(hero.Team, itemId, out int maxStock, out float restockRem);
                int restockSec = stock < maxStock ? Mathf.Max(1, Mathf.CeilToInt(restockRem)) : 0;
                string stockHint = restockSec > 0
                    ? $"В наличии у команды: {stock}/{maxStock} · +1 через {restockSec}\u00A0с"
                    : $"В наличии у команды: {stock}/{maxStock}";
                body = DescriptionBlocks.AppendHint(body, stockHint);
            }
            if (!inBaseShop)
            {
                if (ItemCatalog.IsBuyableAnywhere(itemId))
                {
                    int baseCost = world.GetBaseShopBaseCost(hero, itemId);
                    body = DescriptionBlocks.AppendHint(body, $"Вне базы: наценка ×1.5 (на базе {baseCost:N0}\u00A0з.) · только в основной инвентарь.");
                    if (!world.CanReceiveItem(hero, itemId, projected: false, allowStash: false))
                        body = DescriptionBlocks.AppendHint(body, "Нет свободного слота в инвентаре.");
                }
                else
                {
                    body = DescriptionBlocks.AppendHint(body, "Покупка доступна только на базе (своей или чужой).");
                }
            }
            else if (!inOwnBase && !world.CanReceiveItem(hero, itemId, projected: false, allowStash: false))
            {
                body = DescriptionBlocks.AppendHint(body, "На чужой базе тайник недоступен — нужен свободный слот в инвентаре.");
            }
            body = AppendQuickBuyTooltipHint(body);
            SetTooltipBody(body);
        }

        internal void OpenMasterServiceTooltip(VisualElement anchor, bool isRefresh, int quickBuyMode = 0)
        {
            var hero = economyHero ?? ownHero;
            if (hero == null || world == null) return;
            bool sameAnchor = anchor == positionedTooltipAnchor && hoveredMasterService && hoveredMasterServiceIsRefresh == isRefresh && hoveredQuickBuyMode == quickBuyMode;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredMasterService = true;
            hoveredMasterServiceIsRefresh = isRefresh;
            hoveredMasterServiceAnchor = anchor;
            hoveredQuickBuyMode = quickBuyMode;
            RefreshMasterServiceTooltipContent(isRefresh);
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(anchor);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshMasterServiceTooltipContent(bool isRefresh)
        {
            var hero = economyHero ?? ownHero;
            if (hero == null || world == null) return;
            int cost = isRefresh ? world.GetMasterRefreshSealsCost(hero) : world.GetMasterSealShopCost(hero);
            SetLabelText(tooltipTitle, isRefresh ? "Сброс КД печатей" : "Командное заклинание");
            SetLabelText(tooltipKey, $"{cost:N0} з.");
            ApplyLvlBadge(0);
            SetDisplay(tooltipMeta, DisplayStyle.Flex);
            SetLabelText(tooltipType, "Лавка базы");
            HudChrome.SetClass(tooltipType, "dmg-magical", false);
            HudChrome.SetClass(tooltipType, "dmg-pure", false);
            HudChrome.SetClass(tooltipType, "dmg-adaptive", false);
            SetLabelText(tooltipCast, "");
            SetDisplay(tooltipCast, DisplayStyle.None);
            SetLabelText(tooltipCd, "");
            SetDisplay(tooltipCd, DisplayStyle.None);
            string body = isRefresh
                ? DescriptionBlocks.Create()
                    .Summary("Мгновенно сбрасывает перезарядку только базовых Командных Печатей Мастера (Q / W / E / D).")
                    .Note("Не сбрасывает уникальные способности Мастера (F / R) и пассивную регенерацию печатей.")
                    .ToString()
                : DescriptionBlocks.Create()
                    .Summary("Восстанавливает +1 Командную Печать Мастера (не выше максимума).")
                    .ToString();
            if (!world.IsInBaseShop(hero))
                body = DescriptionBlocks.AppendHint(body, "Покупка доступна только на базе (своей или чужой).");
            body = AppendQuickBuyTooltipHint(body);
            SetTooltipBody(body);
        }

        void OpenBloodlustTooltip()
        {
            if (world == null || unit == null || inspectedFogged || !bloodlustBar.HasState) return;
            bool sameAnchor = bloodlustBar == positionedTooltipAnchor && hoveredBloodlustBar;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredBloodlustBar = true;
            RefreshBloodlustTooltipContent();
            if (!hoveredBloodlustBar) return;
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(bloodlustBar);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshBloodlustTooltipContent()
        {
            bool isOwnerViewer = ownHero != null && unit != null && unit.Id == ownHero.Id;
            if (world == null || unit == null || inspectedFogged
                || !world.TryGetSecondaryResourceBar(unit, out var secRes, isOwnerViewer)
                || secRes.Style != ResourceBarStyle.Bloodlust || secRes.Max <= 0f)
            {
                HideTooltip();
                return;
            }

            int bonusMask = Mathf.RoundToInt(secRes.Reserve);
            bool dmgDone = (bonusMask & 1) != 0;
            bool killDone = (bonusMask & 2) != 0;
            bool sated = dmgDone && killDone;
            float maxVal = Mathf.Max(1f, secRes.Max);
            int dealt = Mathf.Clamp(Mathf.FloorToInt(secRes.Value + 0.001f), 0, Mathf.Max(1, Mathf.RoundToInt(maxVal)));
            int threshold = Mathf.Max(1, Mathf.RoundToInt(maxVal));
            float bonusSec = secRes.Threshold1 > 0f ? secRes.Threshold1 : 5f;
            float intervalSec = secRes.Threshold2;
            float baseCdSec = secRes.Threshold3;
            float maxBaseCdSec = secRes.StepTick;
            float nextTickRem = secRes.CooldownRemaining;

            SetLabelText(tooltipTitle, sated ? "Жажда крови · Утолена" : "Жажда крови");
            SetLabelText(tooltipKey, sated ? "2 / 2" : (dmgDone || killDone ? "1 / 2" : "0 / 2"));
            ApplyLvlBadge(0);
            SetDisplay(tooltipMeta, DisplayStyle.Flex);
            SetLabelText(tooltipType, "Условия раунда");
            HudChrome.SetClass(tooltipType, "dmg-magical", false);
            HudChrome.SetClass(tooltipType, "dmg-pure", sated);
            HudChrome.SetClass(tooltipType, "dmg-adaptive", false);
            SetLabelText(tooltipCast, "");
            SetDisplay(tooltipCast, DisplayStyle.None);
            SetLabelText(tooltipCd, "");
            SetDisplay(tooltipCd, DisplayStyle.None);

            var b = DescriptionBlocks.Create()
                .Summary(sated
                    ? "Оба условия раунда выполнены. Базовый интервал пассивного роста безумия увеличен до конца матча."
                    : "В одном раунде можно выполнить оба условия независимо: нанести достаточно урона по героям и убить вражеского героя — каждое увеличивает базовую перезарядку стака на +5 с.")
                .Stat("Урон по героям", dmgDone
                    ? $"{DescriptionBlocks.Guard("выполнено")} {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Sec(bonusSec, "0.#")} к базе)")}"
                    : $"{DescriptionBlocks.Val($"{dealt:N0} / {threshold:N0}".Replace(',', ' '))} {DescriptionBlocks.Muted($"→ +{DescriptionBlocks.Sec(bonusSec, "0.#")} к базе")}")
                .Stat("Убийство героя", killDone
                    ? $"{DescriptionBlocks.Guard("выполнено")} {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Sec(bonusSec, "0.#")} к базе)")}"
                    : $"{DescriptionBlocks.Ctrl("не выполнено")} {DescriptionBlocks.Muted($"→ +{DescriptionBlocks.Sec(bonusSec, "0.#")} к базе")}")
                .Stat("База интервала", maxBaseCdSec > 0f
                    ? $"{DescriptionBlocks.Accent($"{baseCdSec:0.#} / {maxBaseCdSec:0} с")} {DescriptionBlocks.Muted($"(до +{DescriptionBlocks.Sec(bonusSec * 2f, "0.#")} за раунд)")}"
                    : $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Sec(bonusSec, "0.#")}")} {DescriptionBlocks.Muted("за каждое условие")}");
            if (intervalSec > 0.1f)
            {
                string nextPart = nextTickRem > 0.05f
                    ? $" {DescriptionBlocks.Muted($"(до следующего тика {nextTickRem:0.#} с)")}"
                    : "";
                b.Stat("Пассивный тик", $"{DescriptionBlocks.Val($"раз в {intervalSec:0.#} с")}{nextPart}");
            }
            b.Note("Очки Нанаи тикают даже после смерти (везде, кроме Пустоты и Поместья Тоно). Условия сбрасываются каждый раунд.");
            SetTooltipBody(b.ToString());
        }

        void OpenMadnessTooltip()
        {
            if (world == null || unit == null || inspectedFogged || !madnessBar.HasState) return;
            bool sameAnchor = madnessBar == positionedTooltipAnchor && hoveredMadnessBar;
            ClearTooltipHoverState();
            if (!sameAnchor) ResetTooltipPosition();
            hoveredMadnessBar = true;
            RefreshMadnessTooltipContent();
            if (!hoveredMadnessBar) return;
            SetDisplay(tooltip, DisplayStyle.Flex);
            PositionTooltipAbove(madnessBar);
            nextTooltipRefresh = Time.unscaledTime + 0.1f;
        }

        void RefreshMadnessTooltipContent()
        {
            bool isOwnerViewer = ownHero != null && unit != null && unit.Id == ownHero.Id;
            if (world == null || unit == null || inspectedFogged
                || !world.TryGetResourceBar(unit, out var res, isOwnerViewer)
                || res.Style != ResourceBarStyle.Nanaya || res.Threshold2 <= 0f || res.Max <= 0f)
            {
                HideTooltip();
                return;
            }

            int stacks = Mathf.Clamp(Mathf.RoundToInt(res.Value), 0, Mathf.Max(1, Mathf.RoundToInt(res.Max)));
            int max = Mathf.Max(1, Mathf.RoundToInt(res.Max));
            int t1 = Mathf.RoundToInt(res.Threshold2);
            int t2 = Mathf.RoundToInt(res.Threshold3);
            float interval = Mathf.Max(0.1f, res.StepTick);
            float rem = Mathf.Clamp(res.CooldownRemaining, 0f, interval);
            bool running = madnessBar.IsTickRunning;
            bool urgent = running && stacks < max && rem <= 5f;

            SetLabelText(tooltipTitle, "Импульс Нанаи · +1 тик");
            SetLabelText(tooltipKey, stacks >= max ? "МАКС" : !running ? "ПАУЗА" : rem < 10f ? $"+1 · {rem:0.0} с" : $"+1 · {Mathf.CeilToInt(rem)} с");
            ApplyLvlBadge(0);
            SetDisplay(tooltipMeta, DisplayStyle.Flex);
            SetLabelText(tooltipType, "Пассивное накопление");
            HudChrome.SetClass(tooltipType, "dmg-magical", false);
            HudChrome.SetClass(tooltipType, "dmg-pure", urgent || stacks >= t2);
            HudChrome.SetClass(tooltipType, "dmg-adaptive", false);
            SetLabelText(tooltipCast, "");
            SetDisplay(tooltipCast, DisplayStyle.None);
            SetLabelText(tooltipCd, "");
            SetDisplay(tooltipCd, DisplayStyle.None);

            string nextStr = stacks >= max
                ? DescriptionBlocks.Ctrl("достигнут предел")
                : !running
                    ? DescriptionBlocks.Muted("на паузе (закуп, подготовка дуэли, Пустота или видение)")
                    : urgent
                        ? $"{DescriptionBlocks.Ctrl($"через {rem:0.0} с")} {DescriptionBlocks.Muted($"(интервал {interval:0.#} с)")}"
                        : $"{DescriptionBlocks.Accent($"через {rem:0.#} с")} {DescriptionBlocks.Muted($"(интервал {interval:0.#} с)")}";

            var b = DescriptionBlocks.Create()
                .Summary("В 3-м пути очки Нанаи пассивно растут на +1 по таймеру и от ошибок в видениях. При достижении 100 очков путь обрывается пробуждением в Чистого Нанаю.")
                .Stat("Текущий заряд", $"{DescriptionBlocks.Val($"{stacks} / {max}")} {DescriptionBlocks.Muted($"({t1}+: +5%, {t2}+: +10% к шансу Поместья)")}")
                .Stat("Следующий +1", nextStr)
                .Stat("Интервал тика", $"{DescriptionBlocks.Val($"раз в {interval:0.#} с")} {DescriptionBlocks.Muted("(ускоряется с раундами и каждыми 10 очками сверх 50)")}")
                .Note("Очки Нанаи тикают даже после смерти (везде, кроме Пустоты и Поместья Тоно). Утоляйте Жажду крови (урон по героям и убийство по +5 с к базовому интервалу), чтобы сдерживать пассивный рост.");
            SetTooltipBody(b.ToString());
        }

        void RefreshRelicOfferTooltipContent()
        {
            var hero = economyHero ?? ownHero;
            if (hero == null || world == null) return;
            var relicId = ItemCatalog.RelicForHero(hero.Loadout);
            SetLabelText(tooltipTitle, relicId != ItemId.None ? ItemVisual.TitleOf(relicId) : "Реликвия героя");
            SetLabelText(tooltipKey, $"{world.GetHeroRelicCost(hero):N0} з.");
            ApplyLvlBadge(0);
            SetDisplay(tooltipMeta, DisplayStyle.Flex);
            SetLabelText(tooltipType, "Реликвия");
            HudChrome.SetClass(tooltipType, "dmg-magical", false);
            HudChrome.SetClass(tooltipType, "dmg-pure", true);
            HudChrome.SetClass(tooltipType, "dmg-adaptive", false);
            SetLabelText(tooltipCast, "");
            SetDisplay(tooltipCast, DisplayStyle.None);
            SetLabelText(tooltipCd, "");
            SetDisplay(tooltipCd, DisplayStyle.None);
            string body = relicId != ItemId.None
                ? ItemVisual.DescribeItem(relicId, world, hero)
                : DescriptionBlocks.Create()
                    .Summary("Персональная реликвия героя, открывающая комбо G.")
                    .Note("Покупается в лавке на базе.")
                    .ToString();
            if (!world.IsInBaseShop(hero))
                body = DescriptionBlocks.AppendHint(body, "Покупка доступна только на базе (своей или чужой).");
            else if (!world.IsInOwnBase(hero) && relicId != ItemId.None && !hero.HasItem(relicId)
                && !world.CanReceiveItem(hero, relicId, projected: false, allowStash: false))
                body = DescriptionBlocks.AppendHint(body, "На чужой базе тайник недоступен — нужен свободный слот в инвентаре.");
            body = AppendQuickBuyTooltipHint(body);
            SetTooltipBody(body);
        }

        void RefreshBuffTooltipContent(HudBuffInfo info)
        {
            SetLabelText(tooltipTitle, info.Title ?? "Эффект");
            SetLabelText(tooltipKey, info.Kind == HudBuffKind.Debuff ? "ДЕБАФФ" : "ЭФФЕКТ");
            ApplyLvlBadge(info.CombatLevel);

            if (info.Remaining > 0.05f)
            {
                SetDisplay(tooltipMeta, DisplayStyle.Flex);
                SetLabelText(tooltipType, info.Kind == HudBuffKind.Debuff ? "Отрицательный" : "Положительный");
                HudChrome.SetClass(tooltipType, "dmg-magical", false);
                HudChrome.SetClass(tooltipType, "dmg-pure", info.Kind == HudBuffKind.Parry);
                HudChrome.SetClass(tooltipType, "dmg-adaptive", false);
                SetDisplay(tooltipCast, DisplayStyle.None);
                SetDisplay(tooltipCd, DisplayStyle.Flex);
                SetLabelText(tooltipCd, $"Осталось: {FormatTenths(info.Remaining)} с");
            }
            else
            {
                SetDisplay(tooltipMeta, DisplayStyle.None);
            }
            SetTooltipBody(info.Description ?? "");
        }

        void ApplyLvlBadge(int level, bool showZero = false)
        {
            bool hidden = level < 0 || (level == 0 && !showZero);
            int nextIdx = hidden ? -1 : Mathf.Clamp(level, 0, 6);
            bool needsClassSync = nextIdx != appliedTooltipLvlIdx
                || (nextIdx >= 0 && !tooltipLvl.ClassListContains(LvlClasses[nextIdx]));
            if (needsClassSync)
            {
                for (int i = 0; i < LvlClasses.Length; i++)
                    HudChrome.SetClass(tooltipLvl, LvlClasses[i], i == nextIdx);
                appliedTooltipLvlIdx = nextIdx;
            }

            if (hidden)
            {
                SetDisplay(tooltipLvl, DisplayStyle.None);
                return;
            }
            SetLabelText(tooltipLvl, level >= 6 ? "LVL ∞" : $"LVL {level}");
            SetDisplay(tooltipLvl, DisplayStyle.Flex);
        }

        void PositionTooltipAbove(VisualElement anchor, bool isRefresh = false)
        {
            if (anchor == null || hudRoot == null || tooltip == null) return;
            float resolvedW = tooltip.resolvedStyle.width;
            float resolvedH = tooltip.resolvedStyle.height;
            bool measured = resolvedW > 10f && resolvedH > 10f;
            if (isRefresh && positionedTooltipAnchor == anchor && !float.IsNaN(lastTooltipLeft) && measured
                && Mathf.Abs(resolvedW - lastTooltipMeasuredW) <= 2f && Mathf.Abs(resolvedH - lastTooltipMeasuredH) <= 2f)
                return;

            var rootBounds = hudRoot.worldBound;
            var anchorBounds = GetUnscaledWorldBound(anchor);
            if (rootBounds.width <= 0f || anchorBounds.width <= 0f) return;

            float tooltipWidth = resolvedW > 10f ? resolvedW : 432f;
            float tooltipHeight = resolvedH > 10f ? resolvedH : 200f;
            float left;
            float bottom;
            bool shopPopoverAnchor = shopOpen
                && (hoveredShopItem != ItemId.None || hoveredMasterService || hoveredRelicOffer)
                && relicShopPanel != null && relicShopPanel.worldBound.width > 10f
                && relicShopPanel.Contains(anchor);
            bool leftRailAnchor = !shopPopoverAnchor && shownFpModeHud && (anchorBounds.xMax - rootBounds.xMin) < 220f;
            if (shopPopoverAnchor)
            {
                var shopBounds = relicShopPanel.worldBound;
                float desiredLeft = shopBounds.xMin - rootBounds.xMin - tooltipWidth - 10f;
                left = Mathf.Round(Mathf.Clamp(desiredLeft, 12f, Mathf.Max(12f, rootBounds.width - tooltipWidth - 12f)));
                float desiredBottom = rootBounds.yMax - (anchorBounds.center.y + tooltipHeight * 0.5f);
                float maxBottom = Mathf.Max(14f, rootBounds.height - tooltipHeight - 14f);
                bottom = Mathf.Round(Mathf.Clamp(desiredBottom, 14f, maxBottom));
            }
            else if (leftRailAnchor)
            {
                float railRight = deck != null && deck.worldBound.width > 10f
                    ? Mathf.Max(anchorBounds.xMax, deck.worldBound.xMax)
                    : anchorBounds.xMax;
                left = Mathf.Round(Mathf.Clamp(railRight - rootBounds.xMin + 12f, 12f, Mathf.Max(12f, rootBounds.width - tooltipWidth - 12f)));
                float desiredBottom = rootBounds.yMax - (anchorBounds.center.y + tooltipHeight * 0.5f);
                float maxBottom = Mathf.Max(14f, rootBounds.height - tooltipHeight - 14f);
                bottom = Mathf.Round(Mathf.Clamp(desiredBottom, 14f, maxBottom));
            }
            else
            {
                float centerX = anchorBounds.center.x - rootBounds.xMin;
                left = Mathf.Round(Mathf.Clamp(centerX - tooltipWidth * 0.5f, 12f, Mathf.Max(12f, rootBounds.width - tooltipWidth - 12f)));
                float desiredBottom = Mathf.Max(140f, rootBounds.yMax - anchorBounds.yMin + 8f);
                float maxBottom = Mathf.Max(14f, rootBounds.height - tooltipHeight - 14f);
                bottom = Mathf.Round(Mathf.Min(desiredBottom, maxBottom));
            }

            positionedTooltipAnchor = anchor;
            if (measured)
            {
                lastTooltipMeasuredW = resolvedW;
                lastTooltipMeasuredH = resolvedH;
            }

            bool writeLeft = float.IsNaN(lastTooltipLeft) || Mathf.Abs(left - lastTooltipLeft) > 2f;
            bool writeBottom = float.IsNaN(lastTooltipBottom) || Mathf.Abs(bottom - lastTooltipBottom) > 2f;
            if (!writeLeft && !writeBottom) return;

            if (tooltip.style.top.keyword != StyleKeyword.Auto)
                tooltip.style.top = StyleKeyword.Auto;
            if (writeLeft)
            {
                lastTooltipLeft = left;
                tooltip.style.left = left;
            }
            if (writeBottom)
            {
                lastTooltipBottom = bottom;
                tooltip.style.bottom = bottom;
            }
        }

        static string FormatTenths(float value) => HudFormat.Tenth(value);

        static string FormatWholeInt(int value) => HudFormat.Int(value);

        static string StateBadge(Unit u, out bool danger, out bool buffed)
        {
            danger = false;
            buffed = false;
            if (u == null) return "ОЖИДАНИЕ";
            if (!u.IsAlive) { danger = true; return "ПОГИБ"; }
            if (u.Kind == UnitKind.Master)
            {
                if (u.MasterState == MasterState.Downed) { danger = true; return MasterCore.IsPermanentlyDead(u) ? "УБИТ" : "ПОВЕРЖЕН"; }
                if (u.MasterState == MasterState.LenLastStand) { buffed = true; return "СОН"; }
                if (u.IsStunned) { danger = true; return "СТАН"; }
                if (u.IsSilenced) { danger = true; return "НЕМОТА"; }
                if (u.IsRooted) { danger = true; return "ОБЕЗДВИЖЕН"; }
                if (u.IsInvisible) { buffed = true; return "ИНВИЗ"; }
                return u.MasterState == MasterState.Active ? "В БОЮ" : "В ЗАПАСЕ";
            }
            if (u.IsComboProtected || u.IsProtected) { buffed = true; return "НЕУЯЗВИМ"; }
            if (u.IsStunned) { danger = true; return "СТАН"; }
            if (u.IsSilenced) { danger = true; return "НЕМОТА"; }
            if (u.IsRooted) { danger = true; return "ОБЕЗДВИЖЕН"; }
            if (u.IsInvisible) { buffed = true; return "ИНВИЗ"; }
            return null;
        }
    }
}
