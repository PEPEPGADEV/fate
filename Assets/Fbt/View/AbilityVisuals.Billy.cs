using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal const string BillyBulletLinearFx = "particles/billy/billy_bullet_1.vpcf";
        internal const string BillyTrailFx = "particles/billy/billy_trail.vpcf";
        internal const string BillyBulletDFx = "particles/billy/billy_bullet_d.vpcf";
        internal const string BillyTrailDFx = "particles/billy/billy_trail_d.vpcf";
        internal const string BillyComboBulletFx = "particles/billy/billy_combo_bullet.vpcf";
        internal const string BillyComboTrailFx = "particles/billy/billy_combo_trail.vpcf";
        internal const string BillyComboBulletDFx = "particles/billy/billy_combo_bullet_d.vpcf";
        internal const string BillyComboTrailDFx = "particles/billy/billy_combo_trail_d.vpcf";
        internal const string BillyComboShotFx = "particles/billy/billy_combo_shot.vpcf";
        internal const string BillyComboShotTrailFx = "particles/billy/billy_combo_shot_trail.vpcf";
        internal const string BillyBurstDFx = "particles/billy/billy_burst_d.vpcf";
        internal const string BillyGunflashFx = "particles/billy/billy_gunflash.vpcf";
        internal const string BillyGunflashDFx = "particles/billy/billy_gunflash_d.vpcf";
        internal const string BillyGunflashTFx = "particles/billy/billy_gunflash_t.vpcf";
        internal const string BillyCasingFx = "war3mapimported/azusa_bullet.mdx";
        internal const string BillyRicochetDustFx = "particles/billy/billy_ricochet_dust.vpcf";
        internal const string BillyHitsparksFx = "particles/billy/billy_hitsparks.vpcf";
        internal const string BillyKnifeHitFx = "particles/billy/billy_knife_hit.vpcf";
        internal const string BillyKnifeBackstabFx = "particles/billy/billy_knife_backstab.vpcf";
        internal const string BillyBloodSFx = "particles/billy/billy_blood_s.vpcf";
        internal const string BillyBloodMFx = "particles/billy/billy_blood_m.vpcf";
        internal const string BillyBloodLFx = "particles/units/heroes/hero_phantom_assassin_persona/pa_persona_crit_impact.vpcf";
        internal const string BillyCrosshairFx = "particles/billy/billy_crosshair.vpcf";
        internal const string BillyHighnoonConeFx = "particles/billy/billy_highnoon_cone.vpcf";
        internal const string BillyStandoffFloorFx = "particles/billy/billy_standoff_floor.vpcf";
        internal const string BillyHighnoonWallFx = "particles/billy/billy_highnoon_wall.vpcf";
        internal const string BillyStandoffWallFx = "particles/billy/billy_standoff_wall.vpcf";
        internal const string BillyStandoffEdgeFx = "particles/billy/billy_standoff_edge.vpcf";
        internal const string BillyComboAuraFx = "particles/billy/billy_combo_aura.vpcf";
        internal const string BillyComboWindFx = "particles/units/heroes/hero_windrunner/windrunner_windrun.vpcf";
        internal const string BillyComboDustFx = "particles/units/heroes/hero_brewmaster/brewmaster_storm_ambient_dust.vpcf";
        internal const string BillyComboRingBurstFx = "particles/billy/billy_combo_ring_burst.vpcf";
        internal const string BillyComboBlastFx = "particles/units/heroes/hero_gyrocopter/gyro_guided_missile_explosion.vpcf";
        internal const string BillyComboMark1Fx = "particles/billy/billy_combo_mark_1.vpcf";
        internal const string BillyComboMark2Fx = "particles/billy/billy_combo_mark_2.vpcf";
        internal const string BillyComboMark3Fx = "particles/billy/billy_combo_mark_3.vpcf";
        internal const string BillyWantedMarkFx = "particles/billy/billy_wanted_mark.vpcf";
        internal const string BillyWantedLineFx = "particles/billy/billy_wanted_line.vpcf";
        internal const string BillyWantedPingFx = "particles/units/heroes/hero_bounty_hunter/bounty_hunter_track_shield.vpcf";

        internal static Texture2D BillyQIcon => BillyQ.IconTexture;
        internal static Texture2D BillyWIcon => BillyW.IconTexture;
        internal static Texture2D BillyEIcon => BillyE.IconTexture;
        internal static Texture2D BillyDIcon => BillyD.IconTexture;
        internal static Texture2D BillyDActiveIcon => BillyDActive.IconTexture;
        internal static Texture2D BillyFIcon => BillyF.IconTexture;
        internal static Texture2D BillyRIcon => BillyR.IconTexture;
        internal static Texture2D BillyTIcon => BillyT.IconTexture;

        static float BillyScaled(Unit u, float agiMult) =>
            u != null ? u.Agility * agiMult : 0f;

        static string BillyDamageStr(Unit u, float agiMult) =>
            DescriptionBlocks.Damage(BillyScaled(u, agiMult),
                $"{DescriptionBlocks.Num(agiMult, "0.##")} × ЛОВ", isPure: false);

        static readonly AbilityVisual BillyD = new AbilityVisual
        {
            Icon = "Hud/billy_bullets_to_spare_pomenyayu_potom",
            Title = "Запас пуль",
            Describe = a => DescribeBillyD(a, null),
            DescribeWithUnit = DescribeBillyD,
        };

        static readonly AbilityVisual BillyDActive = new AbilityVisual
        {
            Icon = "Hud/billy_bullets_to_spare",
            Title = "Запас пуль (активно)",
            Describe = a => DescribeBillyD(a, null),
            DescribeWithUnit = DescribeBillyD,
        };

        static string DescribeBillyD(Ability a, Unit u)
        {
            if (!(a is Core.BillyD d)) return null;
            bool fp = BillyTalents.HasFirstPerson(u);
            var b = fp
                ? DescriptionBlocks.Create()
                    .Summary("Пассивный барабан револьвера на 6 патронов: в режиме от первого лица переключение D отключено, револьвер всегда стреляет усиленными пулями.")
                    .Stat("Барабан", $"{DescriptionBlocks.Val(d.MaxBullets.ToString())} патронов {DescriptionBlocks.Muted("· перезаряжается кнопкой R и в начале раунда")}")
                    .Stat("Постоянное усиление", "выстрел ЛКМ (Q), отскок (E) и залп «Полдня» (R) всегда усилены и тратят патроны; «Осколочный выстрел» (ПКМ) всегда усилен бесплатно")
                : DescriptionBlocks.Create()
                    .Summary("Переключаемая стойка револьвера с барабаном на 6 патронов и дальнобойными базовыми атаками. Мгновенное переключение не прерывает движение, применение способностей и невидимость.")
                    .Stat("Барабан", $"{DescriptionBlocks.Val(d.MaxBullets.ToString())} патронов {DescriptionBlocks.Muted("· перезаряжается кнопкой F и в начале раунда")}")
                    .Stat("Дальняя атака", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(d.AttackRange, "0"))} · урон {DescriptionBlocks.Damage(u != null ? u.Agility : 0f, "1 × ЛОВ", isPure: false)}")
                    .Stat("При включённой D", "способности Q, W, E и R расходуют патроны ради усиления; базовые атаки патроны не тратят");
            if (BillyTalents.HasWanted(u))
            {
                b.TalentPoints("yellow", "РАЗЫСКИВАЕТСЯ", "Hud/billy_bullets_to_spare",
                    $"В начале раунда открывается выбор цели награды по портрету врага сверху {DescriptionBlocks.Muted($"(фаза покупок + {DescriptionBlocks.Sec(BillyTalents.WantedPickDuration, "0")})")}.",
                    $"Каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.WantedSenseInterval, "0"))} чутьё подсвечивает скрытую цель в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(BillyTalents.WantedSenseRadius, "0"))} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.WantedSenseShowDuration, "0"))}.",
                    $"Убийство или помощь в убийстве цели: {DescriptionBlocks.Val($"+{BillyTalents.WantedGoldBilly}")} золота Билли, {DescriptionBlocks.Val($"+{BillyTalents.WantedGoldAlly}")} участвовавшим союзникам, а также барьер {DescriptionBlocks.Guard(DescriptionBlocks.Num(BillyTalents.WantedBarrierAmount, "0"))} и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BillyTalents.WantedMoveSpeedPct, "0")}%")} скорости на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.WantedRewardDuration, "0"))} в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(BillyTalents.WantedRewardRadius, "0"))}.");
            }
            return b.ToString();
        }

        static readonly AbilityVisual BillyF = new AbilityVisual
        {
            Icon = "Hud/billy_reload",
            Title = "Перезарядка!",
            Describe = a => DescribeBillyF(a, null),
            DescribeWithUnit = DescribeBillyF,
        };

        static string DescribeBillyF(Ability a, Unit u)
        {
            if (!(a is Core.BillyF f)) return null;
            bool fp = BillyTalents.HasFirstPerson(u);
            var b = DescriptionBlocks.Create()
                .Summary("Мгновенно заряжает все 6 патронов в барабан револьвера без остановки движения.")
                .Stat("Восстановление", DescriptionBlocks.Val("6 патронов"));
            if (fp)
                b.Talent("red", "ГЛАЗАМИ СТРЕЛКА",
                    $"Перезарядка снижена до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BillyTalents.FirstPersonReloadCooldown, "0"))}.");
            if (BillyTalents.HasStash(u))
            {
                string stashNote = fp
                    ? (f.StashCooldownRemaining > 0f
                        ? $"Внутренняя перезарядка «Заначки»: {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.FirstPersonStashInternalCooldown, "0"))} {DescriptionBlocks.Muted($"(осталось {f.StashCooldownRemaining:0.#} с)")}."
                        : $"Внутренняя перезарядка «Заначки» в режиме от 1-го лица: {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.FirstPersonStashInternalCooldown, "0"))} {DescriptionBlocks.Guard("(готово)")}.")
                    : null;
                if (stashNote != null)
                    b.TalentPoints("yellow", "ЗАНАЧКА", "Hud/billy_reload",
                        $"Сокращает оставшуюся перезарядку всех остальных способностей на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BillyTalents.StashCooldownReduction, "0"))}.",
                        $"Даёт скорость передвижения {DescriptionBlocks.Guard(DescriptionBlocks.Num(BillyTalents.StashHasteMoveSpeed, "0"))} и невосприимчивость к замедлениям скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.StashHasteDuration, "0"))} {DescriptionBlocks.Muted("(не влияет на замедление времени)")}.",
                        stashNote);
                else
                    b.TalentPoints("yellow", "ЗАНАЧКА", "Hud/billy_reload",
                        $"Сокращает оставшуюся перезарядку всех остальных способностей на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BillyTalents.StashCooldownReduction, "0"))}.",
                        $"Даёт скорость передвижения {DescriptionBlocks.Guard(DescriptionBlocks.Num(BillyTalents.StashHasteMoveSpeed, "0"))} и невосприимчивость к замедлениям скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.StashHasteDuration, "0"))} {DescriptionBlocks.Muted("(не влияет на замедление времени)")}.");
            }
            return b.ToString();
        }

        static readonly AbilityVisual BillyQ = new AbilityVisual
        {
            Icon = "Hud/billy_trickshot",
            Title = "Коварный выстрел",
            Clip = "trickshot",
            Rate = 1.0f,
            CastFadeIn = 0.05f,
            Tail = 0.22f,
            PlayOutRate = 1.0f,
            Shake = 3.2f,
            ShakeSeconds = 0.13f,
            Describe = a => DescribeBillyQ(a, null),
            DescribeWithUnit = DescribeBillyQ,
        };

        static string DescribeBillyQ(Ability a, Unit u)
        {
            if (!(a is Core.BillyQ q)) return null;
            float range = q.EffectiveRange(u);
            float primaryMult = q.EffectivePrimaryAgiMult(u);
            float ricochetMult = q.EffectiveRicochetAgiMult(u);
            if (BillyTalents.HasFirstPerson(u))
            {
                float fpMult = q.EffectiveAgiMult(u);
                return DescriptionBlocks.Create()
                    .Summary("Мгновенный прямой пробивающий 3D-выстрел из револьвера точно по перекрестию без рикошета (попадает и по воздушным целям). Расходует 1 патрон и требует хотя бы 1 патрон в барабане.")
                    .Stat("Урон (корпус)", BillyDamageStr(u, fpMult))
                    .Stat("Урон (в голову)", BillyDamageStr(u, fpMult * BillyTalents.FirstPersonHeadshotMult))
                    .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0")))
                    .Stat("Расход", $"{DescriptionBlocks.Val("1")} патрон {DescriptionBlocks.Muted("· без рикошета · повреждает варды")}")
                    .Talent("red", "ГЛАЗАМИ СТРЕЛКА",
                        $"Мгновенный выстрел без задержки, остановки движения и рикошета; фиксированный боевой уровень {DescriptionBlocks.Ctrl("LVL 0")} {DescriptionBlocks.Muted("(не повышается никакими бонусами уровня, блокируется защитой LVL 1+ и уступает атакам LVL 1+)")}, перезарядка {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BillyTalents.FirstPersonQCooldown, "0.##"))}, урон снижен на {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt((1f - BillyTalents.FirstPersonQDamageMult) * 100f)}%")}, попадание в голову наносит {DescriptionBlocks.Accent($"×{DescriptionBlocks.Num(BillyTalents.FirstPersonHeadshotMult, "0.##")}")} урона. Общая дальность с W отмечена кругом на земле.")
                    .ToString();
            }
            float primaryDisplayMult = BillyTalents.HasQuickdraw(u)
                ? primaryMult * BillyTalents.QuickdrawQDamageMult
                : primaryMult;
            var b = DescriptionBlocks.Create()
                .Summary("Векторный пробивающий выстрел в выбранную точку с управляемым первым рикошетом по заданному направлению. Ускоряет разворот Билли после выстрела.")
                .Stat("Урон (основной)", BillyDamageStr(u, primaryDisplayMult))
                .Stat("Урон (рикошет)", BillyDamageStr(u, ricochetMult))
                .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} {DescriptionBlocks.Muted($"· первый рикошет {DescriptionBlocks.Num(q.RicochetRange, "0")}")}")
                .Stat("Быстрый разворот", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(q.QuickTurnPct, "0")}%")} скорости поворота на {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.QuickTurnDuration, "0.#"))}")
                .Stat("Усиление (D)", $"тратит {DescriptionBlocks.Val("1")} патрон · при попадании первого рикошета пуля автоматически отскакивает ещё до {DescriptionBlocks.Val(q.DExtraRicochets.ToString())} раз по ближайшим видимым врагам в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(q.AutoRicochetRange, "0"))}");
            if (BillyTalents.HasQuickdraw(u))
            {
                float stanceMult = primaryMult * BillyTalents.QuickdrawStanceQDamageMult;
                int stancePct = Mathf.RoundToInt(BillyTalents.QuickdrawStanceQDamageMult * 100f);
                int qPenaltyPct = Mathf.RoundToInt((1f - BillyTalents.QuickdrawQDamageMult) * 100f);
                b.Talent("red", "БЫСТРАЯ РУКА",
                    $"Подготовка полностью убрана {DescriptionBlocks.Guard("(0\u00A0с)")}, урон Q и рикошетов снижен на {DescriptionBlocks.Ctrl($"{qPenaltyPct}%")}. При входе в огневую стойку от направленного E Q мгновенно перезаряжается; в стойке (до {DescriptionBlocks.Val($"{BillyTalents.QuickdrawStanceMaxShots} выстрелов")}) имеет перезарядку {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.QuickdrawStanceQCooldown, "0.##"))}, боевой уровень {DescriptionBlocks.Ctrl("LVL 0")}, летит прямо без рикошета, не тратит патроны (D) и наносит {DescriptionBlocks.Ctrl($"{stancePct}%")} от базового урона Q ({BillyDamageStr(u, stanceMult)}).");
            }
            return b.ToString();
        }

        static readonly AbilityVisual BillyW = new AbilityVisual
        {
            Icon = "Hud/billy_triple_shot",
            Title = "Осколочный выстрел",
            Clip = "triple_shot",
            Rate = 1.0f,
            CastFadeIn = 0.05f,
            Tail = 0.24f,
            PlayOutRate = 1.0f,
            Shake = 4.8f,
            ShakeSeconds = 0.16f,
            Describe = a => DescribeBillyW(a, null),
            DescribeWithUnit = DescribeBillyW,
        };

        static string DescribeBillyW(Ability a, Unit u)
        {
            if (!(a is Core.BillyW w)) return null;
            float range = w.EffectiveRange(u);
            float primaryMult = w.EffectiveAgiMult(u);
            float pelletMult = w.EffectivePelletAgiMult(u);
            float dMaxHpPct = w.EffectiveDMaxHpPct(u);
            float dStun = w.EffectiveDStunPerPellet(u);
            bool fp = BillyTalents.HasFirstPerson(u);
            bool qd = BillyTalents.HasQuickdraw(u);
            var b = DescriptionBlocks.Create()
                .Summary(fp
                    ? "Быстрый выстрел крупной пулей по прицелу: раскалывается при попадании во врага, стену, объект или в выбранную точку на веер из 6 усиленных дробинок."
                    : "Векторный выстрел крупной пулей, которая раскалывается в выбранной точке на земле либо при столкновении со зданием, стеной или объектом на веер из 6 видимых дробинок.")
                .Stat("Основная пуля", BillyDamageStr(u, primaryMult))
                .Stat("Дробинки", $"{DescriptionBlocks.Val($"{w.PelletCount} шт.")} в конусе {DescriptionBlocks.Val($"{DescriptionBlocks.Num(w.SpreadAngle, "0")}°")} · {BillyDamageStr(u, pelletMult)} за дробинку {DescriptionBlocks.Muted($"(до {w.MaxHits} попаданий по одной цели)")}")
                .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} {DescriptionBlocks.Muted($"· полёт дробинок {DescriptionBlocks.Num(w.PelletRange, "0")}")}")
                .Stat("Замедление", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(w.SlowPct, "0")}%")} скорости передвижения за дробинку {DescriptionBlocks.Muted($"(до {w.SlowMaxStacks} зарядов · {DescriptionBlocks.Sec(w.SlowDuration, "0.#")})")}")
                .Stat(fp ? "Усиление (всегда бесплатно)" : "Усиление (D)",
                    $"{(fp ? "не тратит патрон" : $"тратит {DescriptionBlocks.Val("1")} патрон")} · каждая попавшая дробинка добавляет {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(dMaxHpPct, "0.##")}%")} от макс. здоровья цели маг. уроном и оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(dStun, "0.##"))} {DescriptionBlocks.Muted($"(суммируется до {DescriptionBlocks.Sec(dStun * w.MaxHits, "0.##")})")}");
            if (fp)
                b.Talent("red", "ГЛАЗАМИ СТРЕЛКА",
                    $"Подготовка ускорена до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BillyTalents.FirstPersonWCastTime, "0.##"))}, урон дополнительно снижен на {DescriptionBlocks.Ctrl("20%")}; не расходует патрон, имеет общую с Q дальность (круг на земле) и мгновенно раскалывается при прямом попадании во врага.");
            if (qd)
                b.Talent("red", "БЫСТРАЯ РУКА",
                    $"Подготовка полностью убрана {DescriptionBlocks.Guard("(0\u00A0с)")}, скорость основной пули повышена на {DescriptionBlocks.Guard($"+{Mathf.RoundToInt((BillyTalents.QuickdrawWSpeedMult - 1f) * 100f)}%")} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(w.Speed, "0")} → {DescriptionBlocks.Num(w.EffectiveSpeed(u), "0")})")}, урон снижен на {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt((1f - BillyTalents.QuickdrawWDamageMult) * 100f)}%")}, а оглушение усиленных дробинок (D) — до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BillyTalents.QuickdrawWDStunPerPellet, "0.##"))} за попадание {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(BillyTalents.QuickdrawWDStunPerPellet * w.MaxHits, "0.##")})")}.");
            return b.ToString();
        }

        static readonly AbilityVisual BillyE = new AbilityVisual
        {
            Icon = "Hud/billy_skedaddle",
            Title = "Отскок",
            Clip = "skedaddle",
            Rate = 1.15f,
            CastFadeIn = 0.05f,
            DashClip = "skedaddle",
            DashContinuesClip = true,
            DashRate = 1.10f,
            RecoveryLock = 0.08f,
            RecoveryRate = 1.0f,
            PlayOutRate = 1.0f,
            Shake = 3.2f,
            ShakeSeconds = 0.12f,
            Describe = a => DescribeBillyE(a, null),
            DescribeWithUnit = DescribeBillyE,
        };

        static string DescribeBillyE(Ability a, Unit u)
        {
            if (!(a is Core.BillyE e)) return null;
            bool hasEscape = BillyTalents.HasEscapeArt(u);
            int dashShieldLevel = e.EffectiveDashDefenseLevel(u);
            float buffDur = e.EffectiveBuffDuration(u);
            float bonusAgi = e.EffectiveBonusAgi(u);
            var b = DescriptionBlocks.Create()
                .Summary(hasEscape
                    ? "Быстрый отскок назад от курсора сквозь препятствия, усиливающий дальность стрельбы, обзор и Ловкость Билли."
                    : "Быстрый отскок назад от курсора, усиливающий дальность стрельбы, обзор и Ловкость Билли.")
                .Stat("Отскок", hasEscape
                    ? $"дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(e.DashDistance, "0"))} {DescriptionBlocks.Guard("(проходит сквозь стены)")}"
                    : $"дистанция {DescriptionBlocks.Val(DescriptionBlocks.Num(e.DashDistance, "0"))} {DescriptionBlocks.Muted("(останавливается о стены)")}")
                .Stat("Усиление после отскока", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(e.BonusRange, "0")}")} дальности Q и W · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(e.BonusVision, "0")}")} обзора · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(bonusAgi, "0")}")} ЛОВ на {DescriptionBlocks.Val(DescriptionBlocks.Sec(buffDur, "0.#"))} {DescriptionBlocks.Muted("(не развеивается)")}")
                .Stat("Усиление (D)", $"тратит {DescriptionBlocks.Val("1")} патрон и выпускает {DescriptionBlocks.Val($"{e.BulletCount}")} пули веером к курсору на {DescriptionBlocks.Val(DescriptionBlocks.Num(e.BulletRange, "0"))}: {BillyDamageStr(u, e.BulletAgiMult)} за пулю");
            if (dashShieldLevel > 0)
                b.Talent("white", "ЗАЩИТНЫЙ ОТСКОК",
                    $"Во время отскока назад Билли защищён круговым щитом {DescriptionBlocks.Guard($"LVL {dashShieldLevel}")} {DescriptionBlocks.Muted("(360°)")}.");
            if (hasEscape)
                b.TalentPoints("yellow", "ИСКУССТВО ПОБЕГА", "Hud/billy_skedaddle",
                    $"Отскок проходит сквозь стены и препятствия; попадание пулей усиленного E ограничивает обзор врага до {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(BillyTalents.EscapeArtVisionCap, "0"))} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.EscapeArtBlindDuration, "0.#"))}.");
            if (BillyTalents.HasFirstPerson(u))
                b.Talent("red", "ГЛАЗАМИ СТРЕЛКА",
                    "Рывок направлен по зажатым клавишам WASD (либо назад, если стоите на месте), а веер из 3 пуль всегда летит в противоположную от рывка сторону.");
            if (BillyTalents.HasQuickdraw(u))
                b.Talent("red", "БЫСТРАЯ РУКА",
                    $"Можно применить прямо на врага в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(BillyTalents.QuickdrawETargetRange, "0"))} {DescriptionBlocks.Muted("(область видна кругом, цель под курсором подсвечивается золотом и прицелом)")}: Билли отскакивает от цели и встаёт в огневую стойку на {DescriptionBlocks.Val($"{BillyTalents.QuickdrawStanceMaxShots} выстрелов")} {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(BillyTalents.QuickdrawStanceMaxDuration, "0.#")})")}, мгновенно перезаряжая Q. В стойке Q имеет перезарядку {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.QuickdrawStanceQCooldown, "0.##"))}, боевой уровень {DescriptionBlocks.Ctrl("LVL 0")}, летит прямо без рикошета, не тратит патроны (D) и наносит {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt(BillyTalents.QuickdrawStanceQDamageMult * 100f)}%")} от базового урона Q (выход — после {BillyTalents.QuickdrawStanceMaxShots}-го выстрела, движением, остановкой, контролем или R / T / G). Применение в землю работает как обычный отскок без стойки.");
            return b.ToString();
        }

        static readonly AbilityVisual BillyR = new AbilityVisual
        {
            Icon = "Hud/billy_highnoon",
            Title = "Полдень",
            Clip = "highnoon_draw",
            Rate = 1.0f,
            CastFadeIn = 0.05f,
            Shake = 6.0f,
            ShakeSeconds = 0.20f,
            Describe = a => DescribeBillyR(a, null),
            DescribeWithUnit = DescribeBillyR,
        };

        static string DescribeBillyR(Ability a, Unit u)
        {
            if (!(a is Core.BillyR r)) return null;
            float agiMult = r.EffectiveAgiMult(u);
            float purePct = r.EffectiveDPurePct(u);
            float minDmg = BillyScaled(u, agiMult);
            float maxDmg = minDmg * r.MaxDamageMult;
            bool qd = BillyTalents.HasQuickdraw(u);
            var b = DescriptionBlocks.Create()
                .Summary("Удерживает прицел до 2 с в сужающемся конусе с беспрепятственным обзором, отмечая видимых врагов. В момент завершения или раннего спуска (любым приказом после 0.3 с) фиксирует цели внутри текущего конуса и даёт по ним мгновенный залп слева направо.")
                .Stat("Конус прицела", $"длина {DescriptionBlocks.Val(DescriptionBlocks.Num(r.Radius, "0"))} · угол {DescriptionBlocks.Val($"{DescriptionBlocks.Num(r.StartAngle, "0")}° → {DescriptionBlocks.Num(r.EndAngle, "0")}°")} · залп достаёт до {DescriptionBlocks.Val(DescriptionBlocks.Num(r.MaxRange, "0"))}")
                .Stat("Урон (1 → макс. метки)", $"{DescriptionBlocks.Damage(minDmg, $"{DescriptionBlocks.Num(agiMult, "0.##")} × ЛОВ", isPure: false)} → {DescriptionBlocks.Damage(maxDmg, $"×{DescriptionBlocks.Num(r.MaxDamageMult, "0.#")}", isPure: false)}")
                .Stat("Усиление (D)", $"тратит {DescriptionBlocks.Val("1")} патрон за цель: переводит {DescriptionBlocks.Val($"{DescriptionBlocks.Num(purePct, "0")}%")} урона в чистый и замедляет на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(r.DSlowPct, "0")}%")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(r.DSlowDuration, "0.#"))}")
                .Note(qd
                    ? "Сильное оглушение, безмолвие или гибель прерывают подготовку без залпа."
                    : "Оглушение, безмолвие или гибель прерывают подготовку без залпа.");
            if (qd)
                b.Talent("red", "БЫСТРАЯ РУКА",
                    "Подготовка и удержание «Полдня» не сбиваются обычным оглушением (во время оглушения залп нельзя спустить досрочно, но он выстрелит по завершении).");
            return b.ToString();
        }

        static readonly AbilityVisual BillyT = new AbilityVisual
        {
            Icon = "Hud/billy_t",
            Title = "Громовержец",
            Clip = "highnoon_draw",
            Rate = 1.0f,
            CastFadeIn = 0.05f,
            Shake = 7.5f,
            ShakeSeconds = 0.24f,
            Describe = a => DescribeBillyT(a, null),
            DescribeWithUnit = DescribeBillyT,
        };

        static string DescribeBillyT(Ability a, Unit u)
        {
            if (!(a is Core.BillyT t)) return null;
            return DescriptionBlocks.Create()
                .Summary("Открывается жёлтым талантом «Громовержец». Встаёт в стойку засады, разворачивая узкий синий конус с беспрепятственным обзором. При применении вражеским героем любой способности внутри конуса (включая невидимых и неуязвимых) выпускает очередь из 3 самонаводящихся выстрелов, пробивающих неуязвимость.")
                .Stat("Засада", $"длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.AmbushDuration, "0.#"))} · конус {DescriptionBlocks.Val($"{DescriptionBlocks.Num(t.ConeAngle, "0")}°")} до {DescriptionBlocks.Val(DescriptionBlocks.Num(t.MaxRange, "0"))} {DescriptionBlocks.Muted($"(растёт за {DescriptionBlocks.Sec(t.GrowTime, "0.#")})")}")
                .Stat("Очередь", $"{DescriptionBlocks.Val($"{t.ShotCount}")} выстрела: {BillyDamageStr(u, t.ShotAgiMult)} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(t.StunDuration, "0.##"))} за пулю")
                .Stat("Метка Громовержца", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(t.MrReductionPct, "0.#")}%")} сопротивления магии за попадание {DescriptionBlocks.Muted($"(до −{DescriptionBlocks.Num(t.MrReductionPct * t.ShotCount, "0.#")}%)")}, раскрытие в тумане войны (не развеивается) и замедление {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(t.SlowPct, "0")}%")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.MarkDuration, "0.#"))}")
                .Note("Стойка не сбивается оглушением и безмолвием; отменяется собственным приказом после 0.3 с.")
                .ToString();
        }

        static readonly AbilityVisual BillyCombo = new AbilityVisual
        {
            Icon = "Hud/billy_g",
            Title = "Шесть выстрелов",
            Clip = "highnoon_draw",
            Rate = 1.4f,
            Shake = 5.0f,
            ShakeSeconds = 0.16f,
            Describe = a => DescribeBillyCombo(a, null),
            DescribeWithUnit = DescribeBillyCombo,
        };

        static string DescribeBillyCombo(Ability a, Unit u)
        {
            if (!(a is Core.BillyCombo g)) return null;
            float closeMult = g.CloseRangeDamageMult;
            int closePct = Mathf.RoundToInt(closeMult * 100f);
            float baseRaw = BillyScaled(u, g.AgiMult);
            float closeBodyRaw = baseRaw * closeMult;
            float headRaw = baseRaw * g.HeadshotMult;
            float closeHeadRaw = headRaw * closeMult;
            float finalRaw = baseRaw * g.FinalShotMult;
            float closeFinalRaw = finalRaw * closeMult;
            float finalHeadRaw = finalRaw * g.HeadshotMult;
            float closeFinalHeadRaw = finalHeadRaw * closeMult;
            string bodyFormula = $"{DescriptionBlocks.Num(g.AgiMult * closeMult, "0.##")}–{DescriptionBlocks.Num(g.AgiMult, "0.##")} × ЛОВ";
            string headFormula = $"{DescriptionBlocks.Num(g.AgiMult * g.HeadshotMult * closeMult, "0.##")}–{DescriptionBlocks.Num(g.AgiMult * g.HeadshotMult, "0.##")} × ЛОВ";
            string finalBodyFormula = $"×{DescriptionBlocks.Num(g.FinalShotMult, "0.#")}";
            string finalHeadFormula = $"×{DescriptionBlocks.Num(g.FinalShotMult * g.HeadshotMult, "0.##")}";
            return DescriptionBlocks.Create()
                .Summary("Отпрыгивает назад, полностью перезаряжает револьвер и переводит камеру в прицел от первого лица, раскрывая всех врагов сквозь стены и туман войны. Позволяет сделать до 6 сквозных выстрелов через всю карту с учётом высоты — урон растёт с расстоянием от ближнего боя до снайперской дистанции, попадания в голову наносят критический урон и оглушают только издалека.")
                .Stat("Отскок и стойка", $"отскок назад {DescriptionBlocks.Val(DescriptionBlocks.Num(g.LeapDistance, "0"))} · до {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.AimDuration, "0.#"))} в прицеле {DescriptionBlocks.Muted("(перезаряжает барабан на 6 патронов)")}")
                .Stat("Выстрелы (Q / ЛКМ)", $"до {DescriptionBlocks.Val($"{g.MaxShots} выстрелов")} · задержка {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.ShotCooldown, "0.##"))} · дальность {DescriptionBlocks.Val("глобальная")} {DescriptionBlocks.Muted("(пробивают стены и цели)")}")
                .Stat("Разгон с дистанцией", $"урон {DescriptionBlocks.Val($"{closePct}% → 100%")} на расстоянии {DescriptionBlocks.Val($"{DescriptionBlocks.Num(g.CloseRangeDist, "0")} → {DescriptionBlocks.Num(g.FullRangeDist, "0")}")}")
                .Stat("В корпус (1–5-й)", $"{DescriptionBlocks.DamageRange(closeBodyRaw, baseRaw, bodyFormula, isPure: false)} {DescriptionBlocks.Muted("· без оглушения")}")
                .Stat("В голову (1–5-й)", $"{DescriptionBlocks.DamageRange(closeHeadRaw, headRaw, headFormula, isPure: false)} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.HeadshotStun, "0.##"))} только с расстояния {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(g.StunMinRange, "0")}")} {DescriptionBlocks.Muted($"(не чаще раза в {DescriptionBlocks.Sec(g.StunTargetCooldown, "0.#")} по одной цели)")}")
                .Stat("6-й выстрел", $"{DescriptionBlocks.DamageRange(closeFinalRaw, finalRaw, finalBodyFormula, isPure: false)} в корпус · {DescriptionBlocks.DamageRange(closeFinalHeadRaw, finalHeadRaw, finalHeadFormula, isPure: false)} в голову")
                .Note("В раундовом режиме требуется реликвия THE THUNDERER (1 раз за раунд). Не сбивается обычным оглушением и отбрасыванием — прерывается только сильным оглушением (например, комбо), гибелью или отменой (ПКМ / S) после 0.35 с.")
                .ToString();
        }

        static readonly AbilityVisual BillyComboShot = new AbilityVisual
        {
            Icon = "Hud/billy_trickshot",
            Title = "Выстрел из прицела",
            Describe = a => a is Core.BillyComboShot s ? DescribeBillyCombo(s.Owner, null) : null,
            DescribeWithUnit = (a, u) => a is Core.BillyComboShot s ? DescribeBillyCombo(s.Owner, u) : null,
        };
    }
}
