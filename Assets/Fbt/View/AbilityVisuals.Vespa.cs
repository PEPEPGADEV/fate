using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal const string VespaCastRiftEffect = "particles/custom/vespa/units/heroes/hero_chaos_knight/chaos_knight_reality_rift.vpcf";
        internal const string VespaShieldEffect = "particles/custom/vespa/zlodemon/immunity_sphere_buff_red.vpcf";
        internal const string VespaDashSlashEffect = "particles/custom/vespa/custom/diarmuid/gae_dearg_slash.vpcf";
        internal const string VespaDashBlinkEffect = "particles/custom/vespa/units/heroes/hero_phantom_assassin/phantom_assassin_phantom_strike_end.vpcf";
        internal const string VespaSpearOutlineEffect = "particles/custom/vespa/cu_chulain/gae_bolg_proj_outline.vpcf";
        internal const string VespaSpearTrailEffect = "particles/custom/vespa/units/heroes/hero_huskar/huskar_burning_spear_trail.vpcf";
        internal const string VespaSpearHitEffect = "particles/custom/vespa/custom/lancer/lancer_gae_bolg_hit.vpcf";
        internal const string VespaCracksEffect = "particles/custom/vespa/units/heroes/hero_elder_titan/elder_titan_echo_stomp_cracks.vpcf";
        internal const string VespaImpactBurstEffect = "particles/custom/vespa/units/heroes/hero_warlock/warlock_rainofchaos_start_breakout_fallback_mid.vpcf";
        internal const string VespaPierceEffect = "particles/custom/vespa/cu_chulain/gae_bolg_pierce.vpcf";
        internal const string VespaBloodBurstEffect = "particles/valve/phantom_assassin/phantom_assassin_crit_impact.vpcf";
        internal const string VespaBleedMdx = "war3mapimported/vespa_bleed.mdx";
        internal const string VespaCircularSlashMdx = "war3mapimported/leidiandaoguang_huangbaise.mdx";
        internal const string VespaLinearSlashMdx = "war3mapimported/file00001092.mdx";
        internal const string VespaThrustImpactMdx = "war3mapimported/vespa_thrust_impact_yellow.mdx";
        internal const string VespaLightningDashMdx = "war3mapimported/vespa_lightning_dash_yellow.mdx";
        internal const string VespaWhiteDashSlashMdx = "war3mapimported/vespa_white_dash_slash.mdx";
        internal const string VespaTremorBurstMdx = "war3mapimported/vespa_tremor_burst_yellow.mdx";
        internal const string VespaWDashMdx = "war3mapimported/vespa_w_dash.mdx";
        internal const string VespaFStartDashMdx = "war3mapimported/vespa_f_start_dash_yellow.mdx";
        internal const string VespaFSlashMdx = "war3mapimported/vespa_f_slash_yellow.mdx";
        internal const string VespaFStrikeMdx = "war3mapimported/vespa_f_strike_yellow.mdx";
        internal const string VespaSpearLightningMdx = "war3mapimported/vespa_spear_lightning_yellow.mdx";
        internal const string VespaHexShieldMdx = "war3mapimported/vespa_hex_shield.mdx";
        internal const string VespaHwandoSlashWaveMdx = "war3mapimported/vespa_hwando_slash_wave.mdx";
        internal const string VespaHwandoDSpinMdx = "war3mapimported/vespa_hwando_d_spin_yellow.mdx";

        static readonly AbilityVisual VespaQ = new AbilityVisual
        {
            Icon = "Hud/vespa_q",
            Title = "Chaincleave",
            Clip = "lancer2_attack_thrash",
            Rate = 4.8f,
            DashClip = "lancer2_attack_thrash",
            DashContinuesClip = true,
            DashMinStartTime = 0.48f,
            DashRate = 1.95f,
            RecoveryLock = 0.10f,
            RecoveryRate = 4.0f,
            PlayOutRate = 3.5f,
            ExecuteSound = "Vespa/vespa_flurry_hit",
            Describe = a => DescribeVespaQ(a, null),
            DescribeWithUnit = DescribeVespaQ,
        };
        static string DescribeVespaQ(Ability a, Unit u)
        {
            if (!(a is Core.VespaQ q)) return null;
            bool gungnir = VespaTalents.HasGungnirMastery(u);
            var desc = DescriptionBlocks.Create()
                .Summary("Совершает сквозной рывок вперёд до препятствия, поражая всех врагов на линии.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, q.DamageMultiplier), $"{DescriptionBlocks.Num(q.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Рывок", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(q.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted("(до препятствия)")}")
                .Stat("Тремор", $"{DescriptionBlocks.Accent($"+{q.TremorStacks}")} {DescriptionBlocks.Muted("стак всем на линии")}");

            if (gungnir)
            {
                desc.Talent(
                    "red",
                    "GUNGNIR MASTERY",
                    "Убирает повторное применение Q2; оставляет гарпун в первой поражённой цели (открывает рывок D и возврат R2).",
                    "Hud/vespa_t");
            }
            else
            {
                var q2 = q.Recast;
                string q2Body = q2 != null
                    ? $"Открывается на {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.RecastWindow, "0.#"))} {DescriptionBlocks.Muted($"(мгновенно · LVL {q2.EffectiveCombatLevel(u)})")}: " +
                      $"сквозной рывок на {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.DashDistance, "0"))} {DescriptionBlocks.Muted($"(ширина {DescriptionBlocks.Num(q2.HitRadius * 2f, "0")})")} в противоположном направлении — " +
                      $"{DescriptionBlocks.Damage(AgiDmg(u, q2.DamageMultiplier), $"{DescriptionBlocks.Num(q2.DamageMultiplier, "0.##")} × ЛОВ", isPure: false)} и {DescriptionBlocks.Accent($"+{q2.TremorStacks}")} Тремора всем на линии."
                    : $"Открывается на {DescriptionBlocks.Val(DescriptionBlocks.Sec(q.RecastWindow, "0.#"))}: мгновенный обратный рывок в противоположном направлении.";
                desc.Recast("Q2 · DOUBLE CHAINCLEAVE", q2Body, "Hud/vespa_q2");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual VespaQRecast = new AbilityVisual
        {
            Icon = "Hud/vespa_q2",
            Title = "Double Chaincleave",
            DashClip = "lancer2_attack_thrash",
            DashContinuesClip = false,
            DashMinStartTime = 0.48f,
            DashRate = 1.95f,
            RecoveryLock = 0.10f,
            RecoveryRate = 4.0f,
            PlayOutRate = 3.5f,
            ExecuteSound = "Vespa/vespa_flurry_hit",
            Describe = a => DescribeVespaQRecast(a, null),
            DescribeWithUnit = DescribeVespaQRecast,
        };
        static string DescribeVespaQRecast(Ability a, Unit u)
        {
            if (!(a is Core.VespaQRecast q)) return null;
            return DescriptionBlocks.Create()
                .Summary("Мгновенный сквозной рывок до препятствия в направлении, обратном Chaincleave.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, q.DamageMultiplier), $"{DescriptionBlocks.Num(q.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Рывок", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(q.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(q.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted("(до препятствия)")}")
                .Stat("Тремор", $"{DescriptionBlocks.Accent($"+{q.TremorStacks}")} {DescriptionBlocks.Muted("стак всем на линии")}")
                .ToString();
        }

        static readonly AbilityVisual VespaW = new AbilityVisual
        {
            Icon = "Hud/vespa_w",
            Title = "High Speed Movement",
            DashClip = "lancer2_micro_jump_back",
            DashRate = 1.45f,
            ExecuteSound = "Vespa/vespa_w_dash",
            Describe = a => DescribeVespaW(a, null),
            DescribeWithUnit = DescribeVespaW,
        };
        static string DescribeVespaW(Ability a, Unit u)
        {
            if (!(a is Core.VespaW w)) return null;
            bool hwando = VespaTalents.HasHwando(u);
            int defLvl = w.EffectiveDefenseLevel(u);
            int maxCharges = w.EffectiveMaxCharges(u);
            string chargesVal = u != null && w.Charges < maxCharges
                ? $"{DescriptionBlocks.Val($"{w.Charges}/{maxCharges}")} {DescriptionBlocks.Muted($"· след. через {DescriptionBlocks.Sec(w.ChargeRestoreRemaining, "0.0")} (всего {DescriptionBlocks.Sec(w.ChargeRestoreTime, "0.#")})")}"
                : $"{DescriptionBlocks.Val(maxCharges.ToString())} {DescriptionBlocks.Muted($"· восстановление {DescriptionBlocks.Sec(w.ChargeRestoreTime, "0.#")}")}";

            if (hwando)
            {
                return DescriptionBlocks.Create()
                    .Summary("Тратит все текущие заряды на рывок под круговым щитом, затем преследует ближайшего врага и наносит по одному рубящему удару мечом за каждый потраченный заряд.")
                    .Stat("Урон за удар", DescriptionBlocks.Damage(AgiDmg(u, w.DamageMultiplier), $"{DescriptionBlocks.Num(w.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Рывок и щит", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(w.DashDistance, "0"))} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.DashDuration))} {DescriptionBlocks.Muted($"· щит {DescriptionBlocks.Num(w.DefenseAngle, "0")}°")} {DescriptionBlocks.Guard($"LVL {defLvl}")}")
                    .Stat("Серия ударов", $"поиск {DescriptionBlocks.Val(DescriptionBlocks.Num(w.StrikeSearchRadius, "0"))} · преследование до {DescriptionBlocks.Val(DescriptionBlocks.Num(w.HwandoFollowMaxDistance, "0"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Accent($"+{w.TremorStacks}")} Тремора {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(w.HwandoSlashStun))}")
                    .Stat("Заряды", chargesVal)
                    .Talent(
                        "red",
                        "HWANDO",
                        $"Расходует все накопленные заряды за один рывок (интервал ударов {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.HwandoSlashInterval))}); во время серии нельзя применять другие действия.")
                    .ToString();
            }

            return DescriptionBlocks.Create()
                .Summary("Совершает быстрый рывок до препятствия под круговым щитом и после короткой паузы наносит удар ближайшему врагу.")
                .Stat("Урон удара", DescriptionBlocks.Damage(AgiDmg(u, w.DamageMultiplier), $"{DescriptionBlocks.Num(w.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Рывок и щит", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(w.DashDistance, "0"))} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(w.DashDuration))} {DescriptionBlocks.Muted($"· щит {DescriptionBlocks.Num(w.DefenseAngle, "0")}°")} {DescriptionBlocks.Guard($"LVL {defLvl}")}")
                .Stat("Выпад", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(w.StrikeSearchRadius, "0"))} {DescriptionBlocks.Muted($"· задержка {DescriptionBlocks.Sec(w.StrikeDelay)} ·")} {DescriptionBlocks.Accent($"+{w.TremorStacks}")} Тремора")
                .Stat("Заряды", chargesVal)
                .ToString();
        }

        static readonly AbilityVisual VespaE = new AbilityVisual
        {
            Icon = "Hud/vespa_e",
            Title = "Flashburst Blade",
            Clip = "lancer2_slash_attack",
            Rate = 1.8f,
            CastFreezeAt = 0.03f,
            CastFreezeDuration = 0.05f,
            Tail = 0.33f,
            ProjectileEffect = VespaHwandoSlashWaveMdx,
            ProjectileHeight = 90f,
            ProjectileScale = 2.0f,
            ProjectileStopOnDestroy = true,
            Describe = a => DescribeVespaE(a, null),
            DescribeWithUnit = DescribeVespaE,
        };
        internal static readonly AbilityVisual VespaEHwando = VespaE.With(v =>
        {
            // Grounded coil -> explosive horizontal cleave is driven procedurally in UnitViews.VespaHwandoPose.cs
            // (avoids the 3.5m vertical jump in lancer2_slash_attack).
            v.Clip = null;
            v.CastFreezeAt = -1f;
            v.CastFreezeDuration = 0f;
            v.Tail = 0f;
            v.TailRate = -1f;
            v.Shake = 6.0f;
            v.ShakeSeconds = 0.20f;
        });
        static string DescribeVespaE(Ability a, Unit u)
        {
            if (!(a is Core.VespaE e)) return null;
            bool hwando = VespaTalents.HasHwando(u);
            bool gungnir = VespaTalents.HasGungnirMastery(u);
            var desc = DescriptionBlocks.Create();

            if (hwando)
            {
                desc.Summary("Наносит мощный рубящий удар мечом перед собой и отдельно выпускает широкую сквозную волну разреза вперёд (врага вблизи поражают оба удара). Не сбрасывает перезарядку от Q, W или R, но сразу открывает Yellow Apic Stinger (E2).")
                    .Stat("Удар мечом", $"{DescriptionBlocks.Damage(AgiDmg(u, e.DamageMultiplier), $"{DescriptionBlocks.Num(e.DamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Accent($"+{e.TremorStacks}")} Тремора {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.HwandoMeleeStun))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(e.HwandoMeleeKnockback, "0"))}")
                    .Stat("Область меча", $"дуга {DescriptionBlocks.Val($"{DescriptionBlocks.Num(e.HitAngle, "0")}°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(e.HitRadius, "0"))} {DescriptionBlocks.Muted($"· шаг вперёд {DescriptionBlocks.Num(e.ForwardStep, "0")}")}")
                    .Stat("Волна разреза", $"{DescriptionBlocks.Damage(AgiDmg(u, e.HwandoDamageMultiplier), $"{DescriptionBlocks.Num(e.HwandoDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Accent($"+{e.HwandoTremorStacks}")} Тремора")
                    .Stat("Область волны", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(e.HwandoWaveRange, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(e.HwandoWaveRadius * 2f, "0"))} {DescriptionBlocks.Muted("(сквозной снаряд)")}")
                    .Note($"Сразу даёт {e.HarpoonMaxStacks}/{e.HarpoonMaxStacks} стаков The Yellow Harpoon на {DescriptionBlocks.Sec(e.HarpoonStackDuration, "0.#")}.");
            }
            else
            {
                desc.Summary($"Наносит широкий рубящий удар перед собой с коротким шагом вперёд. Перезарядка сбрасывается после применения Q, W или R; даёт стак The Yellow Harpoon (при {DescriptionBlocks.Val(e.HarpoonMaxStacks.ToString())} стаках заменяется на Yellow Apic Stinger).")
                    .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, e.DamageMultiplier), $"{DescriptionBlocks.Num(e.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                    .Stat("Область удара", $"дуга {DescriptionBlocks.Val($"{DescriptionBlocks.Num(e.HitAngle, "0")}°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(e.HitRadius, "0"))} {DescriptionBlocks.Muted($"· шаг вперёд {DescriptionBlocks.Num(e.ForwardStep, "0")}")}")
                    .Stat("Тремор и стаки", $"{DescriptionBlocks.Accent($"+{e.TremorStacks}")} Тремора {DescriptionBlocks.Muted("· The Yellow Harpoon на")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(e.HarpoonStackDuration, "0.#"))} {DescriptionBlocks.Muted($"(до {e.HarpoonMaxStacks})")}");
            }

            var e2 = e.Stinger;
            string e2Extra = (hwando ? " Игнорирует обычные оглушения во время подготовки и рывка." : "")
                + (gungnir ? " Оставляет гарпун в первой поражённой цели." : "");
            string e2Body = e2 != null
                ? $"Открывается {(hwando ? $"сразу на {DescriptionBlocks.Val(DescriptionBlocks.Sec(e.HarpoonStackDuration, "0.#"))}" : $"при {DescriptionBlocks.Val(e.HarpoonMaxStacks.ToString())} стаках")} " +
                  $"{DescriptionBlocks.Muted($"(подготовка {DescriptionBlocks.Sec(e2.CastTime)} под щитом {DescriptionBlocks.Num(e2.DefenseAngle, "0")}° LVL {e2.EffectiveDefenseLevel(u)} · рывок LVL {e2.EffectiveCombatLevel(u)})")}: " +
                  $"сквозной рывок на {DescriptionBlocks.Val(DescriptionBlocks.Num(e2.DashDistance, "0"))} {DescriptionBlocks.Muted($"(ширина {DescriptionBlocks.Num(e2.HitRadius * 2f, "0")})")} — " +
                  $"{DescriptionBlocks.Damage(AgiDmg(u, e2.DamageMultiplier), $"{DescriptionBlocks.Num(e2.DamageMultiplier, "0.##")} × ЛОВ", isPure: false)}, " +
                  $"{DescriptionBlocks.Accent($"+{e2.TremorStacks}")} Тремора и мгновенный {DescriptionBlocks.Ctrl("Tremor Burst")}.{e2Extra}"
                : $"Открывается при {DescriptionBlocks.Val(e.HarpoonMaxStacks.ToString())} стаках: рывок под щитом с мгновенным Tremor Burst.{e2Extra}";
            desc.Recast("E2 · YELLOW APIC STINGER", e2Body, "Hud/vespa_e2");
            return desc.ToString();
        }

        static readonly AbilityVisual VespaEStinger = new AbilityVisual
        {
            Icon = "Hud/vespa_e2",
            Title = "Yellow Apic Stinger",
            Clip = "lancer2_gae_bolg_cast",
            Rate = 1.50f,
            DashClip = "lancer2_gae_bolg_cast",
            DashContinuesClip = true,
            DashMinStartTime = 0.75f,
            DashRate = 4.0f,
            RecoveryLock = 0.12f,
            RecoveryRate = 1.0f,
            Shake = 5.5f,
            ShakeSeconds = 0.22f,
            DashSound = "Vespa/vespa_e2_dash",
            Describe = a => DescribeVespaEStinger(a, null),
            DescribeWithUnit = DescribeVespaEStinger,
        };
        static string DescribeVespaEStinger(Ability a, Unit u)
        {
            if (!(a is Core.VespaEStinger e2)) return null;
            var desc = DescriptionBlocks.Create()
                .Summary("Во время подготовки укрывается круговым щитом, затем сбрасывает стаки The Yellow Harpoon и совершает сквозной рывок до препятствия с мгновенным Tremor Burst.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, e2.DamageMultiplier), $"{DescriptionBlocks.Num(e2.DamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Щит подготовки", $"сектор {DescriptionBlocks.Val($"{DescriptionBlocks.Num(e2.DefenseAngle, "0")}°")} · {DescriptionBlocks.Guard($"LVL {e2.EffectiveDefenseLevel(u)}")}")
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(e2.DashDistance, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(e2.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted("(до препятствия)")}")
                .Stat("Тремор", $"{DescriptionBlocks.Accent($"+{e2.TremorStacks}")} стаков {DescriptionBlocks.Muted("+ мгновенный")} {DescriptionBlocks.Ctrl("Tremor Burst")}");

            if (VespaTalents.HasGungnirMastery(u))
            {
                desc.Talent(
                    "red",
                    "GUNGNIR MASTERY",
                    "Оставляет гарпун в первой поражённой цели (открывает рывок D и возврат R2).",
                    "Hud/vespa_t");
            }
            if (VespaTalents.HasHwando(u))
            {
                desc.Talent(
                    "red",
                    "HWANDO",
                    "Игнорирует обычные оглушения во время подготовки и рывка (остаток оглушения подействует после рывка; нельзя применить уже в оглушении).");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual VespaD = new AbilityVisual
        {
            Icon = "Hud/vespa_d",
            Title = "The Yellow Harpoon",
            Describe = a => DescribeVespaD(a, null),
            DescribeWithUnit = DescribeVespaD,
        };
        static readonly AbilityVisual VespaHwandoD = new AbilityVisual
        {
            Icon = "Hud/vespa_d",
            Title = "Whirling Deflect",
            Clip = null,
            Shake = 4.8f,
            ShakeSeconds = 0.15f,
            Describe = a => DescribeVespaHwandoD(a, null),
            DescribeWithUnit = DescribeVespaHwandoD,
        };
        static string DescribeVespaHwandoD(Ability a, Unit u)
        {
            if (!(a is Core.VespaHwandoD hd)) return null;
            int defLvl = hd.EffectiveDefenseLevel(u);
            var desc = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Активно:")} совершает круговой разворот на месте с защитой {DescriptionBlocks.Guard($"LVL {defLvl}")} ({DescriptionBlocks.Num(hd.DefenseAngle, "0")}°), отражает вражеские снаряды, отбрасывает и оглушает всех врагов вокруг.");
            if (hd.Primary is Core.VespaD primary)
            {
                desc.Summary($"{DescriptionBlocks.Guard("Пассивно:")} способности Веспы накладывают на врагов Тремор на {DescriptionBlocks.Val(DescriptionBlocks.Sec(primary.TremorDuration, "0.#"))} (до {DescriptionBlocks.Val(primary.MaxTremorStacks.ToString())} стаков), взрываемый Tremor Burst, а нанесённый и полученный урон питают цикл Shin (心) и Манг (望).");
            }
            desc.Stat("Круговой отпор", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(hd.Radius, "0"))} · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(hd.SpinDuration))} {DescriptionBlocks.Muted($"· щит {DescriptionBlocks.Num(hd.DefenseAngle, "0")}°")} {DescriptionBlocks.Guard($"LVL {defLvl}")}")
                .Stat("Контроль отпора", $"отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(hd.KnockbackDistance, "0"))} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(hd.StunDuration))}");
            if (hd.Primary is Core.VespaD d)
                AppendVespaDBlocks(desc, d, u);
            return desc.ToString();
        }
        static string DescribeVespaD(Ability a, Unit u)
        {
            if (!(a is Core.VespaD d)) return null;
            var desc = DescriptionBlocks.Create()
                .Summary($"Способности Веспы накладывают на врагов Тремор на {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.TremorDuration, "0.#"))} (до {DescriptionBlocks.Val(d.MaxTremorStacks.ToString())} стаков, длительность обновляется). Эффект Tremor Burst поглощает все стаки и оглушает цель, а нанесённый и полученный урон питают цикл Shin (心) и Манг (望).");
            AppendVespaDBlocks(desc, d, u);
            return desc.ToString();
        }
        static void AppendVespaDBlocks(DescriptionBlocks.Builder desc, Core.VespaD d, Unit u)
        {
            float shinDr = d.ShinDamageReductionPercent + (VespaTalents.HasShinMastery(u) ? d.ShinMasteryDrBonus : 0f);
            float shinMs = d.ShinMoveSpeedBonus + (VespaTalents.HasShinMastery(u) ? d.ShinMasteryMsBonus : 0f);
            bool hwando = VespaTalents.HasHwando(u);
            bool protHeart = VespaTalents.HasProtectionOfHeart(u);
            bool mangMastery = VespaTalents.HasMangMastery(u);

            desc.Stat("Tremor Burst", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(d.StunPerStack))} за стак {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(d.StunPerStack * d.MaxTremorStacks)})")}")
                .Stat("Полоса Shin (心)", $"0–{DescriptionBlocks.Val(DescriptionBlocks.Num(d.ShinMax, "0"))} {DescriptionBlocks.Muted($"· 1:1 от урона · расход −{DescriptionBlocks.Num(d.ShinHitDrain, "0")}/удар и 1:1 от входящего")}");

            string shinBody =
                $"При заполнении полосы активирует Shin (心): {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(shinDr, "0")}%")} входящего урона, " +
                $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(shinMs, "0")}")} скорости передвижения и {DescriptionBlocks.Val("1")} стак Манг (望)" +
                (hwando ? $", {DescriptionBlocks.Guard($"+{d.ShinShieldLevelBonus} LVL")} к щитам, лечение {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(d.HwandoShinLifestealPercent, "0")}%")} от нанесённого урона и снятие обычного оглушения" : "") +
                (protHeart ? $", барьер на {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(d.ShinBarrierMaxHpPercent, "0")}%")} макс. HP" : "") +
                ". Пока Shin активен, полоса не заполняется.";
            desc.Talent("white", $"SHIN (心) · 0–{DescriptionBlocks.Num(d.ShinMax, "0")}", shinBody, "Hud/vespa_shin");

            string mangBody =
                $"Каждый стак даёт {DescriptionBlocks.Accent("+1 LVL")} к атакам способностей Веспы {DescriptionBlocks.Muted("(кольца света на активном оружии; не усиливает щиты и предметы)")}. " +
                (mangMastery ? $"Mang mastery: {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.MangMasteryFirstAgi, "0")}")} ловкости за 1-й Манг и {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(d.MangMasterySecondAgi, "0")}")} за 2-й. " : "") +
                $"Полностью потратив полосу Shin, Веспа теряет Shin и получает 2-й стак Манг; вне боя через {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.DualMangOutOfCombatTime, "0.#"))} 2-й Манг спадает, а полоса Shin мгновенно заполняется до {DescriptionBlocks.Val(DescriptionBlocks.Num(d.ShinMax, "0"))} с повторной активацией Shin.";
            desc.Talent("white", "МАНГ (望)", mangBody, "Hud/vespa_mang");

            bool hasBeesting = VespaTalents.HasBeesting(u);
            bool hasWaspsting = VespaTalents.HasWaspsting(u);
            string bleedDmg = DescriptionBlocks.Damage(AgiDmg(u, d.BleedAgiMultiplier), $"{DescriptionBlocks.Num(d.BleedAgiMultiplier, "0.##")} × ЛОВ", isPure: false);
            if (hasBeesting && hasWaspsting)
            {
                desc.TalentPoints(
                    "yellow",
                    "AMPLITUDE ENTANGLEMENT · BEESTING + WASPSTING",
                    "Hud/vespa_tremor_entangled",
                    $"Кровотечение ({DescriptionBlocks.Sec(d.BleedDuration, "0.#")}, до {d.BleedMaxStacks} стаков): накладывается вместе с Тремором; каждое применение способности целью наносит {bleedDmg} за стак и снимает {DescriptionBlocks.Val(d.BleedStackDecay.ToString())} стака. Tremor Burst добавляет половину взорванных стаков.",
                    $"Резонанс: {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(d.WaspstingDamageAmpPerStack, "0.#")}%")} входящего урона цели за каждый стак Тремора; Tremor Burst снижает все атрибуты цели на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.WaspstingStatReductionPerStack, "0.#")}")} за стак на {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.WaspstingStatDebuffDuration, "0.#"))} {DescriptionBlocks.Muted("(складывается независимо)")}.");
            }
            else if (hasBeesting)
            {
                desc.TalentPoints(
                    "yellow",
                    "BEESTING · TREMOR - HEMORRHAGE",
                    "Hud/vespa_tremor_hemorrhage",
                    $"Вместе с Тремором накладывает Кровотечение на {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.BleedDuration, "0.#"))} {DescriptionBlocks.Muted($"(до {d.BleedMaxStacks} стаков)")}: каждое применение способности целью наносит {bleedDmg} за стак и снимает {DescriptionBlocks.Val(d.BleedStackDecay.ToString())} стака.",
                    "Tremor Burst дополнительно накладывает Кровотечение в размере половины взорванных стаков Тремора.");
            }
            else if (hasWaspsting)
            {
                desc.TalentPoints(
                    "yellow",
                    "WASPSTING · TREMOR - REVERB",
                    "Hud/vespa_tremor_reverb",
                    $"Увеличивает получаемый целью урон на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(d.WaspstingDamageAmpPerStack, "0.#")}%")} за каждый стак Тремора {DescriptionBlocks.Muted($"(до +{DescriptionBlocks.Num(d.WaspstingDamageAmpPerStack * d.MaxTremorStacks, "0")}%)")}.",
                    $"Tremor Burst снижает все атрибуты цели на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(d.WaspstingStatReductionPerStack, "0.#")}")} за каждый взорванный стак на {DescriptionBlocks.Val(DescriptionBlocks.Sec(d.WaspstingStatDebuffDuration, "0.#"))} {DescriptionBlocks.Muted("(складывается независимо)")}.");
            }
        }

        static readonly AbilityVisual VespaF = new AbilityVisual
        {
            Icon = "Hud/vespa_f",
            Title = "Lightning Fast",
            Clip = "lancer_combo_pose",
            Rate = 0f,
            DashClip = "lancer2_attack_thrash",
            DashRate = 5.5f,
            DashMinStartTime = 0.48f,
            Describe = a => DescribeVespaF(a, null),
            DescribeWithUnit = DescribeVespaF,
        };
        static readonly AbilityVisual VespaFMaximizeSpeed = VespaF.With(v => v.Icon = "Hud/vespa_f_maximize");
        internal static Texture2D VespaFMaximizeIcon => VespaFMaximizeSpeed.IconTexture;
        static string DescribeVespaF(Ability a, Unit u)
        {
            if (!(a is Core.VespaF f)) return null;
            var desc = DescriptionBlocks.Create()
                .Summary($"Фиксирует скорость передвижения (не снижается замедлениями и не снимается развеиванием) и копит стаки Lightning Fast за пробег. Сближение с врагом при {DescriptionBlocks.Val($"{f.MinTriggerStacks}+")} стаках тратит их на серию сквозных рывков через цель.")
                .Stat("Ускорение", $"скорость {DescriptionBlocks.Guard(DescriptionBlocks.Num(f.FixedMoveSpeed, "0"))} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.BuffDuration, "0.#"))} {DescriptionBlocks.Muted($"· +1 стак за {DescriptionBlocks.Num(f.DistancePerStack, "0")} пробега (до {f.MaxStacks})")}")
                .Stat("Урон прохода", $"{DescriptionBlocks.Damage(AgiDmg(u, f.DamageMultiplier), $"{DescriptionBlocks.Num(f.DamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Accent($"+{f.TremorStacks}")} Тремора {DescriptionBlocks.Muted("всем на линии")}")
                .Stat("Зона серии", $"активация в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(f.TriggerRadius, "0"))} · ширина линии {DescriptionBlocks.Val(DescriptionBlocks.Num(f.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted($"(длина ~{DescriptionBlocks.Num(f.DashDistance, "0")} · сквозь препятствия)")}")
                .Stat($"Финал ({f.MaxStacks} проходов)", $"{DescriptionBlocks.Damage(AgiDmg(u, f.FinisherDamageMultiplier), $"{DescriptionBlocks.Num(f.FinisherDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("+")} {DescriptionBlocks.Ctrl("Tremor Burst")}")
                .Note("Серия прерывается, если цель пропадает из вида, телепортируется, резко меняет позицию или разрывает дистанцию.");

            if (VespaTalents.HasMaximizeSpeed(u))
            {
                desc.TalentPoints(
                    "yellow",
                    "MAXIMIZE SPEED",
                    "Hud/vespa_f_maximize",
                    "Во время ускорения позволяет свободно пробегать сквозь стены, здания и возвышенности.",
                    $"Успешное попадание способностью с уроном сокращает перезарядку F на {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(VespaTalents.MaximizeSpeedCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(1 раз за применение, без учёта периодических статусов)")}.");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual VespaT = new AbilityVisual
        {
            Icon = "Hud/vespa_t",
            Title = "Harpoon Impalement",
            Clip = "lancer2_jump",
            Rate = 1.90f,
            Tail = 0.16f,
            Shake = 5.0f,
            ShakeSeconds = 0.18f,
            ExecuteSound = "Vespa/vespa_pierce_2",
            Describe = a => DescribeVespaT(a, null),
            DescribeWithUnit = DescribeVespaT,
        };
        static string DescribeVespaT(Ability a, Unit u)
        {
            if (!(a is Core.VespaT t)) return null;
            bool gungnir = VespaTalents.HasGungnirMastery(u);
            int tremor = t.TremorStacks + (VespaTalents.HasHarpoonOfReverberation(u) ? VespaTalents.HarpoonReverbBonusTremor : 0);

            var desc = DescriptionBlocks.Create()
                .Summary(gungnir
                    ? "Бросает гарпун с Tremor Burst: по точке пробивает всех на линии и втыкается в землю, а по врагу самонаводится и застревает в цели."
                    : "Бросает гарпун по прямой, вызывая Tremor Burst и оставляя гарпун в первой поражённой цели.")
                .Stat("Урон броска", $"{DescriptionBlocks.Damage(AgiDmg(u, t.ThrowDamageMultiplier), $"{DescriptionBlocks.Num(t.ThrowDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Accent($"+{tremor}")} Тремора {DescriptionBlocks.Muted("+")} {DescriptionBlocks.Ctrl("Tremor Burst")}")
                .Stat("Бросок", gungnir
                    ? $"по точке {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ProjectileRange, "0"))} {DescriptionBlocks.Muted($"(ширина {DescriptionBlocks.Num(t.ProjectileRadius * 2f, "0")})")} · по врагу до {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ReturnMaxRange, "0"))}"
                    : $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ProjectileRange, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ProjectileRadius * 2f, "0"))}")
                .Stat("Застревание", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(t.ImpaleDuration, "0.#"))} {DescriptionBlocks.Muted($"· радиус активации R2{(gungnir ? " / D" : "")}:")} {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ReturnMaxRange, "0"))}");

            if (gungnir)
            {
                desc.Stat("Снижение КД", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(t.GungnirHitCooldownReduction, "0.#")}")} за каждую поражённую цель {DescriptionBlocks.Muted($"(бросок, R2 и D · мин. {DescriptionBlocks.Sec(t.GungnirMinCooldown, "0.#")})")}");
            }

            int r2Lvl = t.ReturnAbility != null ? t.ReturnAbility.EffectiveCombatLevel(u) : t.EffectiveCombatLevel(u);
            string retDmg = DescriptionBlocks.Damage(AgiDmg(u, t.ReturnDamageMultiplier), $"{DescriptionBlocks.Num(t.ReturnDamageMultiplier, "0.##")} × ЛОВ", isPure: false);
            string r2Body = gungnir
                ? $"Мгновенно {DescriptionBlocks.Muted($"(LVL {r2Lvl} · радиус {DescriptionBlocks.Num(t.ReturnMaxRange, "0")} · ширина {DescriptionBlocks.Num(t.ReturnRadius * 2f, "0")})")} возвращает гарпун в руку, пробивая всех врагов на обратном пути: {retDmg}, {DescriptionBlocks.Accent($"+{tremor}")} Тремора, {DescriptionBlocks.Ctrl("Tremor Burst")} и {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(t.GungnirHitCooldownReduction, "0.#")}")} КД R за цель."
                : $"Мгновенно {DescriptionBlocks.Muted($"(LVL {r2Lvl} · радиус {DescriptionBlocks.Num(t.ReturnMaxRange, "0")})")} вырывает гарпун из цели ({retDmg}, {DescriptionBlocks.Accent($"+{tremor}")} Тремора и {DescriptionBlocks.Ctrl("Tremor Burst")}) и пробивает всех врагов на обратном пути (ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ReturnRadius * 2f, "0"))}): тот же урон и {DescriptionBlocks.Accent($"+{t.TremorStacks}")} Тремора.";
            desc.Recast("R2 · HARPOON RETURN", r2Body, "Hud/vespa_t2");

            if (gungnir)
            {
                var td = t.DashAbility;
                int tdLvl = td != null ? td.EffectiveCombatLevel(u) : t.EffectiveCombatLevel(u);
                float tdWidth = (td?.HitRadius ?? 120f) * 2f;
                desc.Recast(
                    "D · GUNGNIR RUSH",
                    $"Мгновенный рывок {DescriptionBlocks.Muted($"(LVL {tdLvl} · радиус {DescriptionBlocks.Num(t.ReturnMaxRange, "0")} · ширина {DescriptionBlocks.Num(tdWidth, "0")})")} сквозь препятствия к летящему, воткнутому в землю или в цель гарпуну: прорезает всех на пути на {retDmg}, {DescriptionBlocks.Accent($"+{tremor}")} Тремора, {DescriptionBlocks.Ctrl("Tremor Burst")} и {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(t.GungnirHitCooldownReduction, "0.#")}")} КД R за цель.",
                    "Hud/vespa_e2");
            }

            if (VespaTalents.HasRelic(u))
            {
                string relicDmg = DescriptionBlocks.Damage(AgiDmg(u, VespaTalents.RelicAgiPerTremor), $"{DescriptionBlocks.Num(VespaTalents.RelicAgiPerTremor, "0.##")} × ЛОВ", isPure: false);
                desc.Talent("white", "RELIC", $"{(gungnir ? "Возврат R2 и рывок D" : "Возврат R2 по цели")} наносят дополнительно {relicDmg} за каждый взорванный стак Тремора.");
            }
            if (VespaTalents.HasPerfectAttunement(u))
            {
                desc.Talent("white", "PERFECT ATTUNEMENT", "Воткнутый во врага гарпун даёт обзор на цель и раскрывает её сквозь невидимость.");
            }
            if (VespaTalents.HasInstinct(u))
            {
                desc.Talent("white", "INSTINCT", $"На время подготовки ({DescriptionBlocks.Sec(t.CastTime)}) укрывает круговым щитом 360° {DescriptionBlocks.Guard($"LVL {t.EffectiveCastDefenseLevel(u)}")}.");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual VespaTReturn = new AbilityVisual
        {
            Icon = "Hud/vespa_t2",
            Title = "Harpoon Return",
            Shake = 7.0f,
            ShakeSeconds = 0.24f,
            ExecuteSound = "Vespa/vespa_r_recall",
            Describe = a => DescribeVespaTReturn(a, null),
            DescribeWithUnit = DescribeVespaTReturn,
        };
        static string DescribeVespaTReturn(Ability a, Unit u)
        {
            if (!(a is Core.VespaTReturn tr) || !(tr.Primary is Core.VespaT t)) return null;
            bool gungnir = VespaTalents.HasGungnirMastery(u);
            int tremor = t.TremorStacks + (VespaTalents.HasHarpoonOfReverberation(u) ? VespaTalents.HarpoonReverbBonusTremor : 0);

            var desc = DescriptionBlocks.Create()
                .Summary(gungnir
                    ? "Мгновенно возвращает гарпун в руку, пробивая всех врагов на обратном пути с Tremor Burst и сокращая перезарядку Harpoon Impalement (R)."
                    : "Мгновенно вырывает гарпун из цели с Tremor Burst и поражает всех врагов на обратном пути.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, t.ReturnDamageMultiplier), $"{DescriptionBlocks.Num(t.ReturnDamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Область возврата", $"дальность до {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ReturnMaxRange, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ReturnRadius * 2f, "0"))}")
                .Stat("Тремор", gungnir
                    ? $"{DescriptionBlocks.Accent($"+{tremor}")} Тремора + {DescriptionBlocks.Ctrl("Tremor Burst")} {DescriptionBlocks.Muted("всем на пути")}"
                    : $"{DescriptionBlocks.Accent($"+{tremor}")} Тремора + {DescriptionBlocks.Ctrl("Tremor Burst")} {DescriptionBlocks.Muted($"в цели · +{t.TremorStacks} остальным на пути")}");

            if (gungnir)
            {
                desc.Stat("Снижение КД R", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(t.GungnirHitCooldownReduction, "0.#")}")} за цель {DescriptionBlocks.Muted($"(мин. {DescriptionBlocks.Sec(t.GungnirMinCooldown, "0.#")})")}");
            }
            if (VespaTalents.HasRelic(u))
            {
                string relicDmg = DescriptionBlocks.Damage(AgiDmg(u, VespaTalents.RelicAgiPerTremor), $"{DescriptionBlocks.Num(VespaTalents.RelicAgiPerTremor, "0.##")} × ЛОВ", isPure: false);
                desc.Talent("white", "RELIC", $"Дополнительно {relicDmg} за каждый взорванный стак Тремора.");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual VespaTDash = new AbilityVisual
        {
            Icon = "Hud/vespa_e2",
            Title = "Gungnir Rush",
            DashClip = "lancer2_gae_bolg_cast",
            DashMinStartTime = 0.75f,
            DashRate = 4.5f,
            RecoveryLock = 0.10f,
            RecoveryRate = 1.2f,
            Shake = 6.0f,
            ShakeSeconds = 0.22f,
            DashSound = "Vespa/vespa_e2_dash",
            Describe = a => DescribeVespaTDash(a, null),
            DescribeWithUnit = DescribeVespaTDash,
        };
        static string DescribeVespaTDash(Ability a, Unit u)
        {
            if (!(a is Core.VespaTDash td) || !(td.Primary is Core.VespaT t)) return null;
            int tremor = t.TremorStacks + (VespaTalents.HasHarpoonOfReverberation(u) ? VespaTalents.HarpoonReverbBonusTremor : 0);

            var desc = DescriptionBlocks.Create()
                .Summary("Мгновенный рывок сквозь препятствия к летящему, воткнутому в землю или застрявшему в цели гарпуну. Прорезает всех врагов на пути с Tremor Burst и возвращает гарпун в руку.")
                .Stat("Урон", DescriptionBlocks.Damage(AgiDmg(u, t.ReturnDamageMultiplier), $"{DescriptionBlocks.Num(t.ReturnDamageMultiplier, "0.##")} × ЛОВ", isPure: false))
                .Stat("Рывок", $"радиус активации {DescriptionBlocks.Val(DescriptionBlocks.Num(t.ReturnMaxRange, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(td.HitRadius * 2f, "0"))} {DescriptionBlocks.Muted($"· проход за цель {DescriptionBlocks.Num(td.ImpaledOvershoot, "0")}")}")
                .Stat("Тремор", $"{DescriptionBlocks.Accent($"+{tremor}")} Тремора + {DescriptionBlocks.Ctrl("Tremor Burst")} {DescriptionBlocks.Muted("всем на пути")}")
                .Stat("Снижение КД R", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(t.GungnirHitCooldownReduction, "0.#")}")} за цель {DescriptionBlocks.Muted($"(мин. {DescriptionBlocks.Sec(t.GungnirMinCooldown, "0.#")})")}");

            if (VespaTalents.HasRelic(u))
            {
                string relicDmg = DescriptionBlocks.Damage(AgiDmg(u, VespaTalents.RelicAgiPerTremor), $"{DescriptionBlocks.Num(VespaTalents.RelicAgiPerTremor, "0.##")} × ЛОВ", isPure: false);
                desc.Talent("white", "RELIC", $"Дополнительно {relicDmg} за каждый взорванный стак Тремора.");
            }
            return desc.ToString();
        }

        static readonly AbilityVisual VespaGuard = new AbilityVisual
        {
            Icon = "Hud/vespa_guard",
            Title = "Cautious Movement",
            ExecuteSound = "Vespa/vespa_r_recall",
            Describe = a => DescribeVespaGuard(a, null),
            DescribeWithUnit = DescribeVespaGuard,
        };
        static string DescribeVespaGuard(Ability a, Unit u)
        {
            if (!(a is Core.VespaGuard g)) return null;
            int defLvl = g.EffectiveDefenseLevel(u);
            bool hwando = VespaTalents.HasHwando(u);
            return DescriptionBlocks.Create()
                .Summary("Встаёт в защитную стойку в выбранном направлении, блокируя атаки и отражая вражеские снаряды перед собой. Заблокированный урон пополняет полосу Shin (心), не расходуя активный Shin.")
                .Stat("Защитная стойка", $"до {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.StanceDuration, "0.#"))} · сектор {DescriptionBlocks.Val($"{DescriptionBlocks.Num(g.DefenseAngle, "0")}°")} · {DescriptionBlocks.Guard($"LVL {defLvl}")}")
                .Stat("Отражение", "блокирует атаки и отражает вражеские снаряды обратно")
                .Note(hwando
                    ? "Во время стойки другие действия недоступны; при пробитии, оглушении или истечении времени отскок не срабатывает. Уровень щита растёт на +1 при активном Shin (Hwando)."
                    : "Во время стойки другие действия недоступны; при пробитии, оглушении или истечении времени отскок не срабатывает.")
                .Recast(
                    "T2 · ОТСКОК НАЗАД",
                    $"Повторное нажатие {DescriptionBlocks.Val("T")} отменяет стойку и мгновенно отскакивает назад на {DescriptionBlocks.Val(DescriptionBlocks.Num(g.BackstepDistance, "0"))}, перепрыгивая препятствия и сохраняя направление взгляда.",
                    "Hud/vespa_guard")
                .ToString();
        }

        static readonly AbilityVisual VespaGuardRecast = new AbilityVisual
        {
            Icon = "Hud/vespa_guard",
            Title = "Cautious Movement — Отскок",
            DashClip = "lancer2_micro_jump_back",
            DashRate = 1.45f,
            ExecuteSound = "Vespa/vespa_w_dash",
            Describe = a => DescribeVespaGuardRecast(a, null),
            DescribeWithUnit = DescribeVespaGuardRecast,
        };
        static string DescribeVespaGuardRecast(Ability a, Unit u)
        {
            if (!(a is Core.VespaGuardRecast r) || !(r.Primary is Core.VespaGuard g)) return null;
            return DescriptionBlocks.Create()
                .Summary("Отменяет защитную стойку Cautious Movement и мгновенно совершает отскок назад, перепрыгивая препятствия и сохраняя направление взгляда.")
                .Stat("Отскок назад", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(g.BackstepDistance, "0"))} {DescriptionBlocks.Muted("(сквозь препятствия)")}")
                .ToString();
        }

        static readonly AbilityVisual VespaCombo = new AbilityVisual
        {
            Icon = "Hud/vespa_g",
            Title = "Rend Space",
            Describe = a => DescribeVespaCombo(a, null),
            DescribeWithUnit = DescribeVespaCombo,
        };
        static string DescribeVespaCombo(Ability a, Unit u)
        {
            if (!(a is Core.VespaCombo c)) return null;
            float totalMult = c.ThrowDamageMultiplier + c.SlashCount * c.SlashDamageMultiplier + c.FinisherDamageMultiplier;
            return DescriptionBlocks.Create()
                .Summary($"После громкой подготовки бросает гарпун вперёд. Попадание фиксирует цель, Веспа перехватывает гарпун за её спиной, {DescriptionBlocks.Val(c.SlashCount.ToString())} раза прорубается сквозь неё и завершает серию ударом Rend Space.")
                .Stat("Суммарный урон", DescriptionBlocks.Damage(AgiDmg(u, totalMult), $"{DescriptionBlocks.Num(totalMult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Бросок гарпуна", $"{DescriptionBlocks.Damage(AgiDmg(u, c.ThrowDamageMultiplier), $"{DescriptionBlocks.Num(c.ThrowDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"· +{c.ThrowTremorStacks} Тремора · дальность {DescriptionBlocks.Num(c.ProjectileRange, "0")} · ширина {DescriptionBlocks.Num(c.ProjectileRadius * 2f, "0")}")}")
                .Stat($"Проходы (×{c.SlashCount})", $"{DescriptionBlocks.Damage(AgiDmg(u, c.SlashDamageMultiplier), $"{DescriptionBlocks.Num(c.SlashDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"за удар · +{c.SlashTremorStacks} Тремора")}")
                .Stat("Финал Rend Space", $"{DescriptionBlocks.Damage(AgiDmg(u, c.FinisherDamageMultiplier), $"{DescriptionBlocks.Num(c.FinisherDamageMultiplier, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"· +{c.FinisherTremorStacks} Тремора +")} {DescriptionBlocks.Ctrl("Tremor Burst")}")
                .Note("В раундах требует реликвию Distortion detective. Подготовка и серия слышны всем и раскрывают Веспу сквозь туман войны; с момента захвата цели Веспа неуязвима к прерыванию.")
                .ToString();
        }

        static Texture2D LoadHudIcon(ref Texture2D cache, ref bool loaded, string path)
        {
            if (!loaded)
            {
                loaded = true;
                cache = Resources.Load<Texture2D>(path);
            }
            return cache;
        }

        static Texture2D vespaTremorIcon, vespaTremorHemorrhageIcon, vespaTremorReverbIcon, vespaTremorEntangledIcon, leiHengTremorScorchIcon;
        static Texture2D vespaYellowHarpoonIcon, vespaLightningFastIcon, vespaMangIcon, vespaShinIcon, vespaBleedIcon;
        static bool vespaTremorLoaded, vespaTremorHemorrhageLoaded, vespaTremorReverbLoaded, vespaTremorEntangledLoaded, leiHengTremorScorchLoaded;
        static bool vespaYellowHarpoonLoaded, vespaLightningFastLoaded, vespaMangLoaded, vespaShinLoaded, vespaBleedLoaded;

        internal static Texture2D VespaTremorIcon =>
            LoadHudIcon(ref vespaTremorIcon, ref vespaTremorLoaded, "Hud/vespa_tremor");
        internal static Texture2D VespaTremorHemorrhageIcon =>
            LoadHudIcon(ref vespaTremorHemorrhageIcon, ref vespaTremorHemorrhageLoaded, "Hud/vespa_tremor_hemorrhage");
        internal static Texture2D VespaTremorReverbIcon =>
            LoadHudIcon(ref vespaTremorReverbIcon, ref vespaTremorReverbLoaded, "Hud/vespa_tremor_reverb");
        internal static Texture2D VespaTremorEntangledIcon =>
            LoadHudIcon(ref vespaTremorEntangledIcon, ref vespaTremorEntangledLoaded, "Hud/vespa_tremor_entangled");
        internal static Texture2D LeiHengTremorScorchIcon =>
            LoadHudIcon(ref leiHengTremorScorchIcon, ref leiHengTremorScorchLoaded, "Hud/lei_heng_tremor_scorch");

        internal static Texture2D VespaTremorIconFor(TremorModifier tremor)
        {
            if (tremor != null)
            {
                bool hemorrhage = tremor.Flavors.HasFlag(TremorFlavor.Hemorrhage) || VespaTalents.HasBeesting(tremor.Caster);
                bool reverb = tremor.Flavors.HasFlag(TremorFlavor.Reverb) || VespaTalents.HasWaspsting(tremor.Caster);
                bool scorch = tremor.Flavors.HasFlag(TremorFlavor.Scorch) || LeiHengTalents.HasTiantuiStarsBlade(tremor.Caster);
                int activeFlavors = (hemorrhage ? 1 : 0) + (reverb ? 1 : 0) + (scorch ? 1 : 0);
                if (activeFlavors >= 2 && VespaTremorEntangledIcon != null)
                    return VespaTremorEntangledIcon;
                if (scorch && LeiHengTremorScorchIcon != null)
                    return LeiHengTremorScorchIcon;
                if (reverb && VespaTremorReverbIcon != null)
                    return VespaTremorReverbIcon;
                if (hemorrhage && VespaTremorHemorrhageIcon != null)
                    return VespaTremorHemorrhageIcon;
            }
            return VespaTremorIcon;
        }

        internal static Texture2D VespaYellowHarpoonIcon =>
            LoadHudIcon(ref vespaYellowHarpoonIcon, ref vespaYellowHarpoonLoaded, "Hud/vespa_yellow_harpoon");
        internal static Texture2D VespaLightningFastIcon =>
            LoadHudIcon(ref vespaLightningFastIcon, ref vespaLightningFastLoaded, "Hud/vespa_lightning_fast");
        internal static Texture2D VespaMangIcon =>
            LoadHudIcon(ref vespaMangIcon, ref vespaMangLoaded, "Hud/vespa_mang");
        internal static Texture2D VespaShinIcon =>
            LoadHudIcon(ref vespaShinIcon, ref vespaShinLoaded, "Hud/vespa_shin");
        internal static Texture2D VespaBleedIcon =>
            LoadHudIcon(ref vespaBleedIcon, ref vespaBleedLoaded, "Hud/vespa_bleed");
    }
}
