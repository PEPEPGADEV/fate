using Fbt.Core;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        static readonly AbilityVisual TohnoShikiQ = new AbilityVisual
        {
            Title = "Вспышка острова · Солнечный ветер",
            Clip = "attack",
            Rate = 1.75f,
            CastFadeIn = 0.03f,
            PlayOutRate = -1f,
            FinishShake = 1.2f,
            FinishShakeSeconds = 0.08f,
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
            Clip = "spell_two",
            Rate = 1.00f,
            CastFadeIn = 0.03f,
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
            DescribeWithUnit = (a, u) =>
            {
                bool nanaya = a is Core.TohnoShikiD d && d.NanayaStance;
                var b = DescriptionBlocks.Create()
                    .Summary("Мгновенно переключает набор способностей на Q, W, E и R между стилем Тоно Сики и стилем Нанаи Сики без прерывания действий.")
                    .Stat("Текущая стойка", DescriptionBlocks.Val(nanaya ? "Наная (Q, W, E)" : "Тоно (Q, W, E, R)"))
                    .Note("Перезарядки обеих стоек идут независимо друг от друга. В стойке Нанаи слот R скрыт.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaQ = new AbilityVisual
        {
            Title = "Сёмчхо · Чхирья",
            Clip = "spell_four",
            Rate = 1.60f,
            CastFadeIn = 0.03f,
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
                    .Note("Во время отскока назад неуязвим к способностям по площади.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual NanayaE = new AbilityVisual
        {
            Title = "Сёмчхо · Пхальчжомчхун",
            Clip = "spell_three",
            Rate = 1.90f,
            CastFadeIn = 0.03f,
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
    }
}
