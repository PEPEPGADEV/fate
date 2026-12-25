using Fbt.Core;

namespace Fbt.View
{
    // Clips are played by the loadout view (ValencinaLoadoutView): their rate follows her cast speed.
    public sealed partial class AbilityVisual
    {
        static readonly AbilityVisual ValencinaD = new AbilityVisual
        {
            Title = "Sezionatura di Cervo",
            Icon = "Hud/valencina_d",
            Describe = a => DescribeValencinaD(a, null),
            DescribeWithUnit = DescribeValencinaD,
        };

        static readonly AbilityVisual ValencinaQ = new AbilityVisual
        {
            Title = "Colpi di Taglio",
            Icon = "Hud/valencina_q",
            Describe = a => DescribeValencinaQ(a, null),
            DescribeWithUnit = DescribeValencinaQ,
        };

        static readonly AbilityVisual ValencinaQRecast = new AbilityVisual
        {
            Title = "Colpo di Punta",
            Icon = "Hud/valencina_q2",
            Describe = a => DescribeValencinaQRecast(a, null),
            DescribeWithUnit = DescribeValencinaQRecast,
        };

        static readonly AbilityVisual ValencinaW = new AbilityVisual
        {
            Title = "Sezionatura di Coniglio",
            Icon = "Hud/valencina_w",
            Describe = a => DescribeValencinaW(a, null),
            DescribeWithUnit = DescribeValencinaW,
        };

        static readonly AbilityVisual ValencinaWRecast = new AbilityVisual
        {
            Title = "Coniglio: обратный проход",
            Icon = "Hud/valencina_w2",
            Describe = a => DescribeValencinaWRecast(a, null),
            DescribeWithUnit = DescribeValencinaWRecast,
        };

        static readonly AbilityVisual ValencinaF = new AbilityVisual
        {
            Title = "I'll Gladly Blast a Hole Through You",
            Icon = "Hud/valencina_f",
            Describe = a => DescribeValencinaF(a, null),
            DescribeWithUnit = DescribeValencinaF,
        };

        static readonly AbilityVisual ValencinaR = new AbilityVisual
        {
            Title = "Sezionatura di Elefante",
            Icon = "Hud/valencina_r",
            Describe = a => DescribeValencinaR(a, null),
            DescribeWithUnit = DescribeValencinaR,
        };

        static readonly AbilityVisual[] ValencinaFStrikes =
        {
            ValencinaStrikeVisual("Blast a Hole: второй выстрел", "Hud/valencina_f"),
            ValencinaStrikeVisual("Blast a Hole: разрез", "Hud/valencina_f"),
        };

        static readonly AbilityVisual[] ValencinaRStrikes =
        {
            ValencinaStrikeVisual("Elefante: второй выпад", "Hud/valencina_r"),
            ValencinaStrikeVisual("Elefante: третий выпад", "Hud/valencina_r"),
            ValencinaStrikeVisual("Elefante: последний разрез", "Hud/valencina_r"),
        };

        static readonly AbilityVisual ValencinaG = ValencinaDisposal("Hud/valencina_g"), ValencinaGReady = ValencinaDisposal("Hud/valencina_g_ready");

        static readonly AbilityVisual[] ValencinaGStrikes =
        {
            ValencinaStrikeVisual("Disposal: второй удар", "Hud/valencina_g_ready"),
            ValencinaStrikeVisual("Disposal: третий удар", "Hud/valencina_g_ready"),
            ValencinaStrikeVisual("Disposal: клинок в цель", "Hud/valencina_g_ready"),
            ValencinaStrikeVisual("Disposal: выстрел в упор", "Hud/valencina_g_ready"),
        };

