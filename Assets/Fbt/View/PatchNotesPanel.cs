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
                "0.6.22",
                "2026-12-24",
                "Новый Слуга Окада Идзо и баланс Билли Кида, Ёсикагэ Киры, Рикардо и Мастера Лен",
                new[]
                {
                    new PatchGroup(
                        "Окада Идзо",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/okada_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "На полигон добавлен Окада Идзо (пока только песочница/полигон) — стремительный ассасин ловкости (1950 здоровья, 72 Ловкости, 25% маг. сопротивления, 365 скорости передвижения) со всеми эффектами и озвучкой, перенесёнными из fate/balance.",
                                "Hud/okada_portrait"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Убийца людей · Отвод клинка (D): активируется мгновенно, фиксирует Окаду в стойке парирования LVL 2 на 0,6 с (останавливает рывки, отражает снаряды обратно, сбивает таргетные касты и ближние серии/каналы стаггером 0,35 с) и выдаёт «Убийцу людей» на 4,5 с. Перезарядка — 3 с при успешном парировании (сброс КД R, кража приёма в R и продление баффа) или 10 с при промахе.",
                                "Hud/okada_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Приёмы Симацукэн: «Сжатая земля» (Q, LVL 1 — перенос за точку и обратный пролёт к старту; при попадании глубоко прорезает врага на 360 ед., +2 клона под D), «Лунный финт» (W, LVL 1 — веерный разрез и отскок с клоном в иайдо-стойке на 2,6 с, копящим урон до +75% для рут-ловушки/рекаста), «Иайдо-стойка» (E, LVL 2 — та же иайдо-стойка и кольцо 280, как у клона W: урон копится до +75% за время зарядки, авто-перехват со станом или мгновенный выпад) и «Клещи Хитокири» (F, LVL 2 — 2 фантома / 3 треугольником под D стягивают врагов и оглушают).",
                                "Hud/okada_w"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Симацукэн: Подражание (R, КД 1 с) — гибридное воровство приёмов через парирование D на 25 с: переводит отбитый скил врага в одну из 6 разных техник (Рывок, Снаряд-волна, Таргетный блинк за спину, Прыжок-крест по области через стены, 360° Вихрь клинков на ходу с очищением или Кровавая зарубка с рекаст-взрывом), показывая иконку и метку украденного скила прямо на слоте R. Без украденного приёма слот R недоступен.",
                                "Hud/okada_r"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "«Домен тишины» (T, LVL 2, радиус 380): очерчивает компактный 3D-купол чистых разрезов, пока Окада скрыт в невидимости (+70 скорости, −45% входящего урона); если Окада остаётся в радиусе и не получает оглушение, он выныривает за спиной ближайшего врага с сильным очищением и чистым финальным взрывом. Оглушение или выход из зоны мгновенно обрывают домен без финала.",
                                "Hud/okada_f"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Личная реликвия «Катана Хитокири» открывает комбо «Симацукэн: Затишье» (G, LVL 3, 1× за раунд): 3 с истинной невидимости (не раскрывается обзором), затем до 10 с охоты с автоматическим перехватом ближайшего вражеского героя в радиусе 550 (прерывает вражеское комбо), 4 чистых разреза, неразвеиваемое оглушение 1,3 с и кровавый финал.",
                                "Hud/item_okada_relic",
                                affectedItems: new[] { ItemId.OkadaRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Древо талантов (14 узлов на скрещённых катанах и алой луне): 8 белых узлов, 4 жёлтых с сохранением всех четырёх атрибутов из fate/balance («Фехтование стремительное, как сокол», «Небо того дня», «Контрактор», «Мечта наёмника») и 2 взаимоисключимых красных — «Бесконечный гений меча» и «Хитокири Тосы».",
                                "Hud/okada_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Okada }),
                    new PatchGroup(
                        "Ёсикагэ Кира",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/kira_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Монета в 100 иен (W) / Детонатор (D): подрыв монеты начинает отбрасывать врагов и накладывать обездвиживание в полёте только после того, как монета пролежит на земле не менее 4 с (независимо от талантов и способов подрыва). Урон, «Тепловая метка» и «Взрывной прыжок» Киры работают как раньше.",
                                "Hud/kira_w"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kira }),
                    new PatchGroup(
                        "Билли Кид",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/billy_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "«Глазами стрелка» (выстрел ЛКМ / Q): боевой уровень жёстко закреплён на LVL 0 и больше не повышается никакими бонусами уровня (баф Иллии F, усиления союзников, отбивание и т.д.).",
                                "Hud/billy_trickshot"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "«Глазами стрелка» (выстрел ЛКМ / Q): урон снижен на 30% (множитель от базового Q: 0,60× → 0,42×).",
                                "Hud/billy_trickshot"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "«Глазами стрелка» (распрыжка): предел скорости передвижения снижен на 50 с револьвером (500 → 450) и на 100 с ножом (750 → 650).",
                                "Hud/billy_bullets_to_spare"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),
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
                                "Tatoos Overload (D · красный талант «The Middle»): перезарядка увеличена с 28 до 50 с.",
                                "Hud/ricardo_tattoo"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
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
                                "Подмена Лен (F → F): добавлено ограничение максимальной дальности возврата к кошке — 2000 от героя (ранее без ограничения).",
                                "Hud/len_f2"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Подготовка Лен (пассивно): больше не скрывает вражеские телеграфы и предупреждения способностей героя (зона D Икки, конусы R/T Билли, лучи маршрута F Дзэницу, конусы обзора); подавление самораскрытия в тумане войны и локализация глобальных звуков сохранены.",
                                "Hud/len_passive"),
                        },
                        affectedLoadouts: new[] { Loadouts.Len }),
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
