using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        // Combat Boost staging from WC3 (B00A branches): Q at 1.5 with a 0.12 s pause (Trig_YH_Q); W's dash
        // end resumes at 2 with a 0.06 s pause (Trig_YH_W_Duang); E2 at 1.75 (Trig_YH_E2).
        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_q",
            Title = "Громовой рывок",
            Describe = a => DescribeZenitsuQ(a, null),
            DescribeWithUnit = DescribeZenitsuQ,
            DashSound = "Zenitsu/zenitsu_q",
            DashSoundAlt = "Zenitsu/zenitsu_q2",
        };
        static string DescribeZenitsuQ(Ability a, Unit u) => a is Core.ZenitsuQ q
            ? $"Q выбирает направление и начинает зарядку до {q.CastTime:0.##} с; повторное Q выпускает рывок досрочно. Дальность до {q.Distance:0}. " +
              $"Заряд повышает скорость {q.MinSpeed:0}–{q.MaxSpeed:0}, урон {q.MinDamageMultiplier:0.##}–{q.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, q.MinDamageMultiplier, q.MaxDamageMultiplier)}, LVL и оглушение до {q.MaxStunDuration:0.##} с. " +
              "От 1 ед. заряда ставит метки D. Полный заряд даёт чистый урон и защиту от ударов по площади."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuW = new AbilityVisual
        {
            Icon = "Hud/zenitsu_w",
            Title = "Громовой зигзаг",
            DashSound = "Zenitsu/zenitsu_w",
            Describe = a => DescribeZenitsuW(a, null),
            DescribeWithUnit = DescribeZenitsuW,
        };
        static string DescribeZenitsuW(Ability a, Unit u) => a is Core.ZenitsuW w
            ? $"Удерживайте W для прицеливания и отпустите для зарядки до {w.CastTime:0.##} с; повторное W выпускает зигзаг досрочно. " +
              $"Заряд даёт до {w.MaxJumps} прыжков, дальность {w.MinDistance:0}–{w.Distance:0}, урон {w.MinDamageMultiplier:0.##}–{w.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, w.MinDamageMultiplier, w.MaxDamageMultiplier)} " +
              $"(+{w.DamagePerJump:0.##} × ЛОВ за прыжок) и оглушение до {w.MaxStunDuration:0.##} с. От 1 ед. ставит метки D; полный заряд — чистый урон."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuE = new AbilityVisual
        {
            Icon = "Hud/zenitsu_e",
            Title = "Громовой подброс",
            Describe = a => DescribeZenitsuE(a, null),
            DescribeWithUnit = DescribeZenitsuE,
        };
        static string DescribeZenitsuE(Ability a, Unit u) => a is Core.ZenitsuE e
            ? $"Зарядка до {e.CastTime:0.##} с по направлению; повторное E выпускает рывок на {e.Distance:0}. " +
              $"Урон {e.MinDamageMultiplier:0.##}–{e.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, e.MinDamageMultiplier, e.MaxDamageMultiplier)}, стан {e.MinStunDuration:0.##}–{e.MaxStunDuration:0.##} с. " +
              $"Полный заряд тащит и подбрасывает первого врага на {Core.ZenitsuE.AirDuration:0.##} с, нанося при приземлении {e.LandingDamageMultiplier:0.##} × ЛОВ{Dmg(u, e.LandingDamageMultiplier)} чистого урона и взрывая метку D."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuR = new AbilityVisual
        {
            Icon = "Hud/zenitsu_r",
            Title = "Громовой запуск",
            DashSound = "Zenitsu/zenitsu_R",
            Describe = a => DescribeZenitsuR(a, null),
            DescribeWithUnit = DescribeZenitsuR,
        };
        static string DescribeZenitsuR(Ability a, Unit u) => a is Core.ZenitsuR r
            ? $"Зарядка до {r.CastTime:0.##} с из запаса D; повторное R выпускает рывок на {r.Distance:0}. " +
              $"Урон {r.MinDamageMultiplier:0.##}–{r.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, r.MinDamageMultiplier, r.MaxDamageMultiplier)}. " +
              $"От {r.KnockupCharge:0.##} заряда подбрасывает первого врага, заходит за спину и вторым рывком оглушает всех на пути на {r.FinalStun:0.##} с, ставя метки D. Полный заряд — чистый урон."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuT = new AbilityVisual
        {
            Icon = "Hud/zenitsu_t",
            Title = "Громовой танец",
            Describe = a => DescribeZenitsuT(a, null),
            DescribeWithUnit = DescribeZenitsuT,
        };
        static string DescribeZenitsuT(Ability a, Unit u) => a is Core.ZenitsuT t
            ? $"Выбор врага в радиусе {t.CastRange:0}, заряд до {t.CastTime:0.#} с (повторная T выпускает). " +
              $"От {t.PulseStart:0.#} заряда каждые {t.PulseInterval:0.##} с бьёт вокруг на {t.PulseDamage:0.##} × ЛОВ{Dmg(u, t.PulseDamage)}. " +
              $"Вблизи ({t.CloseRange:0}): 4–8 проходов по {t.InitialDamage:0.##} × ЛОВ{Dmg(u, t.InitialDamage)} и финал 3 × ЛОВ{Dmg(u, 3f)} от {t.ChargedTime:0.#} заряда. " +
              $"Издалека: рывок на {t.FinalRange:0} с уроном {t.MinDamageMultiplier:0.##}–{t.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, t.MinDamageMultiplier, t.MaxDamageMultiplier)}."
            : null;

        static readonly AbilityVisual ZenitsuD = new AbilityVisual
        {
            Icon = "Hud/zenitsu_d",
            Title = "Громовое добивание",
            Clip = "spell7",
            CastSound = "Zenitsu/zenitsu_D",
            Describe = a => DescribeZenitsuD(a, null),
            DescribeWithUnit = DescribeZenitsuD,
        };
        static string DescribeZenitsuD(Ability a, Unit u) => a is Core.ZenitsuD d
            ? $"Активно (раз за раунд): за {d.CastTime:0.##} с пополняет запас на {d.ChargeGain:0.##} заряда (макс. {d.MaxCharge:0}).\n\n" +
              $"Пассивно: попадания Q, W, E, F и финала R с зарядом от {d.MarkMinCharge:0.##} ставят метки. Через {Core.ZenitsuD.FinisherDelay:0.##} с после рывка они взрываются: " +
              $"{d.DamageMultiplier:0.##} × ЛОВ{Dmg(u, d.DamageMultiplier)} магического урона, стан {d.StunDuration:0.##} с и +{d.EffectiveMarkChargeGain(u):0.#} заряда."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuF = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f",
            Title = "Божественная скорость",
            Describe = a => DescribeZenitsuF(a, null),
            DescribeWithUnit = DescribeZenitsuF,
        };
        static string DescribeZenitsuF(Ability a, Unit u) => a is Core.ZenitsuF f
            ? $"Зарядка до {f.CastTime:0.##} с (до {f.MaxCharge:0} заряда с учётом запаса D). " +
              $"Q добавляет точку маршрута (до {f.MaxSegments} отрезков по {f.RouteRange:0}), W выпускает маршрут. ПКМ отменяет и возвращает запас. " +
              $"Рывок LVL 3: скорость {f.MinSpeed:0}–{f.MaxSpeed:0}, урон до {f.DamageMultiplier:0.##} × ЛОВ{Dmg(u, f.DamageMultiplier)}, стан {f.MinStun:0.##}–{f.MaxStun:0.##} с и метки D."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuRouteQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f",
            Title = "Точка маршрута",
            Describe = a => a is ZenitsuRouteOrder ro
                ? $"Q добавляет следующий отрезок до {ro.Owner.RouteRange:0}. Доступно по одному отрезку на каждую целую единицу накопленного заряда F."
                : null,
        };
        static readonly AbilityVisual ZenitsuRouteW = new AbilityVisual
        {
            Icon = "Hud/zenitsu_start",
            Title = "Выпустить маршрут",
            Describe = _ => "W завершает планирование F и запускает записанный маршрут после импульса и подготовки. Без точек рывка не будет.",
        };


        // Created by ChatGPT/Codex: combo staging follows the serialized launch/flight stages in UnitViews.
        static readonly AbilityVisual ZenitsuCombo = new AbilityVisual
        {
            Icon = "Hud/zenitsu_g",
            Title = "Громовое комбо",
            Clip = "spell9",
            Describe = a => a is Core.ZenitsuCombo g
                ? $"Зарядка {g.CastTime:0.#} с с защитой от контроля, затем взрыв, неуязвимость и полёт на {g.FlightDuration:0} с. " +
                  $"Q — рывок через всю арену за {g.DashCost:0} заряда; колесо мыши поворачивает линию. Бонус от меток D продлевает полёт."
                : null,
        };
        static readonly AbilityVisual ZenitsuComboQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_start",
            Title = "Громовая линия",
            Describe = a => DescribeZenitsuComboQ(a, null),
            DescribeWithUnit = DescribeZenitsuComboQ,
        };
        static string DescribeZenitsuComboQ(Ability a, Unit u) => a is ZenitsuComboDash q
            ? $"Рывок от края до края арены за {q.Duration:0.##} с: ловкость × {q.DamageMultiplier:0.#}{Dmg(u, q.DamageMultiplier)} чистого урона, стан {q.StunDuration:0.#} с и метки D. " +
              "Направьте линию курсором, поверните колесом мыши и нажмите Q."
            : null;

    }
}
