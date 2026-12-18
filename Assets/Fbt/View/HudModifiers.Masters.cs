using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static Texture2D shiroPassiveIcon, shiroPassiveCompleteIcon, shiroFIcon, rinFIcon, lenRIcon, lenR2Icon;
        static bool shiroPassiveTried, shiroPassiveCompleteTried, shiroFTried, rinFTried, lenRTried, lenR2Tried;
        static readonly string[] ShiroStageBadges = { "ЭТ.0", "ЭТ.1", "ЭТ.2", "ЭТ.3", "ЭТ.4", "ЭТ.5", "ЭТ.6", "ЭТ.7" };
        static readonly string[] ShiroStageTitles =
        {
            "Путь Проекции · Этап 0", "Путь Проекции · Этап 1", "Путь Проекции · Этап 2", "Путь Проекции · Этап 3",
            "Путь Проекции · Этап 4", "Путь Проекции · Этап 5", "Путь Проекции · Этап 6", "Путь Проекции · Этап 7",
        };

        static Texture2D LoadShiroIcon(ref Texture2D cache, ref bool tried, string path)
        {
            if (cache != null) return cache;
            if (tried && ReferenceEquals(cache, null)) return null;
            tried = true;
            return cache = Resources.Load<Texture2D>(path);
        }

        static void CollectMasterModifiers(Simulation world, Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (ShiroEvolutionModifier.Of(unit) is ShiroEvolutionModifier evo && !evo.ForMaster)
            {
                bool netDebuff = evo.AllStatsPercent < 0f || evo.CooldownPercent > 0f || evo.MagicResistanceBonus < 0f;
                int stage = evo.HighestStage;
                string routeSuffix = evo.Route switch
                {
                    ShiroRoute.Fate => " · Fate",
                    ShiroRoute.Ubw => " · UBW",
                    ShiroRoute.HeavensFeel => " · HF",
                    _ => "",
                };
                string badge = evo.Route switch
                {
                    ShiroRoute.Fate => "FATE",
                    ShiroRoute.Ubw => "UBW",
                    ShiroRoute.HeavensFeel => "HF",
                    _ => (uint)stage < (uint)ShiroStageBadges.Length ? ShiroStageBadges[stage] : $"ЭТ.{stage}",
                };
                string title = ((uint)stage < (uint)ShiroStageTitles.Length ? ShiroStageTitles[stage] : $"Путь Проекции · Этап {stage}") + routeSuffix;
                string desc = null;
                if (includeTooltipText)
                {
                    int statsPct = Mathf.RoundToInt(evo.AllStatsPercent);
                    int mrPct = Mathf.RoundToInt(evo.MagicResistanceBonus * 100f);
                    int cdPct = Mathf.RoundToInt(evo.CooldownPercent);
                    var proj = ShiroProjection.Of(evo.Caster);
                    int discountPct = proj != null
                        ? proj.DiscountPercent(evo.Caster)
                        : Mathf.Clamp(stage * ShiroEvolution.StageDiscountPercent + (evo.HasStage(5) ? ShiroEvolution.Stage5DiscountPercent : 0), 0, 90);
                    int bmBonus = proj?.BlackMarketCostBonusPercent ?? 75;
                    desc = $"Этап {stage}/7{routeSuffix} · Потрачено печатей: {evo.TotalManaSpent}/{ShiroEvolution.Stage4SpentThreshold}\n" +
                           $"Атрибуты: {(statsPct >= 0 ? "+" : "")}{statsPct}% · Маг. защита: {(mrPct >= 0 ? "+" : "")}{mrPct}% · Перезарядка: {(cdPct >= 0 ? "+" : "")}{cdPct}%";
                    if (evo.Route == ShiroRoute.Fate)
                        desc += $"\nРут Fate: снижение урона +{Mathf.RoundToInt(evo.IncomingDamageReductionPercent)}% · Авалон +{Mathf.RoundToInt(evo.RouteAvalonRegenPerSec)} HP/с · исх. урон {Mathf.RoundToInt(evo.OutgoingDamagePercent)}%";
                    else if (evo.Route == ShiroRoute.Ubw)
                        desc += $"\nРут UBW: доп. −10% КД и −10% скидка Проекции · вход. урон +{Mathf.RoundToInt(evo.IncomingDamageAmpPercent)}%";
                    else if (evo.Route == ShiroRoute.HeavensFeel)
                        desc += $"\nРут Heaven's Feel: исх. урон +{Mathf.RoundToInt(evo.OutgoingDamagePercent)}% · скорость +{Mathf.RoundToInt(evo.MoveSpeedPercent)}% · вход. урон +{Mathf.RoundToInt(evo.IncomingDamageAmpPercent)}% · лечение −{Mathf.RoundToInt(evo.IncomingHealingReductionPercent)}%";
                    desc += $"\nПроекция: скидка −{discountPct}% · Чёрный рынок +{bmBonus}%";
                    if (evo.HasStage(1))
                    {
                        int freeCur = proj?.FreeProjections ?? 0;
                        int freeMax = proj?.MaxFreeProjections ?? 3;
                        desc += $"\nБесплатные проекции: {freeCur}/{freeMax} (+1/раунд с 1-го раунда)";
                    }
                    if (evo.HasMaxSealPenalty) desc += "\nМакс. печати Широ: −1 (снимается Улучшением Мастера)";
                }
                var icon = evo.HasAllStages
                    ? LoadShiroIcon(ref shiroPassiveCompleteIcon, ref shiroPassiveCompleteTried, "Hud/shiro_passive_complete")
                    : LoadShiroIcon(ref shiroPassiveIcon, ref shiroPassiveTried, "Hud/shiro_passive");
                results.Add(new HudBuffInfo
                {
                    Key = "shiro_evo",
                    Kind = netDebuff ? HudBuffKind.Debuff : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "ШИРО" : null,
                    Badge = badge,
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = title,
                    Description = desc,
                });
            }

            if (ShiroAvalonModifier.Of(unit) is ShiroAvalonModifier avalon)
            {
                var icon = LoadShiroIcon(ref shiroPassiveCompleteIcon, ref shiroPassiveCompleteTried, "Hud/shiro_passive_complete");
                results.Add(new HudBuffInfo
                {
                    Key = "shiro_avalon",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "АВАЛОН" : null,
                    Badge = "АВАЛОН",
                    Remaining = avalon.Remaining,
                    Fraction = avalon.TotalDuration > 0f ? Mathf.Clamp01(avalon.Remaining / avalon.TotalDuration) : -1f,
                    CombatLevel = avalon.DefenseLevel,
                    Title = $"Авалон · Щит LVL {avalon.DefenseLevel}",
                    Description = includeTooltipText
                        ? $"Круговой щит LVL {avalon.DefenseLevel} (360°), снижение урона −{Mathf.RoundToInt(avalon.DamageReductionPct)}%, иммунитет к замедлениям и регенерация +{Mathf.RoundToInt(avalon.HealPerSec)} HP/с."
                          + (avalon.CounterArmed ? "\nЗолотая отдача готова: блокирование атаки выпустит ударную волну." : "")
                        : null,
                });
            }

            if (ShiroSwordOrbitModifier.Of(unit) is ShiroSwordOrbitModifier orbit)
            {
                var icon = LoadShiroIcon(ref shiroFIcon, ref shiroFTried, "Hud/shiro_f");
                results.Add(new HudBuffInfo
                {
                    Key = "shiro_orbit",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "МЕЧИ" : null,
                    Badge = FormatStackRatio(orbit.Swords, orbit.MaxSwords),
                    Remaining = orbit.Remaining,
                    Fraction = orbit.TotalDuration > 0f ? Mathf.Clamp01(orbit.Remaining / orbit.TotalDuration) : -1f,
                    CombatLevel = orbit.SwordLevel,
                    Title = "Орбита мечей Широ",
                    Description = includeTooltipText
                        ? $"Осталось мечей: {orbit.Swords} / {orbit.MaxSwords} (LVL {orbit.SwordLevel}). Автоматически перехватывают вражеские рывки и снаряды. Восстановление +1 меч каждые {orbit.RegenInterval:0} с ({orbit.RegenTimer:0.0} с)."
                        : null,
                });
            }

            if (RinFieldLockModifier.Of(unit) is RinFieldLockModifier rinLock)
            {
                var icon = LoadShiroIcon(ref rinFIcon, ref rinFTried, "Hud/rin_f");
                int slowPct = Mathf.RoundToInt(rinLock.MoveSlowPercent);
                var field = RinBoundedField.Of(rinLock.Caster);
                int lvl = field != null ? field.ActiveFieldLevel : (rinLock.RevealsTrueSight ? 3 : 2);
                results.Add(new HudBuffInfo
                {
                    Key = "rin_field_lock",
                    Kind = HudBuffKind.Debuff,
                    Icon = icon,
                    Glyph = icon == null ? "ПОЛЕ" : null,
                    Badge = FormatMinusPct(slowPct),
                    Remaining = rinLock.Remaining,
                    Fraction = rinLock.TotalDuration > 0f ? Mathf.Clamp01(rinLock.Remaining / rinLock.TotalDuration) : -1f,
                    CombatLevel = lvl,
                    Title = "Поле Тосаки",
                    Description = includeTooltipText
                        ? $"Скорость передвижения −{slowPct}%. Нельзя выйти пешком через целую стену; рывки до LVL {lvl} останавливаются взрывом самоцвета."
                          + (rinLock.RevealsTrueSight ? " Цель раскрыта истинным зрением." : "")
                        : null,
                });
            }

            if (LenSleepMarkModifier.Of(unit) is LenSleepMarkModifier sleepMark)
            {
                var icon = LoadShiroIcon(ref lenRIcon, ref lenRTried, "Hud/len_r");
                results.Add(new HudBuffInfo
                {
                    Key = "len_sleep_mark",
                    Kind = HudBuffKind.Debuff,
                    Icon = icon,
                    Glyph = icon == null ? "Zzz" : null,
                    Badge = "Zzz",
                    Remaining = sleepMark.Remaining,
                    Fraction = sleepMark.TotalDuration > 0f ? Mathf.Clamp01(sleepMark.Remaining / sleepMark.TotalDuration) : -1f,
                    Title = "Метка сна Лен",
                    Description = includeTooltipText
                        ? "Цель помечена шаром сна Лен и раскрыта в тумане войны. Повторное применение R перенесёт героя Лен и эту цель в заснеженную бурю на 20 с."
                        : null,
                });
            }

            if (LenSleepSightModifier.Of(unit) is LenSleepSightModifier sleepSight)
            {
                var icon = LoadShiroIcon(ref lenRIcon, ref lenRTried, "Hud/len_r");
                int pct = Mathf.RoundToInt(sleepSight.VisionReductionPercent);
                results.Add(new HudBuffInfo
                {
                    Key = "len_sleep_sight",
                    Kind = HudBuffKind.Debuff,
                    Icon = icon,
                    Glyph = icon == null ? "СОН" : null,
                    Badge = FormatMinusPct(pct),
                    Remaining = sleepSight.Remaining,
                    Fraction = sleepSight.TotalDuration > 0f ? Mathf.Clamp01(sleepSight.Remaining / sleepSight.TotalDuration) : -1f,
                    Title = "Пелена сна Лен",
                    Description = includeTooltipText
                        ? $"Дальность обнаружения героя Лен снижена на {pct}% (не передаётся от союзников, вардов, базы и зоны). Остальную карту видно как обычно."
                        : null,
                });
            }

            if (LenSnowstormDebuffModifier.Of(unit) is LenSnowstormDebuffModifier stormDebuff)
            {
                var icon = LoadShiroIcon(ref lenR2Icon, ref lenR2Tried, "Hud/len_r2");
                int slowPct = Mathf.RoundToInt(stormDebuff.MoveSlowPercent);
                int visionCap = Mathf.RoundToInt(stormDebuff.VisionCap);
                results.Add(new HudBuffInfo
                {
                    Key = "len_snowstorm",
                    Kind = HudBuffKind.Debuff,
                    Icon = icon,
                    Glyph = icon == null ? "БУРЯ" : null,
                    Badge = FormatMinusPct(slowPct),
                    Remaining = stormDebuff.Remaining,
                    Fraction = stormDebuff.TotalDuration > 0f ? Mathf.Clamp01(stormDebuff.Remaining / stormDebuff.TotalDuration) : -1f,
                    Title = "Снежная буря Лен",
                    Description = includeTooltipText
                        ? $"Заперт в заснеженной буре 1 на 1: скорость передвижения −{slowPct}%, личный обзор ограничен до {visionCap} (без обзора союзников, вардов, базы и зоны)."
                        : null,
                });
            }
        }
    }
}
