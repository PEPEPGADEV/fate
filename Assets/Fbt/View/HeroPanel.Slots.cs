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
            slot.Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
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
            if (slot.Fallback != null)
                slot.Fallback.style.display = icon == null ? DisplayStyle.Flex : DisplayStyle.None;

            float remaining = hideEnemyCd || inspectedFogged ? 0f : ability.CooldownRemaining;
            float cdTotal = ability.EffectiveCooldown(inspectedFogged ? null : unit);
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

            bool passiveOff = !inspectedFogged && ability is MasterProvisionPassive rProv
                && rProv.MasterType == Loadouts.Rin && unit.MasterUpgraded && rProv.DisableZelretchComboRefresh;
            string text = lockedByRelic ? "РЕЛ."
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
                slot.ChargeTimer.style.display = !string.IsNullOrEmpty(chargeText) ? DisplayStyle.Flex : DisplayStyle.None;
            }

            var (curCount, maxCount) = hideEnemyCd || inspectedFogged ? (0, 0) : ability.SlotCounter(unit);
            int sealCost = maxCount > 0 ? 0 : (ability is MasterAbilityBase mbCost ? mbCost.ManaCost(inspectedFogged ? null : unit) : 0);
            if (curCount != slot.ShownCountCur || maxCount != slot.ShownCountMax || sealCost != slot.ShownSealCost)
            {
                slot.ShownCountCur = curCount;
                slot.ShownCountMax = maxCount;
                slot.ShownSealCost = sealCost;
                string counterText = maxCount > 0 ? $"{curCount}/{maxCount}" : sealCost > 0 ? FormatWholeInt(sealCost) : "";
                slot.ShownCounter = counterText;
                slot.Counter.text = counterText;
                SetDisplay(slot.Counter, !string.IsNullOrEmpty(counterText) ? DisplayStyle.Flex : DisplayStyle.None);
            }

            if (queued != slot.ShownQueued)
            {
                slot.ShownQueued = queued;
                string queueText = queued > 1 ? $"ОЧ×{queued}" : queued == 1 ? "ОЧЕР" : "";
                slot.ShownQueue = queueText;
                slot.QueueBadge.text = queueText;
                SetDisplay(slot.QueueBadge, queued > 0 ? DisplayStyle.Flex : DisplayStyle.None);
            }

            var alt = hideEnemyCd || inspectedFogged ? null : (ability.AltSlotAbility(world, unit) ?? baseAbility.AltSlotAbility(world, unit));
            slot.AltPip.EnableInClassList("alt-ready", alt != null && alt.IsReady);
            slot.AltPip.EnableInClassList("alt-cooling", alt != null && !alt.IsReady);

            if (slot.Keycap != null)
                slot.Keycap.style.display = IsReadOnlyInspect || passive ? DisplayStyle.None : DisplayStyle.Flex;

            slot.Root.EnableInClassList("passive", passive);
            slot.Root.EnableInClassList("passive-off", passiveOff);
            slot.Root.EnableInClassList("recast", recast && !toggled);
            slot.Root.EnableInClassList("toggled", toggled);
            slot.Root.EnableInClassList("casting", casting);
            slot.Root.EnableInClassList("cooling", remaining > 0f);
            slot.Root.EnableInClassList("spent", spent);
            slot.Root.EnableInClassList("locked", !usable && remaining <= 0f && !spent);
            slot.Root.EnableInClassList("armed", !IsReadOnlyInspect && playerInput != null && playerInput.ArmedSlot == slot.SlotIndex);
            slot.Root.EnableInClassList("rejected", !IsReadOnlyInspect && now < slot.RejectUntil);
        }

        void UpdateComboBanner(Slot slot, float now)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count)
            {
                if (comboCol != null) comboCol.style.display = DisplayStyle.None;
                if (comboDivider != null) comboDivider.style.display = DisplayStyle.None;
                return;
            }
            bool visible = inspectedFogged || world.IsSlotVisible(unit, slot.AbilityIndex);
            if (comboCol != null) comboCol.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (comboDivider != null) comboDivider.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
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
            if (comboFallback != null)
                comboFallback.style.display = (slot.ShownIcon == null && comboArt?.style.backgroundImage.keyword == StyleKeyword.None)
                    ? DisplayStyle.Flex
                    : DisplayStyle.None;

            bool hideEnemyCd = isInspecting && ownHero != null && unit.Team != ownHero.Team && !(net != null && net.CanPreview);
            float rem = hideEnemyCd || inspectedFogged ? 0f : ability.CooldownRemaining;
            bool casting = !inspectedFogged && unit.Casting == ability;
            bool lockedByRelic = !inspectedFogged && ability.IsLocked(world, unit);
            float activeRem = 0f;
            float activeWin = hideEnemyCd || inspectedFogged ? -1f : ability.ActiveWindowFraction(world, unit, out activeRem);
            bool active = !inspectedFogged && (unit.IsComboProtected || activeWin >= 0f);
            bool canCastNow = !inspectedFogged && !lockedByRelic && (hideEnemyCd || ability.CanUseInCurrentState(world, unit));
            float cdFrac = ability.Cooldown > 0f && rem > 0f ? Mathf.Clamp01(rem / ability.Cooldown) : 0f;
            float castFrac = casting ? ability.CastFraction(unit) : -1f;
            comboProgress?.SetProgress(cdFrac, castFrac, activeWin);
            if (comboKeycap != null)
                comboKeycap.style.display = IsReadOnlyInspect ? DisplayStyle.None : DisplayStyle.Flex;

            bool ready = !inspectedFogged && rem <= 0f && !active && unit.IsAlive && canCastNow;
            bool cooling = inspectedFogged || rem > 0f || lockedByRelic || (!active && !casting && !canCastNow);
            comboBanner.EnableInClassList("ready", ready);
            comboBanner.EnableInClassList("cooling", cooling);
            comboBanner.EnableInClassList("active", active || casting);
            comboBanner.EnableInClassList("rejected", !IsReadOnlyInspect && now < slot.RejectUntil);
            comboCol?.EnableInClassList("cooling", cooling);
            comboCol?.EnableInClassList("active", active || casting);

            int comboKind;
            int comboVal = 0;
            float comboFloat = 0f;
            if (inspectedFogged) comboKind = 0;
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
                    2 => FormatTenths(comboFloat) + " с",
                    3 => "активно",
                    4 => FormatTenths(comboFloat) + " с",
                    5 => FormatWholeInt(comboVal) + " с",
                    6 => FormatTenths(comboFloat) + " с",
                    7 => "комбо",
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
            if (portraitFallback != null)
                portraitFallback.style.display = shownPortraitTex == null ? DisplayStyle.Flex : DisplayStyle.None;

            var topTex = look.TopBannerTexture != null ? look.TopBannerTexture : look.PortraitTexture;
            if (comboArt != null)
            {
                comboArt.style.backgroundImage = topTex != null
                    ? new StyleBackground(topTex)
                    : new StyleBackground(StyleKeyword.None);
                if (comboFallback != null)
                    comboFallback.style.display = topTex == null ? DisplayStyle.Flex : DisplayStyle.None;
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
                            if (active is IRightClickToggleAbility tog && tog.CanRightClickToggle(unit))
                            {
                                e.StopPropagation();
                                GameAudioManager.PlayUiClick();
                                net?.RequestToggleAbilityMode(slot.AbilityIndex);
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
            if (comboCol != null) comboCol.style.display = hasCombo ? DisplayStyle.Flex : DisplayStyle.None;
            if (comboDivider != null) comboDivider.style.display = hasCombo ? DisplayStyle.Flex : DisplayStyle.None;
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

        /// <summary>Radial cooldown mask, cast/charge reveal, golden active-window sweep, and sky-blue charge recharge ring.</summary>
        sealed class AbilityProgress : VisualElement
        {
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
                var rect = contentRect;
                if (rect.width <= 0f || rect.height <= 0f) return;
                var p = context.painter2D;
                float radius = rect.size.magnitude * 0.52f;
                if (cooldown > 0f)
                    FillSector(p, rect.center, radius, -90f + (1f - cooldown) * 360f, 270f, new Color(0.02f, 0.03f, 0.06f, 0.80f));
                if (cast >= 0f && cast < 1f)
                    FillSector(p, rect.center, radius, -90f, -90f + cast * 360f, new Color(0.18f, 0.88f, 0.42f, 0.42f));
                if (charge >= 0f)
                {
                    float ringR = Mathf.Min(rect.width, rect.height) * 0.5f - 2f;
                    p.strokeColor = new Color(0.06f, 0.10f, 0.16f, 0.70f);
                    p.lineWidth = 3f;
                    p.BeginPath();
                    p.Arc(rect.center, ringR, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                    if (charge > 0.005f)
                    {
                        p.strokeColor = new Color(0.42f, 0.78f, 1.00f, 0.96f);
                        p.lineWidth = 3f;
                        p.BeginPath();
                        p.Arc(rect.center, ringR, Angle.Degrees(-90f), Angle.Degrees(-90f + charge * 360f));
                        p.Stroke();
                    }
                }
                if (window > 0f)
                {
                    p.strokeColor = new Color(0.96f, 0.79f, 0.36f, 0.95f);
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

        /// <summary>Duration ring + dim sector on buff/debuff icons.</summary>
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

        void ClearBuffBar()
        {
            for (int i = 0; i < buffViews.Count; i++)
            {
                var view = buffViews[i];
                if (hoveredBuff == view) HideTooltip();
                view.Root.style.display = DisplayStyle.None;
                view.Key = null;
                view.PeakRemaining = 0f;
            }
        }

        void UpdateBuffBar(Simulation world, Unit unit, bool hideWardTimer = false)
        {
            HudModifiers.Collect(world, unit, buffBuffer, includeTooltipText: hoveredBuff != null);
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
    }
}
