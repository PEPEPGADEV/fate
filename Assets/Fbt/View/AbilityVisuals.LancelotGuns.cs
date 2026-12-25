using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    // Lancelot T (the guns) and F (the fog).
    public sealed partial class AbilityVisual
    {
        internal static AbilityVisual ResolveLancelotGun(Ability ability) => ability switch
        {
            Core.LancelotArmory _ => LancelotArmoryVis,
            Core.LancelotBurst _ => LancelotBurstVis,
            Core.LancelotSlideFire _ => LancelotSlideFireVis,
            Core.LancelotMagazine _ => LancelotMagazineVis,
            Core.LancelotPierceShot _ => LancelotPierceVis,
            Core.LancelotRecoil _ => LancelotRecoilVis,
            Core.LancelotGatling _ => LancelotGatlingVis,
            Core.LancelotFog _ => LancelotFogVis,
            _ => null,
        };

        static readonly AbilityVisual LancelotArmoryVis = LancelotStream("armory", "Чёрный арсенал", DescribeLancelotArmory);
        static readonly AbilityVisual LancelotBurstVis = LancelotStream("burst", "Автомат · Очередь", DescribeLancelotBurst);
        static readonly AbilityVisual LancelotSlideFireVis = LancelotStream("slidefire", "Автомат · Скольжение с огнём", DescribeLancelotSlideFire);
        static readonly AbilityVisual LancelotMagazineVis = LancelotStream("magazine", "Автомат · Весь магазин", DescribeLancelotMagazine);
        static readonly AbilityVisual LancelotPierceVis = LancelotRifleShot();
        static readonly AbilityVisual LancelotRecoilVis = LancelotVis("recoil", "Винтовка · Выстрел в упор", DescribeLancelotRecoil);
        static readonly AbilityVisual LancelotGatlingVis = LancelotStream("gatling", "Гатлинг", DescribeLancelotGatling, heavy: true);
        static readonly AbilityVisual LancelotFogVis = LancelotVis("fog", "Ради чьей-то славы", DescribeLancelotFog);
        static readonly AbilityVisual LancelotRRifleVis = LancelotRifleThrow();

        static AbilityVisual LancelotStream(string icon, string title, System.Func<Ability, Unit, string> describe, bool heavy = false)
        {
            var visual = LancelotVis(icon, title, describe);
            visual.ProjectileHeight = (heavy ? LancelotLoadoutView.HipHeight : LancelotLoadoutView.AimHeight) / WorldScale.MetersPerUnit;
            visual.DrawOwnedProjectile = (views, source, position, rotation, elapsed) =>
            {
                if (views.GetLoadoutView(source?.Id ?? -1) is LancelotLoadoutView view) view.FlyStream(views, position, rotation, elapsed, heavy);
            };
            return visual;
        }

        static AbilityVisual LancelotRifleShot()
        {
            var visual = LancelotShot("pierce", "Винтовка · Выстрел насквозь", DescribeLancelotPierce, bullet: true);
            visual.ProjectileHeight = LancelotLoadoutView.AimHeight / WorldScale.MetersPerUnit;
            return visual;
        }

        static AbilityVisual LancelotRifleThrow()
        {
            var visual = LancelotVis("r", "Отдать оружие", DescribeLancelotR);
            visual.ProjectileHeight = 110f;
            visual.DrawOwnedProjectile = (views, source, position, rotation, elapsed) =>
            {
                LancelotGunHold.DrawThrown(LancelotWeapon.Rifle, position, rotation, elapsed);
                if (views.GetLoadoutView(source?.Id ?? -1) is LancelotLoadoutView view) view.TrailThrown(views, position, elapsed);
            };
            return visual;
        }

        static string DescribeLancelotArmory(Ability a, Unit u)
        {
            if (!(a is LancelotArmory s)) return null;
            var d = LancelotD.Of(u) ?? LancelotD.FromData();
            var text = DescriptionBlocks.Create()
                .Summary("Достаёт огнестрельное оружие: один раз автомат, следующий раз винтовку. Q, E и R меняются на умения этого оружия, каждое можно применить один раз.")
                .Stat("Сейчас достанет", DescriptionBlocks.Val(s.Next == LancelotWeapon.Automatic ? "автомат" : "винтовку"))
                .Stat("Время в руках", LancelotTime(d.WeaponDurationFor(u)))
                .Section("АВТОМАТ", "Hud/lancelot_burst",
                    "Q: очередь на ходу, сама наводится на врага.",
                    "E: скольжение к курсору со стрельбой.",
                    "R: весь магазин одной быстрой очередью перед собой.",
                    $"Обычная атака становится выстрелом: {DescriptionBlocks.Damage((u?.Agility ?? 0f) * s.ShotAgility, $"{DescriptionBlocks.Num(s.ShotAgility)} × ЛОВ", isPure: false)}, дальность {LancelotValue(s.ShotRange)}.")
                .Section("ВИНТОВКА", "Hud/lancelot_pierce",
                    "Q: один сильный выстрел сквозь врагов после прицеливания.",
                    "E: выстрел в упор, отдача уносит Ланселота назад.",
                    "R: бросок винтовки, которая взрывается.");
            if (s.Gatling != null)
                text.Recast("ПОВТОРНОЕ НАЖАТИЕ T · ГАТЛИНГ", $"Превращает оружие в гатлинг. Он стреляет по {LancelotTime(s.Gatling.ShotsPerButton * s.Gatling.ShotGap)} за каждое неиспользованное умение оружия (Q, E, R), потом оружие рассыпается.", "Hud/lancelot_gatling");
            return text.Note("Уличный предмет из рук пропадает. Украденное оружие повисает за спиной, а если место там занято, тоже пропадает.").ToString();
        }

        static string LancelotStreamDamage(Unit u, float bullet, int shots) =>
            $"{LancelotDamage(u, bullet * shots)} {DescriptionBlocks.Muted($"если попали все пули, {shots} × {DescriptionBlocks.Num(bullet)} × СИЛ")}";

        static string DescribeLancelotBurst(Ability a, Unit u)
        {
            if (!(a is LancelotBurst s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Стреляет очередью на ходу и сам наводится на ближайшего видимого врага. Если рядом никого нет, стреляет к курсору.")
                .Stat("Урон", LancelotStreamDamage(u, s.DamageMultiplier, s.ShotsFor(u)))
                .Stat("Стрельба", $"дальность {LancelotValue(s.Distance)} · длится {LancelotTime(s.ShotsFor(u) * s.ShotGap)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotSlideFire(Ability a, Unit u)
        {
            if (!(a is LancelotSlideFire s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Скользит к курсору и на ходу сам стреляет в ближайшего видимого врага.")
                .Stat("Урон", LancelotStreamDamage(u, s.DamageMultiplier, s.Shots))
                .Stat("Скольжение", $"дальность до {LancelotValue(s.Distance)}")
                .Stat("Стрельба", $"дальность {LancelotValue(s.ShotDistance)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotMagazine(Ability a, Unit u)
        {
            if (!(a is LancelotMagazine s)) return null;
            var r = LancelotR.Of(u);
            float total = r?.MultiplierFor(u) ?? s.DamageMultiplier;
            var text = DescriptionBlocks.Create()
                .Summary("Быстро выпускает весь магазин прямо перед собой. Направление выбирается при нажатии и больше не меняется. После этого автомат рассыпается.")
                .Stat("Урон", $"{LancelotDamage(u, total)} {DescriptionBlocks.Muted($"если во врага попало не меньше {s.FullHits} пуль из {s.Shots}")}");
            if (r != null) text.Stat("За Q и E", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(r.UsedButtonBonus)} × СИЛ")} за каждое, если оно уже использовано");
            return text
                .Stat("Стрельба", $"дальность {LancelotValue(s.Distance)} · длится {LancelotTime(s.Shots * s.ShotGap)}")
                .ToString();
        }

        static string DescribeLancelotPierce(Ability a, Unit u)
        {
            if (!(a is LancelotPierceShot s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Прицеливается и стреляет сквозь всех врагов на линии. Прицел медленно идёт за курсором, а враги видят красный луч.")
                .Stat("Урон", LancelotDamage(u, s.MultiplierFor(u)))
                .Stat("Выстрел", $"дальность {LancelotValue(s.Distance)}, стены останавливают пулю")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotRecoil(Ability a, Unit u)
        {
            if (!(a is LancelotRecoil s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Стреляет в упор и отбрасывает врагов перед собой, а отдача уносит самого Ланселота назад.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Область", LancelotReach(s.Reach, s.Angle))
                .Stat("Контроль", LancelotPush(s.Knockback))
                .Stat("Отскок назад", $"на {LancelotValue(s.Distance)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotGatling(Ability a, Unit u)
        {
            if (!(a is LancelotGatling s)) return null;
            int shots = u != null ? s.ShotsFor(u) : s.ShotsPerButton * 3;
            return DescriptionBlocks.Create()
                .Summary("Превращает автомат или винтовку в гатлинг. Ланселот стоит на месте и стреляет, прицел медленно идёт за курсором. После стрельбы оружие рассыпается.")
                .Stat("Урон", LancelotStreamDamage(u, s.DamageMultiplier, shots))
                .Stat("Стрельба", $"дальность {LancelotValue(s.Distance)} · длится {LancelotTime(shots * s.ShotGap)}")
                .Stat("Длительность", $"по {LancelotTime(s.ShotsPerButton * s.ShotGap)} за каждое неиспользованное умение оружия: Q, E и R")
                .Recast("ПОВТОРНОЕ НАЖАТИЕ T", "Прекращает стрельбу раньше. Оружие всё равно рассыпается.")
                .Note("Если все умения оружия уже использованы, гатлинг не включится.")
                .ToString();
        }

        static string DescribeLancelotFog(Ability a, Unit u)
        {
            if (!(a is LancelotFog s)) return null;
            return DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Активно:")} Ланселот становится невидимым, а в сторону курсора идёт его туманный двойник. Двойник не дерётся, он только обманывает врагов.")
                .Summary($"{DescriptionBlocks.Guard("Пассивно:")} враги не видят, сколько у Ланселота здоровья, пока не подойдут вплотную. С начала раунда они не видят и саму полоску здоровья и не могут выбрать его целью, пока он не нанесёт или не получит урон.")
                .Stat("Невидимость", $"{LancelotTime(s.InvisibleDurationFor(u))} {DescriptionBlocks.Muted("(спадает раньше, если атаковать или применить умение)")}")
                .Stat("Двойник", $"исчезает через {LancelotTime(s.DoubleDuration)} или от первого попадания · идёт со скоростью Ланселота")
                .Stat("Здоровье видно", $"врагам ближе {LancelotValue(s.ReadRadius)}")
                .Note("Во время «Безумия» (G) не работает ни активная, ни пассивная часть.")
                .ToString();
        }
    }
}
