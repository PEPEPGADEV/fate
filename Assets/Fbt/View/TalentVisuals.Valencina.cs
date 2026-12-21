using Fbt.Core;

namespace Fbt.View
{
    // Valencina's talent texts (the picture is in TalentVisuals.ValencinaSwords.cs).
    public static partial class TalentVisual
    {
        static bool TryGetValencinaTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                ValencinaTalents.Casing => "Гильза",
                ValencinaTalents.CoolHead => "Холодная голова",
                ValencinaTalents.RedLine => "На красной черте",
                ValencinaTalents.BorrowedBeat => "Чужой такт",
                ValencinaTalents.InStep => "Шаг в такт",
                ValencinaTalents.NoBow => "Без поклона",
                ValencinaTalents.Duelist => "Дуэлянт",
                ValencinaTalents.DeepCut => "Глубокий надрез",
                ValencinaTalents.Contrattempo => "Contrattempo",
                ValencinaTalents.Fuoco => "Fuoco a Volontà",
                ValencinaTalents.Preda => "Preda segnata",
                ValencinaTalents.Spada => "La Spada di Palermo",
                ValencinaTalents.Contrappunto => "Контрапункт",
                ValencinaTalents.Candela => "Свеча с двух концов",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetValencinaDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                ValencinaTalents.Casing => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_round", "Барабан")
                    .Summary("Критический золотой удар возвращает 1 патрон в барабан.")
                    .Note("За один удар не больше одного патрона. Критический обычный удар патрон не возвращает.")
                    .ToString(),
                ValencinaTalents.CoolHead => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_poise", "Выдержка")
                    .Summary($"Проигранное столкновение даёт {DescriptionBlocks.Val($"+{ValencinaTalents.CoolHeadPoise}")} Выдержки.")
                    .Note("Глаз при проигрыше тратится по-прежнему.")
                    .ToString(),
                ValencinaTalents.RedLine => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_future", "Разгон")
                    .Summary($"Пока полный Разгон сжигает глаз, удары способностей наносят {DescriptionBlocks.Val($"+{ValencinaTalents.RedLineDamagePct:0}%")} урона.")
                    .Note("Со «Свечой с двух концов» работает только после того, как глаз загорелся.")
                    .ToString(),
                ValencinaTalents.BorrowedBeat => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Прозрение")
                    .Summary("Каждая вражеская способность, мимо которой она прошла под Прозрением, возвращает 1 патрон в барабан.")
                    .Note("Прозрение включается повторным нажатием D в начале рывка.")
                    .ToString(),
                ValencinaTalents.InStep => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_golden", "Ритм")
                    .Summary($"Золотой удар даёт {DescriptionBlocks.Val($"+{ValencinaTalents.InStepSpeed:0}")} к скорости передвижения на {DescriptionBlocks.Sec(ValencinaTalents.InStepDuration)}.")
                    .Note("Попадать по врагу не нужно. Новый золотой удар обновляет длительность.")
                    .ToString(),
                ValencinaTalents.NoBow => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Sezionatura di Cervo")
                    .AbilityIcon("R", "Hud/valencina_r", "Sezionatura di Elefante")
                    .Summary("Если вся серия D или R сыграна золотыми ударами, низкой стойки после финала нет.")
                    .Note("В перегреве золотых ударов нет, поэтому стойка остаётся.")
                    .ToString(),
                ValencinaTalents.Duelist => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_top", "Столкновения")
                    .Summary($"После выигранного столкновения первый золотой удар по этому врагу в течение {DescriptionBlocks.Sec(ValencinaTalents.DuelistDuration)} гарантированно станет критическим.")
                    .Note("Критический удар, как обычно, снимает половину Выдержки.")
                    .ToString(),
                ValencinaTalents.DeepCut => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Sezionatura di Cervo")
                    .AbilityIcon("R", "Hud/valencina_r", "Sezionatura di Elefante")
                    .Summary($"Сорванная метка Вскрытия накладывает на цель {DescriptionBlocks.Val($"{ValencinaTalents.DeepCutBurn} Горения")}.")
                    .Note("Горение накладывается до Взрыва Тремора от того же удара, поэтому усиливает Ожог.")
                    .ToString(),
                ValencinaTalents.Contrattempo => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Ритм")
                    .Summary($"После {ValencinaTalents.ContrattempoStreak} золотых нажатий подряд следующая стрелка бежит справа налево, а золотая зона открывается позже обычного.")
                    .TalentPoints("yellow", "CONTRATTEMPO", "Hud/valencina_golden",
                        $"Золотой удар с такой шкалы бьёт дважды: второй удар наносит {ValencinaTalents.ContrattempoDamagePct:0}% урона.",
                        "Потом шкала снова обычная: до следующей обратной нужны ещё три золотых нажатия.",
                        $"Промах стоит столько же, сколько обычно, и сбрасывает счётчик. Счётчик пропадает также через {DescriptionBlocks.Sec(ValencinaD.FromData().PoiseDecayDelay, "0.#")} без боя.")
                    .Note("Второй удар не добавляет Тремор, Горение, надрезы и Разгон.")
                    .ToString(),
                ValencinaTalents.Fuoco => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/valencina_e", "Ответный разрез")
                    .Summary("Ритм сам готовит рывок базовой атаки, который обычно даёт удачное E.")
                    .TalentPoints("yellow", "FUOCO A VOLONTÀ", "Hud/valencina_e",
                        $"Каждое {ValencinaTalents.FuocoHits}-е золотое попадание по вражескому герою усиливает следующую базовую атаку: рывок сквозь цель, Тремор, Горение и Взрыв Тремора.",
                        "Попадания не обязаны идти подряд: промах счётчик не сбрасывает.")
                    .Note("Два усиления не складываются: новое обновляет длительность старого. Счётчик сбрасывают смерть и новый раунд.")
                    .ToString(),
                ValencinaTalents.Preda => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/valencina_t", "Time to Hunt")
                    .AbilityIcon("D", "Hud/valencina_spada", "Вскрытие")
                    .Summary("Вскрытие становится оружием охоты: цель охоты открыть легче, остальных труднее.")
                    .TalentPoints("yellow", "PREDA SEGNATA", "Hud/valencina_t",
                        $"На цели охоты T метка открывается с {ValencinaTalents.PredaCuts} надрезов: полная золотая серия D или R сама открывает её и срывает.",
                        $"На всех остальных героях нужны {ValencinaTalents.PredaOtherCuts} надреза.")
                    .Note("Уже открытая метка остаётся открытой, даже если охота закончилась.")
                    .ToString(),
                ValencinaTalents.Spada => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Пассивная часть")
                    .Summary("Золотой ритм восстанавливает здоровье, а Взрывы Тремора усиливают следующие удары.")
                    .TalentPoints("yellow", "LA SPADA DI PALERMO", "Hud/valencina_golden",
                        $"Золотое попадание по вражескому герою лечит {ValencinaTalents.SpadaHealPct:0.#}% максимального здоровья, один раз за удар.",
                        $"Каждый Взрыв Тремора от её способностей даёт +{ValencinaTalents.SpadaDamagePct:0}% урона способностей на {DescriptionBlocks.Sec(ValencinaTalents.SpadaDuration, "0.#")}, до {ValencinaTalents.SpadaMax} раз.")
                    .Note("Двойной Взрыв Тремора считается за два. Взрыв от усиленной базовой атаки после E не считается.")
                    .ToString(),
                ValencinaTalents.Contrappunto => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/valencina_e", "Предвидение")
                    .Summary("E внутри серии: нажатое в золотой зоне вместо кнопки способности, само наносит следующий удар серии и читает 1 вражескую способность на ходу.")
                    .Stat("Где работает", "серии Q, W, D, F и R")
                    .TalentPoints("red", "КОНТРАПУНКТ", "Hud/valencina_e",
                        "Успех: вражеская способность проходит мимо, барабан перезаряжается, перезарядка E сбрасывается и серия идёт дальше (без бесплатного прохода W).",
                        "Ничего не прочитала: обычная трата глаза, и серия заканчивается этим ударом.",
                        "Мимо золотой зоны: обычный штраф промаха, удар ничего не читает.",
                        "Цена таланта: пассивное уклонение от способностей LVL 0 и смягчение LVL 1 отключены.")
                    .Note("Базовая перезарядка E прежняя. Вне серии и в серии G способность E работает как обычно.")
                    .ToString(),
                ValencinaTalents.Candela => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Пассивная часть")
                    .AbilityIcon("G", "Hud/valencina_g_ready", "Disposal")
                    .Summary("Разгон всегда максимальный, но глаз горит от первого попадания по герою до самого перегрева.")
                    .Stat("Цена промаха мимо ритма", $"{DescriptionBlocks.Ctrl($"−{ValencinaTalents.CandelaMissEye}")} {DescriptionBlocks.Muted("глаза, Разгон не снижается")}")
                    .Stat("Свеча гаснет на добыче", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(ValencinaTalents.CandelaShadeSeconds, "0.#"))} {DescriptionBlocks.Muted($"без горения глаза за выигранное или ничейное столкновение с добычей T или золотой удар по ней (копится до {DescriptionBlocks.Sec(ValencinaTalents.CandelaShadeMax, "0.#")}; глаз не возвращается)")}")
                    .TalentPoints("red", "СВЕЧА", "Hud/valencina_d",
                        "Глаз загорается от первого попадания по вражескому герою (базовая атака тоже считается).",
                        "Горит и вне боя: остановит только перегрев или новый раунд.",
                        "После перегрева Разгон сразу полный — Disposal сразу бьёт в полную силу.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }
    }
}
