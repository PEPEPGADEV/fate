using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal const string LeiHengCigarExhaleEffect = "particles/main/heroes/lei_heng/lei_heng_cigar_exhale.vpcf";

        static Texture2D leiHengBurnIcon;
        static bool leiHengBurnLoaded;

        internal static Texture2D LeiHengBurnIcon =>
            LoadHudIcon(ref leiHengBurnIcon, ref leiHengBurnLoaded, "Hud/lei_heng_burn");

        static string LhDmg(Unit u, float mult) =>
            u != null ? $" ({Mathf.RoundToInt(Core.LeiHengD.AttackPower(u) * mult)})" : "";

        static int LhTremor(Unit u, int baseStacks) =>
            baseStacks + (LeiHengTalents.HasLeiHengRed(u) ? LeiHengTalents.Red1BonusTremor : 0);

        static bool LhHasSavageLoaded(Core.LeiHengD d) =>
            d != null && d.Ammo > 0 && d.LoadedKind == LeiHengAmmoKind.Savage;

        static readonly AbilityVisual LeiHengD = new AbilityVisual
        {
            Icon = "Hud/lei_heng_d",
            Title = "Reloading Tiantui Star's Blade",
            Clip = "reload",
            Rate = 1.64f,
            PlayOutRate = 1.25f,
            Describe = a => DescribeLeiHengD(a, null),
            DescribeWithUnit = DescribeLeiHengD,
        };

        static readonly AbilityVisual LeiHengDSavage = new AbilityVisual
        {
            Icon = "Hud/lei_heng_savage_ammo",
            Title = "Reloading Tiantui Star's Blade · Savage",
            Clip = "reload",
            Rate = 1.64f,
            PlayOutRate = 1.25f,
            Describe = a => DescribeLeiHengD(a, null),
            DescribeWithUnit = DescribeLeiHengD,
        };

        static string DescribeLeiHengD(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengD d)) return null;
            int maxAmmo = d.EffectiveMaxAmmo(u);
            float castSec = d.CastTimeFor(u);
            bool red1 = LeiHengTalents.HasLeiHengRed(u);
            bool red2 = LeiHengTalents.HasTiantuiStar(u);
            bool savageNow = LhHasSavageLoaded(d);
            int tremorPerHit = LhTremor(u, 1);
            float dashPct = savageNow ? d.SavageDashSpeedBonusPct : d.DashSpeedBonusPct;
            string roundLabel = savageNow ? "Savage Tigermark Round" : "Tigermark Round";
            string burnLabel = savageNow ? "×2 Burn" : "Burn";

            string text = $"Стартует с {maxAmmo} Tigermark Round. Пока заряжены {roundLabel}, рывки и прыжок R быстрее на +{dashPct:0}%, " +
                          $"а умения тратят по 1 патрону за удар {(red2 ? "(R также тратит 1 патрон)" : "(R тратит все оставшиеся)")} и накладывают {burnLabel} ({d.BurnDpsPerStack:0} маг. урона/с за стак). " +
                          $"Каждый удар умений вешает +{tremorPerHit} Тремор (E и R взрывают Tremor Burst).\n" +
                          $"Активно ({castSec:0.##} с каст, КД {d.EffectiveCooldown(u):0.#} с): перезаряжает барабан до {maxAmmo}/{maxAmmo}" +
                          (red2 ? " усиленными Savage Tigermark Round." : ".");

            if (LeiHengTalents.HasReloadMastery(u))
                text += $"\nReload Mastery: фактическое пополнение патронов (D) сокращает КД Q/W/E/R на {LeiHengTalents.ReloadMasteryCooldownReduction:0.#} с (контр-D без пополнения не срабатывает).";
            if (LeiHengTalents.HasPowderChoke(u))
                text += $"\nPowder Choke: Burn дополнительно снижает скорость бега на {LeiHengTalents.PowderChokeMoveSlowPct:0}% и лечение на {LeiHengTalents.PowderChokeHealReductionPct:0}%.";
            if (LeiHengTalents.HasBladeDeflection(u))
                text += $"\nBlade Deflection: удары клинком (не рывки) отражают вражеские снаряды LVL {LeiHengTalents.BladeDeflectionMaxLevel}.";
            if (LeiHengTalents.HasCapoIIII(u))
                text += $"\nCapo IIII: во время перезарядки получает защиту от прожектайлов LVL {d.EffectiveDefenseLevel(u)}; " +
                        $"ближняя атака с уроном любого LVL обнуляется (без урона и эффектов, прерывая рывок/каст врага) и запускает контратаку Double Slash LVL {d.EffectiveCounterCombatLevel(u, out _)} " +
                        $"(с дорывом при дистанции > {LeiHengTalents.CapoCounterInstantSlashRange:0} u; 2 удара со станами {LeiHengTalents.CapoCounterStunHit1:0.##} с и {LeiHengTalents.CapoCounterStunHit2:0.0#} с и отталкиванием, пробивает щиты ниже LVL {LeiHengTalents.CapoCounterCombatLevel}), после чего завершает перезарядку.";
            if (LeiHengTalents.HasTiantuiStarsBlade(u))
                text += $"\nTiantui Star's Blade [天退星刀]: накладывает Tremor - Scorch (+{d.ScorchDamagePerBurn:0} маг. урона за стак Burn и +{LeiHengTalents.ScorchBonusBurnStacks} Burn при Tremor Burst; стакается в Amplitude Entanglement).";
            if (red1)
            {
                int dmgDropPct = Mathf.RoundToInt((1f - LeiHengTalents.Red1DamageFactor) * 100f);
                text += $"\nLei Heng: пополнение патронов 1× за раунд" +
                        (LeiHengTalents.HasCapoIIII(u) ? " (с Capo IIII D всё ещё работает как контр; старт с полным барабаном не тратит перезарядку раунда и не запускает Reload Mastery)" : "") +
                        $", +{LeiHengTalents.Red1BonusTremor} Тремор со всех скиллов, Tanglecleaver (R) +{LeiHengTalents.Red1TanglecleaverBaseBonus:0.##}× к базе, весь урон (кроме Burn) −{dmgDropPct}%. " +
                        $"Потрачено патронов: {d.RoundsSpentThisRound}/{LeiHengTalents.ShinRequiredRoundsSpent} до Shin (心) - Tiantui Star.";
            }
            if (red2)
            {
                text += $"\nTiantui Star [天退星]: Savage Tigermark Round (+{d.SavageDashSpeedBonusPct:0}% скорости рывков, ×2 Burn), R тратит лишь 1 патрон вместо всего барабана, " +
                        $"−{LeiHengTalents.BulletSpendCooldownReduction:0.#} с КД Q/W/E/R/F и +1 Overheat за потраченный патрон (Overheat от R и комбо G начисляется уже после приземления/финишера). " +
                        $"С патронами уровни атак +{LeiHengTalents.LoadedLevelBonus}, без патронов {LeiHengTalents.EmptyLevelPenalty} (не влияет на уровни защит).";
            }
            return text;
        }

        static readonly AbilityVisual LeiHengQ = new AbilityVisual
        {
            Icon = "Hud/lei_heng_q",
            Title = "Double Slash - Blast [爆]",
            Clip = "skill_3",
            Rate = 0.85f,
            DashClip = "skill_3",
            DashContinuesClip = true,
            DashRate = 1.60f,
            RecoveryLock = 0.08f,
            RecoveryRate = 1.25f,
            PlayOutRate = -1f,
            FinishShake = 5.5f,
            FinishShakeSeconds = 0.16f,
            Describe = a => DescribeLeiHengSlashDash(a, null, recastHits: 1),
            DescribeWithUnit = (a, u) => DescribeLeiHengSlashDash(a, u, recastHits: 1),
        };

        static string DescribeLeiHengSlashDash(Ability a, Unit u, int recastHits)
        {
            if (!(a is Core.LeiHengSlashDashBase s)) return null;
            var d = Core.LeiHengD.Of(u);
            bool savage = LhHasSavageLoaded(d);
            int burn = savage ? s.SavageBurnStacks : s.BurnStacks;
            int tremor = LhTremor(u, s.TremorStacks);

            float dmgPer10Pct = Core.LeiHengSlashDashBase.SpeedBonusDamageRatio * 10f;
            float maxSpeedDmgPct = Core.LeiHengSlashDashBase.MaxSpeedBonusDamagePct;
            return $"Зарядка рывка {s.MinChargeTime:0.##}–{s.CastTime:0.##} с (LVL {s.EffectiveCombatLevel(u)}): чем дольше зарядка, тем выше скорость ({s.MinDashSpeed:0}–{s.MaxDashSpeed:0}" +
                   (LeiHengTalents.HasLetsDance(u) ? $", +{LeiHengTalents.LetsDanceDashSpeedBonusPct:0}% на полной зарядке" : "") + ") " +
                   $"и урон ({s.MinDamageMultiplier:0.##}–{s.MaxDamageMultiplier:0.##}×{LhDmg(u, s.MaxDamageMultiplier)}; каждые +10% бонусной скорости рывка дают +{dmgPer10Pct:0.#}% урона, до +{maxSpeedDmgPct:0}%), вешает +{tremor} Тремор (и +{burn} Burn с патроном)" +
                   (LeiHengTalents.HasStaggeringStrength(u) ? $" и оглушает на {LeiHengTalents.StaggeringStrengthStunDuration:0.#} с" : "") +
                   ". Прорезает всех врагов на пути; нажатие любого другого умения (включая рекаст) останавливает рывок в текущей точке.\n" +
                   $"Рекаст ({s.RecastWindow:0.#} с): {(recastHits == 1 ? "1 разрез" : $"{recastHits} разреза")}. " +
                   $"Вблизи (≤ {s.CloseRange:0} u): без рывка делает серию из {s.CloseHitCount} ударов по {s.CloseDamageMultiplier:0.##}×{LhDmg(u, s.CloseDamageMultiplier)} " +
                   $"(+{s.CloseBlastBonusMultiplier:0.##}× и +{burn} Burn с патроном), +{tremor} Тремор и отталкивание на каждом ударе ({s.CloseHitKnockbackDistance:0} u / финальный {s.CloseFinalKnockbackDistance:0} u).";
        }

        static readonly AbilityVisual LeiHengQRecast = new AbilityVisual
        {
            Icon = "Hud/lei_heng_q2",
            Title = "Double Slash - Blast [爆] · Разрез",
            Clip = "skill_1_q2",
            Rate = 1.65f,
            Tail = 0.24f,
            TailRate = 1.20f,
            PlayOutRate = 1.15f,
            Shake = 7.0f,
            ShakeSeconds = 0.18f,
            Describe = a => DescribeLeiHengQRecast(a, null),
            DescribeWithUnit = DescribeLeiHengQRecast,
        };

        static string DescribeLeiHengQRecast(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengQRecast q2)) return null;
            int tremor = LhTremor(u, q2.TremorStacks);
            return $"Останавливает рывок Q в текущей точке и наносит 1 разрез {q2.SlashAngle:0}° (радиус {q2.SlashRadius:0}, LVL {q2.EffectiveCombatLevel(u)}): " +
                   $"{q2.DamageMultiplier:0.##}× силы атаки{LhDmg(u, q2.DamageMultiplier)} маг. урона, +{tremor} Тремор и отталкивание ({q2.KnockbackDistance:0} u) " +
                   $"(+{q2.TigermarkBonusMultiplier:0.##}× и +{q2.BurnStacks} Burn с Tigermark; +{q2.SavageBonusMultiplier:0.##}× и +{q2.SavageBurnStacks} Burn с Savage).";
        }

        static readonly AbilityVisual LeiHengW = new AbilityVisual
        {
            Icon = "Hud/lei_heng_w",
            Title = "Triple Slash - Blast [爆]",
            Clip = "skill_3",
            Rate = 0.85f,
            DashClip = "skill_3",
            DashContinuesClip = true,
            DashRate = 1.60f,
            RecoveryLock = 0.08f,
            RecoveryRate = 1.25f,
            PlayOutRate = -1f,
            FinishShake = 6.5f,
            FinishShakeSeconds = 0.18f,
            Describe = a => DescribeLeiHengSlashDash(a, null, recastHits: 2),
            DescribeWithUnit = (a, u) => DescribeLeiHengSlashDash(a, u, recastHits: 2),
        };

        static readonly AbilityVisual LeiHengWRecast = new AbilityVisual
        {
            Icon = "Hud/lei_heng_w2",
            Title = "Triple Slash - Blast [爆] · Двойной разрез",
            Clip = "skill_1_q2",
            Rate = 1.65f,
            Tail = 0.24f,
            TailRate = 1.20f,
            PlayOutRate = 1.15f,
            Shake = 7.5f,
            ShakeSeconds = 0.20f,
            Describe = a => DescribeLeiHengWRecast(a, null),
            DescribeWithUnit = DescribeLeiHengWRecast,
        };

        static string DescribeLeiHengWRecast(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengWRecast w2)) return null;
            int tremor = LhTremor(u, w2.TremorStacks);
            return $"Останавливает рывок W в текущей точке и наносит 2 последовательных разреза {w2.SlashAngle:0}° (радиус {w2.SlashRadius:0}, LVL {w2.EffectiveCombatLevel(u)}): " +
                   $"по {w2.DamageMultiplier:0.##}× силы атаки{LhDmg(u, w2.DamageMultiplier)}, +{tremor} Тремор и отталкивание на каждом ударе ({w2.Hit1KnockbackDistance:0} u и {w2.KnockbackDistance:0} u) " +
                   $"(+{w2.TigermarkBonusMultiplier:0.##}× и +{w2.BurnStacks} Burn с Tigermark; +{w2.SavageBonusMultiplier:0.##}× и +{w2.SavageBurnStacks} Burn с Savage за каждый удар).";
        }

        static readonly AbilityVisual LeiHengE = new AbilityVisual
        {
            Icon = "Hud/lei_heng_e",
            Title = "Blasting Shatterslash [爆碎斬]",
            Clip = "skill_2",
            Rate = 1.08f,
            Tail = 0f,
            PlayOutRate = -1f,
            Shake = 8.0f,
            ShakeSeconds = 0.20f,
            Describe = a => DescribeLeiHengE(a, null),
            DescribeWithUnit = DescribeLeiHengE,
        };

        static string DescribeLeiHengE(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengE e)) return null;
            int tremor = LhTremor(u, e.TremorPerHit);
            return $"Низкая стойка зажигания ({e.CastTime:0.##} с, можно доводить направление), затем 3 шага-разреза (+{tremor} Тремор и трата до 1 патрона за удар: " +
                   $"+{e.BlastBonusPerHit:0.##}× и +{e.BurnPerBlast} Burn с Tigermark; +{e.SavageBonusPerHit:0.##}× и +{e.SavageBurnPerBlast} Burn с Savage): " +
                   $"удары 1–2 LVL {e.EffectiveCombatLevel(u)} ({e.Hit1Multiplier:0.##}×{LhDmg(u, e.Hit1Multiplier)} и {e.Hit2Multiplier:0.##}×{LhDmg(u, e.Hit2Multiplier)}, отталкивание {e.Hit1KnockbackDistance:0}/{e.Hit2KnockbackDistance:0} u) " +
                   $"и восходящий реактивный 3-й удар LVL {e.EffectiveHit3Level(u)} ({e.Hit3Multiplier:0.##}×{LhDmg(u, e.Hit3Multiplier)}), " +
                   $"отталкивающий ({e.Hit3KnockbackDistance:0} u), подбрасывающий врагов и взрывающий Tremor Burst.";
        }

        static readonly AbilityVisual LeiHengR = new AbilityVisual
        {
            Icon = "Hud/lei_heng_r",
            Title = "Tanglecleaver [快刀亂麻]",
            Clip = "skill_3",
            Rate = 0.85f,
            DashClip = "tanglecleaver",
            DashContinuesClip = false,
            DashRate = 1.18f,
            RecoveryLock = 0.18f,
            RecoveryRate = 1.15f,
            PlayOutRate = 1.10f,
            FinishShake = 11.5f,
            FinishShakeSeconds = 0.28f,
            Describe = a => DescribeLeiHengR(a, null),
            DescribeWithUnit = DescribeLeiHengR,
        };

        static string DescribeLeiHengR(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengR r)) return null;
            var d = Core.LeiHengD.Of(u);
            bool red2 = LeiHengTalents.HasTiantuiStar(u);
            bool savage = LhHasSavageLoaded(d);
            string ammoName = savage ? "Savage Tigermark Round" : "Tigermark Round";
            float baseMult = r.EffectiveBaseDamageMultiplier(u);
            float bonusMult = savage ? r.SavageBonusMultiplier : r.TigermarkBonusMultiplier;
            int burnPerRound = savage ? r.SavageBurnStacks : r.BurnStacks;
            int tremor = LhTremor(u, r.TremorStacks);
            float dmgPer10Pct = Core.LeiHengSlashDashBase.SpeedBonusDamageRatio * 10f;
            float maxSpeedDmgPct = Core.LeiHengSlashDashBase.MaxSpeedBonusDamagePct;

            string ammoClause = red2
                ? $"Тратит 1 {ammoName} (+{bonusMult:0.##}× к базе и +{burnPerRound} Burn; Overheat начисляется уже после приземления), "
                : $"Тратит все оставшиеся {ammoName} (+{bonusMult:0.##}× к базе и +{burnPerRound} Burn за каждый потраченный патрон), ";

            return $"Подготовка {r.CastTime:0.##} с и прыжковый удар LVL {r.EffectiveCombatLevel(u)} на расстояние до {r.LeapRange:0} (скорость {r.LeapSpeed:0}) через здания и препятствия. " +
                   ammoClause +
                   $"при приземлении в радиусе {r.SlamRadius:0} наносит {baseMult:0.##}×{LhDmg(u, baseMult)} — урон растёт от бонусной скорости рывка (+{dmgPer10Pct:0.#}% за каждые +10%, до +{maxSpeedDmgPct:0}%), подбрасывает вверх и оглушает на {r.SlamStunDuration:0.##} с (независимо от Тремора), вешает +{tremor} Тремор, замедляет на {r.SlowPercent:0}% на {r.SlowDuration:0.0#} с и детонирует Tremor Burst. " +
                   $"При трате патронов внешняя взрывная волна ({r.SlamRadius:0}–{r.BlastOuterRadius:0} u) наносит 50% урона, вешает +{tremor} Тремор, Burn и замедление (без Tremor Burst).";
        }

        static readonly AbilityVisual LeiHengF = new AbilityVisual
        {
            Icon = "Hud/lei_heng_f",
            Title = "Chachihu [揷翅虎]",
            Shake = 4.5f,
            ShakeSeconds = 0.12f,
            Describe = a => DescribeLeiHengF(a, null),
            DescribeWithUnit = DescribeLeiHengF,
        };

        static string DescribeLeiHengF(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengF f)) return null;
            bool extreme = LeiHengTalents.HasLeiHengRed(u);
            bool hunt = LeiHengTalents.HasUnrelentingHunt(u);

            string passive = extreme
                ? $"Пассивно (Extreme Strength [極力]): каждый удар своими умениями (не Burn и не предметы) даёт 1 стак, плюс 1 стак за каждые 10% потерянного HP (макс. {f.EffectiveMaxStacks(u)}, не уменьшается). " +
                  $"Каждый стак даёт +{f.InnerStrengthStrengthPerStack:0.#} силы, +{f.InnerStrengthMoveSpeedPerStack:0} скорости бега, " +
                  $"+{LeiHengTalents.ExtremeStrengthMrPerStack * 100f:0.#}% маг. защиты и +{LeiHengTalents.ExtremeStrengthDashSpeedPctPerStack:0.#}% скорости рывков. " +
                  $"Вне боя {LeiHengTalents.OutOfCombatRegenDelay:0.#} с — регенерация {LeiHengTalents.OutOfCombatRegenPctPerSec:0.#}% макс. HP/с."
                : $"Пассивно (Inner Strength [底力]): каждый удар своими умениями (не Burn и не предметы) даёт 1 стак, плюс 1 стак за каждые 10% потерянного HP (макс. {f.InnerStrengthMaxStacks}). " +
                  $"Каждый стак даёт +{f.InnerStrengthStrengthPerStack:0.#} силы и +{f.InnerStrengthMoveSpeedPerStack:0} скорости бега. " +
                  $"Накопленные стаки сбрасываются через {f.InnerStrengthOutOfCombatTime:0.#} с вне боя (поддерживается только своими умениями или получением урона; предметы не продлевают).";

            string active = hunt
                ? $"Активно (Chachihu's Hunt [揷翅虎] — мгновенно, дальность {f.PreyCastRange:0}, КД {f.EffectiveCooldown(u):0.#} с): вешает неразвеиваемую метку Prey на {f.PreyDuration:0.#} с (не более 1 цели), " +
                  $"раскрывает цель сквозь туман войны и даёт Лэй Хэну +1 LVL при столкновении скиллов против неё. " +
                  $"Можно применить на вражеского Мастера — он не сможет сбежать из боя {LeiHengTalents.PreyMasterTrapDuration:0.#} с даже без стана."
                : $"Активно (1× за раунд, мгновенно на цель, дальность {f.PreyCastRange:0}): вешает развеиваемую метку Prey на {f.PreyDuration:0.#} с (не более 1 цели). " +
                  "При столкновении скиллов против цели с Prey уровни Лэй Хэна выше на +1.";

            return $"{passive}\n{active}";
        }

        static readonly AbilityVisual LeiHengT = new AbilityVisual
        {
            Icon = "Hud/lei_heng_t",
            Title = "Winged Tiger",
            Describe = a => DescribeLeiHengT(a, null),
            DescribeWithUnit = DescribeLeiHengT,
        };

        static string DescribeLeiHengT(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengT t)) return null;
            bool shinMode = u != null && Core.LeiHengT.UsesShinCooldownMode(u);
            float mult = u != null
                ? (shinMode
                    ? Core.LeiHengD.ComputeDashSpeedMultiplier(u, Core.LeiHengAmmoKind.None)
                    : Core.LeiHengD.DashSpeedMultiplier(u))
                : 1f;
            float effSpeed = t.DashSpeed * mult;
            string speedText = u != null && mult > 1.001f
                ? $"{effSpeed:0} (база {t.DashSpeed:0})"
                : $"{t.DashSpeed:0}";
            if (shinMode)
            {
                return $"Талант Winged Tiger (Shin (心) — без патронов, КД {t.EffectiveCooldown(u):0.#} с): быстрый рывок в указанном направлении на {t.DashDistance:0} u со скоростью {speedText} " +
                       "(при нажатии отменяет активный рывок Q/W в текущей точке). Не тратит патроны и не ограничен перезарядкой.";
            }
            string text = $"Талант Winged Tiger (КД {t.EffectiveCooldown(u):0.#} с, требует 1 патрон): быстрый рывок в указанном направлении на {t.DashDistance:0} u со скоростью {speedText} " +
                          $"(при нажатии отменяет активный рывок Q/W в текущей точке). До {t.MaxUsesBeforeReload} применений до следующей перезарядки (D). " +
                          $"Под Shin (心) не тратит патроны и получает КД {LeiHengTalents.WingedTigerShinCooldown:0.#} с.";
            if (u != null)
                text += $" Осталось применений до перезарядки: {t.UsesRemaining}/{t.MaxUsesBeforeReload}.";
            return text;
        }

        static readonly AbilityVisual LeiHengCombo = new AbilityVisual
        {
            Icon = "Hud/lei_heng_g",
            Title = "Безупречный Шквал Истребителя Тигров [超絕猛虎殺擊亂斬]",
            UnavailableStatus = "НУЖНА РЕЛИКВИЯ",
            Clip = "skill_3",
            Rate = 0.68f,
            Shake = 14.0f,
            ShakeSeconds = 0.35f,
            Describe = a => DescribeLeiHengCombo(a, null),
            DescribeWithUnit = DescribeLeiHengCombo,
        };

        static readonly AbilityVisual LeiHengComboReady = new AbilityVisual
        {
            Icon = "Hud/lei_heng_g_ready",
            Title = "Безупречный Шквал Истребителя Тигров [超絕猛虎殺擊亂斬]",
            UnavailableStatus = "НУЖНА РЕЛИКВИЯ",
            Clip = "skill_3",
            Rate = 0.68f,
            Shake = 14.0f,
            ShakeSeconds = 0.35f,
            Describe = a => DescribeLeiHengCombo(a, null),
            DescribeWithUnit = DescribeLeiHengCombo,
        };

        static string DescribeLeiHengCombo(Ability a, Unit u)
        {
            if (!(a is Core.LeiHengCombo g)) return null;
            int passTremor = LhTremor(u, g.PassTremorStacks);
            int finTremor = LhTremor(u, g.FinisherTremorStacks);
            float scorchPerBurn = Core.LeiHengD.Of(u)?.ScorchDamagePerBurn ?? 20f;
            return $"Требует реликвию Tributary Cigars (1× за раунд). Зажигает 1 кольцо Манг (望) на клинке ({g.CastTime:0.##} с), заряжает полный барабан Savage Tigermark и совершает рывок LVL {g.EffectiveCombatLevel(u)} на {g.RushDistance:0}. " +
                   $"При попадании по герою или активному Мастеру захватывает цель (Prey +1 LVL, 6.5 с) и проводит {g.PassCount} стремительных линейных проходов через неё (ширина линии {g.ComboLineHalfWidth * 2f:0} u) по {g.PassDamageMultiplier:0.##}×{LhDmg(u, g.PassDamageMultiplier)} (+{g.PassBurnStacks} Burn и +{passTremor} Тремор за проход; оставляет цели на ≥1 HP), затягивая всех врагов на линии пролёта, " +
                   $"входит в повторную стойку зажигания ({g.ReIgniteDuration:0.##} с) и обрушивает 6-й воздушный удар по всем захваченным целям и врагам в кратере радиуса {g.FinisherAoeRadius:0} на {g.FinisherDamageMultiplier:0.##}×{LhDmg(u, g.FinisherDamageMultiplier)} " +
                   $"(+{g.FinisherBurnStacks} Burn, +{finTremor} Тремор) с детонацией Tremor - Scorch ({scorchPerBurn:0} маг. урона за стак Burn); выжившие цели подбрасываются вверх, оглушаются на {g.FinisherStunDuration:0.##} с (независимо от Тремора) и отбрасываются на {g.FinisherKnockbackDistance:0} u.";
        }
    }
}
