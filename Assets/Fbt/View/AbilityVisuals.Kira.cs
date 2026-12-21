using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal static Texture2D KiraQIcon => KiraQVis.IconTexture;
        internal static Texture2D KiraWIcon => KiraWVis.IconTexture;
        internal static Texture2D KiraEIcon => KiraEVis.IconTexture;
        internal static Texture2D KiraDIcon => KiraDVis.IconTexture;
        internal static Texture2D KiraFIcon => KiraFVis.IconTexture;
        internal static Texture2D KiraRIcon => KiraRVis.IconTexture;
        internal static Texture2D KiraTIcon => KiraTVis.IconTexture;
        internal static Texture2D KiraGIcon => KiraComboVis.IconTexture;

        static float KiraIntDmg(Unit u, float mult) => u != null ? u.Intelligence * mult : 0f;

        static float KiraKv(string abilityKey, string field, float fallback)
        {
            if (!HeroData.HasAbility(abilityKey)) return fallback;
            return Kv1.Float(HeroData.Ability(abilityKey), "AbilityValues." + field, fallback);
        }

        internal static AbilityVisual ResolveKiraAbility(Ability ability) => ability switch
        {
            Core.KiraStandController _ or Core.KiraStandCore _ => KiraStandVis,
            Core.KiraQ _ => KiraQVis,
            Core.KiraW _ => KiraWVis,
            Core.KiraE _ => KiraEVis,
            Core.KiraD _ => KiraDVis,
            Core.KiraF _ or Core.SheerHeartAttackAbility _ => KiraFVis,
            Core.KiraR _ => KiraRVis,
            Core.KiraT _ => KiraTVis,
            Core.KiraCombo _ => KiraComboVis,
            _ => null,
        };

        static readonly AbilityVisual KiraStandVis = new AbilityVisual
        {
            Icon = "Hud/kira_portrait",
            Title = "Killer Queen",
            DescribeWithUnit = (_, u) =>
            {
                float leash = KiraKv("kira_stand", "leash_range", 460f);
                float mr = KiraKv("kira_stand", "stand_magic_resist", 30f);
                float linger = KiraKv("kira_stand", "linger_duration", 6.0f);
                return DescriptionBlocks.Create()
                    .Summary("Пассивно: гуманоидный стенд ближнего боя с общим запасом здоровья с Кирой. Выходит вперёд при атаках и применении способностей Первой бомбы.")
                    .Stat("Дальность поводка", DescriptionBlocks.Val(DescriptionBlocks.Num(leash, "0")))
                    .Stat("Маг. защита стенда", DescriptionBlocks.Guard($"{DescriptionBlocks.Num(mr, "0")}%"))
                    .Stat("Время удержания в бою", DescriptionBlocks.Val(DescriptionBlocks.Sec(linger, "0.#")))
                    .Note("Во время действия внедрённой Третьей бомбы (G) стенд запечатан внутри носителя и временно недоступен Кире.")
                    .ToString();
            },
        };

        static readonly AbilityVisual KiraQVis = new AbilityVisual
        {
            Icon = "Hud/kira_q",
            Title = "Первая бомба: Касание",
            Describe = a => DescribeKiraQ(a, null),
            DescribeWithUnit = DescribeKiraQ,
        };

        static string DescribeKiraQ(Ability a, Unit u)
        {
            float dmgMult = KiraKv("kira_q", "damage_multiplier", 1.05f);
            float dashDist = KiraKv("kira_q", "dash_distance", 380f);
            float contactDur = KiraKv("kira_q", "contact_duration", 7.0f);
            float maxStacks = KiraKv("kira_q", "max_contact_stacks", 2f);
            float propRad = KiraKv("kira_q", "prop_mine_radius", 175f);
            float propDur = KiraKv("kira_q", "prop_mine_duration", 22.0f);
            float propReveal = KiraKv("kira_q", "prop_reveal_radius", 250f);
            float kickDist = KiraKv("kira_q", "bubble_kick_distance", 950f);
            bool doubleTouch = u != null && u.HasTalent(KiraTalents.DoubleTouch);

            var desc = DescriptionBlocks.Create()
                .Summary("Выпад стенда на ходу: Кира сохраняет свободу движения, а Killer Queen стремительно устремляется вперёд, закладывая заряд «Первой бомбы» на первого задетого врага, отправляя вперёд пузырь E или скрытно минируя ближайший разрушаемый объект карты.")
                .Stat("Урон касания", DescriptionBlocks.Damage(KiraIntDmg(u, dmgMult), $"{DescriptionBlocks.Num(dmgMult, "0.##")} × ИНТ", isPure: false))
                .Stat("Дальность выпада стенда", DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0")))
                .Stat("Заряд на враге", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(maxStacks, "0"))} от Q {DescriptionBlocks.Muted($"(макс. {KiraContactBombModifier.MaxStacks} · {DescriptionBlocks.Sec(contactDur, "0.#")})")}")
                .Stat("Минирование объекта", $"радиус поиска {DescriptionBlocks.Val(DescriptionBlocks.Num(propRad, "0"))} · на {DescriptionBlocks.Val(DescriptionBlocks.Sec(propDur, "0"))}")
                .Stat("Пинок пузыря E", $"полёт на {DescriptionBlocks.Val(DescriptionBlocks.Num(kickDist, "0"))}").Note($"Враги замечают слабую фиолетовую искру на заминированном объекте только при сближении до {DescriptionBlocks.Num(propReveal, "0")}.");

            if (doubleTouch)
            {
                desc.Talent("yellow", "ДВОЙНОЕ КАСАНИЕ",
                    "Попадание по врагу, подброшенному в воздух взрывом D или завершающим ударом R, добавляет +1 дополнительный заряд без остановки полёта цели.",
                    "Hud/kira_q");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual KiraWVis = new AbilityVisual
        {
            Icon = "Hud/kira_w",
            Title = "Монета в 100 иен",
            Describe = a => DescribeKiraW(a, null),
            DescribeWithUnit = DescribeKiraW,
        };

        static string DescribeKiraW(Ability a, Unit u)
        {
            bool fastCoin = u != null && u.HasTalent(KiraTalents.CoinVelocity);
            bool pocket = u != null && u.HasTalent(KiraTalents.PocketChange);
            float range = KiraKv("kira_w", "cast_range", 950f) + (fastCoin ? KiraTalents.BonusCoinRange : 0f);
            float speed = KiraKv("kira_w", "flight_speed", 1450f) + (fastCoin ? KiraTalents.BonusCoinSpeed : 0f);
            float armDelay = KiraKv("kira_w", "arm_delay", 0.30f);
            float dur = KiraKv("kira_w", "coin_duration", 16.0f);
            float alertRad = KiraKv("kira_w", "coin_alert_radius", 140f);
            int charges = Mathf.RoundToInt(KiraKv("kira_w", "max_charges", 3f)) + (pocket ? KiraTalents.PocketChangeExtraCharges : 0);
            float restore = KiraKv("kira_w", "charge_restore_time", 4.5f);

            var desc = DescriptionBlocks.Create()
                .Summary("Бросает заряженную золотую монету, отскакивающую от стен и замирающую на земле как мина для векторного подрыва D. Звенит и вспыхивает при приближении врага.")
                .Stat("Дальность и скорость", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(speed, "0"))}")
                .Stat("Взвод и время жизни", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(armDelay, "0.##"))} · лежит {DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0"))}")
                .Stat("Радиус сигнала", DescriptionBlocks.Val(DescriptionBlocks.Num(alertRad, "0")))
                .Stat("Заряды", $"{DescriptionBlocks.Val(charges.ToString())} · восстановление {DescriptionBlocks.Val(DescriptionBlocks.Sec(restore, "0.#"))}");

            if (pocket)
            {
                desc.Talent("yellow", "КАРМАННАЯ МЕЛОЧЬ",
                    "Максимум зарядов увеличен на +1; отскок монеты от стены взводит её мгновенно (0 с задержки).",
                    "Hud/kira_w");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual KiraEVis = new AbilityVisual
        {
            Icon = "Hud/kira_e",
            Title = "Stray Cat: Воздушная бомба",
            Describe = a => DescribeKiraE(a, null),
            DescribeWithUnit = DescribeKiraE,
        };

        static string DescribeKiraE(Ability a, Unit u)
        {
            bool longBubble = u != null && u.HasTalent(KiraTalents.BubbleLongevity);
            bool vacuum = u != null && u.HasTalent(KiraTalents.StrayCatVacuum);
            float range = KiraKv("kira_e", "cast_range", 900f) + (longBubble ? KiraTalents.BonusBubbleRange : 0f);
            float drift = KiraKv("kira_e", "drift_speed", 680f);
            float hover = KiraKv("kira_e", "hover_duration", 12.0f) + (longBubble ? KiraTalents.BonusBubbleHoverSeconds : 0f);
            float reveal = KiraKv("kira_e", "reveal_radius", 320f);
            int charges = Mathf.RoundToInt(KiraKv("kira_e", "max_charges", 2f));
            float restore = KiraKv("kira_e", "charge_restore_time", 8.5f);

            var desc = DescriptionBlocks.Create()
                .Summary("Выпускает плавно дрейфующий пузырь сжатого воздуха, замирающий в выбранной точке как парящая мина для подрыва D или пинка Q.")
                .Stat("Дальность и скорость", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · дрейф {DescriptionBlocks.Val(DescriptionBlocks.Num(drift, "0"))}")
                .Stat("Время парения", DescriptionBlocks.Val(DescriptionBlocks.Sec(hover, "0.#")))
                .Stat("Заметность для врагов", $"проявляется ближе {DescriptionBlocks.Val(DescriptionBlocks.Num(reveal, "0"))}")
                .Stat("Заряды", $"{DescriptionBlocks.Val(charges.ToString())} · восстановление {DescriptionBlocks.Val(DescriptionBlocks.Sec(restore, "0.#"))}");

            if (vacuum)
            {
                desc.Talent("red", "ВАКУУМНЫЙ ВЫСТРЕЛ STRAY CAT",
                    $"Направленный взрыв D сквозь пузырь запускает его со скоростью {DescriptionBlocks.Num(KiraTalents.VacuumShotSpeed, "0")}, увлекая первого врага на {DescriptionBlocks.Num(KiraTalents.VacuumCarryDistance, "0")} с повторным взрывом через {DescriptionBlocks.Sec(KiraTalents.VacuumSecondBlastDelay, "0.##")}.",
                    "Hud/kira_e");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual KiraDVis = new AbilityVisual
        {
            Icon = "Hud/kira_d",
            Title = "Детонатор",
            Describe = a => DescribeKiraD(a, null),
            DescribeWithUnit = DescribeKiraD,
        };

        static string DescribeKiraD(Ability a, Unit u)
        {
            var kd = a as Core.KiraD;
            bool vecForce = u != null && u.HasTalent(KiraTalents.VectorForce);
            bool demo = u != null && u.HasTalent(KiraTalents.Demolitionist);
            bool pinball = u != null && u.HasTalent(KiraTalents.PinballMomentum);
            bool tailoring = u != null && u.HasTalent(KiraTalents.ReactiveTailoring);
            bool heatTrace = u != null && u.HasTalent(KiraTalents.HeatTrace);
            bool geometry = u != null && u.HasTalent(KiraTalents.PerfectKillGeometry);
            bool vacuum = u != null && u.HasTalent(KiraTalents.StrayCatVacuum);

            float contactMult = KiraKv("kira_d", "contact_damage_multiplier", 1.10f);
            float mineMult = KiraKv("kira_d", "mine_damage_multiplier", 1.40f);
            float propMult = KiraKv("kira_d", "prop_damage_multiplier", 1.65f) + (demo ? KiraTalents.BonusPropDamageIntScale : 0f);
            float blastRad = (kd != null ? kd.BlastRadius : KiraKv("kira_d", "blast_radius", 235f));
            float propRad = (kd != null ? kd.PropBlastRadius : KiraKv("kira_d", "prop_blast_radius", 275f)) + (demo && kd == null ? KiraTalents.BonusPropBlastRadius : 0f);
            if (demo && kd != null && propRad <= 276f) propRad += KiraTalents.BonusPropBlastRadius;
            float spacing = kd != null ? kd.MinMineSpacing : KiraKv("kira_d", "min_mine_spacing", 180f);
            int maxMines = Mathf.RoundToInt(KiraKv("kira_d", "max_mines", 5f));

            float kbDist = KiraKv("kira_d", "knockback_distance", 380f) + (vecForce ? KiraTalents.BonusVectorDistance : 0f);
            float jumpDist = KiraKv("kira_d", "blast_jump_distance", 350f) + (vecForce ? KiraTalents.BonusVectorDistance : 0f);
            float microStun = KiraKv("kira_d", "micro_stun_duration", 0.24f);
            float chainPct = KiraKv("kira_d", "chain_bonus_percent", 15f) + (pinball ? KiraTalents.BonusChainPercent : 0f);
            float heatDur = KiraKv("kira_d", "heat_mark_duration", 6.0f);

            var desc = DescriptionBlocks.Create()
                .Summary("Щелчок детонатора подрывает ближайшую к точке мину (W, E или объект Q) либо заряды «Первой бомбы» на враге, отбрасывая цели по выбранному вектору и помечая их «Тепловой меткой».")
                .Stat("Урон заряда контакта", $"{DescriptionBlocks.Damage(KiraIntDmg(u, contactMult), $"{DescriptionBlocks.Num(contactMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted("за заряд")}")
                .Stat("Урон мины (W / E)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, mineMult), $"{DescriptionBlocks.Num(mineMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· радиус {DescriptionBlocks.Num(blastRad, "0")}")}")
                .Stat("Урон объекта (Q)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, propMult), $"{DescriptionBlocks.Num(propMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· радиус {DescriptionBlocks.Num(propRad, "0")}")}")
                .Stat("Вектор и контроль", $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(kbDist, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(microStun, "0.##"))}")
                .Stat("Цепной рикошет мин", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(chainPct, "0")}%")} урона за звено · «Тепловая метка» {DescriptionBlocks.Val(DescriptionBlocks.Sec(heatDur, "0.#"))}")
                .Stat("Взрывной прыжок Киры", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(jumpDist, "0"))} {DescriptionBlocks.Muted("(без урона по себе)")}")
                .Note($"Одновременно активно до {maxMines} мин с минимальным расстоянием {DescriptionBlocks.Num(spacing, "0")} между ними.");

            if (tailoring)
            {
                desc.Talent("yellow", "БЕЗУПРЕЧНЫЙ КРОЙ",
                    $"Взрывной прыжок сокращает перезарядку Q на {DescriptionBlocks.Sec(KiraTalents.BlastJumpQCooldownRefund, "0.#")} и даёт +{DescriptionBlocks.Num(KiraTalents.TailoredStrideSpeedPercent, "0")}% к скорости на {DescriptionBlocks.Sec(KiraTalents.TailoredStrideDuration, "0.#")}.",
                    "Hud/kira_d");
            }
            if (heatTrace)
            {
                desc.Talent("yellow", "ТЕПЛОВОЙ СЛЕД",
                    $"Со 2-го звена цепного рикошета продлевает «Тепловую метку» на +{DescriptionBlocks.Sec(KiraTalents.HeatTraceBonusDuration, "0.#")} и ускоряет взвод Sheer Heart Attack на {DescriptionBlocks.Sec(KiraTalents.HeatTraceRearmRefund, "0.#")}.",
                    "Hud/kira_f");
            }
            if (geometry)
            {
                desc.Talent("red", "БЕЗУПРЕЧНАЯ ГЕОМЕТРИЯ",
                    $"Попадание врага во 2-ю и следующие мины цепи возвращает 1 заряд W и сбрасывает перезарядку D (до {KiraTalents.MaxGeometryRefundsPerChain} раз за цепь).",
                    "Hud/kira_d");
            }
            if (vacuum)
            {
                desc.Talent("red", "ВАКУУМНЫЙ ВЫСТРЕЛ STRAY CAT",
                    "Вектор подрыва сквозь пузырь E превращает его в стремительный вакуумный снаряд с удержанием цели и двойным взрывом.",
                    "Hud/kira_e");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual KiraFVis = new AbilityVisual
        {
            Icon = "Hud/kira_f",
            Title = "Вторая бомба: Sheer Heart Attack",
            Describe = a => DescribeKiraF(a, null),
            DescribeWithUnit = DescribeKiraF,
        };

        static string DescribeKiraF(Ability a, Unit u)
        {
            bool fastTrack = u != null && u.HasTalent(KiraTalents.TrackSpeed);
            float dur = KiraKv("kira_f", "duration", 11.0f);
            float maxHp = KiraKv("kira_f", "sha_max_health", Core.KiraF.DefaultShaMaxHealth);
            float searchRad = KiraKv("kira_f", "search_radius", 1200f);
            float minSpd = KiraKv("kira_f", "min_move_speed", 210f);
            float baseSpd = KiraKv("kira_f", "move_speed", 460f) + (fastTrack ? KiraTalents.BonusShaMoveSpeed : 0f);
            float markSpd = KiraKv("kira_f", "marked_move_speed", 545f) + (fastTrack ? KiraTalents.BonusShaMoveSpeed : 0f);
            float pounceRange = KiraKv("kira_f", "pounce_range", 360f);
            float windup = KiraKv("kira_f", "windup_duration", 0.42f);
            float pounceDur = KiraKv("kira_f", "pounce_duration", 0.38f);
            float fuseDur = KiraKv("kira_f", "fuse_duration", 0.22f);
            float blastRad = KiraKv("kira_f", "blast_radius", 340f);
            float baseMult = KiraKv("kira_f", "base_damage_multiplier", 1.80f);
            float markMult = baseMult + KiraKv("kira_f", "marked_bonus_multiplier", 0.55f);
            float stun = KiraKv("kira_f", "stun_duration", 0.50f);
            float rearm = KiraKv("kira_f", "rearm_delay", 2.0f);
            float interceptDmg = KiraKv("kira_f", "intercept_damage_threshold", 110f);
            float puntDmg = KiraKv("kira_f", "punt_damage_threshold", 30f);
            float flipDur = KiraKv("kira_f", "flipped_duration", 1.25f);
            float refund = KiraKv("kira_f", "recall_cooldown_refund", 5.0f);
            float handSlow = KiraKv("kira_f", "left_hand_slow_percent", 28f);

            return DescriptionBlocks.Create()
                .Summary("Выбрасывает с левой руки бронированную гусеничную бомбу с собственным запасом здоровья, которая с разгоном преследует видимых врагов с приоритетом на цели под «Тепловой меткой», приседает с фиксацией зоны прыжка, перепрыгивает к цели и взрывается по широкой площади.")
                .Stat("Урон взрыва", $"{DescriptionBlocks.Damage(KiraIntDmg(u, baseMult), $"{DescriptionBlocks.Num(baseMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· радиус {DescriptionBlocks.Num(blastRad, "0")}")}")
                .Stat("По «Тепловой метке»", DescriptionBlocks.Damage(KiraIntDmg(u, markMult), $"{DescriptionBlocks.Num(markMult, "0.##")} × ИНТ", isPure: false))
                .Stat("Прыжок и подрыв", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(pounceRange, "0"))} · {DescriptionBlocks.Val(DescriptionBlocks.Sec(windup, "0.##"))} → {DescriptionBlocks.Val(DescriptionBlocks.Sec(pounceDur, "0.##"))} → {DescriptionBlocks.Val(DescriptionBlocks.Sec(fuseDur, "0.##"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(stun, "0.##"))}")
                .Stat("Прочность и разгон", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(maxHp, "0"))} здоровья · скорость {DescriptionBlocks.Val($"{DescriptionBlocks.Num(minSpd, "0")} → {DescriptionBlocks.Num(baseSpd, "0")}")} {DescriptionBlocks.Muted($"(по метке до {DescriptionBlocks.Num(markSpd, "0")} · поиск {DescriptionBlocks.Num(searchRad, "0")})")}")
                .Stat("Длительность и взвод", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0"))} · повторный взвод {DescriptionBlocks.Val(DescriptionBlocks.Sec(rearm, "0.#"))}")
                .Note($"Противодействие: удары от {DescriptionBlocks.Num(puntDmg, "0")} урона отбрасывают бомбу и сбивают разгон; оглушение, смещение, парирование взрыва или {DescriptionBlocks.Num(interceptDmg, "0")} урона во время приседа и прыжка срывают подрыв и переворачивают её на спину на {DescriptionBlocks.Sec(flipDur, "0.##")}. Пока бомба перевёрнута, оглушена, отброшена, замедлена более чем на 15% или разрушена, тяжесть левой руки замедляет Киру на {DescriptionBlocks.Num(handSlow, "0")}%.")
                .Recast("ПОВТОРНОЕ F · ОТЗЫВ БОМБЫ",
                    $"Досрочно отзывает Sheer Heart Attack обратно в руку и сокращает перезарядку способности на {DescriptionBlocks.Val(DescriptionBlocks.Sec(refund, "0.#"))}.",
                    "Hud/kira_f")
                .ToString();
        }

        static readonly AbilityVisual KiraRVis = new AbilityVisual
        {
            Icon = "Hud/kira_r",
            Title = "Шквал Killer Queen",
            Describe = a => DescribeKiraR(a, null),
            DescribeWithUnit = DescribeKiraR,
        };

        static string DescribeKiraR(Ability a, Unit u)
        {
            float rushDist = KiraKv("kira_r", "rush_distance", 340f);
            float dur = KiraKv("kira_r", "barrage_duration", 0.90f);
            float windup = KiraKv("kira_r", "finisher_windup_duration", 0.22f);
            int ticks = Mathf.RoundToInt(KiraKv("kira_r", "barrage_ticks", 10f));
            float pushPerHit = KiraKv("kira_r", "barrage_push_per_hit", 18f);
            float totalPush = ticks * pushPerHit;
            float tickMult = KiraKv("kira_r", "tick_damage_multiplier", 0.14f);
            float finMult = KiraKv("kira_r", "finisher_damage_multiplier", 1.10f);
            float kbDist = KiraKv("kira_r", "finisher_knockback_distance", 320f);
            float stun = KiraKv("kira_r", "finisher_stun_duration", 0.42f);
            int stacks = Mathf.RoundToInt(KiraKv("kira_r", "applied_contact_stacks", 2f));

            return DescriptionBlocks.Create()
                .Summary("Рывок стенда с захватом: Killer Queen устремляется в выбранном направлении, хватает первого вражеского героя на пути, проталкивает его вперёд под шквалом быстрых ударов и завершает серию мощным взрывным ударом ладонью с наложением зарядов «Первой бомбы».")
                .Stat("Дальность рывка стенда", DescriptionBlocks.Val(DescriptionBlocks.Num(rushDist, "0")))
                .Stat("Серия ударов", $"{DescriptionBlocks.Val($"{ticks}×")} по {DescriptionBlocks.Damage(KiraIntDmg(u, tickMult), $"{DescriptionBlocks.Num(tickMult, "0.##")} × ИНТ", isPure: false)} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0.##"))} {DescriptionBlocks.Muted($"· проталкивание до {DescriptionBlocks.Num(totalPush, "0")}")}")
                .Stat("Взрывной финал", $"{DescriptionBlocks.Damage(KiraIntDmg(u, finMult), $"{DescriptionBlocks.Num(finMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"(замах {DescriptionBlocks.Sec(windup, "0.##")})")}")
                .Stat("Контроль финала", $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(kbDist, "0"))} по направлению применения · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(stun, "0.##"))}")
                .Stat("Наложение зарядов", $"{DescriptionBlocks.Val($"+{stacks}")} заряда «Первой бомбы» {DescriptionBlocks.Muted($"(до {KiraContactBombModifier.MaxStacks})")}")
                .ToString();
        }

        static readonly AbilityVisual KiraTVis = new AbilityVisual
        {
            Icon = "Hud/kira_t",
            Title = "Первая бомба: Казнь",
            Describe = a => DescribeKiraT(a, null),
            DescribeWithUnit = DescribeKiraT,
        };

        static string DescribeKiraT(Ability a, Unit u)
        {
            float dashDist = KiraKv("kira_t", "dash_distance", 380f);
            float windowDur = KiraKv("kira_t", "window_duration", 5.0f);
            float b1 = KiraKv("kira_t", "blast1_damage_multiplier", 0.90f);
            float b2 = KiraKv("kira_t", "blast2_damage_multiplier", 1.10f);
            float b3 = KiraKv("kira_t", "blast3_damage_multiplier", 1.55f);
            float d1 = KiraKv("kira_t", "blast1_launch_distance", 280f);
            float d2 = KiraKv("kira_t", "blast2_launch_distance", 350f);
            float d3 = KiraKv("kira_t", "finisher_launch_distance", 460f);
            float stun = KiraKv("kira_t", "finisher_stun_duration", 0.65f);

            return DescriptionBlocks.Create()
                .Summary("Кира и Killer Queen совершают выпад и помечают первого вражеского героя на пути тремя ручными зарядами «Первой бомбы». Ничего не взрывается автоматически — каждый взрыв активируется только вручную нажатием D или T и отбрасывает врага в направлении курсора.")
                .Stat("Дальность захвата", DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0")))
                .Stat("1-й ручной взрыв (D / T)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, b1), $"{DescriptionBlocks.Num(b1, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· отлёт {DescriptionBlocks.Num(d1, "0")}")}")
                .Stat("2-й ручной взрыв (D / T)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, b2), $"{DescriptionBlocks.Num(b2, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· отлёт {DescriptionBlocks.Num(d2, "0")}")}")
                .Stat("3-й финальный взрыв (D / T)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, b3), $"{DescriptionBlocks.Num(b3, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· отлёт {DescriptionBlocks.Num(d3, "0")} · оглушение {DescriptionBlocks.Sec(stun, "0.##")}")}")
                .Stat("Окно подрыва", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(windowDur, "0.#"))} {DescriptionBlocks.Muted("(продлевается после каждого взрыва; без нажатия заряды гаснут)")}")
                .Note("Кира сохраняет свободу передвижения между подрывами. Кнопка D ярко подсвечивается со счётчиком оставшихся зарядов (3/3 → 1/3), а каждый взрыв способен отбросить врага прямо в расставленные монеты W и пузыри E.")
                .ToString();
        }

        static readonly AbilityVisual KiraComboVis = new AbilityVisual
        {
            Icon = "Hud/kira_g",
            Title = "Третья бомба: Bites the Dust",
            Describe = a => DescribeKiraCombo(a, null),
            DescribeWithUnit = DescribeKiraCombo,
        };

        static string DescribeKiraCombo(Ability a, Unit u)
        {
            float range = KiraKv("kira_g", "cast_range", 850f);
            float implantDur = KiraKv("kira_g", "implant_duration", 7.0f);
            float triggerDmg = KiraKv("kira_g", "trigger_damage_threshold", 35f);
            float rewindSec = KiraKv("kira_g", "rewind_seconds", 4.0f);
            float loopSec = KiraKv("kira_g", "fate_loop_duration", 4.0f);
            float echoMult = KiraKv("kira_g", "echo_damage_multiplier", 0.75f);
            float finalMult = KiraKv("kira_g", "fated_blast_damage_multiplier", 3.60f);
            float finalStun = KiraKv("kira_g", "fated_blast_stun_duration", 1.10f);
            float finalRad = KiraKv("kira_g", "fated_blast_radius", 220f);

            return DescriptionBlocks.Create()
                .Summary("Тайно внедряет миниатюрного Killer Queen в выбранного союзника/Мастера или в самого Киру (при применении на себя либо в свободную точку). Когда враг наносит носителю урон или смертельный удар, смерть предотвращается, время отматывается на 4 с назад, а на нападавших и ранее подорванных врагов ложится неотвратимый циферблат взрывов судьбы.")
                .Stat("Дальность и ожидание", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · скрыта {DescriptionBlocks.Val(DescriptionBlocks.Sec(implantDur, "0.#"))} {DescriptionBlocks.Muted($"(срабатывает от {DescriptionBlocks.Num(triggerDmg, "0")} урона или летального удара)")}")
                .Stat("Откат времени", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(rewindSec, "0.#"))} назад {DescriptionBlocks.Muted("(позиции, здоровье, разрушенные объекты и перезарядки)")}")
                .Stat("Эхо-взрывы петли", $"до {DescriptionBlocks.Val($"{KiraFatedExplosionModifier.MaxEchoes}×")} по {DescriptionBlocks.Damage(KiraIntDmg(u, echoMult), $"{DescriptionBlocks.Num(echoMult, "0.##")} × ИНТ", isPure: false)} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(loopSec, "0.#"))}")
                .Stat("Финальный взрыв судьбы", $"{DescriptionBlocks.Damage(KiraIntDmg(u, finalMult), $"{DescriptionBlocks.Num(finalMult, "0.##")} × ИНТ", isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(finalStun, "0.##"))}")
                .Stat("Радиус финала", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(finalRad, "0"))} {DescriptionBlocks.Muted("(соседям — 55% урона)")}")
                .Note("Не снимается развеиванием. Стенд запечатан только пока бомба ждёт в носителе, и сразу возвращается к Кире после отката времени. Петля судьбы обрывается, если Кира погибает или досрочно отзывает бомбу повторным нажатием G.")
                .ToString();
        }
    }
}
