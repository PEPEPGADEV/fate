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
            int slowPct = Mathf.RoundToInt(net?.WireSlowPercent ?? HeiTalents.DaggerWireSlowPercent);
            float surgeBase = HeiTalents.ElectricPropSurgeDuration;
            float surgeBuffed = surgeBase + HeiTalents.ConductiveOverloadPropSurgeDurationBonus;
            float surgeDur = HeiTalents.HasConductiveOverload(u) ? surgeBuffed : surgeBase;
            int surgeMs = Mathf.RoundToInt(HeiTalents.ElectricPropSurgeMoveSpeed);
            string surgeDurText = HeiTalents.HasConductiveOverload(u)
                ? DescriptionBlocks.Guard(DescriptionBlocks.Sec(surgeDur, "0.#"))
                : $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(surgeBase, "0.#"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(surgeBuffed, "0.#")} с «Пробоем изоляции»)")}";
            string chargeWord = maxDaggers == 3 ? "заряда" : "зарядов";
            string daggerStat = $"{DescriptionBlocks.Val($"{maxDaggers} {chargeWord}")} · восстановление {DescriptionBlocks.Sec(restoreTime, "0.#")} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(daggerRange, "0"))} · связь до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerMaxLinkRange, "0"))}: {DescriptionBlocks.Ctrl($"замедление передвижения и рывков {slowPct}%")} и {DescriptionBlocks.Damage(shockRaw, $"{DescriptionBlocks.Num(shockMult, "0.##")} × ЛОВ", isPure: false)} каждые {DescriptionBlocks.Sec(HeiTalents.DaggerWireShockInterval, "0.##")} {DescriptionBlocks.Muted("(бросок на ходу без прерывания движения и приказов; без оглушения; ПКМ — обычная атака)")}";
            int consumeDmgPct = Mathf.RoundToInt((HeiTalents.DaggerConsumeDamageMultiplier - 1f) * 100f);
            int airDaggerPct = Mathf.RoundToInt((HeiTalents.DaggerAirThrowRangeMultiplier - 1f) * 100f);
            string daggerNote = $"Электрические кинжалы (в полёте, при втыкании и через свои провода) электризуют металлические и электрические объекты карты на {DescriptionBlocks.Sec(HeiTalents.DaggerPropElectrifyDuration, "0.#")} (разряды в радиусе {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.DaggerPropElectrifyShockRange, "0")}")} на {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.DaggerPropElectrifyAgiMult, "0.##")} × ЛОВ")} и {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(HeiTalents.DaggerPropElectrifyStun, "0.##")}")}). Прохождение через собственные кинжалы или их провода даёт Хэю электрический импульс ({DescriptionBlocks.Guard(surgeMs.ToString())} скорости передвижения на {surgeDurText}, без урона и снятия невидимости) и продлевает активное {DescriptionBlocks.Val("E")} вместе с невидимостью на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEDuration, "0.#")}")} (до {DescriptionBlocks.Val($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEMaxTotal, "0.#")}")} за применение). В полёте {DescriptionBlocks.Val("W")} приказ {DescriptionBlocks.Val("A + ЛКМ")} бросает 1 электрический кинжал с увеличенной на {DescriptionBlocks.Accent($"+{airDaggerPct}%")} дальностью без прерывания полёта. Попадание троса {DescriptionBlocks.Val("Q")} в воткнутый кинжал сразу поднимает его в воздух (высота {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirHoverHeight, "0"))} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(HeiTalents.DaggerAirHoverDuration, "0.#"))}) как бесплатную опору для {DescriptionBlocks.Val("W")} (не тратит заряд), а {DescriptionBlocks.Val("Q2")} перемещает его в выбранную точку (до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirMoveMaxRange, "0"))}). Прохождение {DescriptionBlocks.Val("F")} или {DescriptionBlocks.Val("T")} по воткнутым кинжалам подбирает каждый клинок на пути и обновляет оставшуюся дальность и длительность полёта/выпада до полной от точки клинка (сброшенные в одно место не складываются; усиление урона {DescriptionBlocks.Accent($"+{consumeDmgPct}%")} срабатывает один раз за применение).";

            var b = DescriptionBlocks.Create();
            if (HeiTalents.HasFakeDeath(u) && d != null)
            {
                int msPct = Mathf.RoundToInt(d.MoveSpeedBonusPercent);
                b.Summary($"{DescriptionBlocks.Accent("Активно:")} на {DescriptionBlocks.Sec(d.ArmDuration, "0.#")} готовит инсценировку гибели {DescriptionBlocks.Guard("(применяется даже в оглушении)")}. Первый вражеский удар поглощается, противники видят смерть Хэя, а сам Хэй отпрыгивает от атакующего под маскировкой хамелеона (преломление силуэта).")
                 .Summary($"{DescriptionBlocks.Muted("Пассивно:")} скрывает текущее здоровье Хэя от противников — враги видят чёрную полосу здоровья и «?» вместо числа.")
                 .Stat("Отскок и хамелеон", $"дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(d.LeapDistance, "0"))} · {DescriptionBlocks.Guard($"хамелеон {DescriptionBlocks.Sec(d.InvisDuration, "0.#")}")} · {DescriptionBlocks.Accent($"+{msPct}%")} к скорости")
                 .Stat("Электрические кинжалы (A + ЛКМ)", daggerStat)
                 .Note(daggerNote)
                 .TalentPoints("yellow", "ПРИТВОРНАЯ СМЕРТЬ", "Hud/hei_d_active",
                     "Можно нажимать во время оглушения (включая падение после сбитого W); при срабатывании снимает ослабления, поглощает удар и уводит Хэя отскоком.",
                     "Враги видят труп Хэя, запись о его убийстве и серый портрет в верхней панели, пока маскировка хамелеона активна.",
                     "Маскировка хамелеона прерывается при получении или нанесении любого урона.");
            }
            else
            {
                b.Summary("Скрывает текущее здоровье Хэя от противников: враги видят чёрную полосу здоровья и «?» вместо числа.")
                 .Stat("Видимость", $"{DescriptionBlocks.Guard("Хэй и союзники")} видят здоровье как обычно · {DescriptionBlocks.Ctrl("враги")} видят чёрную полосу и «?»")
                 .Stat("Электрические кинжалы (A + ЛКМ)", daggerStat)
                 .Note(daggerNote);
            }
            if (hasDaggerNet)
            {
                b.Talent("yellow", "СЕТЬ КЛИНКОВ",
                    $"Заряды увеличены ({DescriptionBlocks.Val($"{HeiTalents.DaggerBaseMaxCharges} → {HeiTalents.DaggerMaxCharges}")}), восстановление ускорено ({DescriptionBlocks.Val($"{DescriptionBlocks.Num(HeiTalents.DaggerChargeRestoreTime, "0.#")} → {DescriptionBlocks.Sec(HeiTalents.DaggerTalentChargeRestoreTime, "0.#")}")}), дальность повышена до {DescriptionBlocks.Val(DescriptionBlocks.Num(daggerRange, "0"))}, а в полёте {DescriptionBlocks.Val("W")} нажатие {DescriptionBlocks.Val("F")} последовательно обрушивает все оставшиеся кинжалы при замедленном падении с телепортом и усиленным электрическим падением {DescriptionBlocks.Val("SS")}.");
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
                float surgeDur = HeiTalents.ElectricPropSurgeDuration
                    + (HeiTalents.HasConductiveOverload(u) ? HeiTalents.ConductiveOverloadPropSurgeDurationBonus : 0f);
                int surgeMs = Mathf.RoundToInt(HeiTalents.ElectricPropSurgeMoveSpeed);
                string propMode = q.TargetsProps
                    ? DescriptionBlocks.Val("«Герои, кинжалы и объекты» (по умолчанию)")
                    : DescriptionBlocks.Accent("«Герои и кинжалы» — игнорирует уличные объекты, но по-прежнему цепляет свои кинжалы");
                var b = DescriptionBlocks.Create()
                    .Summary($"Выпускает проводящий стальной трос по прямой сквозь стены и препятствия до первого врага, собственного электрического кинжала или уличного объекта (в режиме «Герои, кинжалы и объекты»). Попадание во врага наносит магический урон, бьёт цель разрядами тока с замедлением и привязывает тросом на {DescriptionBlocks.Sec(tetherDur, "0.#")} — враг не может отходить от Хэя и лишается телепортов.")
                    .Stat("Попадание", $"{DescriptionBlocks.Damage(q.RawHitDamage(u), $"{DescriptionBlocks.Num(hitMult, "0.##")} × ЛОВ", isPure: false)} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q.HitRadius * 2f, "0"))} · {DescriptionBlocks.Guard("сквозь препятствия")}" + (maxCharges > 1 ? $" · {DescriptionBlocks.Guard($"{maxCharges} заряда")}" : ""))
                    .Stat("Разряды тока", $"{DescriptionBlocks.Val(q.ShockTicks.ToString())} импульса за {DescriptionBlocks.Sec(q.ShockDuration, "0.##")} · {DescriptionBlocks.Damage(q.RawShockTickDamage(u), $"{DescriptionBlocks.Num(shockMult, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Ctrl($"замедление {slowPct}% на {DescriptionBlocks.Sec(q.ShockSlowDuration, "0.##")}")} за импульс")
                    .Stat("Трос на цели", $"держится {DescriptionBlocks.Sec(tetherDur, "0.#")} · {DescriptionBlocks.Ctrl("запрет отхода и телепортов")} · рвётся дальше {DescriptionBlocks.Val(DescriptionBlocks.Num(q.TetherBreakRange, "0"))}")
                    .Stat("Уличные объекты", $"электризует на {DescriptionBlocks.Sec(q.PropElectrifyDuration, "0.#")}: бьют врагов в радиусе {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(q.PropShockRange, "0")}")} на {DescriptionBlocks.Damage(q.RawPropShockDamage(u), $"{DescriptionBlocks.Num(q.PropShockAgiMult, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(q.PropShockStun, "0.##")}")}, а самого Хэя при прохождении мимо разгоняют до {DescriptionBlocks.Guard(surgeMs.ToString())} скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(surgeDur, "0.#"))} без урона и продлевают активное {DescriptionBlocks.Val("E")} с невидимостью на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEDuration, "0.#")}")}; переносные объекты можно притянуть и метнуть повторным Q")
                    .Stat("Свои кинжалы", $"попадание троса в воткнутый электрический кинжал Хэя (в обоих режимах ПКМ) сразу поднимает его на высоту {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirHoverHeight, "0"))} с зависанием на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.DaggerAirHoverDuration, "0.#"))} (бесплатная опора для {DescriptionBlocks.Val("W")}, не тратит заряд), а {DescriptionBlocks.Val("Q2")} перемещает его в выбранную точку (до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirMoveMaxRange, "0"))}); клик {DescriptionBlocks.Val("Q")} по парящему в воздухе кинжалу имеет увеличенную дальность ({DescriptionBlocks.Accent(DescriptionBlocks.Num(q.EffectiveAirDaggerRange(u), "0"))})")
                    .Note("Трос Q можно бросать прямо в полёте W без отмены полёта — попавший враг или переносной объект сразу летит за Хэем, а при приземлении из W трос сохраняется на цели для повторного Q. Повторное Q (и на земле, и в полёте W) выбирает точку на земле (до 1050), притягивает цель к Хэю, раскручивает вокруг него (0.58 с) и швыряет точно в выбранный круг (радиус 180) с ударом о стены, препятствия и врагов.")
                    .Note($"Режим ПКМ по иконке: {propMode}.");
                if (q.Recast is Core.HeiQRecast r)
                {
                    float airHeavyMult = r.PropHeavyAgiMult * HeiTalents.AirPropThrowDamageMultiplier;
                    float airLightMult = r.PropLightAgiMult * HeiTalents.AirPropThrowDamageMultiplier;
                    b.Recast(
                        $"РЕКАСТ Q2 · {HeiQRecast.Title.ToUpperInvariant()}",
                        $"Открывается на {DescriptionBlocks.Val(DescriptionBlocks.Sec(tetherDur, "0.#"))} {DescriptionBlocks.Muted($"(подготовка {DescriptionBlocks.Sec(r.CastTime, "0.##")}, LVL {r.EffectiveCombatLevel(u)})")}: подтягивает привязанного врага (вырывая цель из «Стальной паутины» F) или уличный объект, раскручивает вокруг Хэя ({DescriptionBlocks.Sec(0.58f, "0.##")}) и швыряет в выбранную точку (до {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiW.TowThrowMaxRange, "0"))}, радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiW.TowThrowImpactRadius, "0"))}) — враг: {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(Core.HeiW.TowUnitThrowAgiMult * qDmgScale, "0.##")} × ЛОВ")} + удар о стену или препятствие ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(wallMult, "0.##")} × ЛОВ")}, {DescriptionBlocks.Ctrl("оглушение 0.75\u00A0с")}) и столкновение с врагами ({DescriptionBlocks.Accent($"{DescriptionBlocks.Num(Core.HeiW.TowUnitBowlingAgiMult, "0.##")} × ЛОВ")}, {DescriptionBlocks.Ctrl("0.45\u00A0с")}); объекты с земли: тяжёлые {DescriptionBlocks.Damage(r.RawPropHeavyDamage(u), $"{DescriptionBlocks.Num(r.PropHeavyAgiMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl($"{r.PropHeavyStun:0.##}\u00A0с")}), лёгкие {DescriptionBlocks.Damage(r.RawPropLightDamage(u), $"{DescriptionBlocks.Num(r.PropLightAgiMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl($"{r.PropLightStun:0.##}\u00A0с")}); из воздуха W: тяжёлые {DescriptionBlocks.Damage(r.RawAirPropHeavyDamage(u), $"{DescriptionBlocks.Num(airHeavyMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl($"{r.AirPropHeavyStun:0.##}\u00A0с")}), лёгкие {DescriptionBlocks.Damage(r.RawAirPropLightDamage(u), $"{DescriptionBlocks.Num(airLightMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl($"{r.AirPropLightStun:0.##}\u00A0с")}); свой кинжал: перемещает уже поднятый в воздух кинжал в выбранную точку (до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirMoveMaxRange, "0"))}, высота {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirHoverHeight, "0"))}) и обновляет зависание на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.DaggerAirHoverDuration, "0.#"))}.",
                        "Hud/hei_q2");
                }
                if (HeiTalents.HasHighVoltageWire(u))
                {
                    b.Talent("white", "ВЫСОКОЕ НАПРЯЖЕНИЕ",
                        $"Дальность троса увеличена на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.HighVoltageQRangeBonus, "0")}")} ({DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.Range, "0")} → {DescriptionBlocks.Num(range, "0")}")}), " +
                        $"замедление от разрядов усилено на {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Num(HeiTalents.HighVoltageQSlowBonus, "0")}%")} ({DescriptionBlocks.Ctrl($"{Mathf.RoundToInt(q.ShockSlowPercent)}% → {slowPct}%")}), " +
                        $"а доп. урон удара о стену или препятствие при броске Q2 повышен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.HighVoltageQ2WallBonusAgiMult, "0.##")} × ЛОВ")} ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.HeiW.TowUnitWallBonusAgiMult, "0.##")} → +{DescriptionBlocks.Num(wallMult, "0.##")} × ЛОВ")}).");
                }
                if (HeiTalents.HasShadowDouble(u))
                {
                    int qBonusPct = Mathf.RoundToInt((HeiTalents.ShadowDoubleQDamageMult - 1f) * 100f);
                    b.Talent("yellow", "ТЕНЕВОЙ ДВОЙНИК",
                        $"Даёт {DescriptionBlocks.Guard($"{maxCharges} заряда Q")} (восстановление {DescriptionBlocks.Sec(q.EffectiveChargeRestoreTime(u), "0.#")}), усиливает урон Q и рывка Q2 на {DescriptionBlocks.Accent($"+{qBonusPct}%")} и продлевает удержание троса на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ShadowDoubleQTetherDurationBonus, "0.#")}")} ({DescriptionBlocks.Val($"{DescriptionBlocks.Num(q.TetherDuration, "0.#")} → {DescriptionBlocks.Sec(tetherDur, "0.#")}")}).");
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
                float wallMult = Core.HeiW.EffectiveTowWallSlamBonusAgiMult(u);
                float airHeavyMult = r.PropHeavyAgiMult * HeiTalents.AirPropThrowDamageMultiplier;
                float airLightMult = r.PropLightAgiMult * HeiTalents.AirPropThrowDamageMultiplier;
                bool targetsProps = r.Primary?.TargetsProps ?? true;
                string propMode = targetsProps
                    ? DescriptionBlocks.Val("«Герои, кинжалы и объекты» (по умолчанию)")
                    : DescriptionBlocks.Accent("«Герои и кинжалы» — игнорирует уличные объекты, но по-прежнему цепляет свои кинжалы");
                var b = DescriptionBlocks.Create()
                    .Summary("Притягивает привязанного врага (вырывая цель даже из «Стальной паутины» F) или уличный объект, раскручивает вокруг Хэя и швыряет точно в выбранную точку — одинаково работает на земле и в полёте W; свой поднятый тросом Q электрический кинжал перемещает в выбранную точку в воздухе и обновляет зависание.")
                    .Stat("Бросок в точку", $"дальность до {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiW.TowThrowMaxRange, "0"))} {DescriptionBlocks.Muted($"(для кинжала до {DescriptionBlocks.Num(HeiTalents.DaggerAirMoveMaxRange, "0")})")} · раскрутка {DescriptionBlocks.Sec(0.58f, "0.##")} · удар по площади {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiW.TowThrowImpactRadius, "0"))}")
                    .Stat("Враг", $"{DescriptionBlocks.Accent($"{DescriptionBlocks.Num(Core.HeiW.TowUnitThrowAgiMult, "0.##")} × ЛОВ")} · удар о стену или препятствие {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(wallMult, "0.##")} × ЛОВ")} ({DescriptionBlocks.Ctrl("оглушение 0.75\u00A0с")}) · столкновение с врагами {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(Core.HeiW.TowUnitBowlingAgiMult, "0.##")} × ЛОВ")} ({DescriptionBlocks.Ctrl("0.45\u00A0с")})")
                    .Stat("Объекты (с земли)", $"тяжёлые {DescriptionBlocks.Damage(r.RawPropHeavyDamage(u), $"{DescriptionBlocks.Num(r.PropHeavyAgiMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl($"{r.PropHeavyStun:0.##}\u00A0с")}) · лёгкие {DescriptionBlocks.Damage(r.RawPropLightDamage(u), $"{DescriptionBlocks.Num(r.PropLightAgiMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl($"{r.PropLightStun:0.##}\u00A0с")}) на пути и по площади в точке падения")
                    .Stat("Объекты (из воздуха W)", $"тяжёлые {DescriptionBlocks.Damage(r.RawAirPropHeavyDamage(u), $"{DescriptionBlocks.Num(airHeavyMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl($"{r.AirPropHeavyStun:0.##}\u00A0с")}) · лёгкие {DescriptionBlocks.Damage(r.RawAirPropLightDamage(u), $"{DescriptionBlocks.Num(airLightMult, "0.##")} × ЛОВ", isPure: false)} ({DescriptionBlocks.Ctrl($"{r.AirPropLightStun:0.##}\u00A0с")}) {DescriptionBlocks.Muted("(×1.4 урона и +0.35\u00A0с оглушения)")}")
                    .Stat("Свой кинжал", $"перемещает поднятый в воздух кинжал в выбранную точку (до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirMoveMaxRange, "0"))}, высота {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.DaggerAirHoverHeight, "0"))}) и обновляет зависание на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.DaggerAirHoverDuration, "0.#"))} — сохраняет 3D-провода к нижним кинжалам и служит бесплатной воздушной опорой для зацепа {DescriptionBlocks.Val("W")} (не тратит заряд)")
                    .Note($"Режим ПКМ по иконке: {propMode}.");
                if (HeiTalents.HasHighVoltageWire(u))
                {
                    b.Talent("white", "ВЫСОКОЕ НАПРЯЖЕНИЕ",
                        $"Доп. урон удара брошенного врага о стену или препятствие увеличен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.HighVoltageQ2WallBonusAgiMult, "0.##")} × ЛОВ")} ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(Core.HeiW.TowUnitWallBonusAgiMult, "0.##")} → +{DescriptionBlocks.Num(wallMult, "0.##")} × ЛОВ")}).");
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
                var b = DescriptionBlocks.Create()
                    .Summary("После короткого замаха бросает стальной трос с кинжалом в стену, фонарь, крышу, уличный объект или парящий в воздухе электрический кинжал (по умолчанию выбирает самую высокую опору в месте клика) и с нарастающим ускорением подтягивается к опоре. Высокие опоры и парящие кинжалы поднимают Хэя в 3D-полёт с сохранением скорости, а низкие (гидрант, машина, урна, союзник на земле) притягивают Хэя по земле без взлёта.")
                    .Stat("Дальность и заряды", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(w.MaxRange, "0"))} · зарядов {DescriptionBlocks.Val(w.EffectiveMaxCharges(u).ToString())} · восстановление {DescriptionBlocks.Sec(w.ChargeRestoreTime, "0.#")} · {DescriptionBlocks.Guard("зацеп за парящий кинжал не тратит заряд")} {DescriptionBlocks.Muted("(работает даже при 0 зарядах)")}")
                    .Stat("Полёт", $"разгон {DescriptionBlocks.Val(DescriptionBlocks.Num(w.StartPullSpeed, "0"))} → {DescriptionBlocks.Val(DescriptionBlocks.Num(w.MaxPullSpeed, "0"))} · ускорение {DescriptionBlocks.Val(DescriptionBlocks.Num(w.PullAccel, "0"))}/с²")
                    .Stat("Падение (SS)", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(w.SlamRadius, "0"))} · {DescriptionBlocks.Damage(w.RawSlamDamage(u), $"{DescriptionBlocks.Num(w.SlamDamageAgiMult, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Ctrl($"оглушение {w.SlamStunDuration:0.##} с")} {DescriptionBlocks.Muted($"(LVL {w.SlamCombatLevel})")}")
                    .Stat("Прерывание уроном", $"получение вражеского урона во время W прерывает полёт и сбрасывает Хэя с {DescriptionBlocks.Ctrl($"оглушением {DescriptionBlocks.Sec(HeiTalents.WInterruptAirStunDuration, "0.##")}")} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(HeiTalents.WInterruptGroundStunDuration, "0.##")} на земле)")}")
                    .Note($"Повторное W по другой опоре или парящему кинжалу в воздухе перецепляет трос мгновенно с сохранением текущей скорости (зацеп за парящий кинжал не расходует заряд W); W в пустоту отпускает трос раньше, ПКМ в полёте плавно меняет направление планирования, A + ЛКМ в полёте бросает 1 электрический кинжал (+{Mathf.RoundToInt((HeiTalents.DaggerAirThrowRangeMultiplier - 1f) * 100f)}% дальности) без прерывания полёта, а двойное нажатие S резко сбрасывает Хэя вниз с ударом по площади. Применение W не снимает невидимость от «Теневого рывка» (E). Если на враге висит трос Q — полёт W утаскивает врага за Хэем и сохраняет трос после приземления.");
                if (HeiTalents.HasExtraWireCharge(u))
                {
                    b.Talent("white", "ЗАПАСНАЯ КАТУШКА",
                        $"Максимальное число зарядов троса W увеличено на {DescriptionBlocks.Guard($"+{HeiTalents.ExtraWireBonusWCharges}")}.");
                }
                if (HeiTalents.HasDaggerNetwork(u))
                {
                    float perDaggerRaw = (u?.Agility ?? 0f) * HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger;
                    float elecSlamRadius = w.SlamRadius + HeiTalents.DaggerVolleySlamRadiusBonus;
                    b.Talent("yellow", "СЕТЬ КЛИНКОВ",
                        $"В полёте W нажатие {DescriptionBlocks.Val("F")} последовательно обрушивает в выбранную точку все оставшиеся заряды электрических кинжалов при замедленном падении, затем Хэй телепортируется над центром и срывается вниз усиленным электрическим падением {DescriptionBlocks.Val("SS")} (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(elecSlamRadius, "0"))}, {DescriptionBlocks.Val($"LVL {Simulation.BoostCombatLevel(u, HeiTalents.DaggerVolleySlamCombatLevel)}")}, {DescriptionBlocks.Damage(perDaggerRaw, $"+{DescriptionBlocks.Num(HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger, "0.##")} × ЛОВ", isPure: false)} за каждый кинжал).");
                }
                if (HeiTalents.HasSkyReaper(u))
                {
                    float slashRaw = (u?.Agility ?? 0f) * HeiTalents.SkyReaperSlashAgiMult;
                    float slamRaw = (u?.Agility ?? 0f) * HeiTalents.SkyReaperSlamVictimAgiMult;
                    b.TalentPoints("red", "ГРОЗА ЧЛЕНОВ", "Hud/hei_w",
                        $"Максимальное число зарядов увеличено на {DescriptionBlocks.Guard($"+{HeiTalents.SkyReaperBonusWCharges}")}; трос можно цеплять за союзных героев.",
                        $"Пролёт мимо врага (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.SkyReaperGrabRadius, "0"))}, высота до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.SkyReaperMaxGrabHeight, "0"))}, {DescriptionBlocks.Val($"LVL {Simulation.BoostCombatLevel(u, 2)}")}) захватывает цель, подбрасывает её вверх на {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.SkyReaperPeakHeight, "0"))}, наносит {DescriptionBlocks.Val(HeiTalents.SkyReaperSlashCount.ToString())} удара в воздухе по {DescriptionBlocks.Damage(slashRaw, $"{DescriptionBlocks.Num(HeiTalents.SkyReaperSlashAgiMult, "0.##")} × ЛОВ", isPure: false)} и вместе с ней обрушивается на землю на {DescriptionBlocks.Damage(slamRaw, $"{DescriptionBlocks.Num(HeiTalents.SkyReaperSlamVictimAgiMult, "0.##")} × ЛОВ", isPure: false)} с {DescriptionBlocks.Ctrl($"оглушением {DescriptionBlocks.Sec(w.SlamStunDuration, "0.##")}")} по площади {DescriptionBlocks.Muted($"(не срабатывает повторно на того же врага в течение {DescriptionBlocks.Sec(HeiTalents.SkyReaperTargetCooldown, "0.#")})")}.");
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
                var b = DescriptionBlocks.Create()
                    .Summary("Совершает быстрый рывок к курсору сквозь здания, скрывает Хэя в невидимости, ускоряет его и открывает видимую только ему зону выпада: атака по врагу внутри круга мгновенно телепортирует Хэя за спину цели и наносит удар.")
                    .Stat("Рывок", $"дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(e.DashSpeed, "0"))} · {DescriptionBlocks.Guard("проходит сквозь здания")}")
                    .Stat("Невидимость и выпад", $"круг радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(ambushRadius, "0"))} на {DescriptionBlocks.Sec(ambushWindow, "0.#")} · {DescriptionBlocks.Guard("невидимость")} и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(e.AmbushMoveSpeedBonus, "0")}")} к скорости передвижения · {DescriptionBlocks.Damage(e.RawStrikeDamage(u), $"{DescriptionBlocks.Num(e.StrikeAgiMult, "0.##")} × ЛОВ", isPure: false)}")
                    .Note($"Применение троса W не снимает невидимость от E. Электрический импульс по Хэю (от наэлектризованных объектов карты или собственных кинжалов) продлевает активное E и его невидимость на +{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEDuration, "0.#")} (до +{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEMaxTotal, "0.#")} за применение). Приказ атаки по врагу за пределами круга ведёт Хэя к цели и срабатывает сразу при входе врага в радиус.");
                if (HeiTalents.HasShadowStep(u))
                {
                    b.Talent("white", "ШАГ В ТЕНИ",
                        $"Дистанция рывка увеличена на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.ShadowStepDashDistanceBonus, "0")}")} ({DescriptionBlocks.Val($"{DescriptionBlocks.Num(e.DashDistance, "0")} → {DescriptionBlocks.Num(dashDist, "0")}")}), " +
                        $"радиус зоны выпада — на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.ShadowStepAmbushRadiusBonus, "0")}")} ({DescriptionBlocks.Val($"{DescriptionBlocks.Num(e.AmbushRadius, "0")} → {DescriptionBlocks.Num(ambushRadius, "0")}")}), " +
                        $"а длительность невидимости и окна выпада — на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ShadowStepDurationBonus, "0.#")}")} ({DescriptionBlocks.Guard($"{DescriptionBlocks.Sec(e.AmbushWindow, "0.#")} → {DescriptionBlocks.Sec(ambushWindow, "0.#")}")}).");
                }
                if (HeiTalents.HasShadowDouble(u))
                {
                    int pct = Mathf.RoundToInt(HeiTalents.ShadowDoubleDamageRatio * 100f);
                    float propShockRaw = (u?.Agility ?? 0f) * HeiTalents.ShadowDoubleElectrifyAgiMult;
                    float surgeDur = HeiTalents.ElectricPropSurgeDuration
                        + (HeiTalents.HasConductiveOverload(u) ? HeiTalents.ConductiveOverloadPropSurgeDurationBonus : 0f);
                    int surgeMs = Mathf.RoundToInt(HeiTalents.ElectricPropSurgeMoveSpeed);
                    int qBonusPct = Mathf.RoundToInt((HeiTalents.ShadowDoubleQDamageMult - 1f) * 100f);
                    b.TalentPoints("yellow", "ТЕНЕВОЙ ДВОЙНИК", null,
                        $"Даёт второй рывок {DescriptionBlocks.Val("E")} в течение окна выпада {DescriptionBlocks.Muted("(второй рывок не проходит сквозь здания)")}.",
                        $"Усиливает «Стальной трос» ({DescriptionBlocks.Val("Q")}): даёт {DescriptionBlocks.Guard("2 заряда")}, увеличивает урон Q и рывка Q2 на {DescriptionBlocks.Accent($"+{qBonusPct}%")} и продлевает удержание троса на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ShadowDoubleQTetherDurationBonus, "0.#")}")}.",
                        $"Пока активно {DescriptionBlocks.Val("E")} (во время рывка и бега под E), электризует проводящие уличные объекты рядом с Хэем (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyRadius, "0"))}) на {DescriptionBlocks.Sec(HeiTalents.ShadowDoubleElectrifyDuration, "0.#")}: они бьют врагов в радиусе {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyShockRange, "0")}")} на {DescriptionBlocks.Damage(propShockRaw, $"{DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyAgiMult, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Ctrl($"оглушают на {DescriptionBlocks.Sec(HeiTalents.ShadowDoubleElectrifyStun, "0.##")}")}, а самого Хэя при прохождении мимо разгоняют до {DescriptionBlocks.Guard(surgeMs.ToString())} скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(surgeDur, "0.#"))} без урона и продлевают активное {DescriptionBlocks.Val("E")} (включая невидимость) на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEDuration, "0.#")}")}.",
                        $"При выпаде со спины с противоположной стороны цели одновременно появляется теневой клон и наносит встречный удар на {DescriptionBlocks.Damage(e.RawCloneStrikeDamage(u), $"{pct}%", isPure: false)}.");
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
                    .Summary("Бросает кинжал по прямой до первого врага или препятствия. При попадании во врага Хэй совершает 5 сверхбыстрых телепортов вокруг жертвы, вбивая кинжалы в ближайшие стены, опоры или землю и натягивая 3D-паутину из стальных тросов, обездвиживающую цель в центре.")
                    .Stat("Бросок кинжала", $"{DescriptionBlocks.Damage(f.RawHitDamage(u), $"{DescriptionBlocks.Num(f.HitDamageAgiMult, "0.##")} × ЛОВ", isPure: false)} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(speed, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(f.HitRadius * 2f, "0"))}")
                    .Stat("Стальная паутина", $"{DescriptionBlocks.Val(Core.HeiF.StakeCount.ToString())} × {DescriptionBlocks.Damage(f.RawStakeDamage(u), $"{DescriptionBlocks.Num(f.StakeAgiMult, "0.##")} × ЛОВ", isPure: false)} + {DescriptionBlocks.Damage(lockRaw, $"{DescriptionBlocks.Num(lockMult, "0.##")} × ЛОВ", isPure: false)} при замыкании · {DescriptionBlocks.Ctrl($"обездвиживание {DescriptionBlocks.Sec(rootDur, "0.##")}")} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(totalRaw, "0")})")}")
                    .Stat("Подбор кинжалов", $"подбирает все свои воткнутые кинжалы на пути, обновляя оставшуюся дальность ({DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))}) и длительность полёта от точки клинка · усиление урона {DescriptionBlocks.Accent($"+{consumeDmgPct}%")} срабатывает один раз за применение")
                    .Note(HeiTalents.HasSteelThreadMastery(u)
                        ? "Во время плетения паутины Хэй защищён круговым щитом LVL 1 (360°); пробитие щита и оглушение прерывают серию и снимают незаконченную сеть. Обездвиживание снимается развеиванием и не мешает накладывать оглушение поверх паутины."
                        : "Хэй уязвим во время плетения паутины — оглушение прерывает серию и снимает незаконченную сеть. Обездвиживание снимается развеиванием и не мешает накладывать оглушение поверх паутины.");
                if (HeiTalents.HasSteelThreadMastery(u))
                {
                    b.Talent("white", "ТОНКАЯ ПАУТИНА",
                        $"Урон замыкания паутины увеличен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.SteelThreadFLockBonusAgiMult, "0.##")} × ЛОВ")} ({DescriptionBlocks.Accent($"{DescriptionBlocks.Num(f.LockAgiMult, "0.##")} → {DescriptionBlocks.Num(lockMult, "0.##")} × ЛОВ")}), а во время плетения действует круговой щит {DescriptionBlocks.Guard("LVL 1 на 360°")}.");
                }
                if (HeiTalents.HasDaggerNetwork(u))
                {
                    int spdPct = Mathf.RoundToInt((HeiTalents.DaggerNetworkFSpeedMultiplier - 1f) * 100f);
                    b.TalentPoints("yellow", "СЕТЬ КЛИНКОВ", null,
                        $"Дальность броска кинжала увеличена на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.DaggerNetworkFRangeBonus, "0")}")} ({DescriptionBlocks.Val($"{DescriptionBlocks.Num(f.Range, "0")} → {DescriptionBlocks.Num(range, "0")}")}), скорость полёта — на {DescriptionBlocks.Accent($"+{spdPct}%")}, а длительность паутины — до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.DaggerNetworkFWebDuration, "0.#"))}.",
                        $"Нажатие {DescriptionBlocks.Val("F")} в полёте {DescriptionBlocks.Val("W")} запускает последовательный залп всех оставшихся электрических кинжалов при замедленном падении с телепортом и усиленным электрическим падением {DescriptionBlocks.Val("SS")}.");
                }
                return b.ToString();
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
            RejectReason = (sim, hero, _, ability) =>
                sim != null && sim.Rounds.InBuyPhase && HeiTalents.HasShadowInfiltration(hero) && sim.IsVisibleToAnyEnemy(hero)
                    ? "ВАС ВИДЯТ ВРАГИ"
                    : null,
            TargetRejectReason = (sim, hero, caster, ability, targetUnit) =>
                sim != null && targetUnit != null && ability is Core.HeiR r
                && r.ShouldRouteToShadowInfiltration(sim, caster, targetUnit)
                && !r.CanShadowEnterFromW(caster)
                && sim.IsVisibleToAnyEnemy(hero)
                    ? "ВАС ВИДЯТ ВРАГИ"
                    : null,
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
                    .Summary("После подготовки Хэй исчезает с карты, становясь неуязвимым и недосягаемым, мгновенно восполняет все заряды электрических кинжалов и обрушивает шквал молниеносных теневых ударов по площади вокруг точки применения.")
                    .Stat("Область и длительность", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(r.Radius, "0"))} · исчезновение на {DescriptionBlocks.Sec(stormDur, "0.##")} · {DescriptionBlocks.Guard("полная перезарядка кинжалов")}")
                    .Stat("Шквал ударов", $"{DescriptionBlocks.Val(r.StrikeCount.ToString())} ударов каждые {DescriptionBlocks.Sec(strikeInterval, "0.##")} · {DescriptionBlocks.Damage(strikeRaw, $"{DescriptionBlocks.Num(strikeMult, "0.##")} × ЛОВ", isPure: false)} за удар")
                    .Stat("Финальный разрез", $"{DescriptionBlocks.Damage(finisherRaw, $"{DescriptionBlocks.Num(finisherMult, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Ctrl($"оглушение {r.FinisherStun:0.##} с")} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(totalRaw, "0")})")}")
                    .Note("По окончании шквала Хэй возвращается в точку применения способности.");
                if (HeiTalents.HasNightEyes(u))
                {
                    int dmgPct = Mathf.RoundToInt((HeiTalents.NightEyesRDamageMultiplier - 1f) * 100f);
                    b.Talent("white", "НОЧНОЙ ХИЩНИК",
                        $"Урон всех ударов R (включая финальный разрез и выход из тени) увеличен на {DescriptionBlocks.Accent($"+{dmgPct}%")}; пассивный радиус обзора повышен на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(HeiTalents.NightEyesVisionBonus, "0")}")}.");
                }
                if (HeiTalents.HasPhantomStorm(u))
                {
                    int speedPct = Mathf.RoundToInt((HeiTalents.PhantomStormSpeedMultiplier - 1f) * 100f);
                    string farTargetNote = HeiTalents.HasShadowInfiltration(u)
                        ? $" (при выборе врага дальше {DescriptionBlocks.Val(DescriptionBlocks.Num(r.TargetCastRange, "0"))} срабатывает «Тень Контрактора»)"
                        : $"; при выборе врага дальше {DescriptionBlocks.Val(DescriptionBlocks.Num(r.TargetCastRange, "0"))} Хэй автоматически подходит на дистанцию применения и запускает направленный R";
                    b.TalentPoints("yellow", "НЕОТВРАТИМЫЙ ШКВАЛ", null,
                        $"Снижает время применения до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.PhantomStormCastTime, "0.#"))} и даёт {DescriptionBlocks.Guard("невосприимчивость к оглушению")} во время подготовки.",
                        $"Можно применить прямо по врагу в пределах {DescriptionBlocks.Val(DescriptionBlocks.Num(r.TargetCastRange, "0"))} — все удары преследуют выбранного врага{farTargetNote}; {DescriptionBlocks.Ctrl("сбрасывается лёгким развеиванием цели")}.",
                        $"Ускоряет шквал на {DescriptionBlocks.Accent($"{speedPct}%")} (более частые удары и короче длительность).");
                }
                if (HeiTalents.HasShadowInfiltration(u))
                {
                    float burstStrikeMult = HeiTalents.ShadowExitStrikeAgiMult * nightMult;
                    float exitMult = HeiTalents.ShadowExitAgiMult * nightMult;
                    float totalBurstMult = burstStrikeMult * HeiTalents.ShadowExitStrikeCount + exitMult;
                    float burstStrikeRaw = (u?.Agility ?? 0f) * burstStrikeMult;
                    float exitRaw = (u?.Agility ?? 0f) * exitMult;
                    float totalBurstRaw = (u?.Agility ?? 0f) * totalBurstMult;
                    float propHeavyRaw = r.RawShadowPropDamage(u, MapPropKind.Car);
                    float propLightRaw = r.RawShadowPropDamage(u, MapPropKind.TrashBin);
                    float propHeavyMult = HeiTalents.ShadowPropHeavyAgiMult * nightMult;
                    float propLightMult = HeiTalents.ShadowPropLightAgiMult * nightMult;
                    string combatCond = HeiTalents.HasPhantomStorm(u)
                        ? $"дальше {DescriptionBlocks.Val(DescriptionBlocks.Num(r.TargetCastRange, "0"))}"
                        : "на любой дистанции";
                    b.TalentPoints("red", "ТЕНЬ КОНТРАКТОРА", null,
                        $"Любая версия {DescriptionBlocks.Val("R")} (по площади, направленная в цель и серия выхода из тени) раскидывает вокруг центра {DescriptionBlocks.Val(HeiTalents.AoERDaggerRingCount.ToString())} электрических кинжалов по периметру ({DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.AoERDaggerRingRadius, "0"))}), смыкающих электрический круг.",
                        $"В фазе закупок открывает выбор вражеского героя, а в бою применяется прямо по любому видимому вражескому герою ({combatCond}; R на себя или землю запускает обычный шквал; {DescriptionBlocks.Ctrl("на земле нельзя уйти в тень, пока Хэя видят враги")}): после ухода в тень ({DescriptionBlocks.Sec(HeiTalents.ShadowEnterDuration, "0.##")}) Хэй скрывается внутри его тени до {DescriptionBlocks.Sec(HeiTalents.ShadowFollowMaxDuration, "0")}.",
                        $"Применяется прямо в полёте {DescriptionBlocks.Val("W")} — Хэй {DescriptionBlocks.Guard("растворяется в тени прямо в воздухе")} (даже на виду у врагов и на любой дистанции), но такая тень держится не дольше {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.ShadowFromWMaxDuration, "0.#"))}; заряды кинжалов мгновенно восполняются.",
                        $"Пока Хэй сидит в тени цели в бою, вокруг носителя заряжается электрическое поле до радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowChargeMaxRadius, "0"))} за {DescriptionBlocks.Sec(HeiTalents.ShadowChargeDuration, "0.#")} {DescriptionBlocks.Muted("(видно только Хэю и союзникам)")}: с началом ударов выхода все металлические и электрические объекты карты в заряженном радиусе электризуются и летят во врага ({DescriptionBlocks.Damage(propHeavyRaw, $"{DescriptionBlocks.Num(propHeavyMult, "0.##")} × ЛОВ", isPure: false)} тяжёлые / {DescriptionBlocks.Damage(propLightRaw, $"{DescriptionBlocks.Num(propLightMult, "0.##")} × ЛОВ", isPure: false)} лёгкие, {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(HeiTalents.ShadowPropHeavyStun, "0.##")} / {DescriptionBlocks.Sec(HeiTalents.ShadowPropLightStun, "0.##")}")}) и остаются наэлектризованными после падения.",
                        $"Повторное R в бою сначала наносит {DescriptionBlocks.Val(HeiTalents.ShadowExitStrikeCount.ToString())} накапливающих ударов вокруг цели в темпе обычного R ({DescriptionBlocks.Sec(strikeInterval, "0.##")}; {DescriptionBlocks.Ctrl("прерывается лёгким развеиванием цели, пока идут удары")}), затем {DescriptionBlocks.Accent("одним мощным разрядом")} обрушивает весь накопленный урон ({DescriptionBlocks.Damage(burstStrikeRaw, $"{DescriptionBlocks.Num(burstStrikeMult, "0.##")} × ЛОВ", isPure: false)} за удар + {DescriptionBlocks.Damage(exitRaw, $"{DescriptionBlocks.Num(exitMult, "0.##")} × ЛОВ", isPure: false)}, всего до {DescriptionBlocks.Damage(totalBurstRaw, $"{DescriptionBlocks.Num(totalBurstMult, "0.##")} × ЛОВ", isPure: false)}), оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.ShadowExitStun, "0.##"))}, вырывается рывком на {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowExitDashDistance, "0"))} и получает {DescriptionBlocks.Guard(DescriptionBlocks.Num(HeiTalents.ShadowExitMoveSpeed, "0"))} скорости передвижения на {DescriptionBlocks.Sec(HeiTalents.ShadowExitHasteDuration, "0.#")}.");
                }
                return b.ToString();
            },
        };

        static readonly AbilityVisual HeiRShadowExit = new AbilityVisual
        {
            Title = "Рывок из тени",
            Icon = "Hud/hei_r",
            DashClip = "attack_2",
            DashRate = 2.45f,
            RecoveryRate = 1.45f,
            RecoveryLock = 0.22f,
            PlayOutRate = 1.35f,
            RejectReason = (sim, _, _, _) => sim != null && sim.Rounds.InBuyPhase ? "ДОЖДИТЕСЬ НАЧАЛА БОЯ" : null,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.HeiR r)) return null;
                float burstSpeed = Core.HeiR.EffectiveStormSpeed(u);
                float burstInterval = r.StrikeInterval / burstSpeed;
                float nightMult = HeiTalents.HasNightEyes(u) ? HeiTalents.NightEyesRDamageMultiplier : 1f;
                float burstStrikeMult = HeiTalents.ShadowExitStrikeAgiMult * nightMult;
                float exitMult = HeiTalents.ShadowExitAgiMult * nightMult;
                float totalBurstMult = burstStrikeMult * HeiTalents.ShadowExitStrikeCount + exitMult;
                float burstStrikeRaw = (u?.Agility ?? 0f) * burstStrikeMult;
                float exitRaw = (u?.Agility ?? 0f) * exitMult;
                float totalBurstRaw = (u?.Agility ?? 0f) * totalBurstMult;
                float propHeavyRaw = r.RawShadowPropDamage(u, MapPropKind.Car);
                float propLightRaw = r.RawShadowPropDamage(u, MapPropKind.TrashBin);
                float propHeavyMult = HeiTalents.ShadowPropHeavyAgiMult * nightMult;
                float propLightMult = HeiTalents.ShadowPropLightAgiMult * nightMult;
                float chargeRad = r.ShadowActive ? r.CurrentShadowChargeRadius : HeiTalents.ShadowChargeMaxRadius;
                var b = DescriptionBlocks.Create()
                    .Summary("Раскидывает вокруг носителя электрический круг из 6 кинжалов, стягивает к врагу все заряженные металлические и электрические объекты карты в радиусе поля и проводит серию теневых ударов в темпе обычного R, а в финале одним ударом обрушивает весь накопленный урон вместе с выходом из тени и рывком к курсору.")
                    .Stat("Электрический заряд", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(chargeRad, "0"))} / {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowChargeMaxRadius, "0"))} · летящие объекты: {DescriptionBlocks.Damage(propHeavyRaw, $"{DescriptionBlocks.Num(propHeavyMult, "0.##")} × ЛОВ", isPure: false)} / {DescriptionBlocks.Damage(propLightRaw, $"{DescriptionBlocks.Num(propLightMult, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(HeiTalents.ShadowPropHeavyStun, "0.##")} / {DescriptionBlocks.Sec(HeiTalents.ShadowPropLightStun, "0.##")}")}")
                    .Stat("Серия накопления", $"{DescriptionBlocks.Val(HeiTalents.ShadowExitStrikeCount.ToString())} ударов каждые {DescriptionBlocks.Sec(burstInterval, "0.##")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowExitOriginRadius, "0"))} · {DescriptionBlocks.Damage(burstStrikeRaw, $"+{DescriptionBlocks.Num(burstStrikeMult, "0.##")} × ЛОВ", isPure: false)} за удар (наносится единым финальным разрядом)")
                    .Stat("Единый разряд и рывок", $"удар по площади {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowExitOriginRadius, "0"))} · рывок {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowExitDashDistance, "0"))} (ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowExitHitRadius * 2f, "0"))}) · база {DescriptionBlocks.Damage(exitRaw, $"{DescriptionBlocks.Num(exitMult, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"(всего до {DescriptionBlocks.Num(totalBurstRaw, "0")} · {DescriptionBlocks.Num(totalBurstMult, "0.##")} × ЛОВ)")} · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(HeiTalents.ShadowExitStun, "0.##")}")}")
                    .Stat("Ускорение", $"{DescriptionBlocks.Guard(DescriptionBlocks.Num(HeiTalents.ShadowExitMoveSpeed, "0"))} скорости передвижения на {DescriptionBlocks.Sec(HeiTalents.ShadowExitHasteDuration, "0.#")}")
                    .Note("Нельзя применить до окончания фазы закупок. Начавшаяся серия ударов прерывается лёгким развеиванием носителя до финального разряда.");
                if (HeiTalents.HasNightEyes(u))
                {
                    int dmgPct = Mathf.RoundToInt((HeiTalents.NightEyesRDamageMultiplier - 1f) * 100f);
                    b.Talent("white", "НОЧНОЙ ХИЩНИК",
                        $"Урон всех ударов выхода из тени увеличен на {DescriptionBlocks.Accent($"+{dmgPct}%")}.");
                }
                if (HeiTalents.HasPhantomStorm(u))
                {
                    int speedPct = Mathf.RoundToInt((HeiTalents.PhantomStormSpeedMultiplier - 1f) * 100f);
                    b.Talent("yellow", "НЕОТВРАТИМЫЙ ШКВАЛ",
                        $"{DescriptionBlocks.Val(HeiTalents.ShadowExitStrikeCount.ToString())} ударов перед выходом из тени выполняются на {DescriptionBlocks.Accent($"{speedPct}%")} быстрее (как обычный R).");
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
                    .Summary("Короткий выпад вперёд с захватом врага обнажённой ладонью (при применении вблизи пропускает присед и выпад, сразу переходя к замаху обнажённой ладонью и разряду). Удерживает цель в электрическом контакте, после чего разрушает все барьеры и наносит разряд с уроном от недостающего здоровья.")
                    .Stat("Выпад и захват", $"дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(t.LungeDistance, "0"))} · контактный удар {DescriptionBlocks.Damage(t.RawContactDamage(u), $"{DescriptionBlocks.Num(t.ContactAgiMult, "0.##")} × ЛОВ", isPure: false)} · удержание {DescriptionBlocks.Sec(t.HoldDuration, "0.##")}")
                    .Stat("Разряд", $"{DescriptionBlocks.DamageRange(t.RawBaseDetonationDamage(u), t.RawMaxDetonationDamage(u), $"{DescriptionBlocks.Num(t.BaseAgiMult, "0.##")}–{DescriptionBlocks.Num(t.BaseAgiMult + t.MaxExecuteAgiMult, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"(макс. при ≤{minHpPct}% здоровья)")} · {DescriptionBlocks.Ctrl($"оглушение {t.DetonationStun:0.##} с")} и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(t.KnockbackDistance, "0"))}")
                    .Stat("Подбор кинжалов", $"подбирает все свои воткнутые кинжалы на пути, обновляя оставшуюся дальность ({DescriptionBlocks.Val(DescriptionBlocks.Num(t.LungeDistance, "0"))}) и длительность выпада от точки клинка · усиление урона {DescriptionBlocks.Accent($"+{consumeDmgPct}%")} срабатывает один раз за применение")
                    .Stat("По тросу Q, паутине F или электросети клинков", $"уровень повышается до {DescriptionBlocks.Val($"LVL {conductiveLvl}")} · удержание {DescriptionBlocks.Sec(t.ConductiveHoldDuration, "0.##")} · доп. урон {DescriptionBlocks.Damage(condBonusRaw, $"+{DescriptionBlocks.Num(condBonusMult, "0.##")} × ЛОВ", isPure: false)} · возвращает {DescriptionBlocks.Guard("+1 заряд W")}")
                    .Stat("Разрыв паутины (F)", $"разряд по цели в «Стальной паутине» рвёт паутину, усиливает урон разряда на {DescriptionBlocks.Accent($"+{webRipPct}%")} и отбрасывает цель на {DescriptionBlocks.Val(DescriptionBlocks.Num(Core.HeiT.WebRipKnockbackDistance, "0"))}")
                    .Note("Перед разрядом снимает все барьеры цели. Хэй уязвим во время удержания — оглушение или разрыв дистанции прерывают захват. Убийство разрядом также возвращает 1 заряд W.");
                if (HeiTalents.HasConductiveOverload(u))
                {
                    float surgeDur = HeiTalents.ElectricPropSurgeDuration + HeiTalents.ConductiveOverloadPropSurgeDurationBonus;
                    b.Talent("white", "ПРОБОЙ ИЗОЛЯЦИИ",
                        $"Доп. урон по проводящей цели увеличен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.ConductiveOverloadTBonusAgiMult, "0.##")} × ЛОВ")} ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(t.ConductiveBonusAgiMult, "0.##")} → +{DescriptionBlocks.Num(condBonusMult, "0.##")} × ЛОВ")}); " +
                        $"ускорение Хэя от наэлектризованных объектов карты и сети кинжалов длится на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ConductiveOverloadPropSurgeDurationBonus, "0.#")}")} дольше ({DescriptionBlocks.Guard($"{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeDuration, "0.#")} → {DescriptionBlocks.Sec(surgeDur, "0.#")}")}).");
                }
                return b.ToString();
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
            float surgeDur = HeiTalents.ElectricPropSurgeDuration
                + (HeiTalents.HasConductiveOverload(u) ? HeiTalents.ConductiveOverloadPropSurgeDurationBonus : 0f);
            int surgeMs = Mathf.RoundToInt(HeiTalents.ElectricPropSurgeMoveSpeed);
            var b = DescriptionBlocks.Create()
                .Summary($"Применяется в {DescriptionBlocks.Accent("фазе закупок")} — мгновенно погружает арену в ночь {DescriptionBlocks.Guard("до конца раунда")}.")
                .Stat("Обзор врагов", $"только личный обзор без обзора союзников, вардов, базы и зоны · радиус {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(g.EnemyVisionCap, "0"))}")
                .Stat("Ток от объектов", $"металлические и электрические объекты карты (фонари, автоматы, машины) бьют ближайших врагов током в радиусе {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(g.PropShockRange, "0")}")} на {DescriptionBlocks.Damage(g.RawPropShockDamage(u), $"{DescriptionBlocks.Num(g.PropShockAgiMult, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Ctrl($"сильно замедляют на {Mathf.RoundToInt(g.PropShockSlowPercent)}% на {DescriptionBlocks.Sec(g.PropShockSlowDuration, "0.##")}")} {DescriptionBlocks.Muted("(без оглушения)")}, а самого Хэя при прохождении мимо разгоняют до {DescriptionBlocks.Guard(surgeMs.ToString())} скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(surgeDur, "0.#"))} без урона и продлевают активное {DescriptionBlocks.Val("E")} с невидимостью на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEDuration, "0.#")}")}")
                .Stat("Заряды W", $"{DescriptionBlocks.Guard("снимает ограничение по зарядам")} до конца раунда")
                .Note("В матче с раундами применяется только в фазе закупок (в соло-режиме без фазы закупок доступно в любой момент и также действует до конца раунда) и требует личную реликвию. Во время действия от самого Хэя исходит музыкальная тема (слышна только пока Хэй виден).");
            if (HeiTalents.HasConductiveOverload(u))
            {
                b.Talent("white", "ПРОБОЙ ИЗОЛЯЦИИ",
                    $"Ускорение Хэя до {DescriptionBlocks.Guard(surgeMs.ToString())} скорости передвижения от наэлектризованных объектов карты и сети кинжалов длится на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ConductiveOverloadPropSurgeDurationBonus, "0.#")}")} дольше ({DescriptionBlocks.Guard($"{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeDuration, "0.#")} → {DescriptionBlocks.Sec(surgeDur, "0.#")}")}).");
            }
            return b.ToString();
        }
    }
}
