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
            if (shim == null || (!shim.HasStolenMove && !shim.CanDetonateDelayedCut))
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
            float mult = q != null ? q.EffectiveAgiMultiplier(u) : OkadaKv(OkadaQ.Name, "agi_mult", 2.60f);
            float width = q?.StrikeWidth ?? OkadaKv(OkadaQ.Name, "strike_width", 190f);
            float clonePct = OkadaTalents.HasSwordGenius(u) ? OkadaTalents.SwordGeniusQECloneDamagePct
                : (q?.ClonesDamagePercent ?? OkadaKv(OkadaQ.Name, "clones_damage_pct", 30f));
            float saDur = q?.SaDebuffDuration ?? OkadaKv(OkadaQ.Name, "sa_debuff_duration", 0.65f);

            var desc = DescriptionBlocks.Create()
                .Summary("Нетаргетный рывок: Окада мгновенно переносится за указанную точку и проносится сквозь неё обратно к точке старта. Задев врага, глубоко прорезает его насквозь (360 ед.) и останавливается спереди цели.")
                .Stat("Урон пронзания", DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Дальность и ширина", $"точка до {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(width, "0"))}")
                .Stat("Убийца людей (D)", $"2 фланговых клона пронзают точку одновременно за {DescriptionBlocks.Val($"{DescriptionBlocks.Num(clonePct, "0")}%")} урона каждый");

            if (OkadaTalents.HasMoneyMakerDream(u))
                desc.Talent("yellow", "Мечта наёмника", $"Попадание накладывает обездвиживание на {DescriptionBlocks.Sec(saDur, "0.##")}.");
            if (OkadaTalents.HasSwordGenius(u))
                desc.Talent("red", "Бесконечный гений меча", "Клоны появляются даже без D; с активным «Убийцей людей» получают +15% урона и +1 LVL.");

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
            float rad = w != null ? w.EffectiveSlashRadius(u) : OkadaKv(OkadaW.Name, "radius", 340f);
            float mult = w != null ? w.EffectiveAgiMultiplier(u) : OkadaKv(OkadaW.Name, "agi_mult", 2.60f);
            float cloneMult = w?.CloneAgiMultiplier ?? OkadaKv(OkadaW.Name, "clone_agi_mult", 2.00f);
            float maxChargePct = w?.MaxChargeBonusPercent ?? OkadaKv(OkadaW.Name, "max_charge_bonus_pct", 75f);
            float maxCloneMult = cloneMult * (1f + maxChargePct / 100f);
            float dur = w?.CloneDuration ?? OkadaKv(OkadaW.Name, "clone_duration", 2.6f);
            float rootDur = w?.CloneRootDuration ?? OkadaKv(OkadaW.Name, "clone_root_duration", 0.65f);

            var desc = DescriptionBlocks.Create()
                .Summary("Окада рубит широким веерным полумесяцем в сторону курсора и отскакивает назад, оставляя на месте старта клона-приманку в стойке иайдо (визуально 1-в-1 с E).")
                .Stat("Веерный разрез", $"{DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false)} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(rad, "0"))} · отскок {DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0"))}")
                .Stat("Клон-приманка и заряд", $"стоит {DescriptionBlocks.Sec(dur, "0.#")}, накапливая заряд урона до +{maxChargePct:0}% ({DescriptionBlocks.Damage(OkadaAgiDmg(u, cloneMult), $"{DescriptionBlocks.Num(cloneMult, "0.##")} × ЛОВ", isPure: false)} → {DescriptionBlocks.Damage(OkadaAgiDmg(u, maxCloneMult), $"{DescriptionBlocks.Num(maxCloneMult, "0.##")} × ЛОВ", isPure: false)}) и {DescriptionBlocks.Ctrl($"рут {DescriptionBlocks.Sec(rootDur, "0.##")}")} при приближении врага")
                .Stat("Повторное W", "Окада мгновенно меняется местами с клоном и бьёт заряженным контр-разрезом в сторону курсора")
                .Stat("Убийца людей (D)", "Отскок быстрее и проходит сквозь преграды");

            if (OkadaTalents.HasSwordGenius(u))
                desc.Talent("red", "Бесконечный гений меча", $"Попадание по герою под «Убийцей людей» сокращает КД Q, E и F на {DescriptionBlocks.Sec(OkadaTalents.SwordGeniusWRefundSeconds, "0.#")}.");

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
            float mult = e != null ? e.EffectiveAgiMultiplier(u) : OkadaKv(OkadaE.Name, "agi_mult", 3.20f);
            float maxChargePct = e?.MaxChargeBonusPercent ?? OkadaKv(OkadaE.Name, "max_charge_bonus_pct", 75f);
            float maxMult = mult * (1f + maxChargePct / 100f);
            float rootDur = e?.RootDuration ?? OkadaKv(OkadaE.Name, "root_duration", 0.70f);
            float stunDur = e != null ? e.EffectiveCounterStun(u) : OkadaKv(OkadaE.Name, "trap_stun_duration", 0.55f);
            float reduct = e?.DamageReductionPercent ?? OkadaKv(OkadaE.Name, "dmg_reduct", 35f);

            var desc = DescriptionBlocks.Create()
                .Summary("Окада садится в иайдо-стойку (визуально неотличимую от клона-приманки W), накапливая концентрацию: чем дольше держится стойка, тем сильнее урон выпада.")
                .Stat("Стойка и заряд", $"{DescriptionBlocks.Guard($"−{reduct:0}% урона")} до {DescriptionBlocks.Sec(dur, "0.#")} · урон растёт от {DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false)} до {DescriptionBlocks.Damage(OkadaAgiDmg(u, maxMult), $"{DescriptionBlocks.Num(maxMult, "0.##")} × ЛОВ (+{maxChargePct:0}%)", isPure: false)}")
                .Stat("Авто-перехват", $"если враг входит в радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(rad, "0"))}, Окада сам пронзает его на {DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0"))} с {DescriptionBlocks.Ctrl($"оглушением {DescriptionBlocks.Sec(stunDur, "0.##")}")}")
                .Stat("Повторное E", $"мгновенный выпад к курсору с {DescriptionBlocks.Ctrl($"рутом {DescriptionBlocks.Sec(rootDur, "0.##")}")} · отмена движением или другим скилом возвращает 50% КД")
                .Stat("Убийца людей (D)", "Дальность выпада увеличена, полоса разреза шире, +15% урона");

            if (OkadaTalents.HasSwordGenius(u) || OkadaTalents.HasHitokiriOfTosa(u))
                desc.Talent("red", OkadaTalents.HasSwordGenius(u) ? "Бесконечный гений меча" : "Хитокири Тосы", "Под действием «Убийцы людей» иайдо-выпад получает +1 LVL.");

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
            float pasDur = d != null ? d.EffectivePassiveDuration(u) : OkadaKv(OkadaD.Name, "passive_duration", 7.0f);
            float pasRad = d != null ? d.EffectivePassiveRadius(u) : OkadaKv(OkadaD.Name, "passive_radius", 350f);
            float parryDur = d != null ? d.EffectiveParryDuration(u) : OkadaKv(OkadaD.Name, "parry_duration", 0.60f);
            int parryLvl = d != null ? d.EffectiveParryLevel(u) : (int)OkadaKv(OkadaD.Name, "parry_level", 2f);

            var desc = DescriptionBlocks.Create()
                .Summary("Пассивно: при убийстве вражеского героя или его гибели рядом Окада входит в состояние «Убийцы людей».")
                .Summary("Активно: мгновенно входит в «Убийцу людей» и открывает круговую стойку парирования, отражающую вражеские удары и ворующую их приём в «Симацукэн» (R).")
                .Stat("Парирование", $"{DescriptionBlocks.Guard($"LVL {parryLvl} на {DescriptionBlocks.Sec(parryDur, "0.##")}")} · Окада фиксируется в стойке; прерывает рывки, отражает снаряды обратно, сбивает таргетные касты и сбивает ближние серии/каналы коротким стаггером ({DescriptionBlocks.Sec(OkadaD.ParryStaggerDuration, "0.##")}). Успешный отвод крадёт приём в R, сбрасывает КД R, ставит КД D на 3 с (вместо 10 с) и продлевает «Убийцу людей»")
                .Stat("Активная длительность", DescriptionBlocks.Val(DescriptionBlocks.Sec(actDur, "0.#")))
                .Stat("Пассивная длительность", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(pasDur, "0.#"))} {DescriptionBlocks.Muted($"(радиус {DescriptionBlocks.Num(pasRad, "0")})")}");

            if (OkadaTalents.HasSkyOnThatDay(u))
                desc.Talent("yellow", "Небо того дня", "Пассивное срабатывание обновляет перезарядку D, Q и W, восстанавливает 25% здоровья и раскрывает врагов в радиусе 2000 на 5 с.");
            if (OkadaTalents.HasMoneyMakerDream(u))
                desc.Talent("yellow", "Мечта наёмника", "+50% бонусного золота за убийства и помощь · перезарядка всех предметов снижена на 25%.");
            if (OkadaTalents.HasHitokiriOfTosa(u))
                desc.Talent("red", "Хитокири Тосы", $"Состояние неразвеиваемо, даёт +20 Ловкости и +80 скорости, а окно парирования продлено на +{DescriptionBlocks.Sec(OkadaTalents.HitokiriParryDurationBonus, "0.##")}.");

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
            float rad = f != null ? f.EffectiveRadius(u) : OkadaKv(OkadaF.Name, "radius", 320f);
            float mult = f != null ? f.EffectiveAgiMultiplier(u) : OkadaKv(OkadaF.Name, "agi_mult", 3.80f);
            float delay = f?.ClonesDelay ?? OkadaKv(OkadaF.Name, "clones_delay", 0.36f);
            float stun = f != null ? f.EffectiveStunDuration(u) : OkadaKv(OkadaF.Name, "stun_duration", 0.50f);

            var desc = DescriptionBlocks.Create()
                .Summary("Ловушка по области: вокруг выбранной точки появляются 2 фантома Окады, натягивают нити-разломы и синхронно проносятся сквозь центр.")
                .Stat("Урон схлопывания", DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false))
                .Stat("Область и задержка", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(rad, "0"))} · замах {DescriptionBlocks.Sec(delay, "0.##")}")
                .Stat("Контроль", $"{DescriptionBlocks.Ctrl($"Стягивание к центру + оглушение {DescriptionBlocks.Sec(stun, "0.##")}")}")
                .Stat("Убийца людей (D)", "Появляются 3 фантома треугольником, увеличивая урон схлопывания");

            if (OkadaTalents.HasContractor(u))
                desc.Talent("yellow", "Контрактор", $"Применение даёт Окаде «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.ContractorFMarkManslayerDuration, "0.#")}.");
            if (OkadaTalents.HasSwordGenius(u))
                desc.Talent("red", "Бесконечный гений меча", "3 фантома появляются и без D; под «Убийцей людей» получают ещё +15% урона и +1 LVL.");

            return desc.ToString();
        }

        static readonly AbilityVisual OkadaShimatsukenVis = new AbilityVisual
        {
            Icon = "Hud/okada_r",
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
                string formName = FormatShimatsukenFormTitle(s.StolenForm);

                string formSummary = s.StolenForm switch
                {
                    OkadaShimatsukenForm.DashSlash => "Стремительный рывок с перенятой скоростью и дальностью, рассекающий врагов вдоль пути (под D клон повторяет разрез).",
                    OkadaShimatsukenForm.WindBlade => "Мощная пробивающая стены волна меча (3,85 × ЛОВ): сдвигает врагов вдоль полёта (под D — веер из 3 волн).",
                    OkadaShimatsukenForm.ShadowAmbush => "Таргетный блинк мгновенно переносит Окаду за спину выбранного врага и наносит критический удар с оглушением.",
                    OkadaShimatsukenForm.CrossCleaver => "Прыжок по дуге через стены в выбранную область с тяжёлым круговым X-ударом (радиус 340) и отбрасыванием (под D — повторный X-удар клонов).",
                    OkadaShimatsukenForm.FlurryCounter => "Мгновенный 360° Вихрь клинков на ходу: сильное очищение себя, щит LVL 2, 3 круговых чистых разреза с подтягиванием и финальный 360° взрыв.",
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
                if (OkadaTalents.HasSwordGenius(u))
                    mult *= 1f + OkadaTalents.SwordGeniusShimatsukenBonusFraction;

                var desc = DescriptionBlocks.Create()
                    .Summary(formSummary)
                    .Stat("Форма Симацукэна", $"{DescriptionBlocks.Val(formName)}" + (!string.IsNullOrEmpty(srcName) ? $" {DescriptionBlocks.Muted($"(украдено: «{srcName}»)")}" : ""))
                    .Stat("Урон", DescriptionBlocks.Damage(OkadaAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: pure))
                    .Stat("Дальность и таймер", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(s.StolenRange, "0"))} · осталось {DescriptionBlocks.Sec(s.StolenRemaining, "0.#")}");

                if (pierces || heavy)
                {
                    string traits = (pierces ? "проходит сквозь стены" : "")
                        + (pierces && heavy ? " · " : "")
                        + (heavy ? "тяжёлый удар (доп. контроль)" : "");
                    desc.Stat("Перенятые свойства", DescriptionBlocks.Ctrl(traits));
                }
                return desc.ToString();
            }

            var baseDesc = DescriptionBlocks.Create()
                .Summary("Недоступно без украденного приёма. Парируйте вражескую способность через «Отвод клинка» (D), чтобы мгновенно скопировать её в этот слот на 25 с и применить техникой меча Окады (перезарядка 1 с).")
                .Stat("Формы подражания", "Рывок · Лезвие ветра · Таргетный блинк за спину · Прыжок-крест по области · 360° Вихрь на ходу · Кровавая зарубка");

            if (OkadaTalents.HasSwordGenius(u))
                baseDesc.Talent("red", "Бесконечный гений меча", "Украденные приёмы R наносят +20% урона и всегда получают усиление клонами.");
            if (OkadaTalents.HasHitokiriOfTosa(u))
                baseDesc.Talent("red", "Хитокири Тосы", "Украденный приём R получает +1 LVL (до LVL 3).");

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
            float radius = r != null ? r.EffectiveDomainRadius(u) : OkadaKv(OkadaR.Name, "domain_radius", 550f);
            float dur = r?.DomainDuration ?? OkadaKv(OkadaR.Name, "domain_duration", 1.80f);
            float hitMult = r != null ? r.EffectiveStrikeAgiMult(u) : OkadaKv(OkadaR.Name, "strike_agi_mult", 0.55f);
            float lastMult = r != null ? r.EffectiveLastAgiMult(u) : OkadaKv(OkadaR.Name, "last_strike_agi_mult", 3.60f);
            float stun = r?.FinisherStun ?? OkadaKv(OkadaR.Name, "finisher_stun", 0.65f);
            float dr = r != null ? r.EffectiveDamageReduction(u) : OkadaKv(OkadaR.Name, "dmg_reduct", 45f);

            var desc = DescriptionBlocks.Create()
                .Summary("Окада очерчивает вокруг себя Домен тишины и уходит в невидимость, оставляя в зоне серию пространственных разрезов. Если он не покинул радиус и не был оглушён, в финале он выныривает за спиной ближайшего врага с сокрушительным взрывом швов и сильным очищением.")
                .Stat("Разрезы домена", $"{DescriptionBlocks.Damage(OkadaAgiDmg(u, hitMult), $"{DescriptionBlocks.Num(hitMult, "0.##")} × ЛОВ", isPure: true)} каждые 0,24 с (0,16 с под D)")
                .Stat("Выныривание-финал", $"{DescriptionBlocks.Damage(OkadaAgiDmg(u, lastMult), $"{DescriptionBlocks.Num(lastMult, "0.##")} × ЛОВ", isPure: true)} · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(stun, "0.##")}")} · сильное очищение себя")
                .Stat("Зона и защита", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0"))} · длительность {DescriptionBlocks.Sec(dur, "0.#")} · {DescriptionBlocks.Guard($"невидимость, +70 МС и −{DescriptionBlocks.Num(dr, "0")}% урона")}")
                .Note("Оглушение Окады или выход за границу круга немедленно прекращают домен без финального выныривания.");

            if (OkadaTalents.HasHitokiriOfTosa(u))
                desc.Talent("red", "Хитокири Тосы", "Повторное нажатие T внутри домена позволяет досрочно вынырнуть и подорвать швы; под D получает +1 LVL.");

            return desc.ToString();
        }

        static readonly AbilityVisual OkadaComboVis = new AbilityVisual
        {
            Icon = "Hud/okada_g",
            Title = "Симацукэн: Затишье",
            Describe = a => DescribeOkadaCombo(a, null),
            DescribeWithUnit = DescribeOkadaCombo,
        };

        static string DescribeOkadaCombo(Ability a, Unit u)
        {
            var g = a as OkadaCombo;
            float maxDur = g?.MaxInvisDuration ?? OkadaKv(OkadaCombo.Name, "max_invis_duration", 10f);
            float delay = g?.ActivationDelay ?? OkadaKv(OkadaCombo.Name, "invis_activation_delay", 3f);
            float rad = g?.ActivationRadius ?? OkadaKv(OkadaCombo.Name, "invis_activation_radius", 550f);
            float dr = g?.DamageReductionPercent ?? OkadaKv(OkadaCombo.Name, "dmg_reduct", 50f);
            float slashMult = g?.SlashAgiMult ?? OkadaKv(OkadaCombo.Name, "slash_agi_mult", 2.20f);
            float lastMult = g?.LastTotalAgiMult ?? OkadaKv(OkadaCombo.Name, "last_total_agi_mult", 7.20f);
            float totalMult = 4f * slashMult + lastMult;
            float stun = g?.HoldStunDuration ?? OkadaKv(OkadaCombo.Name, "hold_stun_duration", 1.30f);

            return DescriptionBlocks.Create()
                .Summary("Затаившись в истинной невидимости, Окада выжидает добычу и мгновенно разрубает первого приблизившегося вражеского героя неудержимой серией чистых ударов.")
                .Stat("Затаивание", $"{DescriptionBlocks.Sec(delay, "0.#")} истинной невидимости (не раскрывается обзором) · затем охота до {DescriptionBlocks.Sec(maxDur, "0.#")} в обычной невидимости · {DescriptionBlocks.Guard($"−{DescriptionBlocks.Num(dr, "0")}% урона")}")
                .Stat("Срабатывание", $"ближайший вражеский герой в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(rad, "0"))} (прерывает вражеское комбо)")
                .Stat("Серия ударов", $"4 × {DescriptionBlocks.Damage(OkadaAgiDmg(u, slashMult), $"{DescriptionBlocks.Num(slashMult, "0.##")} × ЛОВ", isPure: true)} + финал {DescriptionBlocks.Damage(OkadaAgiDmg(u, lastMult), $"{DescriptionBlocks.Num(lastMult, "0.##")} × ЛОВ", isPure: true)}")
                .Stat("Суммарный урон", DescriptionBlocks.Damage(OkadaAgiDmg(u, totalMult), $"{DescriptionBlocks.Num(totalMult, "0.##")} × ЛОВ", isPure: true))
                .Stat("Фиксация", $"{DescriptionBlocks.Ctrl($"Неразвеиваемое оглушение {DescriptionBlocks.Sec(stun, "0.#")}")}")
                .Note("Требует личную реликвию · 1 раз за раунд. Любая атака, применение предмета или способности (кроме D) в фазе охоты отменяет засаду.")
                .ToString();
        }
    }
}
