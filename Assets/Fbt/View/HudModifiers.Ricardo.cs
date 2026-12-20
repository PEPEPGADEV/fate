using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        internal static bool TryGetTargetBlinkCooldown(Unit target, Unit viewer, Unit controlled, Simulation world,
            out float remaining, out float duration, out bool ready, out Texture2D icon)
        {
            remaining = 0f;
            duration = 0f;
            ready = false;
            icon = null;
            if (target == null || !target.IsAlive || target.Kind != UnitKind.Hero) return false;

            var pen = RicardoStrictRulePenaltyModifier.Of(target);
            if (pen == null || !pen.HasStrictMark || pen.Remaining <= 0f || pen.Caster == null || pen.Caster.Team == target.Team)
                return false;

            bool isSpectator = viewer == null;
            bool visible = isSpectator
                || viewer.Team == pen.Caster.Team
                || (controlled != null && controlled.Team == pen.Caster.Team);
            if (!visible) return false;

            duration = RicardoTalents.StrictRuleBlinkCooldown;
            remaining = world != null && world.Wtf ? 0f : Mathf.Max(0f, pen.BlinkCooldownRemaining);
            ready = remaining <= 0.05f;
            icon = AbilityVisual.RicardoVendettaIcon;
            return true;
        }

        static void CollectRicardoModifiers(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (unit == null) return;
            var mods = unit.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                switch (mods[i])
                {
                    case RicardoVendettaModifier v when v.Stacks > 0:
                    {
                        bool permanent = v.PermanentUntilConsumed;
                        string badge = permanent
                            ? (v.MaxStacks > 1 && v.Stacks > 1 ? FormatInfTimes(v.Stacks) : "∞")
                            : (v.MaxStacks > 1 ? FormatTimes(v.Stacks) : "МЕСТЬ");
                        string desc = null;
                        if (includeTooltipText)
                        {
                            string stackPart = v.MaxStacks > 1 ? $"Зарядов: {v.Stacks}/{v.MaxStacks}. " : "";
                            string permPart = permanent ? " Не спадает по времени до поглощения." : "";
                            float basePct = RicardoD.Of(v.Caster)?.MarkedDamageBonusPct ?? 10f;
                            bool hasVengeance = v.Caster != null && RicardoTalents.HasVengeance(v.Caster);
                            float totalPct = basePct + (hasVengeance ? RicardoTalents.VengeanceMarkedDamagePct : 0f);
                            string bonusPart = hasVengeance
                                ? $" Способности Рикардо наносят +{totalPct:0}% урона и накладывают ×{RicardoTalents.VengeanceMarkedBleedMultiplier} кровотечения."
                                : $" Способности Рикардо наносят +{totalPct:0}% урона.";
                            desc = $"{stackPart}Следующая способность Рикардо по цели усилена и поглощает метку.{permPart}{bonusPart}";
                        }
                        results.Add(new HudBuffInfo
                        {
                            Key = "ricardo-vendetta",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.RicardoVendettaIcon,
                            Glyph = "МЕСТЬ",
                            Badge = badge,
                            Remaining = permanent ? 0f : v.Remaining,
                            Fraction = !permanent && v.TotalDuration > 0f ? Mathf.Clamp01(v.Remaining / v.TotalDuration) : -1f,
                            Title = "Метка мести",
                            Description = desc,
                        });
                        break;
                    }
                    case RicardoFamilyGuardModifier fg:
                    {
                        var famIcon = AbilityVisual.For(RicardoDFamily.Of(fg.Caster))?.IconTexture ?? AbilityVisual.RicardoTattooIcon;
                        float counterMin = RicardoF.Of(fg.Caster)?.CounterMinDamage ?? RicardoF.DefaultCounterMinDamage;
                        results.Add(new HudBuffInfo
                        {
                            Key = "ricardo-family-guard",
                            Kind = HudBuffKind.Shield,
                            Icon = famIcon,
                            Glyph = "БРАТ",
                            Badge = "БРАТ",
                            Remaining = fg.Remaining,
                            Fraction = fg.TotalDuration > 0f ? Mathf.Clamp01(fg.Remaining / fg.TotalDuration) : -1f,
                            Title = "БРАТАААН!",
                            Description = includeTooltipText
                                ? $"При следующем вражеском ударе Рикардо перенесётся к вам, оттолкнёт в сторону и примет удар на себя. При 10 зарядах Мести и полученном уроне ≥ {counterMin:0} он бесплатно контратакует с помощью F."
                                : null,
                        });
                        break;
                    }
                    case RicardoTattooOverloadModifier ov:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "ricardo-tattoo-overload",
                            Kind = HudBuffKind.Parry,
                            Icon = AbilityVisual.RicardoTattooIcon,
                            Glyph = "ТАТУ",
                            Badge = FormatTimesRate(ov.CooldownRate),
                            Remaining = ov.Remaining,
                            Fraction = ov.TotalDuration > 0f ? Mathf.Clamp01(ov.Remaining / ov.TotalDuration) : -1f,
                            Title = "Перегрузка тату",
                            Description = includeTooltipText
                                ? $"+{Mathf.RoundToInt(ov.MagicResistAdd * 100f)}% магического сопротивления, скорость перезарядки ×{ov.CooldownRate:0.##}. Заряды Мести не спадают. Затем наступает истощение."
                                : null,
                        });
                        break;
                    }
                    case RicardoTattooCrashModifier cr:
                    {
                        int statLoss = Mathf.RoundToInt(-RicardoTalents.TheMiddleCrashAllStats);
                        int mrLoss = Mathf.RoundToInt(-RicardoTalents.TheMiddleCrashMr * 100f);
                        int msLoss = Mathf.RoundToInt(-RicardoTalents.TheMiddleCrashMs);
                        results.Add(new HudBuffInfo
                        {
                            Key = "ricardo-tattoo-crash",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.RicardoTattooIcon,
                            Glyph = "ОТДАЧА",
                            Badge = FormatMinus(statLoss),
                            Remaining = cr.Remaining,
                            Fraction = cr.TotalDuration > 0f ? Mathf.Clamp01(cr.Remaining / cr.TotalDuration) : -1f,
                            Title = "Истощение после перегрузки",
                            Description = includeTooltipText
                                ? $"−{statLoss} ко всем характеристикам, −{mrLoss}% сопротивления магии и −{msLoss} скорости передвижения. Нельзя развеять."
                                : null,
                        });
                        break;
                    }
                    case RicardoStrictRulePenaltyModifier sr:
                    {
                        int statLoss = Mathf.RoundToInt(-RicardoTalents.StrictRulePenaltyAllStats);
                        string desc = null;
                        if (includeTooltipText)
                        {
                            int mrLoss = Mathf.RoundToInt(-RicardoTalents.StrictRulePenaltyMr * 100f);
                            string extra = sr.HasStrictMark && sr.RevealsToEnemies
                                ? " Цель раскрыта в тумане войны и отмечена неснимаемой Меткой мести на всё время штрафа."
                                : sr.HasStrictMark
                                    ? " Отмечена неснимаемой Меткой мести на всё время штрафа."
                                    : sr.RevealsToEnemies
                                        ? " Цель раскрыта в тумане войны для вражеской команды."
                                        : "";
                            string blinkPart = sr.HasStrictMark
                                ? (sr.BlinkAvailable
                                    ? $" Рикардо может перенестись к цели через A на расстоянии до {RicardoTalents.StrictRuleBlinkRange:0} (перезарядка {RicardoTalents.StrictRuleBlinkCooldown:0} с — готово)."
                                    : $" Перенос Рикардо через A перезаряжается ({sr.BlinkCooldownRemaining:0.0} с).")
                                : "";
                            desc = $"−{statLoss} ко всем характеристикам и −{mrLoss}% сопротивления магии (нельзя развеять).{extra}{blinkPart}";
                        }
                        results.Add(new HudBuffInfo
                        {
                            Key = "ricardo-strict-rule-penalty",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.RicardoVendettaIcon,
                            Glyph = "ПРАВИЛО",
                            Badge = sr.HasStrictMark ? "МЕТКА" : FormatMinus(statLoss),
                            Remaining = sr.Remaining,
                            Fraction = sr.TotalDuration > 0f ? Mathf.Clamp01(sr.Remaining / sr.TotalDuration) : -1f,
                            Title = "Нарушение правила",
                            Description = desc,
                        });
                        break;
                    }
                    case RicardoBarrierModifier bar when bar.CurrentAmount > 0.5f:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "ricardo-barrier",
                            Kind = HudBuffKind.Shield,
                            Icon = AbilityVisual.For(RicardoF.Of(unit))?.IconTexture ?? AbilityVisual.RicardoTattooIcon,
                            Glyph = "ЩИТ",
                            Badge = FormatInt(Mathf.RoundToInt(bar.CurrentAmount)),
                            Remaining = bar.Remaining,
                            Fraction = bar.TotalDuration > 0f ? Mathf.Clamp01(bar.Remaining / bar.TotalDuration) : -1f,
                            Title = "Барьер Среднего",
                            Description = includeTooltipText
                                ? $"Поглощает до {bar.CurrentAmount:0} любого входящего урона."
                                : null,
                        });
                        break;
                    }
                    case RicardoSlowModifier slow:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "ricardo-slow",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.RicardoVendettaIcon,
                            Glyph = "ЗАМЕДЛ",
                            Badge = FormatMinusPct(Mathf.RoundToInt(slow.SlowPct)),
                            Remaining = slow.Remaining,
                            Fraction = slow.TotalDuration > 0f ? Mathf.Clamp01(slow.Remaining / slow.TotalDuration) : -1f,
                            Title = "Замедление от удара",
                            Description = includeTooltipText
                                ? $"Скорость передвижения снижена на {slow.SlowPct:0}%."
                                : null,
                        });
                        break;
                    }
                }
            }

            var rd = RicardoD.Of(unit);
            if (rd != null)
            {
                if (rd.IsFullStacks)
                {
                    bool frozen = RicardoTattooOverloadModifier.Of(unit) != null;
                    float maxDecay = Mathf.Max(0.1f, rd.EffectiveMaxStackDecayDuration(unit));
                    float rem = Mathf.Max(0f, rd.MaxStackDecayRemaining);
                    int strBonus = Mathf.RoundToInt(rd.Stacks * rd.StrengthPerStack);
                    results.Add(new HudBuffInfo
                    {
                        Key = "ricardo-full-stacks",
                        Kind = HudBuffKind.Parry,
                        Icon = AbilityVisual.RicardoTattooIcon,
                        Glyph = "10/10",
                        Badge = FormatStackRatio(rd.Stacks, rd.MaxStacks),
                        Remaining = frozen ? 0f : rem,
                        Fraction = frozen ? 1f : Mathf.Clamp01(rem / maxDecay),
                        Title = "Максимум зарядов Мести",
                        Description = !includeTooltipText ? null : unit.ArePassivesDisabled
                            ? "Пока пассивные способности отключены, заряды не дают Силу."
                            : frozen
                            ? $"+{strBonus} к Силе, все способности усилены, а контратака F применяет бесплатную T. Таймер сброса остановлен Перегрузкой тату."
                            : $"+{strBonus} к Силе, все способности усилены, а контратака F применяет бесплатную T. Сбросятся до 0 через {rem:0.0} с без получения урона от вражеских героев.",
                    });
                }

                if (rd.AllAlliesInRange && RicardoTalents.HasTheFamily(unit))
                {
                    int strBonus = Mathf.RoundToInt(RicardoTalents.TheFamilyAllAlliesStrBonus);
                    results.Add(new HudBuffInfo
                    {
                        Key = "ricardo-family-together",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.For(rd)?.IconTexture ?? AbilityVisual.RicardoTattooIcon,
                        Glyph = "СЕМЬЯ",
                        Badge = FormatPlus(strBonus),
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Семья рядом",
                        Description = includeTooltipText
                            ? $"Рикардо получает +{strBonus} к Силе, пока все живые союзные герои находятся в радиусе {rd.EffectiveAllyRadius(unit):0}."
                            : null,
                    });
                }
            }

            var rf = RicardoF.Of(unit);
            if (rf != null && rf.Guarding)
            {
                float rem = Mathf.Max(0f, rf.StageDuration - rf.Elapsed);
                results.Add(new HudBuffInfo
                {
                    Key = "ricardo-guard-stance",
                    Kind = HudBuffKind.Parry,
                    Icon = AbilityVisual.For(rf)?.IconTexture,
                    Glyph = "СТОЙКА",
                    Badge = "КОНТР",
                    Remaining = rem,
                    Fraction = rf.StageDuration > 1e-4f ? Mathf.Clamp01(rem / rf.StageDuration) : -1f,
                    CombatLevel = rf.EffectiveCombatLevel(unit),
                    Title = "Стойка Среднего",
                    Description = includeTooltipText
                        ? $"Прямой удар врага (урон ≥ {rf.CounterMinDamage:0}) активирует очищение и контратаку. При 0–4 зарядах Мести Рикардо совершает рывок, при 5–9 бесплатно применяет E, при 10 — T."
                        : null,
                });
            }
        }
    }
}
