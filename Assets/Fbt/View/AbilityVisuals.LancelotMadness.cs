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
                .Summary("Достаёт Арондайт и на несколько секунд становится намного сильнее. Q, W, E, R и D меняются на умения Арондайта, T и F не работают.")
                .Stat("Длительность", $"{LancelotTime(s.Duration)} · с попаданиями до {LancelotTime(s.MaxDuration)}")
                .Stat("Попал по герою", $"форма дольше на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(s.HitGain))}")
                .Stat("Промахнулся", $"форма короче на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.MissLoss))} {DescriptionBlocks.Muted("(никого из героев не задел или удар заблокирован)")}")
                .Stat("Характеристики", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(s.Strength, "0")}")} к Силе · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(s.Agility, "0")}")} к Ловкости · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(s.MoveSpeed, "0")}")} к скорости передвижения · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(s.MagicResistance, "0")}%")} маг. защиты")
                .Stat("Цена", $"каждую секунду сгорает {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(s.HealthBurn, "0.#")}%")} максимального здоровья, но умереть от этого нельзя")
                .Section("УМЕНИЯ АРОНДАЙТА", "Hud/lancelot_onslaught",
                    "Q: до трёх ударов подряд, последний отбрасывает.",
                    "W: стойка, которая останавливает умение врага и переносит Ланселота к нему.",
                    "E: до трёх рывков сквозь врагов.",
                    "R: рывок, который ломает защиту врага и толкает его к стене.",
                    "D: тросы, которые не дают врагу убежать.")
                .Recast("ПОВТОРНОЕ НАЖАТИЕ G · ПЕРЕГРУЗКА", "Заканчивает форму одним огромным ударом. Чем больше времени формы осталось, тем он сильнее.", "Hud/lancelot_overload")
                .Note("Оружие в руках и за спиной пропадает. Пока форма длится, брать и красть новое нельзя.")
                .ToString();
        }

        static string DescribeLancelotOnslaught(Ability a, Unit u)
        {
            if (!(a is LancelotOnslaught s)) return null;
            return DescriptionBlocks.Create()
                .Summary($"До трёх ударов Арондайтом с шагом вперёд. Следующий удар открывается на {LancelotTime(s.Window)}, только если предыдущий попал по вражескому герою. Последний отбрасывает.")
                .Stat("Суммарный урон", LancelotDamage(u, s.DamageMultiplier * 2f + s.LastMultiplier))
                .Stat("Первые два", $"по {LancelotDamage(u, s.DamageMultiplier)}")
                .Stat("Третий", $"{LancelotDamage(u, s.LastMultiplier)} · {LancelotPush(s.LastKnockback)}")
                .Stat("Область", $"{LancelotReach(s.Reach, s.Angle)} · шаг {LancelotValue(s.StepDistance)}")
                .Note("Перезарядка начинается после промаха, после третьего удара или если вовремя не нажать Q.")
                .ToString();
        }

        static string DescribeLancelotCleave(Ability a, Unit u)
        {
            if (!(a is LancelotCleave s)) return null;
            int level = Simulation.BoostDefenseLevel(u, s.CombatLevel);
            return DescriptionBlocks.Create()
                .Summary("Встаёт в стойку с мечом. Если в неё попало умение врага, Ланселот разрубает его и сразу бросается к этому врагу. До конца формы это умение больше не может попасть в Ланселота спереди.")
                .Stat("Стойка", $"{LancelotTime(s.StanceDuration)} · дуга {LancelotDegrees(s.StanceAngle)} · {DescriptionBlocks.Guard($"LVL {level}")} {DescriptionBlocks.Muted($"(умения выше LVL {level} её пробивают)")}")
                .Stat("Рывок к врагу", $"{LancelotDamage(u, s.DamageMultiplier)} · {LancelotStun(s.StunDuration)} · дальность {LancelotValue(s.LeapRange)}")
                .Stat("Успех", $"перезарядка всего {DescriptionBlocks.Guard(DescriptionBlocks.Sec(s.SuccessCooldown))}")
                .Note("Если в стойку ничего не попало, это считается промахом и сокращает форму. Обычные атаки стойка не останавливает. Комбо G врага остановить можно, если хватает LVL, но защиты от него до конца формы не будет.")
                .ToString();
        }

        static string DescribeLancelotPursuit(Ability a, Unit u)
        {
            if (!(a is LancelotPursuit s)) return null;
            return DescriptionBlocks.Create()
                .Summary($"До трёх рывков, каждый разрезает врагов на пути. Следующий рывок открывается на {LancelotTime(s.Window)}, только если предыдущий попал по вражескому герою.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} за каждый рывок")
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Note("Перезарядка начинается после промаха, после третьего рывка или если вовремя не нажать E.")
                .ToString();
        }

        static string DescribeLancelotBreak(Ability a, Unit u)
        {
            if (!(a is LancelotBreak s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Рывок вперёд, который ломает защитную стойку врага и толкает его перед Ланселотом до конца пути. Удар об стену наносит дополнительный урон и оглушает.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Сломал стойку", $"ещё {LancelotDamage(u, s.BrokenMultiplier)}")
                .Stat("Об стену", $"ещё {LancelotDamage(u, s.WallMultiplier)} · {LancelotStun(s.WallStun)}")
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Note("Ломает стойку любого LVL. Предмет «Оберег защиты» не ломает.")
                .ToString();
        }

        static string DescribeLancelotShackle(Ability a, Unit u)
        {
            if (!(a is LancelotShackle s)) return null;
            return DescriptionBlocks.Create()
                .Summary($"Тросы доспеха цепляют первого врага, подтягивают его и не дают отойти от Ланселота дальше чем на {LancelotValue(s.Leash)}.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Бросок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Тросы держат", DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.HoldDuration)))
                .Stat("Рывок тросов", $"если Ланселот сам отойдёт от врага на {LancelotValue(s.YankDistance)}, тросы дёрнут врага к нему. Так можно делать несколько раз")
                .Note("Враг может развеять тросы.")
                .ToString();
        }

        static string DescribeLancelotOverload(Ability a, Unit u)
        {
            if (!(a is LancelotOverload s)) return null;
            float now = LancelotMadness.FormOf(u) != null ? s.MultiplierFor(u) : s.DamageMultiplier;
            return DescriptionBlocks.Create()
                .Summary("Вкладывает всё оставшееся время формы в один огромный удар перед собой. После удара «Безумие» заканчивается.")
                .Stat("Урон сейчас", LancelotDamage(u, now))
                .Stat("За секунду формы", $"ещё {LancelotDamage(u, s.SecondMultiplier)} за каждую оставшуюся")
                .Stat("Область", LancelotReach(s.Reach, s.Angle))
                .Stat("Контроль", $"{LancelotStun(s.StunDuration)} · {LancelotPush(s.Knockback)}")
                .Note("Во время замаха время формы не идёт и здоровье не сгорает.")
                .ToString();
        }
    }
}
