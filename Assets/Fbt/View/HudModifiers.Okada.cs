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
                        Remaining = ms.Remaining,
                        Fraction = ms.TotalDuration > 0f ? ms.Remaining / ms.TotalDuration : 1f,
                        Title = "Убийца людей",
                        Description = includeTooltipText
                            ? (ms.EmpoweredHitokiri
                                ? "Неразвеиваемое усиление Q/W/E/R/T, свободный проход сквозь юнитов, +20 Ловкости и +80 скорости передвижения."
                                : "Усиление Q, W, E, R и T клонами и скоростью, свободный проход сквозь юнитов.")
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
                            ? $"−{iaido.DamageReduction:0}% входящего урона; урон выпада растёт до +75% за время удержания стойки. Враг в радиусе 280 получит авто-выпад со станом."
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

                case OkadaComboInvisModifier ci:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-combo-invis",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.OkadaGIcon,
                        Glyph = "G",
                        Remaining = ci.Remaining,
                        Fraction = ci.TotalDuration > 0f ? ci.Remaining / ci.TotalDuration : 1f,
                        Title = ci.IsArming ? "Затишье (подготовка)" : "Затишье (охота)",
                        Description = includeTooltipText
                            ? (ci.IsArming
                                ? $"Истинная невидимость (не раскрывается обзором), −{ci.DamageReduction:0}% входящего урона."
                                : $"Невидимость со скоростью {ci.MoveSpeedOverride:0} и −{ci.DamageReduction:0}% урона. Первый враг в радиусе 550 получит серию ударов.")
                            : null,
                    });
                    return true;

                case OkadaComboHoldModifier ch:
                    results.Add(new HudBuffInfo
                    {
                        Key = "okada-combo-hold",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.OkadaGIcon,
                        Glyph = "ЗАХВ",
                        Remaining = ch.Remaining,
                        Fraction = ch.TotalDuration > 0f ? ch.Remaining / ch.TotalDuration : 1f,
                        Title = "Симацукэн: Затишье",
                        Description = includeTooltipText ? "Неразвеиваемое оглушение от финальной серии Окады Идзо." : null,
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
                        Title = "Симацукэн: Затишье",
                        Description = includeTooltipText ? $"Неудержимость и −{cp.DamageReduction:0}% входящего урона во время исполнения комбо." : null,
                    });
                    return true;

                default:
                    return false;
            }
        }
    }
}
