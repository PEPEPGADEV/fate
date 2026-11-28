using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public enum HudBuffKind : byte
    {
        Buff,
        Shield,
        Parry,
        Ready,
        Cooldown,
        Debuff,
    }

    public struct HudBuffInfo
    {
        public string Key;
        public HudBuffKind Kind;
        public Texture2D Icon;
        public string Glyph;
        public string Badge;
        public float Remaining;
        public float Fraction;
        public int CombatLevel;
        public string Title;
        public string Description;
    }

    /// <summary>
    /// Maps active <see cref="Unit"/> modifiers, stances, and enemy target marks to HUD buff/debuff descriptors
    /// so HUD widgets stay completely hero-agnostic.
    /// </summary>
    public static class HudModifiers
    {
        public static void Collect(Simulation world, Unit unit, List<HudBuffInfo> results)
        {
            results.Clear();
            if (world == null || unit == null || !unit.IsAlive) return;

            if (unit.IsComboProtected)
            {
                Texture2D icon = null;
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i].IsCombo)
                    {
                        icon = AbilityVisual.For(unit.Abilities[i])?.IconTexture;
                        break;
                    }
                }
                results.Add(new HudBuffInfo
                {
                    Key = "combo-invuln",
                    Kind = HudBuffKind.Parry,
                    Icon = icon,
                    Glyph = icon == null ? "КОМБО" : null,
                    Badge = "НЕУЯЗВ",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Неуязвимость комбо",
                    Description = "Герой неуязвим для вражеского урона и эффектов контроля во время комбо.",
                });
            }

            for (int i = 0; i < unit.Modifiers.Count; i++)
            {
                var mod = unit.Modifiers[i];
                switch (mod)
                {
                    case CombatBoostModifier boost:
                    {
                        var fVis = boost.SourceAbility >= 0 && boost.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[boost.SourceAbility])
                            : null;
                        var icon = fVis?.IconTexture;
                        results.Add(new HudBuffInfo
                        {
                            Key = "combat-boost",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "F" : null,
                            Badge = $"+{Mathf.RoundToInt(boost.AgilityBonus)}",
                            Remaining = boost.Remaining,
                            Fraction = boost.TotalDuration > 0f ? Mathf.Clamp01(boost.Remaining / boost.TotalDuration) : -1f,
                            Title = fVis?.Title ?? "Усиление",
                            Description = $"+{boost.AgilityBonus:0} ловкости, скорость движения {boost.MoveSpeedAbsolute:0}, LVL боевых способностей +{boost.LevelBonus}.",
                        });

                        bool ready = boost.BlinkReady;
                        float blinkRem = boost.BlinkCooldownRemaining;
                        float blinkDur = boost.BlinkCooldownDuration;
                        results.Add(new HudBuffInfo
                        {
                            Key = "combat-boost-blink",
                            Kind = ready ? HudBuffKind.Ready : HudBuffKind.Cooldown,
                            Icon = icon,
                            Glyph = icon == null ? "БЛК" : null,
                            Badge = ready ? "A+ЛКМ" : "БЛИНК",
                            Remaining = ready ? 0f : blinkRem,
                            Fraction = !ready && blinkDur > 0f ? Mathf.Clamp01(blinkRem / blinkDur) : -1f,
                            Title = ready ? "Блинк Шуры — Готов" : "Блинк Шуры — Перезарядка",
                            Description = ready
                                ? $"A + ЛКМ мгновенно переносит до {boost.TeleportRange:0} к курсору. Перезарядка {blinkDur:0.#} с."
                                : $"До готовности: {blinkRem:0.0} с. Попадание Q мгновенно сбрасывает перезарядку блинка.",
                        });
                        break;
                    }
                    case IkkiComboTimeSlowModifier timeSlow:
                    {
                        var gVis = timeSlow.SourceAbility >= 0 && timeSlow.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[timeSlow.SourceAbility])
                            : null;
                        var icon = gVis?.IconTexture;
                        results.Add(new HudBuffInfo
                        {
                            Key = "ikki-combo-slow",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "G" : null,
                            Badge = $"-{timeSlow.SlowPercentRounded}%",
                            Remaining = timeSlow.Remaining,
                            Fraction = timeSlow.TotalDuration > 0f ? Mathf.Clamp01(timeSlow.Remaining / timeSlow.TotalDuration) : -1f,
                            Title = gVis?.Title ?? "Замедление времени",
                            Description = $"Мир замедлен на {timeSlow.SlowPercentRounded}%. Потеря {timeSlow.Combo.HealthLossPctPerSecond:0.#}% макс. HP/с (не смертельно), исцеление отключено. Попадание Q сокращает КД других умений.",
                        });
                        break;
                    }
                    case DefenseModifier def:
                    {
                        var srcVis = def.SourceAbility >= 0 && def.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[def.SourceAbility])
                            : null;
                        bool parry = def.Parry != ParryKind.None;
                        results.Add(new HudBuffInfo
                        {
                            Key = $"defense-{def.SourceAbility}",
                            Kind = parry ? HudBuffKind.Parry : HudBuffKind.Shield,
                            Icon = srcVis?.IconTexture,
                            Glyph = srcVis?.IconTexture == null ? (parry ? "ПАРИР" : "ЩИТ") : null,
                            Badge = def.Level > 0 ? $"LVL {def.Level}" : "ЩИТ",
                            Remaining = def.Remaining,
                            Fraction = -1f,
                            CombatLevel = def.Level,
                            Title = parry ? "Стойка парирования" : "Защитная стойка",
                            Description = $"Сектор {def.Angle:0}°: {(parry ? "парирует и разворачивает" : "блокирует")} входящие атаки до LVL {def.Level}. Более высокий LVL пробивает защиту.",
                        });
                        break;
                    }
                    case InvisibleModifier inv:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "invisible",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.InvisibilityIcon,
                            Glyph = AbilityVisual.InvisibilityIcon == null ? "ИНВИЗ" : null,
                            Badge = "ИНВИЗ",
                            Remaining = inv.Remaining,
                            Fraction = -1f,
                            Title = "Невидимость",
                            Description = "Враги не видят юнита. Раскрывается при начале применения способности или нанесении урона.",
                        });
                        break;
                    }
                    case RecoveryStatsModifier stats:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-recovery-stats",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.SealEIcon,
                            Glyph = AbilityVisual.SealEIcon == null ? "+СТАТ" : null,
                            Badge = $"+{Mathf.RoundToInt(stats.Bonus)}",
                            Remaining = stats.Remaining,
                            Fraction = stats.TotalDuration > 0f ? Mathf.Clamp01(stats.Remaining / stats.TotalDuration) : -1f,
                            Title = "Всплеск восстановления",
                            Description = $"+{stats.Bonus:0} к Силе, Ловкости и Интеллекту героя.",
                        });
                        break;
                    }
                    case ProtectionModifier prot:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-protection",
                            Kind = HudBuffKind.Parry,
                            Icon = AbilityVisual.SealDIcon,
                            Glyph = AbilityVisual.SealDIcon == null ? "ЗАЩИТА" : null,
                            Badge = "ЗАЩИТА",
                            Remaining = prot.Remaining,
                            Fraction = prot.TotalDuration > 0f ? Mathf.Clamp01(prot.Remaining / prot.TotalDuration) : -1f,
                            Title = "Защита Командной Печати",
                            Description = "Герой неуязвим для вражеского урона и контроля; полоска здоровья скрыта.",
                        });
                        break;
                    }
                    case IlyasvielBlessingModifier bless:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "ilya-blessing",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.IlyaFIcon,
                            Glyph = AbilityVisual.IlyaFIcon == null ? "LVL+1" : null,
                            Badge = "LVL +1",
                            Remaining = bless.Remaining,
                            Fraction = bless.TotalDuration > 0f ? Mathf.Clamp01(bless.Remaining / bless.TotalDuration) : -1f,
                            Title = "Благословение Иллии",
                            Description = $"Боевой уровень способностей +1 (до LVL 5), исходящий урон +{bless.DamagePct:0}%, прирост заряда и ресурсов +{bless.GainPct:0}%.",
                        });
                        break;
                    }
                    case KiritsuguBulletModifier bullet:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "kiritsugu-bullet",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.KiritsuguFIcon,
                            Glyph = AbilityVisual.KiritsuguFIcon == null ? "ПУЛЯ" : null,
                            Badge = "ПУЛЯ",
                            Remaining = bullet.Remaining,
                            Fraction = bullet.TotalDuration > 0f ? Mathf.Clamp01(bullet.Remaining / bullet.TotalDuration) : -1f,
                            Title = "Пуля Истока",
                            Description = "Безмолвие, отключение пассивных способностей, скорость движения и поворота −99%.",
                        });
                        break;
                    }
                    case RevokeModifier revoke:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-revoke",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.SealQIcon,
                            Glyph = AbilityVisual.SealQIcon == null ? "БЛОК" : null,
                            Badge = "ПЕЧАТЬ✕",
                            Remaining = revoke.Remaining,
                            Fraction = revoke.TotalDuration > 0f ? Mathf.Clamp01(revoke.Remaining / revoke.TotalDuration) : -1f,
                            Title = "Блокировка печатей",
                            Description = revoke.BlocksMasterAbilities
                                ? "Командные печати и способности мастера заблокированы."
                                : "Командные печати Q / W / E / D заблокированы.",
                        });
                        break;
                    }
                    case AntiStunModifier antiStun:
                    {
                        var icon = ItemVisual.IconOf(ItemId.HolyGrailAntiStun);
                        results.Add(new HudBuffInfo
                        {
                            Key = "grail-anti-stun",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "АНТИ" : null,
                            Badge = "АНТИСТАН",
                            Remaining = antiStun.Remaining,
                            Fraction = antiStun.TotalDuration > 0f ? Mathf.Clamp01(antiStun.Remaining / antiStun.TotalDuration) : -1f,
                            Title = "Осколок анти-магии",
                            Description = "Новые эффекты оглушения отклоняются. Уже наложенное оглушение не снимается.",
                        });
                        break;
                    }
                    case VanishStepModifier vanish:
                    {
                        var icon = ItemVisual.IconOf(ItemId.VanishStep);
                        results.Add(new HudBuffInfo
                        {
                            Key = vanish.Hidden ? "vanish-hidden" : "vanish-fade",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "ШАГ" : null,
                            Badge = vanish.Hidden ? "СКРЫТ" : "ИСЧЕЗ",
                            Remaining = vanish.Remaining,
                            Fraction = vanish.Hidden
                                ? Mathf.Clamp01(vanish.Remaining / Mathf.Max(0.01f, vanish.HideDuration))
                                : Mathf.Clamp01(vanish.Remaining / Mathf.Max(0.01f, vanish.HideDelay)),
                            Title = "Шаг в тень",
                            Description = vanish.Hidden
                                ? "Герой скрыт, неуязвим и перемещён к выбранной точке."
                                : "Герой растворяется и готовится исчезнуть.",
                        });
                        break;
                    }
                    case ReactionCharmModifier charm:
                    {
                        var icon = ItemVisual.IconOf(charm.CharmId);
                        results.Add(new HudBuffInfo
                        {
                            Key = "reaction-" + charm.CharmId,
                            Kind = HudBuffKind.Shield,
                            Icon = icon,
                            Glyph = icon == null ? "РЕАКЦ" : null,
                            Badge = "РЕАКЦ",
                            Remaining = charm.Remaining,
                            Fraction = charm.TotalDuration > 0f ? Mathf.Clamp01(charm.Remaining / charm.TotalDuration) : -1f,
                            Title = ItemVisual.TitleOf(charm.CharmId),
                            Description = $"Окно реакции: при получении урона > {charm.DamageThreshold:0} снимает дебаффы и активирует эффект предмета.",
                        });
                        break;
                    }
                    case BlackMarketGuardModifier _:
                    {
                        var icon = ItemVisual.IconOf(ItemId.BlackMarketGuard);
                        results.Add(new HudBuffInfo
                        {
                            Key = "black-market-guard",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "ЩИТ" : null,
                            Badge = "ЛОТОС",
                            Remaining = 0f,
                            Fraction = -1f,
                            Title = ItemVisual.TitleOf(ItemId.BlackMarketGuard),
                            Description = ItemVisual.DescribeItem(ItemId.BlackMarketGuard, world, unit),
                        });
                        break;
                    }
                    case DanteClockModifier dante:
                    {
                        var icon = ItemVisual.IconOf(ItemId.DanteClock);
                        results.Add(new HudBuffInfo
                        {
                            Key = "dante-clock",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "ЧАСЫ" : null,
                            Badge = "ЧАСЫ",
                            Remaining = dante.Remaining,
                            Fraction = dante.TotalDuration > 0f ? Mathf.Clamp01(dante.Remaining / dante.TotalDuration) : -1f,
                            Title = ItemVisual.TitleOf(ItemId.DanteClock),
                            Description = $"Записано {Mathf.CeilToInt(dante.SavedHealth)} ХП. По окончании вернёт здоровье и воскресит героя на месте гибели (снимается сильным развеиванием).",
                        });
                        break;
                    }
                }
            }

            if (unit.Kind == UnitKind.Master)
            {
                if (unit.MasterUpgraded)
                {
                    var pTex = HeroVisual.For(unit.Loadout).PortraitTexture;
                    results.Add(new HudBuffInfo
                    {
                        Key = "master-upgraded",
                        Kind = HudBuffKind.Parry,
                        Icon = pTex,
                        Glyph = pTex == null ? "АПГР" : null,
                        Badge = "АПГР",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Улучшение мастера",
                        Description = "Персональные способности мастера усилены.",
                    });
                }
                if (unit.MasterEmpowered)
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "seals-empowered",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.ManaRestoreIcon,
                        Glyph = AbilityVisual.ManaRestoreIcon == null ? "ПЕЧАТИ" : null,
                        Badge = "-1 ПЕЧ",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Усиленные печати",
                        Description = "Стоимость печатей Q/W/E/D снижена на 1; дальность, исцеление, статы и длительность усилены вдвое, диспел усилен до сильного.",
                    });
                }
            }

            if (unit.IsDirectOnly && !unit.IsComboProtected)
            {
                results.Add(new HudBuffInfo
                {
                    Key = "direct-only",
                    Kind = HudBuffKind.Shield,
                    Glyph = "УКЛОН",
                    Badge = "УКЛОН",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Защита от ударов по площади",
                    Description = "Ненаправленные атаки и способности по площади не поражают героя во время маневра.",
                });
            }

            for (int i = 0; i < unit.Abilities.Count; i++)
            {
                var ability = unit.Abilities[i];
                if (!ability.IsToggleOn(unit)) continue;
                var vis = AbilityVisual.For(ability);
                results.Add(new HudBuffInfo
                {
                    Key = $"toggle-{i}",
                    Kind = HudBuffKind.Buff,
                    Icon = vis?.IconTexture,
                    Glyph = vis?.IconTexture == null ? "СТОЙКА" : null,
                    Badge = "СТОЙКА",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = vis?.Title ?? "Активная стойка",
                    Description = vis?.GetDescription(ability, unit) ?? "Альтернативный набор способностей активен.",
                });
            }

            if (unit.IsStunned)
            {
                float stunRem = unit.MaxStunRemaining;
                results.Add(new HudBuffInfo
                {
                    Key = "stun",
                    Kind = HudBuffKind.Debuff,
                    Glyph = "СТАН",
                    Badge = "СТАН",
                    Remaining = stunRem,
                    Fraction = -1f,
                    Title = "Оглушение",
                    Description = "Герой не может двигаться, поворачиваться и применять способности.",
                });
            }

            if (world.GlobalTimeScale < 0.999f && IkkiComboTimeSlowModifier.Of(unit) == null)
            {
                int slowPct = Mathf.RoundToInt((1f - world.GlobalTimeScale) * 100f);
                results.Add(new HudBuffInfo
                {
                    Key = "global-time-slow",
                    Kind = HudBuffKind.Debuff,
                    Icon = AbilityVisual.IkkiComboIcon,
                    Glyph = AbilityVisual.IkkiComboIcon == null ? "ВРЕМЯ" : null,
                    Badge = $"-{slowPct}%",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Замедление времени",
                    Description = $"Скорость течения времени для героя снижена на {slowPct}%.",
                });
            }

            for (int i = 0; i < unit.Modifiers.Count; i++)
            {
                if (unit.Modifiers[i] is HeavySlashSlowModifier slow)
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = $"slash-slow-{slow.CastId}",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeavySlashIcon,
                        Glyph = AbilityVisual.HeavySlashIcon == null ? "ЗАМЕДЛ" : null,
                        Badge = $"-{Mathf.RoundToInt(slow.MovePercent)}%",
                        Remaining = slow.Remaining,
                        Fraction = -1f,
                        Title = "Тяжёлое замедление",
                        Description = $"Скорость движения снижена на {slow.MovePercent:0}%, скорость поворота — на {slow.TurnPercent:0}%.",
                    });
                }
            }

            for (int u = 0; u < world.Units.Count; u++)
            {
                var other = world.Units[u];
                if (other == null || other.Team == unit.Team) continue;
                for (int a = 0; a < other.Abilities.Count; a++)
                {
                    var ability = other.Abilities[a];
                    if (!ability.HasTargetMark(other, unit.Id, out float markRem)) continue;
                    var vis = AbilityVisual.For(ability);
                    results.Add(new HudBuffInfo
                    {
                        Key = $"mark-{other.Id}-{a}",
                        Kind = HudBuffKind.Debuff,
                        Icon = vis?.IconTexture,
                        Glyph = vis?.IconTexture == null ? "МЕТКА" : null,
                        Badge = "МЕТКА",
                        Remaining = markRem,
                        Fraction = -1f,
                        CombatLevel = ability.EffectiveCombatLevel(other),
                        Title = vis != null ? $"Метка: {vis.Title}" : "Вражеская метка",
                        Description = markRem > 0f
                            ? $"Отложенный удар сработает через {markRem:0.0} с."
                            : "На герое активна боевая метка врага — при завершении серии последует детонация.",
                    });
                }
            }
        }
    }

    /// <summary>
    /// What an ability looks like, from its Lua: the cast clip and its rate (CustomCastVisual), how long
}
