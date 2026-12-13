using Fbt.Core;

namespace Fbt.View
{
    internal sealed partial class PatchNotesPanel
    {
        static PatchVersion[] BuildArchivedVersions() => new[]
        {
            new PatchVersion(
                "0.6.2",
                "2026-12-08",
                "Реворк Зеницу и его Красного №2, ПКМ-переключение наведения у Икки, правки Ли Шувэня, нерф Стальной Биты и Лэй Хэна, LVL только на способности и откат КД в смерти",
                new[]
                {
                    new PatchGroup(
                        "Агацума Зеницу",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/zenitsu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Базовая ловкость повышена до 70 (Белый 1: +4 ЛОВ до 74), урон от талантов снижен (Белый 4: +0.25 × ЛОВ до 2.0 × ЛОВ; Белый 7: +0.05 × ЛОВ за прыжок W; Белый 8: +0.25 × ЛОВ на финал R/T); из «Формы молнии» (Жёлтый 2) убрана защита от способностей по площади (чистый урон и проход сквозь препятствия сохранены).",
                                "Hud/zenitsu_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Векторный отскок Q, E и R от стен и зданий доступен по умолчанию без таланта («Отражённая вспышка» Жёлтый 4 открывает F «Божественная скорость»); скорость рывка W повышена на +25% (875–6750).",
                                "Hud/zenitsu_q"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный 2 «Бесконечный гром»: пассивный прирост заряда повышен (0.1 → 0.25/с); прок метки D бьёт врага молнией с неба (3% макс. ХП чистым уроном, микрооглушение 0.1 с, +1 заряд, −5 с КД круга); раз в 20 с в радиусе 1200 появляется видимый только Зеницу круг радиусом 300 на 10 с — клик ПКМ телепортирует туда с ударом молнии, даёт +1 заряд и снижает КД умений на −3 с.",
                                "Hud/zenitsu_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Убраны оглушения со способностей и талантов (Q, W, D, R, F, G, «Усиленное добивание», «Громовой отпор» — сохранены стан E 0.325–1.625 с, подбрасывания полных E/R и микрооглушения на T: 0.195 с импульсы, 0.15 с проходы и финал); метки D снимаются обычным развеиванием.",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Взрыв метки D ускорен (0.6 → 0.3 с) и замедляет врага на 80% на 1 с; полёт комбо G больше не замораживает таймер раунда и отсчёт поражения.",
                                "Hud/zenitsu_e"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),

                    new PatchGroup(
                        "Куроганэ Икки",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ikki_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Наведение по курсору (Q, W, T и R → Q) перенесено на ПКМ-переключение по кнопкам способностей в HUD; Красный 1 («Вечная Шура») оставляет только постоянную пассивную Шуру.",
                                "Hud/ikki_q"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Реакция T теперь срабатывает также на повторное нажатие (выпуск) заряжаемых способностей, а с талантом «Инстинкт и выпад» — ещё и на применение вражеских предметов.",
                                "Hud/ikki_t"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Бонус +1 LVL Итто Расэцу теперь действует только на способности Икки и их защиты и не повышает LVL предметов.",
                                "Hud/ikki_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),

                    new PatchGroup(
                        "Ли Шувэнь",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/li_shuwen_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "E («Сокрушающее плечо» и клон «Встречного тарана») повышена до LVL 2; очки Гармонии и Разрушения сохраняются между раундами и не спадают в фазе закупки; над врагом отображаются стаки ослабления Ли Шувэня (видно только ему).",
                                "Hud/li_shuwen_e"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Путь гармонии (D): лимит стаков ослабления повышен (50 → 100); контрстойка F срабатывает от ≥ 50 входящего урона и восстанавливает +100 Гармонии.",
                                "Hud/li_shuwen_d_harmony"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Путь разрушения (D): комбо G сохраняет LVL 3 (описание G переведено на китайский по умолчанию); скейл урона в спину на R повышен до ×1.5.",
                                "Hud/li_shuwen_d_destruction"),
                        },
                        affectedLoadouts: new[] { Loadouts.LiShuwen }),

                    new PatchGroup(
                        "Лэй Хэн",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/lei_heng_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Комбо G больше не пополняет барабан при промахе или срыве подготовки — патроны Savage заряжаются только при захвате цели.",
                                "Hud/lei_heng_g"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Красный талант «Lei Heng» ослаблен на −30%: маг. защита Extreme Strength 0.5% → 0.35% за стак, скорость рывков 1.5% → 1.05% за стак, реген вне боя 1% → 0.7% макс. ХП/с, бонус к базе R +0.75× → +0.525×, Shin DR 15% → 10.5% и лечение от способностей 20% → 14%.",
                                "Hud/lei_heng_shin"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Бонусы LVL Лэй Хэна (Shin, Звезда Тяньтуй и метка Prey) теперь влияют только на его способности и не повышают LVL предметов.",
                                "Hud/lei_heng_prey"),
                        },
                        affectedLoadouts: new[] { Loadouts.LeiHeng }),

