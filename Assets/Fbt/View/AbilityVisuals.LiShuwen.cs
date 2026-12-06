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

        static string DmgWord(Unit u) => u != null && LiShuwenTalents.HasLethalShadow(u) ? "чист." : "маг.";
        static string DmgStr(Unit u, float mult) =>
            u != null && u.Strength > 0f ? $" ({UnityEngine.Mathf.RoundToInt(u.Strength * mult)})" : "";
        static string DmgStrAgi(Unit u, float mult) =>
            u != null && (u.Agility + u.Strength) > 0f ? $" ({UnityEngine.Mathf.RoundToInt((u.Agility + u.Strength) * mult)})" : "";
        internal const string LiShuwenComboThrustEffect = "war3mapimported/li_shuwen_combo_thrust.mdx";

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
            string walls = ghost ? "рывок проходит сквозь здания" : "останавливается о стены";
            string visionNote = destruction
                ? "даёт обзор сквозь препятствия — вокруг сужается, а впереди сильно растёт; враги не видят конус обзора"
                : "даёт обзор сквозь препятствия — вокруг сужается, а впереди сильно растёт";
            string aoeGuard = harmony ? " С талантом «Путь гармонии» во время Q защищён от AoE (попадают только таргетные способности)." : "";
            string stunPart = ghost
                ? $"оглушение {q.MinStunDuration:0.##}–{q.MaxStunDuration:0.##} с и отбрасывание на {q.MinKnockbackDistance:0}–{q.MaxKnockbackDistance:0}"
                : $"отбрасывание на {q.MinKnockbackDistance:0}–{q.MaxKnockbackDistance:0} (без оглушения)";
            float wallDmg = q.EffectiveWallDamageMultiplier(u);
            float wallStun = q.EffectiveWallStunDuration(u);
            string wallSlam = $" При столкновении со стеной дополнительно {wallDmg:0.###} × СИЛ{DmgStr(u, wallDmg)} {DmgWord(u)} урона и оглушение на {wallStun:0.##} с.";
            float recastWin = q.EffectiveRecastWindow(u);
            string recastSuffix = ghost
                ? $" При попадании открывает неразвеиваемый рекаст Q2 на {recastWin:0.##} с с обзором на цель."
                : $" При попадании открывает рекаст Q2 на {recastWin:0.##} с для бекдеша и телепорта к цели.";
            int fullLvl = q.EffectiveCombatLevel(u);
            string lvlText = $"LVL {fullLvl}";
            return $"Заряжаемая стойка до {q.CastTime:0.##} с (повторное Q отпускает раньше; можно доводить направление; " +
                   $"{visionNote}).{aoeGuard} " +
                   $"Рывок на {q.MinDashDistance:0}–{q.MaxDashDistance:0} ({walls}), {lvlText}: " +
                   $"{q.MinDamageMultiplier:0.###}–{q.MaxDamageMultiplier:0.###} × СИЛ{DmgStr(u, q.MaxDamageMultiplier)} {DmgWord(u)} урона, " +
                   $"{stunPart}.{wallSlam}{recastSuffix}";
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
            string dest = u != null && LiShuwenTalents.HasLethalShadow(u)
                ? "за спину цели"
                : "за цель по ходу рывка Q (с противоположной стороны)";
            return $"Мгновенно прерывает отбрасывание цели от Q/W/E, делает бекдеш на {q2.BackdashDistance:0}, затем телепортируется {dest} и наносит удар LVL {q2.EffectiveCombatLevel(u)}: " +
                   $"{q2.DamageMultiplier:0.###} × СИЛ{DmgStr(u, q2.DamageMultiplier)} {DmgWord(u)} урона и оглушение на {q2.StunDuration:0.##} с.";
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

        static string DescribeLiShuwenD(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenD d)) return null;
            float statShred = d.EffectiveShredStatPerTick(u);
            float mrShredPct = d.EffectiveShredMagicResistPerTick(u) * 100f;
            float shredDur = d.EffectiveShredDuration(u);
            float resourceMult = u?.ResourceGainMultiplier ?? 1f;
            float harmGain = d.EffectiveHarmonyGainPerSecond(u) * resourceMult;
            float destGain = d.EffectiveDestructionGainPer100Damage(u) * resourceMult;
            int kbBaseCutPct = (int)System.MathF.Round((1f - d.KnockbackBaseMultiplier) * 100f);
            string kbNote = $"Сила и скорость отбрасывания Ли Шувэня растут от стаков на цели (база -{kbBaseCutPct}%, +{d.KnockbackDistancePerStack * 100f:0.#}% дальности и +{d.KnockbackSpeedPerStack * 100f:0.#}% скорости за стак).";
            string harmonyText = $"Гармония (0–{d.HarmonyMax:0}, копится в медитации по {harmGain:0.##}/с, падает от урона способностей и слегка от получения урона): до +{d.HarmonyMax * d.HarmonyMagicResistPerPoint * 100f:0.#}% маг. защиты и +{d.HarmonyHealPercentPerPoint:0.#}% эффективности лечения за очко.";
            string destructionText = $"Разрушение (0–{d.DestructionMax:0}, копится от урона способностей по {destGain:0.##} за 100 урона, падает от медитации и получения урона): до +{d.DestructionMax * d.DestructionStatsPerPoint:0.#} ко всем статам, +{d.DestructionMoveSpeedPerPoint:0.#} скорости бега за очко (до +{d.DestructionMax * d.DestructionMoveSpeedPerPoint:0}), +{d.DestructionIncomingDamagePercentPerPoint:0.#}% входящего урона по Ли Шувэню за очко и +1% скорости рывков и клона F (при 100% — ×2 скорость и проход рывков сквозь здания).";
            if (u != null && LiShuwenTalents.HasLethalShadow(u))
            {
                string red1Shred = $"Урон способностей накладывает стаки по % от макс. HP врага ({shredDur:0.##} с, до {d.Red1ShredMaxStacks} стаков; не усиливают отталкивание): каждый стак даёт +{d.Red1ShredDamageAmpPerStack:0.#}% входящего урона по цели и замедляет бег на {d.Red1ShredMoveSpeedPercentPerTick:0.#}% (макс. {d.Red1ShredMaxMoveSpeedSlowPercent:0}%) и поворот на {d.Red1ShredTurnRatePercentPerTick:0.#}% (макс. {d.Red1ShredMaxTurnRateSlowPercent:0}%), вместо снижения статов и маг. защиты.";
                return $"Путь разрушения: магрезист Ли Шувэня равен 0%, шкала Гармонии убрана ({destructionText}) Регенерация HP заменена на рывок с послеобразами по атаке-перемещению после попадания способностью (кроме комбо) или после применения F даже без попадания (дальность {d.RedBlinkRange:0}; на 100% Разрушения проходит сквозь здания). " +
                       $"Все скиллы становятся LVL 1, наносят чистый урон и удваивают урон в спину (кроме комбо G). {red1Shred}";
            }
            string shred = $"Каждый тик урона способностей снижает все характеристики врага на {statShred:0.##} и маг. защиту на {mrShredPct:0.##}% ({shredDur:0.##} с, до {d.ShredMaxStacks} стаков). {kbNote}";
            if (u != null && LiShuwenTalents.HasGrandmasterFlow(u))
            {
                return $"Путь гармонии (шкала Разрушения убрана): стоя неподвижно вне обзора врагов {d.StandDelay:0.##} с, Ли Шувэнь входит в усиленную медитацию, восстанавливая {d.HealPerSecond:0.#} HP/с " +
                       $"и {d.Red2MeditationCdPerSecond:0.##} с перезарядки в секунду всем скиллам (кроме комбо). Попадание любой способностью (кроме комбо) сокращает её перезарядку на 1% от максимума за каждый стак дебаффа на цели (1 раз за каст). Клик автоатакой по вражескому герою в радиусе {d.ShadowStartRange:0} из медитации или пока враг не видит Ли Шувэня (до {d.ShadowMaxDuration:0.#} с, КД {d.ShadowCooldown:0.#} с) мгновенно переносит Ли Шувэня за его спину, где он неслышно следует с любой его скоростью (включая быстрые рывки), сливаясь с окружением (не невидимость, отбрасывает тень, полоска HP скрыта от врагов, нельзя выделить и выбрать целью, защищён от AoE; сбивается получением урона и раскрывается истинным зрением — становится виден с полоской HP, доступен для выделения, таргетных и AoE-атак, а также заметно медленнее следует за врагом и копирует его поворот), сохраняя лечение, набор Гармонии и откат скиллов от медитации. При достижении {d.HarmonyMax:0} Гармонии даёт невидимость и +{d.HarmonyStealthMoveSpeedBonus:0} к скорости бега (не сбивается способностями, временно раскрывается на {d.HarmonyStealthBreakDuration:0.##} с при нанесении или получении урона; сбрасывается на {d.HarmonyStealthDropThreshold:0} Гармонии или при попадании комбо). {harmonyText} Базовая W, E, Q и Q2 наносят урон в {d.Red2MultiHitTicks} тика. {shred}";
            }
            return $"Пассивная способность: стоя неподвижно вне обзора врагов {d.StandDelay:0.##} с, Ли Шувэнь входит в медитацию и восстанавливает {d.HealPerSecond:0.#} HP/с. {harmonyText} {destructionText} {shred}";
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
            if (u != null && LiShuwenTalents.HasFlurryOfStrikes(u))
            {
                return $"Шквал бацзи (без LVL): вызывает независимого клона, который наносит цели в радиусе {castRange:0} серию из {w.FlurryStrikes} быстрых ударов " +
                       $"(каждый: {w.FlurryStrikeDamageMultiplier:0.###} × ЛОВ{Dmg(u, w.FlurryStrikeDamageMultiplier)} {DmgWord(u)} урона, " +
                       $"оглушение {w.FlurryStrikeStunDuration:0.##} с, отбрасывание {w.FlurryStrikeKnockbackDistance:0}) " +
                       $"и мощный финальный удар двумя ладонями в сторону Ли Шувэня на {w.FlurryFinisherDamageMultiplier:0.###} × СИЛ{DmgStr(u, w.FlurryFinisherDamageMultiplier)} {DmgWord(u)} урона, " +
                       $"оглушение {w.FlurryFinisherStunDuration:0.##} с и отбрасывание на {w.FlurryFinisherKnockbackDistance:0}, пока сам Ли Шувэнь свободно действует. " +
                       $"При столкновении со стеной дополнительно {wallDmg:0.###} × СИЛ{DmgStr(u, wallDmg)} урона и оглушение на {wallStun:0.##} с.";
            }
            return $"Направленный удар без LVL по цели в радиусе {castRange:0} ({w.CastTime:0.##} с): " +
                   $"{w.DamageMultiplier:0.###} × СИЛ{DmgStr(u, w.DamageMultiplier)} {DmgWord(u)} урона, " +
                   $"оглушение на {w.StunDuration:0.##} с и отбрасывание на {w.KnockbackDistance:0}. " +
                   $"При столкновении со стеной дополнительно {wallDmg:0.###} × СИЛ{DmgStr(u, wallDmg)} урона и оглушение на {wallStun:0.##} с.";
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
            float wallDmg = e.EffectiveWallDamageMultiplier(u);
            float wallStun = e.EffectiveWallStunDuration(u);
            string baseDesc =
                $"Разгон ({e.CastTime:0.##} с), затем таран плечом на {dashDist:0}, LVL {e.EffectiveCombatLevel(u)}: " +
                $"{e.DamageMultiplier:0.###} × СИЛ{DmgStr(u, e.DamageMultiplier)} {DmgWord(u)} урона и отбрасывание на {e.KnockbackDistance:0}. " +
                $"При столкновении со стеной дополнительно {wallDmg:0.###} × СИЛ{DmgStr(u, wallDmg)} урона и оглушение на {wallStun:0.##} с.";
            if (u != null && LiShuwenTalents.HasTwinBarge(u))
                baseDesc += " Встречный таран: на противоположном конце рывка появляется клон и таранит навстречу — попадание между ними срабатывает как удар о препятствие.";
            return baseDesc;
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
            int effLvl = r.EffectiveCombatLevel(u);
            string lvlText = effLvl > 0 ? $"LVL {effLvl}" : "без LVL";
            string baseDesc =
                $"Подготовка ({r.CastTime:0.##} с, дальность {castRange:0}; не сбивается обычными оглушениями), затем телепорт за цель по направлению каста и {r.StrikesPerPhase} удара " +
                $"(интервал {r.StrikeInterval:0.##} с), после чего телепорт на противоположную сторону и ещё {r.StrikesPerPhase} удара " +
                $"({lvlText}, без оглушения): каждый удар наносит {strikeMult:0.###} × ЛОВ{Dmg(u, strikeMult)} {DmgWord(u)} урона " +
                $"и отбрасывает на {r.StrikeKnockbackDistance:0}.";
            if (u != null && LiShuwenTalents.HasPhantomAssault(u))
                baseDesc += $" Фантомный натиск: можно применять и не в цель — Ли Шувэнь бросает очки (LVL {r.EffectiveGlassesCombatLevel(u)}) на дальность до {r.GlassesRange:0} (каст и серия ударов через очки быстрее на {r.GlassesSpeedBonusPercent:0}%), и при попадании сразу начинает серию ударов. Во время ударов в Ли Шувэня попадают только таргетные способности, а каждый удар снижает личный обзор врага на {r.VisionReductionPercentPerHit:0}% на {r.VisionReductionDuration:0.##} с (складывается вплоть до полной слепоты).";
            return baseDesc;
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
            return $"Контрстойка на {f.StanceDuration:0.##} с. При получении вражеского урона гасит удар, восстанавливает +{f.ProcHarmonyRestore:0} Гармонии, телепортируется за спину атакующему " +
                   $"и через {f.StrikeDelay:0.##} с наносит удар LVL {f.EffectiveCombatLevel(u)} на {f.StrikeDamageMultiplier:0.###} × ЛОВ{Dmg(u, f.StrikeDamageMultiplier)} " +
                   $"маг. урона, замораживая цель на {f.BurstDelay:0.##} с. Затем отталкивает цель ({f.BurstDamageMultiplier:0.###} × ЛОВ{Dmg(u, f.BurstDamageMultiplier)}) " +
                   $"и выпускает перед собой вихревое торнадо на {f.TornadoDuration:0.##} с, толкающее всех врагов ({f.TornadoDamageMultiplier:0.###} × ЛОВ{Dmg(u, f.TornadoDamageMultiplier)}).";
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
            return $"Ли Шувэнь получает невидимость на {sf.InvisDuration:0.##} с и запускает в точку клика клона сквозь препятствия (до {sf.CloneRange:0}). " +
                   $"При попадании клон наносит удар LVL {sf.EffectiveCombatLevel(u)} на {sf.DamageMultiplier:0.###} × ЛОВ{Dmg(u, sf.DamageMultiplier)} {DmgWord(u)} урона " +
                   $"(не снимает невидимость), перемешивает раскладку скиллов и предметов на {sf.ScrambleDuration:0.##} с, полностью отключает обзор цели на {sf.VisionDuration:0.##} с (−{sf.VisionReductionPercent:0}%), " +
                   $"а при пробеге от {sf.MinEffectRangeFraction * 100f:0}% до 100% дальности замедляет до {sf.SlowPercent:0}% с плавным восстановлением за {sf.SlowDuration:0.##} с.";
        }

        // FGO Old Li Shuwen 3rd Ascension NP ("No Second Strike — Zesshou: Mouko Kouhaizan"):
        // Stance (wuerda 0..1.24s) -> Dash & slide (tsk 0.33..0.86s) -> Chamber stomp & bow stance (attack_2 0.28..1.38s) ->
        // StrikeImpact punch (attack_3 0.22..0.46s -> zp 0.46..0.59s) -> CrimsonPierce (zp 0.59..0.72s) -> SumiEFreeze (zp 0.62s).
        static readonly AbilityVisual LiShuwenCombo = new AbilityVisual
        {
            Icon = "Hud/li_shuwen_g",
            Title = "Без второго удара · 猛虎硬爬山",
            PlayOutRate = -1f,
            Describe = a => DescribeLiShuwenCombo(a, null),
            DescribeWithUnit = DescribeLiShuwenCombo,
        };

        static string DescribeLiShuwenCombo(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenCombo c)) return null;
            return $"Комбо (глобально слышно и раскрывает Ли Шувэня сквозь туман): стойка ауры {c.CastTime:0.##} с " +
                   $"(нельзя сбить; направление доводится до последних {c.AimLockBeforeLaunch:0.##} с), затем огненный рывок " +
                   $"LVL {c.EffectiveCombatLevel(u)} на {c.DashDistance:0} сквозь препятствия. " +
                   $"При попадании в героя или Мастера обездвиживает цель, входит в стойку и наносит один сокрушительный удар бацзицюань " +
                   $"({c.TotalDamageMultiplier:0.##} × ЛОВ{Dmg(u, c.TotalDamageMultiplier)} {DmgWord(u)} урона, +{c.BonusDamagePercentPerStack * 100f:0.#}% урона за каждый стак пассивки на цели; без бонуса ×2 в спину). " +
                   $"Выжившую цель оглушает на {c.SurvivorStunDuration:0.##} с и отбрасывает на {c.SurvivorKnockbackDistance:0}.";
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
            bool harmony = u != null && LiShuwenTalents.HasGrandmasterFlow(u);
            bool destruction = u != null && LiShuwenTalents.HasLethalShadow(u);
            string guardText = harmony
                ? "иммунитет к обычным оглушениям и отбрасыванию"
                : "иммунитет к отбрасыванию, но прерывается оглушением";
            string extra = "";
            if (harmony)
                extra = $" Путь гармонии: всю фазу подготовки создаёт перед собой поле, замедляющее самих врагов (бег, рывки, касты, повороты) на {t.HarmonySlowBasePercent:0}% + Гармония (сейчас {t.HarmonySlowPercentFor(u):0}%, лимит {t.HarmonySlowMaxPercent:0}%); снимается при выходе из зоны или начале ударов.";
            else if (destruction)
                extra = $" Путь разрушения: применяется в цель (дальность {t.ManualSnapRadius:0}) или просто в точку; если первая тычка задевает цель, все последующие удары идут прямо по ней независимо от расстояния.";
            return $"Входит в стойку удара ({guardText}) и останавливает отбрасывание пойманного врага, " +
                   $"упирает кулак в сторону цели ({t.ChargeDuration:0.##} с; первая тычка оглушает на {t.FirstHitStunDuration:0.##} с) и выпускает конус ударной волны без LVL на {t.ConeLength:0}: " +
                   $"{t.BurstTicks} нарастающих тика на суммарные " +
                   $"{dmgMult:0.###} × (ЛОВ + СИЛ){DmgStrAgi(u, dmgMult)} {DmgWord(u)} урона, оглушение на {t.FinalStunDuration:0.##} с и отбрасывание на {t.KnockbackDistance:0}.{extra}";
        }
    }
}
