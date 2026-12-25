using Fbt.Core;

namespace Fbt.View
{
    // Lancelot's talent texts (the picture is in TalentVisuals.LancelotLake.cs).
    public static partial class TalentVisual
    {
        static bool TryGetLancelotTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                LancelotTalents.HeavyHand => "Тяжёлая рука",
                LancelotTalents.BlackPlate => "Чёрные латы",
                LancelotTalents.LongCables => "Длинные тросы",
                LancelotTalents.LivingVeins => "Живые вены",
                LancelotTalents.ColdEye => "Холодный глаз",
                LancelotTalents.BeastGrip => "Звериная хватка",
                LancelotTalents.BlackerThanBlack => "Чернее чёрного",
                LancelotTalents.FullMagazine => "Полный магазин",
                LancelotTalents.ThiefDebt => "Долг вора",
                LancelotTalents.EternalMastery => "Вечное мастерство",
                LancelotTalents.Unchained => "Сорвался с цепи",
                LancelotTalents.HurlPrey => "Швырнуть добычу",
                LancelotTalents.KnightThief => "Рыцарь-вор",
                LancelotTalents.BlackBeast => "Чёрный зверь",
                _ => null,
            };
            return title != null;
        }

        static string LhVal(float value, string format = "0.##") => DescriptionBlocks.Val(DescriptionBlocks.Num(value, format));

        static bool TryGetLancelotDescription(TalentNodeDef node, out string desc)
        {
            var text = DescriptionBlocks.Create();
            switch (node.Index)
            {
                case LancelotTalents.HeavyHand:
                    text.Summary($"{DescriptionBlocks.Val($"+{LancelotTalents.HeavyHandStrength:0}")} к Силе.");
                    break;
                case LancelotTalents.BlackPlate:
                    text.Summary($"{DescriptionBlocks.Val($"+{LancelotTalents.BlackPlateHealth:0}")} к максимальному здоровью и {DescriptionBlocks.Val($"+{LancelotTalents.BlackPlateSpeed:0}")} к скорости передвижения.");
                    break;
                case LancelotTalents.LongCables:
                    var d = LancelotD.FromData();
                    var q = LancelotQ.FromData();
                    text.AbilityIcon("D", "Hud/lancelot_d", "Knight of Owner").AbilityIcon("Q", "Hud/lancelot_q", "Q без оружия")
                        .Summary("Тросы достают дальше.")
                        .Stat("D", $"предмет в радиусе {LhVal(d.PropRadius + LancelotTalents.LongCablesProp)} вместо {DescriptionBlocks.Num(d.PropRadius)}")
                        .Stat("Q без оружия", $"дальность {LhVal(q.Distance + LancelotTalents.LongCablesGrab)} вместо {DescriptionBlocks.Num(q.Distance)}");
                    break;
                case LancelotTalents.LivingVeins:
                    text.AbilityIcon("D", "Hud/lancelot_d", "Knight of Owner")
                        .Summary($"Любое оружие живёт в руках {DescriptionBlocks.Sec(LancelotD.FromData().WeaponDuration + LancelotTalents.LivingVeinsTime)} вместо {DescriptionBlocks.Num(LancelotD.FromData().WeaponDuration)}.");
                    break;
                case LancelotTalents.ColdEye:
                    var w = LancelotW.FromData();
                    text.AbilityIcon("W", "Hud/lancelot_w", "Перехват")
                        .Summary("Стойка длится дольше, пойманный вблизи враг дольше не может действовать.")
                        .Stat("Стойка", $"{DescriptionBlocks.Sec(w.StanceDuration + LancelotTalents.ColdEyeStance)} вместо {DescriptionBlocks.Num(w.StanceDuration)}")
                        .Stat("Оглушение", $"{DescriptionBlocks.Sec(w.StaggerDuration + LancelotTalents.ColdEyeStagger)} вместо {DescriptionBlocks.Num(w.StaggerDuration)}");
                    break;
                case LancelotTalents.BeastGrip:
                    float grab = LancelotQ.FromData().Cooldown, stun = LancelotE.FromData().StunDuration;
                    text.AbilityIcon("Q", "Hud/lancelot_q", "Q без оружия").AbilityIcon("E", "Hud/lancelot_e", "E без оружия")
                        .Summary("Умения пустых рук чаще и тяжелее.")
                        .Stat("Q без оружия", $"перезарядка {DescriptionBlocks.Sec(grab - LancelotTalents.BeastGripCooldown)} вместо {DescriptionBlocks.Num(grab)}")
                        .Stat("E без оружия", $"{DescriptionBlocks.Ctrl("оглушение")} {DescriptionBlocks.Sec(stun + LancelotTalents.BeastGripStun)} вместо {DescriptionBlocks.Num(stun)}");
                    break;
                case LancelotTalents.BlackerThanBlack:
                    var fog = LancelotFog.FromData();
                    text.AbilityIcon("F", "Hud/lancelot_fog", "Туман")
                        .Summary("Туман приходит чаще и дольше прячет.")
                        .Stat("Перезарядка", $"{DescriptionBlocks.Sec(fog.Cooldown - LancelotTalents.BlackerCooldown)} вместо {DescriptionBlocks.Num(fog.Cooldown)}")
                        .Stat("Невидимость", $"{DescriptionBlocks.Sec(fog.InvisibleDuration + LancelotTalents.BlackerInvisible)} вместо {DescriptionBlocks.Num(fog.InvisibleDuration)}");
                    break;
                case LancelotTalents.FullMagazine:
                    var armory = LancelotArmory.FromData();
                    var burst = LancelotBurst.FromData();
                    var pierce = LancelotPierceShot.FromData();
                    text.AbilityIcon("T", "Hud/lancelot_armory", "Арсенал")
                        .Summary("Автомат и винтовка приходят чаще, и Q каждого из них сильнее.")
                        .Stat("Перезарядка T", $"{DescriptionBlocks.Sec(armory.Cooldown - LancelotTalents.FullMagazineCooldown)} вместо {DescriptionBlocks.Num(armory.Cooldown)}")
                        .Stat("Q автомата", $"{LhVal(burst.Shots + LancelotTalents.FullMagazineShots)} пуль вместо {burst.Shots}")
                        .Stat("Q винтовки", $"{LhVal(pierce.DamageMultiplier + LancelotTalents.FullMagazinePierce)} × СИЛ вместо {DescriptionBlocks.Num(pierce.DamageMultiplier)}");
                    break;

                case LancelotTalents.ThiefDebt:
                    text.AbilityIcon("R", "Hud/lancelot_r", "Отдать оружие").AbilityIcon("W", "Hud/lancelot_w", "Перехват")
                        .Summary("Украденное оружие, брошенное на R, попало в своего хозяина: вор отдал долг.")
                        .TalentPoints("yellow", "ДОЛГ ВОРА", "Hud/lancelot_r",
                            "W сразу готово.",
                            $"{DescriptionBlocks.Val($"+{LancelotTalents.DebtStrength:0}")} к Силе на {DescriptionBlocks.Sec(LancelotTalents.DebtDuration)}.")
                        .Note($"W не вернётся раньше, чем через {DescriptionBlocks.Sec(LancelotTalents.DebtCatchLock)} после удачного перехвата.");
                    break;
                case LancelotTalents.EternalMastery:
                    text.AbilityIcon("Q", "Hud/lancelot_sweep", "Q оружия").AbilityIcon("E", "Hud/lancelot_vault", "E оружия").AbilityIcon("R", "Hud/lancelot_r", "R оружия")
                        .Summary("Полный круг: Q, E и R одного и того же оружия, и все три попали по вражескому герою.")
                        .TalentPoints("yellow", "ВЕЧНОЕ МАСТЕРСТВО", "Hud/lancelot_onslaught",
                            $"{DescriptionBlocks.Val($"+{LancelotTalents.MasteryStrength:0}")} к Силе и {DescriptionBlocks.Val($"+{LancelotTalents.MasteryAgility:0}")} к Ловкости до конца раунда, до {LancelotTalents.MasteryMax} раз.",
                            $"Перезарядка комбы G меньше на {DescriptionBlocks.Sec(LancelotTalents.MasteryComboCut)}, до {LancelotTalents.MasteryMax} раз за одну перезарядку.",
                            $"Перезарядка T меньше на {DescriptionBlocks.Sec(LancelotTalents.MasteryArmoryCut)}, без ограничений.")
                        .Note("Уличные предметы, украденное оружие, автомат и винтовка считаются одинаково. У лёгких предметов нет E, ими круг не закрыть.");
                    break;
                case LancelotTalents.Unchained:
                    text.AbilityIcon("R", "Hud/lancelot_r", "Отдать оружие").AbilityIcon("E", "Hud/lancelot_e", "E без оружия")
                        .Summary("Бросок R любого оружия, попавший по вражескому герою, спускает зверя.")
                        .TalentPoints("yellow", "СОРВАЛСЯ С ЦЕПИ", "Hud/lancelot_e",
                            "E без оружия сразу готово, один раз за бросок.",
                            $"{DescriptionBlocks.Sec(LancelotTalents.UnchainedDuration)} его дальность {LhVal(LancelotTalents.UnchainedDistance)} вместо {DescriptionBlocks.Num(LancelotE.FromData().Distance)}.")
                        .Note("Для R автомата хватает одной пули, для R винтовки считается и взрыв. Новое оружие в руках снимает прибавку дальности.");
                    break;
                case LancelotTalents.HurlPrey:
                    var slam = LancelotQ.FromData();
                    text.AbilityIcon("E", "Hud/lancelot_e", "E без оружия").AbilityIcon("Q", "Hud/lancelot_q", "Q без оружия")
                        .Summary($"{DescriptionBlocks.Sec(LancelotTalents.PreyDuration)} после того, как E без оружия вбило врага в землю, Q без оружия само хватает этого врага и швыряет его к курсору. Целиться во врага не нужно.")
                        .Stat("Бросок", $"до {LhVal(LancelotTalents.PreyThrowDistance)} в сторону курсора")
                        .Stat("Урон", $"{LhVal(slam.DamageMultiplier)} × СИЛ при захвате · {LhVal(slam.SlamMultiplier)} × СИЛ всем в радиусе {LhVal(slam.SlamRadius)} от места падения")
                        .Stat("Об стену", $"ещё {LhVal(LancelotTalents.PreyWallMultiplier)} × СИЛ и {DescriptionBlocks.Ctrl("оглушение")} на {DescriptionBlocks.Sec(LancelotTalents.PreyWallStun)}")
                        .Note("Q можно нажать уже во время удара E. Если враг далеко, за стеной, не виден или его нельзя схватить, Q сработает как обычно.");
                    break;

                case LancelotTalents.KnightThief:
                    text.AbilityIcon("W", "Hud/lancelot_w", "Перехват").AbilityIcon("D", "Hud/lancelot_d", "Knight of Owner").AbilityIcon("Q", "Hud/lancelot_thunder", "Украденный приём")
                        .Summary("Последнее пойманное на W оружие остаётся его до конца раунда или до смерти. Новый перехват заменяет его.")
                        .TalentPoints("red", "ПАМЯТЬ ВОРА", "Hud/lancelot_d",
                            "D с пустыми руками: курсор ближе к предмету — берёт предмет, ближе к Ланселоту — украденное оружие. Рядом нет предметов: всегда оружие.",
                            "Значок D заранее показывает, что окажется в руках.",
                            "«Применение на себя» с D: украденное оружие сразу, где бы ни был курсор.")
                        .TalentPoints("red", "ПРИЁМ ДВАЖДЫ", "Hud/lancelot_thunder",
                            "Украденный приём на Q срабатывает два раза, если оружие поймано на W. Взятое из памяти на D работает один раз.",
                            $"Между двумя приёмами пауза {DescriptionBlocks.Sec(LancelotTalents.ThiefRepeatPause)}, лишние нажатия Q в это время не засчитываются.",
                            "У приёма с повторным нажатием одно срабатывание: весь приём вместе с повтором.")
                        .Note("Уличные предметы не запоминаются. Бросок R забирает и неиспользованный второй приём. На комбу G не влияет.");
                    break;
                case LancelotTalents.BlackBeast:
                    text.AbilityIcon("Q", "Hud/lancelot_q", "Q без оружия").AbilityIcon("E", "Hud/lancelot_e", "E без оружия")
                        .Summary("Без оружия он опаснее, чем с ним.")
                        .TalentPoints("red", "ПУСТЫЕ РУКИ", "Hud/lancelot_e",
                            $"Пока в руках ничего нет: {DescriptionBlocks.Val($"+{LancelotTalents.BeastStrength:0}")} к Силе и {DescriptionBlocks.Val($"+{LancelotTalents.BeastSpeed:0}")} к скорости передвижения.",
                            $"Q или E без оружия попало по вражескому герою, а второе из них на перезарядке: оно сразу готово. До {LancelotTalents.BeastMaxResets} раз, потом нужно взять любое оружие.")
                        .TalentPoints("red", "ОРУЖИЕ ЗА СПИНОЙ", "Hud/lancelot_w",
                            $"Пойманное на W с пустыми руками не падает в руку само, а ждёт на тросах до {DescriptionBlocks.Sec(LancelotTalents.BeastReserveWait)}. То же с запасным, когда руки освободились.",
                            "D забирает его раньше и не тратит перезарядку.")
                        .Note("В «Безумии» не действует. На комбу G не влияет.");
                    break;
                default:
                    desc = null;
                    return false;
            }
            desc = text.ToString();
            return true;
        }
    }
}
