using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen talent node indices and synchronization hooks for <see cref="TalentCatalog"/>.
    /// </summary>
    public static class LiShuwenTalents
    {
        // White talents (0..7)
        /// <summary>+12 Strength (persists through passive break).</summary>
        public const int IronFist = 0;
        /// <summary>+300 Max Health (persists through passive break).</summary>
        public const int TemperedBody = 1;
        /// <summary>+1.0 x STR damage and +0.35s stun when slamming an enemy into an obstacle (Q/W/E &amp; TwinBarge sandwich).</summary>
        public const int WallCrusher = 2;
        /// <summary>-6s T cooldown and +0.72 x (STR + AGI) total T damage.</summary>
        public const int OneInchPower = 3;
        /// <summary>+12 Agility and +25 Move Speed (persists through passive break).</summary>
        public const int SwiftStep = 4;
        /// <summary>-2.5s Q and E cooldowns and +100 E dash distance.</summary>
        public const int RelentlessAdvance = 5;
        /// <summary>-2s W cooldown, +50 W and R cast range, and +0.21 x AGI per R strike.</summary>
        public const int CloseQuarters = 6;
        /// <summary>+2s D shred duration, +15% Harmony gain in Meditation, and +15% Destruction gain from damage dealt.</summary>
        public const int YinYangFlow = 7;

        // Yellow talents (8..11)
        /// <summary>Transforms W into 3 rapid strikes (like R Phase 1) followed by a powerful two-handed palm finisher (ktp).</summary>
        public const int FlurryOfStrikes = 8;
        /// <summary>Casting E spawns an opposite-side shadow clone that dashes back toward Li Shuwen, sandwiching enemies as an obstacle wall-slam.</summary>
        public const int TwinBarge = 9;
        /// <summary>During R strikes, only direct unit-targeted spells can hit Li Shuwen, and each landed strike flips the victim's screen (disorienting them).</summary>
        public const int PhantomAssault = 10;
        /// <summary>Q dashes through buildings; Q2 mark cannot be removed by dispels and reveals the marked enemy.</summary>
        public const int GhostLunge = 11;

        // Red talents (12..13)
        /// <summary>Replaces Meditation HP regen with Attack-Move dashes costing 25 Destruction, sets all skills to LVL 1, makes skill damage Pure, and doubles backstab skill damage.</summary>
        public const int LethalShadow = 12;
        /// <summary>Unlocks F counter; empowers Meditation (+0.5s/s cooldown recovery on non-combo skills, 1.5 stats &amp; 1% MR shred per tick); splits base W, E, Q, and Q2 into 3 damage ticks for the same total damage.</summary>
        public const int GrandmasterFlow = 13;

        // White talent tuning constants
        public const float IronFistStrengthBonus = 12f;
        public const float TemperedBodyMaxHealthBonus = 300f;
        public const float WallCrusherDamageBonus = 1.0f;
        public const float WallCrusherStunBonus = 0.35f;
        public const float OneInchCooldownReduction = 6f;
        public const float OneInchDamageBonus = 0.72f;
        public const float SwiftStepAgilityBonus = 12f;
        public const float SwiftStepMoveSpeedBonus = 25f;
        public const float RelentlessCooldownReduction = 2.5f;
        public const float RelentlessEDashBonus = 100f;
        public const float CloseQuartersWCooldownReduction = 2f;
        public const float CloseQuartersCastRangeBonus = 50f;
        public const float CloseQuartersRStrikeDamageBonus = 0.21f;
        public const float YinYangFlowShredDurationBonus = 2f;
        public const float YinYangFlowResourceGainPercent = 15f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.LiShuwen && unit.HasTalent(index);

        public static bool HasIronFist(Unit unit) => Has(unit, IronFist);
        public static bool HasTemperedBody(Unit unit) => Has(unit, TemperedBody);
        public static bool HasWallCrusher(Unit unit) => Has(unit, WallCrusher);
        public static bool HasOneInchPower(Unit unit) => Has(unit, OneInchPower);
        public static bool HasSwiftStep(Unit unit) => Has(unit, SwiftStep);
        public static bool HasRelentlessAdvance(Unit unit) => Has(unit, RelentlessAdvance);
        public static bool HasCloseQuarters(Unit unit) => Has(unit, CloseQuarters);
        public static bool HasYinYangFlow(Unit unit) => Has(unit, YinYangFlow);

        public static bool HasFlurryOfStrikes(Unit unit) => Has(unit, FlurryOfStrikes);
        public static bool HasTwinBarge(Unit unit) => Has(unit, TwinBarge);
        public static bool HasPhantomAssault(Unit unit) => Has(unit, PhantomAssault);
        public static bool HasGhostLunge(Unit unit) => Has(unit, GhostLunge);
        public static bool HasLethalShadow(Unit unit) => Has(unit, LethalShadow);
        public static bool HasGrandmasterFlow(Unit unit) => Has(unit, GrandmasterFlow);

        public static float EffectiveReducedCooldown(Unit caster, float baseCooldown, float reduction)
        {
            float cd = reduction > 0f ? Math.Max(0.5f, baseCooldown - reduction) : baseCooldown;
            return caster != null ? cd * caster.CooldownMultiplier : cd;
        }

        public static float EffectiveWallDamageMultiplier(Unit caster, float baseMultiplier) =>
            baseMultiplier > 0f && HasWallCrusher(caster) ? baseMultiplier + WallCrusherDamageBonus : baseMultiplier;

        public static float EffectiveWallStunDuration(Unit caster, float baseDuration) =>
            baseDuration > 0f && HasWallCrusher(caster) ? baseDuration + WallCrusherStunBonus : baseDuration;

        public static int EffectiveSkillLevel(Unit caster, int baseLevel) =>
            baseLevel <= 0 ? 0
            : (HasLethalShadow(caster) ? TrainingDummyState.ApplyLevelMode(caster, 1) : Simulation.BoostCombatLevel(caster, baseLevel));

        public static DamageKind SkillDamageKind(Unit caster) =>
            HasLethalShadow(caster) ? DamageKind.Pure : DamageKind.Magical;

        /// <summary>True when <paramref name="caster"/> (or <paramref name="attackOrigin"/>) strikes <paramref name="target"/> from behind.</summary>
        public static bool IsBackstab(Unit caster, Unit target, Vector2? attackOrigin = null)
        {
            if (caster == null || target == null) return false;
            var victimForward = Simulation.SafeForward(target);
            var origin = attackOrigin ?? caster.Position;
            var toAttacker = origin - target.Position;
            if (toAttacker.LengthSquared() > 1e-4f)
                return Vector2.Dot(victimForward, Vector2.Normalize(toAttacker)) < -1e-4f;
            return Vector2.Dot(victimForward, Simulation.SafeForward(caster)) > 1e-4f;
        }

        internal static float EstimateSkillDamage(Simulation sim, Unit caster, Unit target, float rawAmount,
            Vector2? attackOrigin = null, bool allowBackstab = true)
        {
            bool red1 = HasLethalShadow(caster);
            if (red1 && allowBackstab && IsBackstab(caster, target, attackOrigin)) rawAmount *= 2f;
            return sim.EstimateHitDamage(caster, target, rawAmount, magical: !red1);
        }

        internal static float DealSkillDamage(Simulation sim, Unit caster, Unit target, float rawAmount,
            out bool landedHit, bool isDirect = true, Vector2? attackOrigin = null,
            bool multiTickOnRed2 = false, bool breaksInvisibility = true, bool allowBackstab = true,
            Ability sourceAbility = null)
        {
            bool red1 = HasLethalShadow(caster);
            if (red1 && allowBackstab && IsBackstab(caster, target, attackOrigin)) rawAmount *= 2f;

            if (!red1 && multiTickOnRed2 && HasGrandmasterFlow(caster))
            {
                var d = LiShuwenD.Of(caster);
                int ticks = Math.Max(1, d?.Red2MultiHitTicks ?? 3);
                float tickRaw = rawAmount / ticks;
                float totalDealt = 0f;
                for (int i = 0; i < ticks; i++)
                {
                    if (target == null || !target.IsAlive) break;
                    float tickDealt = sim.ApplyMagicalDamage(caster, target, tickRaw, isDirect: isDirect, breaksInvisibility: breaksInvisibility);
                    if (tickDealt > 0f)
                        d?.OnSkillDamageDealt(sim, caster, target, tickDealt, sourceAbility);
                    if (i == 0 && sim.IsAuthority && tickDealt <= 0f)
                        break;
                    totalDealt += tickDealt;
                }
                landedHit = sim.IsAuthority
                    ? totalDealt > 0f
                    : rawAmount > 0f && sim.CanAffect(caster, target, isDirect) && !sim.WasHitCountered(caster, target, 0f);
                return totalDealt;
            }

            float dealt = red1
                ? sim.ApplyDamage(caster, target, rawAmount, isDirect: isDirect, breaksInvisibility: breaksInvisibility)
                : sim.ApplyMagicalDamage(caster, target, rawAmount, isDirect: isDirect, breaksInvisibility: breaksInvisibility);
            if (dealt > 0f)
                LiShuwenD.Of(caster)?.OnSkillDamageDealt(sim, caster, target, dealt, sourceAbility);
            landedHit = sim.IsAuthority
                ? dealt > 0f
                : rawAmount > 0f && sim.CanAffect(caster, target, isDirect) && !sim.WasHitCountered(caster, target, 0f);
            return dealt;
        }

        internal static float DealSkillDamage(Simulation sim, Unit caster, Unit target, float rawAmount,
            bool isDirect = true, Vector2? attackOrigin = null, bool multiTickOnRed2 = false,
            bool breaksInvisibility = true, bool allowBackstab = true, Ability sourceAbility = null) =>
            DealSkillDamage(sim, caster, target, rawAmount, out _, isDirect, attackOrigin, multiTickOnRed2, breaksInvisibility, allowBackstab, sourceAbility);

        public static float KnockbackDistanceMultiplier(Unit caster, Unit target)
        {
            var d = LiShuwenD.Of(caster);
            float baseMult = d != null ? d.KnockbackBaseMultiplier : 0.65f;
            if (HasLethalShadow(caster)) return Math.Max(0.1f, baseMult);
            float perStack = d != null ? d.KnockbackDistancePerStack : 0.03f;
            int stacks = target != null ? (LiShuwenShredModifier.Of(target)?.Stacks ?? 0) : 0;
            return Math.Max(0.1f, baseMult + stacks * perStack);
        }

        public static float KnockbackSpeedMultiplier(Unit caster, Unit target)
        {
            var d = LiShuwenD.Of(caster);
            float baseMult = d != null ? d.KnockbackBaseMultiplier : 0.65f;
            if (HasLethalShadow(caster)) return Math.Max(0.1f, baseMult);
            float perStack = d != null ? d.KnockbackSpeedPerStack : 0.035f;
            int stacks = target != null ? (LiShuwenShredModifier.Of(target)?.Stacks ?? 0) : 0;
            return Math.Max(0.1f, baseMult + stacks * perStack);
        }

        public static void ScaleKnockback(Unit caster, Unit target, float baseDistance, float baseDuration,
            out float distance, out float duration)
        {
            if (baseDistance <= 0f || baseDuration <= 0f)
            {
                distance = 0f;
                duration = 0f;
                return;
            }
            float distMult = KnockbackDistanceMultiplier(caster, target);
            float speedMult = KnockbackSpeedMultiplier(caster, target);
            distance = baseDistance * distMult;
            float baseSpeed = baseDistance / baseDuration;
            duration = Math.Max(Simulation.TickDt, distance / (baseSpeed * speedMult));
        }

        internal static void ApplyScaledKnockback(Simulation sim, Unit target, Unit caster, Vector2 direction,
            float baseDistance, float baseDuration, float height = 0f, bool isDirect = true, Ability source = null,
            bool passThroughTerrain = false)
        {
            ScaleKnockback(caster, target, baseDistance, baseDuration, out float dist, out float dur);
            if (dist > 0f && dur > 0f)
                sim.ApplyKnockback(target, caster, direction, dist, dur, height, isDirect, source, passThroughTerrain);
        }

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.LiShuwen) return;
            if (!HasFlurryOfStrikes(hero))
                LiShuwenW.Of(hero)?.CancelActive(sim, hero);
            if (!HasTwinBarge(hero))
                LiShuwenE.Of(hero)?.CancelClone();
            if (!HasGrandmasterFlow(hero))
            {
                LiShuwenF.Of(hero)?.CancelActive(sim, hero);
                LiShuwenT.Of(hero)?.ClearHarmonySlow(sim, hero);
            }
            if (!HasLethalShadow(hero))
                LiShuwenShadowF.Of(hero)?.CancelActive(sim, hero);
            LiShuwenD.Of(hero)?.SyncTalents(hero);
        }
    }
}
