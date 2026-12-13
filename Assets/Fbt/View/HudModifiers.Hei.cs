using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static bool TryCollectHeiModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case HeiWireTetherModifier tether:
                {
                    int slowPct = Mathf.RoundToInt(
                        HeiQ.Of(tether.Caster)?.EffectiveShockSlowPercent(tether.Caster)
                        ?? (HeiTalents.HasHighVoltageWire(tether.Caster) ? 50f : 35f));
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-wire-tether",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeiQIcon,
                        Glyph = "ТРОС",
                        Badge = tether.ShockTicksRemaining > 0 ? $"×{tether.ShockTicksRemaining}" : "ТРОС",
                        Remaining = tether.Remaining,
                        Fraction = tether.TotalDuration > 0f ? Mathf.Clamp01(tether.Remaining / tether.TotalDuration) : -1f,
                        Title = "Стальной трос",
                        Description = includeTooltipText
                            ? $"Цель привязана стальным тросом Хэя ({tether.TotalDuration:0.#}\u00A0с): получает разряды тока с замедлением {slowPct}%, не может отходить от Хэя и лишена телепортов. Повторное Q притягивает цель к Хэю и вырывает даже из «Стальной паутины» (F); трос рвётся дальше {tether.BreakRange:0}."
                            : null,
                    });
                    return true;
                }
                case HeiAmbushModifier ambush:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-ambush",
                        Kind = HudBuffKind.Ready,
                        Icon = AbilityVisual.HeiEIcon,
                        Glyph = "ВЫПАД",
                        Badge = $"{ambush.Radius:0}",
                        Remaining = ambush.Remaining,
                        Fraction = ambush.TotalDuration > 0f ? Mathf.Clamp01(ambush.Remaining / ambush.TotalDuration) : -1f,
                        Title = "Удар из тени",
                        Description = includeTooltipText
                            ? $"Хэй скрыт в невидимости (не снимается при применении W) и получает +{ambush.BonusMoveSpeed:0} к скорости передвижения. Атака по врагу в радиусе {ambush.Radius:0} мгновенно телепортирует Хэя за спину цели и наносит магический удар."
                            : null,
                    });
                    return true;
                }
                case HeiFakeDeathModifier fakeDeath:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-fake-death",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.HeiDActiveIcon,
                        Glyph = "ХАМЕЛ",
                        Badge = $"+{Mathf.RoundToInt(fakeDeath.BonusMoveSpeedPercent)}%",
                        Remaining = fakeDeath.Remaining,
                        Fraction = fakeDeath.TotalDuration > 0f ? Mathf.Clamp01(fakeDeath.Remaining / fakeDeath.TotalDuration) : -1f,
                        Title = "Хамелеон",
                        Description = includeTooltipText
                            ? $"Хэй скрыт маскировкой хамелеона с бонусом +{Mathf.RoundToInt(fakeDeath.BonusMoveSpeedPercent)}% к скорости передвижения; враги видят его смерть, пока маскировка не прервётся при получении или нанесении урона."
                            : null,
                    });
                    return true;
                }
                case HeiRStormSlowModifier rSlow:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-r-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeiRIcon,
                        Glyph = "ШКВАЛ",
                        Badge = $"-{Mathf.RoundToInt(rSlow.SlowPercent)}%",
                        Remaining = rSlow.Remaining,
                        Fraction = rSlow.TotalDuration > 0f ? Mathf.Clamp01(rSlow.Remaining / rSlow.TotalDuration) : -1f,
                        Title = "Замедление шквала",
                        Description = includeTooltipText
                            ? $"Скорость передвижения снижена на {Mathf.RoundToInt(rSlow.SlowPercent)}% после удара «Шквала Чёрного Жнеца»."
                            : null,
                    });
                    return true;
                }
                case HeiWebTrapModifier web:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-web-trap",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeiFIcon,
                        Glyph = "СЕТЬ",
                        Badge = $"{web.Remaining:0.0}с",
                        Remaining = web.Remaining,
                        Fraction = web.TotalDuration > 0f ? Mathf.Clamp01(web.Remaining / web.TotalDuration) : -1f,
                        Title = "Стальная паутина",
                        Description = includeTooltipText
                            ? "Цель опутана 3D-паутиной стальных тросов Хэя: движение, рывки и телепорты заблокированы (снимается развеиванием)."
                            : null,
                    });
                    return true;
                }
                case HeiBlackoutModifier blackout:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-blackout",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeiGIcon,
                        Glyph = "НОЧЬ",
                        Badge = $"{blackout.VisionCap:0}",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Ночь Чёрного Жнеца",
                        Description = includeTooltipText
                            ? $"Личный обзор ограничен радиусом {blackout.VisionCap:0}, общий обзор от союзников, вардов, базы и зоны отключён. Металлические и электрические объекты карты бьют током ближайших врагов."
                            : null,
                    });
                    return true;
                }
                case HeiShadowExitHasteModifier haste:
                {
                    bool electricSurge = haste.SourceKind == HeiShadowExitHasteModifier.SourceElectricSurge;
                    int speed = Mathf.RoundToInt(haste.SpeedAbsolute);
                    string badge = speed == 700 ? "700 МС" : $"{speed} МС";
                    results.Add(new HudBuffInfo
                    {
                        Key = electricSurge ? "hei-electric-surge" : "hei-shadow-exit-haste",
                        Kind = HudBuffKind.Buff,
                        Icon = electricSurge ? AbilityVisual.HeiQIcon : AbilityVisual.HeiRIcon,
                        Glyph = badge,
                        Badge = badge,
                        Remaining = haste.Remaining,
                        Fraction = haste.TotalDuration > 0f ? Mathf.Clamp01(haste.Remaining / haste.TotalDuration) : -1f,
                        Title = electricSurge ? "Электрический импульс" : "Рывок из тени",
                        Description = includeTooltipText
                            ? (electricSurge
                                ? $"Электрический разряд от объекта карты или сети кинжалов разгоняет Хэя до {speed} скорости передвижения."
                                : $"Скорость передвижения {speed} (неуязвимость к замедлениям).")
                            : null,
                    });
                    return true;
                }
                case HeiAirComboModifier _:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-air-combo",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeiWIcon,
                        Glyph = "В ВОЗДУХЕ",
                        Badge = "В ВОЗДУХЕ",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "ГРОЗА ЧЛЕНОВ",
                        Description = includeTooltipText
                            ? "Подброшен в воздух под серией ударов Хэя."
                            : null,
                    });
                    return true;
                }
                case HeiDaggerWireSlowModifier wireSlow:
                {
                    int pct = Mathf.RoundToInt(wireSlow.SlowPercent);
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-dagger-wire-slow",
                        Kind = HudBuffKind.Debuff,
                        Glyph = "ТОК",
                        Badge = $"-{pct}%",
                        Remaining = wireSlow.Remaining,
                        Fraction = wireSlow.TotalDuration > 0f ? Mathf.Clamp01(wireSlow.Remaining / wireSlow.TotalDuration) : -1f,
                        Title = "Электросеть клинков",
                        Description = includeTooltipText
                            ? $"Цель задела электрический трос или область клинка Хэя: передвижение и рывки замедлены на {pct}% с периодическим магическим уроном (без оглушения)."
                            : null,
                    });
                    return true;
                }
                case HeiComboPropSlowModifier propSlow:
                {
                    int pct = Mathf.RoundToInt(propSlow.SlowPercent);
                    results.Add(new HudBuffInfo
                    {
                        Key = "hei-combo-prop-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeiGIcon,
                        Glyph = "РАЗРЯД",
                        Badge = $"-{pct}%",
                        Remaining = propSlow.Remaining,
                        Fraction = propSlow.TotalDuration > 0f ? Mathf.Clamp01(propSlow.Remaining / propSlow.TotalDuration) : -1f,
                        Title = "Разряд ночи",
                        Description = includeTooltipText
                            ? $"Разряд от наэлектризованного объекта во время «Ночи Чёрного Жнеца»: скорость передвижения снижена на {pct}% (без оглушения; снимается развеиванием)."
                            : null,
                    });
                    return true;
                }
                default:
                    return false;
            }
        }

        static void CollectHeiStatusBuffs(Simulation world, Unit unit, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer)
        {
            if (unit == null) return;
            if ((viewer == null || viewer.Team == unit.Team)
                && HeiDaggerNetwork.Of(unit) is HeiDaggerNetwork net)
            {
                int maxCharges = net.EffectiveMaxCharges(unit);
                float restoreTime = net.EffectiveChargeRestoreTime(unit);
                float range = net.EffectiveRange(unit);
                int surgeMs = Mathf.RoundToInt(HeiTalents.ElectricPropSurgeMoveSpeed);
                float surgeDur = HeiTalents.ElectricPropSurgeDuration
                    + (HeiTalents.HasConductiveOverload(unit) ? HeiTalents.ConductiveOverloadPropSurgeDurationBonus : 0f);
                bool restoring = net.Charges < maxCharges && restoreTime > 1e-4f;
                string airExtra = HeiTalents.HasDaggerNetwork(unit)
                    ? " В полёте W приказ A + ЛКМ обрушивает в точку все оставшиеся заряды кинжалов, после чего Хэй телепортируется над центром и срывается вниз усиленным электрическим падением SS."
                    : "";
                results.Add(new HudBuffInfo
                {
                    Key = "hei-dagger-charges",
                    Kind = net.Charges > 0 ? HudBuffKind.Ready : HudBuffKind.Buff,
                    Glyph = "КИНЖ",
                    Badge = $"{net.Charges}/{maxCharges}",
                    Remaining = restoring ? net.ChargeRestoreRemaining : 0f,
                    Fraction = restoring ? Mathf.Clamp01(1f - net.ChargeRestoreRemaining / restoreTime) : 1f,
                    Title = "Заряды кинжалов",
                    Description = includeTooltipText
                        ? $"Бросок выполняется на ходу командой A + ЛКМ без прерывания движения и приказов (дальность {range:0}; восстановление {restoreTime:0.#}\u00A0с; ПКМ по врагу остаётся обычной атакой) и втыкает электрический кинжал на {net.Lifetime:0.#}\u00A0с. Кинжалы в пределах {net.MaxLinkRange:0} натягивают проводящие тросы, замедляя передвижение и рывки врагов на {Mathf.RoundToInt(net.WireSlowPercent)}% и нанося периодический магический урон (без оглушения); самого Хэя они разгоняют до {surgeMs} скорости передвижения на {surgeDur:0.#}\u00A0с (без урона и снятия невидимости). В режиме «герои и объекты» свой кинжал можно подцепить тросом Q и подбросить через Q2 в воздух (высота {HeiTalents.DaggerAirHoverHeight:0} на {HeiTalents.DaggerAirHoverDuration:0.#}\u00A0с) как опору для зацепа W.{airExtra}"
                        : null,
                });
            }
            if (HeiR.Of(unit) is HeiR heiR && heiR.ShadowActive)
            {
                bool inBuyPhase = world != null && world.Rounds.InBuyPhase;
                float maxDur = HeiTalents.ShadowFollowMaxDuration;
                results.Add(new HudBuffInfo
                {
                    Key = "hei-shadow-infiltration",
                    Kind = HudBuffKind.Buff,
                    Icon = AbilityVisual.HeiRIcon,
                    Glyph = "ТЕНЬ",
                    Badge = "ТЕНЬ",
                    Remaining = inBuyPhase ? 0f : heiR.ShadowRemaining,
                    Fraction = inBuyPhase ? 1f : (maxDur > 1e-4f ? Mathf.Clamp01(heiR.ShadowRemaining / maxDur) : -1f),
                    Title = "Тень Контрактора",
                    Description = includeTooltipText
                        ? $"Скрыт с карты в тени выбранного врага. Повторное R вне фазы закупок сперва обрушивает {HeiTalents.ShadowExitStrikeCount} ударов шквала вокруг носителя в темпе обычного R, затем вырывает Хэя ударом по площади с направленным рывком и {Mathf.RoundToInt(HeiTalents.ShadowExitMoveSpeed)} скорости передвижения."
                        : null,
                });
            }
            if (world != null && unit.IsAlive)
            {
                var units = world.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null || !u.IsAlive || u.Team == unit.Team) continue;
                    // Host mark is visible only to Hei and Hei's allies (never revealed to the enemy host or enemy team).
                    if (viewer != null && viewer.Team != u.Team) continue;
                    if (HeiR.Of(u) is HeiR hostR && hostR.ShadowActive && hostR.ShadowHostId == unit.Id)
                    {
                        bool inBuyPhase = world.Rounds.InBuyPhase;
                        float maxDur = HeiTalents.ShadowFollowMaxDuration;
                        results.Add(new HudBuffInfo
                        {
                            Key = "hei-shadow-host-mark",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.HeiRIcon,
                            Glyph = "ХЭЙ",
                            Badge = "ТЕНЬ",
                            Remaining = inBuyPhase ? 0f : hostR.ShadowRemaining,
                            Fraction = inBuyPhase ? 1f : (maxDur > 1e-4f ? Mathf.Clamp01(hostR.ShadowRemaining / maxDur) : -1f),
                            Title = "Метка Контрактора",
                            Description = includeTooltipText
                                ? $"Хэй скрыт с карты в тени этой цели и может в любой момент обрушить {HeiTalents.ShadowExitStrikeCount} ударов шквала вокруг носителя в темпе обычного R и вырваться ударом по площади с направленным рывком."
                                : null,
                        });
                        break;
                    }
                }
            }
        }
    }
}
