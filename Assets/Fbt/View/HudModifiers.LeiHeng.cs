using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static Texture2D burnIcon, preyIcon, savageAmmoIcon;

        static Texture2D LoadHudIcon(ref Texture2D slot, string path) =>
            slot != null ? slot : (slot = Resources.Load<Texture2D>(path));

        static void CollectHeroSpecificModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case ShinModifier shin:
                {
                    if (unit.Loadout == Loadouts.LeiHeng)
                    {
                        var lhd = LeiHengD.Of(unit);
                        float frac = lhd != null && lhd.InnerStrengthMax > 0f
                            ? Mathf.Clamp01(lhd.InnerStrength / lhd.InnerStrengthMax)
                            : -1f;
                        results.Add(new HudBuffInfo
                        {
                            Key = "lei-heng-shin",
                            Kind = HudBuffKind.Parry,
                            Icon = AbilityVisual.VespaShinIcon,
                            Glyph = AbilityVisual.VespaShinIcon == null ? "SHIN" : null,
                            Badge = "SHIN",
                            Remaining = 0f,
                            Fraction = frac,
                            Title = "Shin (心) · Внутренняя сила",
                            Description = includeTooltipText
                                ? $"Снижение входящего урона +{shin.DamageReductionPercent:0}%, скорость передвижения +{shin.MoveSpeedFlatBonus:0}. Перезарядка D заряжает багровые патроны Savage Tigermark."
                                : null,
                        });
                        break;
                    }
                    var d = VespaD.Of(unit);
                    float vFrac = d != null && d.ShinMax > 0f ? Mathf.Clamp01(d.ShinCharge / d.ShinMax) : -1f;
                    int barrierVal = Mathf.CeilToInt(shin.Barrier);
                    bool hwando = VespaTalents.HasHwando(unit);
                    results.Add(new HudBuffInfo
                    {
                        Key = "vespa-shin",
                        Kind = HudBuffKind.Parry,
                        Icon = AbilityVisual.VespaShinIcon,
                        Glyph = AbilityVisual.VespaShinIcon == null ? "SHIN" : null,
                        Badge = barrierVal > 0 ? $"ЩИТ {barrierVal}" : "SHIN",
                        Remaining = 0f,
                        Fraction = vFrac,
                        Title = "Shin (心)",
                        Description = includeTooltipText
                            ? $"Защита +{shin.DamageReductionPercent:0}%, скорость бега +{shin.MoveSpeedFlatBonus:0}"
                              + (shin.ShieldLevelBonus > 0 ? $", щиты +{shin.ShieldLevelBonus} LVL" : "")
                              + (hwando ? $", лечение {(d != null ? d.HwandoShinLifestealPercent : VespaTalents.HwandoShinLifestealPercent):0}% от урона" : "")
                              + ", активен 1 стак Манг."
                              + (barrierVal > 0 ? $" Активный барьер: {barrierVal} / {Mathf.CeilToInt(shin.BarrierMax)}." : "")
                              + $" Расходуется при попаданиях (-{(d != null ? d.ShinHitDrain : 50f):0}) и получении урона (1:1); при истощении переходит во 2-й Манг."
                            : null,
                    });
                    break;
                }
                case MangModifier mang when mang.Stacks > 0:
                {
                    if (unit.Loadout == Loadouts.LeiHeng)
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "lei-heng-mang",
                            Kind = HudBuffKind.Parry,
                            Icon = AbilityVisual.VespaMangIcon,
                            Glyph = AbilityVisual.VespaMangIcon == null ? "МАНГ" : null,
                            Badge = "×1",
                            Remaining = 0f,
                            Fraction = -1f,
                            Title = "Манг (望)",
                            Description = includeTooltipText
                                ? "Единственное кольцо света Манг на клинке Звезды Тяньтуй во время комбо G (+1 LVL к ударам)."
                                : null,
                        });
                        break;
                    }
                    int agiBonus = Mathf.RoundToInt(mang.AgilityBonus);
                    var d = VespaD.Of(unit);
                    bool decaying = mang.Stacks >= 2 && d != null && d.ShinPhase == VespaShinPhase.DualMang;
                    float rem = decaying ? d.DualMangDecayRemaining : 0f;
                    float frac = decaying && d.DualMangOutOfCombatTime > 0f ? Mathf.Clamp01(rem / d.DualMangOutOfCombatTime) : -1f;
                    results.Add(new HudBuffInfo
                    {
                        Key = "vespa-mang",
                        Kind = HudBuffKind.Parry,
                        Icon = AbilityVisual.VespaMangIcon,
                        Glyph = AbilityVisual.VespaMangIcon == null ? "МАНГ" : null,
                        Badge = FormatTimes(mang.Stacks),
                        Remaining = rem,
                        Fraction = frac,
                        Title = "Манг (望)",
                        Description = includeTooltipText
                            ? $"Кольца света на активном оружии: {mang.Stacks} стак(а). Даёт +{mang.Stacks} LVL к атакам способностей Веспы (не к щитам)"
                              + (agiBonus > 0 ? $" и +{agiBonus} к ловкости." : ".")
                              + (decaying ? $" Без боя через {rem:0.0} с 2-й стак сменится полным Shin ({d.ShinMax:0})." : "")
                            : null,
                    });
                    break;
                }
                case LeiHengBurnModifier burn when burn.Stacks > 0:
                {
                    var icon = LoadHudIcon(ref burnIcon, "Hud/lei_heng_burn");
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-burn",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "ОЖОГ" : null,
                        Badge = FormatTimes(burn.Stacks),
                        Remaining = burn.Remaining,
                        Fraction = burn.TotalDuration > 0.01f ? Mathf.Clamp01(burn.Remaining / burn.TotalDuration) : -1f,
                        Title = "Ожог [火]",
                        Description = includeTooltipText
                            ? $"Наносит {burn.Stacks * burn.DpsPerStack:0} маг. урона/с ({burn.Stacks} стак.). При Tremor - Scorch стаки Ожога детонируют взрывом."
                            : null,
                    });
                    break;
                }
                case LeiHengPreyModifier prey:
                {
                    var icon = LoadHudIcon(ref preyIcon, "Hud/lei_heng_prey");
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-prey",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "ДОБЫЧА" : null,
                        Badge = $"+{prey.DamageAmpPercent:0}%",
                        Remaining = prey.Remaining,
                        Fraction = prey.TotalDuration > 0.01f ? Mathf.Clamp01(prey.Remaining / prey.TotalDuration) : -1f,
                        Title = "Добыча [Prey]",
                        Description = includeTooltipText
                            ? $"Не развеивается, раскрывает цель и увеличивает входящий урон на +{prey.DamageAmpPercent:0}%. Выстрелы с патроном пробивают 35% взрывного урона + Ожог сквозь блок."
                            : null,
                    });
                    break;
                }
                case LeiHengOverdriveModifier overdrive:
                {
                    var icon = LoadHudIcon(ref savageAmmoIcon, "Hud/lei_heng_savage_ammo");
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-overdrive",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "ЧАЧИХУ" : null,
                        Badge = $"+{overdrive.BonusMoveSpeed:0}",
                        Remaining = overdrive.Remaining,
                        Fraction = overdrive.TotalDuration > 0.01f ? Mathf.Clamp01(overdrive.Remaining / overdrive.TotalDuration) : -1f,
                        Title = "Неукротимый дух: Чачиху",
                        Description = includeTooltipText
                            ? $"Скорость передвижения +{overdrive.BonusMoveSpeed:0}, перезарядка заряжает Savage Tigermark, а атаки с патроном наносят 35% чип-урона сквозь блок."
                            : null,
                    });
                    break;
                }
                case LeiHengSlowModifier slow:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-slow",
                        Kind = HudBuffKind.Debuff,
                        Glyph = "ЗАМЕДЛ",
                        Badge = FormatMinusPct(Mathf.RoundToInt(slow.SlowPercent)),
                        Remaining = slow.Remaining,
                        Fraction = slow.TotalDuration > 0.01f ? Mathf.Clamp01(slow.Remaining / slow.TotalDuration) : -1f,
                        Title = "Пороховая контузия",
                        Description = includeTooltipText
                            ? $"Скорость передвижения снижена на {slow.SlowPercent:0}%."
                            : null,
                    });
                    break;
                }
                case LeiHengMrShredModifier mrShred:
                {
                    int pct = Mathf.RoundToInt(mrShred.ShredAmount * 100f);
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-mr-shred",
                        Kind = HudBuffKind.Debuff,
                        Icon = LoadHudIcon(ref burnIcon, "Hud/lei_heng_burn"),
                        Badge = FormatMinusPct(pct),
                        Remaining = mrShred.Remaining,
                        Fraction = mrShred.TotalDuration > 0.01f ? Mathf.Clamp01(mrShred.Remaining / mrShred.TotalDuration) : -1f,
                        Title = "Прожигание брони [Savage]",
                        Description = includeTooltipText
                            ? $"Магическое сопротивление снижено на {pct}%."
                            : null,
                    });
                    break;
                }
            }
        }

        static void CollectLeiHengAmmoBuff(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            var d = LeiHengD.Of(unit);
            if (d == null || d.Ammo <= 0) return;
            bool savage = d.LoadedKind == LeiHengAmmoKind.Savage;
            var icon = savage
                ? LoadHudIcon(ref savageAmmoIcon, "Hud/lei_heng_savage_ammo")
                : Resources.Load<Texture2D>("Hud/lei_heng_d");
            results.Add(new HudBuffInfo
            {
                Key = savage ? "lei-heng-savage-rounds" : "lei-heng-tigermark-rounds",
                Kind = savage ? HudBuffKind.Ready : HudBuffKind.Buff,
                Icon = icon,
                Glyph = icon == null ? "ПАТР" : null,
                Badge = FormatStackRatio(d.Ammo, d.EffectiveMaxAmmo(unit)),
                Remaining = 0f,
                Fraction = -1f,
                Title = savage ? "Savage Tigermark Rounds" : "Tigermark Rounds",
                Description = includeTooltipText
                    ? (savage
                        ? $"Багровые патроны ({d.Ammo}/{d.EffectiveMaxAmmo(unit)}): максимальный взрывной урон [爆], увеличенный Ожог, снижение маг. защиты на Q2 и детонация Tremor - Scorch!"
                        : $"Золотые патроны ({d.Ammo}/{d.EffectiveMaxAmmo(unit)}): способности Q/E/R/T тратят по 1 патрону для реактивного взрыва [爆] и наложения Ожога.")
                    : null,
            });
        }
    }
}
