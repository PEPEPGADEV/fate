using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        // Staging from WC3 Trig_YH_Q: attack 2 at 1.25 from the cast, held through the 0.14 s pause, then
        // at rate 1 until an order (SetUnitTimeScale 1 at unpause); camera shake 10.5 for 0.3 s; ikki_slash.
        static readonly AbilityVisual IkkiQ = new AbilityVisual
        {
            Icon = "Hud/ikki_q",
            Title = "Удар",
            Describe = a => DescribeIkkiQ(a, null),
            DescribeWithUnit = DescribeIkkiQ,
            Clip = "attack_2",
            Rate = 1.25f,
            Tail = Core.IkkiQ.PostCastLock,
            PlayOutRate = 1f,
            Shake = 10.5f,
            ShakeSeconds = 0.3f,
            Effect = Slash,
            SetControlPoints = SlashPoints(0f),
            ExecuteSound = "YH-Q",
        };
        static string DescribeIkkiQ(Ability a, Unit u) => a is Core.IkkiQ q
            ? $"Удар перед Икки на {q.EffectiveHitRadius(u):0}: ловкость × {q.EffectiveDamageMultiplier(u):0.###}{Dmg(u, q.EffectiveDamageMultiplier(u))} {(IkkiTalents.HasBladeParry(u) ? "чистого" : "магического")} урона, " +
              $"оглушение {q.StunDuration:0.##} с, отталкивание и короткое фронтальное парирование. Направление — {(IkkiTalents.HasEternalShura(u) ? "по клику" : "по взгляду героя")}." +
              (IkkiTalents.HasBladeParry(u) ? " Успешное парирование сбрасывает КД Q." : "")
            : null;

        // Staging from WC3 Trig_YH_W: spell ready at 1.5 for the 0.40 s stance, spell two at 2 for the dash.
        // ikki_w.lua: spell_ready for the stance (no keep_on_complete: CustomCastVisual stops it when the cast
        // ends, so its duration's recovery part never plays); at the dash, ikki_w_maybe following
        // Ikki and spell_two, frozen after ANIMATION_FREEZE_DELAY 0.2 s of the dash; a dash that
        // completed or hit resumes it at 1.5 (WC3 Trig_YH_W_Duang) and plays it on until an order, with
        // ikki_slash and a camera shake of 8.5 for 0.3 s; a hit adds ikki_w_hit. Any other end drops the clip.
        static readonly AbilityVisual IkkiW = new AbilityVisual
        {
            Icon = "Hud/ikki_w",
            Title = "Рывок",
            Describe = a => DescribeIkkiW(a, null),
            DescribeWithUnit = DescribeIkkiW,
            Clip = "spell_ready",
            Rate = 1.5f,
            Effect = "particles/main/heroes/ikki/ikki_w/ikki_w_maybe.vpcf",
            EffectFollows = true,
            DashClip = "spell_two",
            DashRate = 2f,
            DashFreezeAt = 0.2f,
            RecoveryRate = 1.5f,
            RecoveryLock = Core.IkkiW.PostCastLock,
            PlayOutRate = 1.5f,
            FinishShake = 8.5f,
            FinishShakeSeconds = 0.3f,
            HitEffect = "particles/main/heroes/ikki/ikki_w/ikki_w_hit.vpcf",
            FinishEffect = Slash,
            SetFinishControlPoints = SlashPoints(0.1f),
            DashSound = "ikki_W",
            FinishSound = "YH-Q",
        };
        static string DescribeIkkiW(Ability a, Unit u) => a is Core.IkkiW w
            ? $"Защитная стойка {w.CastTimeFor(u ?? default):0.##} с, затем рывок на {w.EffectiveDashDistance(u):0} вперёд: ловкость × {w.EffectiveDamageMultiplier(u):0.###}{Dmg(u, w.EffectiveDamageMultiplier(u))} " +
              $"и оглушение {w.StunDuration:0.##} с." +
              (IkkiTalents.HasBladeParry(u) ? " Парирование в стойке разворачивает рывок на атакующего (LVL +1) и сбрасывает КД Q." : "")
            : null;

        // ikki_e.lua: no cast animation (ACT_DOTA_DISABLED, no CustomCastVisual); the marker draws ikki_e_main.
        // shortcut: WC3's ghost clone running the line is not drawn.
        static readonly AbilityVisual IkkiE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Метка",
            Describe = a => DescribeIkkiE(a, null),
            DescribeWithUnit = DescribeIkkiE,
            ProjectileEffect = "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf",
            ExecuteSound = "YH-E",
        };
        static string DescribeIkkiE(Ability a, Unit u) => a is Core.IkkiE e
            ? $"Метка летит к курсору на {e.ProjectileDistance + e.SlowSpeed * e.SlowDuration:0}, Икки невидим {e.EffectiveInvisibilityDuration(u):0.##} с. " +
              "Пока метка летит, нажмите E ещё раз, чтобы прыгнуть к ней и ударить."
            : null;

        // Staging from WC3 Trig_YH_E2: animation at 1.5 from the landing, strike at 0.28 with a camera shake
        // of 8.5 for 0.4 s, pause to 0.40, the clip runs on (no time scale reset). Clip spell_four and the
        // ikki_e_hit burst from ikki_e.lua; the burst sits at the strike centre (Lua: the sword attachment).
        // shortcut: WC3's afterimage at the landing is not drawn.
        static readonly AbilityVisual IkkiEE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Прыжок",
            Describe = a => DescribeIkkiEE(a, null),
            DescribeWithUnit = DescribeIkkiEE,
            Clip = "spell_four",
            Rate = 1.5f,
            Tail = Core.IkkiEE.PostCastLock,
            PlayOutRate = 1.5f,
            Shake = 8.5f,
            ShakeSeconds = 0.4f,
            Effect = "particles/main/heroes/ikki/ikki_e/ikki_e_hit.vpcf",
            EffectAhead = Core.IkkiEE.StrikeOffset,
            CastSound = "YH-E2",
            ExecuteSound = "YH-Q",
        };
        static string DescribeIkkiEE(Ability a, Unit u) => a is Core.IkkiEE ee
            ? $"Икки появляется на метке и бьёт вокруг клинка на {ee.HitRadius:0}: ловкость × {ee.EffectiveDamageMultiplier(u):0.###}{Dmg(u, ee.EffectiveDamageMultiplier(u))} " +
              $"и оглушение {ee.StunDuration:0.##} с. Защита врага того же LVL блокирует удар." +
              (IkkiTalents.HasBladeParry(u) ? " Стойка при приземлении парирует входящие атаки и сбрасывает КД Q." : "")
            : null;

        // Staging from WC3 Trig_YH_F & Trig_YH_F_Duang: paused 1.5 s in the stance (Dota clip spell_channel at 1)
        // with supershinythingy.mdx on the right hand, then camera noise 30 for 0.7 s, bbb/tx_white2/ldqs_tx ground
        // bursts, AvengerMissile.mdx on both hands and 0.20 s moving hero afterimages while the buff lasts, and
        // bbb/white-qiquan bursts at departure on each attack-move blink.
        // shortcut: WC3's end-of-buff 0.5 s pause and cripple are a mechanic the Dota copy dropped; not staged.
        static readonly AbilityVisual IkkiF = new AbilityVisual
        {
            Icon = "Hud/ikki_f",
            Title = "Шура",
            Describe = a => DescribeIkkiF(a, null),
            DescribeWithUnit = DescribeIkkiF,
            Clip = "spell_channel",
            Rate = 1f,
            Shake = 30f,
            ShakeSeconds = 0.7f,
            ExecuteSound = "ikki_F",
            BlinkSound = "YY-EXG",
        };
        static string AttackMoveHint()
        {
            string k = GameSettings.Current.GetActionBind(ActionBinding.AttackMove).FormatShort();
            if (string.IsNullOrEmpty(k)) k = "A";
            return GameSettings.Current.GetEffectiveAttackMoveCastMode() == CastMode.Normal ? $"{k} + ЛКМ" : k;
        }

        static string DescribeIkkiF(Ability a, Unit u)
        {
            if (!(a is Core.IkkiF f)) return null;
            string blinkReset = IkkiTalents.HasShuraMastery(u) ? "Q, W, E2 или T" : "Q";
            float blinkRange = f.EffectiveTeleportRange(u);
            float blinkCd = f.EffectiveTeleportCooldown(u);
            if (IkkiTalents.HasEternalShura(u))
                return $"Пассивно (podpivas mode, активна всегда): +{f.EffectiveBonusAgility(u):0} ловкости, скорость {f.EffectiveMoveSpeed(u):0}, " +
                       $"LVL способностей +{f.LevelBonus}, быстрее Q, W и E; Q, W, T и R→Q направляются на клик. {AttackMoveHint()} — блинк до {blinkRange:0} к курсору " +
                       $"раз в {blinkCd:0.#} с; попадание {blinkReset} сразу перезаряжает блинк.";
            if (IkkiTalents.HasCursedShura(u))
                return $"Автоматически активируется (нельзя отменить) в начале каждого раунда и действует до конца раунда: " +
                       $"+{IkkiTalents.CursedShuraAllStatsBonus:0.#} ко всем статам (+{f.EffectiveBonusAgility(u) + IkkiTalents.CursedShuraAllStatsBonus:0.#} ловкости), скорость {f.EffectiveMoveSpeed(u):0.#}, " +
                       $"LVL +{f.LevelBonus + IkkiTalents.CursedShuraLevelBonus} (+{IkkiTalents.CursedShuraLevelBonus} к F-F), каст всех умений −{IkkiTalents.CursedShuraCastReduction:0.#} с. " +
                       $"Запрещает лечение, отнимает {IkkiTalents.CursedShuraHpDrainPct * 100f:0.###}% тек. HP/с и накладывает неразвеиваемый дебафф: −{IkkiTalents.CursedShuraStatsDrainPerStack:0.####} ко всем статам, −{IkkiTalents.CursedShuraMoveSpeedDrainPerStack:0.###} скорости и −{IkkiTalents.CursedShuraDashSlowPctPerStack:0.###}% скорости рывков/с, а каждые {IkkiTalents.CursedShuraCastPenaltyIntervalStacks} с увеличивает время каста не-комбо способностей с ненулевым кастом на +{IkkiTalents.CursedShuraCastPenaltyStep:0.#####} с. {AttackMoveHint()} — блинк до {blinkRange:0} " +
                       $"раз в {blinkCd:0.#} с; попадание {blinkReset} перезаряжает блинк.";
            return $"Раз за раунд. Стойка {f.CastTime:0.##} с, затем на {f.EffectiveDuration(u):0} с: +{f.EffectiveBonusAgility(u):0} ловкости, скорость {f.EffectiveMoveSpeed(u):0}, " +
                   $"LVL способностей +{f.LevelBonus}, быстрее Q, W и E. {AttackMoveHint()} — блинк до {blinkRange:0} к курсору " +
                   $"раз в {blinkCd:0.#} с; попадание {blinkReset} сразу перезаряжает блинк.";
        }

        public const string IkkiFCastHandEffect = "war3mapimported/supershinythingy.mdx";
        public const string IkkiFBurstBbbEffect = "war3mapimported/bbb.mdx";
        public const string IkkiFBurstWhiteEffect = "war3mapimported/tx_white2.mdx";
        public const string IkkiFBurstEruptEffect = "war3mapimported/ldqs_tx.mdx";
        public const string IkkiFHandEffect = "abilities/weapons/avengermissile/avengermissile.mdx";
        public const string IkkiFBlinkRingEffect = "war3mapimported/white-qiquan.mdx";

        static readonly AbilityVisual IkkiFF = new AbilityVisual
        {
            Icon = "Hud/ikki_f2",
            Title = "Последний рывок",
            Describe = a => DescribeIkkiFF(a, null),
            DescribeWithUnit = DescribeIkkiFF,
        };
        static string DescribeIkkiFF(Ability a, Unit u) => a is Core.IkkiFF f
            ? $"Подготовка {Core.IkkiFF.WindupDuration:0.##} с с движением вперёд и защитой от ненаправленных эффектов; затем рывок на {f.Distance:0} к курсору со скоростью {f.Speed:0} (при касте с ≤ {Core.IkkiFF.PassThroughHealthFraction * 100f:0}% HP проходит сквозь препятствия). " +
              $"Каждому врагу на пути: ловкость × {f.DamageMultiplier:0.##}{Dmg(u, f.DamageMultiplier)} + {f.LostHealthPercent:0.#}% недостающего здоровья Икки. Расходует Шуру. " +
              $"Промах: потеря {f.MissHealthPercent:0}% текущего здоровья (минимум 1 HP) и оглушение {f.MissStunDuration:0.##} с."
            : null;

        public const string IkkiFFSwordEffect = "particles/main/heroes/ikki/ikki_f/ikki_f_pin_rays.vpcf";
        public const string IkkiFFLaunchWaveEffect = "war3mapimported/chongfeng2.mdx";
        // WC3 Trig_YH_F2_Duang: midpoint flash (zhanji-blue-shu, scale 0.75, z 155) + lingering core (zhanji-blueX-shu, scale 3.25, z 125).
        public const string IkkiFFBeamFlashEffect = "war3mapimported/zhanji-blue-shu.mdx";
        public const string IkkiFFBeamCoreEffect = "war3mapimported/zhanji-bluex-shu.mdx";
        // WC3 Trig_YH_F2_Duang2: QQQQQ on chest + bloodex2 (scale 2, z 150) on hit, then kuriyamaq on chest after 0.24 s.
        public const string IkkiFFHitSlashEffect = "war3mapimported/qqqqq.mdx";
        public const string IkkiFFHitBloodEffect = "war3mapimported/bloodex2.mdx";
        public const string IkkiFFHitBurstEffect = "war3mapimported/kuriyamaq.mdx";
        public const string IkkiComboRingsEffect = "particles/main/heroes/ikki/ikki_g/ikki_g_rings2.vpcf";
        public const string IkkiComboRedOverlayEffect = "particles/main/heroes/ikki/ikki_g/ikki_g_red_overlay.vpcf";

        static readonly AbilityVisual IkkiCombo = new AbilityVisual
        {
            Icon = "Hud/ikki_g",
            Title = "Итто Шура",
            UnavailableStatus = "нужна F",
            RejectReason = (_, own, _, _) => CombatBoostModifier.Of(own) == null ? "НУЖНА ШУРА (F)" : null,
            Clip = "spell_channel",
            Rate = 1f,
            Describe = a => DescribeIkkiCombo(a, null),
            DescribeWithUnit = DescribeIkkiCombo,
        };
        static string DescribeIkkiCombo(Ability a, Unit u) => a is Core.IkkiCombo g
            ? $"Требует активную Шуру (F) и обновляет её длительность. Каст {g.CastTime:0.#} с с иммунитетом к контролю и отталкиванием врагов в радиусе {g.PushRadius:0}. " +
              $"Затем на {g.BuffDuration:0} с замедляет время для всех остальных до {Core.IkkiCombo.SlowCapFor(u):0}% (пропорционально потерянному HP Икки; до {Core.IkkiCombo.CursedShuraSlowCap:0}% с талантом «Итто Расэцу»), тратит {g.HealthLossPctPerSecond:0.#}% макс. HP/с (до 1 HP) и отключает лечение. " +
              "Попадание Q сокращает КД остальных способностей на 3 с. По окончании снимает Шуру."
            : null;

        static readonly AbilityVisual IkkiT = new AbilityVisual
        {
            Icon = "Hud/ikki_t",
            Title = "Тяжёлый удар",
            Clip = "spell_channel_one",
            Rate = 0.75f,
            Describe = a => DescribeIkkiT(a, null),
            DescribeWithUnit = DescribeIkkiT,
        };
        static string DescribeIkkiT(Ability a, Unit u) => a is Core.IkkiT t
            ? $"Подготовка {t.CastTimeFor(u):0.##} с: враги в секторе {t.HitAngle:0}° радиусом {t.HitRadius:0} теряют {t.MoveSlowPercent:0}% скорости движения и {t.TurnSlowPercent:0}% скорости поворота на {t.SlowDuration:0.##} с. " +
              (IkkiTalents.HasPhantomStrike(u)
                  ? $"Повторное нажатие T отпускает досрочно: сразу телепортирует Икки за спину ближайшего врага ({Core.IkkiT.TeleportBehindDistance:0}) в текущем радиусе зарядки (до {Core.IkkiT.MaxTeleportSearchRadius:0}) и мгновенно бьёт без замаха: ловкость × {t.DamageMultiplier:0.###}{Dmg(u, t.DamageMultiplier)}, стан {t.StunDuration:0.##} с и фронтальная {(IkkiTalents.HasBladeParry(u) ? "стойка парирования" : "защита")}. "
                  : $"Замах {Core.IkkiT.Windup:0.##} с и удар через {Core.IkkiT.HitDelay:0.##} с: ловкость × {t.DamageMultiplier:0.###}{Dmg(u, t.DamageMultiplier)}, стан {t.StunDuration:0.##} с и фронтальная {(IkkiTalents.HasBladeParry(u) ? "стойка парирования" : "защита")}. ") +
              $"Через секунду выжившие получают ловкость × {t.SecondDamageMultiplier:0.###}{Dmg(u, t.SecondDamageMultiplier)} и стан {t.SecondStunDuration:0.##} с. Оба удара обходят защиту. " +
              $"Вражеский каст в радиусе {t.ReactionRadius:0} мгновенно вызывает удар."
            : null;

        // WC3 Trig_YH_T / Trig_YH_T2: cast ring + vortex, strike flash + orange slash, chest impacts (plus shared QQQQQ & kuriyamaq).
        public const string IkkiTCastRingEffect = "war3mapimported/sprint_cast_base.mdx";
        public const string IkkiTCastVortexEffect = "war3mapimported/az_airfloww12.mdx";
        public const string IkkiTStrikeBurstEffect = "war3mapimported/tx_white1.mdx";
        public const string IkkiTStrikeSlashEffect = "war3mapimported/rb7 orange.mdx";
        public const string IkkiTFirstHitBloodEffect = "abilities/spells/other/stampede/stampedemissiledeath.mdx";

        static readonly AbilityVisual IkkiD = new AbilityVisual
        {
            Icon = "Hud/ikki_d",
            Title = "Первый уровень",
            Describe = a => DescribeIkkiD(a, null),
            DescribeWithUnit = DescribeIkkiD,
        };
        static string DescribeIkkiD(Ability a, Unit u) => a is Core.IkkiD d
            ? $"Пассивно (КД {d.EffectivePassiveCooldown(u):0} с): первый вражеский рывок или снаряд в радиусе {d.EffectiveRadius(u):0} замедляется на {d.SlowPercent:0}% на {d.EffectiveSlowDuration(u):0.##} с. " +
              (IkkiTalents.HasPhantomStrike(u)
                  ? $"Активно (КД {d.ActiveCooldown:0} с, независимо от пассивки): на {d.ActiveDuration:0.##} с убирает КД срабатываний (−{d.ActiveProcReduction:0.##} с за каждый прок). "
                  : "") +
              "Базовый LVL способностей Икки — 1 (F-F — LVL 3, маркер E — LVL 0)."
            : null;
        public const string IkkiDRingEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring_always.vpcf";
        public const string IkkiDProcEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring.vpcf";

        static readonly AbilityVisual IkkiR = new AbilityVisual
        {
            Icon = "Hud/ikki_r",
            Title = "Книга",
            Describe = _ => "R открывает и закрывает книгу: Q — рывок вперёд, W — отступление с отражением, E — сближение к герою под курсором. F и T остаются доступными.",
        };
        static readonly AbilityVisual IkkiRQ = new AbilityVisual
        {
            Icon = "Hud/ikki_rq",
            Title = "Вперёд",
            DashClip = "spell_one",
            DashSound = "YH-R-Q",
            Describe = a => DescribeIkkiRQ(a, null),
            DescribeWithUnit = DescribeIkkiRQ,
        };
        static string DescribeIkkiRQ(Ability a, Unit u) => a is IkkiBookDash bd
            ? $"Рывок вперёд на {bd.EffectiveDashDistance(u):0}." +
              (IkkiTalents.HasBookMastery(u) ? $" Даёт невидимость на {bd.InvisibilityDuration:0.##} с." : "") +
              " Повторный Q останавливает рывок, закрывает книгу и запускает обычный Q, сбрасывая его перезарядку."
            : null;
        static readonly AbilityVisual IkkiRW = new AbilityVisual
        {
            Icon = "Hud/ikki_rw",
            Title = "Отступление",
            DashClip = "spell_ready",
            DashSound = "YH-R-W",
            Describe = a => DescribeIkkiRW(a, null),
            DescribeWithUnit = DescribeIkkiRW,
        };
        static string DescribeIkkiRW(Ability a, Unit u) => a is IkkiBookDash bd
            ? $"Рывок назад на {bd.EffectiveDashDistance(u):0} с ускорением. Удары по площади не попадают. Отражает рывки и снаряды своего LVL и ниже; равный LVL завершает отступление."
            : null;
        static readonly AbilityVisual IkkiRE = new AbilityVisual
        {
            Icon = "Hud/ikki_re",
            Title = "Сближение",
            DashClip = "walk",
            ExecuteSound = "YH-R-Q",
            Describe = a => DescribeIkkiRE(a, null),
            DescribeWithUnit = DescribeIkkiRE,
        };
        static string DescribeIkkiRE(Ability a, Unit u) => a is IkkiBookDash bd
            ? $"Преследующий рывок к выбранному герою в радиусе {bd.EffectiveCastRange(u):0}, без урона. Закрывает книгу и сбрасывает обычный Q." +
              (IkkiTalents.HasBookMastery(u) ? $" Даёт невидимость на {bd.InvisibilityDuration:0.##} с." : "")
            : null;

    }
}
