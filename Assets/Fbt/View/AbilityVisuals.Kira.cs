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
            Core.KiraSeveredHand _ => KiraSeveredHandVis,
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
                float leash = KiraKv("kira_stand", "leash_range", 460f)
                    + (u != null && u.HasTalent(KiraTalents.RelentlessRush) ? KiraTalents.RelentlessRushBonusLeash : 0f);
                float mr = KiraKv("kira_stand", "stand_magic_resist", 30f);
                float linger = KiraKv("kira_stand", "linger_duration", 6.0f);
                return DescriptionBlocks.Create()
                    .Summary("Пассивно: гуманоидный стенд ближнего боя с общим запасом здоровья с Кирой. Выходит вперёд при атаках и применении способностей Первой бомбы.")
                    .Stat("Дальность поводка", DescriptionBlocks.Val(DescriptionBlocks.Num(leash, "0")))
                    .Stat("Маг. защита стенда", DescriptionBlocks.Guard($"{DescriptionBlocks.Num(mr, "0")}%"))
                    .Stat("Время удержания в бою", DescriptionBlocks.Val(DescriptionBlocks.Sec(linger, "0.#")))
                    .Note("Во время действия Третьей бомбы (G) стенд и Sheer Heart Attack (F) отключены до истечения ожидания либо до завершения предрешённого взрыва.")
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
            bool demo = u != null && u.HasTalent(KiraTalents.Demolitionist);
            bool vacuum = u != null && u.HasTalent(KiraTalents.StrayCatVacuum);
            bool touched = u != null && u.HasTalent(KiraTalents.AlreadyTouched);
            float dmgMult = KiraKv("kira_q", "damage_multiplier", 1.05f) + (demo ? KiraTalents.DemolitionistBonusQIntScale : 0f);
            float dashDist = KiraKv("kira_q", "dash_distance", 380f) + (demo ? KiraTalents.DemolitionistBonusQRange : 0f);
            float contactDur = KiraKv("kira_q", "contact_duration", 8.5f);
            float maxStacks = KiraKv("kira_q", "max_contact_stacks", 3f);
            float propRad = KiraKv("kira_q", "prop_mine_radius", 175f);
            float propDur = KiraKv("kira_q", "prop_mine_duration", 22.0f);
            float propReveal = KiraKv("kira_q", "prop_reveal_radius", 250f);
            float kickDist = vacuum ? KiraTalents.VacuumShotDistance : KiraKv("kira_q", "bubble_kick_distance", 950f);

            var desc = DescriptionBlocks.Create()
                .Summary("Выпад стенда на ходу: Кира сохраняет свободу движения, а Killer Queen стремительно устремляется вперёд, закладывая заряд «Первой бомбы» на первого задетого врага, отправляя вперёд пузырь E или скрытно минируя ближайший разрушаемый объект карты.")
                .Stat("Урон касания", DescriptionBlocks.Damage(KiraIntDmg(u, dmgMult), $"{DescriptionBlocks.Num(dmgMult, "0.##")} × ИНТ", isPure: false))
                .Stat("Дальность выпада стенда", DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0")))
                .Stat("Заряд на враге", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(maxStacks, "0"))} от Q {DescriptionBlocks.Muted($"(макс. {KiraContactBombModifier.MaxStacks} · {DescriptionBlocks.Sec(contactDur, "0.#")})")}")
                .Stat("Минирование объекта", $"клик Q прямо по объекту ведёт стенда точно до его края · поиск {DescriptionBlocks.Val(DescriptionBlocks.Num(propRad, "0"))} · на {DescriptionBlocks.Val(DescriptionBlocks.Sec(propDur, "0"))}")
                .Stat("Пинок пузыря E", $"полёт на {DescriptionBlocks.Val(DescriptionBlocks.Num(kickDist, "0"))}")
                .Note($"Клик по машине, автомату, скамейке или другому разрушаемому объекту останавливает выпад Killer Queen прямо у объекта и сразу вешает на него бомбу (враги на пути всё равно имеют приоритет). Если заминированный объект подхватит или запустит другой герой, бомба летит вместе с ним: её можно подорвать вручную по D в любой момент, при попадании во врага она взрывается сама, а при промахе остаётся на объекте на новом месте. Враги замечают слабую фиолетовую искру только при сближении до {DescriptionBlocks.Num(propReveal, "0")}.");

            if (vacuum)
            {
                desc.Talent("yellow", "ВАКУУМНЫЙ ВЫСТРЕЛ STRAY CAT",
                    $"Пинок по пузырю E запускает его вакуумным снарядом со скоростью {DescriptionBlocks.Num(KiraTalents.VacuumShotSpeed, "0")}, увлекая первого врага на {DescriptionBlocks.Num(KiraTalents.VacuumCarryDistance, "0")} с повторным взрывом через {DescriptionBlocks.Sec(KiraTalents.VacuumSecondBlastDelay, "0.##")}.",
                    "Hud/kira_e");
            }
            if (touched)
            {
                desc.Talent("red", "KILLER QUEEN УЖЕ ПРИКОСНУЛСЯ К ЭТОМУ…",
                    $"Q можно применить на союзного героя или своего Мастера, чтобы повесить скрытую живую бомбу на {DescriptionBlocks.Sec(KiraTalents.AlreadyTouchedAllyBombDuration, "0")} (подрыв по D — {DescriptionBlocks.Num(KiraTalents.AlreadyTouchedAllyBombDamageMult, "0.##")} × ИНТ врагам в радиусе {DescriptionBlocks.Num(KiraTalents.AlreadyTouchedAllyBombRadius, "0")}, без вреда союзнику).",
                    "Hud/kira_d");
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
            bool pocket = u != null && u.HasTalent(KiraTalents.PocketChange);
            float range = KiraKv("kira_w", "cast_range", 950f) + (pocket ? KiraTalents.PocketChangeBonusRange : 0f);
            float speed = KiraKv("kira_w", "flight_speed", 1450f);
            float armDelay = KiraKv("kira_w", "arm_delay", 0.30f);
            float kbDelay = KiraKv("kira_w", "coin_knockback_delay", Core.KiraD.DefaultCoinKnockbackDelay);
            float dur = KiraKv("kira_w", "coin_duration", 16.0f);
            float alertRad = KiraKv("kira_w", "coin_alert_radius", 140f);
            int charges = Mathf.RoundToInt(KiraKv("kira_w", "max_charges", 3f)) + (pocket ? KiraTalents.PocketChangeExtraCharges : 0);
            float restore = KiraKv("kira_w", "charge_restore_time", 7.0f);

            var desc = DescriptionBlocks.Create()
                .Summary("Бросает заряженную золотую монету, отскакивающую от стен и замирающую на земле как мина для подрыва D. Звенит и вспыхивает при приближении врага.")
                .Stat("Дальность и скорость", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(speed, "0"))}")
                .Stat("Взвод и время жизни", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(armDelay, "0.##"))} · лежит {DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0"))}")
                .Stat("Отбрасывание врагов", $"только спустя {DescriptionBlocks.Val(DescriptionBlocks.Sec(kbDelay, "0.#"))} на земле {DescriptionBlocks.Muted("(независимо от талантов; урон и прыжок Киры работают сразу)")}")
                .Stat("Радиус сигнала", DescriptionBlocks.Val(DescriptionBlocks.Num(alertRad, "0")))
                .Stat("Заряды", $"{DescriptionBlocks.Val(charges.ToString())} · восстановление {DescriptionBlocks.Val(DescriptionBlocks.Sec(restore, "0.#"))}");

            if (pocket)
            {
                desc.Talent("white", "КАРМАННАЯ МЕЛОЧЬ",
                    $"Зарядов +{KiraTalents.PocketChangeExtraCharges}, дальность +{DescriptionBlocks.Num(KiraTalents.PocketChangeBonusRange, "0")}; отскок монеты от стены убирает задержку взвода {DescriptionBlocks.Sec(armDelay, "0.##")} для урона (не ускоряет {DescriptionBlocks.Sec(kbDelay, "0.#")} до отбрасывания врагов).",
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
            TargetRejectReason = (_, _, caster, ability, target) =>
                ability is Core.KiraE ke && target == caster && caster != null && caster.HasTalent(KiraTalents.StrayCatMath)
                && ke.AirShieldCooldownRemaining > 0.02f
                    ? $"ЩИТ НА ПЕРЕЗАРЯДКЕ ({ke.AirShieldCooldownRemaining:0.0} с)"
                    : null,
        };

        static string DescribeKiraE(Ability a, Unit u)
        {
            bool compressed = u != null && u.HasTalent(KiraTalents.CompressedAir);
            bool vacuum = u != null && u.HasTalent(KiraTalents.StrayCatVacuum);
            bool math = u != null && u.HasTalent(KiraTalents.StrayCatMath);
            float range = KiraKv("kira_e", "cast_range", 900f) + (compressed ? KiraTalents.CompressedAirBonusRange : 0f);
            float drift = KiraKv("kira_e", "drift_speed", 680f) + (compressed ? KiraTalents.CompressedAirBonusDriftSpeed : 0f);
            float hover = KiraKv("kira_e", "hover_duration", 12.0f);
            float reveal = KiraKv("kira_e", "reveal_radius", 320f);
            int charges = Mathf.RoundToInt(KiraKv("kira_e", "max_charges", 2f));
            float restore = KiraKv("kira_e", "charge_restore_time", 8.5f);
            float bubbleMult = KiraKv("kira_d", "bubble_damage_multiplier", 1.50f) + (compressed ? KiraTalents.CompressedAirBonusIntScale : 0f);
            float blastRad = KiraKv("kira_d", "blast_radius", 270f);

            var desc = DescriptionBlocks.Create()
                .Summary("Выпускает плавно дрейфующий пузырь сжатого воздуха, замирающий в выбранной точке как парящая мина для подрыва D или пинка Q.")
                .Stat("Урон взрыва", $"{DescriptionBlocks.Damage(KiraIntDmg(u, bubbleMult), $"{DescriptionBlocks.Num(bubbleMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· радиус {DescriptionBlocks.Num(blastRad, "0")}")}")
                .Stat("Дальность и скорость", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · дрейф {DescriptionBlocks.Val(DescriptionBlocks.Num(drift, "0"))}")
                .Stat("Время парения", DescriptionBlocks.Val(DescriptionBlocks.Sec(hover, "0.#")))
                .Stat("Заметность для врагов", $"проявляется ближе {DescriptionBlocks.Val(DescriptionBlocks.Num(reveal, "0"))}")
                .Stat("Заряды", $"{DescriptionBlocks.Val(charges.ToString())} · восстановление {DescriptionBlocks.Val(DescriptionBlocks.Sec(restore, "0.#"))}");

            if (vacuum)
            {
                desc.Talent("yellow", "ВАКУУМНЫЙ ВЫСТРЕЛ STRAY CAT",
                    $"Пинок Q или волна соседнего взрыва D запускают пузырь со скоростью {DescriptionBlocks.Num(KiraTalents.VacuumShotSpeed, "0")}, увлекая первого врага на {DescriptionBlocks.Num(KiraTalents.VacuumCarryDistance, "0")} с повторным взрывом через {DescriptionBlocks.Sec(KiraTalents.VacuumSecondBlastDelay, "0.##")}.",
                    "Hud/kira_e");
            }
            if (math)
            {
                desc.Talent("yellow", "STRAY CAT: МАТЕМАТИЧЕСКИЙ РАСЧЁТ",
                    $"Летящие пузыри проходят сквозь стены, доворачивают к курсору и мягко наводятся на «Тепловую метку». Alt+E (отдельная перезарядка {DescriptionBlocks.Sec(KiraTalents.AirShieldCooldown, "0")}, не тратит заряды E) окружает Киру щитом 2-го уровня на {DescriptionBlocks.Sec(KiraTalents.AirShieldDuration, "0.#")} с контрвзрывом ({DescriptionBlocks.Num(KiraTalents.AirShieldBurstDamageMult, "0.##")} × ИНТ) и отскоком на {DescriptionBlocks.Num(KiraTalents.AirShieldSelfLeapDistance, "0")}.",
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
            bool demo = u != null && u.HasTalent(KiraTalents.Demolitionist);
            bool jumpShield = u != null && u.HasTalent(KiraTalents.BlastJumpShield);
            bool compressed = u != null && u.HasTalent(KiraTalents.CompressedAir);
            bool vacuum = u != null && u.HasTalent(KiraTalents.StrayCatVacuum);
            bool touched = u != null && u.HasTalent(KiraTalents.AlreadyTouched);

            float contactMult = KiraKv("kira_d", "contact_damage_multiplier", 1.50f);
            float coinMult = KiraKv("kira_d", "mine_damage_multiplier", 1.65f);
            float bubbleMult = KiraKv("kira_d", "bubble_damage_multiplier", 1.50f) + (compressed ? KiraTalents.CompressedAirBonusIntScale : 0f);
            float propMult = KiraKv("kira_d", "prop_damage_multiplier", 2.15f) + (demo ? KiraTalents.DemolitionistBonusPropIntScale : 0f);
            float blastRad = kd != null ? kd.BlastRadius : KiraKv("kira_d", "blast_radius", 270f);
            float propRad = kd != null ? kd.PropBlastRadius : KiraKv("kira_d", "prop_blast_radius", 325f);
            float spacing = touched ? KiraTalents.AlreadyTouchedMinMineSpacing : (kd != null ? kd.MinMineSpacing : KiraKv("kira_d", "min_mine_spacing", 225f));
            int maxMines = Mathf.RoundToInt(KiraKv("kira_d", "max_mines", 5f))
                + (jumpShield ? KiraTalents.BlastJumpExtraMaxMines : 0)
                + (touched ? KiraTalents.AlreadyTouchedExtraMaxMines : 0);

            float kbDist = KiraKv("kira_d", "knockback_distance", 330f);
            float kbDur = KiraKv("kira_d", "knockback_duration", 0.42f);
            float coinKbDelay = KiraKv("kira_w", "coin_knockback_delay", Core.KiraD.DefaultCoinKnockbackDelay);
            float jumpDist = KiraKv("kira_d", "blast_jump_distance", 350f) + (jumpShield ? KiraTalents.BlastJumpBonusDistance : 0f);
            float jumpCd = KiraKv("kira_d", "blast_jump_cooldown", 5.5f);
            float chainPct = KiraKv("kira_d", "chain_bonus_percent", 15f);
            float heatDur = KiraKv("kira_d", "heat_mark_duration", 6.0f);

            string mineDmgText = $"{DescriptionBlocks.Damage(KiraIntDmg(u, coinMult), $"{DescriptionBlocks.Num(coinMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· пузырь E {DescriptionBlocks.Num(bubbleMult, "0.##")} × ИНТ · радиус {DescriptionBlocks.Num(blastRad, "0")}")}";

            var desc = DescriptionBlocks.Create()
                .Summary("Щелчок детонатора вручную подрывает ближайшую к точке мину (W, E или объект Q) либо заряды «Первой бомбы» на враге, отбрасывая цели по выбранному вектору и помечая их «Тепловой меткой». Неподвижные мины не взрываются сами при сближении, а заминированный объект, запущенный другим героем, можно подорвать по D в полёте — либо он сам взрывается при попадании во врага.")
                .Stat("Урон заряда контакта", $"{DescriptionBlocks.Damage(KiraIntDmg(u, contactMult), $"{DescriptionBlocks.Num(contactMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted("за заряд")}")
                .Stat("Урон мины (W / E)", mineDmgText)
                .Stat("Урон объекта (Q)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, propMult), $"{DescriptionBlocks.Num(propMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· радиус {DescriptionBlocks.Num(propRad, "0")}")}")
                .Stat("Вектор и контроль", $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(kbDist, "0"))} · во время полёта ({DescriptionBlocks.Val(DescriptionBlocks.Sec(kbDur, "0.##"))}) {DescriptionBlocks.Ctrl("обездвиживание")} {DescriptionBlocks.Muted($"(запрещает ходьбу и останавливает рывки, без оглушения; монеты W отбрасывают только спустя {DescriptionBlocks.Sec(coinKbDelay, "0.#")} на земле)")}")
                .Stat("Ручная серия подрывов", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(chainPct, "0")}%")} урона за звено {DescriptionBlocks.Muted($"(до {Core.KiraD.MaxManualChainStacks} звеньев)")} · «Тепловая метка» {DescriptionBlocks.Val(DescriptionBlocks.Sec(heatDur, "0.#"))}")
                .Stat("Взрывной прыжок Киры", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(jumpDist, "0"))} · перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(jumpCd, "0.#"))} {DescriptionBlocks.Muted("(от своей монеты W или пузыря E рядом, без урона по себе)")}")
                .Stat("Управление D", $"клик — подрыв по направлению от Киры (или к следующей мине впереди) · {DescriptionBlocks.Val("удержание D + перетаскивание")} — точный вектор отбрасывания/прыжка")
                .Stat("Alt+D (на себя)", $"мгновенный подрыв ближайшей к Кире бомбы без перетаскивания: рядом со своей монетой W {DescriptionBlocks.Muted("(до окончания взвода даёт только прыжок, без урона врагам)")} или пузырём E — сразу {DescriptionBlocks.Guard("«Взрывной прыжок»")} вперёд по направлению взгляда; при активном воздушном щите E — подрывает щит")
                .Note($"Одновременно активно до {maxMines} мин с минимальным расстоянием {DescriptionBlocks.Num(spacing, "0")} между ними. Во время активной T («Казнь») Alt+D запускает жертву в сторону Киры.");

            if (jumpShield)
            {
                desc.Talent("white", "ВЗРЫВНОЙ МАНЁВР",
                    $"Во время полёта во взрывном прыжке Кира получает круговой щит 1-го уровня; лимит мин +{KiraTalents.BlastJumpExtraMaxMines}, дальность прыжка +{DescriptionBlocks.Num(KiraTalents.BlastJumpBonusDistance, "0")}.",
                    "Hud/kira_d");
            }
            if (vacuum)
            {
                desc.Talent("yellow", "ВАКУУМНЫЙ ВЫСТРЕЛ STRAY CAT",
                    "Взрыв рядом с парящим пузырём E запускает его как вакуумный снаряд; сбитые снарядами мины взрываются на месте и уничтожают снаряды 1-го уровня.",
                    "Hud/kira_e");
            }
            if (touched)
            {
                desc.Talent("red", "KILLER QUEEN УЖЕ ПРИКОСНУЛСЯ К ЭТОМУ…",
                    $"Неподвижные мины скрыты без истинного зрения, подрыв запускает цепную детонацию соседних мин; 3 заряда контакта наносят чистый урон, а любой взрыв D добивает вражеского героя при ≤{DescriptionBlocks.Num(KiraTalents.AlreadyTouchedExecuteThresholdFraction * 100f, "0")}% максимального здоровья.",
                    "Hud/kira_d");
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
            bool heavy = u != null && u.HasTalent(KiraTalents.HeavyArmor);
            bool severed = u != null && u.HasTalent(KiraTalents.SeveredHand);
            bool noWeak = u != null && u.HasTalent(KiraTalents.NoWeaknesses);
            float dur = KiraKv("kira_f", "duration", 11.0f) + (noWeak ? KiraTalents.NoWeaknessesBonusShaDuration : 0f);
            float maxHp = KiraKv("kira_f", "sha_max_health", Core.KiraF.DefaultShaMaxHealth)
                + (heavy ? KiraTalents.HeavyArmorBonusShaHp : 0f)
                + (noWeak ? KiraTalents.NoWeaknessesBonusShaHp : 0f);
            float mr = KiraKv("kira_f", "sha_magic_resist", Core.KiraF.DefaultShaMagicResist * 100f);
            float searchRad = KiraKv("kira_f", "search_radius", 1200f);
            float minSpd = KiraKv("kira_f", "min_move_speed", 210f);
            float baseSpd = KiraKv("kira_f", "move_speed", 460f) + (heavy ? KiraTalents.HeavyArmorBonusShaSpeed : 0f);
            float markSpd = KiraKv("kira_f", "marked_move_speed", 545f) + (heavy ? KiraTalents.HeavyArmorBonusShaSpeed : 0f);
            float pounceRange = KiraKv("kira_f", "pounce_range", 360f);
            float windup = KiraKv("kira_f", "windup_duration", 0.42f);
            float pounceDur = KiraKv("kira_f", "pounce_duration", 0.38f);
            float fuseDur = KiraKv("kira_f", "fuse_duration", 0.22f);
            float blastRad = KiraKv("kira_f", "blast_radius", 340f);
            float baseMult = KiraKv("kira_f", "base_damage_multiplier", 1.80f) + (heavy ? KiraTalents.HeavyArmorBonusShaIntScale : 0f);
            float markMult = baseMult + KiraKv("kira_f", "marked_bonus_multiplier", 0.55f);
            float stun = KiraKv("kira_f", "stun_duration", 0.30f);
            float rearm = KiraKv("kira_f", "rearm_delay", 2.0f);
            float interceptDmg = KiraKv("kira_f", "intercept_damage_threshold", 90f);
            float puntDmg = KiraKv("kira_f", "punt_damage_threshold", 35f);
            float flipDur = KiraKv("kira_f", "flipped_duration", 1.25f);
            float handSlow = KiraKv("kira_f", "left_hand_slow_percent", 28f);

            var desc = DescriptionBlocks.Create()
                .Summary("Выбрасывает с левой руки бронированную гусеничную бомбу с собственным запасом здоровья, которая с разгоном преследует видимых врагов с приоритетом на цели под «Тепловой меткой», приседает с фиксацией зоны прыжка, перепрыгивает к цели и взрывается по широкой площади.")
                .Stat("Урон взрыва", $"{DescriptionBlocks.Damage(KiraIntDmg(u, baseMult), $"{DescriptionBlocks.Num(baseMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· радиус {DescriptionBlocks.Num(blastRad, "0")}")}")
                .Stat("По «Тепловой метке»", DescriptionBlocks.Damage(KiraIntDmg(u, markMult), $"{DescriptionBlocks.Num(markMult, "0.##")} × ИНТ", isPure: false))
                .Stat("Прыжок и подрыв", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(pounceRange, "0"))} · {DescriptionBlocks.Val(DescriptionBlocks.Sec(windup, "0.##"))} → {DescriptionBlocks.Val(DescriptionBlocks.Sec(pounceDur, "0.##"))} → {DescriptionBlocks.Val(DescriptionBlocks.Sec(fuseDur, "0.##"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(stun, "0.##"))}")
                .Stat("Прочность и разгон", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(maxHp, "0"))} здоровья · {DescriptionBlocks.Val($"{DescriptionBlocks.Num(mr, "0")}%")} сопр. магии · скорость {DescriptionBlocks.Val($"{DescriptionBlocks.Num(minSpd, "0")} → {DescriptionBlocks.Num(baseSpd, "0")}")} {DescriptionBlocks.Muted($"(по метке до {DescriptionBlocks.Num(markSpd, "0")} · поиск {DescriptionBlocks.Num(searchRad, "0")})")}")
                .Stat("Длительность и взвод", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0"))} · повторный взвод {DescriptionBlocks.Val(DescriptionBlocks.Sec(rearm, "0.#"))}")
                .Note(noWeak
                    ? $"Талант «Sheer Heart Attack не имеет слабостей!»: замедление левой руки снято, мелкие удары больше не отбрасывают и не сбивают прыжок, но получение {DescriptionBlocks.Num(KiraTalents.NoWeaknessesBurstStaggerDamage, "0")} урона за {DescriptionBlocks.Sec(KiraTalents.NoWeaknessesBurstStaggerWindow, "0.#")} всё ещё переворачивает бомбу на спину (оглушение, смещение, парирование и разрушение брони также действуют)."
                    : $"Противодействие: удары от {DescriptionBlocks.Num(puntDmg, "0")} урона отбрасывают бомбу и сбивают разгон; оглушение, смещение, парирование взрыва или {DescriptionBlocks.Num(interceptDmg, "0")} урона во время приседа и прыжка срывают подрыв и переворачивают её на спину на {DescriptionBlocks.Sec(flipDur, "0.##")}. Пока бомба перевёрнута, оглушена, отброшена, замедлена более чем на 15% или разрушена, тяжесть левой руки замедляет Киру на {DescriptionBlocks.Num(handSlow, "0")}%.")
                .Recast(noWeak ? $"ПОВТОРНОЕ F (КД {DescriptionBlocks.Sec(KiraTalents.NoWeaknessesCommandPounceCooldown, "0")}) · УПРАВЛЕНИЕ · ALT+F · ОТЗЫВ" : "ПОВТОРНОЕ F · ОТЗЫВ БОМБЫ",
                    noWeak
                        ? $"Повторное F по точке (перезарядка {DescriptionBlocks.Sec(KiraTalents.NoWeaknessesCommandPounceCooldown, "0")}) перенаправляет Sheer Heart Attack к курсору — даже если она уже захватила цель или присела для прыжка (прыжок до {DescriptionBlocks.Num(KiraTalents.NoWeaknessesCommandPounceRange, "0")}, либо переезд туда во время взвода). Применение Alt+F мгновенно отзывает бомбу."
                        : "Досрочно отзывает Sheer Heart Attack обратно в руку, снимает замедление левой руки и переводит способность на полную перезарядку.",
                    "Hud/kira_f");

            if (severed)
            {
                string bind = GameSettings.Current != null
                    ? GameSettings.Current.GetActionBind(ActionBinding.SeveredHand).FormatShort()
                    : "Z";
                if (string.IsNullOrEmpty(bind)) bind = "Z";
                desc.Talent("yellow", "ОТРЕЗАТЬ РУКУ!",
                    $"1 раз за раунд по клавише {bind} (в том числе в оглушении): −{DescriptionBlocks.Num(KiraTalents.SeveredHandMaxHpLossFraction * 100f, "0")}% макс. здоровья до конца раунда (текущее опускается до нового максимума, если выше), развеивание, рывок, невидимость, ползучая кисть-мина и «Ярость» Sheer Heart Attack на {DescriptionBlocks.Sec(KiraTalents.SeveredHandShaEnrageDuration, "0.#")} (мгновенно встаёт с переворота, сбрасывает задержку взвода, +{DescriptionBlocks.Num(KiraTalents.SeveredHandShaEnrageSpeedBonus, "0")} скорости и сразу прыгает при наличии цели рядом).",
                    "Hud/kira_f");
            }
            if (noWeak)
            {
                desc.Talent("red", "SHEER HEART ATTACK НЕ ИМЕЕТ СЛАБОСТЕЙ!",
                    $"Шкала жара (до +{DescriptionBlocks.Num(KiraTalents.NoWeaknessesMaxDamageBonusFraction * 100f, "0")}% урона и +{DescriptionBlocks.Num(KiraTalents.NoWeaknessesMaxRadiusBonus, "0")} радиуса), цепной подрыв мин Киры и вдвое более быстрый взвод после попадания по «Тепловой метке».",
                    "Hud/kira_f");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual KiraSeveredHandVis = new AbilityVisual
        {
            Icon = "Hud/kira_f",
            Title = "Отрезать руку!",
            Describe = _ => "Один раз за раунд отрубает левую руку, сбрасывая обычные ослабления, отпрыгивая в невидимость и оставляя ползучую кисть-мину.",
        };

        static readonly AbilityVisual KiraRVis = new AbilityVisual
        {
            Icon = "Hud/kira_r",
            Title = "Шквал Killer Queen",
            Describe = a => DescribeKiraR(a, null),
            DescribeWithUnit = DescribeKiraR,
        };

        static string DescribeKiraR(Ability a, Unit u)
        {
            bool relentless = u != null && u.HasTalent(KiraTalents.RelentlessRush);
            bool show = u != null && u.HasTalent(KiraTalents.DetonatorShow);
            float dmgScale = relentless ? KiraTalents.RelentlessRushRDamageMultiplier : 1f;
            float rushDist = KiraKv("kira_r", "rush_distance", 440f) + (relentless ? KiraTalents.RelentlessRushBonusRangeRT : 0f);
            float dur = KiraKv("kira_r", "barrage_duration", 0.90f);
            float windup = KiraKv("kira_r", "finisher_windup_duration", 0.22f);
            int ticks = Mathf.RoundToInt(KiraKv("kira_r", "barrage_ticks", 10f));
            float pushPerHit = KiraKv("kira_r", "barrage_push_per_hit", 18f);
            float totalPush = ticks * pushPerHit;
            float tickMult = KiraKv("kira_r", "tick_damage_multiplier", 0.14f) * dmgScale;
            float finMult = KiraKv("kira_r", "finisher_damage_multiplier", 1.35f) * dmgScale;
            float kbDist = KiraKv("kira_r", "finisher_knockback_distance", 320f);
            float stun = KiraKv("kira_r", "finisher_stun_duration", 0.42f);
            int stacks = Mathf.RoundToInt(KiraKv("kira_r", "applied_contact_stacks", 1f));
            string stackWord = stacks == 1 ? "заряд" : "заряда";

            var desc = DescriptionBlocks.Create()
                .Summary("Рывок стенда с захватом: Killer Queen устремляется в выбранном направлении, хватает первого вражеского героя на пути, проталкивает его вперёд под шквалом быстрых ударов и завершает серию мощным взрывным ударом ладонью с наложением заряда «Первой бомбы».")
                .Stat("Дальность рывка стенда", DescriptionBlocks.Val(DescriptionBlocks.Num(rushDist, "0")))
                .Stat("Серия ударов", $"{DescriptionBlocks.Val($"{ticks}×")} по {DescriptionBlocks.Damage(KiraIntDmg(u, tickMult), $"{DescriptionBlocks.Num(tickMult, "0.##")} × ИНТ", isPure: false)} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0.##"))} {DescriptionBlocks.Muted($"· проталкивание до {DescriptionBlocks.Num(totalPush, "0")}")}")
                .Stat("Взрывной финал", $"{DescriptionBlocks.Damage(KiraIntDmg(u, finMult), $"{DescriptionBlocks.Num(finMult, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"(замах {DescriptionBlocks.Sec(windup, "0.##")})")}")
                .Stat("Контроль финала", $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(kbDist, "0"))} по направлению применения · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(stun, "0.##"))}")
                .Stat("Наложение зарядов", $"{DescriptionBlocks.Val($"+{stacks}")} {stackWord} «Первой бомбы» {DescriptionBlocks.Muted($"(до {KiraContactBombModifier.MaxStacks})")}");

            if (show)
            {
                desc.Talent("yellow", "ШОУ ДЕТОНАТОРА",
                    $"Направление шквала и финала можно поворачивать к курсору; удар жертвы о стену после финала вызывает повторный взрыв ({DescriptionBlocks.Num(KiraTalents.DetonatorShowRWallDamageMult, "0.##")} × ИНТ по области {DescriptionBlocks.Num(KiraTalents.DetonatorShowRWallRadius, "0")}, оглушение {DescriptionBlocks.Sec(KiraTalents.DetonatorShowRWallStun, "0.##")}).",
                    "Hud/kira_r");
            }
            return desc.ToString();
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
            bool relentless = u != null && u.HasTalent(KiraTalents.RelentlessRush);
            bool show = u != null && u.HasTalent(KiraTalents.DetonatorShow);
            float dashDist = KiraKv("kira_t", "dash_distance", 380f) + (relentless ? KiraTalents.RelentlessRushBonusRangeRT : 0f);
            float windowDur = KiraKv("kira_t", "window_duration", 3.0f);
            float maxDetRange = KiraKv("kira_t", "max_detonate_range", 1350f);
            float grabStun = KiraKv("kira_t", "grab_stun_duration", 0.48f);
            float b1 = KiraKv("kira_t", "blast1_damage_multiplier", 0.90f);
            float b2 = KiraKv("kira_t", "blast2_damage_multiplier", 1.15f);
            float b3 = KiraKv("kira_t", "blast3_damage_multiplier", 1.50f);
            float s1 = KiraKv("kira_t", "blast1_stun_duration", 0.28f);
            float s2 = KiraKv("kira_t", "blast2_stun_duration", 0.30f);
            float d1 = KiraKv("kira_t", "blast1_launch_distance", 280f);
            float d2 = KiraKv("kira_t", "blast2_launch_distance", 350f);
            float d3 = KiraKv("kira_t", "finisher_launch_distance", 460f);
            float stun = KiraKv("kira_t", "finisher_stun_duration", 0.65f);

            var desc = DescriptionBlocks.Create()
                .Summary("Кира и Killer Queen совершают выпад и помечают первого вражеского героя на пути тремя ручными зарядами «Первой бомбы». Ничего не взрывается автоматически — каждый взрыв активируется только вручную нажатием D или T и отбрасывает врага в направлении курсора.")
                .Stat("Захват и дальность подрыва", $"выпад {DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(grabStun, "0.##"))} · макс. дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(maxDetRange, "0"))}")
                .Stat("1-й ручной взрыв (D / T)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, b1), $"{DescriptionBlocks.Num(b1, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· отлёт {DescriptionBlocks.Num(d1, "0")} · оглушение {DescriptionBlocks.Sec(s1, "0.##")}")}")
                .Stat("2-й ручной взрыв (D / T)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, b2), $"{DescriptionBlocks.Num(b2, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· отлёт {DescriptionBlocks.Num(d2, "0")} · оглушение {DescriptionBlocks.Sec(s2, "0.##")}")}")
                .Stat("3-й финальный взрыв (D / T)", $"{DescriptionBlocks.Damage(KiraIntDmg(u, b3), $"{DescriptionBlocks.Num(b3, "0.##")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted($"· отлёт {DescriptionBlocks.Num(d3, "0")} · оглушение {DescriptionBlocks.Sec(stun, "0.##")}")}")
                .Stat("Окно подрыва", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(windowDur, "0.#"))} {DescriptionBlocks.Muted("(без перезарядки между взрывами; продлевается после каждого взрыва; снимается развеиванием; без нажатия заряды гаснут)")}")
                .Note("Кира сохраняет свободу передвижения между подрывами и может быстро подрывать заряды подряд в воздухе, подбрасывая врага всё выше. Кнопка D ярко подсвечивается со счётчиком оставшихся зарядов (3/3 → 1/3), а каждый взрыв способен отбросить врага прямо в расставленные монеты W и пузыри E.");

            if (show)
            {
                desc.Talent("yellow", "ШОУ ДЕТОНАТОРА",
                    $"Взрывы T наносят {DescriptionBlocks.Num(KiraTalents.DetonatorShowTSplashRatio * 100f, "0")}% урона соседям в радиусе {DescriptionBlocks.Num(KiraTalents.DetonatorShowTAoeRadius, "0")}, детонируют мины на пути, взрываются повторно о стены ({DescriptionBlocks.Num(KiraTalents.DetonatorShowTWallDamageMult, "0.##")} × ИНТ) и при попадании в мину или стену открывают 4-й взрыв ({DescriptionBlocks.Num(KiraTalents.DetonatorShowTBlast4DamageMult, "0.##")} × ИНТ).",
                    "Hud/kira_t");
            }
            return desc.ToString();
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
            float implantDur = KiraKv("kira_g", "implant_duration", 10.0f);
            float minLoopDur = KiraKv("kira_g", "min_fate_loop_duration", 5.5f);
            float maxHpPct = KiraKv("kira_g", "fated_blast_max_hp_percent", 50.0f);
            float assistMaxHpPct = KiraKv("kira_g", "fated_assist_max_hp_percent", 50.0f);
            float finalStun = KiraKv("kira_g", "fated_blast_stun_duration", 2.0f);
            float assistStun = KiraKv("kira_g", "fated_assist_stun_duration", 1.2f);
            float minDoomPct = KiraKv("kira_g", "min_doom_damage_percent", 5.0f);

            return DescriptionBlocks.Create()
                .Summary("Тайно внедряет Killer Queen в союзного героя или самого Киру (невидимо для врагов). Если носитель погибает в течение окна действия, смерть предотвращается, весь бой откатывается к моменту применения, а убийца и соучастники обречены взорваться при повторном достижении этой временной точки.")
                .Stat("Дальность и окно гибели", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · {DescriptionBlocks.Val(DescriptionBlocks.Sec(implantDur, "0.#"))} {DescriptionBlocks.Muted("(враги не видят носителя)")}")
                .Stat("Откат времени", $"к моменту применения {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(implantDur, "0.#")} назад · возвращает здоровье, позиции, объекты, перезарядки и павших союзников)")}")
                .Stat("Отсчёт до взрыва", $"равен времени до гибели носителя {DescriptionBlocks.Muted($"(от {DescriptionBlocks.Sec(minLoopDur, "0.#")} до {DescriptionBlocks.Sec(implantDur, "0.#")})")}")
                .Stat("Взрыв убийцы", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(maxHpPct, "0")}%")} от максимального здоровья {DescriptionBlocks.Muted("(чистый урон)")} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(finalStun, "0.#"))}")
                .Stat("Взрыв соучастников", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(assistMaxHpPct, "0")}%")} макс. здоровья {DescriptionBlocks.Muted($"(чистый урон · при уроне ≥{DescriptionBlocks.Num(minDoomPct, "0")}% макс. здоровья носителя)")} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(assistStun, "0.#"))}")
                .Note("Стенд Killer Queen и Sheer Heart Attack (F) отключены всё время действия способности — и при ожидании, и после отката вплоть до взрыва. Если носитель не погибает, полная перезарядка не возвращается; применить способность можно один раз за раунд. Не снимается развеиванием и обрывается при гибели Киры.")
                .ToString();
        }
    }
}
