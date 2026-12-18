using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class HeroPanel
    {
        VisualElement portraitFallback, comboFallback;

        void UpdateSlot(Slot slot, float now)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count) return;

            bool visible = inspectedFogged || world.IsSlotVisible(unit, slot.AbilityIndex);
            HudChrome.SetDisplay(slot.Root, visible);
            if (!visible)
            {
                if (hoveredSlot == slot) HideTooltip();
                if (playerInput != null && playerInput.HoveredSlot == slot.SlotIndex) playerInput.HoveredSlot = -1;
                return;
            }

            var baseAbility = unit.Abilities[slot.AbilityIndex];
            Ability ability;
            AbilityVisual look;
            if (inspectedFogged)
            {
                ability = baseAbility;
                look = AbilityVisual.For(baseAbility, boosted: false);
            }
            else
            {
                look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out ability);
            }
            bool recast = !inspectedFogged && ability != baseAbility;
            bool passive = ability.IsPassiveFor(inspectedFogged ? null : unit);
            bool toggled = !inspectedFogged && ability.IsToggleOn(unit);
            bool casting = !inspectedFogged && unit.Casting == ability;
            bool lockedByRelic = !inspectedFogged && ability.IsLocked(world, unit);
            bool hideEnemyCd = isInspecting && ownHero != null && unit.Team != ownHero.Team && !(net != null && net.CanPreview);
            bool spent = !inspectedFogged && !lockedByRelic && !hideEnemyCd && ability.IsExhausted(world, unit);
            int queued = hideEnemyCd || inspectedFogged ? 0 : world.QueuedCountForSlot(unit, slot.AbilityIndex);
            bool usable = passive || casting || queued > 0 || (!lockedByRelic && (hideEnemyCd || inspectedFogged || ability.CanUseInCurrentState(world, unit)));

            var icon = look?.IconTexture;
            if (icon != slot.ShownIcon)
            {
                slot.ShownIcon = icon;
                slot.Image.style.backgroundImage = icon != null
                    ? new StyleBackground(icon)
                    : new StyleBackground(StyleKeyword.None);
            }
            HudChrome.SetDisplay(slot.Fallback, icon == null);

            float remaining = 0f, cdTotal = 0f;
            if (!hideEnemyCd && !inspectedFogged)
                ability.GetDisplayedCooldown(world, unit, out remaining, out cdTotal);
            else
                cdTotal = ability.EffectiveCooldown(inspectedFogged ? null : unit);
            var (chargeRem, chargeTotal) = hideEnemyCd || inspectedFogged ? (0f, 0f) : ability.ChargeCooldown;
            bool chargeActive = chargeRem > 0f && chargeTotal > 0f;
            bool showingChargeAsMainCd = false;
            if (!hideEnemyCd && !inspectedFogged && remaining <= 0f && !usable && !spent && chargeActive)
            {
                remaining = chargeRem;
                cdTotal = chargeTotal;
                showingChargeAsMainCd = true;
            }
            float cdFraction = cdTotal > 0f ? remaining / cdTotal : 0f;
            float castFraction = casting ? ability.CastFraction(unit) : -1f;
            float activeWindow = hideEnemyCd || inspectedFogged ? -1f : ability.ActiveWindowFraction(world, unit, out _);
            float chargeFraction = chargeActive && !showingChargeAsMainCd ? Mathf.Clamp01(1f - chargeRem / chargeTotal) : -1f;
            slot.Progress.SetProgress(cdFraction, castFraction, activeWindow, chargeFraction);

            bool duelMasterLocked = !inspectedFogged && !passive && unit.Kind == UnitKind.Master && world.IsMasterAbilityLockedInDuel(unit, ability);
            bool passiveOff = !inspectedFogged && ability is MasterProvisionPassive rProv
                && rProv.MasterType == Loadouts.Rin && unit.MasterUpgraded && rProv.DisableZelretchComboRefresh;
            string text = lockedByRelic ? "РЕЛ."
                : duelMasterLocked ? "БЛОК"
                : spent ? "ИСП."
                : casting ? FormatTenths(ability.CastDisplayValue(unit))
                : remaining >= 1f ? FormatWholeInt(Mathf.CeilToInt(remaining))
                : remaining > 0f ? FormatTenths(remaining)
                : passiveOff ? "G✕" : "";
            if (text != slot.ShownCooldown) slot.Cooldown.text = slot.ShownCooldown = text;

            string chargeText = chargeActive && !showingChargeAsMainCd
                ? (chargeRem >= 1f ? FormatWholeInt(Mathf.CeilToInt(chargeRem)) : FormatTenths(chargeRem))
                : "";
            if (chargeText != slot.ShownChargeTimer)
            {
                slot.ShownChargeTimer = chargeText;
                slot.ChargeTimer.text = chargeText;
                HudChrome.SetDisplay(slot.ChargeTimer, !string.IsNullOrEmpty(chargeText));
            }

            var (curCount, maxCount) = hideEnemyCd || inspectedFogged ? (0, 0) : ability.SlotCounter(unit);
            bool duelFreeSeal = !inspectedFogged && !hideEnemyCd && unit.Kind == UnitKind.Master
                && world.Rounds.Duel.IsFighting && !world.IsMasterAbilityLockedInDuel(unit, ability)
                && ability is MasterAbilityBase mbDuel && mbDuel.IsCommonSeal && !spent;
            int sealCost = maxCount != 0 ? 0
                : duelFreeSeal ? -1
                : (ability is MasterAbilityBase mbCost ? mbCost.EffectiveManaCost(inspectedFogged ? null : world, inspectedFogged ? null : unit) : 0);
            if (curCount != slot.ShownCountCur || maxCount != slot.ShownCountMax || sealCost != slot.ShownSealCost)
            {
                slot.ShownCountCur = curCount;
                slot.ShownCountMax = maxCount;
                slot.ShownSealCost = sealCost;
                string counterText = maxCount < 0 ? "∞" : maxCount > 0 ? $"{curCount}/{maxCount}" : sealCost < 0 ? "1×" : sealCost > 0 ? FormatWholeInt(sealCost) : "";
                slot.ShownCounter = counterText;
                slot.Counter.text = counterText;
                SetDisplay(slot.Counter, !string.IsNullOrEmpty(counterText) ? DisplayStyle.Flex : DisplayStyle.None);
            }

            if (queued != slot.ShownQueued)
            {
                slot.ShownQueued = queued;
                string queueText = queued > 1 ? FormatQueueCount(queued) : queued == 1 ? "ОЧЕР" : "";
                slot.ShownQueue = queueText;
                slot.QueueBadge.text = queueText;
                SetDisplay(slot.QueueBadge, queued > 0 ? DisplayStyle.Flex : DisplayStyle.None);
            }

            var alt = hideEnemyCd || inspectedFogged ? null : (ability.AltSlotAbility(world, unit) ?? baseAbility.AltSlotAbility(world, unit));
            HudChrome.SetClass(slot.AltPip, "alt-ready", alt != null && alt.IsReady);
            HudChrome.SetClass(slot.AltPip, "alt-cooling", alt != null && !alt.IsReady);

            HudChrome.SetDisplay(slot.Keycap, !IsReadOnlyInspect && !passive);

            HudChrome.SetClass(slot.Root, "passive", passive);
            HudChrome.SetClass(slot.Root, "passive-off", passiveOff);
            HudChrome.SetClass(slot.Root, "recast", recast && !toggled);
            HudChrome.SetClass(slot.Root, "toggled", toggled);
            HudChrome.SetClass(slot.Root, "casting", casting);
            HudChrome.SetClass(slot.Root, "cooling", remaining > 0f);
            HudChrome.SetClass(slot.Root, "spent", spent);
            HudChrome.SetClass(slot.Root, "locked", !usable && remaining <= 0f && !spent);
            HudChrome.SetClass(slot.Root, "armed", !IsReadOnlyInspect && playerInput != null && playerInput.ArmedSlot == slot.SlotIndex);
            HudChrome.SetClass(slot.Root, "rejected", !IsReadOnlyInspect && now < slot.RejectUntil);
        }

        void UpdateComboBanner(Slot slot, float now)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count)
            {
                HudChrome.SetDisplay(comboCol, DisplayStyle.None);
                HudChrome.SetDisplay(comboDivider, DisplayStyle.None);
                return;
            }
            bool visible = inspectedFogged || world.IsSlotVisible(unit, slot.AbilityIndex);
            HudChrome.SetDisplay(comboCol, visible);
            HudChrome.SetDisplay(comboDivider, visible);
            if (!visible)
            {
                if (hoveredSlot == slot) HideTooltip();
                return;
            }

            Ability ability;
            AbilityVisual look;
            if (inspectedFogged)
            {
                ability = unit.Abilities[slot.AbilityIndex];
                look = AbilityVisual.For(ability, boosted: false);
            }
            else
            {
                look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out ability);
            }
            if (look?.IconTexture != null && look.IconTexture != slot.ShownIcon)
            {
                slot.ShownIcon = look.IconTexture;
                comboArt.style.backgroundImage = new StyleBackground(look.IconTexture);
            }
            HudChrome.SetDisplay(comboFallback, slot.ShownIcon == null && comboArt?.style.backgroundImage.keyword == StyleKeyword.None);

            bool hideEnemyCd = isInspecting && ownHero != null && unit.Team != ownHero.Team && !(net != null && net.CanPreview);
            float rem = hideEnemyCd || inspectedFogged ? 0f : ability.CooldownRemaining;
            bool casting = !inspectedFogged && unit.Casting == ability;
            bool lockedByRelic = !inspectedFogged && ability.IsLocked(world, unit);
            bool blockedInDuel = !inspectedFogged && world.IsAbilityBlockedInDuel(unit, ability);
            float activeRem = 0f;
            float activeWin = hideEnemyCd || inspectedFogged ? -1f : ability.ActiveWindowFraction(world, unit, out activeRem);
            bool active = !inspectedFogged && (unit.IsComboProtected || activeWin >= 0f);
            bool canCastNow = !inspectedFogged && !lockedByRelic && !blockedInDuel && (hideEnemyCd || ability.CanUseInCurrentState(world, unit));
            float cdFrac = ability.Cooldown > 0f && rem > 0f ? Mathf.Clamp01(rem / ability.Cooldown) : 0f;
            float castFrac = casting ? ability.CastFraction(unit) : -1f;
            comboProgress?.SetProgress(cdFrac, castFrac, activeWin);
            HudChrome.SetDisplay(comboKeycap, !IsReadOnlyInspect);

            bool ready = !inspectedFogged && rem <= 0f && !active && unit.IsAlive && canCastNow;
            bool cooling = inspectedFogged || rem > 0f || lockedByRelic || (!active && !casting && !canCastNow);
            HudChrome.SetClass(comboBanner, "ready", ready);
            HudChrome.SetClass(comboBanner, "cooling", cooling);
            HudChrome.SetClass(comboBanner, "active", active || casting);
            HudChrome.SetClass(comboBanner, "rejected", !IsReadOnlyInspect && now < slot.RejectUntil);
            HudChrome.SetClass(comboCol, "cooling", cooling);
            HudChrome.SetClass(comboCol, "active", active || casting);

            int comboKind;
            int comboVal = 0;
            float comboFloat = 0f;
            if (inspectedFogged) comboKind = 0;
            else if (blockedInDuel) comboKind = 9;
            else if (lockedByRelic) comboKind = 1;
            else if (active)
            {
                if (activeRem > 0f) { comboKind = 2; comboFloat = activeRem; comboVal = Mathf.Max(0, Mathf.CeilToInt(activeRem * 10f)); }
                else comboKind = 3;
            }
            else if (casting)
            {
                comboKind = 4;
                comboFloat = ability.CastDisplayValue(unit);
                comboVal = Mathf.Max(0, Mathf.CeilToInt(comboFloat * 10f));
            }
            else if (rem >= 1f) { comboKind = 5; comboVal = Mathf.CeilToInt(rem); }
            else if (rem > 0f) { comboKind = 6; comboFloat = rem; comboVal = Mathf.Max(0, Mathf.CeilToInt(rem * 10f)); }
            else if (canCastNow) comboKind = 7;
            else comboKind = 8;

            string unavailText = comboKind == 8 ? (look?.UnavailableStatus ?? "недоступно") : null;
            if (comboKind != shownComboKind || comboVal != shownComboVal
                || (comboKind == 8 && unavailText != shownComboStatus))
            {
                shownComboKind = comboKind;
                shownComboVal = comboVal;
                string cText = comboKind switch
                {
                    0 => "в тумане",
                    1 => "нужна рел.",
                    2 => FormatTenthsSec(comboFloat),
                    3 => "активно",
                    4 => FormatTenthsSec(comboFloat),
                    5 => FormatWholeSec(comboVal),
                    6 => FormatTenthsSec(comboFloat),
                    7 => "комбо",
                    9 => "не в дуэли",
                    _ => unavailText,
                };
                if (cText != shownComboStatus)
                    comboStatus.text = shownComboStatus = cText;
            }
        }

        void Build(string newLoadout)
        {
            HideTooltip();
            if (playerInput != null) playerInput.HoveredSlot = -1;
            loadout = newLoadout;
            shownDisorientKeySig = int.MinValue;
            shownComboKind = -1;
            shownComboVal = -1;
            abilities.Clear();
            slots.Clear();
            comboSlot = null;

            var look = HeroVisual.For(loadout);
            Texture2D shownPortraitTex;
            if (loadout == Loadouts.WardObserver)
            {
                heroName.text = "НАБЛЮДАТЕЛЬ";
                shownPortraitTex = ItemVisual.IconOf(ItemId.WardObserver);
            }
            else if (loadout == Loadouts.WardSentry)
            {
                heroName.text = "ЧАСОВОЙ";
                shownPortraitTex = ItemVisual.IconOf(ItemId.WardSentry);
            }
            else
            {
                heroName.text = look.ShortName ?? look.Name;
                shownPortraitTex = look.PortraitTexture;
            }
            portrait.style.backgroundImage = shownPortraitTex != null
                ? new StyleBackground(shownPortraitTex)
                : new StyleBackground(StyleKeyword.None);
            HudChrome.SetDisplay(portraitFallback, shownPortraitTex == null);

            var topTex = look.TopBannerTexture != null ? look.TopBannerTexture : look.PortraitTexture;
            if (comboArt != null)
            {
                comboArt.style.backgroundImage = topTex != null
                    ? new StyleBackground(topTex)
                    : new StyleBackground(StyleKeyword.None);
                HudChrome.SetDisplay(comboFallback, topTex == null);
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
                slot.ChargeTimer = new Label { pickingMode = PickingMode.Ignore };
                slot.ChargeTimer.AddToClassList("slot-charge-cd");
                slot.QueueBadge = new Label { pickingMode = PickingMode.Ignore };
                slot.QueueBadge.AddToClassList("slot-queue");
                slot.AltPip = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.AltPip.AddToClassList("alt-pip");

                slot.Fallback = HudStyleEngine.CreateIcon("icon_swords", "empty-slot-emblem");
                slot.Fallback.style.display = DisplayStyle.None;
                slot.Image.Add(slot.Fallback);
                slot.Image.Add(slot.Progress);
                HudChrome.AttachSocketOverlay(slot.Image);
                slot.Image.Add(slot.Cooldown);
                slot.Image.Add(slot.Keycap);
                slot.Image.Add(slot.ChargeTimer);
                slot.Image.Add(slot.Counter);
                slot.Image.Add(slot.QueueBadge);
                slot.Root.Add(slot.Image);
                slot.Root.Add(slot.AltPip);

                slot.Root.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (IsReadOnlyInspect) return;
                    if (e.button == 1)
                    {
                        if (unit != null && world != null && slot.AbilityIndex < unit.Abilities.Count)
                        {
                            var active = world.ActiveForm(unit, slot.AbilityIndex);
                            var baseAb = unit.Abilities[slot.AbilityIndex];
                            var tog = active is IRightClickToggleAbility tA && tA.CanRightClickToggle(unit) ? tA
                                : (baseAb is IRightClickToggleAbility tB && tB.CanRightClickToggle(unit) ? tB : null);
                            if (tog != null)
                            {
                                e.StopPropagation();
                                GameAudioManager.PlayUiClick();
                                net?.RequestToggleAbilityMode(slot.AbilityIndex, isMaster: unit.Kind == UnitKind.Master);
                                if (hoveredSlot == slot) nextTooltipRefresh = 0f;
                                return;
                            }
                        }
                        return;
                    }
                    if (e.button != 0) return;
                    e.StopPropagation();
                    if (unit != null && slot.AbilityIndex < unit.Abilities.Count
                        && unit.Abilities[slot.AbilityIndex] is MasterProvisionPassive prov
                        && unit.MasterUpgraded)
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
                    if (playerInput != null) playerInput.ClickHudSlot(slot.SlotIndex);
                });
                slot.Root.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (!IsReadOnlyInspect && playerInput != null) playerInput.HoveredSlot = slot.SlotIndex;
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

            bool hasCombo = comboSlot != null;
            HudChrome.SetDisplay(comboCol, hasCombo);
            HudChrome.SetDisplay(comboDivider, hasCombo);
        }

        void DecorateHeroChrome(VisualElement root)
        {
            if (portrait != null)
            {
                portraitFallback = new VisualElement { pickingMode = PickingMode.Ignore };
                portraitFallback.AddToClassList("portrait-fallback");
                portraitFallback.style.display = DisplayStyle.None;
                portraitFallback.Add(new ArcaneCrestElement(alphaScale: 0.90f));
                portraitFallback.Add(HudStyleEngine.CreateIcon("icon_swords", "empty-portrait-emblem"));
                portrait.Insert(0, portraitFallback);

                var pScrim = new VisualElement { pickingMode = PickingMode.Ignore };
                pScrim.AddToClassList("portrait-scrim");
                pScrim.style.backgroundImage = new StyleBackground(HudSurfaceTextures.PortraitScrim);
                portrait.Insert(1, pScrim);
            }

            if (comboArt != null)
            {
                comboFallback = HudStyleEngine.CreateIcon("icon_crown", "empty-slot-emblem");
                comboFallback.style.display = DisplayStyle.None;
                comboArt.Add(comboFallback);
            }

            var halo = root.Q("combo-halo");
            if (halo != null)
            {
                halo.style.backgroundImage = new StyleBackground(HudSurfaceTextures.RadialBloom);
                halo.Add(new ArcaneCrestElement(alphaScale: 1.0f));
            }

            var sealEmblem = root.Q("master-seal-emblem");
            if (sealEmblem != null && Resources.Load<Texture2D>("Hud/cmd_seal_1") is Texture2D sealTex)
                sealEmblem.style.backgroundImage = new StyleBackground(sealTex);
        }

        static readonly string[] QueueCountStrings = { "", "ОЧЕР", "ОЧ×2", "ОЧ×3", "ОЧ×4", "ОЧ×5", "ОЧ×6", "ОЧ×7", "ОЧ×8" };
        static readonly string[] WholeSecStrings = BuildWholeSecStrings(301);
        static readonly string[] TenthSecStrings = BuildTenthSecStrings(201);

        static string[] BuildWholeSecStrings(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = i + " с";
            return arr;
        }

        static string[] BuildTenthSecStrings(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = (i * 0.1f).ToString("0.0") + " с";
            return arr;
        }

        static string FormatQueueCount(int queued) =>
            (uint)queued < (uint)QueueCountStrings.Length ? QueueCountStrings[queued] : $"ОЧ×{queued}";

        static string FormatWholeSec(int sec) =>
            (uint)sec < (uint)WholeSecStrings.Length ? WholeSecStrings[sec] : FormatWholeInt(sec) + " с";

        static string FormatTenthsSec(float value)
        {
            int tenths = Mathf.Max(0, Mathf.CeilToInt(value * 10f));
            return (uint)tenths < (uint)TenthSecStrings.Length ? TenthSecStrings[tenths] : FormatTenths(value) + " с";
        }

        /// <summary>Radial cooldown mask, cast/charge reveal, golden active-window sweep, and sky-blue charge recharge ring.</summary>
        sealed class AbilityProgress : VisualElement
        {
            static readonly Color CooldownMaskColor = new Color(0.02f, 0.03f, 0.06f, 0.80f);
            static readonly Color CastMaskColor = new Color(0.18f, 0.88f, 0.42f, 0.42f);
            static readonly Color ChargeTrackColor = new Color(0.06f, 0.10f, 0.16f, 0.70f);
            static readonly Color ChargeFillColor = new Color(0.42f, 0.78f, 1.00f, 0.96f);
            static readonly Color WindowArcColor = new Color(0.96f, 0.79f, 0.36f, 0.95f);

            float cooldown, cast = -1f, window = -1f, charge = -1f;

            public AbilityProgress()
            {
                AddToClassList("ability-progress");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetProgress(float cooldownFraction, float castFraction, float windowFraction, float chargeFraction = -1f)
            {
                cooldownFraction = Mathf.Clamp01(cooldownFraction);
                castFraction = castFraction < 0f ? -1f : Mathf.Clamp01(castFraction);
                windowFraction = windowFraction < 0f ? -1f : Mathf.Clamp01(windowFraction);
                chargeFraction = chargeFraction < 0f ? -1f : Mathf.Clamp01(chargeFraction);
                if (Mathf.Abs(cooldown - cooldownFraction) < 0.002f
                    && Mathf.Abs(cast - castFraction) < 0.002f
                    && Mathf.Abs(window - windowFraction) < 0.002f
                    && Mathf.Abs(charge - chargeFraction) < 0.002f) return;
                cooldown = cooldownFraction;
                cast = castFraction;
                window = windowFraction;
                charge = chargeFraction;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                bool hasCd = cooldown > 0f;
                bool hasCast = cast >= 0f && cast < 1f;
                bool hasCharge = charge >= 0f;
                bool hasWindow = window > 0f;
                if (!hasCd && !hasCast && !hasCharge && !hasWindow) return;

                var rect = contentRect;
                if (rect.width <= 0f || rect.height <= 0f) return;

                var mb = HudMeshBuilder.Scratch;
                mb.Clear();
                var center = rect.center;
                float radius = rect.size.magnitude * 0.52f;

                if (hasCd)
                {
                    float sweep = cooldown * 360f;
                    if (sweep >= 0.5f)
                        mb.AddSector(center, radius, -90f + (1f - cooldown) * 360f, sweep, CooldownMaskColor);
                }
                if (hasCast)
                {
                    float sweep = cast * 360f;
                    if (sweep >= 0.5f)
                        mb.AddSector(center, radius, -90f, sweep, CastMaskColor);
                }
                if (hasCharge)
                {
                    float ringR = Mathf.Min(rect.width, rect.height) * 0.5f - 2f;
                    mb.AddRing(center, ringR, 3f, ChargeTrackColor, segments: 32);
                    if (charge > 0.005f)
                        mb.AddArc(center, ringR, 3f, -90f, charge * 360f, ChargeFillColor);
                }
                if (hasWindow)
                {
                    float ringR = Mathf.Min(rect.width, rect.height) * 0.5f - 2f;
                    mb.AddArc(center, ringR, 3f, -90f, window * 360f, WindowArcColor);
                }

                mb.Flush(context);
            }
        }

        /// <summary>Duration ring + dim sector on buff/debuff icons.</summary>
        internal sealed class RadialSweep : VisualElement
        {
            static readonly Color DimSectorColor = new Color(0.02f, 0.03f, 0.05f, 0.68f);
            static readonly Color NegativeArcColor = new Color(1f, 0.42f, 0.38f, 0.9f);
            static readonly Color PositiveArcColor = new Color(1f, 0.9f, 0.55f, 0.9f);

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
                float r = Mathf.Min(rect.width, rect.height) * 0.5f - 2f;
                if (r <= 0.1f) return;

                var mb = HudMeshBuilder.Scratch;
                mb.Clear();
                var center = rect.center;
                if (fraction < 0.999f)
                {
                    float dimSweep = (1f - fraction) * 360f;
                    if (dimSweep >= 0.5f)
                        mb.AddSector(center, r, -90f + fraction * 360f, dimSweep, DimSectorColor);
                }
                mb.AddArc(center, r, 2f, -90f, fraction * 360f, negative ? NegativeArcColor : PositiveArcColor);
                mb.Flush(context);
            }
        }

        void ClearBuffBar()
        {
            for (int i = 0; i < buffViews.Count; i++)
            {
                var view = buffViews[i];
                if (hoveredBuff == view) HideTooltip();
                HudChrome.SetDisplay(view.Root, DisplayStyle.None);
                view.Key = null;
                view.PeakRemaining = 0f;
            }
        }

        void UpdateBuffBar(Simulation world, Unit unit, bool hideWardTimer = false)
        {
            HudModifiers.Collect(world, unit, buffBuffer, includeTooltipText: hoveredBuff != null, viewer: ownHero);
            if (hideWardTimer)
            {
                for (int i = buffBuffer.Count - 1; i >= 0; i--)
                    if (buffBuffer[i].Key == "ward-lifetime")
                        buffBuffer.RemoveAt(i);
            }
            while (buffViews.Count < buffBuffer.Count)
                buffViews.Add(CreateBuffView());

            for (int i = 0; i < buffViews.Count; i++)
            {
                var view = buffViews[i];
                if (i >= buffBuffer.Count)
                {
                    if (hoveredBuff == view) HideTooltip();
                    HudChrome.SetDisplay(view.Root, DisplayStyle.None);
                    view.Key = null;
                    view.PeakRemaining = 0f;
                    continue;
                }

                var info = buffBuffer[i];
                view.Info = info;
                HudChrome.SetDisplay(view.Root, DisplayStyle.Flex);
                if (view.Key != info.Key)
                {
                    view.Key = info.Key;
                    view.PeakRemaining = info.Remaining;
                }
                else if (info.Remaining > view.PeakRemaining)
                {
                    view.PeakRemaining = info.Remaining;
                }

                HudChrome.SetClass(view.Root, "kind-shield", info.Kind == HudBuffKind.Shield);
                HudChrome.SetClass(view.Root, "kind-parry", info.Kind == HudBuffKind.Parry);
                HudChrome.SetClass(view.Root, "kind-ready", info.Kind == HudBuffKind.Ready);
                HudChrome.SetClass(view.Root, "kind-cooldown", info.Kind == HudBuffKind.Cooldown);
                HudChrome.SetClass(view.Root, "kind-debuff", info.Kind == HudBuffKind.Debuff);

                if (view.ShownIcon != info.Icon)
                {
                    view.ShownIcon = info.Icon;
                    view.Icon.style.backgroundImage = info.Icon != null
                        ? new StyleBackground(info.Icon)
                        : new StyleBackground(StyleKeyword.None);
                }

                string timer = info.Remaining >= 10f ? FormatWholeInt(Mathf.CeilToInt(info.Remaining))
                    : info.Remaining > 0.05f ? FormatTenths(info.Remaining) : "";
                if (view.ShownTimer != timer)
                {
                    view.ShownTimer = timer;
                    view.Timer.text = timer;
                }

                string glyph = info.Icon == null && string.IsNullOrEmpty(timer) ? (info.Glyph ?? "") : "";
                if (view.ShownGlyph != glyph)
                {
                    view.ShownGlyph = glyph;
                    view.Glyph.text = glyph;
                }

                float sweep = info.Fraction >= 0f ? info.Fraction
                    : info.Remaining > 0f && view.PeakRemaining > 0f ? Mathf.Clamp01(info.Remaining / view.PeakRemaining)
                    : 0f;
                view.Sweep.SetFraction(sweep, info.Kind == HudBuffKind.Debuff || info.Kind == HudBuffKind.Cooldown);

                string badge = info.Badge ?? "";
                if (view.ShownBadge != badge)
                {
                    view.ShownBadge = badge;
                    view.Badge.text = badge;
                    HudChrome.SetDisplay(view.Badge, !string.IsNullOrEmpty(badge));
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
    }
}
