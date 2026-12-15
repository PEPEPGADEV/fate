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
                "0.6.7",
                "2026-12-15",
                "Событие «Дуэль 1×1», R Лен «Шар сна → Снежная буря», баланс Бруно, Рикардо, Хэя, Зеницу, Рин и 3D-автоматы Фуюки",
                new[]
                {
                    new PatchGroup(
                        "Бруно Буччарати",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/bruno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Базовое сопротивление магии: у Бруно увеличено с 0% до 10%, у Стенда Sticky Fingers снижено с 40% до 30%.",
                                "Hud/bruno_barrier"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Zipper Glide (W): пинок по Q во время рывка теперь дополнительно оглушает врагов при попадании на 0,2 с (вместе с подбрасыванием и обездвиживанием на 0,95 с).",
                                "Hud/bruno_w"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Zipper Split (E): проскок теперь проходит сквозь стены и юнитов, дальность увеличена с 360 до 600 (с талантом «Чистый разрез» — с 450 до 690), урон прохода сквозь врага повышен с 0,75 до 1 × ЛОВ, а задержка между взрывами разрывов «Расстегнуть!» (E2) увеличена с 0,1 до 0,2 с.",
                                "Hud/bruno_e"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Ari Rush (R) и Arrivederci (T на 3 зарядах): во время подготовки и активной серии Бруно и Стенд Sticky Fingers теперь получают круговой пробиваемый щит 360° уровня LVL 1 — он блокирует атаки LVL 1, но пробивается и прерывается атаками LVL 2 и выше.",
                                "Hud/bruno_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Zipper Slam (T): перезарядка базового применения сокращена с 7 до 3 с (перезарядка «Arrivederci» на 3 зарядах осталась 14 с).",
                                "Hud/bruno_t"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Красный талант «Old opezdal memories» (F): вместо свободного выхода через временный разлом в радиусе 1000 теперь позволяет открывать новые порталы F прямо изнутри портала в пределах дальности установки (500) от связанных порталов (с видимой врагам подготовкой 0,46 с: базовая 0,26 с + 0,2 с, и расходом заряда F). Сохраняет 2 заряда входа, +1 с укрытия (до 4 с) и защиту начатого входа от прерывания оглушением и отбрасыванием.",
                                "Hud/bruno_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),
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
                                "Книга мести (D) и базовый урон: множители урона всех способностей Рикардо (Q, W, E, F, R, T, G и удары о стену) снижены примерно на 10%, при этом способности Рикардо теперь базово наносят +10% урона по врагам с Меткой мести (+30% с талантом «Vengeance»).",
                                "Hud/ricardo_vendetta"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Брутальный натиск (W): рывок переведён на общую механику рывков — теперь он замедляется эффектами снижения скорости рывков и замедления времени атаки, прерывается обездвиживанием и стандартно разрешает столкновения рывков, парирование и барьеры.",
                                "Hud/ricardo_w"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Красный талант «The Middle» (Tatoos Overload): длительность истощения после перегрузки увеличена с 5 до 25 с, а штраф ко всем характеристикам ослаблен с −30 до −20.",
                                "Hud/ricardo_tattoo"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Жёлтый талант «Strict Rules»: нарушителей за одно правило теперь может быть сколько угодно, но каждое нарушение сокращает оставшуюся длительность правила на 2 с; дальность переноса через A к нарушителю увеличена с 700 до 1000; враг при нарушении мгновенно оглушается на 0,5 с (союзник не оглушается). Добавлены 2 новых правила: «Папу не трожь» (не наносить Рикардо более 500 урона за время действия правила, индивидуально для каждого) и «Терпи» (не применять способности контратаки).",
                                "Hud/ricardo_strict_face"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
                    new PatchGroup(
                        "Хэй",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/hei_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Реворк Красного таланта 1 на R («Приговор Контрактора»): направленное во врага R со шкалой из 5 молний над головой (видна только Хэю: <50% HP, нет союзника в радиусе 800, враг не видел Хэя при нажатии, ночь, R уже применялось к цели в этом раунде). 0 — только финальный удар; 1 — +7 ударов; 2 — 7 ударов становятся чистыми и бьют в один момент с финалом; 3 — круг из 6 кинжалов вокруг врага; 4 — без ограничения по дальности и уход в тень врага до 5 с (выход серией по повторному R или по таймеру); 5 — в тени до 10 с, при выходе электризует объекты в радиусе 750 и притягивает все наэлектрилизованные в радиусе 1500. Дальность в цель: 450 + 50 за молнию (4+ — глобально); перезарядка: 20 с + 3.5 с за молнию; после R на 15 с вешается метка подсветки и срез личного обзора врага на Хэя (−9% за молнию). Без цели: перезарядка снижена до 23 с, подготовка 0.8 с с невосприимчивостью к оглушению, +30% скорости и круг кинжалов. В полёте W работает только направленно в цель.",
                                "Hud/hei_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный талант 2 («ГРОЗА ЧЛЕНОВ»): трос W теперь можно цеплять не только за союзников, но и напрямую за врагов.",
                                "Hud/hei_w"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Реворк Жёлтого таланта 3 («Залп клинков»): перенесён воздушный залп W + F (отдельная перезарядка 30 с) и добавлена отдельная воздушная способность W + T «Громовой спуск» (перезарядка 30 с): Хэй замахивается заряженной электричеством рукой и обрушивается на землю (урон 5.5 × ЛОВ и оглушение в радиусе 320), после чего расходится электрическая волна радиусом 2000, которая 3 раза бьёт током врагов на пути, постепенно электризует проводящие объекты, а ночью отключает городское освещение на 12 с.",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Жёлтый талант 2 («Притворная смерть»): кинжалы (A + ЛКМ) и наземная F «Стальная паутина» проходят сквозь здания и стены, а кинжалы дополнительно дают обзор в радиусе 380.",
                                "Hud/hei_d_active"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Жёлтый талант 4 («Сеть клинков»): восстановление заряда кинжала ускорено (5.5 → 3 с).",
                                "Hud/hei_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Базовые улучшения Хэя: «Теневой рывок» (E) теперь можно применять в полёте W; ночью Хэй получает пассивный бонус +200 к радиусу обзора (ночные раунды и «Ночь Чёрного Жнеца»).",
                                "Hud/hei_e"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Базовая ловкость снижена (68 → 63); R «Шквал Чёрного Жнеца»: урон снижен на 20% (удары 0.55 → 0.44 × ЛОВ, финал 1.23 → 0.98 × ЛОВ), убраны все оглушения (с финала шквала и притягиваемых объектов).",
                                "Hud/hei_r"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Разряды наэлектрилизованных объектов вместо оглушения замедляют на 99% (0.45 с); перезарядка G «Ночь Чёрного Жнеца» (500 с) теперь начинается после завершения раунда с блэкаутом.",
                                "Hud/hei_g",
                                affectedItems: new[] { ItemId.HeiRelic }),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Q «Стальной трос»: если на линии троса находится враг, трос теперь пролетает мимо своего кинжала и цепляет врага; бонусный урон Q2 за удар врага о стену увеличен в 3 раза (0.55 → 1.65 × ЛОВ).",
                                "Hud/hei_q"),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),
                    new PatchGroup(
                        "Зеницу Агацума",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/zenitsu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "G «Громовое комбо»: перезарядка увеличена (400 → 1000 с); убрано оглушение с молний арены (0.1 → 0 с); взрывы меток D больше не продлевают время полёта комбо (возвращают заряд в обычный запас D).",
                                "Hud/zenitsu_g",
                                affectedItems: new[] { ItemId.ZenitsuRelic }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Убраны оглушения в полёте E и R, а также на рывке E и всех этапах T; короткое оглушение (0.35 с) оставлено только на финальном ударе приземления полного E и на втором рывке R. Ближняя серия T теперь сильно замедляет цель (−70% на 0.6 с с каждого удара/прохода).",
                                "Hud/zenitsu_e"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "D «Громовое добивание»: замедление от взрыва метки снижено (80% → 50% на 1 с).",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Скорость рывков Q, W, E, R и финального рывка T снижена до диапазона 700–2100 (ранее до 3800; «Божественная скорость» F сохраняет 1000–10000).",
                                "Hud/zenitsu_q"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),
                    new PatchGroup(
                        "Предметы",
                        "МАГАЗИН",
                        "cat-item",
                        "Hud/item_doom_shroom",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Взрывной гриб: стоимость увеличена (5000 → 7500), взрыв теперь наносит урон и оглушает также союзников (включая мега-синтезы со свинкой и блинком).",
                                "Hud/item_doom_shroom",
                                affectedItems: new[] { ItemId.DoomShroom, ItemId.MegaPigShroom, ItemId.MegaBlinkShroom }),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                $"Чёрный рынок: если в раунде не выпал ни один фиолетовый или красный лот, шанс этого тира растёт в следующем раунде (+{BlackMarketState.PurpleMissBonusPerRound}% на фиолетовый от базы 25%, +{BlackMarketState.RedMissBonusPerRound}% на красный от базы 10%, до 100%) и сбрасывается после выпадения.",
                                "Hud/item_dante_clock",
                                affectedItems: new[] { ItemId.Strashilka, ItemId.FatePig, ItemId.DanteClock, ItemId.BlackMarketGuard, ItemId.BlinkDagger, ItemId.Contract, ItemId.Squash }),
                        }),
                    new PatchGroup(
                        "Тосака Рин",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/rin_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "F «Поле Тосаки»: дальность применения снижена на 25% (900 → 675), радиус поля снижен на 15% (425 → 360).",
                                "Hud/rin_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Rin }),
                    new PatchGroup(
                        "Лен",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/len_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "R «Шар сна» (открывается с Улучшением Мастера, 0 печатей, КД 120 с): доступно только пока Лен находится в форме кошки; выходит из кошки на её месте, готовится 0.7 с и выпускает сквозь стены и врагов неблокируемый снаряд (дальность 1700, скорость 1950), накладывающий на 3 с −75% обзора по герою Лен (игнорирует общий обзор союзников и вардов) и метку сна Zzz (3 с, раскрывает цель в тумане и невидимости).",
                                "Hud/len_r"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Повторная R «Снежная буря» (дальность 1000 от героя, отдельный КД 360 с): выбирает вражеского героя с меткой сна и переносит вашего героя вместе с ним в изолированную заснеженную бурю на 20 с (возврат выживших по таймеру или при гибели одного из героев), сбрасывая перезарядку F Лен при входе на арену. Буря замедляет врага на 35% и режет ему личный обзор до 400 (без обзора союзников, вардов, базы и зоны).",
                                "Hud/len_r2"),
                        },
                        affectedLoadouts: new[] { Loadouts.Len }),
                    new PatchGroup(
                        "Событие 8-го и 16-го раундов: Дуэль",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/len_passive",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "На 8-м и 16-м раундах запускается событие «Дуэль»: обе команды переносятся в просторные пещерные комнаты ожидания с базовой лавкой, прямым Чёрным рынком на фазу выбора для игроков с Мастером Кирицугу (без ставок, без Контракта, Стража реакции и красного пула) и 30 с таймером выбора (до старта боя способности, предметы и Мастера отключены). Кто встал на печать входа — выходит на бой (иначе выбирается случайный Слуга команды)."),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Лавка свина-торговца «БОЛЬШИЕ ВЫИГРЫШИ» в комнате ожидания продаёт 7 усилений/предметов и принимает ставки ×2 на победителя дуэли: «Мотивация коня» (10 000 з., +15 статов на 60 с), «Конь-дизреспект» (10 000 з., −15 статов врагу на 60 с), «Специально обученный ассасин» (5 000 з., −100 скорости и вижен на врага на 30 с, нельзя развеять, перекуп +25% без возврата и +3 с при ≤5 с), «Билет врыва» (7 500 з., телепорт союзника на 3 с без права кастовать G-комбо, 15 с КД союзникам), «Кабачковый дождь» (20 000 з., 1/ком., одноразовый предмет: 15 с падающих с неба кабачков с тряской камеры без урона союзникам), «Кабачковая братва» (20 000 з., 1/ком., авто-бафф: в начале боя вокруг круга захвата появляются 8 союзных кабачков на 30 с) и «Помидоры с трибуны» (500 з., 1 раз на игрока, 10 шт. — чисто визуальный бросок с трибуны без урона и клэшей)."),
                            new PatchChange(
                                PatchChangeKind.New,
                                "После телепортации на просторную пещерную арену проходит 5 с предстартовая задержка с 3D-барьером, появлением коней и ударом ассасина со спины. В бою 1×1 дуэлянт может использовать своё G-комбо (включая G Хэя), центральный круг захвата открывается через 10 с; победитель получает очко команде и +1 жёлтый талант лично себе."),
                            new PatchChange(
                                PatchChangeKind.New,
                                "У собственного Мастера дуэлянта заблокированы обычные печати Q/W/E/D, но разрешены его особые умения F/R (не вешают КД союзным Мастерам; повторная R «Снежная буря» Лен и Меч Зельретча Рин в дуэли отключены). Союзные Мастера из комнаты ожидания перенаправляют все печати и умения на дуэлянта: Q/W/E/D бесплатны и доступны по 1 разу за бой, а любое применение союзным Мастером вешает 1 с перезарядку на остальных союзных Мастеров."),
                            new PatchChange(
                                PatchChangeKind.New,
                                "На старте ивентового раунда автоматически открывается иллюстрированный брифинг и ставится общая пауза до подтверждения прочтения всеми подключёнными игроками. Слева сверху добавлена «Энциклопедия ивентов», а в меню F10 — отдельная вкладка «ИВЕНТЫ» для тестирования ивентовых раундов."),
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
