using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    // G, Madness, and the buttons of its form.
    public sealed partial class AbilityVisual
    {
        static readonly AbilityVisual LancelotMadnessVis = LancelotVis("madness", "Безумие", DescribeLancelotMadness);
        static readonly AbilityVisual LancelotOnslaughtVis = LancelotVis("onslaught", "Безумие · Натиск", DescribeLancelotOnslaught);
        static readonly AbilityVisual LancelotCleaveVis = LancelotVis("cleave", "Безумие · Разрубить приём", DescribeLancelotCleave);
        static readonly AbilityVisual LancelotPursuitVis = LancelotVis("pursuit", "Безумие · Погоня", DescribeLancelotPursuit);
        static readonly AbilityVisual LancelotBreakVis = LancelotVis("break", "Безумие · Сломать защиту", DescribeLancelotBreak);
        static readonly AbilityVisual LancelotShackleVis = LancelotShackled();
        static readonly AbilityVisual LancelotOverloadVis = LancelotVis("overload", "Безумие · Перегрузка", DescribeLancelotOverload);

        static AbilityVisual ResolveLancelotMadness(Ability ability) => ability switch
        {
            Core.LancelotMadness _ => LancelotMadnessVis,
            Core.LancelotOnslaught _ => LancelotOnslaughtVis,
            Core.LancelotCleave _ => LancelotCleaveVis,
            Core.LancelotPursuit _ => LancelotPursuitVis,
            Core.LancelotBreak _ => LancelotBreakVis,
            Core.LancelotShackle _ => LancelotShackleVis,
            Core.LancelotOverload _ => LancelotOverloadVis,
            _ => null,
        };

        static AbilityVisual LancelotShackled()
        {
            var visual = LancelotVis("shackle", "Безумие · Не уйдёшь", DescribeLancelotShackle);
            visual.ProjectileHeight = 125f;
            visual.DrawOwnedProjectile = (views, source, position, rotation, elapsed) =>
            {
                if (views.GetLoadoutView(source?.Id ?? -1) is LancelotLoadoutView view) view.FlyCables(position);
            };
            return visual;
        }

        static string DescribeLancelotMadness(Ability a, Unit u)
        {
            if (!(a is LancelotMadness s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Ланселот достаёт Арондайт. На несколько секунд он становится намного сильнее: Q, W, E, R, D и G меняются, T и F не работают. Попадания продлевают форму, промахи сокращают её.")
                .Stat("Форма", $"{DescriptionBlocks.Sec(s.Duration)}, не дольше {DescriptionBlocks.Sec(s.MaxDuration)}")
                .Stat("Попадание", $"+{DescriptionBlocks.Sec(s.HitGain)}")
                .Stat("Промах", $"−{DescriptionBlocks.Sec(s.MissLoss)}")
                .Stat("Прибавки", $"СИЛ +{LancelotValue(s.Strength)} · ЛОВ +{LancelotValue(s.Agility)} · скорость +{LancelotValue(s.MoveSpeed)} · сопротивление магии +{LancelotValue(s.MagicResistance)}%")
                .Stat("Выгорание", $"теряет {LancelotValue(s.HealthBurn)}% максимального здоровья в секунду, но не умирает от этого")
                .Note("Взятое и украденное оружие пропадает, воровать до конца формы нельзя. Повторное нажатие G заканчивает форму одним огромным ударом.")
                .ToString();
        }

        static string DescribeLancelotOnslaught(Ability a, Unit u)
        {
            if (!(a is LancelotOnslaught s)) return null;
            return DescriptionBlocks.Create()
                .Summary("До трёх ударов Арондайтом подряд. Следующий открывается, только если предыдущий попал. Третий, двуручный, отбрасывает.")
                .Stat("Первые два", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Третий", $"{LancelotDamage(u, s.LastMultiplier)} · {DescriptionBlocks.Ctrl("отбрасывание")} на {LancelotValue(s.LastKnockback)}")
                .Stat("Область", $"дальность {LancelotValue(s.Reach)} · дуга {LancelotValue(s.Angle)}° · шаг вперёд {LancelotValue(s.StepDistance)}")
                .Stat("Время на следующий", DescriptionBlocks.Sec(s.Window))
                .ToString();
        }

        static string DescribeLancelotCleave(Ability a, Unit u)
        {
            if (!(a is LancelotCleave s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Встречает умение врага мечом, разрубает его и сразу оказывается рядом с врагом. Разрубленное умение больше не проходит спереди до конца формы.")
                .Stat("Стойка", $"{DescriptionBlocks.Sec(s.StanceDuration)} · дуга {LancelotValue(s.StanceAngle)}° · {DescriptionBlocks.Guard($"LVL {Simulation.BoostDefenseLevel(u, s.CombatLevel)}")}")
                .Stat("Рывок к врагу", $"дальность {LancelotValue(s.LeapRange)} · {LancelotDamage(u, s.DamageMultiplier)}")
                .Stat("Контроль", $"{DescriptionBlocks.Ctrl("оглушение")} на {DescriptionBlocks.Sec(s.StunDuration)}")
                .Stat("Перезарядка после успеха", DescriptionBlocks.Sec(s.SuccessCooldown))
                .Note("G врага можно остановить, если хватает LVL, но запомнить нельзя. Обычные атаки стойка не останавливает. Пустая стойка считается промахом.")
                .ToString();
        }

        static string DescribeLancelotPursuit(Ability a, Unit u)
        {
            if (!(a is LancelotPursuit s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Рывок сквозь врагов с разрезом. Если попал, можно сразу сделать ещё один, до трёх подряд.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} {DescriptionBlocks.Muted("за каждый рывок")}")
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Время на следующий", DescriptionBlocks.Sec(s.Window))
                .ToString();
        }

        static string DescribeLancelotBreak(Ability a, Unit u)
        {
            if (!(a is LancelotBreak s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Клинок в клинок: пробивает стойку врага и гонит его перед собой. Об стену враг получает дополнительный урон.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Если сломал стойку", $"+{LancelotDamage(u, s.BrokenMultiplier)}")
                .Stat("Об стену", $"{LancelotDamage(u, s.WallMultiplier)} · {DescriptionBlocks.Ctrl("оглушение")} на {DescriptionBlocks.Sec(s.WallStun)}")
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Note("Стойка ломается при любом LVL. Оберег защиты так не сломать.")
                .ToString();
        }

        static string DescribeLancelotShackle(Ability a, Unit u)
        {
            if (!(a is LancelotShackle s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Тросы доспеха цепляют первого врага, подтягивают его и не дают далеко уйти.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Бросок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Тросы", $"держат {DescriptionBlocks.Sec(s.HoldDuration)} · враг не уйдёт дальше {LancelotValue(s.Leash)}")
                .Stat("Рывок", $"если Ланселот сам отходит на {LancelotValue(s.YankDistance)}, врага резко дёргает к нему, и так каждый раз")
                .Note("Можно развеять.")
                .ToString();
        }

        static string DescribeLancelotOverload(Ability a, Unit u)
        {
            if (!(a is LancelotOverload s)) return null;
            float now = LancelotMadness.FormOf(u) != null ? s.MultiplierFor(u) : s.DamageMultiplier;
            return DescriptionBlocks.Create()
                .Summary("Вкладывает всё оставшееся время формы в один огромный удар. Форма на этом заканчивается.")
                .Stat("Урон", LancelotDamage(u, now))
                .Stat("За каждую секунду формы", $"+{LancelotDamage(u, s.SecondMultiplier)}")
                .Stat("Область", $"дальность {LancelotValue(s.Reach)} · дуга {LancelotValue(s.Angle)}°")
                .Stat("Контроль", $"{DescriptionBlocks.Ctrl("оглушение")} на {DescriptionBlocks.Sec(s.StunDuration)} · отбрасывание на {LancelotValue(s.Knockback)}")
                .Note("Пока он замахивается, время формы не идёт и здоровье не горит.")
                .ToString();
        }
    }
}