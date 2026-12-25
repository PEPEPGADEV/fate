using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Shared illustrated catalog of Match Events (used by both the start-of-event pause briefing
    /// <see cref="EventBriefingPanel"/> and the top-left <see cref="EventEncyclopediaPanel"/>).
    /// Add future round events here once so briefing, encyclopedia, and F10 testing stay in sync.
    /// </summary>
    public static class EventEncyclopediaCatalog
    {
        public sealed class PictureTile
        {
            public string IconPath;
            public string Title;
            public string TagBadge;
            public string PriceBadge;
            public string Details;
            public Color AccentColor;
        }

        public sealed class StageCard
        {
            public string StepBadge;
            public string Title;
            public string IconPath;
            public string BannerPath;
            public string Summary;
            public string[] KeyChips;
            public string[] Bullets;
            public PictureTile[] Tiles;
            public string CalloutBadge;
            public string CalloutText;
            public Color AccentColor;
            public bool FullWidth;
        }

        public sealed class RoundEventEntry
        {
            public RoundEventId Id;
            public int TriggerRound;
            public string TriggerRoundLabel;
            public string ShortTitle;
            public string Title;
            public string Eyebrow;
            public string Tagline;
            public string RewardBadge;
            public string[] RewardChips;
            public string[] TimelineSteps;
            public string HeroIconPath;
            public string BannerPath;
            public StageCard[] Stages;
        }


        public static readonly RoundEventEntry[] Entries =
        {
            new RoundEventEntry
            {
                Id = RoundEventId.Round8Duel,
                TriggerRound = DuelState.EventRound,
                TriggerRoundLabel = "РАУНД 8 (И 16 ПРИ 1×1 / 2×2)",
                ShortTitle = "Дуэль 1×1",
                Title = "ПЕЩЕРНАЯ ДУЭЛЬ 1×1",
                Eyebrow = "ИВЕНТ 8-ГО РАУНДА (И 16-ГО ПРИ 1×1 / 2×2) · ПОЕДИНОК ЧЕМПИОНОВ",
                Tagline = "Команды выбирают по одному Слуге для дуэли 1 на 1 в подземной пещере. Союзники наблюдают с трибуны, поддерживают бойца своими Мастерами и заключают сделки в лавке Свина.",
                RewardBadge = "НАГРАДА: +1 ЖЁЛТЫЙ ТАЛАНТ ПОБЕДИВШЕМУ ДУЭЛЯНТУ · +1 ОЧКО КОМАНДЕ",
                RewardChips = new[]
                {
                    "★ +1 ЖЁЛТЫЙ ТАЛАНТ ПОБЕДИВШЕМУ ДУЭЛЯНТУ",
                    "⚑ +1 ОЧКО КОМАНДЕ",
                },
                TimelineSteps = new[]
                {
                    "1. ВЫБОР · 45 С",
                    "2. ИНТРО · 5 С",
                    "3. БОЙ 1×1 · КРУГ ЧЕРЕЗ 10 С",
                },
                HeroIconPath = "Hud/len_passive",
                BannerPath = "Hud/duel_pig_sign",
                Stages = new[]
                {
                    new StageCard
                    {
                        StepBadge = "ЭТАП 1 · 45 С",
                        Title = "Комната ожидания и Печать входа",
                        IconPath = "Hud/grail_replenishment",
                        Summary = "Обе команды попадают в пещерные залы с полным доступом к магазину базы и прямому Чёрному рынку.",
                        Bullets = new[]
                        {
                            "Встаньте на светящуюся печать входа, чтобы выйти на бой (иначе выбирается случайный Слуга команды).",
                            "До старта боя способности, атаки, предметы и Мастера отключены — можно только ходить и закупаться.",
                            "Игрокам с Мастером Кирицугу во время выбора открыт прямой Чёрный рынок без ставок со всем ассортиментом (включая фиолетовый и красный тиры).",
                            "Если союзник ушёл в Пустоту (особняк Тоно), в комнате ожидания появляется Зеркало Пустоты — подойдите к нему, чтобы в реальном времени видеть карту особняка, позицию союзника и последовательность дверей.",
                            "После выбора дуэлянты переносятся на арену: 5 с задержка с барьером, Конями и ударом Ассасина.",
                        },
                        AccentColor = HudTheme.Mana,
                    },
                    new StageCard
                    {
                        StepBadge = "ЭТАП 2 · БОЙ 1×1",
                        Title = "Арена и захват круга",
                        IconPath = "Hud/cmd_seal_4",
                        Summary = "Просторный пещерный овал без проходов — одолейте вражеского дуэлянта или захватите центр.",
                        Bullets = new[]
                        {
                            $"Центральный круг захвата (радиус {DuelState.ZoneRadius:0}) открывается спустя {DuelState.ZoneActivationDelay:0} с после старта боя.",
                            "У собственного Мастера дуэлянта заблокированы Q/W/E/D, но разрешены F и R (повторная R «Снежная буря» Лен и Меч Зельретча Тосаки в дуэли отключены). Если в команде есть Тоно в 3-м руте шизофрении или Сацудзинки, собственный Мастер дуэлянта остаётся полностью открыт как заменяющий Мастер.",
                            "Комбо G заблокировано на всё время дуэли (и для дуэлянтов, и для союзников во врыве); смерть союзника во врыве не завершает дуэль.",
                            "В 8-м раунде ничья отключена — исход всегда решается победой одной из команд (при равенстве по кругу, доле здоровья, урону за раунд или счёту).",
                        },
                        AccentColor = HudTheme.Crimson,
                    },
                    new StageCard
                    {
                        StepBadge = "ПОДДЕРЖКА КОМАНДЫ",
                        Title = "Мастера союзников из пещеры",
                        IconPath = "Hud/cmd_seal_1",
                        Summary = "Союзники наблюдают за ареной и направляют печати и умения своих Мастеров прямо на вашего дуэлянта.",
                        KeyChips = new[]
                        {
                            "Q/W/E/D — 1 РАЗ ЗА БОЙ",
                            "БЛОК СОЮЗНЫМ МАСТЕРАМ — 1 С",
                            "F / R ДУЭЛЯНТА — ДОСТУПНЫ",
                        },
                        Bullets = new[]
                        {
                            "Обычные печати Q/W/E/D союзных Мастеров бесплатны, без стандартного КД и доступны по 1 разу за бой каждому союзному Мастеру (исходные КД и мана сохраняются на следующий раунд).",
                            "Любое применение союзного Мастера вешает 1 с перезарядку на остальных союзных Мастеров, чтобы избежать случайных накладок.",
                        },
                        AccentColor = HudTheme.Health,
                        FullWidth = true,
                    },
                    new StageCard
                    {
                        StepBadge = "ЛАВКА СВИНА",
                        Title = "«БОЛЬШИЕ ВЫИГРЫШИ»",
                        IconPath = "Hud/item_fate_pig",
                        BannerPath = "Hud/duel_pig_sign",
                        Summary = "Нажмите на лавку Свина в пещере или плашку сверху HUD во время выбора, чтобы купить усиления, кабачков, помидоры или сделать ставку ×2:",
                        Tiles = new[]
                        {
                            new PictureTile
                            {
                                IconPath = "wc3/bq-8",
                                Title = "Конь-мотиватор",
                                TagBadge = "БАФФ · 1 НА КОМАНДУ",
                                PriceBadge = "5 000 з.",
                                Details = "Перед стартом появляется конь с пальцем вверх: +15 ко всем характеристикам вашего дуэлянта на 60 с (нельзя развеять).",
                                AccentColor = HudTheme.Gold,
                            },
                            new PictureTile
                            {
                                IconPath = "wc3/bq-2",
                                Title = "Конь-дизреспект",
                                TagBadge = "ДЕБАФФ · 1 НА КОМАНДУ",
                                PriceBadge = "5 000 з.",
                                Details = "Перед стартом появляется конь перед врагом с пальцем вниз: −15 ко всем характеристикам врага на 60 с (нельзя развеять).",
                                AccentColor = new Color(0.95f, 0.44f, 0.46f, 1f),
                            },
                            new PictureTile
                            {
                                IconPath = "Hud/duel_assassin_icon",
                                Title = "Специально обученный ассасин",
                                TagBadge = "ДЕБАФФ · 1 НА КОМАНДУ",
                                PriceBadge = "5 000 з.",
                                Details = "В начале задержки бьёт врага со спины: −50 скорости и вижен на 30 с (нельзя развеять). Каждая команда может купить 1 раз.",
                                AccentColor = new Color(1.00f, 0.42f, 0.34f, 1f),
                            },
                            new PictureTile
                            {
                                IconPath = "Hud/item_duel_tag_in",
                                Title = "Билет врыва на арену",
                                TagBadge = "ПРЕДМЕТ · СОЮЗНИК",
                                PriceBadge = "7 500 з.",
                                Details = "Мгновенно переносит союзника к своему дуэлянту на 3 с (без G-комбо); вешает 15 с КД копиям у союзников (врагам КД не даёт).",
                                AccentColor = new Color(0.98f, 0.64f, 0.24f, 1f),
                            },
                            new PictureTile
                            {
                                IconPath = "Hud/duel_squash_rain",
                                Title = "Кабачковый дождь",
                                TagBadge = "ПРЕДМЕТ · 1 НА КОМАНДУ",
                                PriceBadge = "8 500 з.",
                                Details = "Одноразовый предмет боя: 15 с с потолка пещеры сразу падают кабачки с тряской камеры; не наносят урона союзникам.",
                                AccentColor = new Color(0.56f, 0.94f, 0.36f, 1f),
                            },
                            new PictureTile
                            {
                                IconPath = "Hud/duel_squash_squad",
                                Title = "Кабачковая братва",
                                TagBadge = "АВТО-БАФФ · 1 НА КОМАНДУ",
                                PriceBadge = "10 000 з.",
                                Details = "Автоматически срабатывает на старте боя: вокруг круга захвата появляются 8 союзных кабачков на 30 с для охраны зоны.",
                                AccentColor = new Color(0.32f, 0.88f, 0.62f, 1f),
                            },
                            new PictureTile
                            {
                                IconPath = "Hud/duel_big_bob",
                                Title = "Большой Боб",
                                TagBadge = "АВТО-БАФФ · 1 НА КОМАНДУ",
                                PriceBadge = "12 500 з.",
                                Details = "Автоматически срабатывает на старте боя: гигантский кабачок не исчезает после удара и всю битву преследует прыжками даже невидимого врага (без LVL, без урона союзникам).",
                                AccentColor = new Color(0.46f, 0.96f, 0.28f, 1f),
                            },
                            new PictureTile
                            {
                                IconPath = "Hud/item_duel_tomato",
                                Title = "Помидоры с трибуны",
                                TagBadge = "ФАН · 1 РАЗ НА ИГРОКА · ×10 ШТ.",
                                PriceBadge = "500 з.",
                                Details = "Даёт 10 помидоров: бросайте их с трибуны на арену во время боя. Чисто визуальный фан — без урона, эффектов и клэшей.",
                                AccentColor = new Color(0.96f, 0.32f, 0.26f, 1f),
                            },
                        },
                        CalloutBadge = "ТОТАЛИЗАТОР ×2",
                        CalloutText = "Каждый игрок может поставить своё золото на Синих или Красных во время выбора — при победе выбранной стороны выплата ×2, при ничьей полный возврат ставки.",
                        AccentColor = HudTheme.Gold,
                        FullWidth = true,
                    },
                },
            },
            new RoundEventEntry
            {
                Id = RoundEventId.Round16TriadDuel,
                TriggerRound = DuelState.RepeatEventRound,
                TriggerRoundLabel = "РАУНД 16 · ОТ 3×3",
                ShortTitle = "Триумвират 3 в 1",
                Title = "ТРИУМВИРАТ · ОДИН ГЕРОЙ НА ТРОИХ",
                Eyebrow = "ИВЕНТ 16-ГО РАУНДА · ТОЛЬКО В МАТЧАХ ОТ 3×3 (В 1×1 И 2×2 ИДЁТ ОБЫЧНАЯ ДУЭЛЬ)",
                Tagline = "Улучшенная пещерная дуэль: от каждой команды на арену выходит один Слуга, но управляют им сразу трое игроков — Голова нажимает способности, Руки водят общий курсор, предметы и единственного Мастера, а Ноги отвечают за шаги и автоатаки.",
                RewardBadge = "НАГРАДА: +1 ЖЁЛТЫЙ ТАЛАНТ ВСЕМ 3 ПИЛОТАМ ПОБЕДИВШЕГО ГЕРОЯ · +1 ОЧКО КОМАНДЕ",
                RewardChips = new[]
                {
                    "★ +1 ЖЁЛТЫЙ ТАЛАНТ ВСЕМ 3 ПИЛОТАМ",
                    "⚑ +1 ОЧКО КОМАНДЕ",
                    "✦ БЕЗ ЛАВКИ СВИНА · 1 МАСТЕР",
                },
                TimelineSteps = new[]
                {
                    "1. ВЫБОР ГЕРОЯ И РОЛЕЙ · 45 С",
                    "2. ИНТРО · 5 С",
                    "3. БОЙ 3 В 1 · КРУГ ЧЕРЕЗ 10 С",
                },
                HeroIconPath = "Hud/cmd_seal_1",
                BannerPath = "Hud/grail_replenishment",
                Stages = new[]
                {
                    new StageCard
                    {
                        StepBadge = "ЭТАП 1 · 45 С",
                        Title = "Комната ожидания: Герой и 3 роли",
                        IconPath = "Hud/grail_replenishment",
                        Summary = "Команда попадает в пещерный зал с обычным магазином базы (Лавка Свина и прямой Чёрный рынок отключены).",
                        Bullets = new[]
                        {
                            "Встаньте на светящуюся печать входа, чтобы выбрать Слугу, который выйдет на арену (иначе Слуга выбирается случайно).",
                            "В верхней панели выберите одну из трёх ролей: Голова, Руки или Ноги. Незанятые роли к концу таймера распределяются случайно (при 4×4+ четвёртый союзник наблюдает за боем со зрительской камеры).",
                            "После выбора оба выбранных героя переносятся на пещерную арену: 5 с обратного отсчёта с барьером, во время которого Руки уже могут навести общий прицел.",
                        },
                        AccentColor = HudTheme.Mana,
                    },
                    new StageCard
                    {
                        StepBadge = "ЭТАП 2 · БОЙ 3 В 1",
                        Title = "Единый прицел и правила арены",
                        IconPath = "Hud/cmd_seal_4",
                        Summary = "Все трое пилотов смотрят на общего героя и видят на земле прицельный маркер Рук (враги его не видят).",
                        KeyChips = new[]
                        {
                            "КУРСОР РУК → ЦЕЛЬ ГОЛОВЫ",
                            "1 СОБСТВЕННЫЙ МАСТЕР",
                            "G-КОМБО ЗАБЛОКИРОВАНО",
                        },
                        Bullets = new[]
                        {
                            $"Центральный круг захвата (радиус {DuelState.ZoneRadius:0}) открывается спустя {DuelState.ZoneActivationDelay:0} с после старта боя.",
                            "Мастер в команде один — собственный Мастер выбранного героя, причём все его способности (Q/W/E/D/F/R) полностью открыты с обычными печатями и перезарядкой; Мастера остальных союзников отключены.",
                            "Кнопка S у Головы отменяет только применение способностей, не сбивая шаг Ног; кнопка S у Ног останавливает шаг, не срывая каст Головы. Клики перемещения Ног не срывают каст Головы.",
                            "Победа приносит +1 очко команде и +1 жёлтый талант сразу всем троим пилотам (Голове, Рукам и Ногам).",
                        },
                        AccentColor = HudTheme.Crimson,
                    },
                    new StageCard
                    {
                        StepBadge = "РАСПРЕДЕЛЕНИЕ УПРАВЛЕНИЯ",
                        Title = "Три элемента одного Слуги",
                        IconPath = "Hud/cmd_seal_2",
                        Summary = "У каждого пилота своя строго выделенная зона ответственности — слаженность команды решает всё:",
                        Tiles = new[]
                        {
                            new PictureTile
                            {
                                IconPath = "Hud/cmd_seal_1",
                                Title = "1. Голова — Прокаст",
                                TagBadge = "Q / W / E / D / F / R / T",
                                PriceBadge = "БЕЗ МЫШИ",
                                Details = "Нажимает все способности героя. Умения применяются мгновенно в точку, куда в этот момент направлен курсор Рук (целевые навыки выбирают цель под курсором Рук).",
                                AccentColor = new Color(0.95f, 0.36f, 0.34f, 1f),
                            },
                            new PictureTile
                            {
                                IconPath = "Hud/cmd_seal_3",
                                Title = "2. Руки — Курсор, Предметы и Мастер",
                                TagBadge = "КУРСОР · 1–6 · МАСТЕР",
                                PriceBadge = "1 МАСТЕР",
                                Details = "Водит общий маркер прицеливания по арене (им же направляются умения Головы и рулимые касты), прожимает предметы 1–6 героя и полностью управляет единственным Мастером.",
                                AccentColor = new Color(0.24f, 0.86f, 0.98f, 1f),
                            },
                            new PictureTile
                            {
                                IconPath = "Hud/cmd_seal_4",
                                Title = "3. Ноги — Передвижение и Автоатаки",
                                TagBadge = "ПКМ · А-КЛИК · S",
                                PriceBadge = "ШАГ И ПОЗИЦИЯ",
                                Details = "Отвечает за все клики передвижения (ПКМ), автоатаки (А-клик / ПКМ по врагу) и взаимодействие с объектами на земле, уворачиваясь от вражеских умений и выводя героя на позицию.",
                                AccentColor = new Color(0.32f, 0.90f, 0.56f, 1f),
                            },
                        },
                        CalloutBadge = "УСЛОВИЕ ЗАПУСКА",
                        CalloutText = "Режим «Триумвират» запускается на 16-м раунде только если в обеих командах не менее 3 героев (3×3 и больше). В матчах 1×1 и 2×2 на 16-м раунде проходит классическая дуэль.",
                        AccentColor = HudTheme.Gold,
                        FullWidth = true,
                    },
                },
            },
            new RoundEventEntry
            {
                Id = RoundEventId.Round12Pepsiman,
                TriggerRound = PepsimanRaceState.EventRound,
                TriggerRoundLabel = "РАУНД 12 · 2×2+",
                ShortTitle = "Прорыв Пепсимена",
                Title = "ПРОРЫВ СОДЕРЖАНИЯ: ПЕПСИМЕН",
                Eyebrow = "ИВЕНТ 12-ГО РАУНДА · АНОМАЛИЯ ПОВЕРХ ОБЫЧНОГО БОЯ (ОТ 2×2)",
                Tagline = "Обычный раунд за зону захвата и уничтожение врага — первые 30 с играет тема Пепсимена, автоматы уже доступны, а затем прямо из логотипа Пепси в центре зоны вырывается неуязвимый Пепсимен и начинает охоту под Second Warning!",
                RewardBadge = "НАГРАДА: «БОЛЬШАЯ БАНКА ПЕПСИ» ЛУЧШЕМУ ИГРОКУ ПОБЕДИВШЕЙ КОМАНДЫ · +1 ОЧКО КОМАНДЕ",
                RewardChips = new[]
                {
                    "★ «БОЛЬШАЯ БАНКА ПЕПСИ» (МОЖНО ПЕРЕДАТЬ)",
                    "⚔ ОБЫЧНЫЙ БОЙ И ЗОНА ЗАХВАТА",
                    "⚑ +1 ОЧКО КОМАНДЕ",
                },
                TimelineSteps = new[]
                {
                    "1. СЕТАП БАНОК · 0–30 С",
                    "2. ВЫХОД ИЗ ЛОГОТИПА · 30 С",
                    "3. ОХОТА · 310 / 440",
                },
                HeroIconPath = "Hud/event_pepsiman",
                BannerPath = "Hud/item_big_pepsi_can",
                Stages = new[]
                {
                    new StageCard
                    {
                        StepBadge = "ПРОРЫВ АНОМАЛИИ",
                        Title = "Один Пепсимен против обеих команд",
                        IconPath = "Hud/event_pepsiman",
                        Summary = "Раунд идёт по обычным правилам: зона захвата, таймер, уничтожение команды и комбо (G) работают как всегда. Первые 30 с звучит тема Пепсимена, после чего он вылезает прямо из логотипа Пепси в центре зоны.",
                        Bullets = new[]
                        {
                            "После активации звучит Second Warning; Пепсимен неуязвим, виден сквозь туман войны, проходит сквозь стены и преследует ближайшего героя со скоростью 310.",
                            "При таране наносит 200 чистого урона, коротко оглушает (0,55 с) и отбрасывает цель (перезарядка тарана 2,5 с на одного героя; уважает неуязвимость, комбо и щиты).",
                            "Победа засчитывается по обычным правилам раунда; «Большую банку Пепси» получает лучший игрок победившей команды по урону и броскам банок.",
                        },
                        AccentColor = HudTheme.Mana,
                    },
                    new StageCard
                    {
                        StepBadge = "4 АВТОМАТА У ЗОНЫ",
                        Title = "Кола (натравить) и Пепси (личный игнор 5 с)",
                        IconPath = "Hud/item_pepsi_can",
                        Summary = "С 0-й секунды раунда 2 автомата (Пепси и Кола) стоят внутри зоны захвата и ещё 2 (Пепси и Кола) — на флангах за её пределами, равноудалённо для обеих команд.",
                        Bullets = new[]
                        {
                            "Автомат срабатывает от любой способности или автоатаки раз в 12 с и выдаёт банку в инвентарь (или на землю, если слоты заняты). Позиции видны сквозь туман, перезарядка — только при обзоре.",
                            "Если по герою проходит 200 урона за 3 с, из его инвентаря на землю выпадает случайная банка Пепси или Колы.",
                            "Банка Колы (дальность 1000, вражеский герой): вешает «Метку Колы» на 6 с, раскрывает цель в тумане и приводит Пепсимена в ярость — скорость 440, урон тарана 320 чистого.",
                            "Банка Пепси (дальность 1000, в Пепсимена): Пепсимен останавливается на 1,8 с выпить банку, снимает «Метку Колы» с бросившего и полностью игнорирует его 5 с (не берёт в цель и не таранит).",
                        },
                        AccentColor = HudTheme.Crimson,
                    },
                    new StageCard
                    {
                        StepBadge = "НАГРАДА ПОБЕДИТЕЛЯМ",
                        Title = "Большая банка Пепси",
                        IconPath = "Hud/item_big_pepsi_can",
                        Summary = "Одноразовый передаваемый предмет выдаётся лучшему игроку победившей команды по итогам раунда (урон + броски банок).",
                        Bullets = new[]
                        {
                            "Герой садится внутрь гигантской банки на 20 с (неуязвим, выйти без взрыва нельзя). Банка имеет 1200 здоровья, 0% сопротивления магии и иммунитет к оглушению.",
                            "Проезжает сквозь возвышенности и здания, разгоняется от 220 до 750 за 4,5 с, поворачивает за 0,5 с на 90° с сильным замедлением в заносе.",
                            "Способности в нижней панели: Q — мгновенный взрыв, W — уменьшить банку вдвое (легче повороты и быстрее разгон, но ×0,5 урона), E — вернуть гигантский размер (общая перезарядка W/E — 2 с).",
                            "Переезд врага наносит скорость / 2 чистого урона с отбрасыванием (перезарядка 3 с на цель); взрыв в радиусе 500 наносит 1000 (500 в малой форме) чистого урона всем вокруг, включая водителя.",
                        },
                        AccentColor = HudTheme.Gold,
                        FullWidth = true,
                    },
                },
            },
            new RoundEventEntry
            {
                Id = RoundEventId.Round10TohnoMansion,
                TriggerRound = TohnoMansionEventState.EventRound,
                TriggerRoundLabel = "РАУНД 10 · 3-Й РУТ",
                ShortTitle = "Поместье Тоно",
                Title = "ПОМЕСТЬЕ ТОНО",
                Eyebrow = "ИВЕНТ 10-ГО РАУНДА · ФФА (ВСЕ ПРОТИВ ВСЕХ) · 3-Й РУТ ТОНО СИКИ",
                Tagline = "Запускается всегда в начале 10-го раунда, если Тоно Сики успел войти в рут шизофреника (50 Тоно / 50 Наная). Все Слуги переносятся в ночное поместье Тоно в режиме «все против всех» без союзников, верхней панели героев и очков раунда; последний выживший получает нож «Нанацуёру», а после битвы финальная сцена по накопленному шансу (база 20%) решает исход эволюции.",
                RewardBadge = "ТРОФЕЙ «НАНАЦУЁРУ» ПОБЕДИТЕЛЮ · ШАНС САЦУДЗИНКИ",
                RewardChips = new[]
                {
                    "⚔ ФФА · ВСЕ ПРОТИВ ВСЕХ",
                    "👁 ОБЗОР 600 → 1800 (+8/С)",
                    "🔪 ТРОФЕЙ: НАНАЦУЁРУ (РАЗРЕЗ ЗДАНИЙ)",
                    "★ ШАНС САЦУДЗИНКИ (БАЗА 20%)",
                },
                TimelineSteps = new[]
                {
                    "1. ДО 10 РАУНДА · 50 / 50",
                    "2. РАУНД 8 · ПУСТОТА И ОСКОЛКИ",
                    "3. РАУНД 10 · ФФА В ПОМЕСТЬЕ",
                    "4. ПОСЛЕ БИТВЫ · ФИНАЛЬНЫЙ БРОСОК",
                },
                HeroIconPath = "Hud/tohno_eyes",
                BannerPath = "Hud/tohno_portrait",
                Stages = new[]
                {
                    new StageCard
                    {
                        StepBadge = "ЗАПУСК И ШАНС САЦУДЗИНКИ",
                        Title = "Гарантированный запуск и формула превращения (база 20%)",
                        IconPath = "Hud/tohno_d",
                        Summary = "Ивент 10-го раунда запускается всегда, если Тоно находится в руте шизофреника (50 Тоно / 50 Наная). Накопленный процент (база 20%) определяет шанс превращения в Сацудзинки в финальной сцене после битвы (или мгновенно при пропуске ивента голосованием).",
                        Bullets = new[]
                        {
                            "Базовый шанс превращения в Сацудзинки равен 20%.",
                            "Раунды в 3-м руте: +3,5% за каждый прожитый раунд в руте шизофреника.",
                            "Разница в раундах: +2,5% за каждый раунд отставания команды Тоно от соперников (максимум 6 раундов → до +15%).",
                            "Осколки воспоминаний в Пустоте: +1,75% за каждый собранный осколок в случайных комнатах особняка (до 10 осколков → до +17,5%).",
                            "Выход из Пустоты: +5% один раз за успешное открытие выхода ключом и побег из поместья.",
                            "На грани безумия: +5% при 80+ очках Нанаи или +10% при 90+ очках Нанаи (при достижении 100 очков рут прерывается авто-эволюцией в Чистого Нанаю).",
                            "Износ Мистических глаз: +5%, если обзор глаз Тоно опустился ниже 900.",
                        },
                        AccentColor = HudTheme.Crimson,
                    },
                    new StageCard
                    {
                        StepBadge = "ЭТАП 1 · 1:00 · ФФА В ТУМАНЕ",
                        Title = "Все против всех, личное зрение и двери",
                        IconPath = "Hud/tohno_eyes",
                        Summary = "Особняк утопает в ночном тумане. Союзников нет: каждый Слуга враждебен всем остальным (включая бывших напарников), верхняя панель с портретами и счётчиками живых героев скрыта, а передача золота и предметов отключена.",
                        Bullets = new[]
                        {
                            "В начале ивента действует 5-секундная пауза закупки: все Слуги остаются в своих комнатах без возможности двигаться и атаковать, но имеют полный доступ к базовому магазину (1× цены, реликвия, тайник, таланты и Чёрный рынок); таймер этапа и износ глаз при этом стоят на паузе.",
                            "У всех героев (кроме Тоно) личный обзор сначала ограничен радиусом 600, но туман постепенно рассеивается (+8 к обзору каждую секунду, вплоть до полных 1800); Тоно сохраняет полный обзор Мистических глаз (сужающийся на −6/с). Все живые Слуги вне личной видимости скрыты в мире и на миникарте, гибель бойца в тумане отдаётся приглушённым далёким звоном, а павшие участники видят всё поместье без тумана войны.",
                            "Все Слуги получают +100 к скорости передвижения на всё время ивента (ускорение в начале раунда отключено).",
                            "Комбо (G) и Мастера (командные печати, способности, проекции и Меч Зельретча Рин) отключены на время ивента (исключение — Кишибэ Рохан: его Мастер остаётся доступен в поместье, кроме «Снежной бури» Лен); никакие рывки и перелёты не проходят сквозь стены особняка.",
                            "Звуки вне области обзора приглушены; закрытые двери перекрывают линию видимости, со скрипом распахиваются при подходе или рывке, а вдали время от времени хлопают фантомные двери.",
                            "Слуги появляются в случайных комнатах обоих этажей на максимальном расстоянии друг от друга, а Тоно начинает у главного входа с постоянно включёнными Мистическими глазами и сужением обзора −6/с; его собственная механика шизофрении при этом отключается (видения на Тоно не срабатывают, очки Нанаи не тикают).",
                        },
                        AccentColor = HudTheme.Mana,
                    },
                    new StageCard
                    {
                        StepBadge = "ОЧАГИ СВЕТА И ЗАРАЗНОЕ БЕЗУМИЕ",
                        Title = "Канделябры-зеркала, галлюцинации и сердцебиение",
                        IconPath = "Hud/nanaya_d",
                        Summary = "В трёх случайных комнатах стоят очаги света, а безумие поместья и эхо сердцебиения охватывают соперников Тоно.",
                        Bullets = new[]
                        {
                            "Приближение к канделябру-зеркалу зажигает его: личный обзор расширяется на +700 на 10 с (с 1300 в начале раунда и до полных 1800 по мере рассеивания тумана; суженный обзор глаз Тоно также поднимается на +700), герой постепенно восстанавливает 35% от максимального здоровья за 7 с (исцеление сбрасывается при получении любого урона), а силуэт ближайшего живого соперника на миг проявляется сквозь стены.",
                            "Вспышка и звон канделябра выдают комнату соперникам поблизости, превращая свет в приманку или засаду.",
                            "На всех героев, кроме Тоно, периодически обрушиваются внезапные выпады фантома Нанаи с проверкой реакции (промах наносит 120 несмертельного урона и оглушение 0,55 с, не давая стаков Нанаи Тоно; в первые 0,5 с окна неверные нажатия прощаются; после начала пожара выпад становится двойным с двух сторон — две разные клавиши, 2× урона и 2× оглушения при провале) и реже — личные ложные нападения других Слуг из тумана.",
                            "Сердцебиение всех живых героев, кроме самого Тоно, периодически отдаётся в тумане двойным импульсом Мистических глаз и алым застывшим силуэтом на месте, где боец только что находился (Тоно сердцебиением не подсвечивается).",
                        },
                        AccentColor = HudTheme.Crimson,
                    },
                    new StageCard
                    {
                        StepBadge = "ЭТАП 2 · ПОСЛЕ 1:00 · ПОЖАР И ФИНАЛ",
                        Title = "Поместье в огне и исход 3-го рута",
                        IconPath = "Hud/true_tohno_combo",
                        Summary = "Круга захвата и очков раунда нет — ивент решает исключительно исход 3-го рута Тоно. Спустя 1 минуту особняк начинает гореть от внешних стен к главному Фойе.",
                        Bullets = new[]
                        {
                            "Стрелка-ориентир ведёт точно по маршруту (через двери, коридоры и лестницы) к безопасному кругу в главном Фойе поместья; круг сжимается с 5800 до 600 за 55 с, держится 10 с и смыкается за 25 с.",
                            "За пределами безопасного круга Слуги получают нарастающий урон огнём от 4,5% до 14% максимального здоровья в секунду (минимум 28 в секунду).",
                            "Битва в поместье завершается, когда в живых остаётся последний Слуга (гибель Тоно не обрывает ивент): победитель получает непередаваемый нож «Нанацуёру» (рассекает здание в Фуюки щелью на 5 с, перезарядка 15 с; общий пул разрезов с Сацудзинки в глазах), а по накопленному шансу Тоно разыгрывается исход превращения.",
                            "При успехе запускается финальная сцена «Тоно: перехват ножа» и эволюция в Сацудзинки с 13,5-секундным пробуждением на старте 11-го раунда в Фуюки; при неудаче — сцена «Наная: Кёкуси» и мгновенный переход в Чистого Нанаю. Командные очки и белые таланты за раунд не начисляются.",
                        },
                        AccentColor = HudTheme.Gold,
                    },
                },
            },
        };

        public static RoundEventEntry Find(RoundEventId id)
        {
            for (int i = 0; i < Entries.Length; i++)
                if (Entries[i].Id == id) return Entries[i];
            return Entries.Length > 0 ? Entries[0] : null;
        }

        public static Texture2D LoadTexture(string resourcesPath) =>
            HudAssets.LoadTexture(resourcesPath);

        /// <summary>
        /// Builds the rich illustrated event story body (hero header, quick-scan timeline,
        /// paired stage cards, and 2-column showcase tiles) shared identically between
        /// <see cref="EventBriefingPanel"/> and <see cref="EventEncyclopediaPanel"/>.
        /// </summary>
        public static VisualElement BuildEventStoryView(RoundEventEntry entry)
        {
            var container = new VisualElement();
            container.style.flexDirection = FlexDirection.Column;
            container.style.flexShrink = 0;
            if (entry == null) return container;

            container.Add(BuildHeroHeader(entry));

            if (entry.TimelineSteps != null && entry.TimelineSteps.Length > 0)
                container.Add(BuildTimelineRibbon(entry.TimelineSteps));

            var pendingRow = new List<VisualElement>(2);

            void FlushPendingRow()
            {
                if (pendingRow.Count == 0) return;
                if (pendingRow.Count == 1)
                {
                    pendingRow[0].style.width = Length.Percent(100);
                    container.Add(pendingRow[0]);
                }
                else
                {
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Stretch;
                    row.style.justifyContent = Justify.SpaceBetween;
                    row.style.flexShrink = 0;
                    for (int k = 0; k < pendingRow.Count; k++)
                    {
                        pendingRow[k].style.width = Length.Percent(49.2f);
                        pendingRow[k].style.minWidth = 0;
                        row.Add(pendingRow[k]);
                    }
                    container.Add(row);
                }
                pendingRow.Clear();
            }

            for (int i = 0; i < entry.Stages.Length; i++)
            {
                var stage = entry.Stages[i];
                bool fullWidth = stage.FullWidth || (stage.Tiles != null && stage.Tiles.Length > 0);
                var card = BuildStageCard(stage);
                if (fullWidth)
                {
                    FlushPendingRow();
                    card.style.width = Length.Percent(100);
                    container.Add(card);
                }
                else
                {
                    pendingRow.Add(card);
                    if (pendingRow.Count == 2)
                        FlushPendingRow();
                }
            }
            FlushPendingRow();

            return container;
        }

        static VisualElement BuildHeroHeader(RoundEventEntry entry)
        {
            var heroBox = new VisualElement();
            heroBox.style.flexShrink = 0;
            heroBox.style.paddingLeft = 16;
            heroBox.style.paddingRight = 16;
            heroBox.style.paddingTop = 14;
            heroBox.style.paddingBottom = 13;
            heroBox.style.marginBottom = 10;
            heroBox.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Radius(heroBox, 9);
            heroBox.style.borderTopWidth = 2;
            heroBox.style.borderLeftWidth = 1;
            heroBox.style.borderRightWidth = 1;
            heroBox.style.borderBottomWidth = 1;
            heroBox.style.borderTopColor = HudTheme.Gold;
            var edge = new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.50f);
            heroBox.style.borderLeftColor = edge;
            heroBox.style.borderRightColor = edge;
            heroBox.style.borderBottomColor = edge;

            var heroRow = new VisualElement();
            heroRow.style.flexDirection = FlexDirection.Row;
            heroRow.style.alignItems = Align.Center;

            var heroTex = LoadTexture(entry.HeroIconPath);
            if (heroTex != null)
            {
                var emblem = new VisualElement();
                emblem.style.width = 64;
                emblem.style.height = 64;
                emblem.style.marginRight = 14;
                emblem.style.flexShrink = 0;
                emblem.style.backgroundColor = HudTheme.Ink;
                HudChrome.Border(emblem, 2, HudTheme.Gold, 8);
                emblem.style.backgroundImage = new StyleBackground(heroTex);
                emblem.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                heroRow.Add(emblem);
            }

            var textCol = new VisualElement();
            textCol.style.flexGrow = 1;
            textCol.style.flexShrink = 1;
            textCol.style.minWidth = 0;

            var eyebrow = new Label(entry.Eyebrow);
            eyebrow.style.fontSize = 10.5f;
            eyebrow.style.letterSpacing = 1.1f;
            eyebrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            eyebrow.style.color = HudTheme.Gold;
            eyebrow.style.whiteSpace = WhiteSpace.Normal;
            eyebrow.style.marginBottom = 2;

            var title = new Label(entry.Title);
            title.style.fontSize = 22;
            title.style.letterSpacing = 0.5f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = HudTheme.Text;
            title.style.whiteSpace = WhiteSpace.Normal;
            title.style.marginBottom = 4;

            var tagline = new Label(entry.Tagline);
            tagline.style.fontSize = 12;
            tagline.style.color = HudTheme.Steel;
            tagline.style.whiteSpace = WhiteSpace.Normal;

            textCol.Add(eyebrow);
            textCol.Add(title);
            textCol.Add(tagline);
            heroRow.Add(textCol);
            heroBox.Add(heroRow);

            if (entry.RewardChips != null && entry.RewardChips.Length > 0)
            {
                var chipsRow = new VisualElement();
                chipsRow.style.flexDirection = FlexDirection.Row;
                chipsRow.style.flexWrap = Wrap.Wrap;
                chipsRow.style.marginTop = 10;
                chipsRow.style.paddingTop = 9;
                chipsRow.style.borderTopWidth = 1;
                chipsRow.style.borderTopColor = new Color(HudTheme.LineStrong.r, HudTheme.LineStrong.g, HudTheme.LineStrong.b, 0.55f);

                for (int i = 0; i < entry.RewardChips.Length; i++)
                {
                    bool primary = i == 0;
                    var chip = BuildPill(
                        entry.RewardChips[i],
                        primary ? HudTheme.GoldBright : HudTheme.ManaSoft,
                        primary ? new Color(0.24f, 0.18f, 0.06f, 0.96f) : new Color(0.10f, 0.18f, 0.32f, 0.92f),
                        primary ? new Color(HudTheme.Gold.r, HudTheme.Gold.g, HudTheme.Gold.b, 0.72f) : new Color(HudTheme.Mana.r, HudTheme.Mana.g, HudTheme.Mana.b, 0.55f),
                        fontSize: 11f);
                    chip.style.marginRight = 8;
                    chip.style.marginBottom = 2;
                    chipsRow.Add(chip);
                }
                heroBox.Add(chipsRow);
            }
            else if (!string.IsNullOrEmpty(entry.RewardBadge))
            {
                var reward = BuildPill(
                    entry.RewardBadge,
                    HudTheme.GoldBright,
                    new Color(0.24f, 0.18f, 0.06f, 0.96f),
                    new Color(HudTheme.Gold.r, HudTheme.Gold.g, HudTheme.Gold.b, 0.65f),
                    fontSize: 11f);
                reward.style.marginTop = 10;
                heroBox.Add(reward);
            }

            return heroBox;
        }

        static VisualElement BuildTimelineRibbon(string[] steps)
        {
            var bar = new VisualElement();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            bar.style.flexShrink = 0;
            bar.style.marginBottom = 10;
            bar.style.paddingLeft = 10;
            bar.style.paddingRight = 10;
            bar.style.paddingTop = 7;
            bar.style.paddingBottom = 7;
            bar.style.backgroundColor = HudTheme.PanelColor;
            HudChrome.Border(bar, 1, HudTheme.Line, 7);

            for (int i = 0; i < steps.Length; i++)
            {
                var stepLbl = new Label(steps[i]);
                stepLbl.style.flexGrow = 1;
                stepLbl.style.flexBasis = 0;
                stepLbl.style.minWidth = 0;
                stepLbl.style.fontSize = 10.5f;
                stepLbl.style.letterSpacing = 0.6f;
                stepLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                stepLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                stepLbl.style.color = i == 0 ? HudTheme.ManaSoft : i == 1 ? HudTheme.GoldBright : HudTheme.CrimsonSoft;
                stepLbl.style.whiteSpace = WhiteSpace.Normal;
                bar.Add(stepLbl);

                if (i < steps.Length - 1)
                {
                    var arrow = new Label("›");
                    arrow.style.fontSize = 15;
                    arrow.style.unityFontStyleAndWeight = FontStyle.Bold;
                    arrow.style.color = HudTheme.GoldLine;
                    arrow.style.marginLeft = 4;
                    arrow.style.marginRight = 4;
                    arrow.style.flexShrink = 0;
                    bar.Add(arrow);
                }
            }

            return bar;
        }

        static VisualElement BuildStageCard(StageCard stage)
        {
            var card = new VisualElement();
            card.style.flexShrink = 0;
            card.style.minWidth = 0;
            card.style.marginBottom = 10;
            card.style.paddingLeft = 14;
            card.style.paddingRight = 14;
            card.style.paddingTop = 11;
            card.style.paddingBottom = 11;
            card.style.backgroundColor = HudTheme.PanelColor;
            HudChrome.Radius(card, 8);
            card.style.borderLeftWidth = 3;
            card.style.borderRightWidth = 1;
            card.style.borderTopWidth = 1;
            card.style.borderBottomWidth = 1;
            card.style.borderLeftColor = stage.AccentColor;
            card.style.borderRightColor = HudTheme.Line;
            card.style.borderTopColor = HudTheme.Line;
            card.style.borderBottomColor = HudTheme.Line;

            // Stage header row
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.marginBottom = 8;
            head.style.paddingBottom = 7;
            head.style.borderBottomWidth = 1;
            head.style.borderBottomColor = new Color(HudTheme.Line.r, HudTheme.Line.g, HudTheme.Line.b, 0.85f);

            var iconTex = LoadTexture(stage.IconPath);
            if (iconTex != null)
            {
                var icon = new VisualElement();
                icon.style.width = 36;
                icon.style.height = 36;
                icon.style.marginRight = 10;
                icon.style.flexShrink = 0;
                icon.style.backgroundColor = HudTheme.Ink;
                HudChrome.Border(icon, 1, new Color(stage.AccentColor.r, stage.AccentColor.g, stage.AccentColor.b, 0.55f), 6);
                icon.style.backgroundImage = new StyleBackground(iconTex);
                icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                head.Add(icon);
            }

            var headText = new VisualElement();
            headText.style.flexGrow = 1;
            headText.style.flexShrink = 1;
            headText.style.minWidth = 0;

            var badge = new Label(stage.StepBadge);
            badge.style.fontSize = 9.5f;
            badge.style.letterSpacing = 0.9f;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.color = stage.AccentColor;
            badge.style.whiteSpace = WhiteSpace.Normal;

            var title = new Label(stage.Title);
            title.style.fontSize = 14.5f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = HudTheme.Text;
            title.style.whiteSpace = WhiteSpace.Normal;

            headText.Add(badge);
            headText.Add(title);
            head.Add(headText);

            if (!string.IsNullOrEmpty(stage.BannerPath))
            {
                var bannerTex = LoadTexture(stage.BannerPath);
                if (bannerTex != null)
                {
                    var banner = new VisualElement();
                    banner.style.width = 168;
                    banner.style.height = 42;
                    banner.style.marginLeft = 10;
                    banner.style.flexShrink = 0;
                    HudChrome.Radius(banner, 5);
                    banner.style.backgroundImage = new StyleBackground(bannerTex);
                    banner.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    head.Add(banner);
                }
            }
            card.Add(head);

            if (stage.KeyChips != null && stage.KeyChips.Length > 0)
            {
                var chipsRow = new VisualElement();
                chipsRow.style.flexDirection = FlexDirection.Row;
                chipsRow.style.flexWrap = Wrap.Wrap;
                chipsRow.style.marginBottom = 7;
                for (int k = 0; k < stage.KeyChips.Length; k++)
                {
                    var chip = BuildPill(
                        stage.KeyChips[k],
                        HudTheme.Lighten(stage.AccentColor, 0.35f),
                        new Color(stage.AccentColor.r * 0.18f, stage.AccentColor.g * 0.18f, stage.AccentColor.b * 0.18f, 0.92f),
                        new Color(stage.AccentColor.r, stage.AccentColor.g, stage.AccentColor.b, 0.45f),
                        fontSize: 10f);
                    chip.style.marginRight = 6;
                    chip.style.marginBottom = 4;
                    chipsRow.Add(chip);
                }
                card.Add(chipsRow);
            }

            if (!string.IsNullOrEmpty(stage.Summary))
            {
                var sum = new Label(stage.Summary);
                sum.style.fontSize = 11.5f;
                sum.style.color = HudTheme.Muted;
                sum.style.whiteSpace = WhiteSpace.Normal;
                sum.style.marginBottom = 7;
                card.Add(sum);
            }

            if (stage.Bullets != null && stage.Bullets.Length > 0)
            {
                for (int b = 0; b < stage.Bullets.Length; b++)
                {
                    var bRow = new VisualElement();
                    bRow.style.flexDirection = FlexDirection.Row;
                    bRow.style.alignItems = Align.FlexStart;
                    bRow.style.marginBottom = b < stage.Bullets.Length - 1 ? 5 : 0;

                    var dot = new VisualElement();
                    dot.style.width = 5;
                    dot.style.height = 5;
                    dot.style.marginTop = 6;
                    dot.style.marginRight = 8;
                    dot.style.flexShrink = 0;
                    HudChrome.Radius(dot, 3);
                    dot.style.backgroundColor = stage.AccentColor;

                    var line = new Label(stage.Bullets[b]);
                    line.style.flexGrow = 1;
                    line.style.flexShrink = 1;
                    line.style.minWidth = 0;
                    line.style.fontSize = 11.5f;
                    line.style.color = HudTheme.Text;
                    line.style.whiteSpace = WhiteSpace.Normal;

                    bRow.Add(dot);
                    bRow.Add(line);
                    card.Add(bRow);
                }
            }

            // 2-column grid for PictureTiles (never squeezes N tiles into one cramped horizontal row!).
            if (stage.Tiles != null && stage.Tiles.Length > 0)
            {
                var grid = new VisualElement();
                grid.style.flexDirection = FlexDirection.Column;
                grid.style.marginTop = 2;

                for (int t = 0; t < stage.Tiles.Length; t += 2)
                {
                    bool hasPair = t + 1 < stage.Tiles.Length;
                    bool isLastRow = t + 2 >= stage.Tiles.Length;
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Stretch;
                    row.style.justifyContent = Justify.SpaceBetween;
                    if (!isLastRow) row.style.marginBottom = 8;

                    var leftTile = BuildPictureTile(stage.Tiles[t]);
                    leftTile.style.width = hasPair ? Length.Percent(49.3f) : Length.Percent(100);
                    row.Add(leftTile);

                    if (hasPair)
                    {
                        var rightTile = BuildPictureTile(stage.Tiles[t + 1]);
                        rightTile.style.width = Length.Percent(49.3f);
                        row.Add(rightTile);
                    }

                    grid.Add(row);
                }
                card.Add(grid);
            }

            if (!string.IsNullOrEmpty(stage.CalloutText))
            {
                var callout = new VisualElement();
                callout.style.flexDirection = FlexDirection.Row;
                callout.style.alignItems = Align.Center;
                callout.style.marginTop = 10;
                callout.style.paddingLeft = 11;
                callout.style.paddingRight = 11;
                callout.style.paddingTop = 8;
                callout.style.paddingBottom = 8;
                callout.style.backgroundColor = new Color(0.16f, 0.13f, 0.08f, 0.94f);
                HudChrome.Border(callout, 1, new Color(HudTheme.Gold.r, HudTheme.Gold.g, HudTheme.Gold.b, 0.50f), 6);

                if (!string.IsNullOrEmpty(stage.CalloutBadge))
                {
                    var badgeLbl = BuildPill(
                        stage.CalloutBadge,
                        HudTheme.GoldBright,
                        new Color(0.30f, 0.21f, 0.06f, 0.98f),
                        new Color(HudTheme.Gold.r, HudTheme.Gold.g, HudTheme.Gold.b, 0.80f),
                        fontSize: 10f);
                    badgeLbl.style.marginRight = 10;
                    badgeLbl.style.flexShrink = 0;
                    callout.Add(badgeLbl);
                }

                var txt = new Label(stage.CalloutText);
                txt.style.flexGrow = 1;
                txt.style.flexShrink = 1;
                txt.style.minWidth = 0;
                txt.style.fontSize = 11.5f;
                txt.style.color = HudTheme.Text;
                txt.style.whiteSpace = WhiteSpace.Normal;
                callout.Add(txt);

                card.Add(callout);
            }

            return card;
        }

        static VisualElement BuildPictureTile(PictureTile tile)
        {
            var box = new VisualElement();
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.FlexStart;
            box.style.minWidth = 0;
            box.style.paddingLeft = 10;
            box.style.paddingRight = 11;
            box.style.paddingTop = 9;
            box.style.paddingBottom = 9;
            box.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Radius(box, 7);
            box.style.borderLeftWidth = 3;
            box.style.borderRightWidth = 1;
            box.style.borderTopWidth = 1;
            box.style.borderBottomWidth = 1;
            box.style.borderLeftColor = tile.AccentColor;
            box.style.borderRightColor = HudTheme.Line;
            box.style.borderTopColor = HudTheme.Line;
            box.style.borderBottomColor = HudTheme.Line;

            var tTex = LoadTexture(tile.IconPath);
            var iconFrame = new VisualElement();
            iconFrame.style.width = 48;
            iconFrame.style.height = 48;
            iconFrame.style.marginRight = 10;
            iconFrame.style.flexShrink = 0;
            iconFrame.style.paddingLeft = 2;
            iconFrame.style.paddingRight = 2;
            iconFrame.style.paddingTop = 2;
            iconFrame.style.paddingBottom = 2;
            iconFrame.style.backgroundColor = HudTheme.Ink;
            HudChrome.Border(iconFrame, 1, new Color(tile.AccentColor.r, tile.AccentColor.g, tile.AccentColor.b, 0.55f), 6);
            if (tTex != null)
            {
                var img = new VisualElement();
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                HudChrome.Radius(img, 4);
                img.style.backgroundImage = new StyleBackground(tTex);
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                iconFrame.Add(img);
            }
            box.Add(iconFrame);

            var content = new VisualElement();
            content.style.flexDirection = FlexDirection.Column;
            content.style.flexGrow = 1;
            content.style.flexShrink = 1;
            content.style.minWidth = 0;

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.alignItems = Align.Center;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.marginBottom = 2;

            var nameLbl = new Label(tile.Title);
            nameLbl.style.flexGrow = 1;
            nameLbl.style.flexShrink = 1;
            nameLbl.style.minWidth = 0;
            nameLbl.style.marginRight = 6;
            nameLbl.style.fontSize = 12.5f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = HudTheme.Text;
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            topRow.Add(nameLbl);

            if (!string.IsNullOrEmpty(tile.PriceBadge))
            {
                var pricePill = BuildPill(
                    tile.PriceBadge,
                    HudTheme.Lighten(tile.AccentColor, 0.25f),
                    new Color(tile.AccentColor.r * 0.16f, tile.AccentColor.g * 0.16f, tile.AccentColor.b * 0.16f, 0.96f),
                    new Color(tile.AccentColor.r, tile.AccentColor.g, tile.AccentColor.b, 0.60f),
                    fontSize: 10.5f);
                pricePill.style.flexShrink = 0;
                topRow.Add(pricePill);
            }
            content.Add(topRow);

            if (!string.IsNullOrEmpty(tile.TagBadge))
            {
                var tagLbl = new Label(tile.TagBadge);
                tagLbl.style.fontSize = 9.5f;
                tagLbl.style.letterSpacing = 0.5f;
                tagLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                tagLbl.style.color = new Color(tile.AccentColor.r, tile.AccentColor.g, tile.AccentColor.b, 0.90f);
                tagLbl.style.whiteSpace = WhiteSpace.Normal;
                tagLbl.style.marginBottom = 3;
                content.Add(tagLbl);
            }

            var descLbl = new Label(tile.Details);
            descLbl.style.fontSize = 11f;
            descLbl.style.color = HudTheme.Steel;
            descLbl.style.whiteSpace = WhiteSpace.Normal;
            content.Add(descLbl);

            box.Add(content);
            return box;
        }

        static Label BuildPill(string text, Color fg, Color bg, Color border, float fontSize)
        {
            var lbl = new Label(text);
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = fg;
            lbl.style.backgroundColor = bg;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.paddingLeft = 7;
            lbl.style.paddingRight = 7;
            lbl.style.paddingTop = 2;
            lbl.style.paddingBottom = 2;
            HudChrome.Border(lbl, 1, border, 4);
            return lbl;
        }
    }
}
