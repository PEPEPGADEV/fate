using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static bool TryCollectBillyModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case BillyQuickTurnModifier qt:
                {
                    int pct = Mathf.RoundToInt(qt.TurnPercent);
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-quick-turn",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.BillyQIcon,
                        Glyph = AbilityVisual.BillyQIcon == null ? "ПОВОР" : null,
                        Badge = FormatPlus(pct),
                        Remaining = qt.Remaining,
                        Fraction = qt.TotalDuration > 0.001f ? Mathf.Clamp01(qt.Remaining / qt.TotalDuration) : -1f,
                        Title = "Быстрый разворот",
                        Description = includeTooltipText
                            ? $"Скорость поворота увеличена на +{pct}% после выстрела."
                            : null,
                    });
                    return true;
                }
                case BillySkedaddleBuffModifier sked:
                {
                    int agi = Mathf.RoundToInt(sked.BonusAgi);
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-skedaddle",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.BillyEIcon,
                        Glyph = AbilityVisual.BillyEIcon == null ? "+ЛОВ" : null,
                        Badge = FormatPlus(agi),
                        Remaining = sked.Remaining,
                        Fraction = sked.TotalDuration > 0.001f ? Mathf.Clamp01(sked.Remaining / sked.TotalDuration) : -1f,
                        Title = "Отскок",
                        Description = includeTooltipText
                            ? $"+{sked.BonusRange:0} дальности Q и W, +{sked.BonusVision:0} обзора и +{agi} Ловкости (не развеивается)."
                            : null,
                    });
                    return true;
                }
                case BillyTripleShotSlowModifier wSlow:
                {
                    int totalPct = Mathf.RoundToInt(wSlow.Stacks * wSlow.SlowPerStack);
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-w-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BillyWIcon,
                        Glyph = AbilityVisual.BillyWIcon == null ? "ЗАМЕДЛ" : null,
                        Badge = FormatMinusPct(totalPct),
                        Remaining = wSlow.Remaining,
                        Fraction = wSlow.TotalDuration > 0.001f ? Mathf.Clamp01(wSlow.Remaining / wSlow.TotalDuration) : -1f,
                        Title = "Осколки дроби",
                        Description = includeTooltipText
                            ? $"Скорость передвижения снижена на {totalPct}% ({wSlow.Stacks}/{wSlow.MaxStacks} зарядов)."
                            : null,
                    });
                    return true;
                }
                case BillyDimensionalLockModifier dimLock:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-dim-lock",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BillyWIcon,
                        Glyph = AbilityVisual.BillyWIcon == null ? "ЗАМОК" : null,
                        Badge = "ЗАМОК",
                        Remaining = dimLock.Remaining,
                        Fraction = dimLock.TotalDuration > 0.001f ? Mathf.Clamp01(dimLock.Remaining / dimLock.TotalDuration) : -1f,
                        Title = "Пространственный замок",
                        Description = includeTooltipText
                            ? "Запрещает телепортации (Блинк Даггер, Шаг в тень и печати переноса)."
                            : null,
                    });
                    return true;
                }
                case BillyHighnoonSlowModifier rSlow:
                {
                    int pct = Mathf.RoundToInt(rSlow.SlowPercent);
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-r-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BillyRIcon,
                        Glyph = AbilityVisual.BillyRIcon == null ? "ЗАМЕДЛ" : null,
                        Badge = FormatMinusPct(pct),
                        Remaining = rSlow.Remaining,
                        Fraction = rSlow.TotalDuration > 0.001f ? Mathf.Clamp01(rSlow.Remaining / rSlow.TotalDuration) : -1f,
                        Title = "Замедление Полудня",
                        Description = includeTooltipText
                            ? $"Скорость передвижения снижена на {pct}% после усиленного залпа R."
                            : null,
                    });
                    return true;
                }
                case BillyThundererMarkModifier tMark:
                {
                    float totalMr = tMark.MrReductionPct * tMark.Holes;
                    string desc = includeTooltipText
                        ? $"Сопротивление магии снижено на {totalMr.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}% ({tMark.Holes}/3 попаданий), цель видна в тумане войны (не развеивается)."
                        : null;
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-t-mark",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BillyTIcon,
                        Glyph = AbilityVisual.BillyTIcon == null ? "−МР" : null,
                        Badge = FormatMinusOneDecimalPct(totalMr),
                        Remaining = tMark.Remaining,
                        Fraction = tMark.TotalDuration > 0.001f ? Mathf.Clamp01(tMark.Remaining / tMark.TotalDuration) : -1f,
                        Title = "Метка Громовержца",
                        Description = desc,
                    });
                    return true;
                }
                case BillyThundererSlowModifier tSlow:
                {
                    int pct = Mathf.RoundToInt(tSlow.SlowPercent);
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-t-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BillyTIcon,
                        Glyph = AbilityVisual.BillyTIcon == null ? "ЗАМЕДЛ" : null,
                        Badge = FormatMinusPct(pct),
                        Remaining = tSlow.Remaining,
                        Fraction = tSlow.TotalDuration > 0.001f ? Mathf.Clamp01(tSlow.Remaining / tSlow.TotalDuration) : -1f,
                        Title = "Тяжёлое ранение Громовержца",
                        Description = includeTooltipText
                            ? $"Скорость передвижения снижена на {pct}%."
                            : null,
                    });
                    return true;
                }
                case BillyEscapeBlindModifier eBlind:
                {
                    int cap = Mathf.RoundToInt(eBlind.VisionCap);
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-escape-blind",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.BillyEIcon,
                        Glyph = AbilityVisual.BillyEIcon == null ? "ОБЗОР" : null,
                        Badge = FormatInt(cap),
                        Remaining = eBlind.Remaining,
                        Fraction = eBlind.TotalDuration > 0.001f ? Mathf.Clamp01(eBlind.Remaining / eBlind.TotalDuration) : -1f,
                        Title = "Искусство побега",
                        Description = includeTooltipText
                            ? $"Дальность обзора ограничена до {cap}."
                            : null,
                    });
                    return true;
                }
                case BillyWantedRewardModifier wReward:
                {
                    int curShield = Mathf.CeilToInt(wReward.CurrentBarrier);
                    int maxShield = Mathf.RoundToInt(wReward.MaxBarrier);
                    int msPct = Mathf.RoundToInt(wReward.MoveSpeedPct);
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-wanted-reward",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.BillyDActiveIcon,
                        Glyph = AbilityVisual.BillyDActiveIcon == null ? "НАГР" : null,
                        Badge = curShield > 0 ? FormatInt(curShield) : FormatPlusPct(msPct),
                        Remaining = wReward.Remaining,
                        Fraction = wReward.TotalDuration > 0.001f ? Mathf.Clamp01(wReward.Remaining / wReward.TotalDuration) : -1f,
                        Title = "Награда за голову",
                        Description = includeTooltipText
                            ? (curShield > 0
                                ? $"Барьер {curShield}/{maxShield} от любого урона и +{msPct}% скорости передвижения."
                                : $"Скорость передвижения увеличена на +{msPct}%.")
                            : null,
                    });
                    return true;
                }
                case BillyStashHasteModifier stashHaste:
                {
                    int ms = Mathf.RoundToInt(stashHaste.MoveSpeed);
                    results.Add(new HudBuffInfo
                    {
                        Key = "billy-stash-haste",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.BillyFIcon,
                        Glyph = AbilityVisual.BillyFIcon == null ? "СКОР" : null,
                        Badge = FormatInt(ms),
                        Remaining = stashHaste.Remaining,
                        Fraction = stashHaste.TotalDuration > 0.001f ? Mathf.Clamp01(stashHaste.Remaining / stashHaste.TotalDuration) : -1f,
                        Title = "Заначка",
                        Description = includeTooltipText
                            ? $"Скорость передвижения {ms} и невосприимчивость к замедлениям скорости передвижения (не влияет на замедление времени)."
                            : null,
                    });
                    return true;
                }
                default:
                    return false;
            }
        }

        static void CollectBillyAbilityBuffs(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (BillyE.Of(unit) is BillyE be && be.InStance)
            {
                int pct = Mathf.RoundToInt(BillyTalents.QuickdrawStanceQDamageMult * 100f);
                results.Add(new HudBuffInfo
                {
                    Key = "billy-quickdraw-stance",
                    Kind = HudBuffKind.Ready,
                    Icon = AbilityVisual.BillyQIcon,
                    Glyph = AbilityVisual.BillyQIcon == null ? "СТОЙКА" : null,
                    Badge = FormatStackRatio(be.StanceShotsRemaining, BillyTalents.QuickdrawStanceMaxShots),
                    Remaining = be.StanceRemaining,
                    Fraction = BillyTalents.QuickdrawStanceMaxDuration > 0.001f
                        ? Mathf.Clamp01(be.StanceRemaining / BillyTalents.QuickdrawStanceMaxDuration)
                        : -1f,
                    Title = "Огневая стойка",
                    Description = includeTooltipText
                        ? $"Осталось выстрелов: {be.StanceShotsRemaining}/{BillyTalents.QuickdrawStanceMaxShots}. Q имеет перезарядку {DescriptionBlocks.Sec(BillyTalents.QuickdrawStanceQCooldown, "0.##")}, LVL 0, летит прямо без рикошета, не тратит патроны (D) и наносит {pct}% базового урона Q. Выход — движением."
                        : null,
                });
            }
        }
    }
}
