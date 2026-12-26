using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal static Texture2D OkadaQIcon => OkadaQVis.IconTexture;
        internal static Texture2D OkadaWIcon => OkadaWVis.IconTexture;
        internal static Texture2D OkadaEIcon => OkadaEVis.IconTexture;
        internal static Texture2D OkadaDIcon => OkadaDVis.IconTexture;
        internal static Texture2D OkadaFIcon => OkadaFVis.IconTexture;
        internal static Texture2D OkadaRIcon => OkadaRVis.IconTexture;
        internal static Texture2D OkadaGIcon => OkadaComboVis.IconTexture;

        static float OkadaAgiDmg(Unit u, float mult) => u != null ? u.Agility * mult : 0f;

        static float OkadaKv(string abilityKey, string field, float fallback)
        {
            if (!HeroData.HasAbility(abilityKey)) return fallback;
            return Kv1.Float(HeroData.Ability(abilityKey), "AbilityValues." + field, fallback);
        }

        internal static AbilityVisual ResolveOkadaAbility(Ability ability) => ability switch
        {
            Core.OkadaQ _ => OkadaQVis,
            Core.OkadaW _ => OkadaWVis,
            Core.OkadaE _ => OkadaEVis,
            Core.OkadaD _ => OkadaDVis,
            Core.OkadaF _ => OkadaFVis,
            Core.OkadaR _ => OkadaRVis,
            Core.OkadaShimatsuken _ => OkadaShimatsukenVis,
            Core.OkadaCombo _ => OkadaComboVis,
            _ => null,
        };

        static readonly Dictionary<string, AbilityVisual> StolenOkadaVisualCache = new Dictionary<string, AbilityVisual>(32);

        internal static AbilityVisual ResolveOkadaShimatsukenSlot(Simulation world, Unit caster, OkadaShimatsuken shim)
        {
            if (shim == null)
                return OkadaShimatsukenVis;

            if (shim.HasDeathblowTargetInRange(caster))
                return OkadaDeathblowVis;

            if (!shim.HasStolenMove && !shim.CanDetonateDelayedCut)
                return OkadaShimatsukenVis;

            string iconPath = OkadaShimatsukenVis.Icon;
            string stolenTitle = null;
            if (shim.TryResolveStolenSource(world, out var srcOwner, out var srcAb))
            {
                var srcVis = For(srcAb, srcOwner, isOwnerViewer: false);
                if (srcVis != null)
                {
                    if (!string.IsNullOrEmpty(srcVis.Icon)) iconPath = srcVis.Icon;
                    stolenTitle = srcVis.Title;
                }
            }

            bool recast = shim.CanDetonateDelayedCut;
            string formLabel = FormatShimatsukenFormTitle(shim.StolenForm);
            string title = recast
                ? "Симацукэн · Взрыв зарубки"
                : !string.IsNullOrEmpty(stolenTitle)
                    ? $"Симацукэн · {stolenTitle}"
                    : $"Симацукэн · {formLabel}";

            bool crimsonWave = OkadaCommon.HasManslayer(caster);
            string cacheKey = $"{iconPath}|{title}|{(recast ? 1 : 0)}|{(crimsonWave ? 1 : 0)}";
            if (!StolenOkadaVisualCache.TryGetValue(cacheKey, out var cached))
            {
                bool waveRed = crimsonWave;
                cached = new AbilityVisual
                {
                    Icon = iconPath,
                    Title = title,
                    ProjectileHeight = 105f,
                    DrawProjectile = (pos, rot, elapsed) => OkadaVfxEngine.DrawWindWaveProjectile(pos, rot, elapsed, crimson: waveRed),
                    Describe = a => DescribeOkadaShimatsuken(a, null, null),
                    DescribeWithUnit = (a, u) => DescribeOkadaShimatsuken(a, null, u),
                    DescribeWithWorld = DescribeOkadaShimatsuken,
                };
                StolenOkadaVisualCache[cacheKey] = cached;
            }
            return cached;
        }

        static string FormatShimatsukenFormTitle(OkadaShimatsukenForm form) => form switch
        {
            OkadaShimatsukenForm.DashSlash => "Рывок клинка",
            OkadaShimatsukenForm.WindBlade => "Лезвие ветра",
            OkadaShimatsukenForm.ShadowAmbush => "Теневой перенос",
            OkadaShimatsukenForm.CrossCleaver => "Прыжок-крест",
            OkadaShimatsukenForm.FlurryCounter => "Вихрь клинков",
            OkadaShimatsukenForm.DelayedCut => "Кровавая зарубка",
            _ => "Симацукэн",
        };

        static readonly AbilityVisual OkadaQVis = new AbilityVisual
        {
            Icon = "Hud/okada_q",
            Title = "Симацукэн: Сжатая земля",
            Describe = a => DescribeOkadaQ(a, null),
            DescribeWithUnit = DescribeOkadaQ,
        };

        static string DescribeOkadaQ(Ability a, Unit u)
        {
            var q = a as OkadaQ;
            float range = q != null ? q.EffectiveCastRange(u) : OkadaKv(OkadaQ.Name, "cast_range", 700f);
            float mult = q != null ? q.EffectiveAgiMultiplier(u) : OkadaKv(OkadaQ.Name, "agi_mult", 1.60f);
            float width = q?.StrikeWidth ?? OkadaKv(OkadaQ.Name, "strike_width", 170f);
            float clonePct = q?.ClonesDamagePercent ?? OkadaKv(OkadaQ.Name, "clones_damage_pct", 25f);
            float saDur = q?.SaDebuffDuration ?? OkadaKv(OkadaQ.Name, "sa_debuff_duration", 0.65f);

            var desc = DescriptionBlocks.Create()
                .Summary("Ненаправленный рывок: Окада мгновенно переносится за указанную точку и проносится сквозь неё обратно к точке старта. Задев врага, глубоко прорезает его насквозь и останавливается спереди цели.")
                .Stat("Урон пронзания", DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Дальность и ширина", $"точка до {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(width, "0"))}")
                .Stat("Убийца людей (D)", $"2 фланговых клона пронзают точку одновременно за {DescriptionBlocks.Val($"{DescriptionBlocks.Num(clonePct, "0")}%")} урона каждый");

            if (OkadaTalents.HasCompressedStep(u))
                desc.Talent("yellow", "Сжатый шаг · Ловушка", $"Повторное нажатие Q во время рывка останавливает Окаду в текущей точке с круговым взмахом ({OkadaTalents.CompressedStepBrakeSlashRadius:0}, {DescriptionBlocks.Num(OkadaTalents.CompressedStepBrakeSlashAgiMult, "0.#")} × ЛОВ). Попадание Q обездвиживает на {DescriptionBlocks.Sec(OkadaTalents.CompressedStepQRootDuration, "0.##")}; прорез сквозь готовящиеся Клещи (F) мгновенно захлопывает их и даёт «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.CompressedStepFManslayerDuration, "0.#")}.");
            if (OkadaTalents.HasPhantomIaido(u))
                desc.Talent("red", "Театр теней Тосы", "При переносе оставляет в точке старта живого иайдо-клона (как от W).");

            return desc.ToString();
        }

        static readonly AbilityVisual OkadaWVis = new AbilityVisual
        {
            Icon = "Hud/okada_w",
            Title = "Лунный финт",
            Describe = a => DescribeOkadaW(a, null),
            DescribeWithUnit = DescribeOkadaW,
        };

        static string DescribeOkadaW(Ability a, Unit u)
        {
            var w = a as OkadaW;
            float dist = w != null ? w.EffectiveDistance(u) : OkadaKv(OkadaW.Name, "distance", 460f);
            float rad = w != null ? w.EffectiveSlashRadius(u) : OkadaKv(OkadaW.Name, "radius", 290f);
            float mult = w != null ? w.EffectiveAgiMultiplier(u) : OkadaKv(OkadaW.Name, "agi_mult", 1.48f);
            float cloneMult = w?.CloneAgiMultiplier ?? OkadaKv(OkadaW.Name, "clone_agi_mult", 1.20f);
            float maxChargePct = w?.MaxChargeBonusPercent ?? OkadaKv(OkadaW.Name, "max_charge_bonus_pct", 50f);
            float maxCloneMult = cloneMult * (1f + maxChargePct / 100f);
            float dur = w != null ? w.EffectiveDecoyDuration(u) : OkadaKv(OkadaW.Name, "clone_duration", 2.6f);
            float rootDur = w?.CloneRootDuration ?? OkadaKv(OkadaW.Name, "clone_root_duration", 0.65f);

            var desc = DescriptionBlocks.Create()
                .Summary("Окада рубит широким веерным полумесяцем в сторону курсора и отскакивает назад, оставляя на месте старта клона-приманку в стойке иайдо (визуально 1-в-1 с E).")
                .Stat("Веерный разрез", $"{DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false)} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(rad, "0"))} · отскок назад {DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0"))}")
                .Stat("Клон-приманка и заряд", $"стоит {DescriptionBlocks.Sec(dur, "0.#")}, накапливая заряд урона до +{maxChargePct:0}% ({DescriptionBlocks.Damage(OkadaAgiDmg(u, cloneMult), $"{DescriptionBlocks.Num(cloneMult, "0.##")} × ЛОВ", isPure: false)} → {DescriptionBlocks.Damage(OkadaAgiDmg(u, maxCloneMult), $"{DescriptionBlocks.Num(maxCloneMult, "0.##")} × ЛОВ", isPure: false)}) и {DescriptionBlocks.Ctrl($"обездвиживание {DescriptionBlocks.Sec(rootDur, "0.##")}")} при приближении врага")
                .Stat("Убийца людей (D)", "Отскок быстрее и проходит сквозь преграды");

            if (OkadaTalents.HasSheathPoise(u))
                desc.Talent("yellow", "Выдержка ножен", $"Клоны-приманки заряжаются на {(OkadaTalents.SheathPoiseChargeRateMult - 1f) * 100f:0}% быстрее; контр-разрезы с зарядом от 50% разрубают вражеские снаряды до 1-го уровня (при 100% — до 2-го уровня).");
            if (OkadaTalents.HasPhantomIaido(u))
                desc.Talent("red", "Театр теней Тосы", $"{OkadaTalents.PhantomIaidoWCharges} заряда, до {OkadaTalents.PhantomIaidoMaxDecoys} клонов одновременно ({DescriptionBlocks.Sec(OkadaTalents.PhantomIaidoDecoyDuration, "0.#")}). Нажатие W по клону (или в любую точку при 0 зарядах W, перезарядка {DescriptionBlocks.Sec(OkadaTalents.PhantomIaidoSwapCooldown, "0.#")}) мгновенно меняет с ним местами, оставляя клона позади.");
            else
                desc.Stat("Повторное W", "Окада мгновенно меняется местами с клоном и бьёт заряженным контр-разрезом в сторону курсора");

            return desc.ToString();
        }

        static readonly AbilityVisual OkadaEVis = new AbilityVisual
        {
            Icon = "Hud/okada_e",
            Title = "Иайдо-стойка",
            Describe = a => DescribeOkadaE(a, null),
            DescribeWithUnit = DescribeOkadaE,
        };

        static string DescribeOkadaE(Ability a, Unit u)
        {
            var e = a as OkadaE;
            bool manslayer = OkadaCommon.HasManslayer(u);
            float dist = e != null ? e.EffectiveDashDistance(u, manslayer) : OkadaKv(OkadaE.Name, "dash_distance", 620f);
            float rad = e?.TriggerRadius ?? OkadaKv(OkadaE.Name, "trigger_radius", 280f);
            float dur = e?.StanceDuration ?? OkadaKv(OkadaE.Name, "stance_duration", 2.4f);
            float mult = e != null ? e.EffectiveAgiMultiplier(u) : OkadaKv(OkadaE.Name, "agi_mult", 1.72f);
            float maxChargePct = e?.MaxChargeBonusPercent ?? OkadaKv(OkadaE.Name, "max_charge_bonus_pct", 50f);
            float maxMult = mult * (1f + maxChargePct / 100f);
            float rootDur = e != null ? e.EffectiveManualRoot(u) : OkadaKv(OkadaE.Name, "root_duration", 0.70f);
            float counterRootDur = e != null ? e.EffectiveCounterRoot(u) : OkadaKv(OkadaE.Name, "trap_root_duration", 0.85f);
            float refundPct = (e != null ? e.EffectiveCancelRefundFraction(u) : 0.50f) * 100f;
            float reduct = e?.DamageReductionPercent ?? OkadaKv(OkadaE.Name, "dmg_reduct", 25f);

            var desc = DescriptionBlocks.Create()
                .Summary("Окада садится в иайдо-стойку (визуально неотличимую от клона-приманки W), накапливая концентрацию: чем дольше держится стойка, тем сильнее урон выпада. По достижении полного заряда без оглушения он автоматически срывается в выпад вперёд.")
                .Stat("Стойка и заряд", $"{DescriptionBlocks.Guard($"−{reduct:0}% урона")} до {DescriptionBlocks.Sec(dur, "0.#")} · урон растёт от {DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false)} до {DescriptionBlocks.Damage(OkadaAgiDmg(u, maxMult), $"{DescriptionBlocks.Num(maxMult, "0.##")} × ЛОВ (+{maxChargePct:0}%)", isPure: false)}")
                .Stat("Авто-перехват", $"если враг входит в радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(rad, "0"))}, Окада сам пронзает его на {DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0"))} с {DescriptionBlocks.Ctrl($"обездвиживанием {DescriptionBlocks.Sec(counterRootDur, "0.##")}")}")
                .Stat("Повторное E", $"мгновенный выпад к курсору с {DescriptionBlocks.Ctrl($"обездвиживанием {DescriptionBlocks.Sec(rootDur, "0.##")}")} · отмена движением или другой способностью возвращает {DescriptionBlocks.Guard($"{refundPct:0}%")} перезарядки")
                .Stat("Убийца людей (D)", "Дальность выпада увеличена, полоса разреза шире, +15% урона");

            if (OkadaTalents.HasSheathPoise(u))
                desc.Talent("yellow", "Выдержка ножен", $"Заряд копится на {(OkadaTalents.SheathPoiseChargeRateMult - 1f) * 100f:0}% быстрее; отмена E сохраняет заряд на {DescriptionBlocks.Sec(OkadaTalents.SheathPoiseCarryDuration, "0.#")} для следующего удара Q, W, F или R (до +{OkadaTalents.SheathPoiseCarryMaxDamageBonus * 100f:0}%). Выпад при заряде ≥ 50% разрубает снаряды до 1-го уровня (при 100% — до 2-го уровня и +{OkadaTalents.SheathPoiseFullChargeDamageBonus * 100f:0}% урона).");
            if (OkadaTalents.HasCompressedStep(u))
                desc.Talent("yellow", "Сжатый шаг · Ловушка", $"Прорез выпадом E сквозь готовящиеся Клещи (F) мгновенно захлопывает их и даёт «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.CompressedStepFManslayerDuration, "0.#")}.");
            if (OkadaTalents.HasPhantomIaido(u))
                desc.Talent("red", "Театр теней Тосы", $"Вход в стойку смещает Окаду на {OkadaTalents.PhantomIaidoESidestepDistance:0} вбок, оставляя клона-двойника; выпад E заставляет всех живых клонов одновременно сорваться к цели.");

            return desc.ToString();
        }

        static readonly AbilityVisual OkadaDVis = new AbilityVisual
        {
            Icon = "Hud/okada_d",
            Title = "Убийца людей · Отвод клинка",
            Describe = a => DescribeOkadaD(a, null),
            DescribeWithUnit = DescribeOkadaD,
        };

        static string DescribeOkadaD(Ability a, Unit u)
        {
            var d = a as OkadaD;
            float actDur = d != null ? d.EffectiveActiveDuration(u) : OkadaKv(OkadaD.Name, "active_duration", 4.5f);
            float pasDur = d != null ? d.EffectivePassiveDuration(u) : OkadaKv(OkadaD.Name, "passive_duration", 10.0f);
            float pasRad = d != null ? d.EffectivePassiveRadius(u) : OkadaKv(OkadaD.Name, "passive_radius", 350f);
            float parryDur = d != null ? d.EffectiveParryDuration(u) : OkadaKv(OkadaD.Name, "parry_duration", 0.48f);
            int parryLvl = d != null ? d.EffectiveParryLevel(u) : (int)OkadaKv(OkadaD.Name, "parry_level", 2f);

            float parrySuccessCd = d?.ParrySuccessCooldown ?? OkadaKv(OkadaD.Name, "parry_success_cooldown", 6.0f);
            float baseCd = d?.Cooldown ?? OkadaKv(OkadaD.Name, "custom_cooldown", 16.0f);

            var desc = DescriptionBlocks.Create()
                .Summary("Пассивно: при убийстве вражеского героя или его гибели рядом Окада входит в состояние «Убийцы людей».")
                .Summary("Активно: мгновенно входит в «Убийцу людей» и открывает круговую стойку парирования, отражающую вражеские удары и ворующую их приём в «Симацукэн» (R).")
                .Stat("Парирование", $"{DescriptionBlocks.Guard($"LVL {parryLvl} на {DescriptionBlocks.Sec(parryDur, "0.##")}")} · Окада фиксируется в стойке; прерывает рывки, отражает снаряды обратно, сбивает таргетные касты и ближние серии ({DescriptionBlocks.Sec(OkadaD.ParryStaggerDuration, "0.##")} стаггера). Обычное парирование пропускает {OkadaD.ParryChipDamageFraction * 100f:0}% урона удара по Окаде; идеальное парирование (первые {DescriptionBlocks.Sec(OkadaD.PerfectParryWindow, "0.##")}) блокирует 100% урона. Успешный отвод крадёт приём в R, сбрасывает КД R, ставит КД D на {DescriptionBlocks.Sec(parrySuccessCd, "0.#")} (вместо {DescriptionBlocks.Sec(baseCd, "0.#")}) и продлевает «Убийцу людей»")
                .Stat("Активная длительность", DescriptionBlocks.Val(DescriptionBlocks.Sec(actDur, "0.#")))
                .Stat("Пассивная длительность", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(pasDur, "0.#"))} {DescriptionBlocks.Muted($"(радиус {DescriptionBlocks.Num(pasRad, "0")})")}")
                .Note("Длительность «Убийцы людей» работает как уникальный ресурс героя: продлевается благословением Иллии (F), Пивом (+2,5 с) и восстанавливается Часами Данте.");

            if (OkadaTalents.HasSkyOnThatDay(u))
                desc.Talent("yellow", "Небо того дня", $"Пока активен «Убийца людей», урон по вражеским героям продлевает форму (+{DescriptionBlocks.Sec(OkadaTalents.SkyManslayerExtendPerHit, "0.##")} раз в {DescriptionBlocks.Sec(OkadaTalents.SkyManslayerExtendInternalCd, "0.##")}, до {DescriptionBlocks.Sec(OkadaTalents.SkyManslayerExtendCap, "0.#")}). Пассивное срабатывание даёт +{OkadaTalents.SkyHastePercent:0}% скорости на {DescriptionBlocks.Sec(OkadaTalents.SkyHasteDuration, "0.#")} и раскрывает врагов в радиусе {OkadaTalents.SkyVisionRadius:0} на {DescriptionBlocks.Sec(OkadaTalents.SkyVisionDuration, "0.#")}.");
            if (OkadaTalents.HasGeniusEye(u))
                desc.Talent("yellow", "Взгляд гения", $"Приёмы, украденные парированием D, всегда усилены «Убийцей людей» и наносят +{OkadaTalents.GeniusEyeParryDamageBonus * 100f:0}% урона.");
            if (OkadaTalents.HasSteelRhythm(u))
                desc.Talent("red", "Колебание — поражение", $"Успешное парирование мгновенно сбрасывает перезарядку D в 0 с, накапливает серию (окно сужается с каждым парированием до {DescriptionBlocks.Sec(OkadaTalents.SteelRhythmMinParryDuration, "0.##")}), позволяет отменять рывки и подготовку в D, ломает Концентрацию врагов и открывает «Смертельный удар» на R. Идеальное парирование (Perfect Parry, первые {DescriptionBlocks.Sec(OkadaD.PerfectParryWindow, "0.##")}): блокирует 100% урона, отбивает способности вплоть до 3-го уровня (повышая украденный R до 3-го) и набивает на +{(OkadaTalents.SteelRhythmPerfectPostureMult - 1f) * 100f:0}% больше Концентрации.");

            return desc.ToString();
        }

        static readonly AbilityVisual OkadaFVis = new AbilityVisual
        {
            Icon = "Hud/okada_f",
            Title = "Клещи Хитокири",
            Describe = a => DescribeOkadaF(a, null),
            DescribeWithUnit = DescribeOkadaF,
        };

        static string DescribeOkadaF(Ability a, Unit u)
        {
            var f = a as OkadaF;
            float range = f != null ? f.EffectiveRange(u) : OkadaKv(OkadaF.Name, "range", 650f);
            float rad = f != null ? f.EffectiveRadius(u) : OkadaKv(OkadaF.Name, "radius", 280f);
            float mult = f != null ? f.EffectiveAgiMultiplier(u) : OkadaKv(OkadaF.Name, "agi_mult", 2.04f);
            float delay = f != null ? f.EffectiveClonesDelay(u) : OkadaKv(OkadaF.Name, "clones_delay", 0.36f);
            float stun = f != null ? f.EffectiveStunDuration(u) : OkadaKv(OkadaF.Name, "stun_duration", 0.50f);

            var desc = DescriptionBlocks.Create()
                .Summary("Ловушка по области: вокруг выбранной точки появляются 2 фантома Окады, натягивают нити-разломы и синхронно проносятся сквозь центр.")
                .Stat("Урон схлопывания", DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Область и задержка", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(rad, "0"))} · замах {DescriptionBlocks.Sec(delay, "0.##")}")
                .Stat("Контроль", $"{DescriptionBlocks.Ctrl($"Стягивание к центру + оглушение {DescriptionBlocks.Sec(stun, "0.##")}")}")
                .Stat("Убийца людей (D)", "Появляются 3 фантома треугольником, увеличивая урон схлопывания");

            if (OkadaTalents.HasCompressedStep(u))
                desc.Talent("yellow", "Сжатый шаг · Ловушка", $"Прорез Q или E сквозь готовящиеся Клещи мгновенно захлопывает их с усиленным стягиванием (+{OkadaTalents.CompressedStepFExtraPull:0}) и даёт Окаде «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.CompressedStepFManslayerDuration, "0.#")}.");

            return desc.ToString();
        }

        static readonly AbilityVisual OkadaDeathblowVis = new AbilityVisual
        {
            Icon = "Hud/okada_g",
            Title = "Смертельный удар",
            Describe = a => DescribeOkadaDeathblow(null),
            DescribeWithUnit = (a, u) => DescribeOkadaDeathblow(u),
            DescribeWithWorld = (a, w, u) => DescribeOkadaDeathblow(u),
        };

        static string DescribeOkadaDeathblow(Unit u) => DescriptionBlocks.Create()
            .Summary("Мгновенный прорыв сквозь врага со сломанной Концентрацией: наносит чистый урон (LVL 3), снимает метку и сбрасывает перезарядку Q и W.")
            .Stat("Чистый урон", $"{DescriptionBlocks.Damage(OkadaAgiDmg(u, OkadaTalents.SteelRhythmDeathblowActiveAgiMult), $"{DescriptionBlocks.Num(OkadaTalents.SteelRhythmDeathblowActiveAgiMult, "0.##")} × ЛОВ", isPure: true)} + {DescriptionBlocks.Num(OkadaTalents.SteelRhythmDeathblowActiveMissingHpFraction * 100f, "0.#")}% от недостающего здоровья цели")
            .Stat("Дальность рывка", DescriptionBlocks.Val(DescriptionBlocks.Num(OkadaTalents.SteelRhythmDeathblowDashRange, "0")))
            .Note("Не расходует украденный приём «Симацукэн» и не даёт лечения.")
            .ToString();

        static readonly AbilityVisual OkadaShimatsukenVis = new AbilityVisual
        {
            Icon = "Hud/okada_shimatsuken",
            Title = "Симацукэн: Подражание",
            ProjectileHeight = 105f,
            DrawProjectile = (pos, rot, elapsed) => OkadaVfxEngine.DrawWindWaveProjectile(pos, rot, elapsed, crimson: false),
            Describe = a => DescribeOkadaShimatsuken(a, null, null),
            DescribeWithUnit = (a, u) => DescribeOkadaShimatsuken(a, null, u),
            DescribeWithWorld = DescribeOkadaShimatsuken,
        };

        static string DescribeOkadaShimatsuken(Ability a, Simulation world, Unit u)
        {
            var s = a as OkadaShimatsuken;
            bool hasStolen = s != null && s.HasStolenMove;
            bool recast = s != null && s.CanDetonateDelayedCut;

            if (recast)
            {
                float boomMult = s.DelayedBoomAgiMult;
                return DescriptionBlocks.Create()
                    .Summary("Повторное нажатие R: Окада поправляет касу и мгновенно подрывает «Кровавые зарубки» на всех отмеченных врагах в радиусе 1500.")
                    .Stat("Урон подрыва", DescriptionBlocks.Damage(OkadaAgiDmg(u, boomMult), $"{DescriptionBlocks.Num(boomMult, "0.##")} × ЛОВ", isPure: true))
                    .Stat("Эффект", $"{DescriptionBlocks.Ctrl("Оглушение 0,65 с")} · окно {DescriptionBlocks.Sec(s.DelayedRecastRemaining, "0.#")}")
                    .ToString();
            }

            if (hasStolen)
            {
                string srcName = null;
                if (s.TryResolveStolenSource(world, out var srcOwner, out var srcAb))
                    srcName = For(srcAb, srcOwner, isOwnerViewer: false)?.Title;

                bool pure = s.DamageKindFor(u) == DamageKind.Pure;
                bool pierces = (s.StolenTraits & OkadaStolenTraits.PiercesTerrain) != 0;
                bool heavy = (s.StolenTraits & OkadaStolenTraits.HeavyImpact) != 0;
                bool parryMastered = (s.StolenTraits & OkadaStolenTraits.ParryMastered) != 0;
                string formName = FormatShimatsukenFormTitle(s.StolenForm);

                string formSummary = s.StolenForm switch
                {
                    OkadaShimatsukenForm.DashSlash => "Стремительный рывок с перенятой скоростью и дальностью, рассекающий врагов вдоль пути (под D клон повторяет разрез).",
                    OkadaShimatsukenForm.WindBlade => $"Мощная пробивающая стены волна меча ({DescriptionBlocks.Num(s.WindAgiMult, "0.##")} × ЛОВ): сдвигает врагов вдоль полёта (под D — веер из 3 волн).",
                    OkadaShimatsukenForm.ShadowAmbush => "Таргетный блинк мгновенно переносит Окаду за спину выбранного врага и наносит критический удар с оглушением.",
                    OkadaShimatsukenForm.CrossCleaver => "Прыжок по дуге через стены в выбранную область с тяжёлым круговым X-ударом (радиус 340) и отбрасыванием (под D — повторный X-удар клонов).",
                    OkadaShimatsukenForm.FlurryCounter => $"Мгновенный 360° Вихрь клинков на ходу: сильное очищение себя, щит LVL {Simulation.BoostDefenseLevel(u, System.Math.Clamp(s.EffectiveCombatLevel(u), 1, 3))}, 3 круговых чистых разреза с подтягиванием и финальный 360° взрыв.",
                    OkadaShimatsukenForm.DelayedCut => "Рассекающий порез накладывает «Кровавую зарубку» на 4 с; повторное нажатие R взрывает раны чистым уроном и оглушением.",
                    _ => "Украденный приём стиля Симацукэн.",
                };

                float mult = s.StolenForm switch
                {
                    OkadaShimatsukenForm.DashSlash => s.DashAgiMult,
                    OkadaShimatsukenForm.WindBlade => s.WindAgiMult,
                    OkadaShimatsukenForm.ShadowAmbush => s.AmbushAgiMult,
                    OkadaShimatsukenForm.CrossCleaver => s.CleaverAgiMult,
                    OkadaShimatsukenForm.FlurryCounter => s.FlurryHit1AgiMult + s.FlurryHit2AgiMult,
                    OkadaShimatsukenForm.DelayedCut => s.DelayedMarkAgiMult + s.DelayedBoomAgiMult,
                    _ => 0f,
                };

                if (parryMastered)
                    mult *= 1f + OkadaTalents.GeniusEyeParryDamageBonus;
                mult *= s.EffectiveStolenDamageMultiplier(u);

                var desc = DescriptionBlocks.Create()
                    .Summary(formSummary)
                    .Stat("Форма Симацукэна", $"{DescriptionBlocks.Val(formName)}" + (!string.IsNullOrEmpty(srcName) ? $" {DescriptionBlocks.Muted($"(украдено: «{srcName}»)")}" : ""))
                    .Stat("Урон", DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: pure))
                    .Stat("Дальность и таймер", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(s.EffectiveStolenRange(u), "0"))} · осталось {DescriptionBlocks.Sec(s.StolenRemaining, "0.#")}");

                if (pierces || heavy || parryMastered)
                {
                    var parts = new List<string>(3);
                    if (parryMastered) parts.Add($"превзойти оригинал (+{OkadaTalents.GeniusEyeParryDamageBonus * 100f:0}%, усиление D)");
                    if (pierces) parts.Add("проходит сквозь стены");
                    if (heavy) parts.Add("тяжёлый удар (доп. контроль)");
                    desc.Stat("Перенятые свойства", DescriptionBlocks.Ctrl(string.Join(" · ", parts)));
                }
                if (s.HasObservedReserve)
                {
                    string obsTitle = null;
                    if (s.TryResolveObservedReserveSource(world, out var obsOwner, out var obsAb))
                        obsTitle = For(obsAb, obsOwner, isOwnerViewer: false)?.Title;
                    string obsForm = FormatShimatsukenFormTitle(s.ObservedForm);
                    string obsLabel = !string.IsNullOrEmpty(obsTitle) ? $"{obsForm} («{obsTitle}»)" : obsForm;
                    desc.Stat("Запас (Взгляд гения)", $"{DescriptionBlocks.Val(obsLabel)} · LVL 1 · {DescriptionBlocks.Sec(s.ObservedRemaining, "0.#")}");
                }
                return desc.ToString();
            }

            var baseDesc = DescriptionBlocks.Create()
                .Summary("Недоступно без украденного приёма. Парируйте вражескую способность через «Отвод клинка» (D), чтобы мгновенно скопировать её в этот слот на 25 с и применить техникой меча Окады (перезарядка 1 с).")
                .Stat("Формы подражания", "Рывок · Лезвие ветра · Таргетный блинк за спину · Прыжок-крест по области · 360° Вихрь на ходу · Кровавая зарубка");

            if (OkadaTalents.HasGeniusEye(u))
                baseDesc.Talent("yellow", "Взгляд гения", $"Подсматривание в отдельный запас: если вражеский герой применяет способность в радиусе {OkadaTalents.GeniusEyeObserveRadius:0} (или {OkadaTalents.GeniusEyeDecoyObserveRadius:0} от клона W), форма копируется на 1-м уровне (перезарядка {DescriptionBlocks.Sec(OkadaTalents.GeniusEyeObserveCooldown, "0.#")}). При парировании D подсмотренный приём уходит в запас и сам возвращается в R сразу после расхода отпарированного. Украденное парированием D всегда усилено и бьёт на +{OkadaTalents.GeniusEyeParryDamageBonus * 100f:0}% сильнее.");
            if (OkadaTalents.HasSteelRhythm(u))
                baseDesc.Talent("red", "Колебание — поражение", $"Идеальное парирование (первые {DescriptionBlocks.Sec(OkadaTalents.SteelRhythmPerfectParryWindow, "0.##")} стойки D) повышает уровень украденного приёма на +1 LVL (до LVL 3). Против врага со сломанной Концентрацией в радиусе {OkadaTalents.SteelRhythmDeathblowDashRange:0} слот R превращается в «Смертельный удар».");

            return baseDesc.ToString();
        }

        static readonly AbilityVisual OkadaRVis = new AbilityVisual
        {
            Icon = "Hud/okada_r",
            Title = "Домен тишины",
            Describe = a => DescribeOkadaR(a, null),
            DescribeWithUnit = DescribeOkadaR,
        };

        static string DescribeOkadaR(Ability a, Unit u)
        {
            var r = a as OkadaR;
            float radius = r != null ? r.EffectiveDomainRadius(u) : OkadaKv(OkadaR.Name, "domain_radius", 380f);
            float dur = r?.DomainDuration ?? OkadaKv(OkadaR.Name, "domain_duration", 1.80f);
            float hitMult = r != null ? r.EffectiveStrikeAgiMult(u) : OkadaKv(OkadaR.Name, "strike_agi_mult", 0.30f);
            float lastMult = r != null ? r.EffectiveLastAgiMult(u) : OkadaKv(OkadaR.Name, "last_strike_agi_mult", 2.12f);
            float stun = r?.FinisherStun ?? OkadaKv(OkadaR.Name, "finisher_stun", 0.65f);
            float dr = r != null ? r.EffectiveDamageReduction(u) : OkadaKv(OkadaR.Name, "dmg_reduct", 35f);

            float strikeInt = r?.StrikeInterval ?? OkadaKv(OkadaR.Name, "strike_interval", 0.22f);
            float msStrikeInt = r?.ManslayerStrikeInterval ?? OkadaKv(OkadaR.Name, "manslayer_strike_interval", 0.15f);

            var desc = DescriptionBlocks.Create()
                .Summary("Окада очерчивает вокруг себя Домен тишины и уходит в невидимость, оставляя в зоне серию пространственных разрезов. Если он не покинул радиус и не был оглушён, в финале он выныривает за спиной ближайшего врага с сокрушительным взрывом швов и сильным очищением.")
                .Stat("Разрезы домена", $"{DescriptionBlocks.Damage(OkadaAgiDmg(u, hitMult), $"{DescriptionBlocks.Num(hitMult, "0.##")} × ЛОВ", isPure: true)} каждые {DescriptionBlocks.Sec(strikeInt, "0.##")} ({DescriptionBlocks.Sec(msStrikeInt, "0.##")} под D)")
                .Stat("Выныривание-финал", $"{DescriptionBlocks.Damage(OkadaAgiDmg(u, lastMult), $"{DescriptionBlocks.Num(lastMult, "0.##")} × ЛОВ", isPure: true)} · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(stun, "0.##")}")} · сильное очищение себя")
                .Stat("Зона и защита", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0"))} · длительность {DescriptionBlocks.Sec(dur, "0.#")} · {DescriptionBlocks.Guard($"невидимость, +70 МС и −{DescriptionBlocks.Num(dr, "0")}% урона")}")
                .Note("Оглушение Окады, выход за границу круга или применение комбо (G) немедленно прекращают домен без финального выныривания.");

            if (OkadaTalents.HasSkyOnThatDay(u))
                desc.Talent("yellow", "Небо того дня", $"Спустя {DescriptionBlocks.Sec(OkadaTalents.SkyDomainEarlyRecastMinElapsed, "0.##")} повторное нажатие T досрочно выводит Окаду за спиной ближайшего к курсору врага ({OkadaTalents.SkyDomainMinFinisherScale * 100f:0}–100% урона финала). Враг с ≥ {OkadaTalents.SkyBloodThreadMinHits} разрезами домена ещё {DescriptionBlocks.Sec(OkadaTalents.SkyBloodThreadGraceDuration, "0.#")} досягаем на +{OkadaTalents.SkyBloodThreadExtraRange:0} за границей круга.");
            if (OkadaTalents.HasPhantomIaido(u))
                desc.Talent("red", "Театр теней Тосы", "Иайдо-клоны внутри домена не исчезают до его окончания и синхронно выныривают с финальным разрезом; в точке выхода остаётся свежий клон.");

            return desc.ToString();
        }

        static readonly AbilityVisual OkadaComboVis = new AbilityVisual
        {
            Icon = "Hud/okada_g",
            Title = "Симацукэн: Приговор Хитокири",
            Describe = a => DescribeOkadaCombo(a, null),
            DescribeWithUnit = DescribeOkadaCombo,
        };

        static string DescribeOkadaCombo(Ability a, Unit u)
        {
            var g = a as OkadaCombo;
            float dashRange = g?.DashRange ?? OkadaKv(OkadaCombo.Name, "dash_range", 750f);
            float minDelay = g?.FlashMinDelay ?? OkadaKv(OkadaCombo.Name, "flash_min_delay", 2.20f);
            float maxDelay = g?.FlashMaxDelay ?? OkadaKv(OkadaCombo.Name, "flash_max_delay", 4.20f);
            float reactWin = g?.ReactionWindow ?? OkadaKv(OkadaCombo.Name, "reaction_window", 0.65f);
            float dr = g?.DamageReductionPercent ?? OkadaKv(OkadaCombo.Name, "dmg_reduct", 50f);
            float slashMult = g?.SlashAgiMult ?? OkadaKv(OkadaCombo.Name, "slash_agi_mult", 2.20f);
            float lastMult = g?.LastTotalAgiMult ?? OkadaKv(OkadaCombo.Name, "last_total_agi_mult", 7.20f);
            float totalMult = 4f * slashMult + lastMult;
            float falseStartBonus = g?.FalseStartBonusPercent ?? OkadaKv(OkadaCombo.Name, "false_start_bonus_pct", 15f);
            float falseStartMult = totalMult * (1f + falseStartBonus * 0.01f);
            float clashPct = g?.ClashDamagePercent ?? OkadaKv(OkadaCombo.Name, "clash_damage_pct", 65f);
            float deflectPct = g?.DeflectDamagePercent ?? OkadaKv(OkadaCombo.Name, "deflect_damage_pct", 50f);
            int maxBluffs = g?.MaxBluffs ?? (int)OkadaKv(OkadaCombo.Name, "max_bluffs", 3f);

            return DescriptionBlocks.Create()
                .Summary("Стремительным рывком Окада захватывает вражеского героя в смертельное противостояние на реакцию и нервы: приседает напротив цели, провоцирует её ложными выпадами и с алой вспышкой резко вскакивает в сокрушительную серию «Симацукэна».")
                .Stat("Захват рывком", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(dashRange, "0"))} (прерывает вражеское комбо) · на время дуэли оба получают {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(dr, "0")}% урона со стороны")}")
                .Stat("Противостояние и блеф", $"вспышка через {DescriptionBlocks.Sec(minDelay, "0.##")}–{DescriptionBlocks.Sec(maxDelay, "0.##")} · до {DescriptionBlocks.Val(maxBluffs.ToString())} белых блефов (ПКМ / W / E) · цель отбивает только [Пробелом], окно реакции {DescriptionBlocks.Sec(reactWin, "0.##")} (неверная клавиша на вспышке = мгновенный паниш; повторная ошибка Окады = отбив)")
                .Stat("Победа Окады / Фальстарт", $"{DescriptionBlocks.Damage(OkadaAgiDmg(u, totalMult), $"{DescriptionBlocks.Num(totalMult, "0.##")} × ЛОВ", isPure: true)} (или {DescriptionBlocks.Damage(OkadaAgiDmg(u, falseStartMult), $"{DescriptionBlocks.Num(falseStartMult, "0.##")} × ЛОВ (+{falseStartBonus:0}%)", isPure: true)} при фальстарте врага) · неразвеиваемое оглушение и активация «Убийцы людей»")
                .Stat("Клэш / Отбив врага", $"равная реакция — {DescriptionBlocks.Val($"{clashPct:0}%")} урона и короткое оглушение 0,5 с · если враг переиграл по реакции — скользящий разрез за {DescriptionBlocks.Val($"{deflectPct:0}%")} урона без оглушения, но Окада автоматически крадёт один из приёмов цели в R")
                .Note("Требует личную реликвию · 1 раз за раунд.")
                .ToString();
        }
    }
}
