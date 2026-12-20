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
            Describe = DescribeValencinaT,
            RejectReason = RejectInOverheat,
            Mark = new AbilityVisual
            {
                Title = "Game Target",
                Icon = "Hud/valencina_game_target",
                Describe = _ => "Валенсина охотится на этого героя: её команда видит его сквозь туман, а её рывки проходят мимо остальных и бьют только его. Союзники могут встречать её удары: каждое такое столкновение стоит ей глаза.",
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

        static string ValencinaDmg(Unit u, float mult) =>
            u != null && u.Agility > 0f ? $" ({UnityEngine.Mathf.RoundToInt(u.Agility * mult)})" : "";

        static string DescribeValencinaD(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaD d)) return null;
            bool candela = Core.ValencinaTalents.HasCandela(u);
            return $"Рывок на {d.LungeDistance:0} сквозь врагов, LVL {d.EffectiveCombatLevel(u)}: {d.LungeDamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, d.LungeDamageMultiplier)} маг. урона. " +
                   $"Затем до трёх ударов повторным D ({d.HitDamage(1):0.##} / {d.HitDamage(2):0.##} / {d.HitDamage(3):0.##} × ЛОВ), третий LVL {d.FinalHitLevel} взрывает Тремор дважды{ScorchText(d.CervoScorch, d)} и оставляет её в стойке на {d.StanceDuration:0.##} с.\n" +
                   $"Вскрытие: золотые попадания оставляют на герое надрезы, {(Core.ValencinaTalents.Has(u, Core.ValencinaTalents.Preda) ? $"{Core.ValencinaTalents.PredaCuts} надреза на добыче T или {Core.ValencinaTalents.PredaOtherCuts} на остальных" : $"{d.IncisionCuts} надреза")} открывают метку на {d.IncisionDuration:0.#} с. Без нового надреза они заживают за {d.IncisionCutDuration:0.#} с. Третий удар D или последний удар R срывает её: ещё {d.IncisionDamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, d.IncisionDamageMultiplier)} тем же ударом. Сами эти два удара надрезов не оставляют; проигранное столкновение и перегрев сорвать не дают.\n" +
                   $"D ещё раз в первые {d.ForesightWindow:0.##} с рывка: −{d.ForesightEye} глаза, Прозрение до стойки: она проходит мимо вражеских умений не выше LVL своего удара, не сбивая их. Каждое стоит −{d.SlipEye} глаза и даёт третьему удару +{d.SlipDamagePct:0}% урона, до {d.SlipMax} раз.\n" +
                   $"Пассивно. Ритм: каждое продолжение серии нажимать в золотой зоне. Попала: +{d.GoldenDamagePct:0}% урона, +1 LVL и Burn за патрон, с пустым барабаном только +1 LVL. " +
                   $"Мимо: удар проходит обычным, но серия обрывается, {(candela ? $"−{Core.ValencinaTalents.CandelaMissEye}" : $"разгон падает на {d.MissFuturePct:0}%, −{d.MissEye}")} глаза и {d.MissStance:0.##} с открытой стойки. Не нажать вовсе можно без штрафа.\n" +
                   $"Разгон, до {d.FutureMax}: +{d.FutureOpenerGain} за первый удар умения по герою, +{d.FutureGainClear} за золотой удар по герою, выигранное столкновение, ничью или удачное E (при глазе ниже {d.EyeClear} только +{d.FutureGain}). " +
                   $"Стак ускоряет откаты и замахи на {d.FutureCooldownPct:0}%, ритм и базовые атаки на {d.FutureAttackSpeedPct:0}%, бег на {d.FutureMoveSpeed:0}.\n" +
                   $"Глаз: {d.EyeMax}, только падает. {(candela ? "Со «Свечой» разгон всегда полный, а глаз от первого попадания по герою до перегрева" : "На полном разгоне")} сгорает по 1 за {d.PeakEyeInterval:0.#} с; ещё −{d.ClashLossEye} за проигранное столкновение, −{d.HitTakenEye} за пропущенное умение. " +
                   (Core.ValencinaTalents.HasContrappunto(u) ? "С «Контрапунктом» сама не уклоняется: только через E.\n"
                       : $"От умений LVL 0 уклоняется (−{d.EvadeEye}), пока глаз не меньше {d.EyeDim}; умения LVL 1 при глазе от {d.EyeClear} задевают её вскользь: −{d.GrazeEye} глаза, урона меньше на {d.GrazeDamageReductionPct:0}%.\n") +
                   $"Глаз на нуле — перегрев на {d.OverheatExit / d.OverheatGainPerSecond:0} с: урон −{d.OverheatDamageReductionPct:0}%, нет Burn, уклонений, ритма, E и G, зато её ударов не сбить. После него глаз и барабан полные, разгон с нуля, G открыт.\n" +
                   $"Базовая атака: два пореза по {d.BasicCutDamage(0):0.##} и {d.BasicCutDamage(1):0.##} × ЛОВ, первый вешает Тремор, второй Burn.\n" +
                   $"Poise: +{d.PoisePerGolden} за золотой удар, +{d.PoisePerClash} за выигранное столкновение, ничью или удачное E. Стак даёт {d.PoiseCritPct:0.#}% шанса, что удар умения нанесёт +{d.CritDamagePct:0}% урона; крит снимает {d.PoiseCritLossPct:0}% стаков.";
        }

        static string DescribeValencinaQ(Ability a, Unit u) => a is Core.ValencinaQ q
            ? $"Шаг на {q.Step:0} и вращение саблей, радиус {q.Radius:0}, LVL {q.EffectiveCombatLevel(u)}: {q.DamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, q.DamageMultiplier)} маг. урона. " +
              "Открывает рекаст на одну шкалу ритма: в золотой зоне он золотой, мимо неё — штраф (см. D)."
            : null;

        static string DescribeValencinaQRecast(Ability a, Unit u) => a is Core.ValencinaQRecast q2
            ? $"Укол рапирой с проходом сквозь врагов на {q2.DashDistance:0}, LVL {q2.EffectiveCombatLevel(u)}: {q2.DamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, q2.DamageMultiplier)} маг. урона."
            : null;

        static string DescribeValencinaW(Ability a, Unit u) => a is Core.ValencinaW w
            ? $"Проход сквозь врагов на {w.DashDistance:0}, LVL {w.EffectiveCombatLevel(u)}: {w.DamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, w.DamageMultiplier)} маг. урона. " +
              "Открывает обратный проход на одну шкалу ритма: в золотой зоне он золотой, мимо неё — штраф (см. D).\n" +
              $"Удачное E начинает первый проход бесплатно, если атакующий ближе {w.CounterRange:0}."
            : null;

        static string DescribeValencinaWRecast(Ability a, Unit u) => a is Core.ValencinaWRecast w2
            ? $"Разворот и проход обратно на {w2.DashDistance:0}, курсор доворачивает до {w2.TurnDeg:0}°, LVL {w2.EffectiveCombatLevel(u)}: " +
              $"{w2.DamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, w2.DamageMultiplier)} маг. урона и взрыв Тремора{ScorchText(w2.Scorch, Core.ValencinaD.Of(u))}."
            : null;

        static string ScorchText(bool scorch, Core.ValencinaD d) => !scorch || d == null ? ""
            : $" (Scorch: {d.ScorchDamagePerBurn:0} урона за стак Burn на цели, затем +{d.ScorchBurnStacks} Burn)";

        static string DescribeValencinaF(Ability a, Unit u) => a is Core.ValencinaF f
            ? $"Выпад на {f.DashDistance:0} до первого врага, LVL {f.EffectiveCombatLevel(u)}: рапира входит в него и стреляет, " +
              $"{f.DamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, f.DamageMultiplier)} маг. урона, цель отбрасывает на {f.Push:0}. " +
              $"Выстрел всегда тратит патрон; с пустым барабаном бьёт только клинок: {f.DryDamageMultiplier:0.##} × ЛОВ, без отброса.\n" +
              $"Встретила врага — ещё два нажатия в ритм: второй выстрел и тяжёлый разрез. Каждое доворачивает до {f.TurnDeg:0}° на ближайшего врага."
            : null;

        static string DescribeValencinaR(Ability a, Unit u) => a is Core.ValencinaR r
            ? $"Натиск из {r.StrikeCount} выпадов, LVL {r.EffectiveCombatLevel(u)}. Первый на {r.DashDistance:0} до первого врага: " +
              $"{r.DamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, r.DamageMultiplier)} маг. урона, выстрел отбрасывает цель на {r.Push:0}. Каждый выпад тратит патрон; с пустым барабаном отброса нет.\n" +
              $"Дальше нажимать R в ритм, выпад доворачивает до {r.TurnDeg:0}° на ближайшего врага. Выпад в пустоту серию не обрывает, нажатие мимо зоны обрывает.\n" +
              $"Начатый выпад не прерывают ни оглушение, ни проигранное столкновение (оно режет урон)."
            : null;

        static string DescribeValencinaG(Ability a, Unit u) => a is Core.ValencinaG g
            ? $"Раз за раунд, открывается в конце первого перегрева, в самом перегреве недоступен. Проход на {g.DashDistance:0} до первого героя (Мастеров пролетает насквозь), LVL {g.EffectiveCombatLevel(u)}: " +
              $"{g.DamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, g.DamageMultiplier)} маг. урона. Никого не встретила — G потерян.\n" +
              $"Попала — ещё {g.StrikeCount - 1} нажатия G, на каждое одна шкала ритма; нажатие мимо зоны бьёт, но обрывает серию. Четвёртый удар оставляет клинок в цели и держит её в оглушении до конца пятого, пятый разряжает весь барабан и отбрасывает. После серии барабан полный.\n" +
              $"Начатую серию контроль не прерывает: жать G можно и в нём, но такой удар слабее вдвое.\n" +
              $"Урон всей серии задан первым нажатием: ({g.EyeBasePct:0}% + {g.EyePct:0.#}% за единицу глаза) × ({g.FutureBasePct:0}% + {g.FuturePct:0.#}% за стак разгона)" +
              $"{(Core.ValencinaD.Of(u) is Core.ValencinaD d ? $", сейчас {g.PowerShare(g.Running ? g.EyeAtStart : d.Eye, g.Running ? g.FutureAtStart : d.Future) * 100f:0}%" : "")}. По цели с {g.ExecuteHealthPct:0}% HP и ниже (добыча T — {g.ExecutePreyHealthPct:0}%) +{g.ExecuteBonusPct:0}%. " +
              $"Убила героя — G снова готов (один раз), а другой враг помечен на {g.KillMarkDuration:0.#} с."
            : null;

        static string DescribeValencinaStrike(Ability a, Unit u)
        {
            if (!(a is Core.ValencinaSeriesStrike s)) return null;
            string text = $"Выпад на {s.DashDistance:0} {(s.Series is Core.ValencinaG ? "до первого героя" : s.StopsOnHit ? "до первого врага" : "сквозь врагов")}, LVL {s.EffectiveCombatLevel(u)}: " +
                $"{s.DamageMultiplier:0.##} × ЛОВ{ValencinaDmg(u, s.DamageMultiplier)} маг. урона";
            if (s.Push > 0f) text += $" и отброс на {s.Push:0}";
            if (s.TremorBursts > 0) text += s.TremorBursts > 1 ? " и двойной взрыв Тремора" : " и взрыв Тремора";
            if (s.Tears) text += "; срывает Вскрытие (см. D)";
            if (s.Pins) text += "; клинок остаётся в цели и держит её в оглушении до конца следующего удара";
            if (s.EmptiesDrum) return text + $" и тройной взрыв Тремора{ScorchText(s.Scorch, Core.ValencinaD.Of(u))}. Разряжает весь барабан.";
            text += s.Shoots ? ". Тратит патрон (в перегреве стреляет без него)" : ". Патрон тратит только в золотой зоне";
            if (s.Shoots && s.DryDamageMultiplier < s.DamageMultiplier) text += $"; с пустым барабаном {s.DryDamageMultiplier:0.##} × ЛОВ";
            if (s.Shoots && s.Push > 0f) text += "; без патрона нет отброса";
            return s.StanceDuration > 0f ? text + $". После него низкая стойка {s.StanceDuration:0.##} с: её можно наказать." : text + ".";
        }
        static string DescribeValencinaT(Ability a) => a is Core.ValencinaT t
            ? $"Мгновенно метит вражеского героя в радиусе {t.CastRange:0} на {t.MarkDuration:0.#} с. Метка одна, команда видит добычу сквозь туман.\n" +
              $"Охота: столкновение с добычей даёт ещё +{t.PreyFutureBonus} разгона. Рывки проходят сквозь остальных, не задевая их, и бьют только добычу.\n" +
              "Отвлечение: столкновение с другим героем отнимает глаз и не даёт разгона. Перегрев снимает метку, в нём охота недоступна."
            : null;

        static string DescribeValencinaE(Ability a, Unit u) => a is Core.ValencinaE e
            ? $"Перезаряжает барабан и {e.Window:0.##} с читает одно умение врага, даже направленное в неё, или брошенный предмет: " +
              $"LVL {e.ReadLevelClear} и ниже при ясном глазе, {e.ReadLevelDim} при тусклом, {e.ReadLevelLow} при угасающем. Удача: бесплатный Coniglio по атакующему, а следующая базовая атака за {e.SlashWindow:0.#} с бьёт с {e.SlashRange:0}: рывок сквозь цель и всех на пути, Тремор, Burn и взрыв Тремора. Промах: −{e.MissEye} глаза. В перегреве недоступно." +
              (Core.ValencinaTalents.HasContrappunto(u) ? "\nКонтрапункт: в серии Q, W, D, F или R нажать в золотой зоне вместо кнопки умения. Следующий удар выходит сам и читает на ходу, без прохода Coniglio. Ничего не прочитала — серия кончается; мимо зоны — обычный промах." : "")
            : null;
    }
}
