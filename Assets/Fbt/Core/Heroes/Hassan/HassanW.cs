using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hassan W — Flying with the Wind («Полёт с ветром»): 2-charge LVL 1 acrobatic wind-leap
    /// (1 s lockout between charges, 15 s charge recharge). Vaults over small obstacles and passes through
    /// nearby walls when standing next to them (or slides cleanly out of uncrossable corners), and briefly
    /// clings to contacted solid walls (0.5 s <see cref="HassanWallPerchModifier"/>) to unlock a vector-aimed
    /// <see cref="HassanWRecast"/> wall rebound.
    /// </summary>
    public sealed class HassanW : Ability, IChargeAbility
    {
        public const string Name = "hassan_w";

        const float DashDurationSlack = 0.15f;
        const float LeapArcHeight = 165f;
        const float SmallObjectJumpThickness = 280f;
        const float NearWallPassStartDistance = 200f;
        const float CornerSlideWallDotThreshold = 0.65f;
        const float TerrainProbeStep = 16f;
        public const float CloakDiveSnapRadius = 205f;
        const float CloakDiveArriveRadius = 240f;

        // KV-backed tuning
        public int BaseMaxCharges { get; private set; } = 2;
        public float BetweenChargeCooldown { get; private set; } = 1.0f;
        public float ChargeRestoreTime { get; private set; } = 15.0f;
        public float BaseDistance { get; private set; } = 1000f;
        public float Speed { get; private set; } = 2850f;
        public float HitRadius { get; private set; } = 125f;
        public float AgiMult { get; private set; } = 1.15f;
        public float PoisonAgiMult { get; private set; } = 1.05f;
        public float WallClingRadius { get; private set; } = 72f;
        public float WallPerchDuration { get; private set; } = 3.0f;
        public float WallPerchHeight { get; private set; } = 240f;
        public float RecastWindow { get; private set; } = 3.0f;
        public float WallReboundDistance { get; private set; } = 1000f;
        public float ReboundSpeed { get; private set; } = 2950f;
        public float ReboundAgiMult { get; private set; } = 1.35f;

        // Linked recast & snapshot-serialized runtime state
        public HassanWRecast Recast { get; internal set; }
        ChargePool charges = new ChargePool(2, 15.0f);
        public bool RecastOpen { get; internal set; }
        public float RecastRemaining { get; internal set; }
        public Vector2 WallNormal { get; internal set; }
        Vector2 perchOrigin;
        bool plannedWallTouch;
        bool plannedNoWallCling;
        bool plannedCloakDive;
        bool reboundHeroRefundUsed;
        Vector2 plannedWallNormal;

        public bool IsDivingToCloak => plannedCloakDive;
        public byte WallQThrowsUsed { get; private set; }
        public bool WallQUsed => WallQThrowsUsed > 0;

        public int MaxWallQThrowsFor(Unit caster) =>
            HassanTalents.Has(caster, HassanTalents.WallShadow) ? HassanTalents.WallShadowMaxWallQThrows : 1;

        public bool IsWallQExhausted(Unit caster) =>
            WallQThrowsUsed >= MaxWallQThrowsFor(caster);

        public bool IsWallPerched(Unit caster) =>
            HassanWallPerchModifier.Of(caster) != null || (RecastOpen && RecastRemaining > 0f);

        internal void MarkWallQUsed()
        {
            if (WallQThrowsUsed < 3)
                WallQThrowsUsed++;
        }

        internal void BeginRebound() => reboundHeroRefundUsed = false;

        internal void TryRefundReboundHeroHit(Unit caster)
        {
            if (reboundHeroRefundUsed) return;
            reboundHeroRefundUsed = true;
            RefundCooldownSeconds(caster, HassanTalents.WallShadowReboundHeroCooldownRefund);
        }

        public override int BaseCombatLevel => 1;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        public override float RangeHint => BaseDistance;
        public override float RangeHintFor(Unit caster) => EffectiveDistance(caster);
        internal override bool HasActiveForm => true;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool TicksCooldownWhileDead => true;

        internal override bool HasSnapshotState =>
            charges.HasNonDefaultState(BaseMaxCharges)
            || RecastOpen
            || RecastRemaining > 0f
            || WallQThrowsUsed > 0
            || reboundHeroRefundUsed
            || plannedWallTouch
            || plannedNoWallCling
            || plannedCloakDive;

        public static HassanW FromData()
        {
            int maxCh = Math.Max(1, (int)HeroData.Value(Name, "max_charges", 2f));
            float restore = HeroData.Value(Name, "charge_restore_time", 15.0f);
            float betweenCd = HeroData.Value(Name, "between_charge_cooldown", 1.0f);
            float perchDur = HeroData.Value(Name, "wall_perch_duration", 3.0f);
            return new HassanW
            {
                CastTime = HeroData.Value(Name, "custom_cast_time", 0.05f),
                Cooldown = restore,
                BaseMaxCharges = maxCh,
                BetweenChargeCooldown = betweenCd,
                ChargeRestoreTime = restore,
                BaseDistance = HeroData.Value(Name, "distance", 1000f),
                Speed = HeroData.Value(Name, "speed", 2850f),
                HitRadius = HeroData.Value(Name, "hit_radius", 125f),
                AgiMult = HeroData.Value(Name, "agi_mult", 1.15f),
                PoisonAgiMult = HeroData.Value(Name, "poison_agi_mult", 1.05f),
                WallClingRadius = HeroData.Value(Name, "wall_cling_radius", 72f),
                WallPerchDuration = perchDur,
                WallPerchHeight = HeroData.Value(Name, "wall_perch_height", 240f),
                RecastWindow = HeroData.Value(Name, "recast_window", perchDur),
                WallReboundDistance = HeroData.Value(Name, "wall_rebound_distance", 1000f),
                ReboundSpeed = HeroData.Value(Name, "rebound_speed", 2950f),
                ReboundAgiMult = HeroData.Value(Name, "rebound_agi_mult", 1.35f),
                charges = new ChargePool(maxCh, restore),
            };
        }

        public static HassanW Of(Unit u) => u?.FindAbility<HassanW>();

        public int MaxCharges => BaseMaxCharges;
        public int CurrentCharges => charges.Charges;

        public float EffectiveChargeRestoreTime(Unit caster)
        {
            float baseTime = Math.Max(1.0f, ChargeRestoreTime
                - (HassanTalents.Has(caster, HassanTalents.WindAcrobat) ? HassanTalents.WindAcrobatRestoreReduction : 0f));
            return caster != null ? baseTime * caster.CooldownMultiplier : baseTime;
        }

        public float EffectiveDistance(Unit caster)
        {
            float dist = BaseDistance + (HassanTalents.Has(caster, HassanTalents.WindAcrobat) ? HassanTalents.WindAcrobatDistanceBonus : 0f);
            var hd = HassanD.Of(caster);
            if (hd != null && hd.IsCloakEmpowered(caster))
                dist += hd.CloakEmpowerWRangeBonus;
            return dist;
        }

        public override bool IsReadyFor(Unit caster) =>
            CooldownRemaining <= Simulation.Epsilon && charges.Charges > 0;

        public override (int current, int max) SlotCounter(Unit caster) =>
            charges.SlotCounter(BaseMaxCharges);

        public override (float remaining, float total) ChargeCooldown =>
            charges.ChargeCooldown(BaseMaxCharges);

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            if (charges.Charges <= 0)
            {
                // HeroPanel / HudChatAnnouncer elevate ChargeCooldown to the main slot sweep when remaining == 0 and !usable.
                total = EffectiveChargeRestoreTime(caster);
                remaining = 0f;
                return;
            }
            if (CooldownRemaining > Simulation.Epsilon)
            {
                total = BetweenChargeCooldown;
                remaining = CooldownRemaining;
                return;
            }
            total = EffectiveChargeRestoreTime(caster);
            remaining = 0f;
        }

        public float RefillCharges(Unit caster)
        {
            CooldownRemaining = 0f;
            return charges.Refill(BaseMaxCharges, BaseMaxCharges, EffectiveChargeRestoreTime(caster));
        }

        public void GrantCharge(Unit caster)
        {
            charges.RestoreOne(BaseMaxCharges);
            CooldownRemaining = 0f;
        }

        public void RefundCooldownSeconds(Unit caster, float seconds)
        {
            if (!(seconds > 0f)) return;
            if (CooldownRemaining > 0f)
                CooldownRemaining = MathF.Max(0f, CooldownRemaining - seconds);
            charges.Step(BaseMaxCharges, BaseMaxCharges, EffectiveChargeRestoreTime(caster), seconds, wtf: false);
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            RecastOpen && RecastRemaining > 0f && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float win = MathF.Max(1e-4f, RecastWindow);
            if (RecastOpen && RecastRemaining > 0f)
            {
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / win, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool TryGetOverheadTimer(Unit caster, out string label, out float remaining, out float duration, out bool ownerOnly)
        {
            var perch = HassanWallPerchModifier.Of(caster);
            bool active = (perch != null && perch.Remaining > 0f) || (RecastOpen && RecastRemaining > 0f);
            if (!active || caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                label = null;
                remaining = 0f;
                duration = 0f;
                ownerOnly = false;
                return false;
            }
            label = "СТЕНА";
            remaining = perch != null && perch.Remaining > 0f ? perch.Remaining : RecastRemaining;
            duration = MathF.Max(0.1f, perch != null && perch.TotalDuration > 0f ? perch.TotalDuration : WallPerchDuration);
            ownerOnly = false;
            return true;
        }

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (TryGetOverheadTimer(caster, out _, out float rem, out float dur, out _))
            {
                state = new ResourceBarState(ResourceBarStyle.TimedWindow, rem, 0f, dur);
                return true;
            }
            state = default;
            return false;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            caster != null && !caster.IsRooted;

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            charges.SpendCharge(BaseMaxCharges, EffectiveChargeRestoreTime(caster), sim.Wtf);
            CooldownRemaining = sim.Wtf ? 0f : BetweenChargeCooldown;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive || caster.IsRooted) return;

            ClearPerchModifier(caster);
            CloseRecast();
            plannedWallTouch = false;
            plannedNoWallCling = false;
            plannedCloakDive = false;
            plannedWallNormal = default;

            var hd = HassanD.Of(caster);
            Vector2 startPos = caster.Position;
            float baseMaxDist = BaseDistance + (HassanTalents.Has(caster, HassanTalents.WindAcrobat) ? HassanTalents.WindAcrobatDistanceBonus : 0f);

            // Targeting the dropped cloak on the floor with W dives directly onto it to trigger a free empowered Q fan and reclaim the cloak.
            bool diveToCloak = hd != null
                && hd.CloakDropped
                && hd.CloakRemaining > 0f
                && !hd.HidingInCloak
                && Vector2.DistanceSquared(target.Point, hd.CloakPosition) <= CloakDiveSnapRadius * CloakDiveSnapRadius
                && Vector2.Distance(startPos, hd.CloakPosition) <= baseMaxDist + CloakDiveSnapRadius;

            bool cloakEmpowered = !diveToCloak && hd != null && hd.IsCloakEmpowered(caster);
            float maxDist = diveToCloak
                ? MathF.Max(baseMaxDist, Vector2.Distance(startPos, hd.CloakPosition))
                : EffectiveDistance(caster);
            if (cloakEmpowered)
                hd.ConsumeCloakEmpowerment(sim, caster);

            Vector2 aimPoint = diveToCloak ? hd.CloakPosition : target.Point;
            Vector2 dir = Simulation.SafeDirection(startPos, aimPoint, caster.Facing, out double rawDistD);
            float rawDist = (float)rawDistD;
            float dist = diveToCloak
                ? MathF.Max(16f, rawDist)
                : (rawDist > 1e-3f ? Math.Clamp(rawDist, Math.Min(120f, maxDist), maxDist) : maxDist);
            Simulation.Face(caster, dir, instant: true);

            ResolveLeapPlan(
                sim, caster, startPos, dir, dist, maxDist,
                out Vector2 resolvedDest,
                out DashTerrainMode terrainMode,
                out bool wallTouch,
                out bool noWallCling,
                out Vector2 wallNormal);

            plannedWallTouch = wallTouch;
            plannedNoWallCling = noWallCling;
            plannedCloakDive = diveToCloak;
            plannedWallNormal = wallNormal;

            float travelDist = MathF.Max(16f, Vector2.Distance(startPos, resolvedDest));
            var dp = DashParams.Default(HitRadius);
            dp.CollisionRadius = Math.Max(caster.HullRadius, 64f);
            dp.Level = Simulation.BoostCombatLevel(caster, BaseCombatLevel, out int clampDelta);
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.StopOnHit = false;
            dp.TerrainMode = terrainMode;
            dp.Duration = travelDist / Math.Max(1f, Speed) + DashDurationSlack;

            sim.StartDash(caster, this, resolvedDest, Speed, dp);
            EmitCue(sim, caster, HassanCues.LeapStart, startPos);
        }

        internal static bool IsSameComponentLanding(Simulation sim, Unit caster, Vector2 pt, byte startZone, ushort startComp)
        {
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded) return true;
            if (!nav.IsWalkablePoint(pt.X, pt.Y)) return false;
            if (startZone != MapNavGrid.ZoneOutside && nav.ZoneId(pt.X, pt.Y) != startZone) return false;
            if (startComp != 0 && nav.ComponentId(pt.X, pt.Y) != startComp) return false;
            if (sim.IsPointBlockedByDynamicObstacle(caster, pt, Simulation.HullRadius * 0.65f)) return false;
            return true;
        }

        static bool IsLowJumpableObstacle(MapNavGrid nav, Vector2 beforeWall, Vector2 afterWall, byte startZone, ushort startComp)
        {
            if (nav == null || !nav.IsLoaded) return false;
            float baseGround = MathF.Max(nav.GroundHeight(beforeWall.X, beforeWall.Y), nav.GroundHeight(afterWall.X, afterWall.Y));
            return nav.TryTraceJumpSegment(beforeWall, afterWall, baseGround + LeapArcHeight, 0f, startZone, startComp, out _);
        }

        internal static bool SegmentHitsBuilding(MapNavGrid nav, Vector2 from, Vector2 to)
        {
            if (nav == null || !nav.IsLoaded) return false;
            Vector2 delta = to - from;
            float len = delta.Length();
            int steps = Math.Max(1, (int)MathF.Ceiling(len / TerrainProbeStep));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 pt = i == steps ? to : Vector2.Lerp(from, to, (float)i / steps);
                nav.CellOf(pt.X, pt.Y, out int col, out int row);
                if (nav.GetBuildingIdAtCell(col, row) >= 0)
                    return true;
            }
            return false;
        }

        static void ResolveLeapPlan(
            Simulation sim,
            Unit caster,
            Vector2 startPos,
            Vector2 dir,
            float dist,
            float maxDist,
            out Vector2 resolvedDest,
            out DashTerrainMode terrainMode,
            out bool wallTouch,
            out bool noWallCling,
            out Vector2 wallNormal)
        {
            resolvedDest = startPos + dir * dist;
            terrainMode = DashTerrainMode.Stop;
            wallTouch = false;
            noWallCling = false;
            wallNormal = default;

            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded || sim.AreDashesBlockedByBuildings(caster))
                return;

            nav.ResolveZoneAndComponent(startPos, out byte startZone, out ushort startComp);

            if (nav.TraceDashSegmentWithNormal(startPos, resolvedDest, out Vector2 firstHit, out Vector2 firstNormal))
                return;

            float hitDist = Vector2.Distance(startPos, firstHit);
            float remAfterHit = MathF.Max(0f, dist - hitDist);

            // Buildings ALWAYS stop Hassan so he perches on their facade instead of phasing through houses.
            Vector2 buildingProbeEnd = firstHit + dir * MathF.Min(MathF.Max(48f, remAfterHit), 96f);
            if (SegmentHitsBuilding(nav, firstHit, buildingProbeEnd))
            {
                terrainMode = DashTerrainMode.Stop;
                return;
            }

            bool standingNearWall = hitDist <= NearWallPassStartDistance;
            float probeLimit = standingNearWall ? maxDist : MathF.Min(maxDist, dist + 48f);

            bool foundExit = false;
            float exitDist = 0f;
            Vector2 exitPos = default;
            for (float d = hitDist + TerrainProbeStep; d <= probeLimit + 0.5f; d += TerrainProbeStep)
            {
                float sampleDist = MathF.Min(d, probeLimit);
                Vector2 cand = startPos + dir * sampleDist;
                if (IsSameComponentLanding(sim, caster, cand, startZone, startComp))
                {
                    foundExit = true;
                    exitDist = sampleDist;
                    exitPos = cand;
                    break;
                }
            }

            if (foundExit && !SegmentHitsBuilding(nav, firstHit, exitPos))
            {
                float obstacleThickness = exitDist - hitDist;
                bool isSmallObject = obstacleThickness <= SmallObjectJumpThickness;
                bool isLowObstacle = !isSmallObject && IsLowJumpableObstacle(nav, firstHit, exitPos, startZone, startComp);
                if (isSmallObject || isLowObstacle || standingNearWall)
                {
                    float targetDist = Math.Clamp(MathF.Max(dist, exitDist + 24f), exitDist, maxDist);
                    Vector2 farGoal = startPos + dir * targetDist;
                    terrainMode = DashTerrainMode.PassThroughAndSettle;

                    if (targetDist <= exitDist + 1f)
                    {
                        resolvedDest = exitPos;
                        return;
                    }

                    if (nav.TraceDashSegmentWithNormal(exitPos, farGoal, out Vector2 secondHit, out Vector2 secondNormal))
                    {
                        resolvedDest = IsSameComponentLanding(sim, caster, farGoal, startZone, startComp)
                            ? farGoal
                            : FindFarthestLandingOnSegment(sim, caster, exitPos, farGoal, startZone, startComp);
                        return;
                    }

                    // A second obstacle lies behind the vaulted small object: stop on buildings, vault another small object.
                    bool secondIsBuilding = SegmentHitsBuilding(nav, secondHit, secondHit + dir * 64f);
                    if (!secondIsBuilding)
                    {
                        float secondHitDist = Vector2.Distance(startPos, secondHit);
                        float secondExitDist = 0f;
                        bool secondExitFound = false;
                        for (float d = secondHitDist + TerrainProbeStep; d <= targetDist + 0.5f; d += TerrainProbeStep)
                        {
                            float sd = MathF.Min(d, targetDist);
                            Vector2 c2 = startPos + dir * sd;
                            if (IsSameComponentLanding(sim, caster, c2, startZone, startComp))
                            {
                                secondExitFound = true;
                                secondExitDist = sd;
                                break;
                            }
                        }

                        if (secondExitFound
                            && (secondExitDist - secondHitDist) <= SmallObjectJumpThickness
                            && !SegmentHitsBuilding(nav, secondHit, startPos + dir * secondExitDist))
                        {
                            resolvedDest = IsSameComponentLanding(sim, caster, farGoal, startZone, startComp)
                                ? farGoal
                                : FindFarthestLandingOnSegment(sim, caster, startPos + dir * secondExitDist, farGoal, startZone, startComp);
                            return;
                        }
                    }

                    // Land on the walkable spot right before the building / solid wall behind the small object and cling there.
                    resolvedDest = Vector2.Distance(exitPos, secondHit) >= 16f ? secondHit : exitPos;
                    wallTouch = true;
                    wallNormal = secondNormal.LengthSquared() > 1e-4f ? Vector2.Normalize(secondNormal) : -dir;
                    return;
                }
            }

            // Non-building uncrossable border/cliff corner: slide smoothly out if jumping at a glancing angle.
            if (standingNearWall && firstNormal.LengthSquared() > 1e-4f)
            {
                Vector2 n = Vector2.Normalize(firstNormal);
                float intoWall = Vector2.Dot(dir, -n);
                if (intoWall < CornerSlideWallDotThreshold)
                {
                    terrainMode = DashTerrainMode.Slide;
                    noWallCling = true;
                    return;
                }
            }

            // Deliberate leap into a solid wall: stop on contact and cling for vector rebound.
            terrainMode = DashTerrainMode.Stop;
        }

        internal static Vector2 FindFarthestLandingOnSegment(
            Simulation sim, Unit caster, Vector2 from, Vector2 to, byte startZone, ushort startComp)
        {
            Vector2 delta = to - from;
            float len = delta.Length();
            if (len <= 1e-3f) return from;
            Vector2 dir = delta / len;
            for (float d = len; d >= TerrainProbeStep; d -= TerrainProbeStep)
            {
                Vector2 cand = from + dir * d;
                if (IsSameComponentLanding(sim, caster, cand, startZone, startComp))
                    return cand;
            }
            return from;
        }

        internal static bool TryFindForwardWallNormal(
            Simulation sim, Vector2 pos, Vector2 forwardDir, float radius, out Vector2 wallNormal)
        {
            wallNormal = default;
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded || !(radius > 0f)) return false;

            Vector2 fwd = forwardDir.LengthSquared() > 1e-4f ? Vector2.Normalize(forwardDir) : Vector2.UnitX;
            const float Cos35 = 0.81915204f;
            const float Sin35 = 0.57357644f;

            ReadOnlySpan<Vector2> probes = stackalloc Vector2[3]
            {
                fwd,
                new Vector2(fwd.X * Cos35 - fwd.Y * Sin35, fwd.X * Sin35 + fwd.Y * Cos35),
                new Vector2(fwd.X * Cos35 + fwd.Y * Sin35, -fwd.X * Sin35 + fwd.Y * Cos35),
            };

            float bestDistSq = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < probes.Length; i++)
            {
                Vector2 probeEnd = pos + probes[i] * radius;
                if (!nav.TraceDashSegmentWithNormal(pos, probeEnd, out Vector2 hitPt, out Vector2 hitNormal))
                {
                    float d2 = Vector2.DistanceSquared(pos, hitPt);
                    if (d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        wallNormal = hitNormal.LengthSquared() > 1e-4f ? Vector2.Normalize(hitNormal) : -probes[i];
                        found = true;
                    }
                }
            }
            return found;
        }

        public bool TryGetLeapProgress(Unit caster, out bool isRebound, out float progress01)
        {
            isRebound = false;
            progress01 = 0f;
            if (caster?.Dash is not DashState dash || (uint)dash.AbilityIndex >= (uint)caster.Abilities.Count)
                return false;
            var ab = caster.Abilities[dash.AbilityIndex];
            if (ab != this && ab != Recast) return false;
            isRebound = ab == Recast;
            float expectedDur = MathF.Max(0.06f, dash.Params.Duration - DashDurationSlack);
            progress01 = Math.Clamp(dash.Elapsed / expectedDur, 0f, 1f);
            return true;
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (owner == null || unit != owner || owner.Dash is not DashState dash) return 0f;
            if ((uint)dash.AbilityIndex >= (uint)owner.Abilities.Count || owner.Abilities[dash.AbilityIndex] != this)
                return 0f;
            float expectedDur = MathF.Max(0.06f, dash.Params.Duration - DashDurationSlack);
            float arcPeak = Math.Clamp(expectedDur / 0.30f, 0.55f, 1.0f) * LeapArcHeight;
            float t = Math.Clamp(dash.Elapsed / expectedDur, 0f, 1f);
            return MathF.Sin(t * MathF.PI) * arcPeak;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim != null && caster != null && target != null
                ? sim.EstimateHitDamage(caster, target, AgiMult * caster.Agility, magical: true)
                : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (caster == null || target == null || !target.IsAlive) return;
            sim.ApplyMagicalDamage(caster, target, AgiMult * caster.Agility);
            if (!sim.WasHitIntercepted(caster, target) && target.IsAlive)
            {
                HassanD.ApplyPoison(sim, caster, target, PoisonAgiMult * caster.Agility, stacks: 1);
                EmitCue(sim, caster, HassanCues.DirkHit, target.Position);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            bool wasPlannedWall = plannedWallTouch;
            bool suppressCling = plannedNoWallCling;
            bool wasCloakDive = plannedCloakDive;
            Vector2 storedNormal = plannedWallNormal;
            plannedWallTouch = false;
            plannedNoWallCling = false;
            plannedCloakDive = false;
            plannedWallNormal = default;

            if (caster == null || !caster.IsAlive) return;
            if (reason == DashEnd.Stunned || reason == DashEnd.Blocked || reason == DashEnd.Collide
                || reason == DashEnd.Parried || reason == DashEnd.Interrupted)
                return;

            if (wasCloakDive)
            {
                var hd = HassanD.Of(caster);
                if (hd != null && hd.CloakDropped
                    && Vector2.DistanceSquared(caster.Position, hd.CloakPosition) <= CloakDiveArriveRadius * CloakDiveArriveRadius)
                {
                    bool fromStealth = caster.IsInvisible || caster.IsCamouflaged;
                    hd.ConsumeCloakEmpowerment(sim, caster);
                    var hq = HassanQ.Of(caster);
                    if (hq != null)
                    {
                        int qIdx = caster.abilities.IndexOf(hq);
                        using (sim.Acting(caster, qIdx))
                            hq.FireCloakFan(sim, caster, Simulation.SafeForward(caster), fromCloak: fromStealth, duringLeap: false);
                    }
                    return;
                }
            }

            if (suppressCling) return;

            Vector2 leapDir = Simulation.SafeForward(caster);
            Vector2 wallNormal = storedNormal;
            bool hitWall = wasPlannedWall;

            if (!hitWall && dash != null && dash.HitTerrain)
            {
                hitWall = true;
                if (!TryFindForwardWallNormal(sim, caster.Position, leapDir, MathF.Max(WallClingRadius, 80f), out wallNormal))
                    wallNormal = -leapDir;
            }

            if (!hitWall && TryFindForwardWallNormal(sim, caster.Position, leapDir, WallClingRadius, out var forwardNormal))
            {
                hitWall = true;
                wallNormal = forwardNormal;
            }

            if (!hitWall && IsNearDuelArenaEdge(sim, caster.Position, out var arenaNormal))
            {
                hitWall = true;
                wallNormal = arenaNormal;
            }

            if (hitWall)
                EnterWallPerchAndOpenRebound(sim, caster, wallNormal);
        }

        static bool IsNearDuelArenaEdge(Simulation sim, Vector2 pos, out Vector2 inwardNormal)
        {
            inwardNormal = default;
            if (sim == null || !sim.Rounds.Duel.IsFighting) return false;
            float edgeThreshold = Math.Max(0f, DuelState.ZoneRadius - 110f);
            Vector2 center = sim.Rounds.HasCaptureZone ? sim.Rounds.ZoneCenter : MapNavGrid.DuelArenaCenter;
            Vector2 toCenter = center - pos;
            float dist = toCenter.Length();
            if (dist >= edgeThreshold)
            {
                inwardNormal = dist > 1e-4f ? toCenter / dist : Vector2.UnitX;
                return true;
            }
            return false;
        }

        internal void EnterWallPerchAndOpenRebound(Simulation sim, Unit caster, Vector2 wallNormal = default)
        {
            if (caster == null || !caster.IsAlive) return;

            if (sim.IsAuthority)
            {
                var perch = sim.ApplyModifier<HassanWallPerchModifier>(caster, caster, WallPerchDuration, isDirect: true);
                if (perch != null)
                {
                    perch.TotalDuration = WallPerchDuration;
                    perch.PerchHeight = WallPerchHeight;
                    perch.PerchOrigin = caster.Position;
                }
            }

            if (HassanD.CurrentForm(caster) != HassanForm.Shaytan)
                HassanD.Of(caster)?.EnterStealth(sim, caster);

            RecastOpen = true;
            RecastRemaining = RecastWindow;
            WallQThrowsUsed = 0;
            perchOrigin = caster.Position;
            WallNormal = wallNormal.LengthSquared() > 1e-4f
                ? Vector2.Normalize(wallNormal)
                : -Simulation.SafeForward(caster);
            Simulation.Face(caster, WallNormal, instant: true);
            EmitCue(sim, caster, HassanCues.WallPerch, caster.Position);
        }

        internal void CloseRecast()
        {
            RecastOpen = false;
            RecastRemaining = 0f;
            WallQThrowsUsed = 0;
            WallNormal = default;
            perchOrigin = default;
        }

        internal static void ClearPerchModifier(Unit caster)
        {
            if (caster == null) return;
            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                if (caster.modifiers[i] is HassanWallPerchModifier)
                    caster.modifiers.RemoveAt(i);
        }

        internal void EmitReboundCue(Simulation sim, Unit caster, Vector2 pos) =>
            EmitCue(sim, caster, HassanCues.ReboundLeap, pos);

        internal void EmitReboundSlashCue(Simulation sim, Unit caster, Vector2 pos) =>
            EmitCue(sim, caster, HassanCues.ReboundSlashHit, pos);

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (RecastOpen) CloseRecast();
            ClearPerchModifier(caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            charges.Step(BaseMaxCharges, BaseMaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim.Wtf);

            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || caster.Knockback != null)
            {
                if (RecastOpen) CloseRecast();
                ClearPerchModifier(caster);
                return;
            }

            if (!RecastOpen) return;
            if (Vector2.DistanceSquared(caster.Position, perchOrigin) > 80f * 80f)
            {
                CloseRecast();
                ClearPerchModifier(caster);
                return;
            }
            RecastRemaining -= dt;
            if (RecastRemaining <= 0f)
            {
                CloseRecast();
                ClearPerchModifier(caster);
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (CooldownRemaining > 0f)
                CooldownRemaining = CooldownRemaining - dt <= Simulation.Epsilon ? 0f : CooldownRemaining - dt;
            charges.Step(BaseMaxCharges, BaseMaxCharges, EffectiveChargeRestoreTime(caster), dt, sim.Wtf);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            CloseRecast();
            plannedWallTouch = false;
            plannedNoWallCling = false;
            plannedCloakDive = false;
            reboundHeroRefundUsed = false;
            plannedWallNormal = default;
            ClearPerchModifier(caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            RefillCharges(caster);
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            charges.Reset(BaseMaxCharges, ChargeRestoreTime);
            CloseRecast();
            plannedWallTouch = false;
            plannedNoWallCling = false;
            plannedCloakDive = false;
            reboundHeroRefundUsed = false;
            plannedWallNormal = default;
        }

        internal override void WriteState(BinaryWriter w)
        {
            charges.WriteState(w);
            byte flags = 0;
            if (RecastOpen) flags |= 1 << 0;
            if (plannedWallTouch) flags |= 1 << 1;
            if (plannedNoWallCling) flags |= 1 << 2;
            if (plannedCloakDive) flags |= 1 << 3;
            flags |= (byte)((Math.Clamp((int)WallQThrowsUsed, 0, 3) & 0x03) << 4);
            if (reboundHeroRefundUsed) flags |= 1 << 6;
            w.Write(flags);
            if (RecastOpen)
            {
                w.Write(RecastRemaining);
                w.Write(WallNormal.X);
                w.Write(WallNormal.Y);
                w.Write(perchOrigin.X);
                w.Write(perchOrigin.Y);
            }
            if (plannedWallTouch)
            {
                w.Write(plannedWallNormal.X);
                w.Write(plannedWallNormal.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            charges.ReadState(r, BaseMaxCharges + 4, "HassanW");
            byte flags = r.ReadByte();
            if ((flags & ~0x7F) != 0)
                throw new InvalidDataException("Bad HassanW flags.");
            bool open = (flags & (1 << 0)) != 0;
            bool pWall = (flags & (1 << 1)) != 0;
            bool pNoCling = (flags & (1 << 2)) != 0;
            bool pCloakDive = (flags & (1 << 3)) != 0;
            byte wallQThrows = (byte)((flags >> 4) & 0x03);
            bool rebRefund = (flags & (1 << 6)) != 0;
            float rem = 0f;
            Vector2 wNorm = default;
            Vector2 pOrig = default;
            if (open)
            {
                rem = r.ReadSingle();
                wNorm = new Vector2(r.ReadSingle(), r.ReadSingle());
                pOrig = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!(rem >= 0f && rem <= 30f) || !Simulation.IsFinite(wNorm) || !Simulation.IsFinite(pOrig))
                    throw new InvalidDataException("Bad HassanW recast state.");
            }
            Vector2 pNorm = default;
            if (pWall)
            {
                pNorm = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!Simulation.IsFinite(pNorm))
                    throw new InvalidDataException("Bad HassanW planned wall normal.");
            }
            RecastOpen = open;
            RecastRemaining = rem;
            WallQThrowsUsed = open ? wallQThrows : (byte)0;
            WallNormal = wNorm;
            perchOrigin = pOrig;
            plannedWallTouch = pWall;
            plannedNoWallCling = pNoCling;
            plannedCloakDive = pCloakDive;
            reboundHeroRefundUsed = rebRefund;
            plannedWallNormal = pNorm;
        }
    }

    /// <summary>Hassan W2 — Vector Wall Rebound («Полёт с ветром · Отскок»).</summary>
    public sealed class HassanWRecast : Ability, IVectorBounceAbility
    {
        public const string Name = "hassan_w_recast";
        const float DashDurationSlack = 0.15f;

        public HassanW Primary { get; internal set; }

        public override int BaseCombatLevel => 1;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        internal override bool IsHiddenSlot(Unit caster) => true;
        internal override bool BreaksInvisibilityOnCast => false;

        public static HassanWRecast FromData() => new HassanWRecast
        {
            CastTime = 0f,
            Cooldown = 0f,
        };

        public float EffectiveDistance(Unit caster)
        {
            float baseDist = Primary?.WallReboundDistance ?? 720f;
            return baseDist + (HassanTalents.Has(caster, HassanTalents.WindAcrobat) ? HassanTalents.WindAcrobatDistanceBonus : 0f);
        }

        public override float RangeHintFor(Unit caster) => EffectiveDistance(caster);

        // ── IVectorBounceAbility ─────────────────────────────────────────────

        public bool AlwaysEngagesVector => true;
        public bool VectorPreviewStartsAtHit => true;
        public bool CanVectorCast(Unit caster) =>
            Primary != null && Primary.RecastOpen && Primary.RecastRemaining > 0f && caster != null && !caster.IsRooted;

        public bool ComputeVectorRoute(Simulation sim, Unit caster, Vector2 aimPoint, float? bounceAngle,
            out Vector2 firstHit, out Vector2 hitNormal, out Vector2 secondEnd)
        {
            Vector2 origin = caster != null ? caster.Position : aimPoint;
            Vector2 wallNorm = Primary != null && Primary.WallNormal.LengthSquared() > 1e-4f
                ? Vector2.Normalize(Primary.WallNormal)
                : (caster != null ? Simulation.SafeForward(caster) : Vector2.UnitX);

            firstHit = origin;
            hitNormal = wallNorm;

            Vector2 dir = bounceAngle.HasValue
                ? Simulation.SafeForwardOr(new Vector2(MathF.Cos(bounceAngle.Value), MathF.Sin(bounceAngle.Value)), wallNorm)
                : Simulation.SafeDirection(origin, aimPoint, wallNorm, out _);

            secondEnd = origin + dir * EffectiveDistance(caster);
            return true;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.RecastOpen && Primary.RecastRemaining > 0f && caster != null && !caster.IsRooted;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Primary == null || !Primary.RecastOpen || caster == null || !caster.IsAlive || caster.IsRooted)
                return;

            float maxDist = EffectiveDistance(caster);
            float speed = Primary.ReboundSpeed;
            float hitRadius = MathF.Max(Primary.HitRadius, 155f);
            Vector2 wallNorm = Primary.WallNormal.LengthSquared() > 1e-4f
                ? Vector2.Normalize(Primary.WallNormal)
                : Simulation.SafeForward(caster);

            Primary.CloseRecast();
            Primary.BeginRebound();
            HassanW.ClearPerchModifier(caster);

            Vector2 startPos = caster.Position;
            Vector2 dir;
            float dist;
            if (target.IsVector && float.IsFinite(target.Angle))
            {
                dir = Simulation.SafeForwardOr(new Vector2(MathF.Cos(target.Angle), MathF.Sin(target.Angle)), wallNorm);
                dist = maxDist;
            }
            else
            {
                dir = Simulation.SafeDirection(startPos, target.Point, wallNorm, out double rawDistD);
                float rawDist = (float)rawDistD;
                dist = rawDist > 1e-3f ? Math.Clamp(rawDist, Math.Min(120f, maxDist), maxDist) : maxDist;
            }
            Simulation.Face(caster, dir, instant: true);

            ResolveReboundPlan(sim, caster, startPos, dir, dist, out Vector2 resolvedDest, out DashTerrainMode terrainMode);
            float travelDist = MathF.Max(16f, Vector2.Distance(startPos, resolvedDest));

            var dp = DashParams.Default(hitRadius);
            dp.CollisionRadius = Math.Max(caster.HullRadius, 64f);
            dp.Level = Simulation.BoostCombatLevel(caster, BaseCombatLevel, out int clampDelta);
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.StopOnHit = false;
            dp.TerrainMode = terrainMode;
            dp.Duration = travelDist / Math.Max(1f, speed) + DashDurationSlack;

            sim.StartDash(caster, this, resolvedDest, speed, dp);
            Primary.EmitReboundCue(sim, caster, startPos);
        }

        static void ResolveReboundPlan(
            Simulation sim,
            Unit caster,
            Vector2 startPos,
            Vector2 dir,
            float dist,
            out Vector2 resolvedDest,
            out DashTerrainMode terrainMode)
        {
            resolvedDest = startPos + dir * dist;
            terrainMode = DashTerrainMode.Stop;

            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded || sim.AreDashesBlockedByBuildings(caster))
                return;

            nav.ResolveZoneAndComponent(startPos, out byte startZone, out ushort startComp);
            if (nav.TraceDashSegmentWithNormal(startPos, resolvedDest, out Vector2 firstHit, out _))
                return;

            // Never jump through buildings on W2 wall rebound either: always stop at building facades.
            float hitDist = Vector2.Distance(startPos, firstHit);
            if (HassanW.SegmentHitsBuilding(nav, firstHit, firstHit + dir * MathF.Min(MathF.Max(48f, dist - hitDist), 96f)))
            {
                terrainMode = DashTerrainMode.Stop;
                return;
            }

            // Small non-building street obstacles along the rebound can still be vaulted cleanly.
            float probeLimit = MathF.Min(dist + 48f, dist);
            for (float d = hitDist + 16f; d <= probeLimit + 0.5f; d += 16f)
            {
                float sd = MathF.Min(d, probeLimit);
                Vector2 exitPos = startPos + dir * sd;
                if (!HassanW.IsSameComponentLanding(sim, caster, exitPos, startZone, startComp))
                    continue;
                if ((sd - hitDist) <= 280f && !HassanW.SegmentHitsBuilding(nav, firstHit, exitPos))
                {
                    terrainMode = DashTerrainMode.PassThroughAndSettle;
                    if (nav.TraceDashSegmentWithNormal(exitPos, resolvedDest, out Vector2 secondHit, out _))
                    {
                        if (!HassanW.IsSameComponentLanding(sim, caster, resolvedDest, startZone, startComp))
                            resolvedDest = HassanW.FindFarthestLandingOnSegment(sim, caster, exitPos, resolvedDest, startZone, startComp);
                    }
                    else
                    {
                        resolvedDest = Vector2.Distance(exitPos, secondHit) >= 16f ? secondHit : exitPos;
                    }
                    return;
                }
                break;
            }

            terrainMode = DashTerrainMode.Stop;
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (owner == null || unit != owner || owner.Dash is not DashState dash) return 0f;
            if ((uint)dash.AbilityIndex >= (uint)owner.Abilities.Count || owner.Abilities[dash.AbilityIndex] != this)
                return 0f;
            float perchH = Primary?.WallPerchHeight ?? 240f;
            float expectedDur = MathF.Max(0.06f, dash.Params.Duration - DashDurationSlack);
            float t = Math.Clamp(dash.Elapsed / expectedDur, 0f, 1f);
            return perchH * (1f - t) + 30f * MathF.Sin(t * MathF.PI);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim != null && caster != null && target != null && Primary != null
                ? sim.EstimateHitDamage(caster, target, Primary.ReboundAgiMult * caster.Agility, magical: true)
                : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Primary == null || caster == null || target == null || !target.IsAlive) return;
            sim.ApplyMagicalDamage(caster, target, Primary.ReboundAgiMult * caster.Agility);
            if (!sim.WasHitIntercepted(caster, target) && target.IsAlive)
            {
                // Quick knife graze during wall rebound applies a full Q-style poison stack (+ shadow/flank bonuses).
                Vector2 incomingFrom = -Simulation.SafeForwardOr(target.Position - caster.Position, caster.Facing);
                Vector2 targetFwd = Simulation.SafeForward(target);
                bool isFlank = Vector2.Dot(targetFwd, incomingFrom) < 0.5f;
                bool fromShadow = caster.IsInvisible || caster.IsCamouflaged;
                float poisonMult = 1f;
                if (fromShadow)
                    poisonMult += (HassanD.Of(caster)?.ShadowBonusPoisonPct ?? 30f) * 0.01f;
                if (isFlank)
                    poisonMult += (HassanQ.Of(caster)?.FlankBonusPoisonPct ?? 30f) * 0.01f;

                HassanD.ApplyPoison(sim, caster, target, Primary.PoisonAgiMult * caster.Agility * poisonMult, stacks: 1);
                if (target.Kind == UnitKind.Hero && HassanTalents.Has(caster, HassanTalents.WallShadow))
                    Primary.TryRefundReboundHeroHit(caster);
                Primary.EmitReboundSlashCue(sim, caster, target.Position);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (caster == null || !caster.IsAlive) return;
            if (reason == DashEnd.Stunned || reason == DashEnd.Blocked || reason == DashEnd.Collide
                || reason == DashEnd.Parried || reason == DashEnd.Interrupted)
                return;

            if (HassanTalents.Has(caster, HassanTalents.WallShadow) && HassanD.Of(caster) is HassanD hd)
                hd.GrantCombatCamouflage(sim, caster, hd.EffectiveStealthLingerDuration(caster));
        }
    }
}
