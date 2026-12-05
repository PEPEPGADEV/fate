using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static bool TryCollectLiShuwenModifier(Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case LiShuwenDisorientModifier disorient:
                    results.Add(new HudBuffInfo
                    {
                        Key = "li-shuwen-disorient",
                        Kind = HudBuffKind.Debuff,
                        Glyph = "ДЕЗОР",
                        Badge = $"{disorient.Remaining:0.0}",
                        Remaining = disorient.Remaining,
                        Fraction = disorient.TotalDuration > 0.001f ? Mathf.Clamp01(disorient.Remaining / disorient.TotalDuration) : -1f,
                        Title = "Дезориентация",
                        Description = includeTooltipText
                            ? "Каждый удар Удар без второго шанса (R) разворачивает камеру цели и случайно перемешивает раскладку её скиллов и предметов."
                            : null,
                    });
                    return true;
                case LiShuwenShredModifier shred when shred.Stacks > 0:
                    AddLiShuwenShredBuff(results, shred, includeTooltipText);
                    return true;
                case LiShuwenTStanceModifier stance:
                    AddLiShuwenTStanceBuff(results, stance, includeTooltipText);
                    return true;
                default:
                    return false;
            }
        }

        static void AddLiShuwenShredBuff(List<HudBuffInfo> results, LiShuwenShredModifier shred, bool includeTooltipText)
        {
            float msSlow = shred.TotalMoveSpeedSlowPercent;
            float turnSlow = shred.TotalTurnRateSlowPercent;
            bool slowMode = msSlow > 0.01f || turnSlow > 0.01f;
            float statLoss = shred.TotalStatReduction;
            float mrLossPct = shred.TotalMagicResistReduction * 100f;
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-shred",
                Kind = HudBuffKind.Debuff,
                Glyph = slowMode ? "ТЕНЬ" : "ИСТОЩ",
                Badge = $"×{shred.Stacks}",
                Remaining = shred.Remaining,
                Fraction = shred.TotalDuration > 0.001f ? Mathf.Clamp01(shred.Remaining / shred.TotalDuration) : -1f,
                Title = slowMode ? "Сковывание тени" : "Истощение ци",
                Description = includeTooltipText
                    ? (slowMode
                        ? $"Пассивка Ли Шувэня (Смертельная тень): -{msSlow:0.#}% скорости бега и -{turnSlow:0.#}% скорости поворота ({shred.Stacks} стак.)."
                        : $"Пассивка Ли Шувэня (D): -{statLoss:0.##} ко всем характеристикам и -{mrLossPct:0.#}% маг. защиты ({shred.Stacks} стак.).")
                    : null,
            });
        }

        static void AddLiShuwenShadowBlindBuff(List<HudBuffInfo> results, LiShuwenShadowBlindModifier blind, bool includeTooltipText)
        {
            int visPct = Mathf.RoundToInt(blind.VisionReductionPercent);
            int slowPct = Mathf.RoundToInt(blind.CurrentSlowPercent);
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-shadow-blind",
                Kind = HudBuffKind.Debuff,
                Glyph = "МРАК",
                Badge = slowPct > 0 ? FormatMinusPct(slowPct) : FormatMinusPct(visPct),
                Remaining = blind.Remaining,
                Fraction = blind.TotalDuration > 0.001f ? Mathf.Clamp01(blind.Remaining / blind.TotalDuration) : -1f,
                Title = "Удар двойника",
                Description = includeTooltipText
                    ? (slowPct > 0
                        ? $"Радиус обзора снижен на {visPct}%, скорость бега снижена на {slowPct}% (плавно восстанавливается)."
                        : $"Радиус обзора снижен на {visPct}%.")
                    : null,
            });
        }

        static void AddLiShuwenTStanceBuff(List<HudBuffInfo> results, LiShuwenTStanceModifier stance, bool includeTooltipText)
        {
            int drPct = Mathf.RoundToInt(stance.DamageReduction * 100f);
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-t-stance",
                Kind = HudBuffKind.Buff,
                Glyph = "СТОЙКА",
                Badge = FormatMinusPct(drPct),
                Remaining = stance.Remaining,
                Fraction = stance.TotalDuration > 0.001f ? Mathf.Clamp01(stance.Remaining / stance.TotalDuration) : -1f,
                Title = "Цунь Цзинь",
                Description = includeTooltipText
                    ? $"Неудержимая стойка удара: входящий урон снижен на {drPct}%, иммунитет к обычным оглушениям и отбрасыванию."
                    : null,
            });
        }

        static void AddLiShuwenTSlowBuff(List<HudBuffInfo> results, LiShuwenTSlowModifier slow, bool includeTooltipText)
        {
            int slowPct = Mathf.RoundToInt(slow.SlowPercent);
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-t-slow",
                Kind = HudBuffKind.Debuff,
                Glyph = "ГНЁТ",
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
                    Badge = $"{Mathf.CeilToInt(liD.Harmony)}",
                    Remaining = 0f,
                    Fraction = Mathf.Clamp01((liD.Harmony - liD.HarmonyStealthDropThreshold) / span),
                    Title = "Скрытность гармонии",
                    Description = includeTooltipText
                        ? $"Ли Шувэнь невидим даже при применении способностей. Сбрасывается при падении Гармонии до {liD.HarmonyStealthDropThreshold:0} или при попадании комбо."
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
                    Badge = $"+{Mathf.RoundToInt(liD.HealPerSecond)}/-КД",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Слияние с шагом",
                    Description = includeTooltipText
                        ? $"Ли Шувэнь точно следует за спиной врага с его реальной скоростью (даже при быстром беге и рывках), сливаясь с окружением (нельзя прокликать, защита от AoE), и получает бонусы медитации ({liD.HealPerSecond:0} HP/с, Гармония и -{liD.Red2MeditationCdPerSecond:0.##} с КД/с). True Sight снимает защиту от кликов и AoE, а также сильно замедляет следование и копирование поворота; любой полученный урон прерывает состояние."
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
                        ? $"+{Mathf.RoundToInt(liD.HealPerSecond)}/-КД"
                        : (Mathf.Approximately(liD.HealPerSecond, 50f) ? "+50/с" : $"+{Mathf.RoundToInt(liD.HealPerSecond)}/с"),
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = dVis?.Title ?? "Медитация",
                    Description = includeTooltipText
                        ? (empoweredMed
                            ? $"Ли Шувэнь неподвижен: восстанавливает {liD.HealPerSecond:0} HP/с и {liD.Red2MeditationCdPerSecond:0.##} с перезарядки в секунду всем скиллам (кроме комбо). На {liD.HarmonyMax:0} Гармонии даёт невидимость до {liD.HarmonyStealthDropThreshold:0} Гармонии."
                            : $"Ли Шувэнь неподвижен и восстанавливает {liD.HealPerSecond:0} HP/с.")
                        : null,
                });
            }
            else if (LiShuwenTalents.HasLethalShadow(unit))
            {
                bool canDash = liD.HasBlinkReady(unit);
                int cost = Mathf.RoundToInt(liD.RedBlinkDestructionCost);
                int dashes = liD.RedBlinkDestructionCost > 1e-4f
                    ? Mathf.FloorToInt((liD.Destruction + 1e-3f) / liD.RedBlinkDestructionCost)
                    : 0;
                results.Add(new HudBuffInfo
                {
                    Key = "li-shuwen-red-blink",
                    Kind = canDash ? HudBuffKind.Ready : HudBuffKind.Cooldown,
                    Icon = icon,
                    Glyph = icon == null ? "РЫВОК" : null,
                    Badge = canDash ? $"×{dashes}" : $"{Mathf.FloorToInt(liD.Destruction)}/{cost}",
                    Remaining = 0f,
                    Fraction = canDash ? 1f : (liD.RedBlinkDestructionCost > 1e-4f ? Mathf.Clamp01(liD.Destruction / liD.RedBlinkDestructionCost) : 0f),
                    Title = "Смертельная тень",
                    Description = includeTooltipText
                        ? $"Рывок по атаке-перемещению стоит {liD.RedBlinkDestructionCost:0} Разрушения (дальность {liD.RedBlinkRange:0}; доступно: {dashes}). Все скиллы LVL 1, чистый урон, ×2 в спину."
                        : null,
                });
            }
        }
    }
}
