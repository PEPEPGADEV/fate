using System.Collections.Generic;
using System.Globalization;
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
        static readonly string RoundStartHasteBadge = $"+{Mathf.RoundToInt(RoundState.RoundStartMoveSpeedBonus)}";
        static readonly string[] PlusBadges = BuildPlusBadges(256);
        static readonly string[] PlusPctBadges = BuildPlusPctBadges(201);
        static readonly string[] PctBadges = BuildPctBadges(201);
        static readonly string[] MinusPctBadges = BuildMinusPctBadges(101);
        static readonly string[] PlusLvlBadges = { "+0 LVL", "+1 LVL", "+2 LVL", "+3 LVL", "+4 LVL", "+5 LVL", "+6 LVL" };
        static readonly string[] TimesBadges = BuildTimesBadges(64);
        static readonly string[] InfTimesBadges = BuildInfTimesBadges(16);
        static readonly string[] MinusBadges = BuildMinusBadges(256);
        readonly struct CachedIntRange { public int Length => 1025; }
        static readonly CachedIntRange IntBadges;
        static readonly string[] ReverbDebuffKeys = BuildIndexedKeys("vespa-reverb-debuff-", 0, 16);
        static readonly string[] ContractKeys = BuildIndexedKeys("contract-", 0, 32);
        static readonly string[] TohnoDeferredKeys = BuildIndexedKeys("tohno-deferred-dmg-", -1, 32);
        static readonly string[] ZenitsuStoredKeys = BuildIndexedKeys("zenitsu-stored-dmg-", -1, 32);
        static readonly string[,] StackRatioBadges = BuildStackRatioBadges(11, 11);
        static readonly string[] ReactionKeys = BuildReactionKeys();
        static readonly Dictionary<int, string> LargeIntBadges = new Dictionary<int, string>(64);
        static readonly Dictionary<(int, int), string> LargeStackRatioCache = new Dictionary<(int, int), string>(64);
        static readonly Dictionary<int, string> LargeTohnoDeferredKeys = new Dictionary<int, string>(16);
        static readonly Dictionary<int, string> LargeZenitsuStoredKeys = new Dictionary<int, string>(16);
        static readonly Dictionary<int, string> MinusOneDecimalPctCache = new Dictionary<int, string>(32);
        static readonly Dictionary<int, string> TimesRateCache = new Dictionary<int, string>(16);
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

        static string[] BuildPlusPctBadges(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = "+" + i + "%";
            return arr;
        }

        static string[] BuildPctBadges(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = i + "%";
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

        static string[] BuildInfTimesBadges(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = i <= 1 ? "∞" : "∞×" + i;
            return arr;
        }

        static string[] BuildMinusBadges(int count)
        {
            var arr = new string[count];
            for (int i = 0; i < count; i++) arr[i] = "-" + i;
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

        static string FormatPlusPct(int pct) =>
            (uint)pct < (uint)PlusPctBadges.Length ? PlusPctBadges[pct] : $"+{pct}%";

        static string FormatPct(int pct) =>
            (uint)pct < (uint)PctBadges.Length ? PctBadges[pct] : $"{pct}%";

        static string FormatPlusLvl(int lvl) =>
            (uint)lvl < (uint)PlusLvlBadges.Length ? PlusLvlBadges[lvl] : $"+{lvl} LVL";

        static string FormatMinusPct(int pct) =>
            (uint)pct < (uint)MinusPctBadges.Length ? MinusPctBadges[pct] : $"-{pct}%";

        static string FormatMinusOneDecimalPct(float pct)
        {
            int tenths = Mathf.Max(0, Mathf.RoundToInt(pct * 10f));
            if (tenths % 10 == 0) return FormatMinusPct(tenths / 10);
            if (MinusOneDecimalPctCache.TryGetValue(tenths, out var s)) return s;
            if (MinusOneDecimalPctCache.Count >= 128) MinusOneDecimalPctCache.Clear();
            return MinusOneDecimalPctCache[tenths] = "-" + (tenths * 0.1f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        static string FormatTimes(int count) =>
            (uint)count < (uint)TimesBadges.Length ? TimesBadges[count] : $"×{count}";

        static string FormatInfTimes(int count) =>
            count <= 1 ? "∞" : (uint)count < (uint)InfTimesBadges.Length ? InfTimesBadges[count] : $"∞×{count}";

        static string FormatTimesRate(float rate)
        {
            if (rate == Mathf.Floor(rate)) return FormatTimes((int)rate);
            int hundredths = Mathf.RoundToInt(rate * 100f);
            if (TimesRateCache.TryGetValue(hundredths, out var s)) return s;
            if (TimesRateCache.Count >= 64) TimesRateCache.Clear();
            return TimesRateCache[hundredths] = "×" + (hundredths * 0.01f).ToString("0.##", CultureInfo.InvariantCulture);
        }

        static string FormatMinus(int val) =>
            (uint)val < (uint)MinusBadges.Length ? MinusBadges[val] : $"-{val}";

        static string FormatInt(int val)
        {
            if ((uint)val < (uint)IntBadges.Length) return HudFormat.Int(val);
            if (LargeIntBadges.TryGetValue(val, out var s)) return s;
            if (LargeIntBadges.Count >= 256) LargeIntBadges.Clear();
            return LargeIntBadges[val] = val.ToString();
        }

        static string FormatTenths(float seconds) => HudFormat.Tenth(seconds);

        static string FormatTenthsSec(float seconds) => HudFormat.TenthSec(seconds);

        static string FormatReverbDebuffKey(int idx) =>
            (uint)idx < (uint)ReverbDebuffKeys.Length ? ReverbDebuffKeys[idx] : $"vespa-reverb-debuff-{idx}";

        static string FormatContractKey(int partnerId) =>
            (uint)partnerId < (uint)ContractKeys.Length ? ContractKeys[partnerId] : $"contract-{partnerId}";

        static int lastBeerHealPerSec = int.MinValue;
        static string lastBeerBadge;
        static string FormatPlusPerSec(int val)
        {
            if (val == 50) return "+50/с";
            if (val == lastBeerHealPerSec) return lastBeerBadge;
            lastBeerHealPerSec = val;
            return lastBeerBadge = $"+{val}/с";
        }

        static string FormatIndexedKey(string prefix, string[] fastTable, int start, Dictionary<int, string> overflow, int id)
        {
            int idx = id - start;
            if ((uint)idx < (uint)fastTable.Length) return fastTable[idx];
            if (overflow.TryGetValue(id, out var cached)) return cached;
            if (overflow.Count >= 128) overflow.Clear();
            return overflow[id] = prefix + id;
        }

        static string FormatStackRatio(int cur, int max)
        {
            if (cur >= 0 && cur < StackRatioBadges.GetLength(0) && max >= 0 && max < StackRatioBadges.GetLength(1))
                return StackRatioBadges[cur, max];
            var pair = (cur, max);
            if (LargeStackRatioCache.TryGetValue(pair, out var cached)) return cached;
            if (LargeStackRatioCache.Count >= 128) LargeStackRatioCache.Clear();
            return LargeStackRatioCache[pair] = $"{cur}/{max}";
        }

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

        internal static void GetOverheadStacks(Unit unit, Unit viewer,
            out int tremorStacks, out Texture2D tremorIcon,
            out int bleedStacks, out Texture2D bleedIcon,
            out int burnStacks, out Texture2D burnIcon,
            out int shredStacks, out Texture2D shredIcon)
        {
            tremorStacks = 0; tremorIcon = null;
            bleedStacks = 0; bleedIcon = null;
            burnStacks = 0; burnIcon = null;
            shredStacks = 0; shredIcon = null;
            if (unit == null) return;

            var mods = unit.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                switch (mods[i])
                {
                    case TremorModifier tremor when tremor.Stacks > 0:
                        tremorStacks = tremor.Stacks;
                        tremorIcon = AbilityVisual.VespaTremorIconFor(tremor);
                        break;
                    case VespaBleedModifier bleed when bleed.Stacks > 0:
                        bleedStacks = bleed.Stacks;
                        bleedIcon = AbilityVisual.VespaBleedIcon;
                        break;
                    case BurnModifier burn when burn.Stacks > 0:
                        burnStacks = burn.Stacks;
                        burnIcon = AbilityVisual.LeiHengBurnIcon;
                        break;
                    case LiShuwenShredModifier shred when shred.Stacks > 0
                        && viewer != null && viewer.IsHostile(unit)
                        && shred.Caster != null && shred.Caster.Id == viewer.Id:
                        shredStacks = shred.Stacks;
                        shredIcon = AbilityVisual.LiShuwenShredIconFor(viewer, shred);
                        break;
                }
            }
        }

        static Texture2D ResolveModifierSourceIcon(Simulation world, Modifier mod)
        {
            if (mod == null || !mod.TryGetSource(out var kind, out short index)) return null;
            return ResolveSourceIcon(world, mod.Caster, kind, index);
        }

        static Texture2D ResolveSourceIcon(Simulation world, Unit caster, ModifierSourceKind kind, short index)
        {
            switch (kind)
            {
                case ModifierSourceKind.HeroAbility:
                {
                    if (caster == null || index < 0 || index >= caster.Abilities.Count) return null;
                    var ab = caster.Abilities[index];
                    var vis = AbilityVisual.For(ab, caster)
                        ?? (ab.CastFrom != null ? AbilityVisual.For(ab.CastFrom, caster) : null);
                    return vis?.IconTexture;
                }
                case ModifierSourceKind.MasterAbility:
                {
                    Unit master = caster == null ? null
                        : caster.Kind == UnitKind.Master ? caster
                        : world?.GetMaster(caster);
                    if (master == null || index < 0 || index >= master.Abilities.Count) return null;
                    var ab = master.Abilities[index];
                    var vis = AbilityVisual.For(ab, master)
                        ?? (ab.CastFrom != null ? AbilityVisual.For(ab.CastFrom, master) : null);
                    return vis?.IconTexture;
                }
                case ModifierSourceKind.Item:
                {
                    if (index < 1 || index > (short)ItemCatalog.MaxItemId) return null;
                    return ItemVisual.IconOf((ItemId)index);
                }
                default:
                    return null;
            }
        }

        public static void Collect(Simulation world, Unit unit, List<HudBuffInfo> results, bool includeTooltipText = true, Unit viewer = null)
        {
            results.Clear();
            if (world == null || unit == null || !unit.IsAlive) return;

            if (unit.IsComboProtected)
            {
                Texture2D icon = null;
                if (unit.ComboProtectedSourceAbility is Ability comboSrc)
                    icon = AbilityVisual.For(comboSrc, unit)?.IconTexture;
                if (icon == null)
                {
                    for (int i = 0; i < unit.Modifiers.Count; i++)
                    {
                        var m = unit.Modifiers[i];
                        if (!m.GrantsComboProtection) continue;
                        icon = ResolveModifierSourceIcon(world, m);
                        if (icon != null) break;
                    }
                }
                if (icon == null)
                {
                    for (int i = 0; i < unit.Abilities.Count; i++)
                    {
                        if (unit.Abilities[i].IsCombo)
                        {
                            icon = AbilityVisual.For(unit.Abilities[i], unit)?.IconTexture;
                            break;
                        }
                    }
                }
                bool isNonComboProtection = unit.ComboProtectedSourceAbility is Ability srcAbility && !srcAbility.IsCombo;
                results.Add(new HudBuffInfo
                {
                    Key = "combo-invuln",
                    Kind = HudBuffKind.Parry,
                    Icon = icon,
                    Glyph = icon == null ? (isNonComboProtection ? "НЕУЯЗВ" : "КОМБО") : null,
                    Badge = "НЕУЯЗВ",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = isNonComboProtection ? "Неуязвимость" : "Неуязвимость комбо",
                    Description = includeTooltipText
                        ? (isNonComboProtection
                            ? "Герой временно неуязвим и недоступен для эффектов контроля."
                            : "Герой неуязвим для вражеского урона и эффектов контроля во время комбо.")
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
                        AddIkkiCombatBoostBuffs(unit, boost, results, includeTooltipText);
                        break;
                    }
                    case IkkiShuraDrainModifier drain when drain.Stacks > 0:
                    {
                        AddIkkiShuraDrainDebuff(drain, results, includeTooltipText);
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
                                ? (timeSlow.DrainsHealth
                                    ? $"Мир замедлен на {timeSlow.SlowPercentRounded}%. Потеря {timeSlow.Combo.HealthLossPctPerSecond:0.#}% макс. HP/с (не смертельно){(timeSlow.DisablesHealing ? ", исцеление отключено" : "")}. Попадание Q сокращает КД других умений."
                                    : $"Мир замедлен на {timeSlow.SlowPercentRounded}%. Без дополнительного расхода HP от G, исцеление доступно. Попадание Q сокращает КД других умений.")
                                : null,
                        });
                        break;
                    }
                    case DefenseModifier def:
                    {
                        var srcVis = def.SourceAbility >= 0 && def.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[def.SourceAbility], unit)
                            : null;
                        var icon = srcVis?.IconTexture ?? ResolveModifierSourceIcon(world, def);
                        bool parry = def.Parry != ParryKind.None;
                        string modeDesc = def.Parry == ParryKind.ReflectProjectiles
                            ? "отражает снаряды и блокирует атаки"
                            : parry ? "парирует и разворачивает входящие атаки" : "блокирует входящие атаки";
                        results.Add(new HudBuffInfo
                        {
                            Key = FormatDefenseKey(def.SourceAbility),
                            Kind = parry ? HudBuffKind.Parry : HudBuffKind.Shield,
                            Icon = icon,
                            Glyph = icon == null ? (parry ? "ПАРИР" : "ЩИТ") : null,
                            Badge = FormatLvlBadge(def.Level),
                            Remaining = def.Remaining,
                            Fraction = -1f,
                            CombatLevel = def.Level,
                            Title = def.Parry == ParryKind.ReflectProjectiles ? "Защитная стойка" : parry ? "Стойка парирования" : "Защитная стойка",
                            Description = includeTooltipText
                                ? $"Сектор {def.Angle:0}°: {modeDesc} до LVL {def.Level}. Более высокий LVL пробивает защиту."
                                    + (def.BypassedByUnitTarget ? " Направленные в цель способности проходят сквозь защиту." : "")
                                : null,
                        });
                        break;
                    }
                    case InvisibleModifier inv:
                    {
                        var icon = ResolveModifierSourceIcon(world, inv) ?? AbilityVisual.InvisibilityIcon;
                        results.Add(new HudBuffInfo
                        {
                            Key = "invisible",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "ИНВИЗ" : null,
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
                        bool hasLvl = bless.CombatLevelBonus > 0;
                        results.Add(new HudBuffInfo
                        {
                            Key = "ilya-blessing",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.IlyaFIcon,
                            Glyph = AbilityVisual.IlyaFIcon == null ? (hasLvl ? $"LVL≤{IlyasvielBlessingModifier.UpgradedLevelCap}" : "БЛАГ") : null,
                            Badge = hasLvl ? $"LVL ≤{IlyasvielBlessingModifier.UpgradedLevelCap}" : FormatPlusPct(Mathf.RoundToInt(bless.DamagePct)),
                            Remaining = bless.Remaining,
                            Fraction = bless.TotalDuration > 0f ? Mathf.Clamp01(bless.Remaining / bless.TotalDuration) : -1f,
                            Title = "Благословение Иллии",
                            Description = !includeTooltipText ? null
                                : hasLvl
                                    ? $"Боевой уровень способностей и защит +{bless.CombatLevelBonus} (не выше LVL {IlyasvielBlessingModifier.UpgradedLevelCap}), исходящий урон +{bless.DamagePct:0}%, прирост ресурсов (заряд, Shin, Гармония и Разрушение) +{bless.GainPct:0}%. Не действует на предметы."
                                    : $"Исходящий урон +{bless.DamagePct:0}%, прирост ресурсов (заряд, Shin, Гармония и Разрушение) +{bless.GainPct:0}%. Не действует на предметы.",
                        });
                        break;
                    }
                    case DarkSakuraDevourHealModifier devourHeal:
                    {
                        var icon = HudAssets.LoadTexture("Hud/dark_sakura_r");
                        results.Add(new HudBuffInfo
                        {
                            Key = "sakura-devour-heal",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "ТЕНЬ" : null,
                            Badge = $"+{Mathf.RoundToInt(devourHeal.HealPerSecond)}/с",
                            Remaining = devourHeal.Remaining,
                            Fraction = devourHeal.TotalDuration > 0f ? Mathf.Clamp01(devourHeal.Remaining / devourHeal.TotalDuration) : -1f,
                            Title = "Пожирание трупа",
                            Description = includeTooltipText
                                ? $"Поглощённая тень постепенно восстанавливает здоровье ({devourHeal.HealPerSecond:0} в секунду)."
                                : null,
                        });
                        break;
                    }
                    case DarkSakuraCrestWormModifier crestWorm:
                    {
                        var icon = HudAssets.LoadTexture("Hud/dark_sakura_passive");
                        bool invuln = crestWorm.IsInvulnerable;
                        results.Add(new HudBuffInfo
                        {
                            Key = "sakura-crest-worm",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "ЧЕРВЬ" : null,
                            Badge = invuln ? "ИНВУЛ" : $"{Mathf.RoundToInt(crestWorm.WormMoveSpeed)}",
                            Remaining = crestWorm.Remaining,
                            Fraction = crestWorm.TotalDuration > 0f ? Mathf.Clamp01(crestWorm.Remaining / crestWorm.TotalDuration) : -1f,
                            Title = "Червь печати",
                            Description = includeTooltipText
                                ? (invuln
                                    ? $"Смертельный удар превратил героя в червя с 1 здоровьем. Неуязвимость ещё {crestWorm.InvulnRemaining:0.#} с, скорость передвижения {crestWorm.WormMoveSpeed:0}. Применение способностей, атаки, предметы, Командные Печати и лечение заблокированы."
                                    : $"Форма червя с 1 здоровьем и скоростью передвижения {crestWorm.WormMoveSpeed:0}. Применение способностей, атаки, предметы, Командные Печати и лечение заблокированы до возврата в облик героя.")
                                : null,
                        });
                        break;
                    }
                    case AngraMudSlowModifier mudSlow:
                    {
                        var icon = HudAssets.LoadTexture("Hud/dark_sakura_passive");
                        results.Add(new HudBuffInfo
                        {
                            Key = "angra-mud-slow",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "ГРЯЗЬ" : null,
                            Badge = FormatMinusPct(Mathf.RoundToInt(AngraMainyuEventState.MudSlowPercent)),
                            Remaining = mudSlow.Remaining,
                            Fraction = -1f,
                            Title = "Чёрная грязь Грааля",
                            Description = includeTooltipText
                                ? $"Скорость движения снижена на {AngraMainyuEventState.MudSlowPercent:0}%, внутри лужи наносится {AngraMainyuEventState.MudDps:0} магического урона в секунду."
                                : null,
                        });
                        break;
                    }
                    case AngraGrailAbsorbModifier absorbMod:
                    {
                        var icon = HudAssets.LoadTexture("Hud/angra_mainyu_icon");
                        results.Add(new HudBuffInfo
                        {
                            Key = "angra-grail-absorb",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "ГРААЛЬ" : null,
                            Badge = "ПОГЛОЩЕНИЕ",
                            Remaining = absorbMod.Remaining,
                            Fraction = absorbMod.PullDuration > 0.01f ? Mathf.Clamp01(1f - absorbMod.Progress) : -1f,
                            Title = "Поглощение Граалем",
                            Description = includeTooltipText
                                ? "Великий Грааль притягивает сосуд Тёмной Сакуры, чтобы поглотить героя и усилить Ангра Майнью."
                                : null,
                        });
                        break;
                    }
                    case AngraGrailBossModifier bossMod:
                    {
                        var icon = HudAssets.LoadTexture("Hud/angra_mainyu_icon");
                        int emp = bossMod.AbsorbedSakuraCount;
                        int pct = emp * Mathf.RoundToInt(AngraMainyuEventState.AbsorbDamageBonusPct * 100f);
                        results.Add(new HudBuffInfo
                        {
                            Key = "angra-grail-boss",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "ГРААЛЬ" : null,
                            Badge = emp > 0 ? $"УСИЛ. ×{emp}" : (bossMod.Phase2 ? "ФАЗА II" : "ФАЗА I"),
                            Remaining = -1f,
                            Fraction = -1f,
                            Title = emp > 0 ? $"Ангра Майнью · Усилен ×{emp}" : "Ангра Майнью · Великий Грааль",
                            Description = includeTooltipText
                                ? (emp > 0
                                    ? $"Неподвижный сосуд проклятий (поглощено Сакур: {emp} — +{pct}% к запасу здоровья и урону, быстрее атаки и больше сфер). Убийство Грааля приносит команде-победителю +1 осколок Грааля."
                                    : "Неподвижный сосуд проклятий. Обе команды могут атаковать Грааль — команда, добившая Ангра Майнью, получает +1 осколок Грааля каждому игроку.")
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
                                ? (charm.AccumulatedThreshold > 0f
                                    ? $"Окно реакции: при получении урона > {charm.DamageThreshold:0} за удар или накоплении ≥ {charm.AccumulatedThreshold:0} за окно ({charm.AccumulatedDamage:0}/{charm.AccumulatedThreshold:0}) снимает негативные эффекты и активирует эффект предмета."
                                    : $"Окно реакции: при получении урона > {charm.DamageThreshold:0} снимает негативные эффекты и активирует эффект предмета.")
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
                    case ContractModifier contract:
                    {
                        var icon = ItemVisual.IconOf(ItemId.Contract);
                        string partnerName = null;
                        if (includeTooltipText)
                        {
                            var partner = world.GetUnit(contract.PartnerUnitId);
                            partnerName = partner != null ? HeroVisual.For(partner.Loadout).ShortName : "целью";
                        }
                        results.Add(new HudBuffInfo
                        {
                            Key = FormatContractKey(contract.PartnerUnitId),
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "КОНТР" : null,
                            Badge = "КОНТР",
                            Remaining = 0f,
                            Fraction = -1f,
                            Title = ItemVisual.TitleOf(ItemId.Contract),
                            Description = includeTooltipText
                                ? $"Контракт с {partnerName}: взаимный обзор цели в тумане войны, ×{contract.AllyDamageMultiplier:0.#} урона от союзников партнёра и {ItemCatalog.ContractMirrorDamagePercent:0}% зеркального урона при атаках друг по другу до конца раунда."
                                : null,
                        });
                        break;
                    }
                    case TohsakaGuardBuffModifier tohsakaBuff:
                    {
                        var icon = ItemVisual.IconOf(ItemId.TohsakaTokiomi);
                        int mrPct = Mathf.RoundToInt(tohsakaBuff.BonusMagicResistance * 100f);
                        results.Add(new HudBuffInfo
                        {
                            Key = "tohsaka-guard-buff",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "+МР" : null,
                            Badge = FormatPlus(mrPct),
                            Remaining = tohsakaBuff.Remaining,
                            Fraction = Mathf.Clamp01(tohsakaBuff.Remaining / ItemCatalog.TohsakaGuardDuration),
                            Title = "Защита Тосаки",
                            Description = includeTooltipText
                                ? $"+{mrPct}% к сопротивлению магии после срабатывания усиленного Талисмана Тосаки."
                                : null,
                        });
                        break;
                    }
                    case KawarimiStealthModifier kawarimi:
                    {
                        var icon = ItemVisual.IconOf(ItemId.Kawarimi);
                        results.Add(new HudBuffInfo
                        {
                            Key = "kawarimi-stealth",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "ТЕНЬ" : null,
                            Badge = "ТЕНЬ",
                            Remaining = kawarimi.Remaining,
                            Fraction = Mathf.Clamp01(kawarimi.Remaining / ItemCatalog.KawarimiGuardDuration),
                            Title = "Тень Каварими",
                            Description = includeTooltipText
                                ? $"Несбиваемая действиями невидимость, +{kawarimi.BonusMoveSpeedPercent:0}% скорости движения и +{kawarimi.BonusVisionPercent:0}% обзора."
                                : null,
                        });
                        break;
                    }
                    case BatMarkModifier batMark:
                    {
                        var icon = ItemVisual.IconOf(ItemId.Bat);
                        results.Add(new HudBuffInfo
                        {
                            Key = "bat-mark",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "МЫШЬ" : null,
                            Badge = "ОБЗОР",
                            Remaining = batMark.Remaining,
                            Fraction = Mathf.Clamp01(batMark.Remaining / ItemCatalog.BatGuardVisionDuration),
                            Title = "Метка летучей мыши",
                            Description = includeTooltipText
                                ? "Вражеская команда видит вас в тумане войны; владелец Летучей мыши может повторно перенестись за вашу спину."
                                : null,
                        });
                        break;
                    }
                    case BatRecastModifier batRecast:
                    {
                        var icon = ItemVisual.IconOf(ItemId.Bat);
                        bool ready = batRecast.CanRecastNow;
                        results.Add(new HudBuffInfo
                        {
                            Key = "bat-recast",
                            Kind = ready ? HudBuffKind.Ready : HudBuffKind.Cooldown,
                            Icon = icon,
                            Glyph = icon == null ? "МЫШЬ" : null,
                            Badge = ready ? "РЕКАСТ" : FormatTenths(batRecast.LockoutRemaining),
                            Remaining = batRecast.Remaining,
                            Fraction = Mathf.Clamp01(batRecast.Remaining / ItemCatalog.BatGuardVisionDuration),
                            Title = "Повторный блинк (Мышь)",
                            Description = !includeTooltipText ? null
                                : ready
                                    ? "Активируйте Летучую мышь снова (даже на КД), чтобы мгновенно перенестись за спину помеченного врага."
                                    : $"Задержка перед повторным блинком за спину цели: {batRecast.LockoutRemaining:0.0} с.",
                        });
                        break;
                    }
                    case DustRevealModifier dust:
                    {
                        var icon = ItemVisual.IconOf(ItemId.DustOfAppearance);
                        results.Add(new HudBuffInfo
                        {
                            Key = "dust-reveal",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "ДАСТ" : null,
                            Badge = "ДАСТ",
                            Remaining = dust.Remaining,
                            Fraction = Mathf.Clamp01(dust.Remaining / ItemCatalog.DustDuration),
                            Title = ItemVisual.TitleOf(ItemId.DustOfAppearance),
                            Description = includeTooltipText
                                ? "Невидимость и маскировка раскрыты истинным зрением (True Sight) для вражеской команды."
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
                                ? $"Записано {Mathf.CeilToInt(dante.SavedHealth)} ХП. По окончании вернёт здоровье и воскресит героя на месте гибели (снимается лёгким развеиванием)."
                                : null,
                        });
                        break;
                    }
                    case KaleidoscopeModifier kaleidoscope:
                    {
                        var icon = ItemVisual.IconOf(ItemId.Kaleidoscope);
                        results.Add(new HudBuffInfo
                        {
                            Key = "kaleidoscope",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "МЕТКА" : null,
                            Badge = FormatPlusPct(Mathf.RoundToInt(kaleidoscope.DamageAmpPercent)),
                            Remaining = kaleidoscope.Remaining,
                            Fraction = kaleidoscope.TotalDuration > 0f ? Mathf.Clamp01(kaleidoscope.Remaining / kaleidoscope.TotalDuration) : -1f,
                            Title = ItemVisual.TitleOf(ItemId.Kaleidoscope),
                            Description = includeTooltipText
                                ? $"Точка возврата отмечена. Получаемый урон увеличен на +{kaleidoscope.DamageAmpPercent:0}%. По окончании вернёт героя на отмеченное место и снимет оглушение."
                                : null,
                        });
                        break;
                    }
                    case SquashFlattenedModifier flattened:
                    {
                        var icon = ItemVisual.IconOf(ItemId.Squash);
                        results.Add(new HudBuffInfo
                        {
                            Key = "squash-flattened",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "БЛИН" : null,
                            Badge = "БЛИН",
                            Remaining = flattened.Remaining,
                            Fraction = flattened.TotalDuration > 0f ? Mathf.Clamp01(flattened.Remaining / flattened.TotalDuration) : -1f,
                            Title = "Раздавлен Кабачком",
                            Description = includeTooltipText
                                ? "Герой впечатан в землю и оглушён."
                                : null,
                        });
                        break;
                    }
                    case HitogamiPoisonModifier poison:
                    {
                        var icon = ItemVisual.IconOf(ItemId.HitogamiRat);
                        results.Add(new HudBuffInfo
                        {
                            Key = "hitogami-poison",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "ЯД" : null,
                            Badge = "ЯД",
                            Remaining = poison.Remaining,
                            Fraction = poison.TotalDuration > 0f ? Mathf.Clamp01(poison.Remaining / poison.TotalDuration) : -1f,
                            Title = "Отравление Апостола Хитогами",
                            Description = includeTooltipText
                                ? $"Получает {Mathf.RoundToInt(poison.DamagePerSecond * poison.TickInterval)} магического урона каждые {poison.TickInterval:0.##} с ({Mathf.RoundToInt(poison.DamagePerSecond)}/с). Снимается развеиванием."
                                : null,
                        });
                        break;
                    }
                    case TeterivBeerModifier beer:
                    {
                        var icon = ItemVisual.IconOf(ItemId.TeterivBeer);
                        bool healBlocked = unit.HealingDisabled;
                        results.Add(new HudBuffInfo
                        {
                            Key = "teteriv-beer", Kind = HudBuffKind.Buff, Icon = icon, Glyph = icon == null ? "ПИВО" : null,
                            Badge = healBlocked ? "0/с" : FormatPlusPerSec(Mathf.RoundToInt(beer.HealPerSecond)), Remaining = beer.Remaining,
                            Fraction = beer.TotalDuration > 0f ? Mathf.Clamp01(beer.Remaining / beer.TotalDuration) : -1f,
                            Title = ItemVisual.TitleOf(ItemId.TeterivBeer),
                            Description = includeTooltipText
                                ? (healBlocked
                                    ? $"Восстановление здоровья ({beer.HealPerSecond:0} ХП/с) заблокировано. Эффект сбивается при получении урона."
                                    : $"Восстанавливает {beer.HealPerSecond:0} ХП/с. Эффект сбивается при получении урона.")
                                : null,
                        });
                        break;
                    }
                    case RoundStartHasteModifier haste:
                    {
                        int ms = Mathf.RoundToInt(haste.MoveSpeedBonus);
                        results.Add(new HudBuffInfo
                        {
                            Key = "round-start-haste",
                            Kind = HudBuffKind.Buff,
                            Glyph = "СТАРТ",
                            Badge = RoundStartHasteBadge,
                            Remaining = haste.Remaining,
                            Fraction = Mathf.Clamp01(haste.Remaining / RoundState.RoundStartMoveSpeedDuration),
                            Title = "Ускорение в начале раунда",
                            Description = !includeTooltipText ? null
                                : world.Rounds.InBuyPhase
                                    ? $"+{ms} к скорости передвижения. Отсчёт {RoundState.RoundStartMoveSpeedDuration:0} с начнётся после завершения фазы закупки."
                                    : $"+{ms} к скорости передвижения в начале раунда.",
                        });
                        break;
                    }
                    case ElectrifiedPropSlowModifier propSlow:
                    {
                        int slowPct = Mathf.RoundToInt(propSlow.SlowPercent);
                        var icon = ResolveModifierSourceIcon(world, propSlow) ?? AbilityVisual.HeiDIcon;
                        results.Add(new HudBuffInfo
                        {
                            Key = "electrified-prop-slow",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "ТОК" : null,
                            Badge = FormatMinusPct(slowPct),
                            Remaining = propSlow.Remaining,
                            Fraction = propSlow.TotalDuration > 0.001f ? Mathf.Clamp01(propSlow.Remaining / propSlow.TotalDuration) : -1f,
                            Title = "Электроразряд",
                            Description = includeTooltipText
                                ? $"Разряд наэлектрилизованного объекта: скорость передвижения снижена на {slowPct}% (без оглушения; снимается развеиванием)."
                                : null,
                        });
                        break;
                    }
                    case TremorModifier tremor when tremor.Stacks > 0:
                    {
                        results.Add(MakeVespaTremorDebuff(world, tremor, includeTooltipText));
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
                        bool spinsCamera = Mathf.Abs(disorient.YawDegrees) > 0.1f;
                        var icon = spinsCamera ? AbilityVisual.LiShuwenRIcon : AbilityVisual.LiShuwenShadowFIcon;
                        results.Add(new HudBuffInfo
                        {
                            Key = "li-shuwen-disorient",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "ДЕЗОР" : null,
                            Badge = FormatTenths(disorient.Remaining),
                            Remaining = disorient.Remaining,
                            Fraction = disorient.TotalDuration > 0.001f ? Mathf.Clamp01(disorient.Remaining / disorient.TotalDuration) : -1f,
                            Title = "Дезориентация",
                            Description = includeTooltipText
                                ? (spinsCamera
                                    ? "Переворачивает экран цели (на 90° / 180°) и случайно перемешивает раскладку её скиллов и предметов."
                                    : "Раскладка активных скиллов и предметов временно перемешана.")
                                : null,
                        });
                        break;
                    }
                    case LiShuwenShadowBlindModifier shadowBlind:
                    {
                        AddLiShuwenShadowBlindBuff(results, shadowBlind, includeTooltipText);
                        break;
                    }
                    case LiShuwenRVisionModifier rVision:
                    {
                        AddLiShuwenRVisionBuff(results, rVision, includeTooltipText);
                        break;
                    }
                    case LiShuwenShredModifier shred when shred.Stacks > 0:
                    {
                        AddLiShuwenShredBuff(results, shred, includeTooltipText);
                        break;
                    }
                    case LiShuwenTStanceModifier stance:
                    {
                        AddLiShuwenTStanceBuff(results, stance, includeTooltipText);
                        break;
                    }
                    case LiShuwenTSlowModifier tSlow:
                    {
                        AddLiShuwenTSlowBuff(results, tSlow, includeTooltipText);
                        break;
                    }
                    case ZenitsuMarkSlowModifier zSlow:
                    {
                        int slowPct = Mathf.RoundToInt(zSlow.SlowPercent);
                        results.Add(new HudBuffInfo
                        {
                            Key = "zenitsu-mark-slow",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.ZenitsuDIcon,
                            Glyph = AbilityVisual.ZenitsuDIcon == null ? "ЗАМЕДЛ" : null,
                            Badge = FormatMinusPct(slowPct),
                            Remaining = zSlow.Remaining,
                            Fraction = zSlow.TotalDuration > 0.001f ? Mathf.Clamp01(zSlow.Remaining / zSlow.TotalDuration) : -1f,
                            Title = "Громовое добивание",
                            Description = includeTooltipText
                                ? $"Скорость передвижения снижена на {slowPct}% после взрыва метки D."
                                : null,
                        });
                        break;
                    }
                    case ZenitsuCloseTSlowModifier ztSlow:
                    {
                        int slowPct = Mathf.RoundToInt(ztSlow.SlowPercent);
                        results.Add(new HudBuffInfo
                        {
                            Key = "zenitsu-t-slow",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.ZenitsuTIcon,
                            Glyph = AbilityVisual.ZenitsuTIcon == null ? "ЗАМЕДЛ" : null,
                            Badge = FormatMinusPct(slowPct),
                            Remaining = ztSlow.Remaining,
                            Fraction = ztSlow.TotalDuration > 0.001f ? Mathf.Clamp01(ztSlow.Remaining / ztSlow.TotalDuration) : -1f,
                            Title = "Громовой танец",
                            Description = includeTooltipText
                                ? $"Скорость передвижения снижена на {slowPct}% ударами ближней серии T."
                                : null,
                        });
                        break;
                    }
                    case TohnoShikiRSlowModifier tsSlow:
                    {
                        int slowPct = Mathf.RoundToInt(tsSlow.SlowPercent);
                        var icon = AbilityVisual.TohnoShikiRIcon;
                        results.Add(new HudBuffInfo
                        {
                            Key = "tohno-r-slow",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "ЗАМЕДЛ" : null,
                            Badge = FormatMinusPct(slowPct),
                            Remaining = tsSlow.Remaining,
                            Fraction = tsSlow.TotalDuration > 0.001f ? Mathf.Clamp01(tsSlow.Remaining / tsSlow.TotalDuration) : -1f,
                            Title = "Семнадцать разрезов",
                            Description = includeTooltipText
                                ? $"Восприятие замедлено: скорость передвижения снижена на {slowPct}%."
                                : null,
                        });
                        break;
                    }
                    case TohnoResonanceModifier tohnoRes:
                    {
                        int dmgPct = Mathf.RoundToInt(tohnoRes.OutgoingDamagePct);
                        var icon = AbilityVisual.For(TohnoShikiD.Of(unit), unit)?.IconTexture ?? AbilityVisual.TohnoShikiDIcon;
                        results.Add(new HudBuffInfo
                        {
                            Key = "tohno-resonance",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "РИТМ" : null,
                            Badge = FormatPlusPct(dmgPct),
                            Remaining = tohnoRes.Remaining,
                            Fraction = tohnoRes.TotalDuration > 0.001f ? Mathf.Clamp01(tohnoRes.Remaining / tohnoRes.TotalDuration) : -1f,
                            Title = "Резонанс смены стойки",
                            Description = includeTooltipText
                                ? $"Равновесие личностей: следующая атака нанесёт на {dmgPct}% больше урона."
                                : null,
                        });
                        break;
                    }
                    case TohnoVoidBanishModifier voidBanish:
                    {
                        bool falling = voidBanish.Stage == TohnoVoidBanishModifier.StageFalling;
                        var icon = AbilityVisual.SatsujinkiFIcon;
                        results.Add(new HudBuffInfo
                        {
                            Key = "tohno-void-banish",
                            Kind = HudBuffKind.Debuff,
                            Icon = icon,
                            Glyph = icon == null ? "РАЗЛ" : null,
                            Badge = falling ? "ПАДЕНИЕ" : "ПУСТОТА",
                            Remaining = voidBanish.Remaining,
                            Fraction = (voidBanish.BanishDuration + voidBanish.DropDuration) > 0.01f
                                ? Mathf.Clamp01(voidBanish.Remaining / (voidBanish.BanishDuration + voidBanish.DropDuration))
                                : -1f,
                            Title = "Разлом Смерти",
                            Description = includeTooltipText
                                ? DescriptionBlocks.Create()
                                    .Summary(falling
                                        ? "Сброс с высоты рядом с Тоно: при приземлении нанесёт тяжёлый магический урон."
                                        : "Поглощён разломом земли; после изгнания рухнет с неба рядом с Тоно с тяжёлым уроном.")
                                    .ToString()
                                : null,
                        });
                        break;
                    }
                    case TohnoMysticEyesModifier mysticEyes:
                    {
                        int curVis = Mathf.RoundToInt(mysticEyes.CurrentVisionRadius);
                        int startVis = Mathf.RoundToInt(mysticEyes.StartVisionRadius);
                        var eyesIcon = AbilityVisual.TohnoShikiEyesIcon;
                        var eyesAb = TohnoShikiCombo.Of(unit);
                        int roundRestore = Mathf.RoundToInt(eyesAb?.EffectiveRoundVisionRestore(unit) ?? 0f);
                        if (mysticEyes.Active)
                        {
                            int dmgPct = Mathf.RoundToInt(mysticEyes.OutgoingDamagePct);
                            int msPct = Mathf.RoundToInt(mysticEyes.MoveSpeedPct);
                            bool trueTohno = TohnoShikiD.HasTrueTohnoPowers(unit);
                            int sliceLvl = eyesAb?.EffectiveProjectileSliceMaxLevel(unit) ?? 1;
                            bool unlimitedSlice = eyesAb != null && eyesAb.HasUnlimitedProjectileSlice(unit);
                            int qBoostLvl = (TohnoShikiQ.Of(unit)?.CombatLevel ?? 2) + 1;
                            const string keyLabel = "F";
                            string combatBonus = dmgPct > 0
                                ? $"+{DescriptionBlocks.Val($"{dmgPct}%")} урона · +{DescriptionBlocks.Val($"{msPct}%")} скорости"
                                : $"+{DescriptionBlocks.Val($"{msPct}%")} скорости";
                            if (trueTohno)
                                combatBonus += $" · Q — {DescriptionBlocks.Guard($"LVL {qBoostLvl}")}";
                            results.Add(new HudBuffInfo
                            {
                                Key = "tohno-mystic-eyes",
                                Kind = HudBuffKind.Buff,
                                Icon = eyesIcon,
                                Glyph = eyesIcon == null ? "ГЛАЗА" : null,
                                Badge = FormatInt(curVis),
                                Remaining = -1f,
                                Fraction = 1f - mysticEyes.VisionStrain01,
                                Title = "Мистические глаза восприятия смерти",
                                Description = includeTooltipText
                                    ? DescriptionBlocks.Create()
                                        .Summary(mysticEyes.LockedOn
                                            ? "Глаза закреплены открытыми на время ивента «Поместье Тоно»."
                                            : $"Очки сняты. Повторное нажатие {DescriptionBlocks.Val(keyLabel)} возвращает очки.")
                                        .Stat("Бонус боя", combatBonus)
                                        .Stat("Зрение", trueTohno
                                            ? $"{DescriptionBlocks.Guard("истинное зрение")} · {DescriptionBlocks.Guard("сквозь здания")}"
                                            : DescriptionBlocks.Guard("истинное зрение (без обзора союзников)"))
                                        .Stat("Срез снарядов", unlimitedSlice
                                            ? $"{DescriptionBlocks.Guard("любого LVL")} перед собой"
                                            : $"до {DescriptionBlocks.Guard($"LVL {sliceLvl}")} перед собой")
                                        .Stat("Обзор", $"{DescriptionBlocks.Val($"{curVis} / {startVis}")} {DescriptionBlocks.Muted(roundRestore > 0 ? $"(снижается; +{roundRestore} за раунд)" : "(снижается без восстановления между раундами)")}")
                                        .ToString()
                                    : null,
                            });
                        }
                        else if (mysticEyes.CurrentVisionRadius < mysticEyes.StartVisionRadius - 0.5f)
                        {
                            results.Add(new HudBuffInfo
                            {
                                Key = "tohno-vision-loss",
                                Kind = HudBuffKind.Debuff,
                                Icon = eyesIcon,
                                Glyph = eyesIcon == null ? "ЗРЕНИЕ" : null,
                                Badge = FormatInt(curVis),
                                Remaining = -1f,
                                Fraction = 1f - mysticEyes.VisionStrain01,
                                Title = "Ослабленное зрение",
                                Description = includeTooltipText
                                    ? DescriptionBlocks.Create()
                                        .Summary(roundRestore > 0
                                            ? "Нагрузка от Мистических глаз временно ограничила радиус обзора."
                                            : "Нагрузка от Мистических глаз ограничила радиус обзора.")
                                        .Stat("Текущий обзор", $"{DescriptionBlocks.Val($"{curVis} / {startVis}")} {DescriptionBlocks.Muted(roundRestore > 0 ? $"(+{roundRestore} в новом раунде)" : "(не восстанавливается между раундами)")}")
                                        .ToString()
                                    : null,
                            });
                        }
                        break;
                    }
                    case TohnoDeferredDamageModifier tDef when tDef.TotalDeferredDamage > 0.5f:
                    {
                        int totalDmg = Mathf.RoundToInt(tDef.TotalDeferredDamage);
                        float frac = tDef.PeakDamage > 0.5f ? Mathf.Clamp01(tDef.TotalDeferredDamage / tDef.PeakDamage) : 1f;
                        var combo = TrueTohnoCombo.Of(tDef.Caster);
                        int execPct = Mathf.RoundToInt(combo?.ExecuteHpPercent ?? 30f);
                        bool execReady = combo != null && TrueTohnoCombo.IsExecuteThresholdMet(tDef.Caster, unit, combo.ExecuteHpPercent);
                        string desc = null;
                        if (includeTooltipText)
                        {
                            bool isSajuCaster = TohnoShikiD.IsSatsujinki(tDef.Caster);
                            string casterForm = isSajuCaster ? "Сацудзинки" : "Истинного Тоно";
                            string eyesKey = isSajuCaster ? "F в стойке Нанаи" : "F";
                            var b = DescriptionBlocks.Create()
                                .Summary($"Отложенный урон линиями смерти от {casterForm} (нельзя развеять).")
                                .Stat("Запас урона", $"{DescriptionBlocks.Accent(totalDmg.ToString())} {DescriptionBlocks.Muted(tDef.DecayDelayRemaining > 0.05f ? $"· угасание через {tDef.DecayDelayRemaining:0.0} с" : "· угасает")}")
                                .Stat("Лечение", "не блокирует исцеление — запас урона остаётся на цели")
                                .Stat("Раскрытие", $"удары R Тоно или при открытых глазах ({eyesKey}) добирают запас");
                            b.Note(execReady
                                ? $"{DescriptionBlocks.Ctrl("Порог казни достигнут!")} G («Смертельный выпад») мгновенно убьёт цель (<{execPct}% эфф. здоровья)."
                                : $"G («Смертельный выпад») взрывает весь запас и казнит при эффективном здоровье ниже {execPct}%.");
                            desc = b.ToString();
                        }
                        var deferredIcon = execReady ? AbilityVisual.TrueTohnoComboIcon : AbilityVisual.TohnoShikiEyesIcon;
                        results.Add(new HudBuffInfo
                        {
                            Key = FormatIndexedKey("tohno-deferred-dmg-", TohnoDeferredKeys, -1, LargeTohnoDeferredKeys, tDef.Caster?.Id ?? -1),
                            Kind = HudBuffKind.Debuff,
                            Icon = deferredIcon,
                            Glyph = deferredIcon == null ? (execReady ? "КАЗНЬ" : "ЛИНИИ") : null,
                            Badge = FormatInt(totalDmg),
                            Remaining = tDef.DecayDelayRemaining > 0.05f ? tDef.DecayDelayRemaining : 0f,
                            Fraction = frac,
                            Title = execReady ? "Линии смерти · Порог казни" : "Линии смерти (отложенный урон)",
                            Description = desc,
                        });
                        break;
                    }
                    case MansionBeaconVisionModifier beaconVis:
                    {
                        float rem = Mathf.Max(0f, beaconVis.Remaining);
                        int bonus = Mathf.RoundToInt(TohnoMansionEventState.BeaconVisionBonus);
                        int visCap = Mathf.RoundToInt(Mathf.Min(
                            Simulation.HeroVisionRange,
                            TohnoMansionEventState.ComputeCurrentVisionCap(world != null ? world.Rounds.TohnoMansionEvent.Elapsed : 0f)
                                + TohnoMansionEventState.BeaconVisionBonus));
                        results.Add(new HudBuffInfo
                        {
                            Key = "mansion-beacon-vision",
                            Kind = HudBuffKind.Buff,
                            Icon = null,
                            Glyph = "СВЕТ",
                            Badge = visCap.ToString(),
                            Remaining = rem,
                            Fraction = Mathf.Clamp01(rem / TohnoMansionEventState.BeaconBuffDuration),
                            Title = "Очаг света · Поместье Тоно",
                            Description = includeTooltipText
                                ? DescriptionBlocks.Create()
                                    .Summary("Свет канделябра пробивает ночной туман поместья и на миг проявляет силуэт ближайшего живого соперника.")
                                    .Stat("Личный обзор", $"{DescriptionBlocks.Val(visCap.ToString())} {DescriptionBlocks.Muted($"(+{bonus} к текущему лимиту)")}")
                                    .Stat("Длительность", DescriptionBlocks.Sec(TohnoMansionEventState.BeaconBuffDuration, "0.#"))
                                    .Stat("Внимание соперников", "вспышка и звон выдают комнату бойцам поблизости")
                                    .ToString()
                                : null,
                        });
                        break;
                    }
                    case BuildingRiftModifier riftMod when riftMod.HasActiveRifts:
                    {
                        float rem = Mathf.Max(0f, riftMod.Remaining);
                        var knifeIcon = ItemVisual.IconOf(ItemId.Nanatsuyoru);
                        results.Add(new HudBuffInfo
                        {
                            Key = "nanatsuyoru-building-rift",
                            Kind = HudBuffKind.Buff,
                            Icon = knifeIcon,
                            Glyph = knifeIcon == null ? "РАЗРЕЗ" : null,
                            Badge = null,
                            Remaining = rem,
                            Fraction = Mathf.Clamp01(rem / ItemCatalog.NanatsuyoruRiftDuration),
                            Title = "Разрез Нанацуёру",
                            Description = includeTooltipText
                                ? DescriptionBlocks.Create()
                                    .Summary("В здании Фуюки открыт скрытый проход: сквозь него могут проходить и совершать рывки владелец «Нанацуёру» и Сацудзинки с открытыми глазами.")
                                    .Stat("Длительность", DescriptionBlocks.Sec(ItemCatalog.NanatsuyoruRiftDuration, "0.#"))
                                    .ToString()
                                : null,
                        });
                        break;
                    }
                    case MansionBeaconHealModifier beaconHeal:
                    {
                        float rem = Mathf.Max(0f, beaconHeal.Remaining);
                        float totalDur = Mathf.Max(0.1f, beaconHeal.TotalDuration);
                        int pct = Mathf.RoundToInt(TohnoMansionEventState.BeaconHealFraction * 100f);
                        results.Add(new HudBuffInfo
                        {
                            Key = "mansion-beacon-heal",
                            Kind = HudBuffKind.Buff,
                            Icon = null,
                            Glyph = "ХИЛ",
                            Badge = $"+{pct}%",
                            Remaining = rem,
                            Fraction = Mathf.Clamp01(rem / totalDur),
                            Title = "Тепло канделябра · Исцеление",
                            Description = includeTooltipText
                                ? DescriptionBlocks.Create()
                                    .Summary($"Постепенно восстанавливает {DescriptionBlocks.Guard($"{pct}%")} от максимального здоровья за {DescriptionBlocks.Sec(totalDur, "0.#")}.")
                                    .Stat("Сброс", DescriptionBlocks.Ctrl("прерывается при получении любого урона"))
                                    .ToString()
                                : null,
                        });
                        break;
                    }
                    case MansionEventHeroModifier:
                    {
                        var mansionIcon = HudAssets.LoadTexture("Hud/tohno_eyes");
                        int ms = Mathf.RoundToInt(TohnoMansionEventState.HeroMoveSpeedBonus);
                        results.Add(new HudBuffInfo
                        {
                            Key = "mansion-event-ms",
                            Kind = HudBuffKind.Buff,
                            Icon = mansionIcon,
                            Glyph = mansionIcon == null ? "ПОМЕСТЬЕ" : null,
                            Badge = FormatPlus(ms),
                            Remaining = -1f,
                            Fraction = -1f,
                            Title = "Поместье Тоно",
                            Description = includeTooltipText
                                ? $"ФФА «Поместье Тоно» (все против всех): +{ms} к скорости передвижения; туман постепенно рассеивается (+{Mathf.RoundToInt(TohnoMansionEventState.VisionRecoveryPerSecond)} к обзору в секунду), а после гибели открывается обзор всего поместья. Последний выживший получает непередаваемый нож «Нанацуёру»; раунд не даёт очков команде."
                                : null,
                        });
                        break;
                    }
                    case ZenitsuStoredDamageModifier zStored when zStored.StoredDamage > 0.5f:
                    {
                        int dmg = Mathf.RoundToInt(zStored.StoredDamage);
                        float frac = zStored.PeakDamage > 0.5f ? Mathf.Clamp01(zStored.StoredDamage / zStored.PeakDamage) : 1f;
                        string desc = null;
                        if (includeTooltipText)
                        {
                            desc = zStored.DecayDelayRemaining > 0.05f
                                ? $"Накоплено {dmg} отложенного урона от способностей Зеницу. По команде атаки (A) Зеницу телепортируется с ударом молнии и нанесёт весь урон сразу. Спад 5%/с начнётся через {zStored.DecayDelayRemaining:0.0} с (нельзя развеять)."
                                : $"Накоплено {dmg} отложенного урона от способностей Зеницу (спадает по {Mathf.Max(1, Mathf.RoundToInt(zStored.DecayRatePerSecond))}/с). По команде атаки (A) Зеницу телепортируется с ударом молнии и нанесёт весь урон сразу (нельзя развеять).";
                        }
                        results.Add(new HudBuffInfo
                        {
                            Key = FormatIndexedKey("zenitsu-stored-dmg-", ZenitsuStoredKeys, -1, LargeZenitsuStoredKeys, zStored.Caster?.Id ?? -1),
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.ZenitsuDIcon,
                            Glyph = AbilityVisual.ZenitsuDIcon == null ? "РАЗРЯД" : null,
                            Badge = FormatInt(dmg),
                            Remaining = zStored.EstimatedSecondsRemaining,
                            Fraction = frac,
                            Title = "Громовой отпор",
                            Description = desc,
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
                    case WardModifier ward:
                    {
                        bool sentry = unit.Loadout == Loadouts.WardSentry || ward.TrueSightRadius > 0f;
                        var icon = ItemVisual.IconOf(sentry ? ItemId.WardSentry : ItemId.WardObserver);
                        results.Add(new HudBuffInfo
                        {
                            Key = "ward-lifetime",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "В" : null,
                            Remaining = ward.Remaining,
                            Fraction = ward.TotalDuration > 0f ? Mathf.Clamp01(ward.Remaining / ward.TotalDuration) : -1f,
                            Title = sentry ? "Sentry Ward" : "Observer Ward",
                            Description = includeTooltipText
                                ? (sentry
                                    ? $"Оставшееся время жизни варда. Раскрывает невидимых врагов в радиусе {ward.TrueSightRadius:0} u. Пропадает в конце раунда."
                                    : "Оставшееся время жизни варда. Даёт обзор вокруг точки установки. Пропадает в конце раунда.")
                                : null,
                        });
                        break;
                    }
                    default:
                    {
                        if (!TryCollectHassanModifier(world, unit, mod, results, includeTooltipText, viewer))
                            CollectHeroSpecificModifier(unit, mod, results, includeTooltipText, viewer);
                        break;
                    }
                }
            }
            CollectLeiHengAmmoBuff(unit, results, includeTooltipText);
            CollectMetalBatStatusBuffs(unit, results, includeTooltipText);
            CollectHeiStatusBuffs(world, unit, results, includeTooltipText, viewer);
            AddValencinaBuffs(world, unit, results, includeTooltipText, viewer);
            CollectHassanAbilityBuffs(unit, results, includeTooltipText);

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
                AddLiShuwenDBuffs(unit, results, liD, includeTooltipText);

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
                var directSrc = unit.DirectOnlySourceAbility;
                var directIcon = directSrc != null
                    ? AbilityVisual.For(directSrc, unit)?.IconTexture
                    : (unit.Kind == UnitKind.Master && unit.MasterState == MasterState.LenLastStand
                        ? AbilityVisual.LenFIcon
                        : null);
                results.Add(new HudBuffInfo
                {
                    Key = "direct-only",
                    Kind = HudBuffKind.Shield,
                    Icon = directIcon,
                    Glyph = directIcon == null ? "УКЛОН" : null,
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
                if (!ability.ShowsToggleBuffInHud || !ability.IsToggleOn(unit) || ability is IRightClickToggleAbility) continue;
                var vis = AbilityVisual.For(ability, unit);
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
                        ? (vis?.GetDescription(ability, world, unit) ?? "Альтернативный набор способностей активен.")
                        : null,
                });
            }

            if (unit.IsStunned)
            {
                Modifier stunSource = null;
                float stunRem = 0f;
                for (int i = 0; i < unit.Modifiers.Count; i++)
                {
                    var m = unit.Modifiers[i];
                    if (!m.Stuns) continue;
                    if (m.Remaining > stunRem || (stunSource == null && m.Remaining >= stunRem))
                    {
                        stunRem = m.Remaining;
                        stunSource = m;
                    }
                    else if (Mathf.Approximately(m.Remaining, stunRem) && stunSource != null && !(stunSource is StunModifier) && m is StunModifier)
                    {
                        stunSource = m;
                    }
                }
                var stunIcon = ResolveModifierSourceIcon(world, stunSource);
                if (stunIcon == null)
                {
                    for (int i = 0; i < unit.Modifiers.Count; i++)
                    {
                        var m = unit.Modifiers[i];
                        if (!m.Stuns || m == stunSource) continue;
                        stunIcon = ResolveModifierSourceIcon(world, m);
                        if (stunIcon != null) break;
                    }
                }
                results.Add(new HudBuffInfo
                {
                    Key = "stun",
                    Kind = HudBuffKind.Debuff,
                    Icon = stunIcon,
                    Glyph = stunIcon == null ? "СТАН" : null,
                    Badge = "СТАН",
                    Remaining = stunRem,
                    Fraction = -1f,
                    Title = "Оглушение",
                    Description = includeTooltipText
                        ? "Герой не может двигаться, поворачиваться и применять способности."
                        : null,
                });
            }

            if (world.GlobalTimeScale < 0.999f && unit.TimeScale < 0.999f
                && IkkiComboTimeSlowModifier.Of(unit) == null && !IsRohanTimeStopOwner(unit))
            {
                if (HasActiveRohanTimeStop(world))
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "global-time-stop",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.RohanGIcon,
                        Glyph = AbilityVisual.RohanGIcon == null ? "СТОП" : null,
                        Badge = "СТОП",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Остановка времени",
                        Description = includeTooltipText
                            ? "Время остановлено."
                            : null,
                    });
                }
                else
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

            if (DuelHorseMotivationModifier.Of(unit) is DuelHorseMotivationModifier horseMod)
            {
                var horseIcon = HudAssets.LoadTexture("wc3/bq-8");
                results.Add(new HudBuffInfo
                {
                    Key = "duel-horse-motivation",
                    Kind = HudBuffKind.Buff,
                    Icon = horseIcon,
                    Glyph = horseIcon == null ? "+15" : null,
                    Badge = "+15",
                    Remaining = horseMod.Remaining,
                    Fraction = Mathf.Clamp01(horseMod.Remaining / DuelState.HorseBuffDuration),
                    Title = "Мотивация коня",
                    Description = includeTooltipText
                        ? $"Конь одобряет: +{DuelState.HorseAllStatsBonus:0} ко всем характеристикам."
                        : null,
                });
            }

            if (DuelHorseDisrespectModifier.Of(unit) is DuelHorseDisrespectModifier disrespectMod)
            {
                var disrespectIcon = HudAssets.LoadTexture("wc3/bq-2");
                results.Add(new HudBuffInfo
                {
                    Key = "duel-horse-disrespect",
                    Kind = HudBuffKind.Debuff,
                    Icon = disrespectIcon,
                    Glyph = disrespectIcon == null ? "-15" : null,
                    Badge = "-15",
                    Remaining = disrespectMod.Remaining,
                    Fraction = Mathf.Clamp01(disrespectMod.Remaining / DuelState.HorseBuffDuration),
                    Title = "Дизреспект коня",
                    Description = includeTooltipText
                        ? $"Конь не одобряет: −{DuelState.HorseAllStatsBonus:0} ко всем характеристикам (нельзя развеять)."
                        : null,
                });
            }

            if (DuelKneeBrokenModifier.Of(unit) is DuelKneeBrokenModifier kneeMod)
            {
                var kneeIcon = HudAssets.LoadTextureFallback("Hud/duel_assassin_icon", "Hud/li_shuwen_t");
                results.Add(new HudBuffInfo
                {
                    Key = "duel-knee-broken",
                    Kind = HudBuffKind.Debuff,
                    Icon = kneeIcon,
                    Glyph = kneeIcon == null ? "-100" : null,
                    Badge = "-100",
                    Remaining = kneeMod.Remaining,
                    Fraction = Mathf.Clamp01(kneeMod.Remaining / DuelState.AssassinSlowDuration),
                    Title = "Сломанные колени",
                    Description = includeTooltipText
                        ? $"Удар специально обученного ассасина: −{DuelState.AssassinSlowAmount:0} к скорости передвижения и полное раскрытие цели для врагов (нельзя развеять)."
                        : null,
                });
            }

            if (DuelIntrusionModifier.Of(unit) is DuelIntrusionModifier intrMod)
            {
                var intrIcon = ItemVisual.IconOf(ItemId.DuelTagIn);
                results.Add(new HudBuffInfo
                {
                    Key = "duel-tag-in",
                    Kind = HudBuffKind.Buff,
                    Icon = intrIcon,
                    Glyph = intrIcon == null ? "ВРЫВ" : null,
                    Badge = "ВРЫВ",
                    Remaining = intrMod.Remaining,
                    Fraction = Mathf.Clamp01(intrMod.Remaining / DuelState.TagInDuration),
                    Title = "Врыв на арену",
                    Description = includeTooltipText
                        ? "Союзник вмешался в дуэль на 3 с; по окончании времени вернётся в комнату ожидания."
                        : null,
                });
            }

            if (world != null && world.Rounds.PepsimanRace.IsActive)
            {
                float ignoreRem = world.Rounds.PepsimanRace.GetHeroIgnoreRemaining(unit.Id);
                if (ignoreRem > 0.05f)
                {
                    var pepsiCanIcon = HudAssets.LoadTexture("Hud/item_pepsi_can");
                    results.Add(new HudBuffInfo
                    {
                        Key = "pepsiman-pepsi-ignore",
                        Kind = HudBuffKind.Buff,
                        Icon = pepsiCanIcon,
                        Glyph = pepsiCanIcon == null ? "ПЕПСИ" : null,
                        Remaining = ignoreRem,
                        Fraction = Mathf.Clamp01(ignoreRem / PepsimanRaceState.PepsiIgnoreDuration),
                        Title = "Игнор Пепсимена",
                        Description = includeTooltipText
                            ? $"Вы угостили Пепсимена синей банкой — он полностью игнорирует вас и не берёт в цель ({ignoreRem:0.0} с)."
                            : null,
                    });
                }
            }

            if (PepsimanColaMarkModifier.Of(unit) is PepsimanColaMarkModifier colaMark)
            {
                var colaIcon = HudAssets.LoadTexture("Hud/item_cola_can");
                results.Add(new HudBuffInfo
                {
                    Key = "pepsiman-cola-mark",
                    Kind = HudBuffKind.Debuff,
                    Icon = colaIcon,
                    Glyph = colaIcon == null ? "КОЛА" : null,
                    Remaining = colaMark.Remaining,
                    Fraction = Mathf.Clamp01(colaMark.Remaining / PepsimanRaceState.ColaMarkDuration),
                    Title = "Метка Колы",
                    Description = includeTooltipText
                        ? $"Пепсимен в ярости охотится на вас со скоростью {PepsimanRaceState.EnragedSpeed:0} и наносит {PepsimanRaceState.EnragedTackleDamage:0} чистого урона при таране ({colaMark.Remaining:0.0} с). Раскрывает в тумане войны. Бросок банки Пепси в Пепсимена снимает метку."
                        : null,
                });
            }

            if (PepsimanEventHeroModifier.Of(unit) is PepsimanEventHeroModifier pepsiEventMod)
            {
                bool hasCan = false;
                for (int s = 0; s < unit.Inventory.Length; s++)
                {
                    if (!unit.Inventory[s].IsEmpty && ItemCatalog.IsPepsimanEventCan(unit.Inventory[s].Id))
                    {
                        hasCan = true;
                        break;
                    }
                }
                if (hasCan)
                {
                    var pepsiIcon = HudAssets.LoadTexture("Hud/event_pepsiman");
                    results.Add(new HudBuffInfo
                    {
                        Key = "pepsiman-event-hero",
                        Kind = HudBuffKind.Buff,
                        Icon = pepsiIcon,
                        Glyph = pepsiIcon == null ? "ПЕПСИ" : null,
                        Remaining = -1f,
                        Fraction = pepsiEventMod.RecentDamage > 0.5f
                            ? Mathf.Clamp01(pepsiEventMod.RecentDamage / PepsimanRaceState.CanDropDamageThreshold)
                            : -1f,
                        Title = "Носитель банки",
                        Description = includeTooltipText
                            ? $"При получении {PepsimanRaceState.CanDropDamageThreshold:0} урона от врагов за {PepsimanRaceState.CanDropDamageWindow:0.#} с из инвентаря на землю выпадает случайная банка Пепси или Колы (урон Пепсимена не учитывается; {pepsiEventMod.RecentDamage:0}/{PepsimanRaceState.CanDropDamageThreshold:0})."
                            : null,
                    });
                }
            }

            if (ZenitsuD.Of(unit) is ZenitsuD zd && ZenitsuTalents.HasThunderRetaliation(unit) && zd.ExecuteCooldownRemaining > 0.05f)
            {
                results.Add(new HudBuffInfo
                {
                    Key = "zenitsu-execute-cd",
                    Kind = HudBuffKind.Debuff,
                    Icon = AbilityVisual.ZenitsuDIcon,
                    Glyph = AbilityVisual.ZenitsuDIcon == null ? "РАЗРЯД" : null,
                    Badge = "КД",
                    Remaining = zd.ExecuteCooldownRemaining,
                    Fraction = Mathf.Clamp01(zd.ExecuteCooldownRemaining / ZenitsuTalents.RetaliationExecuteCooldown),
                    Title = "Громовой отпор — телепорт",
                    Description = includeTooltipText
                        ? $"Перезарядка телепорта с разрядкой накопленного урона ({zd.ExecuteCooldownRemaining:0.0} с). Обычные способности и метки D продолжают накапливать урон на врагах."
                        : null,
                });
            }

            CollectIkkiAbilityBuffs(unit, results, includeTooltipText);
            CollectBillyAbilityBuffs(unit, results, includeTooltipText);
            CollectRohanAbilityBuffs(unit, results, includeTooltipText);
            CollectKiraAbilityBuffs(world, unit, results, includeTooltipText, viewer);
            CollectRicardoModifiers(unit, results, includeTooltipText);
            CollectMasterModifiers(world, unit, results, includeTooltipText);
            for (int u = 0; u < world.Units.Count; u++)
            {
                var other = world.Units[u];
                if (other == null || world.AreAllies(other, unit)) continue;
                for (int a = 0; a < other.Abilities.Count; a++)
                {
                    var ability = other.Abilities[a];
                    if (!ability.HasTargetMark(other, unit.Id, out float markRem)) continue;
                    var vis = AbilityVisual.For(ability);
                    var icon = (vis?.Mark ?? vis)?.IconTexture;
                    results.Add(new HudBuffInfo
                    {
                        Key = FormatMarkKey(other.Id, a),
                        Kind = HudBuffKind.Debuff,
                        Icon = icon,
                        Glyph = icon == null ? "МЕТКА" : null,
                        Badge = "МЕТКА",
                        Remaining = markRem,
                        Fraction = -1f,
                        CombatLevel = ability.EffectiveCombatLevel(other),
                        Title = vis?.Mark?.Title ?? FormatMarkTitle(vis?.Title),
                        Description = !includeTooltipText ? null : vis?.Mark != null ? vis.Mark.GetDescription(ability, other) : markRem > 0f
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
