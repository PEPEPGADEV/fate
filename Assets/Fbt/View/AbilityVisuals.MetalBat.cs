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

        static string MbDmg(Unit u, float mult) =>
            u != null ? $" ({Mathf.RoundToInt(Core.MetalBatD.AttackPower(u) * mult)})" : "";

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

            float decayDelay = d.SpiritDecayDelay + (streetTough ? MetalBatTalents.StreetToughDecayDelayBonus : 0f);
            float slowAngle = d.EffectiveSlowAngle(u);
            int slowPct = Mathf.RoundToInt((1f - d.SlowSpeedScale) * 100f);
            float spiritPerBat = spiritGrip ? MetalBatTalents.SpiritGripBatSpirit : d.SpiritOnBat;

            string slowDesc = slowAngle >= 359.5f
                ? $"Глаз Бэттера (Техничность): в радиусе {d.SlowRadius:0} u вокруг Стальной Биты (360°) замедляет чужие неотбитые снаряды на −{slowPct}% (×{d.SlowSpeedScale:0.##}, собственные снаряды не замедляет)."
                : $"Глаз Бэттера: в секторе {slowAngle:0}° радиусом {d.SlowRadius:0} u перед собой замедляет чужие неотбитые снаряды на −{slowPct}% (×{d.SlowSpeedScale:0.##}, собственные снаряды не замедляет).";

            float maxSpirit = d.MaxSpirit(u);
            float maxMsBonus = unbroken ? d.MaxSpiritMoveSpeed * 1.25f : d.MaxSpiritMoveSpeed;
            float maxCastBonus = unbroken ? 35f : d.MaxSpiritCastSpeedPct;
            float strPer10 = d.EffectiveStrengthPer10Spirit(u);
            float maxStrBonus = (maxSpirit / 10f) * strPer10;

            string text =
                $"Пассивно — Боевой Дух (0–{maxSpirit:0}): получение урона, попадания умениями (+{d.SpiritOnAbilityHit:0}), отбивание вражеских снарядов или попадания запущенными объектами (+{spiritPerBat:0}) и столкновения копят Дух, постепенно накаляя стальные эффекты до алого (холостые касты и промахи Дух не дают). " +
                $"Даёт +{strPer10:0.#} Силы за каждые 10 Духа (до +{maxStrBonus:0.#} СИЛ), до +{maxMsBonus:0} скорости бега и до +{maxCastBonus:0}% скорости анимаций и кастов. Боевой LVL не повышает. " +
                $"Вне боя {decayDelay:0.#} с спадает по {d.SpiritDecayPerSec:0.#}/с.\n" +
                $"{slowDesc}\n" +
                $"Боулинг и улица: столкновения врага о стены, других героев и объекты наносят {d.WallSlamDamageMult:0.##}× СИЛ{MbDmg(u, d.WallSlamDamageMult)} и оглушают на {d.WallSlamStun:0.##} с. " +
                "Отбитые снаряды получают +1 LVL (до LVL 5). Машины всегда остаются на месте, а малые объекты разбиваются при попадании во врага и остаются лежать при промахе.";

            if (unbroken)
            {
                float capPct = Mathf.Min(MetalBatTalents.UnbrokenHealMaxRoundCapFraction,
                    MetalBatTalents.UnbrokenHealBaseRoundCapFraction + d.RoundSpiritGained * MetalBatTalents.UnbrokenHealCapFractionPerSpirit) * 100f;
                string liveHeal = u != null
                    ? $" — сейчас осталось {Mathf.RoundToInt(d.UnbrokenRoundHealRemaining(u))} из {Mathf.RoundToInt(d.UnbrokenRoundHealCap(u))} HP"
                    : "";
                text += $"\nНесломленный дух: кап Духа {MetalBatTalents.UnbrokenSpiritMaxSpirit:0}, +{Mathf.RoundToInt((MetalBatTalents.UnbrokenSpiritGainScale - 1f) * 100f)}% набора Духа, до +{Mathf.RoundToInt(MetalBatTalents.UnbrokenSpiritMaxMagicResist * 100f)}% маг. сопротивления. " +
                        $"При <50% HP лечит до 49% HP ({MetalBatTalents.UnbrokenHealBasePctPerSec * 100f:0.#}%–{(MetalBatTalents.UnbrokenHealBasePctPerSec + MetalBatTalents.UnbrokenHealSpiritPctPerSec) * 100f:0.#}% макс. HP/с; лимит за раунд: {MetalBatTalents.UnbrokenHealBaseRoundCapFraction * 100f:0}% + {MetalBatTalents.UnbrokenHealCapFractionPerSpirit * 100f:0.##}% макс. HP за 1 Духа, потолок {MetalBatTalents.UnbrokenHealMaxRoundCapFraction * 100f:0}% макс. HP; сейчас {capPct:0.#}%{liveHeal}). " +
                        $"При смертельном уроне остаётся на 1 HP, пока есть Дух (20/с, после 5 с — 40/с, гарантированная смерть через 10 с).";
            }
            if (spiritGrip)
                text += $"\nСила духа: отбитые вражеские снаряды наносят +{Mathf.RoundToInt(MetalBatTalents.SpiritGripBattedDamageBonus * 100f)}% урона, отбивание вражеского снаряда или попадание запущенным объектом даёт +{MetalBatTalents.SpiritGripBatSpirit:0} Духа, а отбивание даёт +{MetalBatTalents.SpiritGripHastePct:0}% скорости бега на {MetalBatTalents.SpiritGripHasteDuration:0.#} с.";
            return text;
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
            return $"Таргетный апперкот битой ({hb.CastTimeFor(u):0.##} с каст, КД {hb.EffectiveCooldown(u):0.#} с, дальность {hb.CastRange:0} u, LVL {hb.EffectiveCombatLevel(u)}): " +
                   $"наносит {hb.DamageMultiplier:0.##}× СИЛ{MbDmg(u, hb.DamageMultiplier)} маг. урона и подбрасывает врага высоко в воздух на {hb.LaunchDuration:0.##} с (оглушение).\n" +
                   $"Удар «Хоум-раном» (Q) по подброшенной цели бьёт её как объект: получает +1 LVL (LVL 2), +{MetalBatTalents.HeavyBallQBonusDamageMult:0.##}× СИЛ доп. урона, " +
                   $"отправляет цель в полёт на {MetalBatTalents.HeavyBallQKnockbackDistance:0} u и сметает всех врагов на пути, заставляя их лететь вместе!";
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
            string cdPart = maxCharges > 1
                ? $"до {maxCharges} зарядов, восстановление {q.EffectiveChargeRestoreTime(u):0.#} с"
                : $"КД {q.EffectiveCooldown(u):0.#} с";
            string text =
                $"Наводимый горизонтальный взмах битой ({q.CastTimeFor(u):0.##} с каст, {cdPart}, LVL {effLvl}) в полукруге {q.SwingAngle:0}° радиусом {q.SwingRadius:0} u: " +
                $"наносит {dmgMult:0.##}× СИЛ{MbDmg(u, dmgMult)} маг. урона, оглушает на {q.KnockbackStunDuration:0.##} с, отбрасывает на {kb:0} u (боулинг со стенами, врагами и объектами) и даёт +{q.SpiritOnHit:0} Духа при попадании. " +
                $"Отбивает все снаряды (до LVL {effLvl + 1}) и запускает максимум 1 уличный или подброшенный (W/R) объект.";

            if (u != null && maxCharges > 1 && q.Charges < maxCharges)
                text += $" Сейчас зарядов: {q.Charges}/{maxCharges} (след. через {q.ChargeRestoreRemaining:0.0} с).";
            if (MetalBatTalents.HasBaseball(u))
                text += maxCharges > 1
                    ? $"\nБейсбол: при 0 оставшихся зарядах отбивание подброшенного W/R объекта возвращает заряд Q; последующие такие броски за {MetalBatTalents.BaseballChainWindow:0.#} с наносят −20%..−60% урона."
                    : $"\nБейсбол: отбивание подброшенного W/R объекта сбрасывает КД Q; последующие такие броски за {MetalBatTalents.BaseballChainWindow:0.#} с наносят −20%..−60% урона.";
            if (MetalBatTalents.HasHeavyBall(u))
                text += $"\nТяжёлый мяч: удар по подброшенному D врагу получает +1 LVL, +{MetalBatTalents.HeavyBallQBonusDamageMult:0.##}× СИЛ урона, летит на {MetalBatTalents.HeavyBallQKnockbackDistance + (MetalBatTalents.HasTemperedBat(u) ? MetalBatTalents.TemperedBatKnockbackBonus : 0f):0} u и забирает с собой всех задетых врагов.";
            if (MetalBatTalents.HasProAthlete(u))
                text += $"\nПрофессиональный спортсмен: 2 заряда Q, +{Mathf.RoundToInt((MetalBatTalents.ProAthleteQCastSpeedScale - 1f) * 100f)}% скорости каста Q; отброс врагов, объектов и снарядов летит точно в точку клика.";
            return text;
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

            string text =
                $"Наводимый подброс уличного объекта ({w.CastTimeFor(u):0.##} с каст, до {maxCharges} зарядов, восстановление {restore:0.#} с): " +
                $"подбрасывает прямо перед Стальной Битой ({w.TossForwardOffset:0} u) уличный предмет (на асфальтовых дорогах — канализационный люк!), зависающий в воздухе на {w.AirDuration:0.##} с.\n" +
                $"В воздухе объект работает как щит LVL {shieldLvl}, останавливая вражеские снаряды, рывки и умения.\n" +
                "Если отбить его битой (Q / E / R), летит как скоростной снаряд LVL 2 (сохраняя собственный урон, стан и отбрасывание объекта); разбивается о врага или остаётся лежать при промахе.";

            if (u != null && w.Charges < maxCharges)
                text += $" Сейчас зарядов: {w.Charges}/{maxCharges} (след. через {w.ChargeRestoreRemaining:0.0} с).";
            return text;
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
            string propWord = maxProps == 1 ? "1 уличного или подброшенного объекта" : $"{maxProps} уличных или подброшенных объектов";
            string text =
                $"Стремительный рывок ({e.CastTimeFor(u):0.##} с каст, КД {e.EffectiveCooldown(u):0.#} с, LVL {e.EffectiveCombatLevel(u)}) на {e.EffectiveDashDistance(u):0} u со скоростью {e.DashSpeed:0} (останавливается о стены): " +
                $"наносит врагам на пути {e.DamageMultiplier:0.##}× СИЛ{MbDmg(u, e.DamageMultiplier)} маг. урона, оглушает на {e.KnockbackStunDuration:0.##} с и отбрасывает на {kb:0} u со столкновениями. " +
                $"На бегу подбивает свои и союзные снаряды, а также до {propWord} за рывок.";
            if (MetalBatTalents.HasRecklessCharge(u))
                text += $"\nЛихой разбег: попадание по вражескому герою или запуск объекта даёт щит на {MetalBatTalents.RecklessChargeBarrierPct * 100f:0}% макс. HP на {MetalBatTalents.RecklessChargeBarrierDuration:0.#} с.";
            return text;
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
            string text =
                $"Подвижное вращение с битой ({f.CastTimeFor(u):0.##} с каст без остановки движения, КД {f.EffectiveCooldown(u):0.#} с, LVL {f.EffectiveCombatLevel(u)}) на {dur:0.#} с: " +
                $"даёт +{msPct:0}% к скорости бега и защиту LVL {deflectLvl} (пробивается таргетными скиллами), каждые {f.SpinTickInterval:0.##} с наносит в радиусе {f.SpinRadius:0} u по {f.TickDamageMultiplier:0.##}× СИЛ{MbDmg(u, f.TickDamageMultiplier)} маг. урона и подтягивает врагов внутрь. " +
                $"Финальным ударом оглушает на {f.FinalStunDuration:0.##} с и отбрасывает наружу на {f.FinalKnockbackDistance:0} u. " +
                $"Отражает только нетаргетные снаряды до LVL {deflectLvl} (объекты карты не трогает). Прерывается Stop или Q / E / R / T / G.";

            if (MetalBatTalents.HasHurricaneTornado(u))
                text += $"\nУраганный торнадо: дополнительно +{MetalBatTalents.HurricaneTornadoMoveSpeedBonusPct:0}% к скорости бега и невосприимчивость к замедлениям скорости передвижения (не влияет на замедление времени).";
            return text;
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
            int shieldLvl = Simulation.BoostDefenseLevel(u, 1 + (MetalBatTalents.HasPitchKing(u) ? 1 : 0));
            int maxProps = r.EffectiveMaxPropsLaunched(u);
            int popCount = r.EffectivePopPropCount(u);

            return $"Наводимый сокрушительный удар по земле ({r.CastTimeFor(u):0.##} с каст, КД {r.EffectiveCooldown(u):0.#} с, LVL {effLvl}) по полосе {r.LineLength:0}×{r.LineWidth:0} u и кратеру радиуса {r.CraterRadius:0} u впереди: " +
                   $"наносит {r.DamageMultiplier:0.##}× СИЛ{MbDmg(u, r.DamageMultiplier)} маг. урона, оглушает на {r.StunDuration:0.##} с и подбрасывает с отбросом на {r.KnockbackDistance:0} u. " +
                   $"Отбивает все снаряды на линии (×2 скорости, до LVL {effLvl + 1}), запускает до {maxProps} уличных объектов в радиусе {r.PropLaunchRadius:0} u от удара и подбрасывает перед собой {popCount} объекта-щита (LVL {shieldLvl}, на дорогах — канализационные люки), готовых к отбиванию Q.";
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
            return $"Талант «Несломленный дух» · контратака (мгновенная стойка {t.StanceDuration:0.#} с, КД {t.EffectiveCooldown(u):0.#} с, LVL {t.EffectiveCombatLevel(u)}). " +
                   $"Применяется только в состоянии бессмертия или при <50% HP.\n" +
                   $"Блокирует любой вражеский урон, мгновенно обрывает рывок/каст атакующего и оглушает его на время замаха ({t.ChargeDuration + 0.08f:0.##} с), перенося Стальную Биту за спину врага. " +
                   $"Затем медленно заряжает удар ({t.ChargeDuration:0.##} с, защита LVL {defLvl} на 360°, иммунитет к развеиваемым оглушениям и отбрасыванию) " +
                   $"и полностью снимает весь Боевой Дух при ударе по земле в радиусе {t.SlamRadius:0} u: наносит от {t.MinDamageMultiplier:0.#}× до {t.MaxDamageMultiplier:0.#}× СИЛ маг. урона от недостающего HP, усиленного на +{t.SpiritDamagePctPerPoint:0.##}% за каждую потраченную единицу Духа" +
                   (u != null ? $" (сейчас {totalMult:0.##}× СИЛ{MbDmg(u, totalMult)})" : "") +
                   $", оглушает на {t.StunDuration:0.##} с и отбрасывает на {t.KnockbackDistance:0} u.";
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
            return $"Талант «Техничность» ({c.CastTimeFor(u):0.##} с каст, КД {c.EffectiveCooldown(u):0.#} с, дальность {c.MaxCatchRange:0} u, LVL {c.EffectiveCombatLevel(u)}): " +
                   $"после удара по герою, объекту или снаряду (пока он летит или в течение {c.GraceDuration:0.##} с после попадания) позволяет мгновенно переместиться к нему.\n" +
                   $"• Снаряд / объект: наскакивает и бьёт по земле в радиусе {c.SlamRadius:0} u ({c.SlamDamageMultiplier:0.##}× СИЛ{MbDmg(u, c.SlamDamageMultiplier)}, стан {c.SlamStunDuration:0.##} с).\n" +
                   $"• Герой (1-е нажатие): перехватывает и отбивает врага обратно ({c.ReverseDamageMultiplier:0.##}× СИЛ{MbDmg(u, c.ReverseDamageMultiplier)}, отброс {c.ReverseKnockbackDistance:0} u), открывая повторное применение для сокрушительного слэма по земле!";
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
            int combatLvl = g.EffectiveCombatLevel(u);
            int defLvl = g.EffectiveDefenseLevel(u);
            float slowPct = Mathf.Abs(g.SlamMoveSpeedPct);
            return $"Требует личную реликвию (1× за раунд, КД {g.EffectiveCooldown(u):0.#} с, LVL {combatLvl}). " +
                   $"После замаха ({g.CastTimeFor(u):0.##} с, раскрывает героя сквозь туман войны) на {g.SlamDuration:0.#} с впадает в подвижное буйство: замедляется на −{slowPct:0}%, получает защиту LVL {defLvl} на 360° (пробивается умениями LVL {defLvl + 1}+), " +
                   $"невосприимчивость к развеиваемым оглушениям и отбрасыванию (прерывается только смертью или неразвеиваемым оглушением).\n" +
                   $"Каждые {g.SlamInterval:0.##} с колотит битой по земле в радиусе {g.SlamRadius:0} u вокруг себя, нанося {g.SlamDamageMultiplier:0.##}× СИЛ{MbDmg(u, g.SlamDamageMultiplier)} маг. урона и оглушая на {g.SlamStunDuration:0.##} с (попадание по врагу наполняет Боевой Дух до максимума). " +
                   $"В конце обрушивает финальный сокрушительный удар на {g.FinalDamageMultiplier:0.##}× СИЛ{MbDmg(u, g.FinalDamageMultiplier)} маг. урона, " +
                   $"оглушая на {g.FinalStunDuration:0.##} с, отбрасывая врагов наружу на {g.FinalKnockbackDistance:0} u (со столкновениями о стены, врагов и объекты) и запуская до {Core.MetalBatCombo.MaxFinisherProps} уличных объектов.";
        }
    }
}
