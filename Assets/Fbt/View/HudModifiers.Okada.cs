using System.Collections.Generic;
using Fbt.Core;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static bool TryCollectOkadaModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case OkadaManslayerModifier ms:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-manslayer",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.OkadaDIcon,
                        Glyph = "УБ",
                        Badge = ms.HasteRemaining > 1e-4f ? $"+{ms.HastePercent:0}%" : null,
                        Remaining = ms.Remaining,
                        Fraction = ms.TotalDuration > 0f ? ms.Remaining / ms.TotalDuration : 1f,
                        Title = "Убийца людей",
                        Description = includeTooltipText
                            ? (ms.HasteRemaining > 1e-4f
                                ? $"Усиление Q, W, E, F, R и T, свободный проход сквозь юнитов и +{ms.HastePercent:0}% к скорости передвижения ({ms.HasteRemaining:0.#} с)."
                                : "Усиление Q, W, E, F, R и T клонами и скоростью, свободный проход сквозь юнитов.")
                            : null,
                    });
                    return true;

                case OkadaIaidoStanceModifier iaido:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-iaido-stance",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.OkadaEIcon,
                        Glyph = "ИАЙ",
                        Badge = $"-{iaido.DamageReduction:0}%",
                        Remaining = iaido.Remaining,
                        Fraction = iaido.TotalDuration > 0f ? iaido.Remaining / iaido.TotalDuration : 1f,
                        Title = "Иайдо-стойка",
                        Description = includeTooltipText
                            ? $"−{iaido.DamageReduction:0}% входящего урона; урон выпада растёт до +50% и срывается автоматически на полном заряде. Враг в радиусе 280 получит авто-выпад с обездвиживанием."
                            : null,
                    });
                    return true;

                case OkadaSkyVisionModifier sv:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-sky-vision",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.OkadaDIcon,
                        Glyph = "ВЗГ",
                        Remaining = sv.Remaining,
                        Fraction = sv.TotalDuration > 0f ? sv.Remaining / sv.TotalDuration : 1f,
                        Title = "Небо того дня",
                        Description = includeTooltipText ? "Вы раскрыты для команды Окады сквозь туман войны и невидимость." : null,
                    });
                    return true;

                case OkadaUltProtectModifier up:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-ult-protect",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.OkadaRIcon,
                        Glyph = "T",
                        Badge = $"-{up.DamageReduction:0}%",
                        Remaining = up.Remaining,
                        Fraction = up.TotalDuration > 0f ? up.Remaining / up.TotalDuration : 1f,
                        Title = "Домен тишины",
                        Description = includeTooltipText ? $"Невидимость, +70 скорости и −{up.DamageReduction:0}% входящего урона внутри круга. Оглушение или выход из зоны прерывают финал." : null,
                    });
                    return true;

                case OkadaDelayedCutModifier dc:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-delayed-cut",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.OkadaGIcon,
                        Glyph = "ЗАР",
                        Remaining = dc.Remaining,
                        Fraction = dc.TotalDuration > 0f ? dc.Remaining / dc.TotalDuration : 1f,
                        Title = "Кровавая зарубка",
                        Description = includeTooltipText
                            ? $"Окада может повторным нажатием R подорвать рану за {dc.DetonateDamage:0} чистого урона с оглушением {dc.StunDuration:0.##} с."
                            : null,
                    });
                    return true;

                case OkadaComboHoldModifier ch:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-combo-hold",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.OkadaGIcon,
                        Glyph = ch.InStandoff ? "ДУЭЛЬ" : "ЗАХВ",
                        Badge = ch.InStandoff ? $"-{ch.DamageReduction:0}%" : null,
                        Remaining = ch.Remaining,
                        Fraction = ch.TotalDuration > 0f ? ch.Remaining / ch.TotalDuration : 1f,
                        Title = ch.InStandoff ? "Приговор Хитокири (противостояние)" : "Симацукэн: Приговор Хитокири",
                        Description = includeTooltipText
                            ? (ch.InStandoff
                                ? $"Не поддавайся белому блефу — нажми [Пробел] в момент алой вспышки! −{ch.DamageReduction:0}% урона со стороны."
                                : "Неразвеиваемое оглушение от финальной серии Окады Идзо.")
                            : null,
                    });
                    return true;

                case OkadaComboProtectModifier cp:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-combo-protect",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.OkadaGIcon,
                        Glyph = "G",
                        Badge = $"-{cp.DamageReduction:0}%",
                        Remaining = cp.Remaining,
                        Fraction = cp.TotalDuration > 0f ? cp.Remaining / cp.TotalDuration : 1f,
                        Title = "Симацукэн: Приговор Хитокири",
                        Description = includeTooltipText ? $"Неудержимость и −{cp.DamageReduction:0}% входящего урона во время противостояния и серии Окады." : null,
                    });
                    return true;

                case OkadaPostureModifier pos:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-posture",
                        Kind = HudBuffKind.Debuff,
                        Icon = pos.IsBroken ? AbilityVisual.OkadaGIcon : AbilityVisual.OkadaDIcon,
                        Glyph = pos.IsBroken ? "КАЗНЬ" : "ПОСТ",
                        Badge = pos.IsBroken ? "!" : $"{pos.Posture:0}%",
                        Remaining = pos.Remaining,
                        Fraction = pos.TotalDuration > 0f ? pos.Remaining / pos.TotalDuration : 1f,
                        Title = pos.IsBroken ? "Слом концентрации · Смертельный удар" : "Надлом концентрации",
                        Description = includeTooltipText
                            ? (pos.IsBroken
                                ? "Концентрация сломана: следующий удар Окады или нажатие R исполнят чистый «Смертельный удар» и сбросят перезарядку Q и W."
                                : $"Концентрация: {pos.Posture:0}% из 100%. При заполнении враг оглушается и открывается для «Смертельного удара».")
                            : null,
                    });
                    return true;

                case OkadaSheathChargeModifier sc:
                    float bonusPct = sc.ChargeFraction * OkadaTalents.SheathPoiseCarryMaxDamageBonus * 100f;
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-sheath-charge",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.OkadaEIcon,
                        Glyph = "НОЖ",
                        Badge = $"+{bonusPct:0}%",
                        Remaining = sc.Remaining,
                        Fraction = sc.TotalDuration > 0f ? sc.Remaining / sc.TotalDuration : 1f,
                        Title = "Выдержка ножен",
                        Description = includeTooltipText
                            ? $"Сохранённый заряд иайдо: следующее применение Q, W, F или R нанесёт на +{bonusPct:0}% больше урона."
                            : null,
                    });
                    return true;

                case OkadaSwapHasteModifier sh:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-swap-haste",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.OkadaWIcon,
                        Glyph = "БЛИК",
                        Badge = $"+{sh.HastePercent:0}%",
                        Remaining = sh.Remaining,
                        Fraction = sh.TotalDuration > 0f ? sh.Remaining / sh.TotalDuration : 1f,
                        Title = "Обманный блик",
                        Description = includeTooltipText
                            ? $"Ускорение передвижения на +{sh.HastePercent:0}% после обмена позициями с клоном W."
                            : null,
                    });
                    return true;

                case OkadaPincerShredModifier ps:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-pincer-shred",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.OkadaFIcon,
                        Glyph = "МР−",
                        Badge = $"-{ps.MagicResistReduction * 100f:0}%",
                        Remaining = ps.Remaining,
                        Fraction = ps.TotalDuration > 0f ? ps.Remaining / ps.TotalDuration : 1f,
                        Title = "Петля на горло",
                        Description = includeTooltipText
                            ? $"Сопротивление магии снижено на {ps.MagicResistReduction * 100f:0}% после попадания «Клещей Хитокири» (F)."
                            : null,
                    });
                    return true;

                case OkadaDomainSlowModifier ds:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-domain-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.OkadaRIcon,
                        Glyph = "ТИШ",
                        Badge = $"-{ds.SlowPercent:0}%",
                        Remaining = ds.Remaining,
                        Fraction = ds.TotalDuration > 0f ? ds.Remaining / ds.TotalDuration : 1f,
                        Title = "Граница тишины",
                        Description = includeTooltipText
                            ? $"Скорость передвижения снижена на {ds.SlowPercent:0}% разрезами Домена тишины (T)."
                            : null,
                    });
                    return true;

                default:
                    return false;
            }
        }
    }
}
