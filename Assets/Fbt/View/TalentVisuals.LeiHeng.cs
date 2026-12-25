using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float LeiHengStageRefW = 778f;
        const float LeiHengStageRefH = 450f;
        const float LeiHengSwordLength = 734f;
        const float LeiHengSwordTScale = LeiHengSwordLength * 1.22f;
        const float LeiHengSwordCenterX = LeiHengStageRefW * 0.506f;
        const float LeiHengSwordCenterY = LeiHengStageRefH * 0.528f;
        const float LeiHengSwordAngleRad = 24.5f * Mathf.Deg2Rad;
        const float LeiHengTubeHalfWidth = 0.0168f;
        const float LeiHengBay0Start = 0.427f;

        static readonly float LeiHengUx = Mathf.Cos(LeiHengSwordAngleRad);
        static readonly float LeiHengUy = -Mathf.Sin(LeiHengSwordAngleRad);
        static readonly float LeiHengVx = -Mathf.Sin(LeiHengSwordAngleRad);
        static readonly float LeiHengVy = -Mathf.Cos(LeiHengSwordAngleRad);

        // 6 evenly spaced perforated exhaust tubes (4 Yellow + 2 Red at the flaring tip).
        static readonly float[] LeiHengTubeCenters = { 0.496f, 0.576f, 0.656f, 0.736f, 0.816f, 0.896f };
        static readonly int[] LeiHengTubeNodeIndices =
        {
            LeiHengTalents.CapoIIII,
            LeiHengTalents.TiantuiStarsBlade,
            LeiHengTalents.WingedTiger,
            LeiHengTalents.UnrelentingHunt,
            LeiHengTalents.LeiHengRed,
            LeiHengTalents.TiantuiStar,
        };

        // 6 crimson Damascus blade bays (between bolster & Tube 1, and between adjacent tubes).
        static readonly int[] LeiHengBayNodeIndices =
        {
            LeiHengTalents.ReloadMastery,
            LeiHengTalents.BeastlyInstinct,
            LeiHengTalents.LetsDance,
            LeiHengTalents.StaggeringStrength,
            LeiHengTalents.BladeDeflection,
            LeiHengTalents.PowderChoke,
        };

        static bool TryGetLeiHengTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                LeiHengTalents.ReloadMastery => "Reload Mastery",
                LeiHengTalents.BeastlyInstinct => "Beastly Instinct",
                LeiHengTalents.LetsDance => "Let's Dance",
                LeiHengTalents.TheThumb => "The Thumb",
                LeiHengTalents.BiggerWeapons => "Bigger Weapons",
                LeiHengTalents.StaggeringStrength => "Staggering Strength",
                LeiHengTalents.BladeDeflection => "Blade Deflection",
                LeiHengTalents.PowderChoke => "Powder Choke",
                LeiHengTalents.CapoIIII => "The Thumb's Officer, Capo IIII",
                LeiHengTalents.TiantuiStarsBlade => "Tiantui Star's Blade [天退星刀]",
                LeiHengTalents.WingedTiger => "Winged Tiger",
                LeiHengTalents.UnrelentingHunt => "Chachihu's Hunt [揷翅虎]",
                LeiHengTalents.LeiHengRed => "Lei Heng",
                LeiHengTalents.TiantuiStar => "Tiantui Star [天退星]",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetLeiHengDescription(TalentNodeDef node, out string desc)
        {
            int fullDrum = 6 + LeiHengTalents.BiggerWeaponsBonusAmmo;
            int red1DropPct = Mathf.RoundToInt((1f - LeiHengTalents.Red1DamageFactor) * 100f);
            float speedDmgPer10 = LeiHengSlashDashBase.SpeedBonusDamageRatio * 10f;

            desc = node.Index switch
            {
                LeiHengTalents.ReloadMastery => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/lei_heng_d", "Reloading Tiantui Star's Blade")
                    .AbilityIcon("Q", "Hud/lei_heng_q", "Double Slash - Blast [爆]")
                    .AbilityIcon("W", "Hud/lei_heng_w", "Triple Slash - Blast [爆]")
                    .AbilityIcon("E", "Hud/lei_heng_e", "Blasting Shatterslash [爆碎斬]")
                    .AbilityIcon("R", "Hud/lei_heng_r", "Tanglecleaver [快刀亂麻]")
                    .Summary("Фактическое пополнение патронов перезарядкой (D) сокращает текущую перезарядку Q, W, E и R.")
                    .Stat("Сокращение КД", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(LeiHengTalents.ReloadMasteryCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(0 → −1\u00A0с · Q, W, E, R)")}")
                    .Note("Контратака D (Capo IIII) без фактического пополнения патронов эффект не запускает.")
                    .ToString(),
                LeiHengTalents.BeastlyInstinct => DescriptionBlocks.Create()
                    .Summary("Увеличивает наносимый урон по врагам, текущее здоровье которых выше, чем у Лэй Хэна.")
                    .Stat("Урон по цели", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(LeiHengTalents.BeastlyInstinctDamageBonusPct, "0")}%")} {DescriptionBlocks.Muted("(100% → 110% при HP цели > HP Лэй Хэна)")}")
                    .Note("Не влияет на периодический урон Burn.")
                    .ToString(),
                LeiHengTalents.LetsDance => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/lei_heng_q", "Double Slash - Blast [爆]")
                    .AbilityIcon("W", "Hud/lei_heng_w", "Triple Slash - Blast [爆]")
                    .Summary("Полная зарядка Q и W дополнительно ускоряет рывок и усиливает бонусный урон от скорости.")
                    .Stat("Рывок Q и W", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(LeiHengTalents.LetsDanceDashSpeedBonusPct, "0")}%")} скорости {DescriptionBlocks.Muted("(с Tigermark: +30% → +50%)")}")
                    .Stat("Бонус скорости", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(speedDmgPer10, "0.#")}%")} урона {DescriptionBlocks.Muted($"за каждые +10% бонусной скорости (до +{DescriptionBlocks.Num(LeiHengSlashDashBase.MaxSpeedBonusDamagePct, "0")}%)")}")
                    .ToString(),
                LeiHengTalents.TheThumb => DescriptionBlocks.Create()
                    .Summary("Даёт постоянную скидку на все покупки в лавке базы, включая личную реликвию Tributary Cigars.")
                    .Stat("Скидка в лавке", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(LeiHengTalents.TheThumbShopDiscountPct, "0")}%")} {DescriptionBlocks.Muted("(0% → 20%)")}")
                    .Stat("Реликвия", $"{DescriptionBlocks.Accent("8 000 зол.")} {DescriptionBlocks.Muted("(10 000 → 8 000)")}")
                    .Note("На Чёрный рынок скидка не распространяется.")
                    .ToString(),
                LeiHengTalents.BiggerWeapons => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/lei_heng_d", "Reloading Tiantui Star's Blade")
                    .Summary("Увеличивает вместимость барабана; перезарядка (D) восстанавливает весь запас патронов.")
                    .Stat("Ёмкость барабана", $"{DescriptionBlocks.Val($"+{LeiHengTalents.BiggerWeaponsBonusAmmo}")} патрона {DescriptionBlocks.Muted($"(6 → {fullDrum})")}")
                    .ToString(),
                LeiHengTalents.StaggeringStrength => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/lei_heng_q", "Double Slash - Blast [爆]")
                    .AbilityIcon("W", "Hud/lei_heng_w", "Triple Slash - Blast [爆]")
                    .Summary("Рывки от Q и W оглушают всех поражённых врагов на пути.")
                    .Stat("Оглушение рывка", $"{DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.StaggeringStrengthStunDuration, "0.#"))} {DescriptionBlocks.Muted("(0 → 0.3\u00A0с)")}")
                    .ToString(),
                LeiHengTalents.BladeDeflection => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/lei_heng_q", "Double Slash - Blast [爆]")
                    .AbilityIcon("W", "Hud/lei_heng_w", "Triple Slash - Blast [爆]")
                    .AbilityIcon("E", "Hud/lei_heng_e", "Blasting Shatterslash [爆碎斬]")
                    .AbilityIcon("R", "Hud/lei_heng_r", "Tanglecleaver [快刀亂麻]")
                    .Summary("Удары Лэй Хэна клинком отражают вражеские снаряды в зоне разреза.")
                    .Stat("Отражение", $"{DescriptionBlocks.Guard($"LVL {LeiHengTalents.BladeDeflectionMaxLevel}")} {DescriptionBlocks.Muted($"(нет → LVL {LeiHengTalents.BladeDeflectionMaxLevel} · окно {DescriptionBlocks.Sec(LeiHengTalents.BladeDeflectionWindow, "0.##")})")}")
                    .Note("Работает на ближних сериях Q/W, рекастах Q2/W2, ударах E, приземлении R и контратаке Capo IIII; не работает на рывках.")
                    .ToString(),
                LeiHengTalents.PowderChoke => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/lei_heng_d", "Reloading Tiantui Star's Blade")
                    .Summary("Усиливает Burn: горящие враги замедляются и получают меньше лечения.")
                    .Stat("Замедление", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(LeiHengTalents.PowderChokeMoveSlowPct, "0")}%")} {DescriptionBlocks.Muted("(0% → −10% под Burn)")}")
                    .Stat("Снижение лечения", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(LeiHengTalents.PowderChokeHealReductionPct, "0")}%")} {DescriptionBlocks.Muted("(0% → −25%)")}")
                    .ToString(),
                LeiHengTalents.CapoIIII => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/lei_heng_d", "Reloading Tiantui Star's Blade")
                    .Summary("Превращает перезарядку (D) в защитную стойку против снарядов и контратаку против ближних способностей.")
                    .TalentPoints(
                        "yellow",
                        "THE THUMB'S OFFICER, CAPO IIII (D)",
                        "Hud/lei_heng_d",
                        $"Во время перезарядки получает круговую защиту от снарядов {DescriptionBlocks.Guard($"LVL {LeiHengTalents.CapoProjectileDefenseLevel}")} {DescriptionBlocks.Muted("(360°)")}.",
                        $"Любая ближняя способность с уроном в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(LeiHengTalents.CapoCounterTriggerRange, "0"))} (любого LVL) полностью обнуляется без урона и эффектов, прерывая рывок и подготовку врага.",
                        $"Контратака Double Slash {DescriptionBlocks.Val($"LVL {LeiHengTalents.CapoCounterCombatLevel}")} {DescriptionBlocks.Muted($"(с дорывом при дистанции > {DescriptionBlocks.Num(LeiHengTalents.CapoCounterInstantSlashRange, "0")}; пробивает щиты ниже LVL {LeiHengTalents.CapoCounterCombatLevel})")}: 2 удара по {DescriptionBlocks.Accent("1 × сила атаки")} {DescriptionBlocks.Muted("(+0.22 × с патроном)")} с оглушением {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.CapoCounterStunHit1, "0.##"))} и {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.CapoCounterStunHit2, "0.##"))} и отбрасыванием {DescriptionBlocks.Val("100 / 160")}.",
                        "После завершения контратаки пополняет барабан (D можно нажимать и при полном барабане; с талантом Lei Heng контр-D без пополнения не тратит перезарядку раунда и не запускает Reload Mastery).")
                    .ToString(),
                LeiHengTalents.TiantuiStarsBlade => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/lei_heng_d", "Reloading Tiantui Star's Blade")
                    .AbilityIcon("E", "Hud/lei_heng_e", "Blasting Shatterslash [爆碎斬]")
                    .AbilityIcon("R", "Hud/lei_heng_r", "Tanglecleaver [快刀亂麻]")
                    .Summary("Преобразует накладываемый Лэй Хэном Тремор в Tremor - Scorch, усиливая каждый Tremor Burst от стаков Burn.")
                    .TalentPoints(
                        "yellow",
                        "TREMOR - SCORCH",
                        "Hud/lei_heng_tremor_scorch",
                        $"При каждом Tremor Burst наносит дополнительно {DescriptionBlocks.Damage(18f, "за каждый стак Burn", isPure: false)}.",
                        $"Дополнительно накладывает {DescriptionBlocks.Accent($"+{LeiHengTalents.ScorchBonusBurnStacks} Burn")} при срабатывании Tremor Burst.",
                        "Полностью складывается с другими типами Тремора (Amplitude Entanglement).")
                    .ToString(),
                LeiHengTalents.WingedTiger => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/lei_heng_t", "Winged Tiger")
                    .Summary("Открывает способность Winged Tiger (T) — мгновенный направленный рывок за счёт патронов с отменой рывков Q и W.")
                    .TalentPoints(
                        "yellow",
                        "T · WINGED TIGER",
                        "Hud/lei_heng_t",
                        $"Рывок в указанном направлении на {DescriptionBlocks.Val("520")} со скоростью {DescriptionBlocks.Val("2400")} {DescriptionBlocks.Muted("(ускоряется бонусами скорости рывка)")}; при нажатии отменяет активный рывок Q или W в текущей точке.",
                        $"Тратит {DescriptionBlocks.Val("1")} патрон · без перезарядки · до {DescriptionBlocks.Val(LeiHengTalents.WingedTigerMaxUses.ToString())} применений до следующей перезарядки (D).",
                        $"Под действием Shin (心) перестаёт тратить патроны и лимит до перезарядки, получая перезарядку {DescriptionBlocks.Val(DescriptionBlocks.Sec(LeiHengTalents.WingedTigerShinCooldown, "0.#"))}.")
                    .ToString(),
                LeiHengTalents.UnrelentingHunt => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/lei_heng_f", "Chachihu [揷翅虎]")
                    .Summary("Превращает метку Prey (F) в повторяемую охоту с истинным обзором и ловушкой для вражеского Мастера.")
                    .TalentPoints(
                        "yellow",
                        "F · CHACHIHU'S HUNT [揷翅虎]",
                        "Hud/lei_heng_prey",
                        $"Снимает ограничение «1× за раунд» и задаёт перезарядку {DescriptionBlocks.Val(DescriptionBlocks.Sec(LeiHengTalents.UnrelentingHuntCooldown, "0.#"))}.",
                        "Метка Prey не снимается развеиванием и раскрывает цель сквозь туман войны и невидимость.",
                        $"Можно применять на вражеского Мастера — он не сможет покинуть бой {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(LeiHengTalents.PreyMasterTrapDuration, "0.#"))} даже без оглушения.")
                    .ToString(),
                LeiHengTalents.LeiHengRed => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/lei_heng_d", "Reloading Tiantui Star's Blade")
                    .AbilityIcon("F", "Hud/lei_heng_f", "Chachihu [揷翅虎]")
                    .AbilityIcon("R", "Hud/lei_heng_r", "Tanglecleaver [快刀亂麻]")
                    .Summary("Переводит Лэй Хэна в выносливый стиль Extreme Strength [極力] и Shin (心): нарастающие характеристики, усиленный Тремор и несбиваемые удары.")
                    .TalentPoints(
                        "red",
                        "EXTREME STRENGTH [極力] (F)",
                        "Hud/lei_heng_inner_strength",
                        $"Inner Strength [底力] становится Extreme Strength [極力]: стаки не убывают, предел увеличен до {DescriptionBlocks.Val(LeiHengTalents.ExtremeStrengthMaxStacks.ToString())} {DescriptionBlocks.Muted("(вместо 15)")}.",
                        $"Каждый стак дополнительно даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(LeiHengTalents.ExtremeStrengthMrPerStack * 100f, "0.##")}%")} маг. защиты и {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(LeiHengTalents.ExtremeStrengthDashSpeedPctPerStack, "0.##")}%")} скорости рывков.",
                        $"Через {DescriptionBlocks.Val(DescriptionBlocks.Sec(LeiHengTalents.OutOfCombatRegenDelay, "0.#"))} вне боя восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(LeiHengTalents.OutOfCombatRegenPctPerSec, "0.##")}% макс. HP/с")}.")
                    .TalentPoints(
                        "red",
                        "ПЕРЕЗАРЯДКА И УРОН (D / R)",
                        "Hud/lei_heng_d",
                        "Пополнение патронов перезарядкой (D) доступно 1× за раунд (с Capo IIII D остаётся контратакой; старт с полным барабаном не тратит перезарядку раунда и не запускает Reload Mastery).",
                        $"Все способности накладывают {DescriptionBlocks.Ctrl($"+{LeiHengTalents.Red1BonusTremor}")} Тремор; базовый урон Tanglecleaver (R) увеличен на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(LeiHengTalents.Red1TanglecleaverBaseBonus, "0.###")} × сила атаки")} {DescriptionBlocks.Muted("(1.4 → 1.87)")}.",
                        $"Весь наносимый урон Лэй Хэна (кроме Burn) снижен на {DescriptionBlocks.Ctrl($"{red1DropPct}%")}.")
                    .TalentPoints(
                        "red",
                        "SHIN (心) - TIANTUI STAR [天退星]",
                        "Hud/lei_heng_shin",
                        $"Активируется на весь раунд после траты {DescriptionBlocks.Val(LeiHengTalents.ShinRequiredRoundsSpent.ToString())} патронов: {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(LeiHengTalents.ShinDamageReductionPct, "0.#")}%")} получаемого урона и {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(LeiHengTalents.ShinSkillLifestealPct, "0.#")}%")} лечения от способностей.",
                        "Удары ближней серии Q/W, рекасты Q2/W2, рывки Q/W, серия E, контратака Capo IIII и прыжок R не прерываются оглушением (зарядка рывков Q/W и подготовка R на земле по-прежнему сбиваются).")
                    .ToString(),
                LeiHengTalents.TiantuiStar => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/lei_heng_savage_ammo", "Savage Tigermark Round")
                    .AbilityIcon("R", "Hud/lei_heng_r", "Tanglecleaver [快刀亂麻]")
                    .Summary("Открывает усиленные Savage Tigermark Round, сокращает перезарядки за каждый потраченный патрон и вводит механику Overheat.")
                    .TalentPoints(
                        "red",
                        "SAVAGE TIGERMARK ROUND (D / R)",
                        "Hud/lei_heng_savage_ammo",
                        $"Перезарядка (D) заряжает Savage Tigermark Round: {DescriptionBlocks.Guard("+50%")} скорости рывков {DescriptionBlocks.Muted("(вместо +30%)")}, {DescriptionBlocks.Accent("×2 Burn")} и лимит Burn {DescriptionBlocks.Accent($"+{LeiHengTalents.TiantuiStarBurnMaxStacksBonus}")} {DescriptionBlocks.Muted($"(20 → {20 + LeiHengTalents.TiantuiStarBurnMaxStacksBonus})")}.",
                        $"Tanglecleaver (R) тратит только {DescriptionBlocks.Val("1")} патрон вместо всего барабана ({DescriptionBlocks.Accent("+0.8 × сила атаки")} и {DescriptionBlocks.Accent("+6 Burn")} с Savage), сохраняя оставшиеся патроны.",
                        $"С патронами уровни способностей {DescriptionBlocks.Guard($"+{LeiHengTalents.LoadedLevelBonus} LVL")}, без патронов — {DescriptionBlocks.Ctrl($"−{Mathf.Abs(LeiHengTalents.EmptyLevelPenalty)} LVL")} {DescriptionBlocks.Muted("(вплоть до LVL 0; не влияет на предметы и уровни защит)")}.")
                    .TalentPoints(
                        "red",
                        "OVERHEAT И УСКОРЕНИЕ КД",
                        "Hud/lei_heng_overheat",
                        $"Каждый потраченный патрон сокращает текущую перезарядку Q, W, E, R и F на {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(LeiHengTalents.BulletSpendCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(кроме D, T и G)")}.",
                        $"Каждый потраченный патрон даёт {DescriptionBlocks.Ctrl("+1 Overheat")}: {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(LeiHengTalents.OverheatOutgoingPctPerStack, "0")}%")} наносимого урона (кроме Burn) и {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Num(LeiHengTalents.OverheatIncomingAmpPctPerStack, "0")}%")} получаемого урона за стак; снимается через {DescriptionBlocks.Val(DescriptionBlocks.Sec(LeiHengTalents.OverheatOutOfCombatClearTime, "0.#"))} вне боя.",
                        "Overheat от R и комбо G начисляется уже после приземления / финального удара.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }

        static float LeiHengStageScale(float stageW, float stageH) =>
            Mathf.Min(stageW / LeiHengStageRefW, stageH / LeiHengStageRefH);

        static Vector2 LeiHengMapPoint(float lx, float ly, float stageW, float stageH)
        {
            float scale = LeiHengStageScale(stageW, stageH);
            return new Vector2(
                stageW * 0.5f + (lx - 0.5f) * LeiHengStageRefW * scale,
                stageH * 0.5f + (ly - 0.5f) * LeiHengStageRefH * scale);
        }

        static Vector2 LeiHengSwordToStage(float s, float t, float stageW, float stageH)
        {
            float ds = (s - 0.50f) * LeiHengSwordLength;
            float dt = (t - 0.015f) * LeiHengSwordTScale;
            float rx = LeiHengSwordCenterX + ds * LeiHengUx + dt * LeiHengVx;
            float ry = LeiHengSwordCenterY + ds * LeiHengUy + dt * LeiHengVy;
            float scale = LeiHengStageScale(stageW, stageH);
            return new Vector2(
                stageW * 0.5f + (rx - LeiHengStageRefW * 0.5f) * scale,
                stageH * 0.5f + (ry - LeiHengStageRefH * 0.5f) * scale);
        }

        static Vector2 LeiHengSwordToStage(Vector2 st, float stageW, float stageH) =>
            LeiHengSwordToStage(st.x, st.y, stageW, stageH);

        static Vector2 LeiHengStageToSword(Vector2 localPos, float stageW, float stageH)
        {
            float scale = Mathf.Max(0.01f, LeiHengStageScale(stageW, stageH));
            float rx = (localPos.x - stageW * 0.5f) / scale + LeiHengStageRefW * 0.5f;
            float ry = (localPos.y - stageH * 0.5f) / scale + LeiHengStageRefH * 0.5f;
            float dx = rx - LeiHengSwordCenterX;
            float dy = ry - LeiHengSwordCenterY;
            float ds = dx * LeiHengUx + dy * LeiHengUy;
            float dt = dx * LeiHengVx + dy * LeiHengVy;
            return new Vector2(ds / LeiHengSwordLength + 0.50f, dt / LeiHengSwordTScale + 0.015f);
        }

        static float LeiHengNodeSize(TalentTier tier, float stageW, float stageH)
        {
            float scaleNorm = Mathf.Clamp(LeiHengStageScale(stageW, stageH), 0.78f, 1.20f);
            float baseSize = tier == TalentTier.Yellow ? 14f : tier == TalentTier.Red ? 14f : 12f;
            return Mathf.Round(baseSize * scaleNorm);
        }

        static float LhBladeSpineT(float s)
        {
            if (s <= 0.415f) return 0.030f;
            float u = Mathf.Clamp01((s - 0.415f) / (0.922f - 0.415f));
            return 0.030f + 0.012f * u + 0.064f * Mathf.Pow(u, 2.35f);
        }

        static float LhBladeEdgeOuterT(float s)
        {
            if (s <= 0.76f) return -0.031f;
            float u = Mathf.Clamp01((s - 0.76f) / 0.24f);
            return -0.031f + 0.077f * Mathf.Pow(u, 2.10f);
        }

        static float LhBladeEdgeInnerT(float s)
        {
            if (s <= 0.71f) return -0.015f;
            float u = Mathf.Clamp01((s - 0.71f) / 0.29f);
            return -0.015f + 0.061f * Mathf.Pow(u, 2.15f);
        }

        static float LhBayStartS(int bi) => bi == 0 ? LeiHengBay0Start : LeiHengTubeCenters[bi - 1] + LeiHengTubeHalfWidth;
        static float LhBayEndS(int bi) => LeiHengTubeCenters[bi] - LeiHengTubeHalfWidth;

        static int HitTestLeiHengSword(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var st = LeiHengStageToSword(localPos, rect.width, rect.height);
            float s = st.x, t = st.y;
            if (s < -0.03f || s > 1.03f || t < -0.10f || t > 0.16f) return -1;

            // 1. Six exhaust tubes (checked first because tubes sit atop the blade and protrude past the spine).
            for (int ti = 0; ti < LeiHengTubeCenters.Length; ti++)
            {
                float sc = LeiHengTubeCenters[ti];
                float tBot = LhBladeEdgeInnerT(sc) - 0.006f;
                float tTop = LhBladeSpineT(sc) + 0.020f;
                if (Mathf.Abs(s - sc) <= LeiHengTubeHalfWidth + 0.0045f && t >= tBot && t <= tTop)
                    return LeiHengTubeNodeIndices[ti];
            }

            // 2. Six crimson Damascus blade bays (extending to the gold cutting edge for effortless hovering).
            for (int bi = 0; bi < LeiHengBayNodeIndices.Length; bi++)
            {
                float s0 = LhBayStartS(bi), s1 = LhBayEndS(bi);
                if (s >= s0 - 0.003f && s <= s1 + 0.003f)
                {
                    float tBot = LhBladeEdgeOuterT(s) - 0.004f;
                    float tTop = LhBladeSpineT(s) + 0.006f;
                    if (t >= tBot && t <= tTop)
                        return LeiHengBayNodeIndices[bi];
                }
            }

            // 3. Revolver drum, receiver, bolster, and trigger guard.
            if ((s >= 0.292f && s <= 0.427f && t >= -0.066f && t <= 0.056f) ||
                (s >= 0.252f && s < 0.292f && t >= -0.066f && t <= 0.036f))
                return LeiHengTalents.BiggerWeapons;

            // 4. Wrapped handle and pommel ring.
            if (s >= 0.002f && s <= 0.258f && t >= -0.028f && t <= 0.028f)
                return LeiHengTalents.TheThumb;

            // 5. Fallback: marker pin radius so clicking any visible gem always registers.
            float scale = LeiHengStageScale(rect.width, rect.height);
            float bestD2 = (16f * scale) * (16f * scale);
            int best = -1;
            var tree = TalentCatalog.LeiHengTree;
            for (int i = 0; i < tree.Length; i++)
            {
                var mp = LeiHengMapPoint(tree[i].LayoutX, tree[i].LayoutY, rect.width, rect.height);
                float dx = localPos.x - mp.x, dy = localPos.y - mp.y;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            return best;
        }
    }
}
