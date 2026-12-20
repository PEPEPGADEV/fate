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
        };
    }
}
