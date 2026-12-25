using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal static AbilityVisual ResolveLancelotAbility(Ability ability) => ability switch
        {
            Core.LancelotQ _ => LancelotQVis,
            Core.LancelotE _ => LancelotEVis,
            Core.LancelotD d => LancelotDVisFor(d),
            Core.LancelotW _ => LancelotWVis,
            Core.LancelotR r => r.FlyingWeapon == LancelotWeapon.Trophy ? LancelotRTrophyVis : r.FlyingWeapon == LancelotWeapon.Rifle ? LancelotRRifleVis : LancelotRVis,
            Core.LancelotClubSweep _ => LancelotSweepVis,
            Core.LancelotClubVault _ => LancelotVaultVis,
            Core.LancelotTrophyCut _ => LancelotCutVis,
            Core.LancelotKnifeStep _ => LancelotKnifeVis,
            Core.LancelotHeavySlam _ => LancelotSlamVis,
            Core.LancelotReel _ => LancelotReelVis,
            Core.LancelotRam _ => LancelotRamVis,
            Core.LancelotSlideShot _ => LancelotSlideVis,
            Core.LancelotDoubleRush _ => LancelotDoubleVis,
            Core.LancelotHurl _ => LancelotHurlVis,
            Core.LancelotReelIn _ => LancelotReelInVis,
            Core.LancelotThunder _ => LancelotThunderVis,
            Core.LancelotHomeRun _ => LancelotHomeRunVis,
            Core.LancelotPalm _ => LancelotPalmVis,
            Core.LancelotDrag _ => LancelotDragVis,
            Core.LancelotRift _ => LancelotRiftVis,
            Core.LancelotPage _ => LancelotPageVis,
            Core.LancelotTouch _ => LancelotTouchVis,
            Core.LancelotShadow _ => LancelotShadowVis,
            Core.LancelotAmbush _ => LancelotAmbushVis,
            Core.LancelotWeb _ => LancelotWebVis,
            Core.LancelotPass _ => LancelotPassVis,
            Core.LancelotTriple _ => LancelotTripleVis,
            Core.LancelotHarpoon _ => LancelotHarpoonVis,
            Core.LancelotWire _ => LancelotWireVis,
            Core.LancelotRicochet _ => LancelotRicochetVis,
            Core.LancelotThrust _ => LancelotThrustVis,
            _ => ResolveLancelotGun(ability),
        };

        static AbilityVisual LancelotVis(string icon, string title, System.Func<Ability, Unit, string> describe) => new AbilityVisual
        {
            Icon = "Hud/lancelot_" + icon,
            Title = title,
            Describe = a => describe(a, null),
            DescribeWithUnit = (a, u) => a is LancelotTechnique { Button: LancelotButton.Hit } && LancelotD.Of(u)?.HasRepeat == true ? describe(a, u)?.Replace(LancelotOnce, LancelotTwice) : describe(a, u),
        };

        // The stolen weapon D takes now, told every frame by the view of the own hero.
        static int lancelotStolenFrom = -1, lancelotStolenFrame = -1;
        static AbilityVisual lancelotStolenVis;

        internal static void PreviewLancelotD(int ownerId, string icon)
        {
            if (string.IsNullOrEmpty(icon)) return;
            lancelotStolenFrom = ownerId;
            lancelotStolenFrame = Time.frameCount;
            if (lancelotStolenVis?.Icon != icon)
                lancelotStolenVis = new AbilityVisual { Icon = icon, Title = "Knight of Owner · Украденное оружие", Describe = LancelotDVis.Describe, DescribeWithUnit = LancelotDVis.DescribeWithUnit };
        }

        static AbilityVisual LancelotDVisFor(LancelotD d) => lancelotStolenFrom >= 0 && Time.frameCount - lancelotStolenFrame <= 1 && d.Weapon == LancelotWeapon.None
            && (d.StolenOwnerId == lancelotStolenFrom || d.ReserveOwnerId == lancelotStolenFrom) ? lancelotStolenVis : LancelotDVis;

        static readonly AbilityVisual LancelotQVis = LancelotGrab();
        static readonly AbilityVisual LancelotEVis = LancelotVis("e", "Сбить и подмять", DescribeLancelotE);
        static readonly AbilityVisual LancelotDVis = LancelotVis("d", "Knight of Owner", DescribeLancelotD);
        static readonly AbilityVisual LancelotWVis = LancelotVis("w", "Перехват", DescribeLancelotW);
        static readonly AbilityVisual LancelotSweepVis = LancelotVis("sweep", "Дубина · Взмах", DescribeLancelotSweep);
        static readonly AbilityVisual LancelotVaultVis = LancelotVis("vault", "Дубина · Прыжок с опорой", DescribeLancelotVault);
        static readonly AbilityVisual LancelotCutVis = LancelotVis("cut", "Трофей · Разрез насквозь", DescribeLancelotCut);
        static readonly AbilityVisual LancelotKnifeVis = LancelotVis("knife", "Трофей · Два коротких рывка", DescribeLancelotKnife);
        static readonly AbilityVisual LancelotSlamVis = LancelotVis("slam", "Трофей · Обрушение", DescribeLancelotSlam);
        static readonly AbilityVisual LancelotReelVis = LancelotVis("reel", "Трофей · Полёт на тросе", DescribeLancelotReel);
        static readonly AbilityVisual LancelotRamVis = LancelotVis("ram", "Трофей · Таран", DescribeLancelotRam);
        static readonly AbilityVisual LancelotSlideVis = LancelotShot("slide", "Трофей · Скольжение с выстрелом", DescribeLancelotSlide, bullet: true);
        static readonly AbilityVisual LancelotDoubleVis = LancelotVis("double", "Трофей · Рывок с двойником", DescribeLancelotDouble);
        static readonly AbilityVisual LancelotHurlVis = LancelotHurled();
        static readonly AbilityVisual LancelotReelInVis = LancelotVis("reelin", "Полёт к гарпуну", DescribeLancelotReelIn);
        static readonly AbilityVisual LancelotThunderVis = LancelotVis("thunder", "Украденный приём · Громовой рывок", DescribeLancelotThunder);
        static readonly AbilityVisual LancelotHomeRunVis = LancelotVis("homerun", "Украденный приём · Хоумран", DescribeLancelotHomeRun);
        static readonly AbilityVisual LancelotPalmVis = LancelotVis("palm", "Украденный приём · Удар ладонью", DescribeLancelotPalm);
        static readonly AbilityVisual LancelotDragVis = LancelotVis("drag", "Украденный приём · Захват и три удара", DescribeLancelotDrag);
        static readonly AbilityVisual LancelotRiftVis = LancelotVis("rift", "Украденный приём · Чёрная молния", DescribeLancelotRift);
        static readonly AbilityVisual LancelotPageVis = LancelotVis("page", "Украденный приём · Вырванная страница", DescribeLancelotPage);
        static readonly AbilityVisual LancelotTouchVis = LancelotVis("touch", "Украденный приём · Живая бомба", DescribeLancelotTouch);
        static readonly AbilityVisual LancelotShadowVis = LancelotVis("shadow", "Украденный приём · Бегущая тень", DescribeLancelotShadow);
        static readonly AbilityVisual LancelotAmbushVis = LancelotVis("ambush", "Украденный приём · Разрез со спины", DescribeLancelotAmbush);
        static readonly AbilityVisual LancelotWebVis = LancelotVis("web", "Украденный приём · Семнадцать порезов", DescribeLancelotWeb);
        static readonly AbilityVisual LancelotPassVis = LancelotVis("pass", "Украденный приём · Туда и обратно", DescribeLancelotPass);
        static readonly AbilityVisual LancelotTripleVis = LancelotVis("triple", "Украденный приём · Три тяжёлых разреза", DescribeLancelotTriple);
        static readonly AbilityVisual LancelotHarpoonVis = LancelotShot("vespa", "Украденный приём · Гарпун", DescribeLancelotHarpoon, bullet: false);
        static readonly AbilityVisual LancelotWireVis = LancelotShot("hei", "Украденный приём · Кинжал на тросе", DescribeLancelotWire, bullet: false);
        static readonly AbilityVisual LancelotRicochetVis = LancelotShot("billy", "Украденный приём · Рикошет", DescribeLancelotRicochet, bullet: true);
        static readonly AbilityVisual LancelotThrustVis = LancelotVis("thrust", "Украденный приём · Чёрный меч", DescribeLancelotThrust);
        static readonly AbilityVisual LancelotRVis = LancelotThrow(pole: true);
        static readonly AbilityVisual LancelotRTrophyVis = LancelotThrow(pole: false);

        static AbilityVisual LancelotShot(string icon, string title, System.Func<Ability, Unit, string> describe, bool bullet)
        {
            var visual = LancelotVis(icon, title, describe);
            visual.ProjectileHeight = bullet ? LancelotLoadoutView.ShotHeight / WorldScale.MetersPerUnit : 110f;
            visual.DrawOwnedProjectile = (views, source, position, rotation, elapsed) =>
            {
                if (!(views.GetLoadoutView(source?.Id ?? -1) is LancelotLoadoutView view)) return;
                if (bullet) view.FlyBullet(views, position, rotation, elapsed);
                else view.FlyOnLine(position, rotation);
            };
            return visual;
        }

        static AbilityVisual LancelotGrab()
        {
            var visual = LancelotVis("q", "Хватка тросов", DescribeLancelotQ);
            visual.ProjectileHeight = 125f;
            visual.DrawOwnedProjectile = (views, source, position, rotation, elapsed) =>
            {
                if (views.GetLoadoutView(source?.Id ?? -1) is LancelotLoadoutView view) view.FlyCables(position);
            };
            return visual;
        }

        static AbilityVisual LancelotHurled()
        {
            var visual = LancelotVis("hurl", "Бросок с тросов", DescribeLancelotHurl);
            visual.ProjectileHeight = 130f;
            visual.DrawOwnedProjectile = (views, source, position, rotation, elapsed) =>
            {
                var hurl = LancelotHurl.Of(source);
                if (hurl == null || !LancelotHeld.DrawThrown(views.mapPropViews, hurl.Prop, position, rotation, elapsed)) LancelotHands.DrawThrown(true, position, rotation, elapsed);
            };
            return visual;
        }

        static AbilityVisual LancelotThrow(bool pole)
        {
            var visual = LancelotVis("r", "Отдать оружие", DescribeLancelotR);
            visual.ProjectileHeight = 110f;
            visual.DrawOwnedProjectile = (views, source, position, rotation, elapsed) =>
            {
                var r = LancelotR.Of(source);
                if (!pole && views.GetLoadoutView(source?.Id ?? -1) is LancelotLoadoutView view)
                {
                    view.TrailThrown(views, position, elapsed);
                    if (r != null && view.FlyDouble(views.GetUnitModelPrefab(r.FlyingTrophyOwnerId), position, rotation)) return;
                }
                if (r != null && (pole
                    ? LancelotHeld.DrawThrown(views.mapPropViews, r.FlyingProp, position, rotation, elapsed)
                    : LancelotHeld.DrawThrownTrophy(views.GetUnitModelPrefab(r.FlyingTrophyOwnerId), position, rotation, elapsed))) return;
                LancelotHands.DrawThrown(pole, position, rotation, elapsed);
            };
            return visual;
        }

        static string LancelotDamage(Unit u, float mult) =>
            DescriptionBlocks.Damage((u?.Strength ?? 0f) * mult, $"{DescriptionBlocks.Num(mult)} × СИЛ", isPure: false);

        static string LancelotValue(float value) => DescriptionBlocks.Val(DescriptionBlocks.Num(value, "0"));

        const string LancelotOnce = "Одно применение на каждое взятое оружие.", LancelotTwice = "«Рыцарь-вор»: приём срабатывает два раза.";

        static string DescribeLancelotThunder(Ability a, Unit u)
        {
            if (!(a is LancelotThunder s)) return null;
            float strength = u?.Strength ?? 0f;
            return DescriptionBlocks.Create()
                .Summary("Приём Зеницу. Удерживайте Q, чтобы зарядить рывок сквозь врагов, и отпустите, чтобы сорваться с места.")
                .Stat("Урон", DescriptionBlocks.DamageRange(strength * s.MinDamageMultiplier, strength * s.MaxDamageMultiplier,
                    $"{DescriptionBlocks.Num(s.MinDamageMultiplier)}–{DescriptionBlocks.Num(s.MaxDamageMultiplier)} × СИЛ", false))
                .Stat("Рывок", $"дальность {LancelotValue(s.MinDistance)}–{LancelotValue(s.MaxDistance)} · полный заряд {DescriptionBlocks.Sec(s.CastTime)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotHomeRun(Ability a, Unit u)
        {
            if (!(a is LancelotHomeRun s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Стальной Биты. Размашистый удар, который отбивает вражеские снаряды и далеко отправляет врагов.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Область", $"дальность {LancelotValue(s.Reach)} · дуга {LancelotValue(s.Angle)}°")
                .Stat("Отбрасывание", $"на {LancelotValue(s.Knockback)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotPalm(Ability a, Unit u)
        {
            if (!(a is LancelotPalm s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Ли Шувэня. Бросается вперёд и бьёт ладонью первого врага на пути. Удар отбрасывает его, а столкновение со стеной наносит дополнительный урон.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Отбрасывание", $"на {LancelotValue(s.Knockback)}")
                .Stat("Об стену", $"{LancelotDamage(u, s.WallMultiplier)} · {DescriptionBlocks.Ctrl("оглушение")} на {DescriptionBlocks.Sec(s.WallStun)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotDrag(Ability a, Unit u)
        {
            if (!(a is LancelotDrag s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Рикардо. Хватает ближайшего врага перед собой и тащит его вперёд, нанося три удара. Последний отбрасывает.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier * 2f + s.LastMultiplier)} {DescriptionBlocks.Muted("за три удара")}")
                .Stat("Захват", $"дальность {LancelotValue(s.Reach)} · дуга {LancelotValue(s.Angle)}°")
                .Stat("Протаскивание", $"на {LancelotValue(s.DragDistance)}, враг под {DescriptionBlocks.Ctrl("оглушением")}")
                .Note("Если прервать Ланселота, враг сразу освобождается. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotRift(Ability a, Unit u)
        {
            if (!(a is LancelotRift s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Бруно. Проносится сквозь стены и врагов. Через мгновение на каждом задетом по очереди расходятся чёрные молнии.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Молнии", $"{LancelotValue(s.RipCount)} × {LancelotDamage(u, s.RipMultiplier)} через {DescriptionBlocks.Sec(s.RipDelay)}")
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Note("Метку молний можно развеять. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotPage(Ability a, Unit u)
        {
            if (!(a is LancelotPage s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Рохана. Вырывает из ближайшего врага страницу: одно случайное умение из Q, W, E и R перестаёт работать.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Область", $"дальность {LancelotValue(s.Reach)} · дуга {LancelotValue(s.Angle)}°")
                .Stat("Умение отключено", $"на {DescriptionBlocks.Sec(s.DisableDuration)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotTouch(Ability a, Unit u)
        {
            if (!(a is LancelotTouch s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Киры. Касание превращает ближайшего врага в бомбу. Повторное нажатие Q взрывает её на любом расстоянии.")
                .Stat("Касание", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность {LancelotValue(s.Reach)} · дуга {LancelotValue(s.Angle)}°")
                .Stat("Взрыв", $"{LancelotDamage(u, s.BlastMultiplier)} в радиусе {LancelotValue(s.BlastRadius)}")
                .Stat("Время на подрыв", DescriptionBlocks.Sec(s.FuseDuration))
                .Note("Подрыв не тратит кнопку оружия и доступен, даже если оружия в руках уже нет. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotShadow(Ability a, Unit u)
        {
            if (!(a is LancelotShadow s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Икки. Вперёд бежит чёрная тень. Повторное нажатие Q переносит к ней Ланселота, и он разрезает всех вокруг.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Тень", $"дальность {LancelotValue(s.Distance)} · живёт {DescriptionBlocks.Sec(s.Window)}")
                .Stat("Разрез", $"в радиусе {LancelotValue(s.CutRadius)}")
                .Note("Тень урона не наносит, стены её останавливают. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotAmbush(Ability a, Unit u)
        {
            if (!(a is LancelotAmbush s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Окады. Исчезает, появляется позади выбранной точки, насколько хватает дальности, и сразу режет обратно.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Перемещение", $"дальность до {LancelotValue(s.Distance)}")
                .Stat("Разрез", $"длина {LancelotValue(s.CutLength)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotWeb(Ability a, Unit u)
        {
            if (!(a is LancelotWeb s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Тоно Шики. Прыгает вперёд до первого врага и покрывает место касания сетью порезов.")
                .Stat("Урон", $"{LancelotValue(s.HitCount)} × {LancelotDamage(u, s.DamageMultiplier)}")
                .Stat("Прыжок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Порезы", $"в радиусе {LancelotValue(s.WebRadius)} за {DescriptionBlocks.Sec(s.HitCount * s.HitInterval)}")
                .Note("Если прервать Ланселота, порезы прекратятся. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotPass(Ability a, Unit u)
        {
            if (!(a is LancelotPass s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Валенсины. Проносится сквозь врагов. Повторное нажатие Q проносит его обратно, а нажатие в момент вспышки на клинке усиливает второй удар.")
                .Stat("Туда", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Обратно", $"{LancelotDamage(u, s.ReturnMultiplier)} {DescriptionBlocks.Muted($"· +{DescriptionBlocks.Num(s.BeatBonus)} × СИЛ при нажатии во вспышку")}")
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Время на возврат", $"{DescriptionBlocks.Sec(s.Window)} · вспышка длится {DescriptionBlocks.Sec(s.BeatLength)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotTriple(Ability a, Unit u)
        {
            if (!(a is LancelotTriple s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Лэй Хэна. Три тяжёлых разреза, между которыми он шагает вперёд. Последний подбрасывает врагов.")
                .Stat("Первые два", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Третий", $"{LancelotDamage(u, s.LastMultiplier)} · {DescriptionBlocks.Ctrl("подбрасывание")} на {DescriptionBlocks.Sec(s.LaunchDuration)}")
                .Stat("Область", $"дальность {LancelotValue(s.Reach)} · дуга {LancelotValue(s.Angle)}°")
                .Stat("Шаг", $"по {LancelotValue(s.StepDistance)}, не проходит сквозь врагов")
                .Note("Если прервать Ланселота, оставшиеся разрезы не случатся. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotHarpoon(Ability a, Unit u)
        {
            if (!(a is LancelotHarpoon s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Веспы. Бросает гарпун, который застревает в первом враге или в земле. Повторное нажатие Q рывком несёт Ланселота к гарпуну.")
                .Stat("Бросок", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность {LancelotValue(s.Distance)}")
                .Stat("Полёт к гарпуну", $"{LancelotDamage(u, s.FlyMultiplier)} всем на пути")
                .Stat("Время на полёт", DescriptionBlocks.Sec(s.Window))
                .Note("Застрявший во враге гарпун движется вместе с ним. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotWire(Ability a, Unit u)
        {
            if (!(a is LancelotWire s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Хэя. Кинжал на тросе цепляет первого врага и не даёт ему отойти дальше. Повторное нажатие Q рывком подтягивает врага к Ланселоту.")
                .Stat("Бросок", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность {LancelotValue(s.Distance)}")
                .Stat("Трос", $"держит {DescriptionBlocks.Sec(s.HoldDuration)}")
                .Stat("Подтягивание", LancelotDamage(u, s.PullMultiplier))
                .Note("Трос можно развеять. Подойти ближе враг может, отойти нет. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotRicochet(Ability a, Unit u)
        {
            if (!(a is LancelotRicochet s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Билли. Пуля летит в выбранную точку сквозь врагов, а оттуда рикошетит в ближайшего врага.")
                .Stat("Пуля", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность до {LancelotValue(s.Distance)}")
                .Stat("Рикошет", $"{LancelotDamage(u, s.RicochetMultiplier)} · в радиусе {LancelotValue(s.RicochetRange)} от точки")
                .Note($"Уже пробитого врага рикошет достаёт, только если точка дальше {LancelotValue(s.RepeatDistance)} от него. От стен пуля тоже рикошетит. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotThrust(Ability a, Unit u)
        {
            if (!(a is LancelotThrust s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Прямой выпад отнятым оружием. Этот приём дают все герои, у которых пока нет своего.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Полоса", $"{LancelotValue(s.Length)} × {LancelotValue(s.Width)}")
                .Note(LancelotOnce)
                .ToString();
        }
    }
}