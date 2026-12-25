using Fbt.Core;

namespace Fbt.View
{
    // Descriptions of the buttons that change with the thing in hand: Q, W, E, R, D and their forms.
    // One word per thing everywhere: «предмет» comes from the street (D), «украденное оружие» from an enemy (W), a gun from T.
    public sealed partial class AbilityVisual
    {
        static string LancelotStun(float seconds) => $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(seconds))}";

        static string LancelotPush(float distance) => $"отбрасывание {LancelotValue(distance)}";

        static string LancelotReach(float reach, float angle) => $"дальность {LancelotValue(reach)} · дуга {LancelotDegrees(angle)}";

        static string LancelotDegrees(float angle) => DescriptionBlocks.Val($"{DescriptionBlocks.Num(angle, "0")}°");

        static string LancelotTime(float seconds) => DescriptionBlocks.Val(DescriptionBlocks.Sec(seconds));

        static string LancelotSlow(float percent, float seconds) => $"замедление {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(percent, "0")}%")} на {LancelotTime(seconds)}";

        static string LancelotHero(string loadout) => HeroVisual.For(loadout)?.Name;

        static string DescribeLancelotQ(Ability a, Unit u)
        {
            if (!(a is LancelotQ q)) return null;
            var text = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Руки пусты:")} бросает вперёд тросы. Первого врага на пути они хватают, подтягивают к Ланселоту и бьют об землю.")
                .Summary($"{DescriptionBlocks.Accent("Оружие в руках:")} вместо захвата Q наносит удар этим оружием.")
                .Stat("Урон врагу", LancelotDamage(u, q.DamageMultiplier + q.SlamMultiplier))
                .Stat("Захват", $"{LancelotDamage(u, q.DamageMultiplier)} · дальность {LancelotValue(q.DistanceFor(u))}")
                .Stat("Удар об землю", $"{LancelotDamage(u, q.SlamMultiplier)} всем в радиусе {LancelotValue(q.SlamRadius)} · {LancelotPush(q.Knockback)}")
                .Note("Схваченный враг оглушён, пока его тянут. Если в это время оглушить Ланселота, удара об землю не будет.");
            if (LancelotTalents.Has(u, LancelotTalents.HurlPrey))
                text.Talent("yellow", "ШВЫРНУТЬ ДОБЫЧУ", $"В течение {LancelotTime(LancelotTalents.PreyDuration)} после удара E с пустыми руками Q само хватает сбитого врага и швыряет его к курсору на расстояние до {LancelotValue(LancelotTalents.PreyThrowDistance)}.", "Hud/lancelot_q");
            return LancelotBeastCard(text, u, "E").ToString();
        }

        static DescriptionBlocks.Builder LancelotBeastCard(DescriptionBlocks.Builder text, Unit u, string other)
        {
            if (!LancelotTalents.Has(u, LancelotTalents.BlackBeast)) return text;
            int left = LancelotTalents.BeastMaxResets - (LancelotD.Of(u)?.BeastResets ?? 0);
            return text.Talent("red", "ЧЁРНЫЙ ЗВЕРЬ", $"Попадание по вражескому герою сбрасывает перезарядку {other} с пустыми руками. Осталось сбросов: {DescriptionBlocks.Val($"{left} из {LancelotTalents.BeastMaxResets}")}. Возьмите любое оружие, чтобы восстановить их.", "Hud/lancelot_e");
        }

        static string DescribeLancelotE(Ability a, Unit u)
        {
            if (!(a is LancelotE e)) return null;
            var d = LancelotD.Of(u) ?? LancelotD.FromData();
            var text = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Руки пусты:")} бросается к курсору на всю дальность. Первого врага на пути сбивает с ног, протаскивает по земле и вбивает в неё.")
                .Summary($"{DescriptionBlocks.Accent("Оружие в руках:")} вместо броска E делает рывок или прыжок с этим оружием.")
                .Stat("Урон", LancelotDamage(u, e.DamageMultiplier + e.SlamMultiplier))
                .Stat("Рывок", $"{LancelotDamage(u, e.DamageMultiplier)} · дальность {LancelotValue(e.DistanceFor(u))}")
                .Stat("Удар об землю", $"{LancelotDamage(u, e.SlamMultiplier)} · {LancelotStun(e.StunDurationFor(u))}")
                .Note($"Если врага нельзя тащить, он сразу получает весь урон. Если во время протаскивания оглушить Ланселота, удара об землю не будет.\nПосле любого E, с оружием или без, другое E доступно не раньше чем через {DescriptionBlocks.Sec(d.MoveLockout)}.");
            if (LancelotTalents.Has(u, LancelotTalents.Unchained))
                text.Talent("yellow", "СОРВАЛСЯ С ЦЕПИ", $"Попадание броском R по вражескому герою сбрасывает перезарядку E с пустыми руками и на {LancelotTime(LancelotTalents.UnchainedDuration)} увеличивает его дальность до {LancelotValue(LancelotTalents.UnchainedDistance)}.", "Hud/lancelot_r");
            return LancelotBeastCard(text, u, "Q").ToString();
        }

        static string DescribeLancelotD(Ability a, Unit u)
        {
            if (!(a is LancelotD d)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("Притягивает тросами в руки уличный предмет, ближайший к курсору, и дерётся им как оружием. Q, E и R меняются на умения предмета. Можно применять на ходу.")
                .Stat("Поиск", $"предметы в радиусе {LancelotValue(d.PropRadiusFor(u))} от Ланселота {DescriptionBlocks.Muted("(машины взять нельзя)")}")
                .Stat("Время в руках", $"{LancelotTime(d.WeaponDurationFor(u))} {DescriptionBlocks.Muted("(для любого оружия, не только предмета)")}")
                .Stat("Умения оружия", "Q, E и R, каждое по одному разу")
                .Stat("Использовал все", $"перезарядка D меньше на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(d.FullCircleRefund))}")
                .Section("КАКИЕ БЫВАЮТ ПРЕДМЕТЫ", null,
                    $"{DescriptionBlocks.Accent("Длинные")} (фонарь, дерево, лавка): самый широкий размах.",
                    $"{DescriptionBlocks.Accent("Тяжёлые")} (торговый автомат, гидрант): самый сильный удар, но размах меньше.",
                    $"{DescriptionBlocks.Accent("Лёгкие")} (урна, шина, ящик, конус, люк): самый быстрый удар, но нет E. Ящик, брошенный на R, бьёт всех рядом с местом попадания. Люк пролетает врагов насквозь.")
                .Recast("D С ОРУЖИЕМ В РУКАХ",
                    "С предметом: бросает его к курсору и сразу берёт следующий, ближайший к Ланселоту, с новыми Q, E и R. С украденным оружием, автоматом или винтовкой: бросает предмет с улицы, а оружие остаётся в руках.",
                    "Hud/lancelot_hurl");
            if (LancelotTalents.Has(u, LancelotTalents.KnightThief))
            {
                string stolen = d.StolenOwnerId >= 0 ? LancelotHero(d.StolenLoadout) : null;
                text.TalentPoints("red", "РЫЦАРЬ-ВОР", "Hud/lancelot_d",
                    stolen != null ? $"Запомнено оружие героя {DescriptionBlocks.Val(stolen)}. Нажмите D с курсором рядом с Ланселотом, чтобы снова взять его в руки." : "Пока ничего не запомнено: сначала поймайте умение врага на W.",
                    "Если курсор ближе к предмету, чем к Ланселоту, D берёт предмет.");
            }
            if (LancelotTalents.Has(u, LancelotTalents.BlackBeast))
                text.Talent("red", "ЧЁРНЫЙ ЗВЕРЬ", $"Украденное оружие ждёт за спиной до {LancelotTime(LancelotTalents.BeastReserveWait)}. D берёт его в руки сразу и не тратит перезарядку.", "Hud/lancelot_w");
            if (LancelotTalents.Has(u, LancelotTalents.EternalMastery))
                text.Talent("yellow", "ВЕЧНОЕ МАСТЕРСТВО", $"Получено прибавок в этом раунде: {DescriptionBlocks.Val($"{d.Mastery} из {LancelotTalents.MasteryMax}")}.", "Hud/lancelot_onslaught");
            return text.ToString();
        }

        static string DescribeLancelotHurl(Ability a, Unit u)
        {
            if (!(a is LancelotHurl s)) return null;
            bool club = LancelotD.Of(u) is LancelotD d && d.Weapon == LancelotWeapon.Club;
            return DescriptionBlocks.Create()
                .Summary(u != null && !club
                    ? "Тросы бросают к курсору уличный предмет, ближайший к Ланселоту. Оружие остаётся в руках. Можно применять на ходу."
                    : u != null ? "Бросает предмет из рук к курсору, а тросы сразу подают следующий, ближайший к Ланселоту, с новыми Q, E и R. Можно применять на ходу."
                    : "Бросает предмет к курсору. Если предмет был в руках, тросы сразу подают следующий, с новыми Q, E и R. Украденное и огнестрельное оружие остаётся в руках. Можно применять на ходу.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Контроль", LancelotPush(s.Knockback))
                .Note("Рядом должен быть уличный предмет, машины не подходят. Дальность и скорость полёта зависят от предмета." + (u != null && !club ? "" : " Если вы только что применили E, новое E сначала перезарядится."))
                .ToString();
        }

        static string DescribeLancelotW(Ability a, Unit u)
        {
            if (!(a is LancelotW w)) return null;
            var d = LancelotD.Of(u);
            int level = w.EffectiveCombatLevel(u);
            var text = DescriptionBlocks.Create()
                .Summary("Встаёт в короткую защитную стойку лицом к курсору. Если в неё попало умение врага, Ланселот останавливает его и получает копию оружия этого врага.")
                .Stat("Стойка", $"{LancelotTime(w.StanceDurationFor(u))} · дуга {LancelotDegrees(w.StanceAngle)} · {DescriptionBlocks.Guard($"LVL {level}")} {DescriptionBlocks.Muted($"(умения выше LVL {level} её пробивают)")}")
                .Stat("Успех", $"перезарядка всего {DescriptionBlocks.Guard(DescriptionBlocks.Sec(w.SuccessCooldown))}")
                .Stat("Контроль", $"{LancelotStun(w.StaggerDurationFor(u))} врагу в радиусе {LancelotValue(w.StaggerRadius)} {DescriptionBlocks.Muted("(если пойман не снаряд)")}")
                .Stat("Промах", $"{LancelotTime(w.WhiffDuration)} не может двигаться и применять умения");
            if (d != null && d.HasReserve) text.Stat("За спиной", $"оружие героя {DescriptionBlocks.Val(LancelotHero(d.ReserveLoadout) ?? "враг")}");
            text.Section("УКРАДЕННОЕ ОРУЖИЕ", "Hud/lancelot_w",
                $"{DescriptionBlocks.Accent("Q")}: приём, похожий на умение этого героя. {DescriptionBlocks.Accent("E")} и {DescriptionBlocks.Accent("R")}: движение и бросок, они зависят от вида оружия.",
                "Если руки заняты, украденное оружие повисает за спиной и само ложится в руки, когда они освободятся. За спиной помещается одно оружие, новое заменяет старое.");
            if (LancelotTalents.Has(u, LancelotTalents.BlackBeast))
                text.Talent("red", "ЧЁРНЫЙ ЗВЕРЬ", $"Украденное оружие не ложится в пустые руки сразу, а ждёт за спиной до {LancelotTime(LancelotTalents.BeastReserveWait)}. Чтобы взять его раньше, нажмите D.", "Hud/lancelot_w");
            return text
                .Note("Обычные атаки, предметы из инвентаря и комбо G стойка может остановить, но оружия за них не даёт, и промах всё равно случится.")
                .ToString();
        }

        static string DescribeLancelotR(Ability a, Unit u)
        {
            if (!(a is LancelotR r)) return null;
            var d = LancelotD.Of(u);
            var weapon = d?.Weapon ?? LancelotWeapon.None;
            var text = DescriptionBlocks.Create()
                .Summary("Бросает оружие, которое держит в руках. Без оружия не работает. Чем больше умений этого оружия уже использовано, тем сильнее бросок, поэтому R выгоднее нажимать последним.")
                .Stat("Урон", $"{LancelotDamage(u, u != null ? r.MultiplierFor(u) : r.DamageMultiplier)} {DescriptionBlocks.Muted("сейчас")}")
                .Stat("За Q и E", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(r.UsedButtonBonus)} × СИЛ")} за каждое, если оно уже использовано")
                .Stat("После Q и E", $"перед броском дважды раскручивает оружие и бьёт всех в радиусе {LancelotValue(r.SpinRadiusFor(u))} {DescriptionBlocks.Muted($"(2 × {DescriptionBlocks.Num(r.SpinMultiplier)} × СИЛ, уже входят в урон · каст {DescriptionBlocks.Sec(r.FullCircleCastTime)})")}");
            if (weapon == LancelotWeapon.Club)
                text.Stat("Предмет", $"дальность {LancelotValue(d.ClubStats.ThrowDistance)} · {LancelotPush(d.ClubStats.ThrowKnockback)} · об стену {LancelotStun(r.ClubWallStun)}"
                    + (d.ClubStats.Pierces ? " · пролетает врагов насквозь" : d.ClubStats.SplashRadius > 0f ? $" · бьёт всех в радиусе {LancelotValue(d.ClubStats.SplashRadius)} от места падения" : ""));
            else if (weapon == LancelotWeapon.Rifle)
                text.Stat("Винтовка", $"летит к курсору на расстояние до {LancelotValue(r.RifleDistance)} и взрывается в радиусе {LancelotValue(r.RifleBlastRadius)}. Если по пути попадётся враг или стена, взорвётся раньше");
            else if (LancelotD.TrophyOf(u) is LancelotTechnique trophy)
            {
                text.Stat("Полёт", $"сам летит в хозяина оружия, если тот виден в пределах {LancelotValue(r.TrophyDistance)}, иначе прямо к курсору")
                    .Stat(LancelotKindName(trophy.TrophyKind), LancelotThrowOf(r, trophy.TrophyKind));
                string own = LancelotThrowPerk(r, u, trophy.Perk);
                if (own != null) text.Stat($"От героя: {LancelotHero(trophy.SourceHero)}", own);
            }
            else
                text.Section("КАК ЛЕТИТ ОРУЖИЕ", null,
                    $"{DescriptionBlocks.Accent("Предмет")}: отбрасывает врага, об стену {LancelotStun(r.ClubWallStun)}. Дальность зависит от предмета.",
                    $"{DescriptionBlocks.Accent("Украденное оружие")}: {DescriptionBlocks.Val($"LVL {r.TrophyLevel}")}, само летит в хозяина, если тот виден в пределах {LancelotValue(r.TrophyDistance)}. У каждого вида оружия свой дополнительный эффект.",
                    $"{DescriptionBlocks.Accent("Винтовка")}: взрывается в радиусе {LancelotValue(r.RifleBlastRadius)} у курсора, а если встретит врага или стену, то раньше.",
                    $"{DescriptionBlocks.Accent("Автомат")}: вместо броска выпускает весь магазин.");
            if (LancelotTalents.Has(u, LancelotTalents.ThiefDebt))
                text.Talent("yellow", "ДОЛГ ВОРА", $"Украденное оружие попало в своего хозяина: перезарядка W сбрасывается, {DescriptionBlocks.Guard($"+{LancelotTalents.DebtStrength:0}")} к Силе на {LancelotTime(LancelotTalents.DebtDuration)}.", "Hud/lancelot_r");
            if (LancelotTalents.Has(u, LancelotTalents.Unchained))
                text.Talent("yellow", "СОРВАЛСЯ С ЦЕПИ", $"Попадание по вражескому герою: перезарядка E с пустыми руками сбрасывается, а его дальность на {LancelotTime(LancelotTalents.UnchainedDuration)} становится {LancelotValue(LancelotTalents.UnchainedDistance)}.", "Hud/lancelot_e");
            return text.ToString();
        }

        static string LancelotKindName(LancelotTrophyKind kind) => kind switch
        {
            LancelotTrophyKind.Knife => "Нож",
            LancelotTrophyKind.Heavy => "Тяжёлый клинок",
            LancelotTrophyKind.Line => "Оружие на тросе",
            LancelotTrophyKind.Crush => "Бита",
            LancelotTrophyKind.Gun => "Револьвер",
            LancelotTrophyKind.Double => "Тёмный двойник",
            _ => "Меч",
        };

        static string LancelotThrowOf(LancelotR r, LancelotTrophyKind kind) => kind switch
        {
            LancelotTrophyKind.Knife => $"летит быстрее · каст {LancelotTime(r.KnifeCastTime)} {DescriptionBlocks.Muted($"(после Q и E {DescriptionBlocks.Sec(r.FullCircleCastTime)})")}",
            LancelotTrophyKind.Heavy => $"летит медленнее, бьёт всех в радиусе {LancelotValue(r.HeavySplash)} от попадания",
            LancelotTrophyKind.Line => LancelotSlow(r.LineSlow, r.LineSlowDuration),
            LancelotTrophyKind.Crush => $"{LancelotPush(r.CrushKnockback)} · об стену {LancelotStun(r.ClubWallStun)}",
            LancelotTrophyKind.Gun => $"взрывается в радиусе {LancelotValue(r.BlastRadius)} от попадания",
            LancelotTrophyKind.Double => "вместо оружия в хозяина бросается двойник",
            _ => $"пробивает хозяина насквозь и летит дальше ещё на {LancelotValue(r.ThroughDistance)}",
        };

        static string LancelotThrowPerk(LancelotR r, Unit u, LancelotPerk perk) => perk switch
        {
            LancelotPerk.Lightning => "клинок летит вдвое быстрее",
            LancelotPerk.Backstab => $"попадание в спину: ещё {LancelotDamage(u, r.BackstabBonus)}",
            LancelotPerk.ReelIn => $"повторное нажатие R в течение {LancelotTime(r.HookDuration)} переносит Ланселота к врагу, в котором застрял гарпун",
            LancelotPerk.Yank => $"трос дёргает врага к Ланселоту на {LancelotValue(r.YankDistance)}",
            LancelotPerk.Bounce => $"отскакивает во второго врага в пределах {LancelotValue(r.BounceRange)}: {LancelotDamage(u, r.BounceMultiplier)}",
            LancelotPerk.Explode => $"двойник взрывается в радиусе {LancelotValue(r.BlastRadius)}",
            _ => null,
        };

        static string DescribeLancelotSweep(Ability a, Unit u)
        {
            if (!(a is LancelotClubSweep s)) return null;
            var prop = LancelotD.Of(u) is LancelotD d && d.Weapon == LancelotWeapon.Club ? d.ClubStats : null;
            var text = DescriptionBlocks.Create().Summary("Шагает к курсору и широко взмахивает предметом: бьёт и отбрасывает всех перед собой.");
            if (prop != null)
                text.Stat("Урон", LancelotDamage(u, prop.DamageMultiplier))
                    .Stat("Область", LancelotReach(prop.Reach, prop.Angle))
                    .Stat("Контроль", LancelotPush(prop.Knockback));
            else
                text.Stat("Урон и область", "зависят от предмета: длинный бьёт шире, тяжёлый сильнее, лёгкий быстрее");
            return text
                .Stat("Шаг", $"до {LancelotValue(s.StepDistance)}, врагов насквозь не проходит")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotVault(Ability a, Unit u)
        {
            if (!(a is LancelotClubVault s)) return null;
            float radius = s.AreaHintFor(u);
            return DescriptionBlocks.Create()
                .Summary("Перепрыгивает врагов и стены, опираясь на предмет, и бьёт им в точку у курсора.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} всем " + (radius > 0f ? $"в радиусе {LancelotValue(radius)}" : "в точке удара"))
                .Stat("Прыжок", $"достаёт до {LancelotValue(s.RangeHintFor(u))} от места прыжка")
                .Note((radius <= 0f ? "Фонарём, деревом или лавкой врага вплотную не достать: Ланселот его перепрыгнет. "
                    : s.MinDistance + LancelotClubVault.SlamReachFor(u) - radius > 100f ? "Врага вплотную не достаёт: Ланселот его перепрыгнет. " : "") + LancelotOnce)
                .ToString();
        }

        static LancelotPerk LancelotPerkOf(Unit u) => LancelotD.PerkOf(u);

        // The feature of the hero is shown only while their weapon is in hand.
        static string LancelotOwn(Unit u) => $"От героя: {LancelotHero(LancelotD.TrophyOf(u)?.SourceHero)}";

        static string DescribeLancelotCut(Ability a, Unit u)
        {
            if (!(a is LancelotTrophyCut s)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("Проносится сквозь врагов и разрезает каждого на пути.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}");
            if (LancelotPerkOf(u) == LancelotPerk.Return)
                text.Recast($"ПОВТОРНОЕ НАЖАТИЕ E · {LancelotHero(LancelotD.TrophyOf(u)?.SourceHero)}", $"На месте старта остаётся тень. Нажмите E ещё раз в течение {LancelotTime(s.Window)}, чтобы вернуться к ней.");
            if (LancelotPerkOf(u) == LancelotPerk.Vanish) text.Stat(LancelotOwn(u), "во время рывка Ланселота не видно, но попасть по нему можно");
            return text.Note(LancelotOnce).ToString();
        }

        static string DescribeLancelotKnife(Ability a, Unit u)
        {
            if (!(a is LancelotKnifeStep s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Короткий рывок сквозь врагов, который можно сделать два раза подряд.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} за каждый рывок")
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Recast("ПОВТОРНОЕ НАЖАТИЕ E", $"В течение {LancelotTime(s.Window)} после первого рывка можно сделать второй, в любую сторону.")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotSlam(Ability a, Unit u)
        {
            if (!(a is LancelotHeavySlam s)) return null;
            bool launches = LancelotPerkOf(u) == LancelotPerk.Launch;
            var text = DescriptionBlocks.Create()
                .Summary("Бросается к курсору и обрушивает клинок на всех вокруг себя.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} в радиусе {LancelotValue(s.SlamRadius)}")
                .Stat("Рывок", $"дальность до {LancelotValue(s.Distance)}");
            if (launches) text.Stat(LancelotOwn(u), $"вместо отбрасывания подбрасывает врагов на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.LaunchDuration))}");
            else text.Stat("Контроль", LancelotPush(s.Knockback));
            if (LancelotPerkOf(u) == LancelotPerk.Beat)
                text.Recast($"ПОВТОРНОЕ НАЖАТИЕ E · {LancelotHero(LancelotD.TrophyOf(u)?.SourceHero)}", $"Нажмите E ещё раз, когда клинок вспыхнет, и удар повторится: ещё {LancelotDamage(u, s.BeatMultiplier)}. Слишком раннее или позднее нажатие не сработает.");
            return text.Note(LancelotOnce).ToString();
        }

        static string DescribeLancelotReel(Ability a, Unit u)
        {
            if (!(a is LancelotReel s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Бросает оружие на тросе в сторону курсора и притягивается к нему, задевая всех на пути.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Полёт", $"дальность до {LancelotValue(s.Distance)}, стены останавливают")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotRam(Ability a, Unit u)
        {
            if (!(a is LancelotRam s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Несётся вперёд и толкает врагов перед собой до конца рывка.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Об стену", LancelotStun(s.WallStun))
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotSlide(Ability a, Unit u)
        {
            if (!(a is LancelotSlideShot s)) return null;
            var text = DescriptionBlocks.Create()
                .Summary("Скользит к курсору и сам стреляет в ближайшего видимого врага. От пули можно увернуться.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Выстрел", $"дальность {LancelotValue(s.ShotDistance)}")
                .Stat("Скольжение", $"дальность до {LancelotValue(s.Distance)}");
            if (LancelotPerkOf(u) == LancelotPerk.Reload) text.Stat(LancelotOwn(u), $"попадание сокращает перезарядку D на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(s.Reload))}");
            return text.Note(LancelotOnce).ToString();
        }

        static string DescribeLancelotDouble(Ability a, Unit u)
        {
            if (!(a is LancelotDoubleRush s)) return null;
            var text = DescriptionBlocks.Create()
                .Summary($"Бросается вперёд и бьёт первого врага на пути. Если попал, через {LancelotTime(s.EchoDelay)} туда же бьёт тёмный двойник.")
                .Stat("Рывок", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность {LancelotValue(s.Distance)}")
                .Stat("Двойник", $"{LancelotDamage(u, s.EchoMultiplier)} всем в радиусе {LancelotValue(s.EchoRadius)}");
            string own = LancelotPerkOf(u) switch
            {
                LancelotPerk.Shove => $"удар двойника: {LancelotPush(s.ShoveDistance)}",
                LancelotPerk.Hold => "враг оглушён от рывка до удара двойника",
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
                .Summary("Брошенный гарпун застрял во враге. Повторное нажатие R рывком переносит Ланселота к нему. Урона не наносит.")
                .ToString();
        }
    }
}
