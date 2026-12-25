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
            var text = DescriptionBlocks.Create()
                .Summary("Достаёт огнестрельное оружие: по очереди автомат и винтовку. У каждого свои Q, E и R, они работают по одному разу. Повторное нажатие T превращает его в гатлинг.")
                .Stat("Сейчас достанет", DescriptionBlocks.Val(s.Next == LancelotWeapon.Automatic ? "автомат" : "винтовку"))
                .Stat("Автомат", "очередь на ходу, скольжение с огнём, весь магазин одной очередью")
                .Stat("Винтовка", "выстрел насквозь, выстрел в упор с отскоком назад, бросок со взрывом")
                .Stat("Обычная атака", $"с автоматом стреляет: {DescriptionBlocks.Damage((u?.Agility ?? 0f) * s.ShotAgility, $"{DescriptionBlocks.Num(s.ShotAgility)} × ЛОВ", isPure: false)} · дальность {LancelotValue(s.ShotRange)}");
            if (s.Gatling != null)
                text.Stat("Гатлинг", $"сжигает целые кнопки оружия, за каждую {DescriptionBlocks.Sec(s.Gatling.ShotsPerButton * s.Gatling.ShotGap)} огня");
            var d = LancelotD.Of(u) ?? LancelotD.FromData();
            return text.Note($"Живёт в руках {DescriptionBlocks.Sec(d.WeaponDurationFor(u))}. Уличный предмет из рук пропадает, украденное оружие уходит за спину, если там свободно.").ToString();
        }

        static string LancelotStreamDamage(Unit u, float bullet, int shots) =>
            $"{LancelotDamage(u, bullet)} {DescriptionBlocks.Muted("за пулю")} · пуль {LancelotValue(shots)}, вместе {LancelotDamage(u, bullet * shots)}";

        static string DescribeLancelotBurst(Ability a, Unit u)
        {
            if (!(a is LancelotBurst s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Очередь на ходу. Сама наводится на ближайшего видимого врага в радиусе стрельбы. Если рядом никого нет, стреляет к курсору.")
                .Stat("Урон", LancelotStreamDamage(u, s.DamageMultiplier, s.ShotsFor(u)))
                .Stat("Стрельба", $"дальность {LancelotValue(s.Distance)} · длится {DescriptionBlocks.Sec(s.ShotsFor(u) * s.ShotGap)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotSlideFire(Ability a, Unit u)
        {
            if (!(a is LancelotSlideFire s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Скользит к курсору и на ходу стреляет в ближайшего видимого врага.")
                .Stat("Урон", LancelotStreamDamage(u, s.DamageMultiplier, s.Shots))
                .Stat("Скольжение", $"до {LancelotValue(s.Distance)} · дальность выстрелов {LancelotValue(s.ShotDistance)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotMagazine(Ability a, Unit u)
        {
            if (!(a is LancelotMagazine s)) return null;
            float total = LancelotR.Of(u)?.MultiplierFor(u) ?? s.DamageMultiplier;
            return DescriptionBlocks.Create()
                .Summary("Быстро выпускает весь магазин прямо перед собой. Направление выбирается при нажатии и больше не меняется. Чем больше кнопок автомата уже нажато, тем сильнее очередь. Пустой автомат рассыпается.")
                .Stat("Урон", $"{LancelotDamage(u, total)} {DescriptionBlocks.Muted($"если попали {s.FullHits} пуль из {s.Shots}, остальные ничего не добавляют")}")
                .Stat("Очередь", $"дальность {LancelotValue(s.Distance)} · длится {DescriptionBlocks.Sec(s.Shots * s.ShotGap)}")
                .ToString();
        }

        static string DescribeLancelotPierce(Ability a, Unit u)
        {
            if (!(a is LancelotPierceShot s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Прицеливается и стреляет сквозь всех врагов на линии. Пока он целится, прицел медленно идёт за курсором, а врагам виден красный луч.")
                .Stat("Урон", LancelotDamage(u, s.MultiplierFor(u)))
                .Stat("Выстрел", $"дальность {LancelotValue(s.Distance)} · прицеливание {DescriptionBlocks.Sec(s.CastTime)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotRecoil(Ability a, Unit u)
        {
            if (!(a is LancelotRecoil s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Стреляет в упор, и отдача уносит его назад.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Область", $"дальность {LancelotValue(s.Reach)} · дуга {LancelotValue(s.Angle)}°")
                .Stat("Отбрасывание", $"на {LancelotValue(s.Knockback)}")
                .Stat("Отскок назад", $"на {LancelotValue(s.Distance)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotGatling(Ability a, Unit u)
        {
            if (!(a is LancelotGatling s)) return null;
            int shots = u != null ? s.ShotsFor(u) : s.ShotsPerButton * 3;
            return DescriptionBlocks.Create()
                .Summary("Оружие в руках превращается в гатлинг. Ланселот стоит на месте и поливает огнём, прицел медленно идёт за курсором. После этого оружие рассыпается.")
                .Stat("Урон", LancelotStreamDamage(u, s.DamageMultiplier, shots))
                .Stat("Огонь", $"{DescriptionBlocks.Sec(s.ShotsPerButton * s.ShotGap)} за каждую целую кнопку · сейчас {DescriptionBlocks.Sec(shots * s.ShotGap)}")
                .Stat("Дальность", LancelotValue(s.Distance))
                .Note("Повторное нажатие T прекращает огонь раньше. Без целых кнопок не работает.")
                .ToString();
        }

        static string DescribeLancelotFog(Ability a, Unit u)
        {
            if (!(a is LancelotFog s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Активно: вперёд к курсору идёт туманный двойник, а сам Ланселот становится невидимым. Первое же попадание рассеивает двойника.")
                .Summary("Пассивно: враги не видят, сколько у Ланселота здоровья, пока не подойдут вплотную. В начале раунда они не видят даже полоску и не могут выбрать его целью, пока Ланселот сам не нанесёт или не получит урон.")
                .Stat("Невидимость", DescriptionBlocks.Sec(s.InvisibleDurationFor(u)))
                .Stat("Двойник", $"живёт {DescriptionBlocks.Sec(s.DoubleDuration)} · идёт со скоростью Ланселота, не дальше {LancelotValue(s.DoubleDistance)}")
                .Stat("Здоровье видно", $"ближе {LancelotValue(s.ReadRadius)}")
                .Note("Невидимость спадает, если атаковать или применить умение. В Безумии туман сгорает: не работают ни двойник, ни пассивная часть.")
                .ToString();
        }
    }
}