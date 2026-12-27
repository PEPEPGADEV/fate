using Fbt.Core;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal const string LiShuwenQDashEffect = "war3mapimported/li_shuwen_q_dash.mdx";
        internal const string LiShuwenEDashDustEffect = "war3mapimported/dustwindfaster3.mdx";
        internal const string LiShuwenEDashBurstEffect = "war3mapimported/cf2.mdx";
        internal const string LiShuwenEHitNituEffect = "war3mapimported/nitu.mdx";
        internal const string LiShuwenEHitStompEffect = "war3mapimported/warstompcaster.mdx";
        internal const string LiShuwenEHitEnemyEffect = "war3mapimported/qqqqq.mdx";
        internal const string LiShuwenEWallRingEffect = "war3mapimported/white-qiquan.mdx";
        internal const string LiShuwenEWallStompEffect = "war3mapimported/fuzzystomp.mdx";
        internal const string LiShuwenEKnockbackTrailEffect = "abilities/weapons/ancientprotectormissile/ancientprotectormissile.mdx";
        internal const string LiShuwenFTornadoEffect = "war3mapimported/zk_ms_lj_h.mdx";
        internal const string LiShuwenFEmoteEffect = "war3mapimported/bq-2.mdx";
        internal const string LiShuwenComboGatherEffect = "war3mapimported/li_shuwen_combo_gather.mdx";
        internal const string LiShuwenComboTakeoffEffect = "war3mapimported/li_shuwen_combo_takeoff.mdx";
        internal const string LiShuwenComboDragonAuraEffect = "war3mapimported/li_shuwen_combo_dragon_aura.mdx";
        internal const string LiShuwenComboDragonDashEffect = "war3mapimported/li_shuwen_combo_dragon_dash.mdx";
        internal const string LiShuwenMeditationAuraEffect = "war3mapimported/li_shuwen_yin_yang_aura.mdx";
        internal const string LiShuwenTCrimsonChargeEffect = "particles/custom/li_shuwen/li_shuwen_t_crimson_charge.vpcf";
        internal const string LiShuwenTCrimsonArcsEffect = "war3mapimported/tx_white1.mdx";
        internal const string LiShuwenTJabRingsEffect = "war3mapimported/li_shuwen_t_jab_rings.mdx";
        internal const string LiShuwenTJabFlashEffect = "particles/custom/li_shuwen/li_shuwen_t_jab_flash.vpcf";
        internal const string LiShuwenTConeBurstEffect = "particles/custom/li_shuwen/li_shuwen_t_cone_burst.vpcf";
        internal const string LiShuwenTBlastConeEffect = "war3mapimported/li_shuwen_t_blast.mdx";
        internal const string LiShuwenTBlastWaveEffect = "war3mapimported/chongfeng2.mdx";
        internal const string LiShuwenGFlamePlumeEffect = "war3mapimported/vespa_f_start_dash_yellow.mdx";
        internal const string LiShuwenGImpactBurstEffect = "war3mapimported/vespa_tremor_burst_yellow.mdx";
        internal const string LiShuwenGStompCracksEffect = "particles/custom/vespa/units/heroes/hero_elder_titan/elder_titan_echo_stomp_cracks.vpcf";
        internal const string LiShuwenGStompCraterMdx = "war3mapimported/chushou_by_wood_effect_earth_sandycrack_2.mdx";
        internal const string LiShuwenGStompRockCrackMdx = "war3mapimported/fbt-dilie2.mdx";
        internal const string LiShuwenGStompFlareEffect = "particles/valve/techies/techies_land_mine_ground_flare.vpcf";
        internal const string LiShuwenGFireStreaksEffect = "particles/valve/techies/techies_land_mine_explode_streak.vpcf";

        internal const string LiShuwenComboThrustEffect = "war3mapimported/li_shuwen_combo_thrust.mdx";

        static float StrDmg(Unit u, float mult) => u != null ? u.Strength * mult : 0f;
        static float AgiDmg(Unit u, float mult) => u != null ? u.Agility * mult : 0f;

        // Charge uses ktp (0.00..2.40s coiled Bajiquan stance at Rate 1.20 over 2.0s max charge);
        // dash keeps wuerda thrust (8.10..9.03s via DashMinStartTime = 8.10f, DashRate = 3.00f).
        static readonly AbilityVisual LiShuwenQ = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_q",
            Title = "Без второго удара",
            Clip = "ktp",
            Rate = 1.20f,
            DashClip = "wuerda",
            DashContinuesClip = false,
            DashMinStartTime = 8.10f,
            DashRate = 3.00f,
            RecoveryLock = 0.25f,
            RecoveryRate = 0.45f,
            PlayOutRate = 1.0f,
            DashSound = "LiShuwen/K-UW-DHB",
            Shake = 5.5f,
            ShakeSeconds = 0.14f,
            FinishShake = 7.0f,
            FinishShakeSeconds = 0.18f,
            Describe = a => DescribeLiShuwenQ(a, null),
            DescribeWithUnit = DescribeLiShuwenQ,
        };

        static string DescribeLiShuwenQ(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenQ q)) return null;
            bool ghost = u != null && LiShuwenTalents.HasGhostLunge(u);
            bool harmony = u != null && LiShuwenTalents.HasGrandmasterFlow(u);
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);
            float wallDmg = q.EffectiveWallDamageMultiplier(u);
            float wallStun = q.EffectiveWallStunDuration(u);
            float recastWin = q.EffectiveRecastWindow(u);

            string summary =
                $"Заряжаемая стойка с доведением направления (повторное Q запускает рывок раньше). " +
                $"Во время зарядки усиливает обзор вперёд сквозь препятствия, сужая обзор вокруг" +
                (destruction ? " (враги не видят область обзора)." : ".");

            var desc = DescriptionBlocks.Create()
                .Summary(summary)
                .Stat("Урон", DescriptionBlocks.DamageRange(
                    StrDmg(u, q.MinDamageMultiplier),
                    StrDmg(u, q.MaxDamageMultiplier),
                    $"{DescriptionBlocks.Num(q.MinDamageMultiplier, "0.##")}–{DescriptionBlocks.Num(q.MaxDamageMultiplier, "0.##")} × СИЛ",
                    destruction))
                .Stat("Дальность рывка", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.MinDashDistance, "0")}–{DescriptionBlocks.Num(q.MaxDashDistance, "0")}")} {DescriptionBlocks.Muted(ghost ? "· сквозь препятствия" : "· до стены")}")
                .Stat("Контроль", ghost
                    ? $"оглушение {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(q.MinStunDuration, "0.##")}–{DescriptionBlocks.Sec(q.MaxStunDuration)}")} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.MinKnockbackDistance, "0")}–{DescriptionBlocks.Num(q.MaxKnockbackDistance, "0")}")}"
                    : $"отбрасывание {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.MinKnockbackDistance, "0")}–{DescriptionBlocks.Num(q.MaxKnockbackDistance, "0")}")} {DescriptionBlocks.Muted("(без оглушения)")}")
                .Stat("Удар о стену", $"{DescriptionBlocks.Damage(StrDmg(u, wallDmg), $"{DescriptionBlocks.Num(wallDmg, "0.##")} × СИЛ", destruction)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(wallStun))}");

            var q2 = q.Recast;
            string q2Dest = destruction ? "прямо за спину цели" : "за цель по направлению рывка";
            string q2Extra = ghost ? " Не снимается развеиванием и раскрывает цель." : "";
            int q2Lvl = q2 != null ? q2.EffectiveCombatLevel(u) : 0;
            string q2LvlText = q2Lvl > 0 ? $"LVL {q2Lvl}" : "без LVL";
            string q2Body = q2 != null
                ? $"Открывается на {DescriptionBlocks.Val(DescriptionBlocks.Sec(recastWin))} при попадании {DescriptionBlocks.Muted($"({q2LvlText})")}: " +
                  $"останавливает отбрасывание цели от Q, W или E, отскакивает назад на {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.BackdashDistance, "0"))}, " +
                  $"телепортируется {q2Dest} и наносит {DescriptionBlocks.Damage(StrDmg(u, q2.DamageMultiplier), $"{DescriptionBlocks.Num(q2.DamageMultiplier, "0.##")} × СИЛ", destruction)} " +
                  $"с оглушением {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q2.StunDuration))}.{q2Extra}"
                : $"Открывается на {DescriptionBlocks.Val(DescriptionBlocks.Sec(recastWin))} при попадании: останавливает отбрасывание цели, отскакивает назад, телепортируется {q2Dest} и наносит оглушающий удар.{q2Extra}";
            desc.Recast("РЕКАСТ Q2 · ШАГ К ЦЕЛИ", q2Body);

            if (ghost)
            {
                desc.Talent(
                    "yellow",
                    "ПРИЗРАЧНЫЙ ВЫПАД",
                    "Рывок проходит сквозь стены и здания и оглушает цель; метка Q2 не снимается развеиванием и раскрывает цель сквозь препятствия и невидимость.");
            }
            if (harmony)
            {
                desc.Talent(
                    "red",
                    "ПУТЬ ГАРМОНИИ",
                    "Во время зарядки и рывка защищён от способностей по площади (попадают только направленные в цель).");
            }
            return desc.ToString();
        }

        // zj clip (fbx frames 1450..1499, 30 fps, 1.633s): compact guarded crouch/backstep pose for K-BW-style backdash.
        static readonly AbilityVisual LiShuwenQRecast = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_q",
            Title = "Шаг к цели",
            DashClip = "zj",
            DashRate = 2.40f,
            DashFreezeAt = 0.08f,
            RecoveryLock = 0f,
            PlayOutRate = -1f,
            DashSound = "LiShuwen/K-UW-DHB",
            Describe = a => DescribeLiShuwenQRecast(a, null),
            DescribeWithUnit = DescribeLiShuwenQRecast,
        };

        static string DescribeLiShuwenQRecast(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenQRecast q2)) return null;
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);
            string dest = destruction
                ? "прямо за спину цели"
                : "за цель по направлению рывка Q (с противоположной стороны)";
            int effLvl = q2.EffectiveCombatLevel(u);
            return DescriptionBlocks.Create()
                .Summary($"Мгновенно останавливает отбрасывание цели от Q, W или E, выполняет отскок назад, затем телепортируется {dest} и наносит удар.")
                .Stat("Урон", DescriptionBlocks.Damage(StrDmg(u, q2.DamageMultiplier), $"{DescriptionBlocks.Num(q2.DamageMultiplier, "0.##")} × СИЛ", destruction))
                .Stat("Оглушение", DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q2.StunDuration)))
                .Stat("Отскок назад", effLvl == 0
                    ? $"{DescriptionBlocks.Val(DescriptionBlocks.Num(q2.BackdashDistance, "0"))} {DescriptionBlocks.Muted("· без LVL")}"
                    : DescriptionBlocks.Val(DescriptionBlocks.Num(q2.BackdashDistance, "0")))
                .ToString();
        }

        static readonly AbilityVisual LiShuwenD = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_d",
            Title = "Медитация",
            DashClip = "walk",
            DashRate = 2.60f,
            DashFreezeAt = -1f,
            RecoveryLock = 0f,
            PlayOutRate = -1f,
            Describe = a => DescribeLiShuwenD(a, null),
            DescribeWithUnit = DescribeLiShuwenD,
        };
        static readonly AbilityVisual LiShuwenDHarmony = LiShuwenD.With(v => v.Icon = "Hud/li_shuwen_d_harmony");
        static readonly AbilityVisual LiShuwenDDestruction = LiShuwenD.With(v => v.Icon = "Hud/li_shuwen_d_destruction");

        internal static UnityEngine.Texture2D LiShuwenRIcon => LiShuwenR.IconTexture;
        internal static UnityEngine.Texture2D LiShuwenShadowFIcon => LiShuwenShadowF.IconTexture;
        internal static UnityEngine.Texture2D LiShuwenTIcon => LiShuwenT.IconTexture;

        internal static UnityEngine.Texture2D LiShuwenShredIconFor(Unit caster, LiShuwenShredModifier shred)
        {
            if (LiShuwenTalents.HasLethalShadow(caster) || (shred != null && shred.TotalDamageAmpPercent > 0.01f))
                return LiShuwenDDestruction.IconTexture;
            if (LiShuwenTalents.HasGrandmasterFlow(caster))
                return LiShuwenDHarmony.IconTexture;
            return LiShuwenD.IconTexture;
        }

        static string DescribeLiShuwenD(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenD d)) return null;
            float statShred = d.EffectiveShredStatPerTick(u);
            float mrShredPct = d.EffectiveShredMagicResistPerTick(u) * 100f;
            float shredDur = d.EffectiveShredDuration(u);
            float resourceMult = u?.ResourceGainMultiplier ?? 1f;
            float harmGain = d.EffectiveHarmonyGainPerSecond(u) * resourceMult;
            float destGain = d.EffectiveDestructionGainPer100Damage(u) * resourceMult;
            string kbStat = $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.KnockbackDistancePerStack * 100f, "0.#")}%")} дальности и {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.KnockbackSpeedPerStack * 100f, "0.#")}%")} скорости за каждый стак ослабления на цели";

            string harmonyCard =
                $"Копится в медитации ({DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(harmGain, "0.##")}/с")}), " +
                $"снижается на −{DescriptionBlocks.Num(d.HarmonyLossPer100Damage, "0.##")} за 100 нанесённого урона способностями и на −{DescriptionBlocks.Num(d.HarmonyLossPer100DamageTaken, "0.##")} за 100 полученного урона. " +
                $"Даёт до {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.HarmonyMax * d.HarmonyMagicResistPerPoint * 100f, "0.#")}%")} маг. защиты и " +
                $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.HarmonyHealPercentPerPoint, "0.#")}%")} к эффективности лечения за очко.";

            string destructionBaseCard =
                $"Копится от урона способностей ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(destGain, "0.##")}")} за 100 урона), " +
                $"снижается на −{DescriptionBlocks.Num(d.DestructionLossPerSecondMeditation, "0.##")}/с в медитации и на −{DescriptionBlocks.Num(d.DestructionLossPer100DamageTaken, "0.##")} за 100 полученного урона. " +
                $"Даёт до {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.DestructionMax * d.DestructionStatsPerPoint, "0.#")}")} ко всем атрибутам, " +
                $"до {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.DestructionMax * d.DestructionMoveSpeedPerPoint, "0")}")} скорости передвижения и " +
                $"+{DescriptionBlocks.Num(d.DestructionIncomingDamagePercentPerPoint, "0.#")}% входящего урона за очко (до +{DescriptionBlocks.Num(d.DestructionMax * d.DestructionIncomingDamagePercentPerPoint, "0")}%).";

            if (u != null && LiShuwenTalents.HasLethalShadow(u))
            {
                float hpPctPerStack = d.Red1ShredStacksPerMaxHpPercent > 1e-4f ? 1f / d.Red1ShredStacksPerMaxHpPercent : 1f;
                return DescriptionBlocks.Create()
                    .Summary("Шкала Гармонии убрана, маг. защита снижена до 0%. Вместо лечения в медитации открывается рывок с послеобразами по атаке-перемещению.")
                    .Stat("Рывок D", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(d.RedBlinkRange, "0"))} {DescriptionBlocks.Muted("· после попадания способностью (кроме G) или применения F")}")
                    .Stat("Способности", $"уровень {DescriptionBlocks.Val("LVL 1")} {DescriptionBlocks.Muted("(G — LVL 3)")} · {DescriptionBlocks.Accent("чистый урон")} · в спину {DescriptionBlocks.Accent("×2")} {DescriptionBlocks.Muted("(T и R ×1.5)")}")
                    .Stat("Ослабление", $"1 стак за {DescriptionBlocks.Val($"{DescriptionBlocks.Num(hpPctPerStack, "0.##")}%")} макс. HP {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(shredDur)}, до {d.Red1ShredMaxStacks})")}")
                    .Stat("Эффект стака", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(d.Red1ShredDamageAmpPerStack, "0.#")}%")} входящего урона · −{DescriptionBlocks.Num(d.Red1ShredMoveSpeedPercentPerTick, "0.#")}% бега и поворота {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Num(d.Red1ShredMaxMoveSpeedSlowPercent, "0")}%)")}")
                    .Talent("red", $"РАЗРУШЕНИЕ (0–{DescriptionBlocks.Num(d.DestructionMax, "0")})",
                        $"Копится от урона способностей ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(destGain, "0.##")}")} за 100 урона), снижается на −{DescriptionBlocks.Num(d.DestructionLossPer100DamageTaken, "0.##")} за 100 полученного урона. " +
                        $"До {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.DestructionMax * d.DestructionStatsPerPoint, "0.#")}")} ко всем атрибутам, " +
                        $"до {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.DestructionMax * d.DestructionMoveSpeedPerPoint, "0")}")} скорости передвижения и " +
                        $"+{DescriptionBlocks.Num(d.DestructionIncomingDamagePercentPerPoint, "0.#")}% входящего урона за очко. " +
                        $"Ускоряет рывок D (атака-перемещение) и клона F на +1% за очко (до {DescriptionBlocks.Accent("×2")} при 100%); при 100% рывок D проходит сквозь здания. Сохраняется между раундами, но сбрасывается при смерти.")
                    .ToString();
            }

            if (u != null && LiShuwenTalents.HasGrandmasterFlow(u))
            {
                return DescriptionBlocks.Create()
                    .Summary("Шкала Разрушения убрана. Усиленная медитация вне обзора врагов лечит, ускоряет перезарядку способностей и при полной Гармонии даёт невидимость.")
                    .Stat("Медитация", $"через {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.StandDelay))} · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.HealPerSecond, "0.#")} HP/с")} · {DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(d.Red2MeditationCdPerSecond)}/с")} КД {DescriptionBlocks.Muted("(кроме G)")}")
                    .Stat("Сброс КД", $"{DescriptionBlocks.Val("−1%")} макс. перезарядки за каждый стак ослабления на цели {DescriptionBlocks.Muted("(включая G · 1 раз за применение)")}")
                    .Stat("Ослабление", $"−{DescriptionBlocks.Val(DescriptionBlocks.Num(statShred, "0.##"))} ко всем статам · −{DescriptionBlocks.Val($"{DescriptionBlocks.Num(mrShredPct, "0.##")}%")} маг. защиты {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(shredDur)}, до {d.EffectiveShredMaxStacks(u)})")}")
                    .Stat("Отбрасывание", kbStat)
                    .Note($"Базовые Q, Q2, W и E наносят урон в {DescriptionBlocks.Val(d.Red2MultiHitTicks.ToString())} удара с сохранением суммарного урона. Очки Гармонии сохраняются между раундами.")
                    .Talent("white", $"ГАРМОНИЯ (0–{DescriptionBlocks.Num(d.HarmonyMax, "0")})",
                        $"{harmonyCard} При {DescriptionBlocks.Val(DescriptionBlocks.Num(d.HarmonyMax, "0"))} даёт невидимость и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.HarmonyStealthMoveSpeedBonus, "0")}")} скорости передвижения " +
                        $"(не сбивается способностями; раскрывается на {DescriptionBlocks.Sec(d.HarmonyStealthBreakDuration)} при уроне; спадает на {DescriptionBlocks.Num(d.HarmonyStealthDropThreshold, "0")} Гармонии или от комбо G).")
                    .Talent("red", "ТЕНЕВОЙ ШАГ",
                        $"Атака по вражескому герою в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(d.ShadowStartRange, "0"))} из медитации или вне его обзора " +
                        $"(до {DescriptionBlocks.Sec(d.ShadowMaxDuration)}, КД {DescriptionBlocks.Sec(d.ShadowCooldown)}) мгновенно переносит за спину и ведёт за целью, сохраняя эффекты медитации. " +
                        "Скрывает полоску здоровья, выделение и защищает от способностей по площади; сбивается уроном и ослабляется истинным зрением.")
                    .ToString();
            }

            return DescriptionBlocks.Create()
                .Summary("Стоя неподвижно вне обзора врагов, Ли Шувэнь входит в медитацию и восстанавливает здоровье. Урон способностей ослабляет врагов и усиливает отбрасывание.")
                .Stat("Медитация", $"через {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.StandDelay))} · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.HealPerSecond, "0.#")} HP/с")}")
                .Stat("Ослабление", $"−{DescriptionBlocks.Val(DescriptionBlocks.Num(statShred, "0.##"))} ко всем статам · −{DescriptionBlocks.Val($"{DescriptionBlocks.Num(mrShredPct, "0.##")}%")} маг. защиты {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(shredDur)}, до {d.ShredMaxStacks})")}")
                .Stat("Отбрасывание", kbStat)
                .Talent("white", $"ГАРМОНИЯ (0–{DescriptionBlocks.Num(d.HarmonyMax, "0")})", harmonyCard)
                .Talent("white", $"РАЗРУШЕНИЕ (0–{DescriptionBlocks.Num(d.DestructionMax, "0")})", destructionBaseCard)
                .Note("Очки Гармонии и Разрушения сохраняются между раундами (Разрушение сбрасывается при смерти).")
                .ToString();
        }

        // attack_3 clip (fbx frames 920..961, 30 fps, 1.367s):
        //   0.00..0.52s (frames 0..15.6) = windup to full extended strike -> Rate 2.60 lands exact impact at 0.20s cast end
        //   0.52..0.64s (Tail 0.18s @ 0.65) = holds extended arm through impact before natural PlayOutRate 1.15 recovery
        static readonly AbilityVisual LiShuwenW = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_w_flurry",
            Title = "Удар плечом",
            Clip = "attack_3",
            Rate = 2.60f,
            Tail = 0.18f,
            TailRate = 0.65f,
            PlayOutRate = 1.15f,
            ExecuteSound = "LiShuwen/li_shuwen_w_voice",
            Shake = 9.5f,
            ShakeSeconds = 0.22f,
            Describe = a => DescribeLiShuwenW(a, null),
            DescribeWithUnit = DescribeLiShuwenW,
        };

        static string DescribeLiShuwenW(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenW w)) return null;
            float castRange = w.EffectiveCastRange(u);
            float wallDmg = w.EffectiveWallDamageMultiplier(u);
            float wallStun = w.EffectiveWallStunDuration(u);
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);

            if (u != null && LiShuwenTalents.HasFlurryOfStrikes(u))
            {
                string flurryStrikeCtrl = w.FlurryStrikeStunDuration > 0f
                    ? $" {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.FlurryStrikeStunDuration))}"
                    : "";
                string flurryFinisherCtrl = w.FlurryFinisherStunDuration > 0f
                    ? $" {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.FlurryFinisherStunDuration))}"
                    : "";
                return DescriptionBlocks.Create()
                    .Summary("Мгновенно призывает независимого клона, который наносит цели серию быстрых ударов без оглушения и завершает её ударом двумя ладонями в сторону Ли Шувэня, пока сам герой свободно действует.")
                    .Stat($"Серия ({w.FlurryStrikes} удара)", $"{DescriptionBlocks.Damage(AgiDmg(u, w.FlurryStrikeDamageMultiplier), $"{DescriptionBlocks.Num(w.FlurryStrikeDamageMultiplier, "0.##")} × ЛОВ", destruction)}{flurryStrikeCtrl} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(w.FlurryStrikeKnockbackDistance, "0"))}")
                    .Stat("Финальный удар", $"{DescriptionBlocks.Damage(StrDmg(u, w.FlurryFinisherDamageMultiplier), $"{DescriptionBlocks.Num(w.FlurryFinisherDamageMultiplier, "0.##")} × СИЛ", destruction)}{flurryFinisherCtrl} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(w.FlurryFinisherKnockbackDistance, "0"))}")
                    .Stat("Удар о стену", $"{DescriptionBlocks.Damage(StrDmg(u, wallDmg), $"{DescriptionBlocks.Num(wallDmg, "0.##")} × СИЛ", destruction)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(wallStun))}")
                    .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0")))
                    .ToString();
            }

            return DescriptionBlocks.Create()
                .Summary("Направленный удар по врагу на ближней дистанции, отбрасывающий цель. Столкновение со стеной наносит дополнительный урон и оглушает.")
                .Stat("Урон", DescriptionBlocks.Damage(StrDmg(u, w.DamageMultiplier), $"{DescriptionBlocks.Num(w.DamageMultiplier, "0.##")} × СИЛ", destruction))
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.StunDuration))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(w.KnockbackDistance, "0"))}")
                .Stat("Удар о стену", $"{DescriptionBlocks.Damage(StrDmg(u, wallDmg), $"{DescriptionBlocks.Num(wallDmg, "0.##")} × СИЛ", destruction)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(wallStun))}")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0")))
                .ToString();
        }

        // tsk clip (fbx frames 190..235, 30 fps, 1.500s):
        //   0.00..0.333s (frames 0..10)  = coiled windup          -> Rate 1.65 reaches 0.330s at 0.20s cast end
        //   0.333..1.00s (frames 10..30) = explosive barge        -> DashRate 2.60 fills 0.25s dash (0.65s -> 0.983s)
        //   1.00..1.50s  (frames 30..45) = recovery back to stand -> PlayOutRate 1.3
        static readonly AbilityVisual LiShuwenE = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_e",
            Title = "Сокрушающее плечо",
            Clip = "tsk",
            Rate = 1.65f,
            DashClip = "tsk",
            DashContinuesClip = true,
            DashRate = 2.60f,
            RecoveryLock = 0.06f,
            RecoveryRate = 0.0f,
            PlayOutRate = 1.3f,
            ExecuteSound = "LiShuwen/li_shuwen_e_voice",
            FinishShake = 7.0f,
            FinishShakeSeconds = 0.16f,
            Describe = a => DescribeLiShuwenE(a, null),
            DescribeWithUnit = DescribeLiShuwenE,
        };

        static string DescribeLiShuwenE(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenE e)) return null;
            float dashDist = e.EffectiveDashDistance(u);
            float dmgMult = e.DamageMultiplier;
            float wallDmg = e.EffectiveWallDamageMultiplier(u);
            float wallStun = e.EffectiveWallStunDuration(u);
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);

            var desc = DescriptionBlocks.Create()
                .Summary("После короткого разгона совершает таран плечом вперёд, отбрасывая поражённых врагов. Столкновение со стеной наносит дополнительный урон и оглушает.")
                .Stat("Урон", DescriptionBlocks.Damage(StrDmg(u, dmgMult), $"{DescriptionBlocks.Num(dmgMult, "0.###")} × СИЛ", destruction))
                .Stat("Дальность рывка", DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0")))
                .Stat("Отбрасывание", DescriptionBlocks.Val(DescriptionBlocks.Num(e.KnockbackDistance, "0")))
                .Stat("Удар о стену", $"{DescriptionBlocks.Damage(StrDmg(u, wallDmg), $"{DescriptionBlocks.Num(wallDmg, "0.##")} × СИЛ", destruction)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(wallStun))}");

            if (u != null && LiShuwenTalents.HasTwinBarge(u))
            {
                desc.Talent(
                    "yellow",
                    "ВСТРЕЧНЫЙ ТАРАН",
                    "Призывает клона зеркально за ближайшим врагом на линии рывка (или на противоположном конце, сквозь препятствия) — оба сталкиваются одновременно, сжатие срабатывает как удар о препятствие и засчитывается как удар в спину.");
            }
            return desc.ToString();
        }

        // wuerda clip (fbx frames 310..581, 30 fps, 9.033s):
        //   0.00..0.60s (frames 0..18)  = removes sunglasses
        //   0.60..1.30s (frames 18..39) = holds glare before turning at frame 42 (1.40s) -> Rate 1.90 hits 0.80s (frame 24) at 0.42s cast end
        static readonly AbilityVisual LiShuwenR = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_r",
            Title = "Удар без второго шанса",
            Clip = "wuerda",
            Rate = 1.90f,
            Tail = 0f,
            PlayOutRate = -1f,
            CastSound = "LiShuwen/li_shuwen_r_voice",
            Describe = a => DescribeLiShuwenR(a, null),
            DescribeWithUnit = DescribeLiShuwenR,
        };

        static string DescribeLiShuwenR(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenR r)) return null;
            float castRange = r.EffectiveCastRange(u);
            float strikeMult = r.EffectiveStrikeDamageMultiplier(u);
            int totalHits = r.StrikesPerPhase * 2;
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);

            float strikeStun = r.EffectiveStrikeStunDuration(u);
            string strikeControl = strikeStun > 0f
                ? $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(r.StrikeInterval))} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(strikeStun))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(r.StrikeKnockbackDistance, "0"))}"
                : $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(r.StrikeInterval))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(r.StrikeKnockbackDistance, "0"))} {DescriptionBlocks.Muted("(без оглушения)")}";

            var desc = DescriptionBlocks.Create()
                .Summary($"После подготовки телепортируется перед целью и наносит {DescriptionBlocks.Val(r.StrikesPerPhase.ToString())} удара, затем переносится за её спину и наносит ещё {DescriptionBlocks.Val(r.StrikesPerPhase.ToString())} удара.")
                .Stat($"Урон за удар (×{totalHits})", DescriptionBlocks.Damage(AgiDmg(u, strikeMult), $"{DescriptionBlocks.Num(strikeMult, "0.##")} × ЛОВ", destruction))
                .Stat("Интервал ударов", strikeControl)
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(castRange, "0")))
                .Note("Прерывается оглушением, а также телепортацией или уходом цели за пределы дистанции.");

            if (destruction)
            {
                desc.Talent(
                    "red",
                    "ПУТЬ РАЗРУШЕНИЯ",
                    $"Урон в спину {DescriptionBlocks.Accent($"×{DescriptionBlocks.Num(Core.LiShuwenR.BackstabMultiplier, "0.##")}")}.");
            }
            if (u != null && LiShuwenTalents.HasPhantomAssault(u))
            {
                desc.Talent(
                    "yellow",
                    "ФАНТОМНЫЙ НАТИСК",
                    $"Можно применять в точку: бросает очки (снаряд LVL {r.EffectiveGlassesCombatLevel(u)}, дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(r.GlassesRange, "0"))}, подготовка и серия быстрее на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(r.GlassesSpeedBonusPercent, "0")}%")}) и при попадании сразу начинает серию. " +
                    $"Во время серии в Ли Шувэня попадают только направленные в цель способности, а каждый удар оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.StrikeStunDuration))} и снижает обзор цели на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(r.VisionReductionPercentPerHit, "0")}%")} на {DescriptionBlocks.Sec(r.VisionReductionDuration)} (вплоть до полной слепоты).");
            }
            return desc.ToString();
        }

        // sp clip (fbx frames 1260..1314, 30 fps, 1.800s): 0..0.60s drops into low Bajiquan guard, 0.60..1.40s holds guard, 1.40..1.80s recovers.
        static readonly AbilityVisual LiShuwenF = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_f",
            Title = "Ответный поток",
            Clip = "sp",
            Rate = 1.80f,
            Tail = 0f,
            PlayOutRate = -1f,
            Describe = a => DescribeLiShuwenF(a, null),
            DescribeWithUnit = DescribeLiShuwenF,
        };

        static string DescribeLiShuwenF(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenF f)) return null;
            return DescriptionBlocks.Create()
                .Summary($"Входит в контрстойку. При получении вражеского удара от {DescriptionBlocks.Val(DescriptionBlocks.Num(f.ProcMinDamage, "0"))} или накоплении {DescriptionBlocks.Val(DescriptionBlocks.Num(f.ProcAccumulatedDamage, "0"))} урона за время стойки гасит решающий удар, телепортируется за спину нападающему, замораживает его ударом, отталкивает и выпускает вперёд вихревое торнадо.")
                .Stat("Контрстойка", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(f.StanceDuration))} {DescriptionBlocks.Muted($"· порог ≥ {DescriptionBlocks.Num(f.ProcMinDamage, "0")} за удар или ≥ {DescriptionBlocks.Num(f.ProcAccumulatedDamage, "0")} суммарно ·")} {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(f.ProcHarmonyRestore, "0")} Гармонии")} {DescriptionBlocks.Muted("при срабатывании")}")
                .Stat("Контрудар", $"{DescriptionBlocks.Damage(AgiDmg(u, f.StrikeDamageMultiplier), $"{DescriptionBlocks.Num(f.StrikeDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"· задержка {DescriptionBlocks.Sec(f.StrikeDelay)} · заморозка")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(f.BurstDelay))}")
                .Stat("Отталкивание", DescriptionBlocks.Damage(AgiDmg(u, f.BurstDamageMultiplier), $"{DescriptionBlocks.Num(f.BurstDamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Торнадо", $"{DescriptionBlocks.Damage(AgiDmg(u, f.TornadoDamageMultiplier), $"{DescriptionBlocks.Num(f.TornadoDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("· длительность")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.TornadoDuration))}")
                .ToString();
        }

        static readonly AbilityVisual LiShuwenShadowF = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_f_destruction",
            Title = "Теневой двойник",
            PlayOutRate = -1f,
            Describe = a => DescribeLiShuwenShadowF(a, null),
            DescribeWithUnit = DescribeLiShuwenShadowF,
        };

        static string DescribeLiShuwenShadowF(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenShadowF sf)) return null;
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);
            return DescriptionBlocks.Create()
                .Summary("Получает невидимость и запускает клона сквозь препятствия в указанную точку. При попадании клон наносит урон (не снимая невидимость), ослепляет цель и перемешивает её кнопки.")
                .Stat("Урон клона", DescriptionBlocks.Damage(AgiDmg(u, sf.DamageMultiplier), $"{DescriptionBlocks.Num(sf.DamageMultiplier, "0.##")} × ЛОВ", destruction))
                .Stat("Невидимость", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(sf.InvisDuration))} {DescriptionBlocks.Muted("· дальность клона до")} {DescriptionBlocks.Val(DescriptionBlocks.Num(sf.CloneRange, "0"))}")
                .Stat("Дезориентация", $"перемешивание кнопок {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(sf.ScrambleDuration))} {DescriptionBlocks.Muted("· слепота")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(sf.VisionDuration))} {DescriptionBlocks.Muted($"(−{DescriptionBlocks.Num(sf.VisionReductionPercent, "0")}%)")}")
                .Stat("Замедление", $"до {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(sf.SlowPercent, "0")}%")} {DescriptionBlocks.Muted($"(пробег от {DescriptionBlocks.Num(sf.MinEffectRangeFraction * 100f, "0")}%, спад за {DescriptionBlocks.Sec(sf.SlowDuration)})")}")
                .ToString();
        }

        // FGO Old Li Shuwen 3rd Ascension NP ("No Second Strike — Zesshou: Mouko Kouhaizan"):
        // Stance (wuerda 0..1.24s) -> Dash & slide (tsk 0.33..0.86s) -> Chamber stomp & bow stance (attack_2 0.28..1.38s) ->
        // StrikeImpact punch (attack_3 0.22..0.46s -> zp 0.46..0.59s) -> CrimsonPierce (zp 0.59..0.72s) -> SumiEFreeze (zp 0.62s).
        static readonly AbilityVisual LiShuwenCombo = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_g",
            Title = "无二打 · 猛虎硬爬山",
            PlayOutRate = -1f,
            Describe = a => DescribeLiShuwenCombo(a, null),
            DescribeWithUnit = DescribeLiShuwenCombo,
        };

        static string DescribeLiShuwenCombo(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenCombo c)) return null;
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);
            bool harmony = u != null && LiShuwenTalents.HasGrandmasterFlow(u);
            string dmgColor = destruction ? DescriptionBlocks.ColorPure : DescriptionBlocks.ColorMagical;
            string dmgKind = destruction ? "纯粹" : "魔法";
            string formula = $"{DescriptionBlocks.Num(c.TotalDamageMultiplier, "0.##")} × 敏捷";
            float computed = AgiDmg(u, c.TotalDamageMultiplier);
            string dmgText = computed > 0.5f
                ? $"<b><color={dmgColor}>{UnityEngine.Mathf.RoundToInt(computed).ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ')}</color></b> <color={DescriptionBlocks.ColorMuted}>({formula} · {dmgKind})</color>"
                : $"<b><color={dmgColor}>{formula}</color></b> <color={DescriptionBlocks.ColorMuted}>({dmgKind})</color>";

            var desc = DescriptionBlocks.Create()
                .Summary("进入不可打断的罡气架势后，无视障碍发动烈焰突进。命中敌方英灵或御主时，将其定身并施展八极拳绝命一击。")
                .Stat("基础伤害", dmgText)
                .Stat("层数加成", $"每层削弱效果额外提高 {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(c.BonusDamagePercentPerStack * 100f, "0.#")}%")} 伤害")
                .Stat("突进距离", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(c.DashDistance, "0"))} {DescriptionBlocks.Muted("· 无视障碍")}")
                .Stat("存活目标", $"眩晕 {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(c.SurvivorStunDuration, "0.##")}\u00A0秒")} {DescriptionBlocks.Muted("· 击退")} {DescriptionBlocks.Val(DescriptionBlocks.Num(c.SurvivorKnockbackDistance, "0"))}")
                .Note($"全图可闻，并在战争迷雾中暴露李书文的位置。架势结束前 {DescriptionBlocks.Num(c.AimLockBeforeLaunch, "0.##")}\u00A0秒仍可微调方向。");
            if (harmony)
            {
                desc.Talent(
                    "red",
                    "和谐之道",
                    "命中后，目标每有一层削弱效果，使 G 的冷却时间减少最大冷却的 1%，并解除和谐隐身。");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual LiShuwenT = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_t",
            Title = "Цунь Цзинь",
            Describe = a => DescribeLiShuwenT(a, null),
            DescribeWithUnit = DescribeLiShuwenT,
        };

        static string DescribeLiShuwenT(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenT t)) return null;
            float dmgMult = t.EffectiveDamageMultiplier(u);
            float totalDmg = u != null ? (u.Agility + u.Strength) * dmgMult : 0f;
            bool harmony = u != null && LiShuwenTalents.HasGrandmasterFlow(u);
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);

            var desc = DescriptionBlocks.Create()
                .Summary($"Применяется в цель {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Num(t.ManualSnapRadius, "0")})")} или в точку: входит в стойку, фиксирует врага перед собой и выпускает вперёд расширяющуюся волну из {DescriptionBlocks.Val(t.BurstTicks.ToString())} нарастающих ударов.")
                .Stat($"Урон ({t.BurstTicks} удара)", DescriptionBlocks.Damage(totalDmg, $"{DescriptionBlocks.Num(dmgMult, "0.##")} × (ЛОВ + СИЛ)", destruction))
                .Stat("Подготовка", DescriptionBlocks.Val(DescriptionBlocks.Sec(t.ChargeDuration)))
                .Stat("Финал серии", $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(t.KnockbackDistance, "0"))} {DescriptionBlocks.Muted("(без оглушения)")}")
                .Stat("Зона волны", $"длина {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ConeLength, "0"))} {DescriptionBlocks.Muted("· ширина")} {DescriptionBlocks.Val($"{DescriptionBlocks.Num(t.ConeNearWidth, "0")} → {DescriptionBlocks.Num(t.ConeFarWidth, "0")}")}")
                .Note(harmony
                    ? $"{DescriptionBlocks.Guard("Стойка:")} невосприимчивость к обычным оглушениям и отбрасыванию; останавливает отбрасывание пойманной цели; удары без LVL."
                    : $"{DescriptionBlocks.Guard("Стойка:")} невосприимчивость к отбрасыванию {DescriptionBlocks.Muted("(прерывается оглушением)")}; останавливает отбрасывание пойманной цели; удары без LVL.");

            if (harmony)
            {
                desc.Talent(
                    "red",
                    "ПУТЬ ГАРМОНИИ",
                    $"Во время подготовки создаёт перед собой поле, замедляющее врагов (передвижение, рывки, применение способностей, повороты) на {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(t.HarmonySlowPercentFor(u), "0")}%")} " +
                    $"{DescriptionBlocks.Muted($"(база {DescriptionBlocks.Num(t.HarmonySlowBasePercent, "0")}% + Гармония, до {DescriptionBlocks.Num(t.HarmonySlowMaxPercent, "0")}%)")} до начала серии ударов.");
            }
            else if (destruction)
            {
                desc.Talent(
                    "red",
                    "ПУТЬ РАЗРУШЕНИЯ",
                    $"Урон в спину {DescriptionBlocks.Accent($"×{DescriptionBlocks.Num(Core.LiShuwenT.BackstabMultiplier, "0.#")}")}. " +
                    $"При попадании первым ударом вплотную (≤ {DescriptionBlocks.Num(t.DestructionJabRange, "0")}) вся последующая серия поражает эту цель на любой дистанции; на расстоянии срабатывает обычная волна.");
            }

            return desc.ToString();
        }
    }
}
