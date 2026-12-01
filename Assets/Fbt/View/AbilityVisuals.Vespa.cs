using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal const string VespaCastRiftEffect = "particles/custom/vespa/units/heroes/hero_chaos_knight/chaos_knight_reality_rift.vpcf";
        internal const string VespaShieldEffect = "particles/custom/vespa/zlodemon/immunity_sphere_buff_red.vpcf";
        internal const string VespaDashSlashEffect = "particles/custom/vespa/custom/diarmuid/gae_dearg_slash.vpcf";
        internal const string VespaDashBlinkEffect = "particles/custom/vespa/units/heroes/hero_phantom_assassin/phantom_assassin_phantom_strike_end.vpcf";
        internal const string VespaSpearOutlineEffect = "particles/custom/vespa/cu_chulain/gae_bolg_proj_outline.vpcf";
        internal const string VespaSpearTrailEffect = "particles/custom/vespa/units/heroes/hero_huskar/huskar_burning_spear_trail.vpcf";
        internal const string VespaSpearHitEffect = "particles/custom/vespa/custom/lancer/lancer_gae_bolg_hit.vpcf";
        internal const string VespaCracksEffect = "particles/custom/vespa/units/heroes/hero_elder_titan/elder_titan_echo_stomp_cracks.vpcf";
        internal const string VespaImpactBurstEffect = "particles/custom/vespa/units/heroes/hero_warlock/warlock_rainofchaos_start_breakout_fallback_mid.vpcf";
        internal const string VespaPierceEffect = "particles/custom/vespa/cu_chulain/gae_bolg_pierce.vpcf";
        internal const string VespaBloodBurstEffect = "particles/valve/phantom_assassin/phantom_assassin_crit_impact.vpcf";
        internal const string VespaBleedMdx = "war3mapimported/vespa_bleed.mdx";
        internal const string VespaCircularSlashMdx = "war3mapimported/leidiandaoguang_huangbaise.mdx";
        internal const string VespaLinearSlashMdx = "war3mapimported/file00001092.mdx";
        internal const string VespaThrustImpactMdx = "war3mapimported/vespa_thrust_impact_yellow.mdx";
        internal const string VespaLightningDashMdx = "war3mapimported/vespa_lightning_dash_yellow.mdx";
        internal const string VespaWhiteDashSlashMdx = "war3mapimported/vespa_white_dash_slash.mdx";
        internal const string VespaTremorBurstMdx = "war3mapimported/vespa_tremor_burst_yellow.mdx";
        internal const string VespaWDashMdx = "war3mapimported/vespa_w_dash.mdx";
        internal const string VespaFStartDashMdx = "war3mapimported/vespa_f_start_dash_yellow.mdx";
        internal const string VespaFSlashMdx = "war3mapimported/vespa_f_slash_yellow.mdx";
        internal const string VespaFStrikeMdx = "war3mapimported/vespa_f_strike_yellow.mdx";
        internal const string VespaSpearLightningMdx = "war3mapimported/vespa_spear_lightning_yellow.mdx";

        static readonly AbilityVisual VespaQ = new AbilityVisual
        {
            Icon = "Hud/vespa_q",
            Title = "Chaincleave",
            Clip = "lancer2_attack_thrash",
            Rate = 4.8f,
            DashClip = "lancer2_attack_thrash",
            DashContinuesClip = true,
            DashMinStartTime = 0.48f,
            DashRate = 1.95f,
            RecoveryLock = 0.10f,
            RecoveryRate = 4.0f,
            PlayOutRate = 3.5f,
            ExecuteSound = "Vespa/vespa_flurry_hit",
            Describe = a => DescribeVespaQ(a, null),
            DescribeWithUnit = DescribeVespaQ,
        };
        static string DescribeVespaQ(Ability a, Unit u) => a is Core.VespaQ q
            ? $"Рывок до {q.DashDistance:0} (не проходит сквозь стены), LVL {q.EffectiveCombatLevel(u)}, " +
              $"урон {q.DamageMultiplier:0.##} × ЛОВ{Dmg(u, q.DamageMultiplier)} всем врагам на линии и +{q.TremorStacks} стак Тремора. " +
              $"Открывает Double Chaincleave на {q.RecastWindow:0.#} с."
            : null;

        static readonly AbilityVisual VespaQRecast = new AbilityVisual
        {
            Icon = "Hud/vespa_q2",
            Title = "Double Chaincleave",
            DashClip = "lancer2_attack_thrash",
            DashContinuesClip = false,
            DashMinStartTime = 0.48f,
            DashRate = 1.95f,
            RecoveryLock = 0.10f,
            RecoveryRate = 4.0f,
            PlayOutRate = 3.5f,
            ExecuteSound = "Vespa/vespa_flurry_hit",
            Describe = a => DescribeVespaQRecast(a, null),
            DescribeWithUnit = DescribeVespaQRecast,
        };
        static string DescribeVespaQRecast(Ability a, Unit u) => a is Core.VespaQRecast q
            ? $"Мгновенный рывок на {q.DashDistance:0} в направлении, обратном Chaincleave (LVL {q.EffectiveCombatLevel(u)}), " +
              $"урон {q.DamageMultiplier:0.##} × ЛОВ{Dmg(u, q.DamageMultiplier)} всем врагам на линии и +{q.TremorStacks} стак Тремора."
            : null;

        static readonly AbilityVisual VespaW = new AbilityVisual
        {
            Icon = "Hud/vespa_w",
            Title = "High Speed Movement",
            DashClip = "lancer2_micro_jump_back",
            DashRate = 1.45f,
            ExecuteSound = "Vespa/vespa_w_dash",
            Describe = a => DescribeVespaW(a, null),
            DescribeWithUnit = DescribeVespaW,
        };
        static string DescribeVespaW(Ability a, Unit u)
        {
            if (a is not Core.VespaW w) return null;
            int defLvl = w.EffectiveDefenseLevel(u);
            string baseText = $"Рывок до {w.DashDistance:0} за {w.DashDuration:0.##} с под щитом LVL {defLvl}. " +
                              $"Затем через {w.StrikeDelay:0.##} с бьёт ближайшего врага в радиусе {w.StrikeSearchRadius:0} (LVL {w.EffectiveCombatLevel(u)}) " +
                              $"на {w.DamageMultiplier:0.##} × ЛОВ{Dmg(u, w.DamageMultiplier)} и накладывает +{w.TremorStacks} Тремора. " +
                              $"До {w.MaxCharges} зарядов, восстановление заряда {w.ChargeRestoreTime:0.#} с.";
            if (u != null && w.Charges < w.MaxCharges)
                baseText += $" Сейчас зарядов: {w.Charges}/{w.MaxCharges} (след. через {w.ChargeRestoreRemaining:0.0} с).";
            return baseText;
        }

        static readonly AbilityVisual VespaE = new AbilityVisual
        {
            Icon = "Hud/vespa_e",
            Title = "Flashburst Blade",
            Clip = "lancer2_slash_attack",
            Rate = 1.8f,
            CastFreezeAt = 0.03f,
            CastFreezeDuration = 0.05f,
            Tail = 0.33f,
            Describe = a => DescribeVespaE(a, null),
            DescribeWithUnit = DescribeVespaE,
        };
        static string DescribeVespaE(Ability a, Unit u) => a is Core.VespaE e
            ? $"Широкий рубящий удар в дуге {e.HitAngle:0}° радиусом {e.HitRadius:0} (LVL {e.EffectiveCombatLevel(u)}): " +
              $"{e.DamageMultiplier:0.##} × ЛОВ{Dmg(u, e.DamageMultiplier)} и +{e.TremorStacks} Тремора. " +
              $"Перезарядка сбрасывается после применения Q, W или R. Даёт стак The Yellow Harpoon на {e.HarpoonStackDuration:0.#} с; " +
              $"при {e.HarpoonMaxStacks} стаках заменяется на Yellow Apic Stinger."
            : null;

        static readonly AbilityVisual VespaEStinger = new AbilityVisual
        {
            Icon = "Hud/vespa_e2",
            Title = "Yellow Apic Stinger",
            Clip = "lancer2_gae_bolg_cast",
            Rate = 1.50f,
            DashClip = "lancer2_gae_bolg_cast",
            DashContinuesClip = true,
            DashMinStartTime = 0.75f,
            DashRate = 4.0f,
            RecoveryLock = 0.12f,
            RecoveryRate = 1.0f,
            Shake = 5.5f,
            ShakeSeconds = 0.22f,
            DashSound = "Vespa/vespa_e2_dash",
            Describe = a => DescribeVespaEStinger(a, null),
            DescribeWithUnit = DescribeVespaEStinger,
        };
        static string DescribeVespaEStinger(Ability a, Unit u) => a is Core.VespaEStinger e2
            ? $"Зарядка {e2.CastTime:0.##} с со щитом LVL {e2.EffectiveDefenseLevel(u)}, затем сбрасывает стаки The Yellow Harpoon и совершает сквозной рывок на {e2.DashDistance:0} (LVL {e2.EffectiveCombatLevel(u)}): " +
              $"{e2.DamageMultiplier:0.##} × ЛОВ{Dmg(u, e2.DamageMultiplier)}, +{e2.TremorStacks} Тремора и мгновенный Tremor Burst."
            : null;

        static readonly AbilityVisual VespaD = new AbilityVisual
        {
            Icon = "Hud/vespa_d",
            Title = "The Yellow Harpoon",
            Describe = a => DescribeVespaD(a, null),
            DescribeWithUnit = DescribeVespaD,
        };
        static string DescribeVespaD(Ability a, Unit u)
        {
            if (a is not Core.VespaD d) return null;
            string text = $"Пассивно — Тремор: навыки Веспы накладывают Тремор на {d.TremorDuration:0.#} с (до {d.MaxTremorStacks} стаков, обновляется); " +
              $"Tremor Burst поглощает стаки и оглушает цель на {d.StunPerStack:0.##} с за стак.\n" +
              $"Shin (心): полоса до {d.ShinMax:0} заполняется 1:1 от всего нанесённого и полученного урона. " +
              $"При заполнении активируется Shin: +{d.ShinDamageReductionPercent:0}% к защите, +{d.ShinMoveSpeedBonus:0} к скорости бега, " +
              $"1 стак Манг и +{d.ShinShieldLevelBonus} LVL к щитам W и E2. Пока Shin активен, полоса не заполняется и тратится " +
              $"на {d.ShinHitDrain:0} за каждое попадание по врагу и 1:1 от полученного урона.\n" +
              $"Манг (望): каждый стак даёт +{d.MangAgilityPerStack:0} к ловкости и +1 LVL к атакам способностей Веспы (кольца света на активном оружии; уровень щитов усиливает только Shin). " +
              $"Полностью потратив полосу Shin, Веспа теряет Shin и получает 2-й стак Манг; без боя в течение {d.DualMangOutOfCombatTime:0.#} с 2-й Манг спадает, полоса Shin мгновенно заполняется до {d.ShinMax:0} и снова активируется эффект Shin.";
            if (u != null && u.HasItem(ItemId.VespaRelic))
                text += $"\nDistortion detective — Tremor - Hemorrhage и Кровотечение: вместе с Tremor - Hemorrhage накладывает Кровотечение на {ItemCatalog.VespaRelicBleedDuration:0.#} с (до {ItemCatalog.VespaRelicBleedMaxStacks} стаков): каждый нажатый целью навык наносит {ItemCatalog.VespaRelicBleedAgiMultiplier:0.##} × ЛОВ × стаки маг. урона и снимает {ItemCatalog.VespaRelicBleedStackDecay} стака. Tremor Burst дополнительно накладывает Кровотечение, равное половине взорванного Тремора.";
            return text;
        }

        static readonly AbilityVisual VespaF = new AbilityVisual
        {
            Icon = "Hud/vespa_f",
            Title = "Lightning Fast",
            Clip = "lancer_combo_pose",
            Rate = 0f,
            DashClip = "lancer2_attack_thrash",
            DashRate = 5.5f,
            DashMinStartTime = 0.48f,
            Describe = a => DescribeVespaF(a, null),
            DescribeWithUnit = DescribeVespaF,
        };
        static string DescribeVespaF(Ability a, Unit u)
        {
            if (a is not Core.VespaF f) return null;
            string text = $"Зарядка {f.CastTime:0.#} с, затем на {f.BuffDuration:0.#} с фиксирует скорость бега на {f.FixedMoveSpeed:0} (не снижается ничем, не диспелится). " +
              $"За каждые {f.DistancePerStack:0} пройденной дистанции даёт +1 стак Lightning Fast (до {f.MaxStacks}). " +
              $"При сближении с врагом в радиусе {f.TriggerRadius:0} с {f.MinTriggerStacks}+ стаками тратит все стаки и совершает по одному сквозному проходу (LVL {f.EffectiveCombatLevel(u)}) за каждый стак: " +
              $"{f.DamageMultiplier:0.##} × ЛОВ{Dmg(u, f.DamageMultiplier)} и +{f.TremorStacks} Тремора всем на узкой линии. " +
              $"Если выполнены все {f.MaxStacks} ударов — в конце наносит ещё {f.FinisherDamageMultiplier:0.##} × ЛОВ{Dmg(u, f.FinisherDamageMultiplier)} и вызывает Tremor Burst.";
            if (u != null && u.HasItem(ItemId.VespaRelic))
                text += " Реликвия: во время действия позволяет свободно пробегать сквозь стены, здания и возвышенности.";
            return text;
        }

        static readonly AbilityVisual VespaT = new AbilityVisual
        {
            Icon = "Hud/vespa_t",
            Title = "Harpoon Impalement",
            Clip = "lancer2_jump",
            Rate = 1.90f,
            Tail = 0.16f,
            Shake = 5.0f,
            ShakeSeconds = 0.18f,
            ExecuteSound = "Vespa/vespa_pierce_2",
            Describe = a => DescribeVespaT(a, null),
            DescribeWithUnit = DescribeVespaT,
        };
        static string DescribeVespaT(Ability a, Unit u) => a is Core.VespaT t
            ? $"Бросок гарпуна до {t.ProjectileRange:0} (LVL {t.EffectiveCombatLevel(u)}): {t.ThrowDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ThrowDamageMultiplier)}, " +
              $"+{t.TremorStacks} Тремора, Tremor Burst и застревание в цели на {t.ImpaleDuration:0.#} с. " +
              $"Повторное нажатие в радиусе {t.ReturnMaxRange:0} вырывает гарпун (Tremor Burst в цели) и наносит {t.ReturnDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ReturnDamageMultiplier)} всем на линии."
            : null;

        static readonly AbilityVisual VespaTReturn = new AbilityVisual
        {
            Icon = "Hud/vespa_t2",
            Title = "Harpoon Return",
            Shake = 7.0f,
            ShakeSeconds = 0.24f,
            ExecuteSound = "Vespa/vespa_r_recall",
            Describe = a => DescribeVespaTReturn(a, null),
            DescribeWithUnit = DescribeVespaTReturn,
        };
        static string DescribeVespaTReturn(Ability a, Unit u) => a is Core.VespaTReturn tr && tr.Primary is Core.VespaT t
            ? $"Вырывает гарпун из цели в радиусе {t.ReturnMaxRange:0}, вызывая на ней Tremor Burst и нанося {t.ReturnDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ReturnDamageMultiplier)} всем врагам на обратном пути."
            : null;

        static readonly AbilityVisual VespaCombo = new AbilityVisual
        {
            Icon = "Hud/vespa_yellow_harpoon",
            Title = "Rend Space",
            Describe = a => DescribeVespaCombo(a, null),
            DescribeWithUnit = DescribeVespaCombo,
        };
        static string DescribeVespaCombo(Ability a, Unit u)
        {
            if (a is not Core.VespaCombo c) return null;
            float totalMult = c.ThrowDamageMultiplier + c.SlashCount * c.SlashDamageMultiplier + c.FinisherDamageMultiplier;
            return $"Комбо (требует реликвию Distortion detective в раундах). После задержки {c.CastTime:0.##} с (слышно всем, просвечивает Веспу на карте) " +
                   $"бросает гарпун до {c.ProjectileRange:0} (LVL {c.EffectiveCombatLevel(u)}). " +
                   $"При попадании гарпун пролетает за спину цели ({c.ThrowDamageMultiplier:0.##} × ЛОВ), Веспа на огромной скорости перехватывает его за спиной, " +
                   $"удерживает цель и {c.SlashCount} раза прорубается сквозь неё ({c.SlashDamageMultiplier:0.##} × ЛОВ за удар), " +
                   $"завершая ударом Rend Space ({c.FinisherDamageMultiplier:0.##} × ЛОВ + Tremor Burst, всего {totalMult:0.##} × ЛОВ{Dmg(u, totalMult)}).";
        }

        static Texture2D vespaTremorIcon;
        static bool vespaTremorLoaded;
        internal static Texture2D VespaTremorIcon
        {
            get
            {
                if (!vespaTremorLoaded)
                {
                    vespaTremorLoaded = true;
                    vespaTremorIcon = Resources.Load<Texture2D>("Hud/vespa_tremor");
                }
                return vespaTremorIcon;
            }
        }

        static Texture2D vespaTremorHemorrhageIcon;
        static bool vespaTremorHemorrhageLoaded;
        internal static Texture2D VespaTremorHemorrhageIcon
        {
            get
            {
                if (!vespaTremorHemorrhageLoaded)
                {
                    vespaTremorHemorrhageLoaded = true;
                    vespaTremorHemorrhageIcon = Resources.Load<Texture2D>("Hud/vespa_tremor_hemorrhage");
                }
                return vespaTremorHemorrhageIcon;
            }
        }

        internal static Texture2D VespaTremorIconFor(TremorModifier tremor) =>
            tremor?.Caster != null && tremor.Caster.HasItem(ItemId.VespaRelic) && VespaTremorHemorrhageIcon != null
                ? VespaTremorHemorrhageIcon
                : VespaTremorIcon;

        static Texture2D vespaYellowHarpoonIcon;
        static bool vespaYellowHarpoonLoaded;
        internal static Texture2D VespaYellowHarpoonIcon
        {
            get
            {
                if (!vespaYellowHarpoonLoaded)
                {
                    vespaYellowHarpoonLoaded = true;
                    vespaYellowHarpoonIcon = Resources.Load<Texture2D>("Hud/vespa_yellow_harpoon");
                }
                return vespaYellowHarpoonIcon;
            }
        }

        static Texture2D vespaLightningFastIcon;
        static bool vespaLightningFastLoaded;
        internal static Texture2D VespaLightningFastIcon
        {
            get
            {
                if (!vespaLightningFastLoaded)
                {
                    vespaLightningFastLoaded = true;
                    vespaLightningFastIcon = Resources.Load<Texture2D>("Hud/vespa_lightning_fast");
                }
                return vespaLightningFastIcon;
            }
        }

        static Texture2D vespaMangIcon;
        static bool vespaMangLoaded;
        internal static Texture2D VespaMangIcon
        {
            get
            {
                if (!vespaMangLoaded)
                {
                    vespaMangLoaded = true;
                    vespaMangIcon = Resources.Load<Texture2D>("Hud/vespa_mang");
                }
                return vespaMangIcon;
            }
        }

        static Texture2D vespaShinIcon;
        static bool vespaShinLoaded;
        internal static Texture2D VespaShinIcon
        {
            get
            {
                if (!vespaShinLoaded)
                {
                    vespaShinLoaded = true;
                    vespaShinIcon = Resources.Load<Texture2D>("Hud/vespa_shin");
                }
                return vespaShinIcon;
            }
        }

        static Texture2D vespaBleedIcon;
        static bool vespaBleedLoaded;
        internal static Texture2D VespaBleedIcon
        {
            get
            {
                if (!vespaBleedLoaded)
                {
                    vespaBleedLoaded = true;
                    vespaBleedIcon = Resources.Load<Texture2D>("Hud/vespa_bleed");
                }
                return vespaBleedIcon;
            }
        }
    }
}
