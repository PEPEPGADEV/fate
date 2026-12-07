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
            desc = node.Index switch
            {
                LeiHengTalents.ReloadMastery =>
                    $"Фактическое пополнение патронов перезарядкой (D) уменьшает текущее время восстановления Q, W, E и R на {LeiHengTalents.ReloadMasteryCooldownReduction:0.#} с (контр-D без пополнения не срабатывает).",
                LeiHengTalents.BeastlyInstinct =>
                    $"Увеличивает наносимый урон по целям, текущее здоровье которых больше, чем у Лэй Хэна, на {LeiHengTalents.BeastlyInstinctDamageBonusPct:0}%.",
                LeiHengTalents.LetsDance =>
                    $"Полная зарядка Q и W дополнительно увеличивает скорость рывка на {LeiHengTalents.LetsDanceDashSpeedBonusPct:0}% (каждые +10% бонусной скорости рывка дают +{LeiHengSlashDashBase.SpeedBonusDamageRatio * 10f:0.#}% урона, до +{LeiHengSlashDashBase.MaxSpeedBonusDamagePct:0}%).",
                LeiHengTalents.TheThumb =>
                    $"Даёт скидку {LeiHengTalents.TheThumbShopDiscountPct:0}% в лавке базы (включая личную реликвию: 8 000 зол.). Чёрный рынок не учитывается.",
                LeiHengTalents.BiggerWeapons =>
                    $"В барабане помещается {6 + LeiHengTalents.BiggerWeaponsBonusAmmo} патронов вместо 6; перезарядка (D) восстанавливает все {6 + LeiHengTalents.BiggerWeaponsBonusAmmo}.",
                LeiHengTalents.StaggeringStrength =>
                    $"Рывок от Q и W оглушает задетых врагов на {LeiHengTalents.StaggeringStrengthStunDuration:0.#} с.",
                LeiHengTalents.BladeDeflection =>
                    $"Удары Лэй Хэна клинком (ближние серии Q/W, рекасты Q2/W2, E, контр Capo IIII и удар R; не рывки) отражают вражеские снаряды LVL {LeiHengTalents.BladeDeflectionMaxLevel}.",
                LeiHengTalents.PowderChoke =>
                    $"Враги под эффектом Burn получают −{LeiHengTalents.PowderChokeMoveSlowPct:0}% скорости передвижения и −{LeiHengTalents.PowderChokeHealReductionPct:0}% получаемого лечения.",
                LeiHengTalents.CapoIIII =>
                    $"Во время перезарядки (D) Лэй Хэн получает защиту от прожектайлов LVL {LeiHengTalents.CapoProjectileDefenseLevel}. " +
                    $"Любая ближняя атака с уроном любого LVL (в радиусе {LeiHengTalents.CapoCounterTriggerRange:0} u) полностью обнуляется (без урона и эффектов, прерывая рывок/каст врага) и запускает контратаку Double Slash LVL {LeiHengTalents.CapoCounterCombatLevel} " +
                    $"(с быстрым дорывом, если враг дальше {LeiHengTalents.CapoCounterInstantSlashRange:0} u; пробивает щиты ниже LVL {LeiHengTalents.CapoCounterCombatLevel}): " +
                    $"2 удара со станами {LeiHengTalents.CapoCounterStunHit1:0.##} с и {LeiHengTalents.CapoCounterStunHit2:0.0#} с и отталкиванием, после чего завершает перезарядку " +
                    "(если пополнение патронов уже исчерпано талантом Lei Heng, контр-D не запускает Reload Mastery).",
                LeiHengTalents.TiantuiStarsBlade =>
                    "Перекрашивает накладываемый Тремор в Tremor - Scorch. При каждом Tremor Burst наносит доп. маг. урон " +
                    $"в зависимости от стаков Burn на цели (20 за стак) и накладывает +{LeiHengTalents.ScorchBonusBurnStacks} Burn. " +
                    "Полностью стакается с другими типами Тремора (Amplitude Entanglement).",
                LeiHengTalents.WingedTiger =>
                    "Открывает умение T (Winged Tiger): тратит 1 патрон для быстрого рывка в указанном направлении " +
                    $"(без КД, отменяет активный рывок Q/W, до {LeiHengTalents.WingedTigerMaxUses} применений до перезарядки). " +
                    $"Под Shin (心) перестаёт тратить патроны и лимит до перезарядки, получая обычный КД {LeiHengTalents.WingedTigerShinCooldown:0.#} с.",
                LeiHengTalents.UnrelentingHunt =>
                    $"F больше не ограничено 1 разом за раунд (КД {LeiHengTalents.UnrelentingHuntCooldown:0.#} с). Цель под меткой Prey видна сквозь туман войны, " +
                    $"метка не снимается развеиванием, и её можно применить на вражеского Мастера — он не сможет сбежать из боя {LeiHengTalents.PreyMasterTrapDuration:0.#} с даже без стана.",
                LeiHengTalents.LeiHengRed =>
                    $"• Inner Strength [底力] становится Extreme Strength [極力] (не уменьшается, до {LeiHengTalents.ExtremeStrengthMaxStacks} стаков, даёт +{LeiHengTalents.ExtremeStrengthMrPerStack * 100f:0.#}% маг. защиты и +{LeiHengTalents.ExtremeStrengthDashSpeedPctPerStack:0.#}% скорости рывков за стак). Вне боя {LeiHengTalents.OutOfCombatRegenDelay:0.#} с — регенерация {LeiHengTalents.OutOfCombatRegenPctPerSec:0.#}% HP/с.\n" +
                    $"• Перезарядка (D) пополняет патроны только 1× за раунд (с Capo IIII всё ещё можно нажимать D как контр, а старт с полным барабаном не тратит перезарядку раунда и не запускает Reload Mastery), но все скиллы накладывают на +{LeiHengTalents.Red1BonusTremor} больше Тремора, а Tanglecleaver (R) получает +{LeiHengTalents.Red1TanglecleaverBaseBonus:0.##}× к базовому множителю урона. Весь наносимый урон Лэй Хэна (кроме Burn) снижен на {Mathf.RoundToInt((1f - LeiHengTalents.Red1DamageFactor) * 100f)}%.\n" +
                    $"• После траты {LeiHengTalents.ShinRequiredRoundsSpent} патронов получает Shin (心) - Tiantui Star [天退星]: −{LeiHengTalents.ShinDamageReductionPct:0}% получаемого урона, {LeiHengTalents.ShinSkillLifestealPct:0}% лечения со скиллов, +{LeiHengTalents.ShinCombatLevelBonus} к уровням атак (не влияет на уровни защит) и несбиваемые станом удары Q, W, E и прыжок R (рывки Q/W сбиваются на зарядке, R — на подготовке).",
                LeiHengTalents.TiantuiStar =>
                    "• Перезарядка (D) заряжает усиленные Savage Tigermark Round (+50% скорости рывков, ×2 Burn). " +
                    "Tanglecleaver (R) тратит только 1 патрон вместо всего барабана (+1× к базе и +6 Burn с Savage), сохраняя оставшиеся пули.\n" +
                    $"• За каждый потраченный патрон Лэй Хэн получает 1 стак Overheat (−{LeiHengTalents.OverheatOutgoingPctPerStack:0}% наносимого, кроме Burn, и +{LeiHengTalents.OverheatIncomingAmpPctPerStack:0}% получаемого урона; снимается через {LeiHengTalents.OverheatOutOfCombatClearTime:0.#} с вне боя) и сокращает КД Q/W/E/R/F на {LeiHengTalents.BulletSpendCooldownReduction:0.#} с (кроме D и G). Overheat от R и комбо G начисляется уже после приземления/финишера.\n" +
                    $"• Пока есть патроны — уровни атак Лэй Хэна +{LeiHengTalents.LoadedLevelBonus}; без патронов — {LeiHengTalents.EmptyLevelPenalty} (не влияет на уровни защит).",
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