        static AbilityVisual ValencinaDisposal(string icon) => new AbilityVisual
        {
            Title = "Disposal",
            Icon = icon,
            Describe = a => DescribeValencinaG(a, null),
            DescribeWithUnit = DescribeValencinaG,
            RejectReason = (world, hero, caster, active) => active is not Core.ValencinaG { Running: false } g ? null
                : RejectInOverheat(world, hero, caster, active) ?? (g.Open || world.Wtf ? null : "НУЖЕН ПЕРЕГРЕВ"),
        };

        static AbilityVisual ValencinaStrikeVisual(string title, string icon) => new AbilityVisual
        {
            Title = title,
            Icon = icon,
            Describe = a => DescribeValencinaStrike(a, null),
            DescribeWithUnit = DescribeValencinaStrike,
        };

        static readonly AbilityVisual ValencinaE = new AbilityVisual
        {
            Title = "Предвидение",
            Icon = "Hud/valencina_e",
            Describe = a => DescribeValencinaE(a, null),
            DescribeWithUnit = DescribeValencinaE,
            RejectReason = RejectInOverheat,
        };

        static string RejectInOverheat(Simulation world, Unit hero, Unit caster, Ability active) =>
            Core.ValencinaD.Of(caster) is Core.ValencinaD d && (d.Overheated || d.Eye <= 0) ? "ПЕРЕГРЕВ" : null;

        static string AgiFormula(float mult) => $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ";

        static string ScorchText(bool scorch, Core.ValencinaD d) => !scorch || d == null ? ""
            : $" {DescriptionBlocks.Muted($"(Ожог: {DescriptionBlocks.Num(d.ScorchDamagePerBurn, "0")} урона за стак Горения, затем +{d.ScorchBurnStacks} Горения)")}";

        static Core.ValencinaSeriesStrike FindValencinaStrike(Unit u, Core.ValencinaSeries series, int number)
        {
            if (u == null || series == null) return null;
            for (int i = 0; i < u.Abilities.Count; i++)
                if (u.Abilities[i] is Core.ValencinaSeriesStrike s && s.Series == series && s.Number == number)
                    return s;
            return null;
        }

