using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal const string MetalBatQSwingMdx = "war3mapimported/metal_bat_q_swing.mdx";
        internal const string MetalBatQSwingRMdx = "war3mapimported/metal_bat_q_swing_r.mdx";
        internal const string MetalBatRSlamMdx = "war3mapimported/metal_bat_r_slam.mdx";
        internal const string MetalBatOverheadSlamMdx = "war3mapimported/metal_bat_overhead_slam.mdx";
        internal const string MetalBatTornadoMdx = "war3mapimported/metal_bat_tornado.mdx";
        internal const string MetalBatAirDashMdx = "war3mapimported/metal_bat_air_dash.mdx";
        internal const string MetalBatBatBurstMdx = "war3mapimported/metal_bat_bat_burst.mdx";
        internal const string MetalBatProjTrailMdx = "war3mapimported/metal_bat_proj_trail.mdx";
        internal const string MetalBatBarrageMdx = "war3mapimported/metal_bat_barrage.mdx";
        internal const string MetalBatGatherMdx = "war3mapimported/metal_bat_gather.mdx";
        internal const string MetalBatBlinkMdx = "war3mapimported/metal_bat_blink.mdx";
        internal const string MetalBatGroundShatterMdx = "war3mapimported/metal_bat_ground_shatter.mdx";
        internal const string MetalBatRFissureMdx = "war3mapimported/metal_bat_r_fissure.mdx";
        internal const string MetalBatTCataclysmMdx = "war3mapimported/metal_bat_t_cataclysm.mdx";
        internal const string MetalBatBloodBurstMdx = "war3mapimported/bloodex2.mdx";

        internal static Texture2D MetalBatDIcon => MetalBatD.IconTexture;
        internal static Texture2D MetalBatQIcon => MetalBatQ.IconTexture;
        internal static Texture2D MetalBatEIcon => MetalBatE.IconTexture;
        internal static Texture2D MetalBatFIcon => MetalBatF.IconTexture;
        internal static Texture2D MetalBatRIcon => MetalBatR.IconTexture;
        internal static Texture2D MetalBatTUnbrokenIcon => MetalBatTUnbroken.IconTexture;
        internal static Texture2D MetalBatTCatchIcon => MetalBatTCatch.IconTexture;
        internal static Texture2D MetalBatComboIcon => MetalBatCombo.IconTexture;

        static float MbApDmg(Unit u, float mult) =>
            u != null ? Core.MetalBatD.AttackPower(u) * mult : 0f;

        static readonly AbilityVisual MetalBatD = new AbilityVisual
        {
            Icon = "Hud/metal_bat_d",
            Title = "Боевой Дух и Глаз Бэттера",
            Describe = a => DescribeMetalBatD(a, null),
            DescribeWithUnit = DescribeMetalBatD,
        };

        static string DescribeMetalBatD(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatD d)) return null;
            bool streetTough = MetalBatTalents.HasStreetTough(u);
            bool spiritGrip = MetalBatTalents.HasSpiritGrip(u);
            bool unbroken = MetalBatTalents.HasUnbrokenSpirit(u);
            bool technicality = MetalBatTalents.HasTechnicality(u);

            float decayDelay = d.SpiritDecayDelay + (streetTough ? MetalBatTalents.StreetToughDecayDelayBonus : 0f);
            float slowAngle = d.EffectiveSlowAngle(u);
            int slowPct = Mathf.RoundToInt((1f - d.SlowSpeedScale) * 100f);
            float spiritPerBat = spiritGrip ? MetalBatTalents.SpiritGripBatSpirit : d.SpiritOnBat;

            float maxSpirit = d.MaxSpirit(u);
            float maxMsBonus = unbroken ? d.MaxSpiritMoveSpeed * 1.25f : d.MaxSpiritMoveSpeed;
            float maxCastBonus = unbroken ? 20f : d.MaxSpiritCastSpeedPct;
            float strPer10 = d.EffectiveStrengthPer10Spirit(u);
            float maxStrBonus = (maxSpirit / 10f) * strPer10;

            string takenSpirit = streetTough
                ? $"урон по герою ({DescriptionBlocks.Val($"+{DescriptionBlocks.Num(MetalBatTalents.StreetToughSpiritTakenScale, "0.##")}")} за {DescriptionBlocks.Num(d.SpiritPerDamageDivisor, "0")} урона)"
                : $"урон по герою ({DescriptionBlocks.Val("+1")} за {DescriptionBlocks.Num(d.SpiritPerDamageDivisor, "0")} урона)";
            string eyeGeo = slowAngle >= 359.5f
                ? $"круг {DescriptionBlocks.Val("360°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(d.SlowRadius, "0"))}"
                : $"сектор {DescriptionBlocks.Val($"{DescriptionBlocks.Num(slowAngle, "0")}°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(d.SlowRadius, "0"))}";
            string wallExtra = MetalBatTalents.HasTemperedBat(u)
                ? $" {DescriptionBlocks.Muted($"· о стену: −{DescriptionBlocks.Num(MetalBatTalents.TemperedBatSlowPct, "0")}% скорости передвижения на {DescriptionBlocks.Sec(MetalBatTalents.TemperedBatCrippleDuration, "0.#")}")}"
                : "";
            string propStunExtra = technicality
                ? $" · прямое попадание запущенным объектом оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(MetalBatTalents.TechnicalityPropStunDuration))}"
                : "";

            var desc = DescriptionBlocks.Create()
                .Summary("Копит Боевой Дух в бою, усиливая Силу, скорость передвижения и скорость подготовки способностей, а также замедляет чужие снаряды вблизи для отбивания.")
                .Stat("Боевой Дух",
                    $"0–{DescriptionBlocks.Val(DescriptionBlocks.Num(maxSpirit, "0"))} · {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(strPer10, "0.#")} СИЛ")} за 10 Духа {DescriptionBlocks.Muted($"(до +{DescriptionBlocks.Num(maxStrBonus, "0.#")})")} · до {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(maxMsBonus, "0.##")}")} скорости передвижения · до {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(maxCastBonus, "0")}%")} скорости подготовки и анимаций {DescriptionBlocks.Muted("(без бонуса к LVL)")}")
                .Stat("Набор и спад",
                    $"{takenSpirit}, попадания способностями ({DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.SpiritOnAbilityHit, "0")}")}), отбивание вражеских снарядов и попадания объектами ({DescriptionBlocks.Val($"+{DescriptionBlocks.Num(spiritPerBat, "0")}")}), столкновения ({DescriptionBlocks.Val("+8")}) {DescriptionBlocks.Muted($"· вне боя через {DescriptionBlocks.Sec(decayDelay, "0.#")} спадает по {DescriptionBlocks.Num(d.SpiritDecayPerSec, "0.#")}/с")}")
                .Stat("Глаз Бэттера",
                    $"{eyeGeo} · замедляет чужие неотбитые снаряды на {DescriptionBlocks.Ctrl($"−{slowPct}%")} {DescriptionBlocks.Muted($"(×{DescriptionBlocks.Num(d.SlowSpeedScale, "0.##")} · свои снаряды не замедляет)")}")
                .Stat("Боулинг",
                    $"столкновение врага со стеной, героем или объектом: {DescriptionBlocks.Damage(MbApDmg(u, d.WallSlamDamageMult), $"{DescriptionBlocks.Num(d.WallSlamDamageMult, "0.##")} × СИЛ", isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(d.WallSlamStun))}{wallExtra}")
                .Stat("Объекты",
                    $"отбитые снаряды получают {DescriptionBlocks.Guard("+1 LVL")} {DescriptionBlocks.Muted("(до LVL 5)")}{propStunExtra} · машины не разрушаются при попадании; малые объекты разбиваются о врага и остаются лежать при промахе")
                .Note("Холостые применения способностей и промахи Боевой Дух не накапливают.");

            if (unbroken)
            {
                float capPct = Mathf.Min(MetalBatTalents.UnbrokenHealMaxRoundCapFraction,
                    MetalBatTalents.UnbrokenHealBaseRoundCapFraction + d.RoundSpiritGained * MetalBatTalents.UnbrokenHealCapFractionPerSpirit) * 100f;
                string liveHeal = u != null
                    ? $" · осталось {DescriptionBlocks.Guard($"{Mathf.RoundToInt(d.UnbrokenRoundHealRemaining(u))}/{Mathf.RoundToInt(d.UnbrokenRoundHealCap(u))} HP")}"
                    : "";
                desc.TalentPoints("red", "НЕСЛОМЛЕННЫЙ ДУХ", null,
                    $"Предел Духа {DescriptionBlocks.Val(DescriptionBlocks.Num(MetalBatTalents.UnbrokenSpiritMaxSpirit, "0"))}, набор {DescriptionBlocks.Val($"+{Mathf.RoundToInt((MetalBatTalents.UnbrokenSpiritGainScale - 1f) * 100f)}%")}, до {DescriptionBlocks.Guard($"+{Mathf.RoundToInt(MetalBatTalents.UnbrokenSpiritMaxMagicResist * 100f)}%")} маг. сопротивления.",
                    $"При {DescriptionBlocks.Val("<50% HP")} лечит до {DescriptionBlocks.Guard("49% HP")} ({DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealBasePctPerSec * 100f, "0.##")}%–{DescriptionBlocks.Num((MetalBatTalents.UnbrokenHealBasePctPerSec + MetalBatTalents.UnbrokenHealSpiritPctPerSec) * 100f, "0.##")}% макс. HP/с; предел за раунд: {DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealBaseRoundCapFraction * 100f, "0.#")}% + {DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealCapFractionPerSpirit * 100f, "0.##")}% за 1 Духа, максимум {DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealMaxRoundCapFraction * 100f, "0")}% — сейчас {DescriptionBlocks.Val($"{DescriptionBlocks.Num(capPct, "0.#")}%")}{liveHeal}).",
                    $"При смертельном уроне {DescriptionBlocks.Muted("(1 раз за раунд)")} остаётся на {DescriptionBlocks.Guard("1 HP")}, пока есть Дух ({DescriptionBlocks.Num(MetalBatTalents.UnbrokenUndyingDrainEarly, "0")}/с первые {DescriptionBlocks.Sec(MetalBatTalents.UnbrokenUndyingEscalationTime, "0")}, затем {DescriptionBlocks.Num(MetalBatTalents.UnbrokenUndyingDrainLate, "0")}/с; гарантированная смерть через {DescriptionBlocks.Sec(MetalBatTalents.UnbrokenUndyingMaxDuration, "0")}, без воскрешения от Часов Данте).");
            }
            if (technicality)
            {
                desc.Talent(
                    "red",
                    "ТЕХНИЧНОСТЬ",
                    $"«Глаз Бэттера» действует на {DescriptionBlocks.Val("360°")}, а прямое попадание запущенным объектом оглушает врага на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(MetalBatTalents.TechnicalityPropStunDuration))}.");
            }
            if (spiritGrip)
            {
                desc.Talent(
                    "white",
                    "СИЛА ДУХА",
                    $"Отбитые вражеские снаряды наносят {DescriptionBlocks.Accent($"+{Mathf.RoundToInt(MetalBatTalents.SpiritGripBattedDamageBonus * 100f)}%")} урона, " +
                    $"отбивание вражеского снаряда или попадание запущенным объектом даёт {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(MetalBatTalents.SpiritGripBatSpirit, "0")}")} Духа, " +
                    $"а отбивание любого снаряда или объекта даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(MetalBatTalents.SpiritGripHastePct, "0")}%")} скорости передвижения на {DescriptionBlocks.Sec(MetalBatTalents.SpiritGripHasteDuration, "0.#")}.");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual MetalBatDHeavyBall = new AbilityVisual
        {
            Icon = "Hud/metal_bat_d2",
            Title = "Тяжёлый мяч",
            Clip = "spell_two",
            Rate = 1.0f,
            Tail = 0f,
            PlayOutRate = -1f,
            Shake = 7.0f,
            ShakeSeconds = 0.16f,
            Describe = a => DescribeMetalBatDHeavyBall(a, null),
            DescribeWithUnit = DescribeMetalBatDHeavyBall,
        };

        static string DescribeMetalBatDHeavyBall(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatDHeavyBall hb)) return null;
            float qKb = MetalBatTalents.HeavyBallQKnockbackDistance
                + (MetalBatTalents.HasTemperedBat(u) ? MetalBatTalents.TemperedBatKnockbackBonus : 0f);
            return DescriptionBlocks.Create()
                .Summary("Направленный в цель апперкот битой, подбрасывающий врага высоко в воздух и сбрасывающий перезарядку «Хоум-рана» (Q) для добивания.")
                .Stat("Урон", DescriptionBlocks.Damage(MbApDmg(u, hb.DamageMultiplier), $"{DescriptionBlocks.Num(hb.DamageMultiplier, "0.##")} × СИЛ", isPure: false))
                .Stat("Подбрасывание", $"обездвиживание в воздухе {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(hb.LaunchDuration))} {DescriptionBlocks.Muted("(без оглушения)")}")
                .Stat("Сброс Q", $"мгновенно откатывает {DescriptionBlocks.Val("Q")} {DescriptionBlocks.Muted("(+1 заряд при 2 зарядах Q)")}")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(hb.CastRange, "0")))
                .Talent(
                    "yellow",
                    "СИНЕРГИЯ С Q · ХОУМ-РАН",
                    $"Удар «Хоум-раном» (Q) по подброшенной цели бьёт её как объект: получает {DescriptionBlocks.Guard("+1 LVL")}, " +
                    $"доп. урон {DescriptionBlocks.Damage(MbApDmg(u, MetalBatTalents.HeavyBallQBonusDamageMult), $"{DescriptionBlocks.Num(MetalBatTalents.HeavyBallQBonusDamageMult, "0.##")} × СИЛ", isPure: false)}, " +
                    $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(MetalBatTalents.HeavyBallQStunDuration))}, " +
                    $"отправляет цель в полёт на {DescriptionBlocks.Val(DescriptionBlocks.Num(qKb, "0"))} и сметает всех врагов на пути, заставляя их лететь вместе.",
                    "Hud/metal_bat_q")
                .ToString();
        }

        static readonly AbilityVisual MetalBatQ = new AbilityVisual
        {
            Icon = "Hud/metal_bat_q",
            Title = "Хоум-ран",
            Clip = "spell_three",
            Rate = 1.0f,
            Tail = 0f,
            PlayOutRate = -1f,
            Shake = 6.5f,
            ShakeSeconds = 0.18f,
            Describe = a => DescribeMetalBatQ(a, null),
            DescribeWithUnit = DescribeMetalBatQ,
        };

        static string DescribeMetalBatQ(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatQ q)) return null;
            float dmgMult = q.EffectiveDamageMultiplier(u);
            float kb = q.EffectiveKnockbackDistance(u);
            int effLvl = q.EffectiveCombatLevel(u);
            int maxCharges = q.EffectiveMaxCharges(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Горизонтальный взмах битой перед собой, отбрасывающий врагов, отбивающий снаряды и запускающий уличные объекты.")
                .Stat("Урон", DescriptionBlocks.Damage(MbApDmg(u, dmgMult), $"{DescriptionBlocks.Num(dmgMult, "0.##")} × СИЛ", isPure: false))
                .Stat("Зона взмаха", $"полукруг {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.SwingAngle, "0")}°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(q.SwingRadius, "0"))}")
                .Stat("Отбрасывание", q.KnockbackStunDuration > 1e-4f
                    ? $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q.KnockbackStunDuration))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(kb, "0"))} {DescriptionBlocks.Muted("(боулинг)")}"
                    : $"{DescriptionBlocks.Val(DescriptionBlocks.Num(kb, "0"))} {DescriptionBlocks.Muted("(без оглушения · боулинг)")}")
                .Stat("Боевой Дух", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(q.SpiritOnHit, "0")}")} при попадании по врагу")
                .Stat("Отбивание", $"все снаряды до {DescriptionBlocks.Guard($"LVL {effLvl + 1}")} {DescriptionBlocks.Muted("· максимум")} {DescriptionBlocks.Val("1")} уличный или подброшенный (W/R) объект");

            if (maxCharges > 1)
            {
                float restore = q.EffectiveChargeRestoreTime(u);
                string chargeVal = u != null && q.Charges < maxCharges
                    ? $"{DescriptionBlocks.Val($"{q.Charges}/{maxCharges}")} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restore, "0.#")} (след. {DescriptionBlocks.Sec(q.ChargeRestoreRemaining, "0.0")})")}"
                    : (u != null
                        ? $"{DescriptionBlocks.Val($"{q.Charges}/{maxCharges}")} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restore, "0.#")}")}"
                        : $"{DescriptionBlocks.Val(maxCharges.ToString())} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restore, "0.#")}")}");
                desc.Stat("Заряды", chargeVal);
            }

            if (MetalBatTalents.HasBaseball(u))
            {
                string baseballBody = maxCharges > 1
                    ? $"При 0 оставшихся зарядах отбивание подброшенного W или R объекта возвращает 1 заряд Q; последующие такие броски за {DescriptionBlocks.Val(DescriptionBlocks.Sec(MetalBatTalents.BaseballChainWindow, "0.#"))} наносят на {DescriptionBlocks.Ctrl("−20%..−60%")} меньше урона."
                    : $"Отбивание подброшенного W или R объекта мгновенно сбрасывает перезарядку Q; последующие такие броски за {DescriptionBlocks.Val(DescriptionBlocks.Sec(MetalBatTalents.BaseballChainWindow, "0.#"))} наносят на {DescriptionBlocks.Ctrl("−20%..−60%")} меньше урона.";
                desc.Talent("yellow", "БЕЙСБОЛ", baseballBody);
            }
            if (MetalBatTalents.HasHeavyBall(u))
            {
                float heavyKb = MetalBatTalents.HeavyBallQKnockbackDistance
                    + (MetalBatTalents.HasTemperedBat(u) ? MetalBatTalents.TemperedBatKnockbackBonus : 0f);
                desc.Talent(
                    "yellow",
                    "ТЯЖЁЛЫЙ МЯЧ",
                    $"Удар по подброшенному D врагу получает {DescriptionBlocks.Guard("+1 LVL")}, доп. урон {DescriptionBlocks.Damage(MbApDmg(u, MetalBatTalents.HeavyBallQBonusDamageMult), $"{DescriptionBlocks.Num(MetalBatTalents.HeavyBallQBonusDamageMult, "0.##")} × СИЛ", isPure: false)}, " +
                    $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(MetalBatTalents.HeavyBallQStunDuration))}, отправляет цель на {DescriptionBlocks.Val(DescriptionBlocks.Num(heavyKb, "0"))} и забирает с собой всех задетых врагов.");
            }
            if (MetalBatTalents.HasProAthlete(u))
            {
                desc.Talent(
                    "yellow",
                    "ПРОФЕССИОНАЛЬНЫЙ СПОРТСМЕН",
                    $"2 заряда Q, {DescriptionBlocks.Guard($"+{Mathf.RoundToInt((MetalBatTalents.ProAthleteQCastSpeedScale - 1f) * 100f)}%")} к скорости подготовки Q; отбрасывание врагов, объектов и снарядов летит точно в точку клика.");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual MetalBatW = new AbilityVisual
        {
            Icon = "Hud/metal_bat_w",
            Title = "Использование окружения",
            Clip = "spell_two",
            Rate = 1.0f,
            Tail = 0f,
            PlayOutRate = -1f,
            Shake = 3.5f,
            ShakeSeconds = 0.12f,
            Describe = a => DescribeMetalBatW(a, null),
            DescribeWithUnit = DescribeMetalBatW,
        };

        static string DescribeMetalBatW(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatW w)) return null;
            int maxCharges = w.EffectiveMaxCharges(u);
            float restore = w.EffectiveChargeRestoreTime(u);
            int shieldLvl = w.EffectiveShieldLevel(u);
            int battedLvl = Simulation.BoostCombatLevel(u, 1);

            string chargesVal = u != null && w.Charges < maxCharges
                ? $"{DescriptionBlocks.Val($"{w.Charges}/{maxCharges}")} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restore, "0.#")} (след. {DescriptionBlocks.Sec(w.ChargeRestoreRemaining, "0.0")})")}"
                : (u != null
                    ? $"{DescriptionBlocks.Val($"{w.Charges}/{maxCharges}")} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restore, "0.#")}")}"
                    : $"{DescriptionBlocks.Val(maxCharges.ToString())} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restore, "0.#")}")}");

            var desc = DescriptionBlocks.Create()
                .Summary(shieldLvl > 0
                    ? "Наводимым движением подбрасывает перед собой уличный предмет, который зависает в воздухе как щит и готов к отбиванию битой."
                    : "Наводимым движением подбрасывает перед собой уличный предмет, готовый к отбиванию битой.")
                .Stat("Подбрасывание", $"впереди на {DescriptionBlocks.Val(DescriptionBlocks.Num(w.TossForwardOffset, "0"))} {DescriptionBlocks.Muted("· в воздухе")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.AirDuration))}");
            if (shieldLvl > 0)
                desc.Stat("Щит в воздухе", $"{DescriptionBlocks.Guard($"LVL {shieldLvl}")} {DescriptionBlocks.Muted("· останавливает вражеские снаряды, рывки и способности")}");
            string propStunExtra = MetalBatTalents.HasTechnicality(u)
                ? $" · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(MetalBatTalents.TechnicalityPropStunDuration))}"
                : "";
            return desc
                .Stat("Заряды", chargesVal)
                .Stat("Отбитый объект", $"снаряд {DescriptionBlocks.Guard($"LVL {battedLvl}")} {DescriptionBlocks.Muted("при ударе Q / E / R · сохраняет урон (0.69–0.86 × СИЛ) и отбрасывание объекта")}{propStunExtra}")
                .ToString();
        }

        static readonly AbilityVisual MetalBatE = new AbilityVisual
        {
            Icon = "Hud/metal_bat_e",
            Title = "Наскок",
            Clip = "spell_dash",
            Rate = 1.25f,
            DashClip = "spell_dash",
            DashRate = 1.40f,
            RecoveryLock = 0.08f,
            RecoveryRate = 1.15f,
            FinishShake = 5.5f,
            FinishShakeSeconds = 0.16f,
            Describe = a => DescribeMetalBatE(a, null),
            DescribeWithUnit = DescribeMetalBatE,
        };

        static string DescribeMetalBatE(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatE e)) return null;
            float kb = e.EffectiveKnockbackDistance(u);
            int maxProps = e.EffectiveMaxPropsPerDash(u);
            string propText = maxProps == 1 ? "до 1 уличного или подброшенного объекта" : $"до {maxProps} уличных или подброшенных объектов";

            var desc = DescriptionBlocks.Create()
                .Summary("Стремительный рывок вперёд до препятствия, сбивающий врагов на пути и подбивающий на бегу снаряды и уличные объекты.")
                .Stat("Урон", DescriptionBlocks.Damage(MbApDmg(u, e.DamageMultiplier), $"{DescriptionBlocks.Num(e.DamageMultiplier, "0.##")} × СИЛ", isPure: false))
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(e.EffectiveDashDistance(u), "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(e.DashSpeed, "0"))} {DescriptionBlocks.Muted("· до стены")}")
                .Stat("Отбрасывание", e.KnockbackStunDuration > 1e-4f
                    ? $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.KnockbackStunDuration))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(kb, "0"))} {DescriptionBlocks.Muted("(боулинг)")}"
                    : $"{DescriptionBlocks.Val(DescriptionBlocks.Num(kb, "0"))} {DescriptionBlocks.Muted("(без оглушения · боулинг)")}")
                .Stat("Подбивание", $"свои и союзные снаряды · {DescriptionBlocks.Val(propText)} за рывок");

            if (MetalBatTalents.HasRecklessCharge(u))
            {
                desc.Talent(
                    "white",
                    "ЛИХОЙ РАЗБЕГ",
                    $"Попадание по вражескому герою или запуск объекта во время рывка даёт барьер на {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(MetalBatTalents.RecklessChargeBarrierPct * 100f, "0")}%")} макс. HP на {DescriptionBlocks.Val(DescriptionBlocks.Sec(MetalBatTalents.RecklessChargeBarrierDuration, "0.#"))}.");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual MetalBatF = new AbilityVisual
        {
            Icon = "Hud/metal_bat_f",
            Title = "Дикий Торнадо",
            Clip = "spin",
            Rate = 1.35f,
            Tail = 0f,
            PlayOutRate = -1f,
            Shake = 5.0f,
            ShakeSeconds = 0.15f,
            Describe = a => DescribeMetalBatF(a, null),
            DescribeWithUnit = DescribeMetalBatF,
        };

        static string DescribeMetalBatF(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatF f)) return null;
            float dur = f.EffectiveSpinDuration(u);
            float msPct = f.EffectiveSpinMoveSpeedPct(u);
            int deflectLvl = f.EffectiveDeflectLevel(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Без остановки движения раскручивает биту вокруг себя, подтягивая врагов внутрь и отражая ненаправленные снаряды.")
                .Stat("Урон за удар", $"{DescriptionBlocks.Damage(MbApDmg(u, f.TickDamageMultiplier), $"{DescriptionBlocks.Num(f.TickDamageMultiplier, "0.##")} × СИЛ", isPure: false)} {DescriptionBlocks.Muted($"· каждые {DescriptionBlocks.Sec(f.SpinTickInterval)}")}")
                .Stat("Зона и время", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0.#"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(f.SpinRadius, "0"))} {DescriptionBlocks.Muted($"· подтягивание {DescriptionBlocks.Num(f.PullDistance, "0")}")}")
                .Stat("Скорость / щит", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(msPct, "0.#")}%")} скорости передвижения · защита и отражение {DescriptionBlocks.Guard($"LVL {deflectLvl}")} {DescriptionBlocks.Muted("(пробивается способностями, направленными в цель)")}")
                .Stat("Финальный удар", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.FinalStunDuration))} {DescriptionBlocks.Muted("· отбрасывание наружу")} {DescriptionBlocks.Val(DescriptionBlocks.Num(f.FinalKnockbackDistance, "0"))} {DescriptionBlocks.Muted("(боулинг)")}")
                .Note("Прерывается командой остановки, оглушением или применением Q / E / R / T / G.");

            if (MetalBatTalents.HasHurricaneTornado(u))
            {
                desc.Talent(
                    "yellow",
                    "УРАГАННЫЙ ТОРНАДО",
                    $"Дополнительно {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(MetalBatTalents.HurricaneTornadoMoveSpeedBonusPct, "0.#")}%")} к скорости передвижения и невосприимчивость к замедлениям скорости передвижения (не влияет на замедление времени).");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual MetalBatR = new AbilityVisual
        {
            Icon = "Hud/metal_bat_r",
            Title = "Избиение Дракона",
            Clip = "attack_slam",
            Rate = 1.0f,
            Tail = 0f,
            PlayOutRate = -1f,
            Shake = 11.0f,
            ShakeSeconds = 0.28f,
            Describe = a => DescribeMetalBatR(a, null),
            DescribeWithUnit = DescribeMetalBatR,
        };

        static string DescribeMetalBatR(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatR r)) return null;
            int effLvl = r.EffectiveCombatLevel(u);
            int shieldLvl = Core.MetalBatW.ResolveAirborneShieldLevel(u);
            int maxProps = r.EffectiveMaxPropsLaunched(u);
            int popCount = r.EffectivePopPropCount(u);

            string popStat = shieldLvl > 0
                ? $"подбрасывает {DescriptionBlocks.Val(popCount.ToString())} объекта перед собой на {DescriptionBlocks.Val(DescriptionBlocks.Sec(r.PopAirDuration))} · щит {DescriptionBlocks.Guard($"LVL {shieldLvl}")}"
                : $"подбрасывает {DescriptionBlocks.Val(popCount.ToString())} объекта перед собой на {DescriptionBlocks.Val(DescriptionBlocks.Sec(r.PopAirDuration))} {DescriptionBlocks.Muted("(готовы к отбиванию битой)")}";

            return DescriptionBlocks.Create()
                .Summary(shieldLvl > 0
                    ? "Сокрушительный удар битой по земле, отбивающий снаряды на линии, запускающий уличные объекты и подбрасывающий щиты перед собой."
                    : "Сокрушительный удар битой по земле, отбивающий снаряды на линии, запускающий уличные объекты и подбрасывающий предметы перед собой.")
                .Stat("Урон", DescriptionBlocks.Damage(MbApDmg(u, r.DamageMultiplier), $"{DescriptionBlocks.Num(r.DamageMultiplier, "0.##")} × СИЛ", isPure: false))
                .Stat("Зона удара", $"полоса {DescriptionBlocks.Val($"{DescriptionBlocks.Num(r.LineLength, "0")} × {DescriptionBlocks.Num(r.LineWidth, "0")}")} · кратер радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(r.CraterRadius, "0"))}")
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.StunDuration))} {DescriptionBlocks.Muted("· подбрасывание и отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(r.KnockbackDistance, "0"))} {DescriptionBlocks.Muted("(боулинг)")}")
                .Stat("Снаряды", $"отбивает все снаряды на линии до {DescriptionBlocks.Guard($"LVL {effLvl + 1}")} {DescriptionBlocks.Muted("· скорость ×2")}")
                .Stat("Объекты", $"запускает до {DescriptionBlocks.Val(maxProps.ToString())} уличных объектов в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(r.PropLaunchRadius, "0"))} от кратера")
                .Stat(shieldLvl > 0 ? "Объекты-щиты" : "Подброс объектов", popStat)
                .ToString();
        }

        static readonly AbilityVisual MetalBatTUnbroken = new AbilityVisual
        {
            Icon = "Hud/metal_bat_t",
            Title = "НЕ УПАЛ",
            UnavailableStatus = "НУЖНО <50% HP",
            Clip = "attack_slam",
            Rate = 1.0f,
            Tail = 0f,
            PlayOutRate = -1f,
            Shake = 0f,
            ShakeSeconds = 0f,
            Describe = a => DescribeMetalBatTUnbroken(a, null),
            DescribeWithUnit = DescribeMetalBatTUnbroken,
        };

        static string DescribeMetalBatTUnbroken(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatTUnbroken t)) return null;
            float curMult = u != null ? t.ResolveDamageMultiplier(u) : t.MinDamageMultiplier;
            float spiritScale = u != null ? t.ResolveSpiritDamageScale(u) : 1f;
            float totalMult = curMult * spiritScale;
            int defLvl = t.EffectiveChargeDefenseLevel(u);

            var desc = DescriptionBlocks.Create()
                .Summary($"Талант «Несломленный дух»: мгновенная стойка контратаки. При получении вражеского удара от {DescriptionBlocks.Val(DescriptionBlocks.Num(t.CounterMinDamage, "0"))} или накоплении {DescriptionBlocks.Val(DescriptionBlocks.Num(t.CounterAccumulatedDamage, "0"))} урона за время стойки гасит решающий удар, обрывает атаку, переносит Стальную Биту за спину нападающему и обрушивает заряженный удар, тратя весь Боевой Дух.")
                .Stat("Условие", $"доступна только при {DescriptionBlocks.Val("<50% HP")} или в состоянии бессмертия")
                .Stat("Стойка", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(t.StanceDuration, "0.#"))} {DescriptionBlocks.Muted($"· порог ≥ {DescriptionBlocks.Num(t.CounterMinDamage, "0")} за удар или ≥ {DescriptionBlocks.Num(t.CounterAccumulatedDamage, "0")} суммарно · обрывает рывок и подготовку атакующего, оглушая его на")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.ChargeDuration + 0.08f))}")
                .Stat("Замах удара", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(t.ChargeDuration))} · защита {DescriptionBlocks.Guard($"LVL {defLvl}")} на {DescriptionBlocks.Val("360°")} {DescriptionBlocks.Muted("· иммунитет к отбрасыванию")}")
                .Stat("Урон удара", $"{DescriptionBlocks.DamageRange(MbApDmg(u, t.MinDamageMultiplier), MbApDmg(u, t.MaxDamageMultiplier), $"{DescriptionBlocks.Num(t.MinDamageMultiplier, "0.#")}–{DescriptionBlocks.Num(t.MaxDamageMultiplier, "0.#")} × СИЛ", isPure: false)} {DescriptionBlocks.Muted($"от недостающего HP · +{DescriptionBlocks.Num(t.SpiritDamagePctPerPoint, "0.##")}% за 1 Духа")}");

            if (u != null)
                desc.Stat("Текущий удар", DescriptionBlocks.Damage(MbApDmg(u, totalMult), $"{DescriptionBlocks.Num(totalMult, "0.##")} × СИЛ", isPure: false));

            desc.Stat("Зона", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(t.SlamRadius, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.StunDuration))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(t.KnockbackDistance, "0"))} {DescriptionBlocks.Muted("(боулинг)")}")
                .Note("При ударе тратит весь накопленный Боевой Дух; во время замаха расход Духа в бессмертии приостановлен.");
            return desc.ToString();
        }

        static readonly AbilityVisual MetalBatTCatch = new AbilityVisual
        {
            Icon = "Hud/metal_bat_e2",
            Title = "ЛОВЛЮ!",
            UnavailableStatus = "НЕТ ЦЕЛИ В ПОЛЁТЕ",
            Clip = "spell_dash",
            Rate = 1.45f,
            Tail = 0.24f,
            PlayOutRate = 1.05f,
            Shake = 8.5f,
            ShakeSeconds = 0.20f,
            Describe = a => DescribeMetalBatTCatch(a, null),
            DescribeWithUnit = DescribeMetalBatTCatch,
        };

        static string DescribeMetalBatTCatch(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatTCatch c)) return null;
            string projBody =
                $"Наскакивает к снаряду или объекту и бьёт по земле в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(c.SlamRadius, "0"))}: " +
                $"{DescriptionBlocks.Damage(MbApDmg(u, c.SlamDamageMultiplier), $"{DescriptionBlocks.Num(c.SlamDamageMultiplier, "0.##")} × СИЛ", isPure: false)}, " +
                $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.SlamStunDuration))} и отбрасывание на {DescriptionBlocks.Val(DescriptionBlocks.Num(c.SlamKnockbackDistance, "0"))} {DescriptionBlocks.Muted("(боулинг)")}.";
            string heroBody =
                $"{DescriptionBlocks.Val("1-е нажатие:")} перехватывает врага спереди и отбивает обратно — " +
                $"{DescriptionBlocks.Damage(MbApDmg(u, c.ReverseDamageMultiplier), $"{DescriptionBlocks.Num(c.ReverseDamageMultiplier, "0.##")} × СИЛ", isPure: false)}, " +
                $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.ReverseStunDuration))} и отбрасывание на {DescriptionBlocks.Val(DescriptionBlocks.Num(c.ReverseKnockbackDistance, "0"))}. " +
                $"{DescriptionBlocks.Val("2-е нажатие")} {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(Core.MetalBatTCatch.Stage1MaxDuration, "0.#")}, без КД до завершения)")}: " +
                $"повторно переносится к цели и наносит удар по земле в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(c.SlamRadius, "0"))} на " +
                $"{DescriptionBlocks.Damage(MbApDmg(u, c.SlamDamageMultiplier), $"{DescriptionBlocks.Num(c.SlamDamageMultiplier, "0.##")} × СИЛ", isPure: false)} " +
                $"с оглушением {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.SlamStunDuration))} и отбрасыванием на {DescriptionBlocks.Val(DescriptionBlocks.Num(c.SlamKnockbackDistance, "0"))}.";

            return DescriptionBlocks.Create()
                .Summary("Талант «Техничность»: после отбрасывания вражеского героя, запуска уличного объекта или отбивания снаряда позволяет мгновенно переместиться к цели в полёте или сразу после столкновения.")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(c.MaxCatchRange, "0")))
                .Stat("Окно захвата", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(c.GraceDuration))} {DescriptionBlocks.Muted("после попадания или приземления")}")
                .Recast("ПО СНАРЯДУ ИЛИ ОБЪЕКТУ", projBody)
                .Recast("ПО ГЕРОЮ (2 ЭТАПА)", heroBody)
                .ToString();
        }

        static readonly AbilityVisual MetalBatCombo = new AbilityVisual
        {
            Icon = "Hud/metal_bat_g",
            Title = "Жестокий Натиск",
            UnavailableStatus = "НУЖНА РЕЛИКВИЯ",
            Clip = "stand_channel",
            Rate = 1.0f,
            Shake = 0f,
            ShakeSeconds = 0f,
            Describe = a => DescribeMetalBatCombo(a, null),
            DescribeWithUnit = DescribeMetalBatCombo,
        };

        static string DescribeMetalBatCombo(Ability a, Unit u)
        {
            if (!(a is Core.MetalBatCombo g)) return null;
            int defLvl = g.EffectiveDefenseLevel(u);
            float slowPct = Mathf.Abs(g.SlamMoveSpeedPct);
            int totalSlams = Mathf.Max(1, Mathf.RoundToInt(g.SlamDuration / Mathf.Max(0.01f, g.SlamInterval)));
            int regularSlams = Mathf.Max(0, totalSlams - 1);
            string slamsWord = (regularSlams % 10 == 1 && regularSlams % 100 != 11) ? "удар"
                : (regularSlams % 10 >= 2 && regularSlams % 10 <= 4 && (regularSlams % 100 < 10 || regularSlams % 100 >= 20)) ? "удара"
                : "ударов";

            return DescriptionBlocks.Create()
                .Summary("Требует личную реликвию (1 раз за раунд). После подготовки впадает в подвижное буйство, методично круша землю вокруг себя битой и завершая серию сокрушительным ударом.")
                .Stat("Серия ударов", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(g.SlamDuration, "0.#"))} · каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.SlamInterval))} {DescriptionBlocks.Muted($"({regularSlams} {slamsWord} + финал)")}")
                .Stat("Удар серии", $"{DescriptionBlocks.Damage(MbApDmg(u, g.SlamDamageMultiplier), $"{DescriptionBlocks.Num(g.SlamDamageMultiplier, "0.##")} × СИЛ", isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.SlamStunDuration))} {DescriptionBlocks.Muted("· радиус")} {DescriptionBlocks.Val(DescriptionBlocks.Num(g.SlamRadius, "0"))}")
                .Stat("Стойкость", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(slowPct, "0")}%")} скорости передвижения · защита {DescriptionBlocks.Guard($"LVL {defLvl}")} на {DescriptionBlocks.Val("360°")} {DescriptionBlocks.Muted($"(пробивается LVL {defLvl + 1}+)")} · иммунитет к развеиваемым оглушениям и отбрасыванию")
                .Stat("Финальный удар", $"{DescriptionBlocks.Damage(MbApDmg(u, g.FinalDamageMultiplier), $"{DescriptionBlocks.Num(g.FinalDamageMultiplier, "0.##")} × СИЛ", isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.FinalStunDuration))} {DescriptionBlocks.Muted("· отбрасывание наружу")} {DescriptionBlocks.Val(DescriptionBlocks.Num(g.FinalKnockbackDistance, "0"))} {DescriptionBlocks.Muted($"(боулинг · запуск до {Core.MetalBatCombo.MaxFinisherProps} объектов)")}")
                .Note("Раскрывает героя сквозь туман войны во время подготовки и буйства. Попадание по врагу наполняет Боевой Дух до максимума. Прерывается только смертью или неразвеиваемым оглушением.")
                .ToString();
        }
    }
}
