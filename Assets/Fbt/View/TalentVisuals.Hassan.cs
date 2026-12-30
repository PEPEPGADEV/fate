using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hassan of the Cursed Arm's 14-node talent titles, structured <see cref="DescriptionBlocks"/> tooltips,
    /// and custom raster feast emblem stage:
    /// 8 crispy KFC drumsticks in a bucket (White 0..7), 4 golden chicken nuggets (Yellow 8..11),
    /// and flanking Watermelon (Red 12 <see cref="HassanTalents.ShitCoatedKnives"/>) vs fast-food Coca-Cola cup
    /// (Red 13 <see cref="HassanTalents.VesselOfShaytan"/>).
    /// </summary>
    public static partial class TalentVisual
    {
        static bool TryGetHassanTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                HassanTalents.DesertVeil => "Пелена пустыни",
                HassanTalents.VirulentBlade => "Густой яд",
                HassanTalents.SwiftWrist => "Хлёсткая кисть",
                HassanTalents.WindAcrobat => "Акробат ветра",
                HassanTalents.SandstormShroud => "Живые швы",
                HassanTalents.StitchedFlesh => "Сшитая плоть",
                HassanTalents.DesertTempest => "Песчаная западня",
                HassanTalents.ArteryPulse => "Пульс артерии",
                HassanTalents.WallShadow => "Тень на карнизе",
                HassanTalents.AmbushWeb => "Паутина Аламута",
                HassanTalents.PhantomCloak => "Плащ-обманка",
                HassanTalents.DjinnGale => "Голод Шайтана",
                HassanTalents.ShitCoatedKnives => "Я ОБМАЗАЛ НОЖИ ГОВНОМ",
                HassanTalents.VesselOfShaytan => "Сосуд Шайтана",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetHassanDescription(TalentNodeDef node, out string desc)
        {
            int poisonBonusPct = Mathf.RoundToInt((HassanTalents.VirulentBladePoisonMult - 1f) * 100f);
            int ricochetPct = Mathf.RoundToInt(HassanTalents.ShitKnivesRicochetScale * 100f);
            int healPenaltyPct = Mathf.RoundToInt((1f - HassanTalents.ShitKnivesHealCleanseEfficiency) * 100f);
            int rSpeedPct = Mathf.RoundToInt((HassanTalents.VesselZabaniyaSpeedMult - 1f) * 100f);

            desc = node.Index switch
            {
                HassanTalents.DesertVeil => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/hassan_d", "Сокрытие присутствия")
                    .Summary("Ускоряет слияние Хассана со стенами, расширяет запас пассивного камуфляжа и ускоряет шаг в скрытности.")
                    .Stat("Вход в камуфляж у стены", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(HassanTalents.DesertVeilDelayReduction, "0.##")}")} {DescriptionBlocks.Muted("(1.5 → 1.05\u00A0с)")}")
                    .Stat("Запас вдали от стен", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HassanTalents.DesertVeilLingerBonus, "0.##")}")} {DescriptionBlocks.Muted("(2 → 2.75\u00A0с)")}")
                    .Stat("Скорость в скрытности", DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(HassanTalents.DesertVeilMoveSpeedBonus, "0")}"))
                    .ToString(),

                HassanTalents.VirulentBlade => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/hassan_d", "Яд Старца")
                    .AbilityIcon("Q", "Hud/hassan_q", "Бросок кинжала")
                    .Summary("Усиливает накопление отравленного здоровья от всех ударов и способностей и дольше удерживает яд в крови жертвы.")
                    .Stat("Накопление яда", DescriptionBlocks.Val($"+{poisonBonusPct}%"))
                    .Stat("До начала спада яда", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HassanTalents.VirulentBladeDecayDelayBonus, "0.#")}")} {DescriptionBlocks.Muted($"(4.5 → {DescriptionBlocks.Num(4.5f + HassanTalents.VirulentBladeDecayDelayBonus, "0.#")}\u00A0с)")}")
                    .ToString(),

                HassanTalents.SwiftWrist => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/hassan_q", "Бросок кинжала")
                    .Summary("Ускоряет пополнение метательных кинжалов и увеличивает дальность их броска.")
                    .Stat("Восстановление заряда Q", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(HassanTalents.SwiftWristCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(8 → 6.8\u00A0с)")}")
                    .Stat("Дальность полёта Q", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HassanTalents.SwiftWristRangeBonus, "0")}")} {DescriptionBlocks.Muted("(1250 → 1400)")}")
                    .ToString(),

                HassanTalents.WindAcrobat => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/hassan_w", "Полёт с ветром")
                    .Summary("Увеличивает дальность прыжков и отскоков от стен, а также ускоряет восстановление зарядов «Полёта с ветром».")
                    .Stat("Дальность W и отскока", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HassanTalents.WindAcrobatDistanceBonus, "0")}")} {DescriptionBlocks.Muted("(1000 → 1140)")}")
                    .Stat("Восстановление заряда W", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(HassanTalents.WindAcrobatRestoreReduction, "0.#")}")} {DescriptionBlocks.Muted("(15 → 13\u00A0с)")}")
                    .ToString(),

                HassanTalents.SandstormShroud => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/hassan_e", "Перестройка тела")
                    .Summary("Продлевает боевую стойку Шайтана, сокращает её перезарядку и усиливает вспарывание яда завершающим ударом.")
                    .Stat("Длительность и перезарядка E", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HassanTalents.SandstormShroudStanceDurationBonus, "0.#")}")} стойки · {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(HassanTalents.SandstormShroudCooldownReduction, "0.#")}")} перезарядки")
                    .Stat("Вспарывание «Рваным швом»", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HassanTalents.SandstormShroudFinisherCarveBonusPct, "0")}%")} {DescriptionBlocks.Muted("(38% → 45%)")}")
                    .ToString(),

                HassanTalents.StitchedFlesh => DescriptionBlocks.Create()
                    .Summary("Постоянно укрепляет выносливость и Ловкость модифицированного тела Хассана.")
                    .Stat("Макс. здоровье", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(HassanTalents.StitchedFleshHealthBonus, "0")}")} {DescriptionBlocks.Muted($"(1650 → {1650 + Mathf.RoundToInt(HassanTalents.StitchedFleshHealthBonus)})")}")
                    .Stat("Ловкость", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HassanTalents.StitchedFleshAgilityBonus, "0")}")} {DescriptionBlocks.Muted($"(70 → {70 + Mathf.RoundToInt(HassanTalents.StitchedFleshAgilityBonus)})")}")
                    .ToString(),

                HassanTalents.DesertTempest => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/hassan_t", "Песчаный вихрь")
                    .AbilityIcon("F", "Hud/hassan_f", "Ловушка с ножами")
                    .Summary("Расширяет область и время жизни песчаной бури, а также ускоряет маскировку и подготовку ножевых ловушек.")
                    .Stat("Песчаный вихрь (T)", $"радиус {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HassanTalents.DesertTempestRadiusBonus, "0")}")} · длительность {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HassanTalents.DesertTempestDurationBonus, "0.#")}")}")
                    .Stat("Ловушки с ножами (F)", $"{DescriptionBlocks.Guard($"+{HassanTalents.DesertTempestExtraTraps}")} слот · невидимость быстрее на {DescriptionBlocks.Sec(HassanTalents.DesertTempestTrapStealthGain, "0.#")} · перезарядка слота {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(HassanTalents.DesertTempestTrapSlotCooldownReduction, "0.#")}")}")
                    .ToString(),

                HassanTalents.ArteryPulse => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/hassan_r", "Забания")
                    .AbilityIcon("D", "Hud/hassan_d", "Слух сердцебиения")
                    .Summary("Увеличивает дальность проклятой руки «Забании», ускоряет взвод зеркального сердца и расширяет чутьё обречённых врагов.")
                    .Stat("Дальность и взвод R", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HassanTalents.ArteryPulseZabaniyaRangeBonus, "0")}")} к дальности · взвод сердца {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(HassanTalents.ArteryPulseArmDelayReduction, "0.##")}")}")
                    .Stat("Слух сердцебиения (D)", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HassanTalents.ArteryPulseSenseRadiusBonus, "0")}")} к радиусу раскрытия")
                    .ToString(),

                HassanTalents.WallShadow => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/hassan_w", "Полёт с ветром")
                    .AbilityIcon("Q", "Hud/hassan_q", "Бросок кинжала")
                    .AbilityIcon("D", "Hud/hassan_d", "Сокрытие присутствия")
                    .Summary("Превращает зацеп за стену в скрытую стрелковую позицию: двойной веерный залп с карниза, уход в тень после отскока и ускоренное возвращение заряда.")
                    .TalentPoints("yellow", "ТЕНЬ НА КАРНИЗЕ", "Hud/hassan_w",
                        $"За один зацеп на стене (W) можно выпустить {HassanTalents.WallShadowMaxWallQThrows} веера кинжалов Q вместо одного.",
                        "Завершение отскока со стены (повторное W) мгновенно уводит Хассана в оптический камуфляж D.",
                        $"Попадание отскоком со стены по вражескому герою сокращает восстановление заряда W на {DescriptionBlocks.Sec(HassanTalents.WallShadowReboundHeroCooldownRefund, "0.#")} (один раз за отскок).")
                    .ToString(),

                HassanTalents.AmbushWeb => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/hassan_f", "Ловушка с ножами")
                    .AbilityIcon("Q", "Hud/hassan_q", "Бросок кинжала")
                    .Summary("Превращает замаскированные ловушки с ножами в самостоятельные засадные растяжки с веерным залпом и удержанием жертвы.")
                    .TalentPoints("yellow", "ПАУТИНА АЛАМУТА", "Hud/hassan_f",
                        "Скрытые ловушки F (после ухода в невидимость или внутри «Песчаного вихря» T) срабатывают на любого врага в радиусе, даже если на нём ещё нет яда.",
                        $"При срабатывании ловушка выпускает веер из {HassanTalents.AmbushWebTrapDirkCount} кинжалов Q (до {HassanTalents.AmbushWebTrapMaxHitsPerTarget} попаданий по одной цели) вместо одиночного броска.",
                        $"Попадание кинжала от ловушки накладывает обездвиживание на {DescriptionBlocks.Sec(HassanTalents.AmbushWebRootDuration, "0.##")} (не чаще одного раза в {DescriptionBlocks.Sec(HassanTalents.AmbushWebRootTargetCooldown, "0.#")} по одной и той же цели).")
                    .ToString(),

                HassanTalents.PhantomCloak => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/hassan_d", "Плащ пустыни")
                    .Summary("Убирает уязвимость к магии без плаща, расширяет окно подмены и превращает клона-приманку в взрывающуюся ядовитую ловушку.")
                    .TalentPoints("yellow", "ПЛАЩ-ОБМАНКА", "Hud/hassan_d",
                        "Сброс плаща (от D, E или R) больше не обнуляет базовое сопротивление магии Хассана.",
                        $"Окно повторного нажатия D для ухода в лежащий плащ увеличено на +{DescriptionBlocks.Sec(HassanTalents.PhantomCloakRecastWindowBonus, "0.#")} (до 2.5 с), а запас здоровья клона-приманки повышен до {DescriptionBlocks.Num(HassanTalents.PhantomCloakCloneHealth, "0")}.",
                        $"Если враги уничтожают клона-приманку до истечения его времени, обманка взрывается облаком игл в радиусе {DescriptionBlocks.Num(HassanTalents.PhantomCloakBurstRadius, "0")} ({DescriptionBlocks.Num(HassanTalents.PhantomCloakBurstAgiMult, "0.##")} × ЛОВ магического урона, +{HassanTalents.PhantomCloakBurstPoisonStacks} стака и {DescriptionBlocks.Num(HassanTalents.PhantomCloakBurstPoisonAgiMult, "0.##")} × ЛОВ отравленного здоровья), не раскрывая скрытого Хассана.")
                    .ToString(),

                HassanTalents.DjinnGale => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/hassan_e", "Перестройка тела")
                    .AbilityIcon("Q", "Hud/hassan_q", "Ближний веер")
                    .Summary("Усиливает ближний натиск «Проклятого трансплантата»: мгновенное вспарывание яда на старте, плотный залп кинжалов и скрытый отход.")
                    .TalentPoints("yellow", "ГОЛОД ШАЙТАНА", "Hud/hassan_e",
                        $"Круговой удар при срыве бинтов E сразу вспарывает {DescriptionBlocks.Num(HassanTalents.DjinnGaleUnsealCarvePct, "0")}% накопленного яда задетых врагов в чистый урон и исцеление 1:1.",
                        $"Ближний веер Q в стойке E выпускает на +{HassanTalents.DjinnGaleBonusShotgunDirks} кинжал больше (4 вместо 3), а лимит попаданий залпа по одной цели повышен с 2 до 3.",
                        $"Попадание завершающего удара «Рваный шов» (повторное E) по вражескому герою или активному Мастеру укрывает Хассана ветровым камуфляжем на {DescriptionBlocks.Sec(HassanTalents.DjinnGaleFinisherCamoDuration, "0.#")}.")
                    .ToString(),

                HassanTalents.ShitCoatedKnives => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/hassan_d", "Яд Старца")
                    .AbilityIcon("Q", "Hud/hassan_q", "Бросок кинжала")
                    .Summary("Пропитывает все клинки и когти Хассана тяжёлой септической отравой: стаки яда сильно замедляют жертву, разъедают лечение и усиливают периодический урон, а кинжалы Q бьют рикошетом из тени.")
                    .Stat("Замедление от яда", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(HassanTalents.ShitKnivesSlowPerStackPct, "0.#")}%")} за стак · до {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(HassanTalents.ShitKnivesMaxSlowPct, "0.#")}%")} {DescriptionBlocks.Muted($"({HassanTalents.ShitKnivesMaxSlowStacks} стаков)")}")
                    .Stat("Сепсис и кинжалы Q", $"периодический урон стаков {DescriptionBlocks.Val($"×{DescriptionBlocks.Num(HassanTalents.ShitKnivesTickDpsMult, "0.#")}")} · {DescriptionBlocks.Guard($"+{HassanTalents.ShitKnivesExtraQCharges}")} заряда Q · рикошет {DescriptionBlocks.Val($"{ricochetPct}%")}")
                    .TalentPoints("red", "Я ОБМАЗАЛ НОЖИ ГОВНОМ", "Hud/hassan_q",
                        $"Пока на враге есть отравленное здоровье, каждый стак «Яда Старца» снижает его скорость передвижения на {DescriptionBlocks.Num(HassanTalents.ShitKnivesSlowPerStackPct, "0.#")}% (до −{DescriptionBlocks.Num(HassanTalents.ShitKnivesMaxSlowPct, "0.#")}% на {HassanTalents.ShitKnivesMaxSlowStacks} стаках), а периодический урон от стаков яда увеличен в {DescriptionBlocks.Num(HassanTalents.ShitKnivesTickDpsMult, "0.#")} раза.",
                        $"Септическая рана: входящее лечение жертвы смывает отравленное здоровье на {healPenaltyPct}% хуже (на 1 ед. снятого яда расходуется 2 ед. лечения).",
                        $"Максимум зарядов «Броска кинжала» (Q) увеличен на +{HassanTalents.ShitKnivesExtraQCharges} (при изучении сразу даёт +{HassanTalents.ShitKnivesExtraQCharges} заряда), а броски Q не расходуют запас пассивного камуфляжа D.",
                        $"Попавшие во врага кинжалы Q рикошетят в следующую вражескую цель в радиусе {DescriptionBlocks.Num(HassanTalents.ShitKnivesRicochetRadius, "0")}, нанося {ricochetPct}% прямого урона и отравления.")
                    .Note("Взаимоисключим с талантом «Сосуд Шайтана». Не влияет на комбо G.")
                    .ToString(),

                HassanTalents.VesselOfShaytan => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/hassan_e", "Перестройка тела")
                    .AbilityIcon("R", "Hud/hassan_r", "Забания")
                    .Summary("Путь ближней дуэли против агрессивных врывов: «Перестройка тела» E получает 3-й боевой уровень, броню и «Проклятую кровь», заражающую врагов в упор, а «Забания» R бьёт на 3-м уровне быстрее и больнее.")
                    .TalentPoints("red", "СОСУД ШАЙТАНА", "Hud/hassan_r",
                        $"Срыв бинтов и завершающий удар «Рваный шов» (E / E2) получают {HassanTalents.VesselTransplantCombatLevel}-й боевой уровень, дальность ударов когтями в стойке увеличена до {DescriptionBlocks.Num(HassanTalents.VesselTransplantAttackRange, "0")}, а пока стойка активна, Хассан получает на {DescriptionBlocks.Num(HassanTalents.VesselTransplantDamageReductionPct, "0")}% меньше урона.",
                        $"Проклятая кровь: пока активна стойка E, любой враг в ближнем бою (≤ {DescriptionBlocks.Num(HassanTalents.VesselCursedBloodRadius, "0")}), нанёсший Хассану прямой урон (от {DescriptionBlocks.Num(HassanTalents.VesselCursedBloodMinDamage, "0")}), сам получает +1 стак и {DescriptionBlocks.Num(HassanTalents.VesselCursedBloodPoisonAgiMult, "0.##")} × ЛОВ «Яда Старца» (не чаще раза в {DescriptionBlocks.Sec(HassanTalents.VesselCursedBloodCooldown, "0.##")}).",
                        $"Попадание «Рваным швом» (E2) по вражескому герою сокращает перезарядку «Забании» (R) на {DescriptionBlocks.Sec(HassanTalents.VesselFinisherZabaniyaCdRefund, "0.#")}.",
                        $"Бросок руки «Забании» (R) получает {HassanTalents.VesselZabaniyaCombatLevel}-й боевой уровень и +{rSpeedPct}% к скорости; сжатие сердца ускорено до {DescriptionBlocks.Sec(HassanTalents.VesselZabaniyaCrushWindup, "0.##")}, снижает входящий урон на {DescriptionBlocks.Num(HassanTalents.VesselZabaniyaCrushDamageReductionPct, "0")}% во время замаха (оглушение по-прежнему сбивает сжатие) и наносит дополнительно +{DescriptionBlocks.Num(HassanTalents.VesselZabaniyaMaxHpPctBonus, "0")}% чистого урона от макс. здоровья цели.")
                    .Note("Взаимоисключим с талантом «Я ОБМАЗАЛ НОЖИ ГОВНОМ». Не влияет на комбо G.")
                    .ToString(),

                _ => null,
            };
            return desc != null;
        }

        // =========================================================================
        // HASSAN KFC BUCKET (8 DRUMSTICKS), 4 NUGGETS, WATERMELON & COCA-COLA CUP
        // =========================================================================

        const float HassanAspect = 960f / 800f; // 1.200 exact emblem texture aspect
        const float HassanCenterY = 0.500f;
        const string HassanEmblemResourcePath = "Hud/hassan_feast_emblem";
        const string HassanPartsResourcePath = "Hud/hassan_feast_parts";

        static readonly RasterEmblemCompositor HassanCompositor = new RasterEmblemCompositor(
            Loadouts.Hassan,
            HassanEmblemResourcePath,
            HassanPartsResourcePath,
            "HassanFeastEmblemComposite",
            HassanAspect,
            HassanCenterY,
            ComputeHassanAuraColor,
            ApplyHassanPartGrading);

        static Vector2 HsPt(int index)
        {
            var def = TalentCatalog.HassanTree[index];
            return new Vector2(def.LayoutX, def.LayoutY);
        }

        // Post-factum constellation conduits linking adjacent drumsticks, nuggets, and flanking capstones.
        static readonly EmblemConduit[] HassanConduits =
        {
            new EmblemConduit(0, 1, new[] { HsPt(0), HsPt(1) }),
            new EmblemConduit(1, 2, new[] { HsPt(1), HsPt(2) }),
            new EmblemConduit(2, 3, new[] { HsPt(2), HsPt(3) }),
            new EmblemConduit(0, 4, new[] { HsPt(0), HsPt(4) }),
            new EmblemConduit(1, 5, new[] { HsPt(1), HsPt(5) }),
            new EmblemConduit(2, 6, new[] { HsPt(2), HsPt(6) }),
            new EmblemConduit(3, 7, new[] { HsPt(3), HsPt(7) }),
            new EmblemConduit(4, 5, new[] { HsPt(4), HsPt(5) }),
            new EmblemConduit(5, 6, new[] { HsPt(5), HsPt(6) }),
            new EmblemConduit(6, 7, new[] { HsPt(6), HsPt(7) }),
            new EmblemConduit(8, 9, new[] { HsPt(8), HsPt(9) }),
            new EmblemConduit(9, 10, new[] { HsPt(9), HsPt(10) }),
            new EmblemConduit(10, 11, new[] { HsPt(10), HsPt(11) }),
            new EmblemConduit(12, 8, new[] { HsPt(12), HsPt(8) }),
            new EmblemConduit(12, 4, new[] { HsPt(12), HsPt(4) }),
            new EmblemConduit(13, 11, new[] { HsPt(13), HsPt(11) }),
            new EmblemConduit(13, 7, new[] { HsPt(13), HsPt(7) }),
        };

        static EmblemSpace HassanSpace(float stageW, float stageH)
        {
            HassanCompositor.ComputeBounds(stageW, stageH, out float w, out float h, out _, out _, out _);
            return new EmblemSpace(stageW, stageH, w, h, HassanCenterY, 432f);
        }

        static int HitTestHassanEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = HassanSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) return -1;

            int hit = HassanCompositor.HitTestPixel(p, rimAuraMin: 180);
            if (hit >= 0) return hit;

            return HitTestNearestAnchor(p, TalentCatalog.HassanTree, 0.024f, HassanAspect);
        }

        static bool TryBuildHassanBackdrop(
            Rect rect, ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex,
            out Texture2D texture, out Rect bounds) =>
            HassanCompositor.TryBuildBackdrop(rect, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, out texture, out bounds);

        static void DrawHassanEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            if (tree == null || tree.Count == 0) return;
            var space = HassanSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            DrawEmblemConduits(p, space, Loadouts.Hassan, HassanConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
            DrawEmblemGemMarkers(p, space, Loadouts.Hassan, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.2f, backingAlpha: 0.90f);
        }

        static void ComputeHassanAuraColor(int pid, RasterEmblemPartMode mode, out float r, out float g, out float b, out float strength)
        {
            if (mode == RasterEmblemPartMode.Rejected)
            {
                r = 1.00f; g = 0.20f; b = 0.24f; strength = 0.92f;
                return;
            }

            // Red Capstones (12 Watermelon, 13 Coca-Cola Cup)
            if (pid == 12 || pid == 13)
            {
                if (mode == RasterEmblemPartMode.Excluded || mode == RasterEmblemPartMode.ExcludedHovered)
                {
                    r = 0.22f; g = 0.18f; b = 0.26f; strength = mode == RasterEmblemPartMode.ExcludedHovered ? 0.40f : 0.22f;
                    return;
                }
                if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
                {
                    bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                    r = 1.00f; g = 0.18f; b = 0.26f; strength = bright ? 0.96f : 0.86f;
                    return;
                }
            }

            // Yellow Nuggets (8..11)
            if (pid >= 8 && pid <= 11 && (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered))
            {
                bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                r = 1.00f; g = 0.82f; b = 0.20f; strength = bright ? 0.94f : 0.82f;
                return;
            }

            // White KFC Drumsticks (0..7)
            if (pid >= 0 && pid < 8 && (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered))
            {
                bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                r = 0.96f; g = 0.97f; b = 1.00f; strength = bright ? 0.90f : 0.74f;
                return;
            }

            // Warm crispy golden-amber ambient glow when idle
            r = 0.82f; g = 0.50f; b = 0.22f; strength = 0.46f;
        }

        static void ApplyHassanPartGrading(int pid, RasterEmblemPartMode mode, float rim, float accent, ref float r, ref float g, ref float b)
        {
            float lum = 0.299f * r + 0.587f * g + 0.114f * b;
            float ink = Mathf.Clamp01((lum - 0.08f) / 0.16f);

            if (mode == RasterEmblemPartMode.Rejected)
            {
                float k = 0.58f * ink;
                r = Mathf.Lerp(r, 0.96f, k);
                g = Mathf.Lerp(g, 0.18f, k);
                b = Mathf.Lerp(b, 0.24f, k);
                BlendRim(ref r, ref g, ref b, rim * 0.85f, 1.00f, 0.48f, 0.48f);
                return;
            }

            // --- RED CAPSTONES (12 Watermelon, 13 Coca-Cola Cup) ---
            if (pid == 12 || pid == 13)
            {
                if (mode == RasterEmblemPartMode.Excluded || mode == RasterEmblemPartMode.ExcludedHovered)
                {
                    float lift = mode == RasterEmblemPartMode.ExcludedHovered ? 0.06f : 0.02f;
                    r = lum * 0.36f + lift * 1.05f;
                    g = lum * 0.34f + lift * 0.95f;
                    b = lum * 0.42f + lift * 1.12f;
                    BlendRim(ref r, ref g, ref b, rim * (mode == RasterEmblemPartMode.ExcludedHovered ? 0.48f : 0.24f), 0.62f, 0.22f, 0.28f);
                    return;
                }

                if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
                {
                    bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                    float preserveAccent = 1f - accent * 0.68f;
                    float boost = (bright ? 0.20f : 0.12f) * ink * preserveAccent;
                    r = Mathf.Clamp01(r * (bright ? 1.14f : 1.08f) + boost);
                    g = Mathf.Clamp01(g * (bright ? 1.04f : 1.00f) + boost * 0.30f);
                    b = Mathf.Clamp01(b * (bright ? 1.04f : 1.00f) + boost * 0.32f);
                    BlendRim(ref r, ref g, ref b, rim * (bright ? 0.86f : 0.64f), 1.00f, bright ? 0.58f : 0.36f, bright ? 0.62f : 0.40f);
                    return;
                }

                return;
            }

            // --- YELLOW GOLDEN NUGGETS (8..11) ---
            if (pid >= 8 && pid <= 11)
            {
                if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
                {
                    bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                    float boost = (bright ? 0.22f : 0.13f) * ink;
                    r = Mathf.Clamp01(r * (bright ? 1.16f : 1.10f) + boost);
                    g = Mathf.Clamp01(g * (bright ? 1.12f : 1.06f) + boost * 0.82f);
                    b = Mathf.Clamp01(b * 0.84f + boost * 0.18f);
                    BlendRim(ref r, ref g, ref b, rim * (bright ? 0.86f : 0.64f), 1.00f, 0.94f, 0.52f);
                    return;
                }
                return;
            }

            // --- WHITE KFC DRUMSTICKS (0..7) ---
            if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
            {
                bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                float boost = (bright ? 0.24f : 0.15f) * ink;
                r = Mathf.Clamp01(r + boost);
                g = Mathf.Clamp01(g + boost * 0.98f);
                b = Mathf.Clamp01(b + boost * 1.06f);
                BlendRim(ref r, ref g, ref b, rim * (bright ? 0.84f : 0.62f), 0.96f, 0.98f, 1.00f);
            }
        }
    }
}
