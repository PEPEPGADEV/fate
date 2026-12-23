using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal static Texture2D TohnoShikiDIcon => TohnoShikiD.IconTexture;
        internal static Texture2D TohnoShikiRIcon => TohnoShikiR.IconTexture;
        internal static Texture2D TohnoShikiEyesIcon => TohnoShikiCombo.IconTexture;
        internal static Texture2D SatsujinkiFIcon => SatsujinkiF.IconTexture;
        internal static Texture2D TrueTohnoComboIcon => TrueTohnoCombo.IconTexture;
        internal static Texture2D TrueTohnoTIcon => TrueTohnoT.IconTexture;
        internal static Texture2D PureNanayaComboIcon => PureNanayaCombo.IconTexture;

        // WC3 MDX assets referenced by standalone TohnoShiki view classes (discovered automatically by Wc3MdxImporter).
        internal const string TohnoSajuSlashRedMdx = "war3mapimported/e_basicstrike_blue_red.mdx";
        internal const string TohnoSajuDeathLineRedMdx = "war3mapimported/re2.mdx";
        internal const string SatsujinkiDiveRingMdx = "war3mapimported/dash sfx.mdx";
        internal const string SatsujinkiImpactWebMdx = "war3mapimported/tx.mdx";
        internal const string SatsujinkiFissureTelegraphMdx = "war3mapimported/cleave2.mdx";
        internal const string SatsujinkiFissureCleaveMdx = "war3mapimported/cleave.mdx";
        internal const string TrueTohnoOrgiaMdx = "war3mapimported/orgia mode6.mdx";
        internal const string TrueTohnoSlash1Mdx = "war3mapimported/slash_ref2_e.mdx";
        internal const string TrueTohnoSlash2Mdx = "war3mapimported/slash_ref4_e.mdx";
        internal const string TrueTohnoStarGlintMdx = "war3mapimported/starcyclenoneshockwave.mdx";
        internal const string PureNanayaOpenerModelMdx = "war3mapimported/nanaya shiki.mdx";
        internal const string PureNanayaStanceMdx = "by_wood_bashenan_juqi_2_2.mdx";
        internal const string PureNanayaThrowSlashMdx = "war3mapimported/by_wood_dange_zhanji_daoguang_2_1.mdx";

        static readonly AbilityVisual TohnoShikiQ = new AbilityVisual
        {
            Title = "Вспышка острова · Солнечный ветер",
            Icon = "Hud/tohno_q",
            PlayOutRate = -1f,
            Describe = a => DescribeTohnoShikiQ(a, null),
            DescribeWithUnit = DescribeTohnoShikiQ,
        };

        static string DescribeTohnoShikiQ(Ability a, Unit u)
        {
            if (!(a is Core.TohnoShikiQ q)) return null;
            float dmg = q.RawDamage(u);
            bool trueTohno = Core.TohnoShikiD.HasTrueTohnoPowers(u);
            bool eyesOpen = trueTohno && Core.TohnoShikiCombo.IsActive(u);
            int eyesLvl = q.CombatLevel + 1;
            var b = DescriptionBlocks.Create()
                .Summary("Быстрый рывок вперёд до первого врага или стены с резким разрезом перед собой.")
                .Stat("Урон", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(q.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(q.DashDistance, "0"))}")
                .Stat("Зона удара", $"сектор {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.StrikeAngle, "0")}°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(q.StrikeRadius, "0"))}")
                .Stat("Отбрасывание", DescriptionBlocks.Val(DescriptionBlocks.Num(q.KnockbackDistance, "0")));
            if (trueTohno)
            {
                b.Stat("С глазами", eyesOpen
                    ? DescriptionBlocks.Guard($"активно: LVL {eyesLvl}")
                    : $"повышается до {DescriptionBlocks.Guard($"LVL {eyesLvl}")} при открытых Мистических глазах");
            }
            return b.ToString();
        }

        static readonly AbilityVisual TohnoShikiW = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальхвагён",
            Icon = "Hud/tohno_w",
            PlayOutRate = -1f,
            Describe = a => DescribeTohnoShikiW(a, null),
            DescribeWithUnit = DescribeTohnoShikiW,
        };

        static string DescribeTohnoShikiW(Ability a, Unit u)
        {
            if (!(a is Core.TohnoShikiW w)) return null;
            float hitDmg = w.RawDamagePerHit(u);
            float totalDmg = w.RawTotalDamage(u);
            string perHitNote = hitDmg > 0.5f
                ? $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(hitDmg, "0.#")} за удар)")}"
                : "";
            return DescriptionBlocks.Create()
                .Summary($"Обрушивает перед собой стремительную серию из {DescriptionBlocks.Val(w.SlashCount.ToString())} ударов ножом, продвигаясь вперёд под фронтальным блоком.")
                .Stat("Суммарный урон", $"{DescriptionBlocks.Damage(totalDmg, $"{w.SlashCount} × {DescriptionBlocks.Num(w.DamagePerHitMult, "0.##")} × ЛОВ", isPure: false)}{perHitNote}")
                .Stat("Область", $"круг радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(w.HitRadius, "0"))} перед собой")
                .Stat("Защита", DescriptionBlocks.Guard($"фронтальный блок LVL {w.EffectiveDefenseLevel(u)} · {DescriptionBlocks.Num(w.DefenseAngle, "0")}°"))
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.HitStunDuration, "0.##"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(w.FinalStunDuration, "0.##")} на финальном ударе)")}")
                .ToString();
        }

        static readonly AbilityVisual TohnoShikiE = new AbilityVisual
        {
            Title = "Подброс и воздушный удар",
            Icon = "Hud/tohno_e",
            PlayOutRate = -1f,
            Describe = a => DescribeTohnoShikiE(a, null),
            DescribeWithUnit = DescribeTohnoShikiE,
        };

        static string DescribeTohnoShikiE(Ability a, Unit u)
        {
            if (!(a is Core.TohnoShikiE e)) return null;
            float launchDmg = e.RawLaunchDamage(u);
            float slamDmg = e.RawSlamDamage(u);
            float totalDmg = e.RawTotalDamage(u);
            string splitNote = totalDmg > 0.5f
                ? $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(launchDmg, "0")} + {DescriptionBlocks.Num(slamDmg, "0")})")}"
                : $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(e.LaunchDamageMult, "0.##")} + {DescriptionBlocks.Num(e.SlamDamageMult, "0.##")})")}";
            return DescriptionBlocks.Create()
                .Summary("Подбрасывает выбранного врага в воздух, взлетает следом и вбивает обратно в землю. Издалека сначала делает быстрый разбег к цели.")
                .Stat("Суммарный урон", $"{DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(e.LaunchDamageMult + e.SlamDamageMult, "0.##")} × ЛОВ", isPure: false)}{splitNote}")
                .Stat("Дальность", $"вблизи {DescriptionBlocks.Val(DescriptionBlocks.Num(e.CastRange, "0"))} · с разбегом до {DescriptionBlocks.Val(DescriptionBlocks.Num(e.RunUpRange, "0"))} {DescriptionBlocks.Muted($"(погоня до {DescriptionBlocks.Num(e.RunUpMaxDistance, "0")})")}")
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.LaunchStunDuration, "0.##"))} при подбросе · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.SlamStunDuration, "0.##"))} при ударе вниз")
                .Note("В замахе ненадолго удерживает цель. Не подбрасывает врагов с иммунитетом к оглушению.")
                .ToString();
        }

        static readonly AbilityVisual TohnoShikiR = new AbilityVisual
        {
            Title = "Семнадцать разрезов",
            Icon = "Hud/tohno_r",
            Describe = a => DescribeTohnoShikiR(a, null),
            DescribeWithUnit = DescribeTohnoShikiR,
        };

        static string DescribeTohnoShikiR(Ability a, Unit u)
        {
            if (!(a is Core.TohnoShikiR r)) return null;
            float slashDmg = r.RawDamagePerSlash(u);
            float totalDmg = r.RawTotalDamage(u);
            bool trueTohno = Core.TohnoShikiD.HasTrueTohnoPowers(u);
            string perHitNote = slashDmg > 0.5f
                ? $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(slashDmg, "0.#")} за разрез)")}"
                : "";
            return DescriptionBlocks.Create()
                .Summary($"Замедляет врагов вокруг и после короткого приседа прыгает вперёд сквозь препятствия. При контакте проходит сквозь цель и стены, нанося ей и ближайшим врагам {DescriptionBlocks.Val(r.SlashCount.ToString())} быстрых разрезов, закреплённых на поражённых целях.")
                .Stat("Суммарный урон", $"{DescriptionBlocks.Damage(totalDmg, $"{r.SlashCount} × {DescriptionBlocks.Num(r.DamagePerSlashMult, "0.##")} × ЛОВ", isPure: false)}{perHitNote}")
                .Stat("Замедление", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(r.SlowPct, "0")}%")} скорости на {DescriptionBlocks.Val(DescriptionBlocks.Sec(r.SlowDuration, "0.##"))} {DescriptionBlocks.Muted($"(радиус {DescriptionBlocks.Num(r.SlowRadius, "0")})")}")
                .Stat("Прыжок", $"замах {DescriptionBlocks.Val(DescriptionBlocks.Sec(r.WindupDuration, "0.##"))} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(r.LeapDistance, "0"))} · проход {DescriptionBlocks.Val(DescriptionBlocks.Num(r.ThroughDistance, "0"))}")
                .Stat("Захват целей", $"враг в контакте и цели в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(r.SlashRadius, "0"))} {DescriptionBlocks.Muted("(разрезы следуют за целью)")}")
                .Note(trueTohno
                    ? "Без боевого уровня LVL. В прыжке защищён от способностей по площади. Каждый разрез раскрывает отложенный урон Линий смерти."
                    : "Без боевого уровня LVL. В прыжке защищён от способностей по площади. Доступно только в стойке Тоно.")
                .ToString();
        }

        static readonly AbilityVisual TohnoShikiD = new AbilityVisual
        {
            Title = "Смена стойки: Тоно / Наная",
            Icon = "Hud/tohno_d",
            Describe = a => DescribeTohnoShikiD(a, null),
            DescribeWithUnit = DescribeTohnoShikiD,
        };

        static readonly AbilityVisual TohnoShikiDNanaya = new AbilityVisual
        {
            Title = "Смена стойки: Наная / Тоно",
            Icon = "Hud/tohno_d",
            Describe = a => DescribeTohnoShikiD(a, null),
            DescribeWithUnit = DescribeTohnoShikiD,
        };

        static readonly AbilityVisual TohnoShikiDPureNanaya = new AbilityVisual
        {
            Title = "Чистый Наная",
            Icon = "Hud/nanaya_d",
            Describe = a => DescribeTohnoShikiD(a, null),
            DescribeWithUnit = DescribeTohnoShikiD,
        };

        static readonly AbilityVisual TohnoShikiDSatsujinki = new AbilityVisual
        {
            Title = "Сацудзинки: Тоно / Наная",
            Icon = "Hud/tohno_d",
            Describe = a => DescribeTohnoShikiD(a, null),
            DescribeWithUnit = DescribeTohnoShikiD,
        };

        static readonly AbilityVisual TohnoShikiDSatsujinkiNanaya = new AbilityVisual
        {
            Title = "Сацудзинки: Наная / Тоно",
            Icon = "Hud/tohno_d",
            Describe = a => DescribeTohnoShikiD(a, null),
            DescribeWithUnit = DescribeTohnoShikiD,
        };

        static string DescribeTohnoShikiD(Ability a, Unit u)
        {
            if (!(a is Core.TohnoShikiD d)) return null;

            if (d.Evolution == Core.TohnoEvolution.Satsujinki)
            {
                bool sajuNanaya = d.NanayaStance;
                int storePct = (int)System.MathF.Round(d.DeferredStorePct);
                int popPct = (int)System.MathF.Round(d.DeferredPopHitRatio * 100f);
                int dashPct = (int)System.MathF.Round(d.PureNanayaDashSpeedPct);
                int execPct = (int)System.MathF.Round(Core.TrueTohnoCombo.Of(u)?.ExecuteHpPercent ?? 30f);
                return DescriptionBlocks.Create()
                    .Summary($"{DescriptionBlocks.Accent("Активно:")} мгновенно переключает стойку между стилем Тоно и стилем Нанаи без прерывания действий, меняя Q, W, E, R, F и G.")
                    .Summary($"{DescriptionBlocks.Guard("Пассивно:")} объединяет силы «Истинного Тоно» и «Чистого Нанаи»: все способности обеих стоек копят отложенный урон, рывки Нанаи ускорены, открыты продолжения и оба приёма G с общим лимитом раз за раунд.")
                    .Stat("Текущая стойка", DescriptionBlocks.Val(sajuNanaya ? "Наная (F — Глаза · G — Кёкся)" : "Тоно (F — Разлом · G — Смертельный выпад)"))
                    .Stat("Отложенный урон", $"{DescriptionBlocks.Accent($"+{storePct}%")} со всех способностей {DescriptionBlocks.Muted("(не развеивается · сохраняется после лечения)")}")
                    .Stat("Раскрытие", $"удары R Тоно или любых способностей при открытых глазах добирают до {DescriptionBlocks.Val($"{popPct}%")} урона удара из запаса")
                    .Stat("Усиления Нанаи", $"{DescriptionBlocks.Guard($"+{dashPct}%")} скорости рывков · {DescriptionBlocks.Val("W")} сквозь здания · {DescriptionBlocks.Val("Q → E2")} и {DescriptionBlocks.Val("W → Q2")} · сброс {DescriptionBlocks.Val("Q")} за убийство (ночью — всех умений Нанаи)")
                    .RecastPoints("НАБОР СПОСОБНОСТЕЙ ПО СТОЙКЕ", "Hud/true_tohno_combo",
                        $"{DescriptionBlocks.Val("Тоно:")} Q становится LVL 3 в глазах · {DescriptionBlocks.Val("F")} — Разлом Смерти · {DescriptionBlocks.Val("G")} — Смертельный выпад (казнь ниже {execPct}%).",
                        $"{DescriptionBlocks.Val("Наная:")} {DescriptionBlocks.Val("F")} — усиленные Мистические глаза (перезарядка 5 с, обзор сквозь здания) · {DescriptionBlocks.Val("G")} — контрстойка «Кёкся · Наная».",
                        $"{DescriptionBlocks.Val("Обе стойки:")} {DescriptionBlocks.Val("T")} — «Рассечение линий смерти» · обе способности {DescriptionBlocks.Val("G")} делят общую перезарядку и лимит раз за раунд.")
                    .ToString();
            }

            if (d.Evolution == Core.TohnoEvolution.TrueTohno)
            {
                int storePct = (int)System.MathF.Round(d.DeferredStorePct);
                int popPct = (int)System.MathF.Round(d.DeferredPopHitRatio * 100f);
                int execPct = (int)System.MathF.Round(Core.TrueTohnoCombo.Of(u)?.ExecuteHpPercent ?? 30f);
                return DescriptionBlocks.Create()
                    .Summary($"{DescriptionBlocks.Guard("Пассивно:")} стойка Тоно закреплена навсегда. Способности Тоно дополнительно откладывают часть урона на вражеских героях серой полоской; лечение не снимает этот запас.")
                    .Stat("Отложенный урон", $"{DescriptionBlocks.Accent($"+{storePct}%")} от нанесённого урона способностей {DescriptionBlocks.Muted("(нельзя развеять · не блокирует лечение)")}")
                    .Stat("Раскрытие", $"удары R или с открытыми глазами (F) добирают до {DescriptionBlocks.Val($"{popPct}%")} урона удара из запаса")
                    .Stat("Угасание", $"держится {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.DeferredDecayDelay, "0.#"))}, затем {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.DeferredDecayPctPerSec, "0.#")}%/с")}")
                    .Note($"Приём G («Смертельный выпад») взрывает весь запас сразу и казнит при эффективном здоровье ниже {execPct}%.")
                    .ToString();
            }

            if (d.Evolution == Core.TohnoEvolution.PureNanaya)
            {
                int dashPct = (int)System.MathF.Round(d.PureNanayaDashSpeedPct);
                return DescriptionBlocks.Create()
                    .Summary($"{DescriptionBlocks.Guard("Пассивно:")} стойка Нанаи закреплена навсегда, Мистические глаза отключены. Пробивные рывки ускорены, открыты приёмы продолжения, «Сэнса» на F и контрстойка на G.")
                    .Stat("Ускорение и W", $"{DescriptionBlocks.Guard($"+{dashPct}%")} к скорости рывков Q, прохода W, E, Q2 и F · отскок и проход {DescriptionBlocks.Val("W")} проходят сквозь здания")
                    .Stat("Сброс за убийство", $"убийство вражеского героя сбрасывает перезарядку {DescriptionBlocks.Val("Q")}")
                    .Stat("Ночной охотник", $"убийство вражеского героя ночью сбрасывает {DescriptionBlocks.Guard("все способности Нанаи, кроме G")}")
                    .RecastPoints("ОТКРЫТЫЕ ПРИЁМЫ", null,
                        $"{DescriptionBlocks.Val("Q → E2")} («Тройной выпад») · {DescriptionBlocks.Val("W → Q2")} («Восходящий удар»).",
                        $"{DescriptionBlocks.Val("F")} — «Сэнса · Цепь рикошетов» · {DescriptionBlocks.Val("G")} — контрстойка «Кёкся · Наная».")
                    .ToString();
            }

            bool nanaya = d.NanayaStance;
            int tohnoStacks = d.TohnoStacks;
            int nanayaStacks = d.NanayaStacks(u);
            int lenFloor = d.NanayaFloor(u);
            int diff = tohnoStacks - nanayaStacks;
            int storeBasePct = (int)System.MathF.Round(d.DeferredStorePct);
            int pureDashPct = (int)System.MathF.Round(d.PureNanayaDashSpeedPct);

            string diffLabel = diff > 0
                ? $"Тоно {DescriptionBlocks.Val($"+{diff} / {d.EvolutionStackDiff}")}"
                : diff < 0
                    ? $"Наная {DescriptionBlocks.Ctrl($"+{-diff} / {d.EvolutionStackDiff}")}"
                    : DescriptionBlocks.Muted($"равенство 0 / {d.EvolutionStackDiff}");

            string nanayaCount = lenFloor > 0
                ? $"{DescriptionBlocks.Val($"{nanayaStacks}/{d.MaxStacks}")} {DescriptionBlocks.Muted($"(мин. {lenFloor} от Лен)")}"
                : DescriptionBlocks.Val($"{nanayaStacks}/{d.MaxStacks}");

            string eyesCapText = u != null && d.MysticEyesTohnoGained > 0
                ? $"до +{d.MysticEyesTohnoCap}, получено {d.MysticEyesTohnoGained}/{d.MysticEyesTohnoCap}"
                : $"до +{d.MysticEyesTohnoCap} за матч";
            string nanayaSources = d.DeathNanayaPenalty > 0
                ? $"{nanayaCount} · {DescriptionBlocks.Guard($"+{d.NanayaCastGain}")} умения Нанаи · {DescriptionBlocks.Guard($"+{d.KillNanayaGain}")} убийство · {DescriptionBlocks.Ctrl($"−{d.DeathNanayaPenalty}")} смерть · {DescriptionBlocks.Ctrl($"−{d.TohnoCastNanayaPenalty}")} умения Тоно"
                : $"{nanayaCount} · {DescriptionBlocks.Guard($"+{d.NanayaCastGain}")} умения Нанаи · {DescriptionBlocks.Guard($"+{d.KillNanayaGain}")} убийство · {DescriptionBlocks.Ctrl($"−{d.TohnoCastNanayaPenalty}")} умения Тоно";

            var b = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Активно:")} мгновенно переключает Q, W, E и R между стилем Тоно и стилем Нанаи без прерывания действий.")
                .Summary($"{DescriptionBlocks.Guard("Пассивно:")} копит очки обеих личностей на весь матч. При перевесе {DescriptionBlocks.Val(d.EvolutionStackDiff.ToString())} очков или в начале {DescriptionBlocks.Val($"{d.AutoEvolutionRound}-го")} раунда герой навсегда пробуждается в ведущую форму.")
                .Stat("Текущая стойка", DescriptionBlocks.Val(nanaya ? "Наная (Q, W, E, R · F — глаза)" : "Тоно (Q, W, E, R · F — глаза)"))
                .Stat("Перевес", diffLabel)
                .Stat("Очки Тоно", $"{DescriptionBlocks.Val($"{tohnoStacks}/{d.MaxStacks}")} · {DescriptionBlocks.Guard($"+{d.TohnoCastGain}")} умения Тоно · {DescriptionBlocks.Guard("+1/с")} в глазах {DescriptionBlocks.Muted($"({eyesCapText})")} · {DescriptionBlocks.Guard("+1")} / {DescriptionBlocks.Sec(d.PassiveTohnoStackInterval, "0")}")
                .Stat("Очки Нанаи", nanayaSources)
                .Stat("Ночной охотник", "убийство вражеского героя ночью в стойке Нанаи сбрасывает перезарядку всех способностей Нанаи, кроме G")
                .TalentPoints("recast", "ЭВОЛЮЦИЯ · ИСТИННЫЙ ТОНО", "Hud/true_tohno_combo",
                    $"Отложенный урон {DescriptionBlocks.Accent($"+{storeBasePct}%")} (не развеивается и сохраняется после лечения).",
                    $"{DescriptionBlocks.Val("D")} — Разлом Смерти · {DescriptionBlocks.Val("F")} — усиленные Мистические глаза · {DescriptionBlocks.Val("T")} — Рассечение линий смерти · {DescriptionBlocks.Val("G")} — Смертельный выпад.")
                .TalentPoints("red", "ЭВОЛЮЦИЯ · ЧИСТЫЙ НАНАЯ", "Hud/pure_nanaya_combo",
                    $"{DescriptionBlocks.Guard($"+{pureDashPct}%")} к скорости рывков · отскок и проход W сквозь здания · сброс Q за убийство · пробуждение {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.TohnoShikiD.AwakeningTotalDuration, "0.#"))}.",
                    $"Продолжения {DescriptionBlocks.Val("Q → E2")} и {DescriptionBlocks.Val("W → Q2")} · {DescriptionBlocks.Val("F")} — Сэнса · {DescriptionBlocks.Val("G")} — контрстойка.")
                .TalentPoints("yellow", "3-Й ПУТЬ · РУТ ШИЗОФРЕНИКА", "Hud/tohno_eyes",
                    $"Наберите минимум {DescriptionBlocks.Val("50")} Тоно и {DescriptionBlocks.Val("50")} Нанаи до {DescriptionBlocks.Val($"{d.AutoEvolutionRound}-го")} раунда (при равенстве на {d.AutoEvolutionRound}-м раунде без 50/50 форма уходит в Чистого Нанаю).",
                    $"Износ зрения Мистических глаз снижается до {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(Core.TohnoShikiCombo.Of(u)?.SchizoVisionDecayPerSecond ?? 12f, "0")}/с")}. Очки Нанаи растут от ошибок в видениях/Пустоте и пассивно по +1 раз в {DescriptionBlocks.Sec(d.SchizoPassiveBaseInterval, "0")} (при активной зоне; в круге в 2 раза медленнее; −{DescriptionBlocks.Sec(d.SchizoPassiveRoundReduction, "0")}/раунд и −{DescriptionBlocks.Sec(d.SchizoPassivePer10NanayaReduction, "0")} за каждые 10 Нанаи сверх 50, мин. {DescriptionBlocks.Sec(d.SchizoPassiveMinInterval, "0")}; раз за раунд +{DescriptionBlocks.Sec(d.SchizoPassiveKillBonusCd, "0")} к базе до {DescriptionBlocks.Sec(d.SchizoPassiveMaxBaseInterval, "0")} за убийство или за {DescriptionBlocks.Num(d.SchizoPassiveDamageBase, "0")} (+{DescriptionBlocks.Num(d.SchizoPassiveDamagePerRound, "0")}/раунд) урона).",
                    "Включает Пустоту на 8-м раунде и шанс запустить ивент «Поместье Тоно» на 10-м раунде (отставание +2,5%/раунд до 6, +2,5% за каждый раунд в 3-м руте, до 10 осколков по +1,75%, +5% за выход с ключом из Пустоты, +5%/+10% при 80+/90+ Нанаи, +5% при обзоре глаз меньше 900). При входе в ивент «Поместье Тоно» личная шизофрения Тоно отключается (видения больше не появляются и очки Нанаи не тикают).");
            if (lenFloor == 0)
                b.Note($"Мастер Лен даёт несгораемый минимум +{d.LenMasterNanayaBonus} очков Нанаи.");
            return b.ToString();
        }

        static readonly AbilityVisual SatsujinkiF = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальчжун (Разлом Смерти)",
            Icon = "Hud/tohno_f2",
            PlayOutRate = -1f,
            Describe = a => DescribeSatsujinkiF(a, null),
            DescribeWithUnit = DescribeSatsujinkiF,
        };

        static string DescribeSatsujinkiF(Ability a, Unit u)
        {
            if (!(a is Core.SatsujinkiF f)) return null;
            float slamDmg = f.RawSlamDamage(u);
            float voidSec = System.MathF.Max(0f, f.BanishDuration);
            return DescriptionBlocks.Create()
                .Summary("Взмывает по дуге и обрушивается на выбранную точку, оглушая врагов и раскалывая землю. Спустя мгновение разлом поглощает оставшихся в зоне врагов и сбрасывает их с неба рядом с Тоно.")
                .Stat("Урон падения", DescriptionBlocks.Damage(slamDmg, $"{DescriptionBlocks.Num(f.SlamDamageMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Прыжок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.MaxRange, "0"))} · замах {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.WindupDuration, "0.##"))}")
                .Stat("Приземление", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.ImpactStunDuration, "0.##"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(f.ImpactRadius, "0"))}")
                .Stat("Разлом", $"срабатывает через {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.FissureDelay, "0.##"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(f.FissureRadius, "0"))}")
                .Stat("Изгнание", $"{DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(voidSec, "0.#"))} в пустоте + {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.DropDuration, "0.#"))} падения рядом с Тоно")
                .Note("В замахе, прыжке и пике защищён от способностей по площади. Урон падения накладывает и раскрывает отложенный урон Линий смерти.")
                .ToString();
        }

        static readonly AbilityVisual NanayaQ = new AbilityVisual
        {
            Title = "Сёмчхо · Чхирья",
            Icon = "Hud/nanaya_q",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaQ(a, null),
            DescribeWithUnit = DescribeNanayaQ,
        };

        static string DescribeNanayaQ(Ability a, Unit u)
        {
            if (!(a is Core.NanayaQ q)) return null;
            float dmg = q.RawDamage(u);
            bool pureNanaya = Core.TohnoShikiD.HasPureNanayaPowers(u);
            bool hasFollowUps = Core.TohnoShikiD.HasNanayaFollowUps(u);
            var b = DescriptionBlocks.Create()
                .Summary("Самонаводящийся рывок к выбранному врагу. При попадании рассекает цель и мгновенно пролетает за её спину.")
                .Stat("Урон", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(q.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(q.CastRange, "0"))} {DescriptionBlocks.Muted($"(погоня до {DescriptionBlocks.Num(q.DashMaxDistance, "0")})")}")
                .Stat("Скорость", DescriptionBlocks.Val(DescriptionBlocks.Num(q.EffectiveDashSpeed(u), "0")))
                .Stat("Пролёт за спину", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(q.PassThroughDistance, "0"))} {DescriptionBlocks.Muted($"· сдвиг цели {DescriptionBlocks.Num(q.TargetPushDistance, "0")}")}");

            if (hasFollowUps)
            {
                var e2 = q.FollowUpE2 ?? Core.NanayaE2.Of(u);
                string e2Body = e2 != null
                    ? $"При пробитии цели открывается на E на {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.PostQWindowDuration, "0.#"))} {DescriptionBlocks.Muted($"(дальность {DescriptionBlocks.Num(e2.CastRange, "0")}, LVL {e2.EffectiveCombatLevel(u)})")}: " +
                      $"перехват цели и 3 выпада на {DescriptionBlocks.Damage(e2.RawTotalDamage(u), $"{DescriptionBlocks.Num(e2.Strike1DamageMult + e2.Strike2DamageMult + e2.Strike3DamageMult, "0.##")} × ЛОВ", isPure: false)} " +
                      $"с оглушением {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.StrikeStunDuration, "0.##"))} ({DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.Strike3StunDuration, "0.##"))} на 3-м ударе) и отбрасыванием."
                    : $"При пробитии цели открывается на E на {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.PostQWindowDuration, "0.#"))}: перехват цели и серия из 3 оглушающих выпадов.";
                b.Recast("ПРОДОЛЖЕНИЕ E2 · ТРОЙНОЙ ВЫПАД", e2Body, "Hud/nanaya_e2");
                b.Note(pureNanaya
                    ? "Если рывок заблокирован или не попал по цели, E2 не открывается. Убийство вражеского героя мгновенно сбрасывает перезарядку Q."
                    : "Если рывок заблокирован или не попал по цели, E2 не открывается. Доступно в стойке Нанаи.");
            }
            else
            {
                b.Note($"В формах «Чистый Наная» и «Сацудзинки» пробитие цели рывком на {DescriptionBlocks.Sec(q.PostQWindowDuration, "0.#")} открывает E2 на E, а убийство вражеского героя сбрасывает перезарядку Q.");
            }
            return b.ToString();
        }

        static readonly AbilityVisual NanayaW = new AbilityVisual
        {
            Title = "Островной владыка · Суволь",
            Icon = "Hud/nanaya_w",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaW(a, null),
            DescribeWithUnit = DescribeNanayaW,
        };

        static string DescribeNanayaW(Ability a, Unit u)
        {
            if (!(a is Core.NanayaW w)) return null;
            float dmg = w.RawPassDamage(u);
            bool passesBuildings = Core.NanayaW.PassesBuildings(u);
            bool hasFollowUps = Core.TohnoShikiD.HasNanayaFollowUps(u);
            var b = DescriptionBlocks.Create()
                .Summary(passesBuildings
                    ? "Отскакивает назад сальто сквозь здания и в полёте метает нож сквозь здания. При попадании переносится за спину цели и пролетает насквозь через врагов и здания на линии."
                    : "Отскакивает назад сальто и в полёте метает нож сквозь здания. При попадании переносится за спину цели и пролетает насквозь через всех врагов на линии.")
                .Stat("Урон прохода", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(w.PassDamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Отскок назад", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.BackDistance, "0"))} {DescriptionBlocks.Muted(passesBuildings ? "· сквозь здания · защищён от способностей по площади" : "· защищён от способностей по площади")}")
                .Stat("Нож", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.KnifeRange, "0"))} {DescriptionBlocks.Muted($"· LVL {w.KnifeLevel} · сквозь здания")}")
                .Stat("Проход насквозь", passesBuildings
                    ? $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.PassDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(w.PassHitRadius * 2f, "0"))} {DescriptionBlocks.Muted("· сквозь здания")}"
                    : $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.PassDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(w.PassHitRadius * 2f, "0"))}");

            if (hasFollowUps)
            {
                var q2 = w.FollowUpQ2 ?? Core.NanayaQ2.Of(u);
                string q2Body = q2 != null
                    ? $"После отскока или прохода открывается на Q на {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.PostWWindowDuration, "0.#"))} {DescriptionBlocks.Muted($"(дальность {DescriptionBlocks.Num(q2.DashDistance, "0")}, LVL {q2.EffectiveCombatLevel(u)})")}: " +
                      $"рывок с протаскиванием, подбрасыванием и ударом о землю на {DescriptionBlocks.Damage(q2.RawTotalDamage(u), $"{DescriptionBlocks.Num(q2.Hit1DamageMult + q2.Hit2DamageMult + q2.Hit3DamageMult, "0.##")} × ЛОВ", isPure: false)}."
                    : $"После отскока или прохода открывается на Q на {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.PostWWindowDuration, "0.#"))}: рывок с подбрасыванием и ударом о землю.";
                b.Recast("ПРОДОЛЖЕНИЕ Q2 · ВОСХОДЯЩИЙ УДАР", q2Body, "Hud/nanaya_q2");
            }
            else
            {
                b.Note($"В формах «Чистый Наная» и «Сацудзинки» отскок и проход проходят сквозь здания, а их завершение на {DescriptionBlocks.Sec(w.PostWWindowDuration, "0.#")} открывает Q2 на Q.");
            }
            return b.ToString();
        }

        static readonly AbilityVisual NanayaQ2 = new AbilityVisual
        {
            Title = "Сёмчхо · Чхирья (Восходящий удар)",
            Icon = "Hud/nanaya_q2",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaQ2(a, null),
            DescribeWithUnit = DescribeNanayaQ2,
        };

        static string DescribeNanayaQ2(Ability a, Unit u)
        {
            if (!(a is Core.NanayaQ2 q2)) return null;
            float h1 = q2.RawHit1Damage(u);
            float h2 = q2.RawHit2Damage(u);
            float h3 = q2.RawHit3Damage(u);
            float total = q2.RawTotalDamage(u);
            float totalMult = q2.Hit1DamageMult + q2.Hit2DamageMult + q2.Hit3DamageMult;
            string splitNote = total > 0.5f
                ? $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(h1, "0")} + {DescriptionBlocks.Num(h2, "0")} + {DescriptionBlocks.Num(h3, "0")})")}"
                : $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(q2.Hit1DamageMult, "0.##")} + {DescriptionBlocks.Num(q2.Hit2DamageMult, "0.##")} + {DescriptionBlocks.Num(q2.Hit3DamageMult, "0.##")})")}";
            return DescriptionBlocks.Create()
                .Summary("Стремительный рывок в выбранном направлении. При столкновении протаскивает врага вперёд, подбрасывает в воздух и в прыжке вбивает обратно в землю с отскоком назад.")
                .Stat("Урон (3 удара)", $"{DescriptionBlocks.Damage(total, $"{DescriptionBlocks.Num(totalMult, "0.##")} × ЛОВ", isPure: false)}{splitNote}")
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.DashDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.EffectiveDashSpeed(u), "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.DashHitRadius * 2f, "0"))}")
                .Note("Доступно на Q после W в формах «Чистый Наная» и «Сацудзинки» (в стойке Нанаи). Оглушение или уход цели прерывает серию.")
                .ToString();
        }

        static readonly AbilityVisual NanayaE2 = new AbilityVisual
        {
            Title = "Сёмчхо · Кёкся (Тройной выпад)",
            Icon = "Hud/nanaya_e2",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaE2(a, null),
            DescribeWithUnit = DescribeNanayaE2,
        };

        static string DescribeNanayaE2(Ability a, Unit u)
        {
            if (!(a is Core.NanayaE2 e2)) return null;
            float s1 = e2.RawStrike1Damage(u);
            float s2 = e2.RawStrike2Damage(u);
            float s3 = e2.RawStrike3Damage(u);
            float total = e2.RawTotalDamage(u);
            float totalMult = e2.Strike1DamageMult + e2.Strike2DamageMult + e2.Strike3DamageMult;
            string splitNote = total > 0.5f
                ? $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(s1, "0")} + {DescriptionBlocks.Num(s2, "0")} + {DescriptionBlocks.Num(s3, "0")})")}"
                : $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(e2.Strike1DamageMult, "0.##")} + {DescriptionBlocks.Num(e2.Strike2DamageMult, "0.##")} + {DescriptionBlocks.Num(e2.Strike3DamageMult, "0.##")})")}";
            return DescriptionBlocks.Create()
                .Summary("Мгновенно перехватывает выбранного врага вблизи и проводит серию из трёх рассекающих выпадов с преследованием и мощным отбрасыванием в конце.")
                .Stat("Урон (3 удара)", $"{DescriptionBlocks.Damage(total, $"{DescriptionBlocks.Num(totalMult, "0.##")} × ЛОВ", isPure: false)}{splitNote}")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(e2.CastRange, "0")))
                .Stat("Оглушение", $"{DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.InitialStunDuration, "0.##"))} захват · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.StrikeStunDuration, "0.##"))} / {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.Strike3StunDuration, "0.##"))} удары")
                .Stat("Отбрасывание", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(e2.Knockback1Distance, "0"))} / {DescriptionBlocks.Val(DescriptionBlocks.Num(e2.Knockback1Distance, "0"))} / {DescriptionBlocks.Val(DescriptionBlocks.Num(e2.Knockback3Distance, "0"))}")
                .Note("Доступно на E после Q в формах «Чистый Наная» и «Сацудзинки» (в стойке Нанаи). Оглушение или разрыв дистанции прерывает серию.")
                .ToString();
        }

        static readonly AbilityVisual NanayaE = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальчжомчхун",
            Icon = "Hud/nanaya_e",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaE(a, null),
            DescribeWithUnit = DescribeNanayaE,
        };

        static string DescribeNanayaE(Ability a, Unit u)
        {
            if (!(a is Core.NanayaE e)) return null;
            float w1Dmg = e.RawWave1Damage(u);
            float w2Hit = e.RawWave2HitDamage(u);
            float w2Total = e.RawWave2TotalDamage(u);
            string perHitNote = w2Hit > 0.5f
                ? $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(w2Hit, "0.#")} за удар)")}"
                : "";
            return DescriptionBlocks.Create()
                .Summary($"Делает рывок вперёд, наносит мощный разрез (при контакте или в конце пути) и скользит дальше с серией из {DescriptionBlocks.Val(e.Wave2HitCount.ToString())} ударов под фронтальным блоком.")
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(e.DashDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(e.EffectiveDashSpeed(u), "0"))}")
                .Stat("1-й разрез", $"{DescriptionBlocks.Damage(w1Dmg, $"{DescriptionBlocks.Num(e.Wave1DamageMult, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"· радиус {DescriptionBlocks.Num(e.Wave1Radius, "0")} · отбрасывание {DescriptionBlocks.Num(e.Wave1PushDistance, "0")}")}")
                .Stat($"Серия ({e.Wave2HitCount} ударов)", $"{DescriptionBlocks.Damage(w2Total, $"{e.Wave2HitCount} × {DescriptionBlocks.Num(e.Wave2DamagePerHitMult, "0.##")} × ЛОВ", isPure: false)}{perHitNote} {DescriptionBlocks.Muted($"· скольжение {DescriptionBlocks.Num(e.Wave2SlideDistance, "0")}")}")
                .Stat("Защита", DescriptionBlocks.Guard($"блок LVL {e.Wave1Level} на разрезе · LVL {e.EffectiveCombatLevel(u)} при скольжении ({DescriptionBlocks.Num(e.DefenseAngle, "0")}°)"))
                .ToString();
        }

        static readonly AbilityVisual NanayaR = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальчхон (Кёкся · Наная)",
            Icon = "Hud/nanaya_r",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaR(a, null),
            DescribeWithUnit = DescribeNanayaR,
        };

        static string DescribeNanayaR(Ability a, Unit u)
        {
            if (!(a is Core.NanayaR r)) return null;
            float knifeDmg = r.RawKnifeDamage(u);
            float finDmg = r.RawFinisherDamage(u);
            int missPct = (int)System.MathF.Round(r.FinisherMissingHpPercent);
            return DescriptionBlocks.Create()
                .Summary("Метает быстрый нож сквозь здания. При попадании оглушает врага, мгновенно оказывается перед ним и после паузы наносит сокрушительный чистый удар с отскоком назад.")
                .Stat("Нож", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(r.KnifeRange, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(r.KnifeRadius * 2f, "0"))} {DescriptionBlocks.Muted($"· LVL {r.KnifeLevel} · сквозь здания")}")
                .Stat("Урон ножа", DescriptionBlocks.Damage(knifeDmg, $"{DescriptionBlocks.Num(r.KnifeDamageMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Урон добивания", $"{DescriptionBlocks.Damage(finDmg, $"{DescriptionBlocks.Num(r.FinisherDamageMult, "0.##")} × ЛОВ", isPure: true)} + {DescriptionBlocks.Accent($"{missPct}%")} недост. здоровья цели")
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.KnifeStunDuration, "0.##"))} от ножа · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.FinisherStunDuration, "0.##"))} от добивания")
                .Note("Оглушение Нанаи или уход цели во время паузы прерывает добивание. Можно метать со стены во время «Сэнсы» (F).")
                .ToString();
        }

        static readonly AbilityVisual NanayaF = new AbilityVisual
        {
            Title = "Сэнса · Цепь рикошетов",
            Icon = "Hud/nanaya_f",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaF(a, null),
            DescribeWithUnit = DescribeNanayaF,
        };

        static string DescribeNanayaF(Ability a, Unit u)
        {
            if (!(a is Core.NanayaF f)) return null;
            float bounceDmg = f.RawSegmentDamage(u, 0);
            float finalBaseDmg = f.RawFinalDiveDamage(u, 0);
            float maxDmg = f.RawMaxBounceDamage(u);
            float maxFinalMult = f.FinalDamageMult + f.MaxWallBounces * f.DamageBonusPerBounceMult;
            int repeatPct = (int)System.MathF.Round(f.RepeatHitDamageScale * 100f);
            string perchTiming = f.PlanDuration > 0.01f
                ? $"Окно на здании {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.PlanDuration, "0.#"))} и невидимость."
                : "Бессрочная невидимость на здании.";
            var b = DescriptionBlocks.Create()
                .Summary("Запрыгивает на здание и скрывается в невидимости. Со стены можно перепрыгивать по крышам, метать нож R или проложить серию рикошетов с пикирующим выпадом по врагам.")
                .Stat("Подъём и крыши", $"подъём {DescriptionBlocks.Val(DescriptionBlocks.Num(f.ClimbRange, "0"))} · до {DescriptionBlocks.Val(f.MaxVaults.ToString())} перепрыжек на F {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(f.VaultRange, "0")})")}")
                .Stat("Цепь (Q → W)", $"до {DescriptionBlocks.Val(f.MaxWallBounces.ToString())} стен {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(f.BounceRange, "0")})")} · финальный выпад {DescriptionBlocks.Val(DescriptionBlocks.Num(f.FinalDiveRange, "0"))}")
                .Stat("Урон отскока", $"{DescriptionBlocks.Damage(bounceDmg, $"{DescriptionBlocks.Num(f.BaseDamageMult, "0.##")} × ЛОВ", isPure: true)} {DescriptionBlocks.Muted($"+{DescriptionBlocks.Num(f.DamageBonusPerBounceMult, "0.##")} × ЛОВ за стену")}")
                .Stat("Финальный выпад", $"{DescriptionBlocks.DamageRange(finalBaseDmg, maxDmg, $"{DescriptionBlocks.Num(f.FinalDamageMult, "0.##")} → {DescriptionBlocks.Num(maxFinalMult, "0.##")} × ЛОВ", isPure: true)} {DescriptionBlocks.Muted($"· повтор {repeatPct}%")}");
            if (f.FinalStunDuration > 0f)
                b.Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.FinalStunDuration, "0.##"))} финальным выпадом (F → W)");
            return b
                .Section("НА ЗДАНИИ", null,
                    perchTiming,
                    $"{DescriptionBlocks.Val("F")} на здание — перепрыг · {DescriptionBlocks.Val("Q")} — точка отскока · {DescriptionBlocks.Val("W")} — запуск цепи · {DescriptionBlocks.Val("R")} — нож с высоты.",
                    $"{DescriptionBlocks.Val("F")} на землю, {DescriptionBlocks.Val("ПКМ")} или {DescriptionBlocks.Val("Стоп")} — спуск (перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.CancelCooldown, "0.#"))}).")
                .ToString();
        }

        static readonly AbilityVisual NanayaFRouteQ = new AbilityVisual
        {
            Title = "Сэнса · Точка рикошета",
            Icon = "Hud/nanaya_f_q",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaFRouteQ(a, null),
            DescribeWithUnit = DescribeNanayaFRouteQ,
        };

        static string DescribeNanayaFRouteQ(Ability a, Unit u)
        {
            if (!(a is Core.NanayaFRouteOrder ro) || ro.Owner == null) return null;
            var f = ro.Owner;
            return DescriptionBlocks.Create()
                .Summary("Добавляет следующее здание в маршрут отскоков «Сэнсы» или указывает точку приземления на земле.")
                .Stat("Дальность отрезка", DescriptionBlocks.Val(DescriptionBlocks.Num(f.BounceRange, "0")))
                .Stat("Отскоки от стен", DescriptionBlocks.Val($"{f.WallBouncesPlanned} / {f.MaxWallBounces}"))
                .Note("Нельзя отталкиваться от одного здания дважды подряд. Клик по земле завершает маршрут.")
                .ToString();
        }

        static readonly AbilityVisual NanayaFRouteW = new AbilityVisual
        {
            Title = "Сэнса · Запуск цепи",
            Icon = "Hud/nanaya_f_w",
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaFRouteW(a, null),
            DescribeWithUnit = DescribeNanayaFRouteW,
        };

        static string DescribeNanayaFRouteW(Ability a, Unit u)
        {
            if (!(a is Core.NanayaFRouteOrder ro) || ro.Owner == null) return null;
            var f = ro.Owner;
            var b = DescriptionBlocks.Create()
                .Summary("Запускает проложенную серию отскоков с пикированием на врагов по пути и завершает её сквозным выпадом в выбранную точку.")
                .Stat("Урон финала", DescriptionBlocks.Damage(f.RawFinalDiveDamage(u, f.WallBouncesPlanned), $"{DescriptionBlocks.Num(f.FinalDamageMult + f.WallBouncesPlanned * f.DamageBonusPerBounceMult, "0.##")} × ЛОВ", isPure: true))
                .Stat("Выпад", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.FinalDiveRange, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(f.EffectiveFinalDiveSpeed(u, f.WallBouncesPlanned), "0"))}")
                .Stat("Отскоков в цепи", DescriptionBlocks.Val($"{f.WallBouncesPlanned} / {f.MaxWallBounces}"));
            if (f.FinalStunDuration > 0f)
                b.Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.FinalStunDuration, "0.##"))} при финальном ударе");
            return b.ToString();
        }

        static readonly AbilityVisual TohnoShikiCombo = new AbilityVisual
        {
            Title = "Мистические глаза восприятия смерти",
            Icon = "Hud/tohno_eyes",
            PlayOutRate = -1f,
            Describe = a => DescribeTohnoShikiCombo(a, null),
            DescribeWithUnit = DescribeTohnoShikiCombo,
        };

        static string DescribeTohnoShikiCombo(Ability a, Unit u)
        {
            if (!(a is Core.TohnoShikiCombo g)) return null;
            var mod = TohnoMysticEyesModifier.Of(u);
            bool upgradedEyes = Core.TohnoShikiD.HasTrueTohnoPowers(u);
            bool pureTrueTohno = Core.TohnoShikiD.IsTrueTohno(u);
            const string keyLabel = "F";
            float dmgPct = g.EffectiveOutgoingDamagePercent(u);
            float msPct = g.EffectiveMoveSpeedPercent(u);
            float cdFull = g.EffectiveCooldown(u);
            float cdRecast = g.EffectiveRecastCooldown(u);
            int qBoostLvl = (Core.TohnoShikiQ.Of(u)?.CombatLevel ?? 2) + 1;
            string sliceLabel = g.HasUnlimitedProjectileSlice(u)
                ? DescriptionBlocks.Guard("любого LVL")
                : $"до {DescriptionBlocks.Guard($"LVL {g.EffectiveProjectileSliceMaxLevel(u)}")}";
            string combatBonus = dmgPct > 0.01f
                ? $"+{DescriptionBlocks.Val($"{DescriptionBlocks.Num(dmgPct, "0")}%")} урона · +{DescriptionBlocks.Val($"{DescriptionBlocks.Num(msPct, "0")}%")} скорости"
                : $"+{DescriptionBlocks.Val($"{DescriptionBlocks.Num(msPct, "0")}%")} скорости";
            if (upgradedEyes)
                combatBonus += $" · Q Тоно становится {DescriptionBlocks.Guard($"LVL {qBoostLvl}")}";
            else
                combatBonus += $" · {DescriptionBlocks.Guard("+1 очко Тоно/с")}";

            float roundRestore = g.EffectiveRoundVisionRestore(u);
            string restoreHint = roundRestore > 0.5f
                ? DescriptionBlocks.Muted($"(между раундами +{DescriptionBlocks.Num(roundRestore, "0")})")
                : DescriptionBlocks.Muted("(без восстановления между раундами)");

            string decayRouteHint = !upgradedEyes && !Core.TohnoShikiD.IsSchizoRoute(u)
                ? $" {DescriptionBlocks.Muted($"(в руте шизофреника −{DescriptionBlocks.Num(g.SchizoVisionDecayPerSecond, "0")}/с)")}"
                : "";
            var b = DescriptionBlocks.Create()
                .Summary(upgradedEyes
                    ? $"Снимает ограничитель без экранных помех: ускоряет героя, усиливает Q Тоно, открывает истинное зрение сквозь здания и разрезает вражеские снаряды перед собой. Повторное {keyLabel} возвращает ограничитель."
                    : $"Снимает очки и проявляет линии смерти: усиливает урон, ускоряет Тоно, даёт истинное зрение и разрезает вражеские снаряды перед собой. Повторное {keyLabel} мгновенно возвращает очки.")
                .Stat("Бонус боя", combatBonus)
                .Stat("Зрение", upgradedEyes
                    ? $"{DescriptionBlocks.Guard("истинное зрение")} · {DescriptionBlocks.Guard("обзор сквозь здания")}"
                    : DescriptionBlocks.Guard("истинное зрение в радиусе обзора"))
                .Stat("Срез снарядов", $"{sliceLabel} перед собой {DescriptionBlocks.Muted($"(радиус {DescriptionBlocks.Num(g.ProjectileSliceRange, "0")} · {DescriptionBlocks.Num(g.EffectiveProjectileSliceAngle(u), "0")}°)")}")
                .Stat("Износ зрения", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(g.EffectiveVisionDecayPerSecond(u), "0")}/с")}{decayRouteHint} до {DescriptionBlocks.Val(DescriptionBlocks.Num(g.MinVisionRadius, "0"))} {restoreHint}")
             .Stat("Переключение", $"вернуть через {DescriptionBlocks.Val(DescriptionBlocks.Sec(cdRecast, "0.##"))} · перезарядка после снятия {DescriptionBlocks.Val(DescriptionBlocks.Sec(cdFull, "0.##"))}");

            float curVis = mod != null ? mod.CurrentVisionRadius : g.PermanentVisionRadius;
            if (curVis < g.StartVisionRadius - 0.5f || (mod != null && mod.Active))
                b.Stat("Текущий обзор", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(curVis, "0"))} / {DescriptionBlocks.Val(DescriptionBlocks.Num(g.StartVisionRadius, "0"))}");

            if (pureTrueTohno && Core.TohnoShikiD.Of(u) is Core.TohnoShikiD d)
            {
                int storePct = (int)System.MathF.Round(d.DeferredStorePct);
                int popPct = (int)System.MathF.Round(d.DeferredPopHitRatio * 100f);
                int execPct = (int)System.MathF.Round(Core.TrueTohnoCombo.Of(u)?.ExecuteHpPercent ?? 30f);
                b.RecastPoints("ИСТИННЫЙ ТОНО (ПАССИВНО)", "Hud/true_tohno_combo",
                    $"Стойка Тоно закреплена навсегда · открыты {DescriptionBlocks.Val("D")} («Разлом Смерти»), {DescriptionBlocks.Val("T")} («Рассечение линий смерти») и {DescriptionBlocks.Val("G")} («Смертельный выпад»).",
                    $"Линии смерти: способности Тоно откладывают {DescriptionBlocks.Accent($"+{storePct}%")} урона (нельзя развеять; лечение не снимает запас); держится {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.DeferredDecayDelay, "0.#"))}, затем {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.DeferredDecayPctPerSec, "0.#")}%/с")}.",
                    $"Раскрытие: попадания {DescriptionBlocks.Val("R")} или любыми способностями с открытыми глазами ({DescriptionBlocks.Val("F")}) добирают до {DescriptionBlocks.Val($"{popPct}%")} урона удара из запаса.",
                    $"Казнь {DescriptionBlocks.Val("G")}: взрывает весь запас сразу и мгновенно казнит цель при эффективном здоровье ниже {DescriptionBlocks.Ctrl($"{execPct}%")}.");
            }
            else if (Core.TohnoShikiD.IsSatsujinki(u))
            {
                b.RecastPoints("УБИЙСТВО КОНЦЕПЦИЙ (САЦУДЗИНКИ)", "Hud/tohno_eyes",
                    $"Разрез зданий: {DescriptionBlocks.Val("Q")} и {DescriptionBlocks.Val("W")} в стойке Тоно, {DescriptionBlocks.Val("Q2")} и {DescriptionBlocks.Val("E")} в стойке Нанаи, а также {DescriptionBlocks.Val("T")} рассекают городское здание щелью на {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.BuildingRiftDuration, "0.#"))} (перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.BuildingRiftCooldown, "0.#"))}, до {DescriptionBlocks.Val(g.BuildingRiftMaxCount.ToString())} зданий). Разрез видит и проходит сквозь него только сам Сацудзинки с открытыми глазами.",
                    $"Разрушение барьера: первый удар по врагу с открытыми глазами мгновенно уничтожает его активный барьер независимо от прочности (внутренняя перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.SatsujinkiBarrierKillCooldown, "0.#"))} на цель).",
                    "Смерть восстановления: пока вражеский герой находится внутри радиуса обзора открытых глаз, его лечение и восстановление здоровья не лечат, а переходят в отложенный урон Линий смерти.")
                 .Note("У Сацудзинки переключаются на F в стойке Нанаи и остаются активными после смены стойки на Тоно, раскрывая отложенный урон Линий смерти на каждом попадании.");
            }
            else
            {
                b.Note("Пока очки сняты, Тоно видит только собственным сужающимся зрением (обзор союзников и вардов скрыт). Потерянный обзор не восстанавливается между раундами до эволюции.");
            }
            return b.ToString();
        }

        static readonly AbilityVisual NanayaCombo = new AbilityVisual
        {
            Title = "Наная · Сомёнчам",
            Icon = "Hud/nanaya_combo",
            Clip = "stand",
            Rate = 1.00f,
            CastFadeIn = 0.04f,
            PlayOutRate = -1f,
            Describe = a => DescribeNanayaCombo(a, null),
            DescribeWithUnit = DescribeNanayaCombo,
        };

        static string DescribeNanayaCombo(Ability a, Unit u)
        {
            if (!(a is Core.NanayaCombo g)) return null;
            float agi = u != null ? u.Agility : 0f;
            float totalDmg = agi * g.TotalAgiMult;
            float finalDmg = agi * g.FinalAgiMult;
            return DescriptionBlocks.Create()
                .Summary("Исчезает в темноте, обрушивает серию ударов двойников, подбрасывает выбранного врага высоко в воздух и завершает казнь падением на землю.")
                .Stat("Суммарный урон", DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(g.TotalAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Финальный удар", DescriptionBlocks.Damage(finalDmg, $"{DescriptionBlocks.Num(g.FinalAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Контроль", $"удержание · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.PostStunDuration, "0.##"))} после падения")
                .Note("Удары до приземления не могут убить цель раньше финального удара; при попадании автоматически надевает очки Тоно.")
                .ToString();
        }

        static readonly AbilityVisual TrueTohnoCombo = new AbilityVisual
        {
            Title = "Прямой удар Глаз Смерти · Смертельный выпад",
            Icon = "Hud/true_tohno_combo",
            Clip = "stand",
            Rate = 1.00f,
            CastFadeIn = 0.04f,
            PlayOutRate = -1f,
            Describe = a => DescribeTrueTohnoCombo(a, null),
            DescribeWithUnit = DescribeTrueTohnoCombo,
        };

        static string DescribeTrueTohnoCombo(Ability a, Unit u)
        {
            if (!(a is Core.TrueTohnoCombo g)) return null;
            float dmg = g.RawDamage(u);
            int hpPct = (int)System.MathF.Round(g.ExecuteHpPercent);
            return DescriptionBlocks.Create()
                .Summary("Подсекает выбранного врага двумя разрезами, валит на землю и пронзает точку смерти, взрывая весь накопленный отложенный урон.")
                .Stat("Урон", $"{DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(g.DamageAgiMult, "0.##")} × ЛОВ", isPure: true)} + {DescriptionBlocks.Accent("весь отложенный урон")}")
                .Stat("Мгновенная казнь", $"ниже {DescriptionBlocks.Ctrl($"{hpPct}%")} эффективного здоровья цели {DescriptionBlocks.Muted("(с учётом отложенного урона)")}")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(g.CastRange, "0")))
                .Note(Core.TohnoShikiD.IsSatsujinki(u)
                    ? "Раз за раунд (общий лимит и перезарядка с G Нанаи) · без боевого уровня LVL. Во время приёма угасание линий смерти и износ обзора глаз на паузе."
                    : "Раз за раунд · без боевого уровня LVL. Во время приёма угасание линий смерти и износ обзора глаз на паузе.")
                .ToString();
        }

        static readonly AbilityVisual TrueTohnoT = new AbilityVisual
        {
            Title = "Рассечение линий смерти",
            Icon = "Hud/true_tohno_t",
            PlayOutRate = -1f,
            Describe = a => DescribeTrueTohnoT(a, null),
            DescribeWithUnit = DescribeTrueTohnoT,
        };

        static string DescribeTrueTohnoT(Ability a, Unit u)
        {
            if (!(a is Core.TrueTohnoT t)) return null;
            float zigTotal = t.RawZigZagTotalDamage(u);
            float finDmg = t.RawFinisherDamage(u);
            float totalDmg = t.RawTotalDamage(u);
            float zigMult = t.ZigZagSlashCount * t.ZigZagDamageMult;
            int burstPct = (int)System.MathF.Round(t.DeferredDetonatePercent);
            string splitNote = totalDmg > 0.5f
                ? $" {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(zigTotal, "0")} + {DescriptionBlocks.Num(finDmg, "0")})")}"
                : $" {DescriptionBlocks.Muted($"({t.ZigZagSlashCount} × {DescriptionBlocks.Num(t.ZigZagDamageMult, "0.##")} + {DescriptionBlocks.Num(t.FinisherDamageMult, "0.##")})")}";
            var b = DescriptionBlocks.Create()
                .Summary($"Делает стремительный рывок вперёд. При попадании проносится сквозь врага серией из {DescriptionBlocks.Val(t.ZigZagSlashCount.ToString())} сквозных разрезов, сгруппировывается над линиями смерти и завершает серию решающим алым крестом с подбросом и отбрасыванием.")
                .Stat("Суммарный урон", $"{DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(zigMult + t.FinisherDamageMult, "0.##")} × ЛОВ", isPure: false)}{splitNote}")
                .Stat("Раскрытие линий", $"финальный удар мгновенно взрывает {DescriptionBlocks.Accent($"{burstPct}%")} всего накопленного отложенного урона цели");
            return b
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(t.DashDistance, "0"))} · замах {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.CastTime, "0.##"))}")
                .Stat("Контроль", $"оглушение на время серии · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(t.LaunchDistance, "0"))} с подбросом и оглушением {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.FinalStunDuration, "0.##"))}")
                .Note("В замахе, рывке и сквозных проходах защищён от способностей по площади. Оглушение, обездвиживание Тоно или разрыв дистанции прерывают серию.")
                .ToString();
        }

        static readonly AbilityVisual PureNanayaCombo = new AbilityVisual
        {
            Title = "Кёкся · Наная",
            Icon = "Hud/pure_nanaya_combo",
            Clip = "stand",
            Rate = 1.00f,
            CastFadeIn = 0.04f,
            PlayOutRate = -1f,
            Describe = a => DescribePureNanayaCombo(a, null),
            DescribeWithUnit = DescribePureNanayaCombo,
        };

        static string DescribePureNanayaCombo(Ability a, Unit u)
        {
            if (!(a is Core.PureNanayaCombo g)) return null;
            float totalDmg = g.RawDamage(u);
            float missPct = g.MissingHpDamagePercent;
            return DescriptionBlocks.Create()
                .Summary("Мгновенно входит в контрстойку, сохраняя свободу движений. Сильный прямой удар врага гасится, после чего Наная отскакивает с броском ножа, оказывается на плечах противника и сворачивает ему шею.")
                .Stat("Контрстойка", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(g.StanceDuration, "0.##"))} · порог {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(g.CounterMinDamage, "0")}")} за удар или {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(g.CounterAccumulatedDamage, "0")}")} суммарно {DescriptionBlocks.Muted("(без период. урона)")}")
                .Stat("Урон", DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(g.DamageAgiMult, "0.##")} × ЛОВ + {DescriptionBlocks.Num(missPct, "0")}% недост. здоровья Нанаи", isPure: true))
                .Note(Core.TohnoShikiD.IsSatsujinki(u)
                    ? "Раз за раунд (общий лимит и перезарядка с G Тоно; лимит тратится только при срабатывании) · без боевого уровня LVL. Во время приёма цель не может применять умения Мастера и печати."
                    : "Раз за раунд (тратится только при срабатывании) · без боевого уровня LVL. Во время приёма цель не может применять умения Мастера и печати.")
                .ToString();
        }
    }
}
