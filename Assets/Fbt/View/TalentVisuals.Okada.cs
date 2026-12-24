using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Okada Izo's talent descriptions and custom Hitokiri emblem: two crossed Tosa katanas framed by a crimson moon
    /// crest with four cardinal gold medallions (the four original fate/balance SA attributes).
    /// </summary>
    public static partial class TalentVisual
    {
        static bool TryGetOkadaTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                OkadaTalents.KeenBlade => "Острота клинка",
                OkadaTalents.KillersStride => "Шаг убийцы",
                OkadaTalents.ReducedStep => "Лёгкий шаг",
                OkadaTalents.SwiftFlash => "Закалённый всплеск",
                OkadaTalents.DeepCut => "Глубокий разрез",
                OkadaTalents.BloodInstinct => "Кровавый инстинкт",
                OkadaTalents.ThroatMark => "Прицел на горло",
                OkadaTalents.ShimatsukenTempo => "Вихрь Симацукэна",
                OkadaTalents.FalconSwordplay => "Фехтование стремительное, как сокол",
                OkadaTalents.SkyOnThatDay => "Небо того дня",
                OkadaTalents.Contractor => "Контрактор",
                OkadaTalents.MoneyMakerDream => "Мечта наёмника",
                OkadaTalents.SwordGenius => "Бесконечный гений меча",
                OkadaTalents.HitokiriOfTosa => "Хитокири Тосы",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetOkadaDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                OkadaTalents.KeenBlade => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_portrait", "Окада Идзо")
                    .Summary($"Постоянно увеличивает Ловкость на {DescriptionBlocks.Val($"+{OkadaTalents.KeenBladeBonusAgi:0}")}.")
                    .Note("Усиливает урон всех способностей, базовых атак и клонов Окады.")
                    .ToString(),
                OkadaTalents.KillersStride => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_portrait", "Окада Идзо")
                    .Summary($"Постоянно даёт {DescriptionBlocks.Val($"+{OkadaTalents.KillersStrideBonusHp:0}")} к максимальному здоровью и {DescriptionBlocks.Val($"+{OkadaTalents.KillersStrideBonusMs:0}")} к скорости передвижения.")
                    .ToString(),
                OkadaTalents.ReducedStep => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/okada_q", "Сжатая земля")
                    .Summary($"Увеличивает дальность применения и срабатывания Q на {DescriptionBlocks.Val($"+{OkadaTalents.ReducedStepBonusQRange:0}")}, а урон — на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(OkadaTalents.ReducedStepBonusQAgiMult, "0.##")} × ЛОВ")}.")
                    .ToString(),
                OkadaTalents.SwiftFlash => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/okada_w", "Лунный финт")
                    .Summary($"Увеличивает дальность отскока W на {DescriptionBlocks.Val($"+{OkadaTalents.SwiftFlashBonusWDistance:0}")} и радиус веерного разреза на {DescriptionBlocks.Val($"+{OkadaTalents.SwiftFlashBonusWRadius:0}")}.")
                    .ToString(),
                OkadaTalents.DeepCut => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/okada_e", "Иайдо-стойка")
                    .Summary($"Увеличивает дальность иайдо-выпада E на {DescriptionBlocks.Val($"+{OkadaTalents.DeepCutBonusEDashDist:0}")}, урон на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(OkadaTalents.DeepCutBonusEAgiMult, "0.##")} × ЛОВ")} и оглушение авто-перехвата на {DescriptionBlocks.Sec(OkadaTalents.DeepCutBonusEStun, "0.##")}.")
                    .ToString(),
                OkadaTalents.BloodInstinct => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_d", "Убийца людей")
                    .Summary($"Сокращает перезарядку D на {DescriptionBlocks.Sec(OkadaTalents.BloodInstinctDCooldownReduction, "0.#")} и продлевает пассивного «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.BloodInstinctPassiveDurationBonus, "0.#")}.")
                    .ToString(),
                OkadaTalents.ThroatMark => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/okada_f", "Клещи Хитокири")
                    .Summary($"Увеличивает дальность F на {DescriptionBlocks.Val($"+{OkadaTalents.ThroatMarkBonusFRange:0}")}, радиус на {DescriptionBlocks.Val($"+{OkadaTalents.ThroatMarkBonusFRadius:0}")}, оглушение на {DescriptionBlocks.Sec(OkadaTalents.ThroatMarkBonusFStun, "0.##")} и сокращает КД на {DescriptionBlocks.Sec(OkadaTalents.ThroatMarkFCooldownReduction, "0.#")}.")
                    .ToString(),
                OkadaTalents.ShimatsukenTempo => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/okada_r", "Домен тишины")
                    .Summary($"Увеличивает радиус Домена тишины (T) на {DescriptionBlocks.Val($"+{OkadaTalents.ShimatsukenTempoBonusRRange:0}")} и добавляет {DescriptionBlocks.Guard($"+{OkadaTalents.ShimatsukenTempoBonusRDmgReduct:0}%")} к снижению входящего урона внутри зоны.")
                    .ToString(),
                OkadaTalents.FalconSwordplay => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/okada_w", "Лунный финт")
                    .AbilityIcon("E", "Hud/okada_e", "Иайдо-стойка")
                    .AbilityIcon("F", "Hud/okada_f", "Клещи Хитокири")
                    .AbilityIcon("T", "Hud/okada_r", "Домен тишины")
                    .Summary("Резко усиливает масштабирование урона от Ловкости у ключевых приёмов стиля Симацукэн.")
                    .TalentPoints("yellow", "СТРЕМИТЕЛЬНОЕ ФЕХТОВАНИЕ", "Hud/okada_w",
                        $"Лунный финт (W): +{DescriptionBlocks.Num(OkadaTalents.FalconBonusWAgiMult, "0.##")} × ЛОВ к урону разреза.",
                        $"Иайдо-стойка (E) и Клещи (F): +{DescriptionBlocks.Num(OkadaTalents.FalconBonusEAgiMult, "0.##")} × ЛОВ к урону.",
                        $"Домен тишины (T): +{DescriptionBlocks.Num(OkadaTalents.FalconBonusRStrikeAgiMult, "0.##")} × ЛОВ к каждому разрезу домена и +{DescriptionBlocks.Num(OkadaTalents.FalconBonusRLastAgiMult, "0.##")} × ЛОВ к финальному выныриванию.")
                    .Note("Не влияет на комбо G «Симацукэн: Затишье».")
                    .ToString(),
                OkadaTalents.SkyOnThatDay => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_d", "Убийца людей")
                    .Summary("Пассивное срабатывание «Убийцы людей» после гибели врага превращает Окаду в неудержимого преследователя.")
                    .TalentPoints("yellow", "НЕБО ТОГО ДНЯ", "Hud/okada_d",
                        "Мгновенно сбрасывает перезарядку D, Q и W.",
                        $"Восстанавливает {OkadaTalents.SkyHealMaxHpFraction * 100f:0}% от максимального здоровья.",
                        $"Раскрывает всех вражеских героев в радиусе {OkadaTalents.SkyVisionRadius:0} на {DescriptionBlocks.Sec(OkadaTalents.SkyVisionDuration, "0.#")}.")
                    .Note("Срабатывает только при пассивном запуске D от убийства или смерти врага рядом.")
                    .ToString(),
                OkadaTalents.Contractor => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_d", "Убийца людей")
                    .AbilityIcon("F", "Hud/okada_f", "Клещи Хитокири")
                    .Summary("Расширяет окно «Убийцы людей» и позволяет начинать дуэль с усиленной формой сразу с Клещей Хитокири.")
                    .TalentPoints("yellow", "КОНТРАКТОР", "Hud/okada_f",
                        $"Активная длительность «Убийцы людей» (D) увеличена на +{DescriptionBlocks.Sec(OkadaTalents.ContractorActiveDurationBonus, "0.#")}.",
                        $"Радиус пассивного срабатывания D от гибели врага рядом увеличен на +{OkadaTalents.ContractorPassiveRadiusBonus:0}.",
                        $"Применение «Клещей Хитокири» (F) сразу даёт Окаде «Убийцу людей» на {DescriptionBlocks.Sec(OkadaTalents.ContractorFMarkManslayerDuration, "0.#")}.")
                    .ToString(),
                OkadaTalents.MoneyMakerDream => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/okada_q", "Сжатая земля")
                    .AbilityIcon("D", "Hud/okada_d", "Пассивная часть")
                    .Summary("Ускоряет экономику и артефакты наёмника, а «Сжатая земля» надёжнее удерживает цель на месте.")
                    .TalentPoints("yellow", "МЕЧТА НАЁМНИКА", "Hud/okada_q",
                        $"Окада получает +{OkadaTalents.MoneyMakerGoldBonusFraction * 100f:0}% дополнительного золота за убийства и помощь.",
                        $"Перезарядка всех предметов Окады сокращена на {OkadaTalents.MoneyMakerItemCdrPercent:0}%.",
                        $"Попадание Q накладывает обездвиживание на {DescriptionBlocks.Sec(OkadaKvSafe(OkadaQ.Name, "sa_debuff_duration", 0.65f), "0.##")}.")
                    .ToString(),
                OkadaTalents.SwordGenius => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/okada_q", "Клоны Q / E / F")
                    .AbilityIcon("W", "Hud/okada_w", "Лунный финт")
                    .AbilityIcon("R", "Hud/okada_r", "Симацукэн: Подражание")
                    .Summary("Превращает призрачные копии и украденные приёмы Симацукэн в основную ударную силу.")
                    .TalentPoints("red", "БЕСКОНЕЧНЫЙ ГЕНИЙ МЕЧА", "Hud/okada_q",
                        $"Q и F призывают дополнительных фантомов даже без активного «Убийцы людей»; под D получают +{OkadaTalents.SwordGeniusManslayerCloneBonusFraction * 100f:0}% урона и +1 LVL.",
                        $"Попадание W по вражескому герою под действием «Убийцы людей» сокращает перезарядку Q, E и F на {DescriptionBlocks.Sec(OkadaTalents.SwordGeniusWRefundSeconds, "0.#")}.",
                        $"Украденные приёмы «Симацукэн: Подражание» (R) наносят +{OkadaTalents.SwordGeniusShimatsukenBonusFraction * 100f:0}% урона и всегда усилены клонами.")
                    .Note("Взаимоисключим с талантом «Хитокири Тосы». Не усиливает комбо G.")
                    .ToString(),
                OkadaTalents.HitokiriOfTosa => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/okada_d", "Убийца людей")
                    .AbilityIcon("E", "Hud/okada_e", "Иайдо-стойка")
                    .AbilityIcon("R", "Hud/okada_r", "Симацукэн: Подражание")
                    .AbilityIcon("T", "Hud/okada_r", "Домен тишины")
                    .Summary("Доводит парирование, иайдо-казнь и финал «Домена тишины» до смертельного совершенства.")
                    .TalentPoints("red", "ХИТОКИРИ ТОСЫ", "Hud/okada_r",
                        $"«Убийца людей» (D) нельзя развеять; даёт +{OkadaTalents.HitokiriManslayerBonusAgi:0} Ловкости, +{OkadaTalents.HitokiriManslayerBonusMs:0} к скорости и +{DescriptionBlocks.Sec(OkadaTalents.HitokiriParryDurationBonus, "0.##")} к окну парирования.",
                        "Украденный приём «Симацукэн: Подражание» (R), а также E и T под D получают +1 LVL (до LVL 3).",
                        "Повторное нажатие T во время Домена тишины мгновенно выныривает за спиной врага с финальным взрывом.",
                        $"Оглушённые или обездвиженные враги получают +{OkadaTalents.HitokiriPreyDamageAmpFraction * 100f:0}% урона от Окады.")
                    .Note("Взаимоисключим с талантом «Бесконечный гений меча». Не усиливает комбо G.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }

        static float OkadaKvSafe(string key, string field, float fallback) =>
            HeroData.HasAbility(key) ? Kv1.Float(HeroData.Ability(key), "AbilityValues." + field, fallback) : fallback;

        // --- Crossed Tosa Katanas & Crimson Moon Crest Emblem ---

        const float OkAspect = 1.08f;

        // Katana A runs bottom-left hilt (Red 12) -> crossing (0.50, 0.50) -> top-right kissaki (White 4).
        // Katana B is the exact X-mirror (mirrorX = true): bottom-right hilt (Red 13) -> top-left kissaki (White 0).
        static readonly Vector2 OkStart = new Vector2(0.165f, 0.895f);
        static readonly Vector2 OkEnd = new Vector2(0.815f, 0.145f);

        static Vector2 OkBladePoint(float u, float t)
        {
            // Smooth slight sori curve bowing gently outward toward top-left along Katana A.
            Vector2 dir = OkEnd - OkStart;
            float len = dir.magnitude;
            Vector2 fwd = dir / Mathf.Max(1e-4f, len);
            Vector2 perp = new Vector2(-fwd.y, fwd.x); // points toward top-left (blade back/edge normal)
            float sori = 0.016f * 4f * u * (1f - u);
            Vector2 spine = OkStart + dir * u + perp * sori;
            return spine + perp * t;
        }

        static Vector2[] OkBladeSegment(float u0, float u1, float halfW0, float halfW1, bool isTip = false)
        {
            const float gap = 0.0045f;
            u0 += gap;
            u1 -= gap;
            if (isTip)
            {
                float shoulder = Mathf.Lerp(u0, u1, 0.68f);
                return new[]
                {
                    OkBladePoint(u0, -halfW0),
                    OkBladePoint(shoulder, -halfW1 * 0.92f),
                    OkBladePoint(u1, -halfW1 * 0.20f),
                    OkBladePoint(u1 - 0.018f, halfW1 * 0.72f),
                    OkBladePoint(shoulder, halfW1),
                    OkBladePoint(u0, halfW0),
                };
            }
            return new[]
            {
                OkBladePoint(u0, -halfW0),
                OkBladePoint(u1, -halfW1),
                OkBladePoint(u1, halfW1),
                OkBladePoint(u0, halfW0),
            };
        }

        static Vector2[] OkDiamondPoly(Vector2 c, float rx, float ry) => new[]
        {
            new Vector2(c.x, c.y - ry),
            new Vector2(c.x + rx, c.y),
            new Vector2(c.x, c.y + ry),
            new Vector2(c.x - rx, c.y),
        };

        // Blade cells along Katana A (mirrorX=false) and Katana B (mirrorX=true).
        static readonly int[] OkKatanaANodes =
        {
            OkadaTalents.SwiftFlash,
            OkadaTalents.ThroatMark,
            OkadaTalents.BloodInstinct,
            OkadaTalents.DeepCut,
        };
        static readonly int[] OkKatanaBNodes =
        {
            OkadaTalents.ShimatsukenTempo,
            OkadaTalents.ReducedStep,
            OkadaTalents.KillersStride,
            OkadaTalents.KeenBlade,
        };

        static readonly Vector2[][] OkBladeCells =
        {
            OkBladeSegment(0.255f, 0.440f, 0.029f, 0.028f),
            OkBladeSegment(0.555f, 0.675f, 0.027f, 0.026f),
            OkBladeSegment(0.675f, 0.805f, 0.026f, 0.025f),
            OkBladeSegment(0.805f, 0.990f, 0.025f, 0.022f, isTip: true),
        };

        static readonly Vector2[][] OkBladeEdges =
        {
            OkBladeSegment(0.255f, 0.440f, 0.002f, 0.028f),
            OkBladeSegment(0.555f, 0.675f, 0.002f, 0.026f),
            OkBladeSegment(0.675f, 0.805f, 0.002f, 0.025f),
            OkBladeSegment(0.805f, 0.990f, 0.002f, 0.022f, isTip: true),
        };

        static readonly Vector2[] OkWholeBladeBed = OkBladeSegment(0.240f, 0.996f, 0.033f, 0.027f, isTip: true);
        static readonly Vector2[] OkHiltGrip = OkBladeSegment(0.015f, 0.215f, 0.024f, 0.025f);
        static readonly Vector2[] OkHiltPommel = OkBladeSegment(0.000f, 0.026f, 0.028f, 0.028f);
        static readonly Vector2[] OkHiltTsuba = OkBladeSegment(0.215f, 0.250f, 0.068f, 0.068f);
        static readonly Vector2[] OkHiltHitZone = OkBladeSegment(-0.010f, 0.258f, 0.055f, 0.068f);

        static readonly Vector2[] OkCrossStrip =
        {
            OkBladePoint(0.435f, 0f),
            OkBladePoint(0.560f, 0f),
        };

        static readonly int[] OkYellowNodes =
        {
            OkadaTalents.FalconSwordplay,
            OkadaTalents.SkyOnThatDay,
            OkadaTalents.Contractor,
            OkadaTalents.MoneyMakerDream,
        };

        static readonly Vector2[] OkYellowCenters =
        {
            new Vector2(0.500f, 0.165f),
            new Vector2(0.195f, 0.500f),
            new Vector2(0.805f, 0.500f),
            new Vector2(0.500f, 0.785f),
        };

        static readonly Vector2[][] OkYellowPolys =
        {
            OkDiamondPoly(OkYellowCenters[0], 0.072f, 0.076f),
            OkDiamondPoly(OkYellowCenters[1], 0.076f, 0.072f),
            OkDiamondPoly(OkYellowCenters[2], 0.076f, 0.072f),
            OkDiamondPoly(OkYellowCenters[3], 0.072f, 0.076f),
        };

        static readonly Vector2[][] OkYellowInnerPolys =
        {
            OkDiamondPoly(OkYellowCenters[0], 0.044f, 0.047f),
            OkDiamondPoly(OkYellowCenters[1], 0.047f, 0.044f),
            OkDiamondPoly(OkYellowCenters[2], 0.047f, 0.044f),
            OkDiamondPoly(OkYellowCenters[3], 0.044f, 0.047f),
        };

        static readonly EmblemConduit[] OkConduits =
        {
            // Katana A spine (bottom-left red -> whites up-right)
            new EmblemConduit(OkadaTalents.SwordGenius, OkadaTalents.SwiftFlash, new[] { new Vector2(0.235f, 0.815f), new Vector2(0.345f, 0.645f) }),
            new EmblemConduit(OkadaTalents.SwiftFlash, OkadaTalents.ThroatMark, new[] { new Vector2(0.345f, 0.645f), new Vector2(0.500f, 0.500f), new Vector2(0.565f, 0.435f) }),
            new EmblemConduit(OkadaTalents.ThroatMark, OkadaTalents.BloodInstinct, new[] { new Vector2(0.565f, 0.435f), new Vector2(0.645f, 0.335f) }),
            new EmblemConduit(OkadaTalents.BloodInstinct, OkadaTalents.DeepCut, new[] { new Vector2(0.645f, 0.335f), new Vector2(0.750f, 0.220f) }),
            // Katana B spine (bottom-right red -> whites up-left)
            new EmblemConduit(OkadaTalents.HitokiriOfTosa, OkadaTalents.ShimatsukenTempo, new[] { new Vector2(0.765f, 0.815f), new Vector2(0.655f, 0.645f) }),
            new EmblemConduit(OkadaTalents.ShimatsukenTempo, OkadaTalents.ReducedStep, new[] { new Vector2(0.655f, 0.645f), new Vector2(0.500f, 0.500f), new Vector2(0.435f, 0.435f) }),
            new EmblemConduit(OkadaTalents.ReducedStep, OkadaTalents.KillersStride, new[] { new Vector2(0.435f, 0.435f), new Vector2(0.355f, 0.335f) }),
            new EmblemConduit(OkadaTalents.KillersStride, OkadaTalents.KeenBlade, new[] { new Vector2(0.355f, 0.335f), new Vector2(0.250f, 0.220f) }),
            // Moon ring arcs linking the 4 SA Yellow medallions
            new EmblemConduit(OkadaTalents.FalconSwordplay, OkadaTalents.SkyOnThatDay, new[] { OkYellowCenters[0], new Vector2(0.295f, 0.285f), OkYellowCenters[1] }),
            new EmblemConduit(OkadaTalents.FalconSwordplay, OkadaTalents.Contractor, new[] { OkYellowCenters[0], new Vector2(0.705f, 0.285f), OkYellowCenters[2] }),
            new EmblemConduit(OkadaTalents.SkyOnThatDay, OkadaTalents.MoneyMakerDream, new[] { OkYellowCenters[1], new Vector2(0.305f, 0.695f), OkYellowCenters[3] }),
            new EmblemConduit(OkadaTalents.Contractor, OkadaTalents.MoneyMakerDream, new[] { OkYellowCenters[2], new Vector2(0.695f, 0.695f), OkYellowCenters[3] }),
        };

        static readonly Color OkCrimsonGlow = HudTheme.Hex(0xB81420);
        static readonly Color OkBloodInk = HudTheme.Hex(0x4E0910);
        static readonly Color OkSteelBed = HudTheme.Hex(0x161922);
        static readonly Color OkSteelIdle = HudTheme.Hex(0x4E5768);
        static readonly Color OkSteelEdgeIdle = HudTheme.Hex(0x9BA6BA);
        static readonly Color OkSteelHover = HudTheme.Hex(0x92A1BC);
        static readonly Color OkSteelLit = HudTheme.Hex(0xD8E2F2);
        static readonly Color OkGoldIdle = HudTheme.Hex(0x8A631D);
        static readonly Color OkGoldHover = HudTheme.Hex(0xD49D34);
        static readonly Color OkGoldLit = HudTheme.Hex(0xF5BE42);
        static readonly Color OkRedIdle = HudTheme.Hex(0x6D161E);
        static readonly Color OkRedHover = HudTheme.Hex(0xBA2835);
        static readonly Color OkRedLit = HudTheme.Hex(0xE2323F);
        static readonly Color OkBrass = HudTheme.Hex(0xC9A05B);
        static readonly Color OkExcluded = HudTheme.Hex(0x2A2327);
        static readonly Color OkRejected = new Color(0.88f, 0.20f, 0.24f, 1f);

        static EmblemSpace OkadaSpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.94f, stageW * 0.94f / OkAspect);
            return new EmblemSpace(stageW, stageH, unit * OkAspect, unit, 0.50f, 414f);
        }

        static int HitTestOkadaEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = OkadaSpace(rect.width, rect.height).Unmap(localPos);

            for (int i = 0; i < OkYellowNodes.Length; i++)
                if (PointInPolygonOrNear(p, OkYellowPolys[i], false, 0.012f, OkAspect))
                    return OkYellowNodes[i];

            for (int pass = 0; pass < 2; pass++)
            {
                float margin = pass == 0 ? 0f : 0.016f;
                for (int i = 0; i < OkKatanaBNodes.Length; i++)
                    if (PointInPolygonOrNear(p, OkBladeCells[i], true, margin, OkAspect))
                        return OkKatanaBNodes[i];
                for (int i = 0; i < OkKatanaANodes.Length; i++)
                    if (PointInPolygonOrNear(p, OkBladeCells[i], false, margin, OkAspect))
                        return OkKatanaANodes[i];
                if (PointInPolygonOrNear(p, OkHiltHitZone, true, margin, OkAspect))
                    return OkadaTalents.HitokiriOfTosa;
                if (PointInPolygonOrNear(p, OkHiltHitZone, false, margin, OkAspect))
                    return OkadaTalents.SwordGenius;
            }

            return HitTestNearestAnchor(p, TalentCatalog.OkadaTree, 0.062f, OkAspect);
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

            // 1. Crimson Moon backdrop ring (Tosa Hitokiri crest)
            Vector2 center = space.Map(0.500f, 0.485f);
            float moonR = 0.315f * space.ScaleY;
            p.strokeColor = new Color(OkCrimsonGlow.r, OkCrimsonGlow.g, OkCrimsonGlow.b, 0.14f);
            p.lineWidth = 22f * sn;
            p.BeginPath();
            p.Arc(center, moonR, 0f, 360f);
            p.Stroke();

            p.strokeColor = new Color(OkBloodInk.r, OkBloodInk.g, OkBloodInk.b, 0.72f);
            p.lineWidth = 7.5f * sn;
            p.BeginPath();
            p.Arc(center, moonR, 0f, 360f);
            p.Stroke();

            p.strokeColor = new Color(OkCrimsonGlow.r, OkCrimsonGlow.g, OkCrimsonGlow.b, 0.58f);
            p.lineWidth = 2.0f * sn;
            p.BeginPath();
            p.Arc(center, moonR, 0f, 360f);
            p.Stroke();

            // Subtle inner dark circle behind crossing
            p.fillColor = new Color(0.06f, 0.03f, 0.04f, 0.55f);
            p.BeginPath();
            p.Arc(center, moonR * 0.42f, 0f, 360f);
            p.Fill();

            // 2. Katana A (underneath, bottom-left -> top-right)
            DrawOkadaKatana(p, space, mirrorX: false, OkKatanaANodes, OkadaTalents.SwordGenius, states);

            // Dark crimson separator under crossing so Katana B cleanly overlaps Katana A
            StrokeEmblemPath(p, space, OkCrossStrip, true, new Color(0.05f, 0.02f, 0.03f, 0.95f), 26f * sn);

            // 3. Katana B (on top, bottom-right -> top-left)
            DrawOkadaKatana(p, space, mirrorX: true, OkKatanaBNodes, OkadaTalents.HitokiriOfTosa, states);

            // 4. Four cardinal Yellow SA crest medallions
            for (int i = 0; i < OkYellowNodes.Length; i++)
            {
                var st = states[OkYellowNodes[i]];
                if (st.Unlocked || st.Hovered)
                    DrawEmblemPolygonGlow(p, space, OkYellowPolys[i], false, st.Hovered ? 1.25f : 0.85f, OkGoldLit);

                Color fill = st.Rejected ? OkRejected
                    : st.Excluded ? OkExcluded
                    : st.Unlocked ? OkGoldLit
                    : st.Hovered ? OkGoldHover
                    : OkGoldIdle;
                Color inner = st.Unlocked ? new Color(1.00f, 0.94f, 0.68f, 0.92f)
                    : st.Hovered ? new Color(0.98f, 0.86f, 0.50f, 0.85f)
                    : new Color(0.28f, 0.19f, 0.07f, 0.88f);
                Color rim = st.Hovered ? Color.white
                    : st.Unlocked ? new Color(1.00f, 0.95f, 0.72f, 0.96f)
                    : st.Available ? new Color(0.96f, 0.76f, 0.34f, 0.90f)
                    : new Color(0.68f, 0.52f, 0.24f, 0.55f);

                FillEmblemPolygon(p, space, OkYellowPolys[i], false, OkSteelBed);
                FillEmblemPolygon(p, space, OkYellowPolys[i], false, fill);
                FillEmblemPolygon(p, space, OkYellowInnerPolys[i], false, inner);
                StrokeEmblemPolygon(p, space, OkYellowPolys[i], false, rim, (st.Hovered ? 2.4f : 1.7f) * sn);
            }

            // 5. Lit conduits & gem markers
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.Okada, OkConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
                DrawEmblemGemMarkers(p, space, Loadouts.Okada, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.86f);
            }
        }

        static void DrawOkadaKatana(
            Painter2D p, in EmblemSpace space, bool mirrorX,
            int[] bladeNodes, int redNode, EmblemPartState[] states)
        {
            float sn = space.ScaleNorm;
            var hiltState = states[redNode];

            // Outer blade bed
            FillEmblemPolygon(p, space, OkWholeBladeBed, mirrorX, OkSteelBed);

            // Blade cells (4 White nodes)
            for (int i = 0; i < bladeNodes.Length; i++)
            {
                var st = states[bladeNodes[i]];
                if (st.Unlocked || st.Hovered)
                    DrawEmblemPolygonGlow(p, space, OkBladeCells[i], mirrorX, st.Hovered ? 1.1f : 0.75f, new Color(0.88f, 0.93f, 1f, 1f));

                Color body = st.Rejected ? OkRejected
                    : st.Excluded ? OkExcluded
                    : st.Unlocked ? OkSteelLit
                    : st.Hovered ? OkSteelHover
                    : OkSteelIdle;
                Color edge = st.Unlocked ? Color.white
                    : st.Hovered ? new Color(0.95f, 0.97f, 1.00f, 0.92f)
                    : OkSteelEdgeIdle;
                Color rim = st.Hovered ? Color.white
                    : st.Unlocked ? new Color(0.98f, 0.99f, 1.00f, 0.95f)
                    : st.Available ? new Color(0.82f, 0.88f, 0.96f, 0.82f)
                    : new Color(0.45f, 0.50f, 0.60f, 0.55f);

                FillEmblemPolygon(p, space, OkBladeCells[i], mirrorX, body);
                FillEmblemPolygon(p, space, OkBladeEdges[i], mirrorX, new Color(edge.r, edge.g, edge.b, st.Unlocked ? 0.55f : 0.32f));
                StrokeEmblemPolygon(p, space, OkBladeCells[i], mirrorX, rim, (st.Hovered ? 2.2f : 1.4f) * sn);
            }

            // Hilt (Red capstone)
            if (hiltState.Unlocked || hiltState.Hovered)
                DrawEmblemPolygonGlow(p, space, OkHiltHitZone, mirrorX, hiltState.Hovered ? 1.35f : 0.95f, OkRedLit);

            Color hiltFill = hiltState.Rejected ? OkRejected
                : hiltState.Excluded ? OkExcluded
                : hiltState.Unlocked ? OkRedLit
                : hiltState.Hovered ? OkRedHover
                : OkRedIdle;
            Color hiltRim = hiltState.Hovered ? Color.white
                : hiltState.Unlocked ? new Color(1.00f, 0.68f, 0.70f, 0.98f)
                : hiltState.Available ? new Color(0.96f, 0.38f, 0.42f, 0.92f)
                : new Color(0.55f, 0.22f, 0.26f, 0.62f);

            FillEmblemPolygon(p, space, OkHiltGrip, mirrorX, hiltFill);
            StrokeEmblemPolygon(p, space, OkHiltGrip, mirrorX, hiltRim, (hiltState.Hovered ? 2.3f : 1.6f) * sn);

            // Pommel cap & brass tsuba guard
            Color guardCol = hiltState.Excluded ? new Color(0.32f, 0.28f, 0.24f, 0.85f)
                : hiltState.Unlocked ? new Color(1.00f, 0.86f, 0.52f, 1f)
                : OkBrass;
            FillEmblemPolygon(p, space, OkHiltPommel, mirrorX, guardCol);
            FillEmblemPolygon(p, space, OkHiltTsuba, mirrorX, guardCol);
            StrokeEmblemPolygon(p, space, OkHiltTsuba, mirrorX, hiltRim, 1.4f * sn);
        }
    }
}
