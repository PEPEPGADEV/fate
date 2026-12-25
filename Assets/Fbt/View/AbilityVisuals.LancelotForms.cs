using Fbt.Core;

namespace Fbt.View
{
    // Descriptions of the buttons that change with the thing in hand: Q, W, E, R, D and their forms.
    public sealed partial class AbilityVisual
    {
        static string LancelotSlow(float percent, float seconds) => $"{DescriptionBlocks.Ctrl("замедление")} на {LancelotValue(percent)}% на {DescriptionBlocks.Sec(seconds)}";

        static string LancelotHero(string loadout) => HeroVisual.For(loadout)?.Name;

        static string DescribeLancelotQ(Ability a, Unit u)
        {
            if (!(a is LancelotQ q)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("С пустыми руками выбрасывает вперёд тросы: они хватают первого врага, подтягивают к Ланселоту и вбивают в землю. С оружием в руках Q становится ударом этого оружия.")
                .Stat("Захват", $"{LancelotDamage(u, q.DamageMultiplier)} · дальность {LancelotValue(q.DistanceFor(u))}")
                .Stat("Удар об землю", $"{LancelotDamage(u, q.SlamMultiplier)} всем в радиусе {LancelotValue(q.SlamRadius)}")
                .Note("Если прервать Ланселота, удара об землю не будет.");
            if (LancelotTalents.Has(u, LancelotTalents.HurlPrey))
                text.Talent("yellow", "Швырнуть добычу", $"{DescriptionBlocks.Sec(LancelotTalents.PreyDuration)} после удара E без оружия Q само хватает сбитого врага и швыряет его к курсору, до {LancelotValue(LancelotTalents.PreyThrowDistance)}.");
            return LancelotBeastNote(text, u, "E").ToString();
        }

        static DescriptionBlocks.Builder LancelotBeastNote(DescriptionBlocks.Builder text, Unit u, string other) => LancelotTalents.Has(u, LancelotTalents.BlackBeast)
            ? text.Talent("red", "Чёрный зверь", $"Попадание по вражескому герою: {other} без оружия сразу готово. Осталось сбросов: {LancelotValue(LancelotTalents.BeastMaxResets - (LancelotD.Of(u)?.BeastResets ?? 0))} из {LancelotTalents.BeastMaxResets}, новое оружие возвращает их.") : text;

        static string DescribeLancelotE(Ability a, Unit u)
        {
            if (!(a is LancelotE e)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("С пустыми руками бежит на тросах, как зверь, в сторону курсора, всегда на полную дальность. Первого врага на пути валит, тащит и вбивает в землю. С оружием в руках E становится движением этого оружия.")
                .Stat("Рывок", $"{LancelotDamage(u, e.DamageMultiplier)} · дальность {LancelotValue(e.DistanceFor(u))}")
                .Stat("Удар об землю", $"{LancelotDamage(u, e.SlamMultiplier)} · {DescriptionBlocks.Ctrl("оглушение")} {DescriptionBlocks.Sec(e.StunDurationFor(u))}")
                .Note($"Кого нельзя тащить, тот сразу получает весь урон. Если прервать Ланселота, удара об землю не будет. После любого E другое E доступно не раньше, чем через {DescriptionBlocks.Sec((LancelotD.Of(u) ?? LancelotD.FromData()).MoveLockout)}.");
            if (LancelotTalents.Has(u, LancelotTalents.Unchained))
                text.Talent("yellow", "Сорвался с цепи", $"Попавший бросок R: E без оружия сразу готово и {DescriptionBlocks.Sec(LancelotTalents.UnchainedDuration)} достаёт на {LancelotValue(LancelotTalents.UnchainedDistance)}.");
            return LancelotBeastNote(text, u, "Q").ToString();
        }

        static string DescribeLancelotD(Ability a, Unit u)
        {
            if (!(a is LancelotD d)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("Тросы на спине хватают ближайший к курсору уличный предмет и притягивают его в руки: он становится дубиной в чёрных венах. Можно применять на ходу. С предметом в руках D кидает его к курсору и сразу берёт следующий.")
                .Stat("Поиск предмета", $"в радиусе {LancelotValue(d.PropRadiusFor(u))}, кроме машин")
                .Stat("Оружие", $"живёт {DescriptionBlocks.Sec(d.WeaponDurationFor(u))}, Q, E и R работают по одному разу")
                .Stat("Длинные", "фонарь, дерево и лавка: шире взмах и обороты")
                .Stat("Тяжёлые", "торговый автомат и гидрант: сильнее удар, меньше размах")
                .Stat("Лёгкие", "урна, шина, ящик, конус и люк: быстрее взмах, но нет прыжка на E")
                .Stat("Все кнопки", $"израсходовал Q, E и R оружия: перезарядка меньше на {DescriptionBlocks.Sec(d.FullCircleRefund)}")
                .Note("Ящик, брошенный на R, разлетается и бьёт всех рядом. Люк пролетает врагов насквозь.");
            if (LancelotTalents.Has(u, LancelotTalents.KnightThief))
            {
                string stolen = d.StolenOwnerId >= 0 ? LancelotHero(d.StolenLoadout) : null;
                text.Talent("red", "Рыцарь-вор", (stolen != null ? $"Украдено: {DescriptionBlocks.Val(stolen)}. " : "Пока ничего не украдено. ")
                    + "Курсор ближе к предмету: D берёт предмет. Ближе к Ланселоту: украденное оружие. «Применение на себя» всегда берёт оружие.");
            }
            if (LancelotTalents.Has(u, LancelotTalents.BlackBeast))
                text.Talent("red", "Чёрный зверь", $"Оружие за спиной ждёт до {DescriptionBlocks.Sec(LancelotTalents.BeastReserveWait)}, D берёт его сразу и без перезарядки.");
            if (LancelotTalents.Has(u, LancelotTalents.EternalMastery))
                text.Talent("yellow", "Вечное мастерство", $"Закрыто кругов в этом раунде: {LancelotValue(d.Mastery)} из {LancelotTalents.MasteryMax}.");
            return text.ToString();
        }

        static string DescribeLancelotHurl(Ability a, Unit u)
        {
            if (!(a is LancelotHurl s)) return null;
            return DescriptionBlocks.Create()
                .Summary("С предметом в руках: кидает его к курсору, а тросы сразу подают ближайший новый, все кнопки снова целые. С украденным оружием: тросы сами швыряют ближайший предмет, оружие остаётся. Можно применять на ходу.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Отбрасывание", $"на {LancelotValue(s.Knockback)}")
                .Stat("Полёт", "дальность и скорость зависят от предмета")
                .Note("Рядом должен быть уличный предмет, кроме машины.")
                .ToString();
        }

        static string DescribeLancelotW(Ability a, Unit u)
        {
            if (!(a is LancelotW w)) return null;
            var d = LancelotD.Of(u);
            var text = DescriptionBlocks.Create()
                .Summary("Короткая стойка лицом к курсору. Умение врага, попавшее в неё, останавливается, а в руках Ланселота появляется копия оружия этого врага с его приёмом на Q.")
                .Stat("Стойка", $"{DescriptionBlocks.Sec(w.StanceDurationFor(u))} · дуга {LancelotValue(w.StanceAngle)}° · {DescriptionBlocks.Guard($"LVL {w.EffectiveCombatLevel(u)}")}")
                .Stat("Поймал", $"перезарядка {DescriptionBlocks.Sec(w.SuccessCooldown)}, враг в радиусе {LancelotValue(w.StaggerRadius)} получает {DescriptionBlocks.Ctrl("оглушение")} на {DescriptionBlocks.Sec(w.StaggerDurationFor(u))}, если поймано не снарядом")
                .Stat("Руки заняты", "пойманное оружие повисает за спиной и ложится в руку, когда текущего не станет");
            if (LancelotTalents.Has(u, LancelotTalents.BlackBeast))
                text.Talent("red", "Чёрный зверь", $"Руки пусты: пойманное оружие повисает на тросах и ждёт до {DescriptionBlocks.Sec(LancelotTalents.BeastReserveWait)}. D берёт его сразу.");
            if (d != null && d.HasReserve) text.Stat("За спиной", DescriptionBlocks.Val(LancelotHero(d.ReserveLoadout) ?? "оружие врага"));
            return text
                .Stat("Промах", $"Ланселот открыт {DescriptionBlocks.Sec(w.WhiffDuration)}")
                .Note("Обычные атаки, предметы и комбо G останавливаются, но оружия не дают и промах не отменяют. За спиной помещается одно оружие, новое заменяет старое.")
                .ToString();
        }

        static string DescribeLancelotR(Ability a, Unit u)
        {
            if (!(a is LancelotR r)) return null;
            var d = LancelotD.Of(u);
            var text = DescriptionBlocks.Create()
                .Summary("Бросает оружие, которое сейчас в руках. Чем больше его кнопок уже нажато, тем сильнее бросок. После Q и E сначала дважды раскручивается, задевая всех вокруг.")
                .Stat("Урон", $"{LancelotDamage(u, u != null ? r.MultiplierFor(u) : r.DamageMultiplier)} {DescriptionBlocks.Muted($"· +{DescriptionBlocks.Num(r.UsedButtonBonus)} × СИЛ за каждую нажатую кнопку")}")
                .Stat("После Q и E", $"два оборота в радиусе {LancelotValue(r.SpinRadiusFor(u))} по {DescriptionBlocks.Num(r.SpinMultiplier)} × СИЛ, они входят в общий урон · применение {DescriptionBlocks.Sec(r.FullCircleCastTime)}");
            if (LancelotTalents.Has(u, LancelotTalents.ThiefDebt))
                text.Talent("yellow", "Долг вора", $"Украденное оружие попало в хозяина: W сразу готово и +{LancelotTalents.DebtStrength:0} к Силе на {DescriptionBlocks.Sec(LancelotTalents.DebtDuration)}.");
            if (d != null && d.Weapon == LancelotWeapon.Rifle)
                return text.Stat("Винтовка", $"летит к курсору до {LancelotValue(r.RifleDistance)} и взрывается в радиусе {LancelotValue(r.RifleBlastRadius)}").ToString();
            if (d == null || d.Weapon != LancelotWeapon.Trophy)
            {
                var prop = d != null && d.Weapon == LancelotWeapon.Club ? d.ClubStats : null;
                text.Stat("Дубина", (prop != null ? $"летит на {LancelotValue(prop.ThrowDistance)}, {DescriptionBlocks.Ctrl("отбрасывание")} на {LancelotValue(prop.ThrowKnockback)}" : $"полёт и {DescriptionBlocks.Ctrl("отбрасывание")} зависят от предмета")
                    + $", о стену {DescriptionBlocks.Ctrl("оглушение")} на {DescriptionBlocks.Sec(r.ClubWallStun)}");
            }
            text.Stat("Трофей", $"возвращается к хозяину, если тот виден в пределах {LancelotValue(r.TrophyDistance)}, иначе летит прямо · {DescriptionBlocks.Val($"LVL {r.TrophyLevel}")}");
            if (LancelotD.TrophyOf(u) is LancelotTechnique trophy)
            {
                text.Stat(LancelotKindName(trophy.TrophyKind), LancelotThrowOf(r, u, trophy.TrophyKind));
                string own = LancelotThrowPerk(r, u, trophy.Perk);
                if (own != null) text.Stat($"От героя: {LancelotHero(trophy.SourceHero)}", own);
            }
            return text.ToString();
        }

        static string LancelotKindName(LancelotTrophyKind kind) => kind switch
        {
            LancelotTrophyKind.Knife => "Нож",
            LancelotTrophyKind.Heavy => "Тяжёлый клинок",
            LancelotTrophyKind.Line => "Гарпун",
            LancelotTrophyKind.Crush => "Дробящее",
            LancelotTrophyKind.Gun => "Огнестрельное",
            LancelotTrophyKind.Double => "Двойник",
            _ => "Меч",
        };

        static string LancelotThrowOf(LancelotR r, Unit u, LancelotTrophyKind kind) => kind switch
        {
            LancelotTrophyKind.Knife => $"самый быстрый бросок · применение {DescriptionBlocks.Sec(r.KnifeCastTime)}",
            LancelotTrophyKind.Heavy => $"летит медленнее и бьёт всех в радиусе {LancelotValue(r.HeavySplash)} от попадания",
            LancelotTrophyKind.Line => $"остаётся в теле: {LancelotSlow(r.LineSlow, r.LineSlowDuration)}",
            LancelotTrophyKind.Crush => $"{DescriptionBlocks.Ctrl("отбрасывание")} на {LancelotValue(r.CrushKnockback)}",
            LancelotTrophyKind.Gun => $"взрывается в радиусе {LancelotValue(r.BlastRadius)} от попадания",
            LancelotTrophyKind.Double => "во врага летит сам двойник",
            _ => $"проходит хозяина насквозь и летит дальше на {LancelotValue(r.ThroughDistance)}",
        };

        static string LancelotThrowPerk(LancelotR r, Unit u, LancelotPerk perk) => perk switch
        {
            LancelotPerk.Lightning => "клинок летит вдвое быстрее",
            LancelotPerk.Backstab => $"попадание в спину: ещё {LancelotDamage(u, r.BackstabBonus)}",
            LancelotPerk.ReelIn => $"повторное нажатие R за {DescriptionBlocks.Sec(r.HookDuration)}: Ланселот прилетает к гарпуну",
            LancelotPerk.Yank => $"трос дёргает врага к Ланселоту на {LancelotValue(r.YankDistance)}",
            LancelotPerk.Bounce => $"бита отскакивает во второго врага в пределах {LancelotValue(r.BounceRange)}: {LancelotDamage(u, r.BounceMultiplier)}",
            LancelotPerk.Explode => $"двойник взрывается в радиусе {LancelotValue(r.BlastRadius)}",
            _ => null,
        };

        static string DescribeLancelotSweep(Ability a, Unit u)
        {
            if (!(a is LancelotClubSweep s)) return null;
            var prop = LancelotD.Of(u) is LancelotD d && d.Weapon == LancelotWeapon.Club ? d.ClubStats : null;
            var text = DescriptionBlocks.Create().Summary("Шагает вперёд и широко взмахивает дубиной, раскидывая всех перед собой. Размах, сила и скорость зависят от предмета.");
            if (prop != null)
                text.Stat("Урон", LancelotDamage(u, prop.DamageMultiplier))
                    .Stat("Область", $"дальность {LancelotValue(prop.Reach)} · дуга {LancelotValue(prop.Angle)}°")
                    .Stat("Отбрасывание", $"на {LancelotValue(prop.Knockback)}")
                    .Stat("Применение", DescriptionBlocks.Sec(prop.SwingTime));
            return text
                .Stat("Шаг", $"до {LancelotValue(s.StepDistance)}, не проходит сквозь врагов")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotVault(Ability a, Unit u)
        {
            if (!(a is LancelotClubVault s)) return null;
            float radius = s.AreaHintFor(u);
            return DescriptionBlocks.Create()
                .Summary("Упирается предметом в землю, переворачивается через него и бьёт у курсора. Вплотную не достаёт: врага рядом перепрыгнет. Проходит сквозь стены.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Прыжок", $"удар до {LancelotValue(s.RangeHintFor(u))} от места прыжка · " + (radius > 0f ? $"удар в радиусе {LancelotValue(radius)}" : "радиус удара зависит от предмета"))
                .Note(LancelotOnce)
                .ToString();
        }

        static LancelotPerk LancelotPerkOf(Unit u) => LancelotD.PerkOf(u);

        // The feature of the hero is shown only while their weapon is in hand.
        static string LancelotOwn(Unit u) => $"От героя: {LancelotHero(LancelotD.TrophyOf(u)?.SourceHero)}";

        static string DescribeLancelotCut(Ability a, Unit u)
        {
            if (!(a is LancelotTrophyCut s)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("Меч. Проносится сквозь всех врагов на пути и разрезает каждого.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}");
            if (LancelotPerkOf(u) == LancelotPerk.Return) text.Stat(LancelotOwn(u), $"на старте остаётся тень, повторное нажатие E за {DescriptionBlocks.Sec(s.Window)} возвращает к ней");
            if (LancelotPerkOf(u) == LancelotPerk.Vanish) text.Stat(LancelotOwn(u), "во время рывка Ланселота не видно");
            return text.Note(LancelotOnce).ToString();
        }

        static string DescribeLancelotKnife(Ability a, Unit u)
        {
            if (!(a is LancelotKnifeStep s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Нож. Два коротких рывка сквозь врагов, второй можно направить в любую сторону.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} за каждый рывок")
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Время на второй", DescriptionBlocks.Sec(s.Window))
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotSlam(Ability a, Unit u)
        {
            if (!(a is LancelotHeavySlam s)) return null;
            bool launches = LancelotPerkOf(u) == LancelotPerk.Launch;
            var text = DescriptionBlocks.Create()
                .Summary("Тяжёлый клинок. Шагает к курсору и обрушивает клинок на всех вокруг.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} в радиусе {LancelotValue(s.SlamRadius)}")
                .Stat("Шаг", $"до {LancelotValue(s.Distance)}");
            if (launches) text.Stat(LancelotOwn(u), $"{DescriptionBlocks.Ctrl("подбрасывание")} на {DescriptionBlocks.Sec(s.LaunchDuration)} вместо отбрасывания");
            else text.Stat("Отбрасывание", $"на {LancelotValue(s.Knockback)}");
            if (LancelotPerkOf(u) == LancelotPerk.Beat) text.Stat(LancelotOwn(u), $"нажатие E в момент вспышки на клинке повторяет удар: ещё {LancelotDamage(u, s.BeatMultiplier)}");
            return text.Note(LancelotOnce).ToString();
        }

        static string DescribeLancelotReel(Ability a, Unit u)
        {
            if (!(a is LancelotReel s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Гарпун. Бросает его в выбранную точку и притягивается к нему, задевая всех на пути.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Полёт", $"дальность до {LancelotValue(s.Distance)}, стены останавливают")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotRam(Ability a, Unit u)
        {
            if (!(a is LancelotRam s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Дробящее оружие. Несётся вперёд и толкает врагов перед собой до конца рывка.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Об стену", $"{DescriptionBlocks.Ctrl("оглушение")} на {DescriptionBlocks.Sec(s.WallStun)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotSlide(Ability a, Unit u)
        {
            if (!(a is LancelotSlideShot s)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("Огнестрельное оружие. Скользит к курсору и стреляет в ближайшего видимого врага. От пули можно увернуться.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность выстрела {LancelotValue(s.ShotDistance)}")
                .Stat("Скольжение", $"до {LancelotValue(s.Distance)}");
            if (LancelotPerkOf(u) == LancelotPerk.Reload) text.Stat(LancelotOwn(u), $"попадание сокращает перезарядку D на {DescriptionBlocks.Sec(s.Reload)}");
            return text.Note(LancelotOnce).ToString();
        }

        static string DescribeLancelotDouble(Ability a, Unit u)
        {
            if (!(a is LancelotDoubleRush s)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("Двойник. Бросается на первого врага, а через мгновение по этому же месту бьёт тёмный двойник.")
                .Stat("Рывок", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность {LancelotValue(s.Distance)}")
                .Stat("Двойник", $"{LancelotDamage(u, s.EchoMultiplier)} всем в радиусе {LancelotValue(s.EchoRadius)} через {DescriptionBlocks.Sec(s.EchoDelay)}");
            string own = LancelotPerkOf(u) switch
            {
                LancelotPerk.Shove => $"удар двойника: {DescriptionBlocks.Ctrl("отбрасывание")} на {LancelotValue(s.ShoveDistance)}",
                LancelotPerk.Hold => $"враг под {DescriptionBlocks.Ctrl("оглушением")} до удара двойника",
                LancelotPerk.Ghost => "рывок проходит сквозь стены",
                LancelotPerk.Slow => $"удар двойника: {LancelotSlow(s.SlowPercent, s.SlowDuration)}",
                _ => null,
            };
            if (own != null) text.Stat(LancelotOwn(u), own);
            return text.Note(LancelotOnce).ToString();
        }

        static string DescribeLancelotReelIn(Ability a, Unit u)
        {
            if (!(a is LancelotReelIn)) return null;
            return DescriptionBlocks.Create()
                .Summary("Брошенный гарпун застрял во враге. Повторное нажатие R рывком несёт Ланселота к нему.")
                .Stat("Урон", "не наносит")
                .ToString();
        }
    }
}