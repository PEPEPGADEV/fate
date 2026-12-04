using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        static string LhDmg(Unit u, float mult) =>
            u != null ? $" ({Mathf.RoundToInt(Core.LeiHengD.AttackPower(u) * mult)})" : "";

        static readonly AbilityVisual LeiHengD = new AbilityVisual
        {
            Icon = "Hud/lei_heng_d",
            Title = "Клинок Звезды Тяньтуй · Патроны Тигра",
            Clip = "reload",
            Rate = 1.64f,
            PlayOutRate = 1.25f,
            Describe = a => DescribeLeiHengD(a, null),
            DescribeWithUnit = DescribeLeiHengD,
        };

        static readonly AbilityVisual LeiHengDSavage = new AbilityVisual
        {
            Icon = "Hud/lei_heng_savage_ammo",
            Title = "Клинок Звезды Тяньтуй · Savage Tigermark",
            Clip = "reload",
            Rate = 1.64f,
            PlayOutRate = 1.25f,
            Describe = a => DescribeLeiHengD(a, null),
            DescribeWithUnit = DescribeLeiHengD,
        };

        static string DescribeLeiHengD(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengD d)) return null;
            int maxAmmo = d.EffectiveMaxAmmo(u);
            float castSec = d.CastTimeFor(u);
            return $"Активно ({castSec:0.##} с полный каст, сбивается отменой/станом): перезаряжает барабан до {maxAmmo}/{maxAmmo} патронов Тигра " +
                   $"(под Shin (心) или F заряжает багровые патроны Savage Tigermark).\n" +
                   $"Внутренняя сила [底力]: копится от попаданий и урона до {d.InnerStrengthMax:0}, включая Shin (心) (+{d.ShinDamageReduction:0}% защиты, +{d.ShinMoveSpeedBonus:0} скорости).\n" +
                   $"Скорость Чачиху: до +{d.ChachihuMaxDamagePct:0}% к урону скиллов от доп. скорости бега свыше {d.ChachihuBaseMoveSpeed:0} (отключается при замедлении!).";
        }

        static readonly AbilityVisual LeiHengQ = new AbilityVisual
        {
            Icon = "Hud/lei_heng_q",
            Title = "Двойной Разрез — Взрыв [爆]",
            Clip = "skill_1_q1",
            Rate = 1.05f,
            DashClip = "skill_1_q1",
            DashContinuesClip = true,
            DashRate = 1.85f,
            RecoveryLock = 0.10f,
            RecoveryRate = 1.25f,
            PlayOutRate = 1.20f,
            FinishShake = 5.5f,
            FinishShakeSeconds = 0.16f,
            Describe = a => DescribeLeiHengQ(a, null),
            DescribeWithUnit = DescribeLeiHengQ,
        };

        static string DescribeLeiHengQ(Ability a, Unit u) => a is Core.LeiHengQ q
            ? $"Рывок LVL {q.EffectiveCombatLevel(u)} на {q.DashDistance:0} ({q.BlastDashDistance:0} с патроном): " +
              $"{q.DamageMultiplier:0.##}× силы атаки{LhDmg(u, q.DamageMultiplier)} маг. урона (+{q.TigermarkBonusMultiplier:0.##}× / +{q.SavageBonusMultiplier:0.##}× с патроном), " +
              $"+{q.TremorStacks} Тремора и +{q.BurnStacks}/{q.SavageBurnStacks} Ожога. Открывает повторный взмах Q2 на {q.RecastWindow:0.#} с."
            : null;

        static readonly AbilityVisual LeiHengQRecast = new AbilityVisual
        {
            Icon = "Hud/lei_heng_q2",
            Title = "Двойной Разрез: Поперечный взмах",
            Clip = "skill_1_q2",
            Rate = 1.55f,
            Tail = 0.24f,
            TailRate = 1.15f,
            PlayOutRate = 1.15f,
            Shake = 7.0f,
            ShakeSeconds = 0.18f,
            Describe = a => DescribeLeiHengQRecast(a, null),
            DescribeWithUnit = DescribeLeiHengQRecast,
        };

        static string DescribeLeiHengQRecast(Ability a, Unit u) => a is Core.LeiHengQRecast q2
            ? $"Шаг на {q2.StepDistance:0} и широкий взмах {q2.SlashAngle:0}° (радиус {q2.SlashRadius:0}, LVL {q2.EffectiveCombatLevel(u)}): " +
              $"{q2.DamageMultiplier:0.##}× силы атаки{LhDmg(u, q2.DamageMultiplier)} маг. урона (+{q2.TigermarkBonusMultiplier:0.##}× / +{q2.SavageBonusMultiplier:0.##}× с патроном). " +
              $"С патроном отбрасывает на {q2.KnockbackDistance:0}, накладывает Ожог, а с Savage — снижает маг. защиту на {q2.SavageMrShred * 100f:0}%."
            : null;

        static readonly AbilityVisual LeiHengW = new AbilityVisual
        {
            Icon = "Hud/lei_heng_w",
            Title = "Стойка Капо",
            Clip = "guard",
            Rate = 1.05f,
            Describe = a => DescribeLeiHengW(a, null),
            DescribeWithUnit = DescribeLeiHengW,
        };

        static string DescribeLeiHengW(Ability a, Unit u) => a is Core.LeiHengW w
            ? $"Направленная защита LVL {w.EffectiveCombatLevel(u)} ({w.DefenseAngle:0}°) до {w.StanceDuration:0.#} с с отражением рывков и снарядов. " +
              $"Успешный блок возвращает +{w.BlockAmmoRefund} патрона, сокращает КД W на {w.BlockCooldownRefund:0.#} с и даёт +{w.BlockInnerStrength:0} Внутренней силы. " +
              "Повторное нажатие W выполняет уклонение Крылатый Шаг."
            : null;

        static readonly AbilityVisual LeiHengWEvade = new AbilityVisual
        {
            Icon = "Hud/lei_heng_w2",
            Title = "Крылатый Шаг",
            DashClip = "evade",
            DashRate = 1.85f,
            RecoveryLock = 0.12f,
            RecoveryRate = 1.25f,
            PlayOutRate = 1.15f,
            Describe = a => DescribeLeiHengWEvade(a, null),
            DescribeWithUnit = DescribeLeiHengWEvade,
        };

        static string DescribeLeiHengWEvade(Ability a, Unit u) => a is Core.LeiHengWEvade ev
            ? $"Быстрое уклонение на {ev.DashDistance:0} с неуязвимостью к ненаправленным AoE-атакам и завершающим круговым ударом " +
              $"в радиусе {ev.CounterSlashRadius:0} на {ev.CounterDamageMultiplier:0.##}× силы атаки{LhDmg(u, ev.CounterDamageMultiplier)} маг. урона."
            : null;

        static readonly AbilityVisual LeiHengE = new AbilityVisual
        {
            Icon = "Hud/lei_heng_e",
            Title = "Тройной Разрез — Взрыв [爆]",
            Clip = "skill_2",
            Rate = 1.08f,
            Tail = 0f,
            PlayOutRate = -1f,
            Shake = 8.0f,
            ShakeSeconds = 0.20f,
            Describe = a => DescribeLeiHengE(a, null),
            DescribeWithUnit = DescribeLeiHengE,
        };

        static string DescribeLeiHengE(Ability a, Unit u) => a is Core.LeiHengE e
            ? $"Низкая стойка зажигания ({e.CastTime:0.##} с, можно доводить направление), затем 3 шага-разреза с тратой до 3 патронов: " +
              $"удары 1–2 ({e.Hit1Multiplier:0.##}× и {e.Hit2Multiplier:0.##}×{LhDmg(u, e.Hit1Multiplier + e.Hit2Multiplier)}) и восходящий реактивный удар LVL {e.Hit3CombatLevel} " +
              $"({e.Hit3Multiplier:0.##}×{LhDmg(u, e.Hit3Multiplier)}), подбрасывающий врагов и взрывающий Tremor Burst (с Savage — Tremor - Scorch)!"
            : null;

        static readonly AbilityVisual LeiHengR = new AbilityVisual
        {
            Icon = "Hud/lei_heng_r",
            Title = "Квайдао Луаньма [快刀亂麻]",
            Clip = "tanglecleaver",
            Rate = 0.95f,
            DashClip = "tanglecleaver",
            DashContinuesClip = true,
            DashRate = 1.18f,
            RecoveryLock = 0.18f,
            RecoveryRate = 1.15f,
            PlayOutRate = 1.10f,
            FinishShake = 11.5f,
            FinishShakeSeconds = 0.28f,
            Describe = a => DescribeLeiHengR(a, null),
            DescribeWithUnit = DescribeLeiHengR,
        };

        static string DescribeLeiHengR(Ability a, Unit u) => a is Core.LeiHengR r
            ? $"Прыжковый рубящий удар LVL {r.EffectiveCombatLevel(u)} на расстояние до {r.LeapRange:0}: приземление в радиусе {r.SlamRadius:0} наносит " +
              $"{r.DamageMultiplier:0.##}× силы атаки{LhDmg(u, r.DamageMultiplier)} маг. урона (+{r.TigermarkBonusMultiplier:0.##}× / +{r.SavageBonusMultiplier:0.##}× с патроном), " +
              $"накладывает +{r.TremorStacks} Тремора, Ожог, замедление {r.SlowPercent:0}% и мгновенно детонирует Tremor Burst (с Savage — Tremor - Scorch)."
            : null;

        static readonly AbilityVisual LeiHengF = new AbilityVisual
        {
            Icon = "Hud/lei_heng_f",
            Title = "Неукротимый дух: Чачиху",
            Clip = "guard",
            Rate = 1.45f,
            Tail = 0.16f,
            PlayOutRate = 1.20f,
            Shake = 6.5f,
            ShakeSeconds = 0.18f,
            Describe = a => DescribeLeiHengF(a, null),
            DescribeWithUnit = DescribeLeiHengF,
        };

        static string DescribeLeiHengF(Ability a, Unit u) => a is Core.LeiHengF f
            ? $"Мгновенно заряжает полный барабан багровых патронов Savage Tigermark, даёт +{f.InnerStrengthGain:0} Внутренней силы и +{f.BonusMoveSpeed:0} скорости на {f.Duration:0.#} с. " +
              $"Вешает на ближайшего/выбранного врага в радиусе {f.PreyRadius:0} неразвеиваемую метку «Добыча» (обзор, +{f.PreyDamageAmpPct:0}% входящего урона и 35% чип-урона + Ожог сквозь блок!)."
            : null;

        static readonly AbilityVisual LeiHengBlastVault = new AbilityVisual
        {
            Icon = "Hud/lei_heng_t",
            Title = "Реактивный отскок",
            DashClip = "evade",
            DashRate = 1.75f,
            RecoveryLock = 0.08f,
            PlayOutRate = 1.20f,
            Shake = 6.0f,
            ShakeSeconds = 0.16f,
            Describe = a => DescribeLeiHengT(a, null),
            DescribeWithUnit = DescribeLeiHengT,
        };

        static string DescribeLeiHengT(Ability a, Unit u) => a is Core.LeiHengBlastVault t
            ? $"Талант Реактивный отскок: выстрел назад конусом {t.ConeAngle:0}° ({t.ConeRadius:0} u, {t.DamageMultiplier:0.##}× силы атаки{LhDmg(u, t.DamageMultiplier)} маг. урона, " +
              $"+{t.BurnStacks} Ожога и замедление {t.SlowPercent:0}% на {t.SlowDuration:0.#} с) с отскоком на {t.VaultDistance:0} к курсору."
            : null;

        static readonly AbilityVisual LeiHengCombo = new AbilityVisual
        {
            Icon = "Hud/lei_heng_g",
            Title = "Безупречный Шквал Истребителя Тигров [超絕猛虎殺擊亂斬]",
            UnavailableStatus = "НУЖНА РЕЛИКВИЯ",
            Clip = "skill_3",
            Rate = 0.68f,
            Shake = 14.0f,
            ShakeSeconds = 0.35f,
            Describe = a => DescribeLeiHengCombo(a, null),
            DescribeWithUnit = DescribeLeiHengCombo,
        };

        static string DescribeLeiHengCombo(Ability a, Unit u) => a is Core.LeiHengCombo g
            ? $"Требует реликвию (1× за раунд). Зажигает 1 кольцо Манг (望) на клинке ({g.CastTime:0.##} с), заряжает полный барабан Savage Tigermark и совершает рывок LVL {g.CombatLevel} на {g.RushDistance:0}. " +
              $"При попадании по герою проводит {g.PassCount} стремительных багровых разрезов по {g.PassDamageMultiplier:0.##}×{LhDmg(u, g.PassDamageMultiplier)} (оставляя цель на ≥1 HP), " +
              $"входит в повторную стойку зажигания ({g.ReIgniteDuration:0.##} с) и обрушивает 6-й воздушный удар на {g.FinisherDamageMultiplier:0.##}×{LhDmg(u, g.FinisherDamageMultiplier)} с детонацией Tremor - Scorch!"
            : null;
    }
}
