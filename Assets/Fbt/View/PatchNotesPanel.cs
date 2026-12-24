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
                "0.6.22",
                "2026-12-24",
                "Открытие 3-го рута Тоно Сики (Сацудзинки), «Пустоты» и переработка ивента «Поместье Тоно» в ФФА, баланс Тоно Сики, Билли Кида, Рикардо и Мастера Лен",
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
                                PatchChangeKind.Nerf,
                                "Стойка Тоно (Q, W, E): перезарядка увеличена с 10 до 12,5 с.",
                                "Hud/tohno_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Стойка Нанаи (W и E): перезарядка увеличена с 11 / 12 до 12,5 с (Q остаётся 7 с); боевой уровень прохода W снижен до LVL 1 в базовой форме и у Сацудзинки (у «Чистого Нанаи» остаётся LVL 2).",
                                "Hud/nanaya_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Семнадцать разрезов (R в стойке Тоно): если способность сбита, наложенное замедление сразу снимается с врагов.",
                                "Hud/tohno_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Рассечение линий смерти (T у Истинного Тоно и Сацудзинки): боевой уровень снижен с LVL 3 до LVL 2; убрана защита от способностей по площади (уклон) в замахе, рывке и сквозных проходах.",
                                "Hud/true_tohno_t"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Сёмчхо · Пхальхвагён (W в стойке Тоно): удары серии теперь проверяют LVL активного рывка цели и не попадают / не оглушают врагов в рывках с LVL ≥ W (например, рывки LVL 2 спокойно пробивают W).",
                                "Hud/tohno_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Подброс и воздушный удар (E в стойке Тоно): убрано оглушение в замахе, при подбросе и при ударе вниз (ранее 0,55 с и 0,35 с).",
                                "Hud/tohno_e"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Разлом Смерти (D у Истинного Тоно · F в стойке Тоно у Сацудзинки): приземление больше не оглушает врагов (ранее 1,5 с), радиус разлома уменьшен на 30% (400 → 280).",
                                "Hud/tohno_f2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Комбо G Истинного Тоно («Смертельный выпад») и Чистого Нанаи («Кёкся · Наная»): больше не блокируют командные печати и умения Мастера цели, если комбо не хватает урона на убийство — блокировка включается только при летальном уроне или пороге казни.",
                                "Hud/true_tohno_combo"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "3-й рут шизофреника и эволюция «Сацудзинки» (больше не скрыты): набор 50 Тоно / 50 Наная до 10-го раунда открывает рут шизофреника с деградацией Фуюки, видениями, испытанием «Пустота» на 8-м раунде и ФФА-ивентом «Поместье Тоно» на 10-м раунде. Сацудзинки объединяет Истинного Тоно и Чистого Нанаю: сохраняет смену стойки D, копит +50% отложенного урона со всех умений, получает LVL 3 Q с глазами, +20% скорости рывков Нанаи, Q → E2 и W → Q2, сброс Q Нанаи (ночью — всех умений Нанаи) за убийства, «Разлом Смерти» на F в стойке Тоно, усиленные Мистические глаза на F в стойке Нанаи (износ −6/с, срез снарядов любого LVL кроме комбо, прорез зданий щелями на 5 с, мгновенное разрушение барьеров и перевод вражеского лечения в отложенный урон), T «Рассечение линий смерти» в обеих стойках и оба G-комбо.",
                                "Hud/true_tohno_combo"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Сацудзинки (две способности G): нажатие любого G отправляет на перезарядку оба G (включая сбитый каст с уходом на перезарядку), однако если приём G убивает вражеского героя, второе G не уходит на перезарядку (если ранее не находилось на перезарядке).",
                                "Hud/pure_nanaya_combo"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Рут шизофреника: в дуэли Мастер союзного дуэлянта открыт полностью, как у запасного (печати Q/W/E/D — по 1 разу за дуэль); пассивные стаки Нанаи (база 60 с) теперь тикают даже после смерти Тоно (везде, кроме Пустоты и Поместья), а оба условия раунда (порог урона и убийство героя) можно выполнить в одном раунде независимо (+5 с к базе за каждое).",
                                "Hud/tohno_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Пустота Тоно (8-й раунд): добавлен новый преследователь — зловещий 2D-образ с хоррор-адаптацией хорового воя в 3D. Просыпается в дальней комнате, преследует по коридорам и лестницам, ускоряется при зрительном контакте и при поимке устраивает скример (+3 очка Нанаи и сбивает Мистические глаза на 5 с).",
                                "Hud/tohno_eyes"),
                        },
                        affectedLoadouts: new[] { Loadouts.TohnoShiki }),
                    new PatchGroup(
                        "Билли Кид",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/billy_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Коварный выстрел (Q · красный талант «Глазами стрелка»): пуля в режиме от первого лица переведена в не-столкновительный формат без боевого уровня (не сталкивается со способностями, игнорирует защиту по LVL и не получает +LVL от Благословения Иллии и других баффов).",
                                "Hud/billy_trickshot"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),
                    new PatchGroup(
                        "Рикардо",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ricardo_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Tatoos Overload (D · красный талант «The Middle»): перезарядка увеличена с 28 до 50 с.",
                                "Hud/ricardo_tattoo"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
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
                                "Подмена Лен (F → F): добавлено ограничение максимальной дальности возврата к кошке — 2000 от героя (ранее без ограничения).",
                                "Hud/len_f2"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Подготовка Лен (пассивно): больше не скрывает вражеские телеграфы и предупреждения способностей героя (зона D Икки, конусы R/T Билли, лучи маршрута F Дзэницу, конусы обзора); подавление самораскрытия в тумане войны и локализация глобальных звуков сохранены.",
                                "Hud/len_passive"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Снежная буря (R → R): пока захват зоны отключён из-за удержания последнего живого врага в снежной арене, овертайм удерживается (раунд не завершается по таймеру победой по зоне), а при активации зоны во время бури нет 1-тикового мигания активности.",
                                "Hud/len_r2"),
                        },
                        affectedLoadouts: new[] { Loadouts.Len }),
                    new PatchGroup(
                        "Ивенты 3-го рута: «Пустота» и «Поместье Тоно»",
                        "ИВЕНТ",
                        "cat-system",
                        "Hud/tohno_eyes",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Ивент 10-го раунда «Поместье Тоно» открыт в Энциклопедии ивентов и переделан в ФФА (все против всех): запускается всегда, если Тоно в руте шизофреника; битва идёт до последнего выжившего Слуги (гибель Тоно и истощение глаз больше не обрывают ивент), без командных очков и верхней панели героев. После битвы в финальной сцене разыгрывается превращение в Сацудзинки или Чистого Нанаю по накопленному шансу (база 10%, +3,5% за раунд в 3-м руте, +5% за каждого героя, убитого лично Тоно в поместье, плюс бонусы за отставание, Пустоту, безумие и износ глаз).",
                                "Hud/tohno_eyes"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Поместье Тоно (механики боя): захваченные канделябры-зеркала теперь постепенно восстанавливают 35% здоровья за 7 с (сброс при получении урона) и расширяют личный обзор до 1300 на 10 с; сердцебиение в тумане не подсвечивает Тоно; G-комбо и Мастера отключены, но Кишибэ Рохану разрешено использовать своего Мастера в поместье (кроме «Снежной бури» Лен); пожар сжимается к Фойе спустя 1 минуту.",
                                "Hud/nanaya_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Пустота (8-й раунд · заброшенное поместье Тоно): личное испытание от 1-го лица для Тоно в руте шизофреника во время дуэли 8-го раунда (с полоской 30 с на выход после окончания дуэли): сбор до 10 осколков воспоминаний (+1,75% к шансу Сацудзинки за каждый), поиск ключа и выхода (+5%), убежище с очками Аоко, последовательные двери, фантомы и сталкеры, а также Зеркало Пустоты для союзников в комнате ожидания дуэли.",
                                "Hud/tohno_d"),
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
