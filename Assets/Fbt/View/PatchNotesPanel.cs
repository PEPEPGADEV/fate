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
            "0.6.29",
            "2026-12-31",
            "Овертайм зоны захвата, правки ивента «Прорыв Пепсимена», Валенсины, Хассана и Киры",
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
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Компенсация задержки сети для ритм-серий: на удалённых клиентах повторные удары цепочек (Q, W, D, F, R, G) сокращают собственный замах на долю задержки (не более чем наполовину и с сохранением минимум 0,08 с телеграфа), чтобы сократить паузы между ударами без ускорения темпа относительно хоста; у «Disposal» (G1–G3) длительность оглушения между ударами мягко продлевается до +0,12 с при высокой задержке.",
                            "Hud/valencina_d"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Шкала ритма и «Предвидение» (E): на удалённых клиентах нажатие мгновенно фиксирует иглу и вспышку золотой зоны на экране до ответа сервера, синхронизация кадра нажатия выровнена между ударами, а запоздавшее одиночное «Предвидение» (если вражеский удар уже попал после кадра нажатия игрока) больше не списывает штраф −3 к Глазу при истечении окна.",
                            "Hud/valencina_e"),
                    },
                    affectedLoadouts: new[] { Loadouts.Valencina }),
                new PatchGroup(
                    "Йошикаге Кира",
                    "СЛУГА",
                    "cat-hero",
                    "Hud/kira_portrait",
                    isPortrait: true,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Sheer Heart Attack не имеет слабостей! (Красный 1): максимальный бонус радиуса взрыва от шкалы жара снижен с +130 до +100 (итоговый максимум 440 вместо 470).",
                            "Hud/kira_f"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Вторая бомба: Sheer Heart Attack (F) и «Предохранитель» Рохана (R): Safety Lock на Кире больше не мешает выпускать и отзывать SHA (включая Alt+F), а при ручном приказе F проверяет зону взрыва от самой SHA; Safety Lock, наложенный Роханом напрямую на SHA, теперь честно запрещает ей преследовать и взрывать защищённую цель.",
                            "Hud/kira_f"),
                        new PatchChange(
                            PatchChangeKind.Buff,
                            "Третья бомба: Bites the Dust (G): длительность окна гибели носителя увеличена с 8 до 10 с (петля судьбы 5,5–10 с), а чистый урон предрешённого взрыва соучастников (≥ 5% макс. здоровья носителя) повышен с 30% до 50% от максимального здоровья — как у убийцы.",
                            "Hud/kira_g"),
                    },
                    affectedLoadouts: new[] { Loadouts.Kira }),
                new PatchGroup(
                    "Хассан Проклятой Руки",
                    "СЛУГА",
                    "cat-hero",
                    "Hud/hassan_portrait",
                    isPortrait: true,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Базовое здоровье снижено с 1650 до 1500.",
                            "Hud/hassan_portrait",
                            isPortrait: true),
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Полёт с ветром (W): дальность прыжка и отскока от стены снижена с 1000 до 800; бонус дальности белого таланта «Акробат ветра» снижен с +140 до +100 (итого 900).",
                            "Hud/hassan_w"),
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Бросок кинжала (Q): повторные попадания одного веера (E-Q, W-Q, D-Q и ловушки F с талантом «Паутина Аламута») теперь наносят 40% прямого урона и накладывают 25% яда без дополнительных стаков (первый нож по-прежнему даёт 100% урона, 100% яда и +1 стак).",
                            "Hud/hassan_q"),
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Перестройка тела (E / E2): снижен урон срыва бинтов (0.85 → 0.65 × ЛОВ), вспарывание яда когтями (20% → 14%), урон «Рваного шва» (1.55 → 1.20 × ЛОВ) и его вспарывание яда (38% → 28%; бонус «Живых швов» +7% → +5%, вспарывание срыва «Голода Шайтана» 20% → 12%).",
                            "Hud/hassan_e"),
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Забания (R): собственный чистый урон взрыва сердца снижен примерно на 20% — 2.40 → 1.90 × ЛОВ и 16% → 13% от макс. здоровья цели (бонус «Сосуда Шайтана» +3% → +2%; детонация 100% накопленного яда сохранена).",
                            "Hud/hassan_r"),
                        new PatchChange(
                            PatchChangeKind.Nerf,
                            "Боевые уровни кинжалов Q: базовый бросок Q и круговой веер из плаща D снижены до LVL 0; веер со стены (W-Q) и выстрелы ловушек (F) остались LVL 1, ближний веер в стойке (E-Q) — LVL 2.",
                            "Hud/hassan_q"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Анимация: бросок Q больше не обрывает доигрывание анимации автоатаки Хассана.",
                            "Hud/hassan_q"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "«Забания: Обманчивая иллюзия» (G): вместо пост-оглушения 0.35 с выжившая цель после окончания комбо получает 0.5 с неуязвимости, а всё время финальной сцены (и фазы подмены) и ещё 3 с после комбо не активирует эффекты объектов и ловушек на земле (Страшилка, Кабачок, Апостол Хитогами, ловушки с ножами и подобные).",
                            "Hud/hassan_g"),
                    },
                    affectedLoadouts: new[] { Loadouts.Hassan }),
                new PatchGroup(
                    "Раунды и зона захвата",
                    "СИСТЕМА",
                    "cat-system",
                    "Hud/cmd_seal_1",
                    isPortrait: false,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Овертайм: базовое окно возврата в зону захвата увеличено с 1.5 до 3.5 с, а после 20 с овертайма плавно сужается до 1.75 с к 40 с (чтобы исключить затягивание касаниями края).",
                            "Hud/cmd_seal_1"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Овертайм: добавлен 3-секундный буфер перед 0:00 — если отстающую или оспаривающую команду выбили из зоны в последние секунды основного времени, овертайм всё равно запускается с остатком времени на возврат.",
                            "Hud/cmd_seal_1"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Интерфейс овертайма: при выходе из зоны под баннером «ОВЕРТАЙМ» отображается убывающая шкала фитиля, а сам контур зоны захвата на карте начинает пульсировать оранжево-красным.",
                            "Hud/cmd_seal_1"),
                    }),
                new PatchGroup(
                    "Ивент · Прорыв Пепсимена",
                    "ИВЕНТ",
                    "cat-event",
                    "Hud/event_pepsiman",
                    isPortrait: false,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Исправлена ошибка, из-за которой во время ивента «Прорыв Пепсимена» полное уничтожение команды не запускало отсчёт поражения и не завершало раунд.",
                            "Hud/event_pepsiman"),
                        new PatchChange(
                            PatchChangeKind.Adjust,
                            "Верхний баннер статуса Пепсимена сдвинут ниже полоски захвата зоны и системных баннеров раунда (фаза покупок, овертайм, отсчёт поражения), чтобы больше не перекрывать прогресс захвата.",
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
