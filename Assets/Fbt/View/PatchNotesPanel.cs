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
                "0.6.19",
                "2026-12-22",
                "Новый Слуга Йошикаге Кира (переведён из полигона в матчи), 14 талантов, синематик Bites the Dust, баланс базового арсенала и настройка Alt+каста",
                new[]
                {
                    new PatchGroup(
                        "Йошикаге Кира",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/kira_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Йошикаге Кира переведён из полигона в основной пул слуг и доступен в матчах, драфте и Кодексе: герой интеллекта со стендом Killer Queen (1950 здоровья, 10% маг. сопротивления), строит геометрию боя на монетах-минах (W, 3 заряда по 6 с), воздушных пузырях Stray Cat (E, LVL 1), точечном минировании объектов карты (клик Q по машине или объекту ведёт стенда до его края без пролёта мимо) и выпадах стенда с контактными зарядами «Первой бомбы» на ходу (Q, 7,5 с, каст 0,14 с).",
                                "Hud/kira_portrait"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Детонатор (D): ручной векторный подрыв монет, пузырей (1,25 × ИНТ, радиус 220, шаг мин 225, серия до +45%), заминированных объектов (1,65 × ИНТ) и контактных зарядов (1,15 × ИНТ); взрывы D не оглушают, а во время полёта накладывают обездвиживание (запрещают ходьбу и останавливают рывки, как у Хэя). Заминированный объект, запущенный другим героем, остаётся на бомбе и взрывается при попадании во врага или по D. Alt+D на себя рядом со своей миной делает «Взрывной прыжок» (перезарядка 5,5 с; невзведённая монета даёт только прыжок без урона врагам).",
                                "Hud/kira_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Вторая бомба: Sheer Heart Attack (F) — выбираемая бронированная бомба (400 здоровья, 55% маг. защиты) с прыжком по дуге и фиксированной зоной подрыва (отбивается от 35 урона, сбивается в воздухе на спину от 90 урона, замедляет левую руку Киры на 28% при разрушении; отзывается и блокируется на время Bites the Dust), а также «Шквал Killer Queen» (R, перезарядка 20 с, каст 0,16 с, 10 × 0,13 + 1,20 × ИНТ, +1 заряд контакта).",
                                "Hud/kira_f"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Первая бомба: Казнь (T, перезарядка 28 с, каст 0,16 с, дальность подрыва 1350): выпад-метка с тремя ручными взрывами по D или T (0,90 / 1,15 / 1,50 × ИНТ; оглушения 0,48 с при захвате и 0,28 / 0,30 / 0,65 с на взрывах; снимается сильным развеиванием) и отбрасыванием цели в сторону курсора (280 / 350 / 460).",
                                "Hud/kira_t"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Реликвия «Фотография отца и Стрела» открывает комбо «Третья бомба: Bites the Dust» (G, перезарядка 500 с, 1× за раунд без возврата при промахе): тайно внедряет стенд в союзного героя или самого Киру на 8 с (с 3D-синематиком и сменой облика на Косаку Кавадзири); при гибели носителя весь бой откатывается к моменту каста (петля 5,5–8 с), убийца взрывается на 50% макс. здоровья чистым уроном + 2 с оглушения, а соучастники (≥ 5% макс. здоровья носителя) — на 30% + 1,2 с (стенд и Sheer Heart Attack отключены до взрыва).",
                                "Hud/item_kira_relic",
                                affectedItems: new[] { ItemId.KiraRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Древо талантов Killer Queen (14 узлов): 8 белых талантов, 4 жёлтых («Отрубленная рука» на Z, «Вакуум Stray Cat», «Шоу детонатора», «Математика Stray Cat» с воздушным щитом Alt+E LVL 2 на отдельной перезарядке 15 с) и 2 красных — «Слабостей не существует» (ручное управление SHA на 3 с + возврат по Alt+F) и «Убийца уже коснулся этого» (цепные каскады мин, бомба на союзника, чистый урон 3-стака и казнь < 15% здоровья).",
                                "Hud/kira_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kira }),
                    new PatchGroup(
                        "Управление и интерфейс",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/kira_d",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "В настройках управления добавлен настраиваемый модификатор самоприменения (по умолчанию Alt) для альтернативного применения способностей на себя (Alt+D, Alt+E, Alt+F и др.).",
                                "Hud/kira_d"),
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
