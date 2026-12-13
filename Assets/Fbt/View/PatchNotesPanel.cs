using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Main Menu "Патчи" panel displaying structured, versioned balance patch notes
    /// with Dota-style portraits and inline ability/item icons, plus static lookups
    /// driven from the latest patch (<see cref="Versions"/>[0]) for Codex "НОВОЕ" badges.
    /// </summary>
    internal sealed class PatchNotesPanel
    {
        enum PatchChangeKind : byte
        {
            Buff = 0,
            Nerf = 1,
            Adjust = 2,
            New = 3,
        }

        readonly struct PatchChange
        {
            public readonly PatchChangeKind Kind;
            public readonly string Text;
            public readonly string IconPath;
            public readonly bool IsPortrait;
            public readonly string LoadoutTag;
            public readonly ItemId[] AffectedItems;

            public PatchChange(
                PatchChangeKind kind,
                string text,
                string iconPath = null,
                bool isPortrait = false,
                string loadoutTag = null,
                ItemId[] affectedItems = null)
            {
                Kind = kind;
                Text = text;
                IconPath = iconPath;
                IsPortrait = isPortrait;
                LoadoutTag = loadoutTag;
                AffectedItems = affectedItems;
            }
        }

        readonly struct PatchGroup
        {
            public readonly string Title;
            public readonly string CategoryLabel;
            public readonly string CategoryClass;
            public readonly string IconPath;
            public readonly bool IsPortrait;
            public readonly string[] AffectedLoadouts;
            public readonly PatchChange[] Changes;

            public PatchGroup(
                string title,
                string categoryLabel,
                string categoryClass,
                string iconPath,
                bool isPortrait,
                PatchChange[] changes,
                string[] affectedLoadouts = null)
            {
                Title = title;
                CategoryLabel = categoryLabel;
                CategoryClass = categoryClass;
                IconPath = iconPath;
                IsPortrait = isPortrait;
                AffectedLoadouts = affectedLoadouts;
                Changes = changes;
            }
        }

        readonly struct PatchVersion
        {
            public readonly string Version;
            public readonly string Date;
            public readonly string Summary;
            public readonly PatchGroup[] Groups;

            public PatchVersion(string version, string date, string summary, PatchGroup[] groups)
            {
                Version = version;
                Date = date;
                Summary = summary;
                Groups = groups;
            }
        }

        static readonly PatchVersion[] Versions =
        {
            new PatchVersion(
                "0.6.3",
                "2026-12-08",
                "Добавлен Билли Кид, хотфикс Часов Данте, сброс Разрушения Ли Шувэня при смерти, новые предметы и правки Зеницу, Икки, Веспы, Лэй Хэна и Стальной Биты",
                new[]
                {
                    new PatchGroup(
                        "Билли Кид",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/billy_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен новый играбельный Слуга — Билли Кид: дальнобойные атаки, барабан револьвера на 6 патронов справа от полоски здоровья, переключатель D «Запас пуль» (усиливает Q, W, E и R; базовые атаки патроны не расходуют) и перезарядка F.",
                                "Hud/billy_bullets_to_spare"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Q «Коварный выстрел» (LVL 1, подготовка 0.28 с): векторное направление первого рикошета и авто-рикошеты с D. W «Осколочный выстрел» (LVL 1, подготовка 0.35 с, КД 10 с): векторный разлёт 6 видимых дробинок (65°) от земли, стен или объектов; с D — урон от макс. здоровья и оглушение 0.3 с за каждую попавшую дробинку (до 0.9 с). Весь урон умений Билли целиком масштабируется от Ловкости без базового урона.",
                                "Hud/billy_triple_shot"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "E «Отскок» (КД 10 с; базово останавливается о стены; LVL 1 веер под D), R «Полдень» (LVL 2, КД 30 с, сужающийся конус) и комбо G «Шесть выстрелов» (LVL 3, отскок с перезарядкой, вид от первого лица с револьвером, обзор врагов сквозь стены и до 6 глобальных 3D-выстрелов с попаданиями в голову ×1.3 и 6-м выстрелом ×1.5).",
                                "Hud/billy_combo",
                                affectedItems: new[] { ItemId.BillyRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Белые таланты Билли (1–8): «Удлинённый ствол» (+100 к дальности Q и W), «Тяжёлая пуля» (+0.35 × ЛОВ к основному урону Q и +0.2 × ЛОВ к рикошетам), «Ловкие руки» (+8 Ловкости), «Орлиный глаз» (+300 к дальности обзора), «Роковой полдень» (+0.4 × ЛОВ к базовому урону R и +15% перевода в чистый урон под D, до 30%), «Защитный отскок» (щит LVL 1 на 360° на время отскока E), «Счастливая монета» (+100 макс. здоровья и +30 скорости) и «Затяжной прицел» (+1.5 с длительности баффа E и +10 ЛОВ, +10 → +20 при базовых +10 ЛОВ на E).",
                                "Hud/billy_trickshot"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Жёлтые таланты Билли: «Заначка» (F сокращает КД всех умений на 6 с и даёт 600 скорости передвижения с невосприимчивостью к замедлениям скорости на 2 с), «Искусство побега» (E проходит сквозь стены, а попадание усиленного E ограничивает обзор цели до 200 на 1.5 с), «Громовержец» (открывает T: КД 40 с, оглушение 0.5 с за пулю и −7.5% маг. сопротивления за попадание, до −22.5%) и «Разыскивается» (выбор цели награды в верхней панели, плакат WANTED, чутьё сквозь туман, +1500 золота Билли, +750 союзникам, барьер 500 и +30% скорости на 10 с).",
                                "Hud/billy_highnoon"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Красный талант 1 Билли — «Глазами стрелка»: навсегда переводит Билли в режим от первого лица без чёрно-белого фильтра от G с разделённым интерфейсом (способности слева, инвентарь и лавка справа, мини-карта сверху слева, индикатор патронов и скорости у прицела с переключением на карточку справа в настройках), кругом общей дальности Q/W на земле, отображением здоровья и эффектов над врагами, индикацией прицела вне дальности Q, прыжками через низкие предметы и с открытых уступов на доступную площадку, распрыжкой (до 500 скорости с револьвером и до 750 с ножом; получение любого урона полностью сбрасывает набранную скорость распрыжки) и отдельной вкладкой «Настройки → От 1-го лица» (WASD + Пробел, Q — револьвер/нож с 7 моделями ножей включая Боуи и Тычковые, руками в перчатках, звуками и осмотром/вращением на F; нож даёт +70 скорости и удары в ближнем бою без траты патронов и КД Q/W: ЛКМ — быстрый взмах на 40 урона с КД 0.42 с, ПКМ — тяжёлый удар на 80 урона и 120 в спину с КД 0.85 с, переключение обратно на револьвер и применение способностей заблокированы до окончания КД удара ножом; с револьвером: ЛКМ — мгновенный 3D-выстрел Q без рикошета с КД 0.45 с и сниженным на 40% уроном за 1 патрон с попаданием в голову ×1.35, ПКМ — ускоренный бесплатный усиленный W с подготовкой 0.16 с и сниженным на 20% уроном, Shift — направленный отскок E, R — перезарядка 2 с с внутренним КД «Заначки» 10 с, E — «Полдень», T и G на прежних клавишах, D всегда активна, кирпичи летят по взгляду, Alt освобождает курсор).",
                                "Hud/billy_bullets_to_spare"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Красный талант 2 Билли — «Быстрая рука»: полностью убирает время подготовки Q (0.28 → 0 с) и W (0.35 → 0 с, скорость основной пули +75%: 2000 → 3500; для баланса урон W снижен на 20%, а оглушение усиленных дробинок D — с 0.3 до 0.2 с за попадание, до 0.6 с); позволяет применять E прямо на врага в радиусе 750 (область видна кругом, враг под курсором подсвечивается золотом и прицелом) — Билли отскакивает от цели и встаёт в огневую стойку на 6 выстрелов (до 4 с; выход после 6-го выстрела, движением, остановкой, контролем или R / T / G), в которой Q стреляет без перезарядки, летит прямо без рикошета, не тратит патроны D и наносит 70% от основного урона; подготовка и удержание R «Полдень» больше не сбиваются обычным оглушением (прерываются только сильным оглушением, безмолвием или гибелью; во время оглушения залп нельзя спустить досрочно, но он выстрелит по завершении).",
                                "Hud/billy_trickshot"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Баланс Билли: снижен урон W (основная пуля 2.25 → 1.85 × ЛОВ, дробинка 1.60 → 1.30 × ЛОВ, бонус от макс. здоровья под D 3% → 2.5%) и R (базовый множитель 2.90 → 2.40 × ЛОВ, макс. ×4: 11.6 → 9.6 × ЛОВ); в режиме от 1-го лица выстрел ЛКМ (Q) усилен (0.50 → 0.60× от обычной Q), W готовится быстрее (0.35 → 0.16 с), но наносит на 20% меньше урона, предел скорости распрыжки снижен на 100 (600 → 500 с револьвером, 850 → 750 с ножом), а патроны и скорость по умолчанию отображаются прямо под прицелом.",
                                "Hud/billy_highnoon"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Комбо G «Шесть выстрелов» переработано против расстрела в упор: задержка между выстрелами увеличена (0.42 → 0.55 с), базовый множитель снижен (3.80 → 3.40 × ЛОВ), урон теперь масштабируется с дистанцией от 50% вблизи (≤ 600) до 100% на снайперской дистанции (≥ 1800) с индикатором процента урона над прицелом; попадания в корпус больше не оглушают (0.20 → 0 с), а попадания в голову оглушают на 0.35 с (вместо 0.50 с) только с расстояния ≥ 1000 и не чаще раза в 1.5 с по одной цели.",
                                "Hud/billy_g",
                                affectedItems: new[] { ItemId.BillyRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Вкладка «Настройки → От 1-го лица»: добавлен переключатель управления Мастером от первого лица (печати Q/W, «Выстрел Истока» Кирицугу и «Натиск Геракла» Иллии наводятся по прицелу; Alt + клавиша применяет способность на себя — например, орбиту мечей Широ; кошка Лен управляется от первого лица через WASD и атакует по ЛКМ), переключатель переноса мини-карты в нижний левый угол и исправление нажатий с зажатым Alt на кнопки Талантов, Грааля, Лавки и интерфейса.",
                                "Hud/billy_bullets_to_spare"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),

                    new PatchGroup(
                        "Агацума Зеницу",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/zenitsu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Базовая ловкость снижена (70 → 62); время до взрыва метки D увеличено (0.3 → 0.4 с); базовый множитель урона метки D снижен на 25% (1.75 → 1.3125 × ЛОВ, 1.5625 с Белым 4).",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Перезарядка Q, W и E увеличена (15 → 20 с; 17.5 с с талантами); боевой уровень R и T снижен с LVL 3 до LVL 2 (LVL 1 → LVL 2 на полном заряде).",
                                "Hud/zenitsu_r"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Красный 2 «Бесконечный гром»: убрано микрооглушение с молнии при взрыве метки D; пассивное восстановление заряда теперь добавляет +0.1/с к базовым +0.1/с (итого +0.2/с вместо 0.25/с); радиус появления громового круга снижен до 1000, добавлено ограничение радиуса клика 1000 с кольцом дальности вокруг Зеницу (видно только ему), активация круга по умолчанию перенесена на атаку (A) с переключением на ПКМ по правой кнопке на иконке D, а сокращение перезарядки умений снижено (3 → 1.5 с).",
                                "Hud/zenitsu_f"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Жёлтый 2 «Форма молнии»: исправлен перехват векторного отскока на Q/E/R — обычные нажатия, QuickRelease и наведение сквозь стену проходят препятствия насквозь, а отскок срабатывает только при явном отведении курсора от стены.",
                                "Hud/zenitsu_e"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Особенность героя (D): пассивное восстановление заряда +0.1/с в бою; прерванные во время подготовки способности (Q, W, E, F, R, T) не уходят на перезарядку и возвращают заряд; каждая единица накопленного заряда даёт +5 к скорости передвижения.",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Громовой танец (T, дальний режим): перед 0.5 с паузой финала Зеницу повторно наводится на текущую позицию видимой цели.",
                                "Hud/zenitsu_t"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Максимальная скорость рывков Q, W, E, R и T снижена до 3800.",
                                "Hud/zenitsu_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Громовое комбо (G): случайные молнии на арене теперь оглушают на 0.1 с; полёт больше не даёт обзора врагов сквозь туман войны и не открывает область в небе, а во время пролёта G → Q Зеницу раскрывается врагам на карте и миникарте сквозь туман войны.",
                                "Hud/zenitsu_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),

                    new PatchGroup(
                        "Предметы",
                        "МАГАЗИН",
                        "cat-economy",
                        "Hud/item_doom_shroom",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен предмет «Пиво» в Чёрный рынок Кирицугу (фиолетовый тир — 2000 з., КД 30 с, расходуется после применения с сохранением КД на герое): мгновенно заполняет до максимума уникальный ресурс героя (заряд Зеницу, Син Веспы, Гармонию/Разрушение Ли Шувэня, барабан обычных патронов Лэй Хэна, Боевой дух Металлической Биты, барабан Билли).",
                                "Hud/item_craft_beer",
                                affectedItems: new[] { ItemId.CraftBeer }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен предмет «Взрывной гриб» из WC3 jo_fbt (базовая лавка — 5000 з., синий тир Чёрного рынка — 3750 з.): пассивно при смерти героя расходуется и ставит растущий гриб с задержкой 3 с — взрыв наносит 1600 маг. урона и 2 с оглушения в радиусе 500 (500 урона и 1 с оглушения в кольце 500–1100); убран лишний эффект попадания на врагах.",
                                "Hud/item_doom_shroom",
                                affectedItems: new[] { ItemId.DoomShroom }),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Часы Данте: стоимость увеличена (6000 → 10000 з.), перезарядка увеличена (30 → 90 с), теперь снимаются лёгким развеиванием.",
                                "Hud/item_dante_clock",
                                affectedItems: new[] { ItemId.DanteClock }),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Свиной кирпич (цель): попадание теперь накладывает лёгкое развеивание (снимает с цели базовые усиления).",
                                "Hud/item_pig_brick",
                                affectedItems: new[] { ItemId.PigBrick }),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Шаг в тень: задержка исчезновения увеличена (0.5 → 1 с).",
                                "Hud/item_vanish_step",
                                affectedItems: new[] { ItemId.VanishStep }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Меч Зельретча больше не сбрасывает перезарядку другого Меча Зельретча.",
                                "Hud/item_zelretch_sword",
                                affectedItems: new[] { ItemId.ZelretchSword }),
                        }),

                    new PatchGroup(
                        "Иллиясфиль фон Айнцберн",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/iliya_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Благословение Иллии (F): длительность изменена (30 → 15 с базово, 25 с с улучшением), бонус урона снижен (15% / 25% → 10% / 20%), а +1 боевой LVL теперь даётся только с Улучшением Мастера.",
                                "Hud/iliya_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ilyasviel }),

                    new PatchGroup(
                        "Куроганэ Икки",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ikki_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Прыжок (E → E): удар при приземлении больше не проверяет защиту цели — проходит сквозь фронтальный блок, как Q.",
                                "Hud/ikki_e"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный 2 «Итто Расэцу»: проклятие больше не запрещает лечение.",
                                "Hud/ikki_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),

                    new PatchGroup(
                        "Ли Шувэнь",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/li_shuwen_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Очки Разрушения (и заряженный рывок D) теперь сбрасываются до 0 при смерти; при выживании в раунде по-прежнему сохраняются.",
                                "Hud/li_shuwen_d_destruction"),
                        },
                        affectedLoadouts: new[] { Loadouts.LiShuwen }),

                    new PatchGroup(
                        "Веспа Крабро",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/vespa_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Манг (望): бонус +1 LVL за стак теперь действует только на способности Веспы и не повышает LVL предметов.",
                                "Hud/vespa_mang"),
                        },
                        affectedLoadouts: new[] { Loadouts.Vespa }),

                    new PatchGroup(
                        "Лэй Хэн",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/lei_heng_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Красный талант «Lei Heng» — Shin (心): убран бонус +1 LVL к способностям.",
                                "Hud/lei_heng_shin"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный талант «Tiantui Star [天退星]»: лимит стаков Burn увеличен на +5 (20 → 25).",
                                "Hud/lei_heng_savage_ammo"),
                        },
                        affectedLoadouts: new[] { Loadouts.LeiHeng }),

                    new PatchGroup(
                        "Стальная Бита",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/metal_bat_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Базовое здоровье снижено (2300 → 2000); Белый 1 «Тяжёлый сплав»: бонус к макс. здоровью изменён (+200 → +150; итого 2150 HP, +10 Силы сохранено).",
                                "Hud/metal_bat_d"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "W «Использование окружения» и подброшенные от R объекты больше не работают как щиты базово; с талантом «Король подачи» (Белый 7) получают щит LVL 1 (вместо LVL 2).",
                                "Hud/metal_bat_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Жёлтый 2 «Тяжёлый мяч» (D): применение теперь мгновенно откатывает Q (+1 заряд при 2 зарядах Q); урон увеличен (0.9 → 1.2 × Силы).",
                                "Hud/metal_bat_d2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Q «Хоум-ран» и R «Избиение Дракона»: направление удара фиксируется в момент нажатия и больше не меняется во время подготовки.",
                                "Hud/metal_bat_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Красный 1 «Несломленный дух»: смерть от окончания эффекта бессмертия отменяет Часы Данте и не даёт воскреснуть.",
                                "Hud/metal_bat_t",
                                affectedItems: new[] { ItemId.DanteClock }),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),

                    new PatchGroup(
                        "Грааль, HUD и наблюдатели",
                        "СИСТЕМА",
                        "cat-systems",
                        "Hud/grail_avarice",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Осколок алчности (Грааль на атрибуты): бонус ко всем характеристикам снижен (+25 → +10).",
                                "Hud/grail_avarice"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "В настройках (вкладка «Выделение») добавлена настройка цветов полосок здоровья (своей, союзников и врагов) с пресетами, HSV/HEX-палитрой и опцией «Союзники как своя».",
                                "Hud/icon_swords"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Верхняя панель (шапка, счёт, рамки карточек и бар захвата зоны) теперь красится в реальные цвета команд (Синие / Красные), сохраняя свою команду слева.",
                                "Hud/icon_swords"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Наблюдатели получили разделение цветов команд (Синие / Красные по умолчанию) и переключатель «Команды / За Синих / За Красных» в верхней панели для отображения союзников и врагов по выбору.",
                                "Hud/icon_swords"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлена ошибка синхронизации снапшота при активации Часов Данте Стальной Битой с Боевым Духом выше 100 (с красным талантом №1).",
                                "Hud/item_dante_clock"),
                        }),
                }),

            new PatchVersion(
                "0.6.2",
                "2026-12-08",
                "Реворк Зеницу и его Красного №2, ПКМ-переключение наведения у Икки, правки Ли Шувэня, нерф Стальной Биты и Лэй Хэна, LVL только на способности и откат КД в смерти",
                new[]
                {
                    new PatchGroup(
                        "Агацума Зеницу",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/zenitsu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Базовая ловкость повышена до 70 (Белый 1: +4 ЛОВ до 74), урон от талантов снижен (Белый 4: +0.25 × ЛОВ до 2.0 × ЛОВ; Белый 7: +0.05 × ЛОВ за прыжок W; Белый 8: +0.25 × ЛОВ на финал R/T); из «Формы молнии» (Жёлтый 2) убрана защита от способностей по площади (чистый урон и проход сквозь препятствия сохранены).",
                                "Hud/zenitsu_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Векторный отскок Q, E и R от стен и зданий доступен по умолчанию без таланта («Отражённая вспышка» Жёлтый 4 открывает F «Божественная скорость»); скорость рывка W повышена на +25% (875–6750).",
                                "Hud/zenitsu_q"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный 2 «Бесконечный гром»: пассивный прирост заряда повышен (0.1 → 0.25/с); прок метки D бьёт врага молнией с неба (3% макс. ХП чистым уроном, микрооглушение 0.1 с, +1 заряд, −5 с КД круга); раз в 20 с в радиусе 1200 появляется видимый только Зеницу круг радиусом 300 на 10 с — клик ПКМ телепортирует туда с ударом молнии, даёт +1 заряд и снижает КД умений на −3 с.",
                                "Hud/zenitsu_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Убраны оглушения со способностей и талантов (Q, W, D, R, F, G, «Усиленное добивание», «Громовой отпор» — сохранены стан E 0.325–1.625 с, подбрасывания полных E/R и микрооглушения на T: 0.195 с импульсы, 0.15 с проходы и финал); метки D снимаются обычным развеиванием.",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Взрыв метки D ускорен (0.6 → 0.3 с) и замедляет врага на 80% на 1 с; полёт комбо G больше не замораживает таймер раунда и отсчёт поражения.",
                                "Hud/zenitsu_e"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),

                    new PatchGroup(
                        "Куроганэ Икки",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ikki_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Наведение по курсору (Q, W, T и R → Q) перенесено на ПКМ-переключение по кнопкам способностей в HUD; Красный 1 («Вечная Шура») оставляет только постоянную пассивную Шуру.",
                                "Hud/ikki_q"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Реакция T теперь срабатывает также на повторное нажатие (выпуск) заряжаемых способностей, а с талантом «Инстинкт и выпад» — ещё и на применение вражеских предметов.",
                                "Hud/ikki_t"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Бонус +1 LVL Итто Расэцу теперь действует только на способности Икки и их защиты и не повышает LVL предметов.",
                                "Hud/ikki_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),

                    new PatchGroup(
                        "Ли Шувэнь",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/li_shuwen_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "E («Сокрушающее плечо» и клон «Встречного тарана») повышена до LVL 2; очки Гармонии и Разрушения сохраняются между раундами и не спадают в фазе закупки; над врагом отображаются стаки ослабления Ли Шувэня (видно только ему).",
                                "Hud/li_shuwen_e"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Путь гармонии (D): лимит стаков ослабления повышен (50 → 100); контрстойка F срабатывает от ≥ 50 входящего урона и восстанавливает +100 Гармонии.",
                                "Hud/li_shuwen_d_harmony"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Путь разрушения (D): комбо G сохраняет LVL 3 (описание G переведено на китайский по умолчанию); скейл урона в спину на R повышен до ×1.5.",
                                "Hud/li_shuwen_d_destruction"),
                        },
                        affectedLoadouts: new[] { Loadouts.LiShuwen }),

                    new PatchGroup(
                        "Лэй Хэн",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/lei_heng_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Комбо G больше не пополняет барабан при промахе или срыве подготовки — патроны Savage заряжаются только при захвате цели.",
                                "Hud/lei_heng_g"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Красный талант «Lei Heng» ослаблен на −30%: маг. защита Extreme Strength 0.5% → 0.35% за стак, скорость рывков 1.5% → 1.05% за стак, реген вне боя 1% → 0.7% макс. ХП/с, бонус к базе R +0.75× → +0.525×, Shin DR 15% → 10.5% и лечение от способностей 20% → 14%.",
                                "Hud/lei_heng_shin"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Бонусы LVL Лэй Хэна (Shin, Звезда Тяньтуй и метка Prey) теперь влияют только на его способности и не повышают LVL предметов.",
                                "Hud/lei_heng_prey"),
                        },
                        affectedLoadouts: new[] { Loadouts.LeiHeng }),

                    new PatchGroup(
                        "Стальная Бита",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/metal_bat_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Скейлы урона всех способностей, столкновений и запущенных объектов снижены на −25%; все запускаемые битой уличные объекты (включая машины, деревья и подброшенные W/R) имеют LVL 1.",
                                "Hud/metal_bat_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),

                    new PatchGroup(
                        "Мастера, предметы и система",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/item_zelretch_sword",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Тосака Рин: базовая перезарядка Меча Зельретча снижена вдвое (360 → 180 с).",
                                "Hud/item_zelretch_sword",
                                loadoutTag: Loadouts.Rin,
                                affectedItems: new[] { ItemId.ZelretchSword }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Страшилка: сундук-приманка скрыт от врагов до срабатывания (союзники видят его в невидимости).",
                                "Hud/item_ward_sentry",
                                affectedItems: new[] { ItemId.Strashilka }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Перезарядка всех способностей продолжает идти, пока герой мёртв; исправлены столкновения LVL (LVL 1 снаряд больше не пробивает LVL 2+ рывки при лаг-компенсации) и откаты Часов Данте при гибели от горения.",
                                null),
                        }),
                }),

            new PatchVersion(
                "0.6.1",
                "2026-12-07",
                "Новый Слуга Стальная Бита и разрушаемые объекты Фуюки, «Контракт (НЕ СВО)» и «Даст прозрения», лавка базы и варды, реворк «Стража реакции», баланс Мастеров и всех Слуг",
                new[]
                {
                    new PatchGroup(
                        "Стальная Бита",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/metal_bat_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен новый Слуга — Стальная Бита (силач-отбивающий): пассивный Боевой Дух (D, 0–100) ускоряет бег, касты и усиливает урон, а «Глаз Бэттера» замедляет встречные снаряды в секторе перед собой.",
                                "Hud/metal_bat_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Интерактивные объекты Фуюки: машины, деревья, фонари, автоматы, скамейки, люки и уличный мусор можно подбрасывать (W / R) и выбивать во врагов битой (Q / E) вместе с вражескими и союзными снарядами; F крутит «Дикий Торнадо» с отражением снарядов.",
                                "Hud/metal_bat_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Дерево из 14 талантов (включая две ветки ультимейта T — контрстойка «НЕ УПАЛ» с бессмертием до 150 Духа и перехват «ЛОВЛЮ!»), реликвия «Несокрушимая Стальная Бита» и комбо G «Жестокий Натиск».",
                                "Hud/item_metal_bat_relic",
                                affectedItems: new[] { ItemId.MetalBatRelic }),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),

                    new PatchGroup(
                        "Предметы, лавка базы и варды",
                        "ЛАВКА И ЧР",
                        "cat-shop",
                        "Hud/item_contract",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Контракт (НЕ СВО) — эпический предмет Чёрного рынка (6 000 зол., 1 зар., КД 180 с, можно применять в фазе закупки): выбор вражеского героя на следующий раунд. Исчезает после использования (КД сохраняется на герое). Даёт взаимный обзор самой цели в тумане войны (без обзора вокруг неё), ×2 урона от союзников партнёра по контракту и 150% зеркального летального урона при атаке друг друга.",
                                "Hud/item_contract",
                                affectedItems: new[] { ItemId.Contract }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Даст прозрения — новый расходник базовой лавки (1 000 зол., вне базы ×1.5): раскрывает невидимых врагов в радиусе 1 050 на 10 с, перезарядка 15 с.",
                                "Hud/item_dust_of_appearance",
                                affectedItems: new[] { ItemId.DustOfAppearance }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Лавка базы: добавлена покупка +1 Командного заклинания мастера за 3 000 зол. (не выше максимума) и сброс перезарядки всех печатей и способностей мастера за 5 000 зол. (кроме пассивной регенерации).",
                                "Hud/cmd_seal_3"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Правила лавки, чужой базы и тайника: расходники (варды, даст, пиво и оба свиных кирпича) можно покупать вне базы по цене ×1.5, только при наличии свободного слота или существующего стака в основном инвентаре (не в тайник); постоянные предметы, реликвия и услуги Мастера — только на базе. На чужой базе покупка и продажа из инвентаря идут по обычной цене 1×, а тайник доступен строго на своей базе; передавать предметы другим игрокам нельзя.",
                                "Hud/item_pig_brick",
                                affectedItems: new[] { ItemId.PigBrick, ItemId.PigBrickPoint, ItemId.WardObserver, ItemId.WardSentry, ItemId.DustOfAppearance, ItemId.TeterivBeer }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Страж реакции (Усиление Чёрного рынка) — переработаны улучшения талисманов: Тосака (+25% макс. ХП и +15% маг. сопротивления на 10 с), Каварими (3.5 с неразвеиваемого скиллами инвиза, +30% скорости и обзора), Летучая мышь (5 с обзора цели, микростан 0.35 с, повторный блинк через 1 с). Предмет больше нельзя спроецировать через Эмию Широ.",
                                "Hud/item_black_market_guard",
                                affectedItems: new[] { ItemId.BlackMarketGuard, ItemId.TohsakaTokiomi, ItemId.Kawarimi, ItemId.Bat }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Страшилка: цена повышена до 12 500 зол. (вместо 10 000); длительность оглушения и блокировки печатей мины зависит от времени ожидания приманки (от 0.5 с сразу до 4.5 с через 20 с).",
                                "Hud/item_ward_sentry",
                                affectedItems: new[] { ItemId.Strashilka }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Варды и расходники: Observer Ward стоит 2 500 зол. (пул 5, +1/мин, 3 удара), Sentry Ward — 1 500 зол. (пул 10, +1/мин, 2 удара). Удары по вардам используют полноценную анимацию и интервал автоатаки по героям (1.5 с); при гибели варда над ним появляется оповещение «!».",
                                "Hud/item_ward_observer",
                                affectedItems: new[] { ItemId.WardObserver, ItemId.WardSentry, ItemId.TeterivBeer }),
                        },
                        affectedLoadouts: new[] { Loadouts.Kiritsugu }),

                    new PatchGroup(
                        "Мастера",
                        "МАСТЕРА",
                        "cat-master",
                        "Hud/grail_prosperity",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Кирицугу: доход золота увеличен на +25% (3 125 вместо 2 500 за раунд).",
                                "Hud/kiritsugu_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Kiritsugu),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Лен: даёт герою +50 к скорости передвижения (+100 с Улучшением) и повышает лимит скорости до 750. С Улучшением Мастера герой скрыт от Observer Ward и зоны захвата (остаётся видимым для героев), радиус Sentry Ward по нему снижен вдвое, а длительность «Даста прозрения» — вдвое (5 с).",
                                "Hud/len_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Len),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Эмия Широ: Проекция предметов и +1 бесплатная проекция за раунд (до 3) доступны с 1-го раунда; каждый этап даёт −5% стоимости проекции (предметы Чёрного рынка +75% к цене, «Страж реакции» запрещён). Все мечи F (включая орбиту 25 с / 3 с регена и 7-й этап) имеют LVL 2.",
                                "Hud/shiro_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Shiro),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Иллия: убран мгновенный «Шаг в тень».",
                                "Hud/ilyasviel_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Ilyasviel),
                        }),

                    new PatchGroup(
                        "Агацума Зеницу",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/zenitsu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Общий урон снижен на −25%; урон W дополнительно ослаблен (бонус за прыжок 0.35 × ЛОВ, белый талант +0.15 × ЛОВ); взрыв пассивки D снижен до 1.75 × ЛОВ (белый талант +0.5 × ЛОВ до 2.25 × ЛОВ).",
                                "Hud/zenitsu_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Длительность обычных оглушений снижена на −35%; убраны оглушения с комбо G / его меток D и молния при зарядке «Отражённой вспышки»; R и T больше не следуют за блинками цели.",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Постановка E ускорена на +30% (при сохранении скорости рывка), постановка R ускорена на +25%; ближняя T больше не срывается о тонкое препятствие в радиусе удара.",
                                "Hud/zenitsu_e"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),

                    new PatchGroup(
                        "Куроганэ Икки",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ikki_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Скейлы урона всех умений (кроме F → F) повышены на +15%; дальность T увеличена на +10%; F → F больше не сбивает комбо G; R → E срабатывает и впритык (разворот, звук, инвиз таланта).",
                                "Hud/ikki_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Итто Расэцу: +21 ко всем статам (+20%) и +1 дополнительный LVL ко всем способностям и защитам; истощение возвращено к базовому (−1% ХП/с, −0.5 статов/с, −0.2% скорости рывков/с, +0.05 с каста / 10 с), кроме снижения скорости бега (−3/с).",
                                "Hud/ikki_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Снижены длительности оглушений: второй удар T — 0.75 с, E → E — −35% (1.3 с). Звук каста комбо G прерывается при гибели Икки.",
                                "Hud/ikki_t"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),

                    new PatchGroup(
                        "Ли Шувэнь",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/li_shuwen_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Базовая скорость 350; медитация работает только вне обзора врагов (лечение повышено на +35% до 67.5 ХП/с, набор Гармонии +25% до 12.5/с). Базовые КД Q/R/T снижены на −15%; Q всегда имеет LVL 2 и показывает заряженную дальность во время стойки; Q2 больше не имеет LVL, множитель урона 0.99 → 1.0; базовый урон комбо G снижен на −35%.",
                                "Hud/li_shuwen_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Путь разрушения (D): до +20 ко всем статам и +2 скорости бега за очко, ускорен набор (3.75 / 100 урона) и вдвое снижена потеря от полученного урона (1.25 / 100). Рывок D заряжается при попадании способностью по врагу (F заряжает рывок даже без попадания). Стаки зависят от % макс. ХП (лимит 50, +1% входящего урона, −1% скорости бега и поворота за стак, не усиливают отталкивание). Конус предупреждения Q скрыт от врагов; клон F проходит сквозь стены, ускорен на +30% и летит на 950 (+100), ослепляет до 0 на 2.5 с; фиксация цели на T срабатывает только при попадании первым ударом вплотную (≤ 150), на расстоянии T работает как обычная волна.",
                                "Hud/li_shuwen_d_destruction"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Путь гармонии (D): попадание способностью (включая комбо G) снижает её КД на 1% от максимума за стак ослабления (исправлено двойное срабатывание на Q + Q2); инвиз на 100 Гармонии даёт +50 скорости бега (сбрасывается на 0.25 с при уроне); Теневой шаг длится до 5 с и показывает полоску ХП при видимости; срабатывание контрстойки F восстанавливает +50 Гармонии. Базовое отбрасывание перенесено в числа способностей (100% в базе, +4.5% дальности и +5% скорости за стак).",
                                "Hud/li_shuwen_d_harmony"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "R не оглушает, но не сбивается обычными оглушениями (талант R вместо переворота камеры снижает личный обзор цели на −30% за удар на 2 с). T ускорена на +25%, применяется как в цель, так и в точку, даёт 0.3 с стана только на первом ударе вплотную (≤ 150) и иммунитет к станам в Гармонии. W (талант) прерывается при смещении или телепорте цели; E оглушает только при ударе о стену, а клон «Встречного тарана» (талант E) сталкивается с целью одновременно с Ли Шувэнем и засчитывается как удар в спину.",
                                "Hud/li_shuwen_t"),
                        },
                        affectedLoadouts: new[] { Loadouts.LiShuwen }),

                    new PatchGroup(
                        "Веспа Крабро",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/vespa_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "F: серия рывков прерывается, если цель быстро переместилась (например, W-печатью).",
                                "Hud/vespa_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Vespa }),

                    new PatchGroup(
                        "Интерфейс и тайник",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/item_ward_observer",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Меню полигона (F10) скрыто в обычных матчах и доступно только в соло-лобби; выход из матча перенесён в Настройки; выбор союзника возвращается на себя при любой команде.",
                                null),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Тайник скрыт, пока пуст, и автоматически появляется на базе при перетаскивании предмета; предметы можно перекладывать в тайник и через ПКМ-меню.",
                                null),
                        }),
                }),

            new PatchVersion(
                "0.6.0",
                "2026-12-06",
                "Настройка баланса Веспы и Лэй Хэна, ускорение на старте раунда и стакание расходников",
                new[]
                {
                    new PatchGroup(
                        "Веспа Крабро",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/vespa_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Nerf, "Скейлы урона снижены на −35%, повышены перезарядки умений.", "Hud/vespa_q"),
                        },
                        affectedLoadouts: new[] { Loadouts.Vespa }),
                    new PatchGroup(
                        "Лэй Хэн",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/lei_heng_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Buff, "Усилен Красный 1 «Син» при 6 патронах; подтянуты базовые перезарядки и урон.", "Hud/lei_heng_shin"),
                        },
                        affectedLoadouts: new[] { Loadouts.LeiHeng }),
                    new PatchGroup(
                        "Раунд и предметы",
                        "МЕХАНИКА",
                        "cat-system",
                        "Hud/item_pig_brick",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Buff, "Ускорение +300 к скорости передвижения на 15 с в начале раунда.", "Hud/cmd_seal_2"),
                            new PatchChange(PatchChangeKind.Adjust, "Кирпичи и Свинья складываются в стаки в инвентаре.", "Hud/item_fate_pig"),
                        }),
                }),
        };

        static readonly Dictionary<string, Texture2D> IconCache = new Dictionary<string, Texture2D>(48);
        static readonly HashSet<string> RecentLoadouts = new HashSet<string>();
        static readonly HashSet<ItemId> RecentItems = new HashSet<ItemId>();

        public static bool HasRecentHeroPatch { get; private set; }
        public static bool HasRecentMasterPatch { get; private set; }
        public static bool HasRecentItemPatch { get; private set; }
        public static bool HasRecentBaseShopPatch { get; private set; }
        public static bool HasRecentBlackMarketPatch { get; private set; }
        public static bool HasRecentRelicOrGrailPatch { get; private set; }
        public static bool HasRecentGeneralPatch { get; private set; }

        static PatchNotesPanel()
        {
            if (Versions.Length == 0) return;
            var latest = Versions[0];
            for (int g = 0; g < latest.Groups.Length; g++)
            {
                var grp = latest.Groups[g];
                if (grp.CategoryClass == "cat-system")
                    HasRecentGeneralPatch = true;
                if (grp.AffectedLoadouts != null)
                {
                    for (int i = 0; i < grp.AffectedLoadouts.Length; i++)
                        RegisterRecentLoadout(grp.AffectedLoadouts[i]);
                }
                for (int c = 0; c < grp.Changes.Length; c++)
                {
                    var ch = grp.Changes[c];
                    if (!string.IsNullOrEmpty(ch.LoadoutTag))
                        RegisterRecentLoadout(ch.LoadoutTag);
                    if (ch.AffectedItems != null)
                    {
                        for (int k = 0; k < ch.AffectedItems.Length; k++)
                            RegisterRecentItem(ch.AffectedItems[k]);
                    }
                }
            }
        }

        static void RegisterRecentLoadout(string loadout)
        {
            if (string.IsNullOrEmpty(loadout)) return;
            RecentLoadouts.Add(loadout);
            if (Loadouts.IsMaster(loadout)) HasRecentMasterPatch = true;
            else HasRecentHeroPatch = true;
        }

        static void RegisterRecentItem(ItemId item)
        {
            if (item == ItemId.None) return;
            RecentItems.Add(item);
            HasRecentItemPatch = true;
            if (ItemCatalog.IsBaseShopItem(item)) HasRecentBaseShopPatch = true;
            if (ItemCatalog.IsBlackMarketExclusive(item) || BlackMarketState.IsLotItem(item)) HasRecentBlackMarketPatch = true;
            if (ItemCatalog.IsRelic(item) || item == ItemId.ZelretchSword) HasRecentRelicOrGrailPatch = true;
        }

        public static bool HasRecentPatchForLoadout(string loadout) =>
            !string.IsNullOrEmpty(loadout) && RecentLoadouts.Contains(loadout);

        public static bool HasRecentPatchForItem(ItemId item) =>
            item != ItemId.None && RecentItems.Contains(item);

        public static bool HasRecentPatchForCategory(int categoryIndex) => categoryIndex switch
        {
            0 => HasRecentHeroPatch,
            1 => HasRecentMasterPatch,
            2 => HasRecentItemPatch,
            3 => HasRecentGeneralPatch,
            _ => false,
        };

        static Texture2D LoadIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!IconCache.TryGetValue(path, out var tex))
            {
                tex = Resources.Load<Texture2D>(path);
                IconCache[path] = tex;
            }
            return tex;
        }

        readonly VisualElement root;
        readonly List<Button> versionButtons = new List<Button>(Versions.Length);
        readonly Label bannerVersionLbl, bannerDateLbl, bannerSummaryLbl;
        readonly ScrollView scroll;
        readonly VisualElement body;

        int activeIndex;
        bool dirty = true;

        public VisualElement Root => root;
        public bool IsShown => root.style.display != DisplayStyle.None;

        public PatchNotesPanel(VisualElement parent)
        {
            root = new VisualElement { name = "lobby-patches-panel", style = { display = DisplayStyle.None } };
            root.AddToClassList("lobby-play-panel");
            root.AddToClassList("codex-panel");
            root.AddToClassList("patch-notes-panel");
            root.AddToClassList("chamfer-host");
            ChamferFrame.Attach(root, cut: 14f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.06f);

            var header = new VisualElement();
            header.AddToClassList("codex-header");

            var titleCol = new VisualElement();
            var heading = new Label("ПАТЧИ И БАЛАНС") { style = { marginBottom = 2 } };
            heading.AddToClassList("lobby-heading");
            var sub = new Label("История правок баланса Слуг, Мастеров, лавки и игровых механик")
            {
                style = { fontSize = 12, color = HudTheme.Muted },
            };
            titleCol.Add(heading);
            titleCol.Add(sub);

            var versionsRow = new VisualElement();
            versionsRow.AddToClassList("codex-tabs");
            versionsRow.AddToClassList("patch-notes-versions");
            for (int i = 0; i < Versions.Length; i++)
            {
                int idx = i;
                var v = Versions[i];
                var btn = new Button(() =>
                {
                    GameAudioManager.PlayUiClick();
                    SelectVersion(idx);
                })
                {
                    name = $"patch-ver-{v.Version.Replace('.', '-')}",
                    text = $"v{v.Version}",
                };
                btn.AddToClassList("codex-tab-btn");
                btn.AddToClassList("patch-notes-ver-btn");
                versionsRow.Add(btn);
                versionButtons.Add(btn);
            }

            header.Add(titleCol);
            header.Add(versionsRow);
            root.Add(header);

            var banner = new VisualElement();
            banner.AddToClassList("patch-notes-banner");

            var bannerTop = new VisualElement();
            bannerTop.AddToClassList("patch-notes-banner-top");

            bannerVersionLbl = new Label("");
            bannerVersionLbl.AddToClassList("patch-notes-version-pill");
            bannerDateLbl = new Label("");
            bannerDateLbl.AddToClassList("patch-notes-date");
            bannerTop.Add(bannerVersionLbl);
            bannerTop.Add(bannerDateLbl);

            bannerSummaryLbl = new Label("");
            bannerSummaryLbl.AddToClassList("patch-notes-summary");

            banner.Add(bannerTop);
            banner.Add(bannerSummaryLbl);
            root.Add(banner);

            scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            scroll.AddToClassList("kit-scroll");
            scroll.AddToClassList("patch-notes-scroll");

            body = new VisualElement();
            body.AddToClassList("patch-notes-body");
            scroll.Add(body);
            root.Add(scroll);

            parent?.Add(root);
            SyncVersionButtons();
        }

        public void Show(bool show)
        {
            if (IsShown == show)
            {
                if (show && dirty) RenderActiveVersion();
                return;
            }
            root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && dirty) RenderActiveVersion();
        }

        public void SelectVersion(int index)
        {
            if (index < 0 || index >= Versions.Length) return;
            activeIndex = index;
            dirty = true;
            SyncVersionButtons();
            if (IsShown) RenderActiveVersion();
        }

        void SyncVersionButtons()
        {
            for (int i = 0; i < versionButtons.Count; i++)
                versionButtons[i].EnableInClassList("active", i == activeIndex);
        }

        void RenderActiveVersion()
        {
            dirty = false;
            var patch = Versions[activeIndex];
            bannerVersionLbl.text = $"ПАТЧ {patch.Version}";
            bannerDateLbl.text = patch.Date;
            bannerSummaryLbl.text = patch.Summary;

            body.Clear();
            for (int g = 0; g < patch.Groups.Length; g++)
            {
                var group = patch.Groups[g];
                var card = new VisualElement();
                card.AddToClassList("patch-notes-card");
                if (!string.IsNullOrEmpty(group.CategoryClass))
                    card.AddToClassList(group.CategoryClass);

                var cardHead = new VisualElement();
                cardHead.AddToClassList("patch-notes-card-head");

                var headLeft = new VisualElement();
                headLeft.AddToClassList("patch-notes-card-head-left");

                var groupTex = LoadIcon(group.IconPath);
                if (groupTex != null)
                {
                    var groupIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                    groupIcon.AddToClassList("patch-notes-group-icon");
                    if (group.IsPortrait) groupIcon.AddToClassList("is-portrait");
                    groupIcon.style.backgroundImage = new StyleBackground(groupTex);
                    headLeft.Add(groupIcon);
                }

                var titleLbl = new Label(group.Title);
                titleLbl.AddToClassList("patch-notes-card-title");
                headLeft.Add(titleLbl);

                var catPill = new Label(group.CategoryLabel);
                catPill.AddToClassList("patch-notes-cat-pill");
                if (!string.IsNullOrEmpty(group.CategoryClass))
                    catPill.AddToClassList(group.CategoryClass);

                cardHead.Add(headLeft);
                cardHead.Add(catPill);
                card.Add(cardHead);

                for (int c = 0; c < group.Changes.Length; c++)
                {
                    var ch = group.Changes[c];
                    var row = new VisualElement();
                    row.AddToClassList("patch-notes-entry");
                    if (c == group.Changes.Length - 1) row.AddToClassList("patch-notes-entry-last");

                    var changeTex = LoadIcon(ch.IconPath);
                    if (changeTex != null)
                    {
                        var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                        icon.AddToClassList("patch-notes-icon");
                        if (ch.IsPortrait) icon.AddToClassList("is-portrait");
                        icon.style.backgroundImage = new StyleBackground(changeTex);
                        row.Add(icon);
                    }

                    var badge = new Label(BadgeText(ch.Kind));
                    badge.AddToClassList("patch-notes-badge");
                    badge.AddToClassList(BadgeClass(ch.Kind));

                    var text = new Label(ch.Text);
                    text.AddToClassList("patch-notes-text");

                    row.Add(badge);
                    row.Add(text);
                    card.Add(row);
                }

                body.Add(card);
            }

            scroll.scrollOffset = Vector2.zero;
        }

        static string BadgeText(PatchChangeKind kind) => kind switch
        {
            PatchChangeKind.Buff => "БАФФ",
            PatchChangeKind.Nerf => "НЕРФ",
            PatchChangeKind.New => "НОВОЕ",
            _ => "ПРАВКА",
        };

        static string BadgeClass(PatchChangeKind kind) => kind switch
        {
            PatchChangeKind.Buff => "badge-buff",
            PatchChangeKind.Nerf => "badge-nerf",
            PatchChangeKind.New => "badge-new",
            _ => "badge-adjust",
        };
    }
}
