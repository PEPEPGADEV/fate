using System;
using System.Collections.Generic;
using System.Globalization;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        public const string SealQPreviewEffect = "particles/main/masters/q_seal_fadein.vpcf";
        public const string SealQWEffect = "particles/main/masters/q_w_seal.vpcf";
        public const string SealEEffect = "particles/main/masters/e_seal_release.vpcf";
        public const string SealDEffect = "particles/valve/abaddon/abaddon_death_coil_explosion.vpcf";

        // WC3 Command Seals W (Trig_F2_W / A060) & E (Trig_F2_E / A064) effects from jo_fbt.
        public const string SealWDepartEffect = "war3mapimported/huifuhudun_shousun.mdx";
        public const string SealWArriveEffect = "war3mapimported/funengfuhuo.mdx";
        public const string SealEBurstRingEffect = "war3mapimported/[spell]robinwolveshunting.mdx";
        public const string SealEBurstLevelUpEffect = "war3mapimported/[spell]levelaup.mdx";
        public const string SealEBurstShockEffect = "war3mapimported/afb_satomirentaro_kuding.mdx";
        public const string SealEBurstPortalEffect = "war3mapimported/[spell]townportal2.mdx";
        public const string SealEHitChestEffect = "war3mapimported/qqqqqr.mdx";

        public const string KiritsuguDashEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_dash.vpcf";
        public const string KiritsuguBulletStartEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet_start.vpcf";
        public const string KiritsuguBulletEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf";
        public const string KiritsuguHitEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_hit_main.vpcf";
        public const string KiritsuguMarkEffect = "particles/main/masters/kiritsugu/kiritsugu_f/phantom_assassin_mark_overhead.vpcf";

        public const string RinShotStartEffect = "particles/main/masters/rin/rin_f/rin_projectile_start.vpcf";
        public const string RinShotEffect = "particles/main/masters/rin/rin_f/rin_projectile.vpcf";
        public const string RinStoneEffect = "particles/main/masters/rin/rin_f/rin_explosion_explode_cracker_intact.vpcf";

        public const string IlyaCastEffect = "particles/main/masters/ilyasviel/ilyasviel_f/illya_buff_v2.vpcf";
        public const string IlyaCompleteEffect = "particles/units/heroes/hero_obsidian_destroyer/obsidian_destroyer_loadout.vpcf";
        public const string HeraclesAppearEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_fire_appereance.vpcf";
        public const string HeraclesRoarEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_roar.vpcf";

        // WC3 Heracles E (Trig_YR_E / Trig_YR_E_Duang) -> E-W (Trig_YR_W2_Duang) effects.
        public const string HeraclesDashDustEffect = "war3mapimported/dustwindfaster3.mdx";
        public const string HeraclesDashBurstEffect = "war3mapimported/cf.mdx";
        public const string HeraclesDashWaveEffect = "war3mapimported/chongfeng2.mdx";
        public const string HeraclesDashRingEffect = "war3mapimported/white-qiquan.mdx";
        public const string HeraclesDragDustEffect = "abilities/weapons/ancientprotectormissile/ancientprotectormissile.mdx";
        public const string HeraclesHitChestEffect = "war3mapimported/qqqqq.mdx";
        public const string HeraclesSlamCrackEffect = "war3mapimported/fbt-dilie2.mdx";
        public const string HeraclesSlamSandyCrackEffect = "war3mapimported/chushou_by_wood_effect_earth_sandycrack_2.mdx";
        public const string HeraclesFollowupRingEffect = "war3mapimported/sprint_cast_base.mdx";
        public const string HeraclesFollowupCraterEffect = "war3mapimported/fbt-dilie3.mdx";

        public const string LenDashEffect = "particles/main/masters/len/len_f/len_dash.vpcf";
        public const string LenSweepEffect = "particles/main/masters/len/len_f/ursa_fury_sweep_right.vpcf";
        public const string LenCloneEffect = "particles/main/masters/len/len_f/len_clone.vpcf";
        public const string LenHitImpulseEffect = "particles/main/vfx/vfx_hit_impulse.vpcf";
        public const string LenSleepOrbEffect = "war3mapimported/tx_paomo1.mdx";
        public const string LenSleepBubbleEffect = "war3mapimported/tx_paomo2.mdx";
        public const string LenSleepCastEffect = "war3mapimported/tx_paomo2213.mdx";
        public const string LenSleepHitEffect = "abilities/spells/undead/sleep/sleepspecialart.mdx";
        public const string LenSleepMarkEffect = "abilities/spells/undead/sleep/sleeptarget.mdx";
        public const string LenMirrorShatterEffect = "war3mapimported/deathanimve.mdx";
        public const string LenCrystalNovaEffect = "war3mapimported/sb.mdx";

        public const string ShiroCastEffect = "particles/main/masters/shiro/shiro_f/shirou_f_main.vpcf";
        public const string ShiroCaliburnImpactEffect = "war3mapimported/vespa_thrust_impact_yellow.mdx";
        public const string ShiroCaliburnWaveEffect = "war3mapimported/vespa_hwando_slash_wave.mdx";
        public const string ShiroCaliburnBurstEffect = "war3mapimported/vespa_f_strike_yellow.mdx";
        public const string ShiroCaliburnTremorEffect = "war3mapimported/vespa_tremor_burst_yellow.mdx";
        public const string ShiroCaliburnCracksEffect = "particles/custom/vespa/units/heroes/hero_elder_titan/elder_titan_echo_stomp_cracks.vpcf";
        public const string ShiroAvalonSphereEffect = "particles/custom/vespa/zlodemon/immunity_sphere_buff_red.vpcf";
        public const string ShiroAvalonActivateEffect = "war3mapimported/vespa_hwando_d_spin_yellow.mdx";
        public const string ShiroNineLivesDashEffect = "war3mapimported/li_shuwen_q_dash.mdx";
        public const string ShiroNineLivesSlashEffect = "war3mapimported/vespa_white_dash_slash.mdx";
        public const string ShiroNineLivesFinisherBurstEffect = "war3mapimported/kuriyamaq.mdx";
        public const string ShiroNineLivesFinisherCrackEffect = "war3mapimported/fbt-dilie2.mdx";
        public const string ShiroNineLivesFinisherRingEffect = "war3mapimported/white-qiquan.mdx";
        public const string ShiroAzothCutEffect = "war3mapimported/zhanji-blue-shu.mdx";
        public const string ShiroAzothDispelEffect = "particles/main/masters/e_seal_release.vpcf";
        public const string ShiroAzothShatterEffect = "war3mapimported/huifuhudun_shousun.mdx";

        static string FormatMasterGold(int gold) =>
            gold.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');

        static readonly AbilityVisual SealQ = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_1",
            Title = "Отложенный возврат",
            DescribeWithUnit = DescribeSealQ,
        };

        static string DescribeSealQ(Ability a, Unit u)
        {
            if (!(a is SealDelayedTeleport q)) return null;
            bool empowered = u?.MasterEmpowered == true;
            var b = DescriptionBlocks.Create()
                .Summary("Помечает выбранную точку и после задержки переносит туда героя.")
                .Stat("Задержка", DescriptionBlocks.Val(DescriptionBlocks.Sec(q.Delay, "0.#")))
                .Stat("Дальность", empowered
                    ? DescriptionBlocks.Guard("вся карта")
                    : $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(q.MaxDistance, "0"))}");
            if (empowered)
                b.Stat("Стоимость", $"{DescriptionBlocks.Guard("бесплатно")} {DescriptionBlocks.Muted("(Осколок наполнения)")}");
            return b.Note("Оглушение героя во время задержки отменяет перенос.").ToString();
        }

        static readonly AbilityVisual SealW = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_2",
            Title = "Короткий перенос",
            RejectReason = (_, own, _, _) => own.IsTeleportLocked ? "ПЕРЕНОС ЗАПРЕЩЁН"
                : own.IsAnchored || own.IsComboProtected ? "ГЕРОЙ ЗАКРЕПЛЁН" : null,
            DescribeWithUnit = DescribeSealW,
        };

        static string DescribeSealW(Ability a, Unit u)
        {
            if (!(a is SealShortTeleport w)) return null;
            bool empowered = u?.MasterEmpowered == true;
            float dist = w.RangeHintFor(u);
            var b = DescriptionBlocks.Create()
                .Summary("Мгновенно снимает с героя ослабления, прерывает его текущее действие и переносит в сторону курсора.")
                .Stat("Развеивание", empowered
                    ? $"{DescriptionBlocks.Guard("сильное")} {DescriptionBlocks.Muted("(все ослабления и метки)")}"
                    : $"{DescriptionBlocks.Guard("обычное")} {DescriptionBlocks.Muted("(оглушение, замедления)")}")
                .Stat("Дальность", $"до {(empowered ? DescriptionBlocks.Guard(DescriptionBlocks.Num(dist, "0")) : DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0")))}");
            if (empowered)
                b.Stat("Стоимость", $"{DescriptionBlocks.Guard("бесплатно")} {DescriptionBlocks.Muted("(Осколок наполнения)")}");
            return b.Note("Работает при оглушении героя. Недоступно, если герой закреплён, защищён комбо или перенос запрещён.").ToString();
        }

        static readonly AbilityVisual SealE = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_3",
            Title = "Всплеск восстановления",
            DescribeWithUnit = DescribeSealE,
        };

        static string DescribeSealE(Ability a, Unit u)
        {
            if (!(a is SealRecoveryBurst e)) return null;
            bool empowered = u?.MasterEmpowered == true;
            float mult = empowered ? 2f : 1f;
            return DescriptionBlocks.Create()
                .Summary("Снимает ослабления с героя, восстанавливает здоровье, усиливает все атрибуты и отбрасывает ближайших врагов.")
                .Stat("Развеивание", empowered
                    ? $"{DescriptionBlocks.Guard("сильное")} {DescriptionBlocks.Muted("(все ослабления и метки)")}"
                    : $"{DescriptionBlocks.Guard("обычное")} {DescriptionBlocks.Muted("(оглушение, замедления)")}")
                .Stat("Лечение", $"{DescriptionBlocks.Guard($"{DescriptionBlocks.Num(e.MissingHealthPct * mult, "0")}%")} недостающего здоровья")
                .Stat("Атрибуты", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(e.StatBonus * mult, "0")}")} ко всем на {DescriptionBlocks.Val(DescriptionBlocks.Sec(e.StatDuration, "0.#"))}")
                .Stat("Волна вокруг", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Radius, "0"))} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.StunDuration, "0.##"))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(e.KnockbackDistance, "0"))}")
                .Note("Можно применять, пока герой оглушён.")
                .ToString();
        }

        static readonly AbilityVisual SealD = new AbilityVisual
        {
            Icon = "Hud/master_intervention",
            Title = "Защита печати",
            DescribeWithUnit = DescribeSealD,
        };

        static string DescribeSealD(Ability a, Unit u)
        {
            if (!(a is SealProtection d)) return null;
            bool empowered = u?.MasterEmpowered == true;
            float dur = d.Duration * (empowered ? 2f : 1f);
            return DescriptionBlocks.Create()
                .Summary("Дарует герою полную неуязвимость и скрывает его полоску здоровья.")
                .Stat("Длительность", empowered
                    ? DescriptionBlocks.Guard(DescriptionBlocks.Sec(dur, "0.##"))
                    : DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0.##")))
                .Note("Можно применять, пока герой оглушён.")
                .ToString();
        }

        static readonly AbilityVisual ManaRestore = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_4",
            Title = "Цикл Командных Печатей",
            DescribeWithUnit = (a, _) => DescriptionBlocks.Create()
                .Summary("Регулярно восстанавливает Командные Печати Мастера.")
                .Stat("Восстановление", $"{DescriptionBlocks.Guard("+1 печать")} каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(a.Cooldown, "0"))} {DescriptionBlocks.Muted("(по часам героя)")}")
                .Note("Не ускоряется режимом WTF.")
                .ToString(),
        };

        static readonly AbilityVisual KiritsuguProvision = new AbilityVisual
        {
            Icon = "Hud/kiritsugu_passive",
            Title = "Подготовка Кирицугу",
            DescribeWithUnit = DescribeKiritsuguProvision,
        };

        static string DescribeKiritsuguProvision(Ability a, Unit u)
        {
            var b = DescriptionBlocks.Create()
                .Summary("Усиливает экономику героя и приносит дополнительный осколок Святого Грааля в середине матча.")
                .Stat("Печати", $"{DescriptionBlocks.Val($"{MasterCore.DefaultMaxMana(Loadouts.Kiritsugu)}")} макс. {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Val($"1 / {DescriptionBlocks.Sec(MasterCore.ManaInterval(Loadouts.Kiritsugu), "0")}")}")
                .Stat("Золото", $"{DescriptionBlocks.Guard("+25%")} ко всему получаемому золоту {DescriptionBlocks.Muted("(3 125 вместо 2 500 за раунд · +1 250 вместо +1 000 за победу)")}")
                .Stat("Святой Грааль", $"{DescriptionBlocks.Accent("2 осколка")} в 6-м раунде {DescriptionBlocks.Muted("(вместо 1)")}");
            if (u?.MasterUpgraded == true)
            {
                b.Stat("Убийство врага", $"{DescriptionBlocks.Guard($"+{KiritsuguShot.KillGoldBonus:N0}".Replace(',', ' '))} золота {DescriptionBlocks.Muted("герою за убийство вражеского Слуги")}")
                 .Talent("yellow", "ЧЁРНЫЙ РЫНОК · КЛИК ПО ИКОНКЕ",
                    $"Открывает аукцион редких предметов каждый раунд ({DescriptionBlocks.Val(DescriptionBlocks.Sec(BlackMarketState.AuctionDuration, "0"))}, до {DescriptionBlocks.Val($"{BlackMarketState.MaxLots}")} лотов, шаг ставки {DescriptionBlocks.Val($"{BlackMarketState.BidStep}")} золота).",
                    "Hud/kiritsugu_passive");
            }
            return b.ToString();
        }

        static readonly AbilityVisual RinProvision = new AbilityVisual
        {
            Icon = "Hud/rin_passive",
            Title = "Подготовка Рин",
            DescribeWithUnit = DescribeRinProvision,
        };

        static string DescribeRinProvision(Ability a, Unit u)
        {
            var b = DescriptionBlocks.Create()
                .Summary("Увеличивает запас Командных Печатей и дарует герою особый предмет — Меч Зельретча.")
                .Stat("Печати", $"{DescriptionBlocks.Val($"{MasterCore.DefaultMaxMana(Loadouts.Rin)}")} макс. {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Val($"1 / {DescriptionBlocks.Sec(MasterCore.ManaInterval(Loadouts.Rin), "0")}")}");
            if (u?.MasterUpgraded == true)
            {
                bool off = a is MasterProvisionPassive mp && mp.DisableZelretchComboRefresh;
                b.Talent("yellow", "ПЕРЕКЛЮЧАТЕЛЬ МЕЧА ЗЕЛЬРЕТЧА · КЛИК",
                    off
                        ? $"Обновление комбо G: {DescriptionBlocks.Ctrl("ВЫКЛ")} {DescriptionBlocks.Muted("(комбо G не сбрасывается и не удлиняет перезарядку меча)")}."
                        : $"Обновление комбо G: {DescriptionBlocks.Guard("ВКЛ")} {DescriptionBlocks.Muted("(Меч Зельретча сбрасывает также комбо G)")}.",
                    "Hud/item_zelretch_sword");
            }
            return b.ToString();
        }

        static readonly AbilityVisual IlyaProvision = new AbilityVisual
        {
            Icon = "Hud/iliya_passive",
            Title = "Подготовка Иллии",
            Describe = _ => DescriptionBlocks.Create()
                .Summary("Даёт наибольший запас Командных Печатей и вдвое ускоряет их восстановление и перезарядку.")
                .Stat("Печати", $"{DescriptionBlocks.Guard($"{MasterCore.DefaultMaxMana(Loadouts.Ilyasviel)}")} макс. {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard($"1 / {DescriptionBlocks.Sec(MasterCore.ManaInterval(Loadouts.Ilyasviel), "0")}")}")
                .Stat("Общие печати", $"{DescriptionBlocks.Guard("−50%")} перезарядки общих печатей (Q / W / E / D)")
                .ToString(),
        };

        static readonly AbilityVisual LenProvision = new AbilityVisual
        {
            Icon = "Hud/len_passive",
            Title = "Подготовка Лен",
            DescribeWithUnit = DescribeLenProvision,
        };

        static readonly AbilityVisual DarkSakuraProvision = new AbilityVisual
        {
            Icon = "Hud/dark_sakura_passive",
            Title = "Подготовка Тёмной Сакуры",
            DescribeWithWorld = DescribeDarkSakuraProvision,
        };

        static string SakuraCountPhrase(int count) =>
            count % 10 == 1 && count % 100 != 11 ? $"{count} Сакуре" : $"{count} Сакурах";

        static string DescribeDarkSakuraProvision(Ability a, Simulation sim, Unit u)
        {
            int baseMax = MasterCore.DefaultMaxMana(Loadouts.DarkSakura);
            int devoured = u != null ? (MasterCoreAbility.Of(u)?.DevouredGrailShards ?? 0) : 0;
            var angra = sim?.Rounds.AngraMainyu;
            bool inMatch = sim != null;
            int sakuraCount = inMatch ? Math.Max(1, sim.CountDarkSakurasInMatch()) : 1;
            int stage = angra?.SakuraStage ?? AngraMainyuEventState.InitialStage;
            int stageBonus = AngraMainyuEventState.SealBonusForStage(stage);
            float dmg = angra?.SharedSakuraDamage ?? 0f;
            float t2 = AngraMainyuEventState.StageThresholdFor(2, sakuraCount);
            float t3 = AngraMainyuEventState.StageThresholdFor(3, sakuraCount);
            float t4 = AngraMainyuEventState.StageThresholdFor(4, sakuraCount);
            float t5 = AngraMainyuEventState.StageThresholdFor(5, sakuraCount);
            float nextThr = angra != null ? angra.NextStageThreshold : t2;
            int liveMax = u != null && u.MasterMaxMana > 0 ? u.MasterMaxMana : baseMax;
            string bonusParts = (devoured > 0 && stageBonus > 0)
                ? $"база {baseMax} + {devoured} Грааль + {stageBonus} стадии"
                : devoured > 0 ? $"база {baseMax} + {devoured} от Грааля"
                : stageBonus > 0 ? $"база {baseMax} + {stageBonus} от стадий"
                : null;
            string sealsText = !string.IsNullOrEmpty(bonusParts)
                ? $"{DescriptionBlocks.Guard($"{liveMax}")} макс. {DescriptionBlocks.Muted($"({bonusParts})")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Val($"1 / {DescriptionBlocks.Sec(MasterCore.ManaInterval(Loadouts.DarkSakura), "0")}")}"
                : $"{DescriptionBlocks.Val($"{liveMax}")} макс. {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Val($"1 / {DescriptionBlocks.Sec(MasterCore.ManaInterval(Loadouts.DarkSakura), "0")}")}";

            string stageLine = !inMatch
                ? $"{DescriptionBlocks.Val("1 / 5")} {DescriptionBlocks.Muted("(пороги зависят от числа Сакур в матче)")}"
                : stage >= AngraMainyuEventState.MaxStage
                    ? $"{DescriptionBlocks.Guard("5 / 5")} {DescriptionBlocks.Muted(AngraMainyuEventState.AutoSpawnInMatchesEnabled ? $"({dmg:N0} урона · при {SakuraCountPhrase(sakuraCount)} · Ангра Майнью пробуждён)" : $"({dmg:N0} урона · при {SakuraCountPhrase(sakuraCount)} · макс. стадия)")}"
                    : $"{DescriptionBlocks.Val($"{stage} / 5")} {DescriptionBlocks.Muted($"({dmg:N0} / {nextThr:N0} урона · при {SakuraCountPhrase(sakuraCount)})")}";

            string basePerSakura = $"{AngraMainyuEventState.StageThresholdFor(1, 1):N0} / {AngraMainyuEventState.StageThresholdFor(2, 1):N0} / {AngraMainyuEventState.StageThresholdFor(3, 1):N0} / {AngraMainyuEventState.StageThresholdFor(4, 1):N0} / {AngraMainyuEventState.StageThresholdFor(5, 1):N0}";
            string thresholdsLine = !inMatch
                ? $"Старт с 1-й стадии (0). Базовые пороги 1–5 стадий за 1 Сакуру: {DescriptionBlocks.Val("0")} / {DescriptionBlocks.Val($"{AngraMainyuEventState.StageThresholdFor(2, 1):N0}")} / {DescriptionBlocks.Val($"{AngraMainyuEventState.StageThresholdFor(3, 1):N0}")} / {DescriptionBlocks.Val($"{AngraMainyuEventState.StageThresholdFor(4, 1):N0}")} / {DescriptionBlocks.Val($"{AngraMainyuEventState.StageThresholdFor(5, 1):N0}")} урона (умножаются на число Сакур в матче). Учитываются урон игроков на Сакуре и максимальное здоровье поглощённых тел."
                : sakuraCount > 1
                    ? $"Пороги 1–5 стадий сейчас (при {SakuraCountPhrase(sakuraCount)}): {DescriptionBlocks.Val("0")} / {DescriptionBlocks.Val($"{t2:N0}")} / {DescriptionBlocks.Val($"{t3:N0}")} / {DescriptionBlocks.Val($"{t4:N0}")} / {DescriptionBlocks.Val($"{t5:N0}")} урона (база за 1 Сакуру: {basePerSakura}). Учитываются урон игроков на Сакуре и максимальное здоровье поглощённых тел."
                    : $"Пороги 1–5 стадий сейчас (при 1 Сакуре): {DescriptionBlocks.Val("0")} / {DescriptionBlocks.Val($"{t2:N0}")} / {DescriptionBlocks.Val($"{t3:N0}")} / {DescriptionBlocks.Val($"{t4:N0}")} / {DescriptionBlocks.Val($"{t5:N0}")} урона (умножаются на число Сакур в матче). Учитываются урон игроков на Сакуре и максимальное здоровье поглощённых тел.";

            string stage2Tag = inMatch ? $"2-й стадии ({t2:N0})" : "2-й стадии";
            string stage3Tag = inMatch ? $"3-й стадии ({t3:N0})" : "3-й стадии";
            string stage4Tag = inMatch ? $"4-й стадии ({t4:N0})" : "4-й стадии";
            string stage5Tag = inMatch ? $"5-й стадии ({t5:N0})" : "5-й стадии";
            var corrAb = DarkSakuraCorruption.Of(u);
            float s4EnemyCd = corrAb != null ? corrAb.Stage4Cooldown : 30f;
            float s4AllyCd = corrAb != null ? corrAb.Stage4AllyRaiseCooldown : 75f;
            var provAb = a as DarkSakuraProvisionPassive ?? DarkSakuraProvisionPassive.Of(u);
            float wormCd = provAb != null ? provAb.Cooldown : DarkSakuraProvisionPassive.DefaultWormCooldown;
            float wormDur = provAb != null ? provAb.WormDuration : DarkSakuraProvisionPassive.DefaultWormDuration;
            float wormInvuln = provAb != null ? provAb.WormInvulnDuration : DarkSakuraProvisionPassive.DefaultWormInvulnDuration;
            float wormMs = provAb != null ? provAb.WormMoveSpeed : DarkSakuraProvisionPassive.DefaultWormMoveSpeed;

            string stage5Line = AngraMainyuEventState.AutoSpawnInMatchesEnabled
                ? $"На {DescriptionBlocks.Ctrl(stage5Tag)} выдаётся {DescriptionBlocks.Guard("+2")} к максимальным печатям (всего +5), а в следующем подходящем раунде запускается особый ивент «Призыв Ангра Майнью»."
                : $"На {DescriptionBlocks.Guard(stage5Tag)} выдаётся {DescriptionBlocks.Guard("+2")} к максимальным печатям (всего +5); особый ивент «Призыв Ангра Майнью» отключён в обычных матчах и доступен в Полигоне через F10.";

            int bodies = angra?.SharedDevouredCorpses ?? 0;
            var b = DescriptionBlocks.Create()
                .Summary("Тёмная Сакура — сосуд Чёрного Грааля: поглощает осколки Грааля своего игрока и накапливает общие для всех Сакур в матче 5 стадий пробуждения от урона и поглощения тел павших Слуг.")
                .Stat("Печати", sealsText)
                .Stat("Общая стадия", stageLine)
                .Stat("Поглощено тел", $"{DescriptionBlocks.Val($"{bodies}")} {DescriptionBlocks.Muted($"({AngraMainyuEventState.Phase2RequiredDevouredBodies} — Фаза II, {AngraMainyuEventState.Phase3RequiredDevouredBodies} — Фаза III Ангра Майнью)")}")
                .Stat("Поглощено осколков", devoured > 0
                    ? $"{DescriptionBlocks.Guard($"{devoured}")} {DescriptionBlocks.Muted($"(+{devoured} к макс. печатям)")}"
                    : $"{DescriptionBlocks.Muted("0")} {DescriptionBlocks.Muted("(+1 макс. печать и +1 печать сразу за осколок)")}")
                .TalentPoints("yellow", "5 СТАДИЙ ЧЁРНОГО ГРААЛЯ (ОБЩИЕ В МАТЧЕ)", "Hud/angra_mainyu_icon",
                    thresholdsLine,
                    $"На 1-й стадии запас печатей равен {DescriptionBlocks.Val($"{baseMax}")}; стадии 2–4 навсегда дают по {DescriptionBlocks.Guard("+1")} к максимуму Командных Печатей, а 5-я стадия — {DescriptionBlocks.Guard("+2")} (до +5, всего {baseMax + 5}).",
                    $"На {DescriptionBlocks.Guard(stage2Tag)} Чёрная Тень открывает способность F — «Теневой Гигант».",
                    $"На {DescriptionBlocks.Guard(stage3Tag)} пробуждается истинный облик Тёмной Сакуры, а слот R сменяется с «Пожирания трупа» на «Осквернение Грааля» (поднятие павшего Слуги одновременно засчитывается как его поглощение).",
                    $"На {DescriptionBlocks.Guard(stage4Tag)} перезарядка «Осквернения Грааля» (R) снижается до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(s4EnemyCd, "0"))} по трупу врага и до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(s4AllyCd, "0"))} по трупу союзника; кроме того, смертельный урон по герою Сакуры не убивает его, а превращает в червя с {DescriptionBlocks.Val("1")} здоровьем на {DescriptionBlocks.Val(DescriptionBlocks.Sec(wormDur, "0.#"))} ({DescriptionBlocks.Guard($"неуязвимость {DescriptionBlocks.Sec(wormInvuln, "0.#")}")}, скорость передвижения {DescriptionBlocks.Val(DescriptionBlocks.Num(wormMs, "0"))}, перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(wormCd, "0"))}). В форме червя заблокированы применение способностей, атаки, предметы, Командные Печати и лечение; пережив длительность, герой возвращается в свой облик с {DescriptionBlocks.Val("1")} здоровьем.",
                    stage5Line,
                    "Каждый полученный игроком осколок Грааля пожирается Сакурой (+1 макс. печать и +1 печать сразу); жёлтый талант 6-го раунда герою сохраняется.");
            return b.ToString();
        }

        static readonly AbilityVisual DarkSakuraF = new AbilityVisual
        {
            Icon = "Hud/dark_sakura_f",
            Title = "Теневой Гигант",
            RejectReason = (_, own, _, _) => own.IsStunned ? "ГЕРОЙ ОГЛУШЁН" : null,
            DescribeWithWorld = DescribeDarkSakuraF,
        };

        static readonly AbilityVisual DarkSakuraR = new AbilityVisual
        {
            Icon = "Hud/dark_sakura_r",
            Title = "Осквернение Грааля",
            UnavailableStatus = "нет трупов",
            RejectReason = (sim, own, caster, ab) =>
            {
                if (sim != null && sim.Rounds.Duel.IsTriadArena) return "НЕ В ТРИУМВИРАТЕ";
                if (own != null && own.IsStunned) return "ГЕРОЙ ОГЛУШЁН";
                if (ab is DarkSakuraCorruption c && !c.HasAnyRaisableCorpse(sim, caster))
                    return "НЕТ ПОДХОДЯЩИХ ТРУПОВ";
                return null;
            },
            PointRejectReason = (sim, caster, ab, point) =>
            {
                if (!(ab is DarkSakuraCorruption c)) return null;
                var corpse = c.FindRaisableCorpseNear(sim, caster, point, out bool outOfRange);
                if (corpse != null) return null;
                return outOfRange ? "ДАЛЕКО ОТ ТРУПА" : "НАВЕДИТЕ НА ТРУП СЛУГИ";
            },
            DescribeWithWorld = DescribeDarkSakuraR,
        };

        static readonly AbilityVisual DarkSakuraDevourR = new AbilityVisual
        {
            Icon = "Hud/dark_sakura_r",
            Title = "Пожирание трупа",
            UnavailableStatus = "нет трупов",
            RejectReason = (sim, own, caster, ab) =>
            {
                if (sim != null && sim.Rounds.Duel.IsTriadArena) return "НЕ В ТРИУМВИРАТЕ";
                if (own != null && own.IsStunned) return "ГЕРОЙ ОГЛУШЁН";
                if (ab is DarkSakuraDevourCorpse d && !d.HasAnyDevourableCorpse(sim, caster))
                    return "НЕТ ПОДХОДЯЩИХ ТРУПОВ";
                return null;
            },
            PointRejectReason = (sim, caster, ab, point) =>
            {
                if (!(ab is DarkSakuraDevourCorpse d)) return null;
                var corpse = d.FindDevourableCorpseNear(sim, caster, point, out bool outOfRange);
                if (corpse != null) return null;
                return outOfRange ? "ДАЛЕКО ОТ ТРУПА" : "НАВЕДИТЕ НА ТРУП ГЕРОЯ";
            },
            DescribeWithWorld = DescribeDarkSakuraDevourR,
        };

        static string DescribeDarkSakuraDevourR(Ability a, Simulation sim, Unit u)
        {
            if (!(a is DarkSakuraDevourCorpse d)) return null;
            string stage3Hint = sim != null
                ? $"3-й стадии ({AngraMainyuEventState.StageThresholdFor(AngraMainyuEventState.GrailCorruptionUnlockStage, Math.Max(1, sim.CountDarkSakurasInMatch())):N0})"
                : "3-й стадии";
            return DescriptionBlocks.Create()
                .Summary("Сакура выпускает теневые щупальца к телу любого павшего Слуги (союзника или врага), притягивает его в бездну и поглощает.")
                .Stat("Лечение героя", $"{DescriptionBlocks.Guard($"{DescriptionBlocks.Num(d.HealPercent, "0")}%")} от макс. здоровья постепенно за {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.HealDuration, "0.#"))}")
                .Stat("Мана Мастера", DescriptionBlocks.Guard($"+{d.ManaRestore} печать"))
                .Stat("Прогресс стадий", $"{DescriptionBlocks.Guard("+макс. здоровье тела")} в общий счётчик стадий Сакуры")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(d.CastRange, "0")))
                .Stat("Подготовка и перезарядка", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(d.CastTime, "0.##"))} {DescriptionBlocks.Muted("· перезарядка")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.Cooldown, "0"))}")
                .Note($"На {stage3Hint} слот R сменяется на «Осквернение Грааля», которое одновременно поглощает и поднимает тело павшего Слуги. Каждое тело можно поглотить один раз за смерть.")
                .ToString();
        }

        static string DescribeDarkSakuraR(Ability a, Simulation sim, Unit u)
        {
            if (!(a is DarkSakuraCorruption c)) return null;
            float decay = c.EffectiveDecayPctPerSec(u);
            float maxSec = decay > 0.01f ? 100f / decay : 10f;
            var dev = DarkSakuraDevourCorpse.Of(u);
            float healPct = dev?.HealPercent ?? DarkSakuraDevourCorpse.DefaultHealPercent;
            float healDur = dev?.HealDuration ?? DarkSakuraDevourCorpse.DefaultHealDuration;
            int manaRestore = dev?.ManaRestore ?? DarkSakuraDevourCorpse.DefaultManaRestore;
            string stage3Hint = sim != null
                ? $"3-й стадии ({AngraMainyuEventState.StageThresholdFor(AngraMainyuEventState.GrailCorruptionUnlockStage, Math.Max(1, sim.CountDarkSakurasInMatch())):N0})"
                : "3-й стадии";
            bool stage4Ready = sim != null && sim.Rounds.AngraMainyu.IsGrailCorruptionCooldownReduced;
            string cdRow = stage4Ready
                ? $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(c.Stage4Cooldown, "0"))} {DescriptionBlocks.Muted("враг ·")} {DescriptionBlocks.Guard(DescriptionBlocks.Sec(c.Stage4AllyRaiseCooldown, "0"))} {DescriptionBlocks.Muted("союзник (4-я стадия)")}"
                : $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(c.Cooldown, "0"))} {DescriptionBlocks.Muted("враг ·")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.AllyRaiseCooldown, "0"))} {DescriptionBlocks.Muted($"союзник · на 4-й стадии: {DescriptionBlocks.Sec(c.Stage4Cooldown, "0")} / {DescriptionBlocks.Sec(c.Stage4AllyRaiseCooldown, "0")}")}";

            return DescriptionBlocks.Create()
                .Summary($"Открывается на {stage3Hint}, заменяя «Пожирание трупа». Применение на тело любого павшего Слуги поглощает его и поднимает осквернённую копию: павшим врагом можете управлять и вы, и павшие союзники вашей команды; павший союзник управляет собственной копией сам.")
                .Stat("Поглощение тела", $"{DescriptionBlocks.Guard($"{DescriptionBlocks.Num(healPct, "0")}%")} здоровья за {DescriptionBlocks.Val(DescriptionBlocks.Sec(healDur, "0.#"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard($"+{manaRestore} печать")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard("+макс. здоровье тела в стадии")}")
                .Stat("Перезарядка", cdRow)
                .Stat("Распад здоровья", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(decay, "0.#")}% макс. / с")} {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(maxSec, "0.#")})")}")
                .Stat("Ограничения силы", $"все способности и защиты {DescriptionBlocks.Val("LVL 1")} {DescriptionBlocks.Muted("(LVL 0 без столкновений не меняется)")}")
                .Stat("Комбо (G)", DescriptionBlocks.Ctrl("заблокировано"))
                .Stat("Дальность призыва", DescriptionBlocks.Val(DescriptionBlocks.Num(c.CastRange, "0")))
                .Note("Поднятие тела засчитывается как его поглощение: труп исчезает, и его нельзя поглотить или поднять повторно за ту же смерть.")
                .ToString();
        }

        static string DescribeDarkSakuraF(Ability a, Simulation sim, Unit u)
        {
            if (!(a is DarkSakuraShadowGiant g)) return null;
            string stage2Hint = sim != null
                ? $"2-й стадии Чёрного Грааля ({AngraMainyuEventState.StageThresholdFor(AngraMainyuEventState.ShadowGiantUnlockStage, Math.Max(1, sim.CountDarkSakurasInMatch())):N0} общего урона)"
                : "2-й стадии Чёрного Грааля";
            return DescriptionBlocks.Create()
                .Summary("Призывает из тени колоссального Гиганта в выбранной области. После медленного замаха он обрушивает кулак по большой площади, нанося тяжёлый урон, оглушая и подбрасывая врагов вверх на месте.")
                .Stat("Урон", DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(g.StatMultiplier, "0.#")} × макс. хар-ка героя", isPure: false))
                .Stat("Зона и дальность", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(g.AoeRadius, "0"))} {DescriptionBlocks.Muted("· дальность")} {DescriptionBlocks.Val(DescriptionBlocks.Num(g.CastRange, "0"))}")
                .Stat("Задержка удара", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(g.SlamDelay, "0.##"))} {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Sec(g.CastTime, "0.##")} призыв)")}")
                .Stat("Контроль", $"{DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(g.StunDuration, "0.##")}")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Ctrl($"подбрасывание {DescriptionBlocks.Sec(g.KnockupDuration, "0.##")}")}")
                .Note($"Открывается на {stage2Hint}. Пробивает защиту ниже LVL 3; блокируется защитой LVL 3+ и неуязвимостью.")
                .ToString();
        }

        static string DescribeLenProvision(Ability a, Unit u)
        {
            bool upgraded = u?.MasterUpgraded == true;
            float msBonus = upgraded ? LenPassiveModifier.UpgradedMoveSpeedBonus : LenPassiveModifier.BaseMoveSpeedBonus;
            var b = DescriptionBlocks.Create()
                .Summary("Ускоряет героя, позволяет безопасно отменять подготовку способностей и усиливает скрытность в тумане войны.")
                .Stat("Печати", $"{DescriptionBlocks.Val($"{MasterCore.DefaultMaxMana(Loadouts.Len)}")} макс. {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Val($"1 / {DescriptionBlocks.Sec(MasterCore.ManaInterval(Loadouts.Len), "0")}")}")
                .Stat("Скорость героя", $"{(upgraded ? DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(msBonus, "0")}") : DescriptionBlocks.Val($"+{DescriptionBlocks.Num(msBonus, "0")}"))} {DescriptionBlocks.Muted("· предел")} {DescriptionBlocks.Val(DescriptionBlocks.Num(LenPassiveModifier.HeroMoveSpeedCap, "0"))}")
                .Stat("Отмена", "движение или другая способность отменяют обычную подготовку без перезарядки")
                .Stat("Скрытность", "убирает самораскрытие героя в тумане войны и делает глобальные звуки локальными");

            if (upgraded)
            {
                b.TalentPoints("yellow", "УЛУЧШЕННАЯ СКРЫТНОСТЬ", "Hud/len_passive",
                    "Герой скрыт от вражеских Observer Ward и обзора зоны захвата.",
                    $"Радиус истинного зрения вражеских Sentry Ward против героя снижен вдвое ({DescriptionBlocks.Guard(DescriptionBlocks.Num(ItemCatalog.WardSentryTrueSightRange * 0.5f, "0"))}).",
                    $"Длительность Даста прозрения на герое снижена вдвое ({DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.DustDuration * 0.5f, "0.#"))}).");
            }

            b.TalentPoints("white", $"ПОСЛЕДНИЙ СОН · {DescriptionBlocks.Sec(MasterCore.LenLastStandDuration, "0.#")}", "Hud/len_f",
                $"При падении здоровья Лен до {DescriptionBlocks.Val("1")} она замирает на месте на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(MasterCore.LenLastStandDuration, "0.#"))}: неуязвима к контролю, перемещению и урону по площади (уязвима только к прямым атакам).",
                "Общие Командные Печати (Q / W / E / D) продолжают работать; если Лен переживёт это время — вернётся в запас живой, иначе выбывает до конца раунда. Не срабатывает против засадного выстрела Кирицугу.");

            return b.ToString();
        }

        static void AppendShiroStages(DescriptionBlocks.Builder b, Unit u)
        {
            int spent = ShiroEvolution.TotalManaSpent(u);
            int stageCount = ShiroEvolution.StageCount(u);
            bool all = ShiroEvolution.HasAllStages(u);
            string StageLine(int n, string req, string body)
            {
                bool open = ShiroEvolution.HasStage(u, n);
                string mark = open ? DescriptionBlocks.Guard($"✓ {n}.") : DescriptionBlocks.Muted($"○ {n}.");
                string head = open ? DescriptionBlocks.Val(req) : DescriptionBlocks.Muted(req);
                return $"{mark} {head}: {body}";
            }

            string title = $"ПУТЬ ПРОЕКЦИИ · {stageCount}/7 (ПОТРАЧЕНО ПЕЧАТЕЙ: {spent}/{ShiroEvolution.Stage4SpentThreshold})";
            string icon = all ? "Hud/shiro_passive_complete" : "Hud/shiro_passive";
            if (!ShiroEvolution.RoutesEnabled)
            {
                b.TalentPoints(all ? "yellow" : "white", title, icon,
                    StageLine(1, "Старт", "открыта Проекция (R) и +1 бесплатная проекция за раунд (до 3); штрафы −20% к характеристикам и маг. защите, +20% перезарядки, −1 макс. печать."),
                    StageLine(2, "3 макс. печати", "начальные штрафы снижены до 10%."),
                    StageLine(3, "3 макс. печати", "+10% ко всем характеристикам героя."),
                    StageLine(4, $"{ShiroEvolution.Stage4SpentThreshold} потраченных печатей", "+10% маг. защиты героя; на F проецируемый меч LVL 1 вместо трубы."),
                    StageLine(5, "4 макс. печати", $"2 меча на F, доп. −{ShiroEvolution.Stage5DiscountPercent}% к цене Проекции; с Улучшением Мастера — орбита мечей (F на себя или союзника)."),
                    StageLine(6, "5 макс. печатей", "сняты оставшиеся штрафы, −10% перезарядки (герой и Мастер), 3 меча на F."),
                    StageLine(7, "Этап 6 + Улучшение", "4 меча на F, замедление вражеской атаки при проигрыше столкновения (−30% за меч) и 4 самонаводящихся меча по врагу."));
                return;
            }
            var route = ShiroEvolution.ActiveRoute(u);
            string routeLabel = route switch
            {
                ShiroRoute.Fate => "Fate (Калибурн)",
                ShiroRoute.Ubw => "UBW (Бесконечный Край Клинков)",
                ShiroRoute.HeavensFeel => "Heaven's Feel (Рука Арчера)",
                _ => "не выбран (открывается на 4-м этапе)",
            };
            b.TalentPoints(all ? "yellow" : "white", title, icon,
                StageLine(1, "Старт", "открыта Проекция (R) и +1 бесплатная проекция за раунд (до 3); штрафы −20% к характеристикам и маг. защите, +20% перезарядки, −1 макс. печать."),
                StageLine(2, "3 макс. печати", "начальные штрафы снижены до 10%."),
                StageLine(3, "3 макс. печати", "+10% ко всем характеристикам героя."),
                StageLine(4, $"{ShiroEvolution.Stage4SpentThreshold} потраченных печатей", $"+10% маг. защиты героя и выбор рута ({DescriptionBlocks.Val(routeLabel)}): меняет F и постоянные баффы/дебаффы героя."),
                StageLine(5, "4 макс. печати", $"доп. −{ShiroEvolution.Stage5DiscountPercent}% к цене Проекции и усиление F выбранного рута с Улучшением Мастера."),
                StageLine(6, "5 макс. печатей", "сняты оставшиеся начальные штрафы, −10% перезарядки (герой и Мастер)."),
                StageLine(7, "Этап 6 + Улучшение", "максимальное усиление выбранного рута и его F."));
        }

        static readonly AbilityVisual ShiroProvision = new AbilityVisual
        {
            Icon = "Hud/shiro_passive",
            Title = "Путь Проекции (7 этапов)",
            DescribeWithUnit = DescribeShiroProvision,
        };
        static readonly AbilityVisual ShiroProvisionComplete = ShiroProvision.With(v => v.Icon = "Hud/shiro_passive_complete");

        static string DescribeShiroProvision(Ability a, Unit u)
        {
            int curMax = u != null && u.MasterMaxMana > 0 ? u.MasterMaxMana : MasterCore.MaxManaForRound(Loadouts.Shiro, 1);
            var b = DescriptionBlocks.Create()
                .Summary("Эмия Широ проходит 7 последовательных этапов развития: снимает начальные штрафы, удешевляет Проекцию предметов и усиливает оружие на F.")
                .Stat("Печати", $"{DescriptionBlocks.Val($"{curMax}")} сейчас {DescriptionBlocks.Muted("(рост от 2 до 6 с раундами · Улучшение сразу снимает −1)")}")
                .Stat("Восстановление", DescriptionBlocks.Val($"1 / {DescriptionBlocks.Sec(MasterCore.ManaInterval(Loadouts.Shiro), "0")}"))
                .Stat("Скидка Проекции", $"{DescriptionBlocks.Guard($"−{ShiroEvolution.StageDiscountPercent}%")} за этап {DescriptionBlocks.Muted($"(ещё −{ShiroEvolution.Stage5DiscountPercent}% на 5-м этапе)")}")
                .Stat("Синтез предметов", "объединяет пары предметов в мега-предметы (перетаскиванием, ПКМ или в окне R · без траты печатей)");
            AppendShiroStages(b, u);
            return b.ToString();
        }

        static readonly AbilityVisual KiritsuguF = new AbilityVisual
        {
            Icon = "Hud/kiritsugu_f",
            Title = "Выстрел Истока",
            ProjectileEffect = KiritsuguBulletEffect,
            ProjectileHeight = 160f,
            ProjectileStopOnDestroy = true,
            DescribeWithUnit = DescribeKiritsuguF,
        };

        static string DescribeKiritsuguF(Ability a, Unit u)
        {
            if (!(a is KiritsuguShot s)) return null;
            bool upgraded = u?.MasterUpgraded == true;
            string rangeVal = $"{DescriptionBlocks.Val(DescriptionBlocks.Num(KiritsuguShot.BulletDistance, "0"))} {DescriptionBlocks.Muted("· ширина")} {DescriptionBlocks.Val(DescriptionBlocks.Num(s.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted("· скорость")} {DescriptionBlocks.Val(DescriptionBlocks.Num(KiritsuguShot.BulletSpeed, "0"))}";

            if (!upgraded)
            {
                return DescriptionBlocks.Create()
                    .Summary("Кирицугу появляется позади героя и выпускает пулю, снимающую усиления с первой цели на пути.")
                    .Stat("Урон", DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(s.IntMultiplier, "0.#")} × ИНТ героя", isPure: false))
                    .Stat("Развеивание", $"{DescriptionBlocks.Guard("сильное")} {DescriptionBlocks.Muted("(снимает усиления с цели)")}")
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.StunDuration, "0.#"))}")
                    .Stat("Эффект пули", $"на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.RevokeDuration, "0.#"))}: безмолвие, отключение пассивных способностей и блокировка Командных Печатей")
                    .Stat("Дальность", rangeVal)
                    .ToString();
            }

            float slowTimePct = (1f - s.AmbushTimeScale) * 100f;
            return DescriptionBlocks.Create()
                .Summary("Кирицугу выпускает пробивающую неуязвимость пулю, которая снимает усиления, оглушает цель и лишает её защиты и способностей.")
                .Stat("Урон", $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(s.IntMultiplier, "0.#")} × ИНТ героя", isPure: false)} + {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(s.UpgradedMaxHealthPct, "0")}% макс. здоровья цели", isPure: true)}")
                .Stat("Пробитие", $"{DescriptionBlocks.Accent("пробивает неуязвимость")} {DescriptionBlocks.Muted("· сильное развеивание усилений")}")
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.StunDuration, "0.#"))}")
                .Stat("Эффект пули", $"на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(s.UpgradedRevokeDuration, "0.#"))}: замедление {DescriptionBlocks.Ctrl("−99%")}, безмолвие, обезоруживание, отключение пассивных способностей и блокировка Командных Печатей")
                .Stat("Дальность", rangeVal)
                .Talent("yellow", "ЗАСАДА НА МАСТЕРА",
                    $"Клик в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(s.AmbushRadius, "0"))} от видимого вражеского Мастера (не дальше {DescriptionBlocks.Val(DescriptionBlocks.Num(s.AmbushRange, "0"))} от героя): Кирицугу появляется за его спиной, замедляет его время на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(slowTimePct, "0")}%")} и выстрелом наносит {DescriptionBlocks.Damage(0f, "100% макс. здоровья", isPure: true)}, сразу выводя Мастера из строя (обходит «Последний сон» Лен).",
                    "Hud/kiritsugu_f")
                .ToString();
        }

        static readonly AbilityVisual RinF = new AbilityVisual
        {
            Icon = "Hud/rin_f",
            Title = "Поле Тосаки",
            DescribeWithUnit = DescribeRinF,
        };

        static string DescribeRinF(Ability a, Unit u)
        {
            if (!(a is RinBoundedField r)) return null;
            bool upgraded = u?.MasterUpgraded == true;
            int lvl = upgraded ? r.UpgradedCombatLevel : r.CombatLevel;
            float dur = upgraded ? r.UpgradedDuration : r.Duration;
            float slow = upgraded ? r.UpgradedMoveSlowPct : r.MoveSlowPct;
            float mult = upgraded ? r.UpgradedBoundaryIntMultiplier : r.BoundaryIntMultiplier;

            var b = DescriptionBlocks.Create()
                .Summary("Рин возводит в выбранной области кристальный барьер, запирающий врагов внутри и пресекающий попытки прорыва.")
                .Stat("Область", $"круг радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(r.FieldRadius, "0"))} {DescriptionBlocks.Muted("· дальность применения")} {DescriptionBlocks.Val(DescriptionBlocks.Num(r.CastRange, "0"))}")
                .Stat("Длительность", upgraded
                    ? DescriptionBlocks.Guard(DescriptionBlocks.Sec(dur, "0.#"))
                    : DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0.#")))
                .Stat("Внутри барьера", $"замедляет передвижение на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(slow, "0")}%")}; враги не могут выйти пешком сквозь целую стену")
                .Stat("Граница барьера", $"останавливает вражеские рывки до {DescriptionBlocks.Accent($"LVL {lvl}")} (наружу и внутрь): взрыв самоцвета наносит {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(mult, "0.#")} × ИНТ героя", isPure: false)}, оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.BoundaryStunDuration, "0.##"))} и отбрасывает на {DescriptionBlocks.Val(DescriptionBlocks.Num(r.BoundaryKnockbackDistance, "0"))}");

            if (upgraded)
            {
                b.TalentPoints("yellow", "УЛУЧШЕНИЕ МАСТЕРА", "Hud/rin_f",
                    $"Граница усилена до {DescriptionBlocks.Accent($"LVL {r.UpgradedCombatLevel}")}, перезарядка снижена до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(r.UpgradedCooldown, "0.#"))}, длительность увеличена до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(r.UpgradedDuration, "0.#"))}, замедление — {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(r.UpgradedMoveSlowPct, "0")}%")}, урон взрыва — {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(r.UpgradedBoundaryIntMultiplier, "0.#")} × ИНТ героя", isPure: false)}.",
                    "Раскрывает невидимых врагов внутри барьера истинным зрением и сквозь туман войны.",
                    $"Уничтожает на границе вражеские снаряды до {DescriptionBlocks.Accent($"LVL {r.UpgradedProjectileBlockLevel}")}, летящие снаружи.");
            }
            return b.Note("Союзники свободно пересекают барьер; телепортация и скачки позволяют выбраться наружу. Вражеский рывок или снаряд выше боевого уровня границы проламывает её в месте удара — сквозь образовавшуюся брешь враги могут свободно выходить пешком, проходить рывками и стрелять.").ToString();
        }

        static readonly AbilityVisual IlyaF = new AbilityVisual
        {
            Icon = "Hud/iliya_f",
            Title = "Благословение Иллии",
            DescribeWithUnit = DescribeIlyaF,
        };

        static string DescribeIlyaF(Ability a, Unit u)
        {
            if (!(a is IlyasvielBlessing bl)) return null;
            bool upgraded = u?.MasterUpgraded == true;
            float duration = upgraded ? bl.UpgradedDuration : bl.Duration;
            float dmgPct = upgraded ? bl.UpgradedBonusDamagePct : bl.BonusDamagePct;
            float gainPct = upgraded ? bl.UpgradedGainPct : bl.GainPct;
            var b = DescriptionBlocks.Create()
                .Summary(upgraded
                    ? $"Снимает ослабления с героя, усиливает его урон и накопление ресурсов и повышает боевой уровень способностей до LVL {IlyasvielBlessingModifier.UpgradedLevelCap}."
                    : "Усиливает урон и накопление классовых ресурсов героя.")
                .Stat("Длительность", upgraded
                    ? DescriptionBlocks.Guard(DescriptionBlocks.Sec(duration, "0"))
                    : DescriptionBlocks.Val(DescriptionBlocks.Sec(duration, "0")));
            if (upgraded)
                b.Stat("Боевой LVL", $"{DescriptionBlocks.Accent("+1 LVL")} {DescriptionBlocks.Muted($"(не выше LVL {IlyasvielBlessingModifier.UpgradedLevelCap}; способности LVL {IlyasvielBlessingModifier.UpgradedLevelCap}+ усиления не получают)")}");
            b.Stat("Урон героя", upgraded
                    ? DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(dmgPct, "0")}%")
                    : DescriptionBlocks.Val($"+{DescriptionBlocks.Num(dmgPct, "0")}%"))
                .Stat("Ресурсы героя", $"{(upgraded ? DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(gainPct, "0")}%") : DescriptionBlocks.Val($"+{DescriptionBlocks.Num(gainPct, "0")}%"))} к приросту классовых ресурсов");
            if (upgraded)
                b.Stat("Развеивание", $"{DescriptionBlocks.Guard("сильное")} {DescriptionBlocks.Muted("(снимает оглушение и ослабления)")}");
            return b.Note("Можно применять, пока герой оглушён. Не действует на предметы.").ToString();
        }

        static readonly AbilityVisual IlyaUpgradedR = new AbilityVisual
        {
            Icon = "Hud/iliya_q",
            Title = "Натиск Геракла",
            RejectReason = (_, _, _, active) => active is HeraclesCharge hc && hc.Stage != HeraclesStage.None ? "УЖЕ АКТИВНО" : null,
            DescribeWithUnit = DescribeHeraclesR,
        };

        static string DescribeHeraclesR(Ability a, Unit _)
        {
            if (!(a is HeraclesCharge h)) return null;
            float roarTotal = h.PulseStrMultiplier * h.PulseCount;
            float grabTotal = h.StrMultiplier + h.GrabBonusStrMultiplier;
            float chargeDelay = h.HoldTime + HeraclesCharge.RoarTime;
            return DescriptionBlocks.Create()
                .Summary("Призывает неуязвимого Геракла, который обрушивает рёв вокруг себя, затем совершает рывок сквозь стены и препятствия с захватом и сокрушающим ударом по площади.")
                .Stat("Рёв (10 имп.)", $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(h.PulseStrMultiplier, "0.#")} × СИЛ героя", isPure: false)} за импульс {DescriptionBlocks.Muted("· до")} {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(roarTotal, "0.#")} × СИЛ", isPure: false)} {DescriptionBlocks.Muted($"· радиус {DescriptionBlocks.Num(h.PulseRadius, "0")}, оглушение и отталкивание")}")
                .Stat("Рывок", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(h.MaxDistance, "0"))} {DescriptionBlocks.Muted("· ширина")} {DescriptionBlocks.Val("192")} {DescriptionBlocks.Muted("· скорость")} {DescriptionBlocks.Val(DescriptionBlocks.Num(h.Speed, "0"))} {DescriptionBlocks.Muted($"· старт через {DescriptionBlocks.Sec(chargeDelay, "0.##")}")}")
                .Stat("Удар (захват)", $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(h.StrMultiplier, "0.#")} × СИЛ героя", isPure: false)} в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(h.AoeRadius, "0"))} {DescriptionBlocks.Muted("· захваченной цели")} {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(grabTotal, "0.#")} × СИЛ", isPure: false)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(h.GrabStunDuration, "0.#"))}")
                .Stat("Удар (промах)", $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(h.StrMultiplier, "0.#")} × СИЛ героя", isPure: false)} в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(h.AoeRadius, "0"))} {DescriptionBlocks.Muted("(без оглушения)")}")
                .ToString();
        }

        static readonly AbilityVisual LenF = new AbilityVisual
        {
            Icon = "Hud/len_f",
            Title = "Сон Лен",
            RejectReason = (_, _, caster, _) => caster.MasterState != MasterState.Parked ? "УЖЕ ПРИЗВАНА" : null,
            DescribeWithUnit = DescribeLenF,
        };

        static string DescribeLenF(Ability a, Unit u)
        {
            if (!(a is LenDream d)) return null;
            bool upgraded = u?.MasterUpgraded == true;
            float dur = upgraded ? d.UpgradedManifestDuration : d.ManifestDuration;
            string atkHint = HudFormat.AttackMoveHint().ToUpperInvariant();
            var b = DescriptionBlocks.Create()
                .Summary("Призывает невидимую управляемую кошку Лен с истинным зрением.")
                .Stat("Длительность", upgraded
                    ? DescriptionBlocks.Guard(DescriptionBlocks.Sec(dur, "0"))
                    : DescriptionBlocks.Val(DescriptionBlocks.Sec(dur, "0")))
                .Stat("Обзор кошки", $"истинное зрение в радиусе {DescriptionBlocks.Guard(DescriptionBlocks.Num(Simulation.MasterVisionRange, "0"))} {DescriptionBlocks.Muted("(невидимость, варды)")}");

            if (upgraded)
            {
                float totalAgi = d.DashAgiMultiplier + 3f * d.CloneAgiMultiplier;
                b.Recast($"{atkHint} · КОШАЧИЙ БРОСОК",
                    $"Рывок {DescriptionBlocks.Accent($"LVL {d.CombatLevel}")} на {DescriptionBlocks.Val(DescriptionBlocks.Num(d.DashDistance, "0"))} ({DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(d.DashAgiMultiplier, "0.#")} × ЛОВ", isPure: false)}, оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(d.DashStunDuration, "0.#"))}). " +
                    $"При попадании — второй рывок {DescriptionBlocks.Accent($"LVL {d.SecondDashCombatLevel}")} на {DescriptionBlocks.Val(DescriptionBlocks.Num(d.CarryDistance, "0"))} с 3 клонами-ловушками (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(d.TrapRadius, "0"))}): по {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(d.CloneAgiMultiplier, "0.#")} × ЛОВ", isPure: false)}, подбрасывание и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(d.TrapStunDuration, "0.#"))} · суммарно до {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(totalAgi, "0.#")} × ЛОВ героя", isPure: false)}.",
                    "Hud/len_f2");
                if (d.Swap != null)
                {
                    b.Recast("F → F · ПОДМЕНА ЛЕН",
                        $"Оставляет приманку героя на {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.Swap.DecoyDuration, "0.#"))}, прерывает его действие и переносит героя к кошке (до {DescriptionBlocks.Val(DescriptionBlocks.Num(d.Swap.MaxRange, "0"))} от героя) с невидимостью на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(d.Swap.InvisibilityDuration, "0.#"))}.",
                        "Hud/len_f2");
                }
            }
            else
            {
                b.Recast($"{atkHint} · КОШАЧИЙ БРОСОК",
                    $"Рывок {DescriptionBlocks.Accent($"LVL {d.CombatLevel}")} на {DescriptionBlocks.Val(DescriptionBlocks.Num(d.DashDistance, "0"))} (ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(d.DashRadius * 2f, "0"))}): {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(d.DashAgiMultiplier, "0.#")} × ЛОВ героя", isPure: false)} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(d.DashStunDuration, "0.#"))} первому врагу.",
                    "Hud/len_f2");
            }
            return b.ToString();
        }

        static readonly AbilityVisual LenCatDashVis = new AbilityVisual
        {
            Icon = "Hud/len_f2",
            Title = "Кошачий бросок",
            ProjectileEffect = LenCloneEffect,
            ProjectileHeight = 0f,
            ProjectileStopOnDestroy = true,
            DescribeWithUnit = DescribeLenCatDash,
        };

        static string DescribeLenCatDash(Ability a, Unit u)
        {
            var d = LenDream.Of(u);
            if (d == null)
            {
                return DescriptionBlocks.Create()
                    .Summary("Стремительный рывок кошки Лен к точке атаки.")
                    .ToString();
            }

            if (u?.MasterUpgraded != true)
            {
                return DescriptionBlocks.Create()
                    .Summary("Стремительный рывок кошки Лен к точке атаки, поражающий первого врага на пути.")
                    .Stat("Урон", DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(d.DashAgiMultiplier, "0.#")} × ЛОВ героя", isPure: false))
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(d.DashStunDuration, "0.#"))}")
                    .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(d.DashDistance, "0"))} {DescriptionBlocks.Muted("· ширина")} {DescriptionBlocks.Val(DescriptionBlocks.Num(d.DashRadius * 2f, "0"))}")
                    .ToString();
            }

            float totalAgi = d.DashAgiMultiplier + 3f * d.CloneAgiMultiplier;
            return DescriptionBlocks.Create()
                .Summary("Рывок кошки к точке атаки; при попадании продолжается вторым рывком с 3 клонами-ловушками, подбрасывающими врага вдоль линии.")
                .Stat("1-й рывок", $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(d.DashAgiMultiplier, "0.#")} × ЛОВ героя", isPure: false)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(d.DashStunDuration, "0.#"))} {DescriptionBlocks.Muted($"· дальность {DescriptionBlocks.Num(d.DashDistance, "0")}, LVL {d.CombatLevel}")}")
                .Stat("Клоны (3 шт.)", $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(d.CloneAgiMultiplier, "0.#")} × ЛОВ", isPure: false)} за клона {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(d.TrapStunDuration, "0.#"))} {DescriptionBlocks.Muted("и подбрасывание")}")
                .Stat("Суммарный урон", $"до {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(totalAgi, "0.#")} × ЛОВ героя", isPure: false)}")
                .Stat("2-й рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(d.CarryDistance, "0"))} {DescriptionBlocks.Muted("· радиус ловушек")} {DescriptionBlocks.Val(DescriptionBlocks.Num(d.TrapRadius, "0"))}")
                .ToString();
        }

        static readonly AbilityVisual LenSwapVis = new AbilityVisual
        {
            Icon = "Hud/len_f2",
            Title = "Подмена Лен",
            RejectReason = (_, own, caster, active) =>
            {
                if (caster == null || caster.MasterState != MasterState.Active || !caster.MasterIsLenCat)
                    return "ТОЛЬКО В КОШКЕ";
                if (caster.PreventsMasterReturn) return "МАСТЕР ЗАНЯТ";
                if (own != null && own.IsTeleportLocked) return "ПЕРЕНОС ЗАПРЕЩЁН";
                if (own != null && (own.IsAnchored || own.IsComboProtected)) return "ГЕРОЙ ЗАКРЕПЛЁН";
                if (own != null && (own.Dash != null || own.LockRemaining > 0f || own.HasActionBlocker || own.HasOrderBlockingAbility))
                    return "ГЕРОЙ ЗАНЯТ";
                if (active is LenSwap swap && !swap.IsWithinRange(caster, own))
                    return "СЛИШКОМ ДАЛЕКО";
                return null;
            },
            DescribeWithUnit = DescribeLenSwap,
        };

        static string DescribeLenSwap(Ability a, Unit _)
        {
            if (!(a is LenSwap s)) return null;
            return DescriptionBlocks.Create()
                .Summary("Оставляет на месте героя приманку, прерывает его текущее действие и переносит героя на место кошки с невидимостью.")
                .Stat("Дальность", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(s.MaxRange, "0"))} от героя")
                .Stat("Приманка", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(s.DecoyDuration, "0.#"))} {DescriptionBlocks.Muted("(повторяет бег или подготовку способности)")}")
                .Stat("Невидимость", DescriptionBlocks.Guard(DescriptionBlocks.Sec(s.InvisibilityDuration, "0.#")))
                .Stat("Исход приманки", $"если приманка выжила, на её месте на {DescriptionBlocks.Val(DescriptionBlocks.Sec(MasterCore.LenLastStandDuration, "0.#"))} проявляется Лен в «Последнем сне» с текущим HP")
                .Note("Недоступно, пока герой оглушён, в рывке, закреплён или дальше предельной дистанции от кошки.")
                .ToString();
        }

        static readonly AbilityVisual LenUpgradedR = new AbilityVisual
        {
            Icon = "Hud/len_r",
            Title = "Шар сна",
            ProjectileEffect = LenSleepOrbEffect,
            ProjectileHeight = 112f,
            ProjectileScale = 1.20f,
            ProjectileStopOnDestroy = true,
            RejectReason = (_, _, caster, active) =>
            {
                if (caster != null && !caster.MasterUpgraded) return "НУЖНО УЛУЧШЕНИЕ МАСТЕРА";
                if (active is LenSleepOrb o)
                {
                    if (o.Storm != null && o.Storm.StormActive) return "БУРЯ АКТИВНА";
                    var dashStage = LenCatDash.Of(caster)?.Stage ?? LenDashStage.None;
                    if (dashStage != LenDashStage.None && dashStage != LenDashStage.Linger)
                        return "МАСТЕР ЗАНЯТ";
                    if (caster != null && caster.MasterState == MasterState.LenLastStand)
                        return "МАСТЕР ЗАНЯТ";
                }
                return null;
            },
            DescribeWithUnit = DescribeLenSleepOrb,
        };

        static string DescribeLenSleepOrb(Ability a, Unit _)
        {
            if (!(a is LenSleepOrb o)) return null;
            var b = DescriptionBlocks.Create()
                .Summary("Применяется как из формы кошки (на её месте), так и без кошки (Лен проявляется рядом с героем). После подготовки выпускает сквозь стены и врагов неблокируемый снаряд, накладывающий метку сна на всех задетых вражеских героев.")
                .Stat("Подготовка", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(o.CastTime, "0.#"))} {DescriptionBlocks.Muted("(при применении из кошки снимает её форму и невидимость)")}")
                .Stat("Снаряд", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(o.ProjectileRange, "0"))} {DescriptionBlocks.Muted("· ширина")} {DescriptionBlocks.Val(DescriptionBlocks.Num(o.ProjectileRadius * 2f, "0"))} {DescriptionBlocks.Muted("· скорость")} {DescriptionBlocks.Val(DescriptionBlocks.Num(o.ProjectileSpeed, "0"))}")
                .Stat("Свойства", "проходит сквозь стены и врагов, не сталкивается с атаками, не блокируется и не отражается")
                .Stat("Пелена сна", $"на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(o.HeroVisionReductionDuration, "0.#"))} снижает дальность обнаружения вашего героя для цели на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(o.HeroVisionReductionPct, "0")}%")} {DescriptionBlocks.Muted("(игнорирует общий обзор союзников, вардов, базы и зоны — остальную карту враг видит обычно)")}")
                .Stat("Метка сна", $"{DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(o.MarkDuration, "0.#"))} {DescriptionBlocks.Muted("(раскрывает цель в тумане войны и невидимости; снимается сильным развеиванием)")}");
            if (o.Storm != null)
            {
                var s = o.Storm;
                string cdNote = s.CooldownRemaining > 0.05f
                    ? $" Отдельная перезарядка: {DescriptionBlocks.Ctrl($"осталось {DescriptionBlocks.Sec(s.CooldownRemaining, "0")} из {DescriptionBlocks.Sec(s.Cooldown, "0")}")}."
                    : $" Отдельная перезарядка: {DescriptionBlocks.Val(DescriptionBlocks.Sec(s.Cooldown, "0"))}.";
                b.Recast("R → R · СНЕЖНАЯ БУРЯ",
                    $"Выбирает помеченного врага в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(s.CastRange, "0"))} от вашего героя и переносит обоих в изолированную заснеженную бурю на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(s.StormDuration, "0"))}: враг замедлен на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(s.MoveSlowPct, "0")}%")}, его личный обзор ограничен до {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(s.EnemyVisionCap, "0"))}, а перезарядка F Лен сбрасывается при входе на арену. Если у врагов не осталось других живых героев вне снежной арены, захват зоны отключается на время бури. Если ваш герой взаимодействует с объектами карты, на арене появляются снежные столбы, ели и другие объекты окружения.{cdNote}",
                    "Hud/len_r2");
            }
            return b.ToString();
        }

        static readonly AbilityVisual LenUpgradedR2 = new AbilityVisual
        {
            Icon = "Hud/len_r2",
            Title = "Снежная буря",
            RejectReason = (world, own, caster, active) =>
            {
                if (active is LenSnowstorm storm)
                {
                    if (storm.StormActive || (own != null && LenSnowstorm.IsUnitInAnySnowstorm(world, own.Id))) return "БУРЯ АКТИВНА";
                    if (LenSnowstorm.FindFreeArenaSlot(world) < 0) return "НЕТ СВОБОДНОЙ АРЕНЫ";
                    if (own != null && own.IsTeleportLocked) return "ПЕРЕНОС ЗАПРЕЩЁН";
                    if (own != null && (own.IsAnchored || own.IsComboProtected || own.IsHiddenByItem)) return "ГЕРОЙ ЗАКРЕПЛЁН";
                    if (!storm.HasMarkedEnemy(world, caster)) return "НЕТ МЕТКИ СНА";
                }
                return null;
            },
            TargetRejectReason = (world, _, caster, _, target) =>
            {
                if (target == null) return null;
                if (LenSnowstorm.IsUnitInAnySnowstorm(world, target.Id)) return "ЦЕЛЬ В БУРЕ";
                return LenSleepMarkModifier.Of(target, caster) == null ? "НЕТ МЕТКИ СНА" : null;
            },
            DescribeWithUnit = DescribeLenSnowstorm,
        };

        static string DescribeLenSnowstorm(Ability a, Unit _)
        {
            if (!(a is LenSnowstorm s)) return null;
            return DescriptionBlocks.Create()
                .Summary($"Выбирает вражеского героя с меткой сна в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(s.CastRange, "0"))} от вашего героя и переносит обоих в изолированную заснеженную бурю.")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(s.CastRange, "0")))
                .Stat("Длительность", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(s.StormDuration, "0"))} {DescriptionBlocks.Muted("(возвращает выживших на исходные позиции по таймеру или при гибели одного из героев)")}")
                .Stat("Замедление врага", DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(s.MoveSlowPct, "0")}% к скорости передвижения"))
                .Stat("Срез обзора врага", $"{DescriptionBlocks.Ctrl(DescriptionBlocks.Num(s.EnemyVisionCap, "0"))} {DescriptionBlocks.Muted("(только личный обзор — без союзников, вардов, базы и зоны)")}")
                .Stat("Вход на арену", DescriptionBlocks.Guard("сбрасывает перезарядку F Лен"))
                .Stat("Захват зоны", "отключается на время бури, если у врагов не осталось других живых героев вне снежной арены")
                .Stat("Объекты арены", "если герой Лен взаимодействует с объектами карты, на арене появляются заснеженные фонарные столбы, ели, скамейки, ящики и гидранты")
                .Note("Поглощает все активные метки сна. Недоступно, пока герой или цель неуязвимы в комбо.")
                .ToString();
        }

        static readonly AbilityVisual ShiroF = new AbilityVisual
        {
            Icon = "Hud/shiro_f",
            Title = "Проецируемое оружие",
            DescribeWithUnit = DescribeShiroF,
        };

        static readonly AbilityVisual ShiroCaliburnF = new AbilityVisual
        {
            Icon = "Hud/shiro_f",
            Title = "Калибурн (Fate)",
            DescribeWithUnit = DescribeShiroCaliburn,
        };

        static readonly AbilityVisual ShiroAvalonF = new AbilityVisual
        {
            Icon = "Hud/shiro_passive_complete",
            Title = "Авалон (Fate)",
            DescribeWithUnit = DescribeShiroAvalon,
        };

        static readonly AbilityVisual ShiroNineLivesF = new AbilityVisual
        {
            Icon = "Hud/shiro_f",
            Title = "Девять Жизней (Heaven's Feel)",
            DescribeWithUnit = DescribeShiroNineLives,
        };

        static readonly AbilityVisual ShiroAzothF = new AbilityVisual
        {
            Icon = "Hud/shiro_passive_complete",
            Title = "Кинжал Azoth (Heaven's Feel)",
            DescribeWithUnit = DescribeShiroAzoth,
        };

        static string DescribeShiroCaliburn(Ability a, Unit u)
        {
            if (!(a is ShiroCaliburn c)) return null;
            bool stage7 = ShiroEvolution.HasStage(u, 7);
            float mult = stage7 ? c.Stage7IntMultiplier : c.IntMultiplier;
            float flat = stage7 ? c.Stage7BaseDamage : c.BaseDamage;
            var b = DescriptionBlocks.Create()
                .Summary("Эмия Широ появляется перед героем, проецирует Калибурн и наносит мощное золотое рассечение по прямой.")
                .Stat("Урон", DescriptionBlocks.Damage(flat, $"{DescriptionBlocks.Num(mult, "0.#")} × ИНТ героя", isPure: false))
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(c.StunDuration, "0.##"))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(c.KnockbackDistance, "0"))}")
                .Stat("Область", $"длина {DescriptionBlocks.Val(DescriptionBlocks.Num(c.WaveLength, "0"))} {DescriptionBlocks.Muted("· ширина")} {DescriptionBlocks.Val(DescriptionBlocks.Num(c.WaveHalfWidth * 2f, "0"))}")
                .Stat("Уровень", stage7 ? DescriptionBlocks.Accent("LVL 3 (Этап 7)") : DescriptionBlocks.Accent("LVL 2 → LVL 3 на 7-м этапе"));
            if (u?.MasterUpgraded == true && ShiroEvolution.HasStage(u, 5))
                b.TalentPoints("yellow", "БЛАГОСЛОВЕНИЕ АВАЛОНА · ЭТАП 5 + УЛУЧШЕНИЕ", "Hud/shiro_passive_complete",
                    $"Волна Калибурна исцеляет своего героя и союзных героев рядом на {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(c.AvalonHealPercent, "0")}%")} от макс. здоровья.");
            b.Note("ПКМ по иконке F переключает режим между «Калибурн» и «Авалон» (общая перезарядка).");
            return b.ToString();
        }

        static string DescribeShiroAvalon(Ability a, Unit u)
        {
            if (!(a is ShiroAvalon av)) return null;
            bool stage7 = ShiroEvolution.HasStage(u, 7);
            float dur = stage7 ? av.Stage7SanctuaryDuration : av.SanctuaryDuration;
            float dr = stage7 ? av.Stage7DamageReductionPercent : av.DamageReductionPercent;
            float heal = stage7 ? av.Stage7HealPercent : av.HealPercent;
            var b = DescriptionBlocks.Create()
                .Summary("Эмия Широ укрывает своего или союзного героя ножнами Авалона: снимает ослабления сильным развеиванием, дарует круговой щит 360°, снижение урона, иммунитет к замедлениям и быстрое исцеление. Работает даже при оглушении героя.")
                .Stat("Защита", $"щит {DescriptionBlocks.Accent(stage7 ? "LVL 4" : "LVL 3")} на 360° на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(dur, "0.#"))} {DescriptionBlocks.Muted("· снижение урона")} {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(dr, "0")}%")}")
                .Stat("Исцеление и снятие", $"сильное развеивание ослаблений {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(heal, "0")}%")} макс. здоровья за {DescriptionBlocks.Sec(dur, "0.#")}")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(av.Range, "0")));
            if (u?.MasterUpgraded == true && ShiroEvolution.HasStage(u, 5))
                b.TalentPoints("yellow", "ЗОЛОТАЯ ОТДАЧА · ЭТАП 5 + УЛУЧШЕНИЕ", "Hud/shiro_passive_complete",
                    $"При первом блокировании вражеской атаки щитом Авалона выпускает круговую волну (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(av.CounterRadius, "0"))}): {DescriptionBlocks.Damage(av.CounterBaseDamage, $"{DescriptionBlocks.Num(av.CounterIntMultiplier, "0.#")} × ИНТ", isPure: false)}, оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(av.CounterStun, "0.##"))} и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(av.CounterKnockbackDistance, "0"))}.");
            b.Note("ПКМ по иконке F переключает режим между «Авалон» и «Калибурн» (общая перезарядка).");
            return b.ToString();
        }

        static string DescribeShiroNineLives(Ability a, Unit u)
        {
            if (!(a is ShiroNineLives nl)) return null;
            bool stage7 = ShiroEvolution.HasStage(u, 7);
            float mult = stage7 ? nl.Stage7DamageMult : 1f;
            var b = DescriptionBlocks.Create()
                .Summary("Эмия Широ проецирует топор-меч Берсеркера, совершает рывок к выбранному врагу и обрушивает серию из 8 быстрых ударов с мощным 9-м рассечением.")
                .Stat("Серия (8 ударов)", DescriptionBlocks.Damage(nl.FlurryBaseDamage * mult, $"{DescriptionBlocks.Num(nl.FlurryIntMultiplier * mult, "0.##")} × ИНТ героя", isPure: true))
                .Stat("Финальный 9-й удар", DescriptionBlocks.Damage(nl.FinisherBaseDamage * mult, $"{DescriptionBlocks.Num(nl.FinisherIntMultiplier * mult, "0.##")} × ИНТ героя", isPure: true))
                .Stat("Контроль", $"микро-оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(nl.SlashMicroStun, "0.##"))} на ударах {DescriptionBlocks.Muted("· финал")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(nl.FinisherStun, "0.##"))} + отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(nl.FinisherKnockbackDistance, "0"))}")
                .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(nl.Range, "0"))} {DescriptionBlocks.Muted("· зона добивания")} {DescriptionBlocks.Val(DescriptionBlocks.Num(nl.MaxReach, "0"))}")
                .Stat("Уровень", stage7 ? DescriptionBlocks.Accent("LVL 3 (Этап 7 · +25% урона)") : DescriptionBlocks.Accent("LVL 2 → LVL 3 на 7-м этапе"))
                .Note("ПКМ по иконке F переключает режим между «Девять Жизней» и «Кинжал Azoth» (общая перезарядка).");
            return b.ToString();
        }

        static string DescribeShiroAzoth(Ability a, Unit u)
        {
            if (!(a is ShiroAzoth az)) return null;
            bool stage7 = ShiroEvolution.HasStage(u, 7);
            float mult = stage7 ? az.Stage7IntMultiplier : az.IntMultiplier;
            float flat = stage7 ? az.Stage7BaseDamage : az.BaseDamage;
            var b = DescriptionBlocks.Create()
                .Summary("Эмия Широ стремительно появляется рядом с выбранным врагом и наносит точечный удар кинжалом Azoth, применяя сильное развеивание.")
                .Stat("Развеивание", DescriptionBlocks.Guard("Сильное развеивание") + DescriptionBlocks.Muted(" (снимает усиления врага перед уроном)"))
                .Stat("Урон", DescriptionBlocks.Damage(flat, $"{DescriptionBlocks.Num(mult, "0.#")} × ИНТ героя", isPure: false))
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(az.StunDuration, "0.##"))}")
                .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(az.Range, "0")))
                .Stat("Уровень", stage7 ? DescriptionBlocks.Accent("LVL 3 (Этап 7)") : DescriptionBlocks.Accent("LVL 2 → LVL 3 на 7-м этапе"));
            if (u?.MasterUpgraded == true && ShiroEvolution.HasStage(u, 5))
                b.TalentPoints("yellow", "ЭТАП 5 + УЛУЧШЕНИЕ", "Hud/shiro_passive_complete",
                    $"Если сильное развеивание сняло хотя бы одно усиление, перезарядка F сокращается на {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(az.DispelCooldownRefundPercent, "0")}%")}.");
            b.Note("ПКМ по иконке F переключает режим между «Кинжал Azoth» и «Девять Жизней» (общая перезарядка).");
            return b.ToString();
        }

        static string DescribeShiroF(Ability a, Unit u)
        {
            if (!(a is ShiroSwordBarrage sb)) return null;
            bool usesSwords = ShiroEvolution.UsesSwords(u);
            if (!usesSwords)
            {
                return DescriptionBlocks.Create()
                    .Summary("Эмия Широ появляется позади героя и запускает вперёд металлическую трубу.")
                    .Stat("Урон", DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(sb.PipeIntMultiplier, "0.#")} × ИНТ героя", isPure: false))
                    .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(sb.PipeStunDuration, "0.##"))}")
                    .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(sb.Range, "0"))} {DescriptionBlocks.Muted("· ширина")} {DescriptionBlocks.Val(DescriptionBlocks.Num(sb.PipeRadius * 2f, "0"))} {DescriptionBlocks.Muted("· скорость")} {DescriptionBlocks.Val(DescriptionBlocks.Num(sb.Speed, "0"))}")
                    .Note("На 4-м этапе труба заменяется проецируемыми мечами LVL 1.")
                    .ToString();
            }

            int count = ShiroEvolution.SwordCount(u);
            string swordPhrase = count == 1
                ? "проецируемый меч, протаскивающий врага при попадании"
                : count < 5
                    ? $"{count} проецируемых меча, протаскивающие врага при попадании"
                    : $"{count} проецируемых мечей, протаскивающих врага при попадании";
            string damageVal = count > 1
                ? $"{DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(sb.SwordIntMultiplier, "0.#")} × ИНТ героя", isPure: false)} за меч {DescriptionBlocks.Muted("· до")} {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(sb.SwordIntMultiplier * count, "0.#")} × ИНТ", isPure: false)}"
                : DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(sb.SwordIntMultiplier, "0.#")} × ИНТ героя", isPure: false);

            var b = DescriptionBlocks.Create()
                .Summary($"Эмия Широ появляется позади героя и запускает вперёд {swordPhrase}.")
                .Stat("Урон", damageVal)
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(sb.SwordMicroStun, "0.##"))} {DescriptionBlocks.Muted("· протаскивание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(sb.SwordCarryDistance, "0"))}")
                .Stat("Дальность", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(sb.Range, "0"))} {DescriptionBlocks.Muted("· ширина")} {DescriptionBlocks.Val(DescriptionBlocks.Num(sb.SwordRadius * 2f, "0"))} {DescriptionBlocks.Muted("· скорость")} {DescriptionBlocks.Val(DescriptionBlocks.Num(sb.Speed, "0"))}");

            if (u?.MasterUpgraded == true && ShiroEvolution.HasStage(u, 5))
            {
                string orbitNoun = count == 1 ? "вращающийся меч" : count < 5 ? "вращающихся меча" : "вращающихся мечей";
                b.TalentPoints("yellow", $"ОРБИТА МЕЧЕЙ · КЛИК ПО СОЮЗНОМУ ГЕРОЮ (≤ {DescriptionBlocks.Num(sb.Range, "0")})", "Hud/shiro_f",
                    $"Создаёт вокруг своего или союзного героя {DescriptionBlocks.Val($"{count}")} {orbitNoun} {DescriptionBlocks.Accent("LVL 1")} на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(sb.OrbitDuration, "0"))} {DescriptionBlocks.Muted($"(+1 меч каждые {DescriptionBlocks.Sec(sb.OrbitRegenInterval, "0")})")}.",
                    $"Автоматически перехватывают вражеские рывки и снаряды в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(sb.OrbitDetectRadius, "0"))}.");
            }

            if (ShiroEvolution.HasStage(u, 7))
            {
                int homingCount = Math.Max(4, count);
                string homingNoun = homingCount < 5 ? "самонаводящихся меча" : "самонаводящихся мечей";
                b.TalentPoints("red", $"ЭТАП 7 · ПРИМЕНЕНИЕ ПО ВРАГУ (≤ {DescriptionBlocks.Num(sb.EnemyCastRange, "0")})", "Hud/shiro_passive_complete",
                    $"Призывает вокруг врага {DescriptionBlocks.Val($"{homingCount}")} {homingNoun} {DescriptionBlocks.Accent("LVL 1")}, атакующих через {DescriptionBlocks.Val(DescriptionBlocks.Sec(sb.EnemySwordDelay, "0.#"))}: по {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(sb.SwordIntMultiplier, "0.#")} × ИНТ", isPure: false)} {DescriptionBlocks.Muted("· до")} {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(sb.SwordIntMultiplier * homingCount, "0.#")} × ИНТ", isPure: false)} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(sb.SwordMicroStun, "0.##"))}.",
                    $"Проигравшие столкновение мечи впиваются во вражеский рывок или снаряд, замедляя его на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(sb.ClashSlowPerSwordPct, "0")}%")} за каждый меч и гася его инерцию.");
            }
            return b.ToString();
        }

        internal static string DescribeShiroProjection(ShiroProjection p, Unit u, bool includeStages)
        {
            if (p == null) return null;
            int discount = p.DiscountPercent(u);
            var b = DescriptionBlocks.Create()
                .Summary("Воссоздаёт выбранный предмет, постепенно вливая в него Командные Печати. Прогресс по каждому предмету сохраняется между применениями и раундами.")
                .Stat("Доступно", "Лавка базы, Чёрный рынок (с Улучшением Мастера; активные — на 1 использование), базовый Меч Зельретча (1 заряд) и личная реликвия героя")
                .Stat("Цена", $"{DescriptionBlocks.Val(FormatMasterGold(p.GoldPerMana))} золота = {DescriptionBlocks.Val("1 печать")} {DescriptionBlocks.Muted($"· бесценные {FormatMasterGold(p.PricelessGold)} · Чёрный рынок +{p.BlackMarketCostBonusPercent}%")}")
                .Stat("Скидка и время", $"{(discount > 0 ? DescriptionBlocks.Guard($"−{discount}%") : DescriptionBlocks.Val("0%"))} {DescriptionBlocks.Muted($"(−{ShiroEvolution.StageDiscountPercent}%/этап, ещё −{ShiroEvolution.Stage5DiscountPercent}% на 5-м)")} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(p.SecondsPerMana, "0.#"))} / печать")
                .Stat("Бесплатные", $"{DescriptionBlocks.Guard($"{p.FreeProjections}/{p.MaxFreeProjections}")} {DescriptionBlocks.Muted("(+1 за раунд с 1-го раунда · тратятся раньше печатей)")}")
                .Stat("Синтез (мега-предметы)", "мгновенно сливает совместимые пары предметов героя в усиленные мега-предметы (в окне R, перетаскиванием или ПКМ в инвентаре)");
            if (includeStages)
                AppendShiroStages(b, u);
            return b.Note("Предметы Чёрного рынка открываются после Улучшения Мастера, а их активные копии ломаются после 1 использования. «Страж реакции», «Пиво» и «Контракт» нельзя скопировать Проекцией.").ToString();
        }

        static readonly AbilityVisual ShiroProjectionVis = new AbilityVisual
        {
            Icon = "Hud/shiro_passive",
            Title = "Проекция предметов",
            DescribeWithUnit = (a, u) => DescribeShiroProjection(a as ShiroProjection, u, includeStages: true),
        };
        static readonly AbilityVisual ShiroProjectionVisComplete = ShiroProjectionVis.With(v => v.Icon = "Hud/shiro_passive_complete");
    }
}
