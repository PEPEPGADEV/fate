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
                "Баланс Тоно Сики (новая T, очки форм и обзор глаз), Киры Ёсикагэ, Рикардо, Валенсины, Лен и ивентов",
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
                                PatchChangeKind.Adjust,
                                "Баланс очков Тоно/Нанаи: авто-эволюция в ведущую форму перенесена с 6-го на 10-й раунд (после 9 раундов); убийство вражеского героя даёт +10 очков Нанаи (было +5); смерть Тоно больше не снимает очки Нанаи; включённые Мистические глаза (F) дают не более +25 очков Тоно за весь матч; очки за способности Тоно и Нанаи начисляются только при попадании по вражескому герою (1 раз за применение — промахи в воздух и отмена каста с Мастером Лен больше не дают очков). При равенстве на 10-м раунде эволюция уходит в Чистого Нанаю; при эволюции в Чистого Нанаю накопленная потеря обзора Мистических глаз полностью сбрасывается.",
                                "Hud/tohno_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Истинный Тоно — новая способность T («Рассечение линий смерти»): рывок LVL 3 (680, защита от умений по площади в замахе и проходах); при попадании проносится сквозь цель 6 сквозными синими разрезами (6 × 0,35 × ЛОВ маг.), затем сгруппировывается над алой паутиной Линий Смерти и завершает серию решающим алым крестом (2,20 × ЛОВ маг.), мгновенно взрывающим 65% накопленного отложенного урона цели, и подбрасывает её назад с оглушением 0,65 с.",
                                "Hud/true_tohno_t"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Базовые параметры и стойка Тоно (W, E): базовое сопротивление магии увеличено с 20% до 25%; каждый удар серии W («Сёмчхо · Пхальхвагён») теперь оглушает уже в базовой форме (0,22 с за удар, 0,45 с на финальном ударе); перезарядка W снижена с 12 с до 10 с, E — с 13 с до 10 с.",
                                "Hud/tohno_w"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Отложенный урон Линий смерти (Истинный Тоно): больше не ограничивает потолок лечения — цель может полностью восполнить здоровье, но накопленный отложенный урон остаётся на ней до раскрытия или угасания.",
                                "Hud/true_tohno_combo"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Мистические глаза (F) и слоты Истинного Тоно: у Истинного Тоно «Разлом Смерти» перенесён на D, а Мистические глаза возвращены на F; базовая перезарядка глаз после снятия снижена с 60 с до 5 с; базовые глаза (до эволюции) дают +25% исходящего урона; срез снарядов: до LVL 1 у базового Тоно и до LVL 2 у Истинного Тоно; сужение обзора: −20/с в базе и −12/с у Истинного Тоно; восстановление обзора между раундами убрано по умолчанию (0) и работает только после эволюции (+75 за раунд у Истинного Тоно; при эволюции в Чистого Нанаю накопленная потеря обзора глаз полностью сбрасывается).",
                                "Hud/tohno_eyes"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Наная — перераспределение урона R и баланс продолжений Q2/E2: перезарядка R снижена с 30 с до 20 с, урон снижен на 35% (нож 1,00 → 0,65 × ЛОВ, добивание 3,60 → 2,35 × ЛОВ и 25% → 16% недостающего здоровья) и распределён по основным умениям Нанаи — Q (1,50 → 2,05 × ЛОВ), W (2,60 → 3,20 × ЛОВ), E (1,10 + 8 × 0,28 → 1,35 + 8 × 0,34 × ЛОВ) и F «Сэнса» (отскок 1,50 → 1,70, финал 2,45 → 2,80 × ЛОВ); урон продолжений Q2 (3,00 → 2,40 × ЛОВ: 0,60 + 0,80 + 1,00) и E2 (3,20 → 2,50 × ЛОВ: 0,80 + 0,80 + 0,90) снижен, а Q2 теперь открывается только при попадании ножом W по врагу (пустой отскок больше не открывает Q2).",
                                "Hud/nanaya_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Наная F → W («Сэнса · Запуск цепи»): финальный выпад теперь оглушает поражённых врагов на 1 с.",
                                "Hud/nanaya_f_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Истинный Тоно (D) — «Разлом Смерти»: перелёт по дуге теперь проходит сквозь стены и здания.",
                                "Hud/tohno_f2"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Тоно R («Семнадцать разрезов»): перезарядка снижена с 30 с до 25 с; урон каждого разреза увеличен с 0,26 до 0,30 × ЛОВ (17 × 0,30 = 5,10 × ЛОВ); убран боевой уровень LVL (не блокируется щитами и не вступает в столкновения рывков); все 17 разрезов теперь привязываются напрямую к поражённому врагу и ближайшим врагам в радиусе 300 при контакте, следуя за ними даже при рывке или блинке.",
                                "Hud/tohno_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Наная W («Островной владыка · Суволь»): в форме «Чистый Наная» отскок назад и сквозной проход проходят сквозь здания (в базовой форме сквозь здания проходит только нож); продолжение Q2 открывается только при попадании ножом по врагу.",
                                "Hud/nanaya_w"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Наная G («Кёкся · Наная»): перезарядка снижена с 260 с до 240 с; бонусный чистый урон от недостающего здоровья Нанаи снижен со 100% до 50%.",
                                "Hud/pure_nanaya_combo"),
                        },
                        affectedLoadouts: new[] { Loadouts.TohnoShiki }),
                    new PatchGroup(
                        "Кира Ёсикагэ",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/kira_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Детонатор (D): урон подрывов повышен на ~30% — заряд контакта 1,15 → 1,50 × ИНТ, монета W 1,25 → 1,65 × ИНТ, объект карты Q 1,65 → 2,15 × ИНТ; радиус взрыва увеличен на +50 (мина 220 → 270, объект 275 → 325), отбрасывание снижено на −50 (380 → 330).",
                                "Hud/kira_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Первая бомба: Касание (Q): перезарядка снижена с 7,5 с до 6,0 с; исправлена ошибка, из-за которой стоящие рядом объекты карты могли не минироваться (убрано ограничение шага мин для объектов, улучшен выбор ближайшего объекта по краю и зацепу вдоль выпада).",
                                "Hud/kira_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Монета в 100 иен (W): время восстановления заряда увеличено с 6,0 с до 7,0 с.",
                                "Hud/kira_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Stray Cat: Воздушная бомба (E): урон взрыва пузыря повышен на +20% (1,25 → 1,50 × ИНТ; контрвзрыв воздушного щита Alt+E — 1,10 → 1,32 × ИНТ).",
                                "Hud/kira_e"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Вторая бомба: Sheer Heart Attack (F): длительность оглушения от взрыва снижена с 0,50 с до 0,30 с.",
                                "Hud/kira_f"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Шквал Killer Queen (R): суммарный урон повышен на +10% (удары шквала 0,13 → 0,14 × ИНТ, взрывной финал 1,20 → 1,35 × ИНТ).",
                                "Hud/kira_r"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Первая бомба: Казнь (T): исправлена ошибка, из-за которой заряды взрывов не снимались обычным развеиванием командных печатей (W и E).",
                                "Hud/kira_t"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Талант «Killer Queen уже прикоснулся к этому…» (чистый урон 3 зарядов и добивание): Q теперь накладывает до 3 зарядов контакта (как и R, длительность 7,0 → 8,5 с), так что любая комбинация из 3 касаний даёт 3 заряда; чистый урон всех 3 каскадных взрывов и добивания корректно учитывается как чистый (с правильным контекстом способности); клик D по цели с зарядами контакта имеет приоритет над соседней миной под ногами; добивание ниже 15% здоровья теперь надёжно срабатывает сквозь снижение входящего урона.",
                                "Hud/kira_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kira }),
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
                                "Небесное взыскание (R): перезарядка увеличена на +5 с (25 → 30 с); полёт и падение теперь немедленно прекращаются без удара по площади, если схваченная цель исчезла или ушла далеко (например, печатью W).",
                                "Hud/ricardo_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
                    new PatchGroup(
                        "Валенсина",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/valencina_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Глаз предвидения (D): убрано пассивное авто-уклонение от способностей LVL 0 и смягчение (вскользь) от способностей LVL 1 — уклонение теперь работает только по активному нажатию E («Предвидение»).",
                                "Hud/valencina_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Valencina }),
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
                                "Снежная буря (R → R): захват зоны отключается на время бури, если в снежную арену забран последний оставшийся живой враг (союзники Лен не могут захватывать зону без сопротивления). Исправлен перенос выжившего героя на исходную точку вместо базы при окончании раунда во время бури; «Снежная буря» также отключена на время ивента «Забег Пепсименов».",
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
                    new PatchGroup(
                        "Ивент «Забег Пепсименов» (12 раунд)",
                        "ИВЕНТ",
                        "cat-system",
                        "Hud/event_pepsiman",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Автоматический запуск ивента на 12-м раунде отключён — 12-й раунд проходит как обычный (ручной запуск для проверки сохранён в меню F10 → «Ивенты»).",
                                "Hud/event_pepsiman"),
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
