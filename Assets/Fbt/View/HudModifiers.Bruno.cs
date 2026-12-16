using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static bool TryCollectBrunoModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case BrunoBodyZipperModifier mark:
                {
                    int slowPct = Mathf.RoundToInt(mark.SlowPercent);
                    int remRips = Mathf.Max(1, mark.RemainingRips);
                    results.Add(new HudBuffInfo
                    {
                        Key = "bruno-body-zipper",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BrunoEUnzipIcon,
                        Glyph = AbilityVisual.BrunoEUnzipIcon == null ? "МОЛН" : null,
                        Badge = mark.IsDetonating ? FormatTimes(remRips) : FormatMinusPct(slowPct),
                        Remaining = mark.Remaining,
                        Fraction = mark.IsDetonating
                            ? Mathf.Clamp01(remRips / (float)Mathf.Max(1, mark.TotalRips))
                            : (mark.TotalDuration > 0f ? Mathf.Clamp01(mark.Remaining / mark.TotalDuration) : -1f),
                        Title = "Разрывы молний на теле",
                        Description = includeTooltipText
                            ? (mark.IsDetonating
                                ? $"Разрывы последовательно взрываются с задержкой {mark.RipInterval:0.##} с (осталось {remRips}), нанося магический урон и замедляя передвижение и рывки (можно снять развеиванием)."
                                : $"На цели {mark.TotalRips} живых разрыва, снижающих скорость передвижения на {slowPct}%. По истечении таймера или при повторном нажатии E Бруно разрывы по очереди взрываются с задержкой {mark.RipInterval:0.##} с (можно снять развеиванием).")
                            : null,
                    });
                    return true;
                }
                case BrunoZipperRipSlowModifier rip:
                {
                    int movePct = Mathf.RoundToInt(rip.MoveSlowPercent);
                    int dashPct = Mathf.RoundToInt(rip.DashSlowPercent);
                    results.Add(new HudBuffInfo
                    {
                        Key = "bruno-zipper-rip-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BrunoEIcon,
                        Glyph = AbilityVisual.BrunoEIcon == null ? "РАЗРЕЗ" : null,
                        Badge = FormatMinusPct(movePct),
                        Remaining = rip.Remaining,
                        Fraction = rip.TotalDuration > 0f ? Mathf.Clamp01(rip.Remaining / rip.TotalDuration) : -1f,
                        Title = "Раскрытая молния",
                        Description = includeTooltipText
                            ? $"Скорость передвижения снижена на {movePct}%, скорость рывков — на {dashPct}%."
                            : null,
                    });
                    return true;
                }
                case BrunoZipperMarkModifier marks:
                {
                    int totalDmg = marks.Caster != null
                        ? Mathf.RoundToInt(marks.Stacks * BrunoTalents.UnzipMarkDamagePerStackAgiMult * marks.Caster.Agility)
                        : 0;
                    results.Add(new HudBuffInfo
                    {
                        Key = "bruno-unzip-marks",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BrunoEUnzipIcon ?? AbilityVisual.BrunoDIcon,
                        Glyph = "МОЛН",
                        Badge = marks.Stacks > 0 ? FormatTimes(marks.Stacks) : null,
                        Remaining = marks.Remaining,
                        Fraction = marks.TotalDuration > 0f ? Mathf.Clamp01(marks.Remaining / marks.TotalDuration) : -1f,
                        Title = "Метки молний",
                        Description = includeTooltipText
                            ? $"На цели {marks.Stacks} меток молний. При удалении от Бруно на {Mathf.RoundToInt(BrunoTalents.UnzipMarkDetonateRange)} и дальше (если новые метки не накладываются хотя бы {BrunoTalents.UnzipMarkDetonateGrace:0.#} с) все метки взрываются вместе, нанося по {BrunoTalents.UnzipMarkDamagePerStackAgiMult:0.0} × Ловкость магического урона за каждую"
                                + (totalDmg > 0 ? $" (сейчас {totalDmg})." : ".")
                            : null,
                    });
                    return true;
                }
                case BrunoZipperMineModifier mine:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "bruno-zipper-mine",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BrunoDIcon,
                        Glyph = "МИНА",
                        Remaining = mine.Remaining,
                        Fraction = mine.TotalDuration > 0f ? Mathf.Clamp01(mine.Remaining / mine.TotalDuration) : -1f,
                        Title = "Зажатие молнией",
                        Description = includeTooltipText
                            ? "Портал Бруно защёлкнулся вокруг цели: герой оглушён и обездвижен на месте до исчезновения портала (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case BrunoAllyPortalModifier allyPortal:
                {
                    float rem = allyPortal.Phase == BrunoAllyPortalPhase.Hidden ? allyPortal.PhaseRemaining : -1f;
                    float frac = allyPortal.Phase == BrunoAllyPortalPhase.Hidden && allyPortal.PhaseTotalDuration > 0f
                        ? Mathf.Clamp01(allyPortal.PhaseRemaining / allyPortal.PhaseTotalDuration)
                        : -1f;
                    results.Add(new HudBuffInfo
                    {
                        Key = "bruno-free-taxi",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.BrunoDIcon,
                        Glyph = "ПОРТ",
                        Remaining = rem,
                        Fraction = frac,
                        Title = "В портале Бруно",
                        Description = includeTooltipText
                            ? "Вы скрыты внутри молнии Бруно. Наведите курсор на связанный портал и нажмите ПКМ, Q или «Стоп», чтобы выскочить наружу."
                            : null,
                    });
                    return true;
                }
                case BrunoAllyPortalCooldownModifier taxiCd:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "bruno-free-taxi-cd",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BrunoDIcon,
                        Glyph = "ТАКСИ",
                        Remaining = taxiCd.Remaining,
                        Fraction = taxiCd.TotalDuration > 0f ? Mathf.Clamp01(taxiCd.Remaining / taxiCd.TotalDuration) : -1f,
                        Title = "Перезарядка портала Бруно",
                        Description = includeTooltipText
                            ? "Вы недавно пользовались порталом Бруно. Повторный вход станет доступен после окончания таймера."
                            : null,
                    });
                    return true;
                }
                default:
                    return false;
            }
        }
    }
}
