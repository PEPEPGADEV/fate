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
    internal sealed partial class PatchNotesPanel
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

        static readonly PatchVersion[] Versions = BuildVersions();

        static PatchVersion[] BuildVersions()
        {
            var archived = BuildArchivedVersions();
            var all = new PatchVersion[1 + archived.Length];
            all[0] = BuildLatestVersion();
            for (int i = 0; i < archived.Length; i++)
                all[i + 1] = archived[i];
            return all;
        }

        static PatchVersion BuildLatestVersion() => new PatchVersion(
                "0.6.3",
                "2026-12-08",
                "Добавлены Рикардо и Билли Кид, хотфикс Часов Данте, сброс Разрушения Ли Шувэня при смерти, новые предметы и правки Зеницу, Икки, Веспы, Лэй Хэна и Стальной Биты",
                new[]
                {
                    new PatchGroup(
                        "Рикардо",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/ricardo_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Новый Слуга — Рикардо, Большой брат Среднего. У него 2100 здоровья, 25% базового магического сопротивления, собственная 3D-модель, 17 анимаций, эффекты из WC3 и озвучка. Пассивная D «КНИГА МЕСТИ» за каждые 200 урона по Рикардо или союзным героям в радиусе 600 даёт заряд Мести (до 10, +2 Силы за заряд) и отмечает атакующего на 25 с. Чем больше зарядов, тем ярче светятся татуировки Рикардо. Остальная модель сохраняет свой цвет. Метка или 10 зарядов усиливают способности. Попадания накладывают кровотечение (до 10 зарядов на 9 с, 0,15 × Силы магического урона за заряд при применении врагом способностей).",
                                "Hud/ricardo_f"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Базовые способности: Q «УЛИЧНАЯ СЕРИЯ» (LVL 1, перезарядка 7.5 с) — серия повторных ударов с выпадом (2 удара, 3 при 5+ зарядах; оглушает только финальный отбрасывающий пинок с уроном и оглушением при ударе о стену); W «БРУТАЛЬНЫЙ НАТИСК» (LVL 1, перезарядка 11 с) — управляемый рывок-захват с 3 ударами, замедлением и усиленным финалом по Метке; E «WATCH YOUR BACK» (LVL 2, перезарядка 11 с) — направленный в цель рывок за спину сквозь препятствия (без оглушения на первом ударе), а по Метке или на 10 зарядах — второй удар с оглушением, отбрасыванием и уроном о стену.",
                                "Hud/ricardo_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Стойка и ультимативные способности: F «СТОЙКА СРЕДНЕГО» (LVL 2, перезарядка 15 с) — барьер от недостающего здоровья (18%, мин. 140), очищение, остановка рывка атакующего на контакте с удержанием до удара (из которого можно выйти W-печатью Мастера) и контратака по шкале Мести (0–4: слабый ответный рывок, 5–9: бесплатная E с оглушением, 10: бесплатная T; по отмеченному врагу — дополнительное оглушение и полный сброс перезарядки F); R «НЕБЕСНОЕ ВЗЫСКАНИЕ» (LVL 2, перезарядка 22 с, при промахе 8 с) — управляемый захват с полётом в небо и ударом по площади; T «MY HAIR COUPONS» (LVL 3, перезарядка 30 с) — удар по земле в радиусе 460 под круговой защитой LVL 3 и стойкостью к оглушению во время подготовки (оглушение 0,3 с, по Метке или на 10 зарядах — 1 с).",
                                "Hud/ricardo_t"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Комбо G «COMPLETE AND TOTAL EXTERMINATION» (LVL 4, раз за раунд с реликвией «Книга мести») сразу даёт 10 зарядов Мести и включает музыку. Рикардо захватывает врага рывком и бросает его при повторном нажатии G или через 2 с. Бросок оглушает первого врага на пути на 1,6 с. Затем Рикардо накапливает энергию на земле и прыгает к месту падения жертвы. От захвата до удара при приземлении Рикардо защищён от оглушения, а жертва не может двигаться самостоятельно или применить «Короткий перенос» (W Мастера).",
                                "Hud/ricardo_t2",
                                affectedItems: new[] { ItemId.RicardoRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Белые таланты Рикардо дают простые усиления. «Толстая кожа» даёт +200 здоровья, «Тяжёлые костяшки» +10 Силы, «Уличная поступь» +30 скорости передвижения, «Рваные удары» +1 заряд кровотечения. «Железная стойка» усиливает барьер F с 18% до 26% недостающего здоровья и повышает его минимум со 140 до 220. «Неутомимый боец» добавляет 0,15 × Силы к каждому удару Q и W. «Долгая обида» продлевает Метку мести на 8 с и удержание 10 зарядов на 3 с. «Сокрушительный вбив» даёт +35% урона и +0,25 с оглушения при ударе о стену на Q, E и G.",
                                "Hud/ricardo_bleed"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "С жёлтым талантом «Vengeance» оглушение Рикардо или прерывание подготовки сразу отмечает обидчика и даёт +2 заряда Мести. По отмеченным врагам урон выше на 20%, а зарядов кровотечения вдвое больше. «Don't Resist and Accept Your Punishments» продлевает серию Q до 3 / 4 / 5 ударов при 0–4 / 5–9 / 10 зарядах. «Brush it Off» восстанавливает 2,5% максимального здоровья в секунду, пока у Рикардо больше 75% здоровья, и открывает рывок E в точку сквозь стены с перезарядкой 8 с. «Strict Rules» позволяет в начале раунда (во время закупа и первые 15 с) выбрать один из пяти запретов Кодекса Среднего и тайно назначить время активации (не раньше чем через 10 с), а пока Рикардо мёртв — заранее назначить правило на следующий раунд. Нарушитель получает штраф, а к врагу-нарушителю Рикардо может 1 раз мгновенно перенестись через A на расстоянии до 700.",
                                "Hud/ricardo_strict_face"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Можно выбрать один красный талант. «The Family» заменяет D на «БРАТАААН!» и даёт 1 с охраны союзника. Рикардо переносится к нему, отталкивает в сторону, принимает удар на себя и при 10 зарядах бесплатно контратакует с помощью F. Пассивно получает вдвое больше зарядов от союзников, принимает 10% их урона и получает +20 Силы рядом со всей командой.",
                                "Hud/ricardo_family"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "«The Middle» заменяет D на «TATOOS OVERLOAD». Рикардо сразу получает 10 зарядов Мести. На 8 с перегрузки он получает +15% магического сопротивления, заряды не спадают, а скорость перезарядки предметов и способностей героя и Мастера удваивается. Затем наступает истощение на 5 с. Пассивно на врага можно наложить до 3 Меток мести. Главный обидчик прошлого раунда получает 3 бессрочные Метки.",
                                "Hud/ricardo_tattoo"),
                        },
                        new[] { Loadouts.Ricardo }),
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
                });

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
