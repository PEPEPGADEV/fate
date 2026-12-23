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
            var legacy = BuildLegacyArchivedVersions();
            var all = new PatchVersion[1 + archived.Length + legacy.Length];
            all[0] = BuildLatestVersion();
            for (int i = 0; i < archived.Length; i++)
                all[1 + i] = archived[i];
            for (int i = 0; i < legacy.Length; i++)
                all[1 + archived.Length + i] = legacy[i];
            return all;
        }

        // Automatically flipped to true by Tools/Launcher/publish-release.ps1 after a GitHub release is published.
        // While false, gameplay/balance changes update BuildLatestVersion() in place without bumping the version.
        // When true, the next gameplay/balance change must archive BuildLatestVersion() into
        // PatchNotesPanel.Archive.cs, start the next patch (+0.0.1) in BuildLatestVersion(), and reset this to false.
        internal const bool LatestPatchReleased = false;

        static PatchVersion BuildLatestVersion() => new PatchVersion(
                "0.6.21",
                "2026-12-23",
                "3-й рут шизофреника Тоно Сики (Сацудзинки), заброшенное поместье Пустоты, ивент 10-го раунда «Поместье Тоно», новая T и баланс обзора глаз",
                new[]
                {
                    new PatchGroup(
                        "Тоно Сики",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/tohno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "3-й рут шизофреника и баланс очков Тоно/Нанаи: смерть Тоно больше не снимает очки Нанаи; включённые Мистические глаза (F) дают не более +25 очков Тоно за весь матч; очки за способности Тоно и Нанаи начисляются только после завершённого применения (исправлена накрутка очков отменой каста с Мастером Лен). При наборе минимум 50 очков Тоно и 50 очков Нанаи до 6-го раунда открывается рут шизофреника (если не успеть до 6-го раунда, равенство уводит в Чистого Нанаю). В руте включаются видения шизофреника, износ зрения Мистических глаз снижается до −12/с, работает пассивный таймер +1 Нанаи (база 60 с, режется на −5 с за каждый раунд в шизофрении и −5 с за каждые 10 очков Нанаи сверх 50 до минимума 5 с; не идёт без активной зоны захвата и идёт в 2 раза медленнее внутри круга; 1 раз за раунд убийство или 1000 + 100/раунд урона по вражеским героям повышают базу на +5 с, максимум до 90 с), Пустота на 8-м раунде и шанс запуска ивента 10-го раунда «Поместье Тоно»: базовый шанс 0% растёт от отставания команды (+2,5% за раунд, до 6 раундов), каждого прожитого раунда в 3-м руте (+2,5% за раунд), осколков воспоминаний из Пустоты (+1,75% за осколок, до 10), успешного выхода с ключом из Пустоты (+5%), шкалы Нанаи «На грани безумия» (+5% при 80+, +10% при 90+) и износа зрения Мистических глаз ниже 900 (+5%).",
                                "Hud/tohno_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Ивент 10-го раунда «Поместье Тоно»: ночная охота в двухэтажном особняке без круга захвата, ничьей, миникарты, меток на карте, комбо (G) и Мастеров (командные печати, способности Мастеров, проекции и Меч Зельретча Рин полностью отключены на время ивента; никакие рывки и перелёты не проходят сквозь стены особняка). Как только Тоно доходит до ивента в поместье, его собственная механика шизофрении отключается (видения больше не появляются и очки Нанаи не тикают). Личный обзор всех остальных героев ограничен 600 без общего зрения команды (Тоно начинает у главного входа с полным обзором постоянно включённых Мистических глаз и износом −6/с), союзники вне видимости скрыты в мире и на верхней панели (статус закрыт «?»), звуки вне обзора приглушены, закрытые двери перекрывают линию видимости и со скрипом распахиваются при подходе, а Слуги разбросаны по разным комнатам. В трёх случайных комнатах стоят канделябры-зеркала, расширяющие личный обзор до 1100 на 6 с и на миг проявляющие силуэт ближайшего союзника (вспышка и звон выдают комнату врагам рядом); союзников Тоно периодически тревожат ложные нападения врагов из тумана и выпады фантома Нанаи с проверкой реакции (в бою 1 на 1 редкое ложное нападение достаётся сопернику), а их сердцебиение периодически выдаёт врагам сквозь туман алый застывший силуэт с двойной волной Мистических глаз в точке, где союзник только что был (не раскрывая самого героя). В последние 20 с первой минуты поместье начинает постепенно разгораться с окраин, а спустя 1 минуту пожар охватывает особняк со всех сторон к безопасному кругу в главном Фойе со стрелкой-ориентиром и нарастающим уроном огня (4,5%→14% здоровья в секунду). Ивент немедленно заканчивается поражением команды Тоно, если Тоно погибает или у него полностью кончаются Мистические глаза; при победе проигрывается финальная сцена «Тоно: перехват ножа» и эволюция в Сацудзинки с 13,5-секундным переходом в начале 11-го раунда на Фуюки (ускоряющиеся проки сердцебиения с приглушением звука, мировыми Линиями смерти Мистических глаз, нарастающей шизофренией 50→99 и мельканием модели Сацудзинки без смены камеры), при поражении — сцена «Наная: Кёкуси» и мгновенный переход в Чистого Нанаю без сцены пробуждения.",
                                "Hud/true_tohno_combo"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Пустота (заброшенное поместье Тоно, 8-й раунд): длится на протяжении ивента дуэли (максимум 2 минуты), а после окончания дуэли появляется полоска на 30 с, за которые нужно успеть выбраться из Пустоты (в 8-м раунде дуэли отключена ничья). Прохождение в случайной тёмной комнате от 1-го лица (WASD + мышь, присед на Ctrl/C с тихим шагом и сужением хитбокса, спринт на Shift со стаминой и ускоренным износом глаз, мгновенное переключение Мистических глаз на ходу с перезарядкой 5 с) с полным скрытием боевого HUD/миникарты, переработанным интерфейсом в стиле Tsukihime (без спама надписями: паузы 5,5 с между шёпотами и 11–18 с между вспышками кандзи), вьюмоделью викторианского ключа с алой лентой в руке (1,4 с поворота ключа в замке на выходе) и полуободковыми очками. В очках (обзор 500) тьма сгущается в готический контраст с дышащей кромкой мрака, тёмными проёмами и трещинами по краям линз при угрозе; почти все двери особняка перенаправлены в единую случайную последовательность переходов (1 → 2 → … → N с детерминированными выходами без случайных комнат), часть дверей изначально заколочена досками и стульями и открывается только после прохождения указанной двери-предшественника (с BFS-гарантией отсутствия софтлоков и доступности Ключа/Выхода в обход), а в меню F10 добавлена интерактивная карта особняка с позицией игрока, нумерованной последовательностью дверей и связями заколоченных дверей. Также добавлены двери-ловушки за спиной (КД 14 с), 1–2 ложных багровых осколка (+3 Нанаи и 5 с КД глаз), убежище с очками Аоко (+120 обзора и сброс КД глаз), японские надписи, проклятые зеркала (общий КД 13 с), драпированная мебель, канделябры, рваные портьеры, лунные лучи и тихий хоррор-звук с паузами и обрывом в вакуумную тишину при угрозе. Кабачок-преследователь (60+ Нанаи) — мрачный силуэт без лишнего декора, с прицельным «Хм?!», уклоняемым прыжком и спокойной паузой (8 с респавн после удара). Одиночные фантомы Нанаи спокойно и редко ходят по коридорам в одну сторону (тёмный силуэт с алыми глазами и бликом ножа, без погони и сбивания глаз, 1 на старте и до 2 одновременно с паузой респавна 4–7 с; касание даёт +3 Нанаи); «Страшилка» заходит со спины с передышками 15–21 с (до 3 встреч за 60 с; взгляд сбивает очки на 5 с и даёт +4 Нанаи).",
                                "Hud/tohno_eyes"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Шизофрения (3-й рут) — глубокая переработка Фуюки (в очках и без), мутация самого города, районные флешбэки, новые видения, срабатывание в бою и кабачки 50/60: все видения могут прокнуть и продолжаться в бою (базовое КД между видениями — 40 с на 50 Нанаи с ускорением до ~23 с к 95+); случайные кабачки появляются с 50 Нанаи, невидимый Большой Боб — каждый раунд с 60+ (появляется дальше и движется на 35% медленнее, только на Фуюки); стаки Нанаи в 3-м руте растут от ошибок в видениях/Пустоте и пассивного таймера безумия. Разведено восприятие Фуюки: в очках сдерживаются красные линии, но сам город деградирует с 50→99 (холодное выцветание, селективный хищный красный на 80–90+, свинцовый туман, влажно темнеющий асфальт вокруг Тоно, река темнеет и течёт вспять с алыми прожилками, фонтаны багровеют, лепестки сакуры замирают в воздухе и плывут вверх как пепел, витрины магазинов мерцают с силуэтом и красными глазами за стеклом, мерцающие фонари с 65+, холодные/алые окна, чернильно-багровая кромка тумана войны, трещина линзы очков с 80+ и 3D-пробои линий с 85+), а без очков F сама 3D-геометрия города (здания, дороги, земля, стволы) прорезается мировыми Линиями Смерти, а сталкеры и стулья-предвестники мгновенно рассыпаются от взгляда. На улицах Фуюки добавлены районные реплики-воспоминания с 55+ (Школа, Церковь, Река, Торговая улица, Парк, Храм Рюдо, Дом Эмии), периферийный сталкер (60+), 3D-звуки врагов из тумана и вспышки фар припаркованных машин (65+), цепочки алых следов на асфальте (65+ в переулках и 80+/без очков за самим Тоно), одиночные стулья-предвестники и ложный пинг на миникарте (70+), чужая тень Нанаи и краткие глитчи имён/таймера «17:17» (75+), 25-й кадр (80+) и наблюдатель в глубине вспышки поместья. Добавлены 8 новых событий: «Все иконки = D» (на D меняются иконки способностей, портрет и предметы — их тоже нельзя нажимать), «Зеркальное управление» (80+), «Раунд: разворот карты 180°» (раз за матч на один полный раунд Фуюки камера орбитально разворачивается на 180° поверх остальных видений), «Силуэты», «Вспышка поместья» (с точным зеркалированием анимаций Тоно), «Кровавое затмение» (65+), «Приступ анемии» (надеть очки F, если сняты, или снять F, если надеты) и «Блэкаут квартала» (65+, фонари гаснут волной к Тоно, оставляя один горящий островок света — постой под последним фонарём 1,45 с или сними очки F, иначе +2 Нанаи).",
                                "Hud/tohno_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Истинный Тоно и Сацудзинки — новая способность T («Рассечение линий смерти»): рывок LVL 3 (680, защита от умений по площади в замахе и проходах); при попадании проносится сквозь цель 6 сквозными синими разрезами (6 × 0,35 × ЛОВ маг.), затем сгруппировывается над алой паутиной Линий Смерти и завершает серию решающим алым крестом (2,20 × ЛОВ маг.), мгновенно взрывающим 65% накопленного отложенного урона цели, и подбрасывает её назад с оглушением 0,65 с.",
                                "Hud/true_tohno_t"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Сацудзинки — объединение Истинного Тоно и Чистого Нанаи: сохраняет мгновенную смену стойки D и получает усиления обеих форм. Все способности обеих стоек копят +50% отложенного урона Линий Смерти (раскрывается от R Тоно, под открытыми глазами и на 65% финалом T), Q Тоно получает LVL 3 с глазами, рывки Нанаи ускорены на +20%, отскок и проход W Нанаи проходят сквозь здания, открыты продолжения Q → E2 и W → Q2, а убийства сбрасывают Q Нанаи (ночью — все умения Нанаи). На F в стойке Тоно — «Разлом Смерти», на F в стойке Нанаи — усиленные Мистические глаза (перезарядка 5 с, +25% скорости, износ −6/с, обзор сквозь здания без экранных помех, срез вражеских снарядов любого LVL кроме комбо; с открытыми глазами Q и W в стойке Тоно, Q2 и E в стойке Нанаи, а также T рассекают городское здание щелью на 5 с с перезарядкой 8 с до 6 зданий — разрез видит и проходит только сам Сацудзинки; первый удар с открытыми глазами мгновенно уничтожает активный барьер цели независимо от прочности с внутренней перезарядкой 5 с на цель, а любое лечение и восстановление врагов внутри радиуса обзора глаз переходит в отложенный урон Линий смерти; без «Сэнсы»); на T в обеих стойках — «Рассечение линий смерти»; на G в стойке Тоно — «Смертельный выпад» (260 с), в стойке Нанаи — контрстойка «Кёкся · Наная» (240 с) с общим лимитом раз за раунд и общей перезарядкой.",
                                "Hud/true_tohno_combo"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Базовые параметры и стойка Тоно (W, E): базовое сопротивление магии увеличено с 20% до 25%; каждый удар серии W («Сёмчхо · Пхальхвагён») теперь оглушает уже в базовой форме (0,22 с за удар, 0,45 с на финальном ударе); перезарядка W снижена с 12 с до 10 с, E — с 13 с до 10 с.",
                                "Hud/tohno_w"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Отложенный урон Линий смерти (Истинный Тоно и Сацудзинки): больше не ограничивает потолок лечения — цель может полностью восполнить здоровье, но накопленный отложенный урон остаётся на ней до раскрытия или угасания.",
                                "Hud/true_tohno_combo"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Мистические глаза (F) и слоты Истинного Тоно: у Истинного Тоно «Разлом Смерти» перенесён на D, а Мистические глаза возвращены на F; базовая перезарядка глаз после снятия снижена с 60 с до 5 с; базовые глаза (до эволюции) дают +25% исходящего урона; срез снарядов: до LVL 1 у базового Тоно, до LVL 2 у Истинного Тоно и любого LVL (кроме комбо) у Сацудзинки; сужение обзора: −20/с в базе, −12/с в руте шизофреника и у Истинного Тоно, −6/с у Сацудзинки; восстановление обзора между раундами убрано по умолчанию (0) и работает только после эволюции (+75 за раунд у Истинного Тоно, +25 у Сацудзинки). Износ обзора действует и во время Пустоты.",
                                "Hud/tohno_eyes"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Наная — перераспределение урона R: перезарядка R снижена с 30 с до 20 с, урон снижен на 35% (нож 1,00 → 0,65 × ЛОВ, добивание 3,60 → 2,35 × ЛОВ и 25% → 16% недостающего здоровья) и распределён по остальным умениям Нанаи — Q (1,50 → 2,05 × ЛОВ), W (2,60 → 3,20 × ЛОВ), E (1,10 + 8 × 0,28 → 1,35 + 8 × 0,34 × ЛОВ), Q2 (3,00 → 3,40 × ЛОВ), E2 (3,20 → 3,65 × ЛОВ) и F «Сэнса» (отскок 1,50 → 1,70, финал 2,45 → 2,80 × ЛОВ).",
                                "Hud/nanaya_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Наная F → W («Сэнса · Запуск цепи»): финальный выпад теперь оглушает поражённых врагов на 1 с.",
                                "Hud/nanaya_f_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Тоно R («Семнадцать разрезов»): перезарядка снижена с 30 с до 25 с; убран боевой уровень LVL (не блокируется щитами и не вступает в столкновения рывков); все 17 разрезов теперь привязываются напрямую к поражённому врагу и ближайшим врагам в радиусе 300 при контакте, следуя за ними даже при рывке или блинке.",
                                "Hud/tohno_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Наная W («Островной владыка · Суволь»): в формах «Чистый Наная» и «Сацудзинки» отскок назад и сквозной проход проходят сквозь здания (в базовой форме сквозь здания проходит только нож).",
                                "Hud/nanaya_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Наная G («Кёкся · Наная»): перезарядка снижена с 260 с до 240 с.",
                                "Hud/pure_nanaya_combo"),
                        },
                        affectedLoadouts: new[] { Loadouts.TohnoShiki }),
                    new PatchGroup(
                        "Лен",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/len_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Атака кошки (1-й рывок F → A): урон снижен с 3,0 × ЛОВ до 1,0 × ЛОВ героя.",
                                "Hud/len_f2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Снежная буря (R → R): захват зоны отключается на время бури, если в снежную арену забран последний оставшийся живой враг (союзники Лен не могут захватывать зону без сопротивления). Исправлен перенос выжившего героя на исходную точку вместо базы при окончании раунда во время бури; «Снежная буря» также отключена на время ивентов «Поместье Тоно» и «Забег Пепсименов».",
                                "Hud/len_r2"),
                        },
                        affectedLoadouts: new[] { Loadouts.Len }),
                    new PatchGroup(
                        "Ивент «Дуэль» (8 и 16 раунд)",
                        "ИВЕНТ",
                        "cat-system",
                        "Hud/duel_big_bob",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Радиус центральной зоны захвата в дуэли увеличен вдвое: 700 → 1400.",
                                "Hud/cmd_seal_4"),
                        }),
                });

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

        static Texture2D LoadIcon(string path) => HudAssets.LoadTexture(path);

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
