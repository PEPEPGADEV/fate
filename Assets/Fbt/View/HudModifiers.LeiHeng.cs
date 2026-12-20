using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static Texture2D tigermarkIcon, innerStrengthIcon, preyIcon, savageAmmoIcon, shinIcon, overheatIcon;
        static bool tigermarkTried, innerStrengthTried, preyTried, savageAmmoTried, shinTried, overheatTried;

        static Texture2D LoadHudIcon(ref Texture2D slot, ref bool tried, string path)
        {
            if (slot != null) return slot;
            if (tried && ReferenceEquals(slot, null)) return null;
            tried = true;
            return slot = Resources.Load<Texture2D>(path);
        }

        static void CollectHeroSpecificModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer = null)
        {
            if (TryCollectVespaModifier(unit, m, results, includeTooltipText))
                return;
            if (TryCollectMetalBatModifier(unit, m, results, includeTooltipText))
                return;
            if (TryCollectBillyModifier(unit, m, results, includeTooltipText))
                return;
            if (TryCollectHeiModifier(unit, m, results, includeTooltipText))
                return;
            if (TryCollectBrunoModifier(unit, m, results, includeTooltipText))
                return;
            if (TryCollectRohanModifier(unit, m, results, includeTooltipText, viewer))
                return;

            switch (m)
            {
                case MangModifier mang when mang.Stacks > 0 && unit.Loadout == Loadouts.LeiHeng:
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
                            ? "Единственное кольцо света Манг на клинке Звезды Тяньтуй во время комбо G."
                            : null,
                    });
                    break;
                }
                case LeiHengShinModifier shin:
                {
                    var icon = LoadHudIcon(ref shinIcon, ref shinTried, "Hud/lei_heng_shin");
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-shin",
                        Kind = HudBuffKind.Parry,
                        Icon = icon,
                        Glyph = icon == null ? "SHIN" : null,
                        Badge = "SHIN",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Shin (心) - Tiantui Star [天退星]",
                        Description = includeTooltipText
                            ? $"−{shin.DamageReductionPercent:0.#}% получаемого урона, {shin.SkillLifestealPercent:0.#}% лечения от способностей; удары Q/W/E, контратака Capo IIII и прыжок R не прерываются оглушением (рывки сбиваются на зарядке, R — на подготовке)."
                            : null,
                    });
                    break;
                }
                case LeiHengOverheatModifier oh when oh.Stacks > 0:
                {
                    var icon = LoadHudIcon(ref overheatIcon, ref overheatTried, "Hud/lei_heng_overheat");
                    float rem = oh.ClearRemaining;
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-overheat",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "ЖАР" : null,
                        Badge = FormatTimes(oh.Stacks),
                        Remaining = rem,
                        Fraction = LeiHengTalents.OverheatOutOfCombatClearTime > 0.01f
                            ? Mathf.Clamp01(rem / LeiHengTalents.OverheatOutOfCombatClearTime)
                            : -1f,
                        Title = "Overheat",
                        Description = includeTooltipText
                            ? $"−{oh.Stacks * oh.OutgoingPenaltyPerStack:0}% наносимого урона (кроме Burn), +{oh.Stacks * oh.IncomingAmpPerStack:0}% получаемого урона. Снимается вне боя через {rem:0.0} с."
                            : null,
                    });
                    break;
                }
                case LeiHengInnerStrengthModifier inner when inner.Stacks > 0:
                {
                    var icon = LoadHudIcon(ref innerStrengthIcon, ref innerStrengthTried, "Hud/lei_heng_inner_strength");
                    var f = LeiHengF.Of(unit);
                    bool broken = unit.ArePassivesDisabled;
                    if (inner.IsExtremeStrength)
                    {
                        float str = inner.Stacks * inner.StrengthPerStack;
                        float ms = inner.Stacks * inner.MoveSpeedPerStack;
                        float mr = inner.Stacks * inner.MagicResistancePerStack * 100f;
                        float dash = inner.Stacks * LeiHengTalents.ExtremeStrengthDashSpeedPctPerStack;
                        results.Add(new HudBuffInfo
                        {
                            Key = "lei-heng-inner-strength",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "極力" : null,
                            Badge = FormatTimes(inner.Stacks),
                            Remaining = 0f,
                            Fraction = -1f,
                            Title = "Extreme Strength [極力]",
                            Description = !includeTooltipText ? null
                                : broken
                                    ? $"Отключено эффектом Break: бонусы не действуют ({inner.Stacks} стак.: +{str:0.#} силы, +{ms:0} скорости бега, +{mr:0.#}% маг. защиты, +{dash:0.#}% скорости рывков)."
                                    : $"+{str:0.#} силы, +{ms:0} скорости бега, +{mr:0.#}% маг. защиты, +{dash:0.#}% скорости рывков (не уменьшается). " +
                                      $"Вне боя {LeiHengTalents.OutOfCombatRegenDelay:0.#} с — регенерация {LeiHengTalents.OutOfCombatRegenPctPerSec:0.#}% HP/с.",
                        });
                    }
                    else
                    {
                        int earned = f != null ? f.EarnedStacks : 0;
                        int missingHp = f != null ? f.MissingHpStacks(unit) : 0;
                        bool decaying = earned > 0 && f != null && f.InnerStrengthOutOfCombatTime > 0f;
                        float rem = decaying ? f.InnerStrengthDecayRemaining : 0f;
                        float frac = decaying ? Mathf.Clamp01(rem / f.InnerStrengthOutOfCombatTime) : -1f;
                        results.Add(new HudBuffInfo
                        {
                            Key = "lei-heng-inner-strength",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "底力" : null,
                            Badge = FormatTimes(inner.Stacks),
                            Remaining = rem,
                            Fraction = frac,
                            Title = "Inner Strength [底力]",
                            Description = !includeTooltipText ? null
                                : (broken
                                    ? $"Отключено эффектом Break: бонусы не действуют ({inner.Stacks} стак.: {earned} от ударов, {missingHp} от HP)."
                                    : $"+{inner.Stacks * inner.StrengthPerStack:0.#} силы и +{inner.Stacks * inner.MoveSpeedPerStack:0} к скорости бега ({inner.Stacks} стак.: {earned} от ударов, {missingHp} от HP).")
                                  + (decaying ? $" Сброс накопленных стаков без боя через {rem:0.0} с." : ""),
                        });
                    }
                    break;
                }
                case LeiHengBurnModifier burn when burn.Stacks > 0:
                {
                    var icon = AbilityVisual.LeiHengBurnIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-burn",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "BURN" : null,
                        Badge = FormatTimes(burn.Stacks),
                        Remaining = burn.Remaining,
                        Fraction = burn.TotalDuration > 0.01f ? Mathf.Clamp01(burn.Remaining / burn.TotalDuration) : -1f,
                        Title = "Burn",
                        Description = includeTooltipText
                            ? $"Периодический маг. урон: {burn.Stacks * burn.DpsPerStack:0}/с ({burn.Stacks} стак.)."
                              + (burn.PowderChokeActive
                                  ? $" Powder Choke: −{LeiHengTalents.PowderChokeMoveSlowPct:0}% скорости бега, −{LeiHengTalents.PowderChokeHealReductionPct:0}% лечения."
                                  : "")
                            : null,
                    });
                    break;
                }
                case LeiHengPreyModifier prey:
                {
                    var icon = LoadHudIcon(ref preyIcon, ref preyTried, "Hud/lei_heng_prey");
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-prey",
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "PREY" : null,
                        Badge = "LVL +1",
                        Remaining = prey.Remaining,
                        Fraction = prey.TotalDuration > 0.01f ? Mathf.Clamp01(prey.Remaining / prey.TotalDuration) : -1f,
                        Title = "Prey",
                        Description = includeTooltipText
                            ? "Метка Chachihu: при столкновении скиллов уровни Лэй Хэна против этой цели выше на +1."
                              + (prey.Undispellable ? " Не снимается развеиванием; цель видна сквозь туман войны." : " Снимается развеиванием.")
                              + (prey.MasterTrapRemaining > 0f ? $" Мастер не может сбежать из боя ещё {prey.MasterTrapRemaining:0.0} с." : "")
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
            }
        }

        static void CollectLeiHengAmmoBuff(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            var d = LeiHengD.Of(unit);
            if (d == null) return;
            bool hasTiantuiStar = LeiHengTalents.HasTiantuiStar(unit);
            if (d.Ammo <= 0)
            {
                if (hasTiantuiStar)
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "lei-heng-empty-lvl",
                        Kind = HudBuffKind.Debuff,
                        Glyph = "ПУСТО",
                        Badge = "LVL -1",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Tiantui Star · Без патронов",
                        Description = includeTooltipText
                            ? "Барабан пуст: уровни атак Лэй Хэна снижены на −1 до перезарядки (не влияет на уровни защит)."
                            : null,
                    });
                }
                return;
            }
            bool savage = d.LoadedKind == LeiHengAmmoKind.Savage;
            float dashPct = savage ? d.SavageDashSpeedBonusPct : d.DashSpeedBonusPct;
            var icon = savage
                ? LoadHudIcon(ref savageAmmoIcon, ref savageAmmoTried, "Hud/lei_heng_savage_ammo")
                : LoadHudIcon(ref tigermarkIcon, ref tigermarkTried, "Hud/lei_heng_tigermark");
            string rSpendNote = hasTiantuiStar ? "R также тратит 1 патрон" : "R тратит все оставшиеся";
            results.Add(new HudBuffInfo
            {
                Key = savage ? "lei-heng-savage-rounds" : "lei-heng-tigermark-rounds",
                Kind = savage ? HudBuffKind.Ready : HudBuffKind.Buff,
                Icon = icon,
                Glyph = icon == null ? "ПАТР" : null,
                Badge = FormatStackRatio(d.Ammo, d.EffectiveMaxAmmo(unit)),
                Remaining = 0f,
                Fraction = -1f,
                Title = savage ? "Savage Tigermark Round" : "Tigermark Round",
                Description = includeTooltipText
                    ? (savage
                        ? $"Усиленные патроны Savage Tigermark ({d.Ammo}/{d.EffectiveMaxAmmo(unit)}): рывки и прыжок R быстрее на +{dashPct:0}%, умения тратят по 1 патрону за удар и накладывают ×2 Burn ({rSpendNote})."
                        : $"Патроны Тигра ({d.Ammo}/{d.EffectiveMaxAmmo(unit)}): рывки и прыжок R быстрее на +{dashPct:0}%, умения тратят по 1 патрону за удар и накладывают Burn ({rSpendNote}).")
                      + (hasTiantuiStar ? $" Tiantui Star: пока есть патроны, уровни атак Лэй Хэна +{LeiHengTalents.LoadedLevelBonus} (не влияет на уровни защит)." : "")
                    : null,
            });
        }
    }
}
