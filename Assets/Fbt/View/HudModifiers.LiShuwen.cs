using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static int lastLiMedHeal = int.MinValue;
        static string lastLiMedEmpoweredBadge;

        static string FormatLiMedEmpowered(int heal)
        {
            if (heal == lastLiMedHeal) return lastLiMedEmpoweredBadge;
            lastLiMedHeal = heal;
            return lastLiMedEmpoweredBadge = $"+{heal}/-КД";
        }

        static void AddLiShuwenShredBuff(List<HudBuffInfo> results, LiShuwenShredModifier shred, bool includeTooltipText)
        {
            float msSlow = shred.TotalMoveSpeedSlowPercent;
            float turnSlow = shred.TotalTurnRateSlowPercent;
            float dmgAmp = shred.TotalDamageAmpPercent;
            bool destructionMode = msSlow > 0.01f || turnSlow > 0.01f || dmgAmp > 0.01f;
            float statLoss = shred.TotalStatReduction;
            float mrLossPct = shred.TotalMagicResistReduction * 100f;
            var icon = AbilityVisual.LiShuwenShredIconFor(shred.Caster, shred);
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-shred",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? (destructionMode ? "ТЕНЬ" : "ИСТОЩ") : null,
                Badge = FormatTimes(shred.Stacks),
                Remaining = shred.Remaining,
                Fraction = shred.TotalDuration > 0.001f ? Mathf.Clamp01(shred.Remaining / shred.TotalDuration) : -1f,
                Title = destructionMode ? "Сковывание тени" : "Истощение ци",
                Description = includeTooltipText
                    ? (destructionMode
                        ? $"Пассивка Ли Шувэня (Смертельная тень): +{dmgAmp:0.#}% входящего урона, -{msSlow:0.#}% скорости бега и -{turnSlow:0.#}% скорости поворота ({shred.Stacks} стак.)."
                        : $"Пассивка Ли Шувэня (D): -{statLoss:0.##} ко всем характеристикам и -{mrLossPct:0.#}% маг. защиты ({shred.Stacks} стак.).")
                    : null,
            });
        }

        internal static void AddLiShuwenRVisionBuff(List<HudBuffInfo> results, LiShuwenRVisionModifier vision, bool includeTooltipText)
        {
            int visPct = Mathf.RoundToInt(vision.TotalVisionReductionPercent);
            var icon = AbilityVisual.LiShuwenRIcon;
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-r-vision",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "СЛЕП" : null,
                Badge = FormatMinusPct(visPct),
                Remaining = vision.Remaining,
                Fraction = vision.TotalDuration > 0.001f ? Mathf.Clamp01(vision.Remaining / vision.TotalDuration) : -1f,
                Title = "Фантомный натиск",
                Description = includeTooltipText
                    ? $"Личный обзор снижен на {visPct}% ({vision.Stacks} стак. по -{vision.VisionReductionPercentPerStack:0.#}%)."
                    : null,
            });
        }

        static void AddLiShuwenShadowBlindBuff(List<HudBuffInfo> results, LiShuwenShadowBlindModifier blind, bool includeTooltipText)
        {
            int visPct = Mathf.RoundToInt(blind.VisionReductionPercent);
            int slowPct = Mathf.RoundToInt(blind.CurrentSlowPercent);
            var icon = AbilityVisual.LiShuwenShadowFIcon;
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-shadow-blind",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "МРАК" : null,
                Badge = slowPct > 0 ? FormatMinusPct(slowPct) : FormatMinusPct(visPct),
                Remaining = blind.Remaining,
                Fraction = blind.TotalDuration > 0.001f ? Mathf.Clamp01(blind.Remaining / blind.TotalDuration) : -1f,
                Title = "Удар двойника",
                Description = includeTooltipText
                    ? (visPct >= 100
                        ? (slowPct > 0
                            ? $"Полная слепота (обзор отключён), скорость бега снижена на {slowPct}% (плавно восстанавливается)."
                            : "Полная слепота (обзор отключён).")
                        : (slowPct > 0
                            ? $"Радиус обзора снижен на {visPct}%, скорость бега снижена на {slowPct}% (плавно восстанавливается)."
                            : $"Радиус обзора снижен на {visPct}%."))
                    : null,
            });
        }

        static void AddLiShuwenTStanceBuff(List<HudBuffInfo> results, LiShuwenTStanceModifier stance, bool includeTooltipText)
        {
            int drPct = Mathf.RoundToInt(stance.DamageReduction * 100f);
            var icon = AbilityVisual.LiShuwenTIcon;
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-t-stance",
                Kind = HudBuffKind.Buff,
                Icon = icon,
                Glyph = icon == null ? "СТОЙКА" : null,
                Badge = drPct > 0 ? FormatMinusPct(drPct) : "АНТИСТАН",
                Remaining = stance.Remaining,
                Fraction = stance.TotalDuration > 0.001f ? Mathf.Clamp01(stance.Remaining / stance.TotalDuration) : -1f,
                Title = "Цунь Цзинь",
                Description = includeTooltipText
                    ? (drPct > 0
                        ? $"Неудержимая стойка удара: входящий урон снижен на {drPct}%, иммунитет к обычным оглушениям и отбрасыванию."
                        : "Стойка гармонии: иммунитет к обычным оглушениям и отбрасыванию.")
                    : null,
            });
        }

        static void AddLiShuwenTSlowBuff(List<HudBuffInfo> results, LiShuwenTSlowModifier slow, bool includeTooltipText)
        {
            int slowPct = Mathf.RoundToInt(slow.SlowPercent);
            var icon = AbilityVisual.LiShuwenTIcon;
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-t-slow",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "ГНЁТ" : null,
                Badge = FormatMinusPct(slowPct),
                Remaining = slow.Remaining,
                Fraction = slow.TotalDuration > 0.001f ? Mathf.Clamp01(slow.Remaining / slow.TotalDuration) : -1f,
                Title = "Давление гармонии",
                Description = includeTooltipText
                    ? $"Цунь Цзинь (Путь гармонии): замедляет время врага (бег, рывки, касты, повороты) на {slowPct}% (25% + Гармония, до 95%) всю фазу подготовки в конусе перед Ли Шувэнем; снимается при выходе или начале ударов."
                    : null,
            });
        }

        static void AddLiShuwenDBuffs(Unit unit, List<HudBuffInfo> results, LiShuwenD liD, bool includeTooltipText)
        {
            var dVis = AbilityVisual.For(liD, unit);
            var icon = dVis?.IconTexture;
            if (liD.HarmonyStealthActive && LiShuwenTalents.HasGrandmasterFlow(unit))
            {
                float span = Mathf.Max(1f, liD.HarmonyMax - liD.HarmonyStealthDropThreshold);
                results.Add(new HudBuffInfo
                {
                    Key = "li-shuwen-harmony-stealth",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = "ИНВИЗ",
                    Badge = FormatInt(Mathf.CeilToInt(liD.Harmony)),
                    Remaining = 0f,
                    Fraction = Mathf.Clamp01((liD.Harmony - liD.HarmonyStealthDropThreshold) / span),
                    Title = "Скрытность гармонии",
                    Description = includeTooltipText
                        ? $"Ли Шувэнь невидим даже при применении способностей (временно раскрывается на {liD.HarmonyStealthBreakDuration:0.##} с при нанесении или получении урона). Сбрасывается при падении Гармонии до {liD.HarmonyStealthDropThreshold:0} или при попадании комбо."
                        : null,
                });
            }
            if (liD.IsShadowWalking && LiShuwenTalents.HasGrandmasterFlow(unit))
            {
                results.Add(new HudBuffInfo
                {
                    Key = "li-shuwen-shadow-walk",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = "ШАГ",
                    Badge = FormatLiMedEmpowered(Mathf.RoundToInt(liD.HealPerSecond)),
                    Remaining = liD.ShadowDurationRemaining,
                    Fraction = liD.ShadowMaxDuration > 0f ? Mathf.Clamp01(liD.ShadowDurationRemaining / liD.ShadowMaxDuration) : -1f,
                    Title = "Слияние с шагом",
                    Description = includeTooltipText
                        ? $"Ли Шувэнь до {liD.ShadowMaxDuration:0.#} с точно следует за спиной врага с его реальной скоростью (даже при быстром беге и рывках), сливаясь с окружением (нельзя прокликать, защита от AoE), и получает бонусы медитации ({liD.HealPerSecond:0} HP/с, Гармония и -{liD.Red2MeditationCdPerSecond:0.##} с КД/с). True Sight снимает защиту от кликов и AoE, показывает полоску HP, а также сильно замедляет следование и копирование поворота; любой полученный урон прерывает состояние."
                        : null,
                });
            }
            if (liD.IsMeditating)
            {
                bool empoweredMed = LiShuwenTalents.HasGrandmasterFlow(unit);
                results.Add(new HudBuffInfo
                {
                    Key = "li-shuwen-meditation",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "МЕД" : null,
                    Badge = empoweredMed
                        ? FormatLiMedEmpowered(Mathf.RoundToInt(liD.HealPerSecond))
                        : FormatPlusPerSec(Mathf.RoundToInt(liD.HealPerSecond)),
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = dVis?.Title ?? "Медитация",
                    Description = includeTooltipText
                        ? (empoweredMed
                            ? $"Ли Шувэнь неподвижен вне обзора врагов: восстанавливает {liD.HealPerSecond:0} HP/с и {liD.Red2MeditationCdPerSecond:0.##} с перезарядки в секунду всем скиллам (кроме комбо). На {liD.HarmonyMax:0} Гармонии даёт невидимость до {liD.HarmonyStealthDropThreshold:0} Гармонии (раскрывается на {liD.HarmonyStealthBreakDuration:0.##} с при нанесении или получении урона)."
                            : $"Ли Шувэнь неподвижен вне обзора врагов и восстанавливает {liD.HealPerSecond:0} HP/с.")
                        : null,
                });
            }
            else if (LiShuwenTalents.HasLethalShadow(unit))
            {
                bool canDash = liD.HasBlinkReady(unit);
                results.Add(new HudBuffInfo
                {
                    Key = "li-shuwen-red-blink",
                    Kind = canDash ? HudBuffKind.Ready : HudBuffKind.Cooldown,
                    Icon = icon,
                    Glyph = icon == null ? "РЫВОК" : null,
                    Badge = canDash ? "ГОТОВ" : "КАСТ",
                    Remaining = 0f,
                    Fraction = canDash ? 1f : 0f,
                    Title = "Смертельная тень",
                    Description = includeTooltipText
                        ? $"Применение любой способности (кроме комбо) заряжает рывок по атаке-перемещению (дальность {liD.RedBlinkRange:0}; на 100% Разрушения проходит сквозь здания). Все скиллы LVL 1, чистый урон, ×2 в спину."
                        : null,
                });
            }
        }
    }
}
