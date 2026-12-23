using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        /// <summary>
        /// Overhead team-only icon badge for the hidden Bites the Dust host (Kira, allied Hero, or Kira's Master).
        /// Strictly hidden from opposing teams.
        /// </summary>
        internal static bool TryGetTeamHostIcon(Unit unit, Unit viewer, out Texture2D icon, out float remaining, out float duration)
        {
            icon = null;
            remaining = 0f;
            duration = 0f;
            if (unit == null || !unit.IsAlive) return false;

            var host = KiraBitesTheDustHostModifier.Of(unit);
            if (host == null || host.Remaining <= 0f) return false;

            int casterTeam = host.Caster != null ? host.Caster.Team : unit.Team;
            if (viewer != null && viewer.Team != casterTeam) return false;

            var combo = KiraCombo.Of(host.Caster);
            float dur = combo != null && combo.ImplantDuration > 0.1f ? combo.ImplantDuration : 10.0f;
            float rem = combo != null && combo.Stage == KiraBtdStage.Implanted
                ? Mathf.Max(0f, combo.StageRemaining)
                : Mathf.Max(0f, host.Remaining);
            if (rem <= 0f) return false;

            icon = AbilityVisual.KiraGIcon;
            remaining = rem;
            duration = dur;
            return icon != null;
        }

        static bool TryCollectKiraModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer = null)
        {
            switch (m)
            {
                case KiraContactBombModifier bomb:
                {
                    int stacks = Mathf.Clamp(bomb.Stacks, 1, KiraContactBombModifier.MaxStacks);
                    bool pureReady = stacks >= KiraContactBombModifier.MaxStacks
                        && bomb.Caster != null && bomb.Caster.HasTalent(KiraTalents.AlreadyTouched);
                    var icon = AbilityVisual.KiraQIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-contact-bomb",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "БОМБА" : null,
                        Badge = FormatTimes(stacks),
                        Remaining = bomb.Remaining,
                        Fraction = Mathf.Clamp01(bomb.Remaining / Mathf.Max(8.5f, bomb.Remaining)),
                        Title = "Первая бомба: Заряд контакта",
                        Description = includeTooltipText
                            ? (pureReady
                                ? $"Заложено зарядов контакта: {stacks} из {KiraContactBombModifier.MaxStacks}. Детонатор D нанесёт чистый урон серией направленных взрывов. Снимается только сильным развеиванием."
                                : $"Заложено зарядов контакта: {stacks} из {KiraContactBombModifier.MaxStacks}. Детонатор D подорвёт цель серией направленных взрывов. Снимается только сильным развеиванием.")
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

                case KiraSeveredHandStealthModifier stealth:
                {
                    var icon = AbilityVisual.KiraFIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-severed-hand-stealth",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "ПОБЕГ" : null,
                        Badge = FormatPlusPct(Mathf.RoundToInt(stealth.BonusPercent)),
                        Remaining = stealth.Remaining,
                        Fraction = Mathf.Clamp01(stealth.Remaining / Mathf.Max(KiraTalents.SeveredHandStealthDuration, stealth.Remaining)),
                        Title = "Отрезать руку!",
                        Description = includeTooltipText
                            ? $"Кира скрылся в невидимости: +{stealth.BonusPercent:0}% к скорости передвижения."
                            : null,
                    });
                    return true;
                }

                case KiraAirShieldModifier shield:
                {
                    var icon = AbilityVisual.KiraEIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-air-shield",
                        Kind = HudBuffKind.Parry,
                        Icon = icon,
                        Glyph = icon == null ? "ЩИТ" : null,
                        Badge = "ЩИТ 2",
                        Remaining = shield.Remaining,
                        Fraction = Mathf.Clamp01(shield.Remaining / Mathf.Max(KiraTalents.AirShieldDuration, shield.Remaining)),
                        Title = "Воздушный щит Stray Cat",
                        Description = includeTooltipText
                            ? "Круговой щит сжатого воздуха 2-го уровня. При блоке атаки или ручном подрыве по D взрывается, отбрасывая врагов и откидывая Киру."
                            : null,
                    });
                    return true;
                }

                case KiraAllyBombModifier allyBomb:
                {
                    int casterTeam = allyBomb.Caster != null ? allyBomb.Caster.Team : unit.Team;
                    bool visibleToViewer = viewer == null || viewer.Team == casterTeam;
                    if (!visibleToViewer)
                        return true;

                    var icon = AbilityVisual.KiraQIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-ally-bomb",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "БОМБА" : null,
                        Badge = "ЗАРЯД",
                        Remaining = allyBomb.Remaining,
                        Fraction = Mathf.Clamp01(allyBomb.Remaining / Mathf.Max(KiraTalents.AlreadyTouchedAllyBombDuration, allyBomb.Remaining)),
                        Title = "Живая бомба Killer Queen",
                        Description = includeTooltipText
                            ? "Скрытый заряд Первой бомбы: подрыв по D наносит урон ближайшим врагам без вреда носителю."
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

                    float maxDur = KiraCombo.Of(host.Caster)?.ImplantDuration ?? 10.0f;
                    var icon = AbilityVisual.KiraGIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-btd-host",
                        Kind = HudBuffKind.Parry,
                        Icon = icon,
                        Glyph = icon == null ? "BTD" : null,
                        Badge = host.IsSelfImplant ? "НА СЕБЕ" : "СКРЫТ",
                        Remaining = host.Remaining,
                        Fraction = Mathf.Clamp01(host.Remaining / Mathf.Max(maxDur, host.Remaining)),
                        Title = "Носитель Bites the Dust",
                        Description = includeTooltipText
                            ? "Внутри скрыт миниатюрный Killer Queen (невидим для врагов). Если носитель погибнет до конца отсчёта, смерть будет предотвращена, время откатится к моменту применения, а все враги, наносившие ему урон, попадут в петлю судьбы."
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
                        Badge = $"{fated.FinalMaxHpPercent:0}%",
                        Remaining = rem,
                        Fraction = fated.TotalLoopDuration > 0.01f ? Mathf.Clamp01(rem / fated.TotalLoopDuration) : -1f,
                        Title = "Предрешённый взрыв",
                        Description = includeTooltipText
                            ? $"Петля судьбы Bites the Dust: через {rem:0.1} с цель взорвётся, получив {fated.FinalMaxHpPercent:0}% от максимального здоровья чистым уроном и оглушение на {fated.FinalStun:0.#} с. Отменяется, если Кира погибнет до взрыва."
                            : null,
                    });
                    return true;
                }

                default:
                    return false;
            }
        }

        static void CollectKiraAbilityBuffs(Simulation world, Unit unit, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer = null)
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
                    Title = $"Первая бомба: нажми D ({left} из {kiraT.EffectiveMaxBlasts})",
                    Description = includeTooltipText
                        ? $"Цель помечена для ручного подрыва. Нажимайте D (или T), чтобы вручную вызывать тяжёлые направленные взрывы (осталось {left}). Автоматически бомбы не взрываются."
                        : null,
                });
            }

            var kiraE = KiraE.Of(unit);
            if (kiraE != null && unit.HasTalent(KiraTalents.StrayCatMath) && kiraE.AirShieldCooldownRemaining > 0.02f && sameTeam)
            {
                float maxCd = Mathf.Max(0.1f, kiraE.EffectiveAirShieldCooldown(unit));
                var icon = AbilityVisual.KiraEIcon;
                results.Add(new HudBuffInfo
                {
                    Key = "kira-air-shield-cd",
                    Kind = HudBuffKind.Cooldown,
                    Icon = icon,
                    Glyph = icon == null ? "ЩИТ" : null,
                    Badge = "ЩИТ",
                    Remaining = kiraE.AirShieldCooldownRemaining,
                    Fraction = Mathf.Clamp01(kiraE.AirShieldCooldownRemaining / maxCd),
                    Title = "Перезарядка воздушного щита (Alt+E)",
                    Description = includeTooltipText
                        ? $"Отдельная перезарядка воздушного щита Stray Cat ({KiraTalents.AirShieldCooldown:0} с). Не мешает выпускать обычные воздушные пузыри E."
                        : null,
                });
            }

            var severedHand = KiraSeveredHand.Of(unit);
            if (severedHand != null)
            {
                if (severedHand.UsedThisRound)
                {
                    var icon = AbilityVisual.KiraFIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-severed-hand-penalty",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "РУКА" : null,
                        Badge = "-25%",
                        Remaining = -1f,
                        Fraction = -1f,
                        Title = "Отрезанная рука",
                        Description = includeTooltipText
                            ? "Максимальное здоровье снижено на 25% до конца раунда после побега «Отрезать руку!»."
                            : null,
                    });
                }
                else if (sameTeam && unit.HasTalent(KiraTalents.SeveredHand))
                {
                    string bind = GameSettings.Current != null
                        ? GameSettings.Current.GetActionBind(ActionBinding.SeveredHand).FormatShort()
                        : "Z";
                    if (string.IsNullOrEmpty(bind)) bind = "Z";
                    var icon = AbilityVisual.KiraFIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-severed-hand-ready",
                        Kind = HudBuffKind.Ready,
                        Icon = icon,
                        Glyph = icon == null ? bind : null,
                        Badge = bind,
                        Remaining = -1f,
                        Fraction = -1f,
                        Title = $"Отрезать руку! ({bind})",
                        Description = includeTooltipText
                            ? $"Готово (1 раз за раунд по клавише {bind}, в том числе в оглушении): −25% макс. здоровья до конца раунда, развеивание, побег в невидимость, ползучая кисть-мина и «Ярость» Sheer Heart Attack."
                            : null,
                    });
                }
            }

            var kiraF = KiraF.Of(unit);
            if (kiraF != null && kiraF.GetActiveSha(world) is Unit shaUnit && SheerHeartAttackAbility.Of(shaUnit) is SheerHeartAttackAbility shaAb)
            {
                if (shaAb.EnrageRemaining > 0.02f)
                {
                    var icon = AbilityVisual.KiraFIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-sha-enrage",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "ЯРОСТЬ" : null,
                        Badge = "ЯРОСТЬ",
                        Remaining = shaAb.EnrageRemaining,
                        Fraction = Mathf.Clamp01(shaAb.EnrageRemaining / Mathf.Max(KiraTalents.SeveredHandShaEnrageDuration, shaAb.EnrageRemaining)),
                        Title = "Ярость Sheer Heart Attack",
                        Description = includeTooltipText
                            ? $"Бомба мгновенно поднялась с переворота, сбросила задержку взвода, получила +{KiraTalents.SeveredHandShaEnrageSpeedBonus:0} к скорости и сразу бросается в прыжок при появлении цели в радиусе."
                            : null,
                    });
                }

                if (unit.HasTalent(KiraTalents.NoWeaknesses) && shaAb.Heat > 0.5f)
                {
                    int heatPct = Mathf.RoundToInt(shaAb.Heat);
                    var icon = AbilityVisual.KiraFIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "kira-sha-heat",
                        Kind = HudBuffKind.Ready,
                        Icon = icon,
                        Glyph = icon == null ? "ЖАР" : null,
                        Badge = $"{heatPct}%",
                        Remaining = kiraF.ShaRemaining,
                        Fraction = Mathf.Clamp01(shaAb.Heat / KiraTalents.NoWeaknessesHeatMax),
                        Title = "Перегрев Sheer Heart Attack",
                        Description = includeTooltipText
                            ? $"Шкала жара: {heatPct}%. Повышает урон и радиус следующего взрыва Sheer Heart Attack."
                            : null,
                    });
                }
            }

            var combo = KiraCombo.Of(unit);
            if (combo == null || combo.Stage == KiraBtdStage.None) return;
            if (combo.Stage == KiraBtdStage.Implanted && sameTeam)
            {
                float maxDur = Mathf.Max(0.1f, combo.ImplantDuration);
                var icon = AbilityVisual.KiraGIcon;
                results.Add(new HudBuffInfo
                {
                    Key = "kira-btd-implanted-lock",
                    Kind = HudBuffKind.Cooldown,
                    Icon = icon,
                    Glyph = icon == null ? "BTD" : null,
                    Badge = "ПЕЧАТЬ",
                    Remaining = combo.StageRemaining,
                    Fraction = combo.StageRemaining > 0f ? Mathf.Clamp01(combo.StageRemaining / maxDur) : -1f,
                    Title = "Killer Queen запечатан в носителе",
                    Description = includeTooltipText
                        ? "Стенд скрыт внутри носителя Третьей бомбы и недоступен для атак и способностей Первой бомбы (Q, E, R, T) до истечения отсчёта или завершения петли судьбы."
                        : null,
                });
            }
            else if (combo.Stage == KiraBtdStage.FateLoop)
            {
                float totalLoop = combo.FateLoopTotalDuration > 0.1f ? combo.FateLoopTotalDuration : Mathf.Max(0.1f, combo.ImplantDuration);
                var icon = AbilityVisual.KiraGIcon;
                results.Add(new HudBuffInfo
                {
                    Key = "kira-btd-fate-loop",
                    Kind = HudBuffKind.Ready,
                    Icon = icon,
                    Glyph = icon == null ? "ПЕТЛЯ" : null,
                    Badge = $"{combo.StageRemaining:0.#}с",
                    Remaining = combo.StageRemaining,
                    Fraction = combo.StageRemaining > 0f ? Mathf.Clamp01(combo.StageRemaining / totalLoop) : -1f,
                    Title = "Петля судьбы Bites the Dust",
                    Description = includeTooltipText
                        ? "Время откачено назад: обречённые враги взорвутся по завершении отсчёта, если Кира останется в живых. Стенд Killer Queen остаётся отключён до самого взрыва."
                        : null,
                });
            }
        }
    }
}
