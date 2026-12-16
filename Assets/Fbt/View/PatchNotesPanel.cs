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
                "0.6.10",
                "2026-12-16",
                "Арена дуэли, фикс Биты, Рикардо (F), порталы Бруно и исправления ввода и способностей Мастеров",
                new[]
                {
                    new PatchGroup(
                        "Ивент «Дуэль» (8 и 16 раунд)",
                        "ИВЕНТ",
                        "cat-system",
                        "Hud/duel_squash_rain",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Новый авто-бафф в лавке Свина — «Большой Боб» (10 000 з., 1 на команду): срабатывает на старте боя и призывает гигантского кабачка, который не исчезает после удара и всю битву преследует прыжками даже невидимого врага (без урона союзникам).",
                                "Hud/duel_big_bob",
                                affectedItems: new[] { ItemId.DuelBigBob }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Кабачковый дождь: цена повышена с 10 000 до 15 000 з.; падающих кабачков стало в 2 раза больше (интервал 0.24 с → 0.12 с), и они больше не наслаиваются друг на друга.",
                                "Hud/duel_squash_rain",
                                affectedItems: new[] { ItemId.DuelSquashRain }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Кабачок (и все его варианты в дуэли и синтезе): убран боевой уровень (LVL) — удары кабачков игнорируют защиту по LVL.",
                                "Hud/item_squash",
                                affectedItems: new[] { ItemId.Squash, ItemId.MegaStrashilkaSquash }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "На арену дуэли добавлены 4 небольшие каменные колонны (для укрытия и полётов, например на W Хея) и интерактивные объекты: 4 деревянные скамьи, 4 кованых фонаря и ящики/урны рядом с колоннами."),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Специально обученный ассасин: перекуп и аукцион убраны — каждая команда может купить ассасина один раз за 5 000 з.; замедление ослаблено с −100 до −50 скорости.",
                                "Hud/duel_assassin_icon"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлена ошибка, из-за которой Стальная Бита (W/R) не мог создавать и видеть объекты на арене дуэли (пропы уносило в основную зону и скрывал рендер вне Фуюки).",
                                "Hud/metal_bat_w"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat, Loadouts.Hei }),
                    new PatchGroup(
                        "Хэй",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/hei_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Рывок троса (Q2): во время подтяжки и раскрутки врага теперь накладывается полноценное оглушение (с соблюдением защиты от стана и комбо).",
                                "Hud/hei_q2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Шквал Чёрного Жнеца (R) с талантом «Приговор Контрактора»: способность теперь строго направлена в цель (клик в пустую землю не срабатывает); применение R на себя запускает прежний шквал по площади вокруг Хэя.",
                                "Hud/hei_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),
                    new PatchGroup(
                        "Икки Куроганэ",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ikki_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Шура (F): базовая скорость передвижения снижена на −50 (650 → 600).",
                                "Hud/ikki_f"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Удар (Q): длительность оглушения увеличена на +0,1 с (0,625 → 0,725 с).",
                                "Hud/ikki_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Рывок (W) и Прыжок (E2): убрано оглушение при попадании (0,5 с и 1,3 с → 0 с).",
                                "Hud/ikki_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Книга · Рывок к цели (R → E): дальность применения и рывка снижена с 800 до 600 (макс. преследование 750; с белым талантом 6 — 700 / 875).",
                                "Hud/ikki_re"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),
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
                                "Небесное взыскание (R): убрано сокращение перезарядки при промахе (8 с), базовая перезарядка снижена с 30 до 25 с.",
                                "Hud/ricardo_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Талант Brush it Off: постоянное восстановление здоровья усилено с 0,5% до 0,75% макс. HP/с.",
                                "Hud/ricardo_e"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Стойка Среднего (F): длительность стойки снижена с 1,5 до 1 с.",
                                "Hud/ricardo_g"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Увеличено время подготовки способностей: W — с 0,08 до 0,10 с, E — с 0,06 до 0,10 с, R — с 0,08 до 0,20 с, G — с 0,10 до 0,20 с.",
                                "Hud/ricardo_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
                    new PatchGroup(
                        "Бруно Буччеллати",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/bruno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Open Zipper (F): исправлено визуальное проваливание наземных и пристенных порталов на набережных, заправке, бордюрах, склонах и возле узких препятствий Фуюки.",
                                "Hud/bruno_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Sticky Fingers (D): оглушённый Стенд при разрыве дистанции свыше 500 удерживается на месте не дольше 1,5 с, после чего отзывается и призывается перед Бруно.",
                                "Hud/bruno_barrier"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Независимость Бруно от Стенда: во время подготовки и действия Q, F и R Бруно сохраняет движение, взаимодействие со своими молниями/порталами на земле и применение E (не во время T); без Стенда доступны только E, Q/W во время скольжения по молнии W и обычный выход Q из портала F (после отзыва Стенда внутри портала снова доступны выходы W и E).",
                                "Hud/bruno_r"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Zipper Glide (W): после завершения поездки по молнии применение обычной Q блокируется на 0,2 с, чтобы исключить случайное нажатие Q вместо пинка WQ.",
                                "Hud/bruno_w"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),
                    new PatchGroup(
                        "Веспа",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/vespa_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Полоса Shin (心): порог зарядки повышен с 1000 до 1500.",
                                "Hud/vespa_shin"),
                        },
                        affectedLoadouts: new[] { Loadouts.Vespa }),
                    new PatchGroup(
                        "Билли Кид",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/billy_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Шесть выстрелов (G): скорость пули повышена в 1,5 раза (с 16 000 до 24 000).",
                                "Hud/billy_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),
                    new PatchGroup(
                        "Зеницу Агацума",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/zenitsu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Скорость рывков Q, W, E, R и T повышена с 700–2100 до 1000–3000 (пороговые скорости R и финального рывка T — с 1400–2100 до 2000–3000).",
                                "Hud/zenitsu_q"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Громовое комбо (G): перезарядка снижена с 1000 до 500 с; если за 1 с ни одна молния арены не попала в героя, следующая молния гарантированно бьёт в случайного доступного героя в зоне.",
                                "Hud/zenitsu_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),
                    new PatchGroup(
                        "Мастера и Командные Печати",
                        "МАСТЕРА",
                        "cat-master",
                        "Hud/cmd_seal_1",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлен ввод Мастеров: зажатые Shift/Ctrl/Alt больше не глушат переключение и клавиши способностей (если нет отдельной привязки с модификатором), быстрое переключение обратно на героя в том же кадре или при применении по отпусканию не срывает печать, а клик по мини-иконкам на карточке Мастера сразу применяет или наводит способность."),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлены отказы в бою: завершение Снежной бури Лен больше не блокирует подготовку Мастера до конца раунда, общие печати работают во время рывка кошки Лен, благословение Иллии (F) в очереди после Геракла (R) больше не теряется, дружеские баффы и Защита печати (D) накладываются на скрытого героя, а Отложенный возврат (Q) не тратит печать по оглушённому герою.",
                                "Hud/cmd_seal_2"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Иллия — Натиск Геракла (R): Геракл теперь проходит сквозь стены и здания во время рывка и протаскивания захваченной цели (останавливаясь только у внешней границы арены).",
                                "Hud/iliya_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Лен — Снежная буря (R → R): теперь несколько Мастеров Лен в одном матче могут запускать бури одновременно — каждая пара переносится в отдельный изолированный слот снежной арены (до 6 параллельных бурь); забрать героя, уже находящегося в чужой буре, нельзя.",
                                "Hud/len_r2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Широ (F/R) и Лен (F/R): при потере опциональной цели залп Широ переключается на бросок в точку, Проекция (R) поддерживает прямое переключение предмета, отмену по ПКМ и реликвию дуэлянта в дуэли; Подмена Лен проверяет запрет переноса, выбор цели для Снежной бури игнорирует непомеченных врагов перед целью, а в режиме от первого лица Мастера заработали Снежная буря, Шар сна и печати в кошке.",
                                "Hud/len_r2"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kiritsugu, Loadouts.Rin, Loadouts.Ilyasviel, Loadouts.Len, Loadouts.Shiro }),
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
