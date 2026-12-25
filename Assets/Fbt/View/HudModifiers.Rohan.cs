using System.Collections.Generic;
using System.Text;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class HudModifiers
    {
        static readonly string[] RohanSlotKeyLabels = { "Q", "W", "E", "D", "F", "R", "T", "G" };
        static readonly string[,] RohanSlotPairBadges = BuildRohanSlotPairBadges();
        static readonly string RohanBeneficialSafetyBadge = $"-{RohanTalents.BeneficialArtSafetyLockDamageReductionPercent:0}%";
        static readonly string[] RohanSafetyLockKeys = BuildIndexedKeys("rohan-safety-lock-", 0, 32);
        static readonly Dictionary<int, string> LargeRohanSafetyLockKeys = new Dictionary<int, string>(16);
        static readonly Dictionary<string, string> RohanSafetyLockTitles = new Dictionary<string, string>(16);
        static readonly Dictionary<(int, byte, byte, int), string> RohanWrittenRuleKeys = new Dictionary<(int, byte, byte, int), string>(32);
        static readonly Dictionary<(int, byte, byte, int), string> RohanAllyRuleKeys = new Dictionary<(int, byte, byte, int), string>(32);
        static readonly string[] RohanWrittenSlotTitles = { null, "Запись Heaven's Door · I", "Запись Heaven's Door · II", "Запись Heaven's Door · III" };
        static readonly string[] RohanAllySlotTitles = { null, "Благословение · I", "Благословение · II", "Благословение · III" };
        static readonly Dictionary<(byte, byte), string> RohanWrittenRuleTitles = new Dictionary<(byte, byte), string>(32);
        static readonly Dictionary<(byte, byte), string> RohanAllyRuleTitles = new Dictionary<(byte, byte), string>(32);
        static readonly string[] RohanCmdKeys = BuildIndexedKeys("rohan-cmd-", 0, 32);
        static readonly Dictionary<int, string> LargeRohanCmdKeys = new Dictionary<int, string>(16);
        static readonly string[] RohanHarmfulArtTitles = BuildRohanHarmfulArtTitles();

        static string[,] BuildRohanSlotPairBadges()
        {
            int n = RohanSlotKeyLabels.Length;
            var arr = new string[n, n];
            for (int a = 0; a < n; a++)
                for (int b = 0; b < n; b++)
                    arr[a, b] = RohanSlotKeyLabels[a] + "," + RohanSlotKeyLabels[b];
            return arr;
        }

        static string[] BuildRohanHarmfulArtTitles()
        {
            int max = RohanTalents.HarmfulArtKillStacks;
            var arr = new string[max + 1];
            for (int i = 0; i <= max; i++)
                arr[i] = $"Искусство во вред · {i}/{max}";
            return arr;
        }

        static string FormatRohanSlotPair(int firstHudSlot, int secondHudSlot) =>
            (uint)firstHudSlot < (uint)RohanSlotKeyLabels.Length && (uint)secondHudSlot < (uint)RohanSlotKeyLabels.Length
                ? RohanSlotPairBadges[firstHudSlot, secondHudSlot]
                : $"{FormatRohanSlotKey(firstHudSlot)},{FormatRohanSlotKey(secondHudSlot)}";

        static string FormatRohanSafetyLockTitle(string protectedName)
        {
            if (string.IsNullOrEmpty(protectedName)) return "Предохранитель";
            if (RohanSafetyLockTitles.TryGetValue(protectedName, out var cached)) return cached;
            if (RohanSafetyLockTitles.Count >= 64) RohanSafetyLockTitles.Clear();
            return RohanSafetyLockTitles[protectedName] = "Предохранитель · " + protectedName;
        }

        static string FormatRohanWrittenRuleKey(int casterId, byte cond, byte eff, int ruleSlot)
        {
            var key = (casterId, cond, eff, ruleSlot);
            if (RohanWrittenRuleKeys.TryGetValue(key, out var cached)) return cached;
            if (RohanWrittenRuleKeys.Count >= 256) RohanWrittenRuleKeys.Clear();
            return RohanWrittenRuleKeys[key] = $"rohan-written-rule-{casterId}-{cond}-{eff}-{ruleSlot}";
        }

        static string FormatRohanAllyRuleKey(int casterId, byte cond, byte eff, int ruleSlot)
        {
            var key = (casterId, cond, eff, ruleSlot);
            if (RohanAllyRuleKeys.TryGetValue(key, out var cached)) return cached;
            if (RohanAllyRuleKeys.Count >= 256) RohanAllyRuleKeys.Clear();
            return RohanAllyRuleKeys[key] = $"rohan-ally-rule-{casterId}-{cond}-{eff}-{ruleSlot}";
        }

        static string FormatRohanWrittenRuleTitle(bool isCasterTeam, int ruleSlot, byte condId, byte effId, string condTitle, string effTitle)
        {
            if (isCasterTeam && (uint)ruleSlot < (uint)RohanWrittenSlotTitles.Length && RohanWrittenSlotTitles[ruleSlot] != null)
                return RohanWrittenSlotTitles[ruleSlot];
            var pair = (condId, effId);
            if (RohanWrittenRuleTitles.TryGetValue(pair, out var cached)) return cached;
            if (RohanWrittenRuleTitles.Count >= 128) RohanWrittenRuleTitles.Clear();
            return RohanWrittenRuleTitles[pair] = $"Правило: {condTitle} → {effTitle}";
        }

        static string FormatRohanAllyRuleTitle(int ruleSlot, byte condId, byte effId, string condTitle, string effTitle)
        {
            if ((uint)ruleSlot < (uint)RohanAllySlotTitles.Length && RohanAllySlotTitles[ruleSlot] != null)
                return RohanAllySlotTitles[ruleSlot];
            var pair = (condId, effId);
            if (RohanAllyRuleTitles.TryGetValue(pair, out var cached)) return cached;
            if (RohanAllyRuleTitles.Count >= 128) RohanAllyRuleTitles.Clear();
            return RohanAllyRuleTitles[pair] = $"Благословение: {condTitle} → {effTitle}";
        }

        internal static bool TryGetPersonalMark(Unit target, Unit viewer, out int stacks, out int required,
            out float remaining, out float duration)
        {
            stacks = required = 0;
            remaining = duration = 0f;
            if (viewer == null || target == null || !target.IsAlive || !viewer.IsHostile(target))
                return false;
            // The local hero and drawn enemy can belong to different timeline snapshots.
            for (int i = 0; i < target.Modifiers.Count; i++)
            {
                if (target.Modifiers[i] is not RohanPaperMarkModifier mark || mark.Caster?.Id != viewer.Id
                    || mark.Hits <= 0 || mark.Remaining <= 0f || RohanQ.Of(mark.Caster) is not RohanQ q)
                    continue;
                stacks = mark.Hits;
                required = q.HitsRequired;
                remaining = mark.Remaining;
                duration = mark.TotalDuration;
                return true;
            }
            return false;
        }

        internal static bool TryGetOverheadRippedPages(Unit unit, Unit viewer,
            out int stacks, out int maxStacks, out Texture2D icon, out int tier)
        {
            stacks = 0;
            maxStacks = 0;
            icon = null;
            tier = 0;
            if (unit == null || !unit.IsAlive) return false;

            int best = 0;
            var mods = unit.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                if (mods[i] is not RohanHarmfulArtModifier harmful || harmful.Stacks <= 0)
                    continue;

                // Visible to the affected enemy themselves, the Rohan who ripped the pages, and spectators.
                bool visible = viewer == null
                    || unit.Id == viewer.Id
                    || (harmful.Caster != null && harmful.Caster.Id == viewer.Id);
                if (!visible) continue;

                if (harmful.Stacks > best)
                    best = harmful.Stacks;
            }

            if (best <= 0) return false;
            stacks = Mathf.Clamp(best, 1, RohanTalents.HarmfulArtKillStacks);
            maxStacks = RohanTalents.HarmfulArtKillStacks;
            icon = AbilityVisual.RohanEIcon;
            tier = stacks >= 6 ? 2 : stacks >= 3 ? 1 : 0;
            return true;
        }

        static bool TryCollectRohanModifier(Unit unit, Modifier m, List<HudBuffInfo> results, bool includeTooltipText, Unit viewer = null)
        {
            switch (m)
            {
                case RohanPaperMarkModifier mark:
                {
                    var q = RohanQ.Of(mark.Caster);
                    if (q == null || mark.Hits <= 0) return true;
                    bool empowered = mark.Hits >= q.HitsRequired;
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-paper-mark",
                        Kind = HudBuffKind.Debuff,
                        Icon = empowered ? (AbilityVisual.RohanEmpoweredQIcon ?? AbilityVisual.RohanQIcon) : AbilityVisual.RohanQIcon,
                        Glyph = AbilityVisual.RohanQIcon == null ? "ЛИСТ" : null,
                        Badge = FormatTimes(mark.Hits),
                        Remaining = mark.Remaining,
                        Fraction = mark.TotalDuration > 0f ? Mathf.Clamp01(mark.Remaining / mark.TotalDuration) : -1f,
                        Title = empowered ? "Бумажная метка · усиленная Q" : "Бумажная метка",
                        Description = !includeTooltipText ? null : empowered
                            ? $"Пока Рохан видит цель в радиусе {q.EmpoweredRange:0}, захват заменяет обе версии Q. Метку можно развеять."
                            : $"Попаданий листом — {mark.Hits}/{q.HitsRequired}. Каждое попадание обновляет метку. Полная метка позволяет захватить цель с расстояния до {q.EmpoweredRange:0}. Метку можно развеять.",
                    });
                    return true;
                }
                case RohanRippedPageModifier ripped:
                {
                    int count = ripped.Count;
                    if (count <= 0) return true;

                    float maxRem = 0f;
                    float maxRemTotal = 0f;
                    int firstHudSlot = -1;
                    int secondHudSlot = -1;

                    for (int i = 0; i < count; i++)
                    {
                        if (!ripped.TryGetSlot(i, out _, out int hudSlot, out float rem, out float total))
                            continue;
                        if (firstHudSlot < 0) firstHudSlot = hudSlot;
                        else if (secondHudSlot < 0) secondHudSlot = hudSlot;
                        if (rem > maxRem)
                        {
                            maxRem = rem;
                            maxRemTotal = total;
                        }
                    }

                    string badge;
                    if (count == 1)
                        badge = FormatRohanSlotKey(firstHudSlot);
                    else if (count == 2)
                        badge = FormatRohanSlotPair(firstHudSlot, secondHudSlot);
                    else
                        badge = FormatTimes(count);

                    string desc = null;
                    if (includeTooltipText)
                    {
                        var sb = new StringBuilder(128);
                        sb.Append(count == 1
                            ? "Вырвана страница со способностью: "
                            : "Вырваны страницы со способностями: ");
                        bool wroteAny = false;
                        for (int i = 0; i < count; i++)
                        {
                            if (!ripped.TryGetSlot(i, out int abilityIndex, out int hudSlot, out float rem, out _))
                                continue;
                            if (wroteAny) sb.Append(", ");
                            wroteAny = true;
                            sb.Append(FormatRohanSlotKey(hudSlot));
                            if (unit != null && abilityIndex >= 0 && abilityIndex < unit.Abilities.Count)
                            {
                                string title = AbilityVisual.For(unit.Abilities[abilityIndex], unit)?.Title;
                                if (!string.IsNullOrEmpty(title))
                                {
                                    sb.Append(" («");
                                    sb.Append(title);
                                    sb.Append("»)");
                                }
                            }
                            sb.Append(" — ");
                            sb.Append(rem.ToString("0.0"));
                            sb.Append(" с");
                        }
                        sb.Append(". Отключённые способности нельзя применять до возвращения страниц (можно снять развеиванием).");
                        if (ripped.Caster != null && RohanTalents.HasRippedPageSlow(ripped.Caster))
                        {
                            float totalSlow = RohanTalents.RippedPageSlowPerPage * count;
                            sb.Append($" Замедление передвижения: −{totalSlow:0}%.");
                        }
                        desc = sb.ToString();
                    }

                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-ripped-page",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.RohanEIcon,
                        Glyph = AbilityVisual.RohanEIcon == null ? "ЛИСТ" : null,
                        Badge = badge,
                        Remaining = maxRem,
                        Fraction = maxRemTotal > 0f ? Mathf.Clamp01(maxRem / maxRemTotal) : -1f,
                        Title = count == 1 ? "Вырванная страница" : "Вырванные страницы",
                        Description = desc,
                    });
                    return true;
                }
                case RohanSafetyLockModifier safetyLock:
                {
                    bool protectsOther = safetyLock.ProtectedUnitId >= 0
                        && (safetyLock.Caster == null || safetyLock.ProtectedUnitId != safetyLock.Caster.Id);
                    string protectedName = null;
                    if (protectsOther)
                    {
                        Unit protectedUnit = viewer != null && viewer.Id == safetyLock.ProtectedUnitId
                            ? viewer
                            : CommandBookPanel.LastActiveWorld?.GetUnit(safetyLock.ProtectedUnitId);
                        if (protectedUnit != null)
                            protectedName = HeroVisual.For(protectedUnit.Loadout)?.ShortName;
                    }
                    bool beneficial = safetyLock.Caster != null && RohanTalents.HasBeneficialArt(safetyLock.Caster);
                    string desc = null;
                    if (includeTooltipText)
                    {
                        string targetPhrase = !protectsOther
                            ? "Кишибе Рохана"
                            : (!string.IsNullOrEmpty(protectedName) ? $"героя {protectedName}" : "защищённого союзника");
                        desc = $"Нельзя атаковать {targetPhrase} и применять направленные на него или затрагивающие его способности по площади; снаряды и рывки проходят сквозь него без вреда (можно снять развеиванием).";
                        if (beneficial)
                            desc += $" Весь исходящий урон снижен на {RohanTalents.BeneficialArtSafetyLockDamageReductionPercent:0}%.";
                    }
                    results.Add(new HudBuffInfo
                    {
                        Key = protectsOther
                            ? FormatIndexedKey("rohan-safety-lock-", RohanSafetyLockKeys, 0, LargeRohanSafetyLockKeys, safetyLock.ProtectedUnitId)
                            : "rohan-safety-lock",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.RohanRIcon,
                        Glyph = AbilityVisual.RohanRIcon == null ? "ЗАПР" : null,
                        Badge = beneficial ? RohanBeneficialSafetyBadge : "✕",
                        Remaining = safetyLock.Remaining,
                        Fraction = safetyLock.TotalDuration > 0f
                            ? Mathf.Clamp01(safetyLock.Remaining / safetyLock.TotalDuration)
                            : -1f,
                        Title = protectsOther ? FormatRohanSafetyLockTitle(protectedName) : "Предохранитель",
                        Description = desc,
                    });
                    return true;
                }
                case RohanInspirationModifier inspiration:
                {
                    int ms = Mathf.RoundToInt(inspiration.MoveSpeedBonusValue);
                    int stats = Mathf.RoundToInt(inspiration.AllStatsBonusValue);
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-inspiration",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.RohanFIcon,
                        Glyph = AbilityVisual.RohanFIcon == null ? "ВДОХ" : null,
                        Badge = FormatPlus(stats),
                        Remaining = inspiration.Remaining,
                        Fraction = inspiration.TotalDuration > 0f
                            ? Mathf.Clamp01(inspiration.Remaining / inspiration.TotalDuration)
                            : -1f,
                        Title = "Вдохновение",
                        Description = includeTooltipText
                            ? $"+{ms} к скорости передвижения и +{stats} ко всем характеристикам (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case RohanArtBookModifier artBook:
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-art-book",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.RohanTIcon,
                        Glyph = AbilityVisual.RohanTIcon == null ? "КНИГ" : null,
                        Badge = "✕",
                        Remaining = artBook.Remaining,
                        Fraction = artBook.TotalDuration > 0f
                            ? Mathf.Clamp01(artBook.Remaining / artBook.TotalDuration)
                            : -1f,
                        Title = "Обращён в книгу",
                        Description = includeTooltipText
                            ? "Лицо обращено в книгу: безмолвие (нельзя применять способности) и блокировка предметов. Можно снять развеиванием Мастера."
                            : null,
                    });
                    return true;
                }
                case RohanArtSlowModifier artSlow:
                {
                    int pct = Mathf.RoundToInt(artSlow.SlowPercent);
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-art-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.RohanTIcon,
                        Glyph = AbilityVisual.RohanTIcon == null ? "ЗАМ" : null,
                        Badge = FormatMinusPct(pct),
                        Remaining = -1f,
                        Fraction = -1f,
                        Title = "Бессмертное искусство",
                        Description = includeTooltipText
                            ? $"Скорость передвижения и скорость рывков снижены на {pct}% в зоне действия «Behold my beautiful art!»."
                            : null,
                    });
                    return true;
                }
                case RohanThrowSlowModifier throwSlow:
                {
                    int pct = Mathf.RoundToInt(throwSlow.SlowPercent);
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-throw-slow",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.RohanWIcon,
                        Glyph = AbilityVisual.RohanWIcon == null ? "ЗАМ" : null,
                        Badge = FormatMinusPct(pct),
                        Remaining = throwSlow.Remaining,
                        Fraction = throwSlow.TotalDuration > 0f
                            ? Mathf.Clamp01(throwSlow.Remaining / throwSlow.TotalDuration)
                            : -1f,
                        Title = "За шкирку",
                        Description = includeTooltipText
                            ? $"Скорость передвижения снижена на {pct}% после броска Heaven's Door (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case RohanWrittenRuleModifier written:
                {
                    bool isCasterTeam = viewer == null || written.Caster == null || viewer.IsAlly(written.Caster);
                    string slotRoman = written.RuleSlot switch { 1 => "I", 2 => "II", 3 => "III", _ => null };
                    var cond = CommandBookPanel.GetCondition((byte)written.Condition);
                    var eff = CommandBookPanel.GetEffect((byte)written.Effect);
                    string desc = null;
                    if (includeTooltipText)
                    {
                        var book = RohanStandController.Of(written.Caster);
                        string ruleText = CommandBookPanel.FormatFullRuleLine(
                            book, (byte)written.Condition, (byte)written.Effect, (byte)written.Power, written.Caster);
                        desc = $"{ruleText}.";
                        if (written.ArmRemaining > 0f)
                            desc += $" Проверка начнётся через {DescriptionBlocks.Sec(written.ArmRemaining, "0.0")}.";
                        if (isCasterTeam && !written.SeenByCaster)
                            desc += " Ожидает, пока цель хотя бы раз окажется в поле зрения.";
                    }
                    var condIcon = CommandBookArt.GetConditionIcon((byte)written.Condition) ?? AbilityVisual.RohanDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = FormatRohanWrittenRuleKey(written.Caster?.Id ?? 0, (byte)written.Condition, (byte)written.Effect, written.RuleSlot),
                        Kind = HudBuffKind.Debuff,
                        Icon = condIcon,
                        Glyph = condIcon == null ? "ТЕТР" : null,
                        Badge = isCasterTeam ? (slotRoman ?? eff.Badge) : eff.Badge,
                        Remaining = -1f,
                        Fraction = -1f,
                        Title = FormatRohanWrittenRuleTitle(isCasterTeam, written.RuleSlot, (byte)written.Condition, (byte)written.Effect, cond.ShortTitle, eff.ShortTitle),
                        Description = desc,
                    });
                    return true;
                }
                case RohanAllyRuleModifier allyRule:
                {
                    if (viewer != null && allyRule.Caster != null && !viewer.IsAlly(allyRule.Caster))
                        return true;
                    string slotRoman = allyRule.RuleSlot switch { 1 => "I", 2 => "II", 3 => "III", _ => null };
                    var cond = CommandBookPanel.GetCondition((byte)allyRule.Condition, ally: true);
                    var eff = CommandBookPanel.GetEffect((byte)allyRule.Effect, ally: true);
                    string desc = null;
                    if (includeTooltipText)
                    {
                        var book = RohanStandController.Of(allyRule.Caster);
                        string ruleText = CommandBookPanel.FormatFullRuleLine(
                            book, (byte)allyRule.Condition, (byte)allyRule.Effect, (byte)allyRule.Power, ally: true, allyRule.Caster);
                        desc = $"{ruleText}.";
                        if (allyRule.ArmRemaining > 0f)
                            desc += $" Проверка начнётся через {DescriptionBlocks.Sec(allyRule.ArmRemaining, "0.0")}.";
                    }
                    var condIcon = CommandBookArt.GetConditionIcon((byte)allyRule.Condition) ?? AbilityVisual.RohanDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = FormatRohanAllyRuleKey(allyRule.Caster?.Id ?? 0, (byte)allyRule.Condition, (byte)allyRule.Effect, allyRule.RuleSlot),
                        Kind = HudBuffKind.Buff,
                        Icon = condIcon,
                        Glyph = condIcon == null ? "БЛАГ" : null,
                        Badge = slotRoman ?? eff.Badge,
                        Remaining = -1f,
                        Fraction = -1f,
                        Title = FormatRohanAllyRuleTitle(allyRule.RuleSlot, (byte)allyRule.Condition, (byte)allyRule.Effect, cond.ShortTitle, eff.ShortTitle),
                        Description = desc,
                    });
                    return true;
                }
                case RohanPlotArmorModifier plotArmor:
                {
                    int cur = Mathf.CeilToInt(plotArmor.Barrier);
                    int max = Mathf.CeilToInt(plotArmor.MaxBarrier);
                    var icon = CommandBookArt.GetAllyEffectIcon((byte)RohanAllyEffect.PlotArmor) ?? AbilityVisual.RohanDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-plot-armor",
                        Kind = HudBuffKind.Shield,
                        Icon = icon,
                        Glyph = icon == null ? "БРН" : null,
                        Badge = cur > 0 ? FormatInt(cur) : "БРН",
                        Remaining = plotArmor.Remaining,
                        Fraction = plotArmor.TotalDuration > 0f
                            ? Mathf.Clamp01(plotArmor.Remaining / plotArmor.TotalDuration)
                            : -1f,
                        Title = "Сюжетная броня",
                        Description = includeTooltipText
                            ? $"Барьер поглощает любой урон: {cur}/{max} (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case RohanWAllyBarrierModifier wBarrier:
                {
                    int cur = Mathf.CeilToInt(wBarrier.Barrier);
                    int max = Mathf.CeilToInt(wBarrier.MaxBarrier);
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-w-ally-barrier",
                        Kind = HudBuffKind.Shield,
                        Icon = AbilityVisual.RohanWIcon,
                        Glyph = AbilityVisual.RohanWIcon == null ? "БАР" : null,
                        Badge = cur > 0 ? FormatInt(cur) : "БАР",
                        Remaining = wBarrier.Remaining,
                        Fraction = wBarrier.TotalDuration > 0f
                            ? Mathf.Clamp01(wBarrier.Remaining / wBarrier.TotalDuration)
                            : -1f,
                        Title = "Барьер Heaven's Door",
                        Description = includeTooltipText
                            ? $"Барьер после броска Heaven's Door поглощает любой урон: {cur}/{max} (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case RohanProtagonistModifier protagonist:
                {
                    int stats = Mathf.RoundToInt(protagonist.AllStatsBonusValue);
                    var icon = CommandBookArt.GetAllyEffectIcon((byte)RohanAllyEffect.Protagonist) ?? AbilityVisual.RohanFIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-protagonist",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "ГЕР" : null,
                        Badge = protagonist.LevelChargeAvailable ? FormatPlusLvl(protagonist.LevelBonusValue) : FormatPlus(stats),
                        Remaining = protagonist.Remaining,
                        Fraction = protagonist.TotalDuration > 0f
                            ? Mathf.Clamp01(protagonist.Remaining / protagonist.TotalDuration)
                            : -1f,
                        Title = "Протагонист",
                        Description = includeTooltipText
                            ? (protagonist.LevelChargeAvailable
                                ? $"+{stats} ко всем характеристикам и +{protagonist.LevelBonusValue} LVL к следующему боевому умению или рывку (заряд активен; можно снять развеиванием)."
                                : $"+{stats} ко всем характеристикам (заряд +{protagonist.LevelBonusValue} LVL уже израсходован; можно снять развеиванием).")
                            : null,
                    });
                    return true;
                }
                case RohanMontageModifier montage:
                {
                    int ms = Mathf.RoundToInt(montage.MoveSpeedBonusValue);
                    var icon = CommandBookArt.GetAllyEffectIcon((byte)RohanAllyEffect.Montage) ?? AbilityVisual.RohanDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-montage",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "МНТ" : null,
                        Badge = FormatTimesRate(montage.CooldownRate),
                        Remaining = montage.Remaining,
                        Fraction = montage.TotalDuration > 0f
                            ? Mathf.Clamp01(montage.Remaining / montage.TotalDuration)
                            : -1f,
                        Title = "Монтаж",
                        Description = includeTooltipText
                            ? $"Перезарядка способностей ускорена в {montage.CooldownRate:0.#}×, скорость передвижения увеличена на +{ms} (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case RohanSecondWindModifier secondWind:
                {
                    int pct = Mathf.RoundToInt(secondWind.LifestealFraction * 100f);
                    var icon = CommandBookArt.GetAllyEffectIcon((byte)RohanAllyEffect.SecondWind) ?? AbilityVisual.RohanDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-second-wind",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "ДЫХ" : null,
                        Badge = FormatPct(pct),
                        Remaining = secondWind.Remaining,
                        Fraction = secondWind.TotalDuration > 0f
                            ? Mathf.Clamp01(secondWind.Remaining / secondWind.TotalDuration)
                            : -1f,
                        Title = "Второе дыхание",
                        Description = includeTooltipText
                            ? $"Восстанавливает здоровье в размере {pct}% от наносимого вражеским героям урона (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case RohanOffscreenModifier offscreen:
                {
                    int msPct = Mathf.RoundToInt(offscreen.MoveSpeedBonusPercent);
                    var icon = CommandBookArt.GetAllyEffectIcon((byte)RohanAllyEffect.Offscreen) ?? AbilityVisual.RohanDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-offscreen",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "КАДР" : null,
                        Badge = FormatPlusPct(msPct),
                        Remaining = offscreen.Remaining,
                        Fraction = offscreen.TotalDuration > 0f
                            ? Mathf.Clamp01(offscreen.Remaining / offscreen.TotalDuration)
                            : -1f,
                        Title = "За кадром",
                        Description = includeTooltipText
                            ? $"+{msPct}% к скорости передвижения и невосприимчивость к замедлениям (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case RohanOmniscientModifier omniscient:
                {
                    int dmgPct = Mathf.RoundToInt(omniscient.VisibleDamagePercent);
                    var icon = CommandBookArt.GetAllyEffectIcon((byte)RohanAllyEffect.OmniscientScript) ?? AbilityVisual.RohanDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-omniscient",
                        Kind = HudBuffKind.Buff,
                        Icon = icon,
                        Glyph = icon == null ? "ЗРН" : null,
                        Badge = FormatPlusPct(dmgPct),
                        Remaining = omniscient.Remaining,
                        Fraction = omniscient.TotalDuration > 0f
                            ? Mathf.Clamp01(omniscient.Remaining / omniscient.TotalDuration)
                            : -1f,
                        Title = "Всеведущий сценарий",
                        Description = includeTooltipText
                            ? $"Аура истинного зрения в радиусе {omniscient.TrueSightRadius:0} и +{dmgPct}% к исходящему урону по видимым врагам (можно снять развеиванием)."
                            : null,
                    });
                    return true;
                }
                case RohanCommandDebuffModifier cmdDebuff:
                {
                    var effect = CommandBookPanel.GetEffect((byte)cmdDebuff.Effect);
                    var effIcon = CommandBookArt.GetEffectIcon((byte)cmdDebuff.Effect) ?? AbilityVisual.RohanDIcon;
                    results.Add(new HudBuffInfo
                    {
                        Key = FormatIndexedKey("rohan-cmd-", RohanCmdKeys, 0, LargeRohanCmdKeys, effect.Id),
                        Kind = HudBuffKind.Debuff,
                        Icon = effIcon,
                        Glyph = effIcon == null ? "ТЕТР" : null,
                        Badge = effect.Badge,
                        Remaining = cmdDebuff.Remaining,
                        Fraction = cmdDebuff.TotalDuration > 0f
                            ? Mathf.Clamp01(cmdDebuff.Remaining / cmdDebuff.TotalDuration)
                            : -1f,
                        Title = effect.ShortTitle,
                        Description = includeTooltipText ? $"{effect.Detail}. Эффект нельзя развеять." : null,
                    });
                    return true;
                }
                case RohanHarmfulArtModifier harmful:
                {
                    if (harmful.Stacks <= 0) return true;
                    int st = Mathf.Clamp(harmful.Stacks, 1, RohanTalents.HarmfulArtKillStacks);
                    string desc = null;
                    if (includeTooltipText)
                    {
                        var sb = new StringBuilder(220);
                        sb.Append($"Вырвано страниц за раунд: {st}/{RohanTalents.HarmfulArtKillStacks} (не развеивается, сохраняется до конца раунда).");
                        if (st >= 3) sb.Append(" · 3: обзор −200.");
                        if (st >= 4) sb.Append(" · 4: перезарядка +20%, весь урон −20%.");
                        if (st >= 5) sb.Append(" · 5: лечение отключено, маг. сопр. −20%.");
                        if (st >= 6) sb.Append(" · 6: применение способностей −30%, все уровни −1.");
                        if (st >= 7) sb.Append(" · 7: скорость передвижения зафиксирована на 100.");
                        if (st < 3) sb.Append(" На 3 страницах: обзор −200; на 8 — гарантированная смерть.");
                        else if (st < RohanTalents.HarmfulArtKillStacks) sb.Append(" На 8 страницах: гарантированная смерть.");
                        desc = sb.ToString();
                    }
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-harmful-art",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.RohanEIcon,
                        Glyph = AbilityVisual.RohanEIcon == null ? "ВРЕД" : null,
                        Badge = FormatStackRatio(st, RohanTalents.HarmfulArtKillStacks),
                        Remaining = -1f,
                        Fraction = -1f,
                        Title = RohanHarmfulArtTitles[st],
                        Description = desc,
                    });
                    return true;
                }
                case RohanComboAwakenedModifier awakened:
                {
                    bool beneficial = RohanTalents.HasBeneficialArt(unit);
                    results.Add(new HudBuffInfo
                    {
                        Key = "rohan-combo-awakened",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.RohanGIcon,
                        Glyph = AbilityVisual.RohanGIcon == null ? "NO" : null,
                        Badge = FormatPlus(awakened.LevelBonus),
                        Remaining = -1f,
                        Fraction = -1f,
                        Title = "Но я отказываюсь!",
                        Description = includeTooltipText
                            ? (beneficial
                                ? $"+{awakened.LevelBonus} LVL ко всем способностям, +{Mathf.RoundToInt(awakened.MoveSpeedBonusValue)} к скорости передвижения, чистый урон, T работает на 360° вокруг Рохана, D применяется на себя и союзников (дальность {RohanCombo.BeneficialBookCastRange:0}, до 2 правил), а F действует сразу на Рохана и всех союзников в радиусе {RohanCombo.BeneficialInspirationRadius:0} до конца раунда."
                                : $"+{awakened.LevelBonus} LVL ко всем способностям, +{Mathf.RoundToInt(awakened.MoveSpeedBonusValue)} к скорости передвижения, чистый урон, T работает на 360° вокруг Рохана, а D накладывается на всех врагов в радиусе 1000 и позволяет держать 2 правила на одной цели до конца раунда.")
                            : null,
                    });
                    return true;
                }
                default:
                    return false;
            }
        }

        static void CollectRohanAbilityBuffs(Unit unit, List<HudBuffInfo> results, bool includeTooltipText)
        {
            var story = RohanStoryAbility.Of(unit);
            if (story != null && story.InsideObstacleRemaining > 1e-3f)
            {
                float rem = story.InsideObstacleRemaining;
                results.Add(new HudBuffInfo
                {
                    Key = "rohan-story-inside-obstacle",
                    Kind = HudBuffKind.Debuff,
                    Icon = AbilityVisual.RohanPaperStackIcon,
                    Glyph = AbilityVisual.RohanPaperStackIcon == null ? "СТЕНА" : null,
                    Remaining = rem,
                    Fraction = Mathf.Clamp01(rem / RohanTalents.StoryMaxInsideObstacleDuration),
                    Title = "Внутри препятствия",
                    Description = includeTooltipText
                        ? $"Через {rem:0.0} с Рохана вытолкнет наружу (максимум {RohanTalents.StoryMaxInsideObstacleDuration:0} с внутри здания или стены). Пока Рохан стоит на линии ластика, чернила не восстанавливаются."
                        : null,
                });
            }
        }

        static bool IsRohanTimeStopOwner(Unit unit) =>
            RohanComboTimeStopModifier.Of(unit) != null;

        static bool HasActiveRohanTimeStop(Simulation world)
        {
            if (world == null) return false;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
                if (RohanComboTimeStopModifier.Of(units[i]) != null)
                    return true;
            return false;
        }

        static string FormatRohanSlotKey(int hudSlot) =>
            (uint)hudSlot < (uint)RohanSlotKeyLabels.Length ? RohanSlotKeyLabels[hudSlot] : "?";
    }
}
