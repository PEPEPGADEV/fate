using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal static Texture2D BrunoDIcon => BrunoD.IconTexture;
        internal static Texture2D BrunoEIcon => BrunoE.IconTexture;
        internal static Texture2D BrunoEUnzipIcon => BrunoEUnzip.IconTexture;

        static string BrunoStandRejectReason(Simulation sim, Unit hero, Ability except = null)
        {
            var ctrl = BrunoStandController.Of(hero);
            if (ctrl == null) return null;
            if (ctrl.IsStandStunned(sim)) return "СТЕНД ОГЛУШЁН";
            if (ctrl.IsStandBusy(hero, except)) return "СТЕНД ЗАНЯТ";
            return null;
        }

        static readonly AbilityVisual BrunoQ = new AbilityVisual
        {
            Icon = "Hud/bruno_q",
            Title = "Zipper Arm",
            Clip = "stand_command",
            CastFadeIn = 0.06f,
            Rate = 1.75f,
            Tail = 0.18f,
            PlayOutRate = 1.25f,
            Shake = 1.4f,
            ShakeSeconds = 0.08f,
            RejectReason = (sim, hero, caster, ability) => BrunoStandRejectReason(sim, hero, ability),
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoQ q)) return null;
                float agi = u != null ? u.Agility : 0f;
                float hitMult = q.EffectiveHitDamageMultiplier(u);
                float hitDmg = agi * hitMult;
                float launchDmg = agi * q.LaunchDamageMultiplier;
                float range = q.EffectiveCastRange(u);
                float speed = q.EffectiveProjectileSpeed(u);
                int lvl = q.EffectiveCombatLevel(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Sticky Fingers появляется перед Бруно, расстёгивает собственную руку молнией и выстреливает отсоединённым кулаком по прямой. При попадании Стенд быстро притягивает врага к себе и подбрасывает его в воздух прямо перед собой.")
                    .Stat("Урон при попадании", DescriptionBlocks.Damage(hitDmg, $"{DescriptionBlocks.Num(hitMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Урон при подбрасывании", DescriptionBlocks.Damage(launchDmg, $"{DescriptionBlocks.Num(q.LaunchDamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Полёт руки", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(speed, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q.ProjectileRadius * 2f, "0"))}")
                    .Stat("Притяжка и контроль", $"скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(q.PullSpeed, "0"))} · подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q.KnockupDuration, "0.##"))} + обездвиживание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(q.KnockupStunDuration, "0.##"))} {DescriptionBlocks.Muted($"(запрещает ходьбу и рывки без оглушения · LVL {lvl})")}")
                    .Stat("Через портал F", $"радиус входа {DescriptionBlocks.Val(DescriptionBlocks.Num(q.PortalReachRadius, "0"))} · векторный выбор у связанного портала {DescriptionBlocks.Muted($"(переброс {DescriptionBlocks.Sec(q.PortalPullTransitDuration, "0.##")})")}")
                    .Note("Если Бруно стоит в радиусе связанной молнии от F, удержание Q (или ЛКМ) на другом связанном портале задаёт вектор выстрела: Sticky Fingers бьёт рукой в ближний портал, кулак вылетает из выбранного дальнего по заданному вектору, затягивает цель внутрь и вытаскивает прямо к Бруно с подбрасыванием. Проходит сквозь стены и мелкие препятствия, блокируется защитой; притяжка прерывается развеиванием, иммунитетом к оглушению или оглушением Стенда.");
                if (BrunoTalents.HasLongZipperArm(u))
                    b.Talent("white", "УДЛИНЁННАЯ МОЛНИЯ", $"дальность броска +{DescriptionBlocks.Num(BrunoTalents.LongZipperQRangeBonus, "0")}, скорость +{DescriptionBlocks.Num(BrunoTalents.LongZipperQSpeedBonus, "0")}, урон попадания +{DescriptionBlocks.Num(BrunoTalents.LongZipperQHitAgiBonus, "0.##")} × ЛОВ.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual BrunoW = new AbilityVisual
        {
            Icon = "Hud/bruno_w",
            Title = "Zipper Glide",
            Clip = "zipper_dive_start",
            CastFadeIn = 0.05f,
            Rate = 3.2f,
            Tail = 0.06f,
            PlayOutRate = 1.4f,
            Shake = 1.5f,
            ShakeSeconds = 0.08f,
            RejectReason = (sim, hero, caster, ability) => BrunoStandRejectReason(sim, hero, ability),
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoW w)) return null;
                float agi = u != null ? u.Agility : 0f;
                float trackLen = w.EffectiveTrackLength(u);
                float dashSpd = w.EffectiveDashSpeed(u);
                float kickMult = w.EffectiveKickDamageMultiplier(u);
                float kickDmg = agi * kickMult;
                int lvl = w.EffectiveCombatLevel(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Sticky Fingers бьёт по земле перед Бруно и прокладывает от его позиции в выбранном направлении длинную молнию фиксированной длины (проходит сквозь мелкие объекты вроде фонарей и лавок, останавливается о стены), за которую Бруно сразу же цепляется и стремительно проносится вперёд.")
                    .Stat("Молния на земле", $"длина {DescriptionBlocks.Val(DescriptionBlocks.Num(trackLen, "0"))} · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.TrackDuration, "0.#"))}")
                    .Stat("Рывок по молнии", $"скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(dashSpd, "0"))} · перезарядка повторного заезда {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.RideCooldown, "0.#"))}")
                    .Stat("Пинок по Q во время рывка", $"{DescriptionBlocks.Damage(kickDmg, $"{DescriptionBlocks.Num(kickMult, "0.##")} × ЛОВ", isPure: false)} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(w.KickRadius, "0"))} · подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.KickKnockbackDuration, "0.##"))} + оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.KickMicroStunDuration, "0.##"))} + обездвиживание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.KickStunDuration, "0.##"))} {DescriptionBlocks.Muted($"(LVL {lvl})")}")
                    .Stat("Выбор во время рывка", $"{DescriptionBlocks.Val("Q")} — пинок вперёд с отрывом от молнии · {DescriptionBlocks.Val("W")} — резкий разворот назад {DescriptionBlocks.Muted($"(до {w.MaxReverses} раз за рывок)")}")
                    .Note("Без нажатия Q в конце молнии Бруно просто останавливается. Пинок кратковременно оглушает при попадании, а подбрасывание обездвиживает и останавливает рывки. Пока молния лежит на земле, за неё можно хвататься повторно кликом ПКМ (либо через A-клик, если включено в настройках управления). Каждый проезд расстёгивает или застёгивает её обратно. Рывок и пинок подчиняются правилам столкновений LVL 1 и прерываются оглушением.");
                if (BrunoTalents.HasSwiftZipperGlide(u))
                    b.Talent("white", "СКОЛЬЖЕНИЕ ПО ШВУ", $"длина дорожки +{DescriptionBlocks.Num(BrunoTalents.SwiftGlideWTrackLengthBonus, "0")}, скорость рывка +{DescriptionBlocks.Num(BrunoTalents.SwiftGlideWDashSpeedBonus, "0")}, урон пинка по Q +{DescriptionBlocks.Num(BrunoTalents.SwiftGlideWKickAgiBonus, "0.##")} × ЛОВ.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual BrunoWRecast = new AbilityVisual
        {
            Icon = "Hud/bruno_w",
            Title = "Рывок по молнии",
            DescribeWithUnit = (a, u) =>
            {
                var w = (a as Core.BrunoWRecast)?.Source ?? Core.BrunoW.Of(u);
                float spd = w != null ? w.EffectiveDashSpeed(u) : 2150f;
                return DescriptionBlocks.Create()
                    .Summary("Бруно немедленно хватается за проложенную молнию и стремительно скользит вдоль неё. В любой момент рывка можно нажать Q (пинок вперёд) или W (резко поехать обратно).")
                    .Stat("Скорость рывка", DescriptionBlocks.Val(DescriptionBlocks.Num(spd, "0")))
                    .ToString();
            },
        };

        static readonly AbilityVisual BrunoWRideKick = new AbilityVisual
        {
            Icon = "Hud/bruno_w_kick",
            Title = "Пинок с молнии",
            DescribeWithUnit = (a, u) =>
            {
                var w = (a as Core.BrunoWRideKick)?.Source ?? Core.BrunoW.Of(u);
                float agi = u != null ? u.Agility : 0f;
                float mult = w != null ? w.EffectiveKickDamageMultiplier(u) : 1.60f;
                float airDur = w != null ? w.KickKnockbackDuration : 0.90f;
                float microStun = w != null ? w.KickMicroStunDuration : 0.20f;
                float rootDur = w != null ? w.KickStunDuration : 0.95f;
                return DescriptionBlocks.Create()
                    .Summary("Бруно срывается с молнии вперёд, нанося удар ногой с упором руками в землю, подбрасывая, оглушая и обездвиживая врагов перед собой.")
                    .Stat("Урон", DescriptionBlocks.Damage(agi * mult, $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Контроль", $"подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(airDur, "0.##"))} + оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(microStun, "0.##"))} + обездвиживание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(rootDur, "0.##"))}")
                    .ToString();
            },
        };

        static readonly AbilityVisual BrunoWRideReverse = new AbilityVisual
        {
            Icon = "Hud/bruno_w_reverse",
            Title = "Разворот по молнии",
            RejectReason = (sim, hero, caster, ability) =>
            {
                var w = (ability as Core.BrunoWRideReverse)?.Source ?? Core.BrunoW.Of(hero);
                if (w == null) return null;
                if (w.ReversesUsed >= w.MaxReverses) return "ЛИМИТ РАЗВОРОТОВ";
                if (w.ReverseCooldownRemaining > 0f) return "ПЕРЕЗАРЯДКА";
                return null;
            },
            DescribeWithUnit = (a, u) =>
            {
                var w = (a as Core.BrunoWRideReverse)?.Source ?? Core.BrunoW.Of(u);
                int maxRev = w != null ? w.MaxReverses : 2;
                float revCd = w != null ? w.ReverseCooldown : 0.22f;
                return DescriptionBlocks.Create()
                    .Summary("Бруно мгновенно перехватывает бегунок и резко мчится по молнии в обратную сторону, позволяя обмануть противника или сменить угол пинка по Q.")
                    .Stat("Лимит разворотов", $"{DescriptionBlocks.Val(maxRev.ToString())} за рывок · пауза {DescriptionBlocks.Val(DescriptionBlocks.Sec(revCd, "0.##"))}")
                    .ToString();
            },
        };

        static readonly AbilityVisual BrunoE = new AbilityVisual
        {
            Icon = "Hud/bruno_e",
            Title = "Zipper Split",
            Clip = "dash",
            CastFadeIn = 0.03f,
            Rate = 1.85f,
            Tail = 0.06f,
            PlayOutRate = 1.4f,
            Shake = 1.4f,
            ShakeSeconds = 0.08f,
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoE e)) return null;
                float agi = u != null ? u.Agility : 0f;
                float passDmg = agi * e.PassDamageMultiplier;
                int ripCount = Mathf.Max(1, e.RipCount);
                float ripTotalMult = e.EffectiveRipDamageMultiplier(u);
                float ripPerMult = e.EffectivePerRipDamageMultiplier(u);
                float ripPerDmg = agi * ripPerMult;
                float ripTotalDmg = agi * ripTotalMult;
                float ripSlowDur = e.EffectiveRipSlowDuration(u);
                float dashDist = e.EffectiveDashDistance(u);
                int lvl = e.EffectiveCombatLevel(u);
                int defLvl = e.EffectiveDefenseLevel(u);
                float dashDur = dashDist / Mathf.Max(200f, e.DashSpeed);
                var b = DescriptionBlocks.Create()
                    .Summary("Бруно расстёгивает собственное тело пополам и стремительно проскальзывает в выбранном направлении сквозь стены и юнитов под круговой защитой от атак. Проход сквозь вражеского героя или Мастера либо уклонение вблизи оставляет на цели 3 живых разрыва-молнии.")
                    .Stat("Проскок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(dashDist, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(e.DashSpeed, "0"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(dashDur, "0.##")})")} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(e.HitRadius * 2f, "0"))}")
                    .Stat("Уклонение", $"круговая защита {DescriptionBlocks.Guard($"360° · LVL {defLvl}")} {DescriptionBlocks.Muted("(пробивается атаками LVL 3 и выше)")}")
                    .Stat("Бонус за уклонение", $"сокращение перезарядки {DescriptionBlocks.Val($"-{DescriptionBlocks.Sec(e.EvadeCooldownRefund, "0.#")}")} · восстановление барьера D {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(e.EvadeBarrierRestorePercent, "0")}%")} {DescriptionBlocks.Muted($"и сброс задержки регенерации; враг в радиусе {DescriptionBlocks.Num(e.EvadeMarkRadius, "0")} получает 3 разрыва")}")
                    .Stat("Проход сквозь врага", $"{DescriptionBlocks.Damage(passDmg, $"{DescriptionBlocks.Num(e.PassDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} · {DescriptionBlocks.Val($"{ripCount} разрыва")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(e.MarkDuration, "0.#"))} {DescriptionBlocks.Muted($"(замедление -{DescriptionBlocks.Num(e.MarkSlowPercent, "0")}% · LVL {lvl})")}")
                    .Note("Применяется даже когда Стенд Sticky Fingers оглушён. Разрывы на теле можно снять развеиванием до срабатывания (либо прервать оставшиеся между взрывами) или заблокировать защитой уровня LVL 2 и выше.")
                    .Recast("ПОВТОРНОЕ E · РАССТЕГНУТЬ!",
                        $"Последовательно взрывает все {DescriptionBlocks.Val(ripCount.ToString())} разрыва на отмеченных врагах в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(e.UnzipRange, "0"))} с задержкой {DescriptionBlocks.Val(DescriptionBlocks.Sec(e.RipInterval, "0.##"))} между взрывами {DescriptionBlocks.Muted($"(либо срабатывает автоматически через {DescriptionBlocks.Sec(e.MarkDuration, "0.#")})")}: каждый разрыв наносит {DescriptionBlocks.Damage(ripPerDmg, $"{DescriptionBlocks.Num(ripPerMult, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(ripTotalDmg, "0")} / {DescriptionBlocks.Num(ripTotalMult, "0.##")} × ЛОВ · LVL {lvl})")} и снижает скорость передвижения на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(e.RipMoveSlowPercent, "0")}%")} и скорость рывков на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(e.RipDashSlowPercent, "0")}%")} на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ripSlowDur, "0.#"))}.");
                if (BrunoTalents.HasCleanSplit(u))
                    b.Talent("white", "ЧИСТЫЙ РАЗРЕЗ", $"дальность проскока +{DescriptionBlocks.Num(BrunoTalents.CleanSplitEDashDistanceBonus, "0")}, суммарный урон раскрытия E2 +{DescriptionBlocks.Num(BrunoTalents.CleanSplitE2RipAgiBonus, "0.##")} × ЛОВ, замедление E2 +{DescriptionBlocks.Sec(BrunoTalents.CleanSplitE2SlowDurationBonus, "0.#")}.");
                if (BrunoTalents.HasUnzipYourAss(u))
                    b.Talent("yellow", "UNZIP YOUR ASS", $"каждый из {DescriptionBlocks.Val(ripCount.ToString())} разрывов дополнительно накладывает по {DescriptionBlocks.Accent("1")} отдельной метке молнии (всего {DescriptionBlocks.Accent(ripCount.ToString())}; взрываются вместе при удалении на {DescriptionBlocks.Val(DescriptionBlocks.Num(BrunoTalents.UnzipMarkDetonateRange, "0"))} после паузы {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.UnzipMarkDetonateGrace, "0.#"))} без новых меток).");
                return b.ToString();
            },
        };

        static readonly AbilityVisual BrunoEUnzip = new AbilityVisual
        {
            Icon = "Hud/bruno_e_unzip",
            Title = "Расстегнуть!",
            Clip = "attack_stand_heavy",
            CastFadeIn = 0.04f,
            Rate = 2.2f,
            Tail = 0.22f,
            PlayOutRate = 1.8f,
            RejectReason = (sim, hero, caster, ability) =>
            {
                var src = (ability as Core.BrunoEUnzip)?.Source ?? Core.BrunoE.Of(hero);
                if (src == null) return null;
                if (!src.HasDetonatableMarkInRange(sim, hero, requireMinDelay: false))
                    return "СЛИШКОМ ДАЛЕКО";
                return null;
            },
            DescribeWithUnit = (a, u) =>
            {
                var src = (a as Core.BrunoEUnzip)?.Source ?? Core.BrunoE.Of(u);
                float agi = u != null ? u.Agility : 0f;
                int ripCount = src != null ? Mathf.Max(1, src.RipCount) : 3;
                float ripInterval = src != null ? src.RipInterval : 0.20f;
                float ripTotalMult = src != null ? src.EffectiveRipDamageMultiplier(u) : 1.80f;
                float ripPerMult = src != null ? src.EffectivePerRipDamageMultiplier(u) : 0.60f;
                float range = src != null ? src.UnzipRange : 1050f;
                float slowDur = src != null ? src.EffectiveRipSlowDuration(u) : 1.6f;
                float moveSlow = src != null ? src.RipMoveSlowPercent : 40f;
                float dashSlow = src != null ? src.RipDashSlowPercent : 45f;
                int lvl = src != null ? src.EffectiveCombatLevel(u) : 2;
                return DescriptionBlocks.Create()
                    .Summary($"Бруно запускает последовательный подрыв {ripCount} разрывов «Zipper Split» на всех отмеченных врагах в радиусе действия с задержкой {DescriptionBlocks.Sec(ripInterval, "0.##")} между взрывами, нанося урон и резко замедляя их передвижение и рывки.")
                    .Stat("Урон", $"{DescriptionBlocks.Val($"{ripCount} ×")} {DescriptionBlocks.Damage(agi * ripPerMult, $"{DescriptionBlocks.Num(ripPerMult, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(agi * ripTotalMult, "0")} / {DescriptionBlocks.Num(ripTotalMult, "0.##")} × ЛОВ)")}")
                    .Stat("Замедление", $"движение {DescriptionBlocks.Ctrl($"-{DescriptionBlocks.Num(moveSlow, "0")}%")} · рывки {DescriptionBlocks.Ctrl($"-{DescriptionBlocks.Num(dashSlow, "0")}%")} на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(slowDur, "0.#"))} {DescriptionBlocks.Muted($"(LVL {lvl})")}")
                    .Stat("Радиус", DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0")))
                    .Note("Работает даже при оглушении Стенда Sticky Fingers. Если не нажимать повторно, разрывы начнут взрываться автоматически по окончании таймера (если не были сняты развеиванием).")
                    .ToString();
            },
        };

        static readonly AbilityVisual BrunoStandBarrier = new AbilityVisual
        {
            Icon = "Hud/bruno_barrier",
            Title = "Sticky Fingers",
            RejectReason = (sim, hero, caster, ability) =>
            {
                if (ability is Core.BrunoStandBarrier b && !b.BarrierActive)
                {
                    if (b.BrokenLockout || b.ChargeFraction <= 1e-4f) return "БАРЬЕР СЛОМАН";
                    return BrunoStandRejectReason(sim, hero, ability);
                }
                return null;
            },
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoStandBarrier b)) return null;
                var stand = BrunoStandController.Of(u);
                float leash = stand != null ? stand.LeashRange : 500f;
                float maxStunLeash = stand != null ? stand.MaxStunnedLeashHold : 1.5f;
                int standMr = stand != null ? Mathf.RoundToInt(stand.StandMagicResist * 100f) : 30;
                int brunoMr = u != null ? Mathf.RoundToInt(u.BaseMagicResistance * 100f) : 10;
                float barrierPct = b.EffectiveBarrierHpPercent(u);
                float regenPct = b.EffectiveRegenPercentPerSec(u);
                float maxBar = b.MaxBarrier(u);
                float regenPerSec = maxBar * (regenPct / 100f);
                var desc = DescriptionBlocks.Create()
                    .Summary($"{DescriptionBlocks.Val("Пассивно:")} Стенд Sticky Fingers — отдельный юнит с {DescriptionBlocks.Guard($"{standMr}%")} сопротивления магии {DescriptionBlocks.Muted($"(у Бруно — {brunoMr}%)")}, разделяющий запас здоровья Бруно. Пока Стенд призван, обычные удары наносит именно он в пределах поводка. При попадании по обоим одним умением по площади урон делится пополам между ними; направленные и скользящие атаки поражают только первого задетого. Пока Стенд применяет Q, F или R, Бруно может свободно передвигаться, взаимодействовать со своими объектами на земле и применять собственные умения (E, рывок по молнии W и выход Q из портала), но не другие способности Стенда. При разрыве дистанции свыше {DescriptionBlocks.Val(DescriptionBlocks.Num(leash, "0"))} Стенд перелетает к Бруно (оглушённый Стенд удерживается не дольше {DescriptionBlocks.Val(DescriptionBlocks.Sec(maxStunLeash, "0.#"))}, после чего отзывается и призывается перед Бруно). Все телепорты переносят обоих вместе.")
                    .Summary($"{DescriptionBlocks.Val("Активно:")} призывает Sticky Fingers прямо перед Бруно и поднимает передний барьер ({DescriptionBlocks.Guard($"{DescriptionBlocks.Num(b.DefenseAngle, "0")}°")}). Пока барьер не пробит, Бруно поглощает входящий урон спереди и получает иммунитет к оглушению (кроме комбинаций); атаки со спины обходят барьер и иммунитет к оглушению. Пока Бруно удерживает барьер, он не может двигаться, атаковать, применять другие способности или предметы; повторное нажатие D или «Стоп» (S) опускает барьер.")
                    .Stat("Прочность барьера", $"{DescriptionBlocks.Guard(DescriptionBlocks.Num(maxBar, "0"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(barrierPct, "0.#")}% макс. здоровья)")}")
                    .Stat("Сектор и защита", $"{DescriptionBlocks.Guard($"{DescriptionBlocks.Num(b.DefenseAngle, "0")}° спереди")} · {DescriptionBlocks.Guard("иммунитет к оглушению (кроме G)")} {DescriptionBlocks.Muted("(без уровня защиты LVL · со спины не действует)")}")
                    .Stat("Восстановление", $"через {DescriptionBlocks.Val(DescriptionBlocks.Sec(b.RegenDelay, "0.#"))} без урона · {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(regenPerSec, "0.#")}/с")} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(regenPct, "0.#")}% макс. барьера/с)")}")
                    .Stat("Снятие и слом", $"перезарядка снятия {DescriptionBlocks.Val(DescriptionBlocks.Sec(b.Cooldown, "0.##"))} · при сломе до 0: {DescriptionBlocks.Val(DescriptionBlocks.Sec(b.BreakCooldown, "0.#"))} и порог {DescriptionBlocks.Val($"{DescriptionBlocks.Num(b.MinActivatePercent, "0.#")}%")}")
                    .Note("Барьер не имеет уровня защиты (LVL): любые фронтальные атаки расходуют его прочность (избыток урона при сломе проходит в здоровье), а пока барьер цел — не оглушают Бруно. Атаки со спины и комбинации (G) игнорируют иммунитет к оглушению и снимают барьер. Оглушение Стенда не снимает активный барьер.");
                if (BrunoTalents.HasSteadfastBarrier(u))
                    desc.Talent("white", "НЕСОКРУШИМЫЙ БАРЬЕР", $"прочность барьера +{DescriptionBlocks.Num(BrunoTalents.SteadfastBarrierHpPctBonus, "0")}% макс. здоровья, восстановление +{DescriptionBlocks.Num(BrunoTalents.SteadfastBarrierRegenPctBonus, "0.#")}%/с.");
                return desc.ToString();
            },
        };

        static readonly AbilityVisual BrunoD = new AbilityVisual
        {
            Icon = "Hud/bruno_d",
            Title = "Open Zipper",
            Clip = "stand_command",
            CastFadeIn = 0.06f,
            Rate = 1.65f,
            Tail = 0.16f,
            PlayOutRate = 1.25f,
            Shake = 1.6f,
            ShakeSeconds = 0.08f,
            RejectReason = (sim, hero, caster, ability) =>
            {
                if (ability is Core.BrunoD bd && bd.Charges <= 0) return "НЕТ ЗАРЯДОВ";
                return BrunoStandRejectReason(sim, hero, ability);
            },
            PointRejectReason = (sim, caster, ability, point) =>
            {
                if (ability is Core.BrunoD bd)
                {
                    bool hidden = bd.Phase == BrunoZipperPhase.Hidden;
                    if (bd.IsTooCloseToExistingPortal(bd.ResolvePlacementPoint(sim, caster, CastTarget.At(point), fromHidden: hidden)))
                        return "РЯДОМ УЖЕ ЕСТЬ ПОРТАЛ";
                }
                return null;
            },
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoD d)) return null;
                float effRange = d.EffectiveCastRange(u);
                float effHide = d.EffectiveMaxHideDuration(u);
                int maxZippers = d.EffectiveMaxZippers(u);
                int maxCastCharges = d.EffectiveMaxCharges(u);
                float restoreTime = d.EffectiveChargeRestoreTime(u);
                float linkRange = d.EffectiveLinkMaxRange(u);
                int maxEnterCharges = d.MaxEnterCharges(u);
                string castChargesVal = u != null && d.Charges < maxCastCharges
                    ? $"{DescriptionBlocks.Val($"{d.Charges}/{maxCastCharges}")} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restoreTime, "0.#")} (след. {DescriptionBlocks.Sec(d.ChargeRestoreRemaining, "0.0")})")}"
                    : (u != null
                        ? $"{DescriptionBlocks.Val($"{d.Charges}/{maxCastCharges}")} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restoreTime, "0.#")}")}"
                        : $"{DescriptionBlocks.Val(maxCastCharges.ToString())} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(restoreTime, "0.#")} (равно лимиту порталов)")}");
                string openPortalNote = u != null && d.PortalCount > 0
                    ? $"(открыто {d.PortalCount}/{maxZippers} · новая сверх лимита закрывает самую старую)"
                    : "(новая сверх лимита закрывает самую старую)";
                string removeBindShort = GameSettings.Current.GetActionBind(ActionBinding.RemovePortal).FormatShort();
                string removeBindText = string.IsNullOrEmpty(removeBindShort) ? "клавиша в настройках" : DescriptionBlocks.Val(removeBindShort);
                var b = DescriptionBlocks.Create()
                    .Summary($"Стенд Sticky Fingers наносит удар по земле, открывая молнию-портал. Нажатие ПКМ по открытой молнии (либо A-клик, если включено в настройках) заставляет Бруно подойти к ней и залезть внутрь карманного измерения. Отдельная клавиша ({removeBindText}) удаляет выбранный курсором стоящий портал с любой дальности, пока Бруно снаружи.")
                    .Stat("Заряды", castChargesVal)
                    .Stat("Открытие молнии", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(effRange, "0"))} · одновременно до {DescriptionBlocks.Val(maxZippers.ToString())} {DescriptionBlocks.Muted(openPortalNote)}")
                    .Stat("Связь порталов", $"от {DescriptionBlocks.Val(DescriptionBlocks.Num(d.MinPortalSpacing, "0"))} до {DescriptionBlocks.Val(DescriptionBlocks.Num(linkRange, "0"))} {DescriptionBlocks.Muted("(нельзя ставить ближе минимальной дистанции; дальше максимальной — без связи)")}")
                    .Stat("Укрытие в молнии", $"вход {DescriptionBlocks.Sec(d.EnterDuration, "0.##")} · до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(effHide, "0.#"))} внутри · заряды входа {DescriptionBlocks.Val(maxEnterCharges.ToString())} · перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.ReenterCooldown, "0.#"))}")
                    .Note("Внутри молнии курсор выбирает ближайший связанный портал для выхода, а на панели открываются 3 варианта: Q — просто вылезти, W — вылезти с апперкотом Sticky Fingers, E — захват Sticky Fingers и утягивание врага обратно в портал входа.");
                if (BrunoTalents.HasDeepPocket(u))
                    b.Talent("white", "ГЛУБОКИЙ КАРМАН", $"+{BrunoTalents.DeepPocketBonusPortals} макс. портал и +{BrunoTalents.DeepPocketBonusPortals} заряд F, дальность связи +{DescriptionBlocks.Num(BrunoTalents.DeepPocketLinkRangeBonus, "0")}, урон выходов F → W и F → E +{DescriptionBlocks.Num(BrunoTalents.DeepPocketExitDamageAgiBonus, "0.##")} × ЛОВ.");
                if (BrunoTalents.HasOldOpezdalMemories(u))
                    b.Talent("red", "OLD OPEZDAL MEMORIES", $"установка новых порталов {DescriptionBlocks.Val("F")} прямо изнутри портала в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(effRange, "0"))} от связанных порталов {DescriptionBlocks.Muted($"(видимая врагам подготовка {DescriptionBlocks.Sec(d.EffectiveHiddenPlacementDelay(u), "0.##")})")}, восстановление {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(BrunoTalents.OldOpezdalHiddenHealPercentPerSec * 100f, "0.#")}% макс. здоровья/с")} внутри портала, {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(BrunoTalents.OldOpezdalBonusHideDuration, "0.#")}")} укрытия и защита входа от прерывания оглушением и отбрасыванием.");
                if (BrunoTalents.HasRandomBullshitGo(u))
                    b.Talent("red", "RANDOM BULLSHIT GO", $"порталы невидимы для врагов (видны истинным зрением) и ставятся на {DescriptionBlocks.Guard("+200")} дальше; внутри портала можно применять не-телепортационные предметы от портала у курсора, а союзные герои могут перемещаться через порталы с личной перезарядкой {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.AllyPortalCooldown, "0"))}.");
                if (BrunoTalents.HasHoleExpert(u))
                    b.Talent("yellow", "ЭКСПЕРТ ПО ДЫРОЧКАМ", $"добавляет второй заряд входа в порталы ({DescriptionBlocks.Guard($"1 → {BrunoTalents.HoleExpertEnterCharges}")}, восстанавливаются поочерёдно, пока Бруно снаружи).");
                if (BrunoTalents.HasZipperMine(u))
                    b.Talent("yellow", "ZIPPER MINE", $"повторное нажатие F по порталу, на котором стоит враг (радиус срабатывания {DescriptionBlocks.Val(DescriptionBlocks.Num(BrunoTalents.ZipperMineTriggerRadius, "0"))}, с любой дистанции и изнутри портала, расходует 1 заряд F), захлопывает молнию: {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.ZipperMineDamageAgiMult, "0.##")} × ЛОВ")} урона и оглушение на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BrunoTalents.ZipperMineStunDuration, "0.#"))}, безопасно выбрасывая находящихся внутри союзников и Бруно; портал остаётся на карте с перезарядкой мины {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.ZipperMinePortalCooldown, "0"))}.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual BrunoZipperExitQ = new AbilityVisual
        {
            Icon = "Hud/bruno_exit_q",
            Title = "Выход из молнии",
            DescribeWithUnit = (a, u) =>
            {
                var d = (a as Core.BrunoZipperExitQ)?.Source ?? Core.BrunoD.Of(u);
                float dur = d != null ? d.ExitDuration : 0.46f;
                return DescriptionBlocks.Create()
                    .Summary("Бруно быстро вылезает из выбранного курсором связанного портала (либо из портала входа, если другой портал не выбран или находится дальше допустимого радиуса связи).")
                    .Stat("Время выхода", DescriptionBlocks.Sec(dur, "0.##"))
                    .ToString();
            },
        };

        static readonly AbilityVisual BrunoZipperExitW = new AbilityVisual
        {
            Icon = "Hud/bruno_exit_w",
            Title = "Апперкот Sticky Fingers",
            RejectReason = (sim, hero, caster, ability) =>
                BrunoStandRejectReason(sim, hero, (ability as Core.BrunoZipperExitW)?.Source ?? Core.BrunoD.Of(hero)),
            DescribeWithUnit = (a, u) =>
            {
                var d = (a as Core.BrunoZipperExitW)?.Source ?? Core.BrunoD.Of(u);
                float agi = u != null ? u.Agility : 0f;
                float mult = d != null ? d.EffectiveUppercutDamageMultiplier(u) : 1.90f;
                float radius = d != null ? d.UppercutRadius : 260f;
                float maxOff = d != null ? d.UppercutMaxAimOffset : 180f;
                float windup = d != null ? d.UppercutWindupDuration : 0.28f;
                float total = d != null ? d.UppercutExitDuration : 0.72f;
                float airDur = d != null ? d.UppercutKnockupDuration : 1.05f;
                float stun = d != null ? d.UppercutStunDuration : 1.15f;
                int lvl = d != null ? d.UppercutCombatLevel : 1;
                return DescriptionBlocks.Create()
                    .Summary("Бруно вылезает дольше обычного, но сначала Sticky Fingers наносит мощный апперкот в указанную точку вокруг портала (при нажатии в центр портала — прямо по центру), высоко подбрасывая и обездвиживая врагов.")
                    .Stat("Урон", DescriptionBlocks.Damage(agi * mult, $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Область", $"круг радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0"))} · смещение до {DescriptionBlocks.Val(DescriptionBlocks.Num(maxOff, "0"))} от портала")
                    .Stat("Контроль", $"подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(airDur, "0.##"))} + обездвиживание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(stun, "0.##"))} {DescriptionBlocks.Muted($"(без оглушения · LVL {lvl})")}")
                    .Stat("Тайминг", $"удар через {DescriptionBlocks.Sec(windup, "0.##")} · полный выход {DescriptionBlocks.Sec(total, "0.##")}")
                    .ToString();
            },
        };

        static readonly AbilityVisual BrunoZipperExitE = new AbilityVisual
        {
            Icon = "Hud/bruno_exit_e",
            Title = "Захват в молнию",
            RejectReason = (sim, hero, caster, ability) =>
                BrunoStandRejectReason(sim, hero, (ability as Core.BrunoZipperExitE)?.Source ?? Core.BrunoD.Of(hero)),
            DescribeWithUnit = (a, u) =>
            {
                var d = (a as Core.BrunoZipperExitE)?.Source ?? Core.BrunoD.Of(u);
                float agi = u != null ? u.Agility : 0f;
                float mult = d != null ? d.EffectiveGrabDamageMultiplier(u) : 1.60f;
                float radius = d != null ? d.GrabRadius : 250f;
                float maxOff = d != null ? d.GrabMaxAimOffset : 200f;
                float windup = d != null ? d.GrabWindupDuration : 0.24f;
                float stun = d != null ? d.GrabPostStunDuration : 0.45f;
                int lvl = d != null ? d.GrabCombatLevel : 1;
                var b = DescriptionBlocks.Create()
                    .Summary("Sticky Fingers вырывается из выбранного портала в указанную точку (при нажатии в центр — прямо по центру) и пытается схватить врага. При успехе Стенд утягивает жертву внутрь молнии и вытаскивает её вместе с Бруно в портале входа.")
                    .Stat("Урон при выходе", DescriptionBlocks.Damage(agi * mult, $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Область захвата", $"круг радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0"))} · смещение до {DescriptionBlocks.Val(DescriptionBlocks.Num(maxOff, "0"))} · выпад {DescriptionBlocks.Sec(windup, "0.##")}")
                    .Stat("Контроль", $"удержание во время переноса + оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(stun, "0.##"))} при выходе {DescriptionBlocks.Muted($"(LVL {lvl})")}")
                    .Note("Захват можно заблокировать защитой, иммунитетом к оглушению, развеиванием или оглушением Стенда во время утягивания. При промахе Бруно вылезает из выбранного портала с задержкой.");
                if (BrunoTalents.HasAreYouPrepared(u))
                    b.Talent("yellow", "ARE YOU PREPARED?", $"внутри портала жертва получает {DescriptionBlocks.Val(BrunoTalents.AreYouPreparedBeatdownHits.ToString())} ударов по {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.AreYouPreparedHitAgiMult, "0.##")} × ЛОВ")} и вылетает с высоким подбрасыванием на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BrunoTalents.AreYouPreparedSpitKnockupDuration, "0.##"))} под T.");
                return b.ToString();
            },
        };

        static readonly AbilityVisual BrunoR = new AbilityVisual
        {
            Icon = "Hud/bruno_r",
            Title = "Ari Rush",
            Clip = "rush_start",
            CastFadeIn = 0.05f,
            Rate = 1.65f,
            Tail = 0.14f,
            PlayOutRate = 1.15f,
            RejectReason = (sim, hero, caster, ability) => BrunoStandRejectReason(sim, hero, ability),
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoR r)) return null;
                float agi = u != null ? u.Agility : 0f;
                float hitMult = r.EffectiveBarrageHitDamageMultiplier(u);
                float hitDmg = agi * hitMult;
                float barTotal = hitDmg * r.BarrageHitCount;
                float finMult = r.EffectiveFinisherDamageMultiplier(u);
                float finDmg = agi * finMult;
                int lvl = r.EffectiveCombatLevel(u);
                int shieldLvl = r.EffectiveShieldLevel(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Sticky Fingers совершает короткий стремительный рывок вперёд и при контакте с первым задетым врагом обрушивает на него серию быстрых ударов, проталкивая цель вперёд и продвигаясь следом, а в конце наносит апперкот с подбрасыванием вверх.")
                    .Stat("Рывок Стенда", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(r.DashDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(r.DashSpeed, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(r.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted($"(LVL {lvl})")}")
                    .Stat("Защита", $"круговой щит {DescriptionBlocks.Guard($"360° · LVL {shieldLvl}")} на Бруно и Стенде во время подготовки и серии {DescriptionBlocks.Muted($"(блокирует атаки LVL {shieldLvl}; пробивается и прерывается атаками LVL {shieldLvl + 1} и выше)")}")
                    .Stat("Серия ударов", $"{DescriptionBlocks.Val($"{r.BarrageHitCount} ×")} {DescriptionBlocks.Damage(hitDmg, $"{DescriptionBlocks.Num(hitMult, "0.##")} × ЛОВ", isPure: false)} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(r.TotalRushDuration, "0.##"))} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(barTotal, "0")}, толчок вперёд)")}")
                    .Stat("Финальный удар", $"{DescriptionBlocks.Damage(finDmg, $"{DescriptionBlocks.Num(finMult, "0.##")} × ЛОВ", isPure: false)} · подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.KnockupDuration, "0.##"))} + обездвиживание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.KnockupRootDuration, "0.##"))} {DescriptionBlocks.Muted("(без оглушения)")}")
                    .Note($"Рывок Стенда подчиняется правилам столкновений LVL {lvl} и активируется по первой задетой цели. Не прерывает комбо и умения со стойкостью к оглушению (в таком случае наносит один удар без захвата). Во время подготовки и серии Бруно и Стенд защищены круговым щитом LVL {shieldLvl}, который блокирует атаки LVL {shieldLvl}, но пробивается и прерывается атаками LVL {shieldLvl + 1} и выше (также прерывается развеиванием или перемещением). Подбрасывание обездвиживает и останавливает рывки, открывая окно для T вокруг Стенда.");
                if (BrunoTalents.HasRelentlessAri(u))
                    b.Talent("white", "АРИ-АРИ!", $"урон серии и финального удара увеличен на {DescriptionBlocks.Accent($"+{Mathf.RoundToInt((BrunoTalents.RelentlessAriRDamageMultiplier - 1f) * 100f)}%")}.");
                if (BrunoTalents.HasUnzipYourAss(u))
                    b.Talent("yellow", "UNZIP YOUR ASS", $"полная серия накладывает {DescriptionBlocks.Accent("5")} меток молний (подрываются вместе на дистанции {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(BrunoTalents.UnzipMarkDetonateRange, "0")}")} после паузы {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.UnzipMarkDetonateGrace, "0.#"))} без новых меток по {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.UnzipMarkDamagePerStackAgiMult, "0.##")} × ЛОВ")} каждая).");
                return b.ToString();
            },
        };

        static readonly AbilityVisual BrunoT = new AbilityVisual
        {
            Icon = "Hud/bruno_t",
            Title = "Zipper Slam",
            Clip = "stand_command",
            CastFadeIn = 0.05f,
            Rate = 1.65f,
            Tail = 0.16f,
            PlayOutRate = 1.20f,
            RejectReason = (sim, hero, caster, ability) =>
            {
                if (BrunoStandRejectReason(sim, hero, ability) is string reason) return reason;
                if (ability is Core.BrunoT t && Core.BrunoT.FindNearestAirborneEnemy(sim, hero, t.EffectiveCastRadius(hero), t.EffectiveCombatLevel(hero)) == null)
                    return "НЕТ ПОДБРОШЕННОГО ВРАГА";
                return null;
            },
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoT t)) return null;
                float agi = u != null ? u.Agility : 0f;
                float slamMult = t.EffectiveSlamDamageMultiplier(u);
                float slamDmg = agi * slamMult;
                float radius = t.EffectiveCastRadius(u);
                int lvl = t.EffectiveCombatLevel(u);
                var arr = t.ArrivederciForm;
                var desc = DescriptionBlocks.Create()
                    .Summary("Доступна, когда рядом со Стендом Sticky Fingers (или рядом с Бруно, если Стенд отозван) находится подброшенный в воздух враг. Автоматически выбирает ближайшего подброшенного противника: Sticky Fingers бьёт сверху, вбивает его прямо в землю на том же месте и оглушает.")
                    .Stat("Урон", DescriptionBlocks.Damage(slamDmg, $"{DescriptionBlocks.Num(slamMult, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Радиус поиска", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0"))} вокруг Стенда {DescriptionBlocks.Muted("(вокруг Бруно, если Стенд отозван)")}")
                    .Stat("Контроль", $"вбивание в землю на месте + оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.SlamStunDuration, "0.##"))} {DescriptionBlocks.Muted($"(LVL {lvl})")}")
                    .Stat("Накопление зарядов", $"по {DescriptionBlocks.Val("+1")} за каждое применение (до {DescriptionBlocks.Val(t.MaxStacks.ToString())}) {DescriptionBlocks.Muted("· без длительности · сброс в начале раунда")}");

                if (arr != null)
                {
                    float barTotal = agi * arr.BarrageHitDamageMultiplier * arr.BarrageHitCount;
                    float finMult = arr.EffectiveFinisherDamageMultiplier(u);
                    float finDmg = agi * finMult;
                    float arrRad = arr.EffectiveCastRadius(u);
                    int arrLvl = arr.EffectiveCombatLevel(u);
                    int arrShieldLvl = arr.EffectiveShieldLevel(u);
                    desc.Recast($"НА {t.MaxStacks} ЗАРЯДАХ · ARRIVEDERCI",
                        $"Заменяет T {DescriptionBlocks.Muted($"(LVL {arrLvl}, круговой щит 360° · LVL {arrShieldLvl}, иммунитет к оглушению — сбивается только комбинациями G, радиус {DescriptionBlocks.Num(arrRad, "0")} вокруг Стенда)")}: Бруно уходит под землю через молнию, а под подброшенным врагом открывается молния, из которой Sticky Fingers наносит серию из {DescriptionBlocks.Val(arr.BarrageHitCount.ToString())} ударов снизу вверх за {DescriptionBlocks.Val(DescriptionBlocks.Sec(arr.BarrageDuration, "0.#"))} ({DescriptionBlocks.Damage(barTotal, $"{DescriptionBlocks.Num(arr.BarrageHitDamageMultiplier * arr.BarrageHitCount, "0.##")} × ЛОВ", isPure: false)}), пока Бруно медленно поднимается. В финале — мощный удар на {DescriptionBlocks.Damage(finDmg, $"{DescriptionBlocks.Num(finMult, "0.##")} × ЛОВ", isPure: false)} с отбрасыванием на {DescriptionBlocks.Val(DescriptionBlocks.Num(arr.FinisherKnockbackDistance, "0"))} и оглушением {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(arr.FinisherPostStunDuration, "0.##"))}; при добивании разрывает врага на куски молниями.");
                }
                if (BrunoTalents.HasRelentlessAri(u))
                    desc.Talent("white", "АРИ-АРИ!", $"радиус поиска T и Arrivederci +{DescriptionBlocks.Num(BrunoTalents.RelentlessAriTSearchRadiusBonus, "0")}, урон T и финишера Arrivederci +{DescriptionBlocks.Num(BrunoTalents.RelentlessAriTDamageAgiBonus, "0.##")} × ЛОВ.");
                return desc.ToString();
            },
        };

        static readonly AbilityVisual BrunoTArrivederci = new AbilityVisual
        {
            Icon = "Hud/bruno_arrivederci",
            Title = "Arrivederci",
            Clip = "stand_command",
            CastFadeIn = 0.05f,
            Rate = 1.65f,
            Tail = 0.16f,
            PlayOutRate = 1.15f,
            RejectReason = (sim, hero, caster, ability) =>
            {
                if (BrunoStandRejectReason(sim, hero, ability) is string reason) return reason;
                if (ability is Core.BrunoTArrivederci arr && Core.BrunoT.FindNearestAirborneEnemy(sim, hero, arr.EffectiveCastRadius(hero), arr.EffectiveCombatLevel(hero)) == null)
                    return "НЕТ ПОДБРОШЕННОГО ВРАГА";
                return null;
            },
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoTArrivederci arr)) return null;
                float agi = u != null ? u.Agility : 0f;
                float barHit = agi * arr.BarrageHitDamageMultiplier;
                float barTotal = barHit * arr.BarrageHitCount;
                float finMult = arr.EffectiveFinisherDamageMultiplier(u);
                float finDmg = agi * finMult;
                float radius = arr.EffectiveCastRadius(u);
                int lvl = arr.EffectiveCombatLevel(u);
                int shieldLvl = arr.EffectiveShieldLevel(u);
                var b = DescriptionBlocks.Create()
                    .Summary("Открывается при 3 зарядах T и применяется автоматически на ближайшего подброшенного врага в радиусе вокруг Стенда Sticky Fingers (или вокруг Бруно, если Стенд отозван). Бруно уходит под землю через молнию, а под врагом раскрывается молния, из которой Sticky Fingers проводит стремительную серию ударов снизу вверх, пока Бруно поднимается.")
                    .Stat("Серия ударов", $"{DescriptionBlocks.Val($"{arr.BarrageHitCount} ×")} {DescriptionBlocks.Damage(barHit, $"{DescriptionBlocks.Num(arr.BarrageHitDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(arr.BarrageDuration, "0.##"))} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(barTotal, "0")}, не добивает до финала)")}")
                    .Stat("Финальный удар", $"{DescriptionBlocks.Damage(finDmg, $"{DescriptionBlocks.Num(finMult, "0.##")} × ЛОВ", isPure: false)} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(arr.FinisherKnockbackDistance, "0"))} + оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(arr.FinisherPostStunDuration, "0.##"))}")
                    .Stat("Защита", $"иммунитет к оглушению и отбрасыванию {DescriptionBlocks.Guard("(сбивается только комбинациями G)")} + круговой щит {DescriptionBlocks.Guard($"360° · LVL {shieldLvl}")} на Бруно и Стенде во время серии")
                    .Stat("Радиус и уровень", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0"))} вокруг Стенда · {DescriptionBlocks.Muted($"LVL {lvl}")}")
                    .Note($"Расходует все заряды T. Если финальный удар убивает цель, её тело разрывается молниями на куски. Во время применения Бруно и Стенд имеют иммунитет к оглушению (прерываются только комбинациями G; удержание жертвы также прерывается развеиванием).");
                if (BrunoTalents.HasRelentlessAri(u))
                    b.Talent("white", "АРИ-АРИ!", $"радиус поиска +{DescriptionBlocks.Num(BrunoTalents.RelentlessAriTSearchRadiusBonus, "0")}, урон финального удара +{DescriptionBlocks.Num(BrunoTalents.RelentlessAriTDamageAgiBonus, "0.##")} × ЛОВ.");
                if (BrunoTalents.HasUnzipYourAss(u))
                    b.Talent("yellow", "UNZIP YOUR ASS", $"полная серия накладывает {DescriptionBlocks.Accent("5")} меток молний (подрываются вместе на дистанции {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(BrunoTalents.UnzipMarkDetonateRange, "0")}")} после паузы {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.UnzipMarkDetonateGrace, "0.#"))} без новых меток по {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.UnzipMarkDamagePerStackAgiMult, "0.##")} × ЛОВ")} каждая).");
                return b.ToString();
            },
        };

        static readonly AbilityVisual BrunoCombo = new AbilityVisual
        {
            Icon = "Hud/bruno_g",
            Title = "МЫ ТОЖЕ ОДНИ ПРИДЁМ",
            Clip = "rush_start",
            CastFadeIn = 0.05f,
            Rate = 1.65f,
            Tail = 0.14f,
            PlayOutRate = 1.15f,
            Shake = 1.6f,
            ShakeSeconds = 0.08f,
            RejectReason = (sim, hero, caster, ability) => BrunoStandRejectReason(sim, hero, ability),
            DescribeWithUnit = (a, u) =>
            {
                if (!(a is Core.BrunoCombo c)) return null;
                float agi = u != null ? u.Agility : 0f;
                float rushHit = agi * c.RushHitDamageMultiplier;
                float rushTotal = rushHit * c.RushHitCount;
                float launchDmg = agi * c.LaunchDamageMultiplier;
                float kickDmg = agi * c.KickDamageMultiplier;
                float finDmg = agi * c.FinisherDamageMultiplier;
                int lvl = c.EffectiveCombatLevel(u);
                return DescriptionBlocks.Create()
                    .Summary("Sticky Fingers совершает стремительный рывок вперёд. При попадании по вражескому герою Стенд обрушивает на него короткую серию быстрых ударов, а затем мощным ударом отправляет далеко в сторону — прямо к Мисте, Наранче и Аббаккио, которые по очереди забивают поверженного противника ногами.")
                    .Stat("Рывок Стенда", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(c.DashDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(c.DashSpeed, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(c.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted($"(LVL {lvl})")}")
                    .Stat("Серия Стенда", $"{DescriptionBlocks.Val($"{c.RushHitCount} ×")} {DescriptionBlocks.Damage(rushHit, $"{DescriptionBlocks.Num(c.RushHitDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(c.RushTotalDuration, "0.##"))} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(rushTotal, "0")}, не добивает)")}")
                    .Stat("Отбрасывание", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(c.LaunchDistance, "0"))} · {DescriptionBlocks.Damage(launchDmg, $"{DescriptionBlocks.Num(c.LaunchDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("(не добивает)")}")
                    .Stat("Избиение бандой", $"{DescriptionBlocks.Damage(kickDmg, $"{DescriptionBlocks.Num(c.KickDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} за пинок · финишер {DescriptionBlocks.Damage(finDmg, $"{DescriptionBlocks.Num(c.FinisherDamageMultiplier, "0.##")} × ЛОВ", isPure: false)}")
                    .Stat("Контроль", $"удержание на время серии и сцены + {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.PostStunDuration, "0.##"))} оглушения после финишера {DescriptionBlocks.Muted($"(LVL {lvl})")}")
                    .Note("Рывок Стенда подчиняется правилам столкновений и защиты LVL 4 и игнорирует тотемы и призывных существ. После отбрасывания Бруно сразу освобождается, пока банда добивает цель в стороне.")
                    .ToString();
            },
        };
    }
}
