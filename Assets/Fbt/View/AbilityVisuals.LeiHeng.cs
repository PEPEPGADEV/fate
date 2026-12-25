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
        internal static Texture2D LeiHengRIcon => LeiHengR.IconTexture;
        internal static Texture2D LeiHengDSavageIcon => LeiHengDSavage.IconTexture;

        static float LhApDmg(Unit u, float mult) =>
            u != null ? Core.LeiHengD.AttackPower(u) * mult : 0f;

        static string LhApFormula(float mult) =>
            $"{DescriptionBlocks.Num(mult, "0.##")} × сила атаки";

        static string LhApRangeFormula(float minMult, float maxMult) =>
            $"{DescriptionBlocks.Num(minMult, "0.##")}–{DescriptionBlocks.Num(maxMult, "0.##")} × сила атаки";

        static int LhTremor(Unit u, int baseStacks) =>
            baseStacks + (LeiHengTalents.HasLeiHengRed(u) ? LeiHengTalents.Red1BonusTremor : 0);

        static bool LhHasSavageLoaded(Core.LeiHengD d) =>
            d != null && d.Ammo > 0 && d.LoadedKind == LeiHengAmmoKind.Savage;

        static bool LhUseSavage(Unit u) =>
            LhHasSavageLoaded(Core.LeiHengD.Of(u)) || LeiHengTalents.HasTiantuiStar(u);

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
            int burnMax = d.EffectiveBurnMaxStacks(u);
            bool red1 = LeiHengTalents.HasLeiHengRed(u);
            bool red2 = LeiHengTalents.HasTiantuiStar(u);
            bool savageNow = LhHasSavageLoaded(d);
            bool shinActive = u != null && LeiHengShinModifier.Of(u) != null;
            int tremorPerHit = LhTremor(u, 1);
            float activeDashPct = savageNow ? d.SavageDashSpeedBonusPct : d.DashSpeedBonusPct;
            float reloadDashPct = red2 ? d.SavageDashSpeedBonusPct : d.DashSpeedBonusPct;
            string roundLabel = savageNow ? "Savage Tigermark Round" : "Tigermark Round";
            string reloadRoundLabel = red2 ? "усиленными Savage Tigermark Round" : "Tigermark Round";
            string wingedReset = LeiHengTalents.HasWingedTiger(u) ? " и обновляет лимит Winged Tiger" : "";

            string ammoStat = u != null
                ? (d.Ammo > 0
                    ? $"{DescriptionBlocks.Val($"{d.Ammo}/{maxAmmo}")} {DescriptionBlocks.Muted($"({roundLabel})")} · рывки {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(activeDashPct, "0")}%")}"
                    : $"{DescriptionBlocks.Val($"0/{maxAmmo}")} {DescriptionBlocks.Muted($"(пусто · с патроном +{DescriptionBlocks.Num(reloadDashPct, "0")}% скорости рывков)")}")
                : $"{DescriptionBlocks.Val(maxAmmo.ToString())} Tigermark Round · рывки {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.DashSpeedBonusPct, "0")}%")}";

            var desc = DescriptionBlocks.Create()
                .Summary($"{DescriptionBlocks.Accent("Активно:")} перезаряжает барабан до {DescriptionBlocks.Val($"{maxAmmo}/{maxAmmo}")} {reloadRoundLabel}{wingedReset}.")
                .Summary($"{DescriptionBlocks.Guard("Пассивно:")} начинает раунд с {DescriptionBlocks.Val(maxAmmo.ToString())} Tigermark Round. Заряженные патроны ускоряют рывки и прыжок R; способности тратят патроны, усиливая удары и накладывая Burn, а каждый удар способностей добавляет Тремор.")
                .Stat("Патроны", ammoStat)
                .Stat("Burn", $"{DescriptionBlocks.Damage(d.BurnDpsPerStack, "в секунду за стак", isPure: false)} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(d.BurnDuration, "0.#")}, до {burnMax} стаков{(savageNow ? " · ×2 от Savage" : "")})")}")
                .Stat("Тремор", $"{DescriptionBlocks.Ctrl($"+{tremorPerHit}")} за удар {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(d.TremorDuration, "0.#")}, до {d.TremorMaxStacks} стаков · Tremor Burst: {DescriptionBlocks.Sec(d.TremorStunPerStack, "0.##")}/стак)")}")
                .Note($"Сила атаки Лэй Хэна равна {DescriptionBlocks.Val("(СИЛ + ЛОВ) / 2")}.");

            if (LeiHengTalents.HasReloadMastery(u))
            {
                desc.Talent(
                    "white",
                    "RELOAD MASTERY",
                    $"Фактическое пополнение патронов перезарядкой (D) сокращает текущую перезарядку Q, W, E и R на {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(LeiHengTalents.ReloadMasteryCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(контр-D без пополнения не срабатывает)")}.",
                    "Hud/lei_heng_d");
            }
            if (LeiHengTalents.HasPowderChoke(u))
            {
                desc.Talent(
                    "white",
                    "POWDER CHOKE",
                    $"Burn дополнительно снижает скорость передвижения врагов на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(LeiHengTalents.PowderChokeMoveSlowPct, "0")}%")} и получаемое лечение на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(LeiHengTalents.PowderChokeHealReductionPct, "0")}%")}.",
                    "Hud/lei_heng_burn");
            }
            if (LeiHengTalents.HasBladeDeflection(u))
            {
                desc.Talent(
                    "white",
                    "BLADE DEFLECTION",
                    $"Удары клинком (ближние серии Q/W, рекасты Q2/W2, E, приземление R и контратака Capo IIII; не рывки) отражают вражеские снаряды {DescriptionBlocks.Guard($"LVL {LeiHengTalents.BladeDeflectionMaxLevel}")} в течение {DescriptionBlocks.Val(DescriptionBlocks.Sec(LeiHengTalents.BladeDeflectionWindow, "0.##"))}.",
                    "Hud/lei_heng_q2");
            }
            if (LeiHengTalents.HasCapoIIII(u))
            {
                int defLvl = d.EffectiveDefenseLevel(u);
                int counterLvl = d.EffectiveCounterCombatLevel(u, out _);
                var q = Core.LeiHengQ.Of(u);
                float cMult = q?.CloseDamageMultiplier ?? 1.00f;
                float cBonus = q?.CloseBlastBonusMultiplier ?? 0.22f;
                desc.TalentPoints(
                    "yellow",
                    "THE THUMB'S OFFICER, CAPO IIII",
                    "Hud/lei_heng_d",
                    $"Во время перезарядки получает круговую защиту от снарядов {DescriptionBlocks.Guard($"LVL {defLvl}")} {DescriptionBlocks.Muted("(360°)")}.",
                    $"Любая ближняя способность с уроном в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(LeiHengTalents.CapoCounterTriggerRange, "0"))} обнуляется без урона и эффектов, прерывая рывок и подготовку врага.",
                    $"Контратака Double Slash {DescriptionBlocks.Val($"LVL {counterLvl}")} {DescriptionBlocks.Muted($"(с дорывом при дистанции > {DescriptionBlocks.Num(LeiHengTalents.CapoCounterInstantSlashRange, "0")}; пробивает щиты ниже LVL {counterLvl})")}: 2 удара по {DescriptionBlocks.Damage(LhApDmg(u, cMult), LhApFormula(cMult), isPure: false)} ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(cBonus, "0.##")} × сила атаки")} с патроном), оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.CapoCounterStunHit1, "0.##"))} и {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.CapoCounterStunHit2, "0.##"))} и отбрасывание, после чего завершает перезарядку.");
            }
            if (LeiHengTalents.HasTiantuiStarsBlade(u))
            {
                desc.Talent(
                    "yellow",
                    "TIANTUI STAR'S BLADE [天退星刀]",
                    $"Преобразует Тремор в Tremor - Scorch: каждый Tremor Burst наносит {DescriptionBlocks.Damage(d.ScorchDamagePerBurn, "за стак Burn", isPure: false)} и добавляет {DescriptionBlocks.Accent($"+{LeiHengTalents.ScorchBonusBurnStacks} Burn")}; складывается с другими типами Тремора (Amplitude Entanglement).",
                    "Hud/lei_heng_tremor_scorch");
            }
            if (red1)
            {
                int dmgDropPct = Mathf.RoundToInt((1f - LeiHengTalents.Red1DamageFactor) * 100f);
                string capoClause = LeiHengTalents.HasCapoIIII(u)
                    ? " (с Capo IIII D остаётся контратакой; старт с полным барабаном не тратит перезарядку раунда и не запускает Reload Mastery)"
                    : "";
                string shinBullet = shinActive
                    ? $"{DescriptionBlocks.Guard("Shin (心) - Tiantui Star [天退星] активно:")} {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(LeiHengTalents.ShinDamageReductionPct, "0.#")}%")} получаемого урона, {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(LeiHengTalents.ShinSkillLifestealPct, "0.#")}%")} лечения от способностей и несбиваемые оглушением удары Q/W/E, контратака Capo IIII и прыжок R."
                    : $"Потрачено патронов: {DescriptionBlocks.Val($"{d.RoundsSpentThisRound}/{LeiHengTalents.ShinRequiredRoundsSpent}")} до активации Shin (心) - Tiantui Star [天退星].";
                desc.TalentPoints(
                    "red",
                    "LEI HENG",
                    "Hud/lei_heng_shin",
                    $"Пополнение патронов {DescriptionBlocks.Val("1× за раунд")}{capoClause}.",
                    $"{DescriptionBlocks.Ctrl($"+{LeiHengTalents.Red1BonusTremor}")} Тремор со всех способностей, Tanglecleaver (R) {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(LeiHengTalents.Red1TanglecleaverBaseBonus, "0.###")} × сила атаки")} к базе, весь урон (кроме Burn) {DescriptionBlocks.Ctrl($"−{dmgDropPct}%")}.",
                    shinBullet);
            }
            if (red2)
            {
                desc.TalentPoints(
                    "red",
                    "TIANTUI STAR [天退星]",
                    "Hud/lei_heng_savage_ammo",
                    $"Перезарядка заряжает Savage Tigermark Round ({DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(d.SavageDashSpeedBonusPct, "0")}%")} скорости рывков, {DescriptionBlocks.Accent("×2 Burn")}); лимит Burn увеличен на {DescriptionBlocks.Accent($"+{LeiHengTalents.TiantuiStarBurnMaxStacksBonus}")} {DescriptionBlocks.Muted($"({d.BurnMaxStacks} → {burnMax})")}; R тратит лишь {DescriptionBlocks.Val("1")} патрон.",
                    $"Каждый потраченный патрон: {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(LeiHengTalents.BulletSpendCooldownReduction, "0.#")}")} КД Q/W/E/R/F и {DescriptionBlocks.Ctrl("+1 Overheat")} {DescriptionBlocks.Muted("(от R и комбо G начисляется после приземления / финала)")}.",
                    $"С патронами уровни способностей {DescriptionBlocks.Guard($"+{LeiHengTalents.LoadedLevelBonus} LVL")}, без патронов — {DescriptionBlocks.Ctrl($"−{Mathf.Abs(LeiHengTalents.EmptyLevelPenalty)} LVL")} {DescriptionBlocks.Muted("(вплоть до LVL 0; не влияет на предметы и уровни защит)")}.");
            }
            return desc.ToString();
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
            bool useSavage = LhUseSavage(u);
            int burn = useSavage ? s.SavageBurnStacks : s.BurnStacks;
            int tremor = LhTremor(u, s.TremorStacks);
            float dmgPer10Pct = Core.LeiHengSlashDashBase.SpeedBonusDamageRatio * 10f;
            float maxSpeedDmgPct = Core.LeiHengSlashDashBase.MaxSpeedBonusDamagePct;
            float dashWidth = s.HitRadius * 2f;
            bool letsDance = LeiHengTalents.HasLetsDance(u);
            bool stagger = LeiHengTalents.HasStaggeringStrength(u);
            bool red1 = LeiHengTalents.HasLeiHengRed(u);
            bool shinActive = u != null && LeiHengShinModifier.Of(u) != null;

            var desc = DescriptionBlocks.Create()
                .Summary("Заряжаемый пронзающий рывок с доведением направления (повторное нажатие выпускает рывок после минимальной зарядки). Прорезает всех врагов на пути; нажатие любой другой готовой способности останавливает рывок в текущей точке.")
                .Stat("Урон рывка", DescriptionBlocks.DamageRange(
                    LhApDmg(u, s.MinDamageMultiplier),
                    LhApDmg(u, s.MaxDamageMultiplier),
                    LhApRangeFormula(s.MinDamageMultiplier, s.MaxDamageMultiplier),
                    isPure: false))
                .Stat("Бонус скорости", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(dmgPer10Pct, "0.#")}%")} урона за каждые +10% бонусной скорости рывка {DescriptionBlocks.Muted($"(до +{DescriptionBlocks.Num(maxSpeedDmgPct, "0")}%)")}")
                .Stat("Зарядка", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(s.MinChargeTime, "0.##")}–{DescriptionBlocks.Sec(s.CastTime, "0.##")}")} · дальность {DescriptionBlocks.Val($"{DescriptionBlocks.Num(s.MinDashDistance, "0")}–{DescriptionBlocks.Num(s.MaxDashDistance, "0")}")} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(dashWidth, "0"))}")
                .Stat("Скорость", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(s.MinDashSpeed, "0")}–{DescriptionBlocks.Num(s.MaxDashSpeed, "0")}")}" +
                    (letsDance ? $" {DescriptionBlocks.Guard($"(+{DescriptionBlocks.Num(LeiHengTalents.LetsDanceDashSpeedBonusPct, "0")}% на полном заряде)")}" : ""))
                .Stat("Эффекты", $"{DescriptionBlocks.Ctrl($"+{tremor}")} Тремор · {DescriptionBlocks.Accent($"+{burn} Burn")} {DescriptionBlocks.Muted("(с патроном)")}" +
                    (stagger ? $" · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.StaggeringStrengthStunDuration, "0.#"))}" : ""));

            if (s is Core.LeiHengQ q && q.Recast is Core.LeiHengQRecast q2)
            {
                int q2Tremor = LhTremor(u, q2.TremorStacks);
                float q2Bonus = useSavage ? q2.SavageBonusMultiplier : q2.TigermarkBonusMultiplier;
                int q2Burn = useSavage ? q2.SavageBurnStacks : q2.BurnStacks;
                string q2AmmoLabel = useSavage ? "Savage" : "Tigermark";
                desc.Recast(
                    "РЕКАСТ Q2 · РАЗРЕЗ",
                    $"Открывается на {DescriptionBlocks.Val(DescriptionBlocks.Sec(s.RecastWindow, "0.#"))} {DescriptionBlocks.Muted($"(подготовка {DescriptionBlocks.Sec(q2.CastTime, "0.##")}, LVL {q2.EffectiveCombatLevel(u)})")}: останавливает рывок Q в текущей точке, шагает вперёд на {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.StepDistance, "0"))} и наносит разрез в дуге {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q2.SlashAngle, "0")}°")} радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.SlashRadius, "0"))}: " +
                    $"{DescriptionBlocks.Damage(LhApDmg(u, q2.DamageMultiplier), LhApFormula(q2.DamageMultiplier), isPure: false)}, {DescriptionBlocks.Ctrl($"+{q2Tremor}")} Тремор и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.KnockbackDistance, "0"))}. " +
                    $"С патроном {q2AmmoLabel}: {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(q2Bonus, "0.##")} × сила атаки")} и {DescriptionBlocks.Accent($"+{q2Burn} Burn")}.",
                    "Hud/lei_heng_q2");
            }
            else if (s is Core.LeiHengW w && w.Recast is Core.LeiHengWRecast w2)
            {
                int w2Tremor = LhTremor(u, w2.TremorStacks);
                float w2Bonus = useSavage ? w2.SavageBonusMultiplier : w2.TigermarkBonusMultiplier;
                int w2Burn = useSavage ? w2.SavageBurnStacks : w2.BurnStacks;
                string w2AmmoLabel = useSavage ? "Savage" : "Tigermark";
                desc.Recast(
                    "РЕКАСТ W2 · ДВОЙНОЙ РАЗРЕЗ",
                    $"Открывается на {DescriptionBlocks.Val(DescriptionBlocks.Sec(s.RecastWindow, "0.#"))} {DescriptionBlocks.Muted($"(подготовка {DescriptionBlocks.Sec(w2.CastTime, "0.##")}, LVL {w2.EffectiveCombatLevel(u)})")}: останавливает рывок W в текущей точке и наносит {DescriptionBlocks.Val("2")} разреза с шагом {DescriptionBlocks.Val(DescriptionBlocks.Num(w2.StepDistance, "0"))} в дуге {DescriptionBlocks.Val($"{DescriptionBlocks.Num(w2.SlashAngle, "0")}°")} радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(w2.SlashRadius, "0"))}: " +
                    $"по {DescriptionBlocks.Damage(LhApDmg(u, w2.DamageMultiplier), LhApFormula(w2.DamageMultiplier), isPure: false)}, {DescriptionBlocks.Ctrl($"+{w2Tremor}")} Тремор и отбрасывание {DescriptionBlocks.Val($"{DescriptionBlocks.Num(w2.Hit1KnockbackDistance, "0")} / {DescriptionBlocks.Num(w2.KnockbackDistance, "0")}")}. " +
                    $"За каждый удар с {w2AmmoLabel}: {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(w2Bonus, "0.##")} × сила атаки")} и {DescriptionBlocks.Accent($"+{w2Burn} Burn")}.",
                    "Hud/lei_heng_w2");
            }
            else
            {
                string recastIcon = recastHits == 1 ? "Hud/lei_heng_q2" : "Hud/lei_heng_w2";
                desc.Recast(
                    recastHits == 1 ? "РЕКАСТ Q2 · РАЗРЕЗ" : "РЕКАСТ W2 · ДВОЙНОЙ РАЗРЕЗ",
                    $"Открывается на {DescriptionBlocks.Val(DescriptionBlocks.Sec(s.RecastWindow, "0.#"))}: останавливает рывок в текущей точке и наносит {(recastHits == 1 ? "1 разрез" : $"{recastHits} разреза")}.",
                    recastIcon);
            }

            desc.Recast(
                $"БЛИЖНИЙ РЕЖИМ (≤ {DescriptionBlocks.Num(s.CloseRange, "0")})",
                $"Если в начале применения рядом есть видимый враг, пропускает рывок и рекаст: после подготовки {DescriptionBlocks.Val(DescriptionBlocks.Sec(s.CloseCastTime, "0.##"))} выполняет серию из {DescriptionBlocks.Val(s.CloseHitCount.ToString())} ударов с шагом {DescriptionBlocks.Val(DescriptionBlocks.Num(s.CloseStepDistance, "0"))} (дуга {DescriptionBlocks.Val($"{DescriptionBlocks.Num(s.CloseSlashAngle, "0")}°")}, радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(s.CloseSlashRadius, "0"))}) по " +
                $"{DescriptionBlocks.Damage(LhApDmg(u, s.CloseDamageMultiplier), LhApFormula(s.CloseDamageMultiplier), isPure: false)} ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(s.CloseBlastBonusMultiplier, "0.##")} × сила атаки")} и {DescriptionBlocks.Accent($"+{burn} Burn")} с патроном), " +
                $"{DescriptionBlocks.Ctrl($"+{tremor}")} Тремор и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(s.CloseHitKnockbackDistance, "0"))} {DescriptionBlocks.Muted($"(финальный — {DescriptionBlocks.Num(s.CloseFinalKnockbackDistance, "0")})")}.");

            if (letsDance)
            {
                desc.Talent(
                    "white",
                    "LET'S DANCE",
                    $"Полная зарядка ({DescriptionBlocks.Val(DescriptionBlocks.Sec(s.CastTime, "0.##"))}) даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(LeiHengTalents.LetsDanceDashSpeedBonusPct, "0")}%")} к скорости рывка и дополнительно усиливает его урон.");
            }
            if (stagger)
            {
                desc.Talent(
                    "white",
                    "STAGGERING STRENGTH",
                    $"Рывок оглушает всех поражённых врагов на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.StaggeringStrengthStunDuration, "0.#"))}.");
            }
            if (red1)
            {
                desc.Talent(
                    "red",
                    shinActive ? "LEI HENG · SHIN (心) АКТИВНО" : "LEI HENG · SHIN (心)",
                    "Под действием Shin (心) рывок, ближняя серия и рекаст не прерываются оглушением (зарядка рывка по-прежнему сбивается).",
                    "Hud/lei_heng_shin");
            }
            return desc.ToString();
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
            bool useSavage = LhUseSavage(u);
            float bonus = useSavage ? q2.SavageBonusMultiplier : q2.TigermarkBonusMultiplier;
            int burn = useSavage ? q2.SavageBurnStacks : q2.BurnStacks;
            string ammoLabel = useSavage ? "Savage" : "Tigermark";
            int tremor = LhTremor(u, q2.TremorStacks);
            return DescriptionBlocks.Create()
                .Summary("Останавливает рывок Q в текущей точке, шагает вперёд и наносит широкий рубящий разрез, расходуя до 1 патрона.")
                .Stat("Базовый урон", DescriptionBlocks.Damage(LhApDmg(u, q2.DamageMultiplier), LhApFormula(q2.DamageMultiplier), isPure: false))
                .Stat("Бонус патрона", $"{ammoLabel}: {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(bonus, "0.##")} × сила атаки")} · {DescriptionBlocks.Accent($"+{burn} Burn")}")
                .Stat("Область и шаг", $"дуга {DescriptionBlocks.Val($"{DescriptionBlocks.Num(q2.SlashAngle, "0")}°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.SlashRadius, "0"))} · шаг {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.StepDistance, "0"))}")
                .Stat("Контроль", $"{DescriptionBlocks.Ctrl($"+{tremor}")} Тремор · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(q2.KnockbackDistance, "0"))}")
                .ToString();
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
            bool useSavage = LhUseSavage(u);
            float bonus = useSavage ? w2.SavageBonusMultiplier : w2.TigermarkBonusMultiplier;
            int burn = useSavage ? w2.SavageBurnStacks : w2.BurnStacks;
            string ammoLabel = useSavage ? "Savage" : "Tigermark";
            float totalLoaded = 2f * (w2.DamageMultiplier + bonus);
            float totalBase = 2f * w2.DamageMultiplier;
            int tremor = LhTremor(u, w2.TremorStacks);
            return DescriptionBlocks.Create()
                .Summary("Останавливает рывок W в текущей точке и наносит два последовательных рубящих разреза с шагом вперёд, расходуя до 1 патрона на каждый удар.")
                .Stat("Суммарно (×2)", $"{DescriptionBlocks.Damage(LhApDmg(u, totalLoaded), LhApFormula(totalLoaded), isPure: false)} {DescriptionBlocks.Muted($"с 2 патронами · без патронов {DescriptionBlocks.Num(totalBase, "0.##")} ×")}")
                .Stat("За удар", $"{DescriptionBlocks.Damage(LhApDmg(u, w2.DamageMultiplier), LhApFormula(w2.DamageMultiplier), isPure: false)} · {ammoLabel}: {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(bonus, "0.##")} ×")} и {DescriptionBlocks.Accent($"+{burn} Burn")}")
                .Stat("Область и шаг", $"дуга {DescriptionBlocks.Val($"{DescriptionBlocks.Num(w2.SlashAngle, "0")}°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(w2.SlashRadius, "0"))} · шаг {DescriptionBlocks.Val(DescriptionBlocks.Num(w2.StepDistance, "0"))} {DescriptionBlocks.Muted($"(интервал {DescriptionBlocks.Sec(w2.HitInterval, "0.##")})")}")
                .Stat("Контроль", $"{DescriptionBlocks.Ctrl($"+{tremor}")} Тремор · отбрасывание {DescriptionBlocks.Val($"{DescriptionBlocks.Num(w2.Hit1KnockbackDistance, "0")} / {DescriptionBlocks.Num(w2.KnockbackDistance, "0")}")}")
                .ToString();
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
            int lvl12 = e.EffectiveCombatLevel(u);
            int lvl3 = e.EffectiveHit3Level(u);
            bool red1 = LeiHengTalents.HasLeiHengRed(u);
            bool shinActive = u != null && LeiHengShinModifier.Of(u) != null;
            bool useSavage = LhUseSavage(u);
            float ammoBonus = useSavage ? e.SavageBonusPerHit : e.BlastBonusPerHit;
            int ammoBurn = useSavage ? e.SavageBurnPerBlast : e.BurnPerBlast;
            string ammoLabel = useSavage ? "Savage" : "Tigermark";
            float baseTotal = e.Hit1Multiplier + e.Hit2Multiplier + e.Hit3Multiplier;
            float loadedTotal = baseTotal + 3f * ammoBonus;

            var desc = DescriptionBlocks.Create()
                .Summary("После низкой стойки зажигания с доведением направления проводит серию из 3 шагов-разрезов, расходуя до 1 патрона на каждый удар. Третий восходящий удар подбрасывает врагов и детонирует Tremor Burst.")
                .Stat("Суммарный урон", $"{DescriptionBlocks.Damage(LhApDmg(u, loadedTotal), LhApFormula(loadedTotal), isPure: false)} {DescriptionBlocks.Muted($"с 3 патронами · без патронов {DescriptionBlocks.Num(baseTotal, "0.##")} ×")}")
                .Stat("1-й удар", $"{DescriptionBlocks.Damage(LhApDmg(u, e.Hit1Multiplier), LhApFormula(e.Hit1Multiplier), isPure: false)} {DescriptionBlocks.Muted($"(LVL {lvl12})")} · шаг {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Hit1Step, "0"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Hit1KnockbackDistance, "0"))}")
                .Stat("2-й удар", $"{DescriptionBlocks.Damage(LhApDmg(u, e.Hit2Multiplier), LhApFormula(e.Hit2Multiplier), isPure: false)} {DescriptionBlocks.Muted($"(LVL {lvl12})")} · шаг {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Hit2Step, "0"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Hit2KnockbackDistance, "0"))}")
                .Stat("3-й удар", $"{DescriptionBlocks.Damage(LhApDmg(u, e.Hit3Multiplier), LhApFormula(e.Hit3Multiplier), isPure: false)} {DescriptionBlocks.Muted($"(LVL {lvl3})")} · шаг {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Hit3Step, "0"))} · подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(e.Hit3KnockupDuration, "0.##"))} · отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(e.Hit3KnockbackDistance, "0"))} · {DescriptionBlocks.Accent("Tremor Burst")}")
                .Stat("Область", $"дуга {DescriptionBlocks.Val($"{DescriptionBlocks.Num(e.SlashAngle, "0")}°")} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(e.SlashRadius, "0"))} · {DescriptionBlocks.Ctrl($"+{tremor}")} Тремор за удар")
                .Stat("Бонус патрона", $"{ammoLabel}: {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(ammoBonus, "0.##")} × сила атаки")} · {DescriptionBlocks.Accent($"+{ammoBurn} Burn")} {DescriptionBlocks.Muted("за удар")}")
                .Note($"Интервал 1–2-го ударов — {DescriptionBlocks.Sec(e.Hit1Interval, "0.##")}, замах перед 3-м ударом — {DescriptionBlocks.Sec(e.Hit3Coil, "0.##")}. Подготовка не отменяется приказом движения или другой способности.");

            if (red1)
            {
                desc.Talent(
                    "red",
                    shinActive ? "LEI HENG · SHIN (心) АКТИВНО" : "LEI HENG · SHIN (心)",
                    "Под действием Shin (心) подготовка и вся серия из 3 ударов не прерываются оглушением.",
                    "Hud/lei_heng_shin");
            }
            return desc.ToString();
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
            bool red1 = LeiHengTalents.HasLeiHengRed(u);
            bool red2 = LeiHengTalents.HasTiantuiStar(u);
            bool useSavage = LhUseSavage(u);
            bool shinActive = u != null && LeiHengShinModifier.Of(u) != null;
            float baseMult = r.EffectiveBaseDamageMultiplier(u);
            int tremor = LhTremor(u, r.TremorStacks);
            float dmgPer10Pct = Core.LeiHengSlashDashBase.SpeedBonusDamageRatio * 10f;
            float maxSpeedDmgPct = Core.LeiHengSlashDashBase.MaxSpeedBonusDamagePct;
            float ammoMult = useSavage ? r.SavageBonusMultiplier : r.TigermarkBonusMultiplier;
            int ammoBurn = useSavage ? r.SavageBurnStacks : r.BurnStacks;
            string ammoLabel = useSavage ? "Savage" : "Tigermark";

            string ammoRule = red2
                ? $"{DescriptionBlocks.Val("1 патрон")} ({ammoLabel}) · {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(ammoMult, "0.##")} × сила атаки")} и {DescriptionBlocks.Accent($"+{ammoBurn} Burn")}"
                : $"{DescriptionBlocks.Val("Все оставшиеся")} · за патрон ({ammoLabel}): {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(ammoMult, "0.##")} × сила атаки")} и {DescriptionBlocks.Accent($"+{ammoBurn} Burn")}";

            var desc = DescriptionBlocks.Create()
                .Summary("Совершает прыжковый удар сквозь здания и препятствия. В центре приземления подбрасывает и оглушает врагов с детонацией Tremor Burst, а при расходе патронов создаёт внешнюю взрывную волну.")
                .Stat("Прыжок", $"дальность {DescriptionBlocks.Val($"{DescriptionBlocks.Num(r.MinLeapRange, "0")}–{DescriptionBlocks.Num(r.LeapRange, "0")}")} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(r.LeapSpeed, "0"))} {DescriptionBlocks.Muted("· сквозь препятствия")}")
                .Stat("Расход патронов", ammoRule)
                .Stat("Центр удара", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(r.SlamRadius, "0"))} · {DescriptionBlocks.Damage(LhApDmg(u, baseMult), LhApFormula(baseMult), isPure: false)} + бонус патронов · {DescriptionBlocks.Ctrl($"+{tremor}")} Тремор · {DescriptionBlocks.Accent("Tremor Burst")}")
                .Stat("Бонус скорости", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(dmgPer10Pct, "0.#")}%")} урона за каждые +10% бонусной скорости рывка {DescriptionBlocks.Muted($"(до +{DescriptionBlocks.Num(maxSpeedDmgPct, "0")}%)")}")
                .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.SlamStunDuration, "0.##"))} {DescriptionBlocks.Muted("(независимо от Тремора)")} · подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(r.SlamKnockupDuration, "0.##"))} · замедление {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(r.SlowPercent, "0")}%")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(r.SlowDuration, "0.#"))}")
                .Stat("Внешняя волна", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(r.SlamRadius, "0")}–{DescriptionBlocks.Num(r.BlastOuterRadius, "0")}")} · 50% урона центра · {DescriptionBlocks.Ctrl($"+{tremor}")} Тремор · Burn · замедление {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(r.SlowPercent, "0")}%")} {DescriptionBlocks.Muted("(только с патронами; без оглушения и Tremor Burst)")}");

            if (red1)
            {
                desc.Talent(
                    "red",
                    shinActive ? "LEI HENG · SHIN (心) АКТИВНО" : "LEI HENG · SHIN (心)",
                    $"Базовый множитель увеличен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(LeiHengTalents.Red1TanglecleaverBaseBonus, "0.##")} × сила атаки")} ({DescriptionBlocks.Num(r.DamageMultiplier, "0.##")} → {DescriptionBlocks.Num(baseMult, "0.##")}). Под действием Shin (心) полёт в прыжке не прерывается оглушением (подготовка на земле по-прежнему сбивается).",
                    "Hud/lei_heng_shin");
            }
            if (red2)
            {
                desc.Talent(
                    "red",
                    "TIANTUI STAR [天退星]",
                    "Тратит лишь 1 патрон вместо всего барабана; стак Overheat начисляется уже после приземления.",
                    "Hud/lei_heng_savage_ammo");
            }
            return desc.ToString();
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
            int maxStacks = f.EffectiveMaxStacks(u);

            string activeSummary = hunt
                ? $"{DescriptionBlocks.Accent("Активно:")} мгновенно накладывает на врага (включая вражеского Мастера) неразвеиваемую метку Prey, раскрывая цель сквозь туман войны и невидимость и усиливая уровень Лэй Хэна в столкновениях против неё."
                : $"{DescriptionBlocks.Accent("Активно:")} 1 раз за раунд мгновенно накладывает на вражеского героя развеиваемую метку Prey, дающую Лэй Хэну преимущество по уровню при столкновении способностей против цели.";

            string passiveSummary = extreme
                ? $"{DescriptionBlocks.Guard("Пассивно (Extreme Strength [極力]):")} каждое попадание своими способностями (не Burn и не предметы) и каждые 10% потерянного HP до конца раунда дают стак (макс. {DescriptionBlocks.Val(maxStacks.ToString())}, не сбрасывается и не уменьшается)."
                : $"{DescriptionBlocks.Guard("Пассивно (Inner Strength [底力]):")} каждое попадание своими способностями (не Burn и не предметы) и каждые 10% потерянного HP дают стак (макс. {DescriptionBlocks.Val(maxStacks.ToString())}), усиливая Силу и скорость передвижения.";

            string perStackStat = extreme
                ? $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(f.InnerStrengthStrengthPerStack, "0.#")}")} Силы · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(f.InnerStrengthMoveSpeedPerStack, "0")}")} скорости · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(LeiHengTalents.ExtremeStrengthMrPerStack * 100f, "0.#")}%")} маг. защиты · {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(LeiHengTalents.ExtremeStrengthDashSpeedPctPerStack, "0.#")}%")} скорости рывков"
                : $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(f.InnerStrengthStrengthPerStack, "0.#")}")} Силы · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(f.InnerStrengthMoveSpeedPerStack, "0")}")} скорости передвижения";

            var desc = DescriptionBlocks.Create()
                .Summary(activeSummary)
                .Summary(passiveSummary)
                .Stat("Метка Prey", $"{DescriptionBlocks.Val("+1 LVL")} при столкновении способностей · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.PreyDuration, "0.#"))} · дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(f.PreyCastRange, "0"))} {DescriptionBlocks.Muted("(макс. 1 цель)")}")
                .Stat("Бонус за стак", perStackStat);

            if (u != null)
                desc.Stat("Текущие стаки", DescriptionBlocks.Val($"{f.CurrentStacks(u)}/{maxStacks}"));

            if (extreme)
            {
                desc.Stat("Вне боя", $"через {DescriptionBlocks.Val(DescriptionBlocks.Sec(LeiHengTalents.OutOfCombatRegenDelay, "0.#"))} — регенерация {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(LeiHengTalents.OutOfCombatRegenPctPerSec, "0.#")}% макс. HP/с")}");
            }
            else
            {
                desc.Stat("Сброс стаков", $"через {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.InnerStrengthOutOfCombatTime, "0.#"))} вне боя {DescriptionBlocks.Muted("(продлевается своими способностями и полученным уроном; Burn и предметы не продлевают)")}");
            }

            if (hunt)
            {
                desc.Talent(
                    "yellow",
                    "CHACHIHU'S HUNT [揷翅虎]",
                    $"Перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(f.EffectiveCooldown(u), "0.#"))} вместо «1× за раунд», метка неразвеиваема и раскрывает цель сквозь туман войны и невидимость. Вражеский Мастер под Prey не может покинуть бой {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.PreyMasterTrapDuration, "0.#"))} даже без оглушения.",
                    "Hud/lei_heng_prey");
            }
            if (extreme)
            {
                desc.Talent(
                    "red",
                    "LEI HENG · EXTREME STRENGTH [極力]",
                    $"Предел увеличен до {DescriptionBlocks.Val(maxStacks.ToString())} стаков; накопленные и полученные от потери HP стаки не убывают до конца раунда.",
                    "Hud/lei_heng_inner_strength");
            }
            return desc.ToString();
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
                ? $"{DescriptionBlocks.Val(DescriptionBlocks.Num(effSpeed, "0"))} {DescriptionBlocks.Muted($"(база {DescriptionBlocks.Num(t.DashSpeed, "0")})")}"
                : DescriptionBlocks.Val(DescriptionBlocks.Num(t.DashSpeed, "0"));

            var desc = DescriptionBlocks.Create()
                .Summary(shinMode
                    ? "Мгновенный направленный рывок в режиме Shin (心): не тратит патроны и не ограничен перезарядкой барабана. При нажатии останавливает активный рывок Q или W в текущей точке."
                    : "Мгновенный направленный рывок за счёт 1 патрона (открывается талантом Winged Tiger). При нажатии останавливает активный рывок Q или W в текущей точке.")
                .Stat("Рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(t.DashDistance, "0"))} · скорость {speedText}");

            if (shinMode)
            {
                desc.Stat("Режим Shin (心)", $"{DescriptionBlocks.Guard("Без расхода патронов")} · перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(t.EffectiveCooldown(u), "0.#"))}");
            }
            else
            {
                desc.Stat("Расход и лимит", $"{DescriptionBlocks.Val("1 патрон")} · без перезарядки · до {DescriptionBlocks.Val(t.MaxUsesBeforeReload.ToString())} применений до перезарядки (D)");
                if (u != null)
                    desc.Stat("Осталось", $"{DescriptionBlocks.Val($"{t.UsesRemaining}/{t.MaxUsesBeforeReload}")} {DescriptionBlocks.Muted("до перезарядки (D)")}");
                if (LeiHengTalents.HasLeiHengRed(u))
                    desc.Note($"Под действием Shin (心) перестаёт тратить патроны и получает перезарядку {DescriptionBlocks.Sec(LeiHengTalents.WingedTigerShinCooldown, "0.#")} без лимита до перезарядки (D).");
            }
            return desc.ToString();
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
            float scorchPerBurn = Core.LeiHengD.Of(u)?.ScorchDamagePerBurn ?? 18f;
            float lineWidth = g.ComboLineHalfWidth * 2f;
            float totalMult = g.PassCount * g.PassDamageMultiplier + g.FinisherDamageMultiplier;

            return DescriptionBlocks.Create()
                .Summary("Требует реликвию Tributary Cigars (1 раз за раунд). Зажигает 1 кольцо Манг (望) на клинке и совершает стремительный рывок. Захватив вражеского героя или активного Мастера, заряжает полный барабан Savage Tigermark Round, проводит серию сквозных проходов и обрушивает 6-й воздушный удар с детонацией Tremor - Scorch (промах патроны не пополняет).")
                .Stat("Суммарный урон", $"{DescriptionBlocks.Damage(LhApDmg(u, totalMult), LhApFormula(totalMult), isPure: false)} {DescriptionBlocks.Muted($"({g.PassCount} проходов + 6-й удар, без Tremor - Scorch)")}")
                .Stat("Рывок захвата", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(g.RushDistance, "0"))} · скорость {DescriptionBlocks.Val(DescriptionBlocks.Num(g.RushSpeed, "0"))} · накладывает {DescriptionBlocks.Accent("Prey")} {DescriptionBlocks.Muted("(+1 LVL, 6.5\u00A0с)")}")
                .Stat($"Серия (×{g.PassCount})", $"{DescriptionBlocks.Damage(LhApDmg(u, g.PassDamageMultiplier), LhApFormula(g.PassDamageMultiplier), isPure: false)} за проход · ширина линии {DescriptionBlocks.Val(DescriptionBlocks.Num(lineWidth, "0"))} · {DescriptionBlocks.Accent($"+{g.PassBurnStacks} Burn")} · {DescriptionBlocks.Ctrl($"+{passTremor}")} Тремор {DescriptionBlocks.Muted("(оставляет на ≥ 1 HP)")}")
                .Stat("6-й удар", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(g.FinisherAoeRadius, "0"))} · {DescriptionBlocks.Damage(LhApDmg(u, g.FinisherDamageMultiplier), LhApFormula(g.FinisherDamageMultiplier), isPure: false)} · {DescriptionBlocks.Accent($"+{g.FinisherBurnStacks} Burn")} · {DescriptionBlocks.Ctrl($"+{finTremor}")} Тремор · пауза {DescriptionBlocks.Val(DescriptionBlocks.Sec(g.ReIgniteDuration, "0.##"))}")
                .Stat("Tremor - Scorch", $"{DescriptionBlocks.Damage(scorchPerBurn, "за каждый стак Burn", isPure: false)} {DescriptionBlocks.Muted($"· +{LeiHengTalents.ScorchBonusBurnStacks} Burn")}")
                .Stat("Выжившим", $"подбрасывание и отбрасывание {DescriptionBlocks.Val(DescriptionBlocks.Num(g.FinisherKnockbackDistance, "0"))} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(g.FinisherStunDuration, "0.##"))} {DescriptionBlocks.Muted("(независимо от Тремора)")}")
                .Note("Затягивает всех вражеских героев и активных Мастеров на линии пролёта; 6-й удар поражает всех захваченных и врагов в кратере. Каждый проход тратит 1 патрон, финал — оставшиеся; во время шквала Лэй Хэн раскрыт сквозь туман войны.")
                .ToString();
        }
    }
}
