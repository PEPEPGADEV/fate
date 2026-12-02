using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen talent node indices and synchronization hooks for <see cref="TalentCatalog"/>.
    /// </summary>
    public static class LiShuwenTalents
    {
        // Yellow talents (8..11)
        /// <summary>Transforms W into 3 rapid strikes (like R Phase 1) followed by a powerful two-handed palm finisher (ktp).</summary>
        public const int FlurryOfStrikes = 8;
        /// <summary>Casting E spawns an opposite-side shadow clone that dashes back toward Li Shuwen, sandwiching enemies as an obstacle wall-slam.</summary>
        public const int TwinBarge = 9;
        /// <summary>During R strikes, only direct unit-targeted spells can hit Li Shuwen, and each landed strike rotates the victim's camera (disorienting them).</summary>
        public const int PhantomAssault = 10;
        /// <summary>Q dashes through buildings; Q2 mark cannot be removed by dispels and reveals the marked enemy.</summary>
        public const int GhostLunge = 11;

        // Red talents (12..13)
        /// <summary>Replaces Meditation HP regen with 2 Attack-Move blinks (+1 charge per skill hit), sets all skills to LVL 1, makes skill damage Pure, and doubles backstab skill damage.</summary>
        public const int LethalShadow = 12;
        /// <summary>Unlocks F counter; empowers Meditation (+0.5s/s cooldown recovery on non-combo skills, 1.5 stats &amp; 1% MR shred per tick); splits base W, E, Q, and Q2 into 3 damage ticks for the same total damage.</summary>
        public const int GrandmasterFlow = 13;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.LiShuwen && unit.HasTalent(index);

        public static bool HasFlurryOfStrikes(Unit unit) => Has(unit, FlurryOfStrikes);
        public static bool HasTwinBarge(Unit unit) => Has(unit, TwinBarge);
        public static bool HasPhantomAssault(Unit unit) => Has(unit, PhantomAssault);
        public static bool HasGhostLunge(Unit unit) => Has(unit, GhostLunge);
        public static bool HasLethalShadow(Unit unit) => Has(unit, LethalShadow);
        public static bool HasGrandmasterFlow(Unit unit) => Has(unit, GrandmasterFlow);

        public static int EffectiveSkillLevel(Unit caster, int baseLevel) =>
            HasLethalShadow(caster) ? 1 : Simulation.BoostCombatLevel(caster, baseLevel);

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

        internal static float EstimateSkillDamage(Simulation sim, Unit caster, Unit target, float rawAmount, Vector2? attackOrigin = null)
        {
            bool red1 = HasLethalShadow(caster);
            if (red1 && IsBackstab(caster, target, attackOrigin)) rawAmount *= 2f;
            return sim.EstimateHitDamage(caster, target, rawAmount, magical: !red1);
        }

        internal static float DealSkillDamage(Simulation sim, Unit caster, Unit target, float rawAmount,
            out bool landedHit, bool isDirect = true, Vector2? attackOrigin = null, bool grantBlink = true,
            bool multiTickOnRed2 = false)
        {
            bool red1 = HasLethalShadow(caster);
            if (red1 && IsBackstab(caster, target, attackOrigin)) rawAmount *= 2f;

            if (!red1 && multiTickOnRed2 && HasGrandmasterFlow(caster))
            {
                int ticks = Math.Max(1, LiShuwenD.Of(caster)?.Red2MultiHitTicks ?? 3);
                float tickRaw = rawAmount / ticks;
                float totalDealt = 0f;
                for (int i = 0; i < ticks; i++)
                {
                    if (target == null || !target.IsAlive) break;
                    float tickDealt = sim.ApplyMagicalDamage(caster, target, tickRaw, isDirect: isDirect);
                    if (i == 0 && sim.IsAuthority && tickDealt <= 0f)
                        break;
                    totalDealt += tickDealt;
                }
                landedHit = sim.IsAuthority
                    ? totalDealt > 0f
                    : rawAmount > 0f && sim.CanAffect(caster, target, isDirect) && LiShuwenF.Of(target)?.Stage != LiShuwenFStage.Stance;
                return totalDealt;
            }

            float dealt = red1
                ? sim.ApplyDamage(caster, target, rawAmount, isDirect: isDirect)
                : sim.ApplyMagicalDamage(caster, target, rawAmount, isDirect: isDirect);
            landedHit = sim.IsAuthority
                ? dealt > 0f
                : rawAmount > 0f && sim.CanAffect(caster, target, isDirect) && LiShuwenF.Of(target)?.Stage != LiShuwenFStage.Stance;
            if (red1 && grantBlink && landedHit)
                LiShuwenD.Of(caster)?.GrantRedBlink(caster);
            return dealt;
        }

        internal static float DealSkillDamage(Simulation sim, Unit caster, Unit target, float rawAmount,
            bool isDirect = true, Vector2? attackOrigin = null, bool grantBlink = true, bool multiTickOnRed2 = false) =>
            DealSkillDamage(sim, caster, target, rawAmount, out _, isDirect, attackOrigin, grantBlink, multiTickOnRed2);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.LiShuwen) return;
            if (!HasFlurryOfStrikes(hero))
                LiShuwenW.Of(hero)?.CancelActive(sim, hero);
            if (!HasTwinBarge(hero))
                LiShuwenE.Of(hero)?.CancelClone();
            if (!HasGrandmasterFlow(hero))
                LiShuwenF.Of(hero)?.CancelActive(sim, hero);
            LiShuwenD.Of(hero)?.SyncTalents(hero);
        }
    }
}
