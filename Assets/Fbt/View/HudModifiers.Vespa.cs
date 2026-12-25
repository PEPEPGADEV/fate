using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static HudBuffInfo MakeLightningFastBuff(Unit unit, int stacks, int maxStacks, int minTrigger, float remaining, float totalDuration, bool includeTooltipText)
        {
            int lvl = VespaF.Of(unit) is VespaF f ? f.EffectiveCombatLevel(unit) : Simulation.BoostCombatLevel(unit, 1);
            return new HudBuffInfo
            {
                Key = "vespa-lightning-fast",
                Kind = stacks >= minTrigger ? HudBuffKind.Ready : HudBuffKind.Buff,
                Icon = AbilityVisual.VespaLightningFastIcon,
                Glyph = AbilityVisual.VespaLightningFastIcon == null ? "МОЛН" : null,
                Badge = FormatStackRatio(stacks, maxStacks),
                Remaining = remaining,
                Fraction = totalDuration > 0f ? Mathf.Clamp01(remaining / totalDuration) : -1f,
                Title = "Lightning Fast",
                Description = !includeTooltipText ? null
                    : stacks >= minTrigger
                        ? $"Стаки: {stacks}/{maxStacks}. Подойди к врагу (≤ 175), чтобы выполнить серию из {stacks} сквозных проходов LVL {lvl}."
                        : $"Скорость бега 1500 (не снижается). Стаки: {stacks}/{maxStacks} (+1 за каждые 400 дистанции; при {minTrigger}+ активируется серия проходов LVL {lvl}).",
            };
        }

        static HudBuffInfo MakeYellowHarpoonBuff(int stacks, int maxStacks, float remaining, float totalDuration, bool includeTooltipText) => new HudBuffInfo
        {
            Key = "vespa-yellow-harpoon",
            Kind = stacks >= maxStacks ? HudBuffKind.Ready : HudBuffKind.Buff,
            Icon = AbilityVisual.VespaYellowHarpoonIcon,
            Glyph = AbilityVisual.VespaYellowHarpoonIcon == null ? "ГАРП" : null,
            Badge = FormatStackRatio(stacks, maxStacks),
            Remaining = remaining,
            Fraction = totalDuration > 0f ? Mathf.Clamp01(remaining / totalDuration) : -1f,
            Title = "The Yellow Harpoon",
            Description = !includeTooltipText ? null
                : stacks >= maxStacks
                    ? $"Максимум стаков ({stacks}/{maxStacks}): навык E заменён на Yellow Apic Stinger."
                    : $"Стаки: {stacks}/{maxStacks}. При {maxStacks} стаках Flashburst Blade заменяется на Yellow Apic Stinger.",
        };

        static void AddVespaFPhaseBuff(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            if (unit == null || !(VespaF.Of(unit) is VespaF vf) || !vf.HasFreePathing(unit))
                return;
            var icon = AbilityVisual.VespaLightningFastIcon;
            results.Add(new HudBuffInfo
            {
                Key = "vespa-f-phase",
                Kind = HudBuffKind.Ready,
                Icon = icon,
                Glyph = icon == null ? "ФАЗА" : null,
                Badge = "ФАЗА",
                Remaining = vf.BuffRemaining,
                Fraction = vf.BuffDuration > 0f ? Mathf.Clamp01(vf.BuffRemaining / vf.BuffDuration) : -1f,
                Title = "Сквозной бег",
                Description = !includeTooltipText ? null
                    : "Maximize speed: во время Lightning Fast Веспа свободно пробегает сквозь стены, здания и возвышенности.",
            });
        }

        static int lastShinBarrierVal = -1;
        static string lastShinBarrierBadge;

        static string FormatShinBarrier(int val)
        {
            if (val == lastShinBarrierVal) return lastShinBarrierBadge;
            lastShinBarrierVal = val;
            return lastShinBarrierBadge = $"ЩИТ {val}";
        }

        static bool TryCollectVespaModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText)
        {
            switch (m)
            {
                case ShinModifier shin:
                {
                    var d = VespaD.Of(unit);
                    bool broken = unit.ArePassivesDisabled;
                    float vFrac = d != null && d.ShinMax > 0f ? Mathf.Clamp01(d.ShinCharge / d.ShinMax) : -1f;
                    int barrierVal = Mathf.CeilToInt(shin.Barrier);
                    string desc = null;
                    if (includeTooltipText)
                    {
                        bool hwando = VespaTalents.HasHwando(unit);
                        if (broken)
                        {
                            string stats = $"защита +{shin.DamageReductionPercent:0}%, скорость бега +{shin.MoveSpeedFlatBonus:0}"
                                + (shin.ShieldLevelBonus > 0 ? $", щиты +{shin.ShieldLevelBonus} LVL" : "")
                                + (hwando ? $", лечение {(d != null ? d.HwandoShinLifestealPercent : VespaTalents.HwandoShinLifestealPercent):0}% от урона" : "")
                                + (barrierVal > 0 ? $", барьер {barrierVal}/{Mathf.CeilToInt(shin.BarrierMax)}" : "");
                            desc = $"Отключено эффектом Break: бонусы не действуют ({stats}).";
                        }
                        else
                        {
                            desc = $"Защита +{shin.DamageReductionPercent:0}%, скорость бега +{shin.MoveSpeedFlatBonus:0}"
                                + (shin.ShieldLevelBonus > 0 ? $", щиты +{shin.ShieldLevelBonus} LVL" : "")
                                + (hwando ? $", лечение {(d != null ? d.HwandoShinLifestealPercent : VespaTalents.HwandoShinLifestealPercent):0}% от урона" : "")
                                + ", активен 1 стак Манг."
                                + (barrierVal > 0 ? $" Активный барьер: {barrierVal} / {Mathf.CeilToInt(shin.BarrierMax)}." : "")
                                + $" Расходуется при попаданиях (-{(d != null ? d.ShinHitDrain : 50f):0}) и получении урона (1:1); при истощении переходит во 2-й Манг.";
                        }
                    }
                    results.Add(new HudBuffInfo
                    {
                        Key = "vespa-shin",
                        Kind = HudBuffKind.Parry,
                        Icon = AbilityVisual.VespaShinIcon,
                        Glyph = AbilityVisual.VespaShinIcon == null ? "SHIN" : null,
                        Badge = barrierVal > 0 && !broken ? FormatShinBarrier(barrierVal) : "SHIN",
                        Remaining = 0f,
                        Fraction = vFrac,
                        Title = "Shin (心)",
                        Description = desc,
                    });
                    return true;
                }
                case MangModifier mang when mang.Stacks > 0 && unit.Loadout != Loadouts.LeiHeng:
                {
                    bool broken = unit.ArePassivesDisabled;
                    int agiBonus = Mathf.RoundToInt(mang.AgilityBonusAmount);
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
                        Description = !includeTooltipText ? null
                            : (broken
                                ? $"Отключено эффектом Break: бонусы не действуют ({mang.Stacks} стак.: +{mang.Stacks} LVL к атакам способностей"
                                  + (agiBonus > 0 ? $", +{agiBonus} к ловкости" : "")
                                  + ")."
                                : $"Кольца света на активном оружии: {mang.Stacks} стак(а). Даёт +{mang.Stacks} LVL к атакам способностей (не к щитам и не к предметам)"
                                  + (agiBonus > 0 ? $" и +{agiBonus} к ловкости." : "."))
                              + (decaying ? $" Без боя через {rem:0.0} с 2-й стак сменится полным Shin ({d.ShinMax:0})." : ""),
                    });
                    return true;
                }
                default:
                    return false;
            }
        }

        static HudBuffInfo MakeVespaTremorDebuff(TremorModifier tremor, bool includeTooltipText) =>
            MakeVespaTremorDebuff(null, tremor, includeTooltipText);

        static HudBuffInfo MakeVespaTremorDebuff(Simulation sim, TremorModifier tremor, bool includeTooltipText)
        {
            int capped = Mathf.Min(tremor.Stacks, tremor.MaxStacks);
            float burstStun = capped * tremor.StunPerStack;
            bool hemorrhage = tremor.Flavors.HasFlag(TremorFlavor.Hemorrhage) || VespaTalents.HasBeesting(tremor.Caster);
            bool reverb = tremor.Flavors.HasFlag(TremorFlavor.Reverb) || VespaTalents.HasWaspsting(tremor.Caster);
            bool scorch = tremor.Flavors.HasFlag(TremorFlavor.Scorch) || LeiHengTalents.HasTiantuiStarsBlade(tremor.Caster);
            int activeFlavors = (hemorrhage ? 1 : 0) + (reverb ? 1 : 0) + (scorch ? 1 : 0);

            var icon = AbilityVisual.VespaTremorIconFor(tremor);
            var vespaSource = VespaD.Of(tremor.Caster) != null ? tremor.Caster
                : (sim != null && tremor.HemorrhageSourceId >= 0 ? sim.GetUnit(tremor.HemorrhageSourceId) : null)
                ?? (sim != null && tremor.ReverbSourceId >= 0 ? sim.GetUnit(tremor.ReverbSourceId) : null);
            var passive = VespaD.Of(vespaSource);
            float bleedRatio = passive != null ? passive.BleedTremorBurstRatio : VespaD.DefaultBleedTremorBurstRatio;
            int bonusBleed = hemorrhage ? (int)System.MathF.Floor(capped * bleedRatio + 1e-4f) : 0;
            float ampPct = tremor.IncomingDamageAmpPercent;
            float statDrop = reverb ? capped * (passive != null ? passive.WaspstingStatReductionPerStack : VespaTalents.WaspstingStatReductionPerStack) : 0f;
            float statDur = passive != null ? passive.WaspstingStatDebuffDuration : VespaTalents.WaspstingStatDebuffDuration;
            var scorchSource = (sim != null && tremor.ScorchSourceId >= 0 ? sim.GetUnit(tremor.ScorchSourceId) : null)
                ?? (LeiHengD.Of(tremor.Caster) != null ? tremor.Caster : null)
                ?? BurnModifier.Of(tremor.Parent)?.Caster;
            float scorchPerBurn = LeiHengD.Of(scorchSource)?.ScorchDamagePerBurn ?? 18f;
            int targetBurn = BurnModifier.Of(tremor.Parent)?.Stacks ?? 0;
            float scorchBurstDmg = targetBurn * scorchPerBurn;
            string stunCapNote = burstStun > 1.801f && (scorch || LeiHengD.Of(scorchSource) != null)
                ? " (макс. 1.8 с при взрыве Лэй Хэном)"
                : "";

            string title = activeFlavors >= 2 ? "Amplitude Entanglement"
                : scorch ? "Tremor - Scorch"
                : reverb ? "Tremor - Reverb"
                : hemorrhage ? "Tremor - Hemorrhage"
                : "Тремор";
            string desc = null;
            if (includeTooltipText)
            {
                if (activeFlavors >= 2)
                {
                    var names = new List<string>(3);
                    if (hemorrhage) names.Add("Tremor - Hemorrhage");
                    if (reverb) names.Add("Tremor - Reverb");
                    if (scorch) names.Add("Tremor - Scorch");

                    var effects = new List<string>(4) { $"оглушает на {burstStun:0.0} с{stunCapNote}" };
                    if (hemorrhage) effects.Add($"накладывает +{bonusBleed} Кровотечения");
                    if (reverb) effects.Add($"снижает все статы на −{statDrop:0.#} на {statDur:0.#} с");
                    if (scorch)
                    {
                        string scorchEffect = targetBurn > 0
                            ? $"наносит {scorchBurstDmg:0} маг. урона ({scorchPerBurn:0} × {targetBurn} Burn) и +{LeiHengTalents.ScorchBonusBurnStacks} Burn"
                            : $"наносит {scorchPerBurn:0} маг. урона за стак Burn и +{LeiHengTalents.ScorchBonusBurnStacks} Burn";
                        effects.Add(scorchEffect);
                    }

                    desc = $"Совмещение {string.Join(" + ", names)}. Стаки: {tremor.Stacks}/{tremor.MaxStacks}."
                        + (reverb && ampPct > 0f ? $" Получаемый урон увеличен на +{ampPct:0.#}%." : "")
                        + $" При Tremor Burst: {string.Join(", ", effects)}.";
                }
                else if (scorch)
                {
                    string scorchDmgNote = targetBurn > 0
                        ? $"доп. {scorchBurstDmg:0} маг. урона ({scorchPerBurn:0} × {targetBurn} Burn)"
                        : $"доп. {scorchPerBurn:0} маг. урона за каждый стак Burn на цели";
                    desc = $"Стаки: {tremor.Stacks}/{tremor.MaxStacks}. При Tremor Burst поглощается, оглушает цель на {burstStun:0.0} с ({tremor.StunPerStack:0.##} с за стак){stunCapNote}, наносит {scorchDmgNote} и накладывает +{LeiHengTalents.ScorchBonusBurnStacks} Burn.";
                }
                else if (reverb)
                    desc = $"Стаки: {tremor.Stacks}/{tremor.MaxStacks}. Увеличивает получаемый целью урон на +{ampPct:0.#}%. При Tremor Burst оглушает цель на {burstStun:0.0} с{stunCapNote} и снижает все атрибуты (СИЛ/ЛОВ/ИНТ) на −{statDrop:0.#} на {statDur:0.#} с.";
                else if (hemorrhage)
                    desc = $"Стаки: {tremor.Stacks}/{tremor.MaxStacks}. При Tremor Burst поглощается, оглушает цель на {burstStun:0.0} с ({tremor.StunPerStack:0.##} с за стак){stunCapNote} и дополнительно накладывает +{bonusBleed} Кровотечения ({Mathf.RoundToInt(bleedRatio * 100f)}% взорванного Тремора).";
                else
                    desc = $"Стаки: {tremor.Stacks}/{tremor.MaxStacks}. Сам по себе не действует; при Tremor Burst поглощается и оглушает цель на {burstStun:0.0} с ({tremor.StunPerStack:0.##} с за стак){stunCapNote}.";
            }

            return new HudBuffInfo
            {
                Key = "vespa-tremor",
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "ТРЕМ" : null,
                Badge = FormatTimes(tremor.Stacks),
                Remaining = tremor.Remaining,
                Fraction = tremor.TotalDuration > 0f ? Mathf.Clamp01(tremor.Remaining / tremor.TotalDuration) : -1f,
                Title = title,
                Description = desc,
            };
        }

        static HudBuffInfo MakeVespaReverbDebuff(TremorReverbDebuffModifier reverb, int instanceIndex, bool includeTooltipText)
        {
            int drop = Mathf.RoundToInt(reverb.StatReduction);
            var icon = AbilityVisual.VespaTremorReverbIcon;
            return new HudBuffInfo
            {
                Key = FormatReverbDebuffKey(instanceIndex),
                Kind = HudBuffKind.Debuff,
                Icon = icon,
                Glyph = icon == null ? "РЕВ" : null,
                Badge = FormatMinus(drop),
                Remaining = reverb.Remaining,
                Fraction = reverb.TotalDuration > 0f ? Mathf.Clamp01(reverb.Remaining / reverb.TotalDuration) : -1f,
                Title = "Tremor - Reverb (ослабление)",
                Description = !includeTooltipText ? null
                    : $"Снижает Силу, Ловкость и Интеллект на −{reverb.StatReduction:0.#} ({reverb.Stacks} взорванных стаков × {reverb.StatReductionPerStack:0.#}). Повторный взрыв обновляет длительность и сохраняет наибольшее ослабление.",
            };
        }

        static HudBuffInfo MakeVespaBleedDebuff(VespaBleedModifier bleed, bool includeTooltipText)
        {
            float stat = bleed.ScaleWithStrength ? (bleed.Caster?.Strength ?? 0f) : (bleed.Caster?.Agility ?? 0f);
            string statTag = bleed.ScaleWithStrength ? "СИЛ" : "ЛОВ";
            int procDmg = Mathf.RoundToInt(stat * bleed.AgiMultiplier * bleed.Stacks);
            return new HudBuffInfo
            {
                Key = "vespa-bleed",
                Kind = HudBuffKind.Debuff,
                Icon = AbilityVisual.VespaBleedIcon,
                Glyph = AbilityVisual.VespaBleedIcon == null ? "КРОВЬ" : null,
                Badge = FormatTimes(bleed.Stacks),
                Remaining = bleed.Remaining,
                Fraction = bleed.TotalDuration > 0f ? Mathf.Clamp01(bleed.Remaining / bleed.TotalDuration) : -1f,
                Title = "Кровотечение",
                Description = !includeTooltipText ? null
                    : $"Стаки: {bleed.Stacks}/{bleed.MaxStacks}. Каждый нажатый навык наносит {bleed.AgiMultiplier:0.###} × {statTag} × стаки ({procDmg} маг. урона до резиста) и снижает счётчик на {bleed.StackDecay}.",
            };
        }
    }
}
