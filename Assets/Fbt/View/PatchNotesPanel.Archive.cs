using Fbt.Core;

namespace Fbt.View
{
    internal sealed partial class PatchNotesPanel
    {
        static PatchVersion[] BuildArchivedVersions() => new[]
        {
            new PatchVersion(
                "0.6.15",
                "2026-12-20",
                "Новый предмет «Апостол Хитогами», снятие LVL с выстрелов Билли в режиме от 1-го лица и ослабления Лэй Хэна",
                new[]
                {
                    new PatchGroup(
                        "Предметы",
                        "ПРЕДМЕТ",
                        "cat-item",
                        "Hud/item_hitogami_rat",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Апостол Хитогами (6 000 золота · фиолетовый лот Чёрного рынка Кирицугу): выпускает крысу на врага (дальность 900). Добежав до цели, она запрыгивает ей на голову, раздувается 3.37 с и взрывается по площади (радиус 450, LVL 2, 450 магического урона), заражая всех врагов в радиусе ядом на 10 с (65 магического урона/с).",
                                "Hud/item_hitogami_rat",
                                affectedItems: new[] { ItemId.HitogamiRat }),
                        }),
                    new PatchGroup(
                        "Билли Кид",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/billy_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Красный талант 1 («Глазами стрелка» · Q / ЛКМ): убран боевой уровень (LVL) на выстрелах — они не сталкиваются со способностями и игнорируют защиту по LVL.",
                                "Hud/billy_trickshot"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),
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
                                "F («Chachihu» — Inner Strength / Extreme Strength): бонус скорости передвижения за заряд снижен с +20 до +10 (до +150 на 15 зарядах / до +200 на 20 зарядах с красным талантом 1).",
                                "Hud/lei_heng_inner_strength"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Белый талант 1 («Reload Mastery»): сокращение перезарядки Q, W, E и R при пополнении патронов перезарядкой (D) снижено с −3 до −1 с.",
                                "Hud/lei_heng_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.LeiHeng }),
                }),
            new PatchVersion(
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
                }),
            new PatchVersion(
                "0.6.13",
                "2026-12-17",
                "Правки Мастера Лен (пассивка, R и арена «Снежная буря»), ослабление Красного таланта 1 Икки и фикс подбрасываний Бруно",
                new[]
                {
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
                                "Пассивка («Подготовка Лен»): бонус скорости героя снижен с +50 до +25 (+100 → +50 с Улучшением Мастера), а предел скорости снижен с 750 до 700.",
                                "Hud/len_passive"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "R («Шар сна»): перезарядка снижена со 120 до 70 с; способность теперь можно применять и без формы кошки (Лен проявляется рядом с героем).",
                                "Hud/len_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "R → R («Снежная буря»): если герой Лен — Металлическая Бита или Хей, на заснеженной арене появляются дополнительные объекты окружения (снежные фонарные столбы, ели, скамейки, ящики и гидранты), с которыми можно взаимодействовать и по которым Хей может летать на W.",
                                "Hud/len_r2"),
                        },
                        affectedLoadouts: new[] { Loadouts.Len }),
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
                                "Красный талант 1 («Пылающая Шура»): дополнительный урон способностей от недостающего HP снижен с +10% до +5%, прирост всех характеристик за секунду горения снижен с +0,5 до +0,25.",
                                "Hud/ikki_f"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный талант 1 («Пылающая Шура»): «Итто Шура» (G) больше не отнимает дополнительное HP (убрано двойное вытекание вместе с выжиганием Шуры).",
                                "Hud/ikki_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),
                    new PatchGroup(
                        "Бруно Буччеллати",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/bruno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Подбрасывания (Q / W / R / F→W / F→E / T) больше не сбрасываются при столкновении цели со стеной: горизонтальный отброс останавливается у препятствия, а полёт вверх доигрывается до конца (цель можно поймать на T).",
                                "Hud/bruno_t"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "T («Zipper Slam» и «Arrivederci»): убран кастпоинт (0,08 / 0,12 с → 0 с), способность срабатывает мгновенно.",
                                "Hud/bruno_t"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Q («Zipper Arm»): теперь проходит сквозь стены.",
                                "Hud/bruno_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "W («Zipper Glide»): дорожка-молния, скольжение и пинок проходят сквозь мелкие объекты (фонари, лавки) как обычные рывки и останавливаются о стены.",
                                "Hud/bruno_w"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "D («Sticky Fingers»): убран уровень защиты (LVL) у барьера; вместо этого Бруно получает иммунитет к оглушению (кроме комбинаций G), пока барьер не пробит (атаки со спины игнорируют иммунитет).",
                                "Hud/bruno_barrier"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "F («Open Zipper»): убрана установка порталов на стены; время залезания в портал ускорено на 30% (0,52 → 0,36 с); радиус выходов F → W и F → E увеличен на +75 (185 → 260 и 175 → 250).",
                                "Hud/bruno_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "T ×3 («Arrivederci»): на время применения Бруно получает иммунитет к оглушению (сбивается только комбинациями G).",
                                "Hud/bruno_arrivederci"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Таланты Бруно: Жёлтый 2 переработан в «ЭКСПЕРТ ПО ДЫРОЧКАМ» (+2-й заряд входа в порталы); Жёлтый 4 («ZIPPER MINE») больше не удаляет портал, а накладывает на него перезарядку мины 10 с с круговым индикатором; Красный 1 («Old opezdal memories») вместо 2-го заряда входа даёт реген 1,5% макс. здоровья/с внутри портала; Красный 2 («Random bullshit go») больше не переносит снаряды, но разрешает союзникам телепортироваться через порталы (перезарядка 20 с) и сохраняет применение предметов из портала.",
                                "Hud/bruno_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),
                }),
            new PatchVersion(
                "0.6.12",
                "2026-12-17",
                "Красный талант Зеницу, правки баланса Стальной Биты, Икки Куроганэ, Билли Кида, Хэя и Кирицугу",
                new[]
                {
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
                                "Боевой Дух (D): максимальный бонус к скорости передвижения увеличен с +32 до +56 (с красным талантом «Несломленный дух» — с +40 до +70).",
                                "Hud/metal_bat_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный талант «Техничность»: прямое попадание любым запущенным объектом (Q / E / R / G) теперь оглушает врага на 0,4 с (без оглушения со всплеска машин и шрапнели «Городского арсенала»).",
                                "Hud/metal_bat_e2"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),
                    new PatchGroup(
                        "Икки Куроганэ",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/ikki_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Шура (F): бонус к Ловкости снижен с +30 до +15, базовая скорость передвижения 600 → 625 (с «Поступью Шуры» 665, с «Пылающей Шурой» старт 550, с «Итто Расэцу» 700). Замедления скорости передвижения теперь действуют на Икки под обычной и «Пылающей Шурой» (невосприимчивость к замедлениям сохранена только у «Итто Расэцу»).",
                                "Hud/ikki_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Последний рывок (F2): множитель чистого урона от Ловкости снижен с 6,5 до 2,5 × ЛОВ (бонус +22,75% от недостающего HP без изменений).",
                                "Hud/ikki_f2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Итто Шура (G): перезарядка увеличена с 400 до 500 с; во время 5-секундной подготовки вихрь теперь также отталкивает вражеские (не-комбо) снаряды в радиусе 500.",
                                "Hud/ikki_g"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Красный талант 1 («Вечная Шура» → «Пылающая Шура»): больше не пассивен — F нужно активировать вручную, после чего Шура действует постоянно до смерти или конца раунда (базовая скорость 550 вместо 625). Каждую секунду накапливает стак выжигания (+0,1% макс. HP/с за стак, смертельно), но в противовес «Итто Расэцу» усиливает Икки за каждую секунду горения (+0,5 ко всем статам, +3 скорости и +0,2% скорости рывков/с, −0,05 с подготовки каждые 10 с кроме G и мгновенных), все способности получают доп. урон +10% от недостающего HP Икки, а G больше не запрещает лечение.",
                                "Hud/ikki_f"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Красный талант 2 («Итто Расэцу»): больше не применяется автоматически в начале раунда — F активируется вручную и действует постоянно до смерти или конца раунда; стартовый бонус ко всем характеристикам повышен с +21 до +30, убраны доп. +1 LVL и потеря HP/с, срез всех статов увеличен с −0,5 до −1/с, а активация G (предел 65%) теперь также снимает половину накопленных стаков «Истощения Шуры».",
                                "Hud/ikki_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),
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
                                "Боевой хитбокс героя увеличен (радиус тела 24 → 40).",
                                "Hud/billy_portrait"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),
                    new PatchGroup(
                        "Хэй",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/hei_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Сеть кинжалов (A + ЛКМ): замедление передвижения и рывков от кинжалов и проводов снижено с 72% до 45%.",
                                "Hud/hei_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Прикосновение Контрактора (T): перезарядка снижена с 40 до 30 с.",
                                "Hud/hei_t"),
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
                                PatchChangeKind.New,
                                "Красный талант 1 («Громовой отпор»): обычные способности и метки D теперь накапливают урон на вражеских героях вместо мгновенного нанесения (пауза 3 с, затем спад −5%/с; комбо G и предметы бьют сразу). По команде атаки (A) по видимому врагу в радиусе 1400 (КД 20 с) Зеницу телепортируется к цели с ударом молнии и наносит весь накопленный урон разом.",
                                "Hud/zenitsu_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),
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
                                "Подготовка Кирицугу: герой с Кирицугу теперь получает +3 000 золота за убийство вражеского Слуги.",
                                "Hud/kiritsugu_passive"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kiritsugu }),
                }),
            new PatchVersion(
                "0.6.11",
                "2026-12-16",
                "Баланс Стальной Биты, ивента «Дуэль» и сброса печатей Мастера в лавке",
                new[]
                {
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
                                "Боевой Дух (D): максимальный бонус к скорости передвижения снижен с +95 до +32 (с «Несломленным духом» — со +118,75 до +40), потолок скорости подготовки и анимаций снижен с +30% до +15% (с «Несломленным духом» — с +35% до +20%).",
                                "Hud/metal_bat_d"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Дикий Торнадо (F): бонус к скорости передвижения снижен с +25% до +10%; дополнительный бонус от жёлтого таланта «Ураганный торнадо» снижен с +20% до +7,5% (итого +17,5% вместо +45%).",
                                "Hud/metal_bat_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Белый талант «Сила духа»: ускорение после отбивания снижено с +15% до +7,5%.",
                                "Hud/metal_bat_d"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Хоум-ран (Q) и Наскок (E): убрано оглушение при прямом попадании (Q: 0,2 с → 0 с; E: 0,25 с → 0 с; боулинг и «Тяжёлый мяч» сохраняют оглушение).",
                                "Hud/metal_bat_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Тяжёлый мяч (активный D): подбрасывание в воздух больше не оглушает цель (заменено на обездвиживание без оглушения, снимается обычным развеиванием).",
                                "Hud/metal_bat_d2"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Запущенные объекты (D / W / E / R): убрано оглушение при попадании объектом (0,3–0,7 с → 0 с), а также со всплеска машин (0,4 с → 0 с) и шрапнели таланта «Городской арсенал» (0,35 с → 0 с).",
                                "Hud/metal_bat_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Дальность отбрасывания снижена по всему набору (~30–35%): Q 400 → 280 («Закалённая бита» +100 → +70; «Тяжёлый мяч» 960 → 680), E 480 → 320, F 450 → 300, R 460 → 310, запущенные объекты 320–500 → 200–320, боулинг-толчок 280 → 200, T «НЕ УПАЛ» 320 → 220, T «ЛОВЛЮ!» 300/620 → 210/420, финал G 550 → 380.",
                                "Hud/metal_bat_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Перезарядки увеличены: Q — 4,5 → 7 с (5,5 с с «Техничностью»); остальные способности кроме комбо G на +25%: заряд W 6 → 7,5 с, E 9 → 11,25 с, F 20 → 25 с, R 20 → 25 с, активный D «Тяжёлый мяч» 12 → 15 с, T «НЕ УПАЛ» 20 → 25 с, T «ЛОВЛЮ!» 15 → 18,75 с.",
                                "Hud/metal_bat_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Красный талант «Несломленный дух»: пассивное лечение при <50% HP ослаблено в 2 раза — скорость 0,9–2,5% → 0,45–1,25% макс. HP/с, предел за раунд 25% + 0,04%/Дух (макс. 50%) → 12,5% + 0,02%/Дух (макс. 25%); с замаха T «НЕ УПАЛ» убран иммунитет к оглушениям.",
                                "Hud/metal_bat_t"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),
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
                                "Время фазы выбора дуэлянта и закупки увеличено с 30 до 45 с.",
                                "Hud/grail_replenishment"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Большой Боб: цикл прыжков и перемещения замедлен в 2 раза (полный цикл прыжка 2,2 → 4,4 с).",
                                "Hud/duel_big_bob",
                                affectedItems: new[] { ItemId.DuelBigBob }),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Кабачковый дождь: количество падающих кабачков снижено в 3 раза (интервал спавна 0,12 → 0,36 с).",
                                "Hud/duel_squash_rain",
                                affectedItems: new[] { ItemId.DuelSquashRain }),
                        }),
                    new PatchGroup(
                        "Мастера и Командные Печати",
                        "МАСТЕРА",
                        "cat-master",
                        "Hud/master_resonator",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Сброс КД печатей в лавке базы (5 000 з.): теперь обновляет перезарядку только базовых Командных Печатей (Q / W / E / D) и не сбрасывает уникальные способности Мастера (F / R).",
                                "Hud/master_resonator"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kiritsugu, Loadouts.Rin, Loadouts.Ilyasviel, Loadouts.Len, Loadouts.Shiro }),
                    new PatchGroup(
                        "Зона захвата и Страшилка",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/item_strashilka",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Зона захвата в обычных раундах: базовый радиус увеличен с 1200 до 1400 (для 1×1 и 2×2); начиная с 3×3 радиус дополнительно растёт на +15% за каждого игрока сверх 2 в команде (3×3: +15% = 1610, 4×4: +30% = 1820, 5×5: +45% = 2030).",
                                "Hud/grail_replenishment"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Страшилка: добавлено отображение зарядки установленного сундука — шкала и текущее время оглушения (0,5–4,5 с) над сундуком, а также заполняющееся кольцо на земле.",
                                "Hud/item_strashilka",
                                affectedItems: new[] { ItemId.Strashilka, ItemId.MegaStrashilkaSquash }),
                        }),
                }),
            new PatchVersion(
                "0.6.10",
                "2026-12-16",
                "Арена дуэли, фикс Биты, Рикардо (F), порталы Бруно и исправления ввода и способностей Мастеров",
                new[]
                {
                    new PatchGroup(
                        "Ивент «Дуэль» (8 и 16 раунд)",
                        "ИВЕНТ",
                        "cat-system",
                        "Hud/duel_squash_rain",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Новый авто-бафф в лавке Свина — «Большой Боб» (10 000 з., 1 на команду): срабатывает на старте боя и призывает гигантского кабачка, который не исчезает после удара и всю битву преследует прыжками даже невидимого врага (без урона союзникам).",
                                "Hud/duel_big_bob",
                                affectedItems: new[] { ItemId.DuelBigBob }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Кабачковый дождь: цена повышена с 10 000 до 15 000 з.; падающих кабачков стало в 2 раза больше (интервал 0.24 с → 0.12 с), и они больше не наслаиваются друг на друга.",
                                "Hud/duel_squash_rain",
                                affectedItems: new[] { ItemId.DuelSquashRain }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Кабачок (и все его варианты в дуэли и синтезе): убран боевой уровень (LVL) — удары кабачков игнорируют защиту по LVL.",
                                "Hud/item_squash",
                                affectedItems: new[] { ItemId.Squash, ItemId.MegaStrashilkaSquash }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "На арену дуэли добавлены 4 небольшие каменные колонны (для укрытия и полётов, например на W Хея) и интерактивные объекты: 4 деревянные скамьи, 4 кованых фонаря и ящики/урны рядом с колоннами."),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Специально обученный ассасин: перекуп и аукцион убраны — каждая команда может купить ассасина один раз за 5 000 з.; замедление ослаблено с −100 до −50 скорости.",
                                "Hud/duel_assassin_icon"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлена ошибка, из-за которой Стальная Бита (W/R) не мог создавать и видеть объекты на арене дуэли (пропы уносило в основную зону и скрывал рендер вне Фуюки).",
                                "Hud/metal_bat_w"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat, Loadouts.Hei }),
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
                                "Рывок троса (Q2): во время подтяжки и раскрутки врага теперь накладывается полноценное оглушение (с соблюдением защиты от стана и комбо).",
                                "Hud/hei_q2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Шквал Чёрного Жнеца (R) с талантом «Приговор Контрактора»: способность теперь строго направлена в цель (клик в пустую землю не срабатывает); применение R на себя запускает прежний шквал по площади вокруг Хэя.",
                                "Hud/hei_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),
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
                                "Шура (F): базовая скорость передвижения снижена на −50 (650 → 600).",
                                "Hud/ikki_f"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Удар (Q): длительность оглушения увеличена на +0,1 с (0,625 → 0,725 с).",
                                "Hud/ikki_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Рывок (W) и Прыжок (E2): убрано оглушение при попадании (0,5 с и 1,3 с → 0 с).",
                                "Hud/ikki_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Книга · Рывок к цели (R → E): дальность применения и рывка снижена с 800 до 600 (макс. преследование 750; с белым талантом 6 — 700 / 875).",
                                "Hud/ikki_re"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ikki }),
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
                                "Небесное взыскание (R): убрано сокращение перезарядки при промахе (8 с), базовая перезарядка снижена с 30 до 25 с.",
                                "Hud/ricardo_r"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Талант Brush it Off: постоянное восстановление здоровья усилено с 0,5% до 0,75% макс. HP/с.",
                                "Hud/ricardo_e"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Стойка Среднего (F): длительность стойки снижена с 1,5 до 1 с.",
                                "Hud/ricardo_g"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Увеличено время подготовки способностей: W — с 0,08 до 0,10 с, E — с 0,06 до 0,10 с, R — с 0,08 до 0,20 с, G — с 0,10 до 0,20 с.",
                                "Hud/ricardo_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
                    new PatchGroup(
                        "Бруно Буччеллати",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/bruno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Open Zipper (F): исправлено визуальное проваливание наземных и пристенных порталов на набережных, заправке, бордюрах, склонах и возле узких препятствий Фуюки.",
                                "Hud/bruno_d"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Sticky Fingers (D): оглушённый Стенд при разрыве дистанции свыше 500 удерживается на месте не дольше 1,5 с, после чего отзывается и призывается перед Бруно.",
                                "Hud/bruno_barrier"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Независимость Бруно от Стенда: во время подготовки и действия Q, F и R Бруно сохраняет движение, взаимодействие со своими молниями/порталами на земле и применение E (не во время T); без Стенда доступны только E, Q/W во время скольжения по молнии W и обычный выход Q из портала F (после отзыва Стенда внутри портала снова доступны выходы W и E).",
                                "Hud/bruno_r"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Zipper Glide (W): после завершения поездки по молнии применение обычной Q блокируется на 0,2 с, чтобы исключить случайное нажатие Q вместо пинка WQ.",
                                "Hud/bruno_w"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),
                    new PatchGroup(
                        "Веспа",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/vespa_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Полоса Shin (心): порог зарядки повышен с 1000 до 1500.",
                                "Hud/vespa_shin"),
                        },
                        affectedLoadouts: new[] { Loadouts.Vespa }),
                    new PatchGroup(
                        "Билли Кид",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/billy_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Шесть выстрелов (G): скорость пули повышена в 1,5 раза (с 16 000 до 24 000).",
                                "Hud/billy_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),
                    new PatchGroup(
                        "Зеницу Агацума",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/zenitsu_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Скорость рывков Q, W, E, R и T повышена с 700–2100 до 1000–3000 (пороговые скорости R и финального рывка T — с 1400–2100 до 2000–3000).",
                                "Hud/zenitsu_q"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Громовое комбо (G): перезарядка снижена с 1000 до 500 с; если за 1 с ни одна молния арены не попала в героя, следующая молния гарантированно бьёт в случайного доступного героя в зоне.",
                                "Hud/zenitsu_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),
                    new PatchGroup(
                        "Мастера и Командные Печати",
                        "МАСТЕРА",
                        "cat-master",
                        "Hud/cmd_seal_1",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлен ввод Мастеров: зажатые Shift/Ctrl/Alt больше не глушат переключение и клавиши способностей (если нет отдельной привязки с модификатором), быстрое переключение обратно на героя в том же кадре или при применении по отпусканию не срывает печать, а клик по мини-иконкам на карточке Мастера сразу применяет или наводит способность."),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлены отказы в бою: завершение Снежной бури Лен больше не блокирует подготовку Мастера до конца раунда, общие печати работают во время рывка кошки Лен, благословение Иллии (F) в очереди после Геракла (R) больше не теряется, дружеские баффы и Защита печати (D) накладываются на скрытого героя, а Отложенный возврат (Q) не тратит печать по оглушённому герою.",
                                "Hud/cmd_seal_2"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Иллия — Натиск Геракла (R): Геракл теперь проходит сквозь стены и здания во время рывка и протаскивания захваченной цели (останавливаясь только у внешней границы арены).",
                                "Hud/iliya_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Лен — Снежная буря (R → R): теперь несколько Мастеров Лен в одном матче могут запускать бури одновременно — каждая пара переносится в отдельный изолированный слот снежной арены (до 6 параллельных бурь); забрать героя, уже находящегося в чужой буре, нельзя.",
                                "Hud/len_r2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Широ (F/R) и Лен (F/R): при потере опциональной цели залп Широ переключается на бросок в точку, Проекция (R) поддерживает прямое переключение предмета, отмену по ПКМ и реликвию дуэлянта в дуэли; Подмена Лен проверяет запрет переноса, выбор цели для Снежной бури игнорирует непомеченных врагов перед целью, а в режиме от первого лица Мастера заработали Снежная буря, Шар сна и печати в кошке.",
                                "Hud/len_r2"),
                        },
                        affectedLoadouts: new[] { Loadouts.Kiritsugu, Loadouts.Rin, Loadouts.Ilyasviel, Loadouts.Len, Loadouts.Shiro }),
                }),
            new PatchVersion(
                "0.6.9",
                "2026-12-15",
                "Баланс Рикардо, Веспы, Хэя, Sentry Ward и лавки Свина в Дуэли 1×1",
                new[]
                {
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
                                "Уличная серия (Q): перезарядка увеличена с 7,5 до 10,5 с.",
                                "Hud/ricardo_q"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Брутальный натиск (W): перезарядка увеличена с 11 до 14 с.",
                                "Hud/ricardo_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Watch Your Back (E): перезарядка увеличена с 11 до 14 с (рывок в точку от таланта «Brush it Off» по-прежнему 8 с).",
                                "Hud/ricardo_e"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Стойка Среднего (F): перезарядка увеличена с 18 до 30 с; барьер от недостающего здоровья теперь выдаётся только при срабатывании контратаки, а не при входе в стойку; урон контратаки снижен на 25% — при 0–4 зарядах с 1,04 до 0,78 × СИЛ, а бесплатная Watch Your Back (E) при 5–9 зарядах наносит 75% урона.",
                                "Hud/ricardo_g"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Небесное взыскание (R): перезарядка увеличена с 22 до 30 с (при промахе по-прежнему 8 с).",
                                "Hud/ricardo_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "My Hair Coupons (T): убрана стойкость к оглушению во время подготовки (круговой щит по-прежнему LVL 1 / LVL 2 при 10 зарядах); урон по площади снижен с 3,31 до 2,12 × СИЛ, бонус по отмеченной цели или при 10 зарядах — с +1,15 до +0,72 × СИЛ (итого 2,84 вместо 4,46 × СИЛ).",
                                "Hud/ricardo_t"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Жёлтый талант «Brush it Off»: восстановление здоровья теперь работает постоянно при любом уровне здоровья, но снижено с 2,5% (выше 75% здоровья) до 0,5% макс. здоровья в секунду.",
                                "Hud/ricardo_e"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
                    new PatchGroup(
                        "Веспа Крабро",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/vespa_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Красный талант «Gungnir mastery» (R): убрано самонаведение броска R по врагу (остался пробивающий бросок по прямой на 1500 с втыканием в землю); базовая перезарядка R увеличена с 16 до 20 с, минимальная — с 12 до 15 с.",
                                "Hud/vespa_t"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Жёлтый талант «Waspsting» (Tremor - Reverb): ослабление характеристик при взрыве Тремора больше не складывается в несколько независимых копий — повторный взрыв обновляет длительность и сохраняет наибольшее снижение.",
                                "Hud/vespa_tremor_reverb"),
                        },
                        affectedLoadouts: new[] { Loadouts.Vespa }),
                    new PatchGroup(
                        "Хэй",
                        "СЛУГА",
                        "cat-hero",
                        "Hud/hei_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Рывок троса (Q2): убран боевой уровень (LVL) — рекаст Q2 теперь без LVL.",
                                "Hud/hei_q2"),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),
                    new PatchGroup(
                        "Предметы",
                        "МАГАЗИН",
                        "cat-item",
                        "Hud/item_ward_sentry",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Sentry Ward: цена снижена с 1 500 до 750 зол., а восстановление запаса в лавке ускорено вдвое — с 60 до 30 с (+1 вард каждые 30 с; Observer Ward без изменений — 60 с).",
                                "Hud/item_ward_sentry",
                                affectedItems: new[] { ItemId.WardSentry }),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Даст прозрения: цена снижена на 50% — с 1 000 до 500 зол.",
                                "Hud/item_dust_of_appearance",
                                affectedItems: new[] { ItemId.DustOfAppearance }),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Каварими: дальность случайного переноса увеличена с 250–550 до 600–900 (с подбором свободного направления от стен), добавлена базовая невидимость на 1,5 с при срабатывании; исправлен сброс отбрасывания при телепорте, дым больше не срабатывает при заблокированном телепорте, добавлены звук и кольцо активации талисманов реакции.",
                                "Hud/item_kawarimi",
                                affectedItems: new[] { ItemId.Kawarimi }),
                        }),
                    new PatchGroup(
                        "Дуэль 1×1 · Лавка Свина",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/duel_squash_rain",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Мотивация коня и Конь-дизреспект: цена снижена с 10 000 до 5 000 зол.",
                                "wc3/bq-8"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Кабачковый дождь: цена снижена с 20 000 до 10 000 зол., а плотность дождя увеличена вдвое — падает в 2 раза больше кабачков (интервал спавна сокращён с 0,48 до 0,24 с).",
                                "Hud/duel_squash_rain"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Кабачковая братва: цена снижена с 20 000 до 10 000 зол.",
                                "Hud/duel_squash_squad"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Специально обученный ассасин: полноэкранное появление лица ассасина при ударе теперь показывается только его жертве.",
                                "Hud/duel_assassin_flash"),
                        }),
                }),
            new PatchVersion(
                "0.6.8",
                "2026-12-15",
                "Хэй R в невидимости, сетевое исправление брифинга 8/16 раундов и миникарты",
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
                                "Красный талант 1 «Приговор Контрактора» (R): подготовка направленной в цель версии R больше не снимает невидимость Хэя и не раскрывает эффекты/звуки начала подготовки врагам без истинного зрения (невидимость спадает только при срабатывании шквала или входа в тень; ненаправленное R по площади по-прежнему сбрасывает невидимость).",
                                "Hud/hei_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),
                    new PatchGroup(
                        "Ивент и миникарта",
                        "СИСТЕМА",
                        "cat-system",
                        "Hud/len_passive",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Событие 8-го и 16-го раундов: исправлена сетевая синхронизация брифинга — удалённые игроки теперь сразу видят живой счётчик готовности «Прочитал» и выходят из паузы синхронно с хостом без зависания."),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Миникарта и HUD: исправлен обход треугольников 2D-векторного рендера (на миникарте снова видны зона захвата, кольца баз, пинги и мировые маяки), а перетаскивание камеры по северу Фуюки больше не перебрасывает обзор в пещеру дуэли 8-го раунда."),
                        }),
                }),
            new PatchVersion(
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
                }),

            new PatchVersion(
                "0.6.6",
                "2026-12-15",
                "Личная реликвия и заряды порталов Бруно, правки Рикардо",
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
                                PatchChangeKind.New,
                                "Добавлена личная реликвия Бруно (10 000 з. в лавке базы): при получении выдаёт +1 жёлтое и +1 красное очко талантов и открывает комбо G «МЫ ТОЖЕ ОДНИ ПРИДЁМ» в раундовом режиме.",
                                "Hud/item_bruno_relic",
                                affectedItems: new[] { ItemId.BrunoRelic }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлены случаи получения двойного (1,6×–2×) урона и стаков дебаффов по Бруно и Sticky Fingers: единое 50/50 распределение теперь учитывает смешанный блок барьера D + пробитие и дружественный урон («Свинья Судьбы»), стаки Горения, Тремора, Кровотечения и меток молний консолидированы в общий пул без дублирования от AoE, исключены столкновение Бруно с собственным Стендом и двойной удар об стену/проп, а также двойные срабатывания от возврата R2 Веспы, теневого E Ли Шувэня, комбо G Лэй Хэна, осколков машин Стальной Биты, Q/W/R Билли, R Рикардо, бросков W/выхода R Хэя и пинка W Бруно.",
                                "Hud/bruno_barrier"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Open Zipper (F): переведена на систему зарядов, равную максимуму порталов (3 заряда базово, 4 с белым талантом «Глубокий карман»; восстановление 6 с за заряд, задержка между применениями 0.25 с). Срабатывание «ZIPPER MINE» также расходует 1 заряд F.",
                                "Hud/bruno_d"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Талант «Free taxi»: повторные клики ПКМ по порталу во время подхода больше не отменяют вход союзника; союзники также могут заходить в порталы через A-клик (как сам Бруно) и видят подсветку порталов при наведении или прицеливании атакой.",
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
                                PatchChangeKind.Nerf,
                                "Стойка Среднего (F): перезарядка увеличена с 15 до 18 с.",
                                "Hud/ricardo_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Небесное взыскание (R): убрана неуязвимость с Рикардо и со схваченной жертвы в полёте и при падении — вместо неё Рикардо получает круговую защиту LVL 2 (360°), которую пробивают способности выше уровнем и обходят направленные в цель способности; жертву можно атаковать прямо в воздухе.",
                                "Hud/ricardo_r"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ricardo }),
                }),

            new PatchVersion(
                "0.6.5",
                "2026-12-14",
                "Новый Слуга Бруно Буччарати, баланс Хэя, Стальной Биты, Рикардо и Поле Тосаки Рин (кд 70/60 с, проламывание стены)",
                new[]
                {
                    new PatchGroup(
                        "Бруно Буччарати",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/bruno_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Новый играбельный Слуга — Бруно Буччарати со Стендом Sticky Fingers. Базовые характеристики: 2000 здоровья, 52 силы, 66 ловкости, 54 интеллекта, 330 скорости передвижения и 0% магического сопротивления, а его Стенд является отдельным юнитом с 40% магического сопротивления и общим запасом здоровья с Бруно. Пока Стенд активен, автоатаки наносит именно Sticky Fingers (в пределах поводка), а сам Бруно бьёт вручную только когда Стенд не призван. При попадании по обоим одним умением по площади урон делится пополам между ними; направленные и скользящие атаки наносят урон только первому задетому. Если Стенд оглушён, Бруно сохраняет движение и предметы; при разрыве дистанции свыше 500 Стенд перелетает к Бруно (после оглушения — отзывается и призывается перед ним). Все телепорты переносят обоих вместе.",
                                "Hud/bruno_portrait",
                                isPortrait: true),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность Q «ZIPPER ARM» (LVL 1, подготовка 0,22 с, перезарядка 9 с, дальность 950): Sticky Fingers появляется перед Бруно, расстёгивает руку молнией и запускает кулак по прямой (скорость 2100). При попадании наносит 1,15 × ЛОВ магического урона, стремительно притягивает врага перед собой (скорость 2600), дополнительно наносит 0,95 × ЛОВ урона и подбрасывает на 1 с (обездвиживание 1,05 с — запрещает ходьбу и перемещение рывками без оглушения). Если Бруно находится в радиусе 450 от связанной молнии F, можно применить Q векторно от любого другого связанного портала — Стенд выстрелит рукой в ближнюю молнию, выпустит кулак из выбранной дальней по заданному вектору и вытянет пойманного врага через порталы прямо к себе.",
                                "Hud/bruno_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность W «ZIPPER GLIDE» (LVL 1, подготовка 0,22 с, перезарядка 12 с): Sticky Fingers бьёт по земле перед Бруно и прокладывает от его позиции в выбранном направлении молнию фиксированной длины 1050 на 10 с, за которую Бруно сразу цепляется и стремительно мчится вперёд (скорость 2150). В любой момент рывка доступны Q (пинок вперёд с отрывом от молнии: 1,6 × ЛОВ магического урона, подбрасывание 0,9 с и обездвиживание 0,95 с без оглушения — открывает окно под T; без нажатия Q в конце молнии Бруно просто останавливается) и W (резкий разворот обратно, до 2 раз за рывок). Пока молния стоит, по ней можно ездить повторно кликом ПКМ (либо через A-клик в настройках управления; КД заезда 0,9 с).",
                                "Hud/bruno_w"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность E «ZIPPER SPLIT» (LVL 2, подготовка 0,06 с, перезарядка 12 с): Бруно расстёгивает собственное тело пополам и стремительно проскальзывает на 360 (скорость 1350) сквозь юнитов под круговой защитой LVL 2 (работает даже при оглушении Стенда; пробивается атаками LVL 3 и выше). Проход сквозь вражеского героя или Мастера наносит 0,75 × ЛОВ магического урона и оставляет 3 живых разрыва-молнии на теле на 2,4 с (замедление -25%). Успешное уклонение сокращает перезарядку E на 2,5 с, восстанавливает 20% барьера D со сбросом задержки регенерации и также оставляет 3 разрыва на атакующем в радиусе 320. Повторное нажатие E («Расстегнуть!», радиус 1050) либо истечение таймера последовательно взрывает все 3 разрыва с задержкой 0,1 с между взрывами (LVL 2, 3 × 0,6 = 1,8 × ЛОВ магического урона суммарно, замедление бега -40% и рывков -45% на 1,6 с; снимается развеиванием).",
                                "Hud/bruno_e"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность D «STICKY FINGERS» (LVL 1, сектор 180° спереди, прочность 25% макс. здоровья): описывает работу Стенда, а при активации призывает Sticky Fingers перед Бруно и поднимает передний барьер. Пока барьер активен, Бруно не может двигаться, атаковать, применять другие способности или предметы (отпускается повторным D или S). Атаки спереди уровня LVL 1 и ниже игнорируют оглушение и эффекты, но наносят урон по барьеру; атаки уровня LVL 2 и выше наносят урон по барьеру и одновременно пробивают защиту с оглушением и эффектами. Барьер не снимается оглушением Стенда и медленно восстанавливается (6% макс. барьера/с), если Бруно не получает урон хотя бы 4 с.",
                                "Hud/bruno_barrier"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность F «OPEN ZIPPER» (подготовка 0,26 с, перезарядка 6 с, дальность 500): Sticky Fingers бьёт по земле или стене и открывает молнию (до 3 одновременно; новая сверх лимита закрывает самую старую; макс. радиус связи 2000 — при выборе позиции отображаются радиусы связи остальных порталов с подсветкой соединения, а над изолированным порталом виден крестик для команды Бруно). Нажатие ПКМ по молнии (либо A-клик, если включено в настройках управления) заставляет Бруно подойти и залезть внутрь (перезарядка входа 7 с). Внутри Бруно скрыт до 3 с и выбирает один из 3 вариантов выхода: Q — просто вылезти, W — направленный апперкот Sticky Fingers (1,9 × ЛОВ, подбрасывание 1,05 с и обездвиживание 1,15 с без оглушения), E — направленный захват Sticky Fingers и утягивание врага обратно в портал входа (1,6 × ЛОВ, оглушение 0,45 с).",
                                "Hud/bruno_d"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность R «ARI RUSH» (LVL 2, подготовка 0,16 с, перезарядка 22 с): короткий стремительный рывок Sticky Fingers вперёд (дальность 440, скорость 1950), который активируется при контакте с первым задетым врагом. Стенд удерживает цель и за 1,74 с проводит серию из 12 ударов (3 × ЛОВ суммарно), проталкивая врага вперёд и продвигаясь следом при каждом успешном толчке, а в конце наносит апперкот (1,5 × ЛОВ, подбрасывание 1,05 с и обездвиживание 1,05 с без оглушения), сразу открывая окно под T. Подчиняется правилам столкновений LVL 2, не прерывает комбо и умения со стойкостью к оглушению, прерывается развеиванием или оглушением Бруно либо Стенда.",
                                "Hud/bruno_r"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Способность T «ZIPPER SLAM» / «ARRIVEDERCI» (LVL 2 → LVL 3 на 3 зарядах): ищет подброшенного врага в радиусе 550 вокруг Стенда Sticky Fingers (или вокруг Бруно, если Стенд отозван) и автоматически выбирает ближайшего — Sticky Fingers бьёт сверху и вбивает цель в землю на том же месте (2,2 × ЛОВ магического урона, оглушение 0,7 с, КД 7 с). Каждое применение даёт бессрочный заряд раунда (сброс в начале раунда). На 3 зарядах T заменяется на «ARRIVEDERCI» (радиус 600 вокруг Стенда, КД 14 с): Бруно уходит под землю через молнию, под врагом открывается молния, и Sticky Fingers 3 с проводит серию из 18 ударов снизу вверх (4,5 × ЛОВ суммарно), пока Бруно медленно поднимается; в конце Бруно произносит «Arrivederci!» и Стенд выбивает врага на 500 (4 × ЛОВ, оглушение 0,55 с), а при смертельном ударе тело цели разрывается молниями на куски.",
                                "Hud/bruno_arrivederci"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Комбо G «МЫ ТОЖЕ ОДНИ ПРИДЁМ» (LVL 4, КД 240 с, раз за раунд): Sticky Fingers совершает стремительный рывок вперёд (дальность 780, скорость 2450). При попадании по вражескому герою Стенд проводит короткую серию из 10 ударов за 1,4 с (1,6 × ЛОВ, не добивает) с близкой боковой камерой, после чего мощным ударом отправляет жертву на 950 (1 × ЛОВ) к Мисте, Наранче и Аббаккио, плавно переводя камеру в сцену избиения бандой (23 пинка по 0,24 × ЛОВ, финишер 2,88 × ЛОВ — всего 11 × ЛОВ магического урона и оглушение 0,55 с; сам Бруно освобождается сразу после запуска).",
                                "Hud/bruno_g"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Белые таланты Бруно (1–8, без сокращения перезарядок): «Хладнокровие капо» (+10 Ловкости), «Удлинённая молния» (+200 дальности, +400 скорости и +0,35 × ЛОВ урона попадания Q), «Скольжение по шву» (+250 длины дорожки, +350 скорости рывка и +0,4 × ЛОВ урона пинка W → Q), «Чистый разрез» (+90 дальности проскока E, +0,45 × ЛОВ урона и +0,6 с замедления E2), «Воля лидера» (+200 макс. здоровья и +25 скорости передвижения), «Несокрушимый барьер» (+10% макс. здоровья к прочности и +3%/с к восстановлению барьера D), «Глубокий карман» (+1 макс. портал F, +400 к дальности связи порталов и +0,35 × ЛОВ к урону выходов F → W и F → E) и «Ари-Ари!» (+15% к урону R; +150 к радиусу поиска и +0,4 × ЛОВ к урону T и финишера Arrivederci).",
                                "Hud/bruno_stand_emblem"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Жёлтые и красные таланты Бруно (и отдельный мини-индикатор зарядов входа в портал под полосой здоровья, видимый только Бруно). Жёлтые: «Are you prepared?» — после захвата F → E жертву избивают внутри портала (8 × 0,25 × ЛОВ) и выплёвывают (1,6 × ЛОВ) высоким подбросом под T; «Free taxi» — союзные герои могут заходить в порталы Бруно с личной перезарядкой 20 с (только вход/выход, до 3 с внутри); «Unzip your ass» — попадания способностей Бруно и Стенда оставляют на враге разрезающие метки молний (R и Arrivederci по 5, E2 — 3 отдельные по 1 за каждый разрыв, Q/W/T и F → W/E по 1, G и автоатаки — 0), которые взрываются вместе при удалении от Бруно на 600 и дальше, но только если новые метки не накладываются хотя бы 0,5 с (0,5 × ЛОВ маг. урона за метку, длительность 12 с, развеиваются); «ZIPPER MINE» — повторное F по порталу с врагом (с любой дистанции и изнутри портала, требует и расходует КД F) наносит 1,6 × ЛОВ урона, зажимает врага по пояс с оглушением на 1,5 с и удаляет портал, безопасно выбрасывая Бруно и союзников внутри. Красные: «Old opezdal memories» — свободный выход Q/W/E в любой проходимой точке в радиусе 1000 от связанных порталов (с открытием временного разлома), 2 заряда входа в портал, +1 с нахождения внутри (4 с) и защита начатого входа от прерывания оглушением; «Random bullshit go» — применение всех не-телепортационных предметов из портала от портала у курсора, невидимость порталов (раскрываются истинным зрением), +200 дальности установки (700) и перенаправление союзных снарядов (включая снаряды Бруно) через порталы на стенах в портал под курсором Бруно (пока он в портале) либо в ближайший связанный портал с сохранением направления.",
                                "Hud/bruno_d"),
                        },
                        affectedLoadouts: new[] { Loadouts.Bruno }),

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
                                "Красный 1 «Несломленный дух»: бонус Силы снижен (2.5 → 2 за 10 Духа; до +30 Силы при 150 Духа), максимальное магическое сопротивление на полном Боевом Духе снижено (15% → 10%), контратака T «НЕ УПАЛ» срабатывает при получении вражеского урона от 75 (минимум 75 урона).",
                                "Hud/metal_bat_t"),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),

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
                                "F «СТОЙКА СРЕДНЕГО» и Красный 1 «The Family»: порог прямого урона для срабатывания контратаки приведён к ≥ 75.",
                                "Hud/ricardo_f"),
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
                                PatchChangeKind.Adjust,
                                "R с красным талантом «Тень Контрактора»: внешнее кольцо поиска теперь постоянно на радиусе 1000 сразу при входе в тень; на старте выхода автоматически электризует проводящие объекты только в радиусе 450 (на 5 с) и подтягивает все уже наэлектрилизованные объекты в радиусе 1000. Исправлена ошибка, из-за которой запущенные объекты преследовали врага — теперь они летят линейно один раз в точку носителя.",
                                "Hud/hei_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Время жизни воткнутых электрических кинжалов снижено (16 → 7 с), а урон прямого попадания брошенного кинжала (A + ЛКМ) снижен (1.0 → 0.5 × ЛОВ).",
                                "Hud/hei_d"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Длительность электризации проводящих объектов карты: 5 с от Красного R и 6 с от всех остальных источников (Q/Q2/W, кинжалы, E «Теневой двойник»).",
                                "Hud/hei_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Воздушный залп W + F (Жёлтый талант 4 «Сеть клинков») выделен в отдельную способность «Залп клинков» с собственной независимой перезарядкой 30 с; перезарядка наземной F «Стальная паутина» увеличена (25 → 30 с).",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Убран запрет на телепортацию и «Короткий перенос» (W-печать Мастера) у F «Стальная паутина» и воздушного захвата Красного W «ГРОЗА ЧЛЕНОВ» (запрет остаётся только на тросе Q).",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "W «Я вижу неотсосанные члены?!»: урон падения SS снижен (3.45 → 2.75 × ЛОВ), урон Красного таланта 2 «ГРОЗА ЧЛЕНОВ» снижен (0.94/1.96 → 0.78/1.58 × ЛОВ).",
                                "Hud/hei_w"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "G «Ночь Чёрного Жнеца»: убрана изоляция обзора (враги сохраняют общий обзор союзников, вардов, базы и зоны); срез радиуса обзора вражеских героев до 900 сохранён.",
                                "Hud/hei_g",
                                affectedItems: new[] { ItemId.HeiRelic }),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),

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
                                "F «Поле Тосаки»: перезарядка увеличена (28 → 70 с; с Улучшением Мастера — 60 с); снят запрет на телепортацию и скачки из барьера; вражеский рывок или снаряд с превосходящим боевым уровнем (> LVL 2, улучш. > LVL 3) теперь проламывает часть стены, открывая брешь для свободного выхода, рывков и снарядов; союзный барьер перекрашен в сине-бирюзовый цвет, чтобы чётко отличаться от вражеского красного.",
                                "Hud/rin_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Rin }),
                }),

            new PatchVersion(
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
                }),
            new PatchVersion(
                "0.6.3",
                "2026-12-08",
                "Добавлены Рикардо, Билли Кид и Хэй, хотфикс Часов Данте, сброс Разрушения Ли Шувэня при смерти, новые предметы и правки Зеницу, Икки, Веспы, Лэй Хэна и Стальной Биты",
                new[]
                {
                    new PatchGroup(
                        "Рикардо",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/ricardo_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Новый Слуга — Рикардо, Большой брат Среднего. У него 2100 здоровья, 25% базового магического сопротивления, собственная 3D-модель, 17 анимаций, эффекты из WC3 и озвучка. Пассивная D «КНИГА МЕСТИ» за каждые 200 урона по Рикардо или союзным героям в радиусе 600 даёт заряд Мести (до 10, +2 Силы за заряд) и отмечает атакующего на 25 с. Чем больше зарядов, тем ярче светятся татуировки Рикардо. Остальная модель сохраняет свой цвет. Метка или 10 зарядов усиливают способности. Попадания накладывают кровотечение (до 10 зарядов на 9 с, 0,15 × Силы магического урона за заряд при применении врагом способностей).",
                                "Hud/ricardo_f"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Базовые способности: Q «УЛИЧНАЯ СЕРИЯ» (LVL 1, перезарядка 7.5 с) — серия повторных ударов с выпадом (2 удара, 3 при 5+ зарядах; оглушает только финальный отбрасывающий пинок с уроном и оглушением при ударе о стену); W «БРУТАЛЬНЫЙ НАТИСК» (LVL 1, перезарядка 11 с) — управляемый рывок-захват с 3 ударами, замедлением и усиленным финалом по Метке; E «WATCH YOUR BACK» (LVL 2, перезарядка 11 с) — направленный в цель рывок за спину сквозь препятствия (без оглушения на первом ударе), а по Метке или на 10 зарядах — второй удар с оглушением, отбрасыванием и уроном о стену.",
                                "Hud/ricardo_q"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Стойка и ультимативные способности: F «СТОЙКА СРЕДНЕГО» (LVL 2, перезарядка 15 с) — барьер от недостающего здоровья (18%, мин. 140), очищение, остановка рывка атакующего на контакте с удержанием до удара (из которого можно выйти W-печатью Мастера) и контратака по шкале Мести (0–4: слабый ответный рывок, 5–9: бесплатная E с оглушением, 10: бесплатная T; по отмеченному врагу — дополнительное оглушение и полный сброс перезарядки F); R «НЕБЕСНОЕ ВЗЫСКАНИЕ» (LVL 2, перезарядка 22 с, при промахе 8 с) — управляемый захват с полётом в небо и ударом по площади; T «MY HAIR COUPONS» (LVL 3, перезарядка 30 с) — удар по земле в радиусе 460 под круговой защитой LVL 3 и стойкостью к оглушению во время подготовки (оглушение 0,3 с, по Метке или на 10 зарядах — 1 с).",
                                "Hud/ricardo_t"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Комбо G «COMPLETE AND TOTAL EXTERMINATION» (LVL 4, раз за раунд с реликвией «Книга мести») сразу даёт 10 зарядов Мести и включает музыку. Рикардо захватывает врага рывком и бросает его при повторном нажатии G или через 2 с. Бросок оглушает первого врага на пути на 1,6 с. Затем Рикардо накапливает энергию на земле и прыгает к месту падения жертвы. От захвата до удара при приземлении Рикардо защищён от оглушения, а жертва не может двигаться самостоятельно или применить «Короткий перенос» (W Мастера).",
                                "Hud/ricardo_t2",
                                affectedItems: new[] { ItemId.RicardoRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Белые таланты Рикардо дают простые усиления. «Толстая кожа» даёт +200 здоровья, «Тяжёлые костяшки» +10 Силы, «Уличная поступь» +30 скорости передвижения, «Рваные удары» +1 заряд кровотечения. «Железная стойка» усиливает барьер F с 18% до 26% недостающего здоровья и повышает его минимум со 140 до 220. «Неутомимый боец» добавляет 0,15 × Силы к каждому удару Q и W. «Долгая обида» продлевает Метку мести на 8 с и удержание 10 зарядов на 3 с. «Сокрушительный вбив» даёт +35% урона и +0,25 с оглушения при ударе о стену на Q, E и G.",
                                "Hud/ricardo_bleed"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "С жёлтым талантом «Vengeance» оглушение Рикардо или прерывание подготовки сразу отмечает обидчика и даёт +2 заряда Мести. По отмеченным врагам урон выше на 20%, а зарядов кровотечения вдвое больше. «Don't Resist and Accept Your Punishments» продлевает серию Q до 3 / 4 / 5 ударов при 0–4 / 5–9 / 10 зарядах. «Brush it Off» восстанавливает 2,5% максимального здоровья в секунду, пока у Рикардо больше 75% здоровья, и открывает рывок E в точку сквозь стены с перезарядкой 8 с. «Strict Rules» позволяет в начале раунда (во время закупа и первые 15 с) выбрать один из пяти запретов Кодекса Среднего и тайно назначить время активации (не раньше чем через 10 с), а пока Рикардо мёртв — заранее назначить правило на следующий раунд. Нарушитель получает штраф, а к врагу-нарушителю Рикардо может 1 раз мгновенно перенестись через A на расстоянии до 700.",
                                "Hud/ricardo_strict_face"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Можно выбрать один красный талант. «The Family» заменяет D на «БРАТАААН!» и даёт 1 с охраны союзника. Рикардо переносится к нему, отталкивает в сторону, принимает удар на себя и при 10 зарядах бесплатно контратакует с помощью F. Пассивно получает вдвое больше зарядов от союзников, принимает 10% их урона и получает +20 Силы рядом со всей командой.",
                                "Hud/ricardo_family"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "«The Middle» заменяет D на «TATOOS OVERLOAD». Рикардо сразу получает 10 зарядов Мести. На 8 с перегрузки он получает +15% магического сопротивления, заряды не спадают, а скорость перезарядки предметов и способностей героя и Мастера удваивается. Затем наступает истощение на 5 с. Пассивно на врага можно наложить до 3 Меток мести. Главный обидчик прошлого раунда получает 3 бессрочные Метки.",
                                "Hud/ricardo_tattoo"),
                        },
                        new[] { Loadouts.Ricardo }),
                    new PatchGroup(
                        "Билли Кид",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/billy_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен новый играбельный Слуга — Билли Кид: дальнобойные атаки, барабан револьвера на 6 патронов справа от полоски здоровья, переключатель D «Запас пуль» (усиливает Q, W, E и R; базовые атаки патроны не расходуют) и перезарядка F.",
                                "Hud/billy_bullets_to_spare"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Q «Коварный выстрел» (LVL 1, подготовка 0.28 с): векторное направление первого рикошета и авто-рикошеты с D. W «Осколочный выстрел» (LVL 1, подготовка 0.35 с, КД 10 с): векторный разлёт 6 видимых дробинок (65°) от земли, стен или объектов; с D — урон от макс. здоровья и оглушение 0.3 с за каждую попавшую дробинку (до 0.9 с). Весь урон умений Билли целиком масштабируется от Ловкости без базового урона.",
                                "Hud/billy_triple_shot"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "E «Отскок» (КД 10 с; базово останавливается о стены; LVL 1 веер под D), R «Полдень» (LVL 2, КД 30 с, сужающийся конус) и комбо G «Шесть выстрелов» (LVL 3, отскок с перезарядкой, вид от первого лица с револьвером, обзор врагов сквозь стены и до 6 глобальных 3D-выстрелов с попаданиями в голову ×1.3 и 6-м выстрелом ×1.5).",
                                "Hud/billy_combo",
                                affectedItems: new[] { ItemId.BillyRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Белые таланты Билли (1–8): «Удлинённый ствол» (+100 к дальности Q и W), «Тяжёлая пуля» (+0.35 × ЛОВ к основному урону Q и +0.2 × ЛОВ к рикошетам), «Ловкие руки» (+8 Ловкости), «Орлиный глаз» (+300 к дальности обзора), «Роковой полдень» (+0.4 × ЛОВ к базовому урону R и +15% перевода в чистый урон под D, до 30%), «Защитный отскок» (щит LVL 1 на 360° на время отскока E), «Счастливая монета» (+100 макс. здоровья и +30 скорости) и «Затяжной прицел» (+1.5 с длительности баффа E и +10 ЛОВ, +10 → +20 при базовых +10 ЛОВ на E).",
                                "Hud/billy_trickshot"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Жёлтые таланты Билли: «Заначка» (F сокращает КД всех умений на 6 с и даёт 600 скорости передвижения с невосприимчивостью к замедлениям скорости на 2 с), «Искусство побега» (E проходит сквозь стены, а попадание усиленного E ограничивает обзор цели до 200 на 1.5 с), «Громовержец» (открывает T: КД 40 с, оглушение 0.5 с за пулю и −7.5% маг. сопротивления за попадание, до −22.5%) и «Разыскивается» (выбор цели награды в верхней панели, плакат WANTED, чутьё сквозь туман, +1500 золота Билли, +750 союзникам, барьер 500 и +30% скорости на 10 с).",
                                "Hud/billy_highnoon"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Красный талант 1 Билли — «Глазами стрелка»: навсегда переводит Билли в режим от первого лица без чёрно-белого фильтра от G с разделённым интерфейсом (способности слева, инвентарь и лавка справа, мини-карта сверху слева, индикатор патронов и скорости у прицела с переключением на карточку справа в настройках), кругом общей дальности Q/W на земле, отображением здоровья и эффектов над врагами, индикацией прицела вне дальности Q, прыжками через низкие предметы и с открытых уступов на доступную площадку, распрыжкой (до 500 скорости с револьвером и до 750 с ножом; получение любого урона полностью сбрасывает набранную скорость распрыжки) и отдельной вкладкой «Настройки → От 1-го лица» (WASD + Пробел, Q — револьвер/нож с 7 моделями ножей включая Боуи и Тычковые, руками в перчатках, звуками и осмотром/вращением на F; нож даёт +70 скорости и удары в ближнем бою без траты патронов и КД Q/W: ЛКМ — быстрый взмах на 40 урона с КД 0.42 с, ПКМ — тяжёлый удар на 80 урона и 120 в спину с КД 0.85 с, переключение обратно на револьвер и применение способностей заблокированы до окончания КД удара ножом; с револьвером: ЛКМ — мгновенный 3D-выстрел Q без рикошета с КД 0.45 с и сниженным на 40% уроном за 1 патрон с попаданием в голову ×1.35, ПКМ — ускоренный бесплатный усиленный W с подготовкой 0.16 с и сниженным на 20% уроном, Shift — направленный отскок E, R — перезарядка 2 с с внутренним КД «Заначки» 10 с, E — «Полдень», T и G на прежних клавишах, D всегда активна, кирпичи летят по взгляду, Alt освобождает курсор).",
                                "Hud/billy_bullets_to_spare"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Красный талант 2 Билли — «Быстрая рука»: полностью убирает время подготовки Q (0.28 → 0 с) и W (0.35 → 0 с, скорость основной пули +75%: 2000 → 3500; для баланса урон W снижен на 20%, а оглушение усиленных дробинок D — с 0.3 до 0.2 с за попадание, до 0.6 с); позволяет применять E прямо на врага в радиусе 750 (область видна кругом, враг под курсором подсвечивается золотом и прицелом) — Билли отскакивает от цели и встаёт в огневую стойку на 6 выстрелов (до 4 с; выход после 6-го выстрела, движением, остановкой, контролем или R / T / G), в которой Q стреляет без перезарядки, летит прямо без рикошета, не тратит патроны D и наносит 70% от основного урона; подготовка и удержание R «Полдень» больше не сбиваются обычным оглушением (прерываются только сильным оглушением, безмолвием или гибелью; во время оглушения залп нельзя спустить досрочно, но он выстрелит по завершении).",
                                "Hud/billy_trickshot"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Баланс Билли: снижен урон W (основная пуля 2.25 → 1.85 × ЛОВ, дробинка 1.60 → 1.30 × ЛОВ, бонус от макс. здоровья под D 3% → 2.5%) и R (базовый множитель 2.90 → 2.40 × ЛОВ, макс. ×4: 11.6 → 9.6 × ЛОВ); в режиме от 1-го лица выстрел ЛКМ (Q) усилен (0.50 → 0.60× от обычной Q), W готовится быстрее (0.35 → 0.16 с), но наносит на 20% меньше урона, предел скорости распрыжки снижен на 100 (600 → 500 с револьвером, 850 → 750 с ножом), а патроны и скорость по умолчанию отображаются прямо под прицелом.",
                                "Hud/billy_highnoon"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Комбо G «Шесть выстрелов» переработано против расстрела в упор: задержка между выстрелами увеличена (0.42 → 0.55 с), базовый множитель снижен (3.80 → 3.40 × ЛОВ), урон теперь масштабируется с дистанцией от 50% вблизи (≤ 600) до 100% на снайперской дистанции (≥ 1800) с индикатором процента урона над прицелом; попадания в корпус больше не оглушают (0.20 → 0 с), а попадания в голову оглушают на 0.35 с (вместо 0.50 с) только с расстояния ≥ 1000 и не чаще раза в 1.5 с по одной цели.",
                                "Hud/billy_g",
                                affectedItems: new[] { ItemId.BillyRelic }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Вкладка «Настройки → От 1-го лица»: добавлен переключатель управления Мастером от первого лица (печати Q/W, «Выстрел Истока» Кирицугу и «Натиск Геракла» Иллии наводятся по прицелу; Alt + клавиша применяет способность на себя — например, орбиту мечей Широ; кошка Лен управляется от первого лица через WASD и атакует по ЛКМ), переключатель переноса мини-карты в нижний левый угол и исправление нажатий с зажатым Alt на кнопки Талантов, Грааля, Лавки и интерфейса.",
                                "Hud/billy_bullets_to_spare"),
                        },
                        affectedLoadouts: new[] { Loadouts.Billy }),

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
                                "Базовая ловкость снижена (70 → 62); время до взрыва метки D увеличено (0.3 → 0.4 с); базовый множитель урона метки D снижен на 25% (1.75 → 1.3125 × ЛОВ, 1.5625 с Белым 4).",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Перезарядка Q, W и E увеличена (15 → 20 с; 17.5 с с талантами); боевой уровень R и T снижен с LVL 3 до LVL 2 (LVL 1 → LVL 2 на полном заряде).",
                                "Hud/zenitsu_r"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Красный 2 «Бесконечный гром»: убрано микрооглушение с молнии при взрыве метки D; пассивное восстановление заряда теперь добавляет +0.1/с к базовым +0.1/с (итого +0.2/с вместо 0.25/с); радиус появления громового круга снижен до 1000, добавлено ограничение радиуса клика 1000 с кольцом дальности вокруг Зеницу (видно только ему), активация круга по умолчанию перенесена на атаку (A) с переключением на ПКМ по правой кнопке на иконке D, а сокращение перезарядки умений снижено (3 → 1.5 с).",
                                "Hud/zenitsu_f"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Жёлтый 2 «Форма молнии»: исправлен перехват векторного отскока на Q/E/R — обычные нажатия, QuickRelease и наведение сквозь стену проходят препятствия насквозь, а отскок срабатывает только при явном отведении курсора от стены.",
                                "Hud/zenitsu_e"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Особенность героя (D): пассивное восстановление заряда +0.1/с в бою; прерванные во время подготовки способности (Q, W, E, F, R, T) не уходят на перезарядку и возвращают заряд; каждая единица накопленного заряда даёт +5 к скорости передвижения.",
                                "Hud/zenitsu_d"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Громовой танец (T, дальний режим): перед 0.5 с паузой финала Зеницу повторно наводится на текущую позицию видимой цели.",
                                "Hud/zenitsu_t"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Максимальная скорость рывков Q, W, E, R и T снижена до 3800.",
                                "Hud/zenitsu_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Громовое комбо (G): случайные молнии на арене теперь оглушают на 0.1 с; полёт больше не даёт обзора врагов сквозь туман войны и не открывает область в небе, а во время пролёта G → Q Зеницу раскрывается врагам на карте и миникарте сквозь туман войны.",
                                "Hud/zenitsu_g"),
                        },
                        affectedLoadouts: new[] { Loadouts.Zenitsu }),

                    new PatchGroup(
                        "Предметы",
                        "МАГАЗИН",
                        "cat-economy",
                        "Hud/item_doom_shroom",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен предмет «Кабачок» из Plants vs. Zombies (базовая лавка — 5000 з., синий тир Чёрного рынка — 3750 з., КД 20 с, расходуется, складывается в стопку): высаживается на землю (дальность 450, виден врагам, без обзора, 120 с); заметив врага в радиусе 320, оборачивается с реакцией «Хм?!» (0.8 с), приседает (0.45 с), взлетает (0.5 с) и падает (0.28 с, до 420); прямое попадание (125) впечатывает врага в блин (LVL 2, 1000 маг. урона, оглушение 1.8 с), по краю (240) — 400 урона и оглушение 0.8 с.",
                                "Hud/item_squash",
                                affectedItems: new[] { ItemId.Squash }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен предмет «Калейдоскоп» из WC3 jo_fbt (базовая лавка — 5000 з., синий тир Чёрного рынка — 3750 з., КД 70 с): мгновенно отмечает текущую позицию героя, увеличивает получаемый урон на +15% в течение 3 с, а по истечении времени снимает оглушение и возвращает героя в отмеченную точку.",
                                "Hud/item_kaleidoscope",
                                affectedItems: new[] { ItemId.Kaleidoscope }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен предмет «Пиво» в Чёрный рынок Кирицугу (фиолетовый тир — 2000 з., КД 30 с, расходуется после применения с сохранением КД на герое): мгновенно заполняет до максимума уникальный ресурс героя (заряд Зеницу, Син Веспы, Гармонию/Разрушение Ли Шувэня, барабан обычных патронов Лэй Хэна, Боевой дух Металлической Биты, барабан Билли).",
                                "Hud/item_craft_beer",
                                affectedItems: new[] { ItemId.CraftBeer }),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлен предмет «Взрывной гриб» из WC3 jo_fbt (базовая лавка — 5000 з., синий тир Чёрного рынка — 3750 з.): пассивно при смерти героя расходуется и ставит растущий гриб с задержкой 3 с — взрыв наносит 1600 маг. урона и 2 с оглушения в радиусе 500 (500 урона и 1 с оглушения в кольце 500–1100); убран лишний эффект попадания на врагах.",
                                "Hud/item_doom_shroom",
                                affectedItems: new[] { ItemId.DoomShroom }),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Часы Данте: стоимость увеличена (6000 → 10000 з.), перезарядка увеличена (30 → 90 с), теперь снимаются лёгким развеиванием.",
                                "Hud/item_dante_clock",
                                affectedItems: new[] { ItemId.DanteClock }),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Свиной кирпич (цель): попадание теперь накладывает лёгкое развеивание (снимает с цели базовые усиления).",
                                "Hud/item_pig_brick",
                                affectedItems: new[] { ItemId.PigBrick }),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Шаг в тень: задержка исчезновения увеличена (0.5 → 1 с).",
                                "Hud/item_vanish_step",
                                affectedItems: new[] { ItemId.VanishStep }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Меч Зельретча больше не сбрасывает перезарядку другого Меча Зельретча.",
                                "Hud/item_zelretch_sword",
                                affectedItems: new[] { ItemId.ZelretchSword }),
                        }),

                    new PatchGroup(
                        "Иллиясфиль фон Айнцберн",
                        "МАСТЕР",
                        "cat-master",
                        "Hud/iliya_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Благословение Иллии (F): длительность изменена (30 → 15 с базово, 25 с с улучшением), бонус урона снижен (15% / 25% → 10% / 20%), а +1 боевой LVL теперь даётся только с Улучшением Мастера.",
                                "Hud/iliya_f"),
                        },
                        affectedLoadouts: new[] { Loadouts.Ilyasviel }),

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
                                "Прыжок (E → E): удар при приземлении больше не проверяет защиту цели — проходит сквозь фронтальный блок, как Q.",
                                "Hud/ikki_e"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный 2 «Итто Расэцу»: проклятие больше не запрещает лечение.",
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
                                PatchChangeKind.Nerf,
                                "Очки Разрушения (и заряженный рывок D) теперь сбрасываются до 0 при смерти; при выживании в раунде по-прежнему сохраняются.",
                                "Hud/li_shuwen_d_destruction"),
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
                                "Манг (望): бонус +1 LVL за стак теперь действует только на способности Веспы и не повышает LVL предметов.",
                                "Hud/vespa_mang"),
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
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Красный талант «Lei Heng» — Shin (心): убран бонус +1 LVL к способностям.",
                                "Hud/lei_heng_shin"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Красный талант «Tiantui Star [天退星]»: лимит стаков Burn увеличен на +5 (20 → 25).",
                                "Hud/lei_heng_savage_ammo"),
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
                                "Базовое здоровье снижено (2300 → 2000); Белый 1 «Тяжёлый сплав»: бонус к макс. здоровью изменён (+200 → +150; итого 2150 HP, +10 Силы сохранено).",
                                "Hud/metal_bat_d"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "W «Использование окружения» и подброшенные от R объекты больше не работают как щиты базово; с талантом «Король подачи» (Белый 7) получают щит LVL 1 (вместо LVL 2).",
                                "Hud/metal_bat_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Жёлтый 2 «Тяжёлый мяч» (D): применение теперь мгновенно откатывает Q (+1 заряд при 2 зарядах Q); урон увеличен (0.9 → 1.2 × Силы).",
                                "Hud/metal_bat_d2"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Q «Хоум-ран» и R «Избиение Дракона»: направление удара фиксируется в момент нажатия и больше не меняется во время подготовки.",
                                "Hud/metal_bat_r"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Красный 1 «Несломленный дух»: смерть от окончания эффекта бессмертия отменяет Часы Данте и не даёт воскреснуть.",
                                "Hud/metal_bat_t",
                                affectedItems: new[] { ItemId.DanteClock }),
                        },
                        affectedLoadouts: new[] { Loadouts.MetalBat }),

                    new PatchGroup(
                        "Хэй",
                        "НОВЫЙ СЛУГА",
                        "cat-hero",
                        "Hud/hei_portrait",
                        isPortrait: true,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.New,
                                "Хэй теперь полноценный играбельный Слуга (доступен в лобби, драфте и Кодексе с личной реликвией и полным древом из 14 талантов; базовые характеристики: 50 СИЛ / 68 ЛОВ). Способность W «Я вижу неотсосанные члены?!» (урон падения SS 1.35 × ЛОВ; получение вражеского урона во время W прерывает полёт и сбрасывает Хэя с оглушением 0.9 с в воздухе / 0.65 с на земле) и Красный талант 2 «ГРОЗА ЧЛЕНОВ» (зацеп за союзников, +1 заряд W, захват в полёте с 4 разрезами и обрушением, КД 3 с на ту же цель). На комбо G добавлена пространственная музыкальная тема, исходящая от самого Хэя (слышна только пока он виден).",
                                "Hud/hei_w"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Добавлены 8 белых талантов Хэя: «Запасная катушка» (+1 заряд W), «Хладнокровие жнеца» (+10 ЛОВ), «Укреплённый плащ» (+200 макс. здоровья, +25 скорости передвижения), «Высокое напряжение» (+200 дальности Q, +15% замедления Q, +0.35 × ЛОВ к удару о стену Q2), «Шаг в тени» (+130 дистанции E, +100 радиуса выпада, +1 с длительности E), «Пробой изоляции» (+0.5 × ЛОВ к бонусу T по проводящей цели, +0.5 с к ускорению от наэлектризованных объектов и сети кинжалов), «Тонкая паутина» (+0.65 × ЛОВ к урону замыкания F и круговой щит LVL 1 на 360° во время плетения) и «Ночной хищник» (+250 обзора, +15% урона R).",
                                "Hud/hei_t"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Q «Стальной трос» и Q2 «Рывок троса»: скорость полёта троса и притягивания удвоена (4400 / 4800 / 3700), Q1 можно бросать прямо в полёте W; ПКМ по иконке Q переключает режим «герои и объекты / только герои»; короткие оглушения на разрядах троса заменены замедлением 35% на 0.45 с (50% с «Высоким напряжением»). Наэлектризованные объекты карты (от Q, E и G) бьют врагов током (6 с, радиус +155, 0.75 × ЛОВ, оглушение 0.22 с), а самого Хэя при прохождении мимо разгоняют до 700 скорости передвижения на 1 с (1.5 с с «Пробоем изоляции») без урона. Повторное Q на земле и в полёте W раскручивает цель или объект (0.58 с) и швыряет в выбранную точку (до 1050, радиус 180) с ударом о стены (+0.65 × ЛОВ, +1 × ЛОВ с «Высоким напряжением», оглушение 0.75 с) и врагов; бросок объекта из воздуха W усилен (×1.4 урона и +0.35 с оглушения — 1.75 × ЛОВ / 0.9 с для тяжёлых и 1.33 × ЛОВ / 0.7 с для лёгких). В режиме «герои и объекты» Q может подцепить собственный воткнутый электрический кинжал Хэя, а Q2 запускает его высоко в воздух (до 1050, высота 380, электромагнитное зависание 3.2 с с сохранением 3D-проводов к нижним кинжалам) как воздушную опору для зацепа W с земли и в полёте.",
                                "Hud/hei_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Перезарядки способностей настроены под боевой баланс: D 150 с / Q 12 с (LVL 1) / W 12 с (1 базовый заряд) / E 15 с / R 36 с / F 25 с / T 40 с / G 500 с. Жёлтый талант 2 «Притворная смерть» (D): невидимость заменена маскировкой хамелеона (преломление силуэта без утечки эффектов оглушения и кровотечения), которая прерывается при получении или нанесении любого урона (ложная смерть, отскок 360 и +25% скорости сохранены).",
                                "Hud/hei_d_active"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "E «Теневой рывок» теперь базово проходит сквозь здания, скрывает Хэя в невидимости на время окна выпада (3.5 с; применение W не снимает невидимость), даёт +200 к скорости передвижения и усиленный удар (2.25 × ЛОВ); электрический импульс по Хэю (от наэлектризованных объектов карты или собственных кинжалов) продлевает активное E вместе с невидимостью на +1 с (до +4 с за применение). Жёлтый талант 1 «Теневой двойник» даёт второй рывок E в окне выпада (останавливается о здания), электризует проводящие уличные объекты рядом с Хэем во время бега и рывка под E (5 с, разряды в радиусе +155 на 0.65 × ЛОВ и 0.2 с оглушения; ускоряют Хэя до 700 и продлевают E) и призывает встречного теневого клона на 45% урона при выпаде со спины.",
                                "Hud/hei_e"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "F «Стальная паутина» и T «Прикосновение Контрактора»: во время плетения паутины F работает буфер приказов; применение T в полёте W отключено, а при применении T вблизи врага Хэй пропускает присед и выпад, сразу переходя к замаху обнажённой ладонью и разряду. Базовая длительность паутины F снижена до 1.25 с (Жёлтый талант 4 «Сеть клинков» увеличивает дальность броска кинжала F с 760 до 1000, ускоряет полёт на +25% и продлевает паутину до 2 с); разряд T по цели в паутине F рвёт паутину, усиливает урон разряда на +50% и отбрасывает цель на 440. Перебалансирована громкость звуков F, T, Q и электризации объектов.",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Электрические кинжалы (A + ЛКМ) теперь доступны базово (3 заряда, восстановление 7 с, дальность 760, жизнь 16 с, область клинка 110, связь 560 с разделённым пунктирным внешним контуром связи на земле; бросок на ходу не прерывает движение и очередь приказов; замедление передвижения и рывков врагов 72% на 0.55 с и 0.45 × ЛОВ каждые 0.40 с без оглушения; прохождение Хэя через кинжалы или их провода разгоняет его до 700 скорости передвижения на 1 с, или 1.5 с с «Пробоем изоляции», без урона и снятия невидимости; в режиме «герои и объекты» свой кинжал можно подцепить Q и запустить Q2 на высоту 380 на 3.2 с как воздушную опору для зацепа W; ПКМ по врагу остаётся обычной атакой). Жёлтый талант 4 «Сеть клинков» (A + W + F) усиливает кинжалы (3 → 6 зарядов, восстановление 7 → 5.5 с, дальность 760 → 880, урон сети 0.45 → 0.65 × ЛОВ), открывает в полёте W залп всех оставшихся кинжалов по A + ЛКМ с телепортом над точкой и усиленным электрическим падением SS (радиус 310, LVL 2, +0.35 × ЛОВ за каждый кинжал) и сохраняет усиления F (+240 дальности, +25% скорости полёта, паутина 2 с).",
                                "Hud/hei_q"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "R «Шквал Чёрного Жнеца» и G «Ночь Чёрного Жнеца»: Жёлтый талант 3 «Неотвратимый шквал» (подготовка 1.0 → 0.8 с, невосприимчивость к оглушению, направленное применение по врагу в пределах 450 с автоматическим подходом в радиус 450 при выборе цели дальше без Красного 1, ускорение +30%); Красный талант 1 «Тень Контрактора» (нельзя уйти в тень, пока Хэя видят враги; выход из тени усилен до 0.45 × ЛОВ за каждый из 5 ударов в темпе R и 1.65 × ЛОВ за взрыв по площади и рывок 280 с ускорением до 700); G действует до конца раунда (перезарядка 500 с).",
                                "Hud/hei_g",
                                affectedItems: new[] { ItemId.HeiRelic }),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Залп клинков в полёте W (Жёлтый талант 4 «Сеть клинков»): кинжалы теперь бросаются быстрой очередью с анимацией броска при замедленном падении в воздухе перед телепортом и падением SS. Полностью переработана звуковая шина Хэя с поканальным ограничением наложений: убраны перегрузки и дублирующиеся слои на Q, W, E, F, R, T, G, кинжалах и наэлектризованных объектах.",
                                "Hud/hei_w"),
                            new PatchChange(
                                PatchChangeKind.Buff,
                                "Обновление кинжалов и тросов Хэя: переключатель ПКМ по Q теперь меняет режим между «Герои и кинжалы» и «Герои, кинжалы и объекты»; попадание Q в свой кинжал сразу поднимает его в воздух (высота 380 на 3.2 с), а Q2 перемещает его в выбранную точку (до 1400), причём клик Q по парящему в воздухе кинжалу имеет увеличенную дальность (+45%); дальность W увеличена (1450 → 1700), а зацеп W за парящий кинжал не тратит заряд и работает при 0 зарядах; бросок кинжала A + ЛКМ в движении теперь проигрывает плавную анимацию броска верхней частью корпуса поверх бега без перебивания, а в полёте W бросок одного кинжала A + ЛКМ имеет увеличенную на +55% дальность (залп всех кинжалов и электрическое SS из Жёлтого таланта 4 перенесены на F в полёте W); прохождение F по воткнутым кинжалам продлевает и дальность (+25%), и длительность полёта снаряда за каждый поглощённый кинжал (урон +25%; для T дальность +50% и урон +25%).",
                                "Hud/hei_f"),
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Балансная правка Хэя: множители урона от Ловкости снижены на 15% по всем способностям и талантам; направленный R (Жёлтый талант 3) и начавшаяся серия ударов выхода из тени (Красный талант 1) теперь сбрасываются лёгким развеиванием цели; в G «Ночь Чёрного Жнеца» радиус личного обзора врагов повышен (500 → 650), а наэлектризованные объекты больше не дают микрооглушение — вместо него сильно замедляют на 80% на 0.85 с. Древо талантов оформлено в виде фарфоровой маски Хэя.",
                                "Hud/hei_g",
                                affectedItems: new[] { ItemId.HeiRelic }),
                        },
                        affectedLoadouts: new[] { Loadouts.Hei }),

                    new PatchGroup(
                        "Грааль, HUD и наблюдатели",
                        "СИСТЕМА",
                        "cat-systems",
                        "Hud/grail_avarice",
                        isPortrait: false,
                        new[]
                        {
                            new PatchChange(
                                PatchChangeKind.Nerf,
                                "Осколок алчности (Грааль на атрибуты): бонус ко всем характеристикам снижен (+25 → +10).",
                                "Hud/grail_avarice"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "В настройках (вкладка «Выделение») добавлена настройка цветов полосок здоровья (своей, союзников и врагов) с пресетами, HSV/HEX-палитрой и опцией «Союзники как своя».",
                                "Hud/icon_swords"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Верхняя панель (шапка, счёт, рамки карточек и бар захвата зоны) теперь красится в реальные цвета команд (Синие / Красные), сохраняя свою команду слева.",
                                "Hud/icon_swords"),
                            new PatchChange(
                                PatchChangeKind.New,
                                "Наблюдатели получили разделение цветов команд (Синие / Красные по умолчанию) и переключатель «Команды / За Синих / За Красных» в верхней панели для отображения союзников и врагов по выбору.",
                                "Hud/icon_swords"),
                            new PatchChange(
                                PatchChangeKind.Adjust,
                                "Исправлена ошибка синхронизации снапшота при активации Часов Данте Стальной Битой с Боевым Духом выше 100 (с красным талантом №1).",
                                "Hud/item_dante_clock"),
                        }),
                }),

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
