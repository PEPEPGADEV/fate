using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static bool TryCollectHassanModifier(Simulation world, Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer)
        {
            switch (m)
            {
                case HassanPoisonModifier pm when pm.EffectivePoisonedHp > 0.5f:
                {
                    int poisoned = Mathf.RoundToInt(pm.EffectivePoisonedHp);
                    int stacks = Mathf.Max(1, pm.Stacks);
                    float effDps = pm.EffectiveTickDps;
                    float slowPct = pm.EffectiveSlowPercent;
                    string slowNote = slowPct > 0.05f ? $" Замедление: −{slowPct:0}%." : string.Empty;
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-poison",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HassanDIcon,
                        Glyph = "ЯД",
                        Badge = pm.IsHeartbreakReady ? $"КАЗНЬ ×{stacks}" : $"×{stacks}",
                        Remaining = pm.DecayDelayRemaining > 0.05f ? pm.DecayDelayRemaining : -1f,
                        Fraction = pm.TotalDecayDelay > 0f && pm.DecayDelayRemaining > 0f
                            ? Mathf.Clamp01(pm.DecayDelayRemaining / pm.TotalDecayDelay)
                            : Mathf.Clamp01(pm.EffectivePoisonedHp / Mathf.Max(1f, unit.Health)),
                        Title = pm.IsHeartbreakReady ? $"Яд Старца (×{stacks}) · Сердце обречено" : $"Яд Старца (×{stacks})",
                        Description = includeTooltipText
                            ? (pm.IsHeartbreakReady
                                ? $"Стаков яда: {stacks} ({effDps:0} маг. урона в секунду, не снимается развеиванием).{slowNote} Накоплено {poisoned} отравленного здоровья (перекрывает остаток здоровья) — «Забания» (R) и комбо (G) Хассана смертельны!"
                                : $"Стаков яда: {stacks} ({effDps:0} маг. урона в секунду, не снимается развеиванием).{slowNote} Накоплено {poisoned} отравленного здоровья — смывается лечением 1:1, а «Забания» (R) взорвёт этот запас чистым уроном.")
                            : null,
                    });
                    return true;
                }

                case HassanWallPerchModifier wp:
                {
                    int maxWallQ = HassanW.Of(unit)?.MaxWallQThrowsFor(unit) ?? 1;
                    string wallQPhrase = maxWallQ > 1 ? $"до {maxWallQ} вееров Q" : "один веер Q";
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-wall-perch",
                        Kind = HudBuffKind.Ready,
                        Icon = AbilityVisual.HassanWIcon,
                        Glyph = "СТЕНА",
                        Remaining = wp.Remaining,
                        Fraction = wp.TotalDuration > 0f ? Mathf.Clamp01(wp.Remaining / wp.TotalDuration) : 1f,
                        Title = "Зацеп на стене",
                        Description = includeTooltipText
                            ? $"Хассан держится на стене (падает при оглушении): доступны только {wallQPhrase}, векторный отскок W, предметы и приказы Мастера."
                            : null,
                    });
                    return true;
                }

                case HassanWindCloakModifier wc:
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-wind-cloak",
                        Kind = HudBuffKind.Shield,
                        Icon = AbilityVisual.HassanEIcon,
                        Glyph = "ВЕТЕР",
                        Remaining = wc.Remaining,
                        Fraction = wc.TotalDuration > 0f ? Mathf.Clamp01(wc.Remaining / wc.TotalDuration) : 1f,
                        Title = "Ветровой камуфляж",
                        Description = includeTooltipText
                            ? (wc.BreakOnDamage
                                ? "Порыв пустынного ветра скрывает силуэт Хассана в оптическом камуфляже (спадает при получении прямого урона)."
                                : "Порыв пустынного ветра скрывает силуэт в оптическом камуфляже.")
                            : null,
                    });
                    return true;

                case HassanZabaniyaLinkModifier zl:
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-zabaniya-link",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HassanRIcon,
                        Glyph = zl.IsArmed ? "ЗАБАНИЯ" : "СЕРДЦЕ",
                        Badge = zl.IsArmed ? "ГОТОВО" : $"{zl.ArmingRemaining:0.0}с",
                        Remaining = zl.Remaining,
                        Fraction = zl.TotalDuration > 0f ? Mathf.Clamp01(zl.Remaining / zl.TotalDuration) : 1f,
                        Title = zl.IsArmed ? "Забания: Сердце в руке Хассана" : "Забания: Зеркальное сердце",
                        Description = includeTooltipText
                            ? (zl.IsArmed
                                ? "Эфирная копия вашего сердца готова к взрыву: Хассан может взорвать её с любого расстояния на карте, нанеся чистый урон (включая процент от максимального здоровья и весь яд) и наложив тяжёлый «Разрыв сердца»."
                                : $"Рука Хассана слепила эфирную копию вашего сердца. Через {zl.ArmingRemaining:0.0} с Хассан сможет взорвать его с любого расстояния по всей карте.")
                            : null,
                    });
                    return true;

                case HassanZabaniyaCurseModifier zc:
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-zabaniya-curse",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HassanRIcon,
                        Glyph = "РАЗРЫВ",
                        Badge = FormatMinusPct(Mathf.RoundToInt(zc.SlowPercent)),
                        Remaining = zc.Remaining,
                        Fraction = zc.TotalDuration > 0f ? Mathf.Clamp01(zc.Remaining / zc.TotalDuration) : 1f,
                        Title = "Разрыв сердца",
                        Description = includeTooltipText
                            ? $"Последствие взрыва сердца Забании: −{zc.SlowPercent:0}% к скорости передвижения, −{Mathf.Abs(zc.OutgoingDamagePenaltyPercent):0}% к исходящему урону, +{zc.IncomingDamageAmp:0}% к получаемому урону, −{zc.HealReductionPercent:0}% к получаемому исцелению и раскрытие сквозь туман войны (снимается только сильным развеиванием)."
                            : null,
                    });
                    return true;

                case HassanDelusionStalkModifier dsm:
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-delusion-stalk",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.HassanGIcon,
                        Glyph = "ИЛЛЮЗ",
                        Badge = FormatPlus(Mathf.RoundToInt(dsm.MoveSpeedBonus)),
                        Remaining = dsm.Remaining,
                        Fraction = dsm.TotalDuration > 0f ? Mathf.Clamp01(dsm.Remaining / dsm.TotalDuration) : 1f,
                        Title = "Обманчивая иллюзия · Истинная невидимость",
                        Description = includeTooltipText
                            ? $"Истинная невидимость и +{dsm.MoveSpeedBonus:0} к скорости передвижения: коснитесь вражеского героя, чтобы незаметно захватить управление его телом на 5 с."
                            : null,
                    });
                    return true;

                case HassanDelusionPossessionModifier dpm:
                {
                    // Strictly hidden from the victim and the victim's allies so nobody gets a buff-bar giveaway!
                    if (viewer != null && viewer.Team != dpm.PossessorTeam)
                        return true;
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-delusion-possess",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HassanGIcon,
                        Glyph = "ПОДМЕНА",
                        Remaining = dpm.Remaining,
                        Fraction = dpm.TotalDuration > 0f ? Mathf.Clamp01(dpm.Remaining / dpm.TotalDuration) : 1f,
                        Title = "Обманчивая иллюзия · Захват тела",
                        Description = includeTooltipText
                            ? "Хассан управляет этим героем (доступны все способности кроме G и только Свиные кирпичи; атаки бьют союзников жертвы). По окончании Хассан появится за спиной и пробьёт сердце."
                            : null,
                    });
                    return true;
                }

                case HassanComboHoldModifier ch:
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-combo-hold",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HassanGIcon,
                        Glyph = "ЗАБАНИЯ",
                        Remaining = ch.Remaining,
                        Fraction = ch.TotalDuration > 0f ? Mathf.Clamp01(ch.Remaining / ch.TotalDuration) : 1f,
                        Title = "Обманчивая иллюзия · Удар в сердце",
                        Description = includeTooltipText
                            ? "Иллюзия рассеялась: Хассан появляется прямо за спиной и пробивает сердце проклятой рукой. На время сцены цель не активирует ловушки и объекты на земле."
                            : null,
                    });
                    return true;

                case HassanComboRecoveryModifier rec:
                    if (rec.InvulnRemaining > 0.01f)
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "hassan-combo-post-invuln",
                            Kind = HudBuffKind.Parry,
                            Icon = AbilityVisual.HassanGIcon,
                            Glyph = "НЕУЯЗ",
                            Badge = "НЕУЯЗ",
                            Remaining = rec.InvulnRemaining,
                            Fraction = rec.InvulnTotal > 0f ? Mathf.Clamp01(rec.InvulnRemaining / rec.InvulnTotal) : 1f,
                            Title = "Защита после иллюзии · Неуязвимость",
                            Description = includeTooltipText
                                ? "Кратковременная неуязвимость к вражескому урону и контролю после завершения комбо Хассана."
                                : null,
                        });
                    }
                    if (rec.TrapImmunityRemaining > 0.01f)
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "hassan-combo-trap-immunity",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.HassanGIcon,
                            Glyph = "ИММУН",
                            Badge = "ЛОВУШКИ",
                            Remaining = rec.TrapImmunityRemaining,
                            Fraction = rec.TrapImmunityTotal > 0f ? Mathf.Clamp01(rec.TrapImmunityRemaining / rec.TrapImmunityTotal) : 1f,
                            Title = "Защита после иллюзии · Обход ловушек",
                            Description = includeTooltipText
                                ? "Герой временно не активирует объекты и ловушки на земле (Страшилка, Кабачок, Апостол Хитогами, ловушки с ножами и подобные)."
                                : null,
                        });
                    }
                    return true;

                case HassanCloakHideModifier chm:
                {
                    float wBonus = HassanD.Of(unit)?.CloakEmpowerWRangeBonus ?? 500f;
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-cloak-hide",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.HassanDIcon,
                        Glyph = "ПЛАЩ",
                        Badge = "ИСТ",
                        Remaining = chm.Remaining,
                        Fraction = chm.TotalDuration > 0f ? Mathf.Clamp01(chm.Remaining / chm.TotalDuration) : 1f,
                        Title = "Сокрытие в плаще · Истинная невидимость",
                        Description = includeTooltipText
                            ? $"Хассан скрыт внутри лежащего плаща (не раскрывается истинным зрением). Q заменён на круговой веер кинжалов, дальность W увеличена на +{wBonus:0}; движение или Q/W сразу возвращают плащ."
                            : null,
                    });
                    return true;
                }

                case HassanCloakInvulnModifier inv:
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-cloak-invuln",
                        Kind = HudBuffKind.Parry,
                        Icon = AbilityVisual.HassanDIcon,
                        Glyph = "НЕУЯЗ",
                        Badge = "НЕУЯЗ",
                        Remaining = inv.Remaining,
                        Fraction = inv.TotalDuration > 0f ? Mathf.Clamp01(inv.Remaining / inv.TotalDuration) : 1f,
                        Title = "Сброс плаща · Неуязвимость",
                        Description = includeTooltipText
                            ? "Хассан неуязвим для вражеского урона и контроля после сброса плаща."
                            : null,
                    });
                    return true;

                case HassanSandCloudDebuffModifier sc:
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-sand-cloud-debuff",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HassanTIcon,
                        Glyph = "ВИХРЬ",
                        Badge = FormatMinusPct(Mathf.RoundToInt(sc.SlowPercent)),
                        Remaining = -1f,
                        Fraction = 1f,
                        Title = "Песчаный вихрь",
                        Description = includeTooltipText
                            ? $"Внутри песчаного вихря Хассана: −{sc.SlowPercent:0}% к скорости бега и −{sc.VisionReduction:0} к радиусу обзора."
                            : null,
                    });
                    return true;
            }
            return false;
        }

        static void CollectHassanAbilityBuffs(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (unit == null || !unit.IsAlive || unit.Loadout != Loadouts.Hassan) return;

            var ht = HassanT.Of(unit);
            bool inSandCloud = ht != null && ht.IsPointInCloud(unit.Position);
            if (inSandCloud)
            {
                results.Add(new HudBuffInfo
                {
                    Key = "hassan-sand-cloud-invis",
                    Kind = HudBuffKind.Buff,
                    Icon = AbilityVisual.HassanTIcon,
                    Glyph = "ВИХРЬ",
                    Badge = "НЕВИД",
                    Remaining = ht.CloudRemaining,
                    Fraction = ht.CloudTotalDuration > 0f ? Mathf.Clamp01(ht.CloudRemaining / ht.CloudTotalDuration) : 1f,
                    Title = "Песчаный вихрь · Невидимость",
                    Description = includeTooltipText
                        ? "Внутри собственной песчаной тучи Хассан получает обычную невидимость вместо оптического камуфляжа, его кинжалы Q невидимы для врагов, а ловушки F скрыты даже от истинного зрения."
                        : null,
                });
            }

            if (HassanD.Of(unit) is HassanD hd)
            {
                if (hd.IsCloaked && !hd.HidingInCloak && !inSandCloud)
                {
                    float maxLinger = hd.EffectiveStealthLingerDuration(unit);
                    bool passiveDrained = hd.PassiveStealthActive && hd.PassiveStealthLinger < maxLinger - 0.02f;
                    float rem = hd.ActiveInvisRemaining > 0f
                        ? hd.ActiveInvisRemaining
                        : (passiveDrained ? hd.PassiveStealthLinger : -1f);
                    float frac = hd.ActiveInvisRemaining > 0f && hd.CloakDuration > 0f
                        ? Mathf.Clamp01(hd.ActiveInvisRemaining / hd.CloakDuration)
                        : (hd.PassiveStealthActive && maxLinger > 0f
                            ? Mathf.Clamp01(hd.PassiveStealthLinger / maxLinger)
                            : -1f);
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-presence-cloak",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.HassanDIcon,
                        Glyph = "КАМО",
                        Badge = FormatPlusPct(Mathf.RoundToInt(hd.StealthMoveSpeedPct)),
                        Remaining = rem,
                        Fraction = frac,
                        Title = "Оптический камуфляж",
                        Description = includeTooltipText
                            ? $"Силуэт сливается с окружением, полоска здоровья скрыта от врагов, +{hd.StealthMoveSpeedPct:0}% к скорости и +{hd.ShadowBonusPoisonPct:0}% яда из тени. Не тратится при ходьбе вдоль стен и домов; убывает только вдали от стен ({maxLinger:0.##} с), снимает {hd.StealthCastCost:0.##} с за применение способностей, восстанавливается у стен и сбивается при получении >{hd.StealthDisruptDamage:0} прямого урона."
                            : null,
                    });
                }

                if (hd.StealthDisruptedRemaining > 0f)
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-stealth-disrupted",
                        Kind = HudBuffKind.Cooldown,
                        Icon = AbilityVisual.HassanDIcon,
                        Glyph = "СБИТО",
                        Remaining = hd.StealthDisruptedRemaining,
                        Fraction = hd.StealthDisruptDuration > 0f ? Mathf.Clamp01(hd.StealthDisruptedRemaining / hd.StealthDisruptDuration) : 1f,
                        Title = "Сокрытие нарушено",
                        Description = includeTooltipText
                            ? $"Получение прямого урона (>{hd.StealthDisruptDamage:0}) временно отключило пассивный оптический камуфляж."
                            : null,
                    });
                }

                if (hd.CloakDropped && hd.CloakRemaining > 0f && hd.ForcesZeroMagicResistance(unit))
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-no-cloak-mr",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HassanDIcon,
                        Glyph = "0% МР",
                        Badge = "МР 0",
                        Remaining = hd.CloakRemaining,
                        Fraction = hd.CloakDuration > 0f ? Mathf.Clamp01(hd.CloakRemaining / hd.CloakDuration) : 1f,
                        Title = "Без плаща",
                        Description = includeTooltipText
                            ? "Сопротивление магии равно 0, пока плащ лежит на земле."
                            : null,
                    });
                }

                if (hd.IsCloakEmpowered(unit) && !hd.HidingInCloak)
                {
                    bool qEmp = hd.IsCloakEmpoweredForQ(unit);
                    string glyph = qEmp ? "Q/W+" : "W+";
                    results.Add(new HudBuffInfo
                    {
                        Key = "hassan-cloak-empowered",
                        Kind = HudBuffKind.Ready,
                        Icon = AbilityVisual.HassanDIcon,
                        Glyph = glyph,
                        Badge = glyph,
                        Remaining = hd.CloakRemaining,
                        Fraction = hd.CloakDuration > 0f ? Mathf.Clamp01(hd.CloakRemaining / hd.CloakDuration) : 1f,
                        Title = "Усиление плаща",
                        Description = includeTooltipText
                            ? (qEmp
                                ? $"Рядом с плащом: Q выпускает круговой веер кинжалов, а дальность W увеличена на +{hd.CloakEmpowerWRangeBonus:0}; применение Q или W сразу возвращает плащ."
                                : $"Рядом с плащом в стойке E: дальность W увеличена на +{hd.CloakEmpowerWRangeBonus:0} (Q остаётся ближним веером LVL 2 стойки Шайтана).")
                            : null,
                    });
                }
            }

            if (HassanE.Of(unit) is HassanE he && he.IsTransplantActive)
            {
                float totalDur = he.EffectiveStanceDuration(unit);
                float reach = HassanD.Of(unit)?.BasicReach(unit, null) ?? he.TransplantAttackRange;
                int shotgunDirks = he.EffectiveShotgunDirkCount(unit);
                results.Add(new HudBuffInfo
                {
                    Key = "hassan-cursed-transplant",
                    Kind = HudBuffKind.Buff,
                    Icon = AbilityVisual.HassanEIcon,
                    Glyph = "ШАЙТАН",
                    Badge = FormatPlusPct(Mathf.RoundToInt(he.MoveSpeedPct)),
                    Remaining = he.TransplantRemaining,
                    Fraction = totalDur > 0f ? Mathf.Clamp01(he.TransplantRemaining / totalDur) : 1f,
                    Title = "Проклятый трансплантат",
                    Description = includeTooltipText
                        ? $"Бинты сорваны: +{he.MoveSpeedPct:0}% к скорости передвижения, удары когтями на дальности {reach:0} (темп ×{he.TransplantAttackRateMult:0.##}) накладывают яд и вспарывают {he.ClawCarvePoisonPct:0}% отравленного здоровья в чистый урон и исцеление, а Q выпускает ближний веер LVL 2 из {shotgunDirks} кинжалов. Повторное E наносит удар «Рваный шов» с отскоком назад."
                        : null,
                });
            }

            if (HassanF.Of(unit) is HassanF hf && (hf.ActiveTrapCount > 0 || hf.SlotsOnCooldown > 0))
            {
                float minRem = hf.MinSlotCooldownRemaining;
                float slotCd = hf.EffectiveSlotCooldown(unit);
                int avail = hf.AvailableSlotsFor(unit);
                int maxTraps = hf.EffectiveMaxTraps(unit);
                results.Add(new HudBuffInfo
                {
                    Key = "hassan-knife-traps",
                    Kind = avail > 0 ? HudBuffKind.Ready : HudBuffKind.Cooldown,
                    Icon = AbilityVisual.HassanFIcon,
                    Glyph = "ЛОВУШКИ",
                    Badge = $"{hf.ActiveTrapCount}/{avail}",
                    Remaining = minRem > 0.05f ? minRem : -1f,
                    Fraction = minRem > 0.05f && slotCd > 0f ? Mathf.Clamp01(minRem / slotCd) : 1f,
                    Title = $"Ловушки с ножами ({hf.ActiveTrapCount} на карте · {avail}/{maxTraps} доступно)",
                    Description = includeTooltipText
                        ? $"Установлено на карте: {hf.ActiveTrapCount}. Доступно слотов: {avail} из {maxTraps} (на перезарядке {slotCd:0.#} с: {hf.SlotsOnCooldown})."
                        : null,
                });
            }
        }
    }
}
