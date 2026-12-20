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

        // Automatically flipped to true by Tools/Launcher/publish-release.ps1 after a GitHub release is published.
        // While false, gameplay/balance changes update BuildLatestVersion() in place without bumping the version.
        // When true, the next gameplay/balance change must archive BuildLatestVersion() into
        // PatchNotesPanel.Archive.cs, start the next patch (+0.0.1) in BuildLatestVersion(), and reset this to false.
        internal const bool LatestPatchReleased = false;

        static PatchVersion BuildLatestVersion() => new PatchVersion(
                "0.6.16",
                "2026-12-20",
                "Новый Слуга Рохан Кишибе, переработка «Апостола Хитогами», правки Бруно, Рикардо, Билли и Большого Боба в дуэли",
                new[]
                {
                    new PatchGroup(
                        "Рохан Кишибе",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/rohan_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.New,
                                "Новая Q Рохана не требует выбора цели. В радиусе 250 он трижды бьёт врага пером и отталкивает его. На расстоянии бросает лист в сторону курсора. Лист проходит сквозь стены и объекты карты. Перезарядки независимы — 5 и 2 с соответственно.",
                                "Hud/rohan_q"),
                            new PatchChange(PatchChangeKind.New,
                                "После трёх попаданий листом по одному врагу захват заменяет обе версии Q, пока Рохан видит этого врага в радиусе 600. Рохан хватает цель, бьёт кулаком, прыгает на неё и вырывает страницу. Захват не имеет перезарядки и не расходует перезарядку взмахов пером. Каждое попадание обновляет метку на 6 с. Счётчик и таймер видны у полосы здоровья врага.",
                                "Hud/rohan_q_empowered"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Вырывание страницы на E и усиленной Q наносит магический урон в размере 10% максимального здоровья цели и отключает случайную базовую способность на 5 с (7 с с талантом). Усиленная Q не расходует перезарядку E.",
                                "Hud/rohan_e"),
                            new PatchChange(PatchChangeKind.New,
                                "При применении E на землю Рохан кладёт пачку бумаги на срок до 20 с (отдельная перезарядка 10 с, не затрагивает E; пачки нельзя ставить ближе 200 друг к другу). При касании врага пачка разлетается на листы, как от Q (обычное касание — не более 1 удара и 1 заряда Q). Если закинуть врага в пачку отбрасыванием или броском W, он получает 3× обычного урона и лишается случайной базовой способности.",
                                "Hud/rohan_e_stack"),
                            new PatchChange(PatchChangeKind.Buff,
                                "Heaven's Door (D) позволяет Рохану видеть перезарядку способностей и комбо противников в поле зрения. Их предметы, заряды и перезарядки видны даже в тумане войны.",
                                "Hud/rohan_d"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "В Heaven's Door (D) выбираются только условие и эффект (индивидуальная перезарядка на цель — 8 с с отображением таймера у полосы здоровья цели). Возле полосы здоровья цели отображаются две контрастные иконки вписанного условия и эффекта. Проверка начинается через 1,5 с после записи и снимается после смерти Рохана. При нарушении Рохан вырывает страницу и наносит магический урон в размере 10% максимального здоровья цели (не вызывает срабатывания контратак и амулетов реакции). Каждый эффект длится 10 с, его нельзя развеять; разные эффекты действуют одновременно.",
                                "Hud/rohan_d"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Запреты D: показывать спину врагу в пределах 600 дольше 1 с, войти в радиус 700 от Рохана и затем отойти дальше 800, применять свиней, использовать защитные/контр-способности и защитные/реакционные предметы, приближаться к союзнику ближе 500 либо смотреть на Рохана/Стенд в пределах 600 дольше 1,5 с подряд (проверки на паузе во время оглушения/отбрасывания). «Ложное здоровье» также скрывает миникарту, а «Ложная тревога» дополнительно заглушает случайные настоящие звуки.",
                                "Hud/rohan_d"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Только цель видит ложные курсоры, случайные значения здоровья или перезарядки, двойников либо круги вместо героев, Мастеров и Стендов. Ложные курсоры реагируют на врагов и показывают приказы. «Ложная тревога» чаще имитирует комбо и отдаёт предпочтение врагам в поле зрения.",
                                "Hud/rohan_d"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "«Кавардак» перемешивает инвентарь, скрывает значки и показывает случайное количество зарядов. Тайник не меняется. «Огонь по своим» позволяет способностям и комбо цели задевать её союзников. «Огонь по своим», «Цветные пятна» и запрет приближаться к союзнику выпадают только против двух и более героев.",
                                "Hud/rohan_d"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Захваты W, E и R учитывают защиту от оглушения, комбо и уровень рывка. Очищение цели прерывает отрыв страницы и серию ударов. Запрет R длится 5 с и распространяется на атаки Стенда противника; «Вдохновение» (F) даёт +15 ко всем характеристикам (КД 20 с).",
                                "Hud/rohan_r"),
                            new PatchChange(PatchChangeKind.New,
                                "Добавлены 8 белых талантов Рохана: +100 здоровья и +30 скорости бега; +10 интеллекта; +2 с к вырванной странице; замедление −5% за каждую действующую вырванную страницу; +100 к дальности W и R; +0,2 с оглушения на первый удар ближней Q; +20% к урону E и R; видимость золота врагов даже вне обзора.",
                                "Hud/rohan_manga_color"),
                            new PatchChange(PatchChangeKind.New,
                                "Жёлтый талант «Рвение»: F теперь лечит на 4× ИНТ и пока «Вдохновение» активно на союзнике, Рохан может один раз повторно нажать F для стремительного переноса со Стендом (защитный рывок LVL 2, дальность 1500; при применении на себя рывок не открывается).",
                                "Hud/rohan_f"),
                            new PatchChange(PatchChangeKind.New,
                                "Жёлтый талант «Написать историю»: отдельная клавиша режима рисования в настройках (по умолчанию X) и полоска чернил (запас 150, восстановление 3,75/с; восстановление приостанавливается, пока Рохан стоит на линии ластика от ПКМ). ЛКМ рисует чернильные стены на 6 с (не блокируют союзников; работают как щит LVL 1 против вражеских снарядов и рывков и разбиваются атаками LVL 2+), ПКМ — широкие полосы-ластики, стирающие свои стены и позволяющие Рохану свободно проходить сквозь стены, здания и возвышенности (внутри здания или стены можно находиться не дольше 4 с, после чего Рохана выталкивает наружу).",
                                "Hud/rohan_manga_color"),
                            new PatchChange(PatchChangeKind.New,
                                "Жёлтый талант «Бессмертное искусство»: усиливает T — увеличивает дальность сектора на +200 (до 900), замедляет всех врагов в секторе (даже повернувшихся спиной) и их рывки на 35%, при обращении в книгу дополнительно вырывает случайную базовую страницу, а в радиусе 300 вокруг Рохана непрерывно отталкивает врагов (как комбо Икки).",
                                "Hud/rohan_t"),
                            new PatchChange(PatchChangeKind.New,
                                "Жёлтый талант «Взрыв рукописи»: увеличивает максимум пачек бумаги (E на землю) до 4, снижает их перезарядку с 10 до 6 с и продлевает жизнь с 20 до 30 с; лист Q пробивает свою пачку насквозь и подрывает её в радиусе 320 (2,2× ИНТ, +2 заряда метки Q, отбрасывание на 180; закидывание врага в пачку также вызывает взрыв по площади), а соседние пачки в радиусе 320 детонируют по цепи через 0,14 с.",
                                "Hud/rohan_e_stack"),
                            new PatchChange(PatchChangeKind.Buff,
                                "Повышен урон способностей Рохана: лист Q 0,8 → 1,0× ИНТ, взмахи пером ближней Q 0,55 → 0,65× ИНТ за удар, кулак усиленной Q 1,15 → 1,35× ИНТ, W «За шкирку» 1,35 → 1,65× ИНТ, R «Предохранитель» 1,6 → 2,0× ИНТ.",
                                "Hud/rohan_q"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "При открытии рисунка (T) Рохан сохраняет направление, выбранное во время подготовки.",
                                "Hud/rohan_t"),
                            new PatchChange(PatchChangeKind.New,
                                "Красный талант «Искусство во вред» (петух): продлевает эффекты D с 10 до 15 с, повышает урон вырывания страниц с 10% до 13% макс. здоровья цели и копит вырванные страницы как неразвеиваемый дебаф до конца раунда со счётчиком над целью (виден врагу и Рохану) — 3: обзор −200; 4: перезарядка +20% и весь урон −20%; 5: лечение отключено и маг. сопр. −20%; 6: каст замедлен на 30% и все уровни −1; 7: скорость передвижения зафиксирована на 100; 8: враг гарантированно погибает.",
                                "Hud/rohan_manga_row4_rooster_color"),
                            new PatchChange(PatchChangeKind.New,
                                "Красный талант «Искусство во благо» (свинья; требует хотя бы одного союзного героя): перестраивает Heaven's Door (D) в книгу благословений для союзников (6 условий × 7 эффектов на 6 с: «Сюжетная броня», «Протагонист», «Монтаж», «Второе дыхание», «Авторская неприкосновенность», «За кадром», «Всеведущий сценарий»), делится с командой обзором перезарядок/предметов врагов (и золота с талантом «Редакторский взгляд»), снижает исходящий урон врагов под Предохранителем (R) на 30%, а бросок союзника на W даёт ему барьер 3× ИНТ на 3 с и возвращает 3 с перезарядки W.",
                                "Hud/rohan_manga_row4_pig_color"),
                            new PatchChange(PatchChangeKind.New,
                                "Добавлены Реликвия Рохана и комбо (G, «Но я отказываюсь!», перезарядка 300 с): активируется мгновенно без звука, анимации и индикации на 1,5 с (если Рохана не убили — ничего не происходит). Если Рохана убивают за эти 1,5 с, через 1,5 с время останавливается на 1 с с экранной вставкой «Daga Kotowaru», Рохан воскрешается в золотом свечении с JoJo-символами (медленно встаёт в неуязвимости, восстанавливая 50% макс. здоровья и отталкивая всех врагов вокруг на дистанцию до 600), и до конца раунда получает пробуждение: +1 уровень ко всем способностям, +100 к скорости передвижения, чистый урон, мгновенный сброс перезарядки всех способностей кроме G и F, действие T вокруг Рохана (360°), а D накладывается на всех врагов в радиусе 1000 и позволяет сразу вписать 2 правила на одну цель до срабатывания индивидуального КД (8 с). С красным талантом «Искусство во благо» вместо AoE D: D работает также на самого себя (дальность 1600, сразу 2 правила до индивидуального КД), пробуждение сбрасывает КД и у F, а F («Вдохновение») применяется сразу на Рохана и всех союзников в радиусе 1200.",
                                "Hud/item_rohan_relic",
                                affectedItems: new[] { ItemId.RohanRelic }),
                        },
                        affectedLoadouts: new[] { Loadouts.Rohan }),
                    new PatchGroup(
                        "Бруно Буччеллати",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/bruno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Adjust,
                                "Open Zipper (F): добавлена минимальная дистанция между порталами — 350 (два портала нельзя поставить рядом друг с другом; при прицеливании F отображаются запретные кольца вокруг открытых порталов).",
                                "Hud/bruno_d"),
                            new PatchChange(PatchChangeKind.Buff,
                                "Жёлтый талант «ZIPPER MINE» (F): радиус срабатывания захлопывания портала увеличен 140 → 200 (радиус клика по порталу 195 → 255).",
                                "Hud/bruno_d"),
                            new PatchChange(PatchChangeKind.New,
                                "Добавлена отдельная клавиша в настройках («Удалить портал (Бруно)», по умолчанию C) для мгновенного удаления стоящего портала под курсором с любой дальности (нельзя применять, пока Бруно находится внутри портала).",
                                "Hud/bruno_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),
                    new PatchGroup(
                        "Рикардо",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ricardo_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Buff,
                                "Красный талант «The Family»: радиус пассивной ауры D увеличен 600 → 1000. Исправлено отталкивание союзника при перехвате «БРАТАААН!»: отталкивание больше не перебивается сопутствующим контролем/отбрасыванием вражеского удара в том же тике и автоматически огибает преграды, если прямой путь к прежней позиции Рикардо заблокирован стеной.",
                                "Hud/ricardo_family"),
                            new PatchChange(PatchChangeKind.Buff,
                                "Жёлтый талант «Brush it Off»: если рывок E в точку на земле проходит через врага, Рикардо автоматически применяет обычную E в первого задетого врага, и способность уходит на обычную перезарядку (14 с).",
                                "Hud/ricardo_e"),
                            new PatchChange(PatchChangeKind.Buff,
                                "Жёлтый талант «Strict Rules»: длительность штрафа увеличена 10 → 30 с; перенос к нарушителю через A теперь работает многократно с перезарядкой 10 с на цель и отображением индикатора готовности/перезарядки рядом с полосой здоровья врага. Обновлены правила: «Папу не трожь» 500 → 1250 урона, «Не прохлаждаться» 3 → 1,5 с, «Терпи» теперь также учитывает защитные/контр-предметы (амулеты реакции, щиты, Часы Данте — как у Рохана). Баннер справа сверху отображает сразу всех нарушителей.",
                                "Hud/ricardo_strict_face"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
                    new PatchGroup(
                        "Билли Кид",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/billy_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Nerf,
                                "Полдень (R): максимальный множитель урона снижен 4× → 3× (базово до 7,2× ЛОВ вместо 9,6× ЛОВ; с талантом «Роковой полдень» — до 8,4× ЛОВ вместо 11,2× ЛОВ), что также замедляет темп набора урона при удержании.",
                                "Hud/billy_highnoon"),
                            new PatchChange(PatchChangeKind.Nerf,
                                "Красный талант 2 («Быстрая рука»): урон обычного Q и рикошетов снижен на 15%; урон W снижен (−20% → −30%), оглушение дробинок W+D снижено (0,20 → 0,15 с, до 0,45 с); в огневой стойке (E → Q) длительность сокращена (4,0 → 3,2 с), добавлена перезарядка Q 0,1 с (вместо 0 с), урон выстрелов стойки снижен (70% → 55%), боевой уровень переведён на LVL 0 (блокируется защитой LVL 1+ и уступает атакам LVL 1+), а при входе в стойку от E Q мгновенно перезаряжается.",
                                "Hud/billy_trickshot"),
                            new PatchChange(PatchChangeKind.Nerf,
                                "Красный талант 1 («Глазами стрелка», Q / ЛКМ): выстрелы с ЛКМ переведены на боевой уровень LVL 0 (блокируются/парируются защитой LVL 1+, уступают столкновениям с LVL 1+, усиливаются бафами +LVL).",
                                "Hud/billy_trickshot"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),
                    new PatchGroup(
                        "Предметы",
                        "ПРЕДМЕТ",
                        "cat-item",
                        "Hud/item_hitogami_rat",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Апостол Хитогами: теперь применяется на здание (дальность 600 от стен), скрыто заражая его до конца раунда. Когда враг проходит в радиусе 300 от стен заражённого здания, крыса выбегает из ближайшей стены и преследует его до 3 с (скорость снижена с 620 до 460), после чего запрыгивает на голову, раздувается 3.37 с и взрывается (радиус 450, LVL 2, 450 маг. урона); урон от яда снижен с 65 до 35 маг. урона/с на 10 с (всего 350 вместо 650).",
                                "Hud/item_hitogami_rat",
                                affectedItems: new[] { ItemId.HitogamiRat }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Большой Боб: цена повышена с 10 000 до 12 500 з. (в Чёрном рынке Кирицугу и в лавке свина в «Дуэли»); предмету добавлена перезарядка 30 с; применение инвентарного и спроецированного Широ Большого Боба заблокировано на всё время события «Дуэль» — на арене допускается только Большой Боб, купленный у свина-торговца.",
                                "Hud/duel_big_bob",
                                affectedItems: new[] { ItemId.BigBob, ItemId.DuelBigBob }),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Кабачковый дождь (лавка свина в «Дуэли»): цена снижена с 15 000 до 8 500 з.",
                                "Hud/duel_squash_rain",
                                affectedItems: new[] { ItemId.DuelSquashRain }),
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
            if (ItemCatalog.IsRelic(item) || item == ItemId.ZelretchSword || ItemCatalog.IsMegaItem(item)) HasRecentRelicOrGrailPatch = true;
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
