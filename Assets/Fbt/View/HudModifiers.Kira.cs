using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static bool TryCollectKiraModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer = null)
        {
            switch (m)
            {
                case KiraContactBombModifier bomb:
                {
                    int stacks = Mathf.Clamp(bomb.Stacks, 1, KiraContactBombModifier.MaxStacks);
                    var icon = AbilityVisual.KiraQIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-contact-bomb",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "БОМБА" : null,
                        Badge = FormatTimes(stacks),
                        Remaining = bomb.Remaining,
                        Fraction = Mathf.Clamp01(bomb.Remaining / Mathf.Max(7.0f, bomb.Remaining)),
                        Title = "Первая бомба: Заряд контакта",
                        Description = includeTooltipText
                            ? $"Заложено зарядов контакта: {stacks} из {KiraContactBombModifier.MaxStacks}. Детонатор D подорвёт цель серией направленных взрывов. Снимается только сильным развеиванием."
                            : null,
                    });
                    return true;
                }

                case KiraHeatMarkModifier heat:
                {
                    var icon = AbilityVisual.KiraFIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-heat-mark",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "ТЕПЛО" : null,
                        Badge = "ЦЕЛЬ",
                        Remaining = heat.Remaining,
                        Fraction = Mathf.Clamp01(heat.Remaining / Mathf.Max(6.0f, heat.Remaining)),
                        Title = "Тепловая метка",
                        Description = includeTooltipText
                            ? "Sheer Heart Attack выбирает эту цель приоритетной, преследует её быстрее и наносит повышенный урон взрывом. Снимается развеиванием."
                            : null,
                    });
                    return true;
                }

                case KiraLeftHandWeightModifier weight:
                {
                    var icon = AbilityVisual.KiraFIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-left-hand-weight",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "РУКА" : null,
                        Badge = FormatMinusPct(Mathf.RoundToInt(weight.SlowPercent)),
                        Remaining = weight.Remaining,
                        Fraction = -1f,
                        Title = "Тяжесть левой руки",
                        Description = includeTooltipText
                            ? $"Sheer Heart Attack скована оглушением или замедлением: скорость передвижения Киры снижена на {weight.SlowPercent:0}%. Не снимается развеиванием."
                            : null,
                    });
                    return true;
                }

                case KiraTailoredStrideModifier stride:
                {
                    var icon = AbilityVisual.KiraDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-tailored-stride",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "КРОЙ" : null,
                        Badge = FormatPlusPct(Mathf.RoundToInt(stride.BonusPercent)),
                        Remaining = stride.Remaining,
                        Fraction = Mathf.Clamp01(stride.Remaining / Mathf.Max(KiraTalents.TailoredStrideDuration, stride.Remaining)),
                        Title = "Безупречный крой",
                        Description = includeTooltipText
                            ? $"Ускорение после взрывного прыжка: +{stride.BonusPercent:0}% к скорости передвижения."
                            : null,
                    });
                    return true;
                }

                case KiraRushHoldModifier rush:
                {
                    var icon = AbilityVisual.KiraRIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-rush-hold",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "ШКВАЛ" : null,
                        Badge = "ЗАХВАТ",
                        Remaining = rush.Remaining,
                        Fraction = Mathf.Clamp01(rush.Remaining / Mathf.Max(1.12f, rush.Remaining)),
                        Title = "Шквал Killer Queen",
                        Description = includeTooltipText
                            ? "Удерживается и проталкивается под серией ударов Killer Queen перед взрывным ударом ладонью. Снимается развеиванием."
                            : null,
                    });
                    return true;
                }

                case KiraBitesTheDustHostModifier host:
                {
                    int casterTeam = host.Caster != null ? host.Caster.Team : unit.Team;
                    bool visibleToViewer = viewer == null || viewer.Team == casterTeam;
                    if (!visibleToViewer)
                        return true;

                    var icon = AbilityVisual.KiraGIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-btd-host",
                        Kind = HudBuffKind.Parry,
                        Icon = icon,
                        Glyph = icon == null ? "BTD" : null,
                        Badge = host.IsDesperationSelf ? "НА СЕБЕ" : "СКРЫТ",
                        Remaining = host.Remaining,
                        Fraction = Mathf.Clamp01(host.Remaining / Mathf.Max(7.0f, host.Remaining)),
                        Title = "Носитель Bites the Dust",
                        Description = includeTooltipText
                            ? "Внутри скрыт миниатюрный Killer Queen (невидим для врагов). Если вражеский герой нанесёт урон носителю, время отмотается на 4 с назад и обречёт нападавших на петлю судьбы."
                            : null,
                    });
                    return true;
                }

                case KiraFatedExplosionModifier fated:
                {
                    var icon = AbilityVisual.KiraGIcon;
                    float rem = Mathf.Max(0f, fated.Remaining);
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-fated-explosion",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "СУДЬБА" : null,
                        Badge = fated.EchoCount > 0 ? FormatTimes(fated.EchoCount) : "СУДЬБА",
                        Remaining = rem,
                        Fraction = fated.TotalLoopDuration > 0.01f ? Mathf.Clamp01(rem / fated.TotalLoopDuration) : -1f,
                        Title = "Предрешённый взрыв",
                        Description = includeTooltipText
                            ? $"Петля судьбы Bites the Dust: повторяет эхо-взрывы из стёртой линии времени и завершится неотвратимой детонацией через {rem:0.1} с, если Кира не погибнет и не отзовёт стенд."
                            : null,
                    });
                    return true;
                }

                default:
                    return false;
            }
        }

        static void CollectKiraAbilityBuffs(Unit unit, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer = null)
        {
            if (unit == null) return;
            bool sameTeam = viewer == null || viewer.Team == unit.Team;

            // Unmistakable golden HUD ready badge showing manual D detonations remaining (D ×3 -> D ×2 -> D ×1)!
            var kiraT = KiraT.Of(unit);
            if (kiraT != null && kiraT.IsExecutionActive && sameTeam)
            {
                int left = kiraT.BlastsRemaining;
                float frac = kiraT.ActiveWindowFraction(null, unit, out float rem);
                var icon = AbilityVisual.KiraDIcon ?? AbilityVisual.KiraTIcon;
                results.Add(new HudBuffInfo
                {
                    Key = "kira-t-manual-detonate",
                    Kind = HudBuffKind.Ready,
                    Icon = icon,
                    Glyph = icon == null ? "D" : null,
                    Badge = $"D ×{left}",
                    Remaining = rem,
                    Fraction = frac,
                    Title = $"Первая бомба: нажми D ({left} из {kiraT.JuggleBlasts})",
                    Description = includeTooltipText
                        ? $"Цель помечена для ручного подрыва. Нажимайте D (или T), чтобы вручную вызывать тяжёлые направленные взрывы (осталось {left}). Автоматически бомбы не взрываются."
                        : null,
                });
            }

            var combo = KiraCombo.Of(unit);
            if (combo == null || combo.Stage == KiraBtdStage.None) return;
            if (combo.Stage == KiraBtdStage.Implanted && sameTeam)
            {
                var icon = AbilityVisual.KiraGIcon;
                results.Add(new HudBuffInfo
                {
                    Key = "kira-btd-implanted-lock",
                    Kind = HudBuffKind.Cooldown,
                    Icon = icon,
                    Glyph = icon == null ? "BTD" : null,
                    Badge = combo.LocksStand ? "ПЕЧАТЬ" : "BTD",
                    Remaining = combo.StageRemaining,
                    Fraction = combo.StageRemaining > 0f ? Mathf.Clamp01(combo.StageRemaining / 7.0f) : -1f,
                    Title = "Killer Queen запечатан в носителе",
                    Description = includeTooltipText
                        ? "Стенд внедрён в носителя Третьей бомбы и временно недоступен для атак Первой и Второй бомбы."
                        : null,
                });
            }
            else if (combo.Stage == KiraBtdStage.FateLoop)
            {
                var icon = AbilityVisual.KiraGIcon;
                results.Add(new HudBuffInfo
                {
                    Key = "kira-btd-fate-loop",
                    Kind = HudBuffKind.Ready,
                    Icon = icon,
                    Glyph = icon == null ? "ПЕТЛЯ" : null,
                    Badge = "4.0с",
                    Remaining = combo.StageRemaining,
                    Fraction = combo.StageRemaining > 0f ? Mathf.Clamp01(combo.StageRemaining / 4.0f) : -1f,
                    Title = "Петля судьбы Bites the Dust",
                    Description = includeTooltipText
                        ? "Время отмотано назад: обречённые враги взорвутся по завершении отсчёта, если Кира останется в живых и не отзовёт стенд."
                        : null,
                });
            }
        }
    }
}
