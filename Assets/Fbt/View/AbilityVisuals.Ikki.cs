using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        // Staging from WC3 Trig_YH_Q: attack 2 at 1.25 from the cast, held through the 0.14 s pause, then
        // at rate 1 until an order (SetUnitTimeScale 1 at unpause); camera shake 10.5 for 0.3 s; ikki_slash.
        static readonly AbilityVisual IkkiQ = new AbilityVisual
        {
            Icon = "Hud/ikki_q",
            Title = "Удар",
            Describe = a => DescribeIkkiQ(a, null),
            DescribeWithUnit = DescribeIkkiQ,
            Clip = "attack_2",
            Rate = 1.25f,
            Tail = Core.IkkiQ.PostCastLock,
            PlayOutRate = 1f,
            Shake = 10.5f,
            ShakeSeconds = 0.3f,
            Effect = Slash,
            SetControlPoints = SlashPoints(0f),
            ExecuteSound = "YH-Q",
        };
        static string IkkiSkillDamageBlock(Unit u, float mult, bool isPure)
        {
            float baseDmg = AgiDmg(u, mult);
            bool burningActive = u != null && CombatBoostModifier.Of(u)?.IsEternal == true;
            float bonus = burningActive ? IkkiTalents.BonusLostHealthDamage(u) : 0f;
            string formula = burningActive
                ? $"{DescriptionBlocks.Num(mult, "0.###")} × ЛОВ + {DescriptionBlocks.Num(IkkiTalents.BurningShuraLostHealthDamagePct, "0.#")}% недост. HP"
                : $"{DescriptionBlocks.Num(mult, "0.###")} × ЛОВ";
            return DescriptionBlocks.Damage(baseDmg + bonus, formula, isPure);
        }

        static string DescribeIkkiQ(Ability a, Unit u)
        {
            if (!(a is Core.IkkiQ q)) return null;
            bool bladeParry = IkkiTalents.HasBladeParry(u);
            float mult = q.EffectiveDamageMultiplier(u);
            float radius = q.EffectiveHitRadius(u);
            int parryLvl = u != null ? q.EffectiveCombatLevel(u) : q.BaseCombatLevel;

            var desc = DescriptionBlocks.Create()
                .Summary("Взмах перед собой: наносит урон, оглушает и отбрасывает врагов в секторе. Игнорирует вражеские защиты и даёт короткое фронтальное парирование.")
                .Stat("Урон", IkkiSkillDamageBlock(u, mult, bladeParry))
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q.StunDuration, "0.###"))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(q.KnockbackDistance, "0"))}")
                .Stat("Зона удара", $"сектор {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.HitAngle, "0")}°")} {DescriptionBlocks.Muted("· радиус")} {DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0"))} {DescriptionBlocks.Muted(q.CursorAim ? "· по курсору" : "· по взгляду")}")
                .Stat("Парирование", $"фронтальное {DescriptionBlocks.Guard(DescriptionBlocks.Sec(q.DefenseDuration))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(q.DefenseAngle, "0")}° · LVL {parryLvl})")}")
                .Note($"{DescriptionBlocks.Accent("Шура (F):")} подготовка {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.BoostedCastTime))} и сброс КД телепортации при попадании. {DescriptionBlocks.Accent("Итто Шура (G):")} попадание сокращает КД остальных умений на {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.ComboCooldownReduction))}.")
                .Note($"ПКМ по иконке переключает направление: по курсору / по взгляду ({(q.CursorAim ? "по курсору" : "по взгляду")}).");

            if (bladeParry)
            {
                desc.Talent("yellow", "МАСТЕР ПАРИРОВАНИЯ",
                    "Наносит чистый урон вместо магического; любое успешное парирование сбрасывает КД Q и направляет вражеский рывок или снаряд в ближайшего к атакующему союзника.");
            }
            return desc.ToString();
        }

        // Staging from WC3 Trig_YH_W: spell ready at 1.5 for the 0.40 s stance, spell two at 2 for the dash.
        // ikki_w.lua: spell_ready for the stance (no keep_on_complete: CustomCastVisual stops it when the cast
        // ends, so its duration's recovery part never plays); at the dash, ikki_w_maybe following
        // Ikki and spell_two, frozen after ANIMATION_FREEZE_DELAY 0.2 s of the dash; a dash that
        // completed or hit resumes it at 1.5 (WC3 Trig_YH_W_Duang) and plays it on until an order, with
        // ikki_slash and a camera shake of 8.5 for 0.3 s; a hit adds ikki_w_hit. Any other end drops the clip.
        static readonly AbilityVisual IkkiW = new AbilityVisual
        {
            Icon = "Hud/ikki_w",
            Title = "Рывок",
            Describe = a => DescribeIkkiW(a, null),
            DescribeWithUnit = DescribeIkkiW,
            Clip = "spell_ready",
            Rate = 1.5f,
            Effect = "particles/main/heroes/ikki/ikki_w/ikki_w_maybe.vpcf",
            EffectFollows = true,
            DashClip = "spell_two",
            DashRate = 2f,
            DashFreezeAt = 0.2f,
            RecoveryRate = 1.5f,
            RecoveryLock = Core.IkkiW.PostCastLock,
            PlayOutRate = 1.5f,
            FinishShake = 8.5f,
            FinishShakeSeconds = 0.3f,
            HitEffect = "particles/main/heroes/ikki/ikki_w/ikki_w_hit.vpcf",
            FinishEffect = Slash,
            SetFinishControlPoints = SlashPoints(0.1f),
            DashSound = "ikki_W",
            FinishSound = "YH-Q",
        };
        static string DescribeIkkiW(Ability a, Unit u)
        {
            if (!(a is Core.IkkiW w)) return null;
            bool bladeParry = IkkiTalents.HasBladeParry(u);
            bool shuraMastery = IkkiTalents.HasShuraMastery(u);
            float mult = w.EffectiveDamageMultiplier(u);
            float dashDist = w.EffectiveDashDistance(u);
            int defLvl = u != null ? w.EffectiveCombatLevel(u) : w.BaseCombatLevel;
            string defKind = bladeParry ? "парирование" : "блок";

            var desc = DescriptionBlocks.Create()
                .Summary("Защитная стойка с последующим рывком вперёд до первого врага. По завершении рывка или при столкновении выполняет завершающий взмах перед собой.")
                .Stat("Урон", IkkiSkillDamageBlock(u, mult, isPure: false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0"))} {DescriptionBlocks.Muted(w.CursorAim ? "· по курсору" : "· по взгляду")}")
                .Stat("Отбрасывание", DescriptionBlocks.Val(DescriptionBlocks.Num(w.KnockbackDistance, "0")))
                .Stat("Заверш. удар", $"сектор {DescriptionBlocks.Val($"{DescriptionBlocks.Num(w.HitAngle, "0")}°")} {DescriptionBlocks.Muted("· радиус")} {DescriptionBlocks.Val(DescriptionBlocks.Num(w.HitRadius, "0"))}")
                .Stat("Защита", $"{defKind} {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(w.DefenseAngle, "0")}°")} в стойке и {DescriptionBlocks.Guard(DescriptionBlocks.Sec(w.EndDefenseDuration))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(w.EndDefenseAngle, "0")}°)")} в конце {DescriptionBlocks.Muted($"· LVL {defLvl}")}")
                .Note($"ПКМ по иконке переключает направление: по курсору / по взгляду ({(w.CursorAim ? "по курсору" : "по взгляду")}).");

            if (bladeParry)
            {
                desc.Talent("yellow", "МАСТЕР ПАРИРОВАНИЯ",
                    $"Защитная стойка и завершение рывка парируют входящие атаки (сброс КД Q и отражение в ближайшего к атакующему союзника); парирование в стойке сразу разворачивает рывок на атакующего с {DescriptionBlocks.Accent("+1 LVL")}.");
            }
            if (shuraMastery)
            {
                desc.Talent("yellow", "ВСПЫШКА ШУРЫ",
                    "Попадание мгновенно сбрасывает перезарядку телепортации Шуры.");
            }
            return desc.ToString();
        }

        // ikki_e.lua: no cast animation (ACT_DOTA_DISABLED, no CustomCastVisual); the marker draws ikki_e_main.
        // shortcut: WC3's ghost clone running the line is not drawn.
        static readonly AbilityVisual IkkiE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Метка",
            Describe = a => DescribeIkkiE(a, null),
            DescribeWithUnit = DescribeIkkiE,
            ProjectileEffect = "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf",
            ExecuteSound = "YH-E",
        };
        static string DescribeIkkiE(Ability a, Unit u)
        {
            if (!(a is Core.IkkiE e)) return null;
            float fastDur = e.ProjectileSpeed > 0f ? e.ProjectileDistance / e.ProjectileSpeed : 0f;
            float slowDist = e.SlowSpeed * e.SlowDuration;
            float totalDist = e.ProjectileDistance + slowDist;
            float totalDur = fastDur + e.SlowDuration;
            float invis = e.EffectiveInvisibilityDuration(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Мгновенно получает невидимость и запускает к курсору метку без урона. Пока метка летит, повторное E переносит Икки к ней с ударом.")
                .Stat("Метка", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(totalDist, "0"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(e.ProjectileDistance, "0")} + {DescriptionBlocks.Num(slowDist, "0")} замедл. · {DescriptionBlocks.Sec(totalDur)} · без LVL)")}")
                .Stat("Невидимость", DescriptionBlocks.Guard(DescriptionBlocks.Sec(invis)));

            var ee = e.Recast;
            if (ee != null)
            {
                float eeMult = ee.EffectiveDamageMultiplier(u);
                int eeLvl = u != null ? ee.EffectiveCombatLevel(u) : ee.BaseCombatLevel;
                float eeCast = u != null ? ee.CastTimeFor(u) : ee.CastTime;
                bool bladeParry = IkkiTalents.HasBladeParry(u);
                int defLvl = eeLvl;
                string defWord = bladeParry
                    ? $"парирование {DescriptionBlocks.Guard($"LVL {defLvl}")}"
                    : $"блок {DescriptionBlocks.Guard($"LVL {defLvl}")}";
                string eeBody =
                    $"Телепортирует на метку {DescriptionBlocks.Muted($"(LVL {eeLvl} · подготовка {DescriptionBlocks.Sec(eeCast)})")} " +
                    $"с фронтальной защитой {DescriptionBlocks.Num(ee.DefenseAngle, "0")}° ({defWord}) и бьёт в круге радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(ee.HitRadius, "0"))}: " +
                    $"{IkkiSkillDamageBlock(u, eeMult, isPure: false)}.";
                desc.Recast("РЕКАСТ E2 · ПРЫЖОК", eeBody, "Hud/ikki_e");
            }
            else
            {
                desc.Recast("РЕКАСТ E2 · ПРЫЖОК",
                    "Телепортирует на летящую метку с фронтальной защитой и наносит круговой удар вокруг клинка.",
                    "Hud/ikki_e");
            }
            return desc.ToString();
        }

        // Staging from WC3 Trig_YH_E2: animation at 1.5 from the landing, strike at 0.28 with a camera shake
        // of 8.5 for 0.4 s, pause to 0.40, the clip runs on (no time scale reset). Clip spell_four and the
        // ikki_e_hit burst from ikki_e.lua; the burst sits at the strike centre (Lua: the sword attachment).
        // shortcut: WC3's afterimage at the landing is not drawn.
        static readonly AbilityVisual IkkiEE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Прыжок",
            Describe = a => DescribeIkkiEE(a, null),
            DescribeWithUnit = DescribeIkkiEE,
            Clip = "spell_four",
            Rate = 1.5f,
            Tail = Core.IkkiEE.PostCastLock,
            PlayOutRate = 1.5f,
            Shake = 8.5f,
            ShakeSeconds = 0.4f,
            Effect = "particles/main/heroes/ikki/ikki_e/ikki_e_hit.vpcf",
            EffectAhead = Core.IkkiEE.StrikeOffset,
            CastSound = "YH-E2",
            ExecuteSound = "YH-Q",
        };
        static string DescribeIkkiEE(Ability a, Unit u)
        {
            if (!(a is Core.IkkiEE ee)) return null;
            bool bladeParry = IkkiTalents.HasBladeParry(u);
            bool shuraMastery = IkkiTalents.HasShuraMastery(u);
            float mult = ee.EffectiveDamageMultiplier(u);
            int defLvl = u != null ? ee.EffectiveCombatLevel(u) : ee.BaseCombatLevel;
            string defKind = bladeParry ? "фронтальное парирование" : "фронтальный блок";

            var desc = DescriptionBlocks.Create()
                .Summary("Телепортируется на летящую метку с фронтальной защитой и наносит круговой удар вокруг клинка.")
                .Stat("Урон", IkkiSkillDamageBlock(u, mult, isPure: false))
                .Stat("Зона удара", $"круг радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(ee.HitRadius, "0"))} {DescriptionBlocks.Muted($"(центр в {DescriptionBlocks.Num(Core.IkkiEE.StrikeOffset, "0")} впереди)")}")
                .Stat("Защита", $"{defKind} {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(ee.DefenseAngle, "0")}°")} на время подготовки {DescriptionBlocks.Muted($"· LVL {defLvl}")}")
                .Note($"{DescriptionBlocks.Accent("Шура (F):")} подготовка сокращается до {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.IkkiEE.BoostedStrikeTime))}.");

            if (bladeParry)
            {
                desc.Talent("yellow", "МАСТЕР ПАРИРОВАНИЯ",
                    "Стойка при приземлении парирует входящие атаки, сбрасывает КД Q и направляет их в ближайшего к атакующему союзника.");
            }
            if (shuraMastery)
            {
                desc.Talent("yellow", "ВСПЫШКА ШУРЫ",
                    "Попадание мгновенно сбрасывает перезарядку телепортации Шуры.");
            }
            return desc.ToString();
        }

        // Staging from WC3 Trig_YH_F & Trig_YH_F_Duang: paused 1.5 s in the stance (Dota clip spell_channel at 1)
        // with supershinythingy.mdx on the right hand, then camera noise 30 for 0.7 s, bbb/tx_white2/ldqs_tx ground
        // bursts, AvengerMissile.mdx on both hands and 0.20 s moving hero afterimages while the buff lasts, and
        // bbb/white-qiquan bursts at departure on each attack-move blink.
        // shortcut: WC3's end-of-buff 0.5 s pause and cripple are a mechanic the Dota copy dropped; not staged.
        static readonly AbilityVisual IkkiF = new AbilityVisual
        {
            Icon = "Hud/ikki_f",
            Title = "Шура",
            Describe = a => DescribeIkkiF(a, null),
            DescribeWithUnit = DescribeIkkiF,
            Clip = "spell_channel",
            Rate = 1f,
            Shake = 30f,
            ShakeSeconds = 0.7f,
            ExecuteSound = "ikki_F",
            BlinkSound = "YY-EXG",
        };
        static string AttackMoveHint()
        {
            string k = GameSettings.Current.GetActionBind(ActionBinding.AttackMove).FormatShort();
            if (string.IsNullOrEmpty(k)) k = "A";
            return GameSettings.Current.GetEffectiveAttackMoveCastMode() == CastMode.Normal ? $"{k} + ЛКМ" : k;
        }

        static string DescribeIkkiF(Ability a, Unit u)
        {
            if (!(a is Core.IkkiF f)) return null;
            bool eternal = IkkiTalents.HasEternalShura(u);
            bool cursed = IkkiTalents.HasCursedShura(u);
            bool shuraMastery = IkkiTalents.HasShuraMastery(u);
            string blinkReset = shuraMastery ? "Q, W, E2 или T" : "Q";
            var activeBoost = CombatBoostModifier.Of(u);
            float burnStatBonus = activeBoost?.BurnStatBonus ?? 0f;
            float bonusAgi = f.EffectiveBonusAgility(u) + (cursed ? IkkiTalents.CursedShuraAllStatsBonus : 0f) + burnStatBonus;
            float moveSpeed = f.EffectiveMoveSpeed(u);
            int lvlBonus = f.LevelBonus;
            float blinkRange = f.EffectiveTeleportRange(u);
            float blinkCd = f.EffectiveTeleportCooldown(u);

            string summary = eternal
                ? "Раз за раунд. После подготовки включает постоянную «Пылающую Шуру» до выгорания, смерти или конца раунда: постепенно выжигает HP, с каждой секундой усиливает Икки и добавляет всем способностям урон от недостающего HP."
                : cursed
                    ? "Раз за раунд. После подготовки включает постоянную Шуру «Итто Расэцу» до смерти или конца раунда: усиливает характеристики, скорость и подготовку ценой нарастающего ослабления."
                    : "Раз за раунд. После подготовки входит в боевое состояние Шуры: усиливает ловкость, скорость, уровень и темп способностей, а также открывает телепортацию по атаке-перемещению.";

            var desc = DescriptionBlocks.Create().Summary(summary);
            if (eternal)
            {
                desc.Stat("Длительность", $"{DescriptionBlocks.Guard("постоянно")} {DescriptionBlocks.Muted("· до выгорания / смерти / конца раунда · не расходуется при F2 и G · не развеивается")}");
            }
            else if (cursed)
            {
                desc.Stat("Длительность", $"{DescriptionBlocks.Guard("постоянно")} {DescriptionBlocks.Muted("· до смерти / конца раунда · не расходуется при F2 и G · не развеивается")}");
            }
            else
            {
                desc.Stat("Длительность", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(f.EffectiveDuration(u)))} {DescriptionBlocks.Muted("· 1 раз за раунд · сильное развеивание")}");
            }
            if (cursed)
            {
                desc.Stat("Характеристики", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(bonusAgi, "0.#")} ЛОВ")} · {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(IkkiTalents.CursedShuraAllStatsBonus, "0.#")} СИЛ и ИНТ")}");
            }
            else
            {
                desc.Stat("Ловкость", DescriptionBlocks.Val($"+{DescriptionBlocks.Num(bonusAgi, "0")}"));
            }
            desc.Stat("Скорость", cursed
                    ? $"{DescriptionBlocks.Guard(DescriptionBlocks.Num(moveSpeed, "0.#"))} {DescriptionBlocks.Muted("· невосприимчивость к замедлениям скорости")}"
                    : DescriptionBlocks.Guard(DescriptionBlocks.Num(moveSpeed, "0.#")))
                .Stat("Уровень умений", cursed
                    ? $"{DescriptionBlocks.Accent($"+{lvlBonus} LVL")} {DescriptionBlocks.Muted($"· подготовка −{DescriptionBlocks.Sec(IkkiTalents.CursedShuraCastReduction)} пока активна")}"
                    : $"{DescriptionBlocks.Accent($"+{lvlBonus} LVL")} {DescriptionBlocks.Muted("· быстрее Q, W, E2 и T")}")
                .Stat($"Телепортация ({AttackMoveHint()})", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(blinkRange, "0"))} к курсору · КД {DescriptionBlocks.Val(DescriptionBlocks.Sec(blinkCd, "0.#"))} {DescriptionBlocks.Muted($"· сброс попаданием {blinkReset}")}");

            var ff = f.Dash ?? Core.IkkiFF.Of(u);
            string spendText = (eternal || cursed) ? "Не расходует постоянную Шуру." : "Расходует Шуру.";
            string lockPrefix = shuraMastery ? "" : $"{DescriptionBlocks.Accent("Открывается талантом «Вспышка Шуры».")} ";
            if (ff != null)
            {
                int ffLvl = u != null ? ff.EffectiveCombatLevel(u) : ff.BaseCombatLevel;
                float ffCd = u != null ? ff.EffectiveCooldown(u) : ff.Cooldown;
                bool burningActive = u != null && CombatBoostModifier.Of(u)?.IsEternal == true;
                float ffLostPct = ff.LostHealthPercent + (burningActive ? IkkiTalents.BurningShuraLostHealthDamagePct : 0f);
                float ffDmg = u != null
                    ? AgiDmg(u, ff.DamageMultiplier) + Mathf.Max(0f, u.MaxHealth - u.Health) * ffLostPct / 100f
                    : 0f;
                string ffBody =
                    $"{lockPrefix}Доступно во время Шуры {DescriptionBlocks.Muted($"(LVL {ffLvl} · КД {DescriptionBlocks.Sec(ffCd, "0.#")})")}: " +
                    $"разгон {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.IkkiFF.WindupDuration))} (попадают только направленные в цель способности), затем рывок на {DescriptionBlocks.Val(DescriptionBlocks.Num(ff.Distance, "0"))} " +
                    $"{DescriptionBlocks.Muted($"(при ≤ {DescriptionBlocks.Num(Core.IkkiFF.PassThroughHealthFraction * 100f, "0")}% HP сквозь стены)")}: " +
                    $"{DescriptionBlocks.Damage(ffDmg, $"{DescriptionBlocks.Num(ff.DamageMultiplier, "0.##")} × ЛОВ + {DescriptionBlocks.Num(ffLostPct, "0.##")}% недост. HP", isPure: true)} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ff.StunDuration, "0.#"))}. " +
                    $"Промах: {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(ff.MissHealthPercent, "0")}%")} тек. HP и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ff.MissStunDuration))}. {spendText}";
                desc.Recast("РЕКАСТ F2 · ПОСЛЕДНИЙ РЫВОК", ffBody, "Hud/ikki_f2");
            }
            else
            {
                desc.Recast("РЕКАСТ F2 · ПОСЛЕДНИЙ РЫВОК",
                    $"{lockPrefix}После разгона с защитой от способностей по площади совершает сквозной рывок к курсору. {spendText}",
                    "Hud/ikki_f2");
            }

            if (eternal)
            {
                desc.TalentPoints("red", "ПЫЛАЮЩАЯ ШУРА", null,
                    $"Каждую секунду добавляет стак выжигания: отнимает {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraHpBurnPctPerStack * 100f, "0.##")}%")} макс. HP/с за стак {DescriptionBlocks.Muted("(если тик должен убить Икки, вместо смерти оставляет 1 HP и завершает Шуру)")}.",
                    $"За каждую секунду горения усиливает Икки: {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraStatsGainPerStack, "0.##")}")} ко всем характеристикам, {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraMoveSpeedGainPerStack, "0.#")}")} скорости и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraDashSpeedPctPerStack, "0.##")}%")} скорости рывков; каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(IkkiTalents.BurningShuraCastBonusIntervalStacks, "0"))} сокращает время подготовки способностей на {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(IkkiTalents.BurningShuraCastBonusStep, "0.##")}")} {DescriptionBlocks.Muted("(кроме G и мгновенных)")}.",
                    $"Пока активна, все способности Икки наносят доп. урон {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraLostHealthDamagePct, "0.#")}%")} от недостающего HP Икки.");
            }
            else if (cursed)
            {
                desc.TalentPoints("red", "ИТТО РАСЭЦУ · ПРОКЛЯТИЕ", null,
                    $"Каждую секунду накладывает неразвеиваемое ослабление: {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(IkkiTalents.CursedShuraStatsDrainPerStack, "0.####")}")} ко всем характеристикам, {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(IkkiTalents.CursedShuraMoveSpeedDrainPerStack, "0.###")}")} скорости и {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(IkkiTalents.CursedShuraDashSlowPctPerStack, "0.###")}%")} скорости рывков.",
                    $"Каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(IkkiTalents.CursedShuraCastPenaltyIntervalStacks, "0"))} увеличивает время подготовки способностей на {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(IkkiTalents.CursedShuraCastPenaltyStep, "0.#####")}")} {DescriptionBlocks.Muted("(кроме G и мгновенных умений)")}.");
            }
            return desc.ToString();
        }

        public const string IkkiFCastHandEffect = "war3mapimported/supershinythingy.mdx";
        public const string IkkiFBurstBbbEffect = "war3mapimported/bbb.mdx";
        public const string IkkiFBurstWhiteEffect = "war3mapimported/tx_white2.mdx";
        public const string IkkiFBurstEruptEffect = "war3mapimported/ldqs_tx.mdx";
        public const string IkkiFHandEffect = "abilities/weapons/avengermissile/avengermissile.mdx";
        public const string IkkiFBlinkRingEffect = "war3mapimported/white-qiquan.mdx";

        static readonly AbilityVisual IkkiFF = new AbilityVisual
        {
            Icon = "Hud/ikki_f2",
            Title = "Последний рывок",
            Describe = a => DescribeIkkiFF(a, null),
            DescribeWithUnit = DescribeIkkiFF,
        };
        static string DescribeIkkiFF(Ability a, Unit u)
        {
            if (!(a is Core.IkkiFF f)) return null;
            bool permanent = IkkiTalents.HasPermanentShura(u);
            bool burningActive = u != null && CombatBoostModifier.Of(u)?.IsEternal == true;
            float lostPct = f.LostHealthPercent + (burningActive ? IkkiTalents.BurningShuraLostHealthDamagePct : 0f);
            float computed = u != null
                ? AgiDmg(u, f.DamageMultiplier) + Mathf.Max(0f, u.MaxHealth - u.Health) * lostPct / 100f
                : 0f;

            return DescriptionBlocks.Create()
                .Summary("После разгона с защитой от способностей по площади совершает стремительный сквозной рывок к курсору, прорезая и оглушая всех врагов на пути.")
                .Stat("Урон", DescriptionBlocks.Damage(computed, $"{DescriptionBlocks.Num(f.DamageMultiplier, "0.##")} × ЛОВ + {DescriptionBlocks.Num(lostPct, "0.##")}% недост. HP", isPure: true))
                .Stat("Оглушение", DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.StunDuration, "0.#")))
                .Stat("Разгон", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.IkkiFF.WindupDuration))} {DescriptionBlocks.Muted("· попадают только направленные в цель способности")}")
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.Distance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(f.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted($"· скорость {DescriptionBlocks.Num(f.Speed, "0")}")}")
                .Stat("Сквозь стены", $"при {DescriptionBlocks.Guard($"≤ {DescriptionBlocks.Num(Core.IkkiFF.PassThroughHealthFraction * 100f, "0")}% HP")} на момент применения")
                .Stat("Промах", $"потеря {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(f.MissHealthPercent, "0")}%")} тек. HP {DescriptionBlocks.Muted("(мин. 1)")} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.MissStunDuration))}")
                .Note(permanent
                    ? "Не расходует постоянную Шуру (F)."
                    : "Открывается талантом «Вспышка Шуры» во время Шуры (F) и расходует её по завершении.")
                .ToString();
        }

        public const string IkkiFFSwordEffect = "particles/main/heroes/ikki/ikki_f/ikki_f_pin_rays.vpcf";
        public const string IkkiFFLaunchWaveEffect = "war3mapimported/chongfeng2.mdx";
        // WC3 Trig_YH_F2_Duang: midpoint flash (zhanji-blue-shu, scale 0.75, z 155) + lingering core (zhanji-blueX-shu, scale 3.25, z 125).
        public const string IkkiFFBeamFlashEffect = "war3mapimported/zhanji-blue-shu.mdx";
        public const string IkkiFFBeamCoreEffect = "war3mapimported/zhanji-bluex-shu.mdx";
        // WC3 Trig_YH_F2_Duang2: QQQQQ on chest + bloodex2 (scale 2, z 150) on hit, then kuriyamaq on chest after 0.24 s.
        public const string IkkiFFHitSlashEffect = "war3mapimported/qqqqq.mdx";
        public const string IkkiFFHitBloodEffect = "war3mapimported/bloodex2.mdx";
        public const string IkkiFFHitBurstEffect = "war3mapimported/kuriyamaq.mdx";
        public const string IkkiComboRingsEffect = "particles/main/heroes/ikki/ikki_g/ikki_g_rings2.vpcf";
        public const string IkkiComboRedOverlayEffect = "particles/main/heroes/ikki/ikki_g/ikki_g_red_overlay.vpcf";

        static readonly AbilityVisual IkkiCombo = new AbilityVisual
        {
            Icon = "Hud/ikki_g",
            Title = "Итто Шура",
            UnavailableStatus = "нужна F",
            RejectReason = (_, own, _, _) => CombatBoostModifier.Of(own) == null ? "НУЖНА ШУРА (F)" : null,
            Clip = "spell_channel",
            Rate = 1f,
            Describe = a => DescribeIkkiCombo(a, null),
            DescribeWithUnit = DescribeIkkiCombo,
        };
        static string DescribeIkkiCombo(Ability a, Unit u)
        {
            if (!(a is Core.IkkiCombo g)) return null;
            bool burning = IkkiTalents.HasEternalShura(u);
            bool cursed = IkkiTalents.HasCursedShura(u);
            bool permanent = IkkiTalents.HasPermanentShura(u);
            float slowCap = Core.IkkiCombo.SlowCapFor(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Требует реликвию Икки и активную Шуру (F). Обновляет длительность Шуры, получает иммунитет к контролю и отталкивает врагов и вражеские снаряды во время подготовки, затем замедляет время для всех остальных.")
                .Stat("Подготовка", $"иммунитет к контролю · отталкивание врагов и снарядов в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(g.PushRadius, "0"))} {DescriptionBlocks.Muted($"(враги на {DescriptionBlocks.Num(g.PushDistance, "0")} каждые {DescriptionBlocks.Sec(g.PushInterval)})")}")
                .Stat("Замедление времени", $"на {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.BuffDuration))} · до {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(slowCap, "0")}%")} {DescriptionBlocks.Muted("(пропорционально потерянному HP Икки)")}")
                .Stat("Цена", burning
                    ? $"{DescriptionBlocks.Guard("без расхода HP от G")} {DescriptionBlocks.Muted("· лечение доступно (действует только выжигание Шуры)")}"
                    : $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(g.HealthLossPctPerSecond, "0.#")}%")} макс. HP/с {DescriptionBlocks.Muted("(мин. 1 HP) · запрет лечения")}")
                .Stat("Удар (Q)", $"попадание сокращает КД остальных умений на {DescriptionBlocks.Guard("3\u00A0с")}")
                .Note(permanent
                    ? "Постоянная Шура не снимается по окончании эффекта. Перезарядка запускается в начале подготовки."
                    : "По окончании эффекта снимает Шуру (F). Перезарядка запускается в начале подготовки.");

            if (burning)
            {
                desc.Talent("red", "ПЫЛАЮЩАЯ ШУРА",
                    "Во время действия «Итто Шуры» (G) не тратит дополнительное HP и не блокирует лечение Икки.");
            }
            if (cursed)
            {
                desc.Talent("red", "ИТТО РАСЭЦУ",
                    $"Предел замедления времени повышен с {DescriptionBlocks.Val($"{DescriptionBlocks.Num(Core.IkkiCombo.BaseSlowCap, "0")}%")} до {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(Core.IkkiCombo.CursedShuraSlowCap, "0")}%")}. " +
                    "Активация G снимает половину накопленных стаков «Истощения Шуры».");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual IkkiT = new AbilityVisual
        {
            Icon = "Hud/ikki_t",
            Title = "Тяжёлый удар",
            Clip = "spell_channel_one",
            Rate = 0.75f,
            Describe = a => DescribeIkkiT(a, null),
            DescribeWithUnit = DescribeIkkiT,
        };
        static string DescribeIkkiT(Ability a, Unit u)
        {
            if (!(a is Core.IkkiT t)) return null;
            bool phantom = IkkiTalents.HasPhantomStrike(u);
            bool bladeParry = IkkiTalents.HasBladeParry(u);
            bool shuraMastery = IkkiTalents.HasShuraMastery(u);
            int defLvl = u != null ? t.EffectiveCombatLevel(u) : t.BaseCombatLevel;
            string defKind = bladeParry ? "фронтальное парирование" : "фронтальный блок";

            var desc = DescriptionBlocks.Create()
                .Summary(phantom
                    ? "Готовит стойку, замедляя врагов перед собой. По завершении подготовки или по реакции на врага переносит Икки за спину ближайшего врага и мгновенно наносит двойной удар, обходящий защиты."
                    : "Готовит тяжёлый взмах, замедляя врагов перед собой, затем наносит удар и через секунду — повторный удар по выжившим. Оба удара игнорируют вражеские защиты.")
                .Stat("1-й удар", $"{IkkiSkillDamageBlock(u, t.DamageMultiplier, isPure: false)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.StunDuration))}")
                .Stat($"2-й удар (+{DescriptionBlocks.Sec(Core.IkkiT.SecondHitDelay)})", $"{IkkiSkillDamageBlock(u, t.SecondDamageMultiplier, isPure: false)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.SecondStunDuration))}")
                .Stat("Зона удара", $"сектор {DescriptionBlocks.Val($"{DescriptionBlocks.Num(t.HitAngle, "0")}°")} {DescriptionBlocks.Muted("· радиус")} {DescriptionBlocks.Val(DescriptionBlocks.Num(t.HitRadius, "0"))} {DescriptionBlocks.Muted(t.CursorAim ? "· по курсору" : "· по взгляду")}")
                .Stat("Замедление", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(t.MoveSlowPercent, "0")}%")} бега и {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(t.TurnSlowPercent, "0")}%")} поворота на {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.SlowDuration))} {DescriptionBlocks.Muted("(при начале подготовки)")}");

            if (!phantom)
            {
                desc.Stat("Замах", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.IkkiT.Windup))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(Core.IkkiT.BoostedWindup)} под F)")} + удар через {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.IkkiT.HitDelay))}");
            }
            desc.Stat("Реакция", phantom
                    ? $"вражеское применение способности (включая выпуск заряжаемых) или предмета в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ReactionRadius, "0"))} мгновенно вызывает удар"
                    : $"вражеское применение способности (включая выпуск заряжаемых) в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ReactionRadius, "0"))} мгновенно вызывает удар")
                .Stat("Защита", $"{defKind} {DescriptionBlocks.Guard(DescriptionBlocks.Sec(t.DefenseDuration))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(t.DefenseAngle, "0")}° · LVL {defLvl})")}")
                .Note($"ПКМ по иконке переключает направление: по курсору / по взгляду ({(t.CursorAim ? "по курсору" : "по взгляду")}).");

            if (phantom)
            {
                desc.Talent("yellow", "ИНСТИНКТ И ВЫПАД",
                    $"Во время подготовки расширяет радиус поиска до {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.IkkiT.MaxTeleportSearchRadius, "0"))} (без досрочного выпуска), по завершении или реакции переносит за спину ближайшего видимого врага ({DescriptionBlocks.Val(DescriptionBlocks.Num(Core.IkkiT.TeleportBehindDistance, "0"))} позади), бьёт мгновенно без замаха и реагирует также на применение вражеских предметов.");
            }
            if (bladeParry)
            {
                desc.Talent("yellow", "МАСТЕР ПАРИРОВАНИЯ",
                    "Фронтальная стойка при ударе парирует входящие атаки, сбрасывает КД Q и направляет их в ближайшего к атакующему союзника.");
            }
            if (shuraMastery)
            {
                desc.Talent("yellow", "ВСПЫШКА ШУРЫ",
                    "Попадание мгновенно сбрасывает перезарядку телепортации Шуры.");
            }
            return desc.ToString();
        }

        // WC3 Trig_YH_T / Trig_YH_T2: cast ring + vortex, strike flash + orange slash, chest impacts (plus shared QQQQQ & kuriyamaq).
        public const string IkkiTCastRingEffect = "war3mapimported/sprint_cast_base.mdx";
        public const string IkkiTCastVortexEffect = "war3mapimported/az_airfloww12.mdx";
        public const string IkkiTStrikeBurstEffect = "war3mapimported/tx_white1.mdx";
        public const string IkkiTStrikeSlashEffect = "war3mapimported/rb7 orange.mdx";
        public const string IkkiTFirstHitBloodEffect = "abilities/spells/other/stampede/stampedemissiledeath.mdx";

        static readonly AbilityVisual IkkiD = new AbilityVisual
        {
            Icon = "Hud/ikki_d",
            Title = "Первый уровень",
            Describe = a => DescribeIkkiD(a, null),
            DescribeWithUnit = DescribeIkkiD,
        };
        static string DescribeIkkiD(Ability a, Unit u)
        {
            if (!(a is Core.IkkiD d)) return null;
            bool phantom = IkkiTalents.HasPhantomStrike(u);
            float radius = d.EffectiveRadius(u);
            float slowDur = d.EffectiveSlowDuration(u);
            float passiveCd = d.EffectivePassiveCooldown(u);

            var desc = DescriptionBlocks.Create()
                .Summary(phantom
                    ? "Пассивно замедляет первый вражеский рывок или снаряд рядом с Икки. При активации временно снимает ограничение на число срабатываний."
                    : "Пассивно замедляет первый вражеский рывок или снаряд, оказавшийся в радиусе вокруг Икки.")
                .Stat("Радиус", DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0")))
                .Stat("Замедление", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.SlowPercent, "0")}%")} скорости рывка или снаряда на {DescriptionBlocks.Val(DescriptionBlocks.Sec(slowDur))}")
                .Stat("Пассивный КД", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(passiveCd, "0.#"))} {DescriptionBlocks.Muted("(идёт даже после смерти · 1 цель одновременно)")}")
                .Note("Базовый уровень боевых способностей Икки — LVL 1 (F2 — LVL 3; метка E, Книга Q и E — без LVL).");

            if (phantom)
            {
                desc.Talent("yellow", "ИНСТИНКТ И ВЫПАД · АКТИВНО",
                    $"Мгновенная активация (не сбивает движение, КД {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.ActiveCooldown, "0.#"))} независимо от пассивки): на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(d.ActiveDuration))} убирает КД и лимит целей, замедляя каждый рывок и снаряд ({DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Sec(d.ActiveProcReduction)}")} длительности за срабатывание).");
            }
            return desc.ToString();
        }
        public const string IkkiDRingEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring_always.vpcf";
        public const string IkkiDProcEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring.vpcf";

        static readonly AbilityVisual IkkiR = new AbilityVisual
        {
            Icon = "Hud/ikki_r",
            Title = "Книга",
            Describe = a => DescribeIkkiR(a, null),
            DescribeWithUnit = DescribeIkkiR,
        };
        static string DescribeIkkiR(Ability a, Unit u)
        {
            var desc = DescriptionBlocks.Create()
                .Summary("Мгновенно открывает или закрывает Книгу (работает даже в оглушении, не снимает невидимость), заменяя Q, W и E на приёмы перемещения. F, T, D и G остаются доступны.");

            if (a is Core.IkkiR r && r.Dashes != null && r.Dashes.Length >= 3)
            {
                var rq = r.Dashes[0];
                var rw = r.Dashes[1];
                var re = r.Dashes[2];
                bool bookMastery = IkkiTalents.HasBookMastery(u);
                bool bladeParry = IkkiTalents.HasBladeParry(u);
                string qExtra = bookMastery
                    ? $" Проходит сквозь стены и даёт невидимость {DescriptionBlocks.Guard(DescriptionBlocks.Sec(IkkiTalents.BookMasteryInvisibilityDuration, "0.#"))}."
                    : "";
                string wExtra = bookMastery
                    ? $"; отражение сбрасывает КД Книги W и даёт невидимость {DescriptionBlocks.Guard(DescriptionBlocks.Sec(IkkiTalents.BookMasteryBookWParryInvisDuration, "0.#"))}"
                    : "";
                string wParryNote = (bladeParry ? "; сбрасывает КД Q и отражает в союзника врага" : "") + wExtra;
                string eExtra = bookMastery
                    ? $" Приземляет за спиной цели, даёт невидимость {DescriptionBlocks.Guard(DescriptionBlocks.Sec(IkkiTalents.BookMasteryInvisibilityDuration, "0.#"))} и усиливает следующий Q на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(IkkiTalents.BookMasteryEmpoweredQDamageBonusPct, "0")}%")} ({DescriptionBlocks.Val(DescriptionBlocks.Sec(IkkiTalents.BookMasteryEmpoweredQDuration, "0.#"))})."
                    : "";
                string dirQ = rq.CursorAim ? "к курсору" : "по взгляду";

                int rwLvl = u != null ? rw.EffectiveCombatLevel(u) : rw.BaseCombatLevel;
                desc.Recast("КНИГА · Q — ВПЕРЁД",
                        $"Рывок вперёд на {DescriptionBlocks.Val(DescriptionBlocks.Num(rq.EffectiveDashDistance(u), "0"))} {dirQ} {DescriptionBlocks.Muted($"(без LVL · КД {DescriptionBlocks.Sec(rq.EffectiveCooldown(u), "0.#")})")}. " +
                        $"Повторное Q прерывает рывок, закрывает Книгу, сбрасывает КД Q и сразу применяет «Удар».{qExtra}",
                        "Hud/ikki_rq")
                    .Recast("КНИГА · W — ОТСТУПЛЕНИЕ",
                        $"Отскок назад на {DescriptionBlocks.Val(DescriptionBlocks.Num(rw.EffectiveDashDistance(u), "0"))} с разгоном {DescriptionBlocks.Muted($"(LVL {rwLvl} · КД {DescriptionBlocks.Sec(rw.EffectiveCooldown(u), "0.#")})")}. " +
                        $"Защищает от способностей по площади и отражает рывки и снаряды своего LVL и ниже (равный LVL завершает отступление{wParryNote}).",
                        "Hud/ikki_rw")
                    .Recast("КНИГА · E — СБЛИЖЕНИЕ",
                        $"Преследующий рывок к выбранной цели в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(re.EffectiveCastRange(u), "0"))} {DescriptionBlocks.Muted($"(преследование до {DescriptionBlocks.Num(re.EffectiveMaxPursuitDistance(u), "0")} · без LVL · КД {DescriptionBlocks.Sec(re.EffectiveCooldown(u), "0.#")})")}, без урона. " +
                        $"Закрывает Книгу и сбрасывает КД обычного Q.{eExtra}",
                        "Hud/ikki_re");
            }
            return desc.ToString();
        }
        static readonly AbilityVisual IkkiRQ = new AbilityVisual
        {
            Icon = "Hud/ikki_rq",
            Title = "Вперёд",
            DashClip = "spell_one",
            DashSound = "YH-R-Q",
            Describe = a => DescribeIkkiRQ(a, null),
            DescribeWithUnit = DescribeIkkiRQ,
        };
        static string DescribeIkkiRQ(Ability a, Unit u)
        {
            if (!(a is IkkiBookDash bd)) return null;
            bool bookMastery = IkkiTalents.HasBookMastery(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Мгновенный рывок вперёд без урона. Повторное нажатие Q во время рывка прерывает его, закрывает Книгу, сбрасывает перезарядку Q и сразу применяет «Удар».")
                .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(bd.EffectiveDashDistance(u), "0"))} {DescriptionBlocks.Muted($"· скорость {DescriptionBlocks.Num(bd.Speed, "0")} · без LVL")}")
                .Stat("Направление", bd.CursorAim ? DescriptionBlocks.Val("к точке клика") : DescriptionBlocks.Muted("по взгляду героя"))
                .Note($"ПКМ по иконке переключает направление: по курсору / по взгляду ({(bd.CursorAim ? "по курсору" : "по взгляду")}).");

            if (bookMastery)
            {
                desc.Talent("yellow", "ТАЙНЫ КНИГИ",
                    $"Проходит сквозь стены и препятствия и даёт невидимость на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(IkkiTalents.BookMasteryInvisibilityDuration, "0.#"))}.");
            }
            return desc.ToString();
        }
        static readonly AbilityVisual IkkiRW = new AbilityVisual
        {
            Icon = "Hud/ikki_rw",
            Title = "Отступление",
            DashClip = "spell_ready",
            DashSound = "YH-R-W",
            Describe = a => DescribeIkkiRW(a, null),
            DescribeWithUnit = DescribeIkkiRW,
        };
        static string DescribeIkkiRW(Ability a, Unit u)
        {
            if (!(a is IkkiBookDash bd)) return null;
            bool bladeParry = IkkiTalents.HasBladeParry(u);
            bool bookMastery = IkkiTalents.HasBookMastery(u);

            int rwLvl = u != null ? bd.EffectiveCombatLevel(u) : bd.BaseCombatLevel;
            var desc = DescriptionBlocks.Create()
                .Summary("Отскок назад с ускорением, сохраняя направление взгляда вперёд. Защищает от способностей по площади и отражает встречные рывки и снаряды своего LVL и ниже.")
                .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(bd.EffectiveDashDistance(u), "0"))} {DescriptionBlocks.Muted($"· разгон {DescriptionBlocks.Sec(bd.AccelerationDuration)} ({DescriptionBlocks.Num(bd.AccelerationStart * 100f, "0")}% → 100%)")}")
                .Stat("Защита", "попадают только направленные в цель способности")
                .Stat("Отражение", $"рывки и снаряды до {DescriptionBlocks.Guard($"LVL {rwLvl}")} {DescriptionBlocks.Muted("(равный LVL завершает отступление)")}")
                .Note("Можно прервать досрочно любым приказом.");

            if (bladeParry)
            {
                desc.Talent("yellow", "МАСТЕР ПАРИРОВАНИЯ",
                    "Отражение атаки сбрасывает КД Q и направляет вражеский рывок или снаряд в ближайшего к атакующему союзника.");
            }
            if (bookMastery)
            {
                desc.Talent("yellow", "ТАЙНЫ КНИГИ",
                    $"Получает {DescriptionBlocks.Accent($"+{IkkiTalents.BookMasteryBookWLevelBonus} LVL")} отражения; отражение атаки мгновенно сбрасывает КД Книги W и даёт невидимость на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(IkkiTalents.BookMasteryBookWParryInvisDuration, "0.#"))}.");
            }
            return desc.ToString();
        }
        static readonly AbilityVisual IkkiRE = new AbilityVisual
        {
            Icon = "Hud/ikki_re",
            Title = "Сближение",
            DashClip = "walk",
            ExecuteSound = "YH-R-Q",
            Describe = a => DescribeIkkiRE(a, null),
            DescribeWithUnit = DescribeIkkiRE,
        };
        static string DescribeIkkiRE(Ability a, Unit u)
        {
            if (!(a is IkkiBookDash bd)) return null;
            bool bookMastery = IkkiTalents.HasBookMastery(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Преследующий рывок к выбранной цели (союзнику или врагу) без урона. Сразу закрывает Книгу и сбрасывает перезарядку обычного Q.")
                .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(bd.EffectiveCastRange(u), "0"))} {DescriptionBlocks.Muted($"· преследование до {DescriptionBlocks.Num(bd.EffectiveMaxPursuitDistance(u), "0")} · скорость {DescriptionBlocks.Num(bd.Speed, "0")} · без LVL")}");

            if (bookMastery)
            {
                desc.Talent("yellow", "ТАЙНЫ КНИГИ",
                    $"Приземляет за спиной цели, даёт невидимость на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(IkkiTalents.BookMasteryInvisibilityDuration, "0.#"))} и усиливает следующий «Удар» (Q) в течение {DescriptionBlocks.Val(DescriptionBlocks.Sec(IkkiTalents.BookMasteryEmpoweredQDuration, "0.#"))} на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(IkkiTalents.BookMasteryEmpoweredQDamageBonusPct, "0")}% урона")}.");
            }
            return desc.ToString();
        }

    }
}
