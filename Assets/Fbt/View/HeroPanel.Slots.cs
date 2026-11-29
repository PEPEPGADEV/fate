using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class HeroPanel
    {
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
                : remaining >= 1f ? FormatWholeInt(Mathf.CeilToInt(remaining))
                : remaining > 0f ? FormatTenths(remaining) : "";
            if (text != slot.ShownCooldown) slot.Cooldown.text = slot.ShownCooldown = text;

            var (curCount, maxCount) = ability.SlotCounter(unit);
            int sealCost = ability is MasterAbilityBase mbCost ? mbCost.ManaCost(unit) : 0;
            string counterText = maxCount > 0 ? $"{curCount}/{maxCount}" : sealCost > 0 ? FormatWholeInt(sealCost) : "";
            if (counterText != slot.ShownCounter)
            {
                slot.ShownCounter = counterText;
                slot.Counter.text = counterText;
                slot.Counter.style.display = !string.IsNullOrEmpty(counterText) ? DisplayStyle.Flex : DisplayStyle.None;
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
                if (comboCol != null) comboCol.style.display = DisplayStyle.None;
                if (comboDivider != null) comboDivider.style.display = DisplayStyle.None;
                return;
            }
            bool visible = world.IsSlotVisible(unit, slot.AbilityIndex);
            if (comboCol != null) comboCol.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (comboDivider != null) comboDivider.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                if (hoveredSlot == slot) HideTooltip();
                return;
            }

            var look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out var ability);
            if (look?.IconTexture != null && look.IconTexture != slot.ShownIcon)
            {
                slot.ShownIcon = look.IconTexture;
                comboArt.style.backgroundImage = new StyleBackground(look.IconTexture);
            }

            float rem = ability.CooldownRemaining;
            bool casting = unit.Casting == ability;
            bool lockedByRelic = ability.IsLocked(world, unit);
            float activeWin = ability.ActiveWindowFraction(world, unit, out float activeRem);
            bool active = unit.IsComboProtected || activeWin >= 0f;
            bool canCastNow = !lockedByRelic && ability.CanUseInCurrentState(world, unit);
            float cdFrac = ability.Cooldown > 0f && rem > 0f ? Mathf.Clamp01(rem / ability.Cooldown) : 0f;
            float castFrac = casting ? ability.CastFraction(unit) : -1f;
            comboProgress?.SetProgress(cdFrac, castFrac, activeWin);

            bool ready = rem <= 0f && !active && unit.IsAlive && canCastNow;
            bool cooling = rem > 0f || lockedByRelic || (!active && !casting && !canCastNow);
            comboBanner.EnableInClassList("ready", ready);
            comboBanner.EnableInClassList("cooling", cooling);
            comboBanner.EnableInClassList("active", active || casting);
            comboBanner.EnableInClassList("rejected", now < slot.RejectUntil);
            comboCol?.EnableInClassList("cooling", cooling);
            comboCol?.EnableInClassList("active", active || casting);

            string cText = lockedByRelic ? "нужна рел."
                : active ? (activeRem > 0f ? FormatTenths(activeRem) + " с" : "активно")
                : casting ? FormatTenths(ability.CastDisplayValue(unit)) + " с"
                : rem >= 1f ? FormatWholeInt(Mathf.CeilToInt(rem)) + " с"
                : rem > 0f ? FormatTenths(rem) + " с"
                : canCastNow ? "комбо"
                : "нужна F";
            if (cText != shownComboStatus)
                comboStatus.text = shownComboStatus = cText;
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
                    FillSector(p, rect.center, radius, -90f + (1f - cooldown) * 360f, 270f, new Color(0.02f, 0.03f, 0.06f, 0.80f));
                if (cast >= 0f && cast < 1f)
                    FillSector(p, rect.center, radius, -90f, -90f + cast * 360f, new Color(0.18f, 0.88f, 0.42f, 0.42f));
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
    }
}
