using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static int cachedMbBarrierAmt = -1;
        static string cachedMbBarrierStr;
        static int cachedMbHealRem = -1;
        static string cachedMbHealRemStr;
        static int cachedMbHastePct = -1;
        static string cachedMbHasteStr;

        static string FormatMetalBatBarrier(int amt)
        {
            if ((uint)amt < (uint)IntBadges.Length) return FormatInt(amt);
            if (amt != cachedMbBarrierAmt) { cachedMbBarrierAmt = amt; cachedMbBarrierStr = amt.ToString(); }
            return cachedMbBarrierStr;
        }

        static string FormatMetalBatHealReserve(int rem)
        {
            if (rem <= 0) return "0";
            if ((uint)rem < (uint)PlusBadges.Length) return FormatPlus(rem);
            if (rem != cachedMbHealRem) { cachedMbHealRem = rem; cachedMbHealRemStr = $"+{rem}"; }
            return cachedMbHealRemStr;
        }

        static string FormatMetalBatHastePct(int pct)
        {
            if (pct != cachedMbHastePct) { cachedMbHastePct = pct; cachedMbHasteStr = $"+{pct}%"; }
            return cachedMbHasteStr;
        }

        static bool TryCollectMetalBatModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case MetalBatSpiritAuraModifier aura:
                {
                    var d = MetalBatD.Of(unit);
                    float spirit = d != null ? d.Spirit : 0f;
                    float maxSpirit = d != null ? d.MaxSpirit(unit) : 100f;
                    if (spirit <= 1e-3f && aura.StrengthAdd <= 1e-3f
                        && aura.MoveSpeedAdd <= 1e-3f && aura.MagicResistAdd <= 1e-4f)
                        return true;

                    bool broken = unit.ArePassivesDisabled;
                    float castSpeedPct = (MetalBatD.CastSpeedMultiplierFor(unit) - 1f) * 100f;
                    var icon = AbilityVisual.MetalBatDIcon;
                    int spiritInt = Mathf.RoundToInt(spirit);
                    results.Add(new HudBuffInfo
                    {
                        Key = "metal-bat-spirit",
                        Kind = spirit >= 70f && !broken ? HudBuffKind.Ready : HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "ДУХ" : null,
                        Badge = broken ? "СЛОМ" : FormatPlus(spiritInt),
                        Remaining = 0f,
                        Fraction = maxSpirit > 1e-4f ? Mathf.Clamp01(spirit / maxSpirit) : -1f,
                        Title = "Боевой Дух",
                        Description = !includeTooltipText ? null
                            : broken
                                ? $"Отключено эффектом Break: бонусы не действуют (Дух {spirit:0}/{maxSpirit:0})."
                                : $"Боевой Дух: {spirit:0}/{maxSpirit:0}. Даёт +{aura.StrengthAdd:0.#} Силы, +{aura.MoveSpeedAdd:0} скорости бега, +{castSpeedPct:0.#}% скорости анимаций и кастов"
                                  + (aura.MagicResistAdd > 0.001f ? $" и +{aura.MagicResistAdd * 100f:0.#}% маг. сопротивления." : "."),
                    });
                    return true;
                }
                case MetalBatUndyingModifier undying:
                {
                    var icon = AbilityVisual.MetalBatTUnbrokenIcon != null ? AbilityVisual.MetalBatTUnbrokenIcon : AbilityVisual.MetalBatDIcon;
                    float drain = undying.Elapsed >= MetalBatTalents.UnbrokenUndyingEscalationTime
                        ? MetalBatTalents.UnbrokenUndyingDrainLate
                        : MetalBatTalents.UnbrokenUndyingDrainEarly;
                    results.Add(new HudBuffInfo
                    {
                        Key = "metal-bat-undying",
                        Kind = HudBuffKind.Parry,
                        Icon = icon,
                        Glyph = icon == null ? "1 HP" : null,
                        Badge = "1 HP",
                        Remaining = undying.Remaining,
                        Fraction = undying.MaxDuration > 0.01f ? Mathf.Clamp01(undying.Remaining / undying.MaxDuration) : -1f,
                        Title = "Несломленный дух",
                        Description = includeTooltipText
                            ? $"Бессмертие на 1 HP, пока есть Боевой Дух (сейчас расход {drain:0} Духа/с). По окончании Духа или спустя {undying.MaxDuration:0} с герой гарантированно умирает и не воскрешается Часами Данте."
                            : null,
                    });
                    return true;
                }
                case MetalBatLaunchedModifier launched:
                {
                    var icon = AbilityVisual.MetalBatDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "metal-bat-launched",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "МЯЧ" : null,
                        Badge = "МЯЧ",
                        Remaining = launched.Remaining,
                        Fraction = launched.TotalDuration > 0.01f ? Mathf.Clamp01(launched.Remaining / launched.TotalDuration) : -1f,
                        Title = "Тяжёлый мяч",
                        Description = includeTooltipText
                            ? $"Подброшен в воздух! Удар «Хоум-раном» (Q) отбросит цель на {MetalBatTalents.HeavyBallQKnockbackDistance:0} u с +1 LVL и сметёт всех врагов на пути."
                            : null,
                    });
                    return true;
                }
                case MetalBatCrippledModifier crip:
                {
                    var icon = AbilityVisual.MetalBatQIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "metal-bat-crippled",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "УДАР" : null,
                        Badge = FormatMinusPct(Mathf.RoundToInt(crip.SlowPct)),
                        Remaining = crip.Remaining,
                        Fraction = crip.TotalDuration > 0.01f ? Mathf.Clamp01(crip.Remaining / crip.TotalDuration) : -1f,
                        Title = "Закалённая бита",
                        Description = includeTooltipText
                            ? $"Тяжёлый удар о стену: −{crip.SlowPct:0}% скорости бега."
                            : null,
                    });
                    return true;
                }
                case MetalBatBarrierModifier barrier:
                {
                    var icon = AbilityVisual.MetalBatEIcon;
                    int amt = Mathf.CeilToInt(barrier.CurrentAmount);
                    results.Add(new HudBuffInfo
                    {
                        Key = "metal-bat-barrier",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "ЩИТ" : null,
                        Badge = FormatMetalBatBarrier(amt),
                        Remaining = barrier.Remaining,
                        Fraction = barrier.TotalDuration > 0.01f ? Mathf.Clamp01(barrier.Remaining / barrier.TotalDuration) : -1f,
                        Title = "Лихой разбег",
                        Description = includeTooltipText
                            ? $"Барьер поглощает до {amt} урона."
                            : null,
                    });
                    return true;
                }
                case MetalBatHasteModifier haste:
                {
                    var icon = AbilityVisual.MetalBatDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "metal-bat-haste",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "СКР" : null,
                        Badge = FormatMetalBatHastePct(Mathf.RoundToInt(haste.MoveSpeedPct)),
                        Remaining = haste.Remaining,
                        Fraction = haste.TotalDuration > 0.01f ? Mathf.Clamp01(haste.Remaining / haste.TotalDuration) : -1f,
                        Title = "Сила духа",
                        Description = includeTooltipText
                            ? $"Рывок адреналина после отбивания: +{haste.MoveSpeedPct:0.#}% скорости передвижения."
                            : null,
                    });
                    return true;
                }
                case MetalBatComboHoldModifier _:
                {
                    var icon = AbilityVisual.MetalBatComboIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "metal-bat-combo-hold",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "ЗАХВ" : null,
                        Badge = "ЗАХВ",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Гранд-слэм: захват",
                        Description = includeTooltipText
                            ? "Цель обездвижена и удерживается Стальной Битой во время комбо «Гранд-слэм Боевого Духа»."
                            : null,
                    });
                    return true;
                }
                default:
                    return false;
            }
        }

        static void CollectMetalBatStatusBuffs(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (unit == null) return;

            if (MetalBatCombo.Of(unit) is MetalBatCombo gCombo && gCombo.IsSlamming)
            {
                var icon = AbilityVisual.MetalBatComboIcon;
                int defLvl = gCombo.EffectiveDefenseLevel(unit);
                float slowPct = Mathf.Abs(gCombo.SlamMoveSpeedPct);
                results.Add(new HudBuffInfo
                {
                    Key = "metal-bat-g-rampage",
                    Kind = HudBuffKind.Parry,
                    Icon = icon,
                    Glyph = icon == null ? "G" : null,
                    Badge = FormatLvlBadge(defLvl),
                    Remaining = gCombo.StageRemaining,
                    Fraction = Mathf.Clamp01(gCombo.StageRemaining / Mathf.Max(0.01f, gCombo.SlamDuration)),
                    CombatLevel = defLvl,
                    Title = "Жестокий Натиск",
                    Description = includeTooltipText
                        ? $"Неистовое избиение по земле ({gCombo.SlamRadius:0} u, каждые {gCombo.SlamInterval:0.##} с, −{slowPct:0}% скорости бега): " +
                          $"защита LVL {defLvl} на 360° (пробивается умениями LVL {defLvl + 1}+), невосприимчивость к развеиваемым оглушениям и отбрасыванию."
                        : null,
                });
            }

            if (MetalBatF.Of(unit) is MetalBatF spin && spin.IsSpinning)
            {
                var icon = AbilityVisual.MetalBatFIcon;
                int deflectLvl = spin.EffectiveDeflectLevel(unit);
                float total = spin.EffectiveSpinDuration(unit);
                bool hurricane = MetalBatTalents.HasHurricaneTornado(unit);
                results.Add(new HudBuffInfo
                {
                    Key = "metal-bat-f-spin",
                    Kind = hurricane ? HudBuffKind.Parry : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "ВИХРЬ" : null,
                    Badge = FormatLvlBadge(deflectLvl),
                    Remaining = spin.SpinRemaining,
                    Fraction = total > 0.01f ? Mathf.Clamp01(spin.SpinRemaining / total) : -1f,
                    CombatLevel = deflectLvl,
                    Title = "Дикий Торнадо",
                    Description = includeTooltipText
                        ? $"Вращение битой: +{spin.EffectiveSpinMoveSpeedPct(unit):0.#}% к скорости бега, защита и отражение нетаргетных снарядов LVL {deflectLvl} (пробивается таргетными скиллами), стан {spin.FinalStunDuration:0.##} с последним ударом."
                          + (hurricane ? " Ураганный торнадо: невосприимчивость к замедлениям скорости передвижения." : "")
                        : null,
                });
            }

            if (MetalBatTalents.HasUnbrokenSpirit(unit) && MetalBatD.Of(unit) is MetalBatD mbd)
            {
                float cap = mbd.UnbrokenRoundHealCap(unit);
                float rem = mbd.UnbrokenRoundHealRemaining(unit);
                int remInt = Mathf.RoundToInt(rem);
                bool healingNow = unit.IsAlive
                    && MetalBatUndyingModifier.Of(unit) == null
                    && unit.Health < unit.MaxHealth * MetalBatTalents.UnbrokenHealMaxFraction
                    && rem > 0.5f && mbd.Spirit > 1e-3f
                    && !unit.ArePassivesDisabled && !unit.HealingDisabled;
                var icon = AbilityVisual.MetalBatTUnbrokenIcon != null ? AbilityVisual.MetalBatTUnbrokenIcon : AbilityVisual.MetalBatDIcon;
                string healDesc = null;
                if (includeTooltipText)
                {
                    int capInt = Mathf.RoundToInt(cap);
                    int healedInt = Mathf.RoundToInt(mbd.RoundSpiritHealed);
                    float baseCapHp = unit.MaxHealth * MetalBatTalents.UnbrokenHealBaseRoundCapFraction;
                    float spiritBonusHp = unit.MaxHealth * mbd.RoundSpiritGained * MetalBatTalents.UnbrokenHealCapFractionPerSpirit;
                    float hpPer100Spirit = unit.MaxHealth * (MetalBatTalents.UnbrokenHealCapFractionPerSpirit * 100f);
                    int hardCapHp = Mathf.RoundToInt(unit.MaxHealth * MetalBatTalents.UnbrokenHealMaxRoundCapFraction);
                    healDesc = $"Осталось вылечить в раунде: {remInt} HP (вылечено {healedInt} из {capInt} HP, потолок {hardCapHp} HP).\n"
                        + $"Формула лимита: {MetalBatTalents.UnbrokenHealBaseRoundCapFraction * 100f:0.#}% макс. HP ({Mathf.RoundToInt(baseCapHp)} HP) "
                        + $"+ {MetalBatTalents.UnbrokenHealCapFractionPerSpirit * 100f:0.##}% макс. HP за 1 ед. набранного за раунд Духа "
                        + $"(+{Mathf.RoundToInt(hpPer100Spirit)} HP за 100 Духа; сейчас набрано {Mathf.RoundToInt(mbd.RoundSpiritGained)} Духа → +{Mathf.RoundToInt(spiritBonusHp)} HP, макс. {MetalBatTalents.UnbrokenHealMaxRoundCapFraction * 100f:0}% макс. HP).\n"
                        + $"Лечит при <50% HP вплоть до 49% HP со скоростью {MetalBatTalents.UnbrokenHealBasePctPerSec * 100f:0.##}%–{(MetalBatTalents.UnbrokenHealBasePctPerSec + MetalBatTalents.UnbrokenHealSpiritPctPerSec) * 100f:0.##}% макс. HP/с (макс. Дух {mbd.MaxSpirit(unit):0}).";
                }
                results.Add(new HudBuffInfo
                {
                    Key = "metal-bat-unbroken-heal",
                    Kind = healingNow ? HudBuffKind.Ready : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "ХИЛ" : null,
                    Badge = FormatMetalBatHealReserve(remInt),
                    Remaining = 0f,
                    Fraction = cap > 1f ? Mathf.Clamp01(rem / cap) : 0f,
                    Title = "Запас лечения · Несломленный дух",
                    Description = healDesc,
                });
            }

            if (MetalBatTUnbroken.Of(unit) is MetalBatTUnbroken unbroken && unbroken.Active)
            {
                var icon = AbilityVisual.MetalBatTUnbrokenIcon;
                bool isWindup = unbroken.Stage == MetalBatUnbrokenStage.Windup;
                float total = isWindup ? unbroken.ChargeDuration : unbroken.StanceDuration;
                int defLvl = unbroken.EffectiveChargeDefenseLevel(unit);
                results.Add(new HudBuffInfo
                {
                    Key = "metal-bat-t-unbroken",
                    Kind = HudBuffKind.Parry,
                    Icon = icon,
                    Glyph = icon == null ? "T" : null,
                    Badge = isWindup ? "ЗАМАХ" : "КОНТР",
                    Remaining = unbroken.Timer,
                    Fraction = total > 0.01f ? Mathf.Clamp01(unbroken.Timer / total) : -1f,
                    Title = isWindup ? "НЕ УПАЛ · Неостановимый замах" : "НЕ УПАЛ · Стойка контратаки",
                    Description = includeTooltipText
                        ? (isWindup
                            ? $"Медленный заряд сокрушительного удара (LVL {unbroken.EffectiveCombatLevel(unit)}): защита LVL {defLvl} (360°), невосприимчивость к отбрасыванию."
                            : $"Стойка контратаки: вражеский урон от {unbroken.CounterMinDamage:0} аннулируется, телепортируя Стальную Биту за спину атакующего для сокрушительного удара по земле.")
                        : null,
                });
            }

            if (MetalBatTCatch.Of(unit) is MetalBatTCatch c && c.TargetKind != MetalBatCatchTargetKind.None && MetalBatTalents.HasTechnicality(unit))
            {
                var icon = AbilityVisual.MetalBatTCatchIcon;
                bool stage1 = c.CatchStage == 1;
                float rem = stage1 ? c.Stage1Remaining : c.GraceRemaining;
                float max = stage1 ? MetalBatTCatch.Stage1MaxDuration : c.GraceDuration;
                results.Add(new HudBuffInfo
                {
                    Key = "metal-bat-t-catch",
                    Kind = HudBuffKind.Ready,
                    Icon = icon,
                    Glyph = icon == null ? "T" : null,
                    Badge = stage1 ? "СЛЭМ" : "ЛОВЛЮ",
                    Remaining = rem,
                    Fraction = max > 0.01f ? Mathf.Clamp01(rem / max) : -1f,
                    Title = stage1 ? "ЛОВЛЮ! · Повторный слэм" : "ЛОВЛЮ! · Перехват",
                    Description = includeTooltipText
                        ? (stage1
                            ? "Нажмите T повторно, чтобы прыгнуть к отбитому врагу и обрушить слэм по земле."
                            : c.TargetKind == MetalBatCatchTargetKind.Hero
                                ? "Нажмите T, чтобы перехватить летящего врага и отбить его в обратную сторону."
                                : "Нажмите T, чтобы наскочить на снаряд/объект и ударить по земле.")
                        : null,
                });
            }
        }
    }
}
