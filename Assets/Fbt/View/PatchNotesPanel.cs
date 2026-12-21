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
                "0.6.18",
                "2026-12-21",
                "Йошикаге Кира (полигон), удобство D Рохана, баланс Хэя, переработка F Иллии и правки Истинного Тоно",
                new[]
                {
                    new PatchGroup(
                        "Йошикаге Кира (полигон)",
                        "ПОЛИГОН",
                        "cat-hero",
                        "Hud/kira_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Новый герой интеллекта со стендом Killer Queen (доступен только в полигоне): строит геометрию боя на монетах-минах (W), полупрозрачных воздушных пузырях Stray Cat (E), скрытом минировании объектов карты и выпадах стенда с наложением контактных зарядов «Первой бомбы» на ходу (Q).",
                                "Hud/kira_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Детонатор (D): векторный подрыв мин и контактных зарядов с цепным рикошетом врагов от мины к мине, наложением «Тепловой метки» и взрывными прыжками без урона по себе.",
                                "Hud/kira_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Вторая бомба: Sheer Heart Attack (F) — выбираемая бронированная бомба (520 здоровья) с прыжком по дуге и фиксированной зоной подрыва (отбивается ударами, сбивается в воздухе на спину и разрушается, замедляя левую руку Киры на 28%), а также рывок стенда «Шквал Killer Queen» (R) с проталкиванием цели и взрывным ударом ладонью.",
                                "Hud/kira_f"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Первая бомба: Казнь (T): выпад-метка с тремя полностью ручными взрывами по нажатию D или T (без автоподрыва; 0,90 / 1,10 / 1,55 × ИНТ) — каждый взрыв физически отбрасывает цель в направлении курсора (280 / 350 / 460) прямо в мины, а на D и T горит яркая подсветка со счётчиком зарядов.",
                                "Hud/kira_t"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Реликвия «Фотография отца и Стрела» открывает комбо «Третья бомба: Bites the Dust» (G): тайное внедрение стенда в союзника или самого Киру с предотвращением смерти, откатом мира на 4 с назад при атаке врага и неотвратимым 4-секундным циферблатом взрывов судьбы.",
                                "Hud/item_kira_relic"),
                        }),
                    new PatchGroup(
                        "Ивент · Забег Пепсименов",
                        "ИВЕНТ",
                        "cat-event",
                        "Hud/event_pepsiman",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Каждый герой во время ивента получает +200 к скорости передвижения.",
                                "Hud/event_pepsiman"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Если по герою проходит 200 урона за 3 с, из его инвентаря на землю выпадает случайная банка Пепси или Колы (если банок нет — ничего не выпадает).",
                                "Hud/item_pepsi_can",
                                affectedItems: new[] { ItemId.PepsiCan, ItemId.ColaCan }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Дальность броска банок Пепси и Колы в Пепсимена снижена: 700 → 500; перезарядка броска банки увеличена до 2 с.",
                                "Hud/item_pepsi_can",
                                affectedItems: new[] { ItemId.PepsiCan, ItemId.ColaCan }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлена ошибка, из-за которой после «Забега Пепсименов» пропадали зоны захвата в следующих раундах.",
                                "Hud/event_pepsiman"),
                        }),
                    new PatchGroup(
                        "Кишибэ Рохан",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/rohan_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Heaven's Door (D): запись правил через верхнюю панель стала базовой (перенесена из таланта «Искусство во вред») — в первые 15 с раунда можно вешать правило на любого врага глобально сквозь туман войны, после 15 с — на видимых врагов в радиусе применения, а с «Искусством во благо» — на союзников и себя в радиусе в любое время.",
                                "Hud/rohan_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Heaven's Door (D): добавлен щадящий радиус выбора цели 150 вокруг курсора — если подходящий герой находится в пределах 150 от курсора, правило применяется к нему вместо открытия книги.",
                                "Hud/rohan_d"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Белый талант «Острое перо»: вместо +20% урона E и R теперь усиливает масштабирование от интеллекта — +0,6 × ИНТ к «Вырвать страницу» (E), +0,2 × ИНТ к листам «Пачки бумаги» (+0,6 × ИНТ при закидывании, +0,44 × ИНТ ко «Взрыву рукописи») и +0,4 × ИНТ к «Предохранителю» (R).",
                                "Hud/rohan_e"),
                        },
                        affectedLoadouts: new[] { Loadouts.Rohan }),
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
                                "Базовое здоровье снижено с 2200 до 2000.",
                                "Hud/lei_heng_portrait"),
                        },
                        affectedLoadouts: new[] { Loadouts.LeiHeng }),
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
                                "Шквал Чёрного Жнеца (R · «Приговор Контрактора»): число кинжалов в кольце вокруг цели/Хэя теперь равно текущему максимуму зарядов кинжалов (4 базово, 6 с «Сетью клинков») вместо фиксированных 6.",
                                "Hud/hei_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Ночь Чёрного Жнеца (G): вместо бесконечных зарядов W комбо даёт +1 макс. заряд W и сокращает время восстановления заряда W вдвое (15 → 7,5 с).",
                                "Hud/hei_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),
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
                        "Тоно Сики",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/tohno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Истинный Тоно (G) — «Смертельный выпад»: теперь можно применять по цели с любым здоровьем — наносит 10 × ЛОВ чистого урона и взрывает весь накопленный запас отложенного урона, а при эффективном здоровье ниже 35% мгновенно казнит цель.",
                                "Hud/true_tohno_combo"),
                        },
                        affectedLoadouts: new[] { Loadouts.TohnoShiki }),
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
