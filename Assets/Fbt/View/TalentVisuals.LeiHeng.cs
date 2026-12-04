using Fbt.Core;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        static bool TryGetLeiHengTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                LeiHengTalents.Quickload => "Быстрая перезарядка",
                LeiHengTalents.WhiteHeat => "Белое каление",
                LeiHengTalents.TiantuiStride => "Шаг Тяньтуй",
                LeiHengTalents.InnerGrit => "Закалка духа",
                LeiHengTalents.ShinTempering => "Сердце Капо",
                LeiHengTalents.CapoPhysique => "Статура Капо IIII",
                LeiHengTalents.ScorchedSteel => "Раскалённая сталь",
                LeiHengTalents.PredatorGaze => "Взгляд хищника",
                LeiHengTalents.ThumbMunitions => "Боезапас Большого Пальца",
                LeiHengTalents.BlastVault => "Реактивный отскок (T)",
                LeiHengTalents.SavageIgnition => "Дикое воспламенение",
                LeiHengTalents.TremorScorchMastery => "Тремор — Выжигание",
                LeiHengTalents.UnbreakableTiantui => "Несокрушимая Звезда Тяньтуй",
                LeiHengTalents.PerfectedFlurry => "Совершенный Танец Тигра",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetLeiHengDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                LeiHengTalents.Quickload =>
                    $"Сокращает каст перезарядки D на {LeiHengTalents.QuickloadCastReduction:0.##} с и её перезарядку на {LeiHengTalents.QuickloadCooldownReduction:0.#} с.",
                LeiHengTalents.WhiteHeat =>
                    $"Увеличивает максимум стаков Ожога на +{LeiHengTalents.WhiteHeatBonusMaxStacks} и периодический урон каждого стака на +{LeiHengTalents.WhiteHeatBonusDps:0} маг. урона/с.",
                LeiHengTalents.TiantuiStride =>
                    $"Пассивно даёт +{LeiHengTalents.TiantuiStrideMoveSpeed:0} к скорости передвижения (напрямую усиливает пассивку скорости Чачиху).",
                LeiHengTalents.InnerGrit =>
                    "Увеличивает накопление Внутренней силы [底力] от ударов, потраченных патронов и полученного/заблокированного урона на +25%.",
                LeiHengTalents.ShinTempering =>
                    $"Пока активен Shin (心), снижение входящего урона увеличено ещё на +{LeiHengTalents.ShinTemperingBonusDr:0}%, а бонус скорости — на +{LeiHengTalents.ShinTemperingBonusMs:0}.",
                LeiHengTalents.CapoPhysique =>
                    $"Пассивно даёт +{LeiHengTalents.CapoPhysiqueBonusStat:0} к Силе и +{LeiHengTalents.CapoPhysiqueBonusStat:0} к Ловкости.",
                LeiHengTalents.ScorchedSteel =>
                    $"Детонация «Тремор — Выжигание» (Tremor - Scorch) наносит ещё +{LeiHengTalents.ScorchedSteelBonusPerStack:0} маг. урона за каждый суммарный стак Ожога и Тремора.",
                LeiHengTalents.PredatorGaze =>
                    $"Метка «Добыча» (F) длится на +{LeiHengTalents.PredatorGazeBonusDuration:0.#} с дольше и усиливает входящий по цели урон ещё на +{LeiHengTalents.PredatorGazeBonusAmpPct:0}%.",
                LeiHengTalents.ThumbMunitions =>
                    "Увеличивает ёмкость барабана ганблейда на +2 патрона (до 8). Перезарядка D и активация F заряжают полный увеличенный барабан.",
                LeiHengTalents.BlastVault =>
                    "Открывает активное умение T — Реактивный отскок: выстрел под углом отбрасывает Лэй Хэна на 525 ед. в сторону курсора, обжигая и замедляя врагов позади.",
                LeiHengTalents.SavageIgnition =>
                    "Полная перезарядка полностью пустого барабана (0 патронов) или успешный блок щитом W мгновенно заряжает багровые патроны Savage Tigermark даже без активного Shin.",
                LeiHengTalents.TremorScorchMastery =>
                    "Повторный широкий взмах Q2 и контрудар после уклонения W2 дополнительно вызывают Tremor Burst (с патроном Savage Tigermark — Tremor - Scorch).",
                LeiHengTalents.UnbreakableTiantui =>
                    $"Неразрушимые монеты работают по ВСЕМ врагам при трате патрона (даже без метки «Добыча»), пробивая через вражеский блок {LeiHengTalents.UnbreakableCapstoneChipRatio * 100f:0}% взрывного урона + {LeiHengTalents.UnbreakableCapstoneBurnStacks} Ожога. Замедление снижает бонус урона от скорости Чачиху лишь вдвое вместо полного отключения.",
                LeiHengTalents.PerfectedFlurry =>
                    "Первые два удара E (Тройной Разрез — Взрыв) получают +1 боевой уровень (LVL 2), а попадание 3-м ударом по герою возвращает 1 патрон. Пока активен Shin (心), перезарядка Q, E и R идёт на 35% быстрее.",
                _ => null,
            };
            return desc != null;
        }
    }
}
