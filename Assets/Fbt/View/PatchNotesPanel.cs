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
            "0.6.26",
            "2026-12-26",
            "Тёмная Сакура: 5 стадий, Пожирание трупа (R), облик Чёрной Тени и ивент «Призыв Ангра Майнью»; правки Триумвирата и баланс Окады Идзо",
            new[]
            {
                new PatchGroup(
                    "Окада Идзо",
                    "СЛУГА",
                    "cat-hero",
                    "Hud/okada_portrait",
                    isPortrait: true,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Урон всех способностей (кроме комбо G) снижен на 20%: Q «Сжатая земля» (2,00 → 1,60 × ЛОВ, включая фланговых клонов под D), W «Лунный финт» (веерный разрез 1,85 → 1,48 × ЛОВ; удары клона 1,50 → 1,20 × ЛОВ), E «Иайдо-стойка» (2,15 → 1,72 × ЛОВ), F «Клещи Хитокири» (2,55 → 2,04 × ЛОВ), T «Домен тишины» (разрезы 0,38 → 0,30 × ЛОВ; финал 2,65 → 2,12 × ЛОВ) и R «Симацукэн: Подражание» (Рывок 2,05 → 1,64; Волна 2,35 → 1,88; Теневой перенос 2,30 → 1,84; Прыжок-крест 2,40 → 1,92; Вихрь 1,05/1,75 → 0,84/1,40; Кровавая зарубка 1,20/1,75 → 0,96/1,40 × ЛОВ).",
                            "Hud/okada_q",
                            loadoutTag: Loadouts.Okada),
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Прямой и добавочный урон талантов также снижен на 20%: «Холодные ножны» (+0,35 → +0,28 × ЛОВ к авто-перехвату E), «Сжатый шаг · Ловушка» (круговой взмах Q 1,00 → 0,80 × ЛОВ) и «Колебание — поражение» (ответный взмах D 1,15 → 0,92 × ЛОВ; активный «Смертельный удар» на R 2,80 → 2,24 × ЛОВ и 8% → 6,4% от недостающего здоровья; подрыв метки способностями 1,60 → 1,28 × ЛОВ и 6% → 4,8%).",
                            "Hud/okada_d",
                            loadoutTag: Loadouts.Okada),
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Перезарядки и темп откатов: Q «Сжатая земля» (10,5 → 12,5 с), W «Лунный финт» (12,5 → 15,0 с), E «Иайдо-стойка» (13,5 → 16,0 с; возврат при отмене с «Холодными ножнами» 65% → 60%), D «Отвод клинка» (13,0 → 16,0 с при промахе и 4,5 → 6,0 с при успешном парировании), F «Клещи Хитокири» (16,0 → 22,0 с) и T «Домен тишины» (32,0 → 40,0 с). Сокращение перезарядок от «Сжатого шага» и «Нервов дуэлянта» уменьшено с 1,5 до 1,0 с; внутренний откат пассивного подсматривания «Взгляда гения» увеличен с 7,0 до 12,0 с; перезарядка обмена позициями с клоном в «Театре теней Тосы» увеличена с 2,25 до 3,5 с.",
                            "Hud/okada_f",
                            loadoutTag: Loadouts.Okada),
                    },
                    affectedLoadouts: new[] { Loadouts.Okada }),
                new PatchGroup(
                    "Тёмная Сакура и ивент «Призыв Ангра Майнью»",
                    "МАСТЕР И ИВЕНТ",
                    "cat-master",
                    "Hud/dark_sakura_portrait",
                    isPortrait: true,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.New,
                            "Общая 5-стадийная эволюция Тёмной Сакуры: базовые пороги за 1 Сакуру — 5 000 / 15 000 / 25 000 / 40 000 / 65 000 урона — умножаются на число Сакур в матче; в прогресс идут урон игроков на Сакуре и максимальное здоровье поглощённых тел. Каждая стадия навсегда даёт +1 к максимальным Командным Печатям; на стадиях 0–2 Мастер предстаёт в облике Чёрной Тени, на 2-й стадии открывает F («Теневой Гигант»), на 3-й стадии пробуждает истинный облик Тёмной Сакуры и меняет R с «Пожирания трупа» на «Осквернение Грааля», а на 4-й стадии снижает перезарядку «Осквернения Грааля» до 30 с (труп врага) и 75 с (труп союзника).",
                            "Hud/dark_sakura_passive",
                            loadoutTag: Loadouts.DarkSakura),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "R на стадиях 0–2 — «Пожирание трупа» (перезарядка 60 с): теневые щупальца притягивают тело любого павшего Слуги (союзника или врага), постепенно восстанавливают герою 50% максимального здоровья за 5 с, возвращают +1 ману Мастера и добавляют максимальное здоровье поглощённого тела в общий счётчик стадий. На 3-й стадии R сменяется на «Осквернение Грааля»: применяется напрямую по трупу любого павшего врага (перезарядка 60 с, на 4-й стадии — 30 с, без требования личного убийства) или союзника (перезарядка 150 с, на 4-й стадии — 75 с), поднимая осквернённого Слугу и одновременно засчитывая тело как поглощённое (лечение, +1 мана Мастера и прогресс стадий). Призванной копией павшего врага теперь могут управлять не только игрок на Сакуре, но и павшие союзники его команды. Убрано масштабирование «Осквернения Грааля» от осколков Грааля.",
                            "Hud/dark_sakura_r",
                            loadoutTag: Loadouts.DarkSakura),
                        new PatchChange(
                            PatchChangeKind.New,
                            "Ивент «Призыв Ангра Майнью» (отключён в обычных матчах и доступен в Полигоне во вкладке «Ивенты» меню F10): в центре Фуюки прорывается Великий Грааль под багровым затмением (Теневые Гиганты, лужи Чёрной Грязи, веера сфер проклятия и ударная волна во 2-й фазе). В начале боя щупальца Грааля притягивают и поглощают героев всех игроков с Мастером Тёмной Сакуры, усиливая босса за каждую поглощённую Сакуру (+25% к базовому здоровью и урону, −15% к перезарядкам атак, +2 сферы в залпе). Команда, убившая Ангра Майнью, получает +1 осколок Святого Грааля каждому игроку. В меню Полигона (F10) также добавлена кнопка мгновенного убийства выделенного персонажа или юнита.",
                            "Hud/event_angra_mainyu",
                            loadoutTag: Loadouts.DarkSakura),
                    },
                    affectedLoadouts: new[] { Loadouts.DarkSakura }),
                new PatchGroup(
                    "Эмия Кирицугу и Лен",
                    "МАСТЕРА",
                    "cat-master",
                    "Hud/kiritsugu_portrait",
                    isPortrait: true,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.Buff,
                            "Улучшенный «Выстрел Истока» (F): теперь также оглушает поражённую цель на 2 с.",
                            "Hud/kiritsugu_f",
                            loadoutTag: Loadouts.Kiritsugu),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Засада Кирицугу на вражеского Мастера (улучшенный F): выстрел в спину Лен теперь обходит её спасение «Последний сон» и сразу выводит Лен из строя.",
                            "Hud/len_f",
                            loadoutTag: Loadouts.Len),
                    },
                    affectedLoadouts: new[] { Loadouts.Kiritsugu, Loadouts.Len }),
                new PatchGroup(
                    "Ивенты и интерфейс",
                    "СИСТЕМА",
                    "cat-system",
                    "Hud/cmd_seal_1",
                    isPortrait: false,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.New,
                            "Триумвират 3 в 1 — боевые поломки и Книга починки: чем дольше идёт битва, тем выше шанс, что при получении урона героем выйдет из строя один из узлов команды (не чаще раза в 30 с) — у Рук повреждается орудие (прицел трясётся и едва поворачивается), у Ног ломается ходовая (инверсия, задержка и занос при движении), у Головы контузия (личный обзор резко сужается, а клавиши способностей случайно перемешиваются). На клавише G у Головы появляется «Книга починки» (клавиша G не перепутывается) для быстрого ремонта повреждённых узлов в 3 нажатия. На старт боя Триумвирата добавлена озвучка «В бой!».",
                            "Hud/cmd_seal_1"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Триумвират 3 в 1 (раунд 16, 3×3+): Руки теперь смотрят на бой независимо от Головы — прямо из снайперского прицела (вокруг линзы темнота, миникарта скрыта; мышь двигает прицел, колёсико меняет приближение, Пробел возвращает к герою, Alt временно освобождает курсор) и управляют Мастером. Нажатие предметов (1–6) передано Голове (всё летит в прицел Рук). Голова и Ноги видят прицел и область обзора Рук на арене, а их собственные курсоры скрыты (Ноги используют ПКМ / атаку A в точку прицела Рук).",
                            "Hud/cmd_seal_3"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Триумвират 3 в 1: изменена награда за победу — теперь +1 жёлтый талант получает только игрок героя, вышедшего на арену (а не все три пилота).",
                            "Hud/cmd_seal_1"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Интерфейс ивентов: исправлено сжатие и наложение текста на плашках выбора ролей Триумвирата, пересечение плашки роли с верхними баннерами (выбор / интро / бой / овертайм) и обрезка карточек в боковом списке Энциклопедии ивентов.",
                            "Hud/cmd_seal_1"),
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
