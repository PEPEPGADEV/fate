using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public enum HudBuffKind : byte
    {
        Buff,
        Shield,
        Parry,
        Ready,
        Cooldown,
        Debuff,
    }

    public struct HudBuffInfo
    {
        public string Key;
        public HudBuffKind Kind;
        public Texture2D Icon;
        public string Glyph;
        public string Badge;
        public float Remaining;
        public float Fraction;
        public int CombatLevel;
        public string Title;
        public string Description;
    }

    /// <summary>
    /// Maps active <see cref="Unit"/> modifiers, stances, and enemy target marks to HUD buff/debuff descriptors
    /// so HUD widgets stay completely hero-agnostic.
    /// </summary>
    public static partial class HudModifiers
    {
        static readonly string[] DefenseKeys = BuildIndexedKeys("defense-", -1, 16);
        static readonly string[] ToggleKeys = BuildIndexedKeys("toggle-", 0, 16);
        static readonly string[] LvlBadges = { "ЩИТ", "LVL 1", "LVL 2", "LVL 3", "LVL 4", "LVL 5", "LVL 6" };
        static readonly string[] PlusBadges = BuildPlusBadges(256);
        static readonly string[] MinusPctBadges = BuildMinusPctBadges(101);
        static readonly string[] TimesBadges = BuildTimesBadges(64);
        static readonly string[,] StackRatioBadges = BuildStackRatioBadges(11, 11);
        static readonly string[] ReactionKeys = BuildReactionKeys();
        static readonly Dictionary<int, string> SlashSlowKeys = new Dictionary<int, string>(16);
        static readonly Dictionary<(int, int), string> MarkKeys = new Dictionary<(int, int), string>(32);
        static readonly Dictionary<string, string> MarkTitles = new Dictionary<string, string>(16);

        static string[] BuildIndexedKeys(string prefix, int start, int maxExclusive)
        {
            var arr = new string[maxExclusive - start];
            for (int i = 0; i < arr.Length; i++) arr[i] = prefix + (start + i);
            return arr;
        }

        static string[] BuildPlusBadges(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = "+" + i;
            return arr;
        }

        static string[] BuildMinusPctBadges(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = "-" + i + "%";
            return arr;
        }

        static string[] BuildTimesBadges(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = "×" + i;
            return arr;
        }

        static string[,] BuildStackRatioBadges(int maxCurExclusive, int maxDenomExclusive)
        {
            var arr = new string[maxCurExclusive, maxDenomExclusive];
            for (int c = 0; c < maxCurExclusive; c++)
                for (int d = 0; d < maxDenomExclusive; d++)
                    arr[c, d] = $"{c}/{d}";
            return arr;
        }

        static string[] BuildReactionKeys()
        {
            int count = (int)ItemCatalog.MaxItemId + 1;
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = "reaction-" + (ItemId)i;
            return arr;
        }

        static string FormatDefenseKey(int src)
        {
            int idx = src + 1;
            return (uint)idx < (uint)DefenseKeys.Length ? DefenseKeys[idx] : $"defense-{src}";
        }

        static string FormatToggleKey(int slot) =>
            (uint)slot < (uint)ToggleKeys.Length ? ToggleKeys[slot] : $"toggle-{slot}";

        static string FormatLvlBadge(int lvl) =>
            lvl <= 0 ? "ЩИТ" : (uint)lvl < (uint)LvlBadges.Length ? LvlBadges[lvl] : $"LVL {lvl}";

        static string FormatPlus(int val) =>
            (uint)val < (uint)PlusBadges.Length ? PlusBadges[val] : $"+{val}";

        static string FormatMinusPct(int pct) =>
            (uint)pct < (uint)MinusPctBadges.Length ? MinusPctBadges[pct] : $"-{pct}%";

        static string FormatTimes(int count) =>
            (uint)count < (uint)TimesBadges.Length ? TimesBadges[count] : $"×{count}";

        static string FormatStackRatio(int cur, int max) =>
            cur >= 0 && cur < StackRatioBadges.GetLength(0) && max >= 0 && max < StackRatioBadges.GetLength(1)
                ? StackRatioBadges[cur, max]
                : $"{cur}/{max}";

        static string FormatReactionKey(ItemId id)
        {
            int idx = (int)id;
            return (uint)idx < (uint)ReactionKeys.Length ? ReactionKeys[idx] : "reaction-" + id;
        }

        static string FormatSlashSlowKey(int castId)
        {
            if (SlashSlowKeys.TryGetValue(castId, out var key)) return key;
            if (SlashSlowKeys.Count >= 64) SlashSlowKeys.Clear();
            return SlashSlowKeys[castId] = $"slash-slow-{castId}";
        }

        static string FormatMarkKey(int otherId, int abilityIdx)
        {
            var pair = (otherId, abilityIdx);
            if (MarkKeys.TryGetValue(pair, out var key)) return key;
            if (MarkKeys.Count >= 256) MarkKeys.Clear();
            return MarkKeys[pair] = $"mark-{otherId}-{abilityIdx}";
        }

        static string FormatMarkTitle(string abilityTitle)
        {
            if (string.IsNullOrEmpty(abilityTitle)) return "Вражеская метка";
            if (MarkTitles.TryGetValue(abilityTitle, out var cached)) return cached;
            return MarkTitles[abilityTitle] = "Метка: " + abilityTitle;
        }

        public static void Collect(Simulation world, Unit unit, List<HudBuffInfo> results, bool includeTooltipText = true)
        {
            results.Clear();
            if (world == null || unit == null || !unit.IsAlive) return;

            if (unit.IsComboProtected)
            {
                Texture2D icon = null;
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i].IsCombo)
                    {
                        icon = AbilityVisual.For(unit.Abilities[i])?.IconTexture;
                        break;
                    }
                }
                results.Add(new HudBuffInfo
                {
                    Key = "combo-invuln",
                    Kind = HudBuffKind.Parry,
                    Icon = icon,
                    Glyph = icon == null ? "КОМБО" : null,
                    Badge = "НЕУЯЗВ",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Неуязвимость комбо",
                    Description = includeTooltipText
                        ? "Герой неуязвим для вражеского урона и эффектов контроля во время комбо."
                        : null,
                });
            }

            bool addedYellowHarpoon = false;
            bool addedLightningFast = false;
            int reverbDebuffIdx = 0;
            for (int i = 0; i < unit.Modifiers.Count; i++)
            {
                var mod = unit.Modifiers[i];
                switch (mod)
                {
                    case CombatBoostModifier boost:
                    {
                        var fVis = boost.SourceAbility >= 0 && boost.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[boost.SourceAbility])
                            : null;
                        var icon = fVis?.IconTexture;
                        results.Add(new HudBuffInfo
                        {
                            Key = "combat-boost",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "F" : null,
                            Badge = FormatPlus(Mathf.RoundToInt(boost.AgilityBonus)),
                            Remaining = boost.Remaining,
                            Fraction = boost.TotalDuration > 0f ? Mathf.Clamp01(boost.Remaining / boost.TotalDuration) : -1f,
                            Title = fVis?.Title ?? "Усиление",
                            Description = includeTooltipText
                                ? $"+{boost.AgilityBonus:0} ловкости, скорость движения {boost.MoveSpeedAbsolute:0}, LVL боевых способностей +{boost.LevelBonus}."
                                : null,
                        });

                        bool ready = boost.BlinkReady;
                        float blinkRem = boost.BlinkCooldownRemaining;
                        float blinkDur = boost.BlinkCooldownDuration;
                        string atkKey = GameSettings.Current.GetActionBind(ActionBinding.AttackMove).FormatShort();
                        if (string.IsNullOrEmpty(atkKey)) atkKey = "A";
                        bool normalAtk = GameSettings.Current.GetEffectiveAttackMoveCastMode() == CastMode.Normal;
                        string readyBadge = normalAtk ? $"{atkKey}+ЛКМ" : atkKey;
                        string readyCombo = normalAtk ? $"{atkKey} + ЛКМ" : atkKey;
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
                                : $"До готовности: {blinkRem:0.0} с. Попадание Q мгновенно сбрасывает перезарядку блинка.",
                        });
                        break;
                    }
                    case IkkiComboTimeSlowModifier timeSlow:
                    {
                        var gVis = timeSlow.SourceAbility >= 0 && timeSlow.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[timeSlow.SourceAbility])
                            : null;
                        var icon = gVis?.IconTexture;
                        results.Add(new HudBuffInfo
                        {
                            Key = "ikki-combo-slow",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "G" : null,
                            Badge = FormatMinusPct(timeSlow.SlowPercentRounded),
                            Remaining = timeSlow.Remaining,
                            Fraction = timeSlow.TotalDuration > 0f ? Mathf.Clamp01(timeSlow.Remaining / timeSlow.TotalDuration) : -1f,
                            Title = gVis?.Title ?? "Замедление времени",
                            Description = includeTooltipText
                                ? $"Мир замедлен на {timeSlow.SlowPercentRounded}%. Потеря {timeSlow.Combo.HealthLossPctPerSecond:0.#}% макс. HP/с (не смертельно), исцеление отключено. Попадание Q сокращает КД других умений."
                                : null,
                        });
                        break;
                    }
                    case DefenseModifier def:
                    {
                        var srcVis = def.SourceAbility >= 0 && def.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[def.SourceAbility])
                            : null;
                        bool parry = def.Parry != ParryKind.None;
                        string modeDesc = def.Parry == ParryKind.ReflectProjectiles
                            ? "отражает снаряды и блокирует атаки"
                            : parry ? "парирует и разворачивает входящие атаки" : "блокирует входящие атаки";
                        results.Add(new HudBuffInfo
                        {
                            Key = FormatDefenseKey(def.SourceAbility),
                            Kind = parry ? HudBuffKind.Parry : HudBuffKind.Shield,
                            Icon = srcVis?.IconTexture,
                            Glyph = srcVis?.IconTexture == null ? (parry ? "ПАРИР" : "ЩИТ") : null,
                            Badge = FormatLvlBadge(def.Level),
                            Remaining = def.Remaining,
                            Fraction = -1f,
                            CombatLevel = def.Level,
                            Title = def.Parry == ParryKind.ReflectProjectiles ? "Защитная стойка" : parry ? "Стойка парирования" : "Защитная стойка",
                            Description = includeTooltipText
                                ? $"Сектор {def.Angle:0}°: {modeDesc} до LVL {def.Level}. Более высокий LVL пробивает защиту."
                                : null,
                        });
                        break;
                    }
                    case InvisibleModifier inv:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "invisible",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.InvisibilityIcon,
                            Glyph = AbilityVisual.InvisibilityIcon == null ? "ИНВИЗ" : null,
                            Badge = "ИНВИЗ",
                            Remaining = inv.Remaining,
                            Fraction = -1f,
                            Title = "Невидимость",
                            Description = includeTooltipText
                                ? "Враги не видят юнита. Раскрывается при начале применения способности или нанесении урона."
                                : null,
                        });
                        break;
                    }
                    case RecoveryStatsModifier stats:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-recovery-stats",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.SealEIcon,
                            Glyph = AbilityVisual.SealEIcon == null ? "+СТАТ" : null,
                            Badge = FormatPlus(Mathf.RoundToInt(stats.Bonus)),
                            Remaining = stats.Remaining,
                            Fraction = stats.TotalDuration > 0f ? Mathf.Clamp01(stats.Remaining / stats.TotalDuration) : -1f,
                            Title = "Всплеск восстановления",
                            Description = includeTooltipText
                                ? $"+{stats.Bonus:0} к Силе, Ловкости и Интеллекту героя."
                                : null,
                        });
                        break;
                    }
                    case ProtectionModifier prot:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-protection",
                            Kind = HudBuffKind.Parry,
                            Icon = AbilityVisual.SealDIcon,
                            Glyph = AbilityVisual.SealDIcon == null ? "ЗАЩИТА" : null,
                            Badge = "ЗАЩИТА",
                            Remaining = prot.Remaining,
                            Fraction = prot.TotalDuration > 0f ? Mathf.Clamp01(prot.Remaining / prot.TotalDuration) : -1f,
                            Title = "Защита Командной Печати",
                            Description = includeTooltipText
                                ? "Герой неуязвим для вражеского урона и контроля; полоска здоровья скрыта."
                                : null,
                        });
                        break;
                    }
                    case IlyasvielBlessingModifier bless:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "ilya-blessing",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.IlyaFIcon,
                            Glyph = AbilityVisual.IlyaFIcon == null ? "LVL+1" : null,
                            Badge = "LVL +1",
                            Remaining = bless.Remaining,
                            Fraction = bless.TotalDuration > 0f ? Mathf.Clamp01(bless.Remaining / bless.TotalDuration) : -1f,
                            Title = "Благословение Иллии",
                            Description = includeTooltipText
                                ? $"Боевой уровень способностей +1 (до LVL 5), исходящий урон +{bless.DamagePct:0}%, прирост заряда и ресурсов +{bless.GainPct:0}%."
                                : null,
                        });
                        break;
                    }
                    case KiritsuguBulletModifier bullet:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "kiritsugu-bullet",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.KiritsuguFIcon,
                            Glyph = AbilityVisual.KiritsuguFIcon == null ? "ПУЛЯ" : null,
                            Badge = "ПУЛЯ",
                            Remaining = bullet.Remaining,
                            Fraction = bullet.TotalDuration > 0f ? Mathf.Clamp01(bullet.Remaining / bullet.TotalDuration) : -1f,
                            Title = "Пуля Истока",
                            Description = includeTooltipText
                                ? "Безмолвие, отключение пассивных способностей, скорость движения и поворота −99%."
                                : null,
                        });
                        break;
                    }
                    case RevokeModifier revoke:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-revoke",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.SealQIcon,
                            Glyph = AbilityVisual.SealQIcon == null ? "БЛОК" : null,
                            Badge = "ПЕЧАТЬ✕",
                            Remaining = revoke.Remaining,
                            Fraction = revoke.TotalDuration > 0f ? Mathf.Clamp01(revoke.Remaining / revoke.TotalDuration) : -1f,
                            Title = "Блокировка печатей",
                            Description = !includeTooltipText ? null : revoke.BlocksMasterAbilities
                                ? "Командные печати и способности мастера заблокированы."
                                : "Командные печати Q / W / E / D заблокированы.",
                        });
                        break;
                    }
                    case AntiStunModifier antiStun:
                    {
                        var icon = ItemVisual.IconOf(ItemId.HolyGrailAntiStun);
                        results.Add(new HudBuffInfo
                        {
                            Key = "grail-anti-stun",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "АНТИ" : null,
                            Badge = "АНТИСТАН",
                            Remaining = antiStun.Remaining,
                            Fraction = antiStun.TotalDuration > 0f ? Mathf.Clamp01(antiStun.Remaining / antiStun.TotalDuration) : -1f,
                            Title = "Осколок анти-магии",
                            Description = includeTooltipText
                                ? "Новые эффекты оглушения отклоняются. Уже наложенное оглушение не снимается."
                                : null,
                        });
                        break;
                    }
                    case VanishStepModifier vanish:
                    {
                        var icon = ItemVisual.IconOf(ItemId.VanishStep);
                        results.Add(new HudBuffInfo
                        {
                            Key = vanish.Hidden ? "vanish-hidden" : "vanish-fade",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "ШАГ" : null,
                            Badge = vanish.Hidden ? "СКРЫТ" : "ИСЧЕЗ",
                            Remaining = vanish.Remaining,
                            Fraction = vanish.Hidden
                                ? Mathf.Clamp01(vanish.Remaining / Mathf.Max(0.01f, vanish.HideDuration))
                                : Mathf.Clamp01(vanish.Remaining / Mathf.Max(0.01f, vanish.HideDelay)),
                            Title = "Шаг в тень",
                            Description = !includeTooltipText ? null : vanish.Hidden
                                ? "Герой скрыт, неуязвим и перемещён к выбранной точке."
                                : "Герой растворяется и готовится исчезнуть.",
                        });
                        break;
                    }
                    case ReactionCharmModifier charm:
                    {
                        var icon = ItemVisual.IconOf(charm.CharmId);
                        results.Add(new HudBuffInfo
                        {
                            Key = FormatReactionKey(charm.CharmId),
                            Kind = HudBuffKind.Shield,
                            Icon = icon,
                            Glyph = icon == null ? "РЕАКЦ" : null,
                            Badge = "РЕАКЦ",
                            Remaining = charm.Remaining,
                            Fraction = charm.TotalDuration > 0f ? Mathf.Clamp01(charm.Remaining / charm.TotalDuration) : -1f,
                            Title = ItemVisual.TitleOf(charm.CharmId),
                            Description = includeTooltipText
                                ? $"Окно реакции: при получении урона > {charm.DamageThreshold:0} снимает дебаффы и активирует эффект предмета."
                                : null,
                        });
                        break;
                    }
                    case BlackMarketGuardModifier _:
                    {
                        var icon = ItemVisual.IconOf(ItemId.BlackMarketGuard);
                        results.Add(new HudBuffInfo
                        {
                            Key = "black-market-guard",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "ЩИТ" : null,
                            Badge = "ЛОТОС",
                            Remaining = 0f,
                            Fraction = -1f,
                            Title = ItemVisual.TitleOf(ItemId.BlackMarketGuard),
                            Description = includeTooltipText
                                ? ItemVisual.DescribeItem(ItemId.BlackMarketGuard, world, unit)
                                : null,
                        });
                        break;
                    }
                    case DanteClockModifier dante:
                    {
                        var icon = ItemVisual.IconOf(ItemId.DanteClock);
                        results.Add(new HudBuffInfo
                        {
                            Key = "dante-clock",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "ЧАСЫ" : null,
                            Badge = "ЧАСЫ",
                            Remaining = dante.Remaining,
                            Fraction = dante.TotalDuration > 0f ? Mathf.Clamp01(dante.Remaining / dante.TotalDuration) : -1f,
                            Title = ItemVisual.TitleOf(ItemId.DanteClock),
                            Description = includeTooltipText
                                ? $"Записано {Mathf.CeilToInt(dante.SavedHealth)} ХП. По окончании вернёт здоровье и воскресит героя на месте гибели (снимается сильным развеиванием)."
                                : null,
                        });
                        break;
                    }
                    case TremorModifier tremor when tremor.Stacks > 0:
                    {
                        results.Add(MakeVespaTremorDebuff(tremor, includeTooltipText));
                        break;
                    }
                    case VespaBleedModifier bleed when bleed.Stacks > 0:
                    {
                        results.Add(MakeVespaBleedDebuff(bleed, includeTooltipText));
                        break;
                    }
                    case TremorReverbDebuffModifier reverbDebuff when reverbDebuff.Stacks > 0:
                    {
                        results.Add(MakeVespaReverbDebuff(reverbDebuff, reverbDebuffIdx++, includeTooltipText));
                        break;
                    }
                    case LiShuwenDisorientModifier disorient:
                    {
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
                        break;
                    }
                    case LiShuwenShredModifier shred when shred.Stacks > 0:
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
                        break;
                    }
                    case YellowHarpoonModifier harpoon when harpoon.Stacks > 0:
                    {
                        addedYellowHarpoon = true;
                        results.Add(MakeYellowHarpoonBuff(harpoon.Stacks, harpoon.MaxStacks, harpoon.Remaining, harpoon.TotalDuration, includeTooltipText));
                        break;
                    }
                    case LightningFastModifier lf:
                    {
                        addedLightningFast = true;
                        results.Add(MakeLightningFastBuff(unit, lf.Stacks, lf.MaxStacks, lf.MinTriggerStacks, lf.Remaining, lf.TotalDuration, includeTooltipText));
                        AddVespaFPhaseBuff(unit, results, includeTooltipText);
                        break;
                    }
                    case ShinModifier shin:
                    {
                        var d = VespaD.Of(unit);
                        float frac = d != null && d.ShinMax > 0f ? Mathf.Clamp01(d.ShinCharge / d.ShinMax) : -1f;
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
                            Fraction = frac,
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
                }
            }

            if (!addedYellowHarpoon && VespaE.Of(unit) is VespaE vespaE && vespaE.HarpoonStacks > 0)
            {
                results.Add(MakeYellowHarpoonBuff(vespaE.HarpoonStacks, vespaE.HarpoonMaxStacks,
                    vespaE.HarpoonStacksRemaining, vespaE.HarpoonStackDuration, includeTooltipText));
            }
            if (!addedLightningFast && VespaF.Of(unit) is VespaF vespaF && vespaF.BuffActive)
            {
                results.Add(MakeLightningFastBuff(unit, vespaF.Stacks, vespaF.MaxStacks, vespaF.MinTriggerStacks,
                    vespaF.BuffRemaining, vespaF.BuffDuration, includeTooltipText));
                AddVespaFPhaseBuff(unit, results, includeTooltipText);
            }
            if (LiShuwenD.Of(unit) is LiShuwenD liD)
            {
                if (liD.IsMeditating)
                {
                    var dVis = AbilityVisual.For(liD);
                    var icon = dVis?.IconTexture;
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
                                ? $"Ли Шувэнь неподвижен: восстанавливает {liD.HealPerSecond:0} HP/с и {liD.Red2MeditationCdPerSecond:0.##} с перезарядки в секунду всем скиллам (кроме комбо)."
                                : $"Ли Шувэнь неподвижен и восстанавливает {liD.HealPerSecond:0} HP/с.")
                            : null,
                    });
                }
                else if (LiShuwenTalents.HasLethalShadow(unit))
                {
                    var dVis = AbilityVisual.For(liD);
                    var icon = dVis?.IconTexture;
                    results.Add(new HudBuffInfo
                    {
                        Key = "li-shuwen-red-blink",
                        Kind = liD.BlinkCharges > 0 ? HudBuffKind.Ready : HudBuffKind.Cooldown,
                        Icon = icon,
                        Glyph = icon == null ? "БЛИНК" : null,
                        Badge = $"{liD.BlinkCharges}/{liD.RedBlinkMaxCharges}",
                        Remaining = 0f,
                        Fraction = liD.RedBlinkMaxCharges > 0 ? Mathf.Clamp01((float)liD.BlinkCharges / liD.RedBlinkMaxCharges) : -1f,
                        Title = "Смертельная тень",
                        Description = includeTooltipText
                            ? $"Блинки по атаке-перемещению: {liD.BlinkCharges}/{liD.RedBlinkMaxCharges} (дальность {liD.RedBlinkRange:0}). Попадание скиллом восстанавливает 1 заряд. Все скиллы LVL 1, чистый урон, ×2 в спину."
                            : null,
                    });
                }
            }

            if (unit.Kind == UnitKind.Master)
            {
                if (unit.MasterUpgraded)
                {
                    var pTex = HeroVisual.For(unit.Loadout).PortraitTexture;
                    results.Add(new HudBuffInfo
                    {
                        Key = "master-upgraded",
                        Kind = HudBuffKind.Parry,
                        Icon = pTex,
                        Glyph = pTex == null ? "АПГР" : null,
                        Badge = "АПГР",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Улучшение мастера",
                        Description = includeTooltipText ? "Персональные способности мастера усилены." : null,
                    });
                }
                if (unit.MasterEmpowered)
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "seals-empowered",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.ManaRestoreIcon,
                        Glyph = AbilityVisual.ManaRestoreIcon == null ? "ПЕЧАТИ" : null,
                        Badge = "-1 ПЕЧ",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Усиленные печати",
                        Description = includeTooltipText
                            ? "Стоимость печатей Q/W/E/D снижена на 1; дальность, исцеление, статы и длительность усилены вдвое, диспел усилен до сильного."
                            : null,
                    });
                }
            }

            if (unit.IsDirectOnly && !unit.IsComboProtected)
            {
                results.Add(new HudBuffInfo
                {
                    Key = "direct-only",
                    Kind = HudBuffKind.Shield,
                    Glyph = "УКЛОН",
                    Badge = "УКЛОН",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Защита от ударов по площади",
                    Description = includeTooltipText
                        ? "Ненаправленные атаки и способности по площади не поражают героя во время маневра."
                        : null,
                });
            }

            for (int i = 0; i < unit.Abilities.Count; i++)
            {
                var ability = unit.Abilities[i];
                if (!ability.IsToggleOn(unit)) continue;
                var vis = AbilityVisual.For(ability);
                results.Add(new HudBuffInfo
                {
                    Key = FormatToggleKey(i),
                    Kind = HudBuffKind.Buff,
                    Icon = vis?.IconTexture,
                    Glyph = vis?.IconTexture == null ? "СТОЙКА" : null,
                    Badge = "СТОЙКА",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = vis?.Title ?? "Активная стойка",
                    Description = includeTooltipText
                        ? (vis?.GetDescription(ability, unit) ?? "Альтернативный набор способностей активен.")
                        : null,
                });
            }

            if (unit.IsStunned)
            {
                float stunRem = unit.MaxStunRemaining;
                results.Add(new HudBuffInfo
                {
                    Key = "stun",
                    Kind = HudBuffKind.Debuff,
                    Glyph = "СТАН",
                    Badge = "СТАН",
                    Remaining = stunRem,
                    Fraction = -1f,
                    Title = "Оглушение",
                    Description = includeTooltipText
                        ? "Герой не может двигаться, поворачиваться и применять способности."
                        : null,
                });
            }

            if (world.GlobalTimeScale < 0.999f && IkkiComboTimeSlowModifier.Of(unit) == null)
            {
                int slowPct = Mathf.RoundToInt((1f - world.GlobalTimeScale) * 100f);
                results.Add(new HudBuffInfo
                {
                    Key = "global-time-slow",
                    Kind = HudBuffKind.Debuff,
                    Icon = AbilityVisual.IkkiComboIcon,
                    Glyph = AbilityVisual.IkkiComboIcon == null ? "ВРЕМЯ" : null,
                    Badge = FormatMinusPct(slowPct),
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Замедление времени",
                    Description = includeTooltipText
                        ? $"Скорость течения времени для героя снижена на {slowPct}%."
                        : null,
                });
            }

            for (int i = 0; i < unit.Modifiers.Count; i++)
            {
                if (unit.Modifiers[i] is HeavySlashSlowModifier slow)
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = FormatSlashSlowKey(slow.CastId),
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeavySlashIcon,
                        Glyph = AbilityVisual.HeavySlashIcon == null ? "ЗАМЕДЛ" : null,
                        Badge = FormatMinusPct(Mathf.RoundToInt(slow.MovePercent)),
                        Remaining = slow.Remaining,
                        Fraction = -1f,
                        Title = "Тяжёлое замедление",
                        Description = includeTooltipText
                            ? $"Скорость движения снижена на {slow.MovePercent:0}%, скорость поворота — на {slow.TurnPercent:0}%."
                            : null,
                    });
                }
            }

            for (int u = 0; u < world.Units.Count; u++)
            {
                var other = world.Units[u];
                if (other == null || other.Team == unit.Team) continue;
                for (int a = 0; a < other.Abilities.Count; a++)
                {
                    var ability = other.Abilities[a];
                    if (!ability.HasTargetMark(other, unit.Id, out float markRem)) continue;
                    var vis = AbilityVisual.For(ability);
                    results.Add(new HudBuffInfo
                    {
                        Key = FormatMarkKey(other.Id, a),
                        Kind = HudBuffKind.Debuff,
                        Icon = vis?.IconTexture,
                        Glyph = vis?.IconTexture == null ? "МЕТКА" : null,
                        Badge = "МЕТКА",
                        Remaining = markRem,
                        Fraction = -1f,
                        CombatLevel = ability.EffectiveCombatLevel(other),
                        Title = FormatMarkTitle(vis?.Title),
                        Description = !includeTooltipText ? null : markRem > 0f
                            ? $"Отложенный удар сработает через {markRem:0.0} с."
                            : "На герое активна боевая метка врага — при завершении серии последует детонация.",
                    });
                }
            }
        }
    }

    /// <summary>
    /// What an ability looks like, from its Lua: the cast clip and its rate (CustomCastVisual), how long
}
