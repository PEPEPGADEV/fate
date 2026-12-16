using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        static float ZenitsuMarkThreshold(Unit u) =>
            (Core.ZenitsuD.Of(u)?.MarkMinCharge ?? 1f) * ZenitsuTalents.ChargeScale(u);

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
            bool lightning = ZenitsuTalents.HasLightningForm(u);
            float dist = q.EffectiveDistance(u);
            float markMin = ZenitsuMarkThreshold(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Заряжается в выбранном направлении из запаса D (повторное Q выпускает рывок раньше; при прерывании накопленный заряд возвращается в D). Зажатие Q включает векторный отскок от стены или здания (второй отрезок проходит ещё на полную дальность по заданному направлению).")
                .Stat("Урон", DescriptionBlocks.DamageRange(
                    AgiDmg(u, q.MinDamageMultiplier),
                    AgiDmg(u, q.MaxDamageMultiplier),
                    $"{DescriptionBlocks.Num(q.MinDamageMultiplier, "0.###")}–{DescriptionBlocks.Num(q.MaxDamageMultiplier, "0.###")} × ЛОВ",
                    isPure: false))
                .Stat("Дальность и скорость", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0"))} {DescriptionBlocks.Muted(lightning ? "· сквозь препятствия · скорость" : "· до препятствия · скорость")} {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.MinSpeed, "0")}–{DescriptionBlocks.Num(q.MaxSpeed, "0")}")}")
                .Stat("Метка D", $"от {DescriptionBlocks.Val(DescriptionBlocks.Num(markMin, "0.##"))} заряда")
                .Stat("Уровень рывка", $"{DescriptionBlocks.Val("LVL 1")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard("LVL 2")} {DescriptionBlocks.Muted("на полном заряде")}");

            if (lightning)
            {
                desc.Talent(
                    "yellow",
                    "ФОРМА МОЛНИИ",
                    "Рывок проходит сквозь стены, здания и возвышенности. При полном заряде наносит чистый урон.");
            }
            return desc.ToString();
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
            bool lightning = ZenitsuTalents.HasLightningForm(u);
            float dist = w.EffectiveDistance(u);
            float perJump = w.EffectiveDamagePerJump(u);
            float markMin = ZenitsuMarkThreshold(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Зажмите W для выбора направления и дальности зигзага, затем отпустите для зарядки из запаса D (повторное W выпускает рывок раньше).")
                .Stat("Базовый урон", DescriptionBlocks.DamageRange(
                    AgiDmg(u, w.MinDamageMultiplier),
                    AgiDmg(u, w.MaxDamageMultiplier),
                    $"{DescriptionBlocks.Num(w.MinDamageMultiplier, "0.##")}–{DescriptionBlocks.Num(w.MaxDamageMultiplier, "0.##")} × ЛОВ",
                    isPure: false))
                .Stat("Бонус за прыжок", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(perJump, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted($"за каждый следующий из 1–{w.MaxJumps} прыжков")}")
                .Stat("Дальность и скорость", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(w.MinDistance, "0")}–{DescriptionBlocks.Num(dist, "0")}")} {DescriptionBlocks.Muted(lightning ? "· сквозь препятствия · скорость" : "· до препятствия · скорость")} {DescriptionBlocks.Val($"{DescriptionBlocks.Num(w.MinSpeed, "0")}–{DescriptionBlocks.Num(w.MaxSpeed, "0")}")}")
                .Stat("Метка D", $"от {DescriptionBlocks.Val(DescriptionBlocks.Num(markMin, "0.##"))} заряда")
                .Stat("Уровень рывка", $"{DescriptionBlocks.Val("LVL 1")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard("LVL 2")} {DescriptionBlocks.Muted("на полном заряде")}");

            if (lightning)
            {
                desc.Talent(
                    "yellow",
                    "ФОРМА МОЛНИИ",
                    "Зигзаг проходит сквозь стены, здания и возвышенности. При полном заряде наносит чистый урон.");
            }
            return desc.ToString();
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
            bool lightning = ZenitsuTalents.HasLightningForm(u);
            float dist = e.EffectiveDistance(u);
            float markMin = ZenitsuMarkThreshold(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Заряжается в выбранном направлении из запаса D (повторное E выпускает рывок раньше; зажатие E включает векторный отскок от стены или здания). При полном заряде захватывает первого врага на пути, протаскивает его до конца рывка и подбрасывает в воздух (без оглушения в полёте) с ударом при приземлении.")
                .Stat("Урон рывка", DescriptionBlocks.DamageRange(
                    AgiDmg(u, e.MinDamageMultiplier),
                    AgiDmg(u, e.MaxDamageMultiplier),
                    $"{DescriptionBlocks.Num(e.MinDamageMultiplier, "0.##")}–{DescriptionBlocks.Num(e.MaxDamageMultiplier, "0.##")} × ЛОВ",
                    isPure: false))
                .Stat("Метка D", $"от {DescriptionBlocks.Val(DescriptionBlocks.Num(markMin, "0.##"))} заряда")
                .Stat("Полный заряд", $"подбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.ZenitsuE.AirDuration))} {DescriptionBlocks.Muted("(без оглушения в полёте) · приземление")} {DescriptionBlocks.Damage(AgiDmg(u, e.LandingDamageMultiplier), $"{DescriptionBlocks.Num(e.LandingDamageMultiplier, "0.##")} × ЛОВ", isPure: lightning)}" + (e.LandingStunDuration > 0f ? $" · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(e.LandingStunDuration, "0.##")}")}" : "") + $" {DescriptionBlocks.Muted("+ взрыв метки D")}")
                .Stat("Дальность и скорость", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0"))} {DescriptionBlocks.Muted(lightning ? "· сквозь препятствия · скорость" : "· до препятствия · скорость")} {DescriptionBlocks.Val($"{DescriptionBlocks.Num(e.MinSpeed, "0")}–{DescriptionBlocks.Num(e.MaxSpeed, "0")}")}")
                .Stat("Уровень рывка", $"{DescriptionBlocks.Val("LVL 1")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard("LVL 2")} {DescriptionBlocks.Muted("на полном заряде")}")
                .Note("При оглушении Зеницу в воздухе падение прерывается без урона приземления и взрыва метки.");

            if (lightning)
            {
                desc.Talent(
                    "yellow",
                    "ФОРМА МОЛНИИ",
                    "Рывок проходит сквозь стены, здания и возвышенности. При полном заряде рывок и приземление наносят чистый урон.");
            }
            return desc.ToString();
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
            bool lightning = ZenitsuTalents.HasLightningForm(u);
            float scale = ZenitsuTalents.ChargeScale(u);
            float knockup = r.KnockupCharge * scale;
            float markMin = ZenitsuMarkThreshold(u);
            float finalBonus = r.FinalDamageBonus(u);
            float knockupFrac = r.CastTime > 1e-4f ? Mathf.Clamp01(r.KnockupCharge / r.CastTime) : 0.5f;
            float finalMin = r.MinDamageMultiplier + (r.MaxDamageMultiplier - r.MinDamageMultiplier) * knockupFrac + finalBonus;
            float finalMax = r.MaxDamageMultiplier + finalBonus;
            string finalFmt = finalBonus > 0f ? "0.##" : "0.###";

            var desc = DescriptionBlocks.Create()
                .Summary($"Заряжается в выбранном направлении из запаса D (повторное R выпускает рывок раньше; зажатие R включает векторный отскок первого рывка от стены или здания). При заряде от {DescriptionBlocks.Val(DescriptionBlocks.Num(knockup, "0.##"))} подбрасывает первого врага (без оглушения в полёте), обходит его по кругу и наносит сквозной финальный рывок.")
                .Stat("Первый рывок", $"{DescriptionBlocks.DamageRange(AgiDmg(u, r.MinDamageMultiplier), AgiDmg(u, r.MaxDamageMultiplier), $"{DescriptionBlocks.Num(r.MinDamageMultiplier, "0.##")}–{DescriptionBlocks.Num(r.MaxDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("· дальность")} {DescriptionBlocks.Val(DescriptionBlocks.Num(r.EffectiveDistance(u), "0"))} {DescriptionBlocks.Muted("· скорость")} {DescriptionBlocks.Val($"{DescriptionBlocks.Num(r.MinSpeed, "0")}–{DescriptionBlocks.Num(r.MaxSpeed, "0")}")}")
                .Stat("Второй рывок", $"{DescriptionBlocks.DamageRange(AgiDmg(u, finalMin), AgiDmg(u, finalMax), $"{DescriptionBlocks.Num(finalMin, finalFmt)}–{DescriptionBlocks.Num(finalMax, finalFmt)} × ЛОВ", isPure: false)}" + (r.FinalStun > 0f ? $" · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(r.FinalStun, "0.##")}")}" : ""))
                .Stat("Подбрасывание", $"от {DescriptionBlocks.Val(DescriptionBlocks.Num(knockup, "0.##"))} заряда {DescriptionBlocks.Muted("(без оглушения в полёте) · скорость")} {DescriptionBlocks.Val($"{DescriptionBlocks.Num(r.KnockupMinSpeed, "0")}–{DescriptionBlocks.Num(r.KnockupMaxSpeed, "0")}")} {DescriptionBlocks.Muted("· радиус обхода")} {DescriptionBlocks.Val(DescriptionBlocks.Num(r.CircleRadius, "0"))}")
                .Stat("Уровень рывка", $"{DescriptionBlocks.Val("LVL 1")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard("LVL 2")} {DescriptionBlocks.Muted("на полном заряде")}")
                .Note($"До порога подбрасывания рывок ставит метку D от {DescriptionBlocks.Num(markMin, "0.##")} заряда; при подбрасывании метки D накладывает второй рывок.");

            if (lightning)
            {
                desc.Talent(
                    "yellow",
                    "ФОРМА МОЛНИИ",
                    "Рывки проходят сквозь стены, здания и возвышенности; полный заряд делает урон чистым.");
            }
            return desc.ToString();
        }

        internal static Texture2D ZenitsuTIcon => ZenitsuT.IconTexture;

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
            bool lightning = ZenitsuTalents.HasLightningForm(u);
            float scale = ZenitsuTalents.ChargeScale(u);
            float pulseStart = t.PulseStart * scale;
            float chargedTime = t.ChargedTime * scale;
            float markMin = ZenitsuMarkThreshold(u);
            float finalBonus = t.FinalDamageBonus(u);
            float closeFinal = t.CloseFinalDamageMultiplier + finalBonus;
            float distMin = t.MinDamageMultiplier + finalBonus;
            float distMax = t.MaxDamageMultiplier + finalBonus;
            int minSegs = t.MinPasses / 2 + 2;
            int maxSegs = t.MaxPasses / 2 + 2;

            var desc = DescriptionBlocks.Create()
                .Summary("Выбирает видимого врага и заряжается из запаса D (повторная T выпускает раньше). Характер атаки зависит от дистанции до цели в момент выпуска.")
                .Stat("Дальность и порог", $"применение {DescriptionBlocks.Val(DescriptionBlocks.Num(t.CastRange, "0"))} {DescriptionBlocks.Muted("· ближний режим ≤")} {DescriptionBlocks.Val(DescriptionBlocks.Num(t.CloseRange, "0"))}")
                .Stat("Уровень рывка", $"{DescriptionBlocks.Val("LVL 1")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard("LVL 2")} {DescriptionBlocks.Muted("на полном заряде")}")
                .Stat("Импульсы зарядки", $"от {DescriptionBlocks.Val(DescriptionBlocks.Num(pulseStart, "0.##"))} заряда каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.PulseInterval))} в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(t.PulseRadius, "0"))}: {DescriptionBlocks.Damage(AgiDmg(u, t.PulseDamage), $"{DescriptionBlocks.Num(t.PulseDamage, "0.##")} × ЛОВ", isPure: false)}")
                .Recast(
                    $"БЛИЖНИЙ РЕЖИМ (≤ {DescriptionBlocks.Num(t.CloseRange, "0")})",
                    $"Наносит мгновенный удар и выполняет {DescriptionBlocks.Val($"{minSegs}–{maxSegs}")} перекрёстных проходов сквозь препятствия по {DescriptionBlocks.Damage(AgiDmg(u, t.InitialDamage), $"{DescriptionBlocks.Num(t.InitialDamage, "0.##")} × ЛОВ", isPure: false)} с сильным замедлением {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(t.ClosePassSlowPercent, "0")}%")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.ClosePassSlowDuration, "0.#"))} " +
                    $"(серия прерывается, если цель отойдёт на {DescriptionBlocks.Val(DescriptionBlocks.Num(t.BreakDistance, "0"))} или уйдёт в невидимость). " +
                    $"От {DescriptionBlocks.Val(DescriptionBlocks.Num(chargedTime, "0.##"))} заряда после паузы {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.ZenitsuT.CloseWindupDuration))} завершает серию финальным рывком на {DescriptionBlocks.Val(DescriptionBlocks.Num(t.FinalRange, "0"))}: " +
                    $"{DescriptionBlocks.Damage(AgiDmg(u, closeFinal), $"{DescriptionBlocks.Num(closeFinal, "0.##")} × ЛОВ", isPure: false)} и метка D.")
                .Recast(
                    $"ДАЛЬНИЙ РЕЖИМ (> {DescriptionBlocks.Num(t.CloseRange, "0")})",
                    $"Сближается с целью зигзагом (до {DescriptionBlocks.Val(t.MaxApproachSegments.ToString())} прыжков; если цель уже в пределах рывка — бьёт сразу), наводится на цель и после паузы {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.ZenitsuT.DistantWindupDuration))} выполняет финальный рывок на {DescriptionBlocks.Val(DescriptionBlocks.Num(t.FinalRange, "0"))} со скоростью {DescriptionBlocks.Val($"{DescriptionBlocks.Num(t.MinSpeed, "0")}–{DescriptionBlocks.Num(t.MaxSpeed, "0")}")}: " +
                    $"{DescriptionBlocks.DamageRange(AgiDmg(u, distMin), AgiDmg(u, distMax), $"{DescriptionBlocks.Num(distMin, "0.##")}–{DescriptionBlocks.Num(distMax, "0.##")} × ЛОВ", isPure: false)} " +
                    $"и метка D от {DescriptionBlocks.Num(markMin, "0.##")} заряда.");

            if (lightning)
            {
                desc.Talent(
                    "yellow",
                    "ФОРМА МОЛНИИ",
                    "Дальнее сближение и финальный рывок проходят сквозь стены и здания; полный заряд делает урон серии и финала чистым (импульсы зарядки остаются магическими).");
            }
            return desc.ToString();
        }

        internal static Texture2D ZenitsuDIcon => ZenitsuD.IconTexture;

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
            float markGain = d.EffectiveMarkChargeGain(u);
            float markMin = d.MarkMinCharge * ZenitsuTalents.ChargeScale(u);
            bool breath = ZenitsuTalents.HasThunderBreathing(u);

            var desc = DescriptionBlocks.Create()
                .Summary(breath
                    ? $"{DescriptionBlocks.Accent("Активно:")} восстанавливает здоровье и постепенно накапливает запас заряда (длительность растёт от потерянного здоровья; прерывается движением, другой способностью или повторным D)."
                    : $"{DescriptionBlocks.Accent("Активно:")} пополняет запас заряда для мгновенной зарядки способностей.")
                .Summary($"{DescriptionBlocks.Guard("Пассивно:")} заряженные рывки накладывают на врагов метки, взрывающиеся через {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.ZenitsuD.FinisherDelay))} после завершения рывка.");
            if (breath)
            {
                desc.Stat(
                    "Лечение и заряд",
                    $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.BreathHealPerSecond, "0")} HP/с")} {DescriptionBlocks.Muted("(до 1000 HP) ·")} {DescriptionBlocks.Val("+1")} заряд за {DescriptionBlocks.Val($"{DescriptionBlocks.Num(ZenitsuTalents.BreathHpPerCharge, "0")} HP")} {DescriptionBlocks.Muted($"· финал +{DescriptionBlocks.Num(chargeGain, "0.##")} (макс. {DescriptionBlocks.Num(maxCharge, "0")})")}");
            }
            else
            {
                desc.Stat(
                    "Пополнение запаса",
                    $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(chargeGain, "0.##")}")} заряда {DescriptionBlocks.Muted($"(макс. {DescriptionBlocks.Num(maxCharge, "0")} · 1 раз за раунд)")}");
            }

            desc.Stat(
                    "Пассивный заряд",
                    $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.EffectivePassiveChargePerSecond(u), "0.##")}/с")}" +
                    (ZenitsuTalents.HasEndlessThunder(u)
                        ? $" {DescriptionBlocks.Muted($"(база +{DescriptionBlocks.Num(Core.ZenitsuD.BasePassiveChargePerSecond, "0.##")} · талант +{DescriptionBlocks.Num(ZenitsuTalents.PassiveChargePerSecond, "0.##")})")}"
                        : ""))
                .Stat(
                    "Скорость от заряда",
                    $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(Core.ZenitsuD.MoveSpeedPerCharge, "0")}")} к скорости передвижения за каждую единицу запаса {DescriptionBlocks.Muted($"(до +{DescriptionBlocks.Num(maxCharge * Core.ZenitsuD.MoveSpeedPerCharge, "0")})")}")
                .Stat(
                    "Взрыв метки",
                    $"{DescriptionBlocks.Damage(AgiDmg(u, dmgMult), $"{DescriptionBlocks.Num(dmgMult, "0.####")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("· замедление")} {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(Core.ZenitsuD.MarkBurstSlowPercent, "0")}%")} {DescriptionBlocks.Muted($"на {DescriptionBlocks.Sec(Core.ZenitsuD.MarkBurstSlowDuration, "0.#")}")}")
                .Stat(
                    "Наложение метки",
                    $"от {DescriptionBlocks.Val(DescriptionBlocks.Num(markMin, "0.##"))} заряда {DescriptionBlocks.Muted("(Q, W, E, R, T; F и G всегда)")}" +
                    (markGain > 0f ? $" {DescriptionBlocks.Muted("· возврат")} {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(markGain, "0.#")}")} заряда" : ""))
                .Note("Особенность героя: прерванные (например, оглушением) способности не уходят на перезарядку и возвращают накопленный заряд в запас. Взрыв метки отменяется при оглушении Зеницу во время паузы добивания или при обычном либо сильном развеивании на цели.");

            if (breath)
            {
                desc.Talent(
                    "yellow",
                    "ДЫХАНИЕ ГРОМА",
                    $"Прерывание сохраняет накопленное лечение и заряд (без финального бонуса +{DescriptionBlocks.Num(chargeGain, "0.##")}) и запускает перезарядку {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.EffectiveCooldown(u), "0.#"))}.");
            }
            if (ZenitsuTalents.HasThunderRetaliation(u))
            {
                desc.TalentPoints(
                    "red",
                    "ГРОМОВОЙ ОТПОР",
                    null,
                    $"Обычные способности {DescriptionBlocks.Muted("(Q, W, E, R, T, F)")} и метки D накапливают урон на вражеских героях вместо мгновенного нанесения {DescriptionBlocks.Muted("(комбо G и предметы бьют сразу; спад после паузы")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(ZenitsuTalents.RetaliationStackDecayDelay, "0"))} {DescriptionBlocks.Muted("по")} {DescriptionBlocks.Accent($"−{DescriptionBlocks.Num(ZenitsuTalents.RetaliationStackDecayPctPerSec * 100f, "0")}%/с")}{DescriptionBlocks.Muted(")")}.",
                    $"Команда атаки (A) по видимому врагу в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.RetaliationExecuteRange, "0"))} {DescriptionBlocks.Muted($"(КД {DescriptionBlocks.Sec(ZenitsuTalents.RetaliationExecuteCooldown, "0")})")} телепортирует к цели с ударом молнии и наносит весь накопленный урон.",
                    $"Получение урона даёт {DescriptionBlocks.Val("+1")} заряд за {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.RetaliationDamagePerCharge, "0"))} урона; на максимуме заряда {DescriptionBlocks.Muted($"(КД {DescriptionBlocks.Sec(ZenitsuTalents.RetaliationCooldown, "0")})")} применяет {DescriptionBlocks.Guard("сильное развеивание")} и бьёт {DescriptionBlocks.Val(ZenitsuTalents.RetaliationLightningCount.ToString())} молниями вокруг ({DescriptionBlocks.Damage(AgiDmg(u, 3.75f), "3.75 × ЛОВ", isPure: false)}).");
            }
            else if (ZenitsuTalents.HasEndlessThunder(u))
            {
                desc.Talent(
                    "red",
                    "БЕСКОНЕЧНЫЙ ГРОМ",
                    $"Полный запас заряда ({DescriptionBlocks.Val(DescriptionBlocks.Num(maxCharge, "0"))}) в начале раунда и дополнительно {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.PassiveChargePerSecond, "0.##")}/с")} к пассивному восстановлению заряда {DescriptionBlocks.Muted($"(итого +{DescriptionBlocks.Num(Core.ZenitsuD.BasePassiveChargePerSecond + ZenitsuTalents.PassiveChargePerSecond, "0.##")}/с)")}. " +
                    $"Взрыв метки D бьёт врага молнией: {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(ZenitsuTalents.EndlessMarkLightningMaxHpPct * 100f, "0.#")}%")} макс. HP {DescriptionBlocks.Muted("(чист.)")}, {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.EndlessMarkLightningChargeGain, "0")}")} заряд и {DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(ZenitsuTalents.EndlessBeaconCooldownReductionOnMark, "0")}")} к КД круга. " +
                    $"Раз в {DescriptionBlocks.Val(DescriptionBlocks.Sec(ZenitsuTalents.EndlessBeaconCooldown, "0"))} в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.EndlessBeaconSpawnRadius, "0"))} появляется круг радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.EndlessBeaconRadius, "0"))} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(ZenitsuTalents.EndlessBeaconDuration, "0"))} {DescriptionBlocks.Muted("(виден только Зеницу)")}: " +
                    $"клик {(d.BeaconRightClick ? "ПКМ" : "атакой (A)")} в пределах {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.EndlessBeaconInteractRange, "0"))} телепортирует туда с ударом молнии, даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.EndlessBeaconTeleportChargeGain, "0")}")} заряд и снижает перезарядку умений на {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(ZenitsuTalents.EndlessBeaconTeleportCdr, "0.#")}")}.");
                desc.Note($"ПКМ по иконке переключает активацию громового круга: атака (A) / ПКМ ({(d.BeaconRightClick ? "ПКМ" : "атака (A)")}).");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual ZenitsuF = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f",
            Title = "Божественная скорость",
            Describe = a => DescribeZenitsuF(a, null),
            DescribeWithUnit = DescribeZenitsuF,
        };
        static string DescribeZenitsuF(Ability a, Unit u)
        {
            if (!(a is Core.ZenitsuF f)) return null;
            bool lightning = ZenitsuTalents.HasLightningForm(u);
            float maxCharge = f.EffectiveMaxCharge(u);
            float segStep = ZenitsuTalents.ChargeScale(u);

            var desc = DescriptionBlocks.Create()
                .Summary("Открывается талантом «Отражённая вспышка». Поглощает запас D и накапливает заряд, позволяя проложить ломаный маршрут из отрезков и пронестись по нему со сверхзвуковой скоростью.")
                .Stat("Урон", $"до {DescriptionBlocks.Damage(AgiDmg(u, f.DamageMultiplier), $"{DescriptionBlocks.Num(f.DamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("(растёт от заряда)")}")
                .Stat("Метка D", "всегда накладывает метку D при попадании")
                .Stat("Скорость и маршрут", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(f.MinSpeed, "0")}–{DescriptionBlocks.Num(f.MaxSpeed, "0")}")} {DescriptionBlocks.Muted($"· макс. заряд {DescriptionBlocks.Num(maxCharge, "0.##")} · до")} {DescriptionBlocks.Val(f.MaxSegments.ToString())} отрезков по {DescriptionBlocks.Val(DescriptionBlocks.Num(f.RouteRange, "0"))}")
                .Recast(
                    "ПЛАНИРОВАНИЕ МАРШРУТА · Q / W / ПКМ",
                    $"{DescriptionBlocks.Val("Q")} — добавить следующую точку маршрута (до {DescriptionBlocks.Val(DescriptionBlocks.Num(f.RouteRange, "0"))} от предыдущей; по 1 отрезку за каждые {DescriptionBlocks.Val(DescriptionBlocks.Num(segStep, "0.##"))} заряда). " +
                    $"{DescriptionBlocks.Val("W")} — завершить планирование, отбросить врагов в радиусе {DescriptionBlocks.Val("400")} на {DescriptionBlocks.Val("350")} и после паузы {DescriptionBlocks.Val(DescriptionBlocks.Sec(Core.ZenitsuF.ReleaseDuration))} запустить рывок. " +
                    $"{DescriptionBlocks.Val("ПКМ")} (движение) или другая способность отменяет зарядку, возвращает накопленный заряд в D и запускает перезарядку.",
                    "Hud/zenitsu_start");

            if (lightning)
            {
                desc.Talent(
                    "yellow",
                    "ФОРМА МОЛНИИ",
                    "Рывок проходит сквозь стены, здания и возвышенности; при полном заряде наносит чистый урон.");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual ZenitsuRouteQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f",
            Title = "Точка маршрута",
            Describe = a => DescribeZenitsuRouteQ(a, null),
            DescribeWithUnit = DescribeZenitsuRouteQ,
        };
        static string DescribeZenitsuRouteQ(Ability a, Unit u)
        {
            if (!(a is ZenitsuRouteOrder ro)) return null;
            float segStep = ZenitsuTalents.ChargeScale(u);
            return DescriptionBlocks.Create()
                .Summary("Добавляет следующую точку маршрута «Божественной скорости» (F) от текущей конечной точки.")
                .Stat("Длина отрезка", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(ro.Owner.RouteRange, "0"))}")
                .Stat("Лимит отрезков", $"1 за каждые {DescriptionBlocks.Val(DescriptionBlocks.Num(segStep, "0.##"))} заряда {DescriptionBlocks.Muted($"(макс. {ro.Owner.MaxSegments})")}")
                .ToString();
        }

        static readonly AbilityVisual ZenitsuRouteW = new AbilityVisual
        {
            Icon = "Hud/zenitsu_start",
            Title = "Выпустить маршрут",
            Describe = _ => DescriptionBlocks.Create()
                .Summary("Завершает планирование «Божественной скорости» (F), отбрасывает ближайших врагов импульсом и запускает рывок по записанному маршруту.")
                .Stat("Импульс выпуска", $"радиус {DescriptionBlocks.Val("400")} · отбрасывание {DescriptionBlocks.Val("350")} {DescriptionBlocks.Muted($"· пауза {DescriptionBlocks.Sec(Core.ZenitsuF.ReleaseDuration)}")}")
                .Note("Если не добавлено ни одной точки маршрута, рывок не выполняется.")
                .ToString(),
        };

        static readonly AbilityVisual ZenitsuCombo = new AbilityVisual
        {
            Icon = "Hud/zenitsu_g",
            Title = "Громовое комбо",
            UnavailableStatus = "нужна рел.",
            Clip = "spell9",
            Describe = a => DescribeZenitsuCombo(a, null),
            DescribeWithUnit = DescribeZenitsuCombo,
        };
        static string DescribeZenitsuCombo(Ability a, Unit u)
        {
            if (!(a is Core.ZenitsuCombo g)) return null;
            var dash = g.DashAbility;
            string dashBody = dash != null
                ? $"Наведите курсор, поверните линию колесом мыши и нажмите {DescriptionBlocks.Val("Q")} (тратит {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.DashCost, "0"))} полёта): " +
                  $"рывок {DescriptionBlocks.Val($"LVL {dash.EffectiveCombatLevel(u)}")} от края до края арены сквозь препятствия за {DescriptionBlocks.Val(DescriptionBlocks.Sec(dash.Duration))} " +
                  $"(радиус попадания {DescriptionBlocks.Val(DescriptionBlocks.Num(dash.Radius, "0"))}), наносящий {DescriptionBlocks.Damage(AgiDmg(u, dash.DamageMultiplier), $"{DescriptionBlocks.Num(dash.DamageMultiplier, "0.##")} × ЛОВ", isPure: false)} " +
                  "и накладывающий метки D без оглушения (включая взрыв меток). Во время рывка попадают только направленные в цель способности."
                : $"Наведите курсор, поверните линию колесом мыши и нажмите {DescriptionBlocks.Val("Q")} (тратит {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.DashCost, "0"))} полёта): рывок от края до края арены сквозь препятствия с наложением меток D без оглушения.";

            return DescriptionBlocks.Create()
                .Summary("После защищённой от контроля подготовки вызывает взрыв вокруг себя и взлетает над ареной с неуязвимостью, обрушивая на поле грозу.")
                .Stat("Импульсы подготовки", $"каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.PulseInterval))} в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(g.PulseRadius, "0"))}: {DescriptionBlocks.Damage(AgiDmg(u, g.PulseDamage), $"{DescriptionBlocks.Num(g.PulseDamage, "0.###")} × ЛОВ", isPure: false)}")
                .Stat("Взрыв взлёта", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(g.BlastRadius, "0"))} · {DescriptionBlocks.Damage(AgiDmg(u, g.BlastDamage), $"{DescriptionBlocks.Num(g.BlastDamage, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(g.KnockbackDistance, "0"))}")
                .Stat("Молнии арены", $"каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.LightningInterval, "0.#"))} в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(g.LightningRadius, "0"))}: {DescriptionBlocks.Damage(AgiDmg(u, g.LightningDamage), $"{DescriptionBlocks.Num(g.LightningDamage, "0.##")} × ЛОВ", isPure: false)}" + (g.LightningStun > 0f ? $" {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.LightningStun, "0.##"))}" : "") + (g.LightningPityInterval > 0f ? $" {DescriptionBlocks.Muted($"· если за {DescriptionBlocks.Sec(g.LightningPityInterval, "0.#")} ни одна молния не попала в героя, следующая гарантированно бьёт в случайного героя в зоне (бьют и союзников)")}" : $" {DescriptionBlocks.Muted("(бьют и союзников)")}"))
                .Stat("Полёт", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(g.FlightDuration, "0"))} {DescriptionBlocks.Muted("· неуязвимость · не даёт обзора · без оглушения")}")
                .Note("Не обновляется сбросом перезарядок; во время полёта Зеницу не засчитывается в зоне захвата.")
                .Recast("В ПОЛЁТЕ · Q · ГРОМОВАЯ ЛИНИЯ", dashBody, "Hud/zenitsu_start")
                .ToString();
        }

        static readonly AbilityVisual ZenitsuComboQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_start",
            Title = "Громовая линия",
            Describe = a => DescribeZenitsuComboQ(a, null),
            DescribeWithUnit = DescribeZenitsuComboQ,
        };
        static string DescribeZenitsuComboQ(Ability a, Unit u)
        {
            if (!(a is ZenitsuComboDash q)) return null;
            float cost = q.Owner?.DashCost ?? 3f;
            return DescriptionBlocks.Create()
                .Summary("Рывок от края до края арены сквозь препятствия по выбранной линии. Наведите курсор, поверните линию колесом мыши и нажмите Q.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, q.DamageMultiplier), $"{DescriptionBlocks.Num(q.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Рывок", $"длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.Duration))} · радиус попадания {DescriptionBlocks.Val(DescriptionBlocks.Num(q.Radius, "0"))} {DescriptionBlocks.Muted($"· расход {DescriptionBlocks.Sec(cost, "0")} полёта")}")
                .Note("Накладывает метки D без оглушения (включая взрыв меток). Во время рывка попадают только направленные в цель способности.")
                .ToString();
        }
    }
}
