using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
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
