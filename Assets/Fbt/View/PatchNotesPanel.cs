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
                "0.6.14",
                "2026-12-18",
                "Правка «Пылающей Шуры» Икки, снятие запрета на телепортацию у Хэя и Бруно, ослабление F Широ и «Пива», «Большой Боб» и полный ассортимент Чёрного рынка Кирицугу в Дуэли",
                new[]
                {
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
                                "Жёлтый талант 1 («Инстинкт и выпад» · T): убран досрочный выпуск по повторному нажатию или отпусканию T — удар наносится только по завершении полной подготовки или по реакции на врага.",
                                "Hud/ikki_t"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный талант 1 («Пылающая Шура»): когда тик выжигания должен убить Икки, Шура завершается вместо смерти и оставляет 1 HP.",
                                "Hud/ikki_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),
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
                                "W («Я вижу неотсосанные члены?!»): сбитие полёта и оглушение от вражеского урона теперь срабатывает только при получении урона ≥ 25.",
                                "Hud/hei_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Q («Стальной трос»): привязь больше не запрещает телепортацию и применение W-печати Мастера (телепортация Мастера развеивает трос и освобождает цель).",
                                "Hud/hei_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "R («Шквал Чёрного Жнеца» · красный талант 1 «Приговор Контрактора»): подготовка направленного R во врага (0–3 молнии) теперь разрывается, если цель отошла дальше дальности применения + 350 (800 / 850 / 900 / 950; на 4–5 молниях по-прежнему без ограничения по карте).",
                                "Hud/hei_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Наэлектрилизованные проводящие объекты (D / Q / W / E / R / W+T / G): радиус поражения током уменьшен с +155 до +100 от радиуса объекта.",
                                "Hud/hei_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),
                    new PatchGroup(
                        "Бруно Буччеллати",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/bruno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Q («Zipper Arm»), R («Ari Rush»), T («Zipper Slam» / «Arrivederci») и жёлтый талант 4 («ZIPPER MINE») больше не запрещают применение W-печати Мастера. Запрет телепортации сохранён только у захвата через портал (F → E).",
                                "Hud/bruno_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Захватывающие G-комбо врагов (Лэй Хэн, Ли Шувэнь, Веспа, Рикардо и зеркальный Бруно) теперь проходят сквозь Sticky Fingers, не стопорясь и не тратя попадание на Стенд (активный дэш Стенда по-прежнему клэшится).",
                                "Hud/bruno_d"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "R («Ari Rush»): серия ударов ускорена на 35% (1.5 → 1.1 с, замах финишера 0.24 → 0.18 с, подбрасывание/обездвиживание 1.05 → 0.95 с; урон без изменений).",
                                "Hud/bruno_r"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "T2 («Arrivederci»): ускорены погружение (0.42 → 0.28 с), серия ударов снизу (3.0 → 1.5 с), замах финишера (0.38 → 0.28 с), отбрасывание (0.42 → 0.34 с) и оглушение после финишера (0.55 → 0.35 с; урон без изменений).",
                                "Hud/bruno_arrivederci"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "G («МЫ ТОЖЕ ОДНИ ПРИДЁМ»): ускорены все стадии комбо (серия Стенда 1.4 → 0.9 с, полёт 0.72 → 0.46 с, выход и избиение бандой 6.6 → 3.88 с, оглушение после финишера 0.55 → 0.4 с; суммарный урон без изменений).",
                                "Hud/bruno_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),
                    new PatchGroup(
                        "Широ Эмия",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/shiro_portrait",
                        isPortrait: true,
                        new[]
                        {
                            /* Временно отключено (ShiroEvolution.RoutesEnabled = false); сохранено на будущее.
                            new PatchChange(
                                PatchChangeKind.New,
                                "Этап 4 — выбор рута (Fate / UBW / Heaven's Feel): Fate даёт защитные баффы с регеном ценой −12% исх. урона и +10% КД, а также переключение ПКМ по F между «Калибурн» (волна урона + хил на 5+Апгрейде) и «Авалон» (сильное развеивание ослаблений, щит 360° LVL 3→4, −60→80% урона, хил и контр-волна при блоке); UBW усиливает шквал клинков, КДР (−10%) и скидку Проекции (−10%) ценой +10% вход. урона; Heaven's Feel даёт буст статов/урона/скорости ценой −20% МР, +18% вход. урона и −25% лечения, плюс ПКМ по F между «Девять Жизней» (рывок + 8+1 ударов) и «Кинжал Azoth» (точечный удар с сильным развеиванием).",
                                "Hud/shiro_passive_complete"),
                            */
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "F («Проецируемое оружие»): длительность орбиты мечей на себя и союзников снижена с 25 до 12 с.",
                                "Hud/shiro_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Проекция предметов (R): «Контракт (НЕ СВО)» больше нельзя воссоздавать Проекцией Широ.",
                                "Hud/item_contract",
                                affectedItems: new[] { ItemId.Contract }),
                        },
                        affectedLoadouts: new[] { Loadouts.Shiro }),
                    new PatchGroup(
                        "Эмия Кирицугу",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/kiritsugu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Прямой Чёрный рынок в событии «Дуэль»: открыт весь фиолетовый и красный тиры без исключений (добавлены «Контракт», «Страж реакции», «Страшилка» и «Большой Боб»).",
                                "Hud/kiritsugu_passive",
                                affectedItems: new[] { ItemId.Strashilka, ItemId.BigBob, ItemId.Contract, ItemId.BlackMarketGuard }),
                        },
                        affectedLoadouts: new[] { Loadouts.Kiritsugu }),
                    new PatchGroup(
                        "Событие «Дуэль»",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/len_passive",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Применение комбо G заблокировано на всё время события «Дуэль» для всех героев (и дуэлянтов, и союзников во время врыва)."),
                        }),
                    new PatchGroup(
                        "Предметы и Чёрный рынок",
                        "ПРЕДМЕТЫ",
                        "cat-items",
                        "Hud/item_craft_beer",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "«Пиво»: мгновенное восстановление уникального ресурса героя снижено со 100% до 25% (округление вверх для целых зарядов: +2 патрона Билли и Лэй Хэну, +3 заряда Рикардо).",
                                "Hud/item_craft_beer",
                                affectedItems: new[] { ItemId.CraftBeer }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "«Большой Боб» добавлен в красный тир Чёрного рынка (10 000 з.): сбрасывается с неба в выбранную точку и до конца раунда преследует прыжками ближайшего врага (видит невидимых, без LVL, не бьёт союзников).",
                                "Hud/duel_big_bob",
                                affectedItems: new[] { ItemId.BigBob }),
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
