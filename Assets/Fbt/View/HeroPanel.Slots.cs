using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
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
