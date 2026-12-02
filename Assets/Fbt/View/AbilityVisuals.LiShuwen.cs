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

        // qj clip (fbx frames 250..299, 30 fps, 1.633s):
        //   0.00..0.345s (frames 0..10.4) = rise into peak crane stance -> Rate 0.383 reaches peak at 0.90s of 1.0s cast
        //   0.90..1.00s cast hold         = CastFreezeAt 0.90 holds peak crane stance until dash launches
        //   0.345..1.20s (frames 10.4..36)= seamless lunge strike       -> DashRate 2.85 fills 0.30s dash (0.855s) without jumping time
        //   1.20..1.63s  (frames 36..49)  = recovery back to stand      -> PlayOutRate 1.2
        static readonly AbilityVisual LiShuwenQ = new AbilityVisual
        {
            Title = "Выпад тигра",
            Clip = "qj",
            Rate = 0.383f,
            CastFreezeAt = 0.90f,
            CastFreezeDuration = 0.15f,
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

        static string DescribeLiShuwenQ(Ability a, Unit u) => a is Core.LiShuwenQ q
            ? $"Стойка цапли ({q.CastTime:0.##} с), затем пронзающий рывок на {q.DashDistance:0} (останавливается о стены), " +
              $"LVL {q.EffectiveCombatLevel(u)}: {q.DamageMultiplier:0.##} × ЛОВ{Dmg(u, q.DamageMultiplier)} маг. урона врагам на линии. " +
              $"При попадании открывает рекаст на {q.RecastWindow:0.##} с для бекдеша и телепорта к цели."
            : null;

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
              $"{q2.DamageMultiplier:0.##} × ЛОВ{Dmg(u, q2.DamageMultiplier)} маг. урона и оглушение на {q2.StunDuration:0.##} с."
            : null;

        static readonly AbilityVisual LiShuwenD = new AbilityVisual
        {
            Title = "Медитация",
            Describe = a => DescribeLiShuwenD(a, null),
            DescribeWithUnit = DescribeLiShuwenD,
        };

        static string DescribeLiShuwenD(Ability a, Unit u) => a is Core.LiShuwenD d
            ? $"Пассивная способность: если Ли Шувэнь стоит неподвижно {d.StandDelay:0.##} с, входит в состояние медитации и восстанавливает {d.HealPerSecond:0} HP/с."
            : null;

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

        static string DescribeLiShuwenW(Ability a, Unit u) => a is Core.LiShuwenW w
            ? $"Направленный удар по цели в радиусе {w.CastRange:0} ({w.CastTime:0.##} с), " +
              $"LVL {w.EffectiveCombatLevel(u)}: {w.DamageMultiplier:0.##} × ЛОВ{Dmg(u, w.DamageMultiplier)} урона, " +
              $"оглушение на {w.StunDuration:0.##} с и отбрасывание на {w.KnockbackDistance:0}."
            : null;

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

        static string DescribeLiShuwenE(Ability a, Unit u) => a is Core.LiShuwenE e
            ? $"Разгон ({e.CastTime:0.##} с), затем таран плечом на {e.DashDistance:0}, LVL {e.EffectiveCombatLevel(u)}: " +
              $"{e.DamageMultiplier:0.##} × ЛОВ{Dmg(u, e.DamageMultiplier)} урона и отбрасывание на {e.KnockbackDistance:0}. " +
              $"При столкновении со стеной дополнительно {e.WallDamageMultiplier:0.##} × ЛОВ{Dmg(u, e.WallDamageMultiplier)} урона и оглушение на {e.WallStunDuration:0.##} с."
            : null;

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

        static string DescribeLiShuwenR(Ability a, Unit u) => a is Core.LiShuwenR r
            ? $"Подготовка ({r.CastTime:0.##} с), затем телепорт за цель по направлению каста и {r.StrikesPerPhase} удара " +
              $"(интервал {r.StrikeInterval:0.##} с), после чего телепорт на противоположную сторону и ещё {r.StrikesPerPhase} удара, " +
              $"LVL {r.EffectiveCombatLevel(u)}: каждый удар наносит {r.StrikeDamageMultiplier:0.##} × ЛОВ{Dmg(u, r.StrikeDamageMultiplier)} урона " +
              $"и отбрасывает на {r.StrikeKnockbackDistance:0}."
            : null;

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
    }
}
