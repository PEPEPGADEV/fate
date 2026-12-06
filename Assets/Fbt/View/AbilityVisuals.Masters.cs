using System.Collections.Generic;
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

        public const string ShiroCastEffect = "particles/main/masters/shiro/shiro_f/shirou_f_main.vpcf";

        static readonly AbilityVisual SealQ = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_1",
            Title = "Отложенный возврат",
            DescribeWithUnit = (a, u) => a is SealDelayedTeleport q
                ? $"Через {q.Delay:0.#} с переносит героя в выбранную точку{(u?.MasterEmpowered == true ? " в любом месте карты" : $" в пределах {q.MaxDistance:0}")}. " +
                  "Любое оглушение героя во время подготовки отменяет перенос."
                : null,
        };

        static readonly AbilityVisual SealW = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_2",
            Title = "Короткий перенос",
            RejectReason = (_, own, _, _) => (own.IsAnchored || own.IsComboProtected) ? "ГЕРОЙ ЗАКРЕПЛЁН" : null,
            DescribeWithUnit = (a, u) => a is SealShortTeleport w
                ? $"Мгновенно снимает {(u?.MasterEmpowered == true ? "сильным диспелом все негативные эффекты и метки" : "оглушение и замедления")}, " +
                  $"прерывает текущее действие героя и переносит его до {w.RangeHintFor(u):0} к курсору. Разрешено в стане."
                : null,
        };

        static readonly AbilityVisual SealE = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_3",
            Title = "Всплеск восстановления",
            DescribeWithUnit = (a, u) => a is SealRecoveryBurst e
                ? $"Снимает оглушение и дебаффы{(u?.MasterEmpowered == true ? " (сильный диспел)" : "")}, исцеляет {e.MissingHealthPct * (u?.MasterEmpowered == true ? 2f : 1f):0}% " +
                  $"недостающего здоровья, даёт +{e.StatBonus * (u?.MasterEmpowered == true ? 2f : 1f):0} ко всем атрибутам на {e.StatDuration:0} с и отталкивает врагов в радиусе {e.Radius:0} со станом {e.StunDuration:0.##} с."
                : null,
        };

        static readonly AbilityVisual SealD = new AbilityVisual
        {
            Icon = "Hud/master_intervention",
            Title = "Защита печати",
            DescribeWithUnit = (a, u) => a is SealProtection d
                ? $"Дарует герою полную неуязвимость и скрывает полоску здоровья на {d.Duration * (u?.MasterEmpowered == true ? 2f : 1f):0.##} с. Разрешено в стане."
                : null,
        };

        static readonly AbilityVisual ManaRestore = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_4",
            Title = "Цикл Командных Печатей",
            DescribeWithUnit = (a, _) => $"Каждые {a.Cooldown:0} с по часам героя восстанавливает 1 Командную Печать (не ускоряется режимом WTF).",
        };

        static readonly AbilityVisual KiritsuguProvision = new AbilityVisual
        {
            Icon = "Hud/kiritsugu_passive",
            Title = "Подготовка Кирицугу",
            Describe = _ => "Запас 5 Командных Печатей, восстановление 1 печати каждые 90 с. Увеличивает всё получаемое героем золото на +25% (3 125 вместо 2 500 за раунд). В 6-м раунде герой получает 2 осколка Святого Грааля вместо 1.",
        };
        static readonly AbilityVisual RinProvision = new AbilityVisual
        {
            Icon = "Hud/rin_passive",
            Title = "Подготовка Рин",
            DescribeWithUnit = (a, u) =>
            {
                const string baseText = "Увеличенный запас 7 Командных Печатей, восстановление 1 печати каждые 90 с.";
                if (u?.MasterUpgraded != true) return baseText;
                bool off = a is MasterProvisionPassive mp && mp.DisableZelretchComboRefresh;
                return baseText + $"\nУлучшение (клик — переключить): обновление комбо (G) Мечом Зельретча — {(off ? "ВЫКЛ (КД комбо не сбрасывается)" : "ВКЛ")}.";
            },
        };
        static readonly AbilityVisual IlyaProvision = new AbilityVisual
        {
            Icon = "Hud/iliya_passive",
            Title = "Подготовка Иллии",
            Describe = _ => "Запас 10 Командных Печатей, ускоренное восстановление каждые 45 с и снижение перезарядки общих печатей Q/W/E/D на 50%.",
        };
        static readonly AbilityVisual LenProvision = new AbilityVisual
        {
            Icon = "Hud/len_passive",
            Title = "Подготовка Лен",
            Describe = _ => $"Повышает предел скорости передвижения героя до {LenPassiveModifier.HeroMoveSpeedCap:0} и даёт +{LenPassiveModifier.BaseMoveSpeedBonus:0} к скорости (+{LenPassiveModifier.UpgradedMoveSpeedBonus:0} с Улучшением Мастера). " +
                "Позволяет герою отменять обычные касты (не комбо) движением или новой способностью без запуска КД (заряд Зеницу возвращается в запас). " +
                "Скрывает вражеские предупреждения и телеграфы героя: маршрут F Зеницу, конус взгляда Q Шувэня, кольцо пассивки D Икки, подсветку героя на карте/через туман войны и превращает глобальные звуки способностей в локальные. " +
                "С Улучшением Мастера (Грааль): герой скрыт от Observer Ward и зоны захвата, радиус True Sight вражеских Sentry Ward против него снижен вдвое (525), а длительность Dust of Appearance на нём снижена вдвое (5 с).\n\n" +
                $"Последний сон ({MasterCore.LenLastStandDuration:0.#} с): когда здоровье Лен падает до 1 HP, она не падает сразу, а замирает на месте в форме человека на {MasterCore.LenLastStandDuration:0.#} с (нельзя сдвинуть или оглушить, F недоступна, но общие печати Q/W/E/D работают; защищена от AoE — урон наносят только таргетные/прямые атаки). " +
                "Если Лен переживёт это время — благополучно вернётся в запас живой; если получит прямой урон (при 1 HP) или потеряет оставшееся HP (после Подмены) — будет повержена до конца раунда.",
        };
        static string FormatShiroStagesSummary(Unit u)
        {
            int spent = ShiroEvolution.TotalManaSpent(u);
            string S(int n) => ShiroEvolution.HasStage(u, n) ? "✓" : "○";
            return $"7 последовательных этапов (этап N открывается после 1..N−1; каждый этап даёт −{ShiroEvolution.StageDiscountPercent}% стоимости Проекции; потрачено печатей: {spent}/{ShiroEvolution.Stage4SpentThreshold}; Апгрейд Мастера сразу снимает дебафф −1 макс. печати, не дожидаясь 7-го этапа):\n" +
                   $"{S(1)} 1. Старт (1-й раунд): открыта Проекция предметов (R), +1 беспл. проекция/раунд (до 3, тратятся раньше печатей); −20% статов, +20% КД (герой и мастер), −20% маг. резиста, −1 макс. печать (2 на старте).\n" +
                   $"{S(2)} 2. 3 макс. печати: дебаффы снижены до 10%.\n" +
                   $"{S(3)} 3. 3 макс. печати: +15% ко всем статам героя.\n" +
                   $"{S(4)} 4. {ShiroEvolution.Stage4SpentThreshold} потраченных печатей: F по земле метает Меч (LVL 2) вместо трубы, +10% маг. резиста.\n" +
                   $"{S(5)} 5. 4 макс. печати: 2 меча, доп. −{ShiroEvolution.Stage5DiscountPercent}% стоимости Проекции (сверху −{ShiroEvolution.StageDiscountPercent}%/этап); с Апгрейдом Мастера — F на себя или союзного героя (орбита мечей LVL 2 на 25 с, +1 меч/3 с, автоперехват).\n" +
                   $"{S(6)} 6. 5 макс. печатей: сняты дебаффы статов, КД и маг. резиста, 3 меча, −15% КД.\n" +
                   $"{S(7)} 7. Этап 6 + Апгрейд Мастера (Грааль): 4 меча, проигрыш LVL замедляет вражескую атаку на −30%/меч, F по врагу (4 самонаводящихся меча LVL 2 с микростаном).";
        }

        static readonly AbilityVisual ShiroProvision = new AbilityVisual
        {
            Icon = "Hud/shiro_passive",
            Title = "Путь Проекции (7 этапов)",
            DescribeWithUnit = (_, u) => FormatShiroStagesSummary(u),
        };
        static readonly AbilityVisual ShiroProvisionComplete = ShiroProvision.With(v => v.Icon = "Hud/shiro_passive_complete");

        static readonly AbilityVisual KiritsuguF = new AbilityVisual
        {
            Icon = "Hud/kiritsugu_f",
            Title = "Выстрел Истока",
            ProjectileEffect = KiritsuguBulletEffect,
            ProjectileHeight = 160f,
            ProjectileStopOnDestroy = true,
            DescribeWithUnit = (a, u) => a is KiritsuguShot s
                ? u?.MasterUpgraded == true
                    ? $"Пуля LVL ∞ пробивает защиту D, снимает сильным диспелом баффы, наносит {s.IntMultiplier:0.#} × ИНТ маг. урона + {s.UpgradedMaxHealthPct:0}% макс. HP чистым уроном и на {s.UpgradedRevokeDuration:0.#} с накладывает безмолвие, истощение, −99% скорости и блок печатей. При клике рядом с видимым вражеским мастером — засада за спину на 100% его HP."
                    : $"Кирицугу появляется позади героя и выпускает пулю LVL ∞ на {KiritsuguShot.BulletDistance:0}: сильный диспел баффов, {s.IntMultiplier:0.#} × ИНТ маг. урона, оглушение {s.StunDuration:0.#} с и на {s.RevokeDuration:0.#} с безмолвие, истощение и блок печатей."
                : null,
        };

        static readonly AbilityVisual RinF = new AbilityVisual
        {
            Icon = "Hud/rin_f",
            Title = "Шквал Гандра",
            ProjectileEffect = RinShotEffect,
            ProjectileHeight = 160f,
            ProjectileStopOnDestroy = true,
            DescribeWithUnit = (a, u) => a is RinBarrage r
                ? $"Рин отпрыгивает назад и выпускает 4 изогнутых выстрела LVL {(u?.MasterUpgraded == true ? r.UpgradedCombatLevel : r.CombatLevel)} по {r.IntMultiplier:0.#} × ИНТ маг. урона с отталкиванием." +
                  (u?.MasterUpgraded == true
                      ? $" При клике ближе {r.StonesRange:0} от героя за {r.StonesCastTime:0.##} с бросает веер из {r.StonesCount} самоцветов LVL 1 по {r.StonesIntMultiplier:0.#} × ИНТ маг. урона."
                      : "")
                : null,
        };

        static readonly AbilityVisual IlyaF = new AbilityVisual
        {
            Icon = "Hud/iliya_f",
            Title = "Благословение Иллии",
            DescribeWithUnit = (a, u) => a is IlyasvielBlessing b
                ? $"Каст {b.CastTime:0.#} с (доступно даже когда герой оглушён). На {IlyasvielBlessing.BuffDuration:0} с даёт герою LVL +1 (до 5), " +
                  $"+{(u?.MasterUpgraded == true ? b.UpgradedBonusDamagePct : b.BonusDamagePct):0}% урона и +{(u?.MasterUpgraded == true ? b.UpgradedGainPct : b.GainPct):0}% прироста ресурсов (заряд, Shin, Гармония и Разрушение)." +
                  (u?.MasterUpgraded == true ? " Мгновенно снимает с героя оглушение и дебаффы сильным диспелом." : "")
                : null,
        };

        static readonly AbilityVisual IlyaUpgradedQ = new AbilityVisual
        {
            Icon = "Hud/iliya_q",
            Title = "Натиск Геракла",
            RejectReason = (_, _, _, active) => active is HeraclesCharge hc && hc.Stage != HeraclesStage.None ? "УЖЕ АКТИВНО" : null,
            DescribeWithUnit = (a, _) => a is HeraclesCharge h
                ? $"Призывает неуязвимого Геракла (1 печать, КД {h.Cooldown:0} с): {h.PulseCount} импульсов рёва по {h.PulseStrMultiplier:0.#} × СИЛ в радиусе {h.PulseRadius:0}, " +
                  $"затем рывок LVL {h.CombatLevel} до {h.MaxDistance:0}. При захвате протаскивает врага и обрушивает сокрушающий удар на {h.StrMultiplier:0.#} × СИЛ в радиусе {h.AoeRadius:0} " +
                  $"(+{h.GrabBonusStrMultiplier:0.#} × СИЛ захваченному и оглушение {h.GrabStunDuration:0.#} с); при промахе — удар по земле на {h.StrMultiplier:0.#} × СИЛ."
                : null,
        };

        static readonly AbilityVisual LenF = new AbilityVisual
        {
            Icon = "Hud/len_f",
            Title = "Сон Лен",
            RejectReason = (_, _, caster, _) => caster.MasterState != MasterState.Parked ? "УЖЕ ПРИЗВАНА" : null,
            DescribeWithUnit = (a, u) => a is LenDream d
                ? $"Призывает невидимую кошку Лен на {(u?.MasterUpgraded == true ? d.UpgradedManifestDuration : d.ManifestDuration):0} с — кошка обладает истинным зрением (раскрывает невидимость, варды и маскировку в своём обзоре {Simulation.MasterVisionRange:0}). " +
                  $"Приказ атаки ({AttackMoveHint()}) запускает рывок LVL 1 на {d.DashDistance:0} ({d.DashAgiMultiplier:0.#} × ЛОВ и стан {d.DashStunDuration:0.#} с)." +
                  (u?.MasterUpgraded == true
                      ? $" При попадании продолжает рывком LVL {d.SecondDashCombatLevel} с 3 клонами-ловушками по {d.CloneAgiMultiplier:0.#} × ЛОВ и подбросом; повторная F меняет героя и кошку местами."
                      : "")
                : null,
        };

        static readonly AbilityVisual LenCatDashVis = new AbilityVisual
        {
            Icon = "Hud/len_f2",
            Title = "Кошачий бросок",
            ProjectileEffect = LenCloneEffect,
            ProjectileHeight = 0f,
            ProjectileStopOnDestroy = true,
            Describe = _ => "Стремительный прыжок кошки Лен к точке атаки.",
        };

        static readonly AbilityVisual LenSwapVis = new AbilityVisual
        {
            Icon = "Hud/len_f2",
            Title = "Подмена Лен",
            RejectReason = (world, _, caster, active) => !active.CanUseInCurrentState(world, caster) ? "ГЕРОЙ ЗАНЯТ" : null,
            DescribeWithUnit = (a, _) => a is LenSwap s
                ? $"Оставляет на месте героя приманку на {s.DecoyDuration:0.#} с (продолжающую анимацию каста или бег), переносит героя к кошке с невидимостью на {s.InvisibilityDuration:0.#} с. " +
                  $"Если приманка выжила, на её месте на {MasterCore.LenLastStandDuration:0.#} с проявляется Лен в «Последнем сне» с текущим HP (защищена от AoE и контроля; если не опустить до 1 HP прямыми атаками — вернётся в запас, иначе падёт до конца раунда)."
                : null,
        };

        static readonly AbilityVisual ShiroF = new AbilityVisual
        {
            Icon = "Hud/shiro_f",
            Title = "Проецируемое оружие",
            DescribeWithUnit = (a, u) => a is ShiroSwordBarrage b
                ? (ShiroEvolution.HasStage(u, 4)
                    ? $"Каст {b.CastTime:0.##} с (остаётся {b.LingerDuration:0.#} с): по земле выпускает {ShiroEvolution.SwordCount(u)} меч(а) LVL 2 ({b.SwordIntMultiplier:0.#} × ИНТ маг. урона, микростан {b.SwordMicroStun:0.##} с, дальность {b.Range:0})."
                    : $"Каст {b.CastTime:0.##} с (остаётся {b.LingerDuration:0.#} с): запускает металлическую трубу LVL 1 ({b.PipeIntMultiplier:0.#} × ИНТ маг. урона, стан {b.PipeStunDuration:0.##} с, дальность {b.Range:0}).") +
                  (u?.MasterUpgraded == true && ShiroEvolution.HasStage(u, 5)
                      ? $" Клик по своему или союзному герою (≤ {b.Range:0}): орбита мечей LVL 2 на {b.OrbitDuration:0} с (+1 меч / {b.OrbitRegenInterval:0} с), автоперехват вражеских рывков и снарядов."
                      : "") +
                  (ShiroEvolution.HasStage(u, 7)
                      ? $" Клик по врагу (≤ {b.EnemyCastRange:0}): 4 самонаводящихся меча LVL 2 атакуют через {b.EnemySwordDelay:0.#} с. Проигравшие LVL-столкновение мечи замедляют атаку врага на −{b.ClashSlowPerSwordPct:0}% за меч."
                      : "")
                : null,
        };

        static readonly AbilityVisual ShiroProjectionVis = new AbilityVisual
        {
            Icon = "Hud/shiro_passive",
            Title = "Проекция предметов (R)",
            DescribeWithUnit = (a, u) => a is ShiroProjection p
                ? $"Воссоздаёт любой предмет (Лавка базы, Чёрный рынок +{p.BlackMarketCostBonusPercent}%, одноразовый базовый Меч Зельретча, реликвия героя). " +
                  $"Цена: {p.GoldPerMana:N0} з. = 1 печать (бесценные = {p.PricelessGold:N0} з., −{ShiroEvolution.StageDiscountPercent}%/этап + −{ShiroEvolution.Stage5DiscountPercent}% на 5 этапе" +
                  $"{(p.DiscountPercent(u) > 0 ? $", сейчас −{p.DiscountPercent(u)}%" : "")}), каст {p.SecondsPerMana:0.#} с / печать, прогресс сохраняется. " +
                  $"С 1 раунда: +1 беспл. проекция/раунд (до {p.MaxFreeProjections}, сейчас {p.FreeProjections}/{p.MaxFreeProjections}; расходуются раньше Командных Печатей).\n\n" +
                  FormatShiroStagesSummary(u)
                : null,
        };
        static readonly AbilityVisual ShiroProjectionVisComplete = ShiroProjectionVis.With(v => v.Icon = "Hud/shiro_passive_complete");

    }
}
