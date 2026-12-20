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
                ValencinaTalents.Casing => ValencinaWhite("Hud/valencina_round", "Барабан",
                    "Крит золотого удара возвращает патрон.",
                    "За один удар не больше одного патрона. Крит обычного удара ничего не возвращает."),
                ValencinaTalents.CoolHead => ValencinaWhite("Hud/valencina_poise", "Poise",
                    $"Проигранное столкновение даёт {DescriptionBlocks.Val($"+{ValencinaTalents.CoolHeadPoise}")} Poise.",
                    "Глаза оно стоит по-прежнему."),
                ValencinaTalents.RedLine => ValencinaWhite("Hud/valencina_future", "Разгон",
                    $"Пока полный разгон сжигает глаз, удары умений наносят {DescriptionBlocks.Val($"+{ValencinaTalents.RedLineDamagePct:0}%")} урона.",
                    "Со «Свечой» работает только после того, как глаз загорелся."),
                ValencinaTalents.BorrowedBeat => ValencinaWhite("Hud/valencina_round", "Прозрение",
                    "Каждое вражеское умение, мимо которого она прошла под Прозрением, возвращает патрон.",
                    "Прозрение: D ещё раз в начале рывка."),
                ValencinaTalents.InStep => ValencinaWhite("Hud/valencina_golden", "Ритм",
                    $"Золотой удар даёт {DescriptionBlocks.Val($"+{ValencinaTalents.InStepSpeed:0}")} скорости бега на {DescriptionBlocks.Sec(ValencinaTalents.InStepDuration)}.",
                    "Попадать по врагу не нужно. Новый золотой удар обновляет время."),
                ValencinaTalents.NoBow => ValencinaWhite("Hud/valencina_d", "Серии D и R",
                    "Если вся серия D или R сыграна золотыми ударами, низкой стойки после неё нет.",
                    "В перегреве золотых ударов нет, поэтому стойка остаётся."),
                ValencinaTalents.Duelist => ValencinaWhite("Hud/valencina_top", "Столкновения",
                    $"После выигранного столкновения первый золотой удар по этому врагу в течение {DescriptionBlocks.Sec(ValencinaTalents.DuelistDuration)} обязательно станет критом.",
                    "Крит, как обычно, снимает половину Poise."),
                ValencinaTalents.DeepCut => ValencinaWhite("Hud/valencina_spada", "Вскрытие",
                    $"Сорванная метка Вскрытия оставляет на цели {DescriptionBlocks.Val($"{ValencinaTalents.DeepCutBurn} Burn")}.",
                    "Burn ложится до взрыва Тремора от того же удара, поэтому усиливает и его."),
                ValencinaTalents.Contrattempo => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Ритм")
                    .Summary($"После {ValencinaTalents.ContrattempoStreak} золотых нажатий подряд следующая стрелка бежит справа налево, а золотая зона открывается позже обычного.")
                    .TalentPoints("yellow", "CONTRATTEMPO", "Hud/valencina_golden",
                        $"Золотой удар с такой шкалы бьёт дважды: второй удар наносит {ValencinaTalents.ContrattempoDamagePct:0}% урона.",
                        "Потом шкала снова обычная: до следующей обратной нужны ещё три золотых.",
                        "Промах стоит столько же, сколько всегда, и сбрасывает счёт. Счёт пропадает и через 4 с без боя.")
                    .Note("Второй удар не добавляет Тремор, Burn, надрезы и разгон.")
                    .ToString(),
                ValencinaTalents.Fuoco => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/valencina_e", "Ответный разрез")
                    .Summary("Ритм сам готовит рывок, который обычно даёт удачное E.")
                    .TalentPoints("yellow", "FUOCO A VOLONTÀ", "Hud/valencina_e",
                        $"Каждое {ValencinaTalents.FuocoHits}-е золотое попадание по вражескому герою усиливает следующую базовую атаку: рывок сквозь цель, Тремор, Burn и взрыв Тремора.",
                        "Попадания не обязаны идти подряд: промах счёт не сбрасывает.")
                    .Note("Два усиления не складываются: новое обновляет время старого. Счёт сбрасывают смерть и новый раунд.")
                    .ToString(),
                ValencinaTalents.Preda => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/valencina_t", "Time to Hunt")
                    .Summary("Вскрытие становится оружием охоты: добычу открыть легче, остальных труднее.")
                    .TalentPoints("yellow", "PREDA SEGNATA", "Hud/valencina_t",
                        $"На добыче T метка открывается с {ValencinaTalents.PredaCuts} надрезов: полная золотая серия D или R сама открывает её и срывает.",
                        $"На всех остальных нужны {ValencinaTalents.PredaOtherCuts} надреза.")
                    .Note("Уже открытая метка остаётся открытой, даже если охота кончилась.")
                    .ToString(),
                ValencinaTalents.Spada => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Пассивная часть")
                    .Summary("Ритм лечит её, а взрывы Тремора усиливают следующие удары.")
                    .TalentPoints("yellow", "LA SPADA DI PALERMO", "Hud/valencina_golden",
                        $"Золотой удар, попавший по вражескому герою, лечит {ValencinaTalents.SpadaHealPct:0.#}% максимального здоровья, один раз за удар.",
                        $"Каждый взрыв Тремора от её умений даёт +{ValencinaTalents.SpadaDamagePct:0}% урона умений на {ValencinaTalents.SpadaDuration:0.#} с, до {ValencinaTalents.SpadaMax} раз.")
                    .Note("Двойной взрыв считается за два. Взрыв от базовой атаки после E не считается.")
                    .ToString(),
                ValencinaTalents.Contrappunto => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/valencina_e", "Предвидение")
                    .Summary("E внутри серии: нажатое в золотой зоне вместо кнопки умения, само наносит следующий удар серии, и этот удар читает одно чужое умение.")
                    .Stat("Где работает", "серии Q, W, D, F и R")
                    .TalentPoints("red", "КОНТРАПУНКТ", "Hud/valencina_e",
                        "Прочитала: чужое умение проходит мимо, серия идёт дальше. Бесплатного прохода W в этом случае нет.",
                        "Ничего не прочитала: обычная цена E, и серия кончается этим ударом.",
                        "Мимо золотой зоны: обычная цена промаха, удар ничего не читает.",
                        "Цена таланта: сама она больше не уклоняется от умений LVL 0 и не смягчает LVL 1.")
                    .Note("Откат E прежний. Вне серии и в серии G E работает как раньше.")
                    .ToString(),
                ValencinaTalents.Candela => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/valencina_d", "Пассивная часть")
                    .Summary("Разгон всегда полный, но глаз горит от первого удара до самого перегрева.")
                    .Stat("Цена промаха мимо ритма", $"{DescriptionBlocks.Ctrl($"−{ValencinaTalents.CandelaMissEye}")} {DescriptionBlocks.Muted("глаза, разгон не падает")}")
                    .TalentPoints("red", "СВЕЧА", "Hud/valencina_d",
                        "Глаз загорается от первого попадания по вражескому герою, базовая атака тоже считается.",
                        "Горит и вне боя: остановит только перегрев или новый раунд.",
                        "После перегрева разгон снова полный: G сразу в полную силу.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }

        static string ValencinaWhite(string icon, string subject, string point, string note) => DescriptionBlocks.Create()
            .AbilityIcon("D", icon, subject)
            .Summary(point)
            .Note(note)
            .ToString();
    }
}