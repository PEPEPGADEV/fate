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

        static readonly AbilityVisual ValencinaT = new AbilityVisual
        {
            Title = "Time to Hunt",
            Icon = "Hud/valencina_t",
            Describe = a => DescribeValencinaT(a, null),
            DescribeWithUnit = DescribeValencinaT,
            RejectReason = RejectInOverheat,
            Mark = new AbilityVisual
            {
                Title = "Цель охоты",
                Icon = "Hud/valencina_game_target",
                Describe = _ => "Валенсина охотится на этого героя: её команда видит его сквозь туман войны, а её рывки проходят мимо остальных и поражают только его. Союзники могут встречать её удары: каждое такое столкновение отнимает у неё глаз.",
            },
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
                ? $"{Core.ValencinaTalents.PredaCuts} по цели охоты T · {Core.ValencinaTalents.PredaOtherCuts} по остальным"
                : $"{d.IncisionCuts} золотых попадания";

            var desc = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Активно:")} совершает рывок сквозь врагов и открывает серию до {DescriptionBlocks.Val(Core.ValencinaD.CervoHits.ToString())} ударов по повторному нажатию D в ритм. Повторное нажатие D в первые {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.ForesightWindow))} рывка включает {DescriptionBlocks.Guard("Прозрение")}.")
                .Stat("Рывок", $"{DescriptionBlocks.Damage(AgiDmg(u, d.LungeDamageMultiplier), AgiFormula(d.LungeDamageMultiplier), false)} {DescriptionBlocks.Muted($"· дальность {DescriptionBlocks.Num(d.LungeDistance, "0")} · ширина {DescriptionBlocks.Num(d.LungeHitRadius * 2f, "0")}")}")
                .Stat("Удары 1–3", $"{DescriptionBlocks.DamageRange(AgiDmg(u, h1), AgiDmg(u, h3), $"{DescriptionBlocks.Num(h1, "0.##")} / {DescriptionBlocks.Num(h2, "0.##")} / {DescriptionBlocks.Num(h3, "0.##")} × ЛОВ", false)} {DescriptionBlocks.Muted($"· шаг {DescriptionBlocks.Num(d.HitStep, "0")} · дуга {DescriptionBlocks.Num(d.HitAngle, "0")}° · радиус {DescriptionBlocks.Num(d.HitRadius, "0")}")}")
                .Stat("3-й удар", $"{DescriptionBlocks.Val($"LVL {d.FinalHitLevel}")} {DescriptionBlocks.Muted("· двойной")} {DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(d.CervoScorch, d)} {DescriptionBlocks.Muted("· срывает Вскрытие · стойка")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.StanceDuration))}")
                .Stat("Прозрение", $"{DescriptionBlocks.Ctrl($"−{d.ForesightEye}")} глаза {DescriptionBlocks.Muted("· проходит мимо вражеских способностей не выше LVL своего удара без их отмены · каждое уклонение")} {DescriptionBlocks.Ctrl($"−{d.SlipEye}")} глаза {DescriptionBlocks.Muted($"и +{DescriptionBlocks.Num(d.SlipDamagePct, "0")}% к 3-му удару (до {d.SlipMax} раз)")}")
                .Stat("Вскрытие", $"{DescriptionBlocks.Val(cutsText)} {DescriptionBlocks.Muted($"(заживают за {DescriptionBlocks.Sec(d.IncisionCutDuration, "0.#")})")} → метка {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.IncisionDuration, "0.#"))} {DescriptionBlocks.Muted("· срыв 3-м ударом D или 4-м R:")} +{DescriptionBlocks.Damage(AgiDmg(u, d.IncisionDamageMultiplier), AgiFormula(d.IncisionDamageMultiplier), false)}")
                .Summary($"{DescriptionBlocks.Guard("Пассивно:")} управляет Глазом предвидения, Разгоном, барабаном патронов и Выдержкой. Удары способностей накладывают Тремор, потраченный патрон — Горение; базовая атака наносит 2 разреза.")
                .Stat("Золотой ритм", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(d.GoldenDamagePct, "0")}%")} урона {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Num(d.GoldenShieldDamagePct, "0")}% по барьерам)")}, {DescriptionBlocks.Guard("+1 LVL")} {DescriptionBlocks.Muted($"(до LVL {d.LevelCap})")} и Горение за 1 патрон {DescriptionBlocks.Muted("(без патронов только +1 LVL)")}")
                .Stat("Промах ритма", $"обрыв серии, {DescriptionBlocks.Ctrl($"−{(candela ? Core.ValencinaTalents.CandelaMissEye : d.MissEye)}")} глаза{(candela ? "" : $", Разгон {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.MissFuturePct, "0")}%")}")}, стойка {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.MissStance))} {DescriptionBlocks.Muted($"(пропуск нажатия без штрафа; свои промахи, пустое E и Прозрение тратят глаз только при видимом враге в {DescriptionBlocks.Num(d.FightRange, "0")})")}")
                .Stat("Разгон", $"до {DescriptionBlocks.Val(d.FutureMax.ToString())} {DescriptionBlocks.Muted($"(+{d.FutureOpenerGain} за 1-й удар по герою, +{d.FutureGainClear}/+{d.FutureGain} за золотой удар, столкновение, ничью или E; спад через {DescriptionBlocks.Sec(d.FutureDecayDelay, "0.#")})")}: перезарядка {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(d.FutureCooldownPct, "0")}%")}, подготовка {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.FutureCastSpeedPct, "0")}%")}, ритм {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.FutureRhythmPct, "0")}%")}, базовая атака {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.FutureAttackSpeedPct, "0")}%")}, скорость {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.FutureMoveSpeed, "0")}")} за стак")
                .Stat("Глаз и уклонение", $"{DescriptionBlocks.Val(d.EyeMax.ToString())} {DescriptionBlocks.Muted($"(на пике Разгона −1 за {DescriptionBlocks.Sec(d.PeakEyeInterval, "0.#")}; проигрыш столкновения −{d.ClashLossEye}, пропущенный удар −{d.HitTakenEye})")}"
                    + (contrappunto
                        ? $" {DescriptionBlocks.Muted("· пассивное уклонение отключено «Контрапунктом»")}"
                        : $" · уклонение от LVL 0 при глазе ≥ {d.EyeDim} ({DescriptionBlocks.Ctrl($"−{d.EvadeEye}")}) · скользящий удар LVL 1 при глазе ≥ {d.EyeClear} ({DescriptionBlocks.Ctrl($"−{d.GrazeEye}")}, урон {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(d.GrazeDamageReductionPct, "0")}%")})"))
                .Stat("Перегрев", $"при 0 глаза на {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.OverheatExit / d.OverheatGainPerSecond, "0"))} {DescriptionBlocks.Muted($"(столкновения +{DescriptionBlocks.Num(d.OverheatClashGain, "0")}/{DescriptionBlocks.Num(d.OverheatExit, "0")})")}: урон {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.OverheatDamageReductionPct, "0")}%")}, без Горения, ритма, уклонений, E и G, но удары несбиваемы; по выходе глаз и барабан полные, открыт G")
                .Stat("Выдержка", $"до {DescriptionBlocks.Val(d.PoiseMax.ToString())} {DescriptionBlocks.Muted($"(+{d.PoisePerGolden} за золотой удар, +{d.PoisePerClash} за столкновение/ничью/E; спад через {DescriptionBlocks.Sec(d.PoiseDecayDelay, "0.#")})")}: {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(d.PoiseCritPct, "0.#")}%")} шанса крита за стак ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(d.CritDamagePct, "0")}%")} урона, снимает {DescriptionBlocks.Num(d.PoiseCritLossPct, "0")}% стаков)")
                .Stat("Базовая атака", $"2 разреза по {DescriptionBlocks.Damage(AgiDmg(u, d.BasicCutDamage(0)), $"{DescriptionBlocks.Num(d.BasicCutDamage(0), "0.##")} + {DescriptionBlocks.Num(d.BasicCutDamage(1), "0.##")} × ЛОВ", false)} {DescriptionBlocks.Muted("(1-й — Тремор, 2-й — Горение)")}")
                .Stat("Барабан", $"{DescriptionBlocks.Val(d.DrumMax.ToString())} патронов {DescriptionBlocks.Muted("(пополняется применением E, окончанием G и выходом из перегрева)")}");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Casing))
                desc.Talent("white", "ГИЛЬЗА", "Критический золотой удар возвращает 1 патрон в барабан (не более 1 за удар).", "Hud/valencina_round");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.CoolHead))
                desc.Talent("white", "ХОЛОДНАЯ ГОЛОВА", $"Проигранное столкновение даёт {DescriptionBlocks.Val($"+{Core.ValencinaTalents.CoolHeadPoise}")} Выдержки (глаз тратится как обычно).", "Hud/valencina_poise");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.RedLine))
                desc.Talent("white", "НА КРАСНОЙ ЧЕРТЕ", $"Пока полный Разгон сжигает глаз, удары способностей наносят {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.ValencinaTalents.RedLineDamagePct, "0")}%")} урона.", "Hud/valencina_future");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.BorrowedBeat))
                desc.Talent("white", "ЧУЖОЙ ТАКТ", "Каждая вражеская способность, мимо которой она прошла под Прозрением, возвращает 1 патрон.", "Hud/valencina_round");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.InStep))
                desc.Talent("white", "ШАГ В ТАКТ", $"Золотой удар даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(Core.ValencinaTalents.InStepSpeed, "0")}")} к скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.ValencinaTalents.InStepDuration, "0.#"))}.", "Hud/valencina_golden");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.NoBow))
                desc.Talent("white", "БЕЗ ПОКЛОНА", "Если вся серия D или R сыграна золотыми ударами, низкой стойки после финала нет.", "Hud/valencina_d");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Duelist))
                desc.Talent("white", "ДУЭЛЯНТ", $"После выигранного столкновения первый золотой удар по этому врагу в течение {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.ValencinaTalents.DuelistDuration, "0.#"))} гарантированно наносит критический удар.", "Hud/valencina_top");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.DeepCut))
                desc.Talent("white", "ГЛУБОКИЙ НАДРЕЗ", $"Сорванная метка Вскрытия накладывает {DescriptionBlocks.Accent($"{Core.ValencinaTalents.DeepCutBurn} Горения")} до Взрыва Тремора от того же удара.", "Hud/valencina_spada");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Contrattempo))
                desc.Talent("yellow", "CONTRATTEMPO", $"После {Core.ValencinaTalents.ContrattempoStreak} золотых нажатий подряд следующая шкала бежит справа налево с поздней зоной: золотой удар бьёт дважды (+{DescriptionBlocks.Num(Core.ValencinaTalents.ContrattempoDamagePct, "0")}% урона вторым ударом).", "Hud/valencina_golden");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Fuoco))
                desc.Talent("yellow", "FUOCO A VOLONTÀ", $"Каждое {Core.ValencinaTalents.FuocoHits}-е золотое попадание по вражескому герою усиливает следующую базовую атаку так же, как удачное E.", "Hud/valencina_e");
            if (preda)
                desc.Talent("yellow", "PREDA SEGNATA", $"На цели охоты T Вскрытие открывается с {Core.ValencinaTalents.PredaCuts} надрезов, на остальных героях — с {Core.ValencinaTalents.PredaOtherCuts}.", "Hud/valencina_t");
            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Spada))
                desc.Talent("yellow", "LA SPADA DI PALERMO", $"Золотое попадание по герою лечит {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(Core.ValencinaTalents.SpadaHealPct, "0.#")}%")} макс. ОЗ; каждый Взрыв Тремора от способностей даёт {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.ValencinaTalents.SpadaDamagePct, "0")}%")} урона способностей на {DescriptionBlocks.Sec(Core.ValencinaTalents.SpadaDuration, "0.#")} (до {Core.ValencinaTalents.SpadaMax} раз).", "Hud/valencina_golden");
            if (contrappunto)
                desc.Talent("red", "КОНТРАПУНКТ", "Внутри серии Q, W, D, F или R нажатие E в золотой зоне само выполняет следующий удар серии и читает 1 вражескую способность на ходу. Отключает пассивное уклонение и смягчение LVL 1.", "Hud/valencina_e");
            if (candela)
                desc.Talent("red", "СВЕЧА С ДВУХ КОНЦОВ", $"Разгон всегда полный вне перегрева; с первого попадания по герою глаз горит непрерывно до перегрева. Промах мимо ритма не снижает Разгон, но стоит {DescriptionBlocks.Ctrl($"−{Core.ValencinaTalents.CandelaMissEye}")} глаза. Выигранное или ничейное столкновение с добычей T и золотой удар по ней гасят горение глаза на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(Core.ValencinaTalents.CandelaShadeSeconds, "0.#"))} (до {DescriptionBlocks.Sec(Core.ValencinaTalents.CandelaShadeMax, "0.#")}).", "Hud/valencina_d");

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
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы Q само выполняет Q2 и читает 1 вражескую способность на ходу.", "Hud/valencina_e");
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
                .Summary("Проходит рывком сквозь врагов на линии, открывая обратный проход W2 на шкале ритма. Удачное чтение E запускает первый проход бесплатно по атакующему.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, w.DamageMultiplier), AgiFormula(w.DamageMultiplier), false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(w.HitRadius * 2f, "0"))}")
                .Stat("Ответ после E", $"бесплатный проход при дистанции до атакующего ≤ {DescriptionBlocks.Val(DescriptionBlocks.Num(w.CounterRange, "0"))}");

            var w2 = w.Recast;
            string w2Body = w2 != null
                ? $"Второй проход на {DescriptionBlocks.Val(DescriptionBlocks.Num(w2.DashDistance, "0"))} {WRecastAim(w2)} {DescriptionBlocks.Muted($"(ширина {DescriptionBlocks.Num(w2.HitRadius * 2f, "0")}, LVL {w2.EffectiveCombatLevel(u)})")}: {DescriptionBlocks.Damage(AgiDmg(u, w2.DamageMultiplier), AgiFormula(w2.DamageMultiplier), false)} и {DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(w2.Scorch, d)}."
                : "Второй проход сквозь врагов с Взрывом Тремора.";
            desc.Recast("РЕКАСТ W2 · ОБРАТНЫЙ ПРОХОД", w2Body, "Hud/valencina_w2");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Spada))
                desc.Talent("yellow", "LA SPADA DI PALERMO", $"Взрыв Тремора от W2 даёт {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.ValencinaTalents.SpadaDamagePct, "0")}%")} урона способностей на {DescriptionBlocks.Sec(Core.ValencinaTalents.SpadaDuration, "0.#")}.", "Hud/valencina_golden");
            if (Core.ValencinaTalents.HasContrappunto(u))
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы W само выполняет W2 и читает 1 вражескую способность на ходу (без бесплатного ответного W).", "Hud/valencina_e");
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
                .Summary("Перезаряжает барабан и на короткое время читает 1 вражескую способность (включая направленные в цель) или брошенный предмет. Успех запускает бесплатный проход W и усиливает следующую базовую атаку.")
                .Stat("Окно чтения", DescriptionBlocks.Val(DescriptionBlocks.Sec(e.Window)))
                .Stat("Уровень чтения", $"ясный глаз — до {DescriptionBlocks.Guard($"LVL {e.ReadLevelClear}")} · тусклый — {DescriptionBlocks.Guard($"LVL {e.ReadLevelDim}")} · угасающий — {DescriptionBlocks.Guard($"LVL {e.ReadLevelLow}")}")
                .Stat("Ответный разрез", $"в течение {DescriptionBlocks.Val(DescriptionBlocks.Sec(e.SlashWindow, "0.#"))} базовая атака бьёт с дистанции {DescriptionBlocks.Val(DescriptionBlocks.Num(e.SlashRange, "0"))} {DescriptionBlocks.Muted("(рывок сквозь цель и всех на пути: Тремор, Горение и Взрыв Тремора)")}")
                .Stat("Штраф за промах", $"{DescriptionBlocks.Ctrl($"−{e.MissEye}")} глаза")
                .Note("Недоступно в перегреве.");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Fuoco))
                desc.Talent("yellow", "FUOCO A VOLONTÀ", $"Каждое {Core.ValencinaTalents.FuocoHits}-е золотое попадание по вражескому герою также открывает Ответный разрез.", "Hud/valencina_e");
            if (Core.ValencinaTalents.HasContrappunto(u))
                desc.Talent("red", "КОНТРАПУНКТ", "Внутри серии Q, W, D, F или R нажатие E в золотой зоне само выполняет следующий удар серии и читает на ходу (без бесплатного W). Успешное чтение перезаряжает барабан и сбрасывает перезарядку E; промах обрывает серию и тратит глаз.", "Hud/valencina_e");
            return desc.ToString();
        }

        static string DescribeValencinaF(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaF f)) return null;
            var s2 = FindValencinaStrike(u, f, 2);
            var s3 = FindValencinaStrike(u, f, 3);

            var desc = DescriptionBlocks.Create()
                .Summary("Выпад до первого врага с выстрелом в упор и отбрасыванием. При попадании открывает ещё 2 удара серии по повторному нажатию F в ритм.")
                .Stat("Урон (с патроном)", DescriptionBlocks.Damage(AgiDmg(u, f.DamageMultiplier), AgiFormula(f.DamageMultiplier), false))
                .Stat("Без патрона", $"{DescriptionBlocks.Damage(AgiDmg(u, f.DryDamageMultiplier), AgiFormula(f.DryDamageMultiplier), false)} {DescriptionBlocks.Muted("(без отбрасывания)")}")
                .Stat("Рывок и контроль", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(f.HitRadius * 2f, "0"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(f.Push, "0"))}")
                .Stat("Доведение серии", $"до {DescriptionBlocks.Val($"{DescriptionBlocks.Num(f.TurnDeg, "0")}°")} на ближайшего врага");

            string recastBody = s2 != null && s3 != null
                ? $"2-й удар: выпад на {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.DashDistance, "0"))} с выстрелом — {DescriptionBlocks.Damage(AgiDmg(u, s2.DamageMultiplier), AgiFormula(s2.DamageMultiplier), false)} {DescriptionBlocks.Muted($"(без патрона {AgiFormula(s2.DryDamageMultiplier)})")} и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.Push, "0"))}. " +
                  $"3-й удар: сквозной разрез на {DescriptionBlocks.Val(DescriptionBlocks.Num(s3.DashDistance, "0"))} — {DescriptionBlocks.Damage(AgiDmg(u, s3.DamageMultiplier), AgiFormula(s3.DamageMultiplier), false)} и {DescriptionBlocks.Ctrl("Взрыв Тремора")}."
                : "2-й удар: выпад с выстрелом и отбрасыванием. 3-й удар: тяжёлый сквозной разрез саблей с Взрывом Тремора.";
            desc.Recast("СЕРИЯ F2–F3 · ВЫСТРЕЛ И РАЗРЕЗ", recastBody, "Hud/valencina_f");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Spada))
                desc.Talent("yellow", "LA SPADA DI PALERMO", $"Взрыв Тремора от 3-го удара F даёт {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.ValencinaTalents.SpadaDamagePct, "0")}%")} урона способностей на {DescriptionBlocks.Sec(Core.ValencinaTalents.SpadaDuration, "0.#")}.", "Hud/valencina_golden");
            if (Core.ValencinaTalents.HasContrappunto(u))
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы F само выполняет следующий удар серии и читает 1 вражескую способность на ходу.", "Hud/valencina_e");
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
                .Stat("Серия", $"{DescriptionBlocks.Val(r.StrikeCount.ToString())} выпада · доворот до {DescriptionBlocks.Val($"{DescriptionBlocks.Num(r.TurnDeg, "0")}°")} на ближайшего врага")
                .Stat("1-й выпад", $"{DescriptionBlocks.Damage(AgiDmg(u, r.DamageMultiplier), AgiFormula(r.DamageMultiplier), false)} {DescriptionBlocks.Muted($"· дальность {DescriptionBlocks.Num(r.DashDistance, "0")} · ширина {DescriptionBlocks.Num(r.HitRadius * 2f, "0")} · отбрасывание {DescriptionBlocks.Num(r.Push, "0")} (с патроном)")}")
                .Stat("Устойчивость", $"{DescriptionBlocks.Guard("несбиваемо")} {DescriptionBlocks.Muted("(оглушение и проигранное столкновение не прерывают выпад; проигрыш столкновения снижает урон)")}");

            string recastBody = s2 != null && s3 != null && s4 != null
                ? $"2-й и 3-й выпады: по {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.DashDistance, "0"))} до первого врага с выстрелом — {DescriptionBlocks.Damage(AgiDmg(u, s2.DamageMultiplier), AgiFormula(s2.DamageMultiplier), false)} и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.Push, "0"))} (с патроном). " +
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
                desc.Talent("red", "КОНТРАПУНКТ", "Нажатие E в золотой зоне шкалы R само выполняет следующий выпад серии и читает 1 вражескую способность на ходу.", "Hud/valencina_e");
            return desc.ToString();
        }

        static string DescribeValencinaT(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaT t)) return null;
            var d = Core.ValencinaD.Of(u);
            var desc = DescriptionBlocks.Create()
                .Summary("Мгновенно отмечает вражеского героя целью охоты: команда видит его сквозь туман войны, а рывки Валенсины проходят сквозь остальных врагов, поражая только цель охоты.")
                .Stat("Дальность и длительность", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(t.CastRange, "0"))} · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.MarkDuration, "0.#"))}")
                .Stat("Бонус охоты", $"столкновение с целью охоты даёт дополнительно {DescriptionBlocks.Accent($"+{t.PreyFutureBonus}")} Разгона")
                .Stat("Отвлечение", $"столкновение с другим героем отнимает {DescriptionBlocks.Ctrl($"−{d?.DistractionEye ?? 1}")} глаза и не даёт Разгона")
                .Note("Метка одна, снимается развеиванием и перегревом; в перегреве недоступно.");

            if (Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Preda))
                desc.Talent("yellow", "PREDA SEGNATA", $"На цели охоты Вскрытие открывается с {Core.ValencinaTalents.PredaCuts} надрезов (на остальных героях — с {Core.ValencinaTalents.PredaOtherCuts}).", "Hud/valencina_t");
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
                .Summary("Стремительный проход до первого вражеского героя (Мастеров пролетает насквозь), открывающий несбиваемую серию из 5 ударов в ритм. Убийство героя этой серией один раз за раунд обновляет Disposal и отмечает охотой другого врага.")
                .Stat("Доступность", $"1× за раунд · открывается после выхода из первого перегрева {DescriptionBlocks.Muted("(в перегреве недоступно)")}")
                .Stat("1-й проход", $"{DescriptionBlocks.Damage(AgiDmg(u, g.DamageMultiplier), AgiFormula(g.DamageMultiplier), false)} {DescriptionBlocks.Muted($"· дальность {DescriptionBlocks.Num(g.DashDistance, "0")} · ширина {DescriptionBlocks.Num(g.HitRadius * 2f, "0")} · отбрасывание {DescriptionBlocks.Num(g.Push, "0")} · оглушение {DescriptionBlocks.Sec(g.Stagger, "0.#")}")}")
                .Stat("Множитель силы", $"({DescriptionBlocks.Num(g.EyeBasePct, "0")}% + {DescriptionBlocks.Num(g.EyePct, "0.#")}% × глаз) × ({DescriptionBlocks.Num(g.FutureBasePct, "0")}% + {DescriptionBlocks.Num(g.FuturePct, "0.#")}% × Разгон){powerNow}")
                .Stat("Добивание", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(g.ExecuteBonusPct, "0")}%")} урона при ≤ {DescriptionBlocks.Val($"{DescriptionBlocks.Num(g.ExecuteHealthPct, "0")}%")} ОЗ цели {DescriptionBlocks.Muted($"(по цели охоты T — ≤ {DescriptionBlocks.Num(g.ExecutePreyHealthPct, "0")}% ОЗ)")}")
                .Stat("Сброс за убийство", $"открывает Disposal повторно (1× за раунд) и вешает метку T на другого вражеского героя на {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.KillMarkDuration, "0.#"))}");

            string recastBody = s2 != null && s3 != null && s4 != null && s5 != null
                ? $"2–3-й удары: выпады по {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.DashDistance, "0"))} — по {DescriptionBlocks.Damage(AgiDmg(u, s2.DamageMultiplier), AgiFormula(s2.DamageMultiplier), false)}, отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s2.Push, "0"))} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.Stagger, "0.#"))}. " +
                  $"4-й удар: {DescriptionBlocks.Damage(AgiDmg(u, s4.DamageMultiplier), AgiFormula(s4.DamageMultiplier), false)}, оставляет клинок и держит цель в оглушении до конца 5-го удара. " +
                  $"5-й удар: {DescriptionBlocks.Damage(AgiDmg(u, s5.DamageMultiplier), AgiFormula(s5.DamageMultiplier), false)}, разряжает весь барабан в упор, отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s5.Push, "0"))} и тройной {DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(s5.Scorch, d)} (до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.FinaleMaxStun, "0.#"))}). После серии барабан полон."
                : $"Ещё {g.StrikeCount - 1} удара в ритм: 4-й удар держит цель в оглушении клинком, 5-й разряжает весь барабан в упор с отбрасыванием и тройным Взрывом Тремора. После серии барабан полон.";
            desc.Recast("СЕРИЯ G2–G5 · КАЗНЬ В РИТМ", recastBody, "Hud/valencina_g_ready");

            desc.Note($"Если 1-й проход не встретил вражеского героя, серия не открывается (стойка {DescriptionBlocks.Sec(g.EmptyStance)}). Начатую серию контроль не прерывает: нажимать G можно даже в оглушении или безмолвии, но такой удар слабее вдвое.");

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

            if (s.Shoots && s.DryDamageMultiplier < s.DamageMultiplier)
                desc.Stat("Без патрона", $"{DescriptionBlocks.Damage(AgiDmg(u, s.DryDamageMultiplier), AgiFormula(s.DryDamageMultiplier), false)}{(s.Push > 0f ? $" {DescriptionBlocks.Muted("(без отбрасывания)")}" : "")}");

            if (s.EmptiesDrum)
            {
                string pushPart = s.Push > 0f ? $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s.Push, "0"))} · " : "";
                desc.Stat("Контроль", $"{pushPart}тройной {DescriptionBlocks.Ctrl("Взрыв Тремора")}{ScorchText(s.Scorch, d)}");
                desc.Stat("Патроны", "разряжает весь барабан в упор");
            }
            else
            {
                if (s.Pins)
                    desc.Stat("Контроль", $"{DescriptionBlocks.Ctrl("удержание в оглушении")} {DescriptionBlocks.Muted("(клинок остаётся в цели до конца следующего удара)")}");
                else if (s.Push > 0f || s.TremorBursts > 0)
                {
                    string ctrl = "";
                    if (s.Push > 0f) ctrl = $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s.Push, "0"))}{(s.Shoots ? $" {DescriptionBlocks.Muted("(с патроном)")}" : "")}";
                    if (s.TremorBursts > 0)
                    {
                        string burst = s.TremorBursts > 1 ? $"двойной {DescriptionBlocks.Ctrl("Взрыв Тремора")}" : DescriptionBlocks.Ctrl("Взрыв Тремора");
                        ctrl = string.IsNullOrEmpty(ctrl) ? burst + ScorchText(s.Scorch, d) : $"{ctrl} · {burst}{ScorchText(s.Scorch, d)}";
                    }
                    desc.Stat("Контроль", ctrl);
                }
                desc.Stat("Патроны", s.Shoots ? "тратит 1 патрон (в перегреве стреляет без него)" : "тратит 1 патрон только в золотой зоне");
            }

            if (s.StanceDuration > 0f)
                desc.Stat("Стойка после удара", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(s.StanceDuration))} {DescriptionBlocks.Muted("(открыта для наказания)")}");
            if (s.Tears)
                desc.Note("Срывает открытую метку Вскрытия (см. D).");
            return desc.ToString();
        }
    }
}
