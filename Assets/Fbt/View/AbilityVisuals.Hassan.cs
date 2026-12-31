using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class AbilityVisual
    {
        internal static Texture2D HassanDIcon => HassanDVis.IconTexture;
        internal static Texture2D HassanQIcon => HassanQVis.IconTexture;
        internal static Texture2D HassanWIcon => HassanWVis.IconTexture;
        internal static Texture2D HassanEIcon => HassanEVis.IconTexture;
        internal static Texture2D HassanFIcon => HassanFVis.IconTexture;
        internal static Texture2D HassanTIcon => HassanTVis.IconTexture;
        internal static Texture2D HassanRIcon => HassanRVis.IconTexture;
        internal static Texture2D HassanGIcon => HassanComboVis.IconTexture;

        static float HassanAgiDmg(Unit u, float mult) => u != null ? u.Agility * mult : 0f;

        static float HassanKv(string abilityKey, string field, float fallback)
        {
            if (!HeroData.HasAbility(abilityKey)) return fallback;
            return Kv1.Float(HeroData.Ability(abilityKey), "AbilityValues." + field, fallback);
        }

        internal static AbilityVisual ResolveHassanAbility(Ability ability) => ability switch
        {
            Core.HassanD _ => HassanDVis,
            Core.HassanDRecast _ => HassanDRecastVis,
            Core.HassanQ _ => HassanQVis,
            Core.HassanW _ => HassanWVis,
            Core.HassanWRecast _ => HassanWRecastVis,
            Core.HassanE _ => HassanEVis,
            Core.HassanERecast _ => HassanERecastVis,
            Core.HassanF _ => HassanFVis,
            Core.HassanT _ => HassanTVis,
            Core.HassanR _ => HassanRVis,
            Core.HassanRRecast _ => HassanRRecastVis,
            Core.HassanCombo _ => HassanComboVis,
            _ => null,
        };

        static readonly AbilityVisual HassanDVis = new AbilityVisual
        {
            Icon = "Hud/hassan_d",
            Title = "Сокрытие присутствия · Плащ пустыни",
            Describe = a => DescribeHassanD(a, null),
            DescribeWithUnit = DescribeHassanD,
        };

        static readonly AbilityVisual HassanDRecastVis = new AbilityVisual
        {
            Icon = "Hud/hassan_d",
            Title = "Сокрытие в плаще",
            Describe = a => DescribeHassanDRecast(a, null),
            DescribeWithUnit = DescribeHassanDRecast,
        };

        static string DescribeHassanD(Ability a, Unit u)
        {
            var d = a as HassanD;
            float standDelay = d != null
                ? d.EffectiveStandStealthDelay(u)
                : (HassanKv("hassan_d_passive", "stand_stealth_delay", 1.5f)
                    - (HassanTalents.Has(u, HassanTalents.DesertVeil) ? HassanTalents.DesertVeilDelayReduction : 0f));
            float linger = d != null
                ? d.EffectiveStealthLingerDuration(u)
                : (HassanKv("hassan_d_passive", "stealth_linger_duration", 2.0f)
                    + (HassanTalents.Has(u, HassanTalents.DesertVeil) ? HassanTalents.DesertVeilLingerBonus : 0f));
            float castCost = d?.StealthCastCost ?? HassanKv("hassan_d_passive", "stealth_cast_cost", 0.5f);
            float disruptDmg = d?.StealthDisruptDamage ?? HassanKv("hassan_d_passive", "stealth_disrupt_damage", 50f);
            float disruptDur = d?.StealthDisruptDuration ?? HassanKv("hassan_d_passive", "stealth_disrupt_duration", 3.0f);
            float dashDist = d?.DashDistance ?? HassanKv("hassan_d_passive", "dash_distance", 320f);
            float invulnDur = d?.InvulnerabilityDuration ?? HassanKv("hassan_d_passive", "invulnerability_duration", 1.0f);
            float cloakDur = d?.CloakDuration ?? HassanKv("hassan_d_passive", "cloak_duration", 6.0f);
            float recastWin = d != null
                ? d.EffectiveRecastWindow(u)
                : (HassanKv("hassan_d_passive", "recast_window", 1.0f)
                    + (HassanTalents.Has(u, HassanTalents.PhantomCloak) ? HassanTalents.PhantomCloakRecastWindowBonus : 0f));
            float empowerRad = d?.CloakEmpowerRadius ?? HassanKv("hassan_d_passive", "cloak_empower_radius", 180f);
            float empowerW = d?.CloakEmpowerWRangeBonus ?? HassanKv("hassan_d_passive", "cloak_empower_w_range_bonus", 500f);
            float cloneHp = d != null
                ? d.EffectiveCloneHealth(u)
                : (HassanTalents.Has(u, HassanTalents.PhantomCloak) ? HassanTalents.PhantomCloakCloneHealth : HassanKv("hassan_d_passive", "clone_health", 300f));
            bool keepsMr = HassanTalents.Has(u, HassanTalents.PhantomCloak);
            float wallRad = d?.WallSearchRadius ?? HassanKv("hassan_d_passive", "wall_search_radius", 160f);
            float msPct = d?.StealthMoveSpeedPct ?? HassanKv("hassan_d_passive", "stealth_ms_pct", 15f);
            float shadowPoisonPct = d?.ShadowBonusPoisonPct ?? HassanKv("hassan_d_passive", "shadow_bonus_poison_pct", 30f);
            float decayDelay = (d?.PoisonDecayDelay ?? HassanKv("hassan_d_passive", "poison_decay_delay", 4.5f))
                + (HassanTalents.Has(u, HassanTalents.VirulentBlade) ? HassanTalents.VirulentBladeDecayDelayBonus : 0f);
            float decayPerSec = d?.PoisonDecayPerSec ?? HassanKv("hassan_d_passive", "poison_decay_per_sec", 110f);
            float tickDps = (d?.PoisonTickDps ?? HassanKv("hassan_d_passive", "poison_tick_dps", 5f))
                * (HassanTalents.Has(u, HassanTalents.ShitCoatedKnives) ? HassanTalents.ShitKnivesTickDpsMult : 1f);
            float senseRad = (d?.HeartbeatSenseRadius ?? HassanKv("hassan_d_passive", "heartbeat_sense_radius", 1600f))
                + (HassanTalents.Has(u, HassanTalents.ArteryPulse) ? HassanTalents.ArteryPulseSenseRadiusBonus : 0f);
            var hq = HassanQ.Of(u);
            int fanCount = hq?.FanDirkCount ?? Mathf.RoundToInt(HassanKv("hassan_q", "fan_dirk_count", 12f));
            int fanCap = hq?.FanMaxHitsPerTarget ?? Mathf.RoundToInt(HassanKv("hassan_q", "fan_max_hits_per_target", 3f));
            float baseRecastWin = d?.RecastWindow ?? HassanKv("hassan_d_passive", "recast_window", 1.0f);

            var desc = DescriptionBlocks.Create()
                .Summary($"Пассивно: простояв у капитальной стены или здания (не пропов) {DescriptionBlocks.Sec(standDelay, "0.##")}, Хассан уходит в оптический камуфляж с запасом в {DescriptionBlocks.Sec(linger, "0.##")}: силуэт сливается с окружением, а полоска здоровья скрыта от врагов. Пока Хассан ходит вдоль домов и стен, камуфляж не спадает и запас восстанавливается (1:1); запас убывает только вдали от стен, а применение способности снимает {DescriptionBlocks.Sec(castCost, "0.##")}. Получение более {DescriptionBlocks.Num(disruptDmg, "0")} прямого урона (не периодического) сбивает камуфляж на {DescriptionBlocks.Sec(disruptDur, "0.#")}.")
                .Summary(keepsMr
                    ? $"Активно: сбрасывает плащ на землю, совершает рывок на {DescriptionBlocks.Num(dashDist, "0")} и получает неуязвимость на {DescriptionBlocks.Sec(invulnDur, "0.#")}, мгновенно уходя в оптический камуфляж на {DescriptionBlocks.Sec(cloakDur, "0.#")} без потери сопротивления магии. По истечении {DescriptionBlocks.Sec(cloakDur, "0.#")} плащ возвращается автоматически."
                    : $"Активно: сбрасывает плащ на землю, совершает рывок на {DescriptionBlocks.Num(dashDist, "0")} и получает неуязвимость на {DescriptionBlocks.Sec(invulnDur, "0.#")}, мгновенно уходя в оптический камуфляж на {DescriptionBlocks.Sec(cloakDur, "0.#")}. Пока Хассан без плаща, его сопротивление магии равно 0; по истечении {DescriptionBlocks.Sec(cloakDur, "0.#")} плащ возвращается автоматически.")
                .Stat("Бонусы тени", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(msPct, "0")}%")} к скорости · радиус стены ({DescriptionBlocks.Num(wallRad, "0")}) · {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(shadowPoisonPct, "0")}%")} яда из тени")
                .Stat("Стаки яда", $"по {DescriptionBlocks.Damage(tickDps, null, isPure: false)} в секунду за стак (не убивает, не снимается развеиванием, смывается лечением 1:1) · спад через {DescriptionBlocks.Sec(decayDelay, "0.#")} по {DescriptionBlocks.Val(DescriptionBlocks.Num(decayPerSec, "0"))} в секунду · слух R в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(senseRad, "0"))}")
                .RecastPoints("ПОВТОРНОЕ ПРИМЕНЕНИЕ · СОКРЫТИЕ В ПЛАЩЕ", "Hud/hassan_d",
                    $"В течение {DescriptionBlocks.Sec(recastWin, "0.#")}: Хассан уходит в истинную невидимость и прячется внутри лежащего плаща, а из прежней точки продолжает бежать его клон в оптическом камуфляже ({DescriptionBlocks.Num(cloneHp, "0")} здоровья).",
                    $"В плаще (или вернувшись в радиус {DescriptionBlocks.Num(empowerRad, "0")} от плаща спустя {DescriptionBlocks.Sec(baseRecastWin, "0.#")} вне стойки E): Q выпускает круговой веер из {fanCount} кинжалов (до {fanCap} попаданий по одной цели), а дальность W увеличивается на +{DescriptionBlocks.Num(empowerW, "0")}.",
                    "Применение W прямо в лежащий на земле плащ переносит Хассана в него, бесплатно выпускает веер кинжалов Q (не тратя заряд Q) и сразу возвращает плащ.",
                    "Применение Q/W или начало движения из плаща выводит из истинной невидимости и сразу возвращает плащ.");

            if (HassanTalents.Has(u, HassanTalents.ShitCoatedKnives))
                desc.Talent("red", "Я ОБМАЗАЛ НОЖИ ГОВНОМ", $"Каждый стак яда замедляет скорость передвижения на {HassanTalents.ShitKnivesSlowPerStackPct:0.#}% (до −{HassanTalents.ShitKnivesMaxSlowPct:0.#}% на {HassanTalents.ShitKnivesMaxSlowStacks} стаках), лечение смывает яд вдвое хуже, а периодический урон стаков увеличен в {HassanTalents.ShitKnivesTickDpsMult:0.#} раза.");
            if (HassanTalents.Has(u, HassanTalents.PhantomCloak))
                desc.Talent("yellow", "Плащ-обманка", $"Сохраняет сопротивление магии без плаща, продлевает окно ухода в плащ до {DescriptionBlocks.Sec(recastWin, "0.#")}, а уничтоженный врагами клон взрывается облаком отравленных игл в радиусе {HassanTalents.PhantomCloakBurstRadius:0}.");

            return desc.ToString();
        }

        static string DescribeHassanDRecast(Ability a, Unit u)
        {
            var d = HassanD.Of(u);
            float cloneHp = d != null ? d.EffectiveCloneHealth(u) : HassanKv("hassan_d_passive", "clone_health", 300f);
            float empowerW = d?.CloakEmpowerWRangeBonus ?? HassanKv("hassan_d_passive", "cloak_empower_w_range_bonus", 500f);
            var hq = HassanQ.Of(u);
            int fanCount = hq?.FanDirkCount ?? Mathf.RoundToInt(HassanKv("hassan_q", "fan_dirk_count", 12f));
            int fanCap = hq?.FanMaxHitsPerTarget ?? Mathf.RoundToInt(HassanKv("hassan_q", "fan_max_hits_per_target", 3f));

            return DescriptionBlocks.Create()
                .Summary("Мгновенно прячется в лежащем на земле плаще под истинной невидимостью, оставляя на прежнем месте бегущего вперёд клона-приманку в оптическом камуфляже.")
                .Stat("Клон-приманка", $"исчезает после получения {DescriptionBlocks.Val(DescriptionBlocks.Num(cloneHp, "0"))} урона")
                .Stat("Усиление из плаща", $"Q — веер из {fanCount} кинжалов (до {fanCap} по цели) · W — дальность +{DescriptionBlocks.Num(empowerW, "0")}")
                .Note("Начало движения или применение Q/W выводит из истинной невидимости и сразу возвращает плащ.")
                .ToString();
        }

        static readonly AbilityVisual HassanQVis = new AbilityVisual
        {
            Icon = "Hud/hassan_q",
            Title = "Бросок кинжала",
            ProjectileHeight = 115f,
            DrawProjectileState = (pos, rot, p) => HassanDirkFx.DrawDirkProjectile(pos, rot, p),
            Describe = a => DescribeHassanQ(a, null),
            DescribeWithUnit = DescribeHassanQ,
        };

        static string DescribeHassanQ(Ability a, Unit u)
        {
            var q = a as HassanQ;
            float range = q != null ? q.EffectiveRange(u) : HassanKv("hassan_q", "range", 1250f);
            float directMult = q?.DirectAgiMult ?? HassanKv("hassan_q", "direct_agi_mult", 0.65f);
            float poisonMult = q?.PoisonAgiMult ?? HassanKv("hassan_q", "poison_agi_mult", 0.90f);
            if (HassanTalents.Has(u, HassanTalents.VirulentBlade))
                poisonMult *= HassanTalents.VirulentBladePoisonMult;
            float flankPct = q?.FlankBonusPoisonPct ?? HassanKv("hassan_q", "flank_bonus_poison_pct", 30f);
            float interCd = q != null ? q.EffectiveCooldown(u) : HassanKv("hassan_q", "custom_cooldown", 0.5f);
            float restore = q != null ? q.EffectiveChargeRestoreTime(u) : HassanKv("hassan_q", "charge_restore_time", 8.0f);
            int maxCharges = q != null ? q.MaxChargesFor(u)
                : (Mathf.RoundToInt(HassanKv("hassan_q", "max_charges", 5f))
                    + (HassanTalents.Has(u, HassanTalents.ShitCoatedKnives) ? HassanTalents.ShitKnivesExtraQCharges : 0));
            var he = HassanE.Of(u);
            int shotgunCount = he != null ? he.EffectiveShotgunDirkCount(u)
                : (Mathf.RoundToInt(HassanKv("hassan_e", "shotgun_dirk_count", 3f))
                    + (HassanTalents.Has(u, HassanTalents.DjinnGale) ? HassanTalents.DjinnGaleBonusShotgunDirks : 0));
            float shotgunRange = he?.ShotgunRange ?? HassanKv("hassan_e", "shotgun_range", 620f);
            int shotgunCap = he != null ? he.EffectiveShotgunMaxHitsPerTarget(u)
                : (Mathf.RoundToInt(HassanKv("hassan_e", "shotgun_max_hits_per_target", 2f))
                    + (HassanTalents.Has(u, HassanTalents.DjinnGale) ? HassanTalents.DjinnGaleBonusShotgunHitCap : 0));
            int wallThrows = HassanW.Of(u)?.MaxWallQThrowsFor(u)
                ?? (HassanTalents.Has(u, HassanTalents.WallShadow) ? HassanTalents.WallShadowMaxWallQThrows : 1);

            int wallFanCount = q?.WallFanDirkCount ?? Mathf.RoundToInt(HassanKv("hassan_q", "wall_fan_dirk_count", 6f));
            int fanCount = q?.FanDirkCount ?? Mathf.RoundToInt(HassanKv("hassan_q", "fan_dirk_count", 12f));
            int fanCap = q?.FanMaxHitsPerTarget ?? Mathf.RoundToInt(HassanKv("hassan_q", "fan_max_hits_per_target", 3f));
            float repeatDmgPct = q?.VolleyRepeatDamagePct ?? HassanKv("hassan_q", "volley_repeat_damage_pct", 40f);
            float repeatPoisonPct = q?.VolleyRepeatPoisonPct ?? HassanKv("hassan_q", "volley_repeat_poison_pct", 25f);

            var desc = DescriptionBlocks.Create()
                .Summary($"Метает отравленный кинжал Дирка (LVL 0) по прямой сквозь стены и здания без остановки движения, нанося небольшой магический урон и накладывая стаки яда. Со стены (зацеп W) выпускает веер LVL 1 из {wallFanCount} кинжалов вперёд, из сброшенного плаща D — круговой веер вокруг себя, а попадание со спины или фланга усиливает отравление.")
                .Stat("Заряды и ритм", $"{DescriptionBlocks.Val($"{maxCharges}")} зарядов · пауза {DescriptionBlocks.Sec(interCd, "0.##")} · восстановление {DescriptionBlocks.Sec(restore, "0.#")}")
                .Stat("Урон кинжала", $"{DescriptionBlocks.Damage(HassanAgiDmg(u, directMult), $"{DescriptionBlocks.Num(directMult, "0.##")} × ЛОВ", isPure: false)} {DescriptionBlocks.Muted($"(повторные ножи одного веера — {DescriptionBlocks.Num(repeatDmgPct, "0")}% урона)")}")
                .Stat("Яд и стаки", $"+1 стак яда · {DescriptionBlocks.Val(u != null ? $"{Mathf.RoundToInt(HassanAgiDmg(u, poisonMult))}" : $"{DescriptionBlocks.Num(poisonMult, "0.##")} × ЛОВ")} отравленного здоровья {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Num(flankPct, "0")}% со спины и фланга; повторные ножи одного веера — {DescriptionBlocks.Num(repeatPoisonPct, "0")}% яда без доп. стаков)")}")
                .Stat("Веер со стены W", $"{DescriptionBlocks.Val($"{wallFanCount}")} кинжалов {DescriptionBlocks.Val("LVL 1")} вперёд ({wallThrows} {(wallThrows == 1 ? "бросок" : "броска")} за зацеп) · не более {DescriptionBlocks.Val($"{fanCap}")} попаданий по одной цели")
                .Stat("Веер из плаща D", $"{DescriptionBlocks.Val($"{fanCount}")} кинжалов вокруг себя · не более {DescriptionBlocks.Val($"{fanCap}")} попаданий по одной цели · сразу возвращает плащ")
                .Stat("Дальность и стойка E", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · в «Перестройке тела» (E) — ближний веер {DescriptionBlocks.Val("LVL 2")} из {DescriptionBlocks.Val($"{shotgunCount}")} кинжалов на дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(shotgunRange, "0"))} (до {DescriptionBlocks.Val($"{shotgunCap}")} попаданий по одной цели)");

            if (HassanTalents.Has(u, HassanTalents.ShitCoatedKnives))
                desc.Talent("red", "Я ОБМАЗАЛ НОЖИ ГОВНОМ", $"Броски Q не расходуют запас камуфляжа D, кинжалы рикошетят к соседнему врагу в радиусе {HassanTalents.ShitKnivesRicochetRadius:0} ({HassanTalents.ShitKnivesRicochetScale * 100f:0}% урона и яда), а стаки яда замедляют на {HassanTalents.ShitKnivesSlowPerStackPct:0.#}% (до −{HassanTalents.ShitKnivesMaxSlowPct:0.#}%).");

            return desc.ToString();
        }

        static readonly AbilityVisual HassanWVis = new AbilityVisual
        {
            Icon = "Hud/hassan_w",
            Title = "Полёт с ветром",
            PlayOutRate = 1.10f,
            Describe = a => DescribeHassanW(a, null),
            DescribeWithUnit = DescribeHassanW,
        };

        static readonly AbilityVisual HassanWRecastVis = new AbilityVisual
        {
            Icon = "Hud/hassan_w",
            Title = "Полёт с ветром · Отскок",
            PlayOutRate = 1.15f,
            Describe = a => DescribeHassanWRecast(a, null),
            DescribeWithUnit = DescribeHassanWRecast,
        };

        static string DescribeHassanW(Ability a, Unit u)
        {
            var w = a as HassanW;
            int maxCharges = w?.BaseMaxCharges ?? Mathf.RoundToInt(HassanKv("hassan_w", "max_charges", 2f));
            float betweenCd = w?.BetweenChargeCooldown ?? HassanKv("hassan_w", "between_charge_cooldown", 1.0f);
            float restore = w != null ? w.EffectiveChargeRestoreTime(u) : HassanKv("hassan_w", "charge_restore_time", 15.0f);
            float dist = w != null ? w.EffectiveDistance(u) : HassanKv("hassan_w", "distance", 800f);
            float rad = w?.HitRadius ?? HassanKv("hassan_w", "hit_radius", 125f);
            float mult = w?.AgiMult ?? HassanKv("hassan_w", "agi_mult", 1.15f);
            float poisonMult = w?.PoisonAgiMult ?? HassanKv("hassan_w", "poison_agi_mult", 1.05f);
            if (HassanTalents.Has(u, HassanTalents.VirulentBlade))
                poisonMult *= HassanTalents.VirulentBladePoisonMult;
            float perchDur = w?.WallPerchDuration ?? HassanKv("hassan_w", "wall_perch_duration", 3.0f);
            int wallFanCount = HassanQ.Of(u)?.WallFanDirkCount ?? Mathf.RoundToInt(HassanKv("hassan_q", "wall_fan_dirk_count", 6f));
            float wallRebound = (w?.WallReboundDistance ?? HassanKv("hassan_w", "wall_rebound_distance", 800f))
                + (HassanTalents.Has(u, HassanTalents.WindAcrobat) ? HassanTalents.WindAcrobatDistanceBonus : 0f);
            float reboundMult = w?.ReboundAgiMult ?? HassanKv("hassan_w", "rebound_agi_mult", 1.35f);
            float empowerW = HassanD.Of(u)?.CloakEmpowerWRangeBonus ?? HassanKv("hassan_d_passive", "cloak_empower_w_range_bonus", 500f);

            var desc = DescriptionBlocks.Create()
                .Summary($"Стремительный прыжок с ветром в выбранном направлении: Хассан перепрыгивает малые уличные объекты, но всегда останавливается на стенах зданий и цепляется за них до {DescriptionBlocks.Sec(perchDur, "0.#")} (мгновенно сливаясь со стеной в камуфляже). Со стены можно метнуть веер из {wallFanCount} кинжалов (Q) или оттолкнуться по вектору (W).")
                .Stat("Заряды и перезарядка", $"{DescriptionBlocks.Val($"{maxCharges}")} заряда · {DescriptionBlocks.Sec(betweenCd, "0.#")} между зарядами {DescriptionBlocks.Muted($"(восстановление {DescriptionBlocks.Sec(restore, "0.#")})")}")
                .Stat("Урон и яд пролёта", $"{DescriptionBlocks.Damage(HassanAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false)} · яд {DescriptionBlocks.Val(u != null ? $"{Mathf.RoundToInt(HassanAgiDmg(u, poisonMult))}" : $"{DescriptionBlocks.Num(poisonMult, "0.##")} × ЛОВ")}")
                .Stat("Дальность и радиус", $"прыжок {DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0"))} {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Num(empowerW, "0")} из плаща D)")} · радиус удара {DescriptionBlocks.Val(DescriptionBlocks.Num(rad, "0"))}")
                .Stat("Прыжок в плащ D", "применение W прямо в лежащий плащ бесплатно выпускает круговой веер кинжалов Q (без расхода заряда Q) и сразу надевает плащ")
                .RecastPoints("ПОВТОРНОЕ ПРИМЕНЕНИЕ · ЗАЦЕП НА СТЕНЕ", "Hud/hassan_w",
                    $"Зацеп на стене ({DescriptionBlocks.Sec(perchDur, "0.#")}, сбивается оглушением): доступны только повторный прыжок W, усиленный бросок Q, предметы и приказы Мастера (остальные способности заблокированы).",
                    $"Повторное W отталкивает Хассана по выбранному вектору на {DescriptionBlocks.Num(wallRebound, "0")}, а пролёт мимо врага поражает его кинжалом ({DescriptionBlocks.Num(reboundMult, "0.##")} × ЛОВ) и накладывает стак яда как от Q.",
                    $"Бросок Q со стены выпускает вперёд веер из {wallFanCount} отравленных кинжалов.");

            if (HassanTalents.Has(u, HassanTalents.WindAcrobat))
                desc.Talent("white", "Акробат ветра", $"Увеличивает дальность прыжка W и отскока со стены на +{HassanTalents.WindAcrobatDistanceBonus:0} и ускоряет восстановление заряда на {DescriptionBlocks.Sec(HassanTalents.WindAcrobatRestoreReduction, "0.#")}.");
            if (HassanTalents.Has(u, HassanTalents.WallShadow))
                desc.Talent("yellow", "Тень на карнизе", $"Даёт {HassanTalents.WallShadowMaxWallQThrows} веера Q за зацеп на стене, уводит в камуфляж после отскока и возвращает {DescriptionBlocks.Sec(HassanTalents.WallShadowReboundHeroCooldownRefund, "0.#")} восстановления W при задевании вражеского героя отскоком.");

            return desc.ToString();
        }

        static string DescribeHassanWRecast(Ability a, Unit u)
        {
            var w = HassanW.Of(u);
            float dist = (w?.WallReboundDistance ?? HassanKv("hassan_w", "wall_rebound_distance", 800f))
                + (HassanTalents.Has(u, HassanTalents.WindAcrobat) ? HassanTalents.WindAcrobatDistanceBonus : 0f);
            float mult = w?.ReboundAgiMult ?? HassanKv("hassan_w", "rebound_agi_mult", 1.35f);
            float poisonMult = w?.PoisonAgiMult ?? HassanKv("hassan_w", "poison_agi_mult", 1.05f);
            if (HassanTalents.Has(u, HassanTalents.VirulentBlade))
                poisonMult *= HassanTalents.VirulentBladePoisonMult;

            return DescriptionBlocks.Create()
                .Summary("Хассан отталкивается от стены по выбранному вектору (быстрое нажатие или удержание с наведением направления): пролетая мимо врагов, поражает их кинжалом и накладывает стак яда как от Q.")
                .Stat("Урон и яд отскока", $"{DescriptionBlocks.Damage(HassanAgiDmg(u, mult), $"{DescriptionBlocks.Num(mult, "0.##")} × ЛОВ", isPure: false)} · +1 стак яда ({DescriptionBlocks.Val(u != null ? $"{Mathf.RoundToInt(HassanAgiDmg(u, poisonMult))}" : $"{DescriptionBlocks.Num(poisonMult, "0.##")} × ЛОВ")})")
                .Stat("Дальность отскока", DescriptionBlocks.Val(DescriptionBlocks.Num(dist, "0")))
                .ToString();
        }

        static readonly AbilityVisual HassanEVis = new AbilityVisual
        {
            Icon = "Hud/hassan_e",
            Title = "Перестройка тела · Проклятый трансплантат",
            Describe = a => DescribeHassanE(a, null),
            DescribeWithUnit = DescribeHassanE,
        };

        static readonly AbilityVisual HassanERecastVis = new AbilityVisual
        {
            Icon = "Hud/hassan_e",
            Title = "Перестройка тела · Рваный шов",
            Describe = a => DescribeHassanERecast(a, null),
            DescribeWithUnit = DescribeHassanERecast,
        };

        static string DescribeHassanE(Ability a, Unit u)
        {
            var e = a as HassanE ?? HassanE.Of(u);
            float stanceDur = e != null
                ? e.EffectiveStanceDuration(u)
                : (HassanKv("hassan_e", "stance_duration", 5.0f)
                    + (HassanTalents.Has(u, HassanTalents.SandstormShroud) ? HassanTalents.SandstormShroudStanceDurationBonus : 0f));
            float unsealRad = e?.UnsealRadius ?? HassanKv("hassan_e", "unseal_radius", 265f);
            float unsealMult = e?.UnsealAgiMult ?? HassanKv("hassan_e", "unseal_agi_mult", 0.65f);
            float unsealPoison = e?.UnsealPoisonAgiMult ?? HassanKv("hassan_e", "unseal_poison_agi_mult", 0.95f);
            if (HassanTalents.Has(u, HassanTalents.VirulentBlade))
                unsealPoison *= HassanTalents.VirulentBladePoisonMult;
            float unsealPush = e?.UnsealPushDistance ?? HassanKv("hassan_e", "unseal_push_distance", 150f);
            float msPct = e?.MoveSpeedPct ?? HassanKv("hassan_e", "move_speed_pct", 18f);
            float atkRange = HassanTalents.Has(u, HassanTalents.VesselOfShaytan)
                ? Mathf.Max(e?.TransplantAttackRange ?? HassanKv("hassan_e", "attack_range", 285f), HassanTalents.VesselTransplantAttackRange)
                : (e?.TransplantAttackRange ?? HassanKv("hassan_e", "attack_range", 285f));
            float atkRateMult = e?.TransplantAttackRateMult ?? HassanKv("hassan_e", "attack_rate_mult", 1.35f);
            float clawCarvePct = e?.ClawCarvePoisonPct ?? HassanKv("hassan_e", "claw_carve_poison_pct", 14f);
            int shotgunCount = e != null ? e.EffectiveShotgunDirkCount(u)
                : (Mathf.RoundToInt(HassanKv("hassan_e", "shotgun_dirk_count", 3f))
                    + (HassanTalents.Has(u, HassanTalents.DjinnGale) ? HassanTalents.DjinnGaleBonusShotgunDirks : 0));
            float shotgunRange = e?.ShotgunRange ?? HassanKv("hassan_e", "shotgun_range", 620f);
            float shotgunSpeedMult = e?.ShotgunSpeedMult ?? HassanKv("hassan_e", "shotgun_speed_mult", 1.15f);
            int shotgunCap = e != null ? e.EffectiveShotgunMaxHitsPerTarget(u)
                : (Mathf.RoundToInt(HassanKv("hassan_e", "shotgun_max_hits_per_target", 2f))
                    + (HassanTalents.Has(u, HassanTalents.DjinnGale) ? HassanTalents.DjinnGaleBonusShotgunHitCap : 0));
            float finRange = e?.FinisherRange ?? HassanKv("hassan_e", "finisher_range", 300f);
            float finRad = e?.FinisherRadius ?? HassanKv("hassan_e", "finisher_radius", 175f);
            float finMult = e?.FinisherAgiMult ?? HassanKv("hassan_e", "finisher_agi_mult", 1.20f);
            float finCarvePct = e != null
                ? e.EffectiveFinisherCarvePct(u)
                : (HassanKv("hassan_e", "finisher_carve_poison_pct", 28f)
                    + (HassanTalents.Has(u, HassanTalents.SandstormShroud) ? HassanTalents.SandstormShroudFinisherCarveBonusPct : 0f));
            float finHealMult = e?.FinisherBaseHealAgiMult ?? HassanKv("hassan_e", "finisher_base_heal_agi_mult", 0.65f);
            float backhopDist = e?.BackhopDistance ?? HassanKv("hassan_e", "backhop_distance", 250f);

            var desc = DescriptionBlocks.Create()
                .Summary($"Хассан срывает бинты с приживлённой руки Шайтана на {DescriptionBlocks.Sec(stanceDur, "0.#")} (сбрасывая негативные эффекты передвижения и оставляя на земле плащ как от D), совершает круговой удар когтями с отбрасыванием вблизи и переходит в агрессивный ближний бой.")
                .Stat("Срыв бинтов", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(unsealRad, "0"))} · {DescriptionBlocks.Damage(HassanAgiDmg(u, unsealMult), $"{DescriptionBlocks.Num(unsealMult, "0.##")} × ЛОВ", isPure: false)} · яд {DescriptionBlocks.Val(u != null ? $"{Mathf.RoundToInt(HassanAgiDmg(u, unsealPoison))}" : $"{DescriptionBlocks.Num(unsealPoison, "0.##")} × ЛОВ")} · {DescriptionBlocks.Ctrl($"отбрасывание на {DescriptionBlocks.Num(unsealPush, "0")}")}")
                .Stat("Форма Шайтана", $"{DescriptionBlocks.Sec(stanceDur, "0.#")} · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(msPct, "0")}%")} к скорости · удары когтями (дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(atkRange, "0"))}, темп ×{DescriptionBlocks.Num(atkRateMult, "0.##")}) накладывают яд ({DescriptionBlocks.Num(HassanD.ShaytanClawPoisonMult, "0.##")} × ЛОВ) и вспарывают {DescriptionBlocks.Val($"{DescriptionBlocks.Num(clawCarvePct, "0")}%")} отравленного здоровья в чистый урон с исцелением 1:1")
                .Stat("Бросок Q в стойке", $"ближний веер {DescriptionBlocks.Val("LVL 2")} из {DescriptionBlocks.Val($"{shotgunCount}")} кинжалов на дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(shotgunRange, "0"))} {DescriptionBlocks.Muted($"(скорость ×{DescriptionBlocks.Num(shotgunSpeedMult, "0.##")})")} · до {DescriptionBlocks.Val($"{shotgunCap}")} попаданий по одной цели")
                .RecastPoints("ПОВТОРНОЕ ПРИМЕНЕНИЕ · РВАНЫЙ ШОВ", "Hud/hassan_e",
                    $"Рубящий удар когтями сверху вниз перед собой (дальность {DescriptionBlocks.Num(finRange, "0")}, радиус {DescriptionBlocks.Num(finRad, "0")}): {DescriptionBlocks.Damage(HassanAgiDmg(u, finMult), $"{DescriptionBlocks.Num(finMult, "0.##")} × ЛОВ", isPure: false)} + вспарывание {DescriptionBlocks.Val($"{DescriptionBlocks.Num(finCarvePct, "0")}%")} отравленного здоровья в чистый урон с исцелением 1:1.",
                    $"Попадание по вражескому герою или активному Мастеру зашивает плоть на {DescriptionBlocks.Guard(u != null ? $"{Mathf.RoundToInt(HassanAgiDmg(u, finHealMult))}" : $"{DescriptionBlocks.Num(finHealMult, "0.##")} × ЛОВ")} здоровья и возвращает 1 заряд «Броска кинжала» (Q).",
                    $"Сразу после удара Хассан совершает отскок назад на {DescriptionBlocks.Num(backhopDist, "0")} и заматывает руку бинтами, завершая стойку.");

            if (HassanTalents.Has(u, HassanTalents.SandstormShroud))
                desc.Talent("white", "Живые швы", $"Продлевает стойку на +{DescriptionBlocks.Sec(HassanTalents.SandstormShroudStanceDurationBonus, "0.#")}, сокращает перезарядку E на {DescriptionBlocks.Sec(HassanTalents.SandstormShroudCooldownReduction, "0.#")} и усиливает вспарывание яда «Рваным швом» на +{HassanTalents.SandstormShroudFinisherCarveBonusPct:0}%.");
            if (HassanTalents.Has(u, HassanTalents.DjinnGale))
                desc.Talent("yellow", "Голод Шайтана", $"Срыв бинтов сразу вспарывает {HassanTalents.DjinnGaleUnsealCarvePct:0}% яда, ближний веер Q выпускает 4 кинжала (до 3 по цели), а попадание «Рваным швом» по герою или Мастеру даёт камуфляж на {DescriptionBlocks.Sec(HassanTalents.DjinnGaleFinisherCamoDuration, "0.#")}.");
            if (HassanTalents.Has(u, HassanTalents.VesselOfShaytan))
                desc.Talent("red", "Сосуд Шайтана", $"Срыв бинтов и «Рваный шов» получают {HassanTalents.VesselTransplantCombatLevel}-й уровень, дальность когтей увеличена до {HassanTalents.VesselTransplantAttackRange:0}, в стойке входящий урон снижен на {HassanTalents.VesselTransplantDamageReductionPct:0}%, «Проклятая кровь» заражает бьющих вблизи (≤ {HassanTalents.VesselCursedBloodRadius:0}) ядом ({HassanTalents.VesselCursedBloodPoisonAgiMult:0.##} × ЛОВ, раз в {DescriptionBlocks.Sec(HassanTalents.VesselCursedBloodCooldown, "0.##")}), а попадание E2 по герою сокращает перезарядку R на {DescriptionBlocks.Sec(HassanTalents.VesselFinisherZabaniyaCdRefund, "0.#")}.");

            return desc.ToString();
        }

        static string DescribeHassanERecast(Ability a, Unit u)
        {
            var e = (a as HassanERecast)?.Primary ?? HassanE.Of(u);
            float finRange = e?.FinisherRange ?? HassanKv("hassan_e", "finisher_range", 300f);
            float finRad = e?.FinisherRadius ?? HassanKv("hassan_e", "finisher_radius", 175f);
            float finMult = e?.FinisherAgiMult ?? HassanKv("hassan_e", "finisher_agi_mult", 1.20f);
            float finCarvePct = e != null
                ? e.EffectiveFinisherCarvePct(u)
                : (HassanKv("hassan_e", "finisher_carve_poison_pct", 28f)
                    + (HassanTalents.Has(u, HassanTalents.SandstormShroud) ? HassanTalents.SandstormShroudFinisherCarveBonusPct : 0f));
            float finHealMult = e?.FinisherBaseHealAgiMult ?? HassanKv("hassan_e", "finisher_base_heal_agi_mult", 0.65f);
            float backhopDist = e?.BackhopDistance ?? HassanKv("hassan_e", "backhop_distance", 250f);
            float backhopDur = e?.BackhopDuration ?? HassanKv("hassan_e", "backhop_duration", 0.20f);

            var desc = DescriptionBlocks.Create()
                .Summary("Рубящий удар когтями Шайтана сверху вниз перед собой с мгновенным отскоком назад и заматыванием проклятой руки бинтами.")
                .Stat("Удар и вспарывание яда", $"{DescriptionBlocks.Damage(HassanAgiDmg(u, finMult), $"{DescriptionBlocks.Num(finMult, "0.##")} × ЛОВ", isPure: false)} + {DescriptionBlocks.Val($"{DescriptionBlocks.Num(finCarvePct, "0")}%")} отравленного здоровья в чистый урон с исцелением 1:1")
                .Stat("Зона и отскок назад", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(finRange, "0"))} (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(finRad, "0"))}) · отскок назад на {DescriptionBlocks.Val(DescriptionBlocks.Num(backhopDist, "0"))} за {DescriptionBlocks.Sec(backhopDur, "0.##")}")
                .Stat("Попадание по герою/Мастеру", $"зашивает плоть на {DescriptionBlocks.Guard(u != null ? $"{Mathf.RoundToInt(HassanAgiDmg(u, finHealMult))}" : $"{DescriptionBlocks.Num(finHealMult, "0.##")} × ЛОВ")} здоровья и возвращает {DescriptionBlocks.Val("1")} заряд Q");

            if (HassanTalents.Has(u, HassanTalents.DjinnGale))
                desc.Talent("yellow", "Голод Шайтана", $"Попадание по герою или активному Мастеру укрывает Хассана ветровым камуфляжем на {DescriptionBlocks.Sec(HassanTalents.DjinnGaleFinisherCamoDuration, "0.#")}.");
            if (HassanTalents.Has(u, HassanTalents.VesselOfShaytan))
                desc.Talent("red", "Сосуд Шайтана", $"Удар получает {HassanTalents.VesselTransplantCombatLevel}-й боевой уровень, а попадание по вражескому герою сокращает перезарядку «Забании» (R) на {DescriptionBlocks.Sec(HassanTalents.VesselFinisherZabaniyaCdRefund, "0.#")}.");

            return desc.ToString();
        }

        static readonly AbilityVisual HassanFVis = new AbilityVisual
        {
            Icon = "Hud/hassan_f",
            Title = "Ловушка с ножами",
            Clip = "atk_q01",
            Rate = 2.0f,
            PlayOutRate = 1.15f,
            PointRejectReason = (world, caster, ability, point) =>
            {
                if (ability is HassanF hf && !hf.TryResolveTrapPlacement(world, caster, point, out _, out var failure))
                {
                    return failure switch
                    {
                        HassanTrapPlacementFailure.OutOfRange => "СЛИШКОМ ДАЛЕКО",
                        HassanTrapPlacementFailure.TooCloseToTrap => "СЛИШКОМ БЛИЗКО К ДРУГОЙ ЛОВУШКЕ",
                        _ => "НУЖНА СТЕНА, ДОМ ИЛИ ДЕРЕВО",
                    };
                }
                return null;
            },
            Describe = a => DescribeHassanF(a, null),
            DescribeWithUnit = DescribeHassanF,
        };

        static string DescribeHassanF(Ability a, Unit u)
        {
            var f = a as HassanF;
            float range = f?.CastRange ?? HassanKv("hassan_f", "range", 500f);
            float trigRad = f?.TriggerRadius ?? HassanKv("hassan_f", "trigger_radius", 500f);
            int maxTraps = f != null ? f.EffectiveMaxTraps(u)
                : (Mathf.RoundToInt(HassanKv("hassan_f", "max_traps", 5f))
                    + (HassanTalents.Has(u, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestExtraTraps : 0));
            float slotCd = f != null ? f.EffectiveSlotCooldown(u) : HassanKv("hassan_f", "slot_cooldown", 15.0f);
            float minSpace = f?.MinTrapSpacing ?? HassanKv("hassan_f", "min_trap_spacing", 350f);
            float visDur = f != null ? f.EffectiveVisibleDuration(u)
                : Mathf.Max(0.5f, HassanKv("hassan_f", "visible_duration", 5.0f)
                    - (HassanTalents.Has(u, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestTrapStealthGain : 0f));
            int activeTraps = f?.ActiveTrapCount ?? 0;
            int availSlots = f != null ? f.AvailableSlotsFor(u) : maxTraps;
            bool ambushWeb = HassanTalents.Has(u, HassanTalents.AmbushWeb);

            var desc = DescriptionBlocks.Create()
                .Summary("Закрепляет бессрочную ловушку с отравленными ножами на доме, дереве или стене (нельзя ставить на пол и рядом с другой ловушкой). Когда отравленный враг проходит в зоне срабатывания, ловушка автоматически выстреливает в него кинжалом Q и исчезает.")
                .Stat("Слоты и перезарядка", $"{DescriptionBlocks.Val($"{availSlots}/{maxTraps}")} доступно {DescriptionBlocks.Muted($"(на карте: {activeTraps})")} · личная перезарядка слота после срабатывания или поломки {DescriptionBlocks.Sec(slotCd, "0.#")}")
                .Stat("Установка и дистанция", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · минимум {DescriptionBlocks.Val(DescriptionBlocks.Num(minSpace, "0"))} между ловушками")
                .Stat("Срабатывание", ambushWeb
                    ? $"любой враг для скрытой ловушки (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(trigRad, "0"))}) · веер из {DescriptionBlocks.Val($"{HassanTalents.AmbushWebTrapDirkCount}")} кинжалов Q ({DescriptionBlocks.Val("LVL 1")}, до {HassanTalents.AmbushWebTrapMaxHitsPerTarget} по цели) и {DescriptionBlocks.Ctrl($"обездвиживание {DescriptionBlocks.Sec(HassanTalents.AmbushWebRootDuration, "0.##")}")}"
                    : $"отравленный враг в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(trigRad, "0"))} · выстрел кинжалом «Броска кинжала» (Q, {DescriptionBlocks.Val("LVL 1")}) без расхода заряда")
                .Stat("Скрытность и прочность", $"видна {DescriptionBlocks.Sec(visDur, "0.#")} после установки, затем обычная невидимость · разрушается от любого урона")
                .Note("Если все доступные ловушки уже расставлены, повторное применение переставляет самую старую несработавшую ловушку без штрафа.");

            if (HassanTalents.Has(u, HassanTalents.DesertTempest))
                desc.Talent("white", "Песчаная западня", $"+{HassanTalents.DesertTempestExtraTraps} слот ловушек, уход в невидимость ускорен на {DescriptionBlocks.Sec(HassanTalents.DesertTempestTrapStealthGain, "0.#")}, перезарядка слота сокращена на {DescriptionBlocks.Sec(HassanTalents.DesertTempestTrapSlotCooldownReduction, "0.#")}.");
            if (ambushWeb)
                desc.Talent("yellow", "Паутина Аламута", $"Скрытые ловушки срабатывают даже на неотравленных врагов, выпускают веер из {HassanTalents.AmbushWebTrapDirkCount} кинжалов и обездвиживают на {DescriptionBlocks.Sec(HassanTalents.AmbushWebRootDuration, "0.##")} (раз в {DescriptionBlocks.Sec(HassanTalents.AmbushWebRootTargetCooldown, "0.#")} по цели).");

            return desc.ToString();
        }

        static readonly AbilityVisual HassanTVis = new AbilityVisual
        {
            Icon = "Hud/hassan_t",
            Title = "Песчаный вихрь",
            Clip = "skl",
            Rate = 2.15f,
            PlayOutRate = 1.10f,
            Describe = a => DescribeHassanT(a, null),
            DescribeWithUnit = DescribeHassanT,
        };

        static string DescribeHassanT(Ability a, Unit u)
        {
            var t = a as HassanT;
            float range = t?.CastRange ?? HassanKv("hassan_t", "range", 750f);
            float radius = t != null
                ? t.EffectiveCloudRadius(u)
                : (HassanKv("hassan_t", "radius", 650f)
                    + (HassanTalents.Has(u, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestRadiusBonus : 0f));
            float duration = t != null
                ? t.EffectiveCloudDuration(u)
                : (HassanKv("hassan_t", "duration", 9.0f)
                    + (HassanTalents.Has(u, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestDurationBonus : 0f));
            float slowPct = t?.SlowPct ?? HassanKv("hassan_t", "slow_pct", 20f);
            float visionRed = t?.VisionReduction ?? HassanKv("hassan_t", "vision_reduction", 300f);

            var desc = DescriptionBlocks.Create()
                .Summary("Поднимает в выбранной области большую вихревую тучу песка, скрывающую самого Хассана, его метательные кинжалы и ловушки, одновременно ослабляя врагов внутри бури.")
                .Stat("Зона и длительность", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(radius, "0"))} · длительность {DescriptionBlocks.Sec(duration, "0.#")}")
                .Stat("Скрытность в туче", $"Хассан получает {DescriptionBlocks.Guard("обычную невидимость")} вместо оптического камуфляжа · кинжалы Q невидимы для врагов · ловушки F не видны даже под истинным зрением")
                .Stat("Ослабление врагов", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(slowPct, "0")}% к скорости бега")} · {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(visionRed, "0")} к радиусу обзора")}");

            if (HassanTalents.Has(u, HassanTalents.DesertTempest))
                desc.Talent("white", "Песчаная западня", $"Увеличивает радиус тучи на +{HassanTalents.DesertTempestRadiusBonus:0} и длительность на +{DescriptionBlocks.Sec(HassanTalents.DesertTempestDurationBonus, "0.#")}.");

            return desc.ToString();
        }

        static readonly AbilityVisual HassanRVis = new AbilityVisual
        {
            Icon = "Hud/hassan_r",
            Title = "Забания: Обманчивое сердцебиение",
            Describe = a => DescribeHassanR(a, null),
            DescribeWithUnit = DescribeHassanR,
        };

        static readonly AbilityVisual HassanRRecastVis = new AbilityVisual
        {
            Icon = "Hud/hassan_r",
            Title = "Забания: Взорвать сердце",
            Describe = a => DescribeHassanRRecast(a, null),
            DescribeWithUnit = DescribeHassanRRecast,
        };

        static string DescribeHassanR(Ability a, Unit u)
        {
            var r = a as HassanR;
            float range = r != null ? r.EffectiveRange(u) : HassanKv("hassan_r", "range", 950f);
            float armDelay = r != null ? r.EffectiveArmDelay(u)
                : (HassanKv("hassan_r", "arm_delay", 1.0f)
                    - (HassanTalents.Has(u, HassanTalents.ArteryPulse) ? HassanTalents.ArteryPulseArmDelayReduction : 0f));
            float recastWin = r?.RecastWindow ?? HassanKv("hassan_r", "recast_window", 6.0f);
            float crushWindup = r != null ? r.EffectiveCrushWindup(u)
                : (HassanTalents.Has(u, HassanTalents.VesselOfShaytan) ? HassanTalents.VesselZabaniyaCrushWindup : HassanKv("hassan_r", "crush_windup", 1.25f));
            float crushMult = r?.CrushAgiMult ?? HassanKv("hassan_r", "crush_agi_mult", 1.90f);
            float maxHpPct = r != null ? r.EffectiveCrushMaxHpPct(u) : HassanKv("hassan_r", "crush_max_hp_pct", 13f);
            float detonatePct = r?.PoisonDetonatePct ?? HassanKv("hassan_r", "poison_detonate_pct", 100f);
            float stun = r?.CrushStun ?? HassanKv("hassan_r", "crush_stun", 0.35f);
            float healPct = r?.DevourHealPct ?? HassanKv("hassan_r", "devour_heal_pct", 10f);
            float curseDur = r?.CurseDuration ?? HassanKv("hassan_r", "curse_duration", 4.0f);
            float curseSlow = r?.CurseSlowPct ?? HassanKv("hassan_r", "curse_slow_pct", 35f);
            float curseOut = Mathf.Abs(r?.CurseOutgoingDmgPct ?? HassanKv("hassan_r", "curse_outgoing_dmg_pct", -25f));
            float curseAmp = r?.CurseIncomingAmpPct ?? HassanKv("hassan_r", "curse_incoming_amp_pct", 20f);
            float curseHealRed = r?.CurseHealReductionPct ?? HassanKv("hassan_r", "curse_heal_reduction_pct", 75f);

            var desc = DescriptionBlocks.Create()
                .Summary("Благородный Фантазм: Хассан разматывает проклятую руку Шайтана (направление можно доводить во время подготовки) и стремительно вытягивает её вперёд сквозь стены и здания. Само касание не наносит урона и не замедляет, но лепит из эфира зеркальное сердце врага и открывает повторное применение «Взорвать сердце» на любой дистанции.")
                .Stat("Бросок руки", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(range, "0"))} · проходит сквозь стены · доводка направления во время подготовки · без урона при касании")
                .RecastPoints("ПОВТОРНОЕ ПРИМЕНЕНИЕ · ВЗОРВАТЬ СЕРДЦЕ", "Hud/hassan_r",
                    $"Открывается ровно через {DescriptionBlocks.Sec(armDelay, "0.#")} после касания и доступно {DescriptionBlocks.Sec(recastWin, "0.#")} без ограничения по дальности (применение {DescriptionBlocks.Sec(crushWindup, "0.##")}; при сбитии контролем или отмене сердце теряется).",
                    $"Чистый урон: {DescriptionBlocks.Damage(HassanAgiDmg(u, crushMult), $"{DescriptionBlocks.Num(crushMult, "0.##")} × ЛОВ", isPure: true)} + {DescriptionBlocks.Val($"{DescriptionBlocks.Num(maxHpPct, "0.#")}%")} от макс. здоровья цели + {DescriptionBlocks.Val($"{DescriptionBlocks.Num(detonatePct, "0")}%")} отравленного здоровья.",
                    $"Разрыв сердца ({DescriptionBlocks.Sec(curseDur, "0.#")}): {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(stun, "0.##")}")}, замедление {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(curseSlow, "0")}%")}, исходящий урон −{DescriptionBlocks.Num(curseOut, "0")}%, получаемый урон +{DescriptionBlocks.Num(curseAmp, "0")}%, исцеление −{DescriptionBlocks.Num(curseHealRed, "0")}% (снимается только сильным развеиванием).")
                .Stat("Пожирание сердца", $"восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(healPct, "0")}%")} здоровья; при убийстве возвращает заряд W и уводит в оптический камуфляж")
                .Note("При сбросе плаща в облик Шайтана плащ остаётся на земле как от D (сокрытие D2, прыжок W в плащ и усиление Q/W). Направленные щиты, поднятые после касания руки, не блокируют внутренний взрыв сердца.");

            if (HassanTalents.Has(u, HassanTalents.ArteryPulse))
                desc.Talent("white", "Пульс артерии", $"Увеличивает дальность броска руки на +{HassanTalents.ArteryPulseZabaniyaRangeBonus:0} и ускоряет взвод сердца на {DescriptionBlocks.Sec(HassanTalents.ArteryPulseArmDelayReduction, "0.##")}.");
            if (HassanTalents.Has(u, HassanTalents.VesselOfShaytan))
                desc.Talent("red", "Сосуд Шайтана", $"Рука получает {HassanTalents.VesselZabaniyaCombatLevel}-й уровень и +{(HassanTalents.VesselZabaniyaSpeedMult - 1f) * 100f:0}% скорости, сжатие сердца ускорено до {DescriptionBlocks.Sec(HassanTalents.VesselZabaniyaCrushWindup, "0.##")} со снижением урона на {HassanTalents.VesselZabaniyaCrushDamageReductionPct:0}% и наносит +{HassanTalents.VesselZabaniyaMaxHpPctBonus:0}% от макс. здоровья цели.");

            return desc.ToString();
        }

        static string DescribeHassanRRecast(Ability a, Unit u)
        {
            var r = (a as HassanRRecast)?.Primary ?? HassanR.Of(u);
            float armDelay = r != null ? r.EffectiveArmDelay(u) : HassanKv("hassan_r", "arm_delay", 1.0f);
            float crushWindup = r != null ? r.EffectiveCrushWindup(u) : HassanKv("hassan_r", "crush_windup", 1.25f);
            float crushMult = r?.CrushAgiMult ?? HassanKv("hassan_r", "crush_agi_mult", 1.90f);
            float maxHpPct = r != null ? r.EffectiveCrushMaxHpPct(u) : HassanKv("hassan_r", "crush_max_hp_pct", 13f);
            float detonatePct = r?.PoisonDetonatePct ?? HassanKv("hassan_r", "poison_detonate_pct", 100f);
            float stun = r?.CrushStun ?? HassanKv("hassan_r", "crush_stun", 0.35f);
            float healPct = r?.DevourHealPct ?? HassanKv("hassan_r", "devour_heal_pct", 10f);
            float curseDur = r?.CurseDuration ?? HassanKv("hassan_r", "curse_duration", 4.0f);
            float curseSlow = r?.CurseSlowPct ?? HassanKv("hassan_r", "curse_slow_pct", 35f);
            float curseOut = Mathf.Abs(r?.CurseOutgoingDmgPct ?? HassanKv("hassan_r", "curse_outgoing_dmg_pct", -25f));
            float curseAmp = r?.CurseIncomingAmpPct ?? HassanKv("hassan_r", "curse_incoming_amp_pct", 20f);
            float curseHealRed = r?.CurseHealReductionPct ?? HassanKv("hassan_r", "curse_heal_reduction_pct", 75f);

            return DescriptionBlocks.Create()
                .Summary($"За {DescriptionBlocks.Sec(crushWindup, "0.##")} сжимает и сокрушает зеркальное сердце жертвы в руке Хассана на любом расстоянии по всей карте.")
                .Stat("Чистый урон", $"{DescriptionBlocks.Damage(HassanAgiDmg(u, crushMult), $"{DescriptionBlocks.Num(crushMult, "0.##")} × ЛОВ", isPure: true)} + {DescriptionBlocks.Val($"{DescriptionBlocks.Num(maxHpPct, "0.#")}%")} от макс. здоровья цели + {DescriptionBlocks.Val($"{DescriptionBlocks.Num(detonatePct, "0")}%")} отравленного здоровья")
                .Stat("Разрыв сердца", $"{DescriptionBlocks.Sec(curseDur, "0.#")} · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(stun, "0.##")}")}, {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(curseSlow, "0")}% скорости")}, −{DescriptionBlocks.Num(curseOut, "0")}% исходящего урона, +{DescriptionBlocks.Num(curseAmp, "0")}% получаемого урона, −{DescriptionBlocks.Num(curseHealRed, "0")}% исцеления")
                .Stat("Пожирание сердца", $"восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(healPct, "0")}%")} здоровья; при убийстве возвращает заряд W и уводит в оптический камуфляж")
                .Note($"Активируется спустя {DescriptionBlocks.Sec(armDelay, "0.#")} после касания руки и не имеет ограничения по дальности. При сбитии контролем или отмене во время сжатия сердце теряется.")
                .ToString();
        }

        static readonly AbilityVisual HassanComboVis = new AbilityVisual
        {
            Icon = "Hud/hassan_g",
            Title = "Забания: Обманчивая иллюзия",
            Describe = a => DescribeHassanCombo(a, null),
            DescribeWithUnit = DescribeHassanCombo,
        };

        static string DescribeHassanCombo(Ability a, Unit u)
        {
            var g = a as HassanCombo;
            float stalkDur = g?.StalkDuration ?? HassanKv("hassan_g", "stalk_duration", 5.0f);
            float msBonus = g?.StalkMoveSpeedBonus ?? HassanKv("hassan_g", "stalk_ms_bonus", 300f);
            float possessDur = g?.PossessDuration ?? HassanKv("hassan_g", "possess_duration", 5.0f);
            float pierceMult = g?.PierceAgiMult ?? HassanKv("hassan_g", "pierce_agi_mult", 6.80f);
            float soloPierceMult = g?.SoloPierceAgiMult ?? HassanKv("hassan_g", "solo_pierce_agi_mult", 9.80f);
            float detonatePct = g?.PoisonDetonatePct ?? HassanKv("hassan_g", "poison_detonate_pct", 100f);
            float postInvuln = g?.PostInvulnDuration ?? HassanKv("hassan_g", "post_invuln_duration", 0.5f);
            float trapImmunity = g?.PostGroundTrapImmunityDuration ?? HassanKv("hassan_g", "post_ground_trap_immunity_duration", 3.0f);

            return DescriptionBlocks.Create()
                .Summary($"Трёхэтапное комбо: беззвучно для врагов Хассан уходит в истинную невидимость на {DescriptionBlocks.Sec(stalkDur, "0.#")} с ускорением +{DescriptionBlocks.Num(msBonus, "0")}. Коснувшись вражеского героя, он на {DescriptionBlocks.Sec(possessDur, "0.#")} перехватывает управление его телом, пока жертве кажется, что бой идёт как обычно, а в финале появляется у неё за спиной и пробивает сердце проклятой рукой.")
                .Stat("Этап 1 · Сближение", $"истинная невидимость на {DescriptionBlocks.Sec(stalkDur, "0.#")} · {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(msBonus, "0")}")} к скорости (выше лимита) · беззвучно для врагов · переход при касании")
                .Stat("Этап 2 · Подмена", $"контроль тела жертвы на {DescriptionBlocks.Sec(possessDur, "0.#")} · доступны все способности кроме G и только Свиные кирпичи · жертва сражается на стороне команды Хассана: её атаки поражают только своих союзников, команда Хассана не может бить одержимого, а союзники жертвы могут атаковать его в ответ (полоска здоровья жертвы остаётся для них союзной)")
                .Stat("Этап 3 · Пробитие сердца", $"{DescriptionBlocks.Damage(HassanAgiDmg(u, pierceMult), $"{DescriptionBlocks.Num(pierceMult, "0.##")} × ЛОВ", isPure: true)} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(soloPierceMult, "0.##")} × ЛОВ в бою 1 на 1)")} + {DescriptionBlocks.Val($"{DescriptionBlocks.Num(detonatePct, "0")}%")} отравленного здоровья")
                .Stat("Защита цели", $"после финала цель получает {DescriptionBlocks.Guard($"неуязвимость на {DescriptionBlocks.Sec(postInvuln, "0.##")}")} · всё время финала и ещё {DescriptionBlocks.Guard(DescriptionBlocks.Sec(trapImmunity, "0.#"))} после него цель не активирует ловушки и объекты на земле (Страшилка, Кабачок и подобные)")
                .Note("Доступно 1 раз за раунд при наличии личной реликвии «Рука Шайтана». Во время подмены и финала в бою 1 на 1 (или когда у команды не осталось свободных живых героев) захват зоны приостанавливается, а овертайм продлевается.")
                .ToString();
        }
    }
}
