using Fbt.Core;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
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
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.TohnoShikiQ q)) return null;
                float dmg = q.RawDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Совершает быстрый рывок вперёд до первого врага или препятствия и наносит резкий разрез ножом перед собой.")
                    .Stat("Урон удара", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(q.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(q.DashDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(q.DashSpeed, "0"))}")
                    .Stat("Область удара", $"сектор радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(q.StrikeRadius, "0"))} · угол {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.StrikeAngle, "0")}°")}")
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q.StunDuration, "0.##"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(q.KnockbackDistance, "0"))}");
                return b.ToString();
            },
        };

        static readonly AbilityVisual TohnoShikiW = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальхвагён",
            Icon = "Hud/tohno_w",
            Clip = "spell_two",
            Rate = 1.00f,
            CastFadeIn = 0.10f,
            Tail = 0.72f,
            TailRate = 1.00f,
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.TohnoShikiW w)) return null;
                float hitDmg = w.RawDamagePerHit(u);
                float totalDmg = w.RawTotalDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Обрушивает перед собой стремительную серию ударов ножом, слегка продвигаясь вперёд и прикрываясь фронтальным блоком.")
                    .Stat("Удары", $"{DescriptionBlocks.Val(w.SlashCount.ToString())} ударов за {DescriptionBlocks.Sec(w.FlurryDuration, "0.##")} · шаг {DescriptionBlocks.Sec(w.SlashInterval, "0.##")}")
                    .Stat("Урон за удар", DescriptionBlocks.Damage(hitDmg, $"{DescriptionBlocks.Num(w.DamagePerHitMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Суммарный урон", DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(w.DamagePerHitMult * w.SlashCount, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Область удара", $"круг радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(w.HitRadius, "0"))} в {DescriptionBlocks.Val(DescriptionBlocks.Num(w.HitForwardOffset, "0"))} впереди")
                    .Stat("Защита", DescriptionBlocks.Guard($"блок LVL {w.EffectiveDefenseLevel(u)} · сектор {DescriptionBlocks.Num(w.DefenseAngle, "0")}°"))
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.HitStunDuration, "0.##"))} ({DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.FinalStunDuration, "0.##"))} на финальном ударе)");
                return b.ToString();
            },
        };

        static readonly AbilityVisual TohnoShikiE = new AbilityVisual
        {
            Title = "Подброс и воздушный удар",
            Icon = "Hud/tohno_e",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.TohnoShikiE e)) return null;
                float launchDmg = e.RawLaunchDamage(u);
                float slamDmg = e.RawSlamDamage(u);
                float totalDmg = e.RawTotalDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Наносит направленный в цель удар, подбрасывая врага в воздух, затем поднимается к нему на пике дуги и вбивает обратно в землю.")
                    .Stat("Удар подброса", DescriptionBlocks.Damage(launchDmg, $"{DescriptionBlocks.Num(e.LaunchDamageMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Удар сверху", DescriptionBlocks.Damage(slamDmg, $"{DescriptionBlocks.Num(e.SlamDamageMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Суммарный урон", DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(e.LaunchDamageMult + e.SlamDamageMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(e.CastRange, "0")))
                    .Stat("Подброс", $"высота {DescriptionBlocks.Val(DescriptionBlocks.Num(e.LaunchHeight, "0"))} · срыв на землю через {DescriptionBlocks.Sec(e.PeakWaitDuration + e.AirWindupDuration, "0.##")}")
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.LaunchStunDuration, "0.##"))} при подбросе · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.SlamStunDuration, "0.##"))} при ударе вниз");
                return b.ToString();
            },
        };

        static readonly AbilityVisual TohnoShikiR = new AbilityVisual
        {
            Title = "Семнадцать разрезов",
            Icon = "Hud/tohno_r",
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.TohnoShikiR r)) return null;
                float slashDmg = r.RawDamagePerSlash(u);
                float totalDmg = r.RawTotalDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Замедляет восприятие врагов вокруг, приседает с Мистическими Глазами и совершает высокий прыжок вперёд. При контакте проходит сквозь цель и рассекает область 17 быстрыми разрезами.")
                    .Stat("Замедление", $"круг радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(r.SlowRadius, "0"))} · −{DescriptionBlocks.Val(DescriptionBlocks.Num(r.SlowPct, "0"))}% скорости на {DescriptionBlocks.Sec(r.SlowDuration, "0.##")}")
                    .Stat("Подготовка и прыжок", $"замах {DescriptionBlocks.Sec(r.WindupDuration, "0.##")} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(r.LeapDistance, "0"))} · высота {DescriptionBlocks.Val(DescriptionBlocks.Num(r.LeapHeight, "0"))}")
                    .Stat("Урон (17 разрезов)", $"{DescriptionBlocks.Damage(totalDmg, $"{r.SlashCount} × {DescriptionBlocks.Num(r.DamagePerSlashMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Val(DescriptionBlocks.Num(slashDmg, "0.#"))} за удар)")
                    .Stat("Область разрезов", $"круг радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(r.SlashRadius, "0"))}")
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.InitialStunDuration, "0.##"))} при контакте")
                    .Note("В прыжке неуязвим к способностям по площади. Доступно только в стойке Тоно.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual TohnoShikiD = new AbilityVisual
        {
            Title = "Смена стойки: Тоно / Наная",
            Icon = "Hud/tohno_d",
            DescribeWithUnit = DescribeTohnoShikiD,
        };

        static readonly AbilityVisual TohnoShikiDNanaya = new AbilityVisual
        {
            Title = "Смена стойки: Наная / Тоно",
            Icon = "Hud/nanaya_d",
            DescribeWithUnit = DescribeTohnoShikiD,
        };

        static string DescribeTohnoShikiD(Ability a, Unit u)
        {
            if (!(a is Core.TohnoShikiD d)) return null;
            bool nanaya = d.NanayaStance || d.Evolution == Core.TohnoEvolution.PureNanaya;
            int tohnoStacks = d.TohnoStacks;
            int nanayaStacks = d.NanayaStacks(u);
            int lenFloor = d.NanayaFloor(u);
            string nanayaVal = lenFloor > 0
                ? $"{DescriptionBlocks.Val($"{nanayaStacks} / {d.MaxStacks}")} {DescriptionBlocks.Muted($"(минимум {lenFloor} от мастера Лен)")}"
                : DescriptionBlocks.Val($"{nanayaStacks} / {d.MaxStacks}");
            var mind = d.GetMindState(u);
            string mindLabel = mind switch
            {
                Core.TohnoMindState.Balance => "Равновесие (усиленный ритм смены стойки)",
                Core.TohnoMindState.TohnoDominant => "Перекос Тоно (усиленные глаза · анемия после G)",
                Core.TohnoMindState.NanayaDominant => "Кровь Нанаи (быстрее рывки · откат за убийство)",
                _ => "Нейтральное состояние",
            };
            string evoLabel = d.Evolution switch
            {
                Core.TohnoEvolution.Satsujinki => "Сацудзинки (обе стойки · быстрые глаза · усиленный срез снарядов)",
                Core.TohnoEvolution.PureNanaya => "Чистый Наная (стойка Тоно отключена · открывает F — Сэнса · ускоренные рывки и сброс Q)",
                Core.TohnoEvolution.TrueTohno => "Истинный Тоно (смена стойки отключена · D — Мистические глаза · F — Разлом Смерти · G — Смертельный выпад)",
                _ => "Базовая форма (испытание пробуждения на 100 зарядах)",
            };
            if (d.Evolution == Core.TohnoEvolution.TrueTohno)
            {
                int storePct = (int)System.MathF.Round(d.DeferredStorePct);
                int popPct = (int)System.MathF.Round(d.DeferredPopHitRatio * 100f);
                return DescriptionBlocks.Create()
                    .Summary("Пассивно (смена стойки отключена): способности Тоно наносят свой обычный урон и дополнительно накладывают на вражеских героев отложенный урон линиями смерти (серая полоска на здоровье). Попадания способностью «Семнадцать разрезов» (R) или любой способностью при открытых Мистических глазах (D) постепенно раскрывают накопленный урон с каждым ударом.")
                    .Stat("Форма", DescriptionBlocks.Val("Истинный Тоно (D — Мистические глаза · F — Разлом Смерти · G — Смертельный выпад)"))
                    .Stat("Накопление", $"+{DescriptionBlocks.Val($"{storePct}%")} от нанесённого урона способностей Тоно в отложенный урон")
                    .Stat("Пошаговое раскрытие", $"при попадании R или с открытыми глазами (D) каждый удар дополнительно раскрывает до {DescriptionBlocks.Val($"{popPct}%")} от урона удара из накопленного запаса")
                    .Stat("Угасание", $"держится {DescriptionBlocks.Sec(d.DeferredDecayDelay, "0.#")} после последнего попадания, затем спадает по {DescriptionBlocks.Val($"{DescriptionBlocks.Num(d.DeferredDecayPctPerSec, "0.#")}%/с")} (нельзя развеять)")
                    .Note("Накопленный отложенный урон отображается серой полоской на здоровье врага: способность G «Смертельный выпад» полностью взрывает весь этот запас при ударе и учитывает его в пороге мгновенной казни (эффективное здоровье ниже 35%).")
                    .ToString();
            }
            string stanceLabel = nanaya
                ? (d.Evolution == Core.TohnoEvolution.PureNanaya ? "Наная (Q, W, E, F, R, G)" : "Наная (Q, W, E, R, G)")
                : "Тоно (Q, W, E, R, G)";
            var b = DescriptionBlocks.Create()
                .Summary("Активно: мгновенно переключает набор способностей на Q, W, E, R и G между стилем Тоно Сики и стилем Нанаи Сики без прерывания действий. Нажатие D в короткое окно сразу после попадания способностью отменяет задержку после удара, делает шаг к курсору и даёт бонусные заряды выбранной стойки.")
                .Summary($"Пассивно: накапливает до {d.MaxStacks} зарядов Тоно и до {d.MaxStacks} зарядов Нанаи на весь матч. Баланс или перекос шкал меняет свойства героя, а достижение {d.MaxStacks} зарядов переносит Тоно на ментальную арену: победа в QTE-схватке навсегда пробуждает форму, а провал возвращает на поле боя с потерей {d.QteFailStackPenalty} зарядов.")
                .Stat("Форма и состояние", $"{DescriptionBlocks.Val(evoLabel)} · {DescriptionBlocks.Muted(mindLabel)}")
                .Stat("Текущая стойка", DescriptionBlocks.Val(stanceLabel))
                .Stat("Заряды Тоно", $"{DescriptionBlocks.Val($"{tohnoStacks} / {d.MaxStacks}")} · {DescriptionBlocks.Guard($"+{d.SkillHitStacks}")} за поражённого врага способностью Тоно · {DescriptionBlocks.Guard("+1/с")} в режиме Мистических глаз (G) · {DescriptionBlocks.Ctrl($"−{d.KillTohnoPenalty}")} за убийство")
                .Stat("Заряды Нанаи", $"{nanayaVal} · {DescriptionBlocks.Guard($"+{d.SkillHitStacks}")} за поражённого врага способностью Нанаи · {DescriptionBlocks.Guard($"+{d.KillNanayaGain}")} за убийство · {DescriptionBlocks.Ctrl($"−{d.DeathNanayaPenalty}")} за смерть · {DescriptionBlocks.Guard($"+{d.LenMasterNanayaBonus}")} несгораемо при мастере Лен")
                .Stat("Ритм смены стойки", $"окно {DescriptionBlocks.Sec(d.StanceCancelWindowDuration, "0.##")} после попадания · шаг {DescriptionBlocks.Val(DescriptionBlocks.Num(d.StanceCancelStep, "0"))} ({DescriptionBlocks.Val(DescriptionBlocks.Num(d.BalanceStanceCancelStep, "0"))} в Равновесии) · {DescriptionBlocks.Guard($"+{d.StanceCancelBonusStacks}")} заряда · в Равновесии +{DescriptionBlocks.Val($"{DescriptionBlocks.Num(d.BalanceResonanceDamagePct, "0")}%")} урона следующей атаки")
                .Stat("Эволюция (100 · QTE)", $"100 Тоно → Сацудзинки (обе стойки, быстрые глаза и усиленный срез снарядов) · 100 Нанаи → Чистый Наная (только Наная, открывает F — Сэнса и контр на G — Кёкся · Наная, +{DescriptionBlocks.Val($"{DescriptionBlocks.Num(d.PureNanayaDashSpeedPct, "0")}%")} к скорости рывков, сброс Q за убийство) · 100/100 → Истинный Тоно (D — Мистические глаза, F — Разлом Смерти, G — Смертельный выпад, пассивный отложенный урон) · провал QTE снимает {DescriptionBlocks.Ctrl($"−{d.QteFailStackPenalty}")} зарядов")
                .Note("При перекосе в Нанаю убийство вражеского героя на 3.5 с принудительно фиксирует стойку Нанаи. При перекосе в Тоно удержание Мистических глаз дольше 6 с вызывает краткую анемию после надевания очков.");
            return b.ToString();
        }

        static readonly AbilityVisual SatsujinkiF = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальчжун (Разлом Смерти)",
            Icon = "Hud/tohno_f2",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.SatsujinkiF f)) return null;
                float slamDmg = f.RawSlamDamage(u);
                int effLvl = f.EffectiveCombatLevel(u);
                var b = DescriptionBlocks.Create()
                    .Summary("После короткого замаха взмывает в воздух по плавной дуге и обрушивается на выбранную точку, оглушая врагов вокруг и раскалывая землю. Спустя мгновение разлом поглощает оставшихся в области врагов, а затем сбрасывает их с неба прямо рядом с Тоно с сокрушительным ударом.")
                    .Stat("Прыжок и удар", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.MaxRange, "0"))} · замах {DescriptionBlocks.Sec(f.WindupDuration, "0.##")} · область {DescriptionBlocks.Val(DescriptionBlocks.Num(f.ImpactRadius, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.ImpactStunDuration, "0.##"))}")
                    .Stat("Разлом земли", $"детонация через {DescriptionBlocks.Sec(f.FissureDelay, "0.##")} · область {DescriptionBlocks.Val(DescriptionBlocks.Num(f.FissureRadius, "0"))} · уровень {DescriptionBlocks.Guard($"LVL {effLvl}")}")
                    .Stat("Изгнание и падение", $"исчезновение на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.BanishDuration, "0.##"))} · падение {DescriptionBlocks.Sec(f.DropDuration, "0.##")} рядом с Тоно · урон при падении {DescriptionBlocks.Damage(slamDmg, $"{DescriptionBlocks.Num(f.SlamDamageMult, "0.##")} × ЛОВ", isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.SlamStunDuration, "0.##"))}")
                    .Note("Доступно на F в форме «Истинный Тоно». Во время замаха, прыжка и пике неуязвим к способностям по площади. Урон от падения также накладывает и раскрывает отложенный урон Истинного Тоно.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaQ = new AbilityVisual
        {
            Title = "Сёмчхо · Чхирья",
            Icon = "Hud/nanaya_q",
            Clip = "spell_four",
            Rate = 2.00f,
            CastFadeIn = 0.08f,
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaQ q)) return null;
                float dmg = q.RawDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Совершает направленный в цель самонаводящийся рывок. При попадании рассекает и оглушает врага, мгновенно пролетая насквозь за его спину.")
                    .Stat("Урон удара", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(q.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Рывок", $"дальность применения {DescriptionBlocks.Val(DescriptionBlocks.Num(q.CastRange, "0"))} · преследование до {DescriptionBlocks.Val(DescriptionBlocks.Num(q.DashMaxDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(q.EffectiveDashSpeed(u), "0"))}")
                    .Stat("Пролёт насквозь", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(q.PassThroughDistance, "0"))} за {DescriptionBlocks.Sec(q.PassThroughDuration, "0.##")}")
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q.StunDuration, "0.##"))} · сдвиг {DescriptionBlocks.Val(DescriptionBlocks.Num(q.TargetPushDistance, "0"))}");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaW = new AbilityVisual
        {
            Title = "Островной владыка · Суволь",
            Icon = "Hud/nanaya_w",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaW w)) return null;
                float dmg = w.RawPassDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Мгновенно отскакивает назад сальто и в полёте метает нож вперёд. Если нож попадает во врага, оглушает его, переносится за спину и после короткой паузы пролетает насквозь через всех врагов на линии.")
                    .Stat("Отскок назад", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.BackDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(w.BackSpeed, "0"))}")
                    .Stat("Бросок ножа", $"уровень LVL {w.KnifeLevel} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.KnifeRange, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(w.KnifeSpeed, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.KnifeStunDuration, "0.##"))}")
                    .Stat("Урон прохода", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(w.PassDamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Проход насквозь", $"пауза {DescriptionBlocks.Sec(w.StalkPauseDuration, "0.##")} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.PassDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(w.PassHitRadius * 2f, "0"))}")
                    .Stat("Контроль прохода", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.PassStunDuration, "0.##"))}")
                    .Note($"Во время отскока назад неуязвим к способностям по площади. В форме «Чистый Наная» завершение отскока или прохода на {DescriptionBlocks.Sec(w.PostWWindowDuration, "0.#")} открывает приёмы продолжения на Q и E.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaQ2 = new AbilityVisual
        {
            Title = "Сёмчхо · Чхирья (Восходящий удар)",
            Icon = "Hud/nanaya_q2",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaQ2 q2)) return null;
                float h1 = q2.RawHit1Damage(u);
                float h2 = q2.RawHit2Damage(u);
                float h3 = q2.RawHit3Damage(u);
                float total = q2.RawTotalDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("После короткого замаха совершает стремительный рывок-удар в выбранном направлении. При столкновении с врагом протаскивает его вперёд, подбрасывает в воздух ударом ноги и в прыжке вбивает обратно в землю с отскоком назад.")
                    .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.DashDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.EffectiveDashSpeed(u), "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.DashHitRadius * 2f, "0"))}")
                    .Stat("Серия из 3 ударов", $"{DescriptionBlocks.Damage(total, $"{DescriptionBlocks.Num(q2.Hit1DamageMult + q2.Hit2DamageMult + q2.Hit3DamageMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Val(DescriptionBlocks.Num(h1, "0.#"))} + {DescriptionBlocks.Val(DescriptionBlocks.Num(h2, "0.#"))} + {DescriptionBlocks.Val(DescriptionBlocks.Num(h3, "0.#"))})")
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q2.Hit1StunDuration, "0.##"))} → подбрасывание (высота {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.LaunchHeight, "0"))}) → вбивание в землю {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q2.Hit3StunDuration, "0.##"))}")
                    .Note("Доступно на Q после применения W в форме «Чистый Наная». Оглушение Нанаи или уход цели прерывает серию.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaE2 = new AbilityVisual
        {
            Title = "Сёмчхо · Кёкся (Тройной выпад)",
            Icon = "Hud/nanaya_e2",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaE2 e2)) return null;
                float s1 = e2.RawStrike1Damage(u);
                float s2 = e2.RawStrike2Damage(u);
                float s3 = e2.RawStrike3Damage(u);
                float total = e2.RawTotalDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Мгновенно перехватывает выбранного врага в ближнем бою и проводит молниеносную серию из трёх рассекающих выпадов с преследованием цели и мощным отбрасывающим финальным разрезом.")
                    .Stat("Дальность применения", DescriptionBlocks.Val(DescriptionBlocks.Num(e2.CastRange, "0")))
                    .Stat("Серия из 3 ударов", $"{DescriptionBlocks.Damage(total, $"{DescriptionBlocks.Num(e2.Strike1DamageMult + e2.Strike2DamageMult + e2.Strike3DamageMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Val(DescriptionBlocks.Num(s1, "0.#"))} + {DescriptionBlocks.Val(DescriptionBlocks.Num(s2, "0.#"))} + {DescriptionBlocks.Val(DescriptionBlocks.Num(s3, "0.#"))})")
                    .Stat("Контроль и отбрасывание", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.StrikeStunDuration, "0.##"))} ({DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.Strike3StunDuration, "0.##"))} на 3-м ударе) · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(e2.Knockback1Distance, "0"))} / {DescriptionBlocks.Val(DescriptionBlocks.Num(e2.Knockback1Distance, "0"))} / {DescriptionBlocks.Val(DescriptionBlocks.Num(e2.Knockback3Distance, "0"))}")
                    .Note("Доступно на E после применения W в форме «Чистый Наная». Оглушение Нанаи или разрыв дистанции прерывает серию.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaE = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальчжомчхун",
            Icon = "Hud/nanaya_e",
            Clip = "spell_three",
            Rate = 1.90f,
            CastFadeIn = 0.10f,
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaE e)) return null;
                float w1Dmg = e.RawWave1Damage(u);
                float w2Hit = e.RawWave2HitDamage(u);
                float w2Total = e.RawWave2TotalDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Делает стремительный рывок вперёд, после чего (как при контакте, так и в конце дистанции) наносит мощный разрез и скользит вперёд, обрушивая перед собой серию из 8 ударов под защитным блоком.")
                    .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(e.DashDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(e.EffectiveDashSpeed(u), "0"))}")
                    .Stat("Волна 1", $"{DescriptionBlocks.Damage(w1Dmg, $"{DescriptionBlocks.Num(e.Wave1DamageMult, "0.##")} × ЛОВ", isPure: false)} · круг радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Wave1Radius, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.Wave1StunDuration, "0.##"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Wave1PushDistance, "0"))}")
                    .Stat("Волна 2 (скольжение)", $"{DescriptionBlocks.Damage(w2Total, $"{e.Wave2HitCount} × {DescriptionBlocks.Num(e.Wave2DamagePerHitMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Val(DescriptionBlocks.Num(w2Hit, "0.#"))} за удар) · путь {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Wave2SlideDistance, "0"))} за {DescriptionBlocks.Sec(e.Wave2Duration, "0.##")}")
                    .Stat("Область скольжения", $"круг радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Wave2Radius, "0"))} в {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Wave2ForwardOffset, "0"))} впереди")
                    .Stat("Защита", DescriptionBlocks.Guard($"блок LVL {e.Wave1Level} на 1-й волне · LVL {e.EffectiveCombatLevel(u)} при скольжении · сектор {DescriptionBlocks.Num(e.DefenseAngle, "0")}°"))
                    .Stat("Контроль 2-й волны", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.Wave2HitStunDuration, "0.##"))} ({DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.Wave2FinalStunDuration, "0.##"))} на финальном ударе)");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaR = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальчхон (Кёкся · Наная)",
            Icon = "Hud/nanaya_r",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaR r)) return null;
                float knifeDmg = r.RawKnifeDamage(u);
                float finDmg = r.RawFinisherDamage(u);
                float totalDmg = r.RawTotalDamage(u);
                var b = DescriptionBlocks.Create()
                    .Summary("После замаха метает вперёд быстрый нож, оставаясь на месте до конца его полёта. При попадании во врага оглушает цель, мгновенно оказывается прямо перед ней, выдерживает паузу и наносит сокрушительный рассекающий удар с отскоком назад.")
                    .Stat("Бросок ножа", $"уровень LVL {r.KnifeLevel} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(r.KnifeRange, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(r.EffectiveKnifeSpeed(u), "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(r.KnifeRadius * 2f, "0"))}")
                    .Stat("Урон ножа", DescriptionBlocks.Damage(knifeDmg, $"{DescriptionBlocks.Num(r.KnifeDamageMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Урон добивания", DescriptionBlocks.Damage(finDmg, $"{DescriptionBlocks.Num(r.FinisherDamageMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Суммарный урон", DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(r.KnifeDamageMult + r.FinisherDamageMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Удержание и отскок", $"пауза перед ударом {DescriptionBlocks.Sec(r.HoldDuration, "0.##")} · отскок назад {DescriptionBlocks.Val(DescriptionBlocks.Num(r.FinisherBackDistance, "0"))}")
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.KnifeStunDuration, "0.##"))} при попадании ножа · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.FinisherStunDuration, "0.##"))} при добивании")
                    .Note("Оглушение Нанаи или уход цели дальше допустимой дистанции во время паузы прерывает добивание.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaF = new AbilityVisual
        {
            Title = "Сэнса · Цепь рикошетов",
            Icon = "Hud/nanaya_f",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaF f)) return null;
                float bounceDmg = f.RawSegmentDamage(u, 0);
                float finalBaseDmg = f.RawFinalDiveDamage(u, 0);
                float maxDmg = f.RawMaxBounceDamage(u);
                float finalSpd = f.EffectiveFinalDiveSpeed(u, 0);
                float bounceSpd = f.EffectiveSegmentSpeed(u, 0);
                int repeatPct = (int)System.MathF.Round(f.RepeatHitDamageScale * 100f);
                var b = DescriptionBlocks.Create()
                    .Summary("Запрыгивает на выбранное здание Фуюки, может перепрыгивать со здания на здание, метать нож R прямо с высоты или спланировать цепочку отталкиваний от соседних стен с пикирующим выпадом на W. На каждом перелёте между стенами Наная пикирует прямо на врага в коридоре, разрезает его и рикошетит вверх на следующую стену.")
                    .Stat("Подъём и перепрыжки", $"подъём {DescriptionBlocks.Val(DescriptionBlocks.Num(f.ClimbRange, "0"))} · до {DescriptionBlocks.Val(f.MaxVaults.ToString())} перепрыжек на F (дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.VaultRange, "0"))}) · окно планирования {DescriptionBlocks.Sec(f.PlanDuration, "0.#")}")
                    .Stat("Отскоки (Q) и пике (W)", $"до {DescriptionBlocks.Val(f.MaxWallBounces.ToString())} отскоков на Q (дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.BounceRange, "0"))}, скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(bounceSpd, "0"))}) · финальный выпад на W (дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.FinalDiveRange, "0"))}, скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(finalSpd, "0"))}, самонаводка {DescriptionBlocks.Val(DescriptionBlocks.Num(f.HomingCorridorRadius, "0"))})")
                    .Stat("Урон рикошета и выпада", $"отскок {DescriptionBlocks.Damage(bounceDmg, $"{DescriptionBlocks.Num(f.BaseDamageMult, "0.##")} × ЛОВ", isPure: false)} · финал {DescriptionBlocks.DamageRange(finalBaseDmg, maxDmg, $"{DescriptionBlocks.Num(f.FinalDamageMult, "0.##")} → {DescriptionBlocks.Num(f.FinalDamageMult + f.MaxWallBounces * f.DamageBonusPerBounceMult, "0.##")} × ЛОВ", isPure: false)} (+{DescriptionBlocks.Val(DescriptionBlocks.Num(f.DamageBonusPerBounceMult, "0.##"))} × ЛОВ за каждый отскок · повторные попадания {DescriptionBlocks.Val($"{repeatPct}%")})")
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.PassStunDuration, "0.##"))} на пролёте · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.FinalStunDuration, "0.##"))} на финальном ударе (мгновенный проход сквозь цель)")
                    .Note($"Открывается в форме «Чистый Наная» (100 зарядов Нанаи). На здании: F на другое здание — перепрыг с обновлением окна; Q — добавить отталкивание от стены; W — запустить цепочку и обрушиться на цель; R — метнуть нож с высоты (при попадании спускается к цели); F на землю, ПКМ или Стоп — спрыгнуть вниз с перезарядкой {DescriptionBlocks.Sec(f.CancelCooldown, "0.#")}. Во время подъёма, перепрыжек и планирования неуязвим к способностям по площади.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaFRouteQ = new AbilityVisual
        {
            Title = "Сэнса · Точка рикошета",
            Icon = "Hud/nanaya_f_q",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaFRouteOrder ro) || ro.Owner == null) return null;
                var f = ro.Owner;
                return DescriptionBlocks.Create()
                    .Summary("Добавляет следующее здание в цепочку отталкиваний «Сэнсы» или указывает финальную точку приземления на земле.")
                    .Stat("Дальность отрезка", DescriptionBlocks.Val(DescriptionBlocks.Num(f.BounceRange, "0")))
                    .Stat("Отскоки от стен", $"{DescriptionBlocks.Val($"{f.WallBouncesPlanned} / {f.MaxWallBounces}")}")
                    .Note("Нельзя отталкиваться от одного и того же здания два раза подряд. Клик по земле завершает маршрут.")
                    .ToString();
            },
        };

        static readonly AbilityVisual NanayaFRouteW = new AbilityVisual
        {
            Title = "Сэнса · Запуск цепи",
            Icon = "Hud/nanaya_f_w",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaFRouteOrder ro) || ro.Owner == null) return null;
                var f = ro.Owner;
                return DescriptionBlocks.Create()
                    .Summary("Мгновенно запускает серию отталкиваний и обрушивается финальным выпадом на цель. На каждом отскоке между стенами Наная пикирует прямо на врага в коридоре и отталкивается от него на следующую стену, а на финальном выпаде наводится в цель и мгновенно проходит насквозь с сокрушительным разрезом.")
                    .Stat("Дальность и скорость выпада", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(f.FinalDiveRange, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(f.EffectiveFinalDiveSpeed(u, f.WallBouncesPlanned), "0"))}")
                    .Stat("Урон финала", DescriptionBlocks.Damage(f.RawFinalDiveDamage(u, f.WallBouncesPlanned), $"{DescriptionBlocks.Num(f.FinalDamageMult + f.WallBouncesPlanned * f.DamageBonusPerBounceMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Запланировано отскоков", DescriptionBlocks.Val($"{f.WallBouncesPlanned} / {f.MaxWallBounces}"))
                    .ToString();
            },
        };

        static readonly AbilityVisual TohnoShikiCombo = new AbilityVisual
        {
            Title = "Мистические глаза восприятия смерти",
            Icon = "Hud/tohno_eyes",
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.TohnoShikiCombo g)) return null;
                var mod = TohnoMysticEyesModifier.Of(u);
                bool trueTohno = Core.TohnoShikiD.IsTrueTohno(u);
                string keyLabel = trueTohno ? "D" : "G";
                var b = DescriptionBlocks.Create()
                    .Summary($"Снимает очки, открывая Мистические глаза: мир вокруг покрывается красными линиями смерти, Тоно получает бонус к урону и скорости передвижения и автоматически разрезает вражеские снаряды до LVL {g.EffectiveProjectileSliceMaxLevel(u)} перед собой. Пока очки сняты, его радиус обзора навсегда уменьшается каждую секунду до конца игры; повторное нажатие {keyLabel} мгновенно возвращает очки на место.")
                    .Stat("Усиление", $"+{DescriptionBlocks.Val(DescriptionBlocks.Num(g.OutgoingDamagePercent, "0"))}% исходящего урона · +{DescriptionBlocks.Val(DescriptionBlocks.Num(g.MoveSpeedPercent, "0"))}% скорости передвижения · {DescriptionBlocks.Guard("+1 заряд Тоно/с")}")
                    .Stat("Разрез снарядов", $"вражеские снаряды до {DescriptionBlocks.Guard($"LVL {g.EffectiveProjectileSliceMaxLevel(u)}")} впереди (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(g.ProjectileSliceRange, "0"))} · сектор {DescriptionBlocks.Val(DescriptionBlocks.Num(g.EffectiveProjectileSliceAngle(u), "0"))}°)")
                    .Stat("Необратимый срез обзора", $"−{DescriptionBlocks.Val(DescriptionBlocks.Num(g.EffectiveVisionDecayPerSecond(u), "0"))} обзора в секунду навсегда до конца игры (от {DescriptionBlocks.Val(DescriptionBlocks.Num(g.StartVisionRadius, "0"))} до {DescriptionBlocks.Val(DescriptionBlocks.Num(g.MinVisionRadius, "0"))})")
                    .Stat("Повторное нажатие", $"надеть очки через {DescriptionBlocks.Sec(g.RecastCooldown, "0.##")} · полная перезарядка после снятия режима {DescriptionBlocks.Sec(g.Cooldown, "0")}");
                float curVis = mod != null ? mod.CurrentVisionRadius : g.PermanentVisionRadius;
                if (curVis < g.StartVisionRadius - 0.5f || (mod != null && mod.Active))
                    b.Stat("Текущий лимит обзора", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(curVis, "0"))} из {DescriptionBlocks.Val(DescriptionBlocks.Num(g.StartVisionRadius, "0"))}");
                if (trueTohno && Core.TohnoShikiD.Of(u) is Core.TohnoShikiD d)
                {
                    int storePct = (int)System.MathF.Round(d.DeferredStorePct);
                    int popPct = (int)System.MathF.Round(d.DeferredPopHitRatio * 100f);
                    b.Stat("Отложенный урон (пассивно)", $"+{DescriptionBlocks.Val($"{storePct}%")} от урона способностей Тоно (серая полоска на HP врага) · раскрывается по {DescriptionBlocks.Val($"{popPct}%")} от удара при попадании R или с открытыми глазами (D)");
                    b.Note("В форме «Истинный Тоно» переносится на клавишу D, не вызывает анемию после снятия режима, позволяет любым способностям Тоно постепенно раскрывать отложенный урон на враге и учитывает его в пороге казни G (<35% эффективного HP).");
                }
                else
                    b.Note("Пока очки сняты, Тоно видит только собственным сужающимся зрением (обзор союзников и вардов не раскрывает карту). Когда очки надеты обратно, общий обзор команды возвращается, но сниженный личный радиус обзора сохраняется на всю игру.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaCombo = new AbilityVisual
        {
            Title = "Наная · Сомёнчам",
            Icon = "Hud/nanaya_combo",
            Clip = "stand",
            Rate = 1.00f,
            CastFadeIn = 0.04f,
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.NanayaCombo g)) return null;
                float agi = u != null ? u.Agility : 0f;
                float totalDmg = agi * g.TotalAgiMult;
                float finalDmg = agi * g.FinalAgiMult;
                var b = DescriptionBlocks.Create()
                    .Summary("Направленная в цель казнь в облике Нанаи: исчезает в темноте, обрушивает 8 атак двойников, переходит в круговую серию, подбрасывает врага высоко в воздух для серии разрезов и завершает падением на землю.")
                    .Stat("Суммарный урон", DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(g.TotalAgiMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Финальный удар", DescriptionBlocks.Damage(finalDmg, $"{DescriptionBlocks.Num(g.FinalAgiMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Этапы урона", $"({Core.NanayaCombo.SoloCount} × {DescriptionBlocks.Num(g.SoloStrikeAgiMult, "0.##")} + {Core.NanayaCombo.OrbitTickCount} × {DescriptionBlocks.Num(g.OrbitTickAgiMult, "0.##")} + {DescriptionBlocks.Num(g.CrossBurstAgiMult, "0.##")} + {Core.NanayaCombo.AerialTickCount} × {DescriptionBlocks.Num(g.AerialTickAgiMult, "0.##")} + {DescriptionBlocks.Num(g.Act2SlashAgiMult, "0.##")} + {DescriptionBlocks.Num(g.Act2BloodBurstAgiMult, "0.##")}) × ЛОВ")
                    .Stat("Подброс", $"пик высоты {DescriptionBlocks.Val(DescriptionBlocks.Num(g.PeakHeight, "0"))} · длительность {DescriptionBlocks.Sec(g.TotalDuration, "0.##")}")
                    .Stat("Контроль", $"удержание на время казни · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.PostStunDuration, "0.##"))} после приземления")
                    .Stat("Защита захвата", DescriptionBlocks.Guard($"уровень атаки LVL {g.EffectiveCombatLevel(u)}"))
                    .Note("Доступно в стойке Нанаи (до пробуждения Чистого Нанаи). В раундовых матчах применяется один раз за раунд. Удары до приземления не могут убить цель раньше финального удара; при попадании автоматически надевает очки Тоно.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual TrueTohnoCombo = new AbilityVisual
        {
            Title = "Прямой удар Глаз Смерти · Смертельный выпад",
            Icon = "Hud/true_tohno_combo",
            Clip = "stand",
            Rate = 1.00f,
            CastFadeIn = 0.04f,
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.TrueTohnoCombo g)) return null;
                float dmg = g.RawDamage(u);
                int hpPct = (int)System.MathF.Round(g.ExecuteHpPercent);
                return DescriptionBlocks.Create()
                    .Summary("Направленный в цель смертельный приём Истинного Тоно: подсекает ноги врага двумя стремительными разрезами, валит его на землю и пронзает точку смерти, нанося огромный чистый урон и взрывая весь накопленный запас отложенного урона.")
                    .Stat("Урон удара", $"{DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(g.DamageAgiMult, "0.##")} × ЛОВ", isPure: true)} + весь накопленный отложенный урон")
                    .Stat("Мгновенная казнь", $"при эффективном здоровье ниже {DescriptionBlocks.Ctrl($"{hpPct}%")} от максимума (с учётом отложенного урона) мгновенно убивает цель")
                    .Stat("Дальность и длительность", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(g.CastRange, "0"))} · длительность {DescriptionBlocks.Sec(g.TotalDuration, "0.##")}")
                    .Stat("Уровень атаки", DescriptionBlocks.Guard($"LVL {g.EffectiveCombatLevel(u)}"))
                    .Note("Доступно на G в форме «Истинный Тоно» на любую вражескую цель. В раундовых матчах применяется один раз за раунд. Во время приёма угасание отложенного урона на цели и уменьшение обзора от Мистических глаз приостанавливаются.")
                    .ToString();
            },
        };

        static readonly AbilityVisual PureNanayaCombo = new AbilityVisual
        {
            Title = "Кёкся · Наная",
            Icon = "Hud/pure_nanaya_combo",
            Clip = "stand",
            Rate = 1.00f,
            CastFadeIn = 0.04f,
            PlayOutRate = -1f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.PureNanayaCombo g)) return null;
                float dmg = g.RawDamage(u);
                int hpPct = (int)System.MathF.Round(g.ExecuteHpPercent);
                return DescriptionBlocks.Create()
                    .Summary("Мгновенно входит в контрстойку Чистого Нанаи. При получении вражеского удара от порогового урона полностью поглощает его, отскакивает с броском ножа, мгновенно оказывается на плечах противника и сворачивает ему шею.")
                    .Stat("Контрстойка", $"окно {DescriptionBlocks.Sec(g.StanceDuration, "0.##")} · порог срабатывания {DescriptionBlocks.Val($"{DescriptionBlocks.Num(g.CounterMinDamage, "0")}+")} урона за удар (без периодического урона)")
                    .Stat("Урон казни", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(g.DamageAgiMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Мгновенная казнь", $"при здоровье цели не выше {DescriptionBlocks.Ctrl($"{hpPct}%")} от максимума мгновенно убивает противника")
                    .Stat("Контроль и уровень", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.PostStunDuration, "0.##"))} после приземления · уровень атаки {DescriptionBlocks.Guard($"LVL {g.EffectiveCombatLevel(u)}")}")
                    .Note("Доступно на G в форме «Чистый Наная». В раундовых матчах срабатывание ограничено одним разом за раунд. Во время ожидания удара Наная сохраняет полную свободу передвижения и действий.")
                    .ToString();
            },
        };
    }
}
