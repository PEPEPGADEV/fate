using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static Texture2D valencinaFutureIcon, valencinaOverheatIcon, valencinaSlashIcon, valencinaPoiseIcon, valencinaRoundIcon, valencinaIncisionIcon, valencinaGoldenIcon, valencinaDuelIcon;
        static bool valencinaFutureTried, valencinaOverheatTried, valencinaSlashTried, valencinaPoiseTried, valencinaRoundTried, valencinaIncisionTried, valencinaGoldenTried, valencinaDuelTried;

        /// <summary>What she leaves on an enemy.</summary>
        static bool TryCollectValencinaModifier(Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (!(m is ValencinaIncisionModifier mark)) return false;
            var icon = AbilityVisual.LoadHudIcon(ref valencinaIncisionIcon, ref valencinaIncisionTried, "Hud/valencina_spada");
            float bonus = ValencinaD.Of(mark.Caster)?.IncisionDamageMultiplier ?? 0f;
            results.Add(new HudBuffInfo
            {
                Key = "valencina-incision",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "РАЗРЕЗ" : null,
                Badge = mark.IsOpen ? null : $"{mark.Cuts}/{mark.Needed}",
                Remaining = mark.Remaining,
                Fraction = mark.TotalDuration > 0.01f ? Mathf.Clamp01(mark.Remaining / mark.TotalDuration) : -1f,
                Title = mark.IsOpen ? "Вскрытие" : "Надрезы",
                Description = !includeTooltipText ? null : !mark.IsOpen
                    ? $"Золотые попадания Валенсины: {mark.Cuts} из {mark.Needed}. На {mark.Needed}-м откроется Вскрытие. Каждое продлевает надрезы, снимаются развеиванием."
                    : $"Последний удар D или R Валенсины сорвёт метку и нанесёт ещё {bonus:0.##} × ЛОВ урона. Не продлевается, снимается развеиванием.",
            });
            return true;
        }

        // Her states live on the ability, not on modifiers. The eye is on its bar only; momentum and rounds are not shown to an enemy.
        static void AddValencinaBuffs(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (!(ValencinaD.Of(unit) is ValencinaD d)) return;
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaRoundIcon, ref valencinaRoundTried, "Hud/valencina_round");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-rounds",
                    Kind = d.Drum > 0 ? HudBuffKind.Buff : HudBuffKind.Cooldown,
                    Icon = icon,
                    Glyph = icon == null ? "ПАТР" : null,
                    Badge = FormatTimes(d.Drum),
                    Fraction = -1f,
                    OwnSideOnly = true,
                    Title = "Патроны",
                    Description = !includeTooltipText ? null
                        : $"В барабане {d.Drum} из {d.DrumMax}. Золотой удар тратит патрон: больше урона и Burn. Полный барабан дают E, конец G и конец перегрева. Нельзя развеять.",
                });
            }
            if (d.Overheated)
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaOverheatIcon, ref valencinaOverheatTried, "Hud/valencina_overheat");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-overheat",
                    Kind = HudBuffKind.Debuff,
                    Icon = icon,
                    Glyph = icon == null ? "ЖАР" : null,
                    Badge = $"{Mathf.FloorToInt(d.ExitProgress)}/{d.OverheatExit:0}",
                    Fraction = Mathf.Clamp01(d.ExitProgress / d.OverheatExit),
                    Title = "Перегрев",
                    Description = !includeTooltipText ? null
                        : $"Глаз погас: нет уклонений, ритма, Burn, E и G, урон −{d.OverheatDamageReductionPct:0}%. Зато её ударов не сбить, и выстрелы не тратят патроны. " +
                          $"Выход при {d.OverheatExit:0}: +{d.OverheatGainPerSecond:0.#} в секунду, +{d.OverheatClashGain:0} за столкновение. Потом глаз и барабан полные, разгон с нуля, G открыт.",
                });
            }
            if (unit.FindAbility<ValencinaE>() is { SlashRemaining: > 0f } read)
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaSlashIcon, ref valencinaSlashTried, "Hud/valencina_e");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-read-slash",
                    Kind = HudBuffKind.Ready,
                    Icon = icon,
                    Glyph = icon == null ? "УДАР" : null,
                    Badge = $"{read.SlashRemaining:0.0}",
                    Fraction = Mathf.Clamp01(read.SlashRemaining / read.SlashWindow),
                    Title = "Ответный разрез",
                    Description = !includeTooltipText ? null
                        : $"Следующая базовая атака бьёт с {read.SlashRange:0}: рывок сквозь цель и всех на пути, Тремор, Burn и взрыв Тремора.",
                });
            }
            if (d.Foreseeing)
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaSlashIcon, ref valencinaSlashTried, "Hud/valencina_e");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-foresight",
                    Kind = HudBuffKind.Ready,
                    Icon = icon,
                    Glyph = icon == null ? "ПРОЗ" : null,
                    Badge = $"{d.Slips}/{d.SlipMax}",
                    Fraction = -1f,
                    Title = "Прозрение",
                    Description = !includeTooltipText ? null
                        : $"До конца серии D проходит мимо вражеских умений не выше LVL своего удара: они не задевают её и не сбиваются. Каждое стоит {d.SlipEye} глаза и усиливает третий удар на {d.SlipDamagePct:0}%, до {d.SlipMax} раз.",
                });
            }
            if (d.SpadaStacks > 0)
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaGoldenIcon, ref valencinaGoldenTried, "Hud/valencina_golden");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-spada",
                    Kind = d.SpadaStacks >= ValencinaTalents.SpadaMax ? HudBuffKind.Ready : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "SPADA" : null,
                    Badge = FormatTimes(d.SpadaStacks),
                    Remaining = d.SpadaRemaining,
                    Fraction = Mathf.Clamp01(d.SpadaRemaining / ValencinaTalents.SpadaDuration),
                    Title = "La Spada di Palermo",
                    Description = !includeTooltipText ? null
                        : $"Урон умений +{d.SpadaStacks * ValencinaTalents.SpadaDamagePct:0}%. Каждый взрыв Тремора от её умений даёт ещё {ValencinaTalents.SpadaDamagePct:0}%, до {ValencinaTalents.SpadaMax} раз, и продлевает эффект.",
                });
            }
            if (d.FuocoHits > 0)
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaSlashIcon, ref valencinaSlashTried, "Hud/valencina_e");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-fuoco",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "FUOCO" : null,
                    Badge = $"{d.FuocoHits}/{ValencinaTalents.FuocoHits}",
                    Fraction = -1f,
                    OwnSideOnly = true,
                    Title = "Fuoco a Volontà",
                    Description = !includeTooltipText ? null : $"Золотых попаданий по героям: {d.FuocoHits}. На {ValencinaTalents.FuocoHits}-м следующая базовая атака станет рывком, как после удачного E.",
                });
            }
            if (d.DuelTargetId >= 0)
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaDuelIcon, ref valencinaDuelTried, "Hud/valencina_top");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-duel",
                    Kind = HudBuffKind.Ready,
                    Icon = icon,
                    Glyph = icon == null ? "ДУЭЛЬ" : null,
                    Badge = $"{d.DuelRemaining:0.0}",
                    Fraction = Mathf.Clamp01(d.DuelRemaining / ValencinaTalents.DuelistDuration),
                    OwnSideOnly = true,
                    Title = "Дуэлянт",
                    Description = !includeTooltipText ? null : "Первый золотой удар по герою, который проиграл ей столкновение, станет критом.",
                });
            }
            bool candela = ValencinaTalents.HasCandela(unit);
            if (d.Future > 0)
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaFutureIcon, ref valencinaFutureTried, "Hud/valencina_future");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-future",
                    Kind = d.AtPeak ? HudBuffKind.Ready : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "РАЗГ" : null,
                    Badge = FormatTimes(d.Future),
                    OwnSideOnly = true,
                    Fraction = -1f,
                    Title = candela ? d.Lit ? "Свеча горит" : "Свеча" : "Разгон",
                    Description = !includeTooltipText ? null
                        : $"Откаты быстрее на {d.Future * d.FutureCooldownPct:0}%, замахи на {d.Future * d.FutureCastSpeedPct:0}%, ритм на {d.Future * d.FutureRhythmPct:0}%. " +
                          (candela ? (d.Lit ? $"Глаз горит по 1 за {d.PeakEyeInterval:0.#} с до самого перегрева, и вне боя тоже. " : "Глаз загорится от первого попадания по герою. ") +
                              $"Нажатие мимо ритма не трогает разгон, но стоит {ValencinaTalents.CandelaMissEye} глаза."
                          : (d.AtPeak ? "Полный разгон сжигает глаз. " : "") +
                              $"Нажатие мимо ритма снимает {d.MissFuturePct:0}%. Через {d.FutureDecayDelay:0.#} с без столкновений и урона (своего или полученного) начинает падать."),
                });
            }
            if (d.Poise > 0)
            {
                var icon = AbilityVisual.LoadHudIcon(ref valencinaPoiseIcon, ref valencinaPoiseTried, "Hud/valencina_poise");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-poise",
                    Kind = d.Poise >= d.PoiseMax ? HudBuffKind.Ready : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "КРИТ" : null,
                    Badge = FormatTimes(d.Poise),
                    Fraction = -1f,
                    Title = "Poise",
                    Description = !includeTooltipText ? null
                        : $"Шанс крита умений {d.CritChance * 100f:0}%: {d.PoiseCritPct:0.#}% за стак, максимум {d.PoiseMax} стаков. Крит наносит +{d.CritDamagePct:0}% урона и снимает {d.PoiseCritLossPct:0}% стаков. " +
                          $"+{d.PoisePerGolden} за золотой удар, +{d.PoisePerClash} за выигранное столкновение, ничью или удачное E. Через {d.PoiseDecayDelay:0.#} с без столкновений и урона начинает таять.",
                });
            }
        }
    }
}