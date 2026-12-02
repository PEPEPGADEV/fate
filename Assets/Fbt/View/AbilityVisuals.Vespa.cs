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
        internal const string VespaHexShieldMdx = "war3mapimported/vespa_hex_shield.mdx";
        internal const string VespaHwandoSlashWaveMdx = "war3mapimported/vespa_hwando_slash_wave.mdx";
        internal const string VespaHwandoDSpinMdx = "war3mapimported/vespa_hwando_d_spin_yellow.mdx";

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
            ? (VespaTalents.HasGungnirMastery(u)
                ? $"Рывок до {q.DashDistance:0} (не проходит сквозь стены), LVL {q.EffectiveCombatLevel(u)}, " +
                  $"урон {q.DamageMultiplier:0.##} × ЛОВ{Dmg(u, q.DamageMultiplier)} всем врагам на линии и +{q.TremorStacks} стак Тремора. " +
                  "Gungnir mastery: без рекаста Q2; оставляет копьё в первой задетой цели (доступны рывок через D и возврат через R2)."
                : $"Рывок до {q.DashDistance:0} (не проходит сквозь стены), LVL {q.EffectiveCombatLevel(u)}, " +
                  $"урон {q.DamageMultiplier:0.##} × ЛОВ{Dmg(u, q.DamageMultiplier)} всем врагам на линии и +{q.TremorStacks} стак Тремора. " +
                  $"Открывает Double Chaincleave на {q.RecastWindow:0.#} с.")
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
            int maxCharges = w.EffectiveMaxCharges(u);
            string baseText = VespaTalents.HasHwando(u)
                ? $"Hwando: тратит все текущие заряды, совершает рывок до {w.DashDistance:0} за {w.DashDuration:0.##} с под щитом LVL {defLvl}, " +
                  $"после чего разрубает ближайшего врага в радиусе {w.StrikeSearchRadius:0} мечом по разу за каждый потраченный заряд (LVL {w.EffectiveCombatLevel(u)}): " +
                  $"{w.DamageMultiplier:0.##} × ЛОВ{Dmg(u, w.DamageMultiplier)}, +{w.TremorStacks} Тремора и стан {w.HwandoSlashStun:0.##} с за удар (преследует до {w.HwandoFollowMaxDistance:0}). " +
                  $"До {maxCharges} зарядов, восстановление {w.ChargeRestoreTime:0.#} с."
                : $"Рывок до {w.DashDistance:0} за {w.DashDuration:0.##} с под щитом LVL {defLvl}. " +
                  $"Затем через {w.StrikeDelay:0.##} с бьёт ближайшего врага в радиусе {w.StrikeSearchRadius:0} (LVL {w.EffectiveCombatLevel(u)}) " +
                  $"на {w.DamageMultiplier:0.##} × ЛОВ{Dmg(u, w.DamageMultiplier)} и накладывает +{w.TremorStacks} Тремора. " +
                  $"До {maxCharges} зарядов, восстановление заряда {w.ChargeRestoreTime:0.#} с.";
            if (u != null && w.Charges < maxCharges)
                baseText += $" Сейчас зарядов: {w.Charges}/{maxCharges} (след. через {w.ChargeRestoreRemaining:0.0} с).";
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
            ProjectileEffect = VespaHwandoSlashWaveMdx,
            ProjectileHeight = 90f,
            ProjectileScale = 2.0f,
            ProjectileStopOnDestroy = true,
            Describe = a => DescribeVespaE(a, null),
            DescribeWithUnit = DescribeVespaE,
        };
        internal static readonly AbilityVisual VespaEHwando = VespaE.With(v =>
        {
            // Grounded coil -> explosive horizontal cleave is driven procedurally in UnitViews.VespaHwandoPose.cs
            // (avoids the 3.5m vertical jump in lancer2_slash_attack).
            v.Clip = null;
            v.CastFreezeAt = -1f;
            v.CastFreezeDuration = 0f;
            v.Tail = 0f;
            v.TailRate = -1f;
            v.Shake = 6.0f;
            v.ShakeSeconds = 0.20f;
        });
        static string DescribeVespaE(Ability a, Unit u) => a is Core.VespaE e
            ? (VespaTalents.HasHwando(u)
                ? $"Hwando: мощный медленный удар ({e.HwandoCastTime:0.##} с каст, КД {e.HwandoCooldown:0.#} с, не сбрасывается от Q/W/R, LVL {e.EffectiveCombatLevel(u)}): " +
                  $"рубит мечом перед собой ({e.DamageMultiplier:0.##} × ЛОВ{Dmg(u, e.DamageMultiplier)}, +{e.TremorStacks} Тремор, стан {e.HwandoMeleeStun:0.##} с и отталкивание на {e.HwandoMeleeKnockback:0}) и отдельно посылает вперёд широкую волну разреза на {e.HwandoWaveRange:0} " +
                  $"({e.HwandoDamageMultiplier:0.##} × ЛОВ{Dmg(u, e.HwandoDamageMultiplier)}, +{e.HwandoTremorStacks} Тремора — врага вблизи заденут оба удара). " +
                  $"Сразу открывает рекаст Yellow Apic Stinger (E2) на {e.HarpoonStackDuration:0.#} с."
                : $"Широкий рубящий удар в дуге {e.HitAngle:0}° радиусом {e.HitRadius:0} (LVL {e.EffectiveCombatLevel(u)}): " +
                  $"{e.DamageMultiplier:0.##} × ЛОВ{Dmg(u, e.DamageMultiplier)} и +{e.TremorStacks} Тремора. " +
                  $"Перезарядка сбрасывается после применения Q, W или R. Даёт стак The Yellow Harpoon на {e.HarpoonStackDuration:0.#} с; " +
                  $"при {e.HarpoonMaxStacks} стаках заменяется на Yellow Apic Stinger.")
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
        static string DescribeVespaEStinger(Ability a, Unit u)
        {
            if (a is not Core.VespaEStinger e2) return null;
            string text = $"Зарядка {e2.CastTime:0.##} с со щитом LVL {e2.EffectiveDefenseLevel(u)}, затем сбрасывает стаки The Yellow Harpoon и совершает сквозной рывок на {e2.DashDistance:0} (LVL {e2.EffectiveCombatLevel(u)}): " +
                          $"{e2.DamageMultiplier:0.##} × ЛОВ{Dmg(u, e2.DamageMultiplier)}, +{e2.TremorStacks} Тремора и мгновенный Tremor Burst.";
            if (VespaTalents.HasGungnirMastery(u))
                text += " Gungnir mastery: оставляет копьё в первой задетой цели (доступны рывок через D и возврат через R2).";
            if (VespaTalents.HasHwando(u))
                text += " Hwando: игнорирует обычные оглушения во время каста и рывка (остаток стана сработает после рывка; нельзя нажать в стане).";
            return text;
        }

        static readonly AbilityVisual VespaD = new AbilityVisual
        {
            Icon = "Hud/vespa_d",
            Title = "The Yellow Harpoon",
            Describe = a => DescribeVespaD(a, null),
            DescribeWithUnit = DescribeVespaD,
        };
        static readonly AbilityVisual VespaHwandoD = new AbilityVisual
        {
            Icon = "Hud/vespa_d",
            Title = "Whirling Deflect",
            Clip = null,
            Shake = 4.8f,
            ShakeSeconds = 0.15f,
            Describe = a => DescribeVespaHwandoD(a, null),
            DescribeWithUnit = DescribeVespaHwandoD,
        };
        static string DescribeVespaHwandoD(Ability a, Unit u)
        {
            if (a is not Core.VespaHwandoD hd) return null;
            int defLvl = hd.EffectiveDefenseLevel(u);
            string active = $"Активно (Hwando): после короткой подготовки ({hd.CastTime:0.##} с) Веспа прокручивается на месте ({hd.SpinDuration:0.##} с) " +
                            $"с круговой защитой LVL {defLvl}, отбивает все вражеские снаряды в радиусе {hd.Radius:0}, " +
                            $"расталкивает всех врагов вокруг себя на {hd.KnockbackDistance:0} и оглушает всех задетых на {hd.StunDuration:0.##} с.";
            string passive = hd.Primary != null ? DescribeVespaD(hd.Primary, u) : null;
            return string.IsNullOrEmpty(passive) ? active : $"{active}\n\n{passive}";
        }
        static string DescribeVespaD(Ability a, Unit u)
        {
            if (a is not Core.VespaD d) return null;
            float shinDr = d.ShinDamageReductionPercent + (VespaTalents.HasShinMastery(u) ? d.ShinMasteryDrBonus : 0f);
            float shinMs = d.ShinMoveSpeedBonus + (VespaTalents.HasShinMastery(u) ? d.ShinMasteryMsBonus : 0f);
            bool hwando = VespaTalents.HasHwando(u);
            string mangText = VespaTalents.HasMangMastery(u)
                ? $"Манг (望): каждый стак даёт +1 LVL к атакам способностей Веспы (кольца света на активном оружии; не усиливает щиты). Mang mastery: +{d.MangMasteryFirstAgi:0} ловкости за 1-й Манг и +{d.MangMasterySecondAgi:0} ловкости за 2-й Манг. "
                : "Манг (望): каждый стак даёт +1 LVL к атакам способностей Веспы (кольца света на активном оружии; не усиливает щиты). ";
            string text = $"Пассивно — Тремор: навыки Веспы накладывают Тремор на {d.TremorDuration:0.#} с (до {d.MaxTremorStacks} стаков, обновляется); " +
              $"Tremor Burst поглощает стаки и оглушает цель на {d.StunPerStack:0.##} с за стак.\n" +
              $"Shin (心): полоса до {d.ShinMax:0} заполняется 1:1 от всего нанесённого и полученного урона. " +
              $"При заполнении активируется Shin: +{shinDr:0}% к защите, +{shinMs:0} к скорости бега, 1 стак Манг" +
              (hwando ? $", +{d.ShinShieldLevelBonus} LVL к щитам, {d.HwandoShinLifestealPercent:0}% лечение от урона, снятие обычного стана" : "") +
              (VespaTalents.HasProtectionOfHeart(u) ? $", барьер на {d.ShinBarrierMaxHpPercent:0}% макс. ХП" : "") +
              $". Пока Shin активен, полоса не заполняется и тратится на {d.ShinHitDrain:0} за каждое попадание по врагу и 1:1 от полученного урона.\n" +
              mangText +
              $"Полностью потратив полосу Shin, Веспа теряет Shin и получает 2-й стак Манг; без боя в течение {d.DualMangOutOfCombatTime:0.#} с 2-й Манг спадает, полоса Shin мгновенно заполняется до {d.ShinMax:0} и снова активируется эффект Shin.";
            if (hwando)
                text += $"\nHwando: 1 раз за раунд при получении смертельного урона остаётся с 1 ХП и получает неуязвимость на {d.HwandoDeathSaveDuration:0.#} с.";
            bool hasBeesting = VespaTalents.HasBeesting(u);
            bool hasWaspsting = VespaTalents.HasWaspsting(u);
            if (hasBeesting && hasWaspsting)
                text += $"\nAmplitude Entanglement (Beesting + Waspsting): совмещает Tremor - Hemorrhage и Tremor - Reverb — накладывает Кровотечение на {d.BleedDuration:0.#} с (до {d.BleedMaxStacks} стаков; каст врага наносит {d.BleedAgiMultiplier:0.##} × ЛОВ × стаки и снимает {d.BleedStackDecay} стака), увеличивает получаемый целью урон на {d.WaspstingDamageAmpPerStack:0.#}% за стак, а при Tremor Burst добавляет Кровотечение (половина стаков) и снижает все атрибуты на {d.WaspstingStatReductionPerStack:0.#} за стак на {d.WaspstingStatDebuffDuration:0.#} с.";
            else if (hasBeesting)
                text += $"\nBeesting — Tremor - Hemorrhage: вместе с Тремором накладывает Кровотечение на {d.BleedDuration:0.#} с (до {d.BleedMaxStacks} стаков): каждый нажатый целью навык наносит {d.BleedAgiMultiplier:0.##} × ЛОВ × стаки маг. урона и снимает {d.BleedStackDecay} стака. Tremor Burst дополнительно накладывает Кровотечение, равное половине взорванного Тремора.";
            else if (hasWaspsting)
                text += $"\nWaspsting — Tremor - Reverb: увеличивает получаемый целью урон на {d.WaspstingDamageAmpPerStack:0.#}% за стак, а при Tremor Burst снижает все атрибуты цели на {d.WaspstingStatReductionPerStack:0.#} за стак на {d.WaspstingStatDebuffDuration:0.#} с (складывается независимо).";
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
        static readonly AbilityVisual VespaFMaximizeSpeed = VespaF.With(v => v.Icon = "Hud/vespa_f_maximize");
        internal static Texture2D VespaFMaximizeIcon => VespaFMaximizeSpeed.IconTexture;
        static string DescribeVespaF(Ability a, Unit u)
        {
            if (a is not Core.VespaF f) return null;
            string text = $"Зарядка {f.CastTime:0.#} с, затем на {f.BuffDuration:0.#} с фиксирует скорость бега на {f.FixedMoveSpeed:0} (не снижается ничем, не диспелится). " +
              $"За каждые {f.DistancePerStack:0} пройденной дистанции даёт +1 стак Lightning Fast (до {f.MaxStacks}). " +
              $"При сближении с врагом в радиусе {f.TriggerRadius:0} с {f.MinTriggerStacks}+ стаками тратит все стаки и совершает по одному сквозному проходу (LVL {f.EffectiveCombatLevel(u)}) за каждый стак: " +
              $"{f.DamageMultiplier:0.##} × ЛОВ{Dmg(u, f.DamageMultiplier)} и +{f.TremorStacks} Тремора всем на узкой линии. " +
              $"Если выполнены все {f.MaxStacks} ударов — в конце наносит ещё {f.FinisherDamageMultiplier:0.##} × ЛОВ{Dmg(u, f.FinisherDamageMultiplier)} и вызывает Tremor Burst.";
            if (VespaTalents.HasMaximizeSpeed(u))
                text += $" Maximize speed: позволяет свободно пробегать сквозь стены, здания и возвышенности; каждое успешное попадание навыком с уроном сокращает КД на {VespaTalents.MaximizeSpeedCooldownReduction:0.#} с (1 раз за навык).";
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
        static string DescribeVespaT(Ability a, Unit u)
        {
            if (a is not Core.VespaT t) return null;
            int tremor = t.TremorStacks + (VespaTalents.HasHarpoonOfReverberation(u) ? VespaTalents.HarpoonReverbBonusTremor : 0);
            string text;
            if (VespaTalents.HasGungnirMastery(u))
            {
                text = $"Gungnir mastery: бросок гарпуна на {t.ProjectileRange:0} (LVL {t.EffectiveCombatLevel(u)}): {t.ThrowDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ThrowDamageMultiplier)}, " +
                       $"+{tremor} Тремора и Tremor Burst. По земле — пробивает всех и втыкается в землю на {t.ImpaleDuration:0.#} с; по юниту — летит в цель и застревает в ней. " +
                       $"КД {t.GungnirCooldown:0.#} с (−{t.GungnirHitCooldownReduction:0.#} с за каждую задетую цель броском и возвратом, минимум {t.GungnirMinCooldown:0.#} с). " +
                       $"В радиусе {t.ReturnMaxRange:0} доступны: R2 — возврат копья ({t.ReturnDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ReturnDamageMultiplier)}, +{tremor} Тремора и Tremor Burst всем на пути) " +
                       $"или D — быстрый рывок к копью (включая летящее!) с теми же эффектами.";
            }
            else
            {
                text = $"Бросок гарпуна до {t.ProjectileRange:0} (LVL {t.EffectiveCombatLevel(u)}): {t.ThrowDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ThrowDamageMultiplier)}, " +
                       $"+{tremor} Тремора, Tremor Burst и застревание в цели на {t.ImpaleDuration:0.#} с. " +
                       $"Повторное нажатие в радиусе {t.ReturnMaxRange:0} вырывает гарпун (+{tremor} Тремора и Tremor Burst в цели) и наносит {t.ReturnDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ReturnDamageMultiplier)} всем на линии.";
            }
            if (VespaTalents.HasRelic(u))
                text += $" Relic: возврат R2" + (VespaTalents.HasGungnirMastery(u) ? " и рывок D наносят" : " наносит") + $" доп. {VespaTalents.RelicAgiPerTremor:0.##} × ЛОВ за каждый взорванный стак Тремора.";
            if (VespaTalents.HasPerfectAttunement(u))
                text += " Perfect attunement: воткнутый во врага гарпун даёт обзор на цель (сквозь невидимость).";
            if (VespaTalents.HasInstinct(u))
                text += $" Instinct: на время каста ({t.CastTime:0.##} с) даёт круговой щит LVL {t.EffectiveCastDefenseLevel(u)}.";
            return text;
        }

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
        static string DescribeVespaTReturn(Ability a, Unit u)
        {
            if (a is not Core.VespaTReturn tr || tr.Primary is not Core.VespaT t) return null;
            int tremor = t.TremorStacks + (VespaTalents.HasHarpoonOfReverberation(u) ? VespaTalents.HarpoonReverbBonusTremor : 0);
            string text = VespaTalents.HasGungnirMastery(u)
                ? $"Возвращает гарпун в руку в радиусе {t.ReturnMaxRange:0}, пробивая всех врагов на обратном пути: {t.ReturnDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ReturnDamageMultiplier)}, +{tremor} Тремора, Tremor Burst и −{t.GungnirHitCooldownReduction:0.#} с КД R за каждую цель (мин. {t.GungnirMinCooldown:0.#} с)."
                : $"Вырывает гарпун из цели в радиусе {t.ReturnMaxRange:0}, накладывая +{tremor} Тремора, вызывая Tremor Burst и нанося {t.ReturnDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ReturnDamageMultiplier)} всем врагам на обратном пути.";
            if (VespaTalents.HasRelic(u))
                text += $" Relic: +{VespaTalents.RelicAgiPerTremor:0.##} × ЛОВ урона за каждый взорванный стак Тремора.";
            return text;
        }

        static readonly AbilityVisual VespaTDash = new AbilityVisual
        {
            Icon = "Hud/vespa_e2",
            Title = "Gungnir Rush",
            DashClip = "lancer2_gae_bolg_cast",
            DashMinStartTime = 0.75f,
            DashRate = 4.5f,
            RecoveryLock = 0.10f,
            RecoveryRate = 1.2f,
            Shake = 6.0f,
            ShakeSeconds = 0.22f,
            DashSound = "Vespa/vespa_e2_dash",
            Describe = a => DescribeVespaTDash(a, null),
            DescribeWithUnit = DescribeVespaTDash,
        };
        static string DescribeVespaTDash(Ability a, Unit u)
        {
            if (a is not Core.VespaTDash td || td.Primary is not Core.VespaT t) return null;
            int tremor = t.TremorStacks + (VespaTalents.HasHarpoonOfReverberation(u) ? VespaTalents.HarpoonReverbBonusTremor : 0);
            string text = $"Gungnir mastery: мгновенный рывок к летящему или воткнутому гарпуну в радиусе {t.ReturnMaxRange:0} (LVL {td.EffectiveCombatLevel(u)}, сквозь террейн), " +
                          $"прорезающий всех врагов на пути: {t.ReturnDamageMultiplier:0.##} × ЛОВ{Dmg(u, t.ReturnDamageMultiplier)}, +{tremor} Тремора, Tremor Burst и −{t.GungnirHitCooldownReduction:0.#} с КД R за каждую цель (мин. {t.GungnirMinCooldown:0.#} с).";
            if (VespaTalents.HasRelic(u))
                text += $" Relic: +{VespaTalents.RelicAgiPerTremor:0.##} × ЛОВ урона за каждый взорванный стак Тремора.";
            return text;
        }

        static readonly AbilityVisual VespaGuard = new AbilityVisual
        {
            Icon = "Hud/vespa_guard",
            Title = "Cautious Movement",
            ExecuteSound = "Vespa/vespa_r_recall",
            Describe = a => DescribeVespaGuard(a, null),
            DescribeWithUnit = DescribeVespaGuard,
        };
        static string DescribeVespaGuard(Ability a, Unit u)
        {
            if (a is not Core.VespaGuard g) return null;
            int defLvl = g.EffectiveDefenseLevel(u);
            return $"Мгновенно встаёт в защитную стойку до {g.StanceDuration:0.#} с со щитом LVL {defLvl} в секторе {g.DefenseAngle:0}° перед собой " +
                   $"(усиливается через Shin): отражает снаряды и блокирует атаки. " +
                   $"Заблокированный урон от атак и снарядов пополняет счётчик Shin (не расходуя активный Shin). " +
                   $"Повторное нажатие T отменяет стойку и отпрыгивает назад на {g.BackstepDistance:0} (перепрыгивая террейн); при пробитии или оглушении отскок не срабатывает.";
        }

        static readonly AbilityVisual VespaGuardRecast = new AbilityVisual
        {
            Icon = "Hud/vespa_guard",
            Title = "Cautious Movement — Отскок",
            DashClip = "lancer2_micro_jump_back",
            DashRate = 1.45f,
            ExecuteSound = "Vespa/vespa_w_dash",
            Describe = a => DescribeVespaGuardRecast(a, null),
            DescribeWithUnit = DescribeVespaGuardRecast,
        };
        static string DescribeVespaGuardRecast(Ability a, Unit u) => a is Core.VespaGuardRecast r && r.Primary is Core.VespaGuard g
            ? $"Отменяет защитную стойку Cautious Movement и мгновенно отпрыгивает назад на {g.BackstepDistance:0}, перепрыгивая террейн."
            : null;

        static readonly AbilityVisual VespaCombo = new AbilityVisual
        {
            Icon = "Hud/vespa_g",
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

        static Texture2D vespaTremorReverbIcon;
        static bool vespaTremorReverbLoaded;
        internal static Texture2D VespaTremorReverbIcon
        {
            get
            {
                if (!vespaTremorReverbLoaded)
                {
                    vespaTremorReverbLoaded = true;
                    vespaTremorReverbIcon = Resources.Load<Texture2D>("Hud/vespa_tremor_reverb");
                }
                return vespaTremorReverbIcon;
            }
        }

        static Texture2D vespaTremorEntangledIcon;
        static bool vespaTremorEntangledLoaded;
        internal static Texture2D VespaTremorEntangledIcon
        {
            get
            {
                if (!vespaTremorEntangledLoaded)
                {
                    vespaTremorEntangledLoaded = true;
                    vespaTremorEntangledIcon = Resources.Load<Texture2D>("Hud/vespa_tremor_entangled");
                }
                return vespaTremorEntangledIcon;
            }
        }

        internal static Texture2D VespaTremorIconFor(TremorModifier tremor)
        {
            if (tremor?.Caster != null)
            {
                bool beesting = VespaTalents.HasBeesting(tremor.Caster);
                bool waspsting = VespaTalents.HasWaspsting(tremor.Caster);
                if (beesting && waspsting && VespaTremorEntangledIcon != null)
                    return VespaTremorEntangledIcon;
                if (waspsting && VespaTremorReverbIcon != null)
                    return VespaTremorReverbIcon;
                if (beesting && VespaTremorHemorrhageIcon != null)
                    return VespaTremorHemorrhageIcon;
            }
            return VespaTremorIcon;
        }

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
