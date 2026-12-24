using System;
using Fbt.Core;

namespace Fbt.View
{
    // Tohno Shiki / Nanaya Shiki evolution talent titles, structured descriptions, and stage hints
    // (the vector emblems for Tohno's Glasses and Nanaya's Nanatsu-Yoru knife live in TalentVisuals.TohnoEmblem.cs).
    public static partial class TalentVisual
    {
        static string TohnoShikiHeroTitleForVariant(int variant) => variant switch
        {
            TohnoShikiTalents.TreeVariantTrueTohno => "ИСТИННЫЙ ТОНО",
            TohnoShikiTalents.TreeVariantPureNanaya => "ЧИСТЫЙ НАНАЯ",
            TohnoShikiTalents.TreeVariantSatsujinki => "САЦУДЗИНКИ",
            _ => "ТОНО ШИКИ",
        };

        static string TohnoShikiHeaderBadgeText(int variant) => variant switch
        {
            TohnoShikiTalents.TreeVariantTrueTohno => "ИСТИННЫЙ ТОНО · ОЧКИ",
            TohnoShikiTalents.TreeVariantPureNanaya => "ЧИСТЫЙ НАНАЯ · НОЖ",
            TohnoShikiTalents.TreeVariantSatsujinki => "САЦУДЗИНКИ · ОЧКИ И НОЖ",
            _ => "АВТО · ЭВОЛЮЦИЯ",
        };

        static string TohnoShikiStageHint(bool preview, int variant) => variant switch
        {
            TohnoShikiTalents.TreeVariantTrueTohno =>
                "Очки Тоно: все таланты формы «Истинный Тоно» открыты. Наведите или нажмите на часть эмблемы для просмотра.",
            TohnoShikiTalents.TreeVariantPureNanaya =>
                "Нож Нанаи: все таланты формы «Чистый Наная» открыты. Наведите или нажмите на часть эмблемы для просмотра.",
            TohnoShikiTalents.TreeVariantSatsujinki =>
                "Сацудзинки: объединены «Истинный Тоно» и «Чистый Наная» (на F в стойке Нанаи — усиленные Мистические глаза вместо «Сэнсы»).",
            _ => preview
                ? "У Тоно нет обычных покупаемых талантов: ветка Очков (слева) и ветка Ножа (справа) открываются целиком при эволюции. Наведите или нажмите для просмотра."
                : "Очки слева — «Истинный Тоно», Нож справа — «Чистый Наная». При эволюции выбранная ветка открывается автоматически.",
        };

