using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static readonly string[] LancelotSlotKeys = { "Q", "W", "E", "D", "F", "R", "T", "G" };

        static bool TryCollectLancelotModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case LancelotRiftModifier rift:
                {
                    var move = rift.Caster?.FindAbility<LancelotRift>();
                    Add("lancelot-rift", "Hud/lancelot_rift", "МОЛ", rift.RipsLeft > 0 ? $"×{rift.RipsLeft}" : null, move != null ? move.RipDelay + move.RipInterval * (move.RipCount - 1) : 0f,
                        "Чёрная молния", "Через мгновение вас по очереди ударят чёрные молнии. Можно развеять.");
                    return true;
                }
                case LancelotTornPageModifier page:
                {
                    string key = page.HudSlot < LancelotSlotKeys.Length ? LancelotSlotKeys[page.HudSlot] : "?";
                    string skill = includeTooltipText && page.AbilityIndex >= 0 && page.AbilityIndex < unit.Abilities.Count ? AbilityVisual.For(unit.Abilities[page.AbilityIndex], unit)?.Title : null;
                    Add("lancelot-page", "Hud/lancelot_page", "СТР", key, page.TotalDuration, "Вырванная страница",
                        $"Умение {key}{(string.IsNullOrEmpty(skill) ? "" : $" («{skill}»)")} не работает, пока действует этот эффект. Можно развеять.");
                    return true;
                }
                case LancelotWireModifier hold:
                    Add("lancelot-wire", "Hud/lancelot_hei", "ТРС", null, hold.Caster?.FindAbility<LancelotWire>()?.HoldDuration ?? 0f,
                        "На тросе", "Вы не можете отойти от Ланселота дальше, чем сейчас, но можете подойти ближе. Повторным нажатием Q он подтянет вас к себе. Можно развеять.");
                    return true;
                case LancelotShackleModifier shackle:
                    Add("lancelot-shackle", "Hud/lancelot_shackle", "ТРС", null, shackle.Caster?.FindAbility<LancelotShackle>()?.HoldDuration ?? 0f,
                        "На тросах", $"Вы не можете отойти от Ланселота дальше чем на {shackle.Caster?.FindAbility<LancelotShackle>()?.Leash ?? 0f:0}. Если он сам отойдёт, тросы дёрнут вас к нему. Можно развеять.");
                    return true;
                case LancelotMadnessModifier _:
                    Add("lancelot-madness", "Hud/lancelot_madness", "БЕЗ", $"−{LancelotMadness.Of(unit)?.HealthBurn ?? 0f:0.#}%", LancelotMadness.Of(unit)?.Duration ?? 0f,
                        "Безумие", $"В руках Арондайт: характеристики выше, Q, W, E, R, D и G изменены, T и F не работают. Попадания продлевают форму, промахи сокращают её. Каждую секунду сгорает {LancelotMadness.Of(unit)?.HealthBurn ?? 0f:0.#}% максимального здоровья.", HudBuffKind.Buff);
                    return true;
                case LancelotDebtModifier _:
                    Add("lancelot-debt", "Hud/lancelot_r", "ДЛГ", $"+{LancelotTalents.DebtStrength:0}", LancelotTalents.DebtDuration,
                        "Долг вора", $"Украденное оружие попало в своего хозяина: +{LancelotTalents.DebtStrength:0} к Силе.", HudBuffKind.Buff);
                    return true;
                case LancelotSlowModifier slow:
                    Add("lancelot-slow", "Hud/lancelot_reel", "ЗМД", $"{slow.Percent:0}%", slow.Caster?.FindAbility<LancelotR>()?.LineSlowDuration ?? 0f, "Замедление", $"Вы двигаетесь медленнее на {slow.Percent:0}%. Можно развеять.");
                    return true;
                case LancelotBombModifier bomb:
                    Add("lancelot-bomb", "Hud/lancelot_touch", "БОМ", null, bomb.Caster?.FindAbility<LancelotTouch>()?.FuseDuration ?? 0f,
                        "Живая бомба", "Ланселот может взорвать вас повторным нажатием Q. Взрыв заденет и союзников рядом. Можно развеять.");
                    return true;
                default:
                    return false;
            }

            void Add(string key, string icon, string glyph, string badge, float total, string title, string description, HudBuffKind kind = HudBuffKind.Debuff)
            {
                var texture = HudAssets.LoadTexture(icon);
                results.Add(new HudBuffInfo
                {
                    Key = key,
                    Kind = kind,
                    Icon = texture,
                    Glyph = texture == null ? glyph : null,
                    Badge = badge,
                    Remaining = m.Remaining,
                    Fraction = total > 0f ? Mathf.Clamp01(m.Remaining / total) : 1f,
                    Title = title,
                    Description = includeTooltipText ? description : null,
                });
            }
        }
    }
}