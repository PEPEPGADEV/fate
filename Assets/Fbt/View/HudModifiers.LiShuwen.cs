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
            float statLoss = shred.TotalStatReduction;
            float mrLossPct = shred.TotalMagicResistReduction * 100f;
            results.Add(new HudBuffInfo
            {
                Key = "li-shuwen-shred",
                Kind = HudBuffKind.Debuff,
                Glyph = "ИСТОЩ",
                Badge = $"×{shred.Stacks}",
                Remaining = shred.Remaining,
                Fraction = shred.TotalDuration > 0.001f ? Mathf.Clamp01(shred.Remaining / shred.TotalDuration) : -1f,
                Title = "Истощение ци",
                Description = includeTooltipText
                    ? $"Пассивка Ли Шувэня (D): -{statLoss:0.##} ко всем характеристикам и -{mrLossPct:0.#}% маг. защиты ({shred.Stacks} стак.)."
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
                Glyph = "ПОСТУПЬ",
                Badge = FormatMinusPct(drPct),
                Remaining = stance.Remaining,
                Fraction = stance.TotalDuration > 0.001f ? Mathf.Clamp01(stance.Remaining / stance.TotalDuration) : -1f,
                Title = "Цунь Цзинь",
                Description = includeTooltipText
                    ? $"Неудержимая походка: входящий урон снижен на {drPct}%, иммунитет к обычным оглушениям и отбрасыванию."
                    : null,
            });
        }
    }
}