                    new PatchGroup(
                        "Стальная Бита",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/metal_bat_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Скейлы урона всех способностей, столкновений и запущенных объектов снижены на −25%; все запускаемые битой уличные объекты (включая машины, деревья и подброшенные W/R) имеют LVL 1.",
                                "Hud/metal_bat_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),

                    new PatchGroup(
                        "Мастера, предметы и система",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/item_zelretch_sword",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Тосака Рин: базовая перезарядка Меча Зельретча снижена вдвое (360 → 180 с).",
                                "Hud/item_zelretch_sword",
                                loadoutTag: Loadouts.Rin,
                                affectedItems: new[] { ItemId.ZelretchSword }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Страшилка: сундук-приманка скрыт от врагов до срабатывания (союзники видят его в невидимости).",
                                "Hud/item_ward_sentry",
                                affectedItems: new[] { ItemId.Strashilka }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Перезарядка всех способностей продолжает идти, пока герой мёртв; исправлены столкновения LVL (LVL 1 снаряд больше не пробивает LVL 2+ рывки при лаг-компенсации) и откаты Часов Данте при гибели от горения.",
                                null),
                        }),
                }),

            new PatchVersion(
                "0.6.1",
                "2026-12-07",
                "Новый Слуга Стальная Бита и разрушаемые объекты Фуюки, «Контракт (НЕ СВО)» и «Даст прозрения», лавка базы и варды, реворк «Стража реакции», баланс Мастеров и всех Слуг",
                new[]
                {
                    new PatchGroup(
                        "Стальная Бита",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/metal_bat_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен новый Слуга — Стальная Бита (силач-отбивающий): пассивный Боевой Дух (D, 0–100) ускоряет бег, касты и усиливает урон, а «Глаз Бэттера» замедляет встречные снаряды в секторе перед собой.",
                                "Hud/metal_bat_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Интерактивные объекты Фуюки: машины, деревья, фонари, автоматы, скамейки, люки и уличный мусор можно подбрасывать (W / R) и выбивать во врагов битой (Q / E) вместе с вражескими и союзными снарядами; F крутит «Дикий Торнадо» с отражением снарядов.",
                                "Hud/metal_bat_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Дерево из 14 талантов (включая две ветки ультимейта T — контрстойка «НЕ УПАЛ» с бессмертием до 150 Духа и перехват «ЛОВЛЮ!»), реликвия «Несокрушимая Стальная Бита» и комбо G «Жестокий Натиск».",
                                "Hud/item_metal_bat_relic",
                                affectedItems: new[] { ItemId.MetalBatRelic }),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),

                    new PatchGroup(
                        "Предметы, лавка базы и варды",
                        "ЛАВКА И ЧР",
                        "cat-shop",
                        "Hud/item_contract",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Контракт (НЕ СВО) — эпический предмет Чёрного рынка (6 000 зол., 1 зар., КД 180 с, можно применять в фазе закупки): выбор вражеского героя на следующий раунд. Исчезает после использования (КД сохраняется на герое). Даёт взаимный обзор самой цели в тумане войны (без обзора вокруг неё), ×2 урона от союзников партнёра по контракту и 150% зеркального летального урона при атаке друг друга.",
                                "Hud/item_contract",
                                affectedItems: new[] { ItemId.Contract }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Даст прозрения — новый расходник базовой лавки (1 000 зол., вне базы ×1.5): раскрывает невидимых врагов в радиусе 1 050 на 10 с, перезарядка 15 с.",
                                "Hud/item_dust_of_appearance",
                                affectedItems: new[] { ItemId.DustOfAppearance }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Лавка базы: добавлена покупка +1 Командного заклинания мастера за 3 000 зол. (не выше максимума) и сброс перезарядки всех печатей и способностей мастера за 5 000 зол. (кроме пассивной регенерации).",
                                "Hud/cmd_seal_3"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Правила лавки, чужой базы и тайника: расходники (варды, даст, пиво и оба свиных кирпича) можно покупать вне базы по цене ×1.5, только при наличии свободного слота или существующего стака в основном инвентаре (не в тайник); постоянные предметы, реликвия и услуги Мастера — только на базе. На чужой базе покупка и продажа из инвентаря идут по обычной цене 1×, а тайник доступен строго на своей базе; передавать предметы другим игрокам нельзя.",
                                "Hud/item_pig_brick",
                                affectedItems: new[] { ItemId.PigBrick, ItemId.PigBrickPoint, ItemId.WardObserver, ItemId.WardSentry, ItemId.DustOfAppearance, ItemId.TeterivBeer }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Страж реакции (Усиление Чёрного рынка) — переработаны улучшения талисманов: Тосака (+25% макс. ХП и +15% маг. сопротивления на 10 с), Каварими (3.5 с неразвеиваемого скиллами инвиза, +30% скорости и обзора), Летучая мышь (5 с обзора цели, микростан 0.35 с, повторный блинк через 1 с). Предмет больше нельзя спроецировать через Эмию Широ.",
                                "Hud/item_black_market_guard",
                                affectedItems: new[] { ItemId.BlackMarketGuard, ItemId.TohsakaTokiomi, ItemId.Kawarimi, ItemId.Bat }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Страшилка: цена повышена до 12 500 зол. (вместо 10 000); длительность оглушения и блокировки печатей мины зависит от времени ожидания приманки (от 0.5 с сразу до 4.5 с через 20 с).",
                                "Hud/item_ward_sentry",
                                affectedItems: new[] { ItemId.Strashilka }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Варды и расходники: Observer Ward стоит 2 500 зол. (пул 5, +1/мин, 3 удара), Sentry Ward — 1 500 зол. (пул 10, +1/мин, 2 удара). Удары по вардам используют полноценную анимацию и интервал автоатаки по героям (1.5 с); при гибели варда над ним появляется оповещение «!».",
                                "Hud/item_ward_observer",
                                affectedItems: new[] { ItemId.WardObserver, ItemId.WardSentry, ItemId.TeterivBeer }),
                        },
                        affectedLoadouts: new[] { Loadouts.Kiritsugu }),

                    new PatchGroup(
                        "Мастера",
                        "МАСТЕРА",
                        "cat-master",
                        "Hud/grail_prosperity",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Кирицугу: доход золота увеличен на +25% (3 125 вместо 2 500 за раунд).",
                                "Hud/kiritsugu_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Kiritsugu),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Лен: даёт герою +50 к скорости передвижения (+100 с Улучшением) и повышает лимит скорости до 750. С Улучшением Мастера герой скрыт от Observer Ward и зоны захвата (остаётся видимым для героев), радиус Sentry Ward по нему снижен вдвое, а длительность «Даста прозрения» — вдвое (5 с).",
                                "Hud/len_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Len),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Эмия Широ: Проекция предметов и +1 бесплатная проекция за раунд (до 3) доступны с 1-го раунда; каждый этап даёт −5% стоимости проекции (предметы Чёрного рынка +75% к цене, «Страж реакции» запрещён). Все мечи F (включая орбиту 25 с / 3 с регена и 7-й этап) имеют LVL 2.",
                                "Hud/shiro_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Shiro),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Иллия: убран мгновенный «Шаг в тень».",
                                "Hud/ilyasviel_portrait",
                                isPortrait: true,
                                loadoutTag: Loadouts.Ilyasviel),
                        }),

                    new PatchGroup(
                        "Агацума Зеницу",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/zenitsu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Общий урон снижен на −25%; урон W дополнительно ослаблен (бонус за прыжок 0.35 × ЛОВ, белый талант +0.15 × ЛОВ); взрыв пассивки D снижен до 1.75 × ЛОВ (белый талант +0.5 × ЛОВ до 2.25 × ЛОВ).",
                                "Hud/zenitsu_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Длительность обычных оглушений снижена на −35%; убраны оглушения с комбо G / его меток D и молния при зарядке «Отражённой вспышки»; R и T больше не следуют за блинками цели.",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Постановка E ускорена на +30% (при сохранении скорости рывка), постановка R ускорена на +25%; ближняя T больше не срывается о тонкое препятствие в радиусе удара.",
                                "Hud/zenitsu_e"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),

                    new PatchGroup(
                        "Куроганэ Икки",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ikki_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Скейлы урона всех умений (кроме F → F) повышены на +15%; дальность T увеличена на +10%; F → F больше не сбивает комбо G; R → E срабатывает и впритык (разворот, звук, инвиз таланта).",
                                "Hud/ikki_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Итто Расэцу: +21 ко всем статам (+20%) и +1 дополнительный LVL ко всем способностям и защитам; истощение возвращено к базовому (−1% ХП/с, −0.5 статов/с, −0.2% скорости рывков/с, +0.05 с каста / 10 с), кроме снижения скорости бега (−3/с).",
                                "Hud/ikki_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Снижены длительности оглушений: второй удар T — 0.75 с, E → E — −35% (1.3 с). Звук каста комбо G прерывается при гибели Икки.",
                                "Hud/ikki_t"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),

                    new PatchGroup(
                        "Ли Шувэнь",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/li_shuwen_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Базовая скорость 350; медитация работает только вне обзора врагов (лечение повышено на +35% до 67.5 ХП/с, набор Гармонии +25% до 12.5/с). Базовые КД Q/R/T снижены на −15%; Q всегда имеет LVL 2 и показывает заряженную дальность во время стойки; Q2 больше не имеет LVL, множитель урона 0.99 → 1.0; базовый урон комбо G снижен на −35%.",
                                "Hud/li_shuwen_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Путь разрушения (D): до +20 ко всем статам и +2 скорости бега за очко, ускорен набор (3.75 / 100 урона) и вдвое снижена потеря от полученного урона (1.25 / 100). Рывок D заряжается при попадании способностью по врагу (F заряжает рывок даже без попадания). Стаки зависят от % макс. ХП (лимит 50, +1% входящего урона, −1% скорости бега и поворота за стак, не усиливают отталкивание). Конус предупреждения Q скрыт от врагов; клон F проходит сквозь стены, ускорен на +30% и летит на 950 (+100), ослепляет до 0 на 2.5 с; фиксация цели на T срабатывает только при попадании первым ударом вплотную (≤ 150), на расстоянии T работает как обычная волна.",
                                "Hud/li_shuwen_d_destruction"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Путь гармонии (D): попадание способностью (включая комбо G) снижает её КД на 1% от максимума за стак ослабления (исправлено двойное срабатывание на Q + Q2); инвиз на 100 Гармонии даёт +50 скорости бега (сбрасывается на 0.25 с при уроне); Теневой шаг длится до 5 с и показывает полоску ХП при видимости; срабатывание контрстойки F восстанавливает +50 Гармонии. Базовое отбрасывание перенесено в числа способностей (100% в базе, +4.5% дальности и +5% скорости за стак).",
                                "Hud/li_shuwen_d_harmony"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "R не оглушает, но не сбивается обычными оглушениями (талант R вместо переворота камеры снижает личный обзор цели на −30% за удар на 2 с). T ускорена на +25%, применяется как в цель, так и в точку, даёт 0.3 с стана только на первом ударе вплотную (≤ 150) и иммунитет к станам в Гармонии. W (талант) прерывается при смещении или телепорте цели; E оглушает только при ударе о стену, а клон «Встречного тарана» (талант E) сталкивается с целью одновременно с Ли Шувэнем и засчитывается как удар в спину.",
                                "Hud/li_shuwen_t"),
                        },
                        affectedLoadouts: new[] { Loadouts.LiShuwen }),

                    new PatchGroup(
                        "Веспа Крабро",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/vespa_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "F: серия рывков прерывается, если цель быстро переместилась (например, W-печатью).",
                                "Hud/vespa_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Vespa }),

                    new PatchGroup(
                        "Интерфейс и тайник",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/item_ward_observer",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Меню полигона (F10) скрыто в обычных матчах и доступно только в соло-лобби; выход из матча перенесён в Настройки; выбор союзника возвращается на себя при любой команде.",
                                null),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Тайник скрыт, пока пуст, и автоматически появляется на базе при перетаскивании предмета; предметы можно перекладывать в тайник и через ПКМ-меню.",
                                null),
                        }),
                }),

            new PatchVersion(
                "0.6.0",
                "2026-12-06",
                "Настройка баланса Веспы и Лэй Хэна, ускорение на старте раунда и стакание расходников",
                new[]
                {
                    new PatchGroup(
                        "Веспа Крабро",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/vespa_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Nerf, "Скейлы урона снижены на −35%, повышены перезарядки умений.", "Hud/vespa_q"),
                        },
                        affectedLoadouts: new[] { Loadouts.Vespa }),
                    new PatchGroup(
                        "Лэй Хэн",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/lei_heng_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Buff, "Усилен Красный 1 «Син» при 6 патронах; подтянуты базовые перезарядки и урон.", "Hud/lei_heng_shin"),
                        },
                        affectedLoadouts: new[] { Loadouts.LeiHeng }),
                    new PatchGroup(
                        "Раунд и предметы",
                        "МЕХАНИКА",
                        "cat-system",
                        "Hud/item_pig_brick",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(PatchChangeKind.Buff, "Ускорение +300 к скорости передвижения на 15 с в начале раунда.", "Hud/cmd_seal_2"),
                            new PatchChange(PatchChangeKind.Adjust, "Кирпичи и Свинья складываются в стаки в инвентаре.", "Hud/item_fate_pig"),
                        }),
                }),
        };
    }
}
