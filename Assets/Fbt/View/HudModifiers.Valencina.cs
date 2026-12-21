using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        /// <summary>What she leaves on an enemy.</summary>
        static bool TryCollectValencinaModifier(Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (!(m is ValencinaIncisionModifier mark)) return false;
            var icon = HudAssets.LoadTexture("Hud/valencina_spada");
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

        // Her states live on the ability, not on modifiers. The eye is on its bar only; private states are hidden from enemies.
        static void AddValencinaBuffs(Simulation world, Unit unit, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer)
        {
            if (!(ValencinaD.Of(unit) is ValencinaD d)) return;
            bool ownSide = viewer == null || viewer.Team == unit.Team;

            if (ownSide)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_round");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-rounds",
                    Kind = d.Drum > 0 ? HudBuffKind.Buff : HudBuffKind.Cooldown,
                    Icon = icon,
                    Glyph = icon == null ? "ПАТР" : null,
                    Badge = FormatTimes(d.Drum),
                    Fraction = -1f,
                    Title = "Патроны",
                    Description = !includeTooltipText ? null
                        : $"В барабане {d.Drum} из {d.DrumMax}. Золотой удар тратит патрон: больше урона и Горение. Полный барабан дают E, окончание G и выход из перегрева. Нельзя развеять.",
                });
            }
            if (d.Overheated)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_overheat");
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
                        : $"Глаз погас: нет уклонений, ритма, Горения, E и G, урон −{d.OverheatDamageReductionPct:0}%. Зато её удары несбиваемы, а выстрелы не тратят патроны. " +
                          $"Выход при {d.OverheatExit:0}: +{d.OverheatGainPerSecond:0.#} в секунду, +{d.OverheatClashGain:0} за столкновение. По выходе глаз и барабан полные, Разгон с нуля, G открыт.",
                });
            }
            if (unit.FindAbility<ValencinaE>() is { SlashRemaining: > 0f } read)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_e");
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
                        : $"Следующая базовая атака бьёт с дистанции {read.SlashRange:0}: рывок сквозь цель и всех на пути, Тремор, Горение и Взрыв Тремора.",
                });
            }
            if (d.Foreseeing)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_e");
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
                        : $"До конца серии D проходит мимо вражеских способностей не выше LVL своего удара: они не задевают её и не прерываются. Каждое уклонение стоит {d.SlipEye} глаза и усиливает третий удар на +{d.SlipDamagePct:0}%, до {d.SlipMax} раз.",
                });
            }
            if (d.SpadaStacks > 0)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_golden");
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
                        : $"Урон способностей +{d.SpadaStacks * ValencinaTalents.SpadaDamagePct:0}%. Каждый Взрыв Тремора от её способностей даёт ещё +{ValencinaTalents.SpadaDamagePct:0}%, до {ValencinaTalents.SpadaMax} раз, и обновляет длительность.",
                });
            }
            if (ownSide && d.FuocoHits > 0)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_e");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-fuoco",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "FUOCO" : null,
                    Badge = $"{d.FuocoHits}/{ValencinaTalents.FuocoHits}",
                    Fraction = -1f,
                    Title = "Fuoco a Volontà",
                    Description = !includeTooltipText ? null
                        : $"Золотых попаданий по вражеским героям: {d.FuocoHits}. На {ValencinaTalents.FuocoHits}-м следующая базовая атака станет рывком, как после удачного E.",
                });
            }
            if (ownSide && d.DuelTargetId >= 0)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_top");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-duel",
                    Kind = HudBuffKind.Ready,
                    Icon = icon,
                    Glyph = icon == null ? "ДУЭЛЬ" : null,
                    Badge = $"{d.DuelRemaining:0.0}",
                    Fraction = Mathf.Clamp01(d.DuelRemaining / ValencinaTalents.DuelistDuration),
                    Title = "Дуэлянт",
                    Description = !includeTooltipText ? null
                        : "Первый золотой удар по герою, проигравшему ей столкновение, гарантированно станет критическим.",
                });
            }
            bool candela = ValencinaTalents.HasCandela(unit);
            if (ownSide && d.Future > 0)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_future");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-future",
                    Kind = d.AtPeak ? HudBuffKind.Ready : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "РАЗГ" : null,
                    Badge = FormatTimes(d.Future),
                    Fraction = -1f,
                    Title = candela ? d.CandleShade > 0f ? "Свеча прикрыта" : d.Lit ? "Свеча горит" : "Свеча" : "Разгон",
                    Description = !includeTooltipText ? null
                        : $"Перезарядка быстрее на {d.Future * d.FutureCooldownPct:0}%, подготовка на {d.Future * d.FutureCastSpeedPct:0}%, ритм на {d.Future * d.FutureRhythmPct:0}%, базовые атаки на {d.Future * d.FutureAttackSpeedPct:0}%, скорость передвижения +{d.Future * d.FutureMoveSpeed:0}. " +
                          (candela ? (d.CandleShade > 0f ? $"Охота прикрывает свечу: глаз не горит ещё {d.CandleShade:0.#} с. "
                                  : d.Lit ? $"Глаз горит по 1 за {d.PeakEyeInterval:0.#} с до самого перегрева, и вне боя тоже. " : "Глаз загорится от первого попадания по герою. ") +
                              $"Выигранное или ничейное столкновение с добычей T и золотой удар по ней гасят горение на {ValencinaTalents.CandelaShadeSeconds:0.#} с (до {ValencinaTalents.CandelaShadeMax:0.#} с). " +
                              $"Нажатие мимо ритма не трогает Разгон, но стоит {ValencinaTalents.CandelaMissEye} глаза."
                          : (d.AtPeak ? "Полный Разгон сжигает глаз. " : "") +
                              $"Нажатие мимо ритма снимает {d.MissFuturePct:0}%. Через {d.FutureDecayDelay:0.#} с без столкновений и урона (своего или полученного) начинает снижаться."),
                });
            }
            if (d.Poise > 0)
            {
                var icon = HudAssets.LoadTexture("Hud/valencina_poise");
                results.Add(new HudBuffInfo
                {
                    Key = "valencina-poise",
                    Kind = d.Poise >= d.PoiseMax ? HudBuffKind.Ready : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "КРИТ" : null,
                    Badge = FormatTimes(d.Poise),
                    Fraction = -1f,
                    Title = "Выдержка",
                    Description = !includeTooltipText ? null
                        : $"Шанс критического удара способностей {d.CritChance * 100f:0}%: {d.PoiseCritPct:0.#}% за стак, максимум {d.PoiseMax} стаков. Критический удар наносит +{d.CritDamagePct:0}% урона и снимает {d.PoiseCritLossPct:0}% стаков. " +
                          $"+{d.PoisePerGolden} за золотой удар, +{d.PoisePerClash} за выигранное столкновение, ничью или удачное E. Через {d.PoiseDecayDelay:0.#} с без столкновений и урона начинает снижаться.",
                });
            }
        }
    }
}
