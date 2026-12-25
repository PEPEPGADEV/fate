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
        static readonly AbilityVisual LancelotSweepVis = LancelotVis("sweep", "Предмет · Взмах", DescribeLancelotSweep);
        static readonly AbilityVisual LancelotVaultVis = LancelotVis("vault", "Предмет · Прыжок с опорой", DescribeLancelotVault);
        static readonly AbilityVisual LancelotCutVis = LancelotVis("cut", "Украденный меч · Разрез насквозь", DescribeLancelotCut);
        static readonly AbilityVisual LancelotKnifeVis = LancelotVis("knife", "Украденный нож · Два коротких рывка", DescribeLancelotKnife);
        static readonly AbilityVisual LancelotSlamVis = LancelotVis("slam", "Украденный тяжёлый клинок · Обрушение", DescribeLancelotSlam);
        static readonly AbilityVisual LancelotReelVis = LancelotVis("reel", "Украденное оружие на тросе · Полёт", DescribeLancelotReel);
        static readonly AbilityVisual LancelotRamVis = LancelotVis("ram", "Украденная бита · Таран", DescribeLancelotRam);
        static readonly AbilityVisual LancelotSlideVis = LancelotShot("slide", "Украденный револьвер · Скольжение с выстрелом", DescribeLancelotSlide, bullet: true);
        static readonly AbilityVisual LancelotDoubleVis = LancelotVis("double", "Тёмный двойник · Рывок", DescribeLancelotDouble);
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

        const string LancelotOnce = "Одно применение за каждое взятое оружие.", LancelotTwice = "«Рыцарь-вор»: приём можно применить два раза.";

        static string DescribeLancelotThunder(Ability a, Unit u)
        {
            if (!(a is LancelotThunder s)) return null;
            float strength = u?.Strength ?? 0f;
            return DescriptionBlocks.Create()
                .Summary("Приём Зеницу: рывок сквозь врагов, который можно зарядить. Удерживайте Q, чтобы копить силу, и отпустите, чтобы сорваться с места.")
                .Stat("Урон", DescriptionBlocks.DamageRange(strength * s.MinDamageMultiplier, strength * s.MaxDamageMultiplier,
                    $"{DescriptionBlocks.Num(s.MinDamageMultiplier)}–{DescriptionBlocks.Num(s.MaxDamageMultiplier)} × СИЛ", false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val($"{DescriptionBlocks.Num(s.MinDistance, "0")}–{DescriptionBlocks.Num(s.MaxDistance, "0")}")}")
                .Stat("Полный заряд", LancelotTime(s.CastTime))
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotHomeRun(Ability a, Unit u)
        {
            if (!(a is LancelotHomeRun s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Стальной Биты: размашистый удар, который далеко отбрасывает врагов и отбивает их снаряды.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Область", LancelotReach(s.Reach, s.Angle))
                .Stat("Контроль", LancelotPush(s.Knockback))
                .Stat("Снаряды", $"отбивает до {DescriptionBlocks.Guard($"LVL {s.EffectiveCombatLevel(u)}")} включительно")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotPalm(Ability a, Unit u)
        {
            if (!(a is LancelotPalm s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Ли Шувэня: бросается вперёд и бьёт ладонью первого врага на пути. Если врага отбросило в стену, он получает ещё один удар и оглушение.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Контроль", LancelotPush(s.Knockback))
                .Stat("Об стену", $"ещё {LancelotDamage(u, s.WallMultiplier)} · {LancelotStun(s.WallStun)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotDrag(Ability a, Unit u)
        {
            if (!(a is LancelotDrag s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Рикардо: хватает ближайшего врага перед собой, тащит его вперёд и бьёт три раза. Последний удар отбрасывает.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier * 2f + s.LastMultiplier)} {DescriptionBlocks.Muted("за все три удара")}")
                .Stat("Захват", LancelotReach(s.Reach, s.Angle))
                .Stat("Протаскивание", $"на {LancelotValue(s.DragDistance)}, враг всё это время оглушён")
                .Stat("Последний удар", LancelotPush(s.Knockback))
                .Note("Если оглушить Ланселота, враг сразу освобождается. Враг, которого нельзя схватить, получает только первый удар. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotRift(Ability a, Unit u)
        {
            if (!(a is LancelotRift s)) return null;
            return DescriptionBlocks.Create()
                .Summary($"Приём Бруно: проносится сквозь врагов и стены. Через {DescriptionBlocks.Sec(s.RipDelay)} каждого задетого врага бьют чёрные молнии.")
                .Stat("Рывок", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность {LancelotValue(s.Distance)}")
                .Stat("Молнии", $"{LancelotValue(s.RipCount)} удара по {LancelotDamage(u, s.RipMultiplier)}")
                .Note("Если враг развеет метку, молнии не ударят. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotPage(Ability a, Unit u)
        {
            if (!(a is LancelotPage s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Рохана: вырывает страницу из ближайшего врага перед собой. Одно его случайное умение (Q, W, E или R) на время перестаёт работать.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Область", LancelotReach(s.Reach, s.Angle))
                .Stat("Умение не работает", DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.DisableDuration)))
                .Note("Враг может развеять этот эффект. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotTouch(Ability a, Unit u)
        {
            if (!(a is LancelotTouch s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Киры: касание превращает ближайшего врага перед собой в бомбу.")
                .Stat("Касание", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Область", LancelotReach(s.Reach, s.Angle))
                .Recast("ПОВТОРНОЕ НАЖАТИЕ Q · ВЗРЫВ", $"В течение {LancelotTime(s.FuseDuration)} взрывает врага на любом расстоянии: {LancelotDamage(u, s.BlastMultiplier)} ему и всем его союзникам в радиусе {LancelotValue(s.BlastRadius)}. Работает, даже если оружия в руках уже нет, но не во время «Безумия» (G).")
                .Note("Если не нажать Q вовремя или враг развеет бомбу, взрыва не будет. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotShadow(Ability a, Unit u)
        {
            if (!(a is LancelotShadow s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Икки: посылает вперёд чёрную тень. Сама тень урона не наносит, стены её останавливают.")
                .Stat("Тень", $"дальность {LancelotValue(s.Distance)} · исчезает через {LancelotTime(s.Window)}")
                .Recast("ПОВТОРНОЕ НАЖАТИЕ Q · РАЗРЕЗ", $"Ланселот появляется на месте тени и бьёт всех в радиусе {LancelotValue(s.CutRadius)}: {LancelotDamage(u, s.DamageMultiplier)}. Нажать можно и пока тень бежит.")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotAmbush(Ability a, Unit u)
        {
            if (!(a is LancelotAmbush s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Окады: исчезает, появляется чуть дальше курсора и сразу режет обратно, в сторону места, откуда исчез. Цельтесь во врага, чтобы ударить его со спины.")
                .Stat("Урон", $"{LancelotDamage(u, s.DamageMultiplier)} всем на пути")
                .Stat("Перемещение", $"дальность до {LancelotValue(s.Distance)}")
                .Stat("Разрез", $"длина {LancelotValue(s.CutLength)}")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotWeb(Ability a, Unit u)
        {
            if (!(a is LancelotWeb s)) return null;
            return DescriptionBlocks.Create()
                .Summary($"Приём Тоно Шики: прыгает к курсору до первого врага и покрывает это место сетью из {LancelotValue(s.HitCount)} порезов. Порезы остаются на месте, из них можно выйти.")
                .Stat("Урон", $"{LancelotDamage(u, s.HitCount * s.DamageMultiplier)} {DescriptionBlocks.Muted($"за все порезы, {s.HitCount} × {DescriptionBlocks.Num(s.DamageMultiplier)} × СИЛ")}")
                .Stat("Прыжок", $"дальность до {LancelotValue(s.Distance)}")
                .Stat("Порезы", $"в радиусе {LancelotValue(s.WebRadius)} в течение {LancelotTime(s.HitCount * s.HitInterval)}")
                .Note("Если оглушить или отбросить Ланселота, порезы прекратятся. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotPass(Ability a, Unit u)
        {
            if (!(a is LancelotPass s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Валенсины: проносится сквозь врагов и может тут же пронестись обратно.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Рывок", $"дальность {LancelotValue(s.Distance)}")
                .Recast("ПОВТОРНОЕ НАЖАТИЕ Q · ОБРАТНО", $"В течение {LancelotTime(s.Window)} проносится назад: {LancelotDamage(u, s.ReturnMultiplier)}. Если нажать в момент, когда клинок вспыхнет, урон больше на {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(s.BeatBonus)} × СИЛ")}.")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotTriple(Ability a, Unit u)
        {
            if (!(a is LancelotTriple s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Лэй Хэна: три тяжёлых разреза подряд с шагом вперёд между ними. Последний подбрасывает врагов.")
                .Stat("Суммарный урон", LancelotDamage(u, s.DamageMultiplier * (s.HitCount - 1) + s.LastMultiplier))
                .Stat("Первые два", $"по {LancelotDamage(u, s.DamageMultiplier)}")
                .Stat("Третий", $"{LancelotDamage(u, s.LastMultiplier)} · подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.LaunchDuration))}")
                .Stat("Область", LancelotReach(s.Reach, s.Angle))
                .Note("Если оглушить или отбросить Ланселота, оставшихся разрезов не будет. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotHarpoon(Ability a, Unit u)
        {
            if (!(a is LancelotHarpoon s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Веспы: бросает гарпун. Он застревает в первом враге, в стене или в земле. Из врага гарпун не выпадает и движется вместе с ним.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Бросок", $"дальность {LancelotValue(s.Distance)}")
                .Recast("ПОВТОРНОЕ НАЖАТИЕ Q · ПОЛЁТ", $"В течение {LancelotTime(s.Window)} Ланселот рывком летит к гарпуну и бьёт всех на пути: {LancelotDamage(u, s.FlyMultiplier)}.")
                .Note(LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotWire(Ability a, Unit u)
        {
            if (!(a is LancelotWire s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Хэя: бросает кинжал на тросе. Он цепляет первого врага и не даёт ему отойти дальше от Ланселота, подойти ближе враг может.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Бросок", $"дальность {LancelotValue(s.Distance)}")
                .Stat("Трос держит", DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.HoldDuration)))
                .Recast("ПОВТОРНОЕ НАЖАТИЕ Q · РЫВОК ТРОСА", $"Пока трос держит, рывком подтягивает врага вплотную к Ланселоту: {LancelotDamage(u, s.PullMultiplier)}.")
                .Note("Враг может развеять трос. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotRicochet(Ability a, Unit u)
        {
            if (!(a is LancelotRicochet s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Приём Билли: пуля летит к курсору сквозь врагов, а оттуда отскакивает в ближайшего видимого врага. От стены она отскакивает так же.")
                .Stat("Пуля", $"{LancelotDamage(u, s.DamageMultiplier)} · дальность до {LancelotValue(s.Distance)}")
                .Stat("Рикошет", $"{LancelotDamage(u, s.RicochetMultiplier)} врагу в радиусе {LancelotValue(s.RicochetRange)} от точки отскока")
                .Note($"Чтобы попасть в одного врага дважды, цельтесь ему за спину: точка отскока должна быть не ближе {LancelotValue(s.RepeatDistance)} от него. " + LancelotOnce)
                .ToString();
        }

        static string DescribeLancelotThrust(Ability a, Unit u)
        {
            if (!(a is LancelotThrust s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Прямой выпад, который бьёт всех врагов на линии. Этот приём дают герои, для которых ещё не сделан свой.")
                .Stat("Урон", LancelotDamage(u, s.DamageMultiplier))
                .Stat("Область", $"полоса длиной {LancelotValue(s.Length)} и шириной {LancelotValue(s.Width)}")
                .Note(LancelotOnce)
                .ToString();
        }
    }
}