        static string DescribeValencinaD(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaD d)) return null;
            bool candela = Core.ValencinaTalents.HasCandela(u);
            bool contrappunto = Core.ValencinaTalents.HasContrappunto(u);
            bool preda = Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Preda);
            float h1 = d.HitDamage(1), h2 = d.HitDamage(2), h3 = d.HitDamage(3);
            string cutsText = preda
                ? $"{Core.ValencinaTalents.PredaCuts} золотых попадания (Preda Segnata)"
                : $"{d.IncisionCuts} золотых попадания";

            var desc = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Активно:")} совершает рывок сквозь врагов и открывает серию до {DescriptionBlocks.Val(Core.ValencinaD.CervoHits.ToString())} ударов по повторному нажатию D в ритм.")
                .Stat("Рывок", $"{DescriptionBlocks.Damage(AgiDmg(u, d.LungeDamageMultiplier), AgiFormula(d.LungeDamageMultiplier), false)} {DescriptionBlocks.Muted($"· дальность {DescriptionBlocks.Num(d.LungeDistance, "0")} · ширина {DescriptionBlocks.Num(d.LungeHitRadius * 2f, "0")}")}")
                .Stat("Удары 1–3", $"{DescriptionBlocks.DamageRange(AgiDmg(u, h1), AgiDmg(u, h3), $"{DescriptionBlocks.Num(h1, "0.##")} / {DescriptionBlocks.Num(h2, "0.##")} / {DescriptionBlocks.Num(h3, "0.##")} × ЛОВ", false)} {DescriptionBlocks.Muted($"· шаг {DescriptionBlocks.Num(d.HitStep, "0")} · дуга {DescriptionBlocks.Num(d.HitAngle, "0")}° · радиус {DescriptionBlocks.Num(d.HitRadius, "0")}")}")
                .Stat("3-й удар", $"{DescriptionBlocks.Val($"LVL {d.FinalHitLevel}")} {DescriptionBlocks.Muted("· двойной")} {DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(d.CervoScorch, d)} {DescriptionBlocks.Muted("· срывает Вскрытие · стойка")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.StanceDuration))}")
                .Stat("Вскрытие", $"{DescriptionBlocks.Val(cutsText)} → метка {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.IncisionDuration, "0.#"))} {DescriptionBlocks.Muted("· срыв 3-м ударом D или 4-м R:")} +{DescriptionBlocks.Damage(AgiDmg(u, d.IncisionDamageMultiplier), AgiFormula(d.IncisionDamageMultiplier), false)}")
                .Summary($"{DescriptionBlocks.Guard("Пассивно:")} удары способностей вешают Тремор, золотые — ещё и Горение. Обычная базовая атака слабая и ничего не вешает. Подробности ресурсов — в значках над панелью.")
                .Stat("Золотой ритм", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(d.GoldenDamagePct, "0")}%")} урона, {DescriptionBlocks.Guard("+1 LVL")}, Горение")
                .Stat("Промах ритма", $"обрыв серии, {DescriptionBlocks.Ctrl($"−{(candela ? Core.ValencinaTalents.CandelaMissEye : d.MissEye)}")} глаза{(candela ? "" : $", Разгон {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.MissFuturePct, "0")}%")}")} {DescriptionBlocks.Muted("(свои ошибки стоят глаза только рядом с врагом, пусть и невидимым или неуязвимым)")}")
                .Stat("Глаз", $"{DescriptionBlocks.Val(d.EyeMax.ToString())}, только убывает {DescriptionBlocks.Muted($"· определяет уровень чтения E (пороги {d.EyeDim} / {d.EyeClear}) и скорость Разгона")}")
                .Stat("Разгон и Выдержка", $"до {DescriptionBlocks.Val(d.FutureMax.ToString())}: всё быстрее, полный жжёт глаз · до {DescriptionBlocks.Val(d.PoiseMax.ToString())}: шанс крита")
                .Stat("Перегрев", $"при 0 глаза, ~{DescriptionBlocks.Val(DescriptionBlocks.Sec(d.OverheatExit / d.OverheatGainPerSecond, "0"))}: слабее, но несбиваема {DescriptionBlocks.Muted("· по выходе глаз полный, открыт G")}{(candela ? " · золотые зоны остаются, промах мимо них бесплатный" : "")}");

            // Only what changes D itself; the rest lives in its skill, its buff icon and the talent tree.

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.NoBow))
                desc.Talent("white", "БЕЗ ПОКЛОНА", "Вся серия D золотом: без низкой стойки после 3-го удара.", "Hud/valencina_d");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.DeepCut))
                desc.Talent("white", "ГЛУБОКИЙ НАДРЕЗ", $"Сорванное Вскрытие: {DescriptionBlocks.Accent($"{Core.ValencinaTalents.DeepCutBurn} Горения")} до Взрыва Тремора.", "Hud/valencina_spada");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Spada))
                desc.Talent("yellow", "LA SPADA DI PALERMO", $"Двойной Взрыв Тремора от 3-го удара даёт 2 стака (+{DescriptionBlocks.Num(Core.ValencinaTalents.SpadaDamagePct * 2f, "0")}% урона способностей).", "Hud/valencina_golden");
            if (contrappunto)
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы D само наносит следующий удар и читает до его конца.", "Hud/valencina_e");

            return desc.ToString();
        }

        static string DescribeValencinaQ(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaQ q)) return null;
            var desc = DescriptionBlocks.Create()
                .Summary("Делает шаг вперёд и выполняет круговой удар саблей, открывая повторное применение Q2 на шкале ритма.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, q.DamageMultiplier), AgiFormula(q.DamageMultiplier), false))
                .Stat("Область", $"шаг {DescriptionBlocks.Val(DescriptionBlocks.Num(q.Step, "0"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(q.Radius, "0"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(q.Angle, "0")}°)")}")
                .Stat("Окно ритма", $"1 шкала ритма {DescriptionBlocks.Muted($"(в перегреве {DescriptionBlocks.Sec(q.RecastWindow, "0.#")})")}");

            var q2 = q.Recast;
            string q2Body = q2 != null
                ? $"Укол рапирой с проходом сквозь врагов на {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.DashDistance, "0"))} {DescriptionBlocks.Muted($"(ширина {DescriptionBlocks.Num(q2.HitRadius * 2f, "0")}, LVL {q2.EffectiveCombatLevel(u)})")}: {DescriptionBlocks.Damage(AgiDmg(u, q2.DamageMultiplier), AgiFormula(q2.DamageMultiplier), false)}. В золотой зоне ритма получает усиление урона, +1 LVL и Горение."
                : "Укол рапирой с проходом сквозь врагов; в золотой зоне ритма получает усиление урона, +1 LVL и Горение.";
            desc.Recast("РЕКАСТ Q2 · COLPO DI PUNTA", q2Body, "Hud/valencina_q2");

            if (Core.ValencinaTalents.HasContrappunto(u))
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы Q само выполняет Q2 и читает до конца удара.", "Hud/valencina_e");
            return desc.ToString();
        }

        static string DescribeValencinaQRecast(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaQRecast q2)) return null;
            return DescriptionBlocks.Create()
                .Summary("Пронзающий выпад рапирой сквозь всех врагов на линии. В золотой зоне ритма получает бонус урона, +1 LVL и Горение.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, q2.DamageMultiplier), AgiFormula(q2.DamageMultiplier), false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.HitRadius * 2f, "0"))}")
                .ToString();
        }

        static string DescribeValencinaW(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaW w)) return null;
            var d = Core.ValencinaD.Of(u);
            var desc = DescriptionBlocks.Create()
                .Summary("Проходит рывком сквозь врагов на линии, открывая обратный проход W2 на шкале ритма. Удачное чтение E запускает первый проход бесплатно, сам в атакующего. Оба прохода идут сквозь стены.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, w.DamageMultiplier), AgiFormula(w.DamageMultiplier), false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(w.HitRadius * 2f, "0"))}")
                .Stat("Ответ после E", $"бесплатный проход сквозь атакующего, даже невидимого, при дистанции ≤ {DescriptionBlocks.Val(DescriptionBlocks.Num(w.CounterRange, "0"))}, не дольше {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.CounterSeconds, "0.#"))} · {DescriptionBlocks.Guard("неуязвима")} до его конца");

            var w2 = w.Recast;
            string w2Body = w2 != null
                ? $"Второй проход на {DescriptionBlocks.Val(DescriptionBlocks.Num(w2.DashDistance, "0"))} {WRecastAim(w2)} {DescriptionBlocks.Muted($"(ширина {DescriptionBlocks.Num(w2.HitRadius * 2f, "0")}, LVL {w2.EffectiveCombatLevel(u)})")}: {DescriptionBlocks.Damage(AgiDmg(u, w2.DamageMultiplier), AgiFormula(w2.DamageMultiplier), false)} и {DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(w2.Scorch, d)}."
                : "Второй проход сквозь врагов с Взрывом Тремора.";
            desc.Recast("РЕКАСТ W2 · ОБРАТНЫЙ ПРОХОД", w2Body, "Hud/valencina_w2");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Spada))
                desc.Talent("yellow", "LA SPADA DI PALERMO", $"Взрыв Тремора от W2 даёт {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.ValencinaTalents.SpadaDamagePct, "0")}%")} урона способностей на {DescriptionBlocks.Sec(Core.ValencinaTalents.SpadaDuration, "0.#")}.", "Hud/valencina_golden");
            if (Core.ValencinaTalents.HasContrappunto(u))
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы W само выполняет W2 и читает до конца удара (без бесплатного ответного W).", "Hud/valencina_e");
            return desc.ToString();
        }

        static string WRecastAim(Core.ValencinaWRecast w2) => w2.TurnDeg >= 179.5f
            ? "в сторону курсора"
            : $"обратно, с доворотом курсором до {DescriptionBlocks.Num(w2.TurnDeg, "0")}°";

        static string DescribeValencinaWRecast(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaWRecast w2)) return null;
            return DescriptionBlocks.Create()
                .Summary($"Второй проход рывком сквозь врагов {WRecastAim(w2)}, вызывая Взрыв Тремора.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, w2.DamageMultiplier), AgiFormula(w2.DamageMultiplier), false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w2.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(w2.HitRadius * 2f, "0"))}")
                .Stat("Эффект", $"{DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(w2.Scorch, Core.ValencinaD.Of(u))}")
                .ToString();
        }

        static string DescribeValencinaE(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaE e)) return null;
            var desc = DescriptionBlocks.Create()
                .Summary("На короткое время читает 1 вражескую способность (включая направленные в цель) или брошенный предмет. Успех запускает бесплатный проход W и усиливает следующую базовую атаку.")
                .Stat("Окно чтения", DescriptionBlocks.Val(DescriptionBlocks.Sec(e.Window)))
                .Stat("Уровень чтения", $"ясный глаз — до {DescriptionBlocks.Guard($"LVL {e.ReadLevelClear}")} · тусклый — {DescriptionBlocks.Guard($"LVL {e.ReadLevelDim}")} · угасающий — {DescriptionBlocks.Guard($"LVL {e.ReadLevelLow}")}")
                .Stat("Ответный разрез", $"в течение {DescriptionBlocks.Val(DescriptionBlocks.Sec(e.SlashWindow, "0.#"))} базовая атака бьёт с дистанции {DescriptionBlocks.Val(DescriptionBlocks.Num(e.SlashRange, "0"))} {DescriptionBlocks.Muted("(рывок сквозь цель и всех на пути: Тремор, Горение и Взрыв Тремора)")}")
                .Stat("Штраф за промах", $"{DescriptionBlocks.Ctrl($"−{e.MissEye}")} глаза")
                .Note("Недоступно в перегреве и во время Disposal (G).");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Fuoco))
                desc.Talent("yellow", "FUOCO A VOLONTÀ", $"Каждое {Core.ValencinaTalents.FuocoHits}-е золотое попадание по вражескому герою также открывает Ответный разрез.", "Hud/valencina_e");
            if (Core.ValencinaTalents.HasContrappunto(u))
                desc.Talent("red", "КОНТРАПУНКТ", "Внутри серии Q, W, D, F или R нажатие E в золотой зоне само выполняет следующий удар серии и читает до его конца (без бесплатного W); всё, с чем удар столкнулся, прочитано, как и то, что сломал прошлый удар серии. Успех сбрасывает E; пустое чтение обрывает серию и тратит глаз.", "Hud/valencina_e");
            return desc.ToString();
        }

        static string DescribeValencinaF(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaF f)) return null;
            var s2 = FindValencinaStrike(u, f, 2);
            var s3 = FindValencinaStrike(u, f, 3);

            var desc = DescriptionBlocks.Create()
                .Summary("Выпад до первого врага с выстрелом в упор и отбрасыванием. Открывает ещё 2 удара серии по повторному нажатию F в ритм, даже если никого не задел.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, f.DamageMultiplier), AgiFormula(f.DamageMultiplier), false))
                .Stat("Рывок и контроль", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(f.HitRadius * 2f, "0"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(f.Push, "0"))}")
                .Stat("Направление", "каждый удар серии — в сторону курсора");

            string recastBody = s2 != null && s3 != null
                ? $"2-й удар: выпад на {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.DashDistance, "0"))} с выстрелом — {DescriptionBlocks.Damage(AgiDmg(u, s2.DamageMultiplier), AgiFormula(s2.DamageMultiplier), false)} и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.Push, "0"))}. " +
                  $"3-й удар: сквозной разрез на {DescriptionBlocks.Val(DescriptionBlocks.Num(s3.DashDistance, "0"))} — {DescriptionBlocks.Damage(AgiDmg(u, s3.DamageMultiplier), AgiFormula(s3.DamageMultiplier), false)} и {DescriptionBlocks.Ctrl("Взрыв Тремора")}."
                : "2-й удар: выпад с выстрелом и отбрасыванием. 3-й удар: тяжёлый сквозной разрез саблей с Взрывом Тремора.";
            desc.Recast("СЕРИЯ F2–F3 · ВЫСТРЕЛ И РАЗРЕЗ", recastBody, "Hud/valencina_f");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Spada))
                desc.Talent("yellow", "LA SPADA DI PALERMO", $"Взрыв Тремора от 3-го удара F даёт {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.ValencinaTalents.SpadaDamagePct, "0")}%")} урона способностей на {DescriptionBlocks.Sec(Core.ValencinaTalents.SpadaDuration, "0.#")}.", "Hud/valencina_golden");
            if (Core.ValencinaTalents.HasContrappunto(u))
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы F само выполняет следующий удар серии и читает до конца удара.", "Hud/valencina_e");
            return desc.ToString();
        }

        static string DescribeValencinaR(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaR r)) return null;
            var s2 = FindValencinaStrike(u, r, 2);
            var s3 = FindValencinaStrike(u, r, 3);
            var s4 = FindValencinaStrike(u, r, 4);

            var desc = DescriptionBlocks.Create()
                .Summary("Несбиваемый натиск из серии выпадов с выстрелами, отбрасывающими цель вперёд. Выпад в пустоту не обрывает серию, нажатие мимо золотой зоны — обрывает.")
                .Stat("Серия", $"{DescriptionBlocks.Val(r.StrikeCount.ToString())} выпада · каждый в сторону курсора")
                .Stat("1-й выпад", $"{DescriptionBlocks.Damage(AgiDmg(u, r.DamageMultiplier), AgiFormula(r.DamageMultiplier), false)} {DescriptionBlocks.Muted($"· дальность {DescriptionBlocks.Num(r.DashDistance, "0")} · ширина {DescriptionBlocks.Num(r.HitRadius * 2f, "0")} · отбрасывание {DescriptionBlocks.Num(r.Push, "0")}")}")
                .Stat("Устойчивость", $"{DescriptionBlocks.Guard("несбиваемо")} {DescriptionBlocks.Muted("(оглушение и проигранное столкновение не прерывают выпад; проигрыш столкновения снижает урон)")}");

            string recastBody = s2 != null && s3 != null && s4 != null
                ? $"2-й и 3-й выпады: по {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.DashDistance, "0"))} до первого врага с выстрелом — {DescriptionBlocks.Damage(AgiDmg(u, s2.DamageMultiplier), AgiFormula(s2.DamageMultiplier), false)} и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.Push, "0"))}. " +
                  $"4-й выпад: сквозной разрез на {DescriptionBlocks.Val(DescriptionBlocks.Num(s4.DashDistance, "0"))} — {DescriptionBlocks.Damage(AgiDmg(u, s4.DamageMultiplier), AgiFormula(s4.DamageMultiplier), false)}, двойной {DescriptionBlocks.Ctrl("Взрыв Тремора")}, срыв Вскрытия и стойка {DescriptionBlocks.Val(DescriptionBlocks.Sec(s4.StanceDuration))}."
                : "2-й и 3-й выпады: рывки с выстрелом и отбрасыванием. 4-й выпад: сквозной разрез с двойным Взрывом Тремора, срывом Вскрытия и открытой стойкой.";
            desc.Recast("СЕРИЯ R2–R4 · НАТИСК И ФИНАЛ", recastBody, "Hud/valencina_r");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.NoBow))
                desc.Talent("white", "БЕЗ ПОКЛОНА", "Если вся серия R сыграна золотыми ударами, низкой стойки после 4-го выпада нет.", "Hud/valencina_r");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.DeepCut))
                desc.Talent("white", "ГЛУБОКИЙ НАДРЕЗ", $"Срыв Вскрытия 4-м выпадом накладывает {DescriptionBlocks.Accent($"{Core.ValencinaTalents.DeepCutBurn} Горения")} до двойного Взрыва Тремора.", "Hud/valencina_spada");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Spada))
                desc.Talent("yellow", "LA SPADA DI PALERMO", $"Двойной Взрыв Тремора от 4-го выпада даёт сразу 2 стака (+{DescriptionBlocks.Num(Core.ValencinaTalents.SpadaDamagePct * 2f, "0")}% урона способностей).", "Hud/valencina_golden");
            if (Core.ValencinaTalents.HasContrappunto(u))
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы R само выполняет следующий выпад серии и читает до конца удара.", "Hud/valencina_e");
            return desc.ToString();
        }

        static string DescribeValencinaG(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaG g)) return null;
            var d = Core.ValencinaD.Of(u);
            var s2 = FindValencinaStrike(u, g, 2);
            var s3 = FindValencinaStrike(u, g, 3);
            var s4 = FindValencinaStrike(u, g, 4);
            var s5 = FindValencinaStrike(u, g, 5);

            string powerNow = d != null
                ? $" {DescriptionBlocks.Accent($"· сейчас {g.PowerShare(g.Running ? g.EyeAtStart : d.Eye, g.Running ? g.FutureAtStart : d.Future) * 100f:0}%")}"
                : "";
            var desc = DescriptionBlocks.Create()
                .Summary("Стремительный проход до первого вражеского героя (Мастеров пролетает насквозь), открывающий несбиваемую серию из 5 ударов в ритм. Убийство героя этой серией один раз за раунд обновляет Disposal.")
                .Stat("Доступность", $"1× за раунд · открывается после выхода из первого перегрева {DescriptionBlocks.Muted("(в перегреве недоступно)")}")
                .Stat("1-й проход", $"{DescriptionBlocks.Damage(AgiDmg(u, g.DamageMultiplier), AgiFormula(g.DamageMultiplier), false)} {DescriptionBlocks.Muted($"· дальность {DescriptionBlocks.Num(g.DashDistance, "0")} · ширина {DescriptionBlocks.Num(g.HitRadius * 2f, "0")} · отбрасывание {DescriptionBlocks.Num(g.Push, "0")} · оглушение {DescriptionBlocks.Sec(g.Stagger, "0.#")}")}")
                .Stat("Множитель силы", $"({DescriptionBlocks.Num(g.EyeBasePct, "0")}% + {DescriptionBlocks.Num(g.EyePct, "0.#")}% × глаз) × (1 + {DescriptionBlocks.Num(g.FuturePct, "0.#")}% × Разгон) {DescriptionBlocks.Muted("(при первом нажатии)")}{powerNow}")
                .Stat("Добивание", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(g.ExecuteBonusPct, "0")}%")} урона при ≤ {DescriptionBlocks.Val($"{DescriptionBlocks.Num(g.ExecuteHealthPct, "0")}%")} ОЗ цели")
                .Stat("Сброс за убийство", $"открывает Disposal повторно (1× за раунд) через {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.KillResetCooldown, "0.#"))}");

            string recastBody = s2 != null && s3 != null && s4 != null && s5 != null
                ? $"2–3-й удары: выпады по {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.DashDistance, "0"))} — по {DescriptionBlocks.Damage(AgiDmg(u, s2.DamageMultiplier), AgiFormula(s2.DamageMultiplier), false)}, отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.Push, "0"))} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.Stagger, "0.#"))}. " +
                  $"4-й удар: {DescriptionBlocks.Damage(AgiDmg(u, s4.DamageMultiplier), AgiFormula(s4.DamageMultiplier), false)}, оставляет клинок и держит цель в оглушении до конца 5-го удара. " +
                  $"5-й удар: {DescriptionBlocks.Damage(AgiDmg(u, s5.DamageMultiplier), AgiFormula(s5.DamageMultiplier), false)}, выстрел в упор, отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s5.Push, "0"))} и тройной {DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(s5.Scorch, d)} (до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.FinaleMaxStun, "0.#"))})."
                : $"Ещё {g.StrikeCount - 1} удара в ритм: 4-й удар держит цель в оглушении клинком, 5-й стреляет в упор с отбрасыванием и тройным Взрывом Тремора.";
            desc.Recast("СЕРИЯ G2–G5 · КАЗНЬ В РИТМ", recastBody, "Hud/valencina_g_ready");

            desc.Note($"Если 1-й проход не встретил вражеского героя, серия не открывается (стойка {DescriptionBlocks.Sec(g.EmptyStance)}). Контроль не прерывает Disposal с самого замаха, а E внутри серии не нажимается. Нажимать G можно даже в оглушении или безмолвии, но такой удар слабее вдвое.");

            if (Core.ValencinaTalents.HasCandela(u))
                desc.Talent("red", "СВЕЧА С ДВУХ КОНЦОВ", "После перегрева Разгон сразу максимальный — Disposal сразу бьёт в полную силу.", "Hud/valencina_d");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Spada))
                desc.Talent("yellow", "LA SPADA DI PALERMO", "Тройной Взрыв Тремора от 5-го удара накапливает бонус урона способностей за каждый взрыв.", "Hud/valencina_golden");
            return desc.ToString();
        }

        static string DescribeValencinaStrike(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaSeriesStrike s)) return null;
            var d = Core.ValencinaD.Of(u);
            string targetRule = s.Series is Core.ValencinaG ? "до первого вражеского героя"
                : s.StopsOnHit ? "до первого врага" : "сквозь врагов";
            var desc = DescriptionBlocks.Create()
                .Summary($"Продолжение серии в ритм: выпад {targetRule}.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, s.DamageMultiplier), AgiFormula(s.DamageMultiplier), false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(s.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(s.HitRadius * 2f, "0"))}");

            if (s.Finale)
            {
                string pushPart = s.Push > 0f ? $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s.Push, "0"))} · " : "";
                desc.Stat("Контроль", $"выстрел в упор · {pushPart}тройной {DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(s.Scorch, d)}");
            }
            else
            {
                if (s.Pins)
                    desc.Stat("Контроль", $"{DescriptionBlocks.Ctrl("удержание в оглушении")} {DescriptionBlocks.Muted("(клинок остаётся в цели до конца следующего удара)")}");
                else if (s.Push > 0f || s.TremorBursts > 0)
                {
                    string ctrl = "";
                    if (s.Push > 0f) ctrl = $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s.Push, "0"))}";
                    if (s.TremorBursts > 0)
                    {
                        string burst = s.TremorBursts > 1 ? $"двойной {DescriptionBlocks.Ctrl("Взрыв Тремора")}" : DescriptionBlocks.Ctrl("Взрыв Тремора");
                        ctrl = string.IsNullOrEmpty(ctrl) ? burst + ScorchText(s.Scorch, d) : $"{ctrl} · {burst}{ScorchText(s.Scorch, d)}";
                    }
                    desc.Stat("Контроль", ctrl);
                }
            }

            if (s.StanceDuration > 0f)
                desc.Stat("Стойка после удара", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(s.StanceDuration))} {DescriptionBlocks.Muted("(открыта для наказания)")}");
            if (s.Tears)
                desc.Note("Срывает открытую метку Вскрытия (см. D).");
            return desc.ToString();
        }
    }
}
