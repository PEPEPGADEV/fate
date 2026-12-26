using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Okada Izo's talent descriptions and sculpted Japanese Tsubaki Kamon (crimson camellia crest) emblem:
    /// 8 faceted urushi-lacquer camellia petals (White 0..7), 4 cardinal gold Tosa Hishi-mon crests (Yellow 8..11),
    /// and a central iaido-split crimson-obsidian moon core (Red 12 Phantom Iaido / Red 13 Steel Rhythm).
    /// </summary>
    public static partial class TalentVisual
    {
        static bool TryGetOkadaTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                OkadaTalents.HitokiriBlood => "Кровь хитокири",
                OkadaTalents.CompressedStride => "Сжатый шаг",
                OkadaTalents.PhantomGlint => "Обманный блик",
                OkadaTalents.ThroatNoose => "Петля на горло",
                OkadaTalents.ColdSheath => "Холодные ножны",
                OkadaTalents.DuelistNerves => "Нервы дуэлянта",
                OkadaTalents.BladeMirror => "Зеркало клинка",
                OkadaTalents.SilenceBorder => "Граница тишины",
                OkadaTalents.GeniusEye => "Взгляд гения",
                OkadaTalents.CompressedStep => "Сжатый шаг · Ловушка",
                OkadaTalents.SheathPoise => "Выдержка ножен",
                OkadaTalents.SkyOnThatDay => "Небо того дня",
                OkadaTalents.PhantomIaido => "Театр теней Тосы",
                OkadaTalents.SteelRhythm => "Колебание — поражение",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetOkadaDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                OkadaTalents.HitokiriBlood => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_portrait", "Окада Идзо")
                    .Summary($"Постоянно даёт {DescriptionBlocks.Val($"+{OkadaTalents.HitokiriBloodBaseAgi:0}")} к Ловкости и {DescriptionBlocks.Val($"+{OkadaTalents.HitokiriBloodBaseMs:0}")} к скорости передвижения. Пока активен «Убийца людей» (D), бонус удваивается ({DescriptionBlocks.Val($"+{OkadaTalents.HitokiriBloodBaseAgi * 2f:0}")} к Ловкости и {DescriptionBlocks.Val($"+{OkadaTalents.HitokiriBloodBaseMs * 2f:0}")} к скорости передвижения).")
                    .Note("Усиливает урон способностей, базовых атак, клонов и украденных приёмов.")
                    .ToString(),
                OkadaTalents.CompressedStride => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/okada_q", "Сжатая земля")
                    .Summary($"Увеличивает дальность Q на {DescriptionBlocks.Val($"+{OkadaTalents.CompressedStrideBonusQRange:0}")}. Попадание Q по вражескому герою сокращает текущую перезарядку W и E на {DescriptionBlocks.Sec(OkadaTalents.CompressedStrideWECooldownReduction, "0.#")}.")
                    .Note("Сокращение перезарядки срабатывает один раз за применение Q (включая круговой взмах и фланговых клонов).")
                    .ToString(),
                OkadaTalents.PhantomGlint => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/okada_w", "Лунный финт")
                    .Summary($"Иайдо-клоны W начинают накопление с {DescriptionBlocks.Val($"{OkadaTalents.PhantomGlintBaseCharge * 100f:0}%")} заряда и держатся на {DescriptionBlocks.Sec(OkadaTalents.PhantomGlintBonusDuration, "0.#")} дольше. Обмен позициями с клоном ускоряет Окаду на {DescriptionBlocks.Guard($"+{OkadaTalents.PhantomGlintSwapHastePercent:0}%")} на {DescriptionBlocks.Sec(OkadaTalents.PhantomGlintSwapHasteDuration, "0.#")}.")
                    .ToString(),
                OkadaTalents.ThroatNoose => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/okada_f", "Клещи Хитокири")
                    .Summary($"Увеличивает дальность F на {DescriptionBlocks.Val($"+{OkadaTalents.ThroatNooseBonusFRange:0}")}, ускоряет схлопывание на {DescriptionBlocks.Sec(OkadaTalents.ThroatNooseDelayReduction, "0.##")} и снижает сопротивление магии задетых врагов на {DescriptionBlocks.Ctrl($"{OkadaTalents.ThroatNooseMagicResistReduction * 100f:0}%")} на {DescriptionBlocks.Sec(OkadaTalents.ThroatNooseShredDuration, "0.#")}.")
                    .ToString(),
                OkadaTalents.ColdSheath => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/okada_e", "Иайдо-стойка")
                    .Summary($"Увеличивает дальность иайдо-выпада E на {DescriptionBlocks.Val($"+{OkadaTalents.ColdSheathBonusEDashDist:0}")}. Отмена стойки E возвращает {DescriptionBlocks.Guard($"{OkadaTalents.ColdSheathCancelRefundFraction * 100f:0}%")} перезарядки вместо 50%, а авто-перехват сближающегося врага наносит дополнительно {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(OkadaTalents.ColdSheathCounterBonusAgiMult, "0.##")} × ЛОВ")}.")
                    .ToString(),
                OkadaTalents.DuelistNerves => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_d", "Убийца людей")
                    .Summary($"Продлевает активного «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.DuelistNervesActiveDurationBonus, "0.#")} (4,5 → 6 с). Успешное парирование D сокращает текущую перезарядку Q, W, E и F на {DescriptionBlocks.Sec(OkadaTalents.DuelistNervesParryCdr, "0.#")}.")
                    .Note("Не сокращает перезарядку самого D при промахе.")
                    .ToString(),
                OkadaTalents.BladeMirror => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/okada_shimatsuken", "Симацукэн: Подражание")
                    .Summary($"Украденный приём R наносит на {DescriptionBlocks.Val($"+{OkadaTalents.BladeMirrorDamageBonus * 100f:0}%")} больше урона и бьёт на {DescriptionBlocks.Val($"+{OkadaTalents.BladeMirrorRangeBonus * 100f:0}%")} дальше. Его применение даёт или продлевает «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.BladeMirrorManslayerDuration, "0.#")}.")
                    .Note("Не влияет на «Смертельный удар» и время хранения приёма (25 с).")
                    .ToString(),
                OkadaTalents.SilenceBorder => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/okada_r", "Домен тишины")
                    .Summary($"Увеличивает радиус Домена тишины (T) на {DescriptionBlocks.Val($"+{OkadaTalents.SilenceBorderBonusRadius:0}")} (380 → 450). Каждый разрез домена замедляет задетых врагов на {DescriptionBlocks.Ctrl($"{OkadaTalents.SilenceBorderSlowPercent:0}%")} на {DescriptionBlocks.Sec(OkadaTalents.SilenceBorderSlowDuration, "0.#")}.")
                    .ToString(),
                OkadaTalents.GeniusEye => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/okada_shimatsuken", "Симацукэн: Подражание")
                    .AbilityIcon("D", "Hud/okada_d", "Отвод клинка")
                    .Summary("Добавляет отдельный запас подсмотренной техники без парирования и усиливает приёмы, украденные отводом D.")
                    .TalentPoints("yellow", "ВЗГЛЯД ГЕНИЯ", "Hud/okada_shimatsuken",
                        $"Отдельное подсматривание (перезарядка {DescriptionBlocks.Sec(OkadaTalents.GeniusEyeObserveCooldown, "0.#")}): когда вражеский герой применяет обычную способность в радиусе {OkadaTalents.GeniusEyeObserveRadius:0} (или {OkadaTalents.GeniusEyeDecoyObserveRadius:0} от иайдо-клона W), Окада перенимает её на 1-м уровне. Если Окада отпарирует другой приём через D, подсмотренный уходит в запас и автоматически падает в слот R сразу после расхода отпарированного приёма.",
                        $"Приём R, украденный успешным парированием D, всегда усилен «Убийцей людей» и наносит +{OkadaTalents.GeniusEyeParryDamageBonus * 100f:0}% урона.")
                    .Note("Не копирует вражеские комбо G и не добавляет повторного применения одного приёма.")
                    .ToString(),
                OkadaTalents.CompressedStep => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/okada_q", "Сжатая земля")
                    .AbilityIcon("F", "Hud/okada_f", "Клещи Хитокири")
                    .Summary("Превращает Q и F в управляемую ловушку с мгновенным торможением в рывке и досрочным схлопыванием клещей.")
                    .TalentPoints("yellow", "СЖАТЫЙ ШАГ · ЛОВУШКА", "Hud/okada_q",
                        $"Повторное нажатие Q во время рывка резко останавливает Окаду и наносит круговой разрез в радиусе {OkadaTalents.CompressedStepBrakeSlashRadius:0} ({DescriptionBlocks.Num(OkadaTalents.CompressedStepBrakeSlashAgiMult, "0.##")} × ЛОВ).",
                        $"Попадание Q обездвиживает врага на {DescriptionBlocks.Sec(OkadaTalents.CompressedStepQRootDuration, "0.##")}.",
                        $"Рывок Q или E сквозь заряжающиеся «Клещи Хитокири» (F) мгновенно захлопывает их (+{OkadaTalents.CompressedStepFExtraPull:0} к стягиванию) и даёт «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.CompressedStepFManslayerDuration, "0.#")}.")
                    .Note("Не влияет на комбо G «Симацукэн: Затишье».")
                    .ToString(),
                OkadaTalents.SheathPoise => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/okada_e", "Иайдо-стойка")
                    .AbilityIcon("W", "Hud/okada_w", "Лунный финт")
                    .Summary("Ускоряет набор заряда в ножнах, переносит силу отменённой стойки в следующий удар и позволяет рассекать вражеские снаряды.")
                    .TalentPoints("yellow", "ВЫДЕРЖКА НОЖЕН", "Hud/okada_e",
                        $"«Иайдо-стойка» (E) и иайдо-клоны W заряжаются на +{(OkadaTalents.SheathPoiseChargeRateMult - 1f) * 100f:0}% быстрее.",
                        $"Отмена стойки E сохраняет заряд на {DescriptionBlocks.Sec(OkadaTalents.SheathPoiseCarryDuration, "0.#")} и усиливает урон следующего Q, W, F или R до +{OkadaTalents.SheathPoiseCarryMaxDamageBonus * 100f:0}%.",
                        $"Заряженные разрезы E и W уничтожают вражеские снаряды: до 1-го уровня от {OkadaTalents.SheathPoiseSliceMinCharge * 100f:0}% заряда, до 2-го уровня и +{OkadaTalents.SheathPoiseFullChargeDamageBonus * 100f:0}% урона выпада E — при полном заряде.")
                    .Note("Не влияет на комбо G «Симацукэн: Затишье».")
                    .ToString(),
                OkadaTalents.SkyOnThatDay => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/okada_r", "Домен тишины")
                    .AbilityIcon("D", "Hud/okada_d", "Убийца людей")
                    .Summary("Открывает досрочное выныривание из Домена тишины с «Кровавой нитью» и продлевает охоту «Убийцы людей» в бою.")
                    .TalentPoints("yellow", "НЕБО ТОГО ДНЯ", "Hud/okada_d",
                        $"Повторное T через {DescriptionBlocks.Sec(OkadaTalents.SkyDomainEarlyRecastMinElapsed, "0.##")} завершает домен досрочно (от {OkadaTalents.SkyDomainMinFinisherScale * 100f:0}% урона финала); враги, получившие от {OkadaTalents.SkyBloodThreadMinHits} разрезов, попадают под «Кровавую нить» (+{OkadaTalents.SkyBloodThreadExtraRange:0} дальности выныривания на {DescriptionBlocks.Sec(OkadaTalents.SkyBloodThreadGraceDuration, "0.#")}).",
                        $"Пассивный «Убийца людей» (D) срабатывает на +{OkadaTalents.SkyPassiveRadiusBonus:0} дальше, ускоряет Окаду на +{OkadaTalents.SkyHastePercent:0}% на {DescriptionBlocks.Sec(OkadaTalents.SkyHasteDuration, "0.#")} и раскрывает врагов в радиусе {OkadaTalents.SkyVisionRadius:0} на {DescriptionBlocks.Sec(OkadaTalents.SkyVisionDuration, "0.#")}.",
                        $"Нанесение урона вражескому герою продлевает активного «Убийцу людей» на +{DescriptionBlocks.Sec(OkadaTalents.SkyManslayerExtendPerHit, "0.##")} (до +{DescriptionBlocks.Sec(OkadaTalents.SkyManslayerExtendCap, "0.#")}).")
                    .Note("Не даёт лечения и не сбрасывает перезарядки. Не влияет на комбо G.")
                    .ToString(),
                OkadaTalents.PhantomIaido => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/okada_w", "Лунный финт")
                    .AbilityIcon("Q", "Hud/okada_q", "Сжатая земля")
                    .AbilityIcon("E", "Hud/okada_e", "Иайдо-стойка")
                    .AbilityIcon("T", "Hud/okada_r", "Домен тишины")
                    .Summary("Превращает арену в смертельную игру с тремя живыми иайдо-клонами (неотличимыми от стойки E), обменом позициями и синхронным перекрёстным выпадом.")
                    .TalentPoints("red", "ТЕАТР ТЕНЕЙ ТОСЫ", "Hud/okada_w",
                        $"Максимум до {OkadaTalents.PhantomIaidoMaxDecoys} иайдо-клонов одновременно (живут {DescriptionBlocks.Sec(OkadaTalents.PhantomIaidoDecoyDuration, "0.#")} вместо 2,6 с); «Лунный финт» (W) получает {OkadaTalents.PhantomIaidoWCharges} заряда.",
                        $"«Сжатая земля» (Q) оставляет иайдо-клона в точке старта; вход в «Иайдо-стойку» (E) смещает Окаду на {OkadaTalents.PhantomIaidoESidestepDistance:0} вбок, оставляя клона-двойника на исходном месте.",
                        $"Обмен по W (перезарядка {DescriptionBlocks.Sec(OkadaTalents.PhantomIaidoSwapCooldown, "0.#")}, не тратит заряды W): нажмите W, наведя курсор на клона (либо в любую точку при 0 зарядах W), чтобы поменяться с ним местами, оставить клона с тем же зарядом на прежнем месте Окады и ударить контр-разрезом.",
                        $"Синхронное иайдо: выпад E или выныривание T заставляют всех клонов одновременно сорваться в иайдо-выпад к цели; срабатывание ловушки одного клона через {DescriptionBlocks.Sec(OkadaTalents.PhantomIaidoChainDelay, "0.##")} подтягивает соседних в радиусе {OkadaTalents.PhantomIaidoChainRange:0}. Повторные удары клонов по одной цели за {DescriptionBlocks.Sec(OkadaTalents.PhantomIaidoRepeatWindow, "0.#")} наносят {OkadaTalents.PhantomIaidoRepeatDamageScale * 100f:0}% урона.")
                    .Note("Взаимоисключим с талантом «Колебание — поражение». Не усиливает комбо G.")
                    .ToString(),
                OkadaTalents.SteelRhythm => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_d", "Отвод клинка")
                    .AbilityIcon("R", "Hud/okada_shimatsuken", "Смертельный удар")
                    .Summary("Открывает бесконечную цепочку парирований в стиле дуэли на клинках: отмена действий в D, накопление Концентрации врага, Микири-перехват рывков и чистая казнь.")
                    .TalentPoints("red", "КОЛЕБАНИЕ — ПОРАЖЕНИЕ", "Hud/okada_d",
                        $"Успешное парирование D мгновенно сбрасывает его перезарядку в 0 с и продлевает серию ({DescriptionBlocks.Sec(OkadaTalents.SteelRhythmStreakDuration, "0.#")}). С каждым подряд парированием окно D сужается на {DescriptionBlocks.Sec(OkadaTalents.SteelRhythmWindowShrinkPerParry, "0.##")} (от 0,48 с до {DescriptionBlocks.Sec(OkadaTalents.SteelRhythmMinParryDuration, "0.##")}); промах обнуляет серию и уводит D в полную перезарядку.",
                        "Отмена в парирование: D можно нажать мгновенно поверх собственных рывков и подготовки способностей (кроме G).",
                        $"Идеальное парирование (Perfect Parry, первые {DescriptionBlocks.Sec(OkadaD.PerfectParryWindow, "0.##")}): блокирует 100% урона (вместо 50% на обычном парировании), временно поднимает стойку до 3-го уровня (отбивает атаки 3-го уровня и повышает украденный R до 3-го) и увеличивает набор Концентрации цели на +{(OkadaTalents.SteelRhythmPerfectPostureMult - 1f) * 100f:0}% ({OkadaTalents.SteelRhythmPostureProjectile * OkadaTalents.SteelRhythmPerfectPostureMult:0}% / {OkadaTalents.SteelRhythmPostureMelee * OkadaTalents.SteelRhythmPerfectPostureMult:0}% / {OkadaTalents.SteelRhythmPostureMikiri * OkadaTalents.SteelRhythmPerfectPostureMult:0}%).",
                        $"Концентрация и Микири: шкала Концентрации врага растёт как от парирований ({OkadaTalents.SteelRhythmPostureProjectile:0}% за снаряд с ускорением отскока на +35%, {OkadaTalents.SteelRhythmPostureMelee:0}% за ближний удар + ответный взмах за {DescriptionBlocks.Num(OkadaTalents.SteelRhythmMeleeCounterAgiMult, "0.##")} × ЛОВ, {OkadaTalents.SteelRhythmPostureMikiri:0}% за рывок + обездвиживание Микири на {DescriptionBlocks.Sec(OkadaTalents.SteelRhythmMikiriRootDuration, "0.##")}), так и от любого нанесённого Окадой урона (+{OkadaTalents.SteelRhythmPosturePer100Damage:0.#}% за каждые 100 урона, до {OkadaTalents.SteelRhythmPostureDamageHitCap:0}% за удар).",
                        $"Слом Концентрации (100%): оглушение на {DescriptionBlocks.Sec(OkadaTalents.SteelRhythmPostureBreakStun, "0.##")} и алая метка «Смертельного удара» на {DescriptionBlocks.Sec(OkadaTalents.SteelRhythmDeathblowWindow, "0.#")}. Нажатие R в радиусе {OkadaTalents.SteelRhythmDeathblowDashRange:0} прорезает цель чистым уроном ({DescriptionBlocks.Num(OkadaTalents.SteelRhythmDeathblowActiveAgiMult, "0.##")} × ЛОВ + {DescriptionBlocks.Num(OkadaTalents.SteelRhythmDeathblowActiveMissingHpFraction * 100f, "0.#")}% от недостающего здоровья, без лечения) и сбрасывает перезарядку Q и W; попадание другой способностью Окады также взрывает метку.")
                    .Note("Взаимоисключим с талантом «Театр теней Тосы». Не даёт лечения и не усиливает комбо G.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }

        // =========================================================================
        // SCULPTED JAPANESE TSUBAKI KAMON (CRIMSON CAMELLIA CREST, 1.22:1)
        // =========================================================================

        const float OkAspect = 1.22f;

        static Vector2 OkPolar(float r, float angDeg, float cx = 0.5f, float cy = 0.5f)
        {
            float rad = angDeg * Mathf.Deg2Rad;
            return new Vector2(cx + (r * Mathf.Cos(rad)) / OkAspect, cy + r * Mathf.Sin(rad));
        }

        static Vector2[] OkBuildCamelliaPetal(float angDeg, float rIn = 0.194f, float rOut = 0.404f, float halfSpanDeg = 18.2f, float inset = 1f)
        {
            var pts = new List<Vector2>(20);
            float[] baseT = { -0.42f, 0f, 0.42f };
            for (int i = 0; i < baseT.Length; i++)
                pts.Add(OkPolar(rIn, angDeg + baseT[i] * halfSpanDeg * 0.72f * inset));

            (float rf, float wf)[] side =
            {
                (0.18f, 0.62f), (0.38f, 0.86f), (0.60f, 0.99f),
                (0.78f, 1.00f), (0.91f, 0.84f), (0.975f, 0.50f), (1.00f, 0.24f),
            };
            for (int i = 0; i < side.Length; i++)
            {
                float r = Mathf.Lerp(rIn, rOut, side[i].rf);
                pts.Add(OkPolar(r, angDeg + side[i].wf * halfSpanDeg * inset));
            }

            // Classic sculpted Kamon crown cleft
            pts.Add(OkPolar(rOut - 0.022f * inset, angDeg));

            for (int i = side.Length - 1; i >= 0; i--)
            {
                float r = Mathf.Lerp(rIn, rOut, side[i].rf);
                pts.Add(OkPolar(r, angDeg - side[i].wf * halfSpanDeg * inset));
            }
            return pts.ToArray();
        }

        static Vector2[] OkBuildLeafBlade(float angDeg) => new[]
        {
            OkPolar(0.365f, angDeg - 10.0f),
            OkPolar(0.432f, angDeg - 7.4f),
            OkPolar(0.474f, angDeg - 3.4f),
            OkPolar(0.500f, angDeg),
            OkPolar(0.474f, angDeg + 3.4f),
            OkPolar(0.432f, angDeg + 7.4f),
            OkPolar(0.365f, angDeg + 10.0f),
        };

        static Vector2[] OkBuildHishiCrest(float angDeg, float rCenter = 0.352f, float radR = 0.094f, float tanR = 0.072f, float scale = 1f)
        {
            float rad = angDeg * Mathf.Deg2Rad;
            float ux = Mathf.Cos(rad), uy = Mathf.Sin(rad);
            float tx = -uy, ty = ux;
            float cxIso = rCenter * ux;
            float cyIso = rCenter * uy;

            (float lr, float lt)[] local =
            {
                ( 1.00f,  0.00f), ( 0.42f,  0.54f), ( 0.14f,  0.94f), ( 0.00f,  1.00f),
                (-0.14f,  0.94f), (-0.42f,  0.54f), (-1.00f,  0.00f), (-0.42f, -0.54f),
                (-0.14f, -0.94f), ( 0.00f, -1.00f), ( 0.14f, -0.94f), ( 0.42f, -0.54f),
            };
            var pts = new Vector2[local.Length];
            for (int i = 0; i < local.Length; i++)
            {
                float xIso = cxIso + local[i].lr * radR * scale * ux + local[i].lt * tanR * scale * tx;
                float yIso = cyIso + local[i].lr * radR * scale * uy + local[i].lt * tanR * scale * ty;
                pts[i] = new Vector2(0.5f + xIso / OkAspect, 0.5f + yIso);
            }
            return pts;
        }

        static (Vector2[] left, Vector2[] right, Vector2[] crack) OkBuildSplitCoreHalves()
        {
            const float rCore = 0.174f;
            const float tiltDeg = 16f;
            const float gap = 0.0065f;
            float aTop = -90f + tiltDeg;
            float aBot = 90f + tiltDeg;
            float radSlash = aTop * Mathf.Deg2Rad;
            float sx = Mathf.Cos(radSlash), sy = Mathf.Sin(radSlash);
            float nx = -sy, ny = sx;

            Vector2 ToNorm(float ix, float iy) => new Vector2(0.5f + ix / OkAspect, 0.5f + iy);

            (float frac, float jog)[] cut =
            {
                ( 0.992f,  0.000f), ( 0.340f,  0.008f), ( 0.080f, -0.012f),
                (-0.080f,  0.012f), (-0.340f, -0.008f), (-0.992f,  0.000f),
            };

            const int steps = 36;
            var left = new List<Vector2>(steps + cut.Length + 2);
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(aBot, aTop + 360f, i / (float)steps) * Mathf.Deg2Rad;
                left.Add(ToNorm(rCore * Mathf.Cos(a) - gap * 0.35f * nx, rCore * Mathf.Sin(a) - gap * 0.35f * ny));
            }
            for (int i = 0; i < cut.Length; i++)
            {
                float sv = cut[i].frac * rCore;
                float nv = cut[i].jog - gap;
                left.Add(ToNorm(sv * sx + nv * nx, sv * sy + nv * ny));
            }

            var right = new List<Vector2>(steps + cut.Length + 2);
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(aTop, aBot, i / (float)steps) * Mathf.Deg2Rad;
                right.Add(ToNorm(rCore * Mathf.Cos(a) + gap * 0.35f * nx, rCore * Mathf.Sin(a) + gap * 0.35f * ny));
            }
            for (int i = cut.Length - 1; i >= 0; i--)
            {
                float sv = cut[i].frac * rCore;
                float nv = cut[i].jog + gap;
                right.Add(ToNorm(sv * sx + nv * nx, sv * sy + nv * ny));
            }

            (float frac, float jog)[] midCut =
            {
                ( 1.06f,  0.000f), ( 0.34f,  0.008f), ( 0.08f, -0.012f),
                (-0.08f,  0.012f), (-0.34f, -0.008f), (-1.06f,  0.000f),
            };
            var crack = new Vector2[midCut.Length];
            for (int i = 0; i < midCut.Length; i++)
            {
                float sv = midCut[i].frac * rCore;
                crack[i] = ToNorm(sv * sx + midCut[i].jog * nx, sv * sy + midCut[i].jog * ny);
            }

            return (left.ToArray(), right.ToArray(), crack);
        }

        static Vector2[] OkBuildCrescent(float cxIso, float cyIso, float rOut, float rIn, float shiftX, int steps = 22)
        {
            var pts = new Vector2[(steps + 1) * 2];
            int k = 0;
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(100f, 260f, i / (float)steps) * Mathf.Deg2Rad;
                pts[k++] = new Vector2(0.5f + (cxIso + rOut * Mathf.Cos(a)) / OkAspect, 0.5f + cyIso + rOut * Mathf.Sin(a));
            }
            for (int i = steps; i >= 0; i--)
            {
                float a = Mathf.Lerp(110f, 250f, i / (float)steps) * Mathf.Deg2Rad;
                pts[k++] = new Vector2(0.5f + (cxIso + shiftX + rIn * Mathf.Cos(a)) / OkAspect, 0.5f + cyIso + rIn * Mathf.Sin(a));
            }
            return pts;
        }

        static Vector2[] OkBuildStar4(float cxIso, float cyIso, float rLong, float rShort)
        {
            var pts = new Vector2[8];
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f) * Mathf.Deg2Rad;
                float r = (i & 1) == 0 ? rLong : rShort;
                pts[i] = new Vector2(0.5f + (cxIso + r * Mathf.Cos(a)) / OkAspect, 0.5f + cyIso + r * Mathf.Sin(a));
            }
            return pts;
        }

        static Vector2[] OkBuildDiagonalSlashBeam(float halfLen, float midHalfW)
        {
            float rad = (-90f + 16f) * Mathf.Deg2Rad;
            float sx = Mathf.Cos(rad), sy = Mathf.Sin(rad);
            float nx = -sy, ny = sx;
            Vector2 Pt(float sv, float nv) => new Vector2(0.5f + (sv * sx + nv * nx) / OkAspect, 0.5f + sv * sy + nv * ny);
            return new[]
            {
                Pt( halfLen, 0f), Pt( halfLen * 0.32f,  midHalfW), Pt(-halfLen * 0.32f,  midHalfW),
                Pt(-halfLen, 0f), Pt(-halfLen * 0.32f, -midHalfW), Pt( halfLen * 0.32f, -midHalfW),
            };
        }

        // Angles & precomputed geometry for all 8 White petals (0..7)
        static readonly float[] OkPetalAngles = { -112.5f, -157.5f, 157.5f, 112.5f, -67.5f, -22.5f, 22.5f, 67.5f };
        static readonly Vector2[][] OkPetalPolys = OkBuildAllPetals(innerFacet: false);
        static readonly Vector2[][] OkPetalFacets = OkBuildAllPetals(innerFacet: true);
        static readonly Vector2[][] OkPetalMainVeins = OkBuildAllMainVeins();
        static readonly Vector2[][] OkPetalSideVeinsA = OkBuildAllSideVeins(-7.5f);
        static readonly Vector2[][] OkPetalSideVeinsB = OkBuildAllSideVeins(7.5f);

        static Vector2[][] OkBuildAllPetals(bool innerFacet)
        {
            var arr = new Vector2[OkPetalAngles.Length][];
            for (int i = 0; i < arr.Length; i++)
                arr[i] = innerFacet
                    ? OkBuildCamelliaPetal(OkPetalAngles[i], 0.222f, 0.354f, 11.4f, 0.92f)
                    : OkBuildCamelliaPetal(OkPetalAngles[i]);
            return arr;
        }

        static Vector2[][] OkBuildAllMainVeins()
        {
            var arr = new Vector2[OkPetalAngles.Length][];
            for (int i = 0; i < arr.Length; i++)
                arr[i] = new[] { OkPolar(0.214f, OkPetalAngles[i]), OkPolar(0.362f, OkPetalAngles[i]) };
            return arr;
        }

        static Vector2[][] OkBuildAllSideVeins(float offsetDeg)
        {
            var arr = new Vector2[OkPetalAngles.Length][];
            for (int i = 0; i < arr.Length; i++)
                arr[i] = new[] { OkPolar(0.236f, OkPetalAngles[i]), OkPolar(0.330f, OkPetalAngles[i] + offsetDeg) };
            return arr;
        }

        // Four diagonal lacquered camellia leaves peeking behind outer Kamon ring
        static readonly float[] OkLeafAngles = { -135f, -45f, 45f, 135f };
        static readonly Vector2[][] OkLeafPolys =
        {
            OkBuildLeafBlade(-135f), OkBuildLeafBlade(-45f), OkBuildLeafBlade(45f), OkBuildLeafBlade(135f),
        };
        static readonly Vector2[][] OkLeafVeins =
        {
            new[] { OkPolar(0.375f, -135f), OkPolar(0.486f, -135f) },
            new[] { OkPolar(0.375f,  -45f), OkPolar(0.486f,  -45f) },
            new[] { OkPolar(0.375f,   45f), OkPolar(0.486f,   45f) },
            new[] { OkPolar(0.375f,  135f), OkPolar(0.486f,  135f) },
        };

        // Four cardinal gold Tosa Hishi-mon crests (Yellow 8..11)
        static readonly int[] OkYellowNodes =
        {
            OkadaTalents.GeniusEye,
            OkadaTalents.CompressedStep,
            OkadaTalents.SheathPoise,
            OkadaTalents.SkyOnThatDay,
        };
        static readonly float[] OkYellowAngles = { -90f, 180f, 0f, 90f };
        static readonly Vector2[][] OkYellowOuterPolys =
        {
            OkBuildHishiCrest(-90f, scale: 1.00f),
            OkBuildHishiCrest(180f, scale: 1.00f),
            OkBuildHishiCrest(  0f, scale: 1.00f),
            OkBuildHishiCrest( 90f, scale: 1.00f),
        };
        static readonly Vector2[][] OkYellowInnerPolys =
        {
            OkBuildHishiCrest(-90f, scale: 0.66f),
            OkBuildHishiCrest(180f, scale: 0.66f),
            OkBuildHishiCrest(  0f, scale: 0.66f),
            OkBuildHishiCrest( 90f, scale: 0.66f),
        };

        // Central iaido-split moon core (Red 12 Left = Phantom Iaido, Red 13 Right = Steel Rhythm)
        static readonly (Vector2[] left, Vector2[] right, Vector2[] crack) OkSplitCore = OkBuildSplitCoreHalves();
        static readonly Vector2[] OkPhantomCrescentA = OkBuildCrescent(-0.078f, -0.006f, 0.072f, 0.058f, 0.024f);
        static readonly Vector2[] OkPhantomCrescentB = OkBuildCrescent(-0.048f,  0.002f, 0.050f, 0.041f, 0.018f);
        static readonly Vector2[] OkSteelCoreStar = OkBuildStar4(0.082f, 0.006f, 0.062f, 0.014f);
        static readonly Vector2[] OkSteelBeamGlow = OkBuildDiagonalSlashBeam(0.505f, 0.022f);
        static readonly Vector2[] OkSteelBeamCore = OkBuildDiagonalSlashBeam(0.475f, 0.008f);

        // Post-factum constellation conduits linking petals, gold crests & split core
        static readonly Vector2 OkAnchor0 = OkPolar(0.308f, -112.5f);
        static readonly Vector2 OkAnchor1 = OkPolar(0.308f, -157.5f);
        static readonly Vector2 OkAnchor2 = OkPolar(0.308f,  157.5f);
        static readonly Vector2 OkAnchor3 = OkPolar(0.308f,  112.5f);
        static readonly Vector2 OkAnchor4 = OkPolar(0.308f,  -67.5f);
        static readonly Vector2 OkAnchor5 = OkPolar(0.308f,  -22.5f);
        static readonly Vector2 OkAnchor6 = OkPolar(0.308f,   22.5f);
        static readonly Vector2 OkAnchor7 = OkPolar(0.308f,   67.5f);
        static readonly Vector2 OkAnchor8 = OkPolar(0.352f,  -90.0f);
        static readonly Vector2 OkAnchor9 = OkPolar(0.352f,  180.0f);
        static readonly Vector2 OkAnchor10 = OkPolar(0.352f,   0.0f);
        static readonly Vector2 OkAnchor11 = OkPolar(0.352f,  90.0f);
        static readonly Vector2 OkAnchor12 = new Vector2(0.5f - 0.082f / OkAspect, 0.494f);
        static readonly Vector2 OkAnchor13 = new Vector2(0.5f + 0.082f / OkAspect, 0.506f);

        static readonly EmblemConduit[] OkConduits =
        {
            new EmblemConduit(OkadaTalents.GeniusEye, OkadaTalents.HitokiriBlood, new[] { OkAnchor8, OkPolar(0.335f, -101f), OkAnchor0 }),
            new EmblemConduit(OkadaTalents.HitokiriBlood, OkadaTalents.CompressedStride, new[] { OkAnchor0, OkPolar(0.320f, -135f), OkAnchor1 }),
            new EmblemConduit(OkadaTalents.CompressedStride, OkadaTalents.CompressedStep, new[] { OkAnchor1, OkPolar(0.335f, -169f), OkAnchor9 }),
            new EmblemConduit(OkadaTalents.CompressedStep, OkadaTalents.PhantomGlint, new[] { OkAnchor9, OkPolar(0.335f, 169f), OkAnchor2 }),
            new EmblemConduit(OkadaTalents.PhantomGlint, OkadaTalents.ThroatNoose, new[] { OkAnchor2, OkPolar(0.320f, 135f), OkAnchor3 }),
            new EmblemConduit(OkadaTalents.ThroatNoose, OkadaTalents.SkyOnThatDay, new[] { OkAnchor3, OkPolar(0.335f, 101f), OkAnchor11 }),

            new EmblemConduit(OkadaTalents.GeniusEye, OkadaTalents.ColdSheath, new[] { OkAnchor8, OkPolar(0.335f, -79f), OkAnchor4 }),
            new EmblemConduit(OkadaTalents.ColdSheath, OkadaTalents.DuelistNerves, new[] { OkAnchor4, OkPolar(0.320f, -45f), OkAnchor5 }),
            new EmblemConduit(OkadaTalents.DuelistNerves, OkadaTalents.SheathPoise, new[] { OkAnchor5, OkPolar(0.335f, -11f), OkAnchor10 }),
            new EmblemConduit(OkadaTalents.SheathPoise, OkadaTalents.BladeMirror, new[] { OkAnchor10, OkPolar(0.335f, 11f), OkAnchor6 }),
            new EmblemConduit(OkadaTalents.BladeMirror, OkadaTalents.SilenceBorder, new[] { OkAnchor6, OkPolar(0.320f, 45f), OkAnchor7 }),
            new EmblemConduit(OkadaTalents.SilenceBorder, OkadaTalents.SkyOnThatDay, new[] { OkAnchor7, OkPolar(0.335f, 79f), OkAnchor11 }),

            new EmblemConduit(OkadaTalents.PhantomIaido, OkadaTalents.HitokiriBlood, new[] { OkAnchor12, OkPolar(0.205f, -116f), OkAnchor0 }),
            new EmblemConduit(OkadaTalents.PhantomIaido, OkadaTalents.CompressedStep, new[] { OkAnchor12, OkPolar(0.220f, 180f), OkAnchor9 }),
            new EmblemConduit(OkadaTalents.PhantomIaido, OkadaTalents.ThroatNoose, new[] { OkAnchor12, OkPolar(0.205f, 116f), OkAnchor3 }),
            new EmblemConduit(OkadaTalents.SteelRhythm, OkadaTalents.ColdSheath, new[] { OkAnchor13, OkPolar(0.205f, -64f), OkAnchor4 }),
            new EmblemConduit(OkadaTalents.SteelRhythm, OkadaTalents.SheathPoise, new[] { OkAnchor13, OkPolar(0.220f, 0f), OkAnchor10 }),
            new EmblemConduit(OkadaTalents.SteelRhythm, OkadaTalents.SilenceBorder, new[] { OkAnchor13, OkPolar(0.205f, 64f), OkAnchor7 }),
        };

        // Palette: Urushi black lacquer, Tsubaki crimson garnet, Maki-e 24k gold, moonlit pearl silver
        static readonly Color OkPetalIdle = HudTheme.Hex(0x58141E);
        static readonly Color OkPetalAvail = HudTheme.Hex(0x6D1A26);
        static readonly Color OkPetalHover = HudTheme.Hex(0xBAC6DC);
        static readonly Color OkPetalLit = HudTheme.Hex(0xDCE4F2);

        static readonly Color OkGoldIdleOuter = HudTheme.Hex(0x221A14);
        static readonly Color OkGoldAvailOuter = HudTheme.Hex(0x3B2B18);
        static readonly Color OkGoldHoverOuter = HudTheme.Hex(0xC28A28);
        static readonly Color OkGoldLitOuter = HudTheme.Hex(0xE6A932);

        static readonly Color OkWhiteGlow = new Color(0.89f, 0.93f, 1.00f, 1f);
        static readonly Color OkGoldGlow = HudTheme.Hex(0xFAC644);
        static readonly Color OkPhantomGlow = new Color(0.96f, 0.16f, 0.27f, 1f);
        static readonly Color OkSteelGlow = new Color(1.00f, 0.46f, 0.19f, 1f);
        static readonly Color OkRejected = new Color(0.92f, 0.20f, 0.24f, 1f);

        static EmblemSpace OkadaSpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.92f, (stageW * 0.92f) / OkAspect);
            return new EmblemSpace(stageW, stageH, unit * OkAspect, unit, 0.50f, 412f);
        }

        static int HitTestOkadaEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = OkadaSpace(rect.width, rect.height).Unmap(localPos);

            // 1. Central iaido-split moon core (Red 12 Left, Red 13 Right)
            if (PointInPolygon(p, OkSplitCore.left, false)) return OkadaTalents.PhantomIaido;
            if (PointInPolygon(p, OkSplitCore.right, false)) return OkadaTalents.SteelRhythm;

            // 2. Four cardinal gold Hishi-mon crests (sit slightly above the outer ring)
            for (int i = 0; i < OkYellowNodes.Length; i++)
                if (PointInPolygonOrNear(p, OkYellowOuterPolys[i], false, 0.010f, OkAspect))
                    return OkYellowNodes[i];

            // 3. Eight sculpted camellia petals (exact pass then forgiving margin pass)
            for (int pass = 0; pass < 2; pass++)
            {
                float margin = pass == 0 ? 0f : 0.012f;
                for (int i = 0; i < OkPetalPolys.Length; i++)
                    if (PointInPolygonOrNear(p, OkPetalPolys[i], false, margin, OkAspect))
                        return i;
            }

            return HitTestNearestAnchor(p, TalentCatalog.OkadaTree, 0.055f, OkAspect);
        }

        static void DrawOkadaEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = OkadaSpace(rect.width, rect.height);
            float sn = space.ScaleNorm;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var states = new EmblemPartState[TalentCatalog.TotalCount];
            for (int i = 0; i < states.Length; i++)
                states[i] = new EmblemPartState(Loadouts.Okada, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            bool phantomOn = states[OkadaTalents.PhantomIaido].Unlocked;
            bool steelOn = states[OkadaTalents.SteelRhythm].Unlocked;

            // 1. Atmospheric crimson moon halo, reactive Red aura, camellia leaves & heraldic Kamon bezel rings
            DrawOkadaKamonFrame(p, space, sn, phantomOn, steelOn);

            // 2. Eight sculpted White camellia petals (base pass then focus pass)
            for (int pass = 0; pass < 2; pass++)
            {
                bool focus = pass == 1;
                for (int i = 0; i < OkPetalPolys.Length; i++)
                {
                    var st = states[i];
                    if ((st.Hovered || st.Rejected) != focus) continue;
                    DrawOkadaCamelliaPetal(p, space, sn, i, st);
                }
            }

            // 3. Central gold collar framing the split core
            Vector2 center = space.Map(0.5f, 0.5f);
            DrawOkadaCircle(p, center, 0.196f * space.ScaleY, new Color(0.04f, 0.024f, 0.043f, 0.98f), new Color(0.85f, 0.66f, 0.31f, 0.85f), 2.2f * sn);

            // 4. Central iaido-split moon core (Red 12 Left = Phantom Iaido, Red 13 Right = Steel Rhythm)
            for (int pass = 0; pass < 2; pass++)
            {
                bool focus = pass == 1;
                var st12 = states[OkadaTalents.PhantomIaido];
                var st13 = states[OkadaTalents.SteelRhythm];
                if ((st12.Hovered || st12.Rejected) == focus)
                    DrawOkadaCoreHalf(p, space, sn, OkSplitCore.left, isSteel: false, st12);
                if ((st13.Hovered || st13.Rejected) == focus)
                    DrawOkadaCoreHalf(p, space, sn, OkSplitCore.right, isSteel: true, st13);
            }

            // Razor iaido split seam across the core
            if (steelOn)
            {
                StrokeEmblemPath(p, space, OkSplitCore.crack, false, new Color(1.00f, 0.70f, 0.30f, 0.48f), 6.0f * sn);
                StrokeEmblemPath(p, space, OkSplitCore.crack, false, new Color(1.00f, 0.98f, 0.88f, 0.96f), 2.2f * sn);
            }
            else if (phantomOn)
            {
                StrokeEmblemPath(p, space, OkSplitCore.crack, false, new Color(1.00f, 0.23f, 0.36f, 0.44f), 5.0f * sn);
                StrokeEmblemPath(p, space, OkSplitCore.crack, false, new Color(1.00f, 0.77f, 0.82f, 0.88f), 1.8f * sn);
            }
            else
            {
                StrokeEmblemPath(p, space, OkSplitCore.crack, false, new Color(0.02f, 0.01f, 0.024f, 0.96f), 3.2f * sn);
                StrokeEmblemPath(p, space, OkSplitCore.crack, false, new Color(0.85f, 0.66f, 0.33f, 0.72f), 1.2f * sn);
            }

            // 5. Four cardinal gold Tosa Hishi-mon crests (Yellow 8..11 — base pass then focus pass)
            for (int pass = 0; pass < 2; pass++)
            {
                bool focus = pass == 1;
                for (int i = 0; i < OkYellowNodes.Length; i++)
                {
                    var st = states[OkYellowNodes[i]];
                    if ((st.Hovered || st.Rejected) != focus) continue;
                    DrawOkadaHishiCrest(p, space, sn, i, st);
                }
            }

            // 6. Post-factum constellation conduits & concentric diamond gem markers
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.Okada, OkConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
                DrawEmblemGemMarkers(p, space, Loadouts.Okada, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.88f);
            }
        }

        static void DrawOkadaKamonFrame(Painter2D p, in EmblemSpace space, float sn, bool phantomOn, bool steelOn)
        {
            Vector2 c = space.Map(0.5f, 0.5f);
            float sy = space.ScaleY;

            Color aura = steelOn ? new Color(0.88f, 0.23f, 0.15f, 1f) : new Color(0.77f, 0.086f, 0.165f, 1f);
            DrawOkadaCircle(p, c, 0.495f * sy, new Color(aura.r, aura.g, aura.b, 0.055f));
            DrawOkadaCircle(p, c, 0.460f * sy, new Color(aura.r, aura.g, aura.b, 0.095f));

            // Red 12 reactive backdrop: subtle twin offset shadow-echo Kamon rings
            if (phantomOn)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 ec = space.Map(0.5f + s * 0.075f, 0.5f);
                    DrawOkadaCircle(p, ec, 0.415f * sy, null, new Color(0.89f, 0.165f, 0.29f, 0.30f), 3.0f * sn);
                    DrawOkadaCircle(p, ec, 0.398f * sy, null, new Color(0.71f, 0.095f, 0.23f, 0.18f), 1.4f * sn);
                }
            }

            // Red 13 reactive backdrop: razor-tapered diagonal deflect slash beam across the Kamon
            if (steelOn)
            {
                FillEmblemPolygon(p, space, OkSteelBeamGlow, false, new Color(1.00f, 0.46f, 0.18f, 0.30f));
                FillEmblemPolygon(p, space, OkSteelBeamCore, false, new Color(1.00f, 0.95f, 0.78f, 0.70f));
            }

            // Sharp lacquered camellia leaves at 45-deg diagonals behind the outer bezel
            var leafFill = HudTheme.Hex(0x131B28);
            var leafRim = new Color(0.62f, 0.48f, 0.23f, 0.72f);
            var leafVein = new Color(0.79f, 0.63f, 0.33f, 0.62f);
            for (int i = 0; i < OkLeafPolys.Length; i++)
            {
                FillEmblemPolygon(p, space, OkLeafPolys[i], false, leafFill);
                StrokeEmblemPolygon(p, space, OkLeafPolys[i], false, leafRim, 1.6f * sn);
                StrokeEmblemPath(p, space, OkLeafVeins[i], false, leafVein, 1.3f * sn);
            }

            // Urushi obsidian backing disk & double crimson-gold Kamon heraldic rings
            DrawOkadaCircle(p, c, 0.432f * sy, new Color(0.05f, 0.04f, 0.063f, 0.94f), new Color(0.48f, 0.086f, 0.133f, 0.78f), 5.0f * sn);
            DrawOkadaCircle(p, c, 0.432f * sy, null, new Color(0.83f, 0.65f, 0.31f, 0.84f), 1.8f * sn);
            DrawOkadaCircle(p, c, 0.412f * sy, null, new Color(0.72f, 0.125f, 0.19f, 0.52f), 1.3f * sn);

            // Subtle crimson moon wash inside the Kamon ring
            DrawOkadaCircle(p, c, 0.390f * sy, new Color(0.21f, 0.04f, 0.07f, 0.50f));
            DrawOkadaCircle(p, c, 0.285f * sy, new Color(0.32f, 0.063f, 0.10f, 0.38f));

            // Small antique-gold heraldic studs on the outer ring at the 4 diagonal leaf axes
            var studFill = new Color(0.86f, 0.68f, 0.34f, 0.85f);
            for (int i = 0; i < OkLeafAngles.Length; i++)
                DrawOkadaCircle(p, space.Map(OkPolar(0.422f, OkLeafAngles[i])), 2.6f * sn, studFill);
        }

        static void DrawOkadaCircle(Painter2D p, Vector2 center, float radius, Color? fill, Color? stroke = null, float strokeW = 1f)
        {
            if (fill.HasValue)
            {
                p.fillColor = fill.Value;
                p.BeginPath();
                p.Arc(center, radius, 0f, 360f);
                p.Fill();
            }
            if (stroke.HasValue)
            {
                p.strokeColor = stroke.Value;
                p.lineWidth = strokeW;
                p.BeginPath();
                p.Arc(center, radius, 0f, 360f);
                p.Stroke();
            }
        }

        static void DrawOkadaCamelliaPetal(Painter2D p, in EmblemSpace space, float sn, int idx, EmblemPartState st)
        {
            var poly = OkPetalPolys[idx];
            if (st.Rejected || st.Unlocked || st.Hovered)
                DrawEmblemPolygonGlow(p, space, poly, false, st.Hovered || st.Rejected ? 1.45f : 1.05f, st.Rejected ? OkRejected : OkWhiteGlow);

            Color fill, facetCol, veinCol, rim;
            if (st.Rejected)
            {
                fill = OkRejected;
                facetCol = new Color(1.00f, 0.52f, 0.54f, 0.45f);
                veinCol = new Color(0.45f, 0.08f, 0.10f, 0.60f);
                rim = new Color(1.00f, 0.65f, 0.64f, 1f);
            }
            else if (st.Unlocked)
            {
                fill = OkPetalLit;
                facetCol = new Color(0.96f, 0.98f, 1.00f, 0.62f);
                veinCol = new Color(0.43f, 0.49f, 0.61f, 0.65f);
                rim = new Color(1.00f, 1.00f, 1.00f, 0.97f);
            }
            else if (st.Hovered)
            {
                fill = OkPetalHover;
                facetCol = new Color(0.91f, 0.94f, 0.99f, 0.52f);
                veinCol = new Color(0.33f, 0.38f, 0.49f, 0.65f);
                rim = Color.white;
            }
            else if (st.Available)
            {
                fill = OkPetalAvail;
                facetCol = new Color(0.56f, 0.14f, 0.21f, 0.72f);
                veinCol = new Color(0.84f, 0.68f, 0.38f, 0.55f);
                rim = new Color(0.92f, 0.75f, 0.44f, 0.86f);
            }
            else
            {
                fill = OkPetalIdle;
                facetCol = new Color(0.47f, 0.11f, 0.17f, 0.68f);
                veinCol = new Color(0.78f, 0.60f, 0.32f, 0.46f);
                rim = new Color(0.85f, 0.66f, 0.37f, 0.72f);
            }

            FillEmblemPolygon(p, space, poly, false, fill);
            StrokeEmblemPolygon(p, space, poly, false, new Color(0.043f, 0.024f, 0.035f, 0.92f), 3.0f * sn);
            FillEmblemPolygon(p, space, OkPetalFacets[idx], false, facetCol);
            StrokeEmblemPath(p, space, OkPetalMainVeins[idx], false, veinCol, 1.5f * sn);
            var sideVeinCol = new Color(veinCol.r, veinCol.g, veinCol.b, veinCol.a * 0.65f);
            StrokeEmblemPath(p, space, OkPetalSideVeinsA[idx], false, sideVeinCol, 1.0f * sn);
            StrokeEmblemPath(p, space, OkPetalSideVeinsB[idx], false, sideVeinCol, 1.0f * sn);
            StrokeEmblemPolygon(p, space, poly, false, rim, (st.Hovered || st.Rejected ? 2.4f : st.Unlocked ? 1.8f : 1.25f) * sn);
        }

        static void DrawOkadaHishiCrest(Painter2D p, in EmblemSpace space, float sn, int idx, EmblemPartState st)
        {
            var outer = OkYellowOuterPolys[idx];
            var inner = OkYellowInnerPolys[idx];

            if (st.Rejected || st.Unlocked || st.Hovered)
                DrawEmblemPolygonGlow(p, space, outer, false, st.Hovered || st.Rejected ? 1.75f : 1.25f, st.Rejected ? OkRejected : OkGoldGlow);

            Color oFill, iFill, rim, innerRim;
            if (st.Rejected)
            {
                oFill = OkRejected;
                iFill = new Color(1.00f, 0.56f, 0.54f, 0.82f);
                rim = new Color(1.00f, 0.68f, 0.66f, 1f);
                innerRim = new Color(0.45f, 0.08f, 0.10f, 0.80f);
            }
            else if (st.Unlocked)
            {
                oFill = OkGoldLitOuter;
                iFill = new Color(1.00f, 0.95f, 0.72f, 0.88f);
                rim = new Color(1.00f, 0.96f, 0.81f, 1f);
                innerRim = new Color(0.17f, 0.10f, 0.03f, 0.78f);
            }
            else if (st.Hovered)
            {
                oFill = OkGoldHoverOuter;
                iFill = new Color(1.00f, 0.88f, 0.53f, 0.85f);
                rim = Color.white;
                innerRim = new Color(0.22f, 0.13f, 0.04f, 0.78f);
            }
            else if (st.Available)
            {
                oFill = OkGoldAvailOuter;
                iFill = new Color(0.56f, 0.40f, 0.15f, 0.88f);
                rim = new Color(0.95f, 0.76f, 0.36f, 0.94f);
                innerRim = new Color(0.95f, 0.78f, 0.42f, 0.78f);
            }
            else
            {
                oFill = OkGoldIdleOuter;
                iFill = new Color(0.43f, 0.31f, 0.11f, 0.84f);
                rim = new Color(0.85f, 0.65f, 0.28f, 0.88f);
                innerRim = new Color(0.91f, 0.75f, 0.39f, 0.70f);
            }

            FillEmblemPolygon(p, space, outer, false, new Color(0.035f, 0.024f, 0.031f, 0.96f));
            StrokeEmblemPolygon(p, space, outer, false, new Color(0.027f, 0.016f, 0.024f, 0.96f), 4.0f * sn);
            FillEmblemPolygon(p, space, outer, false, oFill);
            StrokeEmblemPolygon(p, space, outer, false, rim, (st.Hovered || st.Rejected ? 2.5f : st.Unlocked ? 2.0f : 1.55f) * sn);
            FillEmblemPolygon(p, space, inner, false, iFill);
            StrokeEmblemPolygon(p, space, inner, false, innerRim, 1.2f * sn);
        }

        static void DrawOkadaCoreHalf(Painter2D p, in EmblemSpace space, float sn, Vector2[] poly, bool isSteel, EmblemPartState st)
        {
            if (!st.Excluded && (st.Rejected || st.Unlocked || st.Hovered))
                DrawEmblemPolygonGlow(p, space, poly, false, st.Hovered || st.Rejected ? 1.90f : 1.50f,
                    st.Rejected ? OkRejected : (isSteel ? OkSteelGlow : OkPhantomGlow));

            Color fill, rim;
            if (st.Rejected)
            {
                fill = OkRejected;
                rim = new Color(1.00f, 0.65f, 0.64f, 1f);
            }
            else if (st.Excluded)
            {
                fill = st.Hovered ? HudTheme.Hex(0x241B22) : HudTheme.Hex(0x18141A);
                rim = new Color(0.34f, 0.23f, 0.26f, st.Hovered ? 0.80f : 0.65f);
            }
            else if (st.Unlocked)
            {
                fill = isSteel ? HudTheme.Hex(0xC92622) : HudTheme.Hex(0xB81632);
                rim = isSteel ? new Color(1.00f, 0.88f, 0.69f, 0.98f) : new Color(1.00f, 0.60f, 0.67f, 0.98f);
            }
            else if (st.Hovered)
            {
                fill = isSteel ? HudTheme.Hex(0x9E2424) : HudTheme.Hex(0x8C1830);
                rim = Color.white;
            }
            else if (st.Available)
            {
                fill = isSteel ? HudTheme.Hex(0x3B151D) : HudTheme.Hex(0x281224);
                rim = new Color(0.95f, 0.34f, 0.40f, 0.92f);
            }
            else
            {
                fill = isSteel ? HudTheme.Hex(0x281018) : HudTheme.Hex(0x160E1A);
                rim = new Color(0.84f, 0.26f, 0.31f, 0.78f);
            }

            FillEmblemPolygon(p, space, poly, false, fill);
            StrokeEmblemPolygon(p, space, poly, false, new Color(0.027f, 0.016f, 0.031f, 0.94f), 2.4f * sn);

            // Inner engraved motif: twin shadow crescents (Left) vs 4-point Sekiro deflect star (Right)
            if (!isSteel)
            {
                Color cCol = st.Excluded ? new Color(0.24f, 0.18f, 0.20f, 0.58f)
                    : (st.Unlocked || st.Hovered) ? new Color(1.00f, 0.84f, 0.87f, 0.92f)
                    : new Color(0.78f, 0.23f, 0.31f, 0.70f);
                FillEmblemPolygon(p, space, OkPhantomCrescentA, false, cCol);
                FillEmblemPolygon(p, space, OkPhantomCrescentB, false, new Color(cCol.r, cCol.g, cCol.b, cCol.a * 0.65f));
            }
            else
            {
                Color sCol = st.Excluded ? new Color(0.24f, 0.18f, 0.20f, 0.58f)
                    : (st.Unlocked || st.Hovered) ? new Color(1.00f, 0.95f, 0.81f, 0.96f)
                    : new Color(0.91f, 0.61f, 0.26f, 0.78f);
                if (!st.Excluded && (st.Unlocked || st.Hovered))
                    DrawEmblemPolygonGlow(p, space, OkSteelCoreStar, false, 1.40f, new Color(1.00f, 0.70f, 0.28f, 1f));
                FillEmblemPolygon(p, space, OkSteelCoreStar, false, sCol);
            }

            StrokeEmblemPolygon(p, space, poly, false, rim, (st.Hovered || st.Rejected ? 2.5f : st.Unlocked ? 2.0f : 1.4f) * sn);
        }
    }
}
