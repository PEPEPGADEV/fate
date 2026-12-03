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
            ? $"Удар перед Икки на {q.HitRadius:0}: ловкость × {q.DamageMultiplier:0.##}{Dmg(u, q.DamageMultiplier)} урона, оглушение {q.StunDuration:0.##} с " +
              "и отталкивание. Направление — по взгляду героя."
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
            ? $"Защитная стойка {w.CastTimeFor(u ?? default):0.##} с, затем рывок на {w.DashDistance:0} вперёд: ловкость × {w.DamageMultiplier:0.##}{Dmg(u, w.DamageMultiplier)} " +
              $"и оглушение {w.StunDuration:0.##} с. Парирование в стойке разворачивает рывок на атакующего, LVL +1."
            : null;

        // ikki_e.lua: no cast animation (ACT_DOTA_DISABLED, no CustomCastVisual); the marker draws ikki_e_main.
        // shortcut: WC3's ghost clone running the line is not drawn.
        static readonly AbilityVisual IkkiE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Метка",
            Describe = a => a is Core.IkkiE e
                ? $"Метка летит к курсору на {e.ProjectileDistance + e.SlowSpeed * e.SlowDuration:0}, Икки невидим {e.InvisibilityDuration:0.##} с. " +
                  "Пока метка летит, нажмите E ещё раз, чтобы прыгнуть к ней и ударить."
                : null,
            ProjectileEffect = "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf",
            ExecuteSound = "YH-E",
        };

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
            ? $"Икки появляется на метке и бьёт вокруг клинка на {ee.HitRadius:0}: ловкость × {ee.DamageMultiplier:0.##}{Dmg(u, ee.DamageMultiplier)} " +
              $"и оглушение {ee.StunDuration:0.##} с. Защита врага того же LVL блокирует удар."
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

        static string DescribeIkkiF(Ability a, Unit u) => a is Core.IkkiF f
            ? $"Раз за раунд. Стойка {f.CastTime:0.##} с, затем на {f.EffectiveDuration(u):0} с: +{f.EffectiveBonusAgility(u):0} ловкости, скорость {f.MoveSpeed:0}, " +
              $"LVL способностей +{f.LevelBonus}, быстрее Q, W и E. {AttackMoveHint()} — блинк до {f.TeleportRange:0} к курсору " +
              $"раз в {f.TeleportCooldown:0} с; попадание Q сразу перезаряжает блинк."
            : null;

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
            ? $"Подготовка {Core.IkkiFF.WindupDuration:0.##} с с движением вперёд и защитой от ненаправленных эффектов; затем рывок на {f.Distance:0} к курсору со скоростью {f.Speed:0}. " +
              $"Каждому врагу на пути: ловкость × {f.DamageMultiplier:0.##}{Dmg(u, f.DamageMultiplier)} + {f.LostHealthPercent:0}% недостающего здоровья Икки. Расходует Шуру. " +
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
            CastSound = "YH-G",
            Describe = a => a is Core.IkkiCombo g
                ? $"Требует активную Шуру (F) и обновляет её длительность. Каст {g.CastTime:0.#} с с иммунитетом к контролю и отталкиванием врагов в радиусе {g.PushRadius:0}. " +
                  $"Затем на {g.BuffDuration:0} с замедляет время для всех остальных до {g.MaxSlowPct:0}% (пропорционально потерянному HP Икки), тратит {g.HealthLossPctPerSecond:0.#}% макс. HP/с (до 1 HP) и отключает лечение. " +
                  "Попадание Q сокращает КД остальных способностей на 3 с. По окончании снимает Шуру."
                : null,
        };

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
            ? $"Подготовка {t.CastTime:0.##} с: враги в секторе {t.HitAngle:0}° радиусом {t.HitRadius:0} теряют {t.MoveSlowPercent:0}% скорости движения и {t.TurnSlowPercent:0}% скорости поворота на {t.SlowDuration:0.##} с. " +
              $"Затем замах {Core.IkkiT.Windup:0.##} с и удар через {Core.IkkiT.HitDelay:0.##} с: ловкость × {t.DamageMultiplier:0.##}{Dmg(u, t.DamageMultiplier)}, стан {t.StunDuration:0.##} с и фронтальная защита. " +
              $"Через секунду выжившие получают ловкость × {t.SecondDamageMultiplier:0.##}{Dmg(u, t.SecondDamageMultiplier)} и стан {t.SecondStunDuration:0.##} с. Оба удара обходят защиту. " +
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
            Describe = a => a is Core.IkkiD d
                ? $"Пассивно: первый вражеский рывок или снаряд в радиусе {d.Radius:0} замедляется на {d.SlowPercent:0}% на {d.SlowDuration:0.##} с. Базовый LVL способностей Икки — 1 (F-F — LVL 3, маркер E — LVL 0)."
                : null,
        };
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
            Describe = a => a is IkkiBookDash bd
                ? $"Рывок вперёд на {bd.Distance:0}. Повторный Q останавливает рывок, закрывает книгу и запускает обычный Q, сбрасывая его перезарядку."
                : null,
        };
        static readonly AbilityVisual IkkiRW = new AbilityVisual
        {
            Icon = "Hud/ikki_rw",
            Title = "Отступление",
            DashClip = "spell_ready",
            DashSound = "YH-R-W",
            Describe = a => a is IkkiBookDash bd
                ? $"Рывок назад на {bd.Distance:0} с ускорением. Удары по площади не попадают. Отражает рывки и снаряды своего LVL и ниже; равный LVL завершает отступление."
                : null,
        };
        static readonly AbilityVisual IkkiRE = new AbilityVisual
        {
            Icon = "Hud/ikki_re",
            Title = "Сближение",
            DashClip = "walk",
            DashSound = "YH-R-Q",
            Describe = a => a is IkkiBookDash bd
                ? $"Преследующий рывок к выбранному герою в радиусе {bd.CastRange:0}, без урона. Закрывает книгу, сбрасывает обычный Q и даёт невидимость на {bd.InvisibilityDuration:0.##} с."
                : null,
        };

    }
}
