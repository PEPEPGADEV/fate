using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class HeroPanel
    {
        VisualElement portraitFallback, comboFallback;
        ulong sealedShakeActiveMask;

        void ResolveLocalIllusionSkillState()
        {
            illusionDisguiseIcon = null;
            illusionSkillGrace = false;
            illusionSkillForbid = false;
            ownHeroIllusionDisguiseIcon = null;
            ownHeroIllusionSkillGrace = false;
            ownHeroIllusionSkillForbid = false;
            illusionSchizoAmbient = false;
            illusionMadness01 = 0f;
            if (ownHero == null || !ownHero.IsAlive)
                return;
            var abs = ownHero.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is ILocalIllusionAbility ill && ill.TryGetLocalIllusionState(ownHero, out var st))
                {
                    if (st.Active && st.ReplaceSkillIconsAbilityIndex >= 0 && st.ReplaceSkillIconsAbilityIndex < abs.Count)
                    {
                        var disguiseAb = abs[st.ReplaceSkillIconsAbilityIndex];
                        ownHeroIllusionDisguiseIcon = AbilityVisual.For(disguiseAb, ownHero)?.IconTexture;
                        ownHeroIllusionSkillGrace = st.SkillPressGraceActive;
                        ownHeroIllusionSkillForbid = st.ForbidSkillPressActive;
                    }
                    if (unit == ownHero && !inspectedSkillsFogged && !hideEnemyDetails)
                    {
                        if (st.SchizoRouteAmbient)
                        {
                            illusionSchizoAmbient = true;
                            illusionMadness01 = Mathf.Max(illusionMadness01, st.MadnessLevel01);
                        }
                        illusionDisguiseIcon = ownHeroIllusionDisguiseIcon;
                        illusionSkillGrace = ownHeroIllusionSkillGrace;
                        illusionSkillForbid = ownHeroIllusionSkillForbid;
                    }
                    break;
                }
            }
        }

        void UpdateSlot(Slot slot, float now)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count) return;

            bool visible = inspectedSkillsFogged || world.IsSlotVisible(unit, slot.AbilityIndex);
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
            if (inspectedSkillsFogged)
            {
                ability = baseAbility;
                look = AbilityVisual.For(baseAbility, boosted: false);
            }
            else
            {
                bool isOwnerViewer = ownHero != null && unit != null && unit.Id == ownHero.Id;
                look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out ability, isOwnerViewer);
            }
            bool recast = !inspectedSkillsFogged && ability != baseAbility;
            bool passive = ability.IsPassiveFor(inspectedSkillsFogged ? null : unit);
            bool toggled = !inspectedSkillsFogged && ability.IsToggleOn(unit);
            bool casting = !inspectedSkillsFogged && unit.Casting == ability;
            bool lockedByRelic = !inspectedSkillsFogged && ability.IsLocked(world, unit);
            bool spent = !hideAbilityCooldowns && !lockedByRelic && ability.IsExhausted(world, unit);
            float sealedRem = hideEnemyDetails ? 0f : unit.GetAbilityDisabledRemaining(slot.AbilityIndex, ability);
            bool sealedSlot = sealedRem > 0f;
            bool disabledByModifier = !hideEnemyDetails && unit.IsAbilityDisabled(slot.AbilityIndex, ability);
            bool silencedSlot = !inspectedSkillsFogged && !passive && unit.IsSilenced;
            bool cooldownsSpoofed = !hideAbilityCooldowns && Perception.Find(ownHero, PerceptionEffect.Cooldowns) != null;
            int queued = hideEnemyDetails ? 0 : world.QueuedCountForSlot(unit, slot.AbilityIndex);
            bool usable = !sealedSlot && !disabledByModifier && !silencedSlot && (passive || casting || queued > 0 || (!lockedByRelic && (hideEnemyDetails || cooldownsSpoofed || ability.CanUseInCurrentState(world, unit))));

            var icon = illusionDisguiseIcon != null ? illusionDisguiseIcon : look?.IconTexture;
            if (icon != slot.ShownIcon)
            {
                slot.ShownIcon = icon;
                if (!sealedSlot)
                {
                    slot.Image.style.backgroundImage = icon != null
                        ? new StyleBackground(icon)
                        : new StyleBackground(StyleKeyword.None);
                }
            }
            HudChrome.SetDisplay(slot.Fallback, !sealedSlot && icon == null);

            float remaining = 0f, cdTotal = 0f;
            if (!hideAbilityCooldowns)
            {
                ability.GetDisplayedCooldown(world, unit, out remaining, out cdTotal);
                if (cooldownsSpoofed)
                    remaining = HudPerception.Cooldown(world, ownHero, unit, ability, cdTotal > 0f ? cdTotal : ability.EffectiveCooldown(unit));
            }
            else
                cdTotal = ability.EffectiveCooldown(inspectedSkillsFogged ? null : unit);
            var (chargeRem, chargeTotal) = (hideAbilityCooldowns || cooldownsSpoofed) ? (0f, 0f) : ability.ChargeCooldown;
            if (chargeTotal > 0f)
                chargeRem = HudPerception.Cooldown(world, ownHero, unit, ability, chargeTotal, chargeRem);
            bool chargeActive = chargeRem > 0f && chargeTotal > 0f;
            bool showingChargeAsMainCd = false;
            if (!cooldownsSpoofed && remaining <= 0f && !usable && !spent && chargeActive)
            {
                remaining = chargeRem;
                cdTotal = chargeTotal;
                showingChargeAsMainCd = true;
            }
            float cdFraction = cdTotal > 0f ? remaining / cdTotal : 0f;
            float castFraction = casting ? ability.CastFraction(unit) : -1f;
            float activeWindow = hideEnemyDetails ? -1f : ability.ActiveWindowFraction(world, unit, out _);
            bool slotHighlighted = !inspectedSkillsFogged && !hideEnemyDetails && !sealedSlot && !cooldownsSpoofed
                && ((ability is ISlotHighlightAbility hl && hl.IsSlotHighlighted(world, unit))
                    || (baseAbility != ability && baseAbility is ISlotHighlightAbility baseHl && baseHl.IsSlotHighlighted(world, unit)));
            float highlightPulse = slotHighlighted ? 0.72f + 0.28f * Mathf.Sin(now * 6.5f) : 0f;
            float chargeFraction = chargeActive && !showingChargeAsMainCd ? Mathf.Clamp01(1f - chargeRem / chargeTotal) : -1f;
            slot.Progress.SetProgress(cdFraction, castFraction, activeWindow, chargeFraction, highlightPulse);

            bool duelMasterLocked = !inspectedSkillsFogged && !passive && unit.Kind == UnitKind.Master && world.IsMasterAbilityLockedInDuel(unit, ability);
            bool triadRoleLocked = triadArenaActive && !isInspecting && !passive
                && ((unit.Kind == UnitKind.Master && triadHudRole != TriadRole.Hands)
                    || (unit.Kind != UnitKind.Master && triadHudRole != TriadRole.Head));
            bool passiveOff = !inspectedSkillsFogged && ability is MasterProvisionPassive rProv
                && rProv.MasterType == Loadouts.Rin && unit.MasterUpgraded && rProv.DisableZelretchComboRefresh;
            string text = lockedByRelic ? "РЕЛ."
                : duelMasterLocked ? "БЛОК"
                : spent ? "ИСП."
                : casting ? FormatTenths(ability.CastDisplayValue(unit))
                : remaining >= 1f ? FormatWholeInt(Mathf.CeilToInt(remaining))
                : remaining > 0f ? FormatTenths(remaining)
                : triadRoleLocked ? (unit.Kind == UnitKind.Master ? "РУКИ" : "ГОЛОВА")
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

            string badgeText = (hideEnemyDetails || cooldownsSpoofed) ? null : ability.SlotBadgeText(unit);
            var (curCount, maxCount) = (hideEnemyDetails || cooldownsSpoofed) ? (0, 0) : ability.SlotCounter(unit);
            bool duelFreeSeal = !inspectedSkillsFogged && !hideAbilityCooldowns && unit.Kind == UnitKind.Master
                && world.Rounds.Duel.IsClassicFighting && !world.IsMasterAbilityLockedInDuel(unit, ability)
                && ability is MasterAbilityBase mbDuel && mbDuel.IsCommonSeal && !spent;
            int sealCost = !string.IsNullOrEmpty(badgeText) || maxCount != 0 ? 0
                : duelFreeSeal ? -1
                : (ability is MasterAbilityBase mbCost ? mbCost.EffectiveManaCost(inspectedSkillsFogged ? null : world, inspectedSkillsFogged ? null : unit) : 0);
            string counterText = !string.IsNullOrEmpty(badgeText) ? badgeText
                : maxCount < 0 ? "∞"
                : maxCount > 0 ? $"{curCount}/{maxCount}"
                : sealCost < 0 ? "1×"
                : sealCost > 0 ? FormatWholeInt(sealCost)
                : "";
            if (counterText != slot.ShownCounter || curCount != slot.ShownCountCur || maxCount != slot.ShownCountMax || sealCost != slot.ShownSealCost)
            {
                slot.ShownCountCur = curCount;
                slot.ShownCountMax = maxCount;
                slot.ShownSealCost = sealCost;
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

            var alt = hideEnemyDetails ? null : (ability.AltSlotAbility(world, unit) ?? baseAbility.AltSlotAbility(world, unit));
            float altTotal = alt != null ? alt.EffectiveCooldown(inspectedSkillsFogged ? null : unit) : 0f;
            float altRem = alt != null && !hideAbilityCooldowns
                ? HudPerception.Cooldown(world, ownHero, unit, alt, altTotal)
                : 0f;
            bool altReady = alt != null && altRem <= 0f && (hideAbilityCooldowns || !alt.IsExhausted(world, unit));
            bool showDualCard = illusionDisguiseIcon == null && !sealedSlot && !inspectedSkillsFogged && !hideEnemyDetails && alt != null
                && (ability.ShowsDualCooldownSlot(world, unit) || baseAbility.ShowsDualCooldownSlot(world, unit));
            HudChrome.SetDisplay(slot.AltPip, !showDualCard);
            HudChrome.SetClass(slot.AltPip, "alt-ready", !showDualCard && altReady);
            HudChrome.SetClass(slot.AltPip, "alt-cooling", !showDualCard && alt != null && !altReady);

            if (slot.AltCard != null)
            {
                HudChrome.SetDisplay(slot.AltCard, showDualCard);
                if (showDualCard)
                {
                    var altVis = AbilityVisual.For(alt, unit);
                    var altIcon = altVis?.IconTexture;
                    if (altIcon != slot.ShownAltIcon)
                    {
                        slot.ShownAltIcon = altIcon;
                        slot.AltCardImage.style.backgroundImage = altIcon != null
                            ? new StyleBackground(altIcon)
                            : new StyleBackground(StyleKeyword.None);
                    }
                    float altFrac = altTotal > 0f ? altRem / altTotal : 0f;
                    slot.AltCardProgress.SetProgress(altFrac, -1f, -1f);
                    string altCdText = altRem >= 1f ? FormatWholeInt(Mathf.CeilToInt(altRem))
                        : altRem > 0f ? FormatTenths(altRem)
                        : "";
                    if (altCdText != slot.ShownAltCooldown)
                        slot.AltCardCooldown.text = slot.ShownAltCooldown = altCdText;
                    HudChrome.SetClass(slot.AltCard, "alt-ready", altReady);
                    HudChrome.SetClass(slot.AltCard, "alt-cooling", !altReady);
                }
            }

            if (slot.SealedOverlay != null)
            {
                bool stateChanged = !slot.SealedStateInit || sealedSlot != slot.ShownSealed;
                if (stateChanged)
                {
                    bool justSealedLive = slot.SealedStateInit && !slot.ShownSealed && sealedSlot;
                    slot.SealedStateInit = true;
                    slot.ShownSealed = sealedSlot;

                    if (sealedSlot)
                    {
                        var sealTex = HudChrome.GetSlotSealedOverlayTexture();
                        if (sealTex != null && slot.SealedOverlay.style.backgroundImage.value.texture != sealTex)
                            slot.SealedOverlay.style.backgroundImage = new StyleBackground(sealTex);
                        // Completely erase the skill icon & chrome so nothing peeks behind the torn-out hole!
                        slot.Image.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                        if (justSealedLive)
                        {
                            slot.SealedAnimStart = now;
                            if (slot.SealedFlyer != null)
                            {
                                slot.SealedFlyer.style.backgroundImage = slot.ShownIcon != null
                                    ? new StyleBackground(slot.ShownIcon)
                                    : new StyleBackground(StyleKeyword.None);
                                if (slot.SealedFlyerFrame != null)
                                {
                                    var frameTex = HudChrome.GetSlotSealedFlyerFrameTexture();
                                    if (frameTex != null && slot.SealedFlyerFrame.style.backgroundImage.value.texture != frameTex)
                                        slot.SealedFlyerFrame.style.backgroundImage = new StyleBackground(frameTex);
                                }
                            }
                        }
                    }
                    else
                    {
                        // Restore the skill icon cleanly when the seal expires or is dispelled.
                        slot.Image.style.backgroundImage = slot.ShownIcon != null
                            ? new StyleBackground(slot.ShownIcon)
                            : new StyleBackground(StyleKeyword.None);
                        ulong shakeBit = (uint)slot.SlotIndex < 64u ? (1UL << slot.SlotIndex) : 0UL;
                        if (shakeBit == 0UL || (sealedShakeActiveMask & shakeBit) != 0UL)
                        {
                            sealedShakeActiveMask &= ~shakeBit;
                            slot.Root.style.translate = new Translate(0f, 0f);
                        }
                        HudChrome.SetDisplay(slot.SealedFlash, false);
                        HudChrome.SetDisplay(slot.SealedFlyer, false);
                        if (slot.SealedScraps != null)
                            for (int s = 0; s < slot.SealedScraps.Length; s++)
                                HudChrome.SetDisplay(slot.SealedScraps[s], false);
                    }
                    HudChrome.SetDisplay(slot.SealedOverlay, sealedSlot);
                }

                // Hide all normal slot UI children while ripped out so ONLY the torn hole + timer show
                HudChrome.SetDisplay(slot.Progress, !sealedSlot);
                HudChrome.SetDisplay(slot.Cooldown, !sealedSlot);
                HudChrome.SetDisplay(slot.ChargeTimer, !sealedSlot && !string.IsNullOrEmpty(chargeText));
                HudChrome.SetDisplay(slot.Counter, !sealedSlot && !string.IsNullOrEmpty(slot.ShownCounter));
                HudChrome.SetDisplay(slot.QueueBadge, !sealedSlot && queued > 0);

                if (sealedSlot)
                {
                    if (hoveredSlot == slot) HideTooltip();
                    if (playerInput != null && playerInput.HoveredSlot == slot.SlotIndex) playerInput.HoveredSlot = -1;
                }

                if (sealedSlot && slot.SealedTimer != null)
                {
                    string sealText = sealedRem >= 1f ? FormatWholeInt(Mathf.CeilToInt(sealedRem)) : FormatTenths(sealedRem);
                    if (sealText != slot.ShownSealedTimer)
                        slot.SealedTimer.text = slot.ShownSealedTimer = sealText;
                }

                StepSealedSlotTearFx(slot, sealedSlot, now);
            }

            HudChrome.SetDisplay(slot.Keycap, !sealedSlot && !IsReadOnlyInspect && !passive);

            HudChrome.SetClass(slot.Root, "sealed", sealedSlot);
            HudChrome.SetClass(slot.Root, "passive", passive);
            HudChrome.SetClass(slot.Root, "passive-off", passiveOff);
            HudChrome.SetClass(slot.Root, "recast", recast && !toggled && usable);
            HudChrome.SetClass(slot.Root, "highlighted", slotHighlighted && !toggled);
            HudChrome.SetClass(slot.Root, "toggled", toggled);
            HudChrome.SetClass(slot.Root, "casting", casting);
            HudChrome.SetClass(slot.Root, "cooling", !sealedSlot && remaining > 0f);
            HudChrome.SetClass(slot.Root, "alt-ready-main-cooling", showDualCard && remaining > 0f && altReady);
            HudChrome.SetClass(slot.Root, "spent", !sealedSlot && spent);
            HudChrome.SetClass(slot.Root, "silenced", !sealedSlot && silencedSlot);
            HudChrome.SetClass(slot.Root, "locked", !sealedSlot && !silencedSlot && !usable && remaining <= 0f && !spent);
            HudChrome.SetClass(slot.Root, "armed", !sealedSlot && !IsReadOnlyInspect && playerInput != null && playerInput.ArmedSlot == slot.SlotIndex);
            HudChrome.SetClass(slot.Root, "rejected", !IsReadOnlyInspect && now < slot.RejectUntil);
            HudChrome.SetClass(slot.Root, "illusion-skill-grace", !sealedSlot && illusionSkillGrace);
            HudChrome.SetClass(slot.Root, "illusion-skill-forbid", !sealedSlot && illusionSkillForbid);
            if (!sealedSlot)
            {
                ulong shakeBit = (uint)slot.SlotIndex < 64u ? (1UL << slot.SlotIndex) : 0UL;
                if (illusionSkillForbid)
                {
                    // Nervous twitch on every skill slot during SkillObsession forbidden phase ("don't press!").
                    float jx = Mathf.Sin(now * 46f + slot.SlotIndex * 2.1f) * 1.45f;
                    float jy = Mathf.Cos(now * 39f + slot.SlotIndex * 1.7f) * 1.05f;
                    slot.Root.style.translate = new Translate(jx, jy);
                    sealedShakeActiveMask |= shakeBit;
                }
                else if (shakeBit != 0UL && (sealedShakeActiveMask & shakeBit) != 0UL)
                {
                    sealedShakeActiveMask &= ~shakeBit;
                    slot.Root.style.translate = new Translate(0f, 0f);
                }
            }
        }

        void StepSealedSlotTearFx(Slot slot, bool sealedSlot, float now)
        {
            if (!sealedSlot) return;
            float elapsed = now - slot.SealedAnimStart;
            const float shakeDur = 0.26f;
            const float flashDur = 0.30f;
            const float flyDur = 0.62f;

            // 1. Violent slot jolt/shake when torn out
            ulong shakeBit = (uint)slot.SlotIndex < 64u ? (1UL << slot.SlotIndex) : 0UL;
            if (elapsed >= 0f && elapsed < shakeDur)
            {
                float k = 1f - elapsed / shakeDur;
                float sx = Mathf.Sin(elapsed * 88f) * 5.5f * k;
                float sy = Mathf.Cos(elapsed * 72f) * 3.8f * k;
                slot.Root.style.translate = new Translate(sx, sy);
                sealedShakeActiveMask |= shakeBit;
            }
            else if (shakeBit == 0UL || (sealedShakeActiveMask & shakeBit) != 0UL)
            {
                sealedShakeActiveMask &= ~shakeBit;
                slot.Root.style.translate = new Translate(0f, 0f);
            }

            // 2. Emerald-gold rip flash
            if (slot.SealedFlash != null)
            {
                bool showFlash = elapsed >= 0f && elapsed < flashDur;
                HudChrome.SetDisplay(slot.SealedFlash, showFlash);
                if (showFlash)
                {
                    float t = elapsed / flashDur;
                    slot.SealedFlash.style.opacity = Mathf.Pow(1f - t, 1.8f) * 0.92f;
                    float sc = Mathf.Lerp(1.0f, 1.24f, t);
                    slot.SealedFlash.style.scale = new Scale(new Vector2(sc, sc));
                }
            }

            // 3. Ripped-off skill card flying up & twisting off the skillbar!
            if (slot.SealedFlyer != null)
            {
                bool showFly = elapsed >= 0f && elapsed < flyDur;
                HudChrome.SetDisplay(slot.SealedFlyer, showFly);
                if (showFly)
                {
                    float t = elapsed / flyDur;
                    float easeOut = 1f - Mathf.Pow(1f - t, 2.4f);
                    float fx = Mathf.Lerp(0f, 30f, easeOut);
                    float fy = Mathf.Lerp(0f, -96f, easeOut);
                    float rot = Mathf.Lerp(0f, 25f, easeOut);
                    float sc = t < 0.22f ? Mathf.Lerp(1.0f, 1.18f, t / 0.22f) : Mathf.Lerp(1.18f, 0.78f, (t - 0.22f) / 0.78f);
                    float alpha = t < 0.48f ? 1f : 1f - Mathf.InverseLerp(0.48f, 1f, t);
                    slot.SealedFlyer.style.translate = new Translate(fx, fy);
                    slot.SealedFlyer.style.rotate = new Rotate(Angle.Degrees(rot));
                    slot.SealedFlyer.style.scale = new Scale(new Vector2(sc, sc));
                    slot.SealedFlyer.style.opacity = alpha;
                }
            }

            // 4. Tiny torn paper shreds bursting outward from the hole
            if (slot.SealedScraps != null)
            {
                bool showScraps = elapsed >= 0f && elapsed < flyDur;
                for (int s = 0; s < slot.SealedScraps.Length; s++)
                {
                    var sc = slot.SealedScraps[s];
                    HudChrome.SetDisplay(sc, showScraps);
                    if (!showScraps) continue;
                    float t = elapsed / flyDur;
                    float eOut = 1f - Mathf.Pow(1f - t, 2.0f);
                    float vx = s == 0 ? -42f : (s == 1 ? 46f : (s == 2 ? -24f : 28f));
                    float vy = s == 0 ? -56f : (s == 1 ? -72f : (s == 2 ? -22f : -44f));
                    float grav = 42f * t * t;
                    sc.style.translate = new Translate(vx * eOut, vy * eOut + grav);
                    sc.style.rotate = new Rotate(Angle.Degrees((s * 73f - 110f) + t * (s % 2 == 0 ? 280f : -320f)));
                    sc.style.opacity = 1f - Mathf.SmoothStep(0.45f, 1f, t);
                }
            }
        }

        void UpdateComboBanner(Slot slot, float now)
        {
            if (IsTriadRepairBookBannerActive)
            {
                HudChrome.SetDisplay(comboCol, DisplayStyle.Flex);
                HudChrome.SetDisplay(comboDivider, DisplayStyle.Flex);
                HudChrome.SetDisplay(comboKeycap, true);
                if (!shownTriadRepairBookArt)
                {
                    shownTriadRepairBookArt = true;
                    if (slot != null) slot.ShownIcon = null;
                    var tomeIcon = HudStyleEngine.LoadIcon("icon_tome");
                    if (tomeIcon != null)
                    {
                        comboArt.style.backgroundImage = new StyleBackground(tomeIcon);
                        comboArt.style.backgroundSize = new BackgroundSize(Length.Percent(66f), Length.Percent(66f));
                        comboArt.style.backgroundColor = new Color(0.18f, 0.13f, 0.08f, 1f);
                        HudChrome.SetDisplay(comboFallback, false);
                    }
                    else
                    {
                        HudChrome.SetDisplay(comboFallback, true);
                    }
                }
                int team = unit.Team;
                var malf = (team == 0 || team == 1) ? world.Rounds.Duel.TriadMalfunctionsOf(team) : TriadMalfunction.None;
                int brokenCount = DuelState.CountMalfunctions(malf);
                bool urgent = brokenCount > 0;
                bool pulse = urgent && Mathf.Sin(now * 8.5f) > 0f;
                comboArt.style.unityBackgroundImageTintColor = urgent
                    ? (pulse ? new Color(1.00f, 0.50f, 0.24f, 1f) : new Color(1.00f, 0.84f, 0.44f, 1f))
                    : new Color(0.92f, 0.80f, 0.48f, 1f);
                comboProgress?.SetProgress(0f, -1f, urgent ? 1f : -1f);
                HudChrome.SetClass(comboBanner, "ready", !urgent);
                HudChrome.SetClass(comboBanner, "cooling", false);
                HudChrome.SetClass(comboBanner, "silenced", false);
                HudChrome.SetClass(comboBanner, "active", urgent && !pulse);
                HudChrome.SetClass(comboBanner, "rejected", pulse);
                HudChrome.SetClass(comboBanner, "illusion-skill-grace", false);
                HudChrome.SetClass(comboBanner, "illusion-skill-forbid", false);
                HudChrome.SetClass(comboCol, "cooling", false);
                HudChrome.SetClass(comboCol, "active", urgent);

                int repairKind = urgent ? 20 + brokenCount : 20;
                if (repairKind != shownComboKind || brokenCount != shownComboVal)
                {
                    shownComboKind = repairKind;
                    shownComboVal = brokenCount;
                    string rText = urgent ? $"ПОЧИНКА ({brokenCount})" : "починка";
                    if (rText != shownComboStatus)
                        comboStatus.text = shownComboStatus = rText;
                }
                return;
            }
            if (shownTriadRepairBookArt)
            {
                shownTriadRepairBookArt = false;
                comboArt.style.unityBackgroundImageTintColor = StyleKeyword.Null;
                comboArt.style.backgroundColor = StyleKeyword.Null;
                comboArt.style.backgroundSize = StyleKeyword.Null;
                if (slot != null) slot.ShownIcon = null;
                shownComboKind = -1;
                shownComboVal = -1;
            }

            if (unit == null || world == null || slot == null || slot.AbilityIndex >= unit.Abilities.Count)
            {
                HudChrome.SetDisplay(comboCol, DisplayStyle.None);
                HudChrome.SetDisplay(comboDivider, DisplayStyle.None);
                return;
            }
            bool visible = inspectedSkillsFogged || world.IsSlotVisible(unit, slot.AbilityIndex);
            HudChrome.SetDisplay(comboCol, visible);
            HudChrome.SetDisplay(comboDivider, visible);
            if (!visible)
            {
                if (hoveredSlot == slot) HideTooltip();
                return;
            }

            Ability ability;
            AbilityVisual look;
            if (inspectedSkillsFogged)
            {
                ability = unit.Abilities[slot.AbilityIndex];
                look = AbilityVisual.For(ability, boosted: false);
            }
            else
            {
                bool isOwnerViewer = ownHero != null && unit != null && unit.Id == ownHero.Id;
                look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out ability, isOwnerViewer);
            }
            var comboIcon = illusionDisguiseIcon != null ? illusionDisguiseIcon : look?.IconTexture;
            if (comboIcon != null && comboIcon != slot.ShownIcon)
            {
                slot.ShownIcon = comboIcon;
                comboArt.style.backgroundImage = new StyleBackground(comboIcon);
            }
            HudChrome.SetDisplay(comboFallback, slot.ShownIcon == null && comboArt?.style.backgroundImage.keyword == StyleKeyword.None);

            float cdTotal = ability.EffectiveCooldown(inspectedSkillsFogged ? null : unit);
            float rem = hideAbilityCooldowns ? 0f : HudPerception.Cooldown(world, ownHero, unit, ability, cdTotal);
            bool cooldownsSpoofed = !hideAbilityCooldowns && Perception.Find(ownHero, PerceptionEffect.Cooldowns) != null;
            bool casting = !inspectedSkillsFogged && unit.Casting == ability;
            bool lockedByRelic = !inspectedSkillsFogged && ability.IsLocked(world, unit);
            bool blockedInDuel = !inspectedSkillsFogged && world.IsAbilityBlockedInDuel(unit, ability);
            float activeRem = 0f;
            float activeWin = hideEnemyDetails ? -1f : ability.ActiveWindowFraction(world, unit, out activeRem);
            bool comboProtectedByCombo = unit.IsComboProtected
                && (unit.ComboProtectedSourceAbility == null || unit.ComboProtectedSourceAbility.IsCombo);
            bool active = !inspectedSkillsFogged && (comboProtectedByCombo || activeWin >= 0f);
            bool silencedCombo = !inspectedSkillsFogged && unit.IsSilenced;
            bool canCastNow = !inspectedSkillsFogged && !lockedByRelic && !blockedInDuel && !silencedCombo && (hideAbilityCooldowns || cooldownsSpoofed || ability.CanUseInCurrentState(world, unit));
            float cdFrac = cdTotal > 0f && rem > 0f ? Mathf.Clamp01(rem / cdTotal) : 0f;
            float castFrac = casting ? ability.CastFraction(unit) : -1f;
            comboProgress?.SetProgress(cdFrac, castFrac, activeWin);
            HudChrome.SetDisplay(comboKeycap, !IsReadOnlyInspect);

            bool ready = !inspectedSkillsFogged && rem <= 0f && !active && unit.IsAlive && canCastNow;
            bool cooling = inspectedSkillsFogged || rem > 0f || lockedByRelic || (!active && !casting && !canCastNow);
            HudChrome.SetClass(comboBanner, "ready", ready);
            HudChrome.SetClass(comboBanner, "cooling", cooling);
            HudChrome.SetClass(comboBanner, "silenced", silencedCombo);
            HudChrome.SetClass(comboBanner, "active", active || casting);
            HudChrome.SetClass(comboBanner, "rejected", !IsReadOnlyInspect && now < slot.RejectUntil);
            HudChrome.SetClass(comboBanner, "illusion-skill-grace", illusionSkillGrace);
            HudChrome.SetClass(comboBanner, "illusion-skill-forbid", illusionSkillForbid);
            HudChrome.SetClass(comboCol, "cooling", cooling);
            HudChrome.SetClass(comboCol, "active", active || casting);

            int comboKind;
            int comboVal = 0;
            float comboFloat = 0f;
            if (inspectedSkillsFogged) comboKind = 0;
            else if (blockedInDuel) comboKind = unit.BlocksComboAbilities ? 13 : world.Rounds.TohnoMansionEvent.Active ? 12 : 9;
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
            else if (!ability.IsExhausted(world, unit) && !ability.IsOpen(world, unit)) comboKind = 10;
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
                    10 => "не открыто",
                    12 => "не в поместье",
                    13 => "искажение",
                    _ => unavailText,
                };
                if (cText != shownComboStatus)
                    comboStatus.text = shownComboStatus = cText;
            }
        }

        Texture2D ResolveDisplayedPortrait(string displayLoadout, Unit displayUnit)
        {
            if (displayLoadout == Loadouts.WardObserver) return ItemVisual.IconOf(ItemId.WardObserver);
            if (displayLoadout == Loadouts.WardSentry) return ItemVisual.IconOf(ItemId.WardSentry);
            if (displayLoadout == Loadouts.BigPepsiCanVehicle) return ItemVisual.IconOf(ItemId.BigPepsiCan);
            bool isOwnerViewer = ownHero != null && displayUnit != null && displayUnit.Id == ownHero.Id;
            var look = displayUnit != null ? HeroVisual.For(displayUnit, world, isOwnerViewer) : HeroVisual.For(displayLoadout, world);
            return look.PortraitTexture;
        }

        void ApplyHeroPortrait(Texture2D tex)
        {
            if (hasShownHeroPortrait && tex == shownHeroPortrait) return;
            hasShownHeroPortrait = true;
            shownHeroPortrait = tex;
            portrait.style.backgroundImage = tex != null
                ? new StyleBackground(tex)
                : new StyleBackground(StyleKeyword.None);
            HudChrome.SetDisplay(portraitFallback, tex == null);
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
            sealedShakeActiveMask = 0UL;
            comboSlot = null;

            var look = HeroVisual.For(loadout, world);
            if (loadout == Loadouts.WardObserver) heroName.text = "НАБЛЮДАТЕЛЬ";
            else if (loadout == Loadouts.WardSentry) heroName.text = "ЧАСОВОЙ";
            else if (loadout == Loadouts.BigPepsiCanVehicle) heroName.text = "БАНКА ПЕПСИ";
            else if (unit != null && unit.IsCorruptedHero) heroName.text = $"ИСК. {(look.ShortName ?? look.Name ?? "").ToUpperInvariant()}";
            else heroName.text = look.ShortName ?? look.Name;
            var portraitUnit = (isInspecting && inspectedFogged) ? null
                : (unit?.Kind == UnitKind.Decoy && unit.Loadout == Loadouts.HeroDecoy ? (world?.GetMasterTargetHero(unit) ?? unit) : unit);
            shownHeroPortrait = null;
            hasShownHeroPortrait = false;
            ApplyHeroPortrait(ResolveDisplayedPortrait(loadout, portraitUnit));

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
                slot.AltCard = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.AltCard.AddToClassList("slot-alt-card");
                slot.AltCardImage = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.AltCardImage.AddToClassList("slot-alt-image");
                slot.AltCardProgress = new AbilityProgress();
                slot.AltCardCooldown = new Label { pickingMode = PickingMode.Ignore };
                slot.AltCardCooldown.AddToClassList("slot-alt-cd");
                slot.AltCard.Add(slot.AltCardImage);
                slot.AltCard.Add(slot.AltCardProgress);
                slot.AltCard.Add(slot.AltCardCooldown);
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
                slot.Image.Add(slot.AltCard);
                slot.Image.Add(slot.Counter);
                slot.Image.Add(slot.QueueBadge);

                slot.SealedOverlay = new VisualElement { name = "slot-sealed-overlay", pickingMode = PickingMode.Ignore };
                slot.SealedOverlay.style.position = Position.Absolute;
                slot.SealedOverlay.style.left = -6;
                slot.SealedOverlay.style.right = -6;
                slot.SealedOverlay.style.top = -6;
                slot.SealedOverlay.style.bottom = -6;
                slot.SealedOverlay.style.alignItems = Align.Center;
                slot.SealedOverlay.style.justifyContent = Justify.Center;
                slot.SealedOverlay.style.display = DisplayStyle.None;
                slot.SealedTimer = new Label { pickingMode = PickingMode.Ignore };
                slot.SealedTimer.style.color = new Color(0.76f, 1.0f, 0.86f, 1f);
                slot.SealedTimer.style.fontSize = 18;
                slot.SealedTimer.style.unityFontStyleAndWeight = FontStyle.Bold;
                slot.SealedTimer.style.unityTextAlign = TextAnchor.MiddleCenter;
                slot.SealedTimer.style.textShadow = new TextShadow
                {
                    offset = new Vector2(0f, 1.5f),
                    blurRadius = 4f,
                    color = new Color(0.02f, 0.14f, 0.08f, 0.98f),
                };
                slot.SealedOverlay.Add(slot.SealedTimer);
                slot.Image.Add(slot.SealedOverlay);

                // Moment-of-rip flash + flying ripped-off skill card + paper scraps (hero-agnostic tear animation)
                slot.SealedFlash = new VisualElement { name = "slot-sealed-flash", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform | UsageHints.DynamicColor };
                slot.SealedFlash.style.position = Position.Absolute;
                slot.SealedFlash.style.left = -8;
                slot.SealedFlash.style.right = -8;
                slot.SealedFlash.style.top = -8;
                slot.SealedFlash.style.bottom = -8;
                slot.SealedFlash.style.borderTopLeftRadius = 6;
                slot.SealedFlash.style.borderTopRightRadius = 6;
                slot.SealedFlash.style.borderBottomLeftRadius = 6;
                slot.SealedFlash.style.borderBottomRightRadius = 6;
                slot.SealedFlash.style.backgroundColor = new Color(0.45f, 1.0f, 0.72f, 0.92f);
                slot.SealedFlash.style.display = DisplayStyle.None;
                slot.Image.Add(slot.SealedFlash);

                slot.SealedFlyer = new VisualElement { name = "slot-sealed-flyer", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform | UsageHints.DynamicColor };
                slot.SealedFlyer.style.position = Position.Absolute;
                slot.SealedFlyer.style.left = 3;
                slot.SealedFlyer.style.right = 3;
                slot.SealedFlyer.style.top = 3;
                slot.SealedFlyer.style.bottom = 3;
                slot.SealedFlyer.style.borderTopLeftRadius = 8;
                slot.SealedFlyer.style.borderTopRightRadius = 8;
                slot.SealedFlyer.style.borderBottomLeftRadius = 8;
                slot.SealedFlyer.style.borderBottomRightRadius = 8;
                slot.SealedFlyer.style.overflow = Overflow.Visible;
                slot.SealedFlyer.style.display = DisplayStyle.None;
                slot.SealedFlyerFrame = new VisualElement { name = "slot-sealed-flyer-frame", pickingMode = PickingMode.Ignore };
                slot.SealedFlyerFrame.style.position = Position.Absolute;
                slot.SealedFlyerFrame.style.left = -8;
                slot.SealedFlyerFrame.style.right = -8;
                slot.SealedFlyerFrame.style.top = -8;
                slot.SealedFlyerFrame.style.bottom = -8;
                slot.SealedFlyer.Add(slot.SealedFlyerFrame);
                slot.Image.Add(slot.SealedFlyer);

                slot.SealedScraps = new VisualElement[4];
                for (int s = 0; s < slot.SealedScraps.Length; s++)
                {
                    var sc = new VisualElement { name = $"slot-sealed-scrap-{s}", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform | UsageHints.DynamicColor };
                    sc.style.position = Position.Absolute;
                    sc.style.left = 22;
                    sc.style.top = 22;
                    sc.style.width = s == 3 ? 7 : 10;
                    sc.style.height = s == 3 ? 7 : 6;
                    sc.style.backgroundColor = s == 3
                        ? new Color(0.42f, 1.0f, 0.70f, 0.96f)
                        : new Color(0.98f, 0.95f, 0.88f, 0.98f);
                    sc.style.display = DisplayStyle.None;
                    slot.Image.Add(sc);
                    slot.SealedScraps[s] = sc;
                }

                slot.Root.Add(slot.Image);
                slot.Root.Add(slot.AltPip);

                slot.Root.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (HudChatAnnouncer.IsAltClick(e))
                    {
                        e.StopPropagation();
                        bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                        HudChatAnnouncer.AnnounceAbility(
                            net, world, ownHero, unit, slot.AbilityIndex, slot.Key,
                            isEnemy, inspectedSkillsFogged, hideAbilityCooldowns, hideEnemyDetails, net != null && net.CanPreview);
                        return;
                    }
                    if (IsReadOnlyInspect) return;
                    if (triadArenaActive && unit != null
                        && ((unit.Kind == UnitKind.Master && triadHudRole != TriadRole.Hands)
                            || (unit.Kind != UnitKind.Master && triadHudRole != TriadRole.Head)))
                    {
                        e.StopPropagation();
                        NotifySlotRejected(slot.SlotIndex, unit.Kind == UnitKind.Master ? "МАСТЕР У РУК" : "СПОСОБНОСТИ У ГОЛОВЫ");
                        return;
                    }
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
                            if (active is ICommandBookAbility cmdBook)
                            {
                                e.StopPropagation();
                                if (cmdBook.TryGetCommandBookState(world, unit, out var cbState) && cbState.ReadySlotCount >= 2)
                                {
                                    GameAudioManager.PlayUiClick();
                                    net?.RequestSelectCommandBookSlot(-1);
                                }
                                else
                                {
                                    playerInput?.OpenCommandBook(world, unit);
                                }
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
                    if (slot.ShownSealed) return;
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
            if (sealEmblem != null && HudAssets.LoadTexture("Hud/cmd_seal_1") is Texture2D sealTex)
                sealEmblem.style.backgroundImage = new StyleBackground(sealTex);
        }

        static readonly string[] QueueCountStrings = { "", "ОЧЕР", "ОЧ×2", "ОЧ×3", "ОЧ×4", "ОЧ×5", "ОЧ×6", "ОЧ×7", "ОЧ×8" };

        static string FormatQueueCount(int queued) =>
            (uint)queued < (uint)QueueCountStrings.Length ? QueueCountStrings[queued] : $"ОЧ×{queued}";

        static string FormatWholeSec(int sec) => HudFormat.WholeSec(sec);

        static string FormatTenthsSec(float value) => HudFormat.TenthSec(value);

        /// <summary>Radial cooldown mask, cast/charge reveal, golden active-window sweep, and sky-blue charge recharge ring.</summary>
        sealed class AbilityProgress : VisualElement
        {
            static readonly Color CooldownMaskColor = new Color(0.02f, 0.03f, 0.06f, 0.80f);
            static readonly Color CastMaskColor = new Color(0.18f, 0.88f, 0.42f, 0.42f);
            static readonly Color ChargeTrackColor = new Color(0.06f, 0.10f, 0.16f, 0.70f);
            static readonly Color ChargeFillColor = new Color(0.42f, 0.78f, 1.00f, 0.96f);
            static readonly Color WindowArcColor = new Color(0.96f, 0.79f, 0.36f, 0.95f);

            float cooldown, cast = -1f, window = -1f, charge = -1f, highlight;

            public AbilityProgress()
            {
                AddToClassList("ability-progress");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetProgress(float cooldownFraction, float castFraction, float windowFraction, float chargeFraction = -1f, float highlightPulse = 0f)
            {
                cooldownFraction = Mathf.Clamp01(cooldownFraction);
                castFraction = castFraction < 0f ? -1f : Mathf.Clamp01(castFraction);
                windowFraction = windowFraction < 0f ? -1f : Mathf.Clamp01(windowFraction);
                chargeFraction = chargeFraction < 0f ? -1f : Mathf.Clamp01(chargeFraction);
                highlightPulse = Mathf.Clamp01(highlightPulse);
                if (Mathf.Abs(cooldown - cooldownFraction) < 0.002f
                    && Mathf.Abs(cast - castFraction) < 0.002f
                    && Mathf.Abs(window - windowFraction) < 0.002f
                    && Mathf.Abs(charge - chargeFraction) < 0.002f
                    && Mathf.Abs(highlight - highlightPulse) < 0.015f) return;
                cooldown = cooldownFraction;
                cast = castFraction;
                window = windowFraction;
                charge = chargeFraction;
                highlight = highlightPulse;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                bool hasCd = cooldown > 0f;
                bool hasCast = cast >= 0f && cast < 1f;
                bool hasCharge = charge >= 0f;
                bool hasWindow = window > 0f;
                bool hasHighlight = highlight > 0f;
                if (!hasCd && !hasCast && !hasCharge && !hasWindow && !hasHighlight) return;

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
                if (hasHighlight)
                {
                    mb.AddRectFilled(rect, new Color(1.00f, 0.84f, 0.30f, 0.16f * highlight));
                    const float inset = 1.5f;
                    mb.AddRectOutline(
                        new Vector2(rect.xMin + inset, rect.yMin + inset),
                        Mathf.Max(0f, rect.width - inset * 2f),
                        Mathf.Max(0f, rect.height - inset * 2f),
                        2.5f,
                        new Color(1.00f, 0.88f, 0.44f, 0.92f * highlight));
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
            view.Root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!HudChatAnnouncer.IsAltClick(e)) return;
                e.StopPropagation();
                bool isEnemy = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero);
                HudChatAnnouncer.AnnounceBuff(net, world, ownHero, unit, view.Info, isEnemy, inspectedFogged);
            });
            buffBar.Add(view.Root);
            return view;
        }
    }
}