        static bool TryGetTohnoShikiTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                TohnoShikiTalents.DeathFissure => "Разлом Смерти (D)",
                TohnoShikiTalents.MysticEyesMastery => "Глаза без оков (F)",
                TohnoShikiTalents.NanayaFollowUps => "Приёмы продолжения (E2 и Q2)",
                TohnoShikiTalents.NanayaSensa => "Сэнса · Цепь рикошетов (F)",
                TohnoShikiTalents.TrueTohnoForm => "Истинный Тоно",
                TohnoShikiTalents.PureNanayaForm => "Чистый Наная",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetTohnoShikiDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                TohnoShikiTalents.DeathFissure => BuildTohnoDeathFissureDesc(),
                TohnoShikiTalents.MysticEyesMastery => BuildTohnoMysticEyesMasteryDesc(),
                TohnoShikiTalents.NanayaFollowUps => BuildNanayaFollowUpsDesc(),
                TohnoShikiTalents.NanayaSensa => BuildNanayaSensaDesc(),
                TohnoShikiTalents.TrueTohnoForm => BuildTrueTohnoFormDesc(),
                TohnoShikiTalents.PureNanayaForm => BuildPureNanayaFormDesc(),
                _ => null,
            };
            return desc != null;
        }

        static string BuildTohnoDeathFissureDesc()
        {
            var f = SatsujinkiF.FromData();
            float voidSec = MathF.Max(0f, f.BanishDuration);
            string controlText = f.ImpactStunDuration > 0f
                ? $"оглушение при попадании {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.ImpactStunDuration, "0.##"))} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(voidSec, "0.#"))} пустоты + {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.DropDuration, "0.#"))} падения {DescriptionBlocks.Muted($"(разлом через {DescriptionBlocks.Sec(f.FissureDelay, "0.##")})")}"
                : $"{DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(voidSec, "0.#"))} пустоты + {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.DropDuration, "0.#"))} падения {DescriptionBlocks.Muted($"(разлом через {DescriptionBlocks.Sec(f.FissureDelay, "0.##")})")}" ;
            return DescriptionBlocks.Create()
                .AbilityIcon("D", "Hud/tohno_f2", "Сёмчхо · Пхальчжун")
                .Summary(f.ImpactStunDuration > 0f
                    ? "Открывает на D «Разлом Смерти» — прыжок с оглушением при приземлении, расколом земли, изгнанием врагов и сокрушительным сбросом рядом с Тоно."
                    : "Открывает на D «Разлом Смерти» — прыжок с расколом земли, изгнанием врагов в пустоту и сокрушительным сбросом рядом с Тоно.")
                .Stat("Урон падения", DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(f.SlamDamageMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Дальность и зона", $"прыжок {DescriptionBlocks.Val(DescriptionBlocks.Num(f.MaxRange, "0"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(f.FissureRadius, "0"))} {DescriptionBlocks.Muted($"· LVL {f.CombatLevel}")}")
                .Stat("Контроль", controlText)
                .TalentPoints("yellow", "ОСОБЕННОСТИ", "Hud/tohno_f2",
                    "В замахе, прыжке и пике Тоно защищён от способностей по площади.",
                    "Урон падения накладывает и раскрывает отложенный урон Истинного Тоно.")
                .ToString();
        }

        static string BuildTohnoMysticEyesMasteryDesc()
        {
            var eyes = TohnoShikiCombo.FromData();
            var q = TohnoShikiQ.FromData();
            float boostedAngle = Math.Clamp(eyes.ProjectileSliceAngle + eyes.TohnoDomSliceAngleBonus, 30f, 360f);
            int sliceLvl = Math.Max(eyes.ProjectileSliceMaxLevel, eyes.TrueTohnoSliceMaxLevel);
            string cdDiff = MathF.Abs(eyes.Cooldown - eyes.TrueTohnoToggleCooldown) > 0.05f
                ? $" {DescriptionBlocks.Muted($"(вместо {DescriptionBlocks.Sec(eyes.Cooldown, "0")})")}"
                : "";
            return DescriptionBlocks.Create()
                .AbilityIcon("F", "Hud/tohno_eyes", "Мистические глаза")
                .Summary("Усиливает Мистические глаза на F: ускоряет героя, снижает износ зрения, открывает обзор сквозь здания и повышает боевой уровень Q.")
                .Stat("Переключение F", $"надеть через {DescriptionBlocks.Val(DescriptionBlocks.Sec(eyes.RecastCooldown, "0.##"))} · снятие {DescriptionBlocks.Val(DescriptionBlocks.Sec(eyes.TrueTohnoToggleCooldown, "0.##"))}{cdDiff}")
                .Stat("Усиление глаз", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(eyes.TrueTohnoMoveSpeedPercent, "0")}%")} скорости {DescriptionBlocks.Muted("(без бонуса урона базовых глаз)")} · срез снарядов до {DescriptionBlocks.Guard($"LVL {sliceLvl}")} ({DescriptionBlocks.Num(boostedAngle, "0")}°)")
                .Stat("Износ обзора", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(eyes.TrueTohnoVisionDecayPerSecond, "0")}/с")} {DescriptionBlocks.Muted($"(вместо −{DescriptionBlocks.Num(eyes.VisionDecayPerSecond, "0")}/с)")} · восстановление {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(eyes.TrueTohnoRoundVisionRestore, "0")}")} за раунд")
                .TalentPoints("yellow", "УСИЛЕНИЯ СПОСОБНОСТЕЙ", "Hud/tohno_eyes",
                    $"Глаза дают {DescriptionBlocks.Guard("истинное зрение сквозь здания")} без экранных помех и поднимают Q до {DescriptionBlocks.Guard($"LVL {q.CombatLevel + 1}")}.")
                .ToString();
        }

        static string BuildTrueTohnoFormDesc()
        {
            var d = TohnoShikiD.FromData();
            var t = TrueTohnoT.FromData();
            var g = TrueTohnoCombo.FromData();
            int storePct = (int)MathF.Round(d.DeferredStorePct);
            int popPct = (int)MathF.Round(d.DeferredPopHitRatio * 100f);
            int tBurstPct = (int)MathF.Round(t.DeferredDetonatePercent);
            int execPct = (int)MathF.Round(g.ExecuteHpPercent);
            return DescriptionBlocks.Create()
                .AbilityIcon("D", "Hud/tohno_d", "Форма Тоно")
                .AbilityIcon("T", "Hud/true_tohno_t", "Рассечение линий")
                .AbilityIcon("G", "Hud/true_tohno_combo", "Смертельный выпад")
                .Summary($"Навсегда закрепляет стойку Тоно при перевесе {d.EvolutionStackDiff} очков или в {d.AutoEvolutionRound}-м раунде, наделяя умения отложенным уроном и открывая приёмы T и G.")
                .Stat("Отложенный урон", $"{DescriptionBlocks.Accent($"+{storePct}%")} от урона способностей · угасание через {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.DeferredDecayDelay, "0.#"))} ({DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.DeferredDecayPctPerSec, "0.#")}%/с")})")
                .Stat("Приём T", $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(t.ZigZagSlashCount * t.ZigZagDamageMult + t.FinisherDamageMult, "0.##")} × ЛОВ", isPure: false)} · взрывает {DescriptionBlocks.Accent($"{tBurstPct}%")} запаса · LVL {t.CombatLevel}")
                .Stat("Казнь G", $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(g.DamageAgiMult, "0.##")} × ЛОВ", isPure: true)} + весь запас · казнь ниже {DescriptionBlocks.Ctrl($"{execPct}%")} эфф. здоровья")
                .TalentPoints("red", "ИСТИННЫЙ ТОНО", "Hud/true_tohno_combo",
                    $"Отложенный урон нельзя развеять, и лечение цели его не снимает; удары R или при открытых глазах (F) добирают до {DescriptionBlocks.Val($"{popPct}%")} урона удара из запаса.",
                    $"T («Рассечение линий смерти»): рывок LVL {t.CombatLevel} ({DescriptionBlocks.Val(DescriptionBlocks.Num(t.DashDistance, "0"))}) с {t.ZigZagSlashCount} сквозными разрезами и финальным алым крестом, взрывающим {tBurstPct}% отложенного урона.",
                    $"G («Смертельный выпад»): направленный в цель приём без LVL (дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(g.CastRange, "0"))}, раз за раунд).",
                    "Автоматически открывает оба жёлтых таланта Очков — D («Разлом Смерти») и усиленные глаза на F.")
                .ToString();
        }

        static string BuildNanayaFollowUpsDesc()
        {
            var nq = NanayaQ.FromData();
            var nw = NanayaW.FromData();
            var q2 = NanayaQ2.FromData();
            var e2 = NanayaE2.FromData();
            float q2Total = q2.Hit1DamageMult + q2.Hit2DamageMult + q2.Hit3DamageMult;
            float e2Total = e2.Strike1DamageMult + e2.Strike2DamageMult + e2.Strike3DamageMult;
            return DescriptionBlocks.Create()
                .AbilityIcon("E", "Hud/nanaya_e2", "Тройной выпад (E2)")
                .AbilityIcon("Q", "Hud/nanaya_q2", "Восходящий удар (Q2)")
                .Summary("Открывает два приёма продолжения в форме «Чистый Наная»: после попадания Q доступна E2, а после попадания ножом W — Q2.")
                .Stat("Окна продолжений", $"Q → E2: {DescriptionBlocks.Val(DescriptionBlocks.Sec(nq.PostQWindowDuration, "0.#"))} · W → Q2: {DescriptionBlocks.Val(DescriptionBlocks.Sec(nw.PostWWindowDuration, "0.#"))}")
                .TalentPoints("yellow", "ПРИЁМЫ ПРОДОЛЖЕНИЯ", "Hud/nanaya_q2",
                    $"После пробития {DescriptionBlocks.Val("Q")} — {DescriptionBlocks.Accent("E2 («Тройной выпад»)")}: ближний перехват ({DescriptionBlocks.Val(DescriptionBlocks.Num(e2.CastRange, "0"))}, LVL {e2.CombatLevel}) на 3 удара ({DescriptionBlocks.Num(e2Total, "0.##")} × ЛОВ маг.) с оглушением {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.StrikeStunDuration, "0.##"))} / {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e2.Strike3StunDuration, "0.##"))} и отбрасыванием.",
                    $"После попадания ножом {DescriptionBlocks.Val("W")} — {DescriptionBlocks.Accent("Q2 («Восходящий удар»)")}: рывок ({DescriptionBlocks.Val(DescriptionBlocks.Num(q2.DashDistance, "0"))}, LVL {q2.CombatLevel}) с протаскиванием, подбрасыванием и ударом о землю ({DescriptionBlocks.Num(q2Total, "0.##")} × ЛОВ маг.).")
                .ToString();
        }

        static string BuildNanayaSensaDesc()
        {
            var f = NanayaF.FromData();
            float maxFinal = f.FinalDamageMult + f.MaxWallBounces * f.DamageBonusPerBounceMult;
            return DescriptionBlocks.Create()
                .AbilityIcon("F", "Hud/nanaya_f", "Сэнса · Цепь рикошетов")
                .Summary("Открывает на F «Сэнсу» (вместо Мистических глаз) — скрытный паркур по зданиям Фуюки и серию рикошетных разрезов.")
                .Stat("Крыши и стены", $"подъём {DescriptionBlocks.Val(DescriptionBlocks.Num(f.ClimbRange, "0"))} · до {DescriptionBlocks.Val(f.MaxVaults.ToString())} перепрыжек на F · до {DescriptionBlocks.Val(f.MaxWallBounces.ToString())} отскоков на Q")
                .Stat("Чистый урон", $"отскок {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(f.BaseDamageMult, "0.##")} × ЛОВ", isPure: true)} · финал {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(f.FinalDamageMult, "0.##")} → {DescriptionBlocks.Num(maxFinal, "0.##")} × ЛОВ", isPure: true)}")
                .TalentPoints("yellow", "НА ЗДАНИИ", "Hud/nanaya_f",
                    "Бессрочная невидимость на здании; можно метнуть нож R прямо с высоты.",
                    $"{DescriptionBlocks.Val("Q")} добавляет стены в маршрут ({DescriptionBlocks.Num(f.BounceRange, "0")}), {DescriptionBlocks.Val("W")} запускает пикирующую серию с нарастающим чистым уроном и оглушением {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.FinalStunDuration, "0.##"))} на финальном выпаде.")
                .ToString();
        }

        static string BuildPureNanayaFormDesc()
        {
            var d = TohnoShikiD.FromData();
            var g = PureNanayaCombo.FromData();
            int dashPct = (int)MathF.Round(d.PureNanayaDashSpeedPct);
            int missPct = (int)MathF.Round(g.MissingHpDamagePercent);
            return DescriptionBlocks.Create()
                .AbilityIcon("D", "Hud/tohno_d", "Форма Нанаи")
                .AbilityIcon("G", "Hud/pure_nanaya_combo", "Кёкся · Наная")
                .Summary($"Навсегда закрепляет стойку Нанаи при перевесе {d.EvolutionStackDiff} очков или в {d.AutoEvolutionRound}-м раунде (через пробуждение {DescriptionBlocks.Sec(TohnoShikiD.AwakeningTotalDuration, "0.#")}), ускоряет рывки и открывает контрстойку на G.")
                .Stat("Ускорение и W", $"{DescriptionBlocks.Guard($"+{dashPct}%")} к скорости рывков Q, прохода W, E, Q2 и F · проход {DescriptionBlocks.Val("W")} становится {DescriptionBlocks.Guard("LVL 2")}, а отскок и проход проходят сквозь здания")
                .Stat("Сброс за убийство", $"всегда сбрасывает {DescriptionBlocks.Val("Q")} · ночью сбрасывает {DescriptionBlocks.Guard("все умения, кроме G")}")
                .Stat("Контрстойка G", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(g.StanceDuration, "0.##"))} · порог {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(g.CounterMinDamage, "0")}")} за удар или {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(g.CounterAccumulatedDamage, "0")}")} суммарно")
                .TalentPoints("red", "ЧИСТЫЙ НАНАЯ", "Hud/pure_nanaya_combo",
                    $"G («Кёкся · Наная»): мгновенная контрстойка без LVL со свободой движений (раз за раунд при срабатывании). Гасит решающий удар и наносит {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(g.DamageAgiMult, "0.##")} × ЛОВ + {missPct}% недост. здоровья", isPure: true)}.",
                    "Автоматически открывает оба жёлтых таланта Ножа — продолжения (Q → E2, W → Q2) и F («Сэнса · Цепь рикошетов»).")
                .ToString();
        }
    }
}
