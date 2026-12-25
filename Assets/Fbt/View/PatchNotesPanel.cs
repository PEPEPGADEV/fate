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
                "Новый Слуга Окада Идзо, новый Мастер Тёмная Сакура, Зимний Фуюки, Триумвират 3 в 1, прорыв Пепсимена, голосование за пропуск ивентов, чат и баланс слуг",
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
                                "Окада Идзо переведён из полигона в основной пул слуг и доступен в матчах, драфте и Кодексе (1950 здоровья, 68 Ловкости, 345 скорости передвижения). Длительность «Убийцы людей» (D) работает как уникальный ресурс (масштабируется F Иллии, пополняется Крафтовым пивом на +2,5 с и откатывается Часами Данте).",
                                "Hud/okada_portrait",
                                isPortrait: true,
                                affectedItems: new[] { ItemId.OkadaRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Комбо G полностью переработано в «Симацукэн: Приговор Хитокири» — интерактивную дуэль на реакцию и блеф с постановкой Фантазма FGO и динамическим наклоном камеры: рывок LVL 3 (750) захватывает вражеского героя, усаживает Окаду напротив цели на 1,60–3,20 с с возможностью до 3 белых блефов (ПКМ / W / E). Фальстарт врага или победа Окады по алой вспышке запускают резкий подъём из приседа и полную чистую серию FGO (11,6 × ЛОВ, +15% за фальстарт и «Убийца людей»); равная реакция (≤ 65 мс) вызывает клэш (65% урона + 0,5 с оглушения); победа врага по реакции отбивает серию до 50% скользящего урона без оглушения, но Окада автоматически крадёт приём жертвы в R.",
                                "Hud/okada_g"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Базовый арсенал и баланс: Иайдо-стойка (E, 13,5 с, −25% урона) больше не оглушает — авто-перехват накладывает обездвиживание 0,85 с (ручной выпад — 0,70 с), а на полном заряде (2,4 с) без контроля Окада автоматически срывается вперёд. Парирование D длится 0,48 с (КД 13 с / 4,5 с при успехе; пассив за убийство рядом — 10 с): обычное парирование пропускает 50% урона удара, а идеальное (первые 0,1 с) блокирует 100%. Выровнены урон, радиусы и КД Q/W/E/F/R/T; заменены низкокачественные реплики.",
                                "Hud/okada_e"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Все 8 белых талантов переработаны под тактический стиль: «Кровь хитокири» (+5 Ловкости и +12 скорости передвижения, удваивается под «Убийцей людей» D), «Сжатый шаг» (+120 дальности Q и −1,5 с перезарядки W/E при попадании по герою), «Обманный блик» (клоны W стартуют с 30% заряда и живут на +0,8 с дольше; обмен с клоном даёт +25% скорости на 1,5 с), «Петля на горло» (+100 дальности F, схлопывание быстрее на 0,06 с и −10% сопротивления магии на 3,5 с), «Холодные ножны» (+100 дальности E, 65% возврата перезарядки при отмене стойки и +0,35 × ЛОВ к урону авто-перехвата), «Нервы дуэлянта» (+1,5 с активного D и −1,5 с перезарядки Q/W/E/F при успешном парировании без снижения перезарядки при промахе), «Зеркало клинка» (+10% урона и +15% дальности украденных приёмов R, каст R даёт/продлевает «Убийцу людей» на 2 с) и «Граница тишины» (+70 радиуса T и замедление 25% на 0,5 с от каждого разреза домена).",
                                "Hud/okada_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Жёлтые таланты полностью переработаны: «Взгляд гения» (пассивное подсматривание в отдельный запас R в радиусе 600 / 320 от клона W на 1-м уровне раз в 7 с — после парирования D подсмотренный приём сохраняется в запасе и падает в R после расхода отпарированного; кража через D всегда усилена и бьёт на +15% сильнее), «Сжатый шаг · Ловушка» (повторное Q обрывает рывок в текущей точке с круговым взмахом 250, рут 0,6 с на Q, прорез Q/E сквозь F мгновенно захлопывает Клещи и даёт «Убийцу людей» на 2,5 с), «Выдержка ножен» (+50% скорости заряда E/W, сохранение заряда после отмены E на 1,5 с для следующего Q/W/F/R до +25%, рассечение снарядов LVL ≤ 1 при ≥50% и LVL ≤ 2 + +15% маг. урона E при 100%) и «Небо того дня» (досрочное выныривание T через 0,45 с от 55% финишера, Нить крови +250 за край круга, продление «Убийцы людей» уроном по героям до 6 с и +25% скорости + раскрытие на 2000 при пассивном срабатывании D без сброса перезарядок и лечения).",
                                "Hud/okada_r"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Красный талант «Театр теней Тосы»: до 3 живых иайдо-клонов одновременно (6 с), W получает 2 заряда, Q оставляет клона в точке старта, E смещает Окаду на 160 вбок с двойником на исходном месте; нажатие W по клону под курсором (или в любую точку при 0 зарядах W, перезарядка 2,25 с, не тратит заряды W) меняет Окаду с ним местами; выпад E, выныривание T и ловушка-цепь синхронно запускают всех клонов с защитой от ваншота (45% на повторные удары за 0,5 с).",
                                "Hud/okada_w"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Красный талант «Колебание — поражение»: бесконечная цепочка парирований D (успешное парирование мгновенно сбрасывает перезарядку D в 0 с, без лечения), отмена собственных рывков и подготовки в D, сужение окна D на 0,08 с за каждое подряд парирование (от 0,48 с до 0,22 с), идеальное парирование (Perfect Parry — первые 0,1 с стойки блокируют 100% урона вместо 50%, отбивают атаки вплоть до 3-го уровня, повышают украденный приём R до 3-го уровня и дают +60% к набору Концентрации: 40/56/88% вместо 25/35/55%); накопление Концентрации врага от парирований и нанесённого урона (+4,5% за 100 урона, кап 20%), Микири-обездвиживание на рывки, ответный взмах вблизи (1,15 × ЛОВ), ускорение отражённых снарядов (+35%) и чистый «Смертельный удар» на R при сломе Концентрации (2,80 × ЛОВ + 8% от недостающего ХП) со сбросом перезарядки Q и W.",
                                "Hud/okada_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Okada }),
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
                        "Валенсина",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/valencina_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Предвидение (E): уровень чтения повышен на 1 — ясный глаз читает до LVL 3 (было 2), тусклый — до LVL 2 (было 1), угасающий — LVL 1 (было 0).",
                                "Hud/valencina_e"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Бесплатный проход W после удачного E: Валенсина неуязвима до его конца, а сам он быстрее — не дольше 0,3 с (было 0,5 с).",
                                "Hud/valencina_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Disposal (G): оглушение не прерывает комбо уже с замаха первого прохода, а сам проход быстрее (скорость 1900 → 2800).",
                                "Hud/valencina_g"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Disposal (G): E больше не нажимается во время комбо. Раньше такое нажатие ставило Валенсину в стойку чтения и обрывало серию.",
                                "Hud/valencina_g"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Disposal (G): после убийства комбо открывается повторно через 1,5 с, чтобы не потратить его случайным нажатием.",
                                "Hud/valencina_g_ready"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "«Свеча с двух концов»: золотые зоны остаются в перегреве (нажатие мимо зоны там ничего не стоит), а глаз горит вдвое медленнее — 1 за 2 с.",
                                "Hud/valencina_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Глаз: промахи ритма и пустое E сжигают его и рядом с невидимым или неуязвимым врагом, если тот в радиусе 1400 и не за стеной. Раньше считались только видимые.",
                                "Hud/valencina_d"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Музыка Валенсины играет только во время комбо и звучит от неё самой, как у Хэя. Эффекты и тряска камеры в комбо сильнее, последний выстрел сопровождает глубокий бас.",
                                "Hud/valencina_portrait"),
                        },
                        affectedLoadouts: new[] { Loadouts.Valencina }),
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
                                "Снижен урон всех способностей и уроновых талантов примерно на 10%: Q (попадание 1,15 → 1,05; подбрасывание 0,95 → 0,85 × ЛОВ), W (пинок 1,6 → 1,45 × ЛОВ), E (проход 1,0 → 0,9; раскрытие E2 1,8 → 1,62 × ЛОВ), выходы F → W (1,9 → 1,7 × ЛОВ) и F → E (1,6 → 1,45 × ЛОВ), R (серия 0,25 → 0,225; финал 1,5 → 1,35 × ЛОВ), T (2,2 → 2,0 × ЛОВ), Arrivederci (серия 0,25 → 0,225; финал 4,0 → 3,6 × ЛОВ), G (серия 0,16 → 0,145; запуск 1,0 → 0,9; пинки 0,24 → 0,215; финал 2,88 → 2,6 × ЛОВ), а также таланты «Удлинённая молния» (+0,3), «Скольжение по шву» (+0,35), «Чистый разрез» (+0,42), «Глубокий карман» (+0,3), «Ари-Ари!» (+0,35), «Are you prepared?» (0,225 / 1,45), «Unzip your ass» (0,45 за метку) и «ZIPPER MINE» (1,45 × ЛОВ).",
                                "Hud/bruno_portrait",
                                isPortrait: true),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Выходы из портала (F → W / F → E): радиус апперкота W уменьшен с 260 до 210, радиус захвата E — с 250 до 200.",
                                "Hud/bruno_exit_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Zipper Glide (W): добавлен лимит в 2 проезда по одной молнии (стартовый при применении и 1 повторный с земли) — по завершении 2-го проезда молния сразу исчезает. В настройках управления добавлен отдельный переключатель активации дорожки W через A-клик независимо от порталов F.",
                                "Hud/bruno_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Пинок с молнии (W → Q): убрано оглушение 0,2 с — теперь остаётся только подбрасывание (0,9 с) с обездвиживанием (0,95 с).",
                                "Hud/bruno_w_kick"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Zipper Slam (T): длительность оглушения при ударе об землю снижена с 0,7 до 0,2 с.",
                                "Hud/bruno_t"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),
                    new PatchGroup(
                        "Лэй Хэн",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/lei_heng_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Tiantui Star [天退星] (Красный 2): штраф −1 LVL при пустом барабане теперь опускает способности базового 1-го уровня (Q, Q2, W и W2) до LVL 0 (с сохранением клэшей и блокировки щитами); исправлен сброс пассивного модификатора талантов при возврате героев между раундами.",
                                "Hud/lei_heng_savage_ammo"),
                        },
                        affectedLoadouts: new[] { Loadouts.LeiHeng }),
                    new PatchGroup(
                        "Кишибе Рохан",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/rohan_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Heaven's Door (D): правила, вписанные в начале раунда сквозь туман войны, больше не могут сработать, пока цель хотя бы раз не появится в поле зрения Рохана в этом раунде.",
                                "Hud/rohan_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Rohan }),
                    new PatchGroup(
                        "Йошикаге Кира",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/kira_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Первая бомба: Казнь (T): окно подрыва сокращено с 5 до 3 с (продление после взрыва 3,5 → 2,5 с), но полностью убрана перезарядка между подрывами (0,5 → 0 с) и добавлено нарастающее подбрасывание в воздухе — быстрая серия взрывов запускает цель всё выше без сброса высоты.",
                                "Hud/kira_t"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Sheer Heart Attack не имеет слабостей! (Красный 1): машинка по-прежнему игнорирует мелкие отбрасывания и сбивания уроном, но получение 200 урона за 2 с теперь переворачивает её на спину (обычные оглушения и смещения также действуют).",
                                "Hud/kira_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kira }),
                    new PatchGroup(
                        "Стальная Бита",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/metal_bat_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Хоум-ран (Q): перезарядка снижена с 7 до 6 с (с «Техничностью» 5,5 → 4,5 с), урон увеличен на +15% — база 1,2 → 1,38 × СИЛ, с «Техничностью» 1,5 → 1,73 × СИЛ, бонус по подброшенному «Тяжёлым мячом» +0,45 → +0,52 × СИЛ.",
                                "Hud/metal_bat_q"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Боулинг и запущенные объекты (D / W / Q / E / R): урон увеличен на +15% — столкновения со стеной, героем и объектом 0,75 → 0,86 × СИЛ; уличные и подброшенные объекты 0,60–0,75 → 0,69–0,86 × СИЛ (деревья 1,09 → 1,25 × СИЛ, машины 1,24 → 1,43 × СИЛ).",
                                "Hud/metal_bat_w"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),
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
                        "Кровотечение · Рикардо и Веспа",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/vespa_bleed",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Общая механика Кровотечения: максимум зарядов увеличен с 10 до 20, а магический урон за каждый заряд снижен на 40% (Рикардо: 0,15 → 0,09 × СИЛ; Веспа Крабро: 0,135 → 0,081 × ЛОВ). Длительность (9 с) и снятие 2 зарядов за применение способности без изменений.",
                                "Hud/vespa_bleed"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Рикардо: частично возвращено наложение Кровотечения на способностях — Q (финальный пинок 1 → 2), W (1 → 2), E (первый удар 1 → 2, усиленный второй остаётся 1), R (основная цель 2 → 3, по площади остаётся 1), T (2 → 3) и G (основная цель 3 → 4, по площади 2 → 3, столкновение броском 1 → 2).",
                                "Hud/ricardo_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Ricardo),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Веспа Крабро (Beesting · Tremor - Hemorrhage): базовое наложение Кровотечения от Тремора остаётся 1:1, а доля дополнительного Кровотечения при Tremor Burst увеличена с 50% до 75% (+1–2 заряда при взрыве 4–10 стаков Тремора).",
                                "Hud/vespa_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Vespa),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo, Loadouts.Vespa }),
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
                                "Голосование за пропуск ивента: в окне брифинга перед стартом любого ивента (Дуэль 1×1, Триумвират 3 в 1, Прорыв Пепсимена и Поместье Тоно) появилась кнопка «Пропустить ивент» — выбор можно менять, пока пауза активна. При строгом большинстве голосов (>50%: 2/2 в 1×1, 3/4 в 2×2, 4/6 в 3×3) ивент отменяется и раунд сразу становится обычным раундом Фуюки (при пропуске Поместья Тоно накопленный шанс Сацудзинки разыгрывается мгновенно).",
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
                        "Ивент 12-го раунда · Прорыв Пепсимена",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/event_pepsiman",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Ивент 12-го раунда полностью переработан и снова включён в матчах 2×2+: вместо забега двух бегунов и беготни по углам карты раунд идёт как полноценный бой за зону захвата (с комбо G и без бонуса +200 к скорости). Первые 30 с играет тема Пепсимена и горит логотип Пепси на земле в центре зоны, после чего оттуда вылезает один неуязвимый Пепсимен под Second Warning (скорость 310, таран на 200 чистого урона, оглушение 0,55 с и отбрасывание с перезарядкой 2,5 с на цель).",
                                "Hud/event_pepsiman"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "С 0-й секунды доступны 4 автомата (2 внутри зоны и 2 снаружи на симметричных флангах, 2 Пепси + 2 Колы, перезарядка 12 с) — банки можно заготовить заранее. Банка Колы (дальность 1000, во вражеского героя) вешает «Метку Колы» на 6 с, раскрывая цель в тумане и натравливая Пепсимена в ярости (скорость 440, таран 320 чистого урона). Банка Пепси (дальность 1000, в Пепсимена) останавливает его на 1,8 с выпить банку, снимает «Метку Колы» с бросившего и заставляет Пепсимена полностью игнорировать бросившего 5 с.",
                                "Hud/item_cola_can",
                                affectedItems: new[] { ItemId.PepsiCan, ItemId.ColaCan }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Награда «Большая банка Пепси» выдаётся по окончании раунда лучшему игроку победившей команды по урону и броскам банок.",
                                "Hud/item_big_pepsi_can",
                                affectedItems: new[] { ItemId.BigPepsiCan }),
                        }),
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
