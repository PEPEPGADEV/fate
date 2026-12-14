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
                "0.6.5",
                "2026-12-14",
                "Новый Слуга Бруно Буччарати, баланс Хэя, Стальной Биты, Рикардо и Поле Тосаки Рин (кд 70/60 с, проламывание стены)",
                new[]
                {
                    new PatchGroup(
                        "Бруно Буччарати",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/bruno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Новый играбельный Слуга — Бруно Буччарати со Стендом Sticky Fingers. Базовые характеристики: 2000 здоровья, 52 силы, 66 ловкости, 54 интеллекта, 330 скорости передвижения и 0% магического сопротивления, а его Стенд является отдельным юнитом с 40% магического сопротивления и общим запасом здоровья с Бруно. Пока Стенд активен, автоатаки наносит именно Sticky Fingers (в пределах поводка), а сам Бруно бьёт вручную только когда Стенд не призван. При попадании по обоим одним умением по площади урон делится пополам между ними; направленные и скользящие атаки наносят урон только первому задетому. Если Стенд оглушён, Бруно сохраняет движение и предметы; при разрыве дистанции свыше 500 Стенд перелетает к Бруно (после оглушения — отзывается и призывается перед ним). Все телепорты переносят обоих вместе.",
                                "Hud/bruno_portrait",
                                isPortrait: true),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность Q «ZIPPER ARM» (LVL 1, подготовка 0,22 с, перезарядка 9 с, дальность 950): Sticky Fingers появляется перед Бруно, расстёгивает руку молнией и запускает кулак по прямой (скорость 2100). При попадании наносит 1,15 × ЛОВ магического урона, стремительно притягивает врага перед собой (скорость 2600), дополнительно наносит 0,95 × ЛОВ урона и подбрасывает на 1 с (обездвиживание 1,05 с — запрещает ходьбу и перемещение рывками без оглушения). Если Бруно находится в радиусе 450 от связанной молнии F, можно применить Q векторно от любого другого связанного портала — Стенд выстрелит рукой в ближнюю молнию, выпустит кулак из выбранной дальней по заданному вектору и вытянет пойманного врага через порталы прямо к себе.",
                                "Hud/bruno_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность W «ZIPPER GLIDE» (LVL 1, подготовка 0,22 с, перезарядка 12 с): Sticky Fingers бьёт по земле перед Бруно и прокладывает от его позиции в выбранном направлении молнию фиксированной длины 1050 на 10 с, за которую Бруно сразу цепляется и стремительно мчится вперёд (скорость 2150). В любой момент рывка доступны Q (пинок вперёд с отрывом от молнии: 1,6 × ЛОВ магического урона, подбрасывание 0,9 с и обездвиживание 0,95 с без оглушения — открывает окно под T; без нажатия Q в конце молнии Бруно просто останавливается) и W (резкий разворот обратно, до 2 раз за рывок). Пока молния стоит, по ней можно ездить повторно кликом ПКМ (либо через A-клик в настройках управления; КД заезда 0,9 с).",
                                "Hud/bruno_w"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность E «ZIPPER SPLIT» (LVL 2, подготовка 0,06 с, перезарядка 12 с): Бруно расстёгивает собственное тело пополам и стремительно проскальзывает на 360 (скорость 1350) сквозь юнитов под круговой защитой LVL 2 (работает даже при оглушении Стенда; пробивается атаками LVL 3 и выше). Проход сквозь вражеского героя или Мастера наносит 0,75 × ЛОВ магического урона и оставляет 3 живых разрыва-молнии на теле на 2,4 с (замедление -25%). Успешное уклонение сокращает перезарядку E на 2,5 с, восстанавливает 20% барьера D со сбросом задержки регенерации и также оставляет 3 разрыва на атакующем в радиусе 320. Повторное нажатие E («Расстегнуть!», радиус 1050) либо истечение таймера последовательно взрывает все 3 разрыва с задержкой 0,1 с между взрывами (LVL 2, 3 × 0,6 = 1,8 × ЛОВ магического урона суммарно, замедление бега -40% и рывков -45% на 1,6 с; снимается развеиванием).",
                                "Hud/bruno_e"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность D «STICKY FINGERS» (LVL 1, сектор 180° спереди, прочность 25% макс. здоровья): описывает работу Стенда, а при активации призывает Sticky Fingers перед Бруно и поднимает передний барьер. Пока барьер активен, Бруно не может двигаться, атаковать, применять другие способности или предметы (отпускается повторным D или S). Атаки спереди уровня LVL 1 и ниже игнорируют оглушение и эффекты, но наносят урон по барьеру; атаки уровня LVL 2 и выше наносят урон по барьеру и одновременно пробивают защиту с оглушением и эффектами. Барьер не снимается оглушением Стенда и медленно восстанавливается (6% макс. барьера/с), если Бруно не получает урон хотя бы 4 с.",
                                "Hud/bruno_barrier"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность F «OPEN ZIPPER» (подготовка 0,26 с, перезарядка 6 с, дальность 500): Sticky Fingers бьёт по земле или стене и открывает молнию (до 3 одновременно; новая сверх лимита закрывает самую старую; макс. радиус связи 2000 — при выборе позиции отображаются радиусы связи остальных порталов с подсветкой соединения, а над изолированным порталом виден крестик для команды Бруно). Нажатие ПКМ по молнии (либо A-клик, если включено в настройках управления) заставляет Бруно подойти и залезть внутрь (перезарядка входа 7 с). Внутри Бруно скрыт до 3 с и выбирает один из 3 вариантов выхода: Q — просто вылезти, W — направленный апперкот Sticky Fingers (1,9 × ЛОВ, подбрасывание 1,05 с и обездвиживание 1,15 с без оглушения), E — направленный захват Sticky Fingers и утягивание врага обратно в портал входа (1,6 × ЛОВ, оглушение 0,45 с).",
                                "Hud/bruno_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность R «ARI RUSH» (LVL 2, подготовка 0,16 с, перезарядка 22 с): короткий стремительный рывок Sticky Fingers вперёд (дальность 440, скорость 1950), который активируется при контакте с первым задетым врагом. Стенд удерживает цель и за 1,74 с проводит серию из 12 ударов (3 × ЛОВ суммарно), проталкивая врага вперёд и продвигаясь следом при каждом успешном толчке, а в конце наносит апперкот (1,5 × ЛОВ, подбрасывание 1,05 с и обездвиживание 1,05 с без оглушения), сразу открывая окно под T. Подчиняется правилам столкновений LVL 2, не прерывает комбо и умения со стойкостью к оглушению, прерывается развеиванием или оглушением Бруно либо Стенда.",
                                "Hud/bruno_r"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность T «ZIPPER SLAM» / «ARRIVEDERCI» (LVL 2 → LVL 3 на 3 зарядах): ищет подброшенного врага в радиусе 550 вокруг Стенда Sticky Fingers (или вокруг Бруно, если Стенд отозван) и автоматически выбирает ближайшего — Sticky Fingers бьёт сверху и вбивает цель в землю на том же месте (2,2 × ЛОВ магического урона, оглушение 0,7 с, КД 7 с). Каждое применение даёт бессрочный заряд раунда (сброс в начале раунда). На 3 зарядах T заменяется на «ARRIVEDERCI» (радиус 600 вокруг Стенда, КД 14 с): Бруно уходит под землю через молнию, под врагом открывается молния, и Sticky Fingers 3 с проводит серию из 18 ударов снизу вверх (4,5 × ЛОВ суммарно), пока Бруно медленно поднимается; в конце Бруно произносит «Arrivederci!» и Стенд выбивает врага на 500 (4 × ЛОВ, оглушение 0,55 с), а при смертельном ударе тело цели разрывается молниями на куски.",
                                "Hud/bruno_arrivederci"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Комбо G «МЫ ТОЖЕ ОДНИ ПРИДЁМ» (LVL 4, КД 240 с, раз за раунд): Sticky Fingers совершает стремительный рывок вперёд (дальность 780, скорость 2450). При попадании по вражескому герою Стенд проводит короткую серию из 10 ударов за 1,4 с (1,6 × ЛОВ, не добивает) с близкой боковой камерой, после чего мощным ударом отправляет жертву на 950 (1 × ЛОВ) к Мисте, Наранче и Аббаккио, плавно переводя камеру в сцену избиения бандой (23 пинка по 0,24 × ЛОВ, финишер 2,88 × ЛОВ — всего 11 × ЛОВ магического урона и оглушение 0,55 с; сам Бруно освобождается сразу после запуска).",
                                "Hud/bruno_g"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Белые таланты Бруно (1–8, без сокращения перезарядок): «Хладнокровие капо» (+10 Ловкости), «Удлинённая молния» (+200 дальности, +400 скорости и +0,35 × ЛОВ урона попадания Q), «Скольжение по шву» (+250 длины дорожки, +350 скорости рывка и +0,4 × ЛОВ урона пинка W → Q), «Чистый разрез» (+90 дальности проскока E, +0,45 × ЛОВ урона и +0,6 с замедления E2), «Воля лидера» (+200 макс. здоровья и +25 скорости передвижения), «Несокрушимый барьер» (+10% макс. здоровья к прочности и +3%/с к восстановлению барьера D), «Глубокий карман» (+1 макс. портал F, +400 к дальности связи порталов и +0,35 × ЛОВ к урону выходов F → W и F → E) и «Ари-Ари!» (+15% к урону R; +150 к радиусу поиска и +0,4 × ЛОВ к урону T и финишера Arrivederci).",
                                "Hud/bruno_stand_emblem"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Жёлтые и красные таланты Бруно (и отдельный мини-индикатор зарядов входа в портал под полосой здоровья, видимый только Бруно). Жёлтые: «Are you prepared?» — после захвата F → E жертву избивают внутри портала (8 × 0,25 × ЛОВ) и выплёвывают (1,6 × ЛОВ) высоким подбросом под T; «Free taxi» — союзные герои могут заходить в порталы Бруно с личной перезарядкой 20 с (только вход/выход, до 3 с внутри); «Unzip your ass» — попадания способностей Бруно и Стенда оставляют на враге разрезающие метки молний (R и Arrivederci по 5, E2 — 3 отдельные по 1 за каждый разрыв, Q/W/T и F → W/E по 1, G и автоатаки — 0), которые взрываются вместе при удалении от Бруно на 600 и дальше, но только если новые метки не накладываются хотя бы 0,5 с (0,5 × ЛОВ маг. урона за метку, длительность 12 с, развеиваются); «ZIPPER MINE» — повторное F по порталу с врагом (с любой дистанции и изнутри портала, требует и расходует КД F) наносит 1,6 × ЛОВ урона, зажимает врага по пояс с оглушением на 1,5 с и удаляет портал, безопасно выбрасывая Бруно и союзников внутри. Красные: «Old opezdal memories» — свободный выход Q/W/E в любой проходимой точке в радиусе 1000 от связанных порталов (с открытием временного разлома), 2 заряда входа в портал, +1 с нахождения внутри (4 с) и защита начатого входа от прерывания оглушением; «Random bullshit go» — применение всех не-телепортационных предметов из портала от портала у курсора, невидимость порталов (раскрываются истинным зрением), +200 дальности установки (700) и перенаправление союзных снарядов (включая снаряды Бруно) через порталы на стенах в портал под курсором Бруно (пока он в портале) либо в ближайший связанный портал с сохранением направления.",
                                "Hud/bruno_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),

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
                                "Красный 1 «Несломленный дух»: бонус Силы снижен (2.5 → 2 за 10 Духа; до +30 Силы при 150 Духа), максимальное магическое сопротивление на полном Боевом Духе снижено (15% → 10%), контратака T «НЕ УПАЛ» срабатывает при получении вражеского урона от 75 (минимум 75 урона).",
                                "Hud/metal_bat_t"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),

                    new PatchGroup(
                        "Рикардо",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ricardo_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "F «СТОЙКА СРЕДНЕГО» и Красный 1 «The Family»: порог прямого урона для срабатывания контратаки приведён к ≥ 75.",
                                "Hud/ricardo_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),

                    new PatchGroup(
                        "Хэй",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/hei_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "R с красным талантом «Тень Контрактора»: внешнее кольцо поиска теперь постоянно на радиусе 1000 сразу при входе в тень; на старте выхода автоматически электризует проводящие объекты только в радиусе 450 (на 5 с) и подтягивает все уже наэлектрилизованные объекты в радиусе 1000. Исправлена ошибка, из-за которой запущенные объекты преследовали врага — теперь они летят линейно один раз в точку носителя.",
                                "Hud/hei_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Время жизни воткнутых электрических кинжалов снижено (16 → 7 с), а урон прямого попадания брошенного кинжала (A + ЛКМ) снижен (1.0 → 0.5 × ЛОВ).",
                                "Hud/hei_d"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Длительность электризации проводящих объектов карты: 5 с от Красного R и 6 с от всех остальных источников (Q/Q2/W, кинжалы, E «Теневой двойник»).",
                                "Hud/hei_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Воздушный залп W + F (Жёлтый талант 4 «Сеть клинков») выделен в отдельную способность «Залп клинков» с собственной независимой перезарядкой 30 с; перезарядка наземной F «Стальная паутина» увеличена (25 → 30 с).",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Убран запрет на телепортацию и «Короткий перенос» (W-печать Мастера) у F «Стальная паутина» и воздушного захвата Красного W «ГРОЗА ЧЛЕНОВ» (запрет остаётся только на тросе Q).",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "W «Я вижу неотсосанные члены?!»: урон падения SS снижен (3.45 → 2.75 × ЛОВ), урон Красного таланта 2 «ГРОЗА ЧЛЕНОВ» снижен (0.94/1.96 → 0.78/1.58 × ЛОВ).",
                                "Hud/hei_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "G «Ночь Чёрного Жнеца»: убрана изоляция обзора (враги сохраняют общий обзор союзников, вардов, базы и зоны); срез радиуса обзора вражеских героев до 900 сохранён.",
                                "Hud/hei_g",
                                affectedItems: new[] { ItemId.HeiRelic }),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),

                    new PatchGroup(
                        "Тосака Рин",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/rin_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "F «Поле Тосаки»: перезарядка увеличена (28 → 70 с; с Улучшением Мастера — 60 с); снят запрет на телепортацию и скачки из барьера; вражеский рывок или снаряд с превосходящим боевым уровнем (> LVL 2, улучш. > LVL 3) теперь проламывает часть стены, открывая брешь для свободного выхода, рывков и снарядов; союзный барьер перекрашен в сине-бирюзовый цвет, чтобы чётко отличаться от вражеского красного.",
                                "Hud/rin_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Rin }),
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
