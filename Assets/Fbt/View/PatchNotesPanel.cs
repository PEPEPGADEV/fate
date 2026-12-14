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
                "0.6.4",
                "2026-12-14",
                "Реворк F Рин («Поле Тосаки»), реворк Хэя (дорожка кинжалов для F/T, электризация объектов кинжалами, воздушный уход в тень и Красный R), баланс Рикардо и аудит прерываний, нерф Мастера Широ, синий тир «Пива», Чёрный рынок для «Кабачка» и КД Часов Данте 180 с",
                new[]
                {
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
                                "Q «Стальной трос» теперь проходит сквозь стены и препятствия, перезарядка снижена (12 → 10 с), а трос больше не срывается при приземлении из W (включая быстрое падение SS) и не замораживает таймер во время обычного полёта W. Жёлтый талант 1 «Теневой двойник» (E) дополнительно усиливает Q: 2 заряда, +25% урона Q и рывка Q2 и +1 с длительности троса (3.0 → 4.0 с).",
                                "Hud/hei_q"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "W «Я вижу неотсосанные члены?!» при клике автоматически выбирает самую высокую точку опоры в месте наведения; урон падения SS увеличен в 3 раза (1.15 → 3.45 × ЛОВ), а урон Красного таланта 2 «ГРОЗА ЧЛЕНОВ» удвоен (0.47/0.98 → 0.94/1.96 × ЛОВ).",
                                "Hud/hei_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Электрические кинжалы (в полёте, при втыкании и через провода) теперь электризуют металлические и электрические объекты карты на 5 с (разряды в радиусе +155 на 0.55 × ЛОВ и 0.2 с оглушения). F «Стальная паутина» (летит чистым кинжалом без хвостового троса) и T «Прикосновение Контрактора» подбирают все воткнутые клинки на пути, с каждым обновляя оставшуюся дальность и длительность до полной (скинутые в одну точку не складываются, но дорожка кинжалов тянет F и T по цепочке; бонус урона +25% срабатывает один раз за применение).",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "R «Шквал Чёрного Жнеца» мгновенно восполняет все заряды кинжалов. Красный талант 1 «Тень Контрактора»: любая версия R (по площади, направленная и выход из тени) раскидывает круг из 6 электрических кинжалов; применение в полёте W всегда растворяет Хэя в тени прямо в воздухе (длительность такой тени ограничена 5 с); в тени вокруг цели заряжается видимое союзникам поле до радиуса 2000 (при старте ударов выхода все металлические и электрические объекты карты в заряженном радиусе электризуются и летят во врага), а 5 ударов выхода накапливают урон и обрушивают его одним финальным разрядом.",
                                "Hud/hei_r"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Жёлтый талант 2 «Притворная смерть» (D) теперь можно нажимать в оглушении (включая падение после сбитого W); в G «Ночь Чёрного Жнеца» радиус личного обзора врагов повышен (650 → 900), а активная ночь больше не сбивается другими комбо и телепортами Мастера. Переработан и скомбинирован звук всех способностей Хэя, убраны посторонние голосовые реплики.",
                                "Hud/hei_d_active",
                                affectedItems: new[] { ItemId.HeiRelic }),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),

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
                                "Урон T «MY HAIR COUPONS» снижен на 20% (4.60 → 3.68 × Силы, бонус по Метке 1.60 → 1.28 × Силы), а круговой щит подготовки снижен до LVL 1 (LVL 2 при 10 зарядах Мести; стойкость к оглушению действует, пока щит цел). Множители урона комбо G снижены примерно на 25% (5.2 / 6.4 × Силы в эпицентре, 3.4 по площади, 2.4 / 1.4 на броске и стене).",
                                "Hud/ricardo_t",
                                affectedItems: new[] { ItemId.RicardoRelic }),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Длительность Метки D снижена (25 → 10 с; постоянная метка таланта «The Middle» не затронута). Убрано оглушение на открытом пространстве у финального пинка Q и второго удара E — оба оглушают и наносят бонусный урон только при ударе о стену (0.75 / 0.85 с).",
                                "Hud/ricardo_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "F «СТОЙКА СРЕДНЕГО» больше не сбрасывает перезарядку по отмеченному врагу, а бесплатная контратака F и «The Family» (10 зарядов) срабатывает только от прямого урона выше 100; бесплатная контратака T на 10 зарядах бьёт на месте без телепортации и не захватывает дальних атакующих вне радиуса 460. Проведён аудит прерываний F/W/E/R: обычная R больше не сбивает активные комбо, F/W/R уважают комбо, стойкость к оглушению, Страж реакции и паритет LVL, а обычные E и R корректно прерываются оглушением.",
                                "Hud/ricardo_f"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Баннер «Strict Rules» при нарушении правила теперь показывает портрет и имя нарушителя; исправлено перекрытие нижней панели 9 Слуг в главном меню.",
                                "Hud/ricardo_strict_face"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),

                    new PatchGroup(
                        "Тосака Рин",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/rin_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "F переработана в «Поле Тосаки» (подготовка 0.45 с, перезарядка 28 с, дальность 900, радиус 425): возводит кристальный барьер на 3.5 с, запрещает телепортацию и замедляет врагов внутри на −15%, не давая выйти пешком; вражеские рывки до LVL 2 через границу (наружу и внутрь) останавливаются взрывом самоцвета (2.5 × ИНТ, оглушение 0.7 с, отбрасывание 150). Улучшение Мастера усиливает барьер до LVL 3 и 4.5 с (−20% скорости, 3.5 × ИНТ), раскрывает невидимость внутри и гасит на границе вражеские снаряды до LVL 2, летящие снаружи.",
                                "Hud/rin_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Rin }),

                    new PatchGroup(
                        "Эмия Широ",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/shiro_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Синтез мега-предметов (перетаскивание, ПКМ в инвентаре или окно R · без траты печатей): Широ объединяет пары предметов — «Грибосвин Судьбы» (Свинья Судьбы + Взрывной гриб: на спине свиньи растёт гриб и оба взрываются вместе), «Кабачковая Страшилка» (Страшилка + Кабачок: из сундука выпрыгивает Кабачок и давит жертву перед Охотником), «Взрывной Блинк» (Блинк Даггер + Взрывной гриб: перенос до 700 с грибом на месте старта) и «Оберег Теней» (Оберег защиты + Шаг в тень: круговая защита LVL 1 на 4 с + уход в тень).",
                                "Hud/shiro_passive_complete",
                                affectedItems: new[] { ItemId.MegaPigShroom, ItemId.MegaStrashilkaSquash, ItemId.MegaBlinkShroom, ItemId.MegaShadowGuard }),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Боевой уровень всех проецируемых мечей (F — выстрел, орбита и самонаводящиеся мечи 7-го этапа) снижен (LVL 2 → LVL 1), перезарядка F увеличена (20 → 25 с), а восстановление мечей на орбите замедлено (3 → 5 с). Усиления этапов ослаблены: 3-й этап даёт +10% ко всем характеристикам (вместо +15%), 6-й этап — −10% перезарядки (вместо −15%).",
                                "Hud/shiro_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Проекция предметов Чёрного рынка открывается только с Улучшением Мастера; воссозданные активные предметы Чёрного рынка (включая Часы Данте) используются ровно 1 раз и ломаются со звуком; Проекция «Пива» запрещена.",
                                "Hud/item_dante_clock",
                                affectedItems: new[] { ItemId.CraftBeer, ItemId.DanteClock }),
                        },
                        affectedLoadouts: new[] { Loadouts.Shiro }),

                    new PatchGroup(
                        "Предметы и Чёрный рынок",
                        "ПРЕДМЕТЫ",
                        "cat-items",
                        "Hud/item_dante_clock",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "«Пиво» переведено в синий тир Чёрного рынка (базовая цена 2000 з., старт торгов 1500 з.) и запрещено в Проекции Мастера Широ.",
                                "Hud/item_craft_beer",
                                affectedItems: new[] { ItemId.CraftBeer }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "«Кабачок» перенесён из базовой лавки в эксклюзивы Чёрного рынка Кирицугу (фиолетовый тир, 5000 з.); добавлено чёткое командное отображение союзного (зелёный/синий) и вражеского (красный) Кабачка (кольцо, контур, радиус срабатывания и метка над головой).",
                                "Hud/item_squash",
                                affectedItems: new[] { ItemId.Squash }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "«Блинк Даггер» (Чёрный рынок Кирицугу): больше не пропадает при получении урона (остаётся одноразовым при применении); дальность переноса снижена (800 → 700).",
                                "Hud/item_blink_dagger",
                                affectedItems: new[] { ItemId.BlinkDagger }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Передача предметов союзнику: радиус 600 ед. теперь действует везде, включая Полигон (без лимита только когда оба героя физически на своей базе), а при перетаскивании предмета на земле отображается круг радиуса передачи."),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "«Часы Данте»: перезарядка увеличена вдвое (90 → 180 с).",
                                "Hud/item_dante_clock",
                                affectedItems: new[] { ItemId.DanteClock }),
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
