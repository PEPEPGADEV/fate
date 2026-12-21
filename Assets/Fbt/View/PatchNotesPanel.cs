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
                "0.6.17",
                "2026-12-20",
                "Новый Слуга Валенсина; правки Рохана, Бруно, контрстоек, Хэя, Кирицугу, Иллии, Истинного Тоно и предметов",
                new[]
                {
                    new PatchGroup(
                        "Валенсина",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/valencina_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.New,
                                "Новый Слуга — Валенсина (Наставница Большого Пальца): Глаз предвидения, Разгон, барабан на 10 патронов, Выдержка, перегрев и шкала золотого ритма для продолжения серий.",
                                "Hud/valencina_d"),
                            new PatchChange(PatchChangeKind.New,
                                "Способности: Colpi di Taglio / Colpo di Punta (Q), Sezionatura di Coniglio (W), Предвидение (E) с перезарядкой барабана и ответным разрезом, Sezionatura di Cervo (D) с Прозрением и Вскрытием, I'll Gladly Blast a Hole Through You (F), Sezionatura di Elefante (R), Time to Hunt (T) и комбо Disposal (G).",
                                "Hud/valencina_g_ready"),
                            new PatchChange(PatchChangeKind.New,
                                "14 талантов в древе «Два клинка» (8 белых, 4 жёлтых и 2 красных — «Контрапункт» и «Свеча с двух концов»).",
                                "Hud/valencina_golden"),
                            new PatchChange(PatchChangeKind.New,
                                "Реликвия Валенсины: открывает комбо Disposal (G) в раундах.",
                                "Hud/item_valencina_relic",
                                affectedItems: new[] { ItemId.ValencinaRelic }),
                        },
                        affectedLoadouts: new[] { Loadouts.Valencina }),
                    new PatchGroup(
                        "Тоно Сики",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/tohno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.New,
                                "Истинный Тоно: смена стойки отключена; на D перенесены Мистические глаза восприятия смерти (не блокируются в Дуэли, без анемии, LVL 2 срез снарядов в 180°); способности Тоно пассивно накладывают +30% отложенного урона (отображается серой полоской на HP-баре), который раскрывается ударами R или любыми способностями под глазами.",
                                "Hud/tohno_eyes"),
                            new PatchChange(PatchChangeKind.New,
                                "Истинный Тоно (F) — «Разлом Смерти» (перенесено от Сацудзинки, у Сацудзинки F убрано): плавный прыжок и пике без телепортаций с анимацией Тоно; враги из разлома всегда падают с неба рядом с Тоно, а урон падения также участвует в отложенном уроне.",
                                "Hud/tohno_f2"),
                            new PatchChange(PatchChangeKind.New,
                                "Истинный Тоно (G) — «Смертельный выпад» (LVL 4, 4,2 с, без чёрного экрана — поверх карты Фуюки): можно применять по цели с любым здоровьем — наносит 10 × ЛОВ чистого урона и взрывает весь накопленный запас отложенного урона, а при эффективном здоровье ниже 35% мгновенно казнит цель.",
                                "Hud/true_tohno_combo"),
                            new PatchChange(PatchChangeKind.New,
                                "Чистый Наная: на G перенесено контр-комбо «Кёкся · Наная» из WC3 (без чёрного экрана) — мгновенная контрстойка 1 с на удар от 75 урона с поглощением попадания, 2,72 с казнью (11 × ЛОВ магического урона или мгновенное убийство при ≤ 40% здоровья) и оглушением на 2 с.",
                                "Hud/pure_nanaya_combo"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Перенесены портрет и все иконки способностей Тоно и Нанаи из WC3.",
                                "Hud/tohno_portrait"),
                        },
                        affectedLoadouts: new[] { Loadouts.TohnoShiki }),
                    new PatchGroup(
                        "Кишибе Рохан",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/rohan_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Adjust,
                                "Предохранитель (R): переведён в ненаправленный рывок Стенда в точку (дальность 440, как у R Бруно); боевой уровень поднят с LVL 1 до LVL 2.",
                                "Hud/rohan_r"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Behold my beautiful art! (T): отменить удержание рисунка (через S или повторное T) теперь можно спустя 0,5 с после начала действия.",
                                "Hud/rohan_t"),
                            new PatchChange(PatchChangeKind.Buff,
                                "Искусство во благо (D): правила-благословения теперь можно вешать не только на союзников, но и на самого Рохана даже без пробуждения G (условие «Плечом к плечу» на Рохане требует сближения с союзником); длительность всех бафов увеличена с 6 до 15 с.",
                                "Hud/rohan_d"),
                            new PatchChange(PatchChangeKind.Buff,
                                "Искусство во вред (D): в первые 15 с раунда Рохан может вешать правила на врагов глобально через верхнюю панель (нажатие D по портрету или ЛКМ с прицелом D).",
                                "Hud/rohan_d"),
                            new PatchChange(PatchChangeKind.Buff,
                                "Рвение (жёлтый талант F): дальность защитного рывка к союзнику увеличена с 1500 до 2000 (+500).",
                                "Hud/rohan_f"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Heaven's Door (D): добавлен псевдорандом раздачи слов (условия и эффекты из прошлой раздачи выпадают заметно реже); правило «Покажет спину» теперь срабатывает только пока Рохан находится в радиусе 1500; баннер сработавшего правила показывается только нарушившему игроку, самому Рохану и наблюдателям.",
                                "Hud/rohan_d"),
                            new PatchChange(PatchChangeKind.New,
                                "Настройки → Управление: добавлен переключатель «Не открывать книгу Рохана, если все 3 правила собраны».",
                                "Hud/rohan_d"),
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
                            new PatchChange(PatchChangeKind.Nerf,
                                "Open Zipper (F): длительность залезания в портал возвращена к 0,5 с (было 0,36 с).",
                                "Hud/bruno_d"),
                            new PatchChange(PatchChangeKind.Nerf,
                                "Красный талант 1 («Old opezdal memories»): убрана защита начатого входа в портал от прерывания оглушением и отбрасыванием.",
                                "Hud/bruno_d"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Перезарядка зарядов входа в портал теперь также приостанавливается во время анимации залезания в портал (до этого пауза начиналась только после скрытия внутри).",
                                "Hud/bruno_d"),
                            new PatchChange(PatchChangeKind.Adjust,
                                "Исправлен баг, из-за которого после смены раунда круги радиуса Q через портал оставались на координатах порталов из прошлого раунда.",
                                "Hud/bruno_q"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),
                    new PatchGroup(
                        "Хэй",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/hei_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Боевой хитбокс героя увеличен (радиус тела 24 → 40, как у Билли Кида).",
                                "Hud/hei_portrait"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Стальной трос (Q): перезарядка увеличена с 10 до 14 с; по умолчанию включён альтернативный режим (захватывает только героев и кинжалы, объекты включаются по ПКМ).",
                                "Hud/hei_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Трос (W): время восстановления заряда увеличено с 12 до 15 с.",
                                "Hud/hei_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Теневой рывок (E): без жёлтого таланта «Теневой двойник» рывок больше не проходит сквозь здания (с талантом первый рывок проходит сквозь здания, второй — останавливается); длительность невидимости и выпада снижена с 3,5 до 2,5 с (с белым талантом 4,5 → 3,5 с), предел продления током — с +4 до +2 с.",
                                "Hud/hei_e"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Сеть кинжалов и электрический импульс (D): базовый запас кинжалов увеличен с 3 до 4 (с жёлтым талантом «Сеть клинков» — 6), но время восстановления заряда увеличено (7 → 9 с базово, 3 → 6 с с талантом); скорость электрического импульса снижена с 700 до 600.",
                                "Hud/hei_d"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Воздушная F («Залп клинков»): базовый урон падения SS снижен с 2,75 до 1,85 × ЛОВ, бонус за каждый клинок — с 0,30 до 0,25 × ЛОВ (4 клинка: 3,95 → 2,85 × ЛОВ; 6 клинков: 4,55 → 3,35 × ЛОВ); слот подсвечивается серым при отсутствии кинжалов.",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Прикосновение Контрактора (T): усиление разряда при разрыве паутины F снижено с +50% до +25%, максимальный бонус казни от недостающего здоровья — с 2,55 до 2,15 × ЛОВ (итоговый разряд 2,0–4,15 × ЛОВ).",
                                "Hud/hei_t"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Воздушная T («Громовой спуск», жёлтый талант «Залп клинков»): урон падения снижен с 5,5 до 3,5 × ЛОВ, урон разрядов волны — с 0,26 до 0,2 × ЛОВ за тик.",
                                "Hud/hei_t"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Шквал Чёрного Жнеца (R · «Приговор Контрактора»): убрана невосприимчивость к оглушению во время подготовки R; число кинжалов в кольце вокруг цели/Хэя теперь равно текущему максимуму зарядов кинжалов (4 базово, 6 с «Сетью клинков») вместо фиксированных 6.",
                                "Hud/hei_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Ночь Чёрного Жнеца (G): вместо бесконечных зарядов W комбо даёт +1 макс. заряд W и сокращает время восстановления заряда W вдвое (15 → 7,5 с).",
                                "Hud/hei_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),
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
                                "Контрстойка F («Ответный поток»): теперь накапливает входящий урон за время стойки и срабатывает при достижении ≥ 150 суммарно (гася решающий удар), помимо прежнего срабатывания от одного удара ≥ 50.",
                                "Hud/li_shuwen_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.LiShuwen }),
                    new PatchGroup(
                        "Стальная Бита",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/metal_bat_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный талант 1 — T («НЕ УПАЛ»): контрстойка теперь накапливает входящий урон за время стойки и срабатывает при достижении ≥ 150 суммарно (гася решающий удар), помимо прежнего срабатывания от одного удара ≥ 75.",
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
                                PatchChangeKind.Buff,
                                "F («Стойка Среднего»): теперь накапливает прямой входящий урон вражеских героев за время стойки и срабатывает при достижении ≥ 150 суммарно (поглощая решающий удар в радиусе контратаки), помимо прежнего срабатывания от одного удара ≥ 75.",
                                "Hud/ricardo_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
                    new PatchGroup(
                        "Иллиясфиль фон Айнцберн",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/ilyasviel_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Благословение Иллии (F): бонус исходящего урона увеличен с +10% до +15% базово и с +20% до +35% при улучшении, прирост классовых ресурсов и заряда при улучшении — с +35% до +50%.",
                                "Hud/iliya_f"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Благословение Иллии (улучшенная F): усиление боевого уровня переработано — способности и защиты получают +1 LVL с ограничением не выше LVL 2 (умения LVL 1 становятся LVL 2; умения LVL 2 и выше усиления уровня не получают).",
                                "Hud/iliya_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Благословение Иллии (F): усиление урона и боевого уровня больше не действует на предметы.",
                                "Hud/iliya_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ilyasviel }),
                    new PatchGroup(
                        "Эмия Кирицугу",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/kiritsugu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Подготовка Кирицугу: бонус +3 000 золота за убийство вражеского Слуги теперь действует только при улучшенном Мастере.",
                                "Hud/kiritsugu_passive"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kiritsugu }),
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
                                "Апостол Хитогами: цена снижена с 6000 до 4500 з.; яд теперь длится 5 с вместо 10 с и наносит 35 маг. урона за тик каждые 0.5 с (70/с, всего 350; 26.25 после 25% сопр. магии — сбивает W Хэя).",
                                "Hud/item_hitogami_rat",
                                affectedItems: new[] { ItemId.HitogamiRat }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Большой Боб: личная перезарядка 30 с заменена на общую на команду перезарядку 60 с, добавлено время жизни 30 с (у Большого Боба, купленного в «Дуэли» у свина-торговца, по-прежнему действует всю битву).",
                                "Hud/duel_big_bob",
                                affectedItems: new[] { ItemId.BigBob, ItemId.DuelBigBob }),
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
