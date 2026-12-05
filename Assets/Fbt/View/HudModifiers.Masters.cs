using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static Texture2D shiroPassiveIcon, shiroPassiveCompleteIcon, shiroFIcon;

        static Texture2D LoadShiroIcon(ref Texture2D cache, string path) =>
            cache != null ? cache : (cache = Resources.Load<Texture2D>(path));

        static void CollectMasterModifiers(Simulation world, Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (ShiroEvolutionModifier.Of(unit) is ShiroEvolutionModifier evo && !evo.ForMaster)
            {
                bool netDebuff = evo.AllStatsPercent < 0f || evo.CooldownPercent > 0f || evo.MagicResistanceBonus < 0f;
                int stage = evo.HighestStage;
                string badge = $"ЭТ.{stage}";
                string desc = null;
                if (includeTooltipText)
                {
                    int statsPct = Mathf.RoundToInt(evo.AllStatsPercent);
                    int mrPct = Mathf.RoundToInt(evo.MagicResistanceBonus * 100f);
                    int cdPct = Mathf.RoundToInt(evo.CooldownPercent);
                    desc = $"Этап {stage}/7 · Потрачено печатей: {evo.TotalManaSpent}/{ShiroEvolution.Stage4SpentThreshold}\n" +
                           $"Статы: {(statsPct >= 0 ? "+" : "")}{statsPct}% · Маг. резист: {(mrPct >= 0 ? "+" : "")}{mrPct}% · КД: {(cdPct >= 0 ? "+" : "")}{cdPct}%";
                    if (evo.HasMaxSealPenalty) desc += "\nМакс. печати Широ: −1 (снимается улучшением мастера)";
                }
                var icon = evo.HasAllStages
                    ? LoadShiroIcon(ref shiroPassiveCompleteIcon, "Hud/shiro_passive_complete")
                    : LoadShiroIcon(ref shiroPassiveIcon, "Hud/shiro_passive");
                results.Add(new HudBuffInfo
                {
                    Key = "shiro_evo",
                    Kind = netDebuff ? HudBuffKind.Debuff : HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "ШИРО" : null,
                    Badge = badge,
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = $"Путь Проекции · Этап {stage}",
                    Description = desc,
                });
            }

            if (ShiroSwordOrbitModifier.Of(unit) is ShiroSwordOrbitModifier orbit)
            {
                var icon = LoadShiroIcon(ref shiroFIcon, "Hud/shiro_f");
                results.Add(new HudBuffInfo
                {
                    Key = "shiro_orbit",
                    Kind = HudBuffKind.Buff,
                    Icon = icon,
                    Glyph = icon == null ? "МЕЧИ" : null,
                    Badge = $"{orbit.Swords}/{orbit.MaxSwords}",
                    Remaining = orbit.Remaining,
                    Fraction = orbit.TotalDuration > 0f ? Mathf.Clamp01(orbit.Remaining / orbit.TotalDuration) : -1f,
                    CombatLevel = orbit.SwordLevel,
                    Title = "Орбита мечей Широ",
                    Description = includeTooltipText
                        ? $"Осталось мечей: {orbit.Swords} / {orbit.MaxSwords} (LVL {orbit.SwordLevel}). Автоматически перехватывают вражеские рывки и снаряды. Восстановление +1 меч каждые {orbit.RegenInterval:0} с ({orbit.RegenTimer:0.0} с)."
                        : null,
                });
            }
        }
    }
}
