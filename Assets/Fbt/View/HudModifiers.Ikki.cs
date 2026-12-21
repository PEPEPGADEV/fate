using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static InputBind lastIkkiAtkBind;
        static bool lastIkkiAtkBindSet, lastIkkiNormalAtk;
        static string cachedIkkiReadyBadge, cachedIkkiReadyCombo;
        static int lastIkkiDrainCenti = int.MinValue;
        static string cachedIkkiDrainBadge;
        static readonly string IkkiBookEmpowerBadge = $"+{IkkiTalents.BookMasteryEmpoweredQDamageBonusPct:0}%";

        static void ResolveIkkiBlinkLabels(out string readyBadge, out string readyCombo)
        {
            var bind = GameSettings.Current.GetActionBind(ActionBinding.AttackMove);
            bool normalAtk = GameSettings.Current.GetEffectiveAttackMoveCastMode() == CastMode.Normal;
            if (!lastIkkiAtkBindSet || bind != lastIkkiAtkBind || normalAtk != lastIkkiNormalAtk)
            {
                lastIkkiAtkBindSet = true;
                lastIkkiAtkBind = bind;
                lastIkkiNormalAtk = normalAtk;
                string atkKey = bind.FormatShort();
                if (string.IsNullOrEmpty(atkKey)) atkKey = "A";
                cachedIkkiReadyBadge = normalAtk ? $"{atkKey}+ЛКМ" : atkKey;
                cachedIkkiReadyCombo = normalAtk ? $"{atkKey} + ЛКМ" : atkKey;
            }
            readyBadge = cachedIkkiReadyBadge;
            readyCombo = cachedIkkiReadyCombo;
        }

        static string FormatIkkiDrainBadge(float statDrain)
        {
            int centi = Mathf.RoundToInt(statDrain * 100f);
            if (centi == lastIkkiDrainCenti) return cachedIkkiDrainBadge;
            lastIkkiDrainCenti = centi;
            return cachedIkkiDrainBadge = $"-{statDrain:0.##}";
        }

        static void AddIkkiCombatBoostBuffs(Unit unit, CombatBoostModifier boost, List<HudBuffInfo> results, bool includeTooltipText)
        {
            var fVis = boost.SourceAbility >= 0 && boost.SourceAbility < unit.Abilities.Count
                ? AbilityVisual.For(unit.Abilities[boost.SourceAbility])
                : null;
            var icon = fVis?.IconTexture;
            bool permanent = boost.IsPermanent;
            bool cursed = boost.IsCursed;
            bool shuraMastery = IkkiTalents.HasShuraMastery(unit);

            results.Add(new HudBuffInfo
            {
                Key = "combat-boost",
                Kind = HudBuffKind.Buff,
                Icon = icon,
                Glyph = icon == null ? "F" : null,
                Badge = FormatPlus(Mathf.RoundToInt(boost.AgilityBonus)),
                Remaining = permanent ? 0f : boost.Remaining,
                Fraction = permanent ? -1f : (boost.TotalDuration > 0f ? Mathf.Clamp01(boost.Remaining / boost.TotalDuration) : -1f),
                Title = cursed ? "Итто Расэцу" : boost.IsEternal ? "Пылающая Шура" : (fVis?.Title ?? "Усиление"),
                Description = !includeTooltipText ? null
                    : cursed
                        ? $"+{boost.StrengthBonus:0.#} силы/интеллекта, +{boost.AgilityBonus:0.#} ловкости, скорость {boost.EffectiveMoveSpeed:0.#} (невосприимчивость к замедлениям скорости), " +
                          $"LVL боевых способностей +{boost.LevelBonus}, подготовка −{IkkiTalents.CursedShuraCastReduction:0.#} с. Неразвеиваемый дебафф: −{IkkiTalents.CursedShuraStatsDrainPerStack:0.####} к статам, −{IkkiTalents.CursedShuraMoveSpeedDrainPerStack:0.###} скорости и −{IkkiTalents.CursedShuraDashSlowPctPerStack:0.###}% скорости рывков/с, +{IkkiTalents.CursedShuraCastPenaltyStep:0.#####} с подготовки каждые {IkkiTalents.CursedShuraCastPenaltyIntervalStacks} с (кроме G и мгновенных). Действует до смерти или конца раунда."
                        : boost.IsEternal
                            ? $"Пылающая Шура: +{boost.StrengthBonus:0.##} силы/интеллекта, +{boost.AgilityBonus:0.##} ловкости, скорость движения {boost.EffectiveMoveSpeed:0.#}, скорость рывков +{boost.BurnDashSpeedPercent:0.##}%, подготовка −{boost.BurnCastTimeReduction:0.##} с, LVL боевых способностей +{boost.LevelBonus}. Все способности наносят доп. урон +{IkkiTalents.BurningShuraLostHealthDamagePct:0.#}% от недостающего HP Икки (+{IkkiTalents.BonusLostHealthDamage(unit):0}). Выжигает по +{IkkiTalents.BurningShuraHpBurnPctPerStack * 100f:0.##}% макс. HP/с за стак каждую секунду (если тик должен убить Икки, вместо смерти оставляет 1 HP и завершает Шуру), усиливая характеристики, скорость и подготовку. Действует до выгорания, смерти или конца раунда."
                            : $"+{boost.AgilityBonus:0} ловкости, скорость движения {boost.EffectiveMoveSpeed:0}, LVL боевых способностей +{boost.LevelBonus}.",
            });

            if (boost.IsEternal && boost.BurnStacks > 0)
            {
                float burnPct = boost.BurnStacks * IkkiTalents.BurningShuraHpBurnPctPerStack * 100f;
                float burnHp = unit.MaxHealth * boost.BurnStacks * IkkiTalents.BurningShuraHpBurnPctPerStack;
                results.Add(new HudBuffInfo
                {
                    Key = "ikki-shura-burn",
                    Kind = HudBuffKind.Debuff,
                    Icon = icon,
                    Glyph = "ОЖОГ",
                    Badge = FormatInt(boost.BurnStacks),
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Выжигание Шуры",
                    Description = includeTooltipText
                        ? $"Стаки выжигания: {boost.BurnStacks}. Сжигает {burnPct:0.##}% макс. HP/с ({burnHp:0} HP/с) — если тик должен убить Икки, вместо смерти оставляет 1 HP и завершает Шуру. Бонусы от горения: +{boost.BurnStatBonus:0.##} ко всем статам, +{boost.BurnMoveSpeedBonus:0.#} скорости, +{boost.BurnDashSpeedPercent:0.##}% скорости рывков, подготовка −{boost.BurnCastTimeReduction:0.##} с (кроме G и мгновенных). Доп. урон способностей: +{IkkiTalents.BonusLostHealthDamage(unit):0} ({IkkiTalents.BurningShuraLostHealthDamagePct:0.#}% от недостающего HP)."
                        : null,
                });
            }

            bool ready = boost.BlinkReady;
            float blinkRem = boost.BlinkCooldownRemaining;
            float blinkDur = boost.BlinkCooldownDuration;
            ResolveIkkiBlinkLabels(out string readyBadge, out string readyCombo);
            string resetSkills = shuraMastery ? "Q, W, E2 или T" : "Q";
            results.Add(new HudBuffInfo
            {
                Key = "combat-boost-blink",
                Kind = ready ? HudBuffKind.Ready : HudBuffKind.Cooldown,
                Icon = icon,
                Glyph = icon == null ? "БЛК" : null,
                Badge = ready ? readyBadge : "БЛИНК",
                Remaining = ready ? 0f : blinkRem,
                Fraction = !ready && blinkDur > 0f ? Mathf.Clamp01(blinkRem / blinkDur) : -1f,
                Title = ready ? "Блинк Шуры — Готов" : "Блинк Шуры — Перезарядка",
                Description = !includeTooltipText ? null : ready
                    ? $"{readyCombo} мгновенно переносит до {boost.TeleportRange:0} к курсору. Перезарядка {blinkDur:0.#} с."
                    : $"До готовности: {blinkRem:0.0} с. Попадание {resetSkills} мгновенно сбрасывает перезарядку блинка.",
            });
        }

        static void AddIkkiShuraDrainDebuff(IkkiShuraDrainModifier drain, List<HudBuffInfo> results, bool includeTooltipText)
        {
            float msLoss = drain.Stacks * IkkiTalents.CursedShuraMoveSpeedDrainPerStack;
            float castPenalty = drain.CastTimePenalty;
            var icon = AbilityVisual.IkkiFIcon;
            results.Add(new HudBuffInfo
            {
                Key = "ikki-shura-drain",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "ИСТОЩ" : null,
                Badge = FormatIkkiDrainBadge(drain.StatDrain),
                Remaining = 0f,
                Fraction = -1f,
                Title = "Истощение Шуры",
                Description = includeTooltipText
                    ? $"−{drain.StatDrain:0.####} к Силе, Ловкости и Интеллекту, −{msLoss:0.###} к скорости передвижения, −{drain.DashSlowPercent:0.###}% к скорости всех рывков и +{castPenalty:0.#####} с к времени каста не-комбо способностей с ненулевым кастом (+{IkkiTalents.CursedShuraCastPenaltyStep:0.#####} с каждые {IkkiTalents.CursedShuraCastPenaltyIntervalStacks} с). Накапливается каждую секунду под Итто Расэцу; не снимается развеиванием."
                    : null,
            });
        }

        static void CollectIkkiAbilityBuffs(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (IkkiD.Of(unit) is IkkiD ikkiD && ikkiD.IsActiveWindow)
            {
                var dVis = AbilityVisual.For(ikkiD);
                var icon = dVis?.IconTexture;
                results.Add(new HudBuffInfo
                {
                    Key = "ikki-d-overdrive",
                    Kind = HudBuffKind.Parry,
                    Icon = icon,
                    Glyph = icon == null ? "D" : null,
                    Badge = FormatTenths(ikkiD.ActiveRemaining),
                    Remaining = ikkiD.ActiveRemaining,
                    Fraction = ikkiD.ActiveDuration > 0f ? Mathf.Clamp01(ikkiD.ActiveRemaining / ikkiD.ActiveDuration) : -1f,
                    Title = "Первый уровень — Активен",
                    Description = includeTooltipText
                        ? $"Замедление вражеских рывков и снарядов в радиусе {ikkiD.EffectiveRadius(unit):0} без перезарядки (−{ikkiD.ActiveProcReduction:0.#} с за каждое срабатывание)."
                        : null,
                });
            }

            if (IkkiBookEmpowerModifier.Of(unit) is IkkiBookEmpowerModifier empower)
            {
                var qVis = unit.Abilities.Count > 0 ? AbilityVisual.For(unit.Abilities[0]) : null;
                var icon = qVis?.IconTexture;
                results.Add(new HudBuffInfo
                {
                    Key = "ikki-book-empower",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "Q+" : null,
                    Badge = IkkiBookEmpowerBadge,
                    Remaining = empower.Remaining,
                    Fraction = IkkiTalents.BookMasteryEmpoweredQDuration > 0f
                        ? Mathf.Clamp01(empower.Remaining / IkkiTalents.BookMasteryEmpoweredQDuration)
                        : -1f,
                    Title = "Тайны книги — Усиленный удар",
                    Description = includeTooltipText
                        ? $"Следующий «Удар» (Q) наносит +{IkkiTalents.BookMasteryEmpoweredQDamageBonusPct:0}% урона."
                        : null,
                });
            }
        }
    }
}
