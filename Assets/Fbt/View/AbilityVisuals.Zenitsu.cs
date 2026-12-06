using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        // Combat Boost staging from WC3 (B00A branches): Q at 1.5 with a 0.12 s pause (Trig_YH_Q); W's dash
        // end resumes at 2 with a 0.06 s pause (Trig_YH_W_Duang); E2 at 1.75 (Trig_YH_E2).
        static readonly AbilityVisual ZenitsuQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_q",
            Title = "Громовой рывок",
            Describe = a => DescribeZenitsuQ(a, null),
            DescribeWithUnit = DescribeZenitsuQ,
            DashSound = "Zenitsu/zenitsu_q",
            DashSoundAlt = "Zenitsu/zenitsu_q2",
        };
        static string DescribeZenitsuQ(Ability a, Unit u)
        {
            if (!(a is Core.ZenitsuQ q)) return null;
            float castTime = q.CastTimeFor(u);
            string fullNote = ZenitsuTalents.HasLightningForm(u)
                ? "Полный заряд даёт чистый урон, проход сквозь препятствия и защиту от ударов по площади."
                : "Магический урон (чистый урон, проход сквозь стены и защита от ударов по площади — с талантом «Форма молнии»).";
            string vecNote = ZenitsuTalents.HasRicochetFlash(u)
                ? " Зажатие Q включает векторный отскок от здания (второй путь на полную дальность)."
                : "";
            return $"Q выбирает направление и начинает зарядку до {castTime:0.##} с; повторное Q выпускает рывок досрочно. Дальность до {q.EffectiveDistance(u):0}. " +
                   $"Заряд повышает скорость {q.MinSpeed:0}–{q.MaxSpeed:0}, урон {q.MinDamageMultiplier:0.##}–{q.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, q.MinDamageMultiplier, q.MaxDamageMultiplier)}, LVL и оглушение до {q.MaxStunDuration:0.##} с. " +
                   $"От {Core.ZenitsuD.Of(u)?.MarkMinCharge * ZenitsuTalents.ChargeScale(u) ?? 1f:0.##} ед. заряда ставит метки D. {fullNote}{vecNote}";
        }

        static readonly AbilityVisual ZenitsuW = new AbilityVisual
        {
            Icon = "Hud/zenitsu_w",
            Title = "Громовой зигзаг",
            DashSound = "Zenitsu/zenitsu_w",
            Describe = a => DescribeZenitsuW(a, null),
            DescribeWithUnit = DescribeZenitsuW,
        };
        static string DescribeZenitsuW(Ability a, Unit u)
        {
            if (!(a is Core.ZenitsuW w)) return null;
            float castTime = w.CastTimeFor(u);
            float perJump = w.EffectiveDamagePerJump(u);
            string fullDmg = ZenitsuTalents.HasLightningForm(u) ? "полный заряд — чистый урон, проход сквозь препятствия и защита от ударов по площади." : "урон магический.";
            return $"Удерживайте W для прицеливания и отпустите для зарядки до {castTime:0.##} с; повторное W выпускает зигзаг досрочно. " +
                   $"Заряд даёт до {w.MaxJumps} прыжков, дальность {w.MinDistance:0}–{w.EffectiveDistance(u):0}, урон {w.MinDamageMultiplier:0.##}–{w.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, w.MinDamageMultiplier, w.MaxDamageMultiplier)} " +
                   $"(+{perJump:0.##} × ЛОВ за прыжок) и оглушение до {w.MaxStunDuration:0.##} с. Ставит метки D; {fullDmg}";
        }

        static readonly AbilityVisual ZenitsuE = new AbilityVisual
        {
            Icon = "Hud/zenitsu_e",
            Title = "Громовой подброс",
            Describe = a => DescribeZenitsuE(a, null),
            DescribeWithUnit = DescribeZenitsuE,
        };
        static string DescribeZenitsuE(Ability a, Unit u)
        {
            if (!(a is Core.ZenitsuE e)) return null;
            float castTime = e.CastTimeFor(u);
            string landKind = ZenitsuTalents.HasLightningForm(u) ? "чистого" : "магического";
            string vecNote = ZenitsuTalents.HasRicochetFlash(u) ? " Зажатие E включает векторный отскок от здания." : "";
            return $"Зарядка до {castTime:0.##} с по направлению; повторное E выпускает рывок на {e.EffectiveDistance(u):0}.{vecNote} " +
                   $"Урон {e.MinDamageMultiplier:0.##}–{e.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, e.MinDamageMultiplier, e.MaxDamageMultiplier)}, стан {e.MinStunDuration:0.##}–{e.MaxStunDuration:0.##} с. " +
                   $"Полный заряд тащит и подбрасывает первого врага на {Core.ZenitsuE.AirDuration:0.##} с, нанося при приземлении {e.LandingDamageMultiplier:0.##} × ЛОВ{Dmg(u, e.LandingDamageMultiplier)} {landKind} урона и взрывая метку D.";
        }

        static readonly AbilityVisual ZenitsuR = new AbilityVisual
        {
            Icon = "Hud/zenitsu_r",
            Title = "Громовой запуск",
            DashSound = "Zenitsu/zenitsu_R",
            Describe = a => DescribeZenitsuR(a, null),
            DescribeWithUnit = DescribeZenitsuR,
        };
        static string DescribeZenitsuR(Ability a, Unit u)
        {
            if (!(a is Core.ZenitsuR r)) return null;
            float castTime = r.CastTimeFor(u);
            float knockup = r.KnockupCharge * ZenitsuTalents.ChargeScale(u);
            string fullNote = ZenitsuTalents.HasLightningForm(u) ? "Полный заряд — чистый урон, проход сквозь препятствия и защита от ударов по площади." : "Урон магический.";
            string vecNote = ZenitsuTalents.HasRicochetFlash(u) ? " Зажатие R включает векторный отскок от здания." : "";
            float finalBonus = r.FinalDamageBonus(u);
            string finalNote = finalBonus > 0f
                ? $" (финальный рывок: {r.MinDamageMultiplier + finalBonus:0.##}–{r.MaxDamageMultiplier + finalBonus:0.##} × ЛОВ{DmgRange(u, r.MinDamageMultiplier + finalBonus, r.MaxDamageMultiplier + finalBonus)})"
                : "";
            return $"Зарядка до {castTime:0.##} с из запаса D; повторное R выпускает рывок на {r.EffectiveDistance(u):0}.{vecNote} " +
                   $"Урон {r.MinDamageMultiplier:0.##}–{r.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, r.MinDamageMultiplier, r.MaxDamageMultiplier)}{finalNote}. " +
                   $"От {knockup:0.##} заряда подбрасывает первого врага, заходит за спину и вторым рывком оглушает всех на пути на {r.FinalStun:0.##} с, ставя метки D. {fullNote}";
        }

        static readonly AbilityVisual ZenitsuT = new AbilityVisual
        {
            Icon = "Hud/zenitsu_t",
            Title = "Громовой танец",
            Describe = a => DescribeZenitsuT(a, null),
            DescribeWithUnit = DescribeZenitsuT,
        };
        static string DescribeZenitsuT(Ability a, Unit u)
        {
            if (!(a is Core.ZenitsuT t)) return null;
            float scale = ZenitsuTalents.ChargeScale(u);
            float castTime = t.CastTimeFor(u);
            float finalBonus = t.FinalDamageBonus(u);
            float closeFinal = t.CloseFinalDamageMultiplier + finalBonus;
            float distMin = t.MinDamageMultiplier + finalBonus;
            float distMax = t.MaxDamageMultiplier + finalBonus;
            return $"Выбор врага в радиусе {t.CastRange:0}, заряд до {castTime:0.##} с (повторная T выпускает). " +
                   $"От {t.PulseStart * scale:0.##} заряда каждые {t.PulseInterval:0.##} с бьёт вокруг на {t.PulseDamage:0.###} × ЛОВ{Dmg(u, t.PulseDamage)}. " +
                   $"Вблизи ({t.CloseRange:0}): 4–8 проходов по {t.InitialDamage:0.###} × ЛОВ{Dmg(u, t.InitialDamage)} и финал {closeFinal:0.###} × ЛОВ{Dmg(u, closeFinal)} от {t.ChargedTime * scale:0.##} заряда. " +
                   $"Издалека: рывок на {t.FinalRange:0} с уроном {distMin:0.###}–{distMax:0.###} × ЛОВ{DmgRange(u, distMin, distMax)}.";
        }

        static readonly AbilityVisual ZenitsuD = new AbilityVisual
        {
            Icon = "Hud/zenitsu_d",
            Title = "Громовое добивание",
            Clip = "spell7",
            CastSound = "Zenitsu/zenitsu_D",
            Describe = a => DescribeZenitsuD(a, null),
            DescribeWithUnit = DescribeZenitsuD,
        };
        static string DescribeZenitsuD(Ability a, Unit u)
        {
            if (!(a is Core.ZenitsuD d)) return null;
            float chargeGain = d.EffectiveChargeGain(u);
            float maxCharge = d.EffectiveMaxCharge(u);
            float dmgMult = d.EffectiveDamageMultiplier(u);
            float stunDur = d.EffectiveStunDuration(u);
            string activeLine = ZenitsuTalents.HasThunderBreathing(u)
                ? $"Активно (КД {d.EffectiveCooldown(u):0.#} с): время каста {d.CastTimeFor(u):0.##} с (зависит от потерянного ХП; можно отменить). Постепенно восстанавливает {ZenitsuTalents.BreathHealPerSecond:0} ХП/с (до 1000) и даёт +1 заряд за каждые {ZenitsuTalents.BreathHpPerCharge:0} ХП, а при завершении каста дополнительно даёт базовые +{chargeGain:0.##} заряда (макс. {maxCharge:0})."
                : $"Активно (раз за раунд): за {d.CastTime:0.##} с пополняет запас на {chargeGain:0.##} заряда (макс. {maxCharge:0}).";
            string extraRed = ZenitsuTalents.HasThunderRetaliation(u)
                ? $"\nТалант «Громовой отпор»: +{100f / ZenitsuTalents.RetaliationDamagePerCharge:0.#} заряда за 100 полученного урона; урон на максимуме заряда снимает дебаффы сильным диспелом и выпускает {ZenitsuTalents.RetaliationLightningCount} молний (КД {ZenitsuTalents.RetaliationCooldown:0} с)."
                : ZenitsuTalents.HasEndlessThunder(u)
                    ? $"\nТалант «Бесконечный гром»: полный заряд ({maxCharge:0}) в начале раунда и +{ZenitsuTalents.PassiveChargePerSecond:0.#} заряда/с."
                    : "";
            return $"{activeLine}\n\n" +
                   $"Пассивно: попадания Q, W, E, F и финала R с зарядом от {d.MarkMinCharge * ZenitsuTalents.ChargeScale(u):0.##} ставят метки. Через {Core.ZenitsuD.FinisherDelay:0.##} с после рывка они взрываются: " +
                   $"{dmgMult:0.##} × ЛОВ{Dmg(u, dmgMult)} магического урона, стан {stunDur:0.##} с и +{d.EffectiveMarkChargeGain(u):0.#} заряда.{extraRed}";
        }

        static readonly AbilityVisual ZenitsuF = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f",
            Title = "Божественная скорость",
            Describe = a => DescribeZenitsuF(a, null),
            DescribeWithUnit = DescribeZenitsuF,
        };
        static string DescribeZenitsuF(Ability a, Unit u) => a is Core.ZenitsuF f
            ? $"Открывается талантом «Отражённая вспышка». Зарядка до {f.CastTimeFor(u):0.##} с (до {f.EffectiveMaxCharge(u):0.##} заряда с учётом запаса D). " +
              $"Q добавляет точку маршрута (до {f.MaxSegments} отрезков по {f.RouteRange:0}), W выпускает маршрут. ПКМ отменяет и возвращает запас. " +
              $"Рывок LVL 3: скорость {f.MinSpeed:0}–{f.MaxSpeed:0}, урон до {f.DamageMultiplier:0.##} × ЛОВ{Dmg(u, f.DamageMultiplier)}, стан {f.MinStun:0.##}–{f.MaxStun:0.##} с и метки D."
            : null;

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

        static readonly AbilityVisual ZenitsuCombo = new AbilityVisual
        {
            Icon = "Hud/zenitsu_g",
            Title = "Громовое комбо",
            UnavailableStatus = "нужна рел.",
            Clip = "spell9",
            Describe = a => a is Core.ZenitsuCombo g
                ? $"Зарядка {g.CastTime:0.#} с с защитой от контроля, затем взрыв, неуязвимость, обзор врагов в тумане войны и полёт на {g.FlightDuration:0} с (все эффекты комбо без оглушения). " +
                  $"По арене бьют молнии (наносят урон и союзникам). Q — рывок через всю арену за {g.DashCost:0} заряда; колесо мыши поворачивает линию. Бонус от меток D продлевает полёт."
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
            ? $"Рывок от края до края арены за {q.Duration:0.##} с: ловкость × {q.DamageMultiplier:0.##}{Dmg(u, q.DamageMultiplier)} магического урона и метки D без оглушения (включая взрыв меток). " +
              "Направьте линию курсором, поверните колесом мыши и нажмите Q."
            : null;

    }
}
