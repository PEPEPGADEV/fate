using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal const string HeiQHitBurstFx = "war3mapimported/hit-blue-shandian.mdx";
        internal const string HeiQShockJoltFx = "war3mapimported/mw_wood_effect_yubanmeiqin_lightning_dianjishanghai.mdx";
        internal const string HeiQDischargeRingFx = "war3mapimported/by_wood_leitingyiji.mdx";
        internal const string HeiEShadowBlinkFx = "war3mapimported/blackblink.mdx";
        internal const string HeiEShadowCutFx = "war3mapimported/akiha claw c2_hei.mdx";
        internal const string HeiERazorCutFx = "war3mapimported/zhanji-blue-shu.mdx";
        internal const string HeiEImpactFx = "war3mapimported/az_zeusking_impact-black.mdx";
        internal const string HeiWSlamCrackFx = "war3mapimported/fbt-dilie3.mdx";
        internal const string HeiWSlamRingFx = "war3mapimported/white-qiquan.mdx";
        internal const string HeiTPalmOrbFx = "file00005412.mdx";
        internal const string HeiTBlueBurstFx = "file00002634.mdx";
        internal const string HeiTBarrierShatterFx = "war3mapimported/huifuhudun_shousun.mdx";

        internal static Texture2D HeiDIcon => HeiD.IconTexture;
        internal static Texture2D HeiDActiveIcon => HeiDActive.IconTexture;
        internal static Texture2D HeiQIcon => HeiQ.IconTexture;
        internal static Texture2D HeiWIcon => HeiW.IconTexture;
        internal static Texture2D HeiEIcon => HeiE.IconTexture;
        internal static Texture2D HeiFIcon => HeiF.IconTexture;
        internal static Texture2D HeiRIcon => HeiR.IconTexture;
        internal static Texture2D HeiTIcon => HeiT.IconTexture;
        internal static Texture2D HeiGIcon => HeiCombo.IconTexture;

        static readonly AbilityVisual HeiD = new AbilityVisual
        {
            Title = "Маска Контрактора",
            Icon = "Hud/hei_d",
            DashClip = "spell_2",
            DashRate = 1.0f,
            DescribeWithUnit = DescribeHeiD,
        };

        static readonly AbilityVisual HeiDActive = new AbilityVisual
        {
            Title = "Притворная смерть",
            Icon = "Hud/hei_d_active",
            DashClip = "spell_2",
            DashRate = 1.0f,
            DescribeWithUnit = DescribeHeiD,
        };

        static readonly AbilityVisual HeiDaggerNetworkVis = new AbilityVisual
        {
            Title = "Сеть кинжалов",
            Icon = "Hud/hei_d",
        };

        static string DescribeHeiD(Ability a, Unit u)
        {
            var d = a as Core.HeiD;
            bool hasDaggerNet = HeiTalents.HasDaggerNetwork(u);
            var net = HeiDaggerNetwork.Of(u);
            int maxDaggers = net != null ? net.EffectiveMaxCharges(u) : (hasDaggerNet ? HeiTalents.DaggerMaxCharges : HeiTalents.DaggerBaseMaxCharges);
            float restoreTime = net != null ? net.EffectiveChargeRestoreTime(u) : (hasDaggerNet ? HeiTalents.DaggerTalentChargeRestoreTime : HeiTalents.DaggerChargeRestoreTime);
            float daggerRange = net != null ? net.EffectiveRange(u) : (HeiTalents.DaggerThrowRange + (hasDaggerNet ? HeiTalents.DaggerTalentRangeBonus : 0f));
            float shockMult = net != null ? net.EffectiveWireShockAgiMult(u) : (HeiTalents.DaggerWireShockAgiMult + (hasDaggerNet ? HeiTalents.DaggerTalentShockBonusAgiMult : 0f));
            float shockRaw = (u?.Agility ?? 0f) * shockMult;
            float propShockRaw = (u?.Agility ?? 0f) * HeiTalents.DaggerPropElectrifyAgiMult;
            int slowPct = Mathf.RoundToInt(net?.WireSlowPercent ?? HeiTalents.DaggerWireSlowPercent);
            float surgeBase = HeiTalents.ElectricPropSurgeDuration;
            float surgeBuffed = surgeBase + HeiTalents.ConductiveOverloadPropSurgeDurationBonus;
            float surgeDur = HeiTalents.HasConductiveOverload(u) ? surgeBuffed : surgeBase;
            int surgeMs = Mathf.RoundToInt(HeiTalents.ElectricPropSurgeMoveSpeed);
            string surgeDurText = HeiTalents.HasConductiveOverload(u)
                ? DescriptionBlocks.Guard(DescriptionBlocks.Sec(surgeDur, "0.#"))
                : $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(surgeBase, "0.#"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(surgeBuffed, "0.#")} с «Пробоем изоляции»)")}";
            string chargeWord = maxDaggers >= 2 && maxDaggers <= 4 ? "заряда" : "зарядов";

            var b = DescriptionBlocks.Create();
            if (HeiTalents.HasFakeDeath(u) && d != null)
            {
                int msPct = Mathf.RoundToInt(d.MoveSpeedBonusPercent);
                b.Summary($"{DescriptionBlocks.Accent("Активно:")} на {DescriptionBlocks.Sec(d.ArmDuration, "0.#")} готовит инсценировку гибели {DescriptionBlocks.Guard("(работает в оглушении)")}. Первый вражеский удар поглощается, враги видят смерть Хэя, а сам Хэй отпрыгивает под маскировкой хамелеона.")
                 .Summary($"{DescriptionBlocks.Muted("Пассивно:")} скрывает здоровье Хэя от врагов (чёрная полоса и «?»). Команда {DescriptionBlocks.Val("A + ЛКМ")} бросает на ходу электрические кинжалы.")
                 .Stat("Отскок и хамелеон", $"дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(d.LeapDistance, "0"))} · {DescriptionBlocks.Guard($"хамелеон {DescriptionBlocks.Sec(d.InvisDuration, "0.#")}")} · {DescriptionBlocks.Accent($"+{msPct}%")} скорости");
            }
            else
            {
                b.Summary($"Скрывает текущее здоровье Хэя от врагов (чёрная полоса и «?»). Команда {DescriptionBlocks.Val("A + ЛКМ")} бросает на ходу электрические кинжалы, образующие проводящую сеть.");
            }

            float daggerLifetime = net != null ? net.Lifetime : HeiTalents.DaggerLifetime;
            float daggerHitMult = net != null ? net.HitAgiMult : HeiTalents.DaggerHitAgiMult;
            float daggerHitRaw = (u?.Agility ?? 0f) * daggerHitMult;
            b.Stat("Ночной обзор", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(HeiTalents.NightPassiveVisionBonus, "0")}")} к радиусу обзора ночью {DescriptionBlocks.Muted("(ночные раунды и «Ночь Чёрного Жнеца»)")}")
             .Stat("Кинжалы (A + ЛКМ)", $"{DescriptionBlocks.Val($"{maxDaggers} {chargeWord}")} · заряд за {DescriptionBlocks.Sec(restoreTime, "0.#")} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(daggerRange, "0"))} · попадание {DescriptionBlocks.Damage(daggerHitRaw, $"{DescriptionBlocks.Num(daggerHitMult, "0.##")} × ЛОВ", isPure: false)} · лежат {DescriptionBlocks.Sec(daggerLifetime, "0.#")}")
             .Stat("Электросеть", $"связь до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerMaxLinkRange, "0"))} · {DescriptionBlocks.Ctrl($"замедление передвижения и рывков {slowPct}%")} · {DescriptionBlocks.Damage(shockRaw, $"{DescriptionBlocks.Num(shockMult, "0.##")} × ЛОВ", isPure: false)} каждые {DescriptionBlocks.Sec(HeiTalents.DaggerWireShockInterval, "0.##")}")
             .Stat("Проводящие объекты", $"электризуются кинжалами и проводами на {DescriptionBlocks.Sec(HeiTalents.DaggerPropElectrifyDuration, "0.#")}: радиус {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.DaggerPropElectrifyShockRange, "0")}")} · {DescriptionBlocks.Damage(propShockRaw, $"{DescriptionBlocks.Num(HeiTalents.DaggerPropElectrifyAgiMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Ctrl($"замедление {Mathf.RoundToInt(HeiTalents.ElectrifiedPropSlowPercent)}% ({DescriptionBlocks.Sec(HeiTalents.ElectrifiedPropSlowDuration, "0.##")})")}")
             .Stat("Электрический импульс", $"от своих кинжалов, проводов и объектов: скорость {DescriptionBlocks.Guard(surgeMs.ToString())} на {surgeDurText} без снятия невидимости и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEDuration, "0.#")}")} к активному {DescriptionBlocks.Val("E")} {DescriptionBlocks.Muted($"(до +{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEMaxTotal, "0.#")})")}");

            if (HeiTalents.HasFakeDeath(u) && d != null)
            {
                b.TalentPoints("yellow", "ПРИТВОРНАЯ СМЕРТЬ", "Hud/hei_d_active",
                    "Применяется в оглушении (включая сбитый W): снимает ослабления, поглощает удар и показывает врагам труп и смерть Хэя в ленте и панели.",
                    "Маскировка хамелеона прерывается при получении или нанесении урона.",
                    $"Кинжалы ({DescriptionBlocks.Val("A + ЛКМ")}) {DescriptionBlocks.Guard("проходят сквозь здания")} и дают обзор в радиусе {DescriptionBlocks.Guard(DescriptionBlocks.Num(HeiTalents.FakeDeathDaggerVisionRadius, "0"))}; кинжал {DescriptionBlocks.Val("F")} также проходит сквозь стены.");
            }
            if (HeiTalents.HasAirVolley(u))
            {
                b.Talent("yellow", "ЗАЛП КЛИНКОВ",
                    $"В полёте {DescriptionBlocks.Val("W")} открывает воздушную {DescriptionBlocks.Val("F")} ({DescriptionBlocks.Sec(HeiTalents.DaggerVolleyCooldown, "0.#")}) и воздушную {DescriptionBlocks.Val("T")} ({DescriptionBlocks.Sec(HeiTalents.AirTDropCooldown, "0.#")}).");
            }
            if (hasDaggerNet)
            {
                b.Talent("yellow", "СЕТЬ КЛИНКОВ",
                    $"Кинжалы: {DescriptionBlocks.Val($"{HeiTalents.DaggerBaseMaxCharges} → {HeiTalents.DaggerMaxCharges}")} зарядов, заряд за {DescriptionBlocks.Val($"{DescriptionBlocks.Num(HeiTalents.DaggerChargeRestoreTime, "0.#")} → {DescriptionBlocks.Sec(HeiTalents.DaggerTalentChargeRestoreTime, "0.#")}")}, дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(daggerRange, "0"))}.");
            }
            return b.ToString();
        }

        static readonly AbilityVisual HeiQ = new AbilityVisual
        {
            Icon = "Hud/hei_q",
            Title = "Стальной трос",
            Clip = "spell_1",
            CastFadeIn = 0.05f,
            Rate = 2.88f,
            Tail = 0.22f,
            TailRate = 1.80f,
            PlayOutRate = 1.60f,
            CastSound = "Billy/Knives/bknife_draw02",
            ExecuteSound = "Vespa/vespa_slash_1",
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiQ q)) return null;
                float range = q.EffectiveRange(u);
                int slowPct = Mathf.RoundToInt(q.EffectiveShockSlowPercent(u));
                float tetherDur = q.EffectiveTetherDuration(u);
                float qDmgScale = Core.HeiQ.EffectiveQDamageScale(u);
                float hitMult = q.HitDamageAgiMult * qDmgScale;
                float shockMult = q.ShockTickAgiMult * qDmgScale;
                int maxCharges = q.EffectiveMaxCharges(u);
                float wallMult = Core.HeiW.EffectiveTowWallSlamBonusAgiMult(u);
                string propMode = q.TargetsProps
                    ? DescriptionBlocks.Val("герои, кинжалы и объекты")
                    : DescriptionBlocks.Accent("только герои и кинжалы");
                var b = DescriptionBlocks.Create()
                    .Summary($"Выпускает проводящий трос по прямой сквозь стены до первого врага, своего кинжала или проводящего объекта. Привязывает врага на {DescriptionBlocks.Sec(tetherDur, "0.#")} и бьёт его разрядами тока.")
                    .Stat("Попадание", $"{DescriptionBlocks.Damage(q.RawHitDamage(u), $"{DescriptionBlocks.Num(hitMult, "0.##")} × ЛОВ", isPure: false)} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q.HitRadius * 2f, "0"))} · {DescriptionBlocks.Guard("сквозь стены")}" + (maxCharges > 1 ? $" · {DescriptionBlocks.Guard($"{maxCharges} заряда")}" : ""))
                    .Stat("Разряды", $"{DescriptionBlocks.Val(q.ShockTicks.ToString())} импульса за {DescriptionBlocks.Sec(q.ShockDuration, "0.##")} · {DescriptionBlocks.Damage(q.RawShockTickDamage(u), $"{DescriptionBlocks.Num(shockMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Ctrl($"замедление {slowPct}% ({DescriptionBlocks.Sec(q.ShockSlowDuration, "0.##")})")}")
                    .Stat("Трос", $"держится {DescriptionBlocks.Sec(tetherDur, "0.#")} · {DescriptionBlocks.Ctrl("запрет отхода")} · разрыв > {DescriptionBlocks.Val(DescriptionBlocks.Num(q.TetherBreakRange, "0"))}")
                    .Stat("Проводящие объекты", $"электризует на {DescriptionBlocks.Sec(q.PropElectrifyDuration, "0.#")}: радиус {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(q.PropShockRange, "0")}")} · {DescriptionBlocks.Damage(q.RawPropShockDamage(u), $"{DescriptionBlocks.Num(q.PropShockAgiMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Ctrl($"замедление {Mathf.RoundToInt(q.PropShockSlowPercent)}% ({DescriptionBlocks.Sec(q.PropShockSlowDuration, "0.##")})")} · даёт Хэю импульс ({DescriptionBlocks.Val("D")})")
                    .Stat("Свои кинжалы", $"поднимает кинжал в воздух на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.DaggerAirHoverDuration, "0.#"))} как бесплатную опору для {DescriptionBlocks.Val("W")} (если на линии троса есть враг — приоритет всегда у врага); клик по парящему кинжалу — дальность {DescriptionBlocks.Accent(DescriptionBlocks.Num(q.EffectiveAirDaggerRange(u), "0"))}")
                    .Note($"Применяется в полёте {DescriptionBlocks.Val("W")} без его отмены (привязанный враг летит за Хэем, трос сохраняется после приземления). ПКМ по иконке: {propMode}.");
                if (q.Recast is Core.HeiQRecast r)
                {
                    float throwMult = Core.HeiW.TowUnitThrowAgiMult * qDmgScale;
                    float throwRaw = (u?.Agility ?? 0f) * throwMult;
                    int q2Lvl = r.EffectiveCombatLevel(u);
                    string q2LvlText = q2Lvl > 0 ? $"LVL {q2Lvl}" : "без LVL";
                    b.Recast(
                        $"РЕКАСТ Q2 · {HeiQRecast.Title.ToUpperInvariant()}",
                        $"Окно {DescriptionBlocks.Val(DescriptionBlocks.Sec(tetherDur, "0.#"))} {DescriptionBlocks.Muted($"({q2LvlText})")}: притягивает привязанного врага (вырывая из {DescriptionBlocks.Val("F")}) или объект, раскручивает с {DescriptionBlocks.Ctrl("полным оглушением")} и швыряет в точку до {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiW.TowThrowMaxRange, "0"))} {DescriptionBlocks.Muted($"(радиус {DescriptionBlocks.Num(Core.HeiW.TowThrowImpactRadius, "0")})")} — враг: {DescriptionBlocks.Damage(throwRaw, $"{DescriptionBlocks.Num(throwMult, "0.##")} × ЛОВ", isPure: false)} + удар о стену; бросок объекта из полёта {DescriptionBlocks.Val("W")} сильнее. Парящий кинжал перемещает в точку до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirMoveMaxRange, "0"))}.",
                        "Hud/hei_q2");
                }
                if (HeiTalents.HasHighVoltageWire(u))
                {
                    b.Talent("white", "ВЫСОКОЕ НАПРЯЖЕНИЕ",
                        $"Дальность {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.Range, "0")} → {DescriptionBlocks.Num(range, "0")}")}, замедление {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt(q.ShockSlowPercent)}% → {slowPct}%")}, удар о стену Q2 {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.HeiW.TowUnitWallBonusAgiMult, "0.##")} → +{DescriptionBlocks.Num(wallMult, "0.##")} × ЛОВ")}.");
                }
                if (HeiTalents.HasShadowDouble(u))
                {
                    int qBonusPct = Mathf.RoundToInt((HeiTalents.ShadowDoubleQDamageMult - 1f) * 100f);
                    b.Talent("yellow", "ТЕНЕВОЙ ДВОЙНИК",
                        $"{DescriptionBlocks.Guard($"{maxCharges} заряда Q")} (заряд за {DescriptionBlocks.Sec(q.EffectiveChargeRestoreTime(u), "0.#")}), урон Q и Q2 {DescriptionBlocks.Accent($"+{qBonusPct}%")}, трос {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(q.TetherDuration, "0.#")} → {DescriptionBlocks.Sec(tetherDur, "0.#")}")}.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual HeiQRecast = new AbilityVisual
        {
            Icon = "Hud/hei_q2",
            Title = "Рывок троса",
            Shake = 2.2f,
            ShakeSeconds = 0.09f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiQRecast r)) return null;
                float qDmgScale = Core.HeiQ.EffectiveQDamageScale(u);
                float throwMult = Core.HeiW.TowUnitThrowAgiMult * qDmgScale;
                float throwRaw = (u?.Agility ?? 0f) * throwMult;
                float wallMult = Core.HeiW.EffectiveTowWallSlamBonusAgiMult(u);
                bool targetsProps = r.Primary?.TargetsProps ?? false;
                string propMode = targetsProps
                    ? DescriptionBlocks.Val("герои, кинжалы и объекты")
                    : DescriptionBlocks.Accent("только герои и кинжалы");
                var b = DescriptionBlocks.Create()
                    .Summary($"Притягивает привязанного врага (вырывая даже из {DescriptionBlocks.Val("F")}) или объект, раскручивает ({DescriptionBlocks.Ctrl("полное оглушение")} на время крутки) и швыряет в выбранную точку — работает на земле и в полёте {DescriptionBlocks.Val("W")}. Парящий кинжал перемещает в указанную точку.")
                    .Stat("Бросок", $"дальность до {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiW.TowThrowMaxRange, "0"))} · удар по площади {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiW.TowThrowImpactRadius, "0"))}")
                    .Stat("Враг", $"{DescriptionBlocks.Damage(throwRaw, $"{DescriptionBlocks.Num(throwMult, "0.##")} × ЛОВ", isPure: false)} · о стену {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(wallMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(Core.HeiW.TowUnitWallStun, "0.##"))}{DescriptionBlocks.Muted(")")} · столкновение {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(Core.HeiW.TowUnitBowlingAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(")}{DescriptionBlocks.Ctrl("0.45\u00A0с")}{DescriptionBlocks.Muted(")")}")
                    .Stat("Объекты", $"тяжёлые {DescriptionBlocks.Damage(r.RawPropHeavyDamage(u), $"{DescriptionBlocks.Num(r.PropHeavyAgiMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.PropHeavyStun, "0.##"))}) · лёгкие {DescriptionBlocks.Damage(r.RawPropLightDamage(u), $"{DescriptionBlocks.Num(r.PropLightAgiMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.PropLightStun, "0.##"))}) · {DescriptionBlocks.Muted($"из полёта W: ×{DescriptionBlocks.Num(HeiTalents.AirPropThrowDamageMultiplier, "0.#")} урона, +{DescriptionBlocks.Sec(HeiTalents.AirPropThrowStunBonus, "0.##")} оглушения")}")
                    .Stat("Свой кинжал", $"перемещает до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirMoveMaxRange, "0"))} и обновляет зависание на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.DaggerAirHoverDuration, "0.#"))} {DescriptionBlocks.Muted("(бесплатная опора для W)")}")
                    .Note($"ПКМ по иконке: {propMode}.");
                if (HeiTalents.HasHighVoltageWire(u))
                {
                    b.Talent("white", "ВЫСОКОЕ НАПРЯЖЕНИЕ",
                        $"Удар брошенного врага о стену: {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.HeiW.TowUnitWallBonusAgiMult, "0.##")} → +{DescriptionBlocks.Num(wallMult, "0.##")} × ЛОВ")}.");
                }
                if (HeiTalents.HasShadowDouble(u))
                {
                    int qBonusPct = Mathf.RoundToInt((HeiTalents.ShadowDoubleQDamageMult - 1f) * 100f);
                    b.Talent("yellow", "ТЕНЕВОЙ ДВОЙНИК",
                        $"Урон броска врага Q2 увеличен на {DescriptionBlocks.Accent($"+{qBonusPct}%")}.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual HeiW = new AbilityVisual
        {
            Icon = "Hud/hei_w",
            Title = "Я вижу неотсосанные члены?!",
            RejectReason = (sim, hero, _, ability) =>
            {
                if (!(ability is Core.HeiW w) || w.IsWireAttached || w.HasUnlimitedCharges(sim, hero) || w.Charges > 0)
                    return null;
                System.Span<System.Numerics.Vector3> air = stackalloc System.Numerics.Vector3[1];
                return w.GetPriorityAirAnchors(sim, hero, air) > 0 ? null : "НЕТ ЗАРЯДОВ";
            },
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiW w)) return null;
                int airDaggerPct = Mathf.RoundToInt((HeiTalents.DaggerAirThrowRangeMultiplier - 1f) * 100f);
                var b = DescriptionBlocks.Create()
                    .Summary("Цепляется тросом за стену, опору или парящий кинжал и с ускорением подтягивается к точке. Высокие опоры и парящие кинжалы поднимают в 3D-полёт, низкие — притягивают по земле.")
                    .Stat("Дальность и заряды", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(w.MaxRange, "0"))} · зарядов {DescriptionBlocks.Val(w.EffectiveMaxCharges(u).ToString())} · заряд за {DescriptionBlocks.Sec(w.EffectiveChargeRestoreTime(u), "0.#")} · {DescriptionBlocks.Guard("парящий кинжал не тратит заряд")}")
                    .Stat("Падение (SS)", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(w.SlamRadius, "0"))} · {DescriptionBlocks.Damage(w.RawSlamDamage(u), $"{DescriptionBlocks.Num(w.SlamDamageAgiMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(w.SlamStunDuration, "0.##")}")} {DescriptionBlocks.Muted($"(LVL {w.SlamCombatLevel})")}")
                    .Stat("Сбитие уроном", $"вражеский урон {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(HeiTalents.WInterruptMinDamage, "0")}")} прерывает полёт и оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.WInterruptAirStunDuration, "0.##"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(HeiTalents.WInterruptGroundStunDuration, "0.##")} на земле)")}")
                    .Note($"В воздухе: повторное {DescriptionBlocks.Val("W")} мгновенно перецепляется (в пустоту — отпускает), {DescriptionBlocks.Val("E")} позволяет уйти в рывок из воздуха, {DescriptionBlocks.Val("A + ЛКМ")} бросает 1 кинжал (+{airDaggerPct}% дальности), двойное {DescriptionBlocks.Val("S")} обрушивает вниз. Не снимает невидимость {DescriptionBlocks.Val("E")} и утаскивает привязанного тросом {DescriptionBlocks.Val("Q")} врага.");
                if (HeiTalents.HasExtraWireCharge(u))
                {
                    b.Talent("white", "ЗАПАСНАЯ КАТУШКА",
                        $"Макс. зарядов W увеличено на {DescriptionBlocks.Guard($"+{HeiTalents.ExtraWireBonusWCharges}")}.");
                }
                if (HeiTalents.HasAirVolley(u))
                {
                    float baseAirSlamRaw = (u?.Agility ?? 0f) * HeiTalents.DaggerVolleySlamBaseAgiMult;
                    float perDaggerRaw = (u?.Agility ?? 0f) * HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger;
                    float elecSlamRadius = w.SlamRadius + HeiTalents.DaggerVolleySlamRadiusBonus;
                    b.TalentPoints("yellow", "ЗАЛП КЛИНКОВ", null,
                        $"В полёте {DescriptionBlocks.Val("W")} нажатие {DescriptionBlocks.Val("F")} (отдельная перезарядка {DescriptionBlocks.Sec(HeiTalents.DaggerVolleyCooldown, "0.#")}) обрушивает в точку все оставшиеся кинжалы, затем телепортирует Хэя над центром для усиленного {DescriptionBlocks.Val("SS")} (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(elecSlamRadius, "0"))}, {DescriptionBlocks.Val($"LVL {Simulation.BoostCombatLevel(u, HeiTalents.DaggerVolleySlamCombatLevel)}")}, база {DescriptionBlocks.Damage(baseAirSlamRaw, $"{DescriptionBlocks.Num(HeiTalents.DaggerVolleySlamBaseAgiMult, "0.##")} × ЛОВ", isPure: false)} + {DescriptionBlocks.Damage(perDaggerRaw, $"{DescriptionBlocks.Num(HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger, "0.##")} × ЛОВ", isPure: false)} за клинок).",
                        $"В полёте {DescriptionBlocks.Val("W")} нажатие {DescriptionBlocks.Val("T")} (отдельная перезарядка {DescriptionBlocks.Sec(HeiTalents.AirTDropCooldown, "0.#")}) обрушивает Хэя ударом заряженной руки о землю: урон и оглушение в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.AirTDropSlamRadius, "0"))}, затем расходится электрическая волна радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.AirTDropElectrifyRadius, "0"))}, которая {DescriptionBlocks.Val($"{HeiTalents.AirTDropWaveShockHits} раза")} бьёт током задетых врагов, электризует проводящие объекты по пути и ночью отключает городское освещение на {DescriptionBlocks.Sec(HeiTalents.AirTDropLightsOutDuration, "0")}.");
                }
                if (HeiTalents.HasSkyReaper(u))
                {
                    float slashRaw = (u?.Agility ?? 0f) * HeiTalents.SkyReaperSlashAgiMult;
                    float slamRaw = (u?.Agility ?? 0f) * HeiTalents.SkyReaperSlamVictimAgiMult;
                    b.TalentPoints("red", "ГРОЗА ЧЛЕНОВ", "Hud/hei_w",
                        $"{DescriptionBlocks.Guard($"+{HeiTalents.SkyReaperBonusWCharges}")} макс. заряд W; можно цепляться за союзных героев и врагов.",
                        $"Пролёт рядом с врагом (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.SkyReaperGrabRadius, "0"))}, {DescriptionBlocks.Val($"LVL {Simulation.BoostCombatLevel(u, 2)}")}) подбрасывает его в небо: {DescriptionBlocks.Val(HeiTalents.SkyReaperSlashCount.ToString())} удара по {DescriptionBlocks.Damage(slashRaw, $"{DescriptionBlocks.Num(HeiTalents.SkyReaperSlashAgiMult, "0.##")} × ЛОВ", isPure: false)} и падение на {DescriptionBlocks.Damage(slamRaw, $"{DescriptionBlocks.Num(HeiTalents.SkyReaperSlamVictimAgiMult, "0.##")} × ЛОВ", isPure: false)} с {DescriptionBlocks.Ctrl($"оглушением {DescriptionBlocks.Sec(w.SlamStunDuration, "0.##")}")} по площади {DescriptionBlocks.Muted($"(повтор на цель через {DescriptionBlocks.Sec(HeiTalents.SkyReaperTargetCooldown, "0.#")})")}.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual HeiE = new AbilityVisual
        {
            Title = "Теневой рывок",
            Icon = "Hud/hei_e",
            Clip = "spell_4",
            Rate = 2.0f,
            DashClip = "spell_2",
            DashRate = 1.0f,
            PlayOutRate = 1.2f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiE e)) return null;
                float dashDist = e.EffectiveDashDistance(u);
                float ambushRadius = e.EffectiveAmbushRadius(u);
                float ambushWindow = e.EffectiveAmbushWindow(u);
                bool passesBuildings = HeiTalents.HasShadowDouble(u);
                var b = DescriptionBlocks.Create()
                    .Summary(passesBuildings
                        ? "Рывок к курсору сквозь здания: скрывает Хэя в невидимости, ускоряет и открывает зону выпада — атака по врагу в радиусе мгновенно переносит за спину цели с ударом."
                        : "Рывок к курсору (останавливается о здания): скрывает Хэя в невидимости, ускоряет и открывает зону выпада — атака по врагу в радиусе мгновенно переносит за спину цели с ударом.")
                    .Stat("Рывок", $"дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(e.DashSpeed, "0"))} · " + (passesBuildings ? DescriptionBlocks.Guard("сквозь здания и из воздуха W") : DescriptionBlocks.Guard("из воздуха W")))
                    .Stat("Невидимость и выпад", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(ambushRadius, "0"))} · {DescriptionBlocks.Guard(DescriptionBlocks.Sec(ambushWindow, "0.#"))} · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(e.AmbushMoveSpeedBonus, "0")}")} скорости · {DescriptionBlocks.Damage(e.RawStrikeDamage(u), $"{DescriptionBlocks.Num(e.StrikeAgiMult, "0.##")} × ЛОВ", isPure: false)}")
                    .Note($"Трос {DescriptionBlocks.Val("W")} не снимает невидимость. Электрический импульс ({DescriptionBlocks.Val("D")}) продлевает активное {DescriptionBlocks.Val("E")} и невидимость на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEDuration, "0.#")}")} (до {DescriptionBlocks.Val($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEMaxTotal, "0.#")}")}).");
                if (HeiTalents.HasShadowStep(u))
                {
                    b.Talent("white", "ШАГ В ТЕНИ",
                        $"Рывок {DescriptionBlocks.Val($"{DescriptionBlocks.Num(e.DashDistance, "0")} → {DescriptionBlocks.Num(dashDist, "0")}")}, радиус выпада {DescriptionBlocks.Val($"{DescriptionBlocks.Num(e.AmbushRadius, "0")} → {DescriptionBlocks.Num(ambushRadius, "0")}")}, длительность {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(e.AmbushWindow, "0.#")} → {DescriptionBlocks.Sec(ambushWindow, "0.#")}")}.");
                }
                if (HeiTalents.HasShadowDouble(u))
                {
                    int pct = Mathf.RoundToInt(HeiTalents.ShadowDoubleDamageRatio * 100f);
                    float propShockRaw = (u?.Agility ?? 0f) * HeiTalents.ShadowDoubleElectrifyAgiMult;
                    int qBonusPct = Mathf.RoundToInt((HeiTalents.ShadowDoubleQDamageMult - 1f) * 100f);
                    b.TalentPoints("yellow", "ТЕНЕВОЙ ДВОЙНИК", null,
                        $"Первый рывок {DescriptionBlocks.Val("E")} {DescriptionBlocks.Guard("проходит сквозь здания")}; второй рывок {DescriptionBlocks.Val("E")} в окне выпада {DescriptionBlocks.Muted("(останавливается о здания)")}.",
                        $"Усиливает {DescriptionBlocks.Val("Q")}: {DescriptionBlocks.Guard("2 заряда")}, урон Q и Q2 {DescriptionBlocks.Accent($"+{qBonusPct}%")}, трос {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ShadowDoubleQTetherDurationBonus, "0.#")}")}.",
                        $"Под {DescriptionBlocks.Val("E")} электризует ближайшие проводящие объекты (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyRadius, "0"))}) на {DescriptionBlocks.Sec(HeiTalents.ShadowDoubleElectrifyDuration, "0.#")}: врагам {DescriptionBlocks.Damage(propShockRaw, $"{DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyAgiMult, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Ctrl($"замедление {Mathf.RoundToInt(HeiTalents.ElectrifiedPropSlowPercent)}% ({DescriptionBlocks.Sec(HeiTalents.ElectrifiedPropSlowDuration, "0.##")})")} в радиусе {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyShockRange, "0")}")}, Хэю — импульс ({DescriptionBlocks.Val("D")}).",
                        $"При выпаде за спину клон наносит встречный удар с противоположной стороны на {DescriptionBlocks.Damage(e.RawCloneStrikeDamage(u), $"{pct}%", isPure: false)}.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual HeiF = new AbilityVisual
        {
            Title = "Стальная паутина",
            Icon = "Hud/hei_f",
            Clip = "spell_1",
            CastFadeIn = 0.05f,
            Rate = 2.8f,
            Tail = 0.18f,
            TailRate = 1.6f,
            PlayOutRate = 1.5f,
            CastSound = "Billy/Knives/bknife_draw01",
            ExecuteSound = "Vespa/vespa_pierce_1_1",
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiF f)) return null;
                float range = f.EffectiveRange(u);
                float speed = f.EffectiveSpeed(u);
                float rootDur = f.EffectiveRootDuration(u);
                float lockMult = f.LockAgiMult + (HeiTalents.HasSteelThreadMastery(u) ? HeiTalents.SteelThreadFLockBonusAgiMult : 0f);
                float lockRaw = (u?.Agility ?? 0f) * lockMult;
                float totalRaw = f.RawHitDamage(u) + f.RawStakeDamage(u) * Core.HeiF.StakeCount + lockRaw;
                int consumeDmgPct = Mathf.RoundToInt((HeiTalents.DaggerConsumeDamageMultiplier - 1f) * 100f);
                var b = DescriptionBlocks.Create()
                    .Summary("Бросает кинжал по прямой до первого врага или препятствия. При попадании во врага оплетает его стальной паутиной, нанося серию ударов и обездвиживая цель.")
                    .Stat("Бросок", $"{DescriptionBlocks.Damage(f.RawHitDamage(u), $"{DescriptionBlocks.Num(f.HitDamageAgiMult, "0.##")} × ЛОВ", isPure: false)} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(speed, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(f.HitRadius * 2f, "0"))}")
                    .Stat("Паутина", $"{DescriptionBlocks.Val(Core.HeiF.StakeCount.ToString())} × {DescriptionBlocks.Damage(f.RawStakeDamage(u), $"{DescriptionBlocks.Num(f.StakeAgiMult, "0.##")} × ЛОВ", isPure: false)} + {DescriptionBlocks.Damage(lockRaw, $"{DescriptionBlocks.Num(lockMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Ctrl($"обездвиживание {DescriptionBlocks.Sec(rootDur, "0.##")}")} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(totalRaw, "0")})")}")
                    .Stat("Подбор кинжалов", $"обновляет дальность полёта от каждого клинка на пути и усиливает урон на {DescriptionBlocks.Accent($"+{consumeDmgPct}%")} {DescriptionBlocks.Muted("(один раз за применение)")}")
                    .Note(HeiTalents.HasSteelThreadMastery(u)
                        ? "Во время плетения защищён щитом LVL 1 (360°); пробитие щита с оглушением прерывает серию. Обездвиживание снимается развеиванием."
                        : "Хэй уязвим во время плетения — оглушение прерывает серию. Обездвиживание снимается развеиванием.");
                if (HeiTalents.HasSteelThreadMastery(u))
                {
                    b.Talent("white", "ТОНКАЯ ПАУТИНА",
                        $"Урон замыкания {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(f.LockAgiMult, "0.##")} → {DescriptionBlocks.Num(lockMult, "0.##")} × ЛОВ")}, круговой щит {DescriptionBlocks.Guard("LVL 1 (360°)")} при плетении.");
                }
                if (HeiTalents.HasAirVolley(u))
                {
                    b.Talent("yellow", "ЗАЛП КЛИНКОВ",
                        $"В полёте {DescriptionBlocks.Val("W")} открывает отдельную способность {DescriptionBlocks.Val("F")} (отдельная перезарядка {DescriptionBlocks.Sec(f.AirVolley != null ? f.AirVolley.EffectiveCooldown(u) : HeiTalents.DaggerVolleyCooldown, "0.#")}): обрушивает все оставшиеся клинки с телепортом и усиленным падением {DescriptionBlocks.Val("SS")}.");
                }
                if (HeiTalents.HasFakeDeath(u))
                {
                    b.Talent("yellow", "ПРИТВОРНАЯ СМЕРТЬ",
                        $"Кинжал {DescriptionBlocks.Val("F")} {DescriptionBlocks.Guard("проходит сквозь стены")}.");
                }
                if (HeiTalents.HasDaggerNetwork(u))
                {
                    int spdPct = Mathf.RoundToInt((HeiTalents.DaggerNetworkFSpeedMultiplier - 1f) * 100f);
                    b.Talent("yellow", "СЕТЬ КЛИНКОВ",
                        $"Дальность {DescriptionBlocks.Val($"{DescriptionBlocks.Num(f.Range, "0")} → {DescriptionBlocks.Num(range, "0")}")}, скорость {DescriptionBlocks.Accent($"+{spdPct}%")}, паутина до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.DaggerNetworkFWebDuration, "0.#"))}.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual HeiFAirVolley = new AbilityVisual
        {
            Title = "Залп клинков",
            Icon = "Hud/hei_f",
            RejectReason = (sim, hero, _, ability) =>
                HeiDaggerNetwork.Of(hero) is Core.HeiDaggerNetwork net && !(sim?.Wtf ?? false) && net.Charges <= 0
                    ? "НЕТ КИНЖАЛОВ"
                    : null,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiFAirVolley av)) return null;
                var w = Core.HeiW.Of(u);
                var net = Core.HeiDaggerNetwork.Of(u);
                float range = av.RangeHintFor(u);
                float baseSlamMult = HeiTalents.DaggerVolleySlamBaseAgiMult;
                float perDaggerMult = HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger;
                float baseSlamRaw = (u?.Agility ?? 0f) * baseSlamMult;
                float perDaggerRaw = (u?.Agility ?? 0f) * perDaggerMult;
                float slamRadius = (w?.SlamRadius ?? 260f) + HeiTalents.DaggerVolleySlamRadiusBonus;
                int charges = net != null ? net.Charges : 0;
                float hitMult = net?.HitAgiMult ?? HeiTalents.DaggerHitAgiMult;
                float hitRaw = (u?.Agility ?? 0f) * hitMult;
                return DescriptionBlocks.Create()
                    .Summary("В полёте W обрушивает в выбранную точку все оставшиеся электрические кинжалы, затем мгновенно переносит Хэя над центром для усиленного падения SS.")
                    .Stat("Залп", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · сейчас зарядов {DescriptionBlocks.Val(charges.ToString())} · попадание кинжала {DescriptionBlocks.Damage(hitRaw, $"{DescriptionBlocks.Num(hitMult, "0.##")} × ЛОВ", isPure: false)}")
                    .Stat("Усиленный SS", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(slamRadius, "0"))} · {DescriptionBlocks.Val($"LVL {av.EffectiveCombatLevel(u)}")} · база {DescriptionBlocks.Damage(baseSlamRaw, $"{DescriptionBlocks.Num(baseSlamMult, "0.##")} × ЛОВ", isPure: false)} + {DescriptionBlocks.Damage(perDaggerRaw, $"{DescriptionBlocks.Num(perDaggerMult, "0.##")} × ЛОВ", isPure: false)} за клинок · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(w?.SlamStunDuration ?? 0.65f, "0.##")}")}")
                    .Note("Имеет собственную перезарядку, не зависящую от наземной «Стальной паутины» (F).")
                    .ToString();
            },
        };

        static readonly AbilityVisual HeiR = new AbilityVisual
        {
            Title = "Шквал Чёрного Жнеца",
            Icon = "Hud/hei_r",
            Clip = "spell_4",
            CastFadeIn = 0.08f,
            Rate = 1.0f,
            DashClip = "attack_2",
            DashRate = 2.45f,
            RecoveryRate = 1.45f,
            RecoveryLock = 0.22f,
            PlayOutRate = 1.35f,
            TargetRejectReason = (sim, hero, caster, ability, targetUnit) =>
            {
                if (sim == null || targetUnit == null || !(ability is Core.HeiR r) || !r.CanCastRFromW(caster))
                    return null;
                float range = r.UnitCastRangeFor(sim, caster, targetUnit);
                if (range > 0f && System.Numerics.Vector2.DistanceSquared(caster.Position, targetUnit.Position) > range * range)
                    return "СЛИШКОМ ДАЛЕКО";
                return null;
            },
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiR r)) return null;
                float stormSpeed = Core.HeiR.EffectiveStormSpeed(u);
                float strikeInterval = r.StrikeInterval / stormSpeed;
                float stormDur = r.EffectiveStormDurationFor(u);
                float nightMult = HeiTalents.HasNightEyes(u) ? HeiTalents.NightEyesRDamageMultiplier : 1f;
                float strikeMult = r.StrikeAgiMult * nightMult;
                float finisherMult = r.FinisherAgiMult * nightMult;
                float strikeRaw = (u?.Agility ?? 0f) * strikeMult;
                float finisherRaw = (u?.Agility ?? 0f) * finisherMult;
                float totalRaw = strikeRaw * r.StrikeCount + finisherRaw;
                var b = DescriptionBlocks.Create()
                    .Summary("После подготовки исчезает с карты в неуязвимости, мгновенно восполняет все заряды кинжалов и обрушивает серию теневых ударов по площади.")
                    .Stat("Область", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(r.Radius, "0"))} · длительность {DescriptionBlocks.Sec(stormDur, "0.##")} · {DescriptionBlocks.Guard("восполняет кинжалы")}")
                    .Stat("Шквал", $"{DescriptionBlocks.Val(r.StrikeCount.ToString())} ударов каждые {DescriptionBlocks.Sec(strikeInterval, "0.##")} · {DescriptionBlocks.Damage(strikeRaw, $"{DescriptionBlocks.Num(strikeMult, "0.##")} × ЛОВ", isPure: false)}")
                    .Stat("Финал", $"{DescriptionBlocks.Damage(finisherRaw, $"{DescriptionBlocks.Num(finisherMult, "0.##")} × ЛОВ", isPure: false)}" + (r.FinisherStun > 0f ? $" · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(r.FinisherStun, "0.##")}")}" : "") + $" {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(totalRaw, "0")})")}");
                if (HeiTalents.HasNightEyes(u))
                {
                    int dmgPct = Mathf.RoundToInt((HeiTalents.NightEyesRDamageMultiplier - 1f) * 100f);
                    b.Talent("white", "НОЧНОЙ ХИЩНИК",
                        $"Урон всех ударов R {DescriptionBlocks.Accent($"+{dmgPct}%")}; радиус обзора {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(HeiTalents.NightEyesVisionBonus, "0")}")}.");
                }
                if (HeiTalents.HasContractorJudgment(u))
                {
                    int speedPct = Mathf.RoundToInt((HeiTalents.RedRStormSpeedMultiplier - 1f) * 100f);
                    int ringCount = HeiDaggerNetwork.Of(u)?.EffectiveMaxCharges(u)
                        ?? (HeiTalents.HasDaggerNetwork(u) ? HeiTalents.DaggerMaxCharges : HeiTalents.DaggerBaseMaxCharges);
                    b.TalentPoints("red", "ПРИГОВОР КОНТРАКТОРА", null,
                        $"Способность становится направленной в цель (на себя или во врага; в полёте {DescriptionBlocks.Val("W")} — только во врага).",
                        $"На себя: шквал по площади вокруг Хэя, перезарядка {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.RedRAoECooldown, "0.#"))}, подготовка {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.RedRCastTime, "0.#"))}, скорость шквала {DescriptionBlocks.Accent($"+{speedPct}%")}, круг из {DescriptionBlocks.Val(ringCount.ToString())} кинжалов {DescriptionBlocks.Muted("(по макс. зарядам, радиус " + DescriptionBlocks.Num(HeiTalents.AoERDaggerRingRadius, "0") + ")")}.",
                        $"Во врага (дальность {DescriptionBlocks.Val($"{DescriptionBlocks.Num(r.TargetCastRange, "0")} + {DescriptionBlocks.Num(HeiTalents.RedRRangePerLightning, "0")} × молнии")}, разрыв подготовки при отходе дальше {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.RedRCastLeashBuffer, "0")}")} от дальности, перезарядка {DescriptionBlocks.Val($"{DescriptionBlocks.Num(HeiTalents.RedRTargetBaseCooldown, "0")} + {DescriptionBlocks.Num(HeiTalents.RedRCooldownPerLightning, "0.#")} × молнии")}, {DescriptionBlocks.Guard("подготовка не снимает невидимость")}): над врагами видна только Хэю шкала из {DescriptionBlocks.Val("5")} молний (здоровье < 50%, нет союзного героя в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.RedRIsolationRadius, "0"))}, враг не видел Хэя при нажатии, ночь, R уже применялось к цели в этом раунде).",
                        $"Уровни: {DescriptionBlocks.Val("0")} — только финальный удар; {DescriptionBlocks.Val("1")} — +7 ударов перед финалом; {DescriptionBlocks.Val("2")} — 7 ударов становятся {DescriptionBlocks.Accent("чистыми")} и бьют в один момент с финалом; {DescriptionBlocks.Val("3")} — круг из {DescriptionBlocks.Val(ringCount.ToString())} кинжалов вокруг цели {DescriptionBlocks.Muted("(по макс. зарядам)")}; {DescriptionBlocks.Val("4")} — без ограничения по дальности и {DescriptionBlocks.Guard($"уход в тень врага до {DescriptionBlocks.Sec(HeiTalents.RedR4ShadowMaxDuration, "0")}")} (выход серией по повторному R); {DescriptionBlocks.Val("5")} — в тени до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.RedR5ShadowMaxDuration, "0"))}, при выходе электризует объекты в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.RedR5ElectrifyRadius, "0"))} и притягивает все наэлектрилизованные в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.RedR5PullRadius, "0"))}.",
                        $"После R на цель на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.RedRMarkDuration, "0"))} вешается метка: подсвечивает врага и снижает его личный обзор на Хэя на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(HeiTalents.RedRVisionReductionPerStackPct, "0.#")}%")} за молнию.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual HeiT = new AbilityVisual
        {
            Title = "Прикосновение Контрактора",
            Icon = "Hud/hei_t",
            Clip = "spell_4",
            CastFadeIn = 0.03f,
            Rate = 2.6f,
            DashClip = "spell_2",
            DashRate = 1.0f,
            PlayOutRate = 1.4f,
            CastSound = "Zenitsu/zenitsu_d_mark2",
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiT t)) return null;
                int minHpPct = Mathf.RoundToInt((1f - t.ExecuteCapMissingHp) * 100f);
                int conductiveLvl = Simulation.BoostCombatLevel(u, t.CombatLevel + 1);
                int webRipPct = Mathf.RoundToInt((Core.HeiT.WebRipDamageMultiplier - 1f) * 100f);
                float condBonusMult = t.EffectiveConductiveBonusAgiMult(u);
                float condBonusRaw = (u?.Agility ?? 0f) * condBonusMult;
                int consumeDmgPct = Mathf.RoundToInt((HeiTalents.DaggerConsumeDamageMultiplier - 1f) * 100f);
                var b = DescriptionBlocks.Create()
                    .Summary("Выпад вперёд с захватом врага обнажённой ладонью. Удерживает цель в контакте, разрушает все барьеры и наносит разряд с уроном от недостающего здоровья.")
                    .Stat("Выпад и захват", $"дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(t.LungeDistance, "0"))} · контакт {DescriptionBlocks.Damage(t.RawContactDamage(u), $"{DescriptionBlocks.Num(t.ContactAgiMult, "0.##")} × ЛОВ", isPure: false)} · удержание {DescriptionBlocks.Sec(t.HoldDuration, "0.##")}")
                    .Stat("Разряд", $"{DescriptionBlocks.DamageRange(t.RawBaseDetonationDamage(u), t.RawMaxDetonationDamage(u), $"{DescriptionBlocks.Num(t.BaseAgiMult, "0.##")}–{DescriptionBlocks.Num(t.BaseAgiMult + t.MaxExecuteAgiMult, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"(макс. при ≤{minHpPct}% здоровья)")} · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(t.DetonationStun, "0.##")}")} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(t.KnockbackDistance, "0"))}")
                    .Stat("Подбор кинжалов", $"обновляет выпад от каждого клинка на пути и усиливает урон на {DescriptionBlocks.Accent($"+{consumeDmgPct}%")} {DescriptionBlocks.Muted("(один раз за применение)")}")
                    .Stat("По тросу Q / паутине F / сети", $"{DescriptionBlocks.Val($"LVL {conductiveLvl}")} · удержание {DescriptionBlocks.Sec(t.ConductiveHoldDuration, "0.##")} · {DescriptionBlocks.Damage(condBonusRaw, $"+{DescriptionBlocks.Num(condBonusMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Guard("+1 заряд W")}")
                    .Stat("Разрыв паутины F", $"рвёт паутину, усиливает разряд на {DescriptionBlocks.Accent($"+{webRipPct}%")} и отбрасывает на {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiT.WebRipKnockbackDistance, "0"))}")
                    .Note("Перед разрядом снимает все барьеры. Удержание прерывается оглушением или разрывом дистанции. Убийство разрядом возвращает +1 заряд W.");
                if (HeiTalents.HasConductiveOverload(u))
                {
                    float surgeDur = HeiTalents.ElectricPropSurgeDuration + HeiTalents.ConductiveOverloadPropSurgeDurationBonus;
                    b.Talent("white", "ПРОБОЙ ИЗОЛЯЦИИ",
                        $"Бонус по проводящей цели {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(t.ConductiveBonusAgiMult, "0.##")} → +{DescriptionBlocks.Num(condBonusMult, "0.##")} × ЛОВ")}; импульс ({DescriptionBlocks.Val("D")}) {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(HeiTalents.ElectricPropSurgeDuration, "0.#")} → {DescriptionBlocks.Sec(surgeDur, "0.#")}")}.");
                }
                if (HeiTalents.HasAirVolley(u))
                {
                    b.Talent("yellow", "ЗАЛП КЛИНКОВ",
                        $"В полёте {DescriptionBlocks.Val("W")} открывает отдельную способность {DescriptionBlocks.Val("T")} (отдельная перезарядка {DescriptionBlocks.Sec(t.AirDrop != null ? t.AirDrop.EffectiveCooldown(u) : HeiTalents.AirTDropCooldown, "0.#")}): Хэй обрушивается вниз заряженной рукой, наносит урон и оглушает рядом, после чего расходится электрическая волна (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.AirTDropElectrifyRadius, "0"))}), {DescriptionBlocks.Val($"{HeiTalents.AirTDropWaveShockHits} раза")} бьющая врагов током, электризующая объекты по пути и гасящая свет ночью.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual HeiTAirDrop = new AbilityVisual
        {
            Title = "Громовой спуск",
            Icon = "Hud/hei_t",
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiTAirDrop drop)) return null;
                float shockRaw = (u?.Agility ?? 0f) * HeiTalents.AirTDropElectrifyAgiMult;
                float waveTickRaw = drop.RawWaveShockDamage(u);
                return DescriptionBlocks.Create()
                    .Summary("В полёте W Хэй замахивается заряженной электричеством рукой и обрушивается на землю: поражает и оглушает врагов в эпицентре, после чего расходится электрическая волна, бьющая врагов током, электризующая объекты по пути и гасящая освещение ночью.")
                    .Stat("Удар падением", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(drop.SlamRadius, "0"))} · {DescriptionBlocks.Val($"LVL {drop.EffectiveCombatLevel(u)}")} · {DescriptionBlocks.Damage(drop.RawSlamDamage(u), $"{DescriptionBlocks.Num(drop.SlamDamageAgiMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(drop.SlamStunDuration, "0.##")}")}")
                    .Stat("Электрическая волна", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(drop.ElectrifyRadius, "0"))} · {DescriptionBlocks.Val($"{drop.WaveShockHits} разряда")} по {DescriptionBlocks.Damage(waveTickRaw, $"{DescriptionBlocks.Num(drop.WaveShockAgiMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Ctrl($"замедление {Mathf.RoundToInt(HeiTalents.AirTDropWaveSlowPercent)}% ({DescriptionBlocks.Sec(HeiTalents.AirTDropWaveSlowDuration, "0.##")})")}")
                    .Stat("Электризация по пути", $"проводящие объекты в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(drop.ElectrifyRadius, "0"))} на {DescriptionBlocks.Sec(HeiTalents.AirTDropElectrifyDuration, "0.#")} ({DescriptionBlocks.Damage(shockRaw, $"{DescriptionBlocks.Num(HeiTalents.AirTDropElectrifyAgiMult, "0.##")} × ЛОВ", isPure: false)}, замедление {Mathf.RoundToInt(HeiTalents.ElectrifiedPropSlowPercent)}%)")
                    .Stat("Ночь", $"дополнительно отключает уличные фонари и огни зданий на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(drop.LightsOutDuration, "0"))}")
                    .Note("Имеет собственную перезарядку, не зависящую от наземного «Прикосновения Контрактора» (T).")
                    .ToString();
            },
        };

        static readonly AbilityVisual HeiCombo = new AbilityVisual
        {
            Title = "Ночь Чёрного Жнеца",
            Icon = "Hud/hei_g",
            UnavailableStatus = "НУЖНА РЕЛИКВИЯ",
            Clip = "spell_4",
            Rate = 1.15f,
            PlayOutRate = 1.2f,
            RejectReason = (sim, hero, _, ability) =>
                sim != null && sim.Rounds.Enabled && !sim.Rounds.HasNoBuyPhase && !sim.Rounds.InBuyPhase
                && !(sim.Rounds.Duel.IsFighting && sim.Rounds.Duel.IsDuelist(hero))
                && ability is Core.HeiCombo combo && !combo.Active
                && !combo.IsLocked(sim, hero) && !combo.IsExhausted(sim, hero)
                    ? "ТОЛЬКО В ФАЗЕ ЗАКУПОК"
                    : null,
            Describe = a => DescribeHeiCombo(a, null),
            DescribeWithUnit = DescribeHeiCombo,
        };

        static string DescribeHeiCombo(Ability a, Unit u)
        {
            if (!(a is Core.HeiCombo g)) return null;
            var b = DescriptionBlocks.Create()
                .Summary($"Погружает арену в ночь {DescriptionBlocks.Guard("до конца раунда")}, ограничивая радиус обзора вражеских героев и электризуя проводящие объекты карты.")
                .Stat("Обзор врагов", $"радиус обзора героев ограничен до {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(g.EnemyVisionCap, "0"))} {DescriptionBlocks.Muted("(общий обзор союзников, вардов, базы и зоны сохраняется)")}")
                .Stat("Проводящие объекты", $"бьют врагов в радиусе {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(g.PropShockRange, "0")}")} на {DescriptionBlocks.Damage(g.RawPropShockDamage(u), $"{DescriptionBlocks.Num(g.PropShockAgiMult, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Ctrl($"замедляют на {Mathf.RoundToInt(g.PropShockSlowPercent)}% ({DescriptionBlocks.Sec(g.PropShockSlowDuration, "0.##")})")} · Хэю дают импульс ({DescriptionBlocks.Val("D")})")
                .Stat("Трос W", $"{DescriptionBlocks.Guard($"+{Core.HeiCombo.BlackoutBonusWCharges} макс. заряд")} и {DescriptionBlocks.Guard("−50% времени восстановления заряда")} до конца раунда")
                .Note("Требует личную реликвию. В раундовом матче применяется только в фазе закупок; перезарядка начинается после завершения раунда с блэкаутом. Активная ночь не сбивается вражескими комбо.");
            if (HeiTalents.HasConductiveOverload(u))
            {
                float surgeDur = HeiTalents.ElectricPropSurgeDuration + HeiTalents.ConductiveOverloadPropSurgeDurationBonus;
                b.Talent("white", "ПРОБОЙ ИЗОЛЯЦИИ",
                    $"Электрический импульс ({DescriptionBlocks.Val("D")}) длится {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(HeiTalents.ElectricPropSurgeDuration, "0.#")} → {DescriptionBlocks.Sec(surgeDur, "0.#")}")}.");
            }
            return b.ToString();
        }
    }
}
