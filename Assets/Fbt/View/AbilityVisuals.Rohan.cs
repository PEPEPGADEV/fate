using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal static Texture2D RohanQIcon => RohanQ.IconTexture;
        internal static Texture2D RohanEmpoweredQIcon => RohanEmpoweredQ.IconTexture;
        internal static AbilityVisual RohanEmpoweredQVisual => RohanEmpoweredQ;
        internal static Texture2D RohanDIcon => RohanD.IconTexture;
        internal static Texture2D RohanWIcon => RohanW.IconTexture;
        internal static Texture2D RohanEIcon => RohanE.IconTexture;
        internal static Texture2D RohanPaperStackIcon => RohanPaperStack.IconTexture;
        internal static Texture2D RohanRIcon => RohanR.IconTexture;
        internal static Texture2D RohanFIcon => RohanF.IconTexture;
        internal static Texture2D RohanTIcon => RohanT.IconTexture;
        internal static Texture2D RohanGIcon => RohanG.IconTexture;

        internal static AbilityVisual ResolveRohanAbility(Ability ability) => ability switch
        {
            Core.RohanStandController _ => RohanD,
            Core.RohanStandCore _ => RohanStandPassive,
            Core.RohanQ _ => RohanQ,
            Core.RohanMeleeQ melee => melee.IsEmpowered ? RohanEmpoweredQ : RohanMeleeQ,
            Core.RohanW _ => RohanW,
            Core.RohanE _ => RohanE,
            Core.RohanPaperStack _ => RohanPaperStack,
            Core.RohanR _ => RohanR,
            Core.RohanF _ => RohanF,
            Core.RohanFZealDash _ => RohanFZealDash,
            Core.RohanT _ => RohanT,
            Core.RohanCombo _ => RohanG,
            _ => null,
        };

        static readonly AbilityVisual RohanQ = new AbilityVisual
        {
            Icon = "Hud/rohan_q",
            Title = "Бумажный лист",
            Clip = "spa_02",
            CastFadeIn = 0.02f,
            ExecuteSound = "Rohan/Sfx/S_swing02",
            ProjectileHeight = 120f,
            DrawProjectile = RohanPageVfx.DrawFlyingPage,
            DescribeWithUnit = DescribeRohanQ,
        };

        static readonly AbilityVisual RohanMeleeQ = new AbilityVisual
        {
            Icon = "Hud/rohan_q_melee",
            Title = "Взмахи пером",
            Clip = "atk_5l",
            CastFadeIn = 0.018f,
            CastSound = "Rohan/Sfx/S_swing01",
            DescribeWithUnit = DescribeRohanQ,
        };

        static readonly AbilityVisual RohanEmpoweredQ = RohanMeleeQ.With(v =>
        {
            v.Icon = "Hud/rohan_q_empowered";
            v.Title = "Захват и вырывание страницы";
            v.Clip = "atk_nage_str";
        });

        static string RohanRipDamage(Core.RohanE e, Unit caster = null, bool fromE = false)
        {
            float pct = e.EffectivePageMaxHealthPercent(caster);
            bool pure = Core.RohanCombo.IsAwakened(caster);
            float intBonus = fromE ? e.EffectiveEBonusIntMultiplier(caster) : 0f;
            if (intBonus > 0f)
            {
                float intel = caster?.Intelligence ?? 0f;
                string color = pure ? DescriptionBlocks.ColorPure : DescriptionBlocks.ColorMagical;
                string intPart = DescriptionBlocks.Damage(intel * intBonus,
                    $"{DescriptionBlocks.Num(intBonus, "0.##")} × ИНТ", isPure: pure);
                return $"<b><color={color}>{DescriptionBlocks.Num(pct)}% макс. здоровья цели</color></b> + {intPart}";
            }
            return DescriptionBlocks.Damage(0f,
                $"{DescriptionBlocks.Num(pct)}% максимального здоровья цели", isPure: pure);
        }

        static string DescribeRohanQ(Ability ability, Unit caster)
        {
            var paper = ability as Core.RohanQ ?? ability.CastFrom as Core.RohanQ;
            if (paper == null) return null;
            var melee = paper.Melee;
            var rip = Core.RohanE.Of(caster) ?? Core.RohanE.FromData();
            float intel = caster?.Intelligence ?? 0f;
            bool pure = Core.RohanCombo.IsAwakened(caster);
            string Damage(float multiplier) => DescriptionBlocks.Damage(intel * multiplier,
                $"{DescriptionBlocks.Num(multiplier)} × ИНТ", isPure: pure);
            var b = DescriptionBlocks.Create()
                .Summary($"Рохан бросает лист в сторону курсора. В радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(paper.MeleeRange))} он бьёт пером, а при полной метке в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(paper.EmpoweredRange))} обе версии Q сменяются захватом.")
                .Stat("Урон листа", Damage(paper.DamageMultiplier))
                .Stat("Полёт", $"дальность {DescriptionBlocks.Num(paper.Range)} · скорость {DescriptionBlocks.Num(paper.Speed)} · радиус {DescriptionBlocks.Num(paper.HitRadius)}")
                .Stat("Метка", $"нужно попаданий: {DescriptionBlocks.Val(paper.HitsRequired.ToString())} · каждое обновляет срок до {DescriptionBlocks.Sec(paper.MarkDuration)}")
                .Stat("Раздельная перезарядка", $"лист {DescriptionBlocks.Sec(paper.EffectiveCooldown(caster))} · взмахи пером {DescriptionBlocks.Sec(melee.RegularCooldown(caster))} · захват без перезарядки")
                .Note("Лист проходит сквозь стены и объекты, наносит урон первому врагу и оставляет метку. У полосы здоровья видны число попаданий и оставшееся время. Полная метка становится золотой.")
                .Recast("ВБЛИЗИ · ВЗМАХИ ПЕРОМ",
                    $"Рохан бьёт ближайшего видимого врага пером. Ударов: {melee.HitCount} с интервалом {DescriptionBlocks.Sec(melee.HitInterval)}. За удар — {Damage(melee.DamageMultiplier)}. Отбрасывание — {DescriptionBlocks.Num(melee.KnockbackDistance)}."
                    + (RohanTalents.HasMeleeQStun(caster) ? $" Первый удар оглушает цель на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RohanTalents.MeleeQStunDuration, "0.#"))}." : ""), RohanMeleeQ.Icon)
                .Recast("ПОЛНАЯ МЕТКА · ЗАХВАТ",
                    $"Рохан хватает ближайшего видимого врага с полной меткой в радиусе {DescriptionBlocks.Num(paper.EmpoweredRange)}, бьёт кулаком ({Damage(melee.PunchMultiplier)}), затем прыгает на него и вырывает страницу, как при применении E. Захват не имеет перезарядки и не расходует перезарядку взмахов пером. Урон страницы — {RohanRipDamage(rip, caster)}. Одна случайная способность Q, W, E или R отключается на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(rip.EffectiveDisableDuration(caster)))}.", RohanEmpoweredQ.Icon);
            if (RohanTalents.HasMeleeQStun(caster))
                b.Talent("white", "Резкий штрих", $"Первый удар ближней Q оглушает цель на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RohanTalents.MeleeQStunDuration, "0.#"))}.");
            if (RohanTalents.HasManuscriptDetonation(caster))
            {
                float detMult = RohanTalents.ManuscriptDamageMultiplier + RohanTalents.ManuscriptIntBonusFor(caster);
                b.Talent("yellow", "Взрыв рукописи", $"Лист Q проходит сквозь свои пачки бумаги и подрывает их в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ManuscriptExplosionRadius, "0"))} ({DescriptionBlocks.Damage(intel * detMult, $"{DescriptionBlocks.Num(detMult, "0.##")} × ИНТ", isPure: pure)}, +{RohanTalents.ManuscriptMarkStacks} заряда метки Q и отбрасывание {DescriptionBlocks.Num(RohanTalents.ManuscriptKnockbackDistance, "0")}).");
            }
            return b.ToString();
        }

        static readonly AbilityVisual RohanStandPassive = new AbilityVisual
        {
            Icon = "Hud/rohan_d",
            Title = "Heaven's Door",
            DescribeWithUnit = (a, u) =>
            {
                int standMr = u != null ? Mathf.RoundToInt(u.BaseMagicResistance * 100f) : 30;
                return DescriptionBlocks.Create()
                    .Summary($"Стенд Кишибе Рохана — отдельный юнит с {DescriptionBlocks.Guard($"{standMr}%")} сопротивления магии, разделяющий запас здоровья с хозяином. Пока Стенд призван, обычные удары наносит именно он в пределах поводка.")
                    .Note("При попадании по Рохану и Стенду одним умением по площади урон делится пополам; направленные и скользящие атаки поражают только первого задетого. Все телепорты переносят обоих вместе. При оглушении Стенда недоступны его умения, но Рохан сохраняет движение, предметы и собственные способности.")
                    .ToString();
            },
        };

        static readonly AbilityVisual RohanD = new AbilityVisual
        {
            Icon = "Hud/rohan_d",
            Title = "Heaven's Door",
            Clip = "spa_01_str",
            CastFadeIn = 0.05f,
            Rate = 1.95f,
            Tail = 0.0f,
            PlayOutRate = 1.25f,
            Shake = 2.0f,
            ShakeSeconds = 0.08f,
            DescribeWithUnit = (a, u) =>
            {
                var stand = (a as Core.RohanStandController) ?? Core.RohanStandController.Of(u);
                float castRange = stand != null ? stand.EffectiveCastRange(u) : 1000f;
                float perTargetCd = stand != null ? stand.PerTargetCooldown : 8.0f;
                float leash = stand != null ? stand.EffectiveLeashRange(u) : 500f;
                float linger = stand != null ? stand.LingerDuration : 6.0f;
                int standMr = stand != null ? Mathf.RoundToInt(stand.StandMagicResist * 100f) : 30;
                int rohanMr = u != null ? Mathf.RoundToInt(u.BaseMagicResistance * 100f) : 10;
                float bonusBookDur = RohanTalents.HasHarmfulArt(u) ? RohanTalents.HarmfulArtBookDurationBonus : 0f;
                string Duration(RohanBookPower power) => DescriptionBlocks.Sec(RohanBookData.DurationFor(power) + bonusBookDur, "0");
                string choices = RohanBookData.PowerChoiceEnabled ? "условие, эффект и длительность" : "условие и эффект";
                string duration = RohanBookData.PowerChoiceEnabled
                    ? $"{Duration(RohanBookPower.Sketch)} / {Duration(RohanBookPower.Draft)} / {Duration(RohanBookPower.Ink)} / {Duration(RohanBookPower.Masterpiece)}"
                    : DescriptionBlocks.Sec(RohanBookData.FixedDuration + bonusBookDur);
                bool beneficial = RohanTalents.HasBeneficialArt(u);
                bool enemyAreaAwakened = stand != null
                    ? stand.IsEnemyAreaAwakened(u)
                    : (Core.RohanCombo.IsAwakened(u) && !beneficial);
                bool beneficialAwakened = Core.RohanCombo.IsBeneficialAwakened(u);
                string activeSummary = beneficial
                    ? $"{DescriptionBlocks.Val("Активно:")} Выберите {choices} для двух правил. Третье сложится из оставшихся слов. "
                        + (beneficialAwakened
                            ? $"Примените D на себя или союзника (дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0"))}), чтобы вписать благословение — на одной цели может действовать до {DescriptionBlocks.Val("2")} правил одновременно."
                            : $"Примените D на союзного героя или на себя (дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0"))}), чтобы вписать благословение — у полосы здоровья цели появятся две иконки: условие и благословение.")
                        + " При выполнении условия цель мгновенно получает выбранное благословение."
                    : $"{DescriptionBlocks.Val("Активно:")} Выберите {choices} для двух правил. Третье сложится из оставшихся слов. "
                        + (enemyAreaAwakened
                            ? $"Примените D, чтобы вписать правило {DescriptionBlocks.Val($"всем видимым врагам в радиусе {DescriptionBlocks.Num(castRange, "0")}")} — на одной цели может действовать до {DescriptionBlocks.Val("2")} правил одновременно."
                            : "Примените D к врагу, чтобы вписать в него правило — у полосы здоровья цели появятся две иконки: условие и эффект.")
                        + " При нарушении Рохан вырывает страницу, наносит урон и накладывает выбранный эффект.";
                var b = DescriptionBlocks.Create()
                    .Summary(activeSummary);
                if (!beneficial)
                    b.Summary("Только цель видит ложные курсоры, случайные значения здоровья (со скрытием миникарты), случайные перезарядки, двойников либо круги вместо героев, Мастеров и Стендов. Другие правила имитируют звуки боя и заглушают часть настоящих, перемешивают инвентарь, скрывают значки и подменяют количество предметов или заставляют способности и комбо цели задевать союзников.");
                b.Summary($"{DescriptionBlocks.Val("Пассивно:")} Стенд Heaven's Door — отдельный юнит с {DescriptionBlocks.Guard($"{standMr}%")} сопротивления магии {DescriptionBlocks.Muted($"(у Рохана — {rohanMr}%)")}, разделяющий запас здоровья Рохана. Пока Стенд призван, обычные удары наносит именно он в пределах поводка. При попадании по обоим одним умением по площади урон делится пополам между ними; направленные и скользящие атаки поражают только первого задетого. При разрыве дистанции свыше {DescriptionBlocks.Val(DescriptionBlocks.Num(leash, "0"))} Стенд возвращается к Рохану; все телепорты переносят обоих вместе.")
                    .Summary(beneficial
                        ? $"Пока противник в поле зрения, Рохан и вся его команда при осмотре видят, сколько осталось до готовности его способностей и комбо. При осмотре и в таблице счёта вся команда видит предметы противника, их заряды и время перезарядки {DescriptionBlocks.Val("даже в тумане войны")}."
                        : $"Пока противник в поле зрения, Рохан при осмотре видит, сколько осталось до готовности его способностей и комбо. При осмотре и в таблице счёта Рохан видит предметы противника, их заряды и время перезарядки {DescriptionBlocks.Val("даже в тумане войны")}.")
                    .Stat("Запись правил", (enemyAreaAwakened
                        ? $"по площади {DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0"))} · до 2 правил на цель (КД после 2-го)"
                        : beneficialAwakened
                            ? $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0"))} · на себя и союзников · до 2 правил на цель (КД после 2-го)"
                            : beneficial
                                ? $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0"))} · на себя и союзников"
                                : $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0"))}") + $" · слотов {DescriptionBlocks.Val("3 (2 + авто)")} · КД на цель {DescriptionBlocks.Val(DescriptionBlocks.Sec(perTargetCd, "0.#"))}")
                    .Stat("Выбор", beneficial
                        ? $"по 3 варианта из {RohanBookData.AllyConditionCount} условий и {RohanBookData.AllyEffectCount} благословений"
                        : $"по 3 варианта из {RohanBookData.ConditionCount} условий и {RohanBookData.EffectCount} эффектов");
                if (!enemyAreaAwakened)
                {
                    b.Stat("Верхняя панель", beneficial
                        ? $"в любое время по портрету союзника или Рохана сверху в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0"))}"
                        : $"первые {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.RohanStandController.TopBarGlobalWindowSeconds, "0"))} раунда — по любому врагу через портрет сверху (сквозь туман войны и без ограничения дальности); далее — по видимым врагам в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0"))}");
                }
                b.Stat("Проверка условия", beneficial
                        ? $"сразу после записи (для «Плечом к плечу» — через {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.BeneficialArtRegroupGrace, "0.#"))})"
                        : $"через {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanBookData.ArmGraceSeconds))} после записи (не срабатывает в начале раунда, пока враг хотя бы раз не окажется в поле зрения)");
                if (!beneficial)
                    b.Stat("Урон страницы", RohanRipDamage(Core.RohanE.Of(u) ?? Core.RohanE.FromData(), u));
                b.Stat(beneficial ? "Длительность благословения" : "Длительность эффекта",
                        DescriptionBlocks.Val(beneficial ? DescriptionBlocks.Sec(RohanTalents.BeneficialArtDuration, "0") : duration))
                    .Stat("Стенд и поводок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(leash, "0"))} · задержка {DescriptionBlocks.Val(DescriptionBlocks.Sec(linger, "0.#"))} · маг. сопр. {DescriptionBlocks.Guard($"{standMr}%")} / {DescriptionBlocks.Val($"{rohanMr}%")}");

                if (stand != null && u != null && stand.TryGetCommandBookState(null, u, out var cb) && cb.ReadySlotCount > 0)
                {
                    var sb = new System.Text.StringBuilder(160);
                    for (int s = 0; s < 3; s++)
                    {
                        var sl = cb.GetSlot(s);
                        if (!sl.IsReady) continue;
                        if (sb.Length > 0) sb.Append('\n');
                        bool isAct = s == cb.ActiveSlot;
                        string mark = isAct ? "▶ " : "· ";
                        string autoTag = sl.IsAuto ? " [авто]" : "";
                        string cTitle = CommandBookPanel.GetCondition(cb.GetCondId(sl.CondSlot), cb.TargetsAllies).ShortTitle;
                        string eTitle = CommandBookPanel.GetEffect(cb.GetEffId(sl.EffSlot), cb.TargetsAllies).ShortTitle;
                        string pTitle = CommandBookPanel.FormatPowerSummary(stand, cb.GetPowId(sl.PowSlot), u);
                        sb.Append($"{mark}Слот {s + 1}{autoTag}: {cTitle} → {eTitle} ({pTitle})");
                    }
                    if (sb.Length > 0)
                        b.Stat("Очередь правил", sb.ToString());
                }

                if (RohanTalents.HasRangeRW(u))
                    b.Talent("white", "Твёрдая рука", $"Максимальный поводок Heaven's Door увеличен на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(RohanTalents.BonusRangeRW, "0")}")} (до {DescriptionBlocks.Val(DescriptionBlocks.Num(leash, "0"))}).");
                if (RohanTalents.HasSeeEnemyGold(u))
                    b.Talent("white", "Редакторский взгляд", beneficial ? "Рохан и вся его команда видят золото противников даже вне обзора." : "Рохан видит золото противников даже вне обзора.");
                if (RohanTalents.HasWriteStory(u))
                {
                    int wallLvl = RohanStoryAbility.EffectiveWallShieldLevel(u);
                    string bindText = GameSettings.Current.GetActionBind(ActionBinding.DrawStory).FormatShort();
                    b.Talent("yellow", "Написать историю", $"Режим рисования ({DescriptionBlocks.Val(bindText)}): ЛКМ — чернильные стены на {DescriptionBlocks.Sec(RohanTalents.StoryWallDuration, "0")} (не блокируют союзников; работают как щит LVL {wallLvl} против вражеских снарядов и рывков и разрушаются атаками LVL {wallLvl + 1}+), ПКМ — широкие полосы-ластики для прохода сквозь стены и возвышенности.");
                }
                if (beneficial)
                    b.Talent("red", "Искусство во благо", $"Превращает D в Книгу благословений для союзников и самого Рохана ({RohanBookData.AllyConditionCount} условий × {RohanBookData.AllyEffectCount} благословений на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.BeneficialArtDuration, "0"))}) и делится разведкой Рохана (перезарядки, предметы, а с «Редакторским взглядом» — и золото) со всей командой.");
                if (RohanTalents.HasHarmfulArt(u))
                    b.Talent("red", "Искусство во вред", $"Длительность эффектов D увеличена до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RohanBookData.FixedDuration + RohanTalents.HarmfulArtBookDurationBonus, "0"))}, урон вырывания страницы — до {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(RohanTalents.HarmfulArtPageMaxHealthPercent, "0")}% макс. здоровья")}, а каждая вырванная страница копится на враге до конца раунда (пороги 3–8).");

                if (beneficial)
                {
                    return b
                        .Note("У союзника может быть одно ожидающее правило (до 2 после пробуждения G). Благословение срабатывает один раз и может быть снято развеиванием.")
                        .Note($"D в землю (если рядом с курсором в радиусе {DescriptionBlocks.Num(Core.RohanStandController.ForgivingTargetRadius, "0")} нет цели) — открыть книгу (ESC или повторное D — закрыть). Alt+D или ПКМ по иконке D переключает активный слот по кругу, если собрано 2+ правила.")
                        .ToString();
                }

                return b
                    .Note("У врага может быть одно ожидающее правило. Оно срабатывает один раз. Разные эффекты действуют одновременно. Их нельзя развеять. Урон страницы от нарушения правила не вызывает срабатывания контратак и амулетов реакции.")
                    .Note("Против одного героя не выпадают «Цветные пятна», «Огонь по своим» и запрет приближаться к союзнику.")
                    .Note($"D в землю (если рядом с курсором в радиусе {DescriptionBlocks.Num(Core.RohanStandController.ForgivingTargetRadius, "0")} нет врага) или на себя — открыть тетрадь (ESC или повторное D — закрыть). Alt+D или ПКМ по иконке D переключает активный слот по кругу, если собрано 2+ правила.")
                    .ToString();
            },
        };

        static readonly AbilityVisual RohanW = new AbilityVisual
        {
            Icon = "Hud/rohan_w",
            Title = "За шкирку",
            Clip = "spa_03",
            CastFadeIn = 0.04f,
            Rate = 1.85f,
            Tail = 0.0f,
            PlayOutRate = -1f,
            Shake = 3.2f,
            ShakeSeconds = 0.10f,
            RejectReason = (sim, hero, caster, ability) =>
                RohanStandController.Of(hero)?.IsStandStunned(sim) == true ? "СТЕНД ОГЛУШЁН" : null,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.RohanW w)) return null;
                float intel = u != null ? u.Intelligence : 0f;
                float dmg = intel * w.DamageMultiplier;
                float effRange = w.EffectiveCastRange(u);
                bool pure = Core.RohanCombo.IsAwakened(u);
                int effLvl = w.EffectiveCombatLevel(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Векторное применение на цель. Heaven's Door подлетает к Рохану, союзному герою или врагу, хватает цель за шкирку и бросает в выбранном направлении. В месте приземления все враги по площади получают урон и сильное замедление.")
                    .Stat("Урон при приземлении", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(w.DamageMultiplier, "0.##")} × ИНТ", isPure: pure))
                    .Stat("Дальность и бросок", $"дальность захвата {DescriptionBlocks.Val(DescriptionBlocks.Num(effRange, "0"))} · бросок до {DescriptionBlocks.Val(DescriptionBlocks.Num(w.MaxThrowDistance, "0"))} · радиус падения {DescriptionBlocks.Val(DescriptionBlocks.Num(w.ImpactRadius, "0"))} {DescriptionBlocks.Muted($"(LVL {effLvl})")}")
                    .Stat("Замедление", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(w.SlowPercent, "0")}%")} к скорости передвижения на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.SlowDuration, "0.#"))} {DescriptionBlocks.Muted("(можно снять развеиванием)")}")
                    .Note("Зажмите клавишу на цели и потяните курсор. Рохан и союзники не получают урон и замедление. Оглушение Стенда до броска срывает захват. Щиты и рывки равного или более высокого LVL защищают от захвата. При приземлении защита от ударов по площади проверяется отдельно.");
                if (RohanTalents.HasRangeRW(u))
                    b.Talent("white", "Твёрдая рука", $"Дальность применения увеличена на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(RohanTalents.BonusRangeRW, "0")}")}.");
                if (RohanTalents.HasBeneficialArt(u))
                {
                    float barrier = intel * RohanTalents.BeneficialArtWAllyBarrierIntMult;
                    string barrierText = barrier > 0f
                        ? $"{barrier:0} ({DescriptionBlocks.Num(RohanTalents.BeneficialArtWAllyBarrierIntMult, "0.#")} × ИНТ)"
                        : $"{DescriptionBlocks.Num(RohanTalents.BeneficialArtWAllyBarrierIntMult, "0.#")} × ИНТ";
                    b.Talent("red", "Искусство во благо", $"Бросок союзного героя накладывает на него барьер прочностью {DescriptionBlocks.Guard(barrierText)} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.BeneficialArtWAllyBarrierDuration, "0"))} и сокращает перезарядку W на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.BeneficialArtWAllyCooldownRefund, "0"))}.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual RohanPaperStack = new AbilityVisual
        {
            Icon = "Hud/rohan_e_stack",
            Title = "Пачка бумаги",
            Clip = "spa_02",
            CastFadeIn = 0.03f,
            Rate = 1.85f,
            Tail = 0.0f,
            PlayOutRate = -1f,
            ExecuteSound = "Rohan/Sfx/S_swing02",
            ProjectileHeight = 120f,
            DrawProjectile = RohanPageVfx.DrawFlyingPage,
            DescribeWithUnit = (a, u) => DescribeRohanE(a.CastFrom as Core.RohanE ?? Core.RohanE.Of(u), u),
        };

        static string DescribeRohanE(Core.RohanE e, Unit u)
        {
            if (e == null) return null;
            var stack = e.PaperStack ?? Core.RohanPaperStack.FromData();
            var paperQ = Core.RohanQ.Of(u) ?? Core.RohanQ.FromData();
            float intel = u?.Intelligence ?? 0f;
            bool pure = Core.RohanCombo.IsAwakened(u);
            float sheetMult = stack.EffectiveSheetDamageMultiplier(u, paperQ);
            float sheetDmg = intel * sheetMult;
            float knockDmg = sheetDmg * stack.KnockbackDamageMultiplier;
            string sheetDmgText = DescriptionBlocks.Damage(sheetDmg,
                $"{DescriptionBlocks.Num(sheetMult)} × ИНТ", isPure: pure);
            string knockDmgText = DescriptionBlocks.Damage(knockDmg,
                $"{DescriptionBlocks.Num(sheetMult * stack.KnockbackDamageMultiplier)} × ИНТ", isPure: pure);
            float ripDur = e.EffectiveDisableDuration(u);
            var b = DescriptionBlocks.Create()
                .Summary("Рохан хватает вражеского героя вплотную, раскрывает его лицо как книгу и медленно вырывает страницу на протяжении всего оглушения. В момент отрыва цель получает основной урон, резко отбрасывается назад и временно лишается одной случайной базовой способности.")
                .Stat("Суммарный урон", RohanRipDamage(e, u, fromE: true))
                .Stat("Дальность и контроль", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(e.CastRange, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.StunDuration, "0.##"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(e.KnockbackDistance, "0"))} {DescriptionBlocks.Muted($"(LVL {e.EffectiveCombatLevel(u)})")}")
                .Stat("Вырванная страница", $"отключает случайную базовую способность на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ripDur, "0.#"))} {DescriptionBlocks.Muted("(можно снять развеиванием)")}")
                .Note("Рохан стоит на месте до отрыва. Оглушение Рохана или очищение цели отменяет отрыв. Щит может заблокировать и начальный удар, и отрыв. При невосприимчивости к оглушению цель сразу получает урон и теряет страницу без отбрасывания. Умение работает и при оглушении Стенда.")
                .Recast("НА ЗЕМЛЮ · ПАЧКА БУМАГИ",
                    $"При применении на землю Рохан кладёт пачку бумаги в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(stack.CastRange, "0"))} на срок до {DescriptionBlocks.Val(DescriptionBlocks.Sec(stack.EffectiveStackDuration(u), "0"))} (отдельная перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(stack.EffectiveCooldown(u), "0.#"))}, не затрагивает E; одновременно до {DescriptionBlocks.Val(stack.EffectiveMaxStacks(u).ToString())}, не ближе {DescriptionBlocks.Val(DescriptionBlocks.Num(stack.MinStackSpacing, "0"))} друг от друга). При касании врага (радиус {DescriptionBlocks.Num(stack.TriggerRadius, "0")}) пачка разлетается на {stack.SheetCount} листов, как от Q: обычное касание наносит не более 1 удара ({sheetDmgText}) и даёт 1 заряд метки Q. Если закинуть врага в пачку отбрасыванием или броском W, он получает {DescriptionBlocks.Val($"{DescriptionBlocks.Num(stack.KnockbackDamageMultiplier, "0.#")}×")} урона ({knockDmgText}) и лишается случайной базовой способности на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ripDur, "0.#"))}.",
                    RohanPaperStack.Icon);
            if (RohanTalents.HasRippedPageDuration(u))
                b.Talent("white", "Глубокий вырыв", $"Длительность вырванной страницы увеличена на {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(RohanTalents.RippedPageDurationBonus, "0")}")}.");
            if (RohanTalents.HasRippedPageSlow(u))
                b.Talent("white", "Тяжёлые страницы", $"Каждая действующая вырванная страница замедляет цель на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(RohanTalents.RippedPageSlowPerPage, "0")}%")}.");
            if (RohanTalents.HasDamageER(u))
                b.Talent("white", "Острое перо",
                    $"Масштабирование от интеллекта увеличено: «Вырвать страницу» {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RohanTalents.DamageEIntBonus, "0.##")} × ИНТ")}, листы пачки {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RohanTalents.DamagePaperStackIntBonus, "0.##")} × ИНТ")} (закидывание {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RohanTalents.DamagePaperStackIntBonus * stack.KnockbackDamageMultiplier, "0.##")} × ИНТ")})"
                    + (RohanTalents.HasManuscriptDetonation(u) ? $", взрыв рукописи {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RohanTalents.DamageManuscriptIntBonus, "0.##")} × ИНТ")}." : "."));
            if (RohanTalents.HasManuscriptDetonation(u))
            {
                float detMult = stack.EffectiveDetonationDamageMultiplier(u);
                string detDmgText = DescriptionBlocks.Damage(intel * detMult, $"{DescriptionBlocks.Num(detMult, "0.##")} × ИНТ", isPure: pure);
                b.TalentPoints("yellow", "Взрыв рукописи", null,
                    $"Максимум пачек увеличен до {DescriptionBlocks.Val(stack.EffectiveMaxStacks(u).ToString())}, перезарядка сокращена на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.ManuscriptCooldownReduction, "0"))}, длительность увеличена на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.ManuscriptDurationBonus, "0"))}.",
                    $"Лист Q пробивает пачку насквозь и подрывает её в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ManuscriptExplosionRadius, "0"))}: {detDmgText}, +{RohanTalents.ManuscriptMarkStacks} заряда метки Q и отбрасывание на {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(RohanTalents.ManuscriptKnockbackDistance, "0"))}.",
                    $"Закидывание врага в пачку также вызывает этот взрыв по площади (закинутый получает {DescriptionBlocks.Val($"{DescriptionBlocks.Num(stack.KnockbackDamageMultiplier, "0.#")}×")} урона, вырывание страницы и +{RohanTalents.ManuscriptMarkStacks} заряда метки Q).",
                    $"Соседние пачки в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ManuscriptExplosionRadius, "0"))} детонируют по цепи через {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.ManuscriptChainDelay, "0.##"))}.");
            }
            if (RohanTalents.HasHarmfulArt(u))
                b.Talent("red", "Искусство во вред", $"Базовый урон вырывания страницы увеличен до {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(RohanTalents.HarmfulArtPageMaxHealthPercent, "0")}% макс. здоровья цели")}, а вырванные страницы копятся на враге до конца раунда (на 8 зарядах — гарантированная смерть).");
            return b.ToString();
        }

        static readonly AbilityVisual RohanE = new AbilityVisual
        {
            Icon = "Hud/rohan_e",
            Title = "Вырвать страницу",
            Clip = "grab",
            CastFadeIn = 0.04f,
            Rate = 1.85f,
            Tail = 0.0f,
            PlayOutRate = 1.0f,
            Shake = 2.0f,
            ShakeSeconds = 0.08f,
            PointRejectReason = (sim, caster, ability, point) =>
                ability is Core.RohanE re && re.PaperStack != null
                && re.PaperStack.IsTooCloseToExistingStack(re.PaperStack.ResolvePlacementPoint(sim, caster, point))
                    ? "РЯДОМ УЖЕ ЕСТЬ ПАЧКА"
                    : null,
            DescribeWithUnit = (a, u) => DescribeRohanE(a as Core.RohanE, u),
        };

        static readonly AbilityVisual RohanR = new AbilityVisual
        {
            Icon = "Hud/rohan_r",
            Title = "Предохранитель",
            Clip = "spa_02",
            CastFadeIn = 0.05f,
            Rate = 1.50f,
            Tail = 0.0f,
            PlayOutRate = 1.0f,
            Shake = 7.5f,
            ShakeSeconds = 0.18f,
            RejectReason = (sim, hero, caster, ability) =>
                RohanStandController.Of(hero)?.IsStandStunned(sim) == true ? "СТЕНД ОГЛУШЁН" : null,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.RohanR r)) return null;
                float intel = u != null ? u.Intelligence : 0f;
                float mult = r.EffectiveDamageMultiplier(u);
                float dmg = intel * mult;
                float effDist = r.EffectiveDashDistance(u);
                bool pure = Core.RohanCombo.IsAwakened(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Ненаправленное применение в точку. Heaven's Door делает стремительный рывок в указанном направлении и врезается в первого встречного врага: наносит урон, оглушает цель, отбрасывает серией ударов и вписывает запрет «Я не могу атаковать Кишибе Рохана». Пока Стенд проводит серию, Рохан остаётся на месте.")
                    .Stat("Урон", DescriptionBlocks.Damage(dmg, $"{DescriptionBlocks.Num(mult, "0.##")} × ИНТ", isPure: pure))
                    .Stat("Рывок и контроль", $"дальность рывка {DescriptionBlocks.Val(DescriptionBlocks.Num(effDist, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(r.DashSpeed, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.StunDuration, "0.##"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(r.KnockbackDistance, "0"))} + серия + {DescriptionBlocks.Val(DescriptionBlocks.Num(r.FinishKnockbackDistance, "0"))} {DescriptionBlocks.Muted($"(LVL {r.EffectiveCombatLevel(u)})")}")
                    .Stat("Запрет на атаки", $"длительность {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.LockDuration, "0.#"))} {DescriptionBlocks.Muted("(можно снять развеиванием)")}")
                    .Note("Запрет защищает Рохана и Heaven's Door от обычных атак, направленных способностей и ударов по площади. Снаряды и рывки цели проходят сквозь обоих. Во время применения и рывка Стенда Рохан может двигаться. Невосприимчивость к оглушению предотвращает серию ударов, но запрет сохраняется. Оглушение Стенда прерывает рывок и серию.");
                if (RohanTalents.HasRangeRW(u))
                    b.Talent("white", "Твёрдая рука", $"Дальность рывка увеличена на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(RohanTalents.BonusRangeRW, "0")}")}.");
                if (RohanTalents.HasDamageER(u))
                    b.Talent("white", "Острое перо", $"Масштабирование урона от интеллекта увеличено на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RohanTalents.DamageRIntBonus, "0.##")} × ИНТ")} ({DescriptionBlocks.Num(r.DamageMultiplier, "0.##")} → {DescriptionBlocks.Num(mult, "0.##")} × ИНТ).");
                if (RohanTalents.HasBeneficialArt(u))
                    b.Talent("red", "Искусство во благо", $"Цель под действием «Предохранителя» наносит на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RohanTalents.BeneficialArtSafetyLockDamageReductionPercent, "0")}%")} меньше исходящего урона.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual RohanFZealDash = new AbilityVisual
        {
            Icon = "Hud/rohan_f",
            Title = "Рвение · Перенос",
            Clip = "spa_03",
            CastFadeIn = 0.03f,
            Rate = 2.0f,
            Tail = 0.0f,
            PlayOutRate = -1f,
            Shake = 2.2f,
            ShakeSeconds = 0.08f,
            RejectReason = (sim, hero, caster, ability) =>
            {
                if (RohanStandController.Of(hero)?.IsStandStunned(sim) == true) return "СТЕНД ОГЛУШЁН";
                if (caster != null && caster.IsRooted) return "ОБЕЗДВИЖЕН";
                var f = (ability as Core.RohanFZealDash)?.CastFrom as Core.RohanF ?? Core.RohanF.Of(hero);
                if (f != null && !f.IsZealTargetInRange(sim, caster ?? hero))
                    return $"ДАЛЕКО (>{RohanTalents.ZealDashRange:0})";
                return null;
            },
            DescribeWithUnit = (a, u) =>
            {
                int defLvl = (a as Core.RohanFZealDash)?.EffectiveDefenseLevel(u)
                    ?? Simulation.BoostDefenseLevel(u, RohanTalents.ZealDashDefenseLevel);
                return DescriptionBlocks.Create()
                    .Summary("Heaven's Door стремительно переносит Рохана сквозь препятствия прямо к союзнику, на котором действует «Вдохновение».")
                    .Stat("Дальность рывка", DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ZealDashRange, "0")))
                    .Stat("Защита во время рывка", DescriptionBlocks.Guard($"LVL {defLvl} (360°)"))
                    .Note($"Однократное повторное применение. Не перезапускает перезарядку F. Требует, чтобы Стенд не был оглушён и союзник находился в пределах {DescriptionBlocks.Num(RohanTalents.ZealDashRange, "0")}.")
                    .ToString();
            },
        };

        static readonly AbilityVisual RohanF = new AbilityVisual
        {
            Icon = "Hud/rohan_f",
            Title = "Вдохновение",
            Clip = "gha_cut",
            CastFadeIn = 0.05f,
            Rate = 1.95f,
            Tail = 0.0f,
            PlayOutRate = -1f,
            Shake = 1.6f,
            ShakeSeconds = 0.08f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.RohanF f)) return null;
                bool hasZeal = RohanTalents.HasZeal(u);
                bool aoeInspired = f.IsAreaInspiration(u);
                float heal = (u?.Intelligence ?? 0f) * RohanTalents.ZealHealIntMultiplier;
                var b = DescriptionBlocks.Create()
                    .Summary(aoeInspired
                        ? $"Рохан чертит в воздухе знак вдохновения, снимая отрицательные эффекты с себя и {DescriptionBlocks.Val($"всех союзных героев в радиусе {DescriptionBlocks.Num(Core.RohanCombo.BeneficialInspirationRadius, "0")}")} и надолго повышая их скорость передвижения и все характеристики."
                        : "Рохан чертит в воздухе знак вдохновения, снимая отрицательные эффекты с выбранного союзного героя (или самого себя) и надолго повышая его скорость передвижения и все характеристики.")
                    .Stat("Усиление", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(f.MoveSpeedBonus, "0")}")} к скорости передвижения · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(f.AllStatsBonus, "0")}")} ко всем характеристикам")
                    .Stat("Очищение", "обычное развеивание отрицательных эффектов")
                    .Stat(aoeInspired ? "Область и длительность" : "Дальность и длительность",
                        (aoeInspired ? $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.RohanCombo.BeneficialInspirationRadius, "0"))} вокруг Рохана" : $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.CastRange, "0"))}")
                        + $" · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.Duration, "0.#"))}")
                    .Note(aoeInspired
                        ? "Усилено «Искусством во благо» и пробуждением G: действует сразу на Рохана и всех союзников в радиусе."
                        : "Применяется на себя и на союзных героев. Усиление можно снять развеиванием.");
                if (hasZeal)
                {
                    int zealDefLvl = f.ZealDash != null
                        ? f.ZealDash.EffectiveDefenseLevel(u)
                        : Simulation.BoostDefenseLevel(u, RohanTalents.ZealDashDefenseLevel);
                    b.Recast("ПОВТОРНОЕ ПРИМЕНЕНИЕ · РВЕНИЕ",
                        $"Пока «Вдохновение» действует на союзнике, повторное нажатие F переносит Рохана со Стендом к нему на расстоянии до {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ZealDashRange, "0"))} (рывок с защитой {DescriptionBlocks.Guard($"LVL {zealDefLvl}")}). При применении F на себя повторный рывок не открывается.",
                        RohanFZealDash.Icon);
                    b.Talent("yellow", "Рвение",
                        $"Также лечит цель на {DescriptionBlocks.Guard(heal > 0f ? $"{heal:0} ({DescriptionBlocks.Num(RohanTalents.ZealHealIntMultiplier, "0.#")} × ИНТ)" : $"{DescriptionBlocks.Num(RohanTalents.ZealHealIntMultiplier, "0.#")} × ИНТ")} и открывает один защитный рывок LVL {zealDefLvl} к союзнику (дальность {DescriptionBlocks.Num(RohanTalents.ZealDashRange, "0")}).");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual RohanT = new AbilityVisual
        {
            Icon = "Hud/rohan_t",
            Title = "Behold my beautiful art!",
            Clip = "special_01_st",
            CastFadeIn = 0.05f,
            Rate = 2.10f,
            Tail = 0.0f,
            PlayOutRate = -1f,
            Shake = 1.4f,
            ShakeSeconds = 0.07f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.RohanT t)) return null;
                float effRange = t.EffectiveConeRange(u);
                float effAngle = t.EffectiveConeAngle(u);
                bool fullCircle = effAngle >= 359f;
                var b = DescriptionBlocks.Create()
                    .Summary(fullCircle
                        ? "Рохан начинает светиться и поднимает лист с рисунком, воздействуя на всех врагов вокруг себя. Каждый вражеский герой в радиусе, который смотрит на Рохана достаточно долго, обращается лицом в книгу и получает безмолвие и блокировку предметов."
                        : "Рохан начинает мягко светиться, поднимает перед собой лист с рисунком и удерживает его в руке, свободно вращаясь за курсором. Каждый вражеский герой в секторе перед ним, который смотрит на рисунок достаточно долго, обращается лицом в книгу и получает безмолвие (запрет способностей) и блокировку предметов.")
                    .Stat("Область и длительность", (fullCircle ? $"круг {DescriptionBlocks.Val("360°")}" : $"сектор {DescriptionBlocks.Val($"{DescriptionBlocks.Num(effAngle, "0")}°")}") + $" · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(effRange, "0"))} · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.Duration, "0.#"))}")
                    .Stat("Взгляд на рисунок", $"накопление {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.GazeRequired, "0.#"))} · сброс при отведении взгляда {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.LookAwayReset, "0.#"))}")
                    .Stat("Обращение в книгу", $"безмолвие и блокировка предметов на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.DebuffDuration, "0.#"))} {DescriptionBlocks.Muted("(снимается развеиванием Мастера)")}")
                    .Note($"Пока Рохан держит рисунок, он остаётся на месте, но вращается за курсором (отмена — команда остановки S или повторное T спустя {DescriptionBlocks.Sec(t.CancelDelay, "0.#")}). Прерывается оглушением или безмолвием; работает даже когда Heaven's Door оглушён. Каждый враг может быть обращён в книгу один раз за применение.");
                if (RohanTalents.HasImmortalArt(u))
                {
                    var rip = Core.RohanE.Of(u) ?? Core.RohanE.FromData();
                    b.TalentPoints("yellow", "Бессмертное искусство", null,
                        $"Дальность сектора увеличена на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(RohanTalents.ImmortalArtRangeBonus, "0")}")} (до {DescriptionBlocks.Val(DescriptionBlocks.Num(effRange, "0"))}).",
                        $"Замедляет всех врагов в секторе (даже повернувшихся спиной) и их рывки на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RohanTalents.ImmortalArtSlowPercent, "0")}%")}.",
                        $"Обращение в книгу дополнительно вырывает случайную базовую страницу на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(rip.EffectiveDisableDuration(u), "0.#"))}.",
                        $"В радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ImmortalArtPushRadius, "0"))} вокруг Рохана непрерывно отталкивает врагов (по {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ImmortalArtPushDistance, "0"))} каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.ImmortalArtPushInterval, "0.#"))}).");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual RohanG = new AbilityVisual
        {
            Icon = "Hud/rohan_g",
            Title = "Но я отказываюсь!",
            Clip = null,
            CastFadeIn = 0f,
            Shake = 0f,
            ShakeSeconds = 0f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.RohanCombo g)) return null;
                bool beneficial = RohanTalents.HasBeneficialArt(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Рохан незаметно активирует комбо без звука, анимации и индикации. Если в течение короткого окна Рохана убивают, он отказывается от смерти, останавливает время и воскрешается в неуязвимости, отталкивая всех врагов вокруг и усиливая свои способности до конца раунда.")
                    .Stat("Окно срабатывания", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(g.ArmWindow, "0.#"))} после нажатия {DescriptionBlocks.Muted("(если Рохана не убили — ничего не происходит)")}")
                    .Stat("Воскрешение", $"через {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.ReviveDelay, "0.#"))} · останавливает время на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.TimeStopDuration, "0.#"))} и медленно встаёт в неуязвимости ({DescriptionBlocks.Val(DescriptionBlocks.Sec(g.ReviveDuration, "0.#"))}), восстанавливая {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(g.ReviveHealthPercent, "0")}%")} макс. здоровья")
                    .Stat("Отталкивание", $"отбрасывает всех врагов вокруг на дистанцию до {DescriptionBlocks.Val(DescriptionBlocks.Num(g.PushRadius, "0"))}")
                    .Stat("Усиление до конца раунда", $"{DescriptionBlocks.Guard($"+{g.LevelBonus} LVL")} ко всем способностям · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(g.MoveSpeedBonus, "0")}")} к скорости передвижения · {DescriptionBlocks.Val("чистый урон")} · мгновенный сброс перезарядки " + (beneficial ? "всех способностей, кроме G (включая F)" : "всех способностей, кроме G и F"))
                    .Stat(beneficial ? "Усиленные T, D и F" : "Усиленные T и D", beneficial
                        ? $"T действует {DescriptionBlocks.Val("вокруг Рохана (360°)")} · дальность D вырастает до {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.RohanCombo.BeneficialBookCastRange, "0"))} и можно сразу вписать {DescriptionBlocks.Val("2 правила")} до КД на цель · F применяется {DescriptionBlocks.Val($"сразу на Рохана и всех союзников в радиусе {DescriptionBlocks.Num(Core.RohanCombo.BeneficialInspirationRadius, "0")}")}"
                        : $"T действует {DescriptionBlocks.Val("вокруг Рохана (360°)")} · D накладывается на {DescriptionBlocks.Val("всех врагов в радиусе 1000")} и позволяет сразу вписать {DescriptionBlocks.Val("2 правила")} на цель до индивидуального КД");
                if (beneficial)
                    b.Talent("red", "Искусство во благо", $"Вместо записи по площади на врагов: дальность D вырастает до {DescriptionBlocks.Num(Core.RohanCombo.BeneficialBookCastRange, "0")} и открывается до 2 правил на одну цель, пробуждение сбрасывает КД и у F, а F («Вдохновение») действует на Рохана и всех союзников в радиусе {DescriptionBlocks.Num(Core.RohanCombo.BeneficialInspirationRadius, "0")}.");
                return b
                    .Note("Активация не прерывает движение, не снимает невидимость и не даёт врагам никаких визуальных или звуковых подсказок. Повторно активировать комбо после пробуждения в текущем раунде нельзя.")
                    .ToString();
            },
        };
    }
}
