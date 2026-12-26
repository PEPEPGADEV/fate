using Fbt.Core;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal static AbilityVisual ResolveRyougiShikiAbility(Ability ability) => ability switch
        {
            Core.RyougiShikiQ _ => RyougiShikiQVis,
            Core.RyougiShikiW _ => RyougiShikiWVis,
            Core.RyougiShikiE _ => RyougiShikiEVis,
            Core.RyougiShikiD _ => RyougiShikiDVis,
            Core.RyougiShikiF _ => RyougiShikiFVis,
            Core.RyougiShikiT _ => RyougiShikiTVis,
            Core.RyougiShikiR _ => RyougiShikiRVis,
            Core.RyougiShikiG _ => RyougiShikiGVis,
            _ => null,
        };

        static readonly AbilityVisual RyougiShikiQVis = new AbilityVisual
        {
            Title = "Рикошетный бросок",
            PlayOutRate = -1f,
            ProjectileHeight = 122f,
            DrawProjectileState = (pos, rot, p) => RyougiShikiVfxEngine.DrawKnifeProjectile(pos, rot, p.Elapsed, scarletAccent: p.Ricocheted),
            Describe = a => DescribeRyougiShikiQ(a, null),
            DescribeWithUnit = DescribeRyougiShikiQ,
        };

        static string DescribeRyougiShikiQ(Ability a, Unit u)
        {
            if (!(a is Core.RyougiShikiQ q)) return null;
            return DescriptionBlocks.Create()
                .Summary("Бросает нож насквозь через врагов; от юнитов нож не рикошетит, но отскакивает от стен, объектов карты и собственных ножей на земле. Оставляет новый нож на земле в точке падения только после рикошета.")
                .Stat("Урон", DescriptionBlocks.Damage(q.RawBaseDamage(u), $"{DescriptionBlocks.Num(q.DamageAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("После рикошета", DescriptionBlocks.Damage(q.RawRicochetDamage(u), $"{DescriptionBlocks.Num(q.RicochetDamageAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(q.Range, "0"))} {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Num(q.RicochetRange, "0")} за отскок, до {q.MaxRicochets})")}")
                .Note("Отскочив от ножа на земле, клинок перенаправляется в ближайшего видимого врага в радиусе " + DescriptionBlocks.Num(q.KnifeSeekRadius, "0") + ".")
                .ToString();
        }

        static readonly AbilityVisual RyougiShikiWVis = new AbilityVisual
        {
            Title = "Рывок клинка",
            PlayOutRate = -1f,
            PointRejectReason = (_, _, _, _) => "НЕТ НОЖА ИЛИ ВРАГА",
            Describe = a => DescribeRyougiShikiW(a, null),
            DescribeWithUnit = DescribeRyougiShikiW,
        };

        static string DescribeRyougiShikiW(Ability a, Unit u)
        {
            if (!(a is Core.RyougiShikiW w)) return null;
            return DescriptionBlocks.Create()
                .Summary("Стремительный рывок к выбранному ножу на земле или врагу, разрезающий всех противников на пути.")
                .Stat("Урон на пути", DescriptionBlocks.Damage(w.RawDamage(u), $"{DescriptionBlocks.Num(w.DamageAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(w.CastRange, "0")))
                .Stat("Ширина удара", DescriptionBlocks.Val(DescriptionBlocks.Num(w.HitRadius * 2f, "0")))
                .Stat("Сброс", DescriptionBlocks.Guard("перезарядка мгновенно сбрасывается при подборе любого ножа с земли"))
                .ToString();
        }

        static readonly AbilityVisual RyougiShikiEVis = new AbilityVisual
        {
            Title = "Отскок с броском",
            PlayOutRate = -1f,
            ProjectileHeight = 122f,
            DrawProjectile = (pos, rot, elapsed) => RyougiShikiVfxEngine.DrawKnifeProjectile(pos, rot, elapsed, scarletAccent: true),
            Describe = a => DescribeRyougiShikiE(a, null),
            DescribeWithUnit = DescribeRyougiShikiE,
        };

        static string DescribeRyougiShikiE(Ability a, Unit u)
        {
            if (!(a is Core.RyougiShikiE e)) return null;
            return DescriptionBlocks.Create()
                .Summary("Отскакивает назад и в прыжке бросает нож вперёд. Нож остаётся на земле за спиной врага только при попадании.")
                .Stat("Урон", DescriptionBlocks.Damage(e.RawDamage(u), $"{DescriptionBlocks.Num(e.DamageAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Дальность броска", DescriptionBlocks.Val(DescriptionBlocks.Num(e.Range, "0")))
                .Stat("Отскок назад", DescriptionBlocks.Val(DescriptionBlocks.Num(e.BackhopDistance, "0")))
                .ToString();
        }

        static readonly AbilityVisual RyougiShikiDVis = new AbilityVisual
        {
            Title = "Перепрыгивание и клинки на земле",
            PlayOutRate = -1f,
            Describe = a => DescribeRyougiShikiD(a, null),
            DescribeWithUnit = DescribeRyougiShikiD,
        };

        static string DescribeRyougiShikiD(Ability a, Unit u)
        {
            if (!(a is Core.RyougiShikiD d)) return null;
            return DescriptionBlocks.Create()
                .Summary("Активно: перепрыгивает по высокой дуге через выбранного врага за его спину, оставляя прямо под ним нож на земле.")
                .Summary($"Пассивно: ножи от способностей Рёги остаются на земле на {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.KnifeLifetime, "0.#"))} (до {DescriptionBlocks.Val(d.MaxKnives.ToString())} одновременно). Подойдя к ножу или пройдя через него рывком W, Рёги подбирает клинок, наносит круговой удар вокруг себя и мгновенно сбрасывает перезарядку W.")
                .Stat("Дальность прыжка", DescriptionBlocks.Val(DescriptionBlocks.Num(d.CastRange, "0")))
                .Stat("Урон подбора", DescriptionBlocks.Damage(d.RawPickupSlashDamage(u), $"{DescriptionBlocks.Num(d.PickupSlashAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Радиус подбора", DescriptionBlocks.Val(DescriptionBlocks.Num(d.PickupRadius, "0")))
                .Stat("Радиус удара", DescriptionBlocks.Val(DescriptionBlocks.Num(d.PickupSlashRadius, "0")))
                .Note("Лежащие на земле ножи служат целями для рывка W и точками рикошета для броска Q.")
                .ToString();
        }

        static readonly AbilityVisual RyougiShikiFVis = new AbilityVisual
        {
            Title = "Бумеранг клинка",
            PlayOutRate = -1f,
            ProjectileHeight = 110f,
            DrawProjectileState = (pos, rot, p) => RyougiShikiVfxEngine.DrawBoomerangKnifeProjectile(pos, rot, p.Elapsed, returning: p.Variant == Core.RyougiShikiF.VariantReturning),
            Describe = a => DescribeRyougiShikiF(a, null),
            DescribeWithUnit = DescribeRyougiShikiF,
        };

        static string DescribeRyougiShikiF(Ability a, Unit u)
        {
            if (!(a is Core.RyougiShikiF f)) return null;
            return DescriptionBlocks.Create()
                .Summary("Запускает вращающийся нож на большую дистанцию: клинок обходит область по широкой дуге, заходит за выбранную точку и как бумеранг влетает в неё со спины, пронзая врагов на обоих участках пути.")
                .Stat("Урон на обходе", DescriptionBlocks.Damage(f.RawOutboundDamage(u), $"{DescriptionBlocks.Num(f.OutboundAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Урон на заходе в точку", DescriptionBlocks.Damage(f.RawReturnDamage(u), $"{DescriptionBlocks.Num(f.ReturnAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(f.Range, "0")))
                .Note("Проходит сквозь препятствия и позволяет обходить фронтальные щиты и укрытия с фланга и спины.")
                .ToString();
        }

        static readonly AbilityVisual RyougiShikiTVis = new AbilityVisual
        {
            Title = "Подброс клинка",
            PlayOutRate = -1f,
            Describe = a => DescribeRyougiShikiT(a, null),
            DescribeWithUnit = DescribeRyougiShikiT,
        };

        static string DescribeRyougiShikiT(Ability a, Unit u)
        {
            if (!(a is Core.RyougiShikiT t)) return null;
            return DescriptionBlocks.Create()
                .Summary("Без остановки движения подбрасывает нож высоко над собой; через короткую задержку клинок падает прямо на Рёги, сразу срабатывая на подбор (или втыкаясь в землю, если уйти рывком в последний миг).")
                .Stat("Время падения", DescriptionBlocks.Val(DescriptionBlocks.Sec(t.FallDelay, "0.##")))
                .Note("Удобно применять перед рывком W или серией R, чтобы клинок прилетел прямо в разгар боя и сбросил перезарядку W.")
                .ToString();
        }

        static readonly AbilityVisual RyougiShikiRVis = new AbilityVisual
        {
            Title = "Четыре шага к разрыву",
            PlayOutRate = -1f,
            ProjectileHeight = 235f,
            DrawProjectile = (pos, rot, elapsed) => RyougiShikiVfxEngine.DrawKnifeProjectile(pos, rot, elapsed, scarletAccent: true),
            Describe = a => DescribeRyougiShikiR(a, null),
            DescribeWithUnit = DescribeRyougiShikiR,
        };

        static string DescribeRyougiShikiR(Ability a, Unit u)
        {
            if (!(a is Core.RyougiShikiR r)) return null;
            return DescriptionBlocks.Create()
                .Summary($"Вплотную проводит по выбранному врагу {DescriptionBlocks.Val(r.ThrustCount.ToString())} выпада, затем 4-м ударом подбрасывает цель в воздух, отталкивается от неё в обратном прыжке и в воздухе бросает в неё нож.")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(r.CastRange, "0")))
                .Stat("Три выпада", DescriptionBlocks.Damage(r.RawThrustDamage(u) * r.ThrustCount, $"{r.ThrustCount} × {DescriptionBlocks.Num(r.ThrustAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("4-й удар и подброс", DescriptionBlocks.Damage(r.RawLaunchDamage(u), $"{DescriptionBlocks.Num(r.LaunchAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Бросок в воздухе", DescriptionBlocks.Damage(r.RawKnifeDamage(u), $"{DescriptionBlocks.Num(r.KnifeAgiMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Контроль", $"подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.LaunchAirDuration, "0.##"))} · отскок назад {DescriptionBlocks.Val(DescriptionBlocks.Num(r.VaultDistance, "0"))}")
                .Note("При попадании воздушного ножа за спиной врага остаётся нож на земле.")
                .ToString();
        }

        static readonly AbilityVisual RyougiShikiGVis = new AbilityVisual
        {
            Title = "Граница Пустоты",
            PlayOutRate = -1f,
            Describe = a => DescribeRyougiShikiG(a, null),
            DescribeWithUnit = DescribeRyougiShikiG,
        };

        static string DescribeRyougiShikiG(Ability a, Unit u)
        {
            if (!(a is Core.RyougiShikiG g)) return null;
            return DescriptionBlocks.Create()
                .Summary("Переносит Рёги и ближайших противников в отдельное пространство «Границы Пустоты», пока на фоне бездны Воид Шики готовит и наносит рассекающий удар катаной.")
                .Stat("Радиус переноса", DescriptionBlocks.Val(DescriptionBlocks.Num(g.PullRadius, "0")))
                .Stat("Подготовка удара", DescriptionBlocks.Val(DescriptionBlocks.Sec(g.PrepareDuration, "0.#")))
                .Note("Визуальный прототип для песочницы (без итогового урона и баланса).")
                .ToString();
        }
    }
}
