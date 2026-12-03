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
        internal const string LiShuwenTCrimsonCoreEffect = "war3mapimported/supershinythingy.mdx";
        internal const string LiShuwenTCrimsonBurstEffect = "war3mapimported/bbb.mdx";
        internal const string LiShuwenTCrimsonFlashEffect = "war3mapimported/tx_white2.mdx";
        internal const string LiShuwenTBlastConeEffect = "war3mapimported/vespa_thrust_impact_yellow.mdx";
        internal const string LiShuwenTBlastWaveEffect = "war3mapimported/chongfeng2.mdx";
        internal const string LiShuwenTBlastTremorEffect = "war3mapimported/vespa_tremor_burst_yellow.mdx";

        static string DmgWord(Unit u) => u != null && LiShuwenTalents.HasLethalShadow(u) ? "чист." : "маг.";
        internal const string LiShuwenComboThrustEffect = "war3mapimported/li_shuwen_combo_thrust.mdx";

        // qj clip (fbx frames 250..299, 30 fps, 1.633s):
        //   0.00..0.345s (frames 0..10.4) = rise into peak crane stance -> Rate 0.48 reaches peak at 0.72s of 0.8s cast
        //   0.72..0.80s cast hold         = CastFreezeAt 0.72 holds peak crane stance until dash launches
        //   0.345..1.20s (frames 10.4..36)= seamless lunge strike       -> DashRate 2.85 fills 0.30s dash (0.855s) without jumping time
        //   1.20..1.63s  (frames 36..49)  = recovery back to stand      -> PlayOutRate 1.2
        static readonly AbilityVisual LiShuwenQ = new AbilityVisual
        {
            Title = "Выпад тигра",
            Clip = "qj",
            Rate = 0.48f,
            CastFreezeAt = 0.72f,
            CastFreezeDuration = 0.12f,
            Effect = LiShuwenQDashEffect,
            EffectFollows = false,
            SetControlPoints = (fx, _) => fx.Scale = 0.55f,
            DashClip = "qj",
            DashContinuesClip = true,
            DashRate = 2.85f,
            RecoveryLock = 0.08f,
            RecoveryRate = 1.2f,
            PlayOutRate = 1.2f,
            Describe = a => DescribeLiShuwenQ(a, null),
            DescribeWithUnit = DescribeLiShuwenQ,
        };

        static string DescribeLiShuwenQ(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenQ q)) return null;
            bool ghost = u != null && LiShuwenTalents.HasGhostLunge(u);
            string dashWalls = ghost ? "проходит сквозь здания и останавливается рядом за поражённым врагом" : "останавливается о стены и рядом за поражённым врагом";
            string recastSuffix = ghost
                ? $"При попадании открывает неразвеиваемый рекаст на {q.RecastWindow:0.##} с с обзором на цель для бекдеша и телепорта."
                : $"При попадании открывает рекаст на {q.RecastWindow:0.##} с для бекдеша и телепорта к цели.";
            return $"Стойка цапли ({q.CastTime:0.##} с, можно поворачивать направление; даёт обзор сквозь препятствия — вокруг сужается, а впереди сильно растёт), " +
                   $"затем рывок до {q.DashDistance:0} ({dashWalls}), " +
                   $"LVL {q.EffectiveCombatLevel(u)}: {q.DamageMultiplier:0.##} × ЛОВ{Dmg(u, q.DamageMultiplier)} {DmgWord(u)} урона. {recastSuffix}";
        }

        // zj clip (fbx frames 1450..1499, 30 fps, 1.633s): compact guarded crouch/backstep pose for K-BW-style backdash.
        static readonly AbilityVisual LiShuwenQRecast = new AbilityVisual
        {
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

        static string DescribeLiShuwenQRecast(Ability a, Unit u) => a is Core.LiShuwenQRecast q2
            ? $"Мгновенный бекдеш на {q2.BackdashDistance:0}, затем телепорт к поражённой Q цели и удар LVL {q2.EffectiveCombatLevel(u)}: " +
              $"{q2.DamageMultiplier:0.##} × ЛОВ{Dmg(u, q2.DamageMultiplier)} {DmgWord(u)} урона и оглушение на {q2.StunDuration:0.##} с."
            : null;

        static readonly AbilityVisual LiShuwenD = new AbilityVisual
        {
            Title = "Медитация",
            Describe = a => DescribeLiShuwenD(a, null),
            DescribeWithUnit = DescribeLiShuwenD,
        };

        static string DescribeLiShuwenD(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenD d)) return null;
            float statShred = d.EffectiveShredStatPerTick(u);
            float mrShredPct = d.EffectiveShredMagicResistPerTick(u) * 100f;
            string shred = $"Каждый тик нанесённого урона снижает все характеристики врага на {statShred:0.##} и маг. защиту на {mrShredPct:0.##}% ({d.ShredDuration:0.##} с, до {d.ShredMaxStacks} стаков).";
            if (u != null && LiShuwenTalents.HasLethalShadow(u))
            {
                return $"Смертельная тень: регенерация HP заменена на {d.RedBlinkMaxCharges} блинка по атаке-перемещению (дальность {d.RedBlinkRange:0}), " +
                       $"попадание скиллом восстанавливает 1 заряд блинка. Все скиллы становятся LVL 1, наносят чистый урон и удваивают урон в спину. {shred}";
            }
            if (u != null && LiShuwenTalents.HasGrandmasterFlow(u))
            {
                return $"Пассивная способность: стоя неподвижно {d.StandDelay:0.##} с, Ли Шувэнь входит в усиленную медитацию, восстанавливая {d.HealPerSecond:0} HP/с " +
                       $"и {d.Red2MeditationCdPerSecond:0.##} с перезарядки в секунду всем скиллам (кроме комбо). Базовая W, E, Q и Q2 наносят урон в {d.Red2MultiHitTicks} тика. {shred}";
            }
            return $"Пассивная способность: стоя неподвижно {d.StandDelay:0.##} с, Ли Шувэнь входит в медитацию и восстанавливает {d.HealPerSecond:0} HP/с. {shred}";
        }

        // attack_3 clip (fbx frames 920..961, 30 fps, 1.367s):
        //   0.00..0.52s (frames 0..15.6) = windup to full extended strike -> Rate 2.60 lands exact impact at 0.20s cast end
        //   0.52..0.64s (Tail 0.18s @ 0.65) = holds extended arm through impact before natural PlayOutRate 1.15 recovery
        static readonly AbilityVisual LiShuwenW = new AbilityVisual
        {
            Title = "Удар плечом",
            Clip = "attack_3",
            Rate = 2.60f,
            Tail = 0.18f,
            TailRate = 0.65f,
            PlayOutRate = 1.15f,
            Shake = 9.5f,
            ShakeSeconds = 0.22f,
            Describe = a => DescribeLiShuwenW(a, null),
            DescribeWithUnit = DescribeLiShuwenW,
        };

        static string DescribeLiShuwenW(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenW w)) return null;
            if (u != null && LiShuwenTalents.HasFlurryOfStrikes(u))
            {
                return $"Шквал бацзи: серия из {w.FlurryStrikes} быстрых ударов по цели в радиусе {w.CastRange:0} " +
                       $"(LVL {w.EffectiveCombatLevel(u)}, каждый: {w.FlurryStrikeDamageMultiplier:0.##} × ЛОВ{Dmg(u, w.FlurryStrikeDamageMultiplier)} маг. урона, " +
                       $"оглушение {w.FlurryStrikeStunDuration:0.##} с, отбрасывание {w.FlurryStrikeKnockbackDistance:0}), " +
                       $"затем мощный финальный удар двумя ладонями на {w.FlurryFinisherDamageMultiplier:0.##} × ЛОВ{Dmg(u, w.FlurryFinisherDamageMultiplier)} маг. урона, " +
                       $"оглушение {w.FlurryFinisherStunDuration:0.##} с и отбрасывание на {w.FlurryFinisherKnockbackDistance:0}. " +
                       $"При столкновении со стеной дополнительно {w.WallDamageMultiplier:0.##} × ЛОВ{Dmg(u, w.WallDamageMultiplier)} урона и оглушение на {w.WallStunDuration:0.##} с.";
            }
            return $"Направленный удар по цели в радиусе {w.CastRange:0} ({w.CastTime:0.##} с), " +
                   $"LVL {w.EffectiveCombatLevel(u)}: {w.DamageMultiplier:0.##} × ЛОВ{Dmg(u, w.DamageMultiplier)} урона, " +
                   $"оглушение на {w.StunDuration:0.##} с и отбрасывание на {w.KnockbackDistance:0}. " +
                   $"При столкновении со стеной дополнительно {w.WallDamageMultiplier:0.##} × ЛОВ{Dmg(u, w.WallDamageMultiplier)} урона и оглушение на {w.WallStunDuration:0.##} с.";
        }

        // tsk clip (fbx frames 190..235, 30 fps, 1.500s):
        //   0.00..0.333s (frames 0..10)  = coiled windup          -> Rate 1.65 reaches 0.330s at 0.20s cast end
        //   0.333..1.00s (frames 10..30) = explosive barge        -> DashRate 2.60 fills 0.25s dash (0.65s -> 0.983s)
        //   1.00..1.50s  (frames 30..45) = recovery back to stand -> PlayOutRate 1.3
        static readonly AbilityVisual LiShuwenE = new AbilityVisual
        {
            Title = "Сокрушающее плечо",
            Clip = "tsk",
            Rate = 1.65f,
            DashClip = "tsk",
            DashContinuesClip = true,
            DashRate = 2.60f,
            RecoveryLock = 0.06f,
            RecoveryRate = 0.0f,
            PlayOutRate = 1.3f,
            FinishShake = 7.0f,
            FinishShakeSeconds = 0.16f,
            Describe = a => DescribeLiShuwenE(a, null),
            DescribeWithUnit = DescribeLiShuwenE,
        };

        static string DescribeLiShuwenE(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenE e)) return null;
            string baseDesc =
                $"Разгон ({e.CastTime:0.##} с), затем таран плечом на {e.DashDistance:0}, LVL {e.EffectiveCombatLevel(u)}: " +
                $"{e.DamageMultiplier:0.##} × ЛОВ{Dmg(u, e.DamageMultiplier)} урона и отбрасывание на {e.KnockbackDistance:0}. " +
                $"При столкновении со стеной дополнительно {e.WallDamageMultiplier:0.##} × ЛОВ{Dmg(u, e.WallDamageMultiplier)} урона и оглушение на {e.WallStunDuration:0.##} с.";
            if (u != null && LiShuwenTalents.HasTwinBarge(u))
                baseDesc += " Встречный таран: на противоположном конце рывка появляется клон и таранит навстречу — попадание между ними срабатывает как удар о препятствие.";
            return baseDesc;
        }

        // wuerda clip (fbx frames 310..581, 30 fps, 9.033s):
        //   0.00..0.60s (frames 0..18)  = removes sunglasses
        //   0.60..1.30s (frames 18..39) = holds glare before turning at frame 42 (1.40s) -> Rate 1.60 hits 0.80s (frame 24) at 0.50s cast end
        static readonly AbilityVisual LiShuwenR = new AbilityVisual
        {
            Title = "Удар без второго шанса",
            Clip = "wuerda",
            Rate = 1.60f,
            Tail = 0f,
            PlayOutRate = -1f,
            Describe = a => DescribeLiShuwenR(a, null),
            DescribeWithUnit = DescribeLiShuwenR,
        };

        static string DescribeLiShuwenR(Ability a, Unit u)
        {
            if (!(a is Core.LiShuwenR r)) return null;
            string baseDesc =
                $"Подготовка ({r.CastTime:0.##} с), затем телепорт за цель по направлению каста и {r.StrikesPerPhase} удара " +
                $"(интервал {r.StrikeInterval:0.##} с), после чего телепорт на противоположную сторону и ещё {r.StrikesPerPhase} удара, " +
                $"LVL {r.EffectiveCombatLevel(u)}: каждый удар наносит {r.StrikeDamageMultiplier:0.##} × ЛОВ{Dmg(u, r.StrikeDamageMultiplier)} урона " +
                $"и отбрасывает на {r.StrikeKnockbackDistance:0}.";
            if (u != null && LiShuwenTalents.HasPhantomAssault(u))
                baseDesc += $" Фантомный натиск: можно применять и не в цель — Ли Шувэнь бросает очки на дальность до {r.GlassesRange:0}, и при попадании сразу начинает серию ударов. Во время ударов в Ли Шувэня попадают только таргетные способности, а каждый удар поворачивает камеру врага и перемешивает раскладку скиллов и предметов на {r.DisorientDuration:0.##} с.";
            return baseDesc;
        }

        // sp clip (fbx frames 1260..1314, 30 fps, 1.800s): 0..0.60s drops into low Bajiquan guard, 0.60..1.40s holds guard, 1.40..1.80s recovers.
        static readonly AbilityVisual LiShuwenF = new AbilityVisual
        {
            Title = "Ответный поток",
            Clip = "sp",
            Rate = 1.80f,
            Tail = 0f,
            PlayOutRate = -1f,
            Describe = a => DescribeLiShuwenF(a, null),
            DescribeWithUnit = DescribeLiShuwenF,
        };

        static string DescribeLiShuwenF(Ability a, Unit u) => a is Core.LiShuwenF f
            ? $"Контрстойка на {f.StanceDuration:0.##} с. При получении вражеского урона гасит удар, телепортируется за спину атакующему " +
              $"и через {f.StrikeDelay:0.##} с наносит удар LVL {f.EffectiveCombatLevel(u)} на {f.StrikeDamageMultiplier:0.##} × ЛОВ{Dmg(u, f.StrikeDamageMultiplier)} " +
              $"маг. урона, замораживая цель на {f.BurstDelay:0.##} с. Затем отталкивает цель ({f.BurstDamageMultiplier:0.##} × ЛОВ{Dmg(u, f.BurstDamageMultiplier)}) " +
              $"и выпускает перед собой чёрное торнадо на {f.TornadoDuration:0.##} с, толкающее всех врагов ({f.TornadoDamageMultiplier:0.##} × ЛОВ{Dmg(u, f.TornadoDamageMultiplier)})."
            : null;

        // wuerda clip (fbx frames 310..581, 30 fps, 9.033s):
        //   0.00..8.10s (frames 0..243)   = full sunglasses-off + Bajiquan kata -> peak right-fist coil at 8.10s (Rate 3.24 hits 8.10s at 2.50s cast end)
        //   8.10..8.20s (frames 243..246) = explosive right-fist thrust (rHand.z -0.48 -> +0.87)
        //   8.20..9.03s (frames 246..271) = held full-extension thrust pose with coat streaming back -> DashRate 3.00 fills 0.30s dash (8.10 -> 9.00s)
        static readonly AbilityVisual LiShuwenCombo = new AbilityVisual
        {
            Title = "Без второго удара",
            Clip = "wuerda",
            Rate = 3.24f,
            DashClip = "wuerda",
            DashContinuesClip = true,
            DashMinStartTime = 8.10f,
            DashRate = 3.00f,
            RecoveryLock = 0.35f,
            RecoveryRate = 0.40f,
            PlayOutRate = 1.0f,
            DashSound = "LiShuwen/K-UW-DHB",
            Shake = 7.0f,
            ShakeSeconds = 0.16f,
            FinishShake = 10.0f,
            FinishShakeSeconds = 0.24f,
            Describe = a => DescribeLiShuwenCombo(a, null),
            DescribeWithUnit = DescribeLiShuwenCombo,
        };

        static string DescribeLiShuwenCombo(Ability a, Unit u) => a is Core.LiShuwenCombo c
            ? $"Комбо: подготовка {c.CastTime:0.##} с (нельзя сбить; направление можно доводить до финального замаха), затем стремительный рывок на {c.DashDistance:0} сквозь здания. " +
              $"LVL {c.EffectiveCombatLevel(u)}: при попадании наносит {c.DamageMultiplier:0.##} × ЛОВ{Dmg(u, c.DamageMultiplier)} маг. урона, " +
              $"оглушает на {c.StunDuration:0.##} с и мощно отбрасывает цель на {c.KnockbackDistance:0} сквозь здания."
            : null;

        static readonly AbilityVisual LiShuwenT = new AbilityVisual
        {
            Title = "Цунь Цзинь",
            Describe = a => DescribeLiShuwenT(a, null),
            DescribeWithUnit = DescribeLiShuwenT,
        };

        static string DescribeLiShuwenT(Ability a, Unit u) => a is Core.LiShuwenT t
            ? $"Неудержимая походка на {t.WalkDuration:0.##} с (скорость {t.WalkMoveSpeed:0}, -{t.DamageReduction * 100f:0}% входящего урона, " +
              $"иммунитет к обычным оглушениям и отбрасыванию). При сближении с врагом ({t.TriggerRadius:0}) или повторном нажатии T " +
              $"Ли Шувэнь упирает кулак в грудь цели ({t.ChargeDuration:0.##} с) и выпускает сквозь неё пробивной конус ударной волны на {t.ConeLength:0}: " +
              $"LVL {t.EffectiveCombatLevel(u)} (пробивает блок LVL ≤ {t.EffectiveCombatLevel(u)}), {t.BurstTicks} нарастающих тика на суммарные " +
              $"{t.DamageMultiplier:0.##} × ЛОВ{Dmg(u, t.DamageMultiplier)} {DmgWord(u)} урона, оглушение на {t.FinalStunDuration:0.##} с и отбрасывание на {t.KnockbackDistance:0}."
            : null;
    }
}
