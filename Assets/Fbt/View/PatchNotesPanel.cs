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
                "0.6.25",
                "2026-12-25",
                "Зимний вариант Фуюки, ивент 16-го раунда «Триумвират 3 в 1», новый Мастер Тёмная Сакура, трофей «Нанацуёру», Поместье Тоно и баланс Тоно Сики",
                new[]
                {
                    new PatchGroup(
                        "Карта Фуюки · Зима",
                        "КАРТА",
                        "cat-system",
                        "Hud/minimap_arena_winter",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен зимний праздничный вариант карты Фуюки («Фуюки · Зима»): заснеженные парки, крыши и искрящийся снег с сугробами вдоль бордюров, частично замёрзшая река со льдинами, рождественские ёлки с подарками и звёздами на фонтанах, у Церкви и на набережной (включая 3D-сцену лобби), гирлянды и иллюминация алого моста, набережной, витрин конбини, торговой арки Мияма и деревьев, новогодние кадомацу, симэнава и фонари тётин у храма Рюдо и дома Эмии, снеговики, 4 зимних пресета освещения, мягкий снегопад и зимняя миникарта. Выбирается на карточке карты в главном меню, хостом в лобби и в меню F10.",
                                "Hud/minimap_arena_winter"),
                        }),
                    new PatchGroup(
                        "Рёги Шики (Полигон)",
                        "СЛУГА",
                        "cat-hero",
                        null,
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен прототип нового героя — Рёги Шики (доступна только в полигоне, с моделью и анимациями): пассивка «Клинки на земле» (D, ножи лежат 6 с, подбор наносит круговой удар и сбрасывает перезарядку W), рикошетный бросок Q (рикошетит от стен, объектов карты и ножей на земле; оставляет нож только после рикошета), рывок к ножу или врагу W, отскок с броском E (оставляет нож только при попадании), подброс ножа над собой T (падает прямо на Рёги) и серия R (3 выпада, 4-й удар с подбросом и отскоком в воздухе с последующим броском ножа).",
                                null,
                                loadoutTag: Loadouts.RyougiShiki),
                        },
                        affectedLoadouts: new[] { Loadouts.RyougiShiki }),
                    new PatchGroup(
                        "Тёмная Сакура",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/dark_sakura_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен новый Мастер — Тёмная Сакура (5 Командных Печатей, восстановление 1 печать / 90 с, полный набор общих печатей Q / W / E / D). Улучшена по умолчанию и пожирает все осколки Грааля своего игрока: дары Грааля недоступны (жёлтый талант 6-го раунда герою сохраняется), а каждый поглощённый осколок навсегда даёт +1 к макс. печатям и +1 печать.",
                                "Hud/dark_sakura_passive",
                                loadoutTag: Loadouts.DarkSakura),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Теневой Гигант (F, LVL 3, перезарядка 45 с): после короткого призыва (0,45 с) из тени поднимается колоссальный Гигант и через 1,25 с обрушивает кулак по площади радиусом 340 (урон 3,5 × макс. характеристика героя, оглушение 1,1 с и отбрасывание 320 от центра).",
                                "Hud/dark_sakura_f",
                                loadoutTag: Loadouts.DarkSakura),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Осквернение Грааля (R, применение 1,2 с, перезарядка 15 с / 150 с за союзника): при убийстве вражеского героя Тень захватывает его душу (сохраняется до следующего раунда) и позволяет призвать управляемую осквернённую версию этого героя. Также можно применить на тело павшего союзника (КД 150 с, вражеская душа не тратится) — осквернённым телом управляет сам игрок-союзник. Все способности кроме G доступны, уровни способностей и защит ограничены LVL 1 (кроме LVL 0 без столкновений), здоровье убывает по 7,5%/с.",
                                "Hud/dark_sakura_r",
                                loadoutTag: Loadouts.DarkSakura),
                        },
                        affectedLoadouts: new[] { Loadouts.DarkSakura }),
                    new PatchGroup(
                        "Поместье Тоно и Дуэль",
                        "ИВЕНТЫ",
                        "cat-system",
                        "Hud/item_nanatsuyoru",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Голосование за пропуск ивента: в окне брифинга перед стартом любого ивента (Дуэль 1×1, Триумвират 3 в 1, Забег Пепсименов и Поместье Тоно) появилась кнопка «Пропустить ивент» — выбор можно менять, пока пауза активна. При строгом большинстве голосов (>50%: 2/2 в 1×1, 3/4 в 2×2, 4/6 в 3×3) ивент отменяется и раунд сразу становится обычным раундом Фуюки (при пропуске Поместья Тоно накопленный шанс Сацудзинки разыгрывается мгновенно).",
                                "Hud/cmd_seal_3"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Шанс превращения в Сацудзинки (3-й рут Тоно Сики): убран бонус +5% за убийства в Поместье Тоно, базовый шанс повышен с 10% до 20%.",
                                "Hud/tohno_d",
                                loadoutTag: Loadouts.TohnoShiki),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Ивент 16-го раунда «Триумвират 3 в 1» (запускается в матчах от 3×3; в 1×1 и 2×2 идёт классическая дуэль): от команды на пещерную арену выходит один выбранный на печати Слуга, а управление делится между тремя игроками через панель выбора ролей в комнате ожидания (незанятые — случайно) — Голова нажимает способности героя (Q/W/E/D/F/R/T) в точку командного прицела Рук, Руки водят общий курсор, прожимают предметы (1–6) и единственного собственного Мастера героя (все навыки открыты), а Ноги отвечают за перемещение (ПКМ) и автоатаки (А-клик). Без Лавки Свина и мастеров союзников; G-комбо закрыто; победа даёт +1 очко команде и +1 жёлтый талант сразу всем троим пилотам.",
                                "Hud/cmd_seal_1"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Награда «Нанацуёру» за победу в Поместье Тоно: последний выживший получает непередаваемый нож — при применении на здание Фуюки он рассекает его скрытой щелью на 5 с для прохода и рывков (перезарядка 15 с; нельзя передать, продать или выбросить). У «Нанацуёру» и Сацудзинки в Мистических глазах общий пул разрезов: оба видят и могут проходить сквозь разрезы друг друга.",
                                "Hud/item_nanatsuyoru",
                                affectedItems: new[] { ItemId.Nanatsuyoru }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Обзор в Поместье Тоно (ФФА): ограничение личного обзора постепенно ослабевает со временем (+8 к обзору в секунду, с 600 вплоть до полных 1800), а павшие участники ФФА теперь видят всё поместье без тумана войны и могут наблюдать за боями.",
                                "Hud/tohno_eyes"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Дуэль (раунд 8 / 16): если в команде есть Сацудзинки (чей собственный Мастер погиб), дуэлянт команды теперь также сохраняет доступ к собственному Мастеру как заменяющему — аналогично 3-му руту шизофреника.",
                                "Hud/tohno_d",
                                loadoutTag: Loadouts.TohnoShiki),
                        },
                        affectedLoadouts: new[] { Loadouts.TohnoShiki }),
                    new PatchGroup(
                        "Тоно Сики",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/tohno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Сёмчхо · Пхальхвагён (W в стойке Тоно): базовый боевой уровень ударов и фронтального блока повышен с LVL 1 до LVL 2.",
                                "Hud/tohno_w",
                                loadoutTag: Loadouts.TohnoShiki),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Шизофрения (3-й рут) · пассивный рост очков Нанаи: базовая перезарядка снижена с 60 до 35 с.",
                                "Hud/tohno_d",
                                loadoutTag: Loadouts.TohnoShiki),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Шизофрения (3-й рут) · QTE фантома Нанаи: тайминг стал строже — окно реакции сокращено с 1,25 до 0,95 с (для двойного выпада — с 1,60 до 1,25 с), а окно прощения неверной клавиши уменьшено с 0,50 до 0,35 с.",
                                "Hud/nanaya_d",
                                loadoutTag: Loadouts.TohnoShiki),
                        },
                        affectedLoadouts: new[] { Loadouts.TohnoShiki }),
                    new PatchGroup(
                        "Предметы",
                        "ПРЕДМЕТЫ",
                        "cat-item",
                        "Hud/item_vanish_step",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Шаг в тень и Оберег Теней (синтез Широ): перезарядка увеличена на 15 с (Шаг в тень: 30 → 45 с; Оберег Теней: 25 → 40 с).",
                                "Hud/item_vanish_step",
                                affectedItems: new[] { ItemId.VanishStep, ItemId.MegaShadowGuard }),
                        }),
                    new PatchGroup(
                        "Интерфейс и коммуникация",
                        "ИНТЕРФЕЙС",
                        "cat-system",
                        "Hud/cmd_seal_4",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Игровой текстовый чат: Enter — командный чат, Shift+Enter — общий чат, Tab — переключение канала (также /all и /team). Работает в матче, на полигоне, на экране пьедестала и в комнате лобби/драфта; вне ввода сообщения плавно исчезают и не мешают кликам по арене.",
                                "Hud/cmd_seal_4"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Оповещения по Alt+ЛКМ (как в Dota/MOBA): клик с зажатым Alt по способностям, комбо, умениям и печатям Мастера, предметам (включая тайник), товарам в лавке, золоту, полоскам здоровья и ресурсов, эффектам, карточкам героев сверху, таймеру раунда и талантам отправляет их статус в командный чат (с защитой тумана войны).",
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
