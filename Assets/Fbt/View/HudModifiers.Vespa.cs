using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static HudBuffInfo MakeLightningFastBuff(Unit unit, int stacks, int maxStacks, int minTrigger, float remaining, float totalDuration, bool includeTooltipText)
        {
            int lvl = VespaF.Of(unit) is VespaF f ? f.EffectiveCombatLevel(unit) : Simulation.BoostCombatLevel(unit, 2);
            return new HudBuffInfo
            {
                Key = "vespa-lightning-fast",
                Kind = stacks >= minTrigger ? HudBuffKind.Ready : HudBuffKind.Buff,
                Icon = AbilityVisual.VespaLightningFastIcon,
                Glyph = AbilityVisual.VespaLightningFastIcon == null ? "МОЛН" : null,
                Badge = FormatStackRatio(stacks, maxStacks),
                Remaining = remaining,
                Fraction = totalDuration > 0f ? Mathf.Clamp01(remaining / totalDuration) : -1f,
                Title = "Lightning Fast",
                Description = !includeTooltipText ? null
                    : stacks >= minTrigger
                        ? $"Стаки: {stacks}/{maxStacks}. Подойди к врагу (≤ 175), чтобы выполнить серию из {stacks} сквозных проходов LVL {lvl}."
                        : $"Скорость бега 1500 (не снижается). Стаки: {stacks}/{maxStacks} (+1 за каждые 400 дистанции; при {minTrigger}+ активируется серия проходов LVL {lvl}).",
            };
        }

        static HudBuffInfo MakeYellowHarpoonBuff(int stacks, int maxStacks, float remaining, float totalDuration, bool includeTooltipText) => new HudBuffInfo
        {
            Key = "vespa-yellow-harpoon",
            Kind = stacks >= maxStacks ? HudBuffKind.Ready : HudBuffKind.Buff,
            Icon = AbilityVisual.VespaYellowHarpoonIcon,
            Glyph = AbilityVisual.VespaYellowHarpoonIcon == null ? "ГАРП" : null,
            Badge = FormatStackRatio(stacks, maxStacks),
            Remaining = remaining,
            Fraction = totalDuration > 0f ? Mathf.Clamp01(remaining / totalDuration) : -1f,
            Title = "The Yellow Harpoon",
            Description = !includeTooltipText ? null
                : stacks >= maxStacks
                    ? $"Максимум стаков ({stacks}/{maxStacks}): навык E заменён на Yellow Apic Stinger."
                    : $"Стаки: {stacks}/{maxStacks}. При {maxStacks} стаках Flashburst Blade заменяется на Yellow Apic Stinger.",
        };

        static void AddVespaFPhaseBuff(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (unit == null || !(VespaF.Of(unit) is VespaF vf) || !vf.HasFreePathing(unit))
                return;
            var icon = AbilityVisual.VespaLightningFastIcon;
            results.Add(new HudBuffInfo
            {
                Key = "vespa-f-phase",
                Kind = HudBuffKind.Ready,
                Icon = icon,
                Glyph = icon == null ? "ФАЗА" : null,
                Badge = "ФАЗА",
                Remaining = vf.BuffRemaining,
                Fraction = vf.BuffDuration > 0f ? Mathf.Clamp01(vf.BuffRemaining / vf.BuffDuration) : -1f,
                Title = "Сквозной бег",
                Description = !includeTooltipText ? null
                    : "Maximize speed: во время Lightning Fast Веспа свободно пробегает сквозь стены, здания и возвышенности.",
            });
        }

        static HudBuffInfo MakeVespaTremorDebuff(TremorModifier tremor, bool includeTooltipText)
        {
            int capped = Mathf.Min(tremor.Stacks, tremor.MaxStacks);
            float burstStun = capped * tremor.StunPerStack;
            bool hemorrhage = VespaTalents.HasBeesting(tremor.Caster);
            bool reverb = VespaTalents.HasWaspsting(tremor.Caster);
            var icon = AbilityVisual.VespaTremorIconFor(tremor);
            var passive = VespaD.Of(tremor.Caster);
            float bleedRatio = passive != null ? passive.BleedTremorBurstRatio : ItemCatalog.VespaRelicBleedTremorBurstRatio;
            int bonusBleed = hemorrhage ? (int)System.MathF.Floor(capped * bleedRatio + 1e-4f) : 0;
            float ampPct = tremor.IncomingDamageAmpPercent;
            float statDrop = reverb ? capped * (passive != null ? passive.WaspstingStatReductionPerStack : VespaTalents.WaspstingStatReductionPerStack) : 0f;
            float statDur = passive != null ? passive.WaspstingStatDebuffDuration : VespaTalents.WaspstingStatDebuffDuration;

            string title = hemorrhage && reverb ? "Amplitude Entanglement"
                : reverb ? "Tremor - Reverb"
                : hemorrhage ? "Tremor - Hemorrhage"
                : "Тремор";
            string desc = null;
            if (includeTooltipText)
            {
                if (hemorrhage && reverb)
                    desc = $"Совмещение Tremor - Hemorrhage и Tremor - Reverb. Стаки: {tremor.Stacks}/{tremor.MaxStacks}. Получаемый урон увеличен на +{ampPct:0.#}%. При Tremor Burst оглушает на {burstStun:0.0} с, накладывает +{bonusBleed} Кровотечения и снижает все статы на −{statDrop:0.#} на {statDur:0.#} с.";
                else if (reverb)
                    desc = $"Стаки: {tremor.Stacks}/{tremor.MaxStacks}. Увеличивает получаемый целью урон на +{ampPct:0.#}%. При Tremor Burst оглушает цель на {burstStun:0.0} с и снижает все атрибуты (СИЛ/ЛОВ/ИНТ) на −{statDrop:0.#} на {statDur:0.#} с.";
                else if (hemorrhage)
                    desc = $"Стаки: {tremor.Stacks}/{tremor.MaxStacks}. При Tremor Burst поглощается, оглушает цель на {burstStun:0.0} с ({tremor.StunPerStack:0.##} с за стак) и дополнительно накладывает +{bonusBleed} Кровотечения (половина взорванного Тремора).";
                else
                    desc = $"Стаки: {tremor.Stacks}/{tremor.MaxStacks}. Сам по себе не действует; при Tremor Burst поглощается и оглушает цель на {burstStun:0.0} с ({tremor.StunPerStack:0.##} с за стак).";
            }

            return new HudBuffInfo
            {
                Key = "vespa-tremor",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "ТРЕМ" : null,
                Badge = FormatTimes(tremor.Stacks),
                Remaining = tremor.Remaining,
                Fraction = tremor.TotalDuration > 0f ? Mathf.Clamp01(tremor.Remaining / tremor.TotalDuration) : -1f,
                Title = title,
                Description = desc,
            };
        }

        static HudBuffInfo MakeVespaReverbDebuff(TremorReverbDebuffModifier reverb, int instanceIndex, bool includeTooltipText)
        {
            int drop = Mathf.RoundToInt(reverb.StatReduction);
            var icon = AbilityVisual.VespaTremorReverbIcon;
            return new HudBuffInfo
            {
                Key = $"vespa-reverb-debuff-{instanceIndex}",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "РЕВ" : null,
                Badge = $"-{drop}",
                Remaining = reverb.Remaining,
                Fraction = reverb.TotalDuration > 0f ? Mathf.Clamp01(reverb.Remaining / reverb.TotalDuration) : -1f,
                Title = "Tremor - Reverb (ослабление)",
                Description = !includeTooltipText ? null
                    : $"Снижает Силу, Ловкость и Интеллект на −{reverb.StatReduction:0.#} ({reverb.Stacks} взорванных стаков × {reverb.StatReductionPerStack:0.#}). Складывается с другими взрывами независимо.",
            };
        }

        static HudBuffInfo MakeVespaBleedDebuff(VespaBleedModifier bleed, bool includeTooltipText)
        {
            int procDmg = Mathf.RoundToInt((bleed.Caster?.Agility ?? 0f) * bleed.AgiMultiplier * bleed.Stacks);
            return new HudBuffInfo
            {
                Key = "vespa-bleed",
                Kind = HudBuffKind.Debuff,
                Icon = AbilityVisual.VespaBleedIcon,
                Glyph = AbilityVisual.VespaBleedIcon == null ? "КРОВЬ" : null,
                Badge = FormatTimes(bleed.Stacks),
                Remaining = bleed.Remaining,
                Fraction = bleed.TotalDuration > 0f ? Mathf.Clamp01(bleed.Remaining / bleed.TotalDuration) : -1f,
                Title = "Кровотечение",
                Description = !includeTooltipText ? null
                    : $"Стаки: {bleed.Stacks}/{bleed.MaxStacks}. Каждый нажатый навык наносит {bleed.AgiMultiplier:0.##} × ЛОВ × стаки ({procDmg} маг. урона до резиста) и снижает счётчик на {bleed.StackDecay}.",
            };
        }
    }
}
