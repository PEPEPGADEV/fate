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

        static string LancelotWas(float before, float after, string unit = "") =>
            DescriptionBlocks.Muted($"({DescriptionBlocks.Num(before)} → {DescriptionBlocks.Num(after)}{unit})");

        const string LancelotSec = "\u00A0с";

        static bool TryGetLancelotDescription(TalentNodeDef node, out string desc)
        {
            var text = DescriptionBlocks.Create();
            var q = LancelotQ.FromData();
            var e = LancelotE.FromData();
            var d = LancelotD.FromData();
            switch (node.Index)
            {
                case LancelotTalents.HeavyHand:
                    text.Summary("Увеличивает Силу. От неё зависит урон почти всех умений Ланселота.")
                        .Stat("Сила", DescriptionBlocks.Guard($"+{LancelotTalents.HeavyHandStrength:0}"));
                    break;
                case LancelotTalents.BlackPlate:
                    text.Summary("Ланселот становится живучее и быстрее.")
                        .Stat("Максимальное здоровье", DescriptionBlocks.Guard($"+{LancelotTalents.BlackPlateHealth:0}"))
                        .Stat("Скорость передвижения", DescriptionBlocks.Guard($"+{LancelotTalents.BlackPlateSpeed:0}"));
                    break;
                case LancelotTalents.LongCables:
                    text.AbilityIcon("D", "Hud/lancelot_d", "Knight of Owner").AbilityIcon("Q", "Hud/lancelot_q", "Q с пустыми руками")
                        .Summary("Тросы достают дальше: D находит более далёкие предметы, а Q с пустыми руками хватает врага с большего расстояния.")
                        .Stat("D, поиск предмета", $"{DescriptionBlocks.Guard($"+{LancelotTalents.LongCablesProp:0}")} к радиусу {LancelotWas(d.PropRadius, d.PropRadius + LancelotTalents.LongCablesProp)}")
                        .Stat("Q, захват", $"{DescriptionBlocks.Guard($"+{LancelotTalents.LongCablesGrab:0}")} к дальности {LancelotWas(q.Distance, q.Distance + LancelotTalents.LongCablesGrab)}");
                    break;
                case LancelotTalents.LivingVeins:
                    text.AbilityIcon("D", "Hud/lancelot_d", "Knight of Owner").AbilityIcon("W", "Hud/lancelot_w", "Перехват").AbilityIcon("T", "Hud/lancelot_armory", "Чёрный арсенал")
                        .Summary("Любое оружие дольше остаётся в руках: уличный предмет, украденное оружие, автомат и винтовка.")
                        .Stat("Время в руках", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(LancelotTalents.LivingVeinsTime)}")} {LancelotWas(d.WeaponDuration, d.WeaponDuration + LancelotTalents.LivingVeinsTime, LancelotSec)}");
                    break;
                case LancelotTalents.ColdEye:
                    var w = LancelotW.FromData();
                    text.AbilityIcon("W", "Hud/lancelot_w", "Перехват")
                        .Summary("Умение врага легче поймать, а пойманный враг дольше оглушён.")
                        .Stat("Стойка", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(LancelotTalents.ColdEyeStance)}")} {LancelotWas(w.StanceDuration, w.StanceDuration + LancelotTalents.ColdEyeStance, LancelotSec)}")
                        .Stat("Оглушение", $"{DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(LancelotTalents.ColdEyeStagger)}")} {LancelotWas(w.StaggerDuration, w.StaggerDuration + LancelotTalents.ColdEyeStagger, LancelotSec)}");
                    break;
                case LancelotTalents.BeastGrip:
                    text.AbilityIcon("Q", "Hud/lancelot_q", "Q с пустыми руками").AbilityIcon("E", "Hud/lancelot_e", "E с пустыми руками")
                        .Summary("Усиливает Q и E с пустыми руками.")
                        .Stat("Q, перезарядка", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(LancelotTalents.BeastGripCooldown)}")} {LancelotWas(q.Cooldown, q.Cooldown - LancelotTalents.BeastGripCooldown, LancelotSec)}")
                        .Stat("E, оглушение", $"{DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(LancelotTalents.BeastGripStun)}")} {LancelotWas(e.StunDuration, e.StunDuration + LancelotTalents.BeastGripStun, LancelotSec)}");
                    break;
                case LancelotTalents.BlackerThanBlack:
                    var fog = LancelotFog.FromData();
                    text.AbilityIcon("F", "Hud/lancelot_fog", "Ради чьей-то славы")
                        .Summary("F можно применять чаще, а невидимость длится дольше.")
                        .Stat("Перезарядка", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(LancelotTalents.BlackerCooldown)}")} {LancelotWas(fog.Cooldown, fog.Cooldown - LancelotTalents.BlackerCooldown, LancelotSec)}")
                        .Stat("Невидимость", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(LancelotTalents.BlackerInvisible)}")} {LancelotWas(fog.InvisibleDuration, fog.InvisibleDuration + LancelotTalents.BlackerInvisible, LancelotSec)}");
                    break;
                case LancelotTalents.FullMagazine:
                    var armory = LancelotArmory.FromData();
                    var burst = LancelotBurst.FromData();
                    var pierce = LancelotPierceShot.FromData();
                    text.AbilityIcon("T", "Hud/lancelot_armory", "Чёрный арсенал").AbilityIcon("Q", "Hud/lancelot_burst", "Q автомата").AbilityIcon("Q", "Hud/lancelot_pierce", "Q винтовки")
                        .Summary("T можно применять чаще, а Q автомата и Q винтовки наносят больше урона.")
                        .Stat("T, перезарядка", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(LancelotTalents.FullMagazineCooldown)}")} {LancelotWas(armory.Cooldown, armory.Cooldown - LancelotTalents.FullMagazineCooldown, LancelotSec)}")
                        .Stat("Q автомата", $"{DescriptionBlocks.Accent($"+{LancelotTalents.FullMagazineShots}")} пули в очереди {LancelotWas(burst.Shots, burst.Shots + LancelotTalents.FullMagazineShots)}")
                        .Stat("Q винтовки", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(LancelotTalents.FullMagazinePierce)} × СИЛ")} урона {LancelotWas(pierce.DamageMultiplier, pierce.DamageMultiplier + LancelotTalents.FullMagazinePierce)}");
                    break;

                case LancelotTalents.ThiefDebt:
                    text.AbilityIcon("R", "Hud/lancelot_r", "Отдать оружие").AbilityIcon("W", "Hud/lancelot_w", "Перехват")
                        .Summary("Верните украденное оружие хозяину: поймайте умение врага на W, а потом попадите в этого же врага его оружием, брошенным на R.")
                        .TalentPoints("yellow", "НАГРАДА ЗА ПОПАДАНИЕ", "Hud/lancelot_r",
                            "Перезарядка W сбрасывается, можно красть снова.",
                            $"{DescriptionBlocks.Guard($"+{LancelotTalents.DebtStrength:0}")} к Силе на {DescriptionBlocks.Sec(LancelotTalents.DebtDuration)}.")
                        .Note($"Между двумя удачными перехватами всегда проходит не меньше {DescriptionBlocks.Sec(LancelotTalents.DebtCatchLock)}. Если бросить быстрее, W станет готово, когда это время выйдет.");
                    break;
                case LancelotTalents.EternalMastery:
                    text.AbilityIcon("Q", "Hud/lancelot_sweep", "Q оружия").AbilityIcon("E", "Hud/lancelot_vault", "E оружия").AbilityIcon("R", "Hud/lancelot_r", "R оружия")
                        .Summary("Попадите по вражеским героям Q и E одного и того же оружия, а потом его броском R. За каждое такое оружие Ланселот получает награду.")
                        .TalentPoints("yellow", "НАГРАДА ЗА ТРИ ПОПАДАНИЯ", "Hud/lancelot_onslaught",
                            $"{DescriptionBlocks.Guard($"+{LancelotTalents.MasteryStrength:0}")} к Силе и {DescriptionBlocks.Guard($"+{LancelotTalents.MasteryAgility:0}")} к Ловкости до конца раунда. Складывается до {LancelotTalents.MasteryMax} раз.",
                            $"Перезарядка T меньше на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(LancelotTalents.MasteryArmoryCut))}.",
                            $"Перезарядка комбо G меньше на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(LancelotTalents.MasteryComboCut))}, не больше {LancelotTalents.MasteryMax} раз между двумя применениями G.")
                        .Note("Подходит любое оружие: уличный предмет, украденное, автомат или винтовка. Лёгкие предметы (урна, шина, ящик, конус, люк) не подходят, у них нет E.");
                    break;
                case LancelotTalents.Unchained:
                    text.AbilityIcon("R", "Hud/lancelot_r", "R любого оружия").AbilityIcon("E", "Hud/lancelot_e", "E с пустыми руками")
                        .Summary("Попадите по вражескому герою броском R, и Ланселот сможет сразу кинуться за ним: E с пустыми руками готово и достаёт дальше.")
                        .TalentPoints("yellow", "НАГРАДА ЗА ПОПАДАНИЕ", "Hud/lancelot_e",
                            "Перезарядка E с пустыми руками сбрасывается.",
                            $"На {DescriptionBlocks.Sec(LancelotTalents.UnchainedDuration)} дальность этого E равна {DescriptionBlocks.Guard($"{LancelotTalents.UnchainedDistance:0}")} {DescriptionBlocks.Muted($"(обычно {DescriptionBlocks.Num(e.Distance)})")}.")
                        .Note("Подходит R любого оружия. Для автомата хватит одной попавшей пули, для винтовки считается и взрыв. Если взять новое оружие, прибавка к дальности пропадёт.");
                    break;
                case LancelotTalents.HurlPrey:
                    text.AbilityIcon("E", "Hud/lancelot_e", "E с пустыми руками").AbilityIcon("Q", "Hud/lancelot_q", "Q с пустыми руками")
                        .Summary($"Попадите по врагу E с пустыми руками, а потом в течение {DescriptionBlocks.Sec(LancelotTalents.PreyDuration)} нажмите Q: тросы сами схватят этого врага и швырнут его к курсору.")
                        .Stat("Бросок", $"на расстояние до {LhVal(LancelotTalents.PreyThrowDistance)}")
                        .Stat("Захват", $"{DescriptionBlocks.Accent($"{DescriptionBlocks.Num(q.DamageMultiplier)} × СИЛ")} брошенному врагу")
                        .Stat("Падение", $"{DescriptionBlocks.Accent($"{DescriptionBlocks.Num(q.SlamMultiplier)} × СИЛ")} всем в радиусе {LhVal(q.SlamRadius)}")
                        .Stat("Об стену", $"ещё {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(LancelotTalents.PreyWallMultiplier)} × СИЛ")} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LancelotTalents.PreyWallStun))}")
                        .Note("Курсор показывает, куда бросить, а не кого хватать. Q можно нажать заранее, ещё во время удара E. Если враг слишком далеко, за стеной или невидим, Q сработает как обычно.");
                    break;

                case LancelotTalents.KnightThief:
                    text.AbilityIcon("W", "Hud/lancelot_w", "Перехват").AbilityIcon("D", "Hud/lancelot_d", "Knight of Owner").AbilityIcon("Q", "Hud/lancelot_thunder", "Украденный приём")
                        .Summary("Ланселот запоминает последнее украденное оружие и может снова доставать его на D. А сразу после кражи украденный приём на Q работает два раза.")
                        .TalentPoints("red", "ПАМЯТЬ ВОРА (D)", "Hud/lancelot_d",
                            "Оружие, пойманное на W, запоминается до конца раунда или до смерти. Новое заменяет старое.",
                            "Нажмите D с пустыми руками и наведите курсор на Ланселота, чтобы взять запомненное оружие. Если курсор ближе к уличному предмету, D возьмёт предмет. Значок D заранее показывает, что окажется в руках.",
                            "Быстрый способ: D с клавишей «Применение на себя» всегда берёт запомненное оружие.")
                        .TalentPoints("red", "ДВА ПРИЁМА ВМЕСТО ОДНОГО (Q)", "Hud/lancelot_thunder",
                            "Если оружие только что поймано на W, украденный приём на Q можно применить два раза. У оружия, взятого из памяти на D, приём один.",
                            $"Второй приём доступен через {DescriptionBlocks.Sec(LancelotTalents.ThiefRepeatPause)} после конца первого.",
                            "Если у приёма есть повторное нажатие Q, оно входит в один приём.")
                        .Note("Бросок R отдаёт оружие вместе с неиспользованным вторым приёмом. Уличные предметы не запоминаются.");
                    break;
                case LancelotTalents.BlackBeast:
                    text.AbilityIcon("Q", "Hud/lancelot_q", "Q с пустыми руками").AbilityIcon("E", "Hud/lancelot_e", "E с пустыми руками").AbilityIcon("D", "Hud/lancelot_d", "Knight of Owner")
                        .Summary("Ланселот сильнее с пустыми руками: быстрее двигается, бьёт больнее и чередует Q и E без ожидания.")
                        .TalentPoints("red", "ПОКА РУКИ ПУСТЫ", "Hud/lancelot_e",
                            $"{DescriptionBlocks.Guard($"+{LancelotTalents.BeastStrength:0}")} к Силе и {DescriptionBlocks.Guard($"+{LancelotTalents.BeastSpeed:0}")} к скорости передвижения.",
                            "Попадание Q по вражескому герою сбрасывает перезарядку E, а попадание E сбрасывает перезарядку Q.",
                            $"Так можно сделать до {DescriptionBlocks.Val(LancelotTalents.BeastMaxResets.ToString())} раз. Чтобы сбросы снова стали доступны, возьмите любое оружие.")
                        .TalentPoints("red", "ОРУЖИЕ ЖДЁТ ЗА СПИНОЙ", "Hud/lancelot_w",
                            $"Украденное на W оружие не ложится в пустые руки сразу, а до {DescriptionBlocks.Sec(LancelotTalents.BeastReserveWait)} ждёт на тросах за спиной. Потом Ланселот берёт его сам.",
                            "Чтобы взять его раньше, нажмите D. Перезарядка D при этом не тратится.")
                        .Note("Во время «Безумия» (G) талант не действует: в руках Арондайт.");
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
