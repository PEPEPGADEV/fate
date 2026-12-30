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
            "0.6.28",
            "2026-12-30",
            "Новый Слуга Хассан Проклятой Руки; ивент «Прорыв Пепсимена»: урон самого Пепсимена не выбивает банки",
            new[]
            {
                new PatchGroup(
                    "Хассан Проклятой Руки",
                    "НОВЫЙ СЛУГА",
                    "cat-hero",
                    "Hud/hassan_portrait",
                    isPortrait: true,
                    new[]
                    {
                        new PatchChange(
                            PatchChangeKind.New,
                            "Добавлен 16-й игровой Слуга — Хассан Проклятой Руки (Старец Горы, базовое здоровье 1650) с тремя динамическими обликами (в плаще, со сброшенным плащом и с пробуждённой рукой Шайтана). Доступен в матчах, драфте, полигоне и Кодексе.",
                            "Hud/hassan_portrait",
                            isPortrait: true),
                        new PatchChange(
                            PatchChangeKind.New,
                            "Сокрытие присутствия · Плащ пустыни (D): пассивно — простояв у капитальной стены или здания (не пропов и деревьев) 1.5 с, Хассан уходит в оптический камуфляж с запасом 2 с (силуэт сливается с фоном, полоска здоровья и тень скрыты от врагов, +15% скорости); при ходьбе вдоль домов и стен камуфляж не спадает, запас тратится только вдали от стен, восстанавливается обратно у стен (1:1) и теряет 0.5 с за применение способности; получение более 50 прямого (не периодического) урона сбивает камуфляж на 3 с. Активно (18 с) — сбрасывает плащ на землю, делает рывок на 320, получает неуязвимость на 1 с и уходит в оптический камуфляж на 6 с (без плаща сопротивление магии равно 0). Повторное D в течение 1 с прячет Хассана в лежащем плаще под истинной невидимостью, оставляя бегущего клона в оптическом камуфляже (300 здоровья). В плаще или вернувшись к нему спустя 1 с, Q заменяется на круговой веер из 12 кинжалов (до 3 попаданий по цели), а дальность W увеличивается на +500; прицельное W прямо в лежащий на земле плащ переносит в него, бесплатно выпускает веер кинжалов Q (не тратя заряд Q) и сразу надевает плащ. Применение Q/W, начало движения из плаща или окончание 6 с возвращает плащ.",
                            "Hud/hassan_d"),
                        new PatchChange(
                            PatchChangeKind.New,
                            "Бросок кинжала (Q) и Полёт с ветром (W): метание отравленных кинжалов Дирка сквозь стены и здания (LVL 1, дальность 1250, 5 зарядов, пауза 0.5 с, восстановление 8 с) с небольшим магическим уроном и неразвеиваемыми стаками яда (смываются только лечением 1:1 или спадом вне боя через 4.5 с; +30% яда со спины и фланга, веер из 6 кинжалов с дугой по высоте на бросок со стены W, ближний веер LVL 2 из 3 кинжалов в стойке E); стремительный прыжок W на 2 заряда (дальность 1000, 1 с между зарядами, 15 с восстановление), перепрыгивающий малые объекты и всегда останавливающийся на стенах зданий с видимым таймером зацепа на 3 с (оглушение сбивает со стены; на стене доступны только веер Q, векторный отскок W с ударом кинжалом и стаком яда как от Q, предметы и приказы Мастера).",
                            "Hud/hassan_q"),
                        new PatchChange(
                            PatchChangeKind.New,
                            "Перестройка тела · Проклятый трансплантат (E, перезарядка 13.5 с): Хассан мгновенно срывает бинты с приживлённой руки Шайтана на 5 с (сбрасывая негативные эффекты передвижения и оставляя на земле плащ как от D), наносит круговой удар когтями (LVL 2, радиус 265) с ядом и отбрасыванием вблизи на 150 и переходит в агрессивный ближний бой (+18% к скорости, удары когтями на дальности 285 с темпом ×1.35 вспарывают 20% отравленного здоровья цели в чистый урон и исцеление 1:1, а Q заменяется на ближний веер LVL 2 из 3 кинжалов на дальность 620, до 2 попаданий по цели). Повторное применение «Рваный шов» обрушивает рубящий удар когтями перед собой (вспарывает 38% отравленного здоровья в чистый урон и исцеление, а при попадании по герою или активному Мастеру дополнительно исцеляет Хассана и возвращает 1 заряд Q), после чего Хассан совершает отскок назад на 250 и заматывает руку.",
                            "Hud/hassan_e"),
                        new PatchChange(
                            PatchChangeKind.New,
                            "Ловушка с ножами (F) и Песчаный вихрь (T): Хассан закрепляет на домах, деревьях и стенах (но не на полу) бессрочные ловушки с ножами (5 слотов, перезарядка установки 3 с, личная перезарядка слота 15 с после срабатывания или поломки, дальность 500, без установки рядом друг с другом). Ловушка видна 5 с, затем переходит в обычную невидимость, разрушается от любого урона и автоматически выстреливает кинжалом Q в отравленного врага на расстоянии до 500, исчезая после выстрела. Песчаный вихрь (T, дальность 750, радиус 650, длительность 9 с, перезарядка 24 с) поднимает большую тучу песка: внутри неё кинжалы Q Хассана невидимы для врагов, ловушки F не видны даже под истинным зрением, сам Хассан получает обычную невидимость вместо маскировки, а враги в туче замедляются на 20% по скорости бега и теряют 300 радиуса обзора.",
                            "Hud/hassan_f"),
                        new PatchChange(
                            PatchChangeKind.New,
                            "Благородный Фантазм «Забания: Обманчивое сердцебиение» (R): Хассан разматывает проклятую руку Шайтана с доводкой направления во время подготовки (0.5 с), оставляя на земле полностью функциональный плащ как от D, и вытягивает её вперёд сквозь стены и здания линейным снарядом (LVL 2, дальность 950). Само касание не наносит урона и не замедляет, но лепит эфирное сердце цели и через 1 с открывает повторное применение «Взорвать сердце» без ограничения по дальности (окно 6 с, сжатие 1.25 с, при сбитии контролем или отмене сердце теряется): наносит чистый урон (2.4 × ЛОВ + 16% от макс. здоровья цели + 100% отравленного здоровья) сквозь поздние щиты, оглушает на 0.35 с, накладывает тяжёлый «Разрыв сердца» на 4 с (−35% скорости, −25% исходящего урона, +20% получаемого урона, −75% исцеления, только сильное развеивание), исцеляет Хассана, а при добивании возвращает 1 заряд W и уводит в оптический камуфляж.",
                            "Hud/hassan_r"),
                        new PatchChange(
                            PatchChangeKind.New,
                            "Личная реликвия «Рука Шайтана» открывает трёхэтапное комбо «Забания: Обманчивая иллюзия» (G, перезарядка 350 с, 1× за раунд: беззвучная истинная невидимость на 5 с и +300 скорости → при касании врага перехват управления его телом на 5 с без G и с предметами только Свиных кирпичей, пока сам враг видит ложную иллюзию боя, которая за 2.5 с до финала под смех Хассана рушится и затягивает проваливающиеся объекты в чёрно-красные лужи жидкости; на время подмены одержимый сражается на стороне команды Хассана — команда Хассана не может его бить, а союзники жертвы могут отбиваться → появление Хассана за спиной с кинематографичным пробитием сердца чистым уроном 6.8 × ЛОВ, либо 9.8 × ЛОВ в бою 1 на 1, + 100% яда; в 1 на 1 захват зоны на время подмены и финала приостанавливается, а овертайм продлевается) и древо из 14 талантов («Тень на карнизе», «Паутина Аламута», «Плащ-обманка», «Голод Шайтана» и взаимоисключающие красные пути «Я ОБМАЗАЛ НОЖИ ГОВНОМ» с замедлением до 36% на стаках яда, сепсисом против лечения и рикошетами Q против «Сосуда Шайтана» с E LVL 3, бронёй и «Проклятой кровью» в стойке против ближних врывов и пробивающей Забанией LVL 3).",
                            "Hud/item_hassan_relic",
                            affectedItems: new[] { ItemId.HassanRelic }),
                    },
                    affectedLoadouts: new[] { Loadouts.Hassan }),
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
                            "Урон от самого Пепсимена больше не накапливает порог выбивания и не выбивает банки Пепси и Колы из инвентаря героев.",
                            "Hud/item_pepsi_can",
                            affectedItems: new[] { ItemId.PepsiCan, ItemId.ColaCan }),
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
