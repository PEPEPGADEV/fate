using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        // Ricardo WC3 MDX effects (Assets/Art/VfxWc3/Resources/wc3/)
        internal const string RicardoVendettaMarkMdx = "war3mapimported/wos_ricardovfx_vendettamark.mdx";
        internal const string RicardoCharge60Mdx = "war3mapimported/wos_ricardo_charge60.mdx";
        internal const string RicardoChargeMdx = "war3mapimported/wos_ricardo_charge.mdx";
        internal const string RicardoWindwalkMdx = "war3mapimported/wos_ricardowindwalk.mdx";
        internal const string RicardoShieldSilentMdx = "war3mapimported/wos_ricardog_shieldsilent.mdx";
        internal const string RicardoAimMdx = "war3mapimported/wos_ricardoaim.mdx";
        internal const string RicardoT1Mdx = "war3mapimported/wos_ricardo_t1.mdx";
        internal const string RicardoBackDashMdx = "war3mapimported/wos_ricardovfx_backdash.mdx";
        internal const string RicardoCrystalBurstMdx = "war3mapimported/wos_ricardovfx_crystalburst.mdx";
        internal const string RicardoDivePillarsMdx = "war3mapimported/wos_ricardovfx_divepillars.mdx";
        internal const string RicardoGoldImpactMdx = "war3mapimported/wos_ricardovfx_goldimpact.mdx";
        internal const string RicardoGroundFlashMdx = "war3mapimported/wos_ricardovfx_groundflash.mdx";
        internal const string RicardoGroundSlamMdx = "war3mapimported/wos_ricardovfx_groundslam.mdx";
        internal const string RicardoHairChargeMdx = "war3mapimported/wos_ricardovfx_haircharge.mdx";
        internal const string RicardoLightningRadialMdx = "war3mapimported/wos_ricardovfx_lightningradial.mdx";
        internal const string RicardoPunchSweepMdx = "war3mapimported/wos_ricardovfx_punchsweep.mdx";
        internal const string RicardoSkyBoltMdx = "war3mapimported/wos_ricardovfx_skybolt.mdx";
        internal const string RicardoThrowArcMdx = "war3mapimported/wos_ricardovfx_throwarc.mdx";

        internal const string RicardoSoundtrackBurstMdx = "war3mapimported/wos_jy-shio_super_saiyan_jn_zi.mdx";
        internal const string RicardoSoundtrackLoopMdx = "war3mapimported/wos_1baise_4p1.mdx";
        internal const string RicardoPurpleWaveMdx = "war3mapimported/wos_purple wave explosion.mdx";
        internal const string RicardoPurpleHitMdx = "war3mapimported/wos_mh_tx-ba-symh-hit11purple_3.mdx";
        internal const string RicardoHitHeavyMdx = "war3mapimported/wos_az_hitheavy.mdx";
        internal const string RicardoBdefMdx = "war3mapimported/wos_bdef (124)2.mdx";
        internal const string RicardoAcgMdx = "war3mapimported/wos_acg_bbb.mdx";
        internal const string RicardoSlash0718Mdx = "war3mapimported/wos_0718.mdx";
        internal const string RicardoBloodImpactMdx = "war3mapimported/wos_blood impact.mdx";
        internal const string RicardoStampedeBloodMdx = "abilities/spells/other/stampede/stampedemissiledeath.mdx";
        internal const string RicardoAvengerTrailMdx = "abilities/weapons/avengermissile/avengermissile.mdx";
        internal const string RicardoFateT8Mdx = "war3mapimported/wos_fatet8.mdx";
        internal const string RicardoFireOreHitMdx = "war3mapimported/wos_zz-fire-ore-hit1-zihei.mdx";
        internal const string RicardoCrossFlashRedMdx = "war3mapimported/wos_yc_crossflashred.mdx";
        internal const string RicardoCf2Mdx = "war3mapimported/wos_cf2.mdx";
        internal const string RicardoShikiDashMdx = "war3mapimported/wos_zk_shiki_dash.mdx";
        internal const string RicardoDarkSlashMdx = "war3mapimported/wos_vfx_darkslash.mdx";
        internal const string RicardoBlackRockCrackMdx = "war3mapimported/wos_yc_blackrockcrack.mdx";
        internal const string RicardoMirrorWaveMdx = "war3mapimported/wos_mirrorzi_effect_ansekuosanbo.mdx";
        internal const string RicardoMirrorBlinkMdx = "war3mapimported/wos_mdx_effect_mirrorimage_black.mdx";
        internal const string RicardoKyaruPurpleMdx = "war3mapimported/wos_t_kyaru_skill02purple.mdx";
        internal const string RicardoEnergyBurstMdx = "war3mapimported/wos_energyburstb.mdx";
        internal const string RicardoBoom92Mdx = "war3mapimported/wos_1baozha_92.mdx";
        internal const string RicardoZarakiCrackMdx = "war3mapimported/wos_zarakiwcrack1.mdx";
        internal const string RicardoDustGaraaMdx = "war3mapimported/wos_t_dustgaraa2.mdx";
        internal const string RicardoDilieBigMdx = "war3mapimported/wos_fbt-dilie2big_2.mdx";
        internal const string RicardoGuardSphereMdx = "war3mapimported/wos_file00001666.mdx";
        internal const string RicardoGuiPaiChargeMdx = "war3mapimported/wos_chushou_by_wood_effect_glow_guipaiqigong_xulipurple.mdx";
        internal const string RicardoOpmPurpleMdx = "war3mapimported/wos_opm (513)purple.mdx";
        internal const string RicardoKamniLiteMdx = "war3mapimported/wos_kamni_lite.mdx";
        internal const string RicardoDajiPurpleMdx = "war3mapimported/wos_by_wood_effect_order_dange_stf_daji_1_3purple.mdx";
        internal const string RicardoDarkDustFastMdx = "war3mapimported/wos_darkdustgroundeffect2fast.mdx";
        internal const string RicardoSaberPurpleMdx = "war3mapimported/wos_saberalterqcpurple.mdx";
        internal const string RicardoDarkFlashMdx = "war3mapimported/wos_ultimatedarkflash.mdx";
        internal const string RicardoShockwaveBMdx = "war3mapimported/wos_yc_shockwave_b.mdx";

        static Texture2D ricardoBleedIcon;
        static bool ricardoBleedLoaded;
        static Texture2D ricardoVendettaIcon;
        static bool ricardoVendettaLoaded;
        static Texture2D ricardoTattooIcon;
        static bool ricardoTattooLoaded;

        internal static Texture2D RicardoBleedIcon =>
            LoadHudIcon(ref ricardoBleedIcon, ref ricardoBleedLoaded, "Hud/ricardo_bleed");

        internal static Texture2D RicardoVendettaIcon =>
            LoadHudIcon(ref ricardoVendettaIcon, ref ricardoVendettaLoaded, "Hud/ricardo_vendetta");

        internal static Texture2D RicardoTattooIcon =>
            LoadHudIcon(ref ricardoTattooIcon, ref ricardoTattooLoaded, "Hud/ricardo_tattoo");

        static float RicStrDmg(Unit u, float mult) => u != null ? u.Strength * mult : 0f;
        static string RicStrFormula(float mult) => $"{DescriptionBlocks.Num(mult, "0.##")} × СИЛ";
        static int RicBleedStacks(Unit u, int baseStacks) =>
            baseStacks + (RicardoTalents.HasJaggedStrikes(u) ? RicardoTalents.JaggedStrikesExtraBleed : 0);

        static readonly AbilityVisual RicardoD = new AbilityVisual
        {
            Icon = "Hud/ricardo_f",
            RoundRuleActiveMarkIcon = "Hud/ricardo_strict_active",
            Title = "КНИГА МЕСТИ",
            Describe = a => DescribeRicardoD(a, null),
            DescribeWithUnit = DescribeRicardoD,
        };

        static readonly AbilityVisual RicardoDFamily = new AbilityVisual
        {
            Icon = "Hud/ricardo_family",
            Title = "БРАТАААН!",
            Describe = a => DescribeRicardoDFamily(a, null),
            DescribeWithUnit = DescribeRicardoDFamily,
        };

        static readonly AbilityVisual RicardoDMiddle = new AbilityVisual
        {
            Icon = "Hud/ricardo_tattoo",
            Title = "TATOOS OVERLOAD",
            Describe = a => DescribeRicardoDMiddle(a, null),
            DescribeWithUnit = DescribeRicardoDMiddle,
        };

        static readonly AbilityVisual RicardoQ = new AbilityVisual
        {
            Icon = "Hud/ricardo_q",
            Title = "УЛИЧНАЯ СЕРИЯ",
            Describe = a => DescribeRicardoQ(a, null),
            DescribeWithUnit = DescribeRicardoQ,
        };

        static readonly AbilityVisual RicardoW = new AbilityVisual
        {
            Icon = "Hud/ricardo_w",
            Title = "БРУТАЛЬНЫЙ НАТИСК",
            Describe = a => DescribeRicardoW(a, null),
            DescribeWithUnit = DescribeRicardoW,
        };

        static readonly AbilityVisual RicardoE = new AbilityVisual
        {
            Icon = "Hud/ricardo_e",
            Title = "WATCH YOUR BACK",
            Describe = a => DescribeRicardoE(a, null),
            DescribeWithUnit = DescribeRicardoE,
        };

        static readonly AbilityVisual RicardoF = new AbilityVisual
        {
            Icon = "Hud/ricardo_g",
            Title = "СТОЙКА СРЕДНЕГО",
            Describe = a => DescribeRicardoF(a, null),
            DescribeWithUnit = DescribeRicardoF,
        };

        static readonly AbilityVisual RicardoR = new AbilityVisual
        {
            Icon = "Hud/ricardo_r",
            Title = "НЕБЕСНОЕ ВЗЫСКАНИЕ",
            Describe = a => DescribeRicardoR(a, null),
            DescribeWithUnit = DescribeRicardoR,
        };

        static readonly AbilityVisual RicardoT = new AbilityVisual
        {
            Icon = "Hud/ricardo_t",
            Title = "MY HAIR COUPONS",
            Clip = "spell_three",
            Rate = 0.76f,
            PlayOutRate = 1.35f,
            Describe = a => DescribeRicardoT(a, null),
            DescribeWithUnit = DescribeRicardoT,
        };

        static readonly AbilityVisual RicardoCombo = new AbilityVisual
        {
            Icon = "Hud/ricardo_t2",
            Title = "COMPLETE AND TOTAL EXTERMINATION",
            Describe = a => DescribeRicardoCombo(a, null),
            DescribeWithUnit = DescribeRicardoCombo,
        };

        static string DescribeRicardoD(Ability a, Unit u)
        {
            if (!(a is Core.RicardoD d)) return null;
            float allyRad = d.RangeHintFor(u);
            var desc = DescriptionBlocks.Create()
                .Summary($"За каждые {DescriptionBlocks.Val(DescriptionBlocks.Num(d.DamagePerStack, "0"))} урона, полученного Рикардо или союзными героями в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(allyRad, "0"))}, Рикардо получает заряд Мести и вешает на атакующего Метку мести. Метка или максимум зарядов усиливают способности, а попадания накладывают кровотечение.");
            AppendRicardoDCoreStats(desc, d, u);
            AppendRicardoDTalents(desc, u, includeRed: true);
            return desc.ToString();
        }

        static string DescribeRicardoDFamily(Ability a, Unit u)
        {
            if (!(a is Core.RicardoDFamily fam)) return null;
            var d = Core.RicardoD.Of(u);
            float allyRad = d != null ? d.RangeHintFor(u) : RicardoTalents.TheFamilyAuraRadius;
            float counterMin = Core.RicardoF.Of(u)?.CounterMinDamage ?? Core.RicardoF.DefaultCounterMinDamage;
            var desc = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Активно:")} Рикардо охраняет выбранного союзного героя. При первом вражеском ударе он переносится к союзнику, отталкивает его в сторону и принимает весь урон на себя.")
                .Summary($"{DescriptionBlocks.Guard("Пассивно:")} сохраняет «Книгу мести» (заряды Мести, Метки мести и кровотечение), удваивает набор зарядов от союзников в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(allyRad, "0"))}, перенаправляет на Рикардо {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(RicardoTalents.TheFamilyPassiveRedirectPct, "0")}%")} их урона и даёт Силу рядом со всей командой.")
                .Stat("Охрана союзника", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(fam.GuardRange, "0"))} · длительность {DescriptionBlocks.Guard(DescriptionBlocks.Sec(fam.GuardDuration, "0.#"))} · отталкивание союзника {DescriptionBlocks.Val(DescriptionBlocks.Num(fam.PushDistance, "0"))}")
                .Stat("Перехват на 10 зарядах", $"при {DescriptionBlocks.Accent("10 зарядах Мести")} и полученном уроне {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(counterMin, "0")}")} сразу запускает бесплатную контратаку {DescriptionBlocks.Val("СТОЙКА СРЕДНЕГО (F)")}")
                .Stat("Семейный долг", $"{DescriptionBlocks.Accent($"×{RicardoTalents.TheFamilyAllyStackMultiplier}")} зарядов от союзников · перенаправление {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(RicardoTalents.TheFamilyPassiveRedirectPct, "0")}%")} урона · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.TheFamilyAllAlliesStrBonus, "0")} СИЛ")}, пока все живые союзные герои в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(allyRad, "0"))}");
            if (d != null)
                AppendRicardoDCoreStats(desc, d, u);
            AppendRicardoDTalents(desc, u, includeRed: false);
            return desc.ToString();
        }

        static string DescribeRicardoDMiddle(Ability a, Unit u)
        {
            if (!(a is Core.RicardoDMiddle mid)) return null;
            var d = Core.RicardoD.Of(u);
            int overloadMrPct = Mathf.RoundToInt(mid.MagicResistBonus * 100f);
            int crashMrPct = Mathf.RoundToInt(RicardoTalents.TheMiddleCrashMr * 100f);
            var desc = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Активно:")} сразу даёт максимум зарядов Мести и останавливает их спад. До наступления истощения повышает магическое сопротивление Рикардо и ускоряет перезарядку предметов и способностей героя и Мастера.")
                .Summary($"{DescriptionBlocks.Guard("Пассивно:")} сохраняет «Книгу мести», позволяет складывать до {DescriptionBlocks.Accent($"{RicardoTalents.TheMiddleMaxMarks} Меток мести")} на одном враге и в начале раунда сразу отмечает главного обидчика прошлого раунда.")
                .Stat("Перегрузка", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(mid.OverloadDuration, "0.#"))} · сразу {DescriptionBlocks.Accent("10 зарядов Мести")} · {DescriptionBlocks.Guard($"+{overloadMrPct}%")} магического сопротивления · скорость перезарядки {DescriptionBlocks.Guard($"×{DescriptionBlocks.Num(mid.CooldownRate, "0.#")}")}")
                .Stat("Истощение после", $"{DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RicardoTalents.TheMiddleCrashDuration, "0.#"))} · {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RicardoTalents.TheMiddleCrashAllStats, "0")} ко всем характеристикам")} · {DescriptionBlocks.Ctrl($"{crashMrPct}%")} магического сопротивления · {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(RicardoTalents.TheMiddleCrashMs, "0"))} скорости передвижения")
                .Stat("Долги Среднего", $"до {DescriptionBlocks.Accent($"{RicardoTalents.TheMiddleMaxMarks} Меток мести")} на цели · главный обидчик прошлого раунда начинает следующий раунд с {DescriptionBlocks.Accent($"{RicardoTalents.TheMiddleMaxMarks} бессрочными Метками")} до расходования");
            if (d != null)
                AppendRicardoDCoreStats(desc, d, u);
            AppendRicardoDTalents(desc, u, includeRed: false);
            return desc.ToString();
        }

        static void AppendRicardoDCoreStats(DescriptionBlocks.Builder desc, Core.RicardoD d, Unit u)
        {
            float allyRad = d.RangeHintFor(u);
            float markDur = d.EffectiveMarkDuration(u);
            float decayDur = d.EffectiveMaxStackDecayDuration(u);
            int maxMarks = RicardoTalents.HasTheMiddle(u) ? RicardoTalents.TheMiddleMaxMarks : 1;
            float maxStr = d.MaxStacks * d.StrengthPerStack;
            float markDmgPct = d.MarkedDamageBonusPct
                + (RicardoTalents.HasVengeance(u) ? RicardoTalents.VengeanceMarkedDamagePct : 0f);
            desc.Stat("Заряды Мести", $"0–{DescriptionBlocks.Val(d.MaxStacks.ToString())} {DescriptionBlocks.Muted($"(+1 за {DescriptionBlocks.Num(d.DamagePerStack, "0")} урона по себе или союзникам в радиусе {DescriptionBlocks.Num(allyRad, "0")})")} · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.StrengthPerStack, "0.#")} СИЛ")} за заряд {DescriptionBlocks.Muted($"(до +{DescriptionBlocks.Num(maxStr, "0")})")}")
                .Stat("Метка и спад", $"Метка мести длится {DescriptionBlocks.Val(DescriptionBlocks.Sec(markDur, "0"))} {DescriptionBlocks.Muted($"(до {maxMarks})")} · способности по цели с Меткой наносят {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(markDmgPct, "0")}%")} урона · максимум зарядов держится {DescriptionBlocks.Val(DescriptionBlocks.Sec(decayDur, "0"))} без получения урона, затем сбрасывается до 0")
                .Stat("Усиление умений", $"попадание по цели с Меткой (расходует 1 Метку) или при {DescriptionBlocks.Accent($"{d.MaxStacks} зарядах Мести")} (без расхода Метки) усиливает Q, W, E, R, T и G")
                .Stat("Кровотечение", $"до {DescriptionBlocks.Val($"{d.BleedMaxStacks} зарядов")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.BleedDuration, "0"))} · при применении врагом способности наносит {DescriptionBlocks.Damage(RicStrDmg(u, d.BleedStrMultiplier), RicStrFormula(d.BleedStrMultiplier), isPure: false)} за заряд и снимает {DescriptionBlocks.Val(d.BleedStackDecay.ToString())} заряда");
        }

        static void AppendRicardoDTalents(DescriptionBlocks.Builder desc, Unit u, bool includeRed)
        {
            if (u == null) return;
            if (RicardoTalents.HasThickSkin(u))
                desc.Talent("white", "ТОЛСТАЯ КОЖА",
                    $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.ThickSkinHpBonus, "0")}")} макс. здоровья.");
            if (RicardoTalents.HasHeavyKnuckles(u))
                desc.Talent("white", "ТЯЖЁЛЫЕ КОСТЯШКИ",
                    $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(RicardoTalents.HeavyKnucklesStrBonus, "0")} СИЛ")} навсегда.");
            if (RicardoTalents.HasStreetStride(u))
                desc.Talent("white", "УЛИЧНАЯ ПОСТУПЬ",
                    $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.StreetStrideMsBonus, "0")}")} скорости передвижения.");
            if (RicardoTalents.HasJaggedStrikes(u))
                desc.Talent("white", "РВАНЫЕ УДАРЫ",
                    $"Каждое наложение кровотечения способностями Рикардо добавляет {DescriptionBlocks.Accent($"+{RicardoTalents.JaggedStrikesExtraBleed}")} дополнительный заряд.");
            if (RicardoTalents.HasLongGrudge(u))
                desc.Talent("white", "ДОЛГАЯ ОБИДА",
                    $"Метка мести длится на {DescriptionBlocks.Val($"+{DescriptionBlocks.Sec(RicardoTalents.LongGrudgeMarkDurationBonus, "0")}")} дольше, а максимум зарядов держится на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(RicardoTalents.LongGrudgeDecayDurationBonus, "0")}")} дольше.");
            if (RicardoTalents.HasVengeance(u))
                desc.TalentPoints("yellow", "VENGEANCE · КНИГА ОБИД", "Hud/ricardo_vendetta",
                    $"Оглушение Рикардо или прерывание его подготовки сразу вешает {DescriptionBlocks.Ctrl("Метку мести")} на обидчика и даёт {DescriptionBlocks.Guard($"+{RicardoTalents.VengeanceTriggerStacks}")} заряда Мести {DescriptionBlocks.Muted($"(перезарядка {DescriptionBlocks.Sec(RicardoTalents.VengeanceTriggerCooldown, "0")} на цель)")}.",
                    $"По отмеченным целям способности наносят дополнительно {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RicardoTalents.VengeanceMarkedDamagePct, "0")}%")} урона {DescriptionBlocks.Muted("(итого +20%)")} и накладывают {DescriptionBlocks.Accent($"×{RicardoTalents.VengeanceMarkedBleedMultiplier}")} зарядов кровотечения.");
            if (RicardoTalents.HasBrushItOff(u))
                desc.Talent("yellow", "BRUSH IT OFF",
                    $"Постоянно восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(RicardoTalents.BrushItOffRegenPctPerSec, "0.##")}%")} макс. здоровья в секунду.");
            if (RicardoTalents.HasStrictRules(u))
                desc.TalentPoints("yellow", "STRICT RULES · ЗАКОН СРЕДНЕГО", "Hud/ricardo_strict_face",
                    $"В начале раунда (закуп и первые {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRulePickWindow, "0"))}) позволяет выбрать 1 из {DescriptionBlocks.Val($"{RicardoTalents.RuleCount} запретов")} и тайный момент его включения ({DescriptionBlocks.Val($"{RicardoTalents.StrictRuleMinActivationSeconds}–{RicardoTalents.StrictRuleMaxActivationSeconds}\u00A0с")}, действует {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRuleActiveDuration, "0"))}; каждое нарушение сокращает оставшееся время на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RicardoTalents.StrictRuleViolationDurationPenalty, "0"))}).",
                    $"Нарушитель получает раскрытие, {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RicardoTalents.StrictRulePenaltyAllStats, "0")} ко всем характеристикам")} и {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt(RicardoTalents.StrictRulePenaltyMr * 100f)}%")} магического сопротивления на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRulePenaltyDuration, "0"))} (враг — также мгновенное оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RicardoTalents.StrictRuleEnemyStunDuration, "0.#"))}, неснимаемую Метку мести и перенос к нему через {DescriptionBlocks.Val("A")} до {DescriptionBlocks.Val(DescriptionBlocks.Num(RicardoTalents.StrictRuleBlinkRange, "0"))} с перезарядкой {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRuleBlinkCooldown, "0"))}; сам Рикардо — сброс зарядов и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RicardoTalents.StrictRuleSelfStunDuration, "0"))}).");
            if (includeRed && RicardoTalents.HasTheFamily(u))
                desc.Talent("red", "THE FAMILY · БРАТАААН!",
                    $"Заменяет D на активную охрану союзника и расширяет радиус ауры D до {DescriptionBlocks.Val(DescriptionBlocks.Num(RicardoTalents.TheFamilyAuraRadius, "0"))}; {DescriptionBlocks.Accent($"×{RicardoTalents.TheFamilyAllyStackMultiplier}")} зарядов от союзников, перенаправление {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(RicardoTalents.TheFamilyPassiveRedirectPct, "0")}%")} их урона и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.TheFamilyAllAlliesStrBonus, "0")} СИЛ")} рядом со всей командой.",
                    "Hud/ricardo_family");
            if (includeRed && RicardoTalents.HasTheMiddle(u))
                desc.Talent("red", "THE MIDDLE · TATOOS OVERLOAD",
                    $"Заменяет D на активную перегрузку татуировок; до {DescriptionBlocks.Accent($"{RicardoTalents.TheMiddleMaxMarks} Меток мести")} на враге и {DescriptionBlocks.Accent($"{RicardoTalents.TheMiddleMaxMarks} бессрочные Метки")} главному обидчику прошлого раунда.",
                    "Hud/ricardo_tattoo");
        }

        static string DescribeRicardoQ(Ability a, Unit u)
        {
            if (!(a is Core.RicardoQ q)) return null;
            bool dontResist = RicardoTalents.HasDontResist(u);
            bool crushing = RicardoTalents.HasCrushingImpact(u);
            bool relentless = RicardoTalents.HasRelentlessBrawler(u);
            float bonusMult = relentless ? RicardoTalents.RelentlessBrawlerStrMult : 0f;
            float punchMult = q.PunchDamageMultiplier + bonusMult;
            float kickMult = q.KickDamageMultiplier + bonusMult;
            float wallMult = q.WallSlamDamageMultiplier * (crushing ? 1f + RicardoTalents.CrushingImpactWallDamagePct / 100f : 1f);
            float wallStun = q.WallSlamStun + (crushing ? RicardoTalents.CrushingImpactWallStunBonus : 0f);
            int kickBleed = RicBleedStacks(u, 2);

            string chainCount = dontResist
                ? $"{DescriptionBlocks.Val($"{RicardoTalents.DontResistBaseHits} / {RicardoTalents.DontResistMidHits} / {RicardoTalents.DontResistMaxHits} ударов")} {DescriptionBlocks.Muted("(при 0–4 / 5–9 / 10 зарядах Мести)")}"
                : $"{DescriptionBlocks.Val("2 удара")} {DescriptionBlocks.Muted("(3 удара при 5+ зарядах Мести)")}";

            var desc = DescriptionBlocks.Create()
                .Summary("Направленный выпад вперёд с серией повторных ударов кулаками, завершающейся мощным отбрасывающим пинком. Перезарядка начинается после финального пинка или истечения окна повторного применения.")
                .Stat("Серия ударов", chainCount)
                .Stat("Область удара", $"прямоугольник · длина {DescriptionBlocks.Val(DescriptionBlocks.Num(q.HitRange, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q.HitWidth, "0"))} {DescriptionBlocks.Muted($"· выпад вперёд {DescriptionBlocks.Num(q.LungeDistance, "0")}")}")
                .Stat("Удар кулаком", $"{DescriptionBlocks.Damage(RicStrDmg(u, punchMult), RicStrFormula(punchMult), isPure: false)} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(q.PunchPushDistance, "0"))}")
                .Stat("Усиление (D)", $"{DescriptionBlocks.Accent($"+{RicStrFormula(q.MarkedBonusMultiplier)}")} {DescriptionBlocks.Muted("к каждому удару серии по цели с Меткой мести или при 10 зарядах")}");

            string recastBody =
                $"Окно повторного нажатия — {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.RecastWindow, "0.##"))}. " +
                $"Заключительный удар серии — тяжёлый пинок: {DescriptionBlocks.Damage(RicStrDmg(u, kickMult), RicStrFormula(kickMult), isPure: false)}, " +
                $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(q.KickPushDistance, "0"))} и кровотечение {DescriptionBlocks.Val(kickBleed.ToString())}. " +
                $"Оглушает только при ударе о стену: наносит дополнительно {DescriptionBlocks.Damage(RicStrDmg(u, wallMult), RicStrFormula(wallMult), isPure: false)} и оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(wallStun, "0.##"))}.";
            desc.Recast("РЕКАСТ Q · ПРОДОЛЖЕНИЕ СЕРИИ И ФИНАЛЬНЫЙ ПИНОК", recastBody);

            if (relentless)
                desc.Talent("white", "НЕУТОМИМЫЙ БОЕЦ",
                    $"Урон каждого удара и финального пинка увеличен на {DescriptionBlocks.Accent($"+{RicStrFormula(RicardoTalents.RelentlessBrawlerStrMult)}")}.");
            if (dontResist)
                desc.Talent("yellow", "DON'T RESIST AND ACCEPT YOUR PUNISHMENTS",
                    $"Длина серии увеличена до {DescriptionBlocks.Val($"{RicardoTalents.DontResistBaseHits} / {RicardoTalents.DontResistMidHits} / {RicardoTalents.DontResistMaxHits}")} ударов при {DescriptionBlocks.Muted("0–4 / 5–9 / 10")} зарядах Мести.");
            if (crushing)
                desc.Talent("white", "СОКРУШИТЕЛЬНЫЙ ВБИВ",
                    $"Урон от удара о стену увеличен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RicardoTalents.CrushingImpactWallDamagePct, "0")}%")}, оглушение о стену — на {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(RicardoTalents.CrushingImpactWallStunBonus, "0.##")}")}.");
            return desc.ToString();
        }

        static string DescribeRicardoW(Ability a, Unit u)
        {
            if (!(a is Core.RicardoW w)) return null;
            bool relentless = RicardoTalents.HasRelentlessBrawler(u);
            float bonusMult = relentless ? RicardoTalents.RelentlessBrawlerStrMult : 0f;
            float hit12 = w.Hit12DamageMultiplier + bonusMult;
            float hit3 = w.Hit3DamageMultiplier + bonusMult;
            float total = hit12 * 2f + hit3;
            float empFinisherStun = w.Hit3Stun + w.EmpoweredBonusStun;
            int bleed = RicBleedStacks(u, 2);
            int lvl = w.EffectiveCombatLevel(u);
            string wControl = w.Hit3Stun > 1e-4f
                ? $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.HitStun, "0.##"))} / {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.Hit3Stun, "0.##"))}, отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(w.KnockbackDistance, "0"))}, замедление {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(w.SlowPct, "0")}%")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.SlowDuration, "0.#"))} и кровотечение {DescriptionBlocks.Val(bleed.ToString())}"
                : $"удержание во время серии {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.HitStun, "0.##"))}, финальное отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(w.KnockbackDistance, "0"))} {DescriptionBlocks.Muted("(без оглушения)")}, замедление {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(w.SlowPct, "0")}%")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.SlowDuration, "0.#"))} и кровотечение {DescriptionBlocks.Val(bleed.ToString())}";
            string wEmp = empFinisherStun > 1e-4f
                ? $"финальный удар получает {DescriptionBlocks.Accent($"+{RicStrFormula(w.MarkedBonusMultiplier)}")} и продлевает оглушение до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(empFinisherStun, "0.##"))}"
                : $"финальный удар получает {DescriptionBlocks.Accent($"+{RicStrFormula(w.MarkedBonusMultiplier)}")}";
            var desc = DescriptionBlocks.Create()
                .Summary("Рикардо устремляется к курсору и хватает первого вражеского героя или Мастера на пути. Тащит цель вперёд, наносит три удара и отбрасывает её финальным пинком.")
                .Stat("Урон (3 удара)", $"{DescriptionBlocks.Damage(RicStrDmg(u, total), RicStrFormula(total), isPure: false)} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(hit12, "0.##")} + {DescriptionBlocks.Num(hit12, "0.##")} + {DescriptionBlocks.Num(hit3, "0.##")} × СИЛ)")}")
                .Stat("Контроль", wControl)
                .Stat("Усиление (D)", wEmp)
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(w.DashDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(w.DashSpeed, "0"))} · радиус захвата {DescriptionBlocks.Val(DescriptionBlocks.Num(w.CatchRadius, "0"))} · управляемое направление")
                .Note($"Рывок подчиняется общим правилам рывков LVL {lvl}: замедляется эффектами снижения скорости рывков, прерывается обездвиживанием и оглушением, а также взаимодействует со столкновениями рывков, парированием и барьерами.");

            if (relentless)
                desc.Talent("white", "НЕУТОМИМЫЙ БОЕЦ",
                    $"Урон каждого удара увеличен на {DescriptionBlocks.Accent($"+{RicStrFormula(RicardoTalents.RelentlessBrawlerStrMult)}")}.");
            return desc.ToString();
        }

        static string DescribeRicardoE(Ability a, Unit u)
        {
            if (!(a is Core.RicardoE e)) return null;
            bool brush = RicardoTalents.HasBrushItOff(u);
            bool crushing = RicardoTalents.HasCrushingImpact(u);
            float wallMult = e.WallSlamDamageMultiplier * (crushing ? 1f + RicardoTalents.CrushingImpactWallDamagePct / 100f : 1f);
            float wallStun = e.WallSlamStun + (crushing ? RicardoTalents.CrushingImpactWallStunBonus : 0f);
            int bleed1 = RicBleedStacks(u, 2);
            int bleed2 = RicBleedStacks(u, 1);

            var desc = DescriptionBlocks.Create()
                .Summary("Рикардо совершает рывок сквозь препятствия за спину выбранного врага и сразу атакует. Против отмеченной цели или при 10 зарядах Мести наносит второй удар с отбрасыванием, который оглушает и наносит дополнительный урон при столкновении со стеной.")
                .Stat("Первый удар", $"{DescriptionBlocks.Damage(RicStrDmg(u, e.Hit1DamageMultiplier), RicStrFormula(e.Hit1DamageMultiplier), isPure: false)} · кровотечение {DescriptionBlocks.Val(bleed1.ToString())}")
                .Stat("Усиленный 2-й удар", $"{DescriptionBlocks.Damage(RicStrDmg(u, e.Hit2DamageMultiplier), RicStrFormula(e.Hit2DamageMultiplier), isPure: false)} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Hit2PushDistance, "0"))} · кровотечение {DescriptionBlocks.Val(bleed2.ToString())}")
                .Stat("Удар о стену", $"{DescriptionBlocks.Damage(RicStrDmg(u, wallMult), RicStrFormula(wallMult), isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(wallStun, "0.##"))}")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(e.CastRange, "0")));

            if (brush)
                desc.Talent("yellow", "BRUSH IT OFF",
                    $"Можно применять в точку на земле: быстрый рывок на {DescriptionBlocks.Val(DescriptionBlocks.Num(e.PointDashDistance, "0"))} сквозь стены и препятствия с сокращённой перезарядкой {DescriptionBlocks.Guard(DescriptionBlocks.Sec(RicardoTalents.BrushItOffPointDashCooldown, "0"))}. Если рывок проходит через врага, Рикардо применяет обычную E в первого задетого врага и способность уходит на обычную перезарядку.");
            if (crushing)
                desc.Talent("white", "СОКРУШИТЕЛЬНЫЙ ВБИВ",
                    $"Урон от удара о стену увеличен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RicardoTalents.CrushingImpactWallDamagePct, "0")}%")}, оглушение о стену — на {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(RicardoTalents.CrushingImpactWallStunBonus, "0.##")}")}.");
            return desc.ToString();
        }

        static string DescribeRicardoF(Ability a, Unit u)
        {
            if (!(a is Core.RicardoF f)) return null;
            bool iron = RicardoTalents.HasIronGuard(u);
            float missingPct = f.BarrierMissingHpPct + (iron ? RicardoTalents.IronGuardBarrierMissingHpPctBonus : 0f);
            float minBarrier = f.BarrierMinAmount + (iron ? RicardoTalents.IronGuardBarrierMinBonus : 0f);
            int bleed = RicBleedStacks(u, 1);

            var desc = DescriptionBlocks.Create()
                .Summary($"Встаёт в стойку Среднего. Прямой урон вражеского героя от {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(f.CounterMinDamage, "0")}")} за удар или накопление {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(f.CounterAccumulatedDamage, "0")}")} урона за время стойки поглощает решающий удар в радиусе контратаки, даёт барьер от недостающего здоровья, очищает Рикардо от негативных эффектов, останавливает обычные рывки атакующего (кроме комбо) в точке контакта и запускает ответную атаку, сила которой растёт от зарядов Мести. Срабатывание контратаки всегда отправляет F на перезарядку.")
                .Stat("Стойка и барьер", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(f.GuardDuration, "0.#"))} стойки · при срабатывании: барьер {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(missingPct, "0")}%")} недостающего здоровья {DescriptionBlocks.Muted($"(мин. {DescriptionBlocks.Num(minBarrier, "0")}, длится {DescriptionBlocks.Sec(f.BarrierDuration, "0.#")})")}")
                .Stat("0–4 заряда Мести", $"неуязвимый ответный рывок до {DescriptionBlocks.Val(DescriptionBlocks.Num(f.CounterMaxRange, "0"))} · {DescriptionBlocks.Damage(RicStrDmg(u, f.CounterDamageMultiplier), RicStrFormula(f.CounterDamageMultiplier), isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.CounterStun, "0.##"))} · кровотечение {DescriptionBlocks.Val(bleed.ToString())}")
                .Stat("5–9 зарядов Мести", $"бесплатно применяет {DescriptionBlocks.Val("WATCH YOUR BACK (E)")} в атакующего с {DescriptionBlocks.Val($"{Mathf.RoundToInt(f.CounterEDamageScale * 100f)}%")} урона без расхода её перезарядки {DescriptionBlocks.Muted($"(оглушение {DescriptionBlocks.Sec(Core.RicardoF.CounterEBaseStun, "0.##")} без Метки)")}")
                .Stat("10 зарядов Мести", $"останавливает рывок атакующего на контакте (если это не комбо) и бесплатно применяет на месте непрерываемый удар {DescriptionBlocks.Accent("MY HAIR COUPONS (T)")} без телепортации и без расхода её перезарядки")
                .Note($"Если на атакующем есть Метка мести, контратака расходует её и добавляет {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(f.MarkBonusStun, "0.##")}")} к оглушению (а при 5–9 зарядах усиливает E до двойного удара).");

            if (iron)
                desc.Talent("white", "ЖЕЛЕЗНАЯ СТОЙКА",
                    $"Барьер увеличен на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.IronGuardBarrierMissingHpPctBonus, "0")}%")} недостающего здоровья и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.IronGuardBarrierMinBonus, "0")}")} к минимуму.");
            return desc.ToString();
        }

        static string DescribeRicardoR(Ability a, Unit u)
        {
            if (!(a is Core.RicardoR r)) return null;
            int defLvl = r.EffectiveDefenseLevel(u);
            float empPrimary = r.PrimaryDamageMultiplier + r.MarkedPrimaryBonusMultiplier;
            float empSplash = r.SplashDamageMultiplier + r.MarkedSplashBonusMultiplier;
            float empStun = r.PrimaryStun + r.MarkedBonusStun;
            int mainBleed = RicBleedStacks(u, 3);
            int splashBleed = RicBleedStacks(u, 1);

            return DescriptionBlocks.Create()
                .Summary("Управляемым рывком Рикардо захватывает вражеского героя или Мастера и уносит его в небо, выбирая курсором точку удара по площади. В полёте и при падении Рикардо защищён круговым щитом (пробивается способностями выше уровнем и обходится направленными в цель способностями); схваченную цель можно атаковать в воздухе.")
                .Stat("Защита в полёте", $"круговая защита {DescriptionBlocks.Guard($"LVL {defLvl}")} (360°) {DescriptionBlocks.Muted($"· сбивается способностями выше LVL {defLvl} и направленными в цель")}")
                .Stat("Урон цели", $"{DescriptionBlocks.Damage(RicStrDmg(u, r.PrimaryDamageMultiplier), RicStrFormula(r.PrimaryDamageMultiplier), isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.PrimaryStun, "0.##"))} · кровотечение {DescriptionBlocks.Val(mainBleed.ToString())}")
                .Stat("Урон по площади", $"{DescriptionBlocks.Damage(RicStrDmg(u, r.SplashDamageMultiplier), RicStrFormula(r.SplashDamageMultiplier), isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.SplashStun, "0.##"))} · кровотечение {DescriptionBlocks.Val(splashBleed.ToString())} {DescriptionBlocks.Muted($"· круг радиусом {DescriptionBlocks.Num(r.SplashRadius, "0")}")}")
                .Stat("Усиление (D)", $"по цели {DescriptionBlocks.Damage(RicStrDmg(u, empPrimary), RicStrFormula(empPrimary), isPure: false)} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(empStun, "0.##"))} · по площади {DescriptionBlocks.Damage(RicStrDmg(u, empSplash), RicStrFormula(empSplash), isPure: false)}")
                .Stat("Захват и полёт", $"рывок {DescriptionBlocks.Val(DescriptionBlocks.Num(r.DashDistance, "0"))} {DescriptionBlocks.Muted($"(радиус захвата {DescriptionBlocks.Num(r.CatchRadius, "0")})")} · полёт {DescriptionBlocks.Val(DescriptionBlocks.Sec(r.CarryDuration, "0.##"))} · смещение падения до {DescriptionBlocks.Val(DescriptionBlocks.Num(r.ThrowRange, "0"))}")
                .Note("Если схваченная цель погибает, исчезает или уходит далеко (например, печатью W), полёт и удар немедленно прерываются.")
                .ToString();
        }

        static string DescribeRicardoT(Ability a, Unit u)
        {
            if (!(a is Core.RicardoT t)) return null;
            int defLvl = t.EffectiveDefenseLevel(u);
            int fullDefLvl = Simulation.BoostDefenseLevel(u, t.FullStacksDefenseLevel);
            float empMult = t.DamageMultiplier + t.MarkedBonusDamageMultiplier;
            int bleed = RicBleedStacks(u, 3);

            return DescriptionBlocks.Create()
                .Summary("Накапливает ярость под круговой защитой и обрушивает удар по земле, сотрясая обширную область вокруг себя, отбрасывая врагов и накладывая кровотечение.")
                .Stat("Подготовка", $"круговая защита {DescriptionBlocks.Guard($"LVL {defLvl}")} (360°, {DescriptionBlocks.Accent($"LVL {fullDefLvl}")} при 10 зарядах Мести · без стойкости к оглушению)")
                .Stat("Урон по площади", $"{DescriptionBlocks.Damage(RicStrDmg(u, t.DamageMultiplier), RicStrFormula(t.DamageMultiplier), isPure: false)} {DescriptionBlocks.Muted($"· круг радиусом {DescriptionBlocks.Num(t.AoeRadius, "0")}")}")
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.StunDuration, "0.##"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(t.PushDistance, "0"))} · кровотечение {DescriptionBlocks.Val(bleed.ToString())}")
                .Stat("Усиление (D)", $"против цели с Меткой мести или при 10 зарядах: {DescriptionBlocks.Damage(RicStrDmg(u, empMult), RicStrFormula(empMult), isPure: false)} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.MarkedStunDuration, "0.##"))}")
                .ToString();
        }

        static string DescribeRicardoCombo(Ability a, Unit u)
        {
            if (!(a is Core.RicardoCombo c)) return null;
            bool crushing = RicardoTalents.HasCrushingImpact(u);
            float wallMult = c.WallSlamDamageMultiplier * (crushing ? 1f + RicardoTalents.CrushingImpactWallDamagePct / 100f : 1f);
            float wallStun = c.WallSlamStun + (crushing ? RicardoTalents.CrushingImpactWallStunBonus : 0f);
            float empPrimary = c.LandingPrimaryDamageMultiplier + c.MarkedBonusDamageMultiplier;
            int mainBleed = RicBleedStacks(u, 4);
            int splashBleed = RicBleedStacks(u, 3);
            int throwBleed = RicBleedStacks(u, 2);

            var desc = DescriptionBlocks.Create()
                .Summary("С реликвией «Книга мести» раз за раунд Рикардо может захватить вражеского героя или Мастера управляемым рывком. После броска он накапливает энергию на земле и прыгает к месту падения жертвы.")
                .Stat("Захват и удержание", $"рывок {DescriptionBlocks.Val(DescriptionBlocks.Num(c.DashDistance, "0"))} {DescriptionBlocks.Muted($"(радиус захвата {DescriptionBlocks.Num(c.CatchRadius, "0")})")} · удержание до {DescriptionBlocks.Val(DescriptionBlocks.Sec(c.HoldDuration, "0.#"))} с выбором направления · сразу {DescriptionBlocks.Accent("10 зарядов Мести")}")
                .Stat("От захвата до приземления", $"Рикардо {DescriptionBlocks.Guard("защищён от оглушения")}. Жертва {DescriptionBlocks.Ctrl("не может двигаться самостоятельно")}. Печать Мастера «Короткий перенос» (W) недоступна.")
                .Stat("Удар приземления", $"жертва и эпицентр (радиус 140): {DescriptionBlocks.Damage(RicStrDmg(u, c.LandingPrimaryDamageMultiplier), RicStrFormula(c.LandingPrimaryDamageMultiplier), isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.LandingPrimaryStun, "0.##"))} · кровотечение {DescriptionBlocks.Val(mainBleed.ToString())}")
                .Stat("Волна по площади", $"круг радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(c.LandingRadius, "0"))}: {DescriptionBlocks.Damage(RicStrDmg(u, c.LandingSplashDamageMultiplier), RicStrFormula(c.LandingSplashDamageMultiplier), isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.LandingSplashStun, "0.##"))} · кровотечение {DescriptionBlocks.Val(splashBleed.ToString())}")
                .Stat("Усиление (D)", $"по цели с Меткой мести или при 10 зарядах: урон эпицентра возрастает до {DescriptionBlocks.Damage(RicStrDmg(u, empPrimary), RicStrFormula(empPrimary), isPure: false)}");

            string throwBody =
                $"Повторное нажатие G во время удержания ({DescriptionBlocks.Val(DescriptionBlocks.Sec(c.HoldDuration, "0.#"))}, либо автоматически по истечении времени) швыряет жертву вперёд на {DescriptionBlocks.Val(DescriptionBlocks.Num(c.ThrowDistance, "0"))}, после чего Рикардо накапливает энергию {DescriptionBlocks.Val(DescriptionBlocks.Sec(c.ChargeDuration, "0.##"))} и взмывает в небо. " +
                $"Столкновение с первым врагом на пути наносит ему {DescriptionBlocks.Damage(RicStrDmg(u, c.ThrowHitDamageMultiplier), RicStrFormula(c.ThrowHitDamageMultiplier), isPure: false)}, " +
                $"оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.ThrowHitStun, "0.##"))} и накладывает {DescriptionBlocks.Val(throwBleed.ToString())} заряда кровотечения. " +
                $"Удар о стену наносит жертве {DescriptionBlocks.Damage(RicStrDmg(u, wallMult), RicStrFormula(wallMult), isPure: false)} и оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(wallStun, "0.##"))}.";
            desc.Recast("РЕКАСТ G · БРОСОК ЦЕЛИ", throwBody);

            if (crushing)
                desc.Talent("white", "СОКРУШИТЕЛЬНЫЙ ВБИВ",
                    $"Урон от удара о стену при броске увеличен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RicardoTalents.CrushingImpactWallDamagePct, "0")}%")}, оглушение о стену — на {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(RicardoTalents.CrushingImpactWallStunBonus, "0.##")}")}.");
            return desc.ToString();
        }
    }
}
