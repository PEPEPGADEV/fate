using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Zenitsu Agatsuma talent node indices, tuning constants, and shared helpers for <see cref="TalentCatalog"/>.
    /// </summary>
    public static class ZenitsuTalents
    {
        // White talents (0..7, unrestricted)
        /// <summary>White 1: +4 Agility (62 -> 66).</summary>
        public const int LightningAgility = 0;
        /// <summary>White 2: +300 Max Health (2000 -> 2300).</summary>
        public const int StormFortitude = 1;
        /// <summary>White 3: +35 Move Speed (350 -> 385) and +15% manual skill charge rate.</summary>
        public const int GaleStep = 2;
        /// <summary>White 4: +0.25 x AGI D mark burst damage (1.3125 -> 1.5625).</summary>
        public const int ThunderclapFinisher = 3;
        /// <summary>White 5: +2 Max stored charge (10 -> 12) and +1 D active completion charge gain (3 -> 4; stacks with Thunder Breathing heal charge; 12 start with Endless Thunder).</summary>
        public const int ThunderCapacity = 4;
        /// <summary>White 6: -2.5 s Q/E cooldown (20 -> 17.5 s) and +200 Q/E dash range (1200 -> 1400).</summary>
        public const int FirstFormFlash = 5;
        /// <summary>White 7: -2.5 s W cooldown (20 -> 17.5 s), +250 W max range (2000 -> 2250), and +0.05 x AGI damage per jump.</summary>
        public const int ZigzagSurge = 6;
        /// <summary>White 8: -5 s R/T cooldown (30 -> 25 s), -10 s F cooldown (75 -> 65 s), and +0.25 x AGI damage on final dashes of R and T.</summary>
        public const int TempestWrath = 7;

        // Yellow talents (8..11, unrestricted)
        /// <summary>Yellow 1: +1.5 charge on D mark burst; -25% charge required for max effect on skills (e.g. Q/W/E 3 s -> 2.25 s, R/T 6 s -> 4.5 s).</summary>
        public const int OverchargedMarks = 8;
        /// <summary>Yellow 2: grants the Lightning effect — full-charge skills deal Pure damage and dashes pass through obstacles.</summary>
        public const int LightningForm = 9;
        /// <summary>Yellow 3: upgrades D — replaces once-per-round with 30 s CD, cast time scales with missing HP, gradually heals 100 HP/s (up to 1000) and grants matching charge (100 HP = 1 charge), plus grants D's base charge (3 / 4) on completion.</summary>
        public const int ThunderBreathing = 10;
        /// <summary>Yellow 4: unlocks F (Godspeed); Q/E/R vector obstacle ricochet is baseline.</summary>
        public const int RicochetFlash = 11;

        // Red talents (12..13, mutually exclusive)
        /// <summary>Red 1: gains charge on taking damage and strong-dispels + spawns 6 lightnings at max charge (30 s CD); regular abilities and D marks store damage on enemy heroes instead of dealing it immediately (3 s pause, then −5%/s decay), and attacking a stacked enemy within 1400 u teleports to them with a lightning strike dealing all stored damage (20 s CD).</summary>
        public const int ThunderRetaliation = 12;
        /// <summary>Red 2: starts every round at max charge (10/12), adds +0.1 passive charge/s (0.2/s total with ZenitsuD base), strikes mark-bursted enemies with F-style lightning (3% enemy max HP damage, +1 charge, -5 s beacon CD), and spawns a Zenitsu-only clickable 300 u teleport circle within 1000 u every 20 s (10 s life; attack-move clicking within 1000 u teleports with lightning, +1 charge, -1.5 s non-combo CDs).</summary>
        public const int EndlessThunder = 13;

        public const float LightningAgilityBonus = 4f;
        public const float StormFortitudeMaxHealthBonus = 300f;
        public const float GaleStepMoveSpeedBonus = 35f;
        public const float GaleStepCastRateBonus = 0.15f;
        public const float FinisherDamageBonus = 0.25f;
        public const float FinisherStunBonus = 0f;
        public const float CapacityMaxChargeBonus = 2f;
        public const float CapacityGainBonus = 1f;
        public const float FirstFormCooldownReduction = 2.5f;
        public const float FirstFormDashRangeBonus = 200f;
        public const float ZigzagCooldownReduction = 2.5f;
        public const float ZigzagRangeBonus = 250f;
        public const float ZigzagDamagePerJumpBonus = 0.05f;
        public const float TempestRTCooldownReduction = 5f;
        public const float TempestFCooldownReduction = 10f;
        public const float TempestFinalDamageBonus = 0.25f;

        public const float MarkBurstChargeGain = 1.5f;
        public const float ChargeRequirementScale = 0.75f;
        public const float BreathHpPerCharge = 100f;
        public const float BreathHealPerSecond = 100f;
        public const float BreathCooldown = 30f;
        public const float RetaliationDamagePerCharge = 100f;
        public const int RetaliationLightningCount = 6;
        public const float RetaliationRingRadius = 360f;
        public const float RetaliationCooldown = 30f;
        public const float RetaliationStunDuration = 0f;
        public const float RetaliationExecuteCooldown = 20f;
        public const float RetaliationExecuteRange = 1400f;
        public const float RetaliationStackDecayDelay = 3f;
        public const float RetaliationStackDecayPctPerSec = 0.05f;
        public const float RetaliationTeleportOffset = 120f;
        public const float PassiveChargePerSecond = 0.1f;
        public const float EndlessMarkLightningStun = 0f;
        public const float EndlessMarkLightningMaxHpPct = 0.03f;
        public const float EndlessMarkLightningChargeGain = 1f;
        public const float EndlessBeaconCooldown = 20f;
        public const float EndlessBeaconCooldownReductionOnMark = 5f;
        public const float EndlessBeaconSpawnRadius = 1000f;
        public const float EndlessBeaconMinSpawnRadius = 300f;
        public const float EndlessBeaconRadius = 300f;
        public const float EndlessBeaconInteractRange = 1000f;
        public const float EndlessBeaconDuration = 10f;
        public const float EndlessBeaconTeleportChargeGain = 1f;
        public const float EndlessBeaconTeleportCdr = 1.5f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.Zenitsu && unit.HasTalent(index);

        public static bool HasLightningAgility(Unit unit) => Has(unit, LightningAgility);
        public static bool HasStormFortitude(Unit unit) => Has(unit, StormFortitude);
        public static bool HasGaleStep(Unit unit) => Has(unit, GaleStep);
        public static bool HasThunderclapFinisher(Unit unit) => Has(unit, ThunderclapFinisher);
        public static bool HasThunderCapacity(Unit unit) => Has(unit, ThunderCapacity);
        public static bool HasFirstFormFlash(Unit unit) => Has(unit, FirstFormFlash);
        public static bool HasZigzagSurge(Unit unit) => Has(unit, ZigzagSurge);
        public static bool HasTempestWrath(Unit unit) => Has(unit, TempestWrath);

        public static bool HasOverchargedMarks(Unit unit) => Has(unit, OverchargedMarks);
        public static bool HasLightningForm(Unit unit) => Has(unit, LightningForm);
        public static bool HasThunderBreathing(Unit unit) => Has(unit, ThunderBreathing);
        public static bool HasRicochetFlash(Unit unit) => Has(unit, RicochetFlash);
        public static bool HasThunderRetaliation(Unit unit) => Has(unit, ThunderRetaliation);
        public static bool HasEndlessThunder(Unit unit) => Has(unit, EndlessThunder);

        public static float ChargeScale(Unit unit) => HasOverchargedMarks(unit) ? ChargeRequirementScale : 1f;
        public static float ManualChargeRateScale(Unit unit) => HasGaleStep(unit) ? 1f + GaleStepCastRateBonus : 1f;

        public static bool DealsPureLightning(Unit unit, float progress) =>
            progress >= 1f && HasLightningForm(unit);

        public static DashTerrainMode DashTerrainModeFor(Unit unit) =>
            HasLightningForm(unit) ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop;

        public static Vector2 Reflect(Vector2 dir, Vector2 normal)
        {
            if (normal.LengthSquared() <= 1e-6f) return -dir;
            var n = Vector2.Normalize(normal);
            var r = dir - 2f * Vector2.Dot(dir, n) * n;
            return r.LengthSquared() > 1e-6f ? Vector2.Normalize(r) : n;
        }

        /// <summary>
        /// Computes a two-leg vector-targeted obstacle ricochet route for Q, E, or R:
        /// leg 1 must hit a building/cliff/border within <paramref name="legDistance"/> (even when Yellow 2 is active),
        /// then leg 2 rebounds off the wall normal for another <paramref name="legDistance"/> along <paramref name="bounceAngle"/>
        /// (or the natural mirror reflection when null). Returns false when leg 1 does not strike an obstacle.
        /// </summary>
        public static bool ComputeVectorBounceRoute(
            Simulation sim, Unit caster, Vector2 origin, Vector2 aimPoint, float? bounceAngle, float legDistance,
            out Vector2 firstHit, out Vector2 hitNormal, out Vector2 secondEnd)
        {
            firstHit = origin;
            hitNormal = default;
            secondEnd = origin;
            if (sim?.Nav == null || !sim.Nav.IsLoaded || caster == null || legDistance <= 1f)
                return false;

            var dir1 = Simulation.SafeDirection(origin, aimPoint, caster.Facing, out _);
            var rawEnd1 = origin + dir1 * legDistance;
            if (sim.Nav.TraceDashSegmentWithNormal(origin, rawEnd1, out firstHit, out hitNormal))
                return false;
            if (hitNormal.LengthSquared() <= 1e-4f)
                hitNormal = -dir1;
            else
                hitNormal = Vector2.Normalize(hitNormal);

            var dir2 = Reflect(dir1, hitNormal);
            if (bounceAngle.HasValue && float.IsFinite(bounceAngle.Value))
            {
                var cand = new Vector2(MathF.Cos(bounceAngle.Value), MathF.Sin(bounceAngle.Value));
                float dot = Vector2.Dot(cand, hitNormal);
                const float minOffWall = 0.08f;
                if (dot >= minOffWall)
                {
                    dir2 = cand;
                }
                else
                {
                    var tangent = cand - hitNormal * dot;
                    var clamped = tangent.LengthSquared() > 1e-5f
                        ? Vector2.Normalize(tangent) * MathF.Sqrt(1f - minOffWall * minOffWall) + hitNormal * minOffWall
                        : dir2;
                    dir2 = clamped.LengthSquared() > 1e-6f ? Vector2.Normalize(clamped) : hitNormal;
                }
            }

            var rawEnd2 = firstHit + dir2 * legDistance;
            if ((!HasLightningForm(caster) || sim.AreDashesBlockedByBuildings(caster)) && !sim.Nav.TraceDashSegment(firstHit, rawEnd2, out var clampedEnd2))
                secondEnd = clampedEnd2;
            else
                secondEnd = rawEnd2;
            return true;
        }

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (sim == null || hero == null || hero.Loadout != Loadouts.Zenitsu) return;
            var d = ZenitsuD.Of(hero);
            if (d == null) return;
            if (unlockedNodeIndex == ThunderBreathing)
                d.Used = false;
            if ((unlockedNodeIndex == EndlessThunder || (unlockedNodeIndex == ThunderCapacity && HasEndlessThunder(hero)))
                && (sim.Rounds.InBuyPhase || !sim.Rounds.Enabled))
                d.StoredCharge = d.EffectiveMaxCharge(hero);
            float maxCharge = d.EffectiveMaxCharge(hero);
            if (d.StoredCharge > maxCharge)
                d.StoredCharge = maxCharge;
            if (!HasThunderRetaliation(hero))
            {
                d.ClearRetaliationCooldown();
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    for (int m = u.modifiers.Count - 1; m >= 0; m--)
                        if (u.modifiers[m] is ZenitsuStoredDamageModifier stored && stored.Caster == hero)
                            u.modifiers.RemoveAt(m);
                }
            }
            if (!HasEndlessThunder(hero))
                d.ClearBeaconState();
            else if (unlockedNodeIndex == EndlessThunder)
                d.ClearBeaconState();
        }
    }
}
